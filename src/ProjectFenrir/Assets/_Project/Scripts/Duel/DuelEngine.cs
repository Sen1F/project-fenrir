using System;
using System.Collections.Generic;
using Fenrir.Combat;
using Fenrir.Config;
using Fenrir.Entities.Player;
using Fenrir.Traits;

namespace Fenrir.Duel
{
    /// <summary>
    /// The first-person combat simulation. Advances in fixed or variable steps via Tick,
    /// takes player intents as method calls, and reports what happened through OnEvent.
    /// Trait signals leave through the emit sink so the engine never touches the bus directly.
    ///
    /// Has no UnityEngine dependency: every rule here is unit-tested without the Editor.
    /// </summary>
    public sealed class DuelEngine
    {
        private enum PlayerAction { Ready, Charging, Recovering, HitStun }

        private const float Never = float.NegativeInfinity;

        private readonly Action<BehaviorEvent> _emit;
        private readonly Random _rng;
        private readonly DuelSetup _setup;
        private readonly List<DuelEnemy> _enemies = new();
        private readonly DuelResult _result = new();

        private PlayerAction _action = PlayerAction.Ready;
        private float _actionTimer;          // Charging: elapsed. Recovering / HitStun: remaining.
        private bool  _blockHeld;
        private bool  _blocking;
        private float _blockStart = Never;
        private float _blockHeldSince = Never;
        private float _readySince = Never;
        private float _dodgeStart = Never;
        private StrikeSide _dodgeSide;
        private float _dodgeReadyAt;
        private bool  _counterArmed;
        private float _counterUntil = Never;

        private bool _dodgedThisFight;
        private bool _attackedWhileLowHp;
        private int  _unblockedHitsTaken;
        private int  _armourCombo;

        public event Action<DuelEvent> OnEvent;

        public IReadOnlyList<DuelEnemy> Enemies => _enemies;
        public int         FrontIndex  { get; private set; }
        public DuelEnemy   Front       => FrontIndex >= 0 ? _enemies[FrontIndex] : null;
        public DuelOutcome Outcome     { get; private set; } = DuelOutcome.Ongoing;
        public DuelResult  Result      => _result;
        public Element     PlayerElement => _setup.PlayerElement;
        public float       Time        { get; private set; }
        public float       PlayerHp    { get; private set; }
        public float       PlayerMaxHp => _setup.PlayerMaxHp;
        public float       Energy      { get; private set; }

        public bool  IsBlocking     => _blocking;
        public bool  IsCharging     => _action == PlayerAction.Charging;
        public bool  IsChargeReady  => IsCharging && _actionTimer >= GameConfig.HeavyAttackChargeSeconds;
        public float ChargeProgress => IsCharging
            ? Math.Min(1f, _actionTimer / GameConfig.HeavyAttackChargeSeconds) : 0f;
        public bool  IsDodging      => Time - _dodgeStart <= GameConfig.DodgeDurationSeconds;
        public bool  CanDodge       => Outcome == DuelOutcome.Ongoing && Time >= _dodgeReadyAt
                                       && _action != PlayerAction.HitStun;
        public bool  CanUseAbility  => Energy >= GameConfig.AbilityEnergyCost;

        private float InvincibilitySeconds => _setup.PlayerElement == Element.Air
            ? GameConfig.AirDodgeInvincibilitySeconds
            : GameConfig.DodgeInvincibilitySeconds;

        public DuelEngine(DuelSetup setup, Action<BehaviorEvent> emit)
        {
            if (setup.Enemies.Count == 0) throw new ArgumentException("A duel needs at least one enemy.");

            _setup   = setup;
            _emit    = emit ?? (_ => { });
            _rng     = new Random(setup.Seed);
            PlayerHp = Math.Min(setup.PlayerHp, setup.PlayerMaxHp);

            for (int i = 0; i < setup.Enemies.Count; i++)
            {
                var enemy = new DuelEnemy(setup.Enemies[i]);
                enemy.ArmourActive = enemy.Definition.IsBoss;
                ApplyPhaseBehaviours(enemy);
                enemy.StateTimer = GapFor(enemy) + i * GameConfig.PackAttackOffsetSeconds;
                _enemies.Add(enemy);
            }
        }

