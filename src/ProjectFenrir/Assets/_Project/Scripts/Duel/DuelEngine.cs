using System;
using System.Collections.Generic;
using Fenrir.Combat;
using Fenrir.Config;
using Fenrir.Entities.Player;
using Fenrir.Traits;

namespace Fenrir.Duel
{
    /// <summary>
    /// The duel's rules (COMBAT_MODEL.md). The enemy attacks in strings of blows; the player meets
    /// each by stepping out of its path, guarding or parrying, and may attack at any moment. Good
    /// defence and pressure wear the enemy's guard down; breaking it gives the long opening.
    /// Advances in fixed or variable steps via Tick, takes player intents as method calls (an
    /// intent made while the player cannot act is kept briefly and happens at the first possible
    /// instant), and reports what happened through OnEvent in enough detail to animate both
    /// fighters. Trait signals leave through the emit sink so the engine never touches the bus.
    ///
    /// Has no UnityEngine dependency: every rule here is unit-tested without the Editor.
    /// </summary>
    public sealed partial class DuelEngine
    {
        private enum PlayerAction { Ready, Charging, Recovering, HitStun }

        private const float Never = float.NegativeInfinity;
        /// <summary>Slot reported for the ultimate in SpellCast and PlayerSpellHit.</summary>
        public const int UltimateSlot = -1;
        // Pattern tokens: a jab, or a slash by direction.
        private const int JabToken = -1;
        private const int NoDirection = -1;

        private enum Intent { None, Jab, Slash, Evade, Spell, Charge, Conjure }

        private readonly Action<BehaviorEvent> _emit;
        private readonly Random _rng;
        private readonly DuelSetup _setup;
        private readonly FormTraits _form;
        private readonly List<DuelEnemy> _enemies = new();
        private readonly DuelResult _result = new();
        private readonly float _slashDamage;

        private PlayerAction _action = PlayerAction.Ready;
        private float _actionTimer;          // Charging: elapsed. Recovering / HitStun: remaining.
        private bool  _blockHeld;
        private bool  _blocking;
        private float _blockStart = Never;
        private float _blockHeldSince = Never;
        private float _readySince = Never;
        private float _dodgeStart = Never;
        private Evasion _evasion;
        private float _dodgeReadyAt;
        private float _committedUntil = Never;

        // The one input kept while the player cannot act; a newer one replaces it.
        private Intent _buffered = Intent.None;
        private int    _bufferedArg;
        private float  _bufferedAt;

        private readonly List<AnswerKind> _answers = new();
        private int _blowDirection = NoDirection;   // direction of the attack being resolved, for KillingBlow

        private bool  _parryArmed;
        private float _parryTime = Never;
        private SlashDirection _parryDirection;

        // Spell effects on the player.
        private float _hasteUntil = Never;
        private float _hasteFraction;
        private int   _shieldHits;
        private float _shieldReduction;
        private int   _reflectHits;
        private float _reflectAmount;
        private float _evadeUntil = Never;
        private int   _empowerHits;
        private float _empowerBonus;
        private float _healLeft;
        private float _healRate;
        private float _healedSinceEvent;
        private float _openingBonus;

        private bool _dodgedThisFight;
        private int  _lightLanded;
        private int  _heavyLanded;
        private bool _attackedWhileLowHp;
        private int  _unblockedHitsTaken;

        public event Action<DuelEvent> OnEvent;
        /// <summary>Raised after every sub-step of Tick, for tools that measure a fight as it runs.</summary>
        public event Action OnTick;

        public IReadOnlyList<DuelEnemy> Enemies => _enemies;
        public int         FrontIndex  { get; private set; }
        public DuelEnemy   Front       => FrontIndex >= 0 ? _enemies[FrontIndex] : null;
        public DuelOutcome Outcome     { get; private set; } = DuelOutcome.Ongoing;
        public DuelResult  Result      => _result;
        public Element     PlayerElement => _setup.PlayerElement;
        public int         PlayerLevel => _setup.PlayerLevel;
        public string      PlayerForm  => _setup.PlayerForm ?? "";
        public float       Time        { get; private set; }
        public float       PlayerHp    { get; private set; }
        public float       PlayerMaxHp => _setup.PlayerMaxHp;
        public float       Energy      { get; private set; }
        /// <summary>Damage of one slash for this player's level, before passives and patterns.</summary>
        public float       SlashDamage => _slashDamage;

        /// <summary>Free to jab, slash, charge or cast: not recovering, reeling, charging or blocking.</summary>
        public bool  CanAct         => Outcome == DuelOutcome.Ongoing && _action == PlayerAction.Ready && !_blocking;
        public bool  IsBlocking     => _blocking;
        public bool  IsCharging     => _action == PlayerAction.Charging;
        public bool  IsChargeReady  => IsCharging && _actionTimer >= GameConfig.HeavyAttackChargeSeconds;
        public float ChargeProgress => IsCharging
            ? Math.Min(1f, _actionTimer / GameConfig.HeavyAttackChargeSeconds) : 0f;
        /// <summary>In an evasion. For a caster that is the whole of it, the rise included.</summary>
        public bool  IsDodging      => IsCaster ? Time < _riseEnd - Epsilon : Time - _dodgeStart <= GameConfig.DodgeDurationSeconds;
        public bool  CanDodge       => Outcome == DuelOutcome.Ongoing && Time >= _dodgeReadyAt && !(IsCaster && IsDodging)
                                       && _action != PlayerAction.HitStun && !Committed && !HandsCommitted;
        /// <summary>Reeling from a hit or from having an attack knocked away.</summary>
        public bool  IsReeling      => _action == PlayerAction.HitStun;
        /// <summary>The way the player last moved out of a blow's path; meaningful while <see cref="IsDodging"/>.</summary>
        public Evasion LastEvasion  => _evasion;
        /// <summary>An input is waiting for the first instant it can happen.</summary>
        public bool  HasBufferedInput => _buffered != Intent.None;

        private bool Committed => _action == PlayerAction.Recovering && Time < _committedUntil;

        // Spell effects the screen may show.
        public bool  IsHasted             => Time < _hasteUntil;
        public bool  IsEvading            => Time <= _evadeUntil;
        public int   ShieldHitsLeft       => _shieldHits;
        public int   ReflectHitsLeft      => _reflectHits;
        public int   EmpoweredSlashesLeft => _empowerHits;
        public bool  NextOpeningExtended  => _openingBonus > 0f;

        // ── Spells ────────────────────────────────────────────────────────────

        public int  SpellCount => _setup.Spells.Count;
        public SpellDefinition SpellAt(int slot)
            => slot >= 0 && slot < _setup.Spells.Count ? _setup.Spells[slot] : null;
        public bool IsSpellUnlocked(int slot)
            => SpellAt(slot) is SpellDefinition spell && PlayerLevel >= spell.UnlockLevel;
        public bool CanCastSpell(int slot)
            => !IsCaster && IsSpellUnlocked(slot) && CanAct && Energy >= _setup.Spells[slot].Cost;

        public SpellDefinition Ultimate => _setup.Ultimate;
        /// <summary>The ultimate exists once the player has a form.</summary>
        public bool HasUltimate     => _setup.Ultimate != null && PlayerForm.Length > 0;
        public bool CanCastUltimate => !IsCaster && HasUltimate && CanAct && Energy >= _setup.Ultimate.Cost;

        private float EvasionSeconds => GameConfig.DodgeDurationSeconds
            + (_setup.PlayerElement == Element.Air && !_form.LosesAirDodgeWindow ? GameConfig.AirDodgeExtraSeconds : 0f);