        // ── Player intents ────────────────────────────────────────────────────

        /// <summary>Finger down / key down. A release before the charge completes is a light attack.</summary>
        public void AttackPress()
        {
            if (Outcome != DuelOutcome.Ongoing || _action != PlayerAction.Ready || _blocking) return;

            _action      = PlayerAction.Charging;
            _actionTimer = 0f;
            NoteAttackAttempt();
            Raise(new DuelEvent(DuelEventType.ChargeStarted));
        }

        public void AttackRelease()
        {
            if (Outcome != DuelOutcome.Ongoing || _action != PlayerAction.Charging) return;

            if (_actionTimer >= GameConfig.HeavyAttackChargeSeconds) HeavyAttack();
            else                                                    LightAttack();
        }

        /// <summary>Drops a charge without attacking: the touch turned out to be a swipe, not a press.</summary>
        public void AttackCancel()
        {
            if (_action != PlayerAction.Charging) return;

            _action      = PlayerAction.Ready;
            _actionTimer = 0f;
            _readySince  = Time;
        }

        public bool Dodge(StrikeSide side)
        {
            if (!CanDodge || side == StrikeSide.Center) return false;

            _action       = PlayerAction.Ready;   // a dodge cancels a charge or a recovery
            _actionTimer  = 0f;
            _readySince   = Time;
            _counterArmed = false;
            _dodgeStart   = Time;
            _dodgeSide    = side;
            _dodgeReadyAt = Time + GameConfig.DodgeDurationSeconds + GameConfig.DodgeCooldownSeconds;
            _dodgedThisFight = true;
            RefreshBlock();

            GainEnergy(_setup.PlayerElement == Element.Water
                ? GameConfig.WaterDodgeEnergyGain
                : GameConfig.EnergyGainDodge);
            _emit(new DodgeUsedEvent());
            Raise(new DuelEvent(DuelEventType.PlayerDodged, side: side));
            return true;
        }

        public void SetBlock(bool held)
        {
            if (held && !_blockHeld) _blockHeldSince = Time;
            _blockHeld = held;
            RefreshBlock();
        }

        public bool Counter()
        {
            if (Outcome != DuelOutcome.Ongoing || _action != PlayerAction.Ready || _blocking || IsDodging)
                return false;

            _counterArmed = true;
            _counterUntil = Time + GameConfig.CounterWindowSeconds;
            _action       = PlayerAction.Recovering;
            _actionTimer  = GameConfig.CounterWindowSeconds + GameConfig.CounterWhiffRecoverSeconds;
            Raise(new DuelEvent(DuelEventType.CounterOpened));
            return true;
        }

        public bool Ability()
        {
            if (Outcome != DuelOutcome.Ongoing || _action != PlayerAction.Ready || _blocking) return false;
            if (Energy < GameConfig.AbilityEnergyCost) return false;

            NoteAttackAttempt();
            bool wasFull = Energy >= GameConfig.EnergyMax;
            Energy -= GameConfig.AbilityEnergyCost;
            bool endedLow = Energy / GameConfig.EnergyMax <= GameConfig.EnergyLowThreshold;

            if (wasFull)       _emit(new AbilityUsedFullEnergyEvent());
            else if (endedLow) _emit(new AbilityUsedLowEnergyEvent());

            int target = FrontIndex;
            float damage = GameConfig.AbilityDamage * ElementalMultiplier(_setup.PlayerElement, Front.Definition.Element);
            BeginRecovery(GameConfig.AbilityRecoverSeconds);
            float dealt = DamageEnemy(target, damage);
            Raise(new DuelEvent(DuelEventType.PlayerAbilityHit, target, amount: dealt));
            return true;
        }

        // ── Simulation ────────────────────────────────────────────────────────