        public DuelEngine(DuelSetup setup, Action<BehaviorEvent> emit)
        {
            if (setup.Enemies.Count == 0) throw new ArgumentException("A duel needs at least one enemy.");

            _setup       = setup;
            _form        = FormTraits.For(setup.PlayerForm);
            _emit        = emit ?? (_ => { });
            _rng         = new Random(setup.Seed);
            _slashDamage = PlayerBuild.SlashDamage(setup.PlayerLevel);
            PlayerHp     = Math.Min(setup.PlayerHp, setup.PlayerMaxHp);

            int count = setup.Enemies.Count;
            for (int i = 0; i < count; i++)
            {
                EnemyDefinition definition = setup.Enemies[i];
                int level = i < setup.EnemyLevels.Count && setup.EnemyLevels[i] > 0
                    ? setup.EnemyLevels[i] : definition.Level;
                EnemyRank rank = (i < setup.EnemyRanks.Count ? setup.EnemyRanks[i] : null)
                                 ?? DifficultyScale.DefaultRank(definition, count);
                int matchup = DifficultyScale.Matchup(definition, setup.PlayerElement, setup.StrongAgainst, setup.WeakAgainst);
                int rating  = DifficultyScale.Rating(level, setup.PlayerLevel, rank, matchup);

                var enemy = new DuelEnemy(definition, level, rank, matchup, rating);
                if (setup.ScaleToBuild)
                {
                    enemy.MaxHp          = DifficultyScale.EnemyMaxHp(definition, rating, setup.PlayerLevel);
                    enemy.Hp             = enemy.MaxHp;
                    enemy.StrikeUnit     = DifficultyScale.StrikeUnit(definition, rating, setup.PlayerMaxHp);
                    enemy.WindupScale    = DifficultyScale.WindupScale(rating) / definition.TempoFactor * setup.EnemySlowness;
                    enemy.MaxChain       = DifficultyScale.LongestChain(rating);
                    enemy.DelayedStrikes = DifficultyScale.HasDelayedStrikes(rating);
                }
                else
                {
                    enemy.StrikeUnit = definition.BaseAttack;
                }

                enemy.ArmourActive = definition.IsBoss;
                enemy.UsesStrings  = definition.Strings.Length > 0;
                ApplyPhaseBehaviours(enemy);
                enemy.StateTimer = GapFor(enemy) + i * GameConfig.PackAttackOffsetSeconds;
                _enemies.Add(enemy);
            }
            BeginCasting();
        }

        // ── Player intents ────────────────────────────────────────────────────

        /// <summary>Tap. True if it happened or is kept for the first instant it can.</summary>
        public bool Jab()
        {
            if (Outcome != DuelOutcome.Ongoing) return false;
            if (!CanAct) return Buffer(Intent.Jab, 0);
            NoteAttackAttempt();
            LightAttack(PlayerAttack.Jab, SlashDirection.Left);
            return true;
        }

        /// <summary>
        /// Swipe: an attack, and the parry of a blow it is thrown against. True if it happened or is
        /// kept for the first instant it can.
        /// </summary>
        public bool Slash(SlashDirection direction)
        {
            if (Outcome != DuelOutcome.Ongoing) return false;
            if (!CanAct) return Buffer(Intent.Slash, (int)direction);
            NoteAttackAttempt();
            _parryArmed     = true;
            _parryTime      = Time;
            _parryDirection = direction;
            LightAttack(PlayerAttack.Slash, direction);
            return true;
        }

        /// <summary>
        /// Finger down / key down: starts charging a heavy attack, now or, while it stays down, as
        /// soon as the player is free.
        /// </summary>
        public void AttackPress()
        {
            if (Outcome != DuelOutcome.Ongoing || _action == PlayerAction.Charging) return;
            if (!CanAct) { Buffer(Intent.Charge, 0); return; }

            _action      = PlayerAction.Charging;
            _actionTimer = 0f;
            NoteAttackAttempt();
            Raise(new DuelEvent(DuelEventType.ChargeStarted));
        }

        /// <summary>Releases the charge: a heavy attack if it was ready, otherwise nothing.</summary>
        public void AttackRelease()
        {
            DropKeptCharge();
            if (Outcome != DuelOutcome.Ongoing || _action != PlayerAction.Charging) return;

            if (_actionTimer >= GameConfig.HeavyAttackChargeSeconds) HeavyAttack();
            else                                                    AttackCancel();
        }

        /// <summary>Drops a charge without attacking: the touch turned out to be a swipe, not a press.</summary>
        public void AttackCancel()
        {
            DropKeptCharge();
            if (_action != PlayerAction.Charging) return;

            _action      = PlayerAction.Ready;
            _actionTimer = 0f;
            _readySince  = Time;
        }

        private void DropKeptCharge()
        {
            if (_buffered == Intent.Charge) _buffered = Intent.None;
        }

        /// <summary>Sidestep to that side. Kept for callers that only know left and right.</summary>
        public bool Dodge(StrikeSide side)
            => side != StrikeSide.Left && side != StrikeSide.Right ? false
             : Evade(side == StrikeSide.Left ? Evasion.Left : Evasion.Right);

        /// <summary>
        /// Sidestep, duck or step back. Cuts short a charge or an attack's recovery once its first
        /// moment has passed. True if it happened or is kept for the first instant it can.
        /// </summary>
        public bool Evade(Evasion evasion)
        {
            if (Outcome != DuelOutcome.Ongoing) return false;
            if (!CanDodge) return Buffer(Intent.Evade, (int)evasion);

            _buffered     = Intent.None;
            _action       = PlayerAction.Ready;
            _actionTimer  = 0f;
            _readySince   = Time;
            _parryArmed   = false;
            _dodgeStart   = Time;
            _evasion      = evasion;
            _dodgeReadyAt = Time + _form.DodgeRepeatSeconds;
            BeginWeightedEvasion();
            _dodgedThisFight = true;
            // A sidestep or a duck carries one gathered spell with it; a step back drops everything.
            _caster?.Withdraw(keepGathered: evasion != Evasion.Back);
            RefreshBlock();

            // Giving ground lets the enemy gather itself.
            DuelEnemy front = Front;
            if (evasion == Evasion.Back && front != null && !front.IsOpen)
                front.Guard = Math.Min(GameConfig.EnemyGuardMax, front.Guard + GameConfig.StepBackGuardReturn);

            if (!_form.DodgeGivesNoEnergy)
                GainEnergy(_setup.PlayerElement == Element.Water
                    ? GameConfig.WaterDodgeEnergyGain
                    : GameConfig.EnergyGainDodge);
            StrikeSide side = evasion == Evasion.Left ? StrikeSide.Left
                            : evasion == Evasion.Right ? StrikeSide.Right : StrikeSide.Center;
            Raise(new DuelEvent(DuelEventType.PlayerDodged, side: side, detail: (int)evasion));
            return true;
        }

        public void SetBlock(bool held)
        {
            if (held && !_blockHeld)
            {
                _blockHeldSince = Time;
                // The guard is the newer wish; an attack kept from before must not follow it.
                if (_buffered != Intent.Evade) _buffered = Intent.None;
                // Only a guard raised by a fresh press of free hands can be perfect.
                _guardFresh = _caster == null || _caster.Withdraw();
            }
            _blockHeld = held;
            RefreshBlock();
            if (!held) FlushBuffer();
        }

        // ── Kept input ────────────────────────────────────────────────────────

        private bool Buffer(Intent intent, int arg)
        {
            _buffered    = intent;
            _bufferedArg = arg;
            _bufferedAt  = Time;
            return true;
        }

        /// <summary>Lets the kept input happen if it now can; drops it once it is too old.</summary>
        private void FlushBuffer()
        {
            if (_buffered == Intent.None || Outcome != DuelOutcome.Ongoing) return;
            if (IsCaster && FlushCast()) return;
            // A step asked for while the weapon is being drawn waits for the hands, however long that takes.
            if (_buffered == Intent.Evade && _caster != null && _caster.Conjuring) _bufferedAt = Time;
            // So does one asked for in an evasion's rise: it happens when the rise ends.
            if (_buffered == Intent.Evade && IsCaster && Phase == EvasionPhase.Rise) _bufferedAt = Time;
            // A charge is dropped by letting go, not by age: the button is still down.
            if (_buffered != Intent.Charge && Time - _bufferedAt > GameConfig.InputBufferSeconds) { _buffered = Intent.None; return; }

            Intent intent = _buffered;
            int arg = _bufferedArg;
            switch (intent)
            {
                case Intent.Evade:
                    if (!CanDodge) return;
                    _buffered = Intent.None;
                    Evade((Evasion)arg);
                    break;
                case Intent.Jab:
                    if (!CanAct) return;
                    _buffered = Intent.None;
                    Jab();
                    break;
                case Intent.Slash:
                    if (!CanAct) return;
                    _buffered = Intent.None;
                    Slash((SlashDirection)arg);
                    break;
                case Intent.Charge:
                    if (!CanAct) return;
                    _buffered = Intent.None;
                    AttackPress();
                    break;
                case Intent.Spell:
                    if (!CanAct) return;
                    _buffered = Intent.None;
                    if (arg == UltimateSlot) { if (CanCastUltimate) Cast(_setup.Ultimate, UltimateSlot); }
                    else if (CanCastSpell(arg)) Cast(_setup.Spells[arg], arg);
                    break;
            }
        }