        public void Tick(float dt)
        {
            if (Outcome != DuelOutcome.Ongoing || dt <= 0f) return;

            // Advance from one enemy state change to the next, so each strike meets the player's
            // block, counter and dodge as they stand at its impact, whatever the frame rate.
            float remaining = dt;
            while (remaining > 0f && Outcome == DuelOutcome.Ongoing)
            {
                float step = Math.Min(remaining, Math.Max(NextEnemyChangeIn(), GameConfig.DuelMinSubstepSeconds));
                Time      += step;
                remaining -= step;
                TickPlayer(step);

                for (int i = 0; i < _enemies.Count && Outcome == DuelOutcome.Ongoing; i++)
                    TickEnemy(i, step);
            }
        }

        private float NextEnemyChangeIn()
        {
            float next = float.PositiveInfinity;
            foreach (DuelEnemy enemy in _enemies)
                if (!enemy.IsDead) next = Math.Min(next, enemy.StateTimer);
            return next;
        }

        private void TickPlayer(float dt)
        {
            switch (_action)
            {
                case PlayerAction.Charging:
                    _actionTimer += dt;
                    break;

                case PlayerAction.Recovering:
                case PlayerAction.HitStun:
                    _actionTimer -= dt;
                    if (_actionTimer <= 0f)
                    {
                        _action     = PlayerAction.Ready;
                        _readySince = Time + _actionTimer;
                    }
                    break;
            }

            if (_counterArmed && Time > _counterUntil) _counterArmed = false;
            RefreshBlock();
        }

        private void TickEnemy(int index, float dt)
        {
            DuelEnemy enemy = _enemies[index];
            if (enemy.IsDead) return;

            enemy.StateTimer -= dt;
            if (enemy.StateTimer > 0f) return;

            // The state ended part-way through the step; the next one starts at that instant.
            float overshoot = enemy.StateTimer;

            switch (enemy.State)
            {
                case EnemyState.Idle:
                    enemy.Pattern     = enemy.Patterns[_rng.Next(enemy.Patterns.Count)];
                    enemy.StrikeIndex = 0;
                    BeginTelegraph(index);
                    break;

                case EnemyState.Telegraph:
                    // Impact happened part-way through this step; resolve against that instant.
                    ResolveStrike(index, Time + enemy.StateTimer);
                    if (enemy.State != EnemyState.Telegraph || Outcome != DuelOutcome.Ongoing) break;

                    enemy.StrikeIndex++;
                    if (enemy.StrikeIndex < enemy.Pattern.Strikes.Length) BeginTelegraph(index);
                    else SetState(enemy, EnemyState.Recover, GameConfig.EnemyStrikeRecoverSeconds);
                    break;

                case EnemyState.Staggered:
                    enemy.StaggerImmuneUntil = Time + GameConfig.StaggerImmunitySeconds;
                    SetState(enemy, EnemyState.Idle, GapFor(enemy));
                    break;

                case EnemyState.Recover:
                case EnemyState.Stunned:
                    SetState(enemy, EnemyState.Idle, GapFor(enemy));
                    break;
            }

            if (!enemy.IsDead && Outcome == DuelOutcome.Ongoing) enemy.StateTimer += overshoot;
        }

        private void BeginTelegraph(int index)
        {
            DuelEnemy enemy = _enemies[index];
            Strike strike   = enemy.Pattern.Strikes[enemy.StrikeIndex];

            enemy.CurrentStrike   = strike;
            enemy.TelegraphLength = strike.TelegraphSeconds;
            SetState(enemy, EnemyState.Telegraph, strike.TelegraphSeconds);
            Raise(new DuelEvent(DuelEventType.TelegraphStarted, index, strike.Side,
                                strike.TelegraphSeconds, strike.Unblockable));
        }

        // ── Enemy strike resolution ───────────────────────────────────────────

        private void ResolveStrike(int index, float impactTime)
        {
            DuelEnemy enemy = _enemies[index];
            Strike strike   = enemy.CurrentStrike;

            float sinceDodge = impactTime - _dodgeStart;
            if (sinceDodge >= 0f && sinceDodge <= GameConfig.DodgeDurationSeconds)
            {
                bool away = (strike.Side == StrikeSide.Left  && _dodgeSide == StrikeSide.Right)
                         || (strike.Side == StrikeSide.Right && _dodgeSide == StrikeSide.Left);
                if (away || sinceDodge <= InvincibilitySeconds)
                {
                    Raise(new DuelEvent(DuelEventType.StrikeDodged, index, strike.Side));
                    return;
                }
            }

            if (!strike.Unblockable && _counterArmed && impactTime <= _counterUntil)
            {
                _counterArmed = false;
                _action       = PlayerAction.Ready;
                _actionTimer  = 0f;
                _readySince   = impactTime;
                GainEnergy(GameConfig.EnergyGainCounter);
                _emit(new CounterLandedEvent());
                Raise(new DuelEvent(DuelEventType.StrikeCountered, index, strike.Side));
                Stun(index);
                DamageEnemy(index, GameConfig.CounterDamage);
                return;
            }

            float damage = enemy.Definition.BaseAttack * strike.DamageMultiplier
                         * (1f + enemy.Phase * GameConfig.BossPhaseDamageBonus);

            if (!strike.Unblockable && _blocking && impactTime >= _blockStart)
            {
                if (impactTime - _blockStart <= GameConfig.PerfectBlockWindow)
                {
                    GainEnergy(GameConfig.EnergyGainPerfectBlock);
                    _emit(new PerfectBlockEvent());
                    Raise(new DuelEvent(DuelEventType.StrikePerfectBlocked, index, strike.Side));
                    Stun(index);
                    return;
                }

                float reduction = strike.Projectile                       ? GameConfig.ProjectileBlockReduction
                                : _setup.PlayerElement == Element.Earth    ? GameConfig.EarthBlockReduction
                                : GameConfig.BaseBlockDamageReduction;
                damage *= 1f - reduction;
                GainEnergy(GameConfig.EnergyGainBlock);
                _emit(new BlockUsedEvent());
                _armourCombo = 0;
                Raise(new DuelEvent(DuelEventType.StrikeBlocked, index, strike.Side, damage));
                DamagePlayer(damage, index);
                return;
            }

            if (_setup.PlayerElement == Element.Fire) damage *= 1f + GameConfig.FireDamageTakenPenalty;

            // COMBAT_SYSTEM.md, Last Stand: an unblockable strike is massive but never the killing blow.
            if (strike.Unblockable) damage = Math.Min(damage, Math.Max(0f, PlayerHp - GameConfig.UnblockableSurvivalHp));

            _unblockedHitsTaken++;
            _armourCombo  = 0;
            _counterArmed = false;
            _action       = PlayerAction.HitStun;     // a clean hit interrupts a charge
            _actionTimer  = GameConfig.PlayerHitStunSeconds;
            RefreshBlock();
            GainEnergy(GameConfig.EnergyGainDamageTaken);
            _emit(new HitTakenNoDodgeEvent());
            Raise(new DuelEvent(DuelEventType.StrikeHitPlayer, index, strike.Side, damage));
            DamagePlayer(damage, index);
        }

        private void DamagePlayer(float damage, int attackerIndex)
        {
            PlayerHp = Math.Max(0f, PlayerHp - damage);
            if (PlayerHp > 0f) return;

            DuelEnemy killer = _enemies[attackerIndex];
            _setup.PriorDeathsByEnemyId.TryGetValue(killer.Definition.Id, out int priorDeaths);

            int   living      = 0;
            float maxFraction = 0f;
            foreach (DuelEnemy enemy in _enemies)
            {
                if (!enemy.IsDead) living++;
                maxFraction = Math.Max(maxFraction, enemy.DamageTaken / enemy.Definition.MaxHealth);
            }

            PlayerDeathType type = DeathClassifier.Classify(new DeathContext(
                inCombat: true,
                secondsSinceCombatStart: Time,
                priorDeathsToThisEnemy: priorDeaths,
                attackedWhileLowHp: _attackedWhileLowHp,
                unblockedHitsTaken: _unblockedHitsTaken,
                dodgedThisFight: _dodgedThisFight,
                awareEnemyCount: living,
                maxDamageFractionDealt: maxFraction));

            _emit(DeathEventFor(type));

            Outcome            = DuelOutcome.Lost;
            _result.Outcome    = DuelOutcome.Lost;
            _result.DeathType  = type;
            _result.KilledById = killer.Definition.Id;
            _result.PlayerHp   = 0f;
            Raise(new DuelEvent(DuelEventType.PlayerDied, attackerIndex));
        }