        /// <summary>Casts the spell in slot 0-2 (keys 1-3). Refused if locked, unaffordable or not free to act.</summary>
        /// <remarks>A caster's spells leave the hands (HandPress and its like); this instant cast is closed to it.</remarks>
        public bool CastSpell(int slot)
        {
            if (IsCaster) return false;
            if (!CanCastSpell(slot))
            {
                // Affordable but busy: kept, like any other input.
                bool busy = Outcome == DuelOutcome.Ongoing && !CanAct && !_blocking
                            && IsSpellUnlocked(slot) && Energy >= _setup.Spells[slot].Cost;
                return busy && Buffer(Intent.Spell, slot);
            }
            Cast(_setup.Spells[slot], slot);
            return true;
        }

        public bool CastUltimate()
        {
            if (IsCaster) return false;
            if (!CanCastUltimate)
            {
                bool busy = Outcome == DuelOutcome.Ongoing && !CanAct && !_blocking
                            && HasUltimate && Energy >= _setup.Ultimate.Cost;
                return busy && Buffer(Intent.Spell, UltimateSlot);
            }
            Cast(_setup.Ultimate, UltimateSlot);
            return true;
        }

        // ── Simulation ────────────────────────────────────────────────────────

        public void Tick(float dt)
        {
            if (Outcome != DuelOutcome.Ongoing || dt <= 0f) return;

            // Advance from one enemy state change to the next, so each strike meets the player's
            // block, parry and dodge as they stand at its impact, whatever the frame rate.
            float remaining = dt;
            while (remaining > 0f && Outcome == DuelOutcome.Ongoing)
            {
                float step = Math.Min(remaining, Math.Max(Math.Min(NextEnemyChangeIn(), NextPlayerChangeIn()),
                                                           GameConfig.DuelMinSubstepSeconds));
                Time      += step;
                remaining -= step;
                // Every clock moves before anyone acts: a kept input that happens now must see how
                // near the blow is now, not where it stood when the step began.
                TickTemper(step);
                foreach (DuelEnemy enemy in _enemies) AdvanceEnemy(enemy, step);
                TickPlayer(step);

                for (int i = 0; i < _enemies.Count && Outcome == DuelOutcome.Ongoing; i++)
                    TickEnemy(i);
                OnTick?.Invoke();
            }
        }

        private float NextEnemyChangeIn()
        {
            float next = float.PositiveInfinity;
            foreach (DuelEnemy enemy in _enemies)
                if (!enemy.IsDead) next = Math.Min(next, enemy.StateTimer);
            return next;
        }

        /// <summary>Seconds until the player is next free to do something they could not, so a kept input lands on that instant.</summary>
        private float NextPlayerChangeIn()
        {
            // Freed by something other than a timer (a parry, a dropped charge): it happens at once.
            // A caster's kept casts wait for a hand, not for the player: NextCastChangeIn knows when.
            if (_buffered == Intent.Evade ? CanDodge : _buffered != Intent.None && CanAct && !(IsCaster && KeptForHands)) return 0f;

            float next = float.PositiveInfinity;
            if ((_action == PlayerAction.Recovering || _action == PlayerAction.HitStun) && _actionTimer > 0f)
                next = _actionTimer;
            if (_committedUntil > Time) next = Math.Min(next, _committedUntil - Time);
            if (_buffered == Intent.Evade && _dodgeReadyAt > Time) next = Math.Min(next, _dodgeReadyAt - Time);
            // A guard held through an evasion engages as it ends, and its perfect window starts there.
            if (_blockHeld && IsDodging) next = Math.Min(next, EvasionEndsAt - Time);
            next = Math.Min(next, NextEvasionPhaseIn());
            if (IsCaster) next = Math.Min(next, NextCastChangeIn());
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

            if (_healLeft > 0f)
            {
                float heal = Math.Min(_healLeft, _healRate * dt);
                _healLeft -= heal;
                heal = Healable(heal);
                float before = PlayerHp;
                PlayerHp   = Math.Min(PlayerMaxHp, PlayerHp + heal);
                _healedSinceEvent += PlayerHp - before;

                // Batched so the screen gets a few pulses per heal, not one per sub-step.
                bool finished = _healLeft <= 0f;
                if (_healedSinceEvent >= GameConfig.HealEventFraction * PlayerMaxHp || (finished && _healedSinceEvent > 0f))
                {
                    Raise(new DuelEvent(DuelEventType.PlayerHealed, amount: _healedSinceEvent));
                    _healedSinceEvent = 0f;
                }
            }
            TickEvasion();
            RefreshBlock();
            TickCasting(dt);
            FlushBuffer();
            BeginWantedDraw();
        }

        private void AdvanceEnemy(DuelEnemy enemy, float dt)
        {
            if (enemy.IsDead) return;

            // Left alone, the guard comes back; the more hurt the enemy, the more slowly.
            float recovering = Math.Min(dt, Time - enemy.GuardWornAt - GameConfig.GuardRecoverDelaySeconds);
            if (!enemy.IsOpen && enemy.Guard < enemy.GuardCeiling && recovering > 0f)
            {
                float share = GameConfig.GuardRecoverMinShare + (1f - GameConfig.GuardRecoverMinShare) * enemy.HpFraction;
                enemy.Guard = Math.Min(enemy.GuardCeiling, enemy.Guard + GameConfig.GuardRecoverPerSecond * share * recovering);
            }

            enemy.StateTimer -= dt;
            if (IsCaster) AdvanceCasterEnemy(enemy, dt);
        }

        private void TickEnemy(int index)
        {
            DuelEnemy enemy = _enemies[index];
            if (enemy.IsDead || enemy.StateTimer > 0f) return;

            // The state ended part-way through the step; the next one starts at that instant.
            float overshoot = enemy.StateTimer;

            switch (enemy.State)
            {
                case EnemyState.Idle:
                    StartChain(index);
                    break;

                case EnemyState.Telegraph:
                    // Impact happened part-way through this step; resolve against that instant.
                    ResolveStrike(index, Time + enemy.StateTimer);
                    if (enemy.State != EnemyState.Telegraph || Outcome != DuelOutcome.Ongoing) break;

                    enemy.StrikeIndex++;
                    if (enemy.StrikeIndex < enemy.ChainLength) BeginTelegraph(index);
                    else EndString(index);
                    break;

                case EnemyState.Staggered:
                case EnemyState.Recover:
                case EnemyState.Stunned:
                    CloseOpening(index);
                    break;
            }

            if (!enemy.IsDead && Outcome == DuelOutcome.Ongoing) enemy.StateTimer += overshoot;
        }

        private void StartChain(int index)
        {
            DuelEnemy enemy = _enemies[index];
            enemy.StrikeIndex = 0;
            enemy.CleanHitThisChain = false;
            enemy.PressCount = 0;
            enemy.LastPress  = DuelEnemy.NoPress;

            if (enemy.UsesStrings)
            {
                // From a distance it may throw instead of closing in, but never twice running.
                if (IsCaster && enemy.Provoked == StringUse.Ordinary && enemy.Exchanges > 0 && enemy.Distance >= 1f
                    && enemy.Pattern?.Use != StringUse.Thrown && Known(enemy, StringUse.Thrown).Count > 0
                    && _rng.NextDouble() < GameConfig.ThrownChance)
                    enemy.Provoked = StringUse.Thrown;

                enemy.Pattern   = PickString(enemy);
                enemy.SinceRush = enemy.Pattern.Use == StringUse.Rush ? 0 : enemy.SinceRush + 1;
                // After the first blow a string may take its other ending.
                if (enemy.Pattern.Forked != null && _rng.NextDouble() < GameConfig.StringForkChance) enemy.Pattern = enemy.Pattern.Forked;
                enemy.ChainLength = enemy.Pattern.Strikes.Length;
            }
            else
            {
                enemy.Pattern = enemy.Patterns[_rng.Next(enemy.Patterns.Count)];
                // The rating caps the chain and may lengthen a short pattern by repeating it.
                int natural = enemy.Pattern.Strikes.Length;
                enemy.ChainLength = _setup.ScaleToBuild
                    ? _rng.Next(Math.Min(natural, enemy.MaxChain), enemy.MaxChain + 1)
                    : natural;
            }
            enemy.Exchanges++;
            if (index == FrontIndex)
            {
                _lostLastExchange = _lostThisExchange;
                _lostThisExchange = 0f;
            }
            Raise(new DuelEvent(DuelEventType.StringStarted, index, flag: enemy.Pattern.Base != null, detail: (int)enemy.Pattern.Use, count: enemy.ChainLength));
            BeginTelegraph(index);
        }

        /// <summary>
        /// A string the enemy knows at this rating and this far into the fight. One that answers the
        /// player's habit comes first; never the one just thrown.
        /// </summary>
        private AttackPattern PickString(DuelEnemy enemy)
        {
            if (enemy.Provoked != StringUse.Ordinary)
            {
                // Out of the ordinary round: its rush or its throw, never the same one twice running.
                StringUse use  = enemy.Provoked;
                enemy.Provoked = StringUse.Ordinary;
                List<AttackPattern> special = Known(enemy, use);
                if (special.Count > 1) special.Remove(enemy.LastProvoked);
                if (special.Count > 0) return enemy.LastProvoked = special[_rng.Next(special.Count)];
            }

            List<AttackPattern> known = Known(enemy, StringUse.Ordinary);
            if (known.Count == 0) known.Add(enemy.Definition.Strings[0]);

            if (known.Count > 1 && enemy.Pattern != null) known.Remove(enemy.Pattern.Base ?? enemy.Pattern);
            AnswerKind habit = Habit();
            if (habit != AnswerKind.None)
            {
                List<AttackPattern> answers = known.FindAll(c => c.Counters == habit);
                if (answers.Count > 0) return answers[_rng.Next(answers.Count)];
            }

            return known[_rng.Next(known.Count)];
        }

        /// <summary>The answer the player gave to each of the last few blows, if it was the same one.</summary>
        private static List<AttackPattern> Known(DuelEnemy enemy, StringUse use)
        {
            var known = new List<AttackPattern>();
            foreach (AttackPattern candidate in enemy.Definition.Strings)
                if (candidate.Use == use && candidate.MinRating <= enemy.Rating && candidate.MinExchange <= enemy.Exchanges
                    && (!candidate.AfterChange || enemy.Changed)) known.Add(candidate);
            return known;
        }

        private AnswerKind Habit()
        {
            int n = _answers.Count;
            if (n < GameConfig.HabitAnswers) return AnswerKind.None;
            AnswerKind last = _answers[n - 1];
            for (int i = n - GameConfig.HabitAnswers; i < n; i++)
                if (_answers[i] != last) return AnswerKind.None;
            return last;
        }

        private void NoteAnswer(AnswerKind answer)
        {
            _answers.Add(answer);
            if (_answers.Count > GameConfig.HabitAnswers) _answers.RemoveAt(0);
        }

        private void BeginTelegraph(int index)
        {
            DuelEnemy enemy = _enemies[index];
            Strike strike   = enemy.Pattern.Strikes[enemy.StrikeIndex % enemy.Pattern.Strikes.Length];

            float seconds = strike.TelegraphSeconds * enemy.WindupScale;
            if (_setup.ScaleToBuild && !strike.Feint) seconds = Math.Max(seconds, GameConfig.MinTellSeconds);
            if (Time < enemy.SlowUntil) seconds *= enemy.SlowFactor;
            if (index == FrontIndex && !enemy.GuardStruck) seconds *= 1f + _form.PatienceSlow;
            // A player thrown off balance is free again before the blow that follows lands.
            if (IsReeling && !strike.Feint) seconds = Math.Max(seconds, _actionTimer + GameConfig.FreeBeforeBlowSeconds);
            float delay = enemy.DelayedStrikes && !strike.Feint && _rng.NextDouble() < GameConfig.DelayedStrikeChance
                ? GameConfig.DelayedStrikeExtraSeconds : 0f;

            enemy.CurrentStrike        = strike;
            enemy.CurrentStrikeDelayed = delay > 0f;
            enemy.TelegraphLength      = seconds;
            enemy.StrikeDelay          = delay;
            enemy.LastBlowBeaten       = false;
            SetState(enemy, EnemyState.Telegraph, seconds + delay);
            Raise(new DuelEvent(DuelEventType.TelegraphStarted, index, strike.Side, seconds, strike.Unblockable,
                                detail: enemy.StrikeIndex, count: enemy.ChainLength));
        }

        /// <summary>
        /// The last blow has made contact. An enemy that fights with strings is left off balance only
        /// if that blow missed or was knocked aside and none of the string landed clean; a guard earns
        /// no opening. The others keep the older rule: open after every chain, briefly if one landed.
        /// </summary>
        private void EndString(int index)
        {
            DuelEnemy enemy = _enemies[index];
            if (!enemy.UsesStrings)
            {
                Raise(new DuelEvent(DuelEventType.StringEnded, index, flag: true));
                Open(index, EnemyState.Recover, enemy.CleanHitThisChain
                    ? GameConfig.OpeningAfterHitChainSeconds
                    : GameConfig.OpeningAfterCleanChainSeconds);
                return;
            }

            bool offBalance = enemy.LastBlowBeaten && !enemy.CleanHitThisChain;
            Raise(new DuelEvent(DuelEventType.StringEnded, index, flag: offBalance));
            if (offBalance) Open(index, EnemyState.Recover, GameConfig.StringRecoverSeconds);
            else            SetState(enemy, EnemyState.Idle, GapFor(enemy));
        }

        // ── Enemy strike resolution ───────────────────────────────────────────