        private static BehaviorEvent DeathEventFor(PlayerDeathType type) => type switch
        {
            PlayerDeathType.Ambush      => new DeathAmbushEvent(),
            PlayerDeathType.PatternFail => new DeathPatternFailEvent(),
            PlayerDeathType.Sacrifice   => new DeathSacrificeEvent(),
            PlayerDeathType.Reckless    => new DeathRecklessEvent(),
            _                           => new DeathOverwhelmedEvent(),
        };

        // ── Player attacks ────────────────────────────────────────────────────

        private void LightAttack()
        {
            int target   = FrontIndex;
            float damage = GameConfig.LightAttackDamage;
            if (_setup.PlayerElement == Element.Fire) damage *= 1f + GameConfig.FireLightDamageBonus;

            BeginRecovery(GameConfig.LightRecoverSeconds);
            GainEnergy(GameConfig.EnergyGainLightHit);
            _emit(new LightAttackLandedEvent());
            float dealt = DamageEnemy(target, damage);
            Raise(new DuelEvent(DuelEventType.PlayerLightHit, target, amount: dealt));
        }

        private void HeavyAttack()
        {
            int target = FrontIndex;

            BeginRecovery(GameConfig.HeavyRecoverSeconds);
            GainEnergy(GameConfig.EnergyGainHeavyHit);
            _emit(new HeavyAttackLandedEvent());
            Stagger(target);
            float dealt = DamageEnemy(target, GameConfig.HeavyAttackDamage);
            Raise(new DuelEvent(DuelEventType.PlayerHeavyHit, target, amount: dealt));
        }

        /// <summary>Applies damage after Ash Armour. Returns the amount actually dealt.</summary>
        private float DamageEnemy(int index, float damage)
        {
            DuelEnemy enemy = _enemies[index];
            if (enemy.IsDead) return 0f;

            if (enemy.ArmourActive)
            {
                damage *= 1f - GameConfig.AshArmourReduction;
                _armourCombo++;
                if (_armourCombo >= GameConfig.AshArmourHitsToBreak)
                {
                    enemy.ArmourActive = false;
                    Raise(new DuelEvent(DuelEventType.ArmourBroken, index));
                }
            }

            damage             = Math.Min(damage, enemy.Hp);
            enemy.Hp          -= damage;
            enemy.DamageTaken += damage;

            if (enemy.Hp <= 0f) Kill(index);
            else                UpdatePhase(index);
            return damage;
        }

        private void Kill(int index)
        {
            DuelEnemy enemy = _enemies[index];
            enemy.State = EnemyState.Dead;
            _result.KilledEnemyIds.Add(enemy.Definition.Id);

            if (enemy.Definition.IsBoss)
                _emit(new BossKilledEvent { BossId = enemy.Definition.Id });
            Raise(new DuelEvent(DuelEventType.EnemyDied, index));

            int next = -1;
            for (int i = 0; i < _enemies.Count; i++)
                if (!_enemies[i].IsDead) { next = i; break; }

            if (next >= 0)
            {
                if (next != FrontIndex)
                {
                    FrontIndex = next;
                    Raise(new DuelEvent(DuelEventType.FrontChanged, next));
                }
                return;
            }

            if (!_dodgedThisFight) _emit(new CombatCompletedNoDodgeEvent());

            Outcome          = DuelOutcome.Won;
            _result.Outcome  = DuelOutcome.Won;
            _result.PlayerHp = PlayerHp;
            Raise(new DuelEvent(DuelEventType.Won));
        }