        private void ResolveStrike(int index, float impactTime)
        {
            DuelEnemy enemy = _enemies[index];
            Strike strike   = enemy.CurrentStrike;

            if (strike.Feint)
            {
                Raise(new DuelEvent(DuelEventType.BlowFeinted, index, strike.Side));
                return;
            }

            if (impactTime <= _evadeUntil)
            {
                enemy.LastBlowBeaten = true;
                Raise(new DuelEvent(DuelEventType.StrikeDodged, index, strike.Side, flag: true));
                HealNow(_form.AnsweredStrikeHeal);
                return;
            }

            float sinceDodge = impactTime - _dodgeStart;
            if ((IsCaster ? Protects(impactTime) : sinceDodge >= 0f && sinceDodge <= EvasionSeconds) && DuelRules.Avoids(_evasion, strike.Side))
            {
                BlowEvaded(impactTime);
                enemy.LastBlowBeaten = true;
                NoteAnswer(DuelRules.AnswerOf(_evasion));
                Raise(new DuelEvent(DuelEventType.StrikeDodged, index, strike.Side, detail: (int)_evasion));
                HealNow(_form.AnsweredStrikeHeal);
                Wear(index, EvadeWear(sinceDodge, index), GuardWear.Evade);
                return;
            }

            float sinceSlash = impactTime - _parryTime;
            if (!strike.Unblockable && _parryArmed && sinceSlash >= 0f && sinceSlash <= GameConfig.ParryWindowSeconds
                && DuelRules.Parries(_parryDirection, strike.Side))
            {
                // The blow is knocked aside and the string goes on; the player is free at once.
                _parryArmed  = false;
                _action      = PlayerAction.Ready;
                _actionTimer = 0f;
                _readySince  = impactTime;
                enemy.LastBlowBeaten = true;
                NoteAnswer(AnswerKind.Parry);
                GainEnergy(GameConfig.EnergyGainCounter);
                _emit(new CounterLandedEvent());
                Raise(new DuelEvent(DuelEventType.StrikeParried, index, strike.Side, detail: (int)_parryDirection));
                HealNow(_form.AnsweredStrikeHeal);
                HealIfLow(_form.LowHealthHitHeal);
                _blowDirection = (int)_parryDirection;
                // A caster's parry lays a mark instead of hurting.
                MarkFrom(Fenrir.Casting.MarkSource.Parry, index);
                float dealt = IsCaster ? 0f : DamageEnemy(index, _slashDamage * GameConfig.CounterDamageMultiplier, landedInOpening: true);
                Raise(new DuelEvent(DuelEventType.CounterHit, index, strike.Side, dealt));
                Wear(index, _setup.Kit?.ParryWear ?? GameConfig.GuardWearParry, GuardWear.Parry);
                return;
            }

            float damage = enemy.StrikeUnit * strike.DamageMultiplier
                         * (1f + enemy.Phase * GameConfig.BossPhaseDamageBonus);
            bool caught = !strike.Unblockable && _blocking && impactTime >= _blockStart;

            if (caught && impactTime - _blockStart <= PerfectWindow)
            {
                GainEnergy(GameConfig.EnergyGainPerfectBlock);
                _emit(new PerfectBlockEvent());
                NoteAnswer(AnswerKind.Guard);
                Raise(new DuelEvent(DuelEventType.StrikePerfectBlocked, index, strike.Side));
                HealNow(_form.AnsweredStrikeHeal);
                ExtendNextOpening(_form.BlockedOpeningBonus);
                if (_form.PerfectBlockThrow > 0f) ThrowBack(index, strike.Side, _form.PerfectBlockThrow);
                MarkFrom(Fenrir.Casting.MarkSource.PerfectGuard, index);
                Wear(index, _setup.Kit?.PerfectGuardWear ?? GameConfig.GuardWearPerfectGuard, GuardWear.PerfectGuard);
                return;
            }

            if (_reflectHits > 0 && !strike.Unblockable)
            {
                _reflectHits--;
                ThrowBack(index, strike.Side, _reflectAmount);
                return;
            }

            if (caught)
            {
                float reduction = strike.Projectile                       ? GameConfig.ProjectileBlockReduction
                                : _form.BlockReduction is float formReduction ? formReduction
                                : _setup.PlayerElement == Element.Earth    ? GameConfig.EarthBlockReduction
                                : GameConfig.BaseBlockDamageReduction;
                if (_temper != null) reduction *= _temper.GuardScale;
                damage = Shielded(damage * (1f - reduction));
                NoteAnswer(AnswerKind.Guard);
                GainEnergy(GameConfig.EnergyGainBlock);
                _emit(new BlockUsedEvent());
                MarkFrom(Fenrir.Casting.MarkSource.Guard, index);
                Raise(new DuelEvent(DuelEventType.StrikeBlocked, index, strike.Side, damage));
                ExtendNextOpening(_form.BlockedOpeningBonus);
                DamagePlayer(damage, index);
                return;
            }

            if (_setup.PlayerElement == Element.Fire) damage *= 1f + GameConfig.FireDamageTakenPenalty;
            damage = Shielded(damage);

            // COMBAT_SYSTEM.md, Last Stand: an unblockable strike is massive but never the killing blow.
            if (strike.Unblockable) damage = Math.Min(damage, Math.Max(0f, PlayerHp - GameConfig.UnblockableSurvivalHp));

            // A clean hit shortens the coming opening, loses the pattern and restarts Ash Armour's count.
            foreach (DuelEnemy other in _enemies)
            {
                if (other.State == EnemyState.Telegraph) other.CleanHitThisChain = true;
                other.Sequence.Clear();
                other.Combo      = 0;
                other.ArmourHits = 0;
            }

            NoteAnswer(AnswerKind.None);
            if (!enemy.IsOpen) enemy.Guard = Math.Min(GameConfig.EnemyGuardMax, enemy.Guard + GameConfig.GuardReturnOnHit);
            _unblockedHitsTaken++;
            _buffered    = Intent.None;
            _parryArmed  = false;
            _action      = PlayerAction.HitStun;     // a clean hit interrupts a charge
            _actionTimer = GameConfig.PlayerHitStunSeconds;
            CasterStruck(index, damage);
            RefreshBlock();
            GainEnergy(GameConfig.EnergyGainDamageTaken);
            _emit(new HitTakenNoDodgeEvent());
            Raise(new DuelEvent(DuelEventType.StrikeHitPlayer, index, strike.Side, damage));
            DamagePlayer(damage, index);
        }

        /// <summary>A strike turned back on its attacker: amount × slash, with the element modifiers of a spell.</summary>
        private void ThrowBack(int index, StrikeSide side, float amount)
        {
            DuelEnemy enemy = _enemies[index];
            float thrown = amount * _slashDamage * ElementalMultiplier(_setup.PlayerElement, enemy.Definition.Element);
            float dealt  = DamageEnemy(index, thrown, enemy.IsOpen);
            Raise(new DuelEvent(DuelEventType.StrikeReflected, index, side, dealt));
        }

        private float Shielded(float damage)
        {
            if (_shieldHits <= 0 || damage <= 0f) return damage;
            _shieldHits--;
            return damage * (1f - _shieldReduction);
        }