        private void UpdatePhase(int index)
        {
            DuelEnemy enemy = _enemies[index];
            EnemyPhase[] phases = enemy.Definition.Phases;
            if (phases.Length == 0) return;

            int phase = 0;
            for (int i = 0; i < phases.Length; i++)
                if (enemy.HpFraction <= phases[i].HealthThreshold) phase = i;

            if (phase == enemy.Phase) return;

            enemy.Phase = phase;
            if (enemy.ArmourActive)
            {
                enemy.ArmourActive = false;     // Ash Armour never survives past the first phase
                Raise(new DuelEvent(DuelEventType.ArmourBroken, index));
            }
            ApplyPhaseBehaviours(enemy);
            Raise(new DuelEvent(DuelEventType.PhaseChanged, index, amount: phase));
        }

        private static void ApplyPhaseBehaviours(DuelEnemy enemy)
        {
            EnemyDefinition definition = enemy.Definition;
            string[] behaviours = definition.Phases.Length > 0
                ? definition.Phases[enemy.Phase].Behaviours
                : definition.Behaviours;

            enemy.Patterns  = AttackLibrary.PatternsFor(behaviours);
            // SLICE_DESIGN.md: the Emberlord's enrage window is not in the slice, even though
            // its last phase lists Berserk.
            enemy.CanEnrage = !definition.IsBoss && AttackLibrary.HasEnrage(behaviours);
        }

        // ── Hit states ────────────────────────────────────────────────────────

        private void Stagger(int index)
        {
            DuelEnemy enemy = _enemies[index];
            if (enemy.IsDead || enemy.State == EnemyState.Stunned || enemy.State == EnemyState.Staggered) return;
            if (Time < enemy.StaggerImmuneUntil) return;

            SetState(enemy, EnemyState.Staggered, GameConfig.StaggerSeconds);
            Raise(new DuelEvent(DuelEventType.EnemyStaggered, index));
        }

        private void Stun(int index)
        {
            DuelEnemy enemy = _enemies[index];
            if (enemy.IsDead) return;

            SetState(enemy, EnemyState.Stunned, GameConfig.StunSeconds);
            Raise(new DuelEvent(DuelEventType.EnemyStunned, index));
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private static void SetState(DuelEnemy enemy, EnemyState state, float seconds)
        {
            enemy.State      = state;
            enemy.StateTimer = seconds;
        }

        /// <summary>Seconds an enemy waits between patterns; faster and later-phase enemies wait less.</summary>
        private static float GapFor(DuelEnemy enemy)
        {
            float speed = enemy.Definition.MoveSpeed * (1f + enemy.Phase * GameConfig.BossPhaseSpeedBonus);
            float gap   = GameConfig.EnemyAttackGapSeconds * (GameConfig.EnemyReferenceMoveSpeed / speed);

            if (enemy.CanEnrage && enemy.HpFraction <= GameConfig.EnrageHpFraction)
                gap *= GameConfig.EnrageGapMultiplier;
            return gap;
        }

        private static float ElementalMultiplier(Element attacker, Element defender)
        {
            if (attacker == defender) return 1f + GameConfig.ElementalResistanceMod;
            if (ElementExtensions.AreOpposites(attacker, defender)) return 1f + GameConfig.ElementalWeaknessMod;
            return 1f;
        }

        private void BeginRecovery(float seconds)
        {
            _action      = PlayerAction.Recovering;
            _actionTimer = seconds;
        }

        private void NoteAttackAttempt()
        {
            if (PlayerHp / PlayerMaxHp < GameConfig.SacrificeHpThreshold) _attackedWhileLowHp = true;
        }

        private void GainEnergy(float amount)
            => Energy = Math.Min(GameConfig.EnergyMax, Energy + amount);

        /// <summary>
        /// Block only counts while the player is free to act; the perfect window starts when it
        /// engages: the latest of the hold, the end of the recovery and the end of the dodge.
        /// </summary>
        private void RefreshBlock()
        {
            bool now = _blockHeld && _action == PlayerAction.Ready && !IsDodging
                       && Outcome == DuelOutcome.Ongoing;
            if (now && !_blocking)
                _blockStart = Math.Max(_blockHeldSince,
                              Math.Max(_readySince, _dodgeStart + GameConfig.DodgeDurationSeconds));
            _blocking = now;
        }

        private void Raise(DuelEvent evt) => OnEvent?.Invoke(evt);
    }
}