        private void DamagePlayer(float damage, int attackerIndex)
        {
            _lostThisExchange += Math.Min(damage, PlayerHp);
            PlayerHp = Math.Max(0f, PlayerHp - damage);
            if (PlayerHp > 0f) return;
            if (_setup.Practice)
            {
                PlayerHp = PlayerMaxHp;
                Raise(new DuelEvent(DuelEventType.Spared));
                return;
            }

            DuelEnemy killer = _enemies[attackerIndex];
            _setup.PriorDeathsByEnemyId.TryGetValue(killer.Definition.Id, out int priorDeaths);

            int   living      = 0;
            float maxFraction = 0f;
            foreach (DuelEnemy enemy in _enemies)
            {
                if (!enemy.IsDead) living++;
                maxFraction = Math.Max(maxFraction, enemy.DamageTaken / enemy.MaxHp);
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

        private void LightAttack(PlayerAttack kind, SlashDirection direction)
        {
            int target      = FrontIndex;
            DuelEnemy enemy = _enemies[target];
            bool slash      = kind == PlayerAttack.Slash;
            _blowDirection  = slash ? (int)direction : NoDirection;

            float damage = _slashDamage * (slash ? 1f : GameConfig.JabDamageMultiplier);
            if (_setup.PlayerElement == Element.Fire) damage *= 1f + GameConfig.FireLightDamageBonus;

            if (enemy.IsOpen)                              LandInOpening(target, kind, direction, damage);
            else if (enemy.State == EnemyState.Telegraph)  StrikeIntoWindup(target, kind, direction, damage);
            else                                           Press(target, kind, direction);
        }

        /// <summary>The enemy is open: the attack lands in full, builds the combo and may finish the opening.</summary>
        private void LandInOpening(int target, PlayerAttack kind, SlashDirection direction, float damage)
        {
            DuelEnemy enemy = _enemies[target];
            bool slash      = kind == PlayerAttack.Slash;

            float damageScale = 1f, energyScale = 1f;
            enemy.Sequence.Add(slash ? (int)direction : JabToken);
            if (slash)
            {
                ApplyPatterns(target, direction, ref damageScale, ref energyScale);
                damageScale *= FormSlashFactor(enemy);
            }

            if (slash && _empowerHits > 0)
            {
                _empowerHits--;
                damageScale *= 1f + _empowerBonus;
            }

            bool finisher = slash && IsFinisher(enemy);
            if (finisher) damageScale *= GameConfig.FinisherDamageMultiplier;
            enemy.Combo++;

            BeginRecovery(slash ? GameConfig.SlashRecoverSeconds : GameConfig.JabRecoverSeconds);
            GainEnergy((slash ? GameConfig.EnergyGainSlash : GameConfig.EnergyGainJab) * energyScale);
            _lightLanded++;
            HealIfLow(_form.LowHealthHitHeal);
            float dealt = DamageEnemy(target, damage * damageScale, landedInOpening: true);
            Raise(new DuelEvent(slash ? DuelEventType.PlayerSlashHit : DuelEventType.PlayerJabHit,
                                target, amount: dealt, detail: slash ? (int)direction : 0, count: enemy.Combo));
            if (finisher) Finish(target, dealt, (int)direction);
        }

        private static bool IsFinisher(DuelEnemy enemy)
            => enemy.Combo >= GameConfig.FinisherMinCombo && enemy.StateTimer <= GameConfig.FinisherWindowSeconds;

        /// <summary>The finisher throws the enemy back: the opening ends there and the next exchange follows.</summary>
        private void Finish(int target, float dealt, int direction)
        {
            DuelEnemy enemy = _enemies[target];
            if (enemy.IsDead || !enemy.IsOpen) return;
            Raise(new DuelEvent(DuelEventType.Finisher, target, amount: dealt, detail: direction));
            CloseOpening(target);
        }

        /// <summary>
        /// The enemy is winding up a blow. Thrown into a blow about to land, a swipe is the parry
        /// attempt and hits nothing. Earlier, the attack lands at reduced damage and wears the guard,
        /// but the blow still comes, and the attacker has to be free again in time to meet it.
        /// </summary>
        private void StrikeIntoWindup(int target, PlayerAttack kind, SlashDirection direction, float damage)
        {
            DuelEnemy enemy = _enemies[target];
            bool slash      = kind == PlayerAttack.Slash;

            if (enemy.StateTimer <= GameConfig.ParryWindowSeconds)
            {
                BeginRecovery(GameConfig.DeflectRecoverSeconds);
                Raise(new DuelEvent(DuelEventType.AttackDeflected, target, flag: true, detail: (int)kind, count: (int)direction));
                return;
            }

            BeginRecovery(slash ? GameConfig.SlashRecoverSeconds : GameConfig.JabRecoverSeconds);
            GainEnergy(slash ? GameConfig.EnergyGainSlash : GameConfig.EnergyGainJab);
            _lightLanded++;
            float dealt = DamageEnemy(target, damage * GameConfig.TradeDamageFraction, landedInOpening: false);
            Raise(new DuelEvent(slash ? DuelEventType.PlayerSlashHit : DuelEventType.PlayerJabHit,
                                target, amount: dealt, flag: true, detail: slash ? (int)direction : 0));
            Wear(target, GameConfig.GuardWearTrade, GuardWear.Trade);
        }

        /// <summary>
        /// The enemy is guarding between strings. It catches the attack on its guard, which wears;
        /// it steps out of an attack that repeats the last one; and once it has caught enough it
        /// knocks the next away and strikes back at once.
        /// </summary>
        private void Press(int target, PlayerAttack kind, SlashDirection direction)
        {
            DuelEnemy enemy = _enemies[target];
            bool slash      = kind == PlayerAttack.Slash;
            int  token      = slash ? (int)direction : JabToken;

            enemy.GuardStruck = true;
            if (enemy.PressCount >= GameConfig.PressLimit)
            {
                enemy.PressCount = 0;
                enemy.LastPress  = DuelEnemy.NoPress;
                _buffered    = Intent.None;
                _parryArmed  = false;
                _action      = PlayerAction.HitStun;
                _actionTimer = GameConfig.PlayerParriedSeconds;
                RefreshBlock();
                enemy.StateTimer = Math.Min(enemy.StateTimer, GameConfig.RiposteDelaySeconds);
                Raise(new DuelEvent(DuelEventType.AttackParried, target, detail: (int)kind, count: (int)direction));
                return;
            }

            enemy.PressCount++;
            if (enemy.LastPress == token)
            {
                BeginRecovery(GameConfig.WhiffRecoverSeconds);
                Raise(new DuelEvent(DuelEventType.AttackSlipped, target, detail: (int)kind, count: (int)direction));
                return;
            }

            enemy.LastPress = token;
            BeginRecovery(GameConfig.DeflectRecoverSeconds);
            Raise(new DuelEvent(DuelEventType.AttackDeflected, target, detail: (int)kind, count: (int)direction));
            Wear(target, slash ? GameConfig.GuardWearSlash : GameConfig.GuardWearJab, GuardWear.Press);
        }

        // ── The enemy's guard ─────────────────────────────────────────────────

        /// <summary>Wears the guard of an enemy that is not open; at nothing, it breaks.</summary>
        private void Wear(int index, float amount, GuardWear cause)
        {
            DuelEnemy enemy = _enemies[index];
            if (enemy.IsDead || enemy.IsOpen || amount <= 0f || Outcome != DuelOutcome.Ongoing) return;

            enemy.Guard       = Math.Max(0f, enemy.Guard - amount);
            enemy.GuardWornAt = Time;
            Raise(new DuelEvent(DuelEventType.GuardWorn, index, amount: enemy.GuardFraction, detail: (int)cause));
            if (enemy.Guard > 0f) return;

            enemy.Broken = true;
            enemy.GuardCeiling = GameConfig.EnemyGuardMax;
            WaryAtBreak(index);
            Raise(new DuelEvent(DuelEventType.GuardBroken, index));
            Stun(index, _form.GuardBreakSeconds);
        }

        /// <summary>What the form adds to a slash that lands. The opening's sequence already ends with it.</summary>
        private float FormSlashFactor(DuelEnemy enemy)
        {
            float factor = 1f + _form.FullEnergySlashBonus * Energy / GameConfig.EnergyMax;
            if (_unblockedHitsTaken == 0) factor *= 1f + _form.UnhurtSlashBonus;

            int slashes = 0;
            foreach (int token in enemy.Sequence) if (token != JabToken) slashes++;
            if (slashes > GameConfig.InfernoFreeSlashes) factor *= 1f + _form.LateSlashBonus;
            return factor;
        }

        /// <summary>Checks the opening's sequence, which already ends with this slash.</summary>
        private void ApplyPatterns(int target, SlashDirection direction, ref float damageScale, ref float energyScale)
        {
            DuelEnemy enemy = _enemies[target];
            List<int> seq   = enemy.Sequence;
            int n = seq.Count, current = (int)direction;

            if (n >= 3 && seq[n - 3] == current && seq[n - 2] == (int)Opposite(direction))
            {
                damageScale *= GameConfig.RendDamageMultiplier;
                TriggerPattern(target, ComboPattern.Rend);
            }
            if (n >= 2 && seq[n - 2] == current)
            {
                damageScale *= GameConfig.ReadDamageMultiplier;
                TriggerPattern(target, ComboPattern.Read);
            }
            if (n >= 3 && seq[n - 3] == JabToken && seq[n - 2] == JabToken)
            {
                energyScale *= GameConfig.FeintEnergyMultiplier;
                TriggerPattern(target, ComboPattern.Feint);
            }
            if (direction == SlashDirection.Down && n >= 2 && seq[n - 2] == (int)SlashDirection.Up && !enemy.CleaveUsed)
            {
                enemy.CleaveUsed  = true;
                enemy.StateTimer += GameConfig.CleaveExtraSeconds;
                TriggerPattern(target, ComboPattern.Cleave);
            }
        }

        private void TriggerPattern(int target, ComboPattern pattern)
        {
            // Read is the penalty for repeating a slash, so it earns nothing.
            if (pattern != ComboPattern.Read) GainEnergy(_form.PatternEnergy);
            Raise(new DuelEvent(DuelEventType.PatternTriggered, target, detail: (int)pattern));
        }

        private static SlashDirection Opposite(SlashDirection direction) => direction switch
        {
            SlashDirection.Left  => SlashDirection.Right,
            SlashDirection.Right => SlashDirection.Left,
            SlashDirection.Up    => SlashDirection.Down,
            _                    => SlashDirection.Up,
        };

        /// <summary>
        /// A heavy attack breaks a guard and staggers. While the enemy is immune to stagger its
        /// guard holds, so the heavy is deflected like any other attack.
        /// </summary>
        private void HeavyAttack()
        {
            int target      = FrontIndex;
            DuelEnemy enemy = _enemies[target];
            float damage    = _slashDamage * GameConfig.HeavyDamageMultiplier;
            _blowDirection  = NoDirection;

            if (enemy.IsGuarding && !enemy.CanBeStaggered(Time))
            {
                // The guard holds, but a heavy blow still wears it.
                BeginRecovery(Math.Max(GameConfig.HeavyRecoverSeconds, GameConfig.DeflectRecoverSeconds));
                enemy.GuardStruck = true;
                Raise(new DuelEvent(DuelEventType.AttackDeflected, target, detail: (int)PlayerAttack.Heavy));
                Wear(target, GameConfig.GuardWearHeavy, GuardWear.Heavy);
                return;
            }

            bool finisher = enemy.IsOpen && IsFinisher(enemy);
            if (finisher) damage *= GameConfig.FinisherDamageMultiplier;
            if (enemy.IsOpen) enemy.Combo++;

            BeginRecovery(GameConfig.HeavyRecoverSeconds);
            GainEnergy(GameConfig.EnergyGainHeavyHit);
            _heavyLanded++;
            enemy.Sequence.Clear();
            if (enemy.IsGuarding) Wear(target, GameConfig.GuardWearHeavy, GuardWear.Heavy);
            if (enemy.IsGuarding) Stagger(target);
            HealIfLow(_form.LowHealthHeavyHeal);
            float dealt = DamageEnemy(target, damage, landedInOpening: true);
            Raise(new DuelEvent(DuelEventType.PlayerHeavyHit, target, amount: dealt, count: enemy.Combo));
            if (finisher) Finish(target, dealt, NoDirection);
        }

        // ── Spells ────────────────────────────────────────────────────────────

        private void Cast(SpellDefinition spell, int slot)
        {
            NoteAttackAttempt();
            // Judged on the energy held when casting: what is left after paying says only what the spell cost.
            if (Energy >= GameConfig.EnergyMax) _emit(new AbilityUsedFullEnergyEvent());
            else if (Energy <= GameConfig.AbilityLowEnergyFraction * GameConfig.EnergyMax) _emit(new AbilityUsedLowEnergyEvent());
            Energy -= spell.Cost;
            if (spell.HealthCost > 0f)
                PlayerHp = Math.Max(Math.Min(PlayerHp, GameConfig.HealthCostSurvivalHp),
                                    PlayerHp - spell.HealthCost * PlayerMaxHp);

            BeginRecovery(GameConfig.SpellCastSeconds, GameConfig.SpellCastSeconds);
            _blowDirection = NoDirection;
            Raise(new DuelEvent(DuelEventType.SpellCast, FrontIndex, flag: spell.IsUltimate, detail: slot));

            foreach (SpellEffect effect in spell.Effects)
            {
                if (Outcome != DuelOutcome.Ongoing) break;
                Apply(effect, slot);
            }
        }

        private void Apply(SpellEffect effect, int slot)
        {
            int target      = FrontIndex;
            DuelEnemy enemy = _enemies[target];

            switch (effect.Type)
            {
                case SpellEffectType.Damage:
                {
                    float damage = effect.Amount * _slashDamage
                                 * ElementalMultiplier(_setup.PlayerElement, enemy.Definition.Element);
                    float dealt = DamageEnemy(target, damage, enemy.IsOpen);
                    Raise(new DuelEvent(DuelEventType.PlayerSpellHit, target, amount: dealt, detail: slot));
                    break;
                }
                case SpellEffectType.Stun:
                    // Only Stillness (Interrupt that affects bosses) may stop a boss's wind-up.
                    if (enemy.Definition.IsBoss && enemy.State == EnemyState.Telegraph) break;
                    Stun(target, effect.Seconds);
                    break;
                case SpellEffectType.Slow:
                    enemy.SlowUntil  = Time + effect.Seconds;
                    enemy.SlowFactor = 1f + effect.Amount;
                    break;
                case SpellEffectType.Heal:
                {
                    float total = effect.Amount * PlayerMaxHp;
                    if (effect.Seconds <= 0f) HealNow(effect.Amount);
                    else { _healLeft = total; _healRate = total / effect.Seconds; _healedSinceEvent = 0f; }
                    break;
                }
                case SpellEffectType.Shield:
                    _shieldHits      = effect.Hits;
                    _shieldReduction = effect.Amount;
                    break;
                case SpellEffectType.Reflect:
                    _reflectHits   = effect.Hits;
                    _reflectAmount = effect.Amount;
                    break;
                case SpellEffectType.Haste:
                    _hasteUntil    = Time + effect.Seconds;
                    _hasteFraction = effect.Amount;
                    break;
                case SpellEffectType.Interrupt:
                {
                    int striker = SoonestWindup();
                    if (striker >= 0 && (effect.AffectsBoss || !_enemies[striker].Definition.IsBoss))
                    {
                        SetState(_enemies[striker], EnemyState.Idle, GapFor(_enemies[striker]));
                        Raise(new DuelEvent(DuelEventType.StrikeInterrupted, striker));
                    }
                    break;
                }
                case SpellEffectType.Evade:
                    _evadeUntil = Time + effect.Seconds;
                    break;
                case SpellEffectType.ExtendOpening:
                    ExtendNextOpening(effect.Amount);
                    break;
                case SpellEffectType.Empower:
                    Empower(effect.Amount, effect.Hits);
                    break;
            }
        }

        private void Empower(float bonus, int hits)
        {
            _empowerHits  = IsCaster ? EmpowerCasts : hits;
            _empowerBonus = bonus;
        }

        /// <summary>Bonuses to the next opening do not add up: the larger one counts.</summary>
        private void ExtendNextOpening(float bonus) => _openingBonus = Math.Max(_openingBonus, bonus);

        /// <summary>Restores a share of maximum health at once.</summary>
        private void HealNow(float fraction)
        {
            float before = PlayerHp;
            PlayerHp = Math.Min(PlayerMaxHp, PlayerHp + Healable(fraction * PlayerMaxHp));
            if (PlayerHp > before) Raise(new DuelEvent(DuelEventType.PlayerHealed, amount: PlayerHp - before));
        }

        /// <summary>Phoenix Flame's passive. Runs before the hit's damage, so the killing blow's health is kept after the fight.</summary>
        private void HealIfLow(float fraction)
        {
            if (PlayerHp / PlayerMaxHp < GameConfig.SacrificeHpThreshold) HealNow(fraction);
        }

        private int SoonestWindup()
        {
            int best = -1;
            for (int i = 0; i < _enemies.Count; i++)
                if (_enemies[i].State == EnemyState.Telegraph
                    && (best < 0 || _enemies[i].StateTimer < _enemies[best].StateTimer))
                    best = i;
            return best;
        }

        // ── Enemy damage ──────────────────────────────────────────────────────

        /// <summary>
        /// Applies damage after Ash Armour. Only hits that land in an opening count toward
        /// breaking the armour (COMBAT_MODEL.md, open question 5). Returns the amount dealt.
        /// </summary>
        private float DamageEnemy(int index, float damage, bool landedInOpening)
        {
            DuelEnemy enemy = _enemies[index];
            if (enemy.IsDead) return 0f;

            if (enemy.ArmourActive)
            {
                damage *= 1f - GameConfig.AshArmourReduction;
                if (landedInOpening && ++enemy.ArmourHits >= GameConfig.AshArmourHitsToBreak)
                {
                    enemy.ArmourActive = false;
                    Raise(new DuelEvent(DuelEventType.ArmourBroken, index));
                }
            }

            damage             = Math.Min(damage, enemy.Hp);
            enemy.Hp          -= damage;
            enemy.DamageTaken += damage;

            if (enemy.Hp <= 0f && _setup.Practice)
            {
                enemy.Hp = enemy.MaxHp;
                Raise(new DuelEvent(DuelEventType.Spared, index));
            }
            else if (enemy.Hp <= 0f) Kill(index);
            else
            {
                UpdatePhase(index);
                if (!enemy.Changed && enemy.Definition.ChangeAtHealth > 0f && enemy.HpFraction <= enemy.Definition.ChangeAtHealth)
                {
                    enemy.Changed = true;
                    Raise(new DuelEvent(DuelEventType.EnemyChanged, index));
                }
            }
            return damage;
        }

        private void Kill(int index)
        {
            DuelEnemy enemy = _enemies[index];
            enemy.State = EnemyState.Dead;
            _result.KilledEnemyIds.Add(enemy.Definition.Id);

            bool last = true;
            foreach (DuelEnemy other in _enemies) last &= other.IsDead;
            Raise(new DuelEvent(DuelEventType.KillingBlow, index, flag: last, detail: _blowDirection));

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

            JudgeFight();

            Outcome          = DuelOutcome.Won;
            _result.Outcome  = DuelOutcome.Won;
            _result.PlayerHp = PlayerHp;
            Raise(new DuelEvent(DuelEventType.Won));
        }

        /// <summary>
        /// HIDDEN_TRAIT_SYSTEM.md, Combat Signals: dodging and the attack mix are judged once, when the
        /// fight is won, so neither can be piled up by repeating it. A lost attempt is not a completed fight.
        /// </summary>
        private void JudgeFight()
        {
            if (_dodgedThisFight) _emit(new DodgeUsedEvent());
            else                  _emit(new CombatCompletedNoDodgeEvent());

            float needed = GameConfig.AttackMixShare * (_lightLanded + _heavyLanded);
            if (_heavyLanded > needed)      _emit(new HeavyMixEvent());
            else if (_lightLanded > needed) _emit(new LightMixEvent());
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

        // ── Openings ──────────────────────────────────────────────────────────

        private void Open(int index, EnemyState state, float seconds)
        {
            DuelEnemy enemy = _enemies[index];
            bool wasOpen = enemy.IsOpen;
            // A short stun cast into a longer opening must not cut it short.
            if (wasOpen) seconds = Math.Max(seconds, enemy.StateTimer);
            // Faultline lengthens the next opening the player can use: the front enemy opening up.
            if (_openingBonus > 0f && index == FrontIndex && !wasOpen)
            {
                seconds      *= 1f + _openingBonus;
                _openingBonus = 0f;
            }

            SetState(enemy, state, seconds);
            if (!wasOpen)
            {
                enemy.Sequence.Clear();
                enemy.CleaveUsed  = false;
                enemy.GuardStruck = false;
                enemy.Combo       = 0;
                enemy.PressCount  = 0;
                enemy.LastPress   = DuelEnemy.NoPress;
            }
            Raise(new DuelEvent(DuelEventType.OpeningStarted, index, amount: seconds));
        }

        private void CloseOpening(int index)
        {
            DuelEnemy enemy = _enemies[index];
            SetState(enemy, EnemyState.Idle, GapFor(enemy));
            enemy.Sequence.Clear();
            enemy.CleaveUsed = false;
            enemy.Combo      = 0;
            if (enemy.Broken)
            {
                RememberPunish(enemy);
                // It has its guard back in full when it stands again.
                enemy.Broken = false;
                enemy.Guard  = GameConfig.EnemyGuardMax;
            }
            Raise(new DuelEvent(DuelEventType.OpeningEnded, index));
        }

        private void Stagger(int index)
        {
            DuelEnemy enemy = _enemies[index];
            if (!enemy.CanBeStaggered(Time)) return;
            Open(index, EnemyState.Staggered, GameConfig.StaggerSeconds);
            // Set at the start: a stun that replaces the stagger must not erase the immunity.
            enemy.StaggerImmuneUntil = Time + enemy.StateTimer + GameConfig.StaggerImmunitySeconds;
            Raise(new DuelEvent(DuelEventType.EnemyStaggered, index));
            if (_form.StaggerEmpowerHits > 0) Empower(_form.StaggerEmpower, _form.StaggerEmpowerHits);
        }

        private void Stun(int index, float seconds)
        {
            if (_enemies[index].IsDead) return;
            Open(index, EnemyState.Stunned, seconds);
            Raise(new DuelEvent(DuelEventType.EnemyStunned, index));
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private static void SetState(DuelEnemy enemy, EnemyState state, float seconds)
        {
            enemy.State      = state;
            enemy.StateTimer = seconds;
        }

        /// <summary>Seconds an enemy guards between chains; quicker, harder and later-phase enemies wait less.</summary>
        private float GapFor(DuelEnemy enemy)
        {
            float phaseSpeed = 1f + enemy.Phase * GameConfig.BossPhaseSpeedBonus;
            float pause = enemy.UsesStrings ? GameConfig.StringGapSeconds : GameConfig.EnemyAttackGapSeconds;
            float gap = _setup.ScaleToBuild
                ? pause * enemy.WindupScale / phaseSpeed
                : pause * (GameConfig.EnemyReferenceMoveSpeed / (enemy.Definition.MoveSpeed * phaseSpeed));

            // An enemy that changes stalks less from then on; the others still hurry when nearly beaten.
            if (enemy.Definition.ChangeAtHealth > 0f ? enemy.Changed : enemy.CanEnrage && enemy.HpFraction <= GameConfig.EnrageHpFraction)
                gap *= GameConfig.EnrageGapMultiplier;
            // A caster's enemy never stalks for long.
            return IsCaster ? Math.Min(gap, GameConfig.StalkMaxSeconds) : gap;
        }

        private static float ElementalMultiplier(Element attacker, Element defender)
        {
            if (attacker == defender) return 1f + GameConfig.ElementalResistanceMod;
            if (ElementExtensions.AreOpposites(attacker, defender)) return 1f + GameConfig.ElementalWeaknessMod;
            return 1f;
        }

        /// <param name="commit">The part nothing can cut short; the rest gives way to an evasion or the guard.</param>
        private void BeginRecovery(float seconds, float commit = GameConfig.AttackCommitSeconds)
        {
            _action         = PlayerAction.Recovering;
            _actionTimer    = Time < _hasteUntil ? seconds * (1f - _hasteFraction) : seconds;
            _committedUntil = Time + Math.Min(commit, _actionTimer);
        }

        private void NoteAttackAttempt()
        {
            if (PlayerHp / PlayerMaxHp < GameConfig.SacrificeHpThreshold) _attackedWhileLowHp = true;
        }

        /// <summary>A caster's energy never comes back by fighting: only drawing it in does that.</summary>
        private void GainEnergy(float amount)
        {
            if (!IsCaster) Energy = Math.Min(GameConfig.EnergyMax, Energy + amount);
        }

        /// <summary>
        /// Block only counts while the player is free to act; the perfect window starts when it
        /// engages: the latest of the hold, the end of the recovery and the end of the dodge.
        /// </summary>
        private void RefreshBlock()
        {
            // The guard cuts an attack's recovery short once its first moment has passed.
            bool free = _action == PlayerAction.Ready || (_action == PlayerAction.Recovering && !Committed);
            // A cast lowers the guard for as long as it takes; the guard returns by itself if still held.
            bool now  = _blockHeld && free && !IsDodging && Outcome == DuelOutcome.Ongoing && !(IsCaster && _caster.Casting);
            if (now && _action == PlayerAction.Recovering)
            {
                _action      = PlayerAction.Ready;
                _actionTimer = 0f;
                _readySince  = Time;
            }
            if (now && !_blocking)
                _blockStart = Math.Max(_blockHeldSince, Math.Max(_readySince, EvasionEndsAt));
            if (now && !_blocking && IsCaster)
            {
                if (!_guardFresh) _blockStart = Never;
                _guardFresh = false;
            }
            _blocking = now;
            SyncCaster();
        }

        private void Raise(DuelEvent evt) => OnEvent?.Invoke(evt);
    }
}
