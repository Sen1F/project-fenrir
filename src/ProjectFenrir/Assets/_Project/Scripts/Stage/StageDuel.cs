using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;
using CastingHand = Fenrir.Casting.Hand;

namespace Fenrir.Stage
{
    /// <summary>A stage together with whatever else must move with it.</summary>
    public interface IDuelView
    {
        IDuelStage Stage { get; }
        /// <summary>Moves the picture on. Returns the seconds of the fight that passed.</summary>
        float Advance(float seconds);
    }

    /// <summary>
    /// Shows a duel fought by <see cref="DuelEngine"/> on an <see cref="IDuelStage"/>: turns each event
    /// of the rules into what the stage should do. Holds no rules and no Unity types, so the promise
    /// that a blow lands on screen when it lands in the rules is tested offline.
    ///
    /// Each frame: <c>engine.Tick(stage.Advance(seconds)); duel.AfterTick();</c>
    /// </summary>
    public sealed class StageDuel
    {
        // A fake is pulled at the end of its tell, so it must still look like a wind-up then: it is
        // shown as a blow that would have landed this much later.
        private const float FakeStretch = 1.7f;

        // Metres it keeps between its strings; it closes in with them.
        public const float StalkMetres = 1.6f;
        // It sets out this many seconds before its string begins, so that the blow need not carry it all the way.
        private const float SetsOut = 0.25f, RunsFor = 0.6f;

        // How hard a hit throws the enemy, 0..1.
        private const float JabWeight = 0.35f, TradeWeight = 0.5f, CounterWeight = 0.8f, SpellWeight = 1f;

        private readonly IDuelStage _stage;
        private readonly DuelEngine _engine;
        private bool _blowBegan, _guarding, _over;

        // The caster, as last shown.
        private readonly int[]   _choice  = { -1, -1 };
        private readonly float[] _gathers = new float[2], _gatherSince = new float[2];
        private readonly bool[]  _gathering = new bool[2];
        private int _marks;

        public StageDuel(IDuelStage stage, DuelEngine engine)
        {
            _stage  = stage;
            _engine = engine;
        }

        /// <summary>
        /// Call after the engine has ticked. A blow that began part of the way through the tick is
        /// handed over here, with exactly the time it has left.
        /// </summary>
        public void AfterTick()
        {
            if (_over) return;
            if (_blowBegan)
            {
                _blowBegan = false;
                DuelEnemy enemy = _engine.Front;
                if (enemy != null && enemy.State == EnemyState.Telegraph)
                {
                    Strike strike = enemy.CurrentStrike;
                    float due = enemy.SecondsToImpact * (strike.Feint ? FakeStretch : 1f);
                    if (strike.Projectile) _stage.EnemyThrows(due);
                    else _stage.BlowStarted(BlowOf(strike.Side, strike.Unblockable), due, !strike.Unblockable);
                }
            }

            _stage.EnemyRange(StandsOff ? StalkMetres : 0f);
            DuelEnemy rusher = _engine.Front;
            if (rusher != null && rusher.State == EnemyState.Idle && rusher.Provoked == StringUse.Rush && rusher.StateTimer <= RunsFor) _stage.EnemyRuns();
            ShowCaster();

            bool guarding = _engine.IsBlocking;
            if (guarding != _guarding) _stage.PlayerGuards(guarding);
            _guarding = guarding;
        }

        // The body takes longer over the ground than the rules do, so it is told where to be, not where it is.
        private bool StandsOff
        {
            get
            {
                DuelEnemy enemy = _engine.Front;
                if (enemy == null) return false;
                return _engine.IsCaster ? enemy.State == EnemyState.Idle && enemy.StateTimer > SetsOut
                                        : enemy.State == EnemyState.Idle;
            }
        }

        /// <summary>What a caster's hands and the enemy's body show at every moment.</summary>
        private void ShowCaster()
        {
            if (!_engine.IsCaster) return;
            Caster hands = _engine.Hands;
            for (int i = 0; i < _choice.Length; i++)
            {
                var hand = (CastingHand)i;
                if (_choice[i] != hands.ChoiceOf(hand))
                {
                    _choice[i] = hands.ChoiceOf(hand);
                    _stage.HandHolds((Hand)i, _engine.SpellAt(_choice[i])?.Id ?? "");
                }
                float charge = 0f;
                if (hands.GatheringGreat)
                {
                    CastingHand holder = hands.InHand(hand).Hand;     // a weapon is drawn back by its own hand alone
                    if (holder == CastingHand.Both || holder == hand) charge = System.Math.Max(hands.GreatProgress, LeastCharge);
                }
                else if (_gathering[i]) charge = System.Math.Max(LeastCharge, System.Math.Min(1f, (_engine.Time - _gatherSince[i]) / _gathers[i]));
                _stage.HandGathers((Hand)i, charge);
            }

            Temper temper = _engine.Temper;
            _stage.CasterIs(_engine.Energy / GameConfig.EnergyMax, temper?.Stage ?? 0, temper?.NextChangeIn ?? float.PositiveInfinity);
            if (_marks == _engine.Marks) return;
            _marks = _engine.Marks;
            _stage.EnemyMarked(_marks);
        }
        private const float LeastCharge = 0.02f;     // enough to be seen as begun

        /// <summary>The casts, and what the enemy makes of them. False for an event that is not about casting.</summary>
        private bool HandleCast(DuelEvent e)
        {
            Hand hand = e.Side == StrikeSide.Left ? Hand.Left : e.Side == StrikeSide.Right ? Hand.Right : Hand.Both;
            switch (e.Type)
            {
                case DuelEventType.CastGathering:
                    _gathering[(int)hand & 1]   = true;
                    _gatherSince[(int)hand & 1] = _engine.Time;
                    _gathers[(int)hand & 1]     = System.Math.Max(e.Amount, 0.01f);
                    return true;

                case DuelEventType.CastReleased:
                {
                    StopGathering(hand);
                    Cast cast  = _engine.Hands.InHand(hand == Hand.Left ? CastingHand.Left : CastingHand.Right)
                              ?? _engine.Hands.InHand(CastingHand.Left);
                    var shape  = (CastShape)e.Detail;
                    if (shape == CastShape.Great) _greatIsACut = cast != null && cast.Cut;
                    _way = e.Count == (int)CastWay.None ? Slash.Down : SlashOf(e.Count);     // a cut without a way falls
                    string spell = shape == CastShape.Burst && cast != null ? _engine.SpellAt(cast.Slot)?.Id : null;
                    _stage.CastThrown(hand, LookOf(shape), _way, e.Amount, spell);
                    return true;
                }

                case DuelEventType.CastLanded:
                    Landed(LookOf((CastShape)e.Detail), e.Flag);
                    return true;

                case DuelEventType.SpellLanded:
                    if (e.Amount > 0f) Landed(_engine.SpellAt(e.Detail)?.Delivery == CastDelivery.Pour ? CastLook.Pour : CastLook.Spell, e.Flag);
                    return true;

                case DuelEventType.CastEnded:
                    StopGathering(hand);
                    if ((CastEnd)e.Count != CastEnd.Cancelled) _stage.CastFailed(hand);
                    return true;

                case DuelEventType.StreamStarted:  _stage.Pours(hand, true); return true;
                case DuelEventType.ChannelStarted: _stage.Draws(true); return true;
                case DuelEventType.WeaponConjured: _stage.Conjures(hand, true); return true;

                // In these the rules name the shape of the cast, not a stroke of the sword.
                case DuelEventType.AttackSlipped: _stage.EnemySlips(); return true;
                case DuelEventType.AttackParried: _stage.PlayerThrown(); return true;
                default: return false;
            }
        }
        private bool  _greatIsACut;      // the great cast on its way is the cut that spends the weapon
        private Slash _way;

        /// <summary>What ends is shown even when the fight is over, or the hands would keep it for good.</summary>
        private bool HandleEnd(DuelEvent e)
        {
            Hand hand = e.Side == StrikeSide.Left ? Hand.Left : e.Side == StrikeSide.Right ? Hand.Right : Hand.Both;
            switch (e.Type)
            {
                case DuelEventType.StreamEnded:  _stage.Pours(hand, false); return true;
                case DuelEventType.ChannelEnded: _stage.Draws(false); return true;
                case DuelEventType.WeaponDropped:
                    if (e.Flag) _stage.Shatters(hand);
                    else        _stage.Conjures(hand, false);
                    return true;
                default: return false;
            }
        }

        private void Landed(CastLook look, bool open)
            => _stage.CastLanded(look, look == CastLook.Lash || look == CastLook.Cut ? _way : Slash.Up, open, staggers: !Striking);

        private void StopGathering(Hand hand)
        {
            if (hand != Hand.Right) _gathering[0] = false;
            if (hand != Hand.Left)  _gathering[1] = false;
        }

        private CastLook LookOf(CastShape shape) => shape switch
        {
            CastShape.Great  => _greatIsACut ? CastLook.Shatter : CastLook.Great,
            CastShape.Burst  => CastLook.Spell,
            CastShape.Sweep  => CastLook.Lash,
            CastShape.Weapon => CastLook.Cut,
            _                => CastLook.Bolt,
        };

        public void Handle(DuelEvent e)
        {
            if (_engine.IsCaster && HandleEnd(e)) return;
            // The hit that killed is reported after the death it caused.
            if (_over) return;
            if (_engine.IsCaster && HandleCast(e)) return;
            switch (e.Type)
            {
                case DuelEventType.EnemyChanged:
                    _stage.EnemyChanges();
                    break;

                // It saw the same punish coming: gone before it counts.
                case DuelEventType.PunishAnswered:
                    _stage.EnemySlips();
                    break;

                case DuelEventType.TelegraphStarted:     _blowBegan = true; break;
                case DuelEventType.StrikeDodged:         _stage.BlowEnded(BlowEnd.Missed); break;
                case DuelEventType.StrikeBlocked:        _stage.BlowEnded(BlowEnd.Guarded); break;
                case DuelEventType.StrikePerfectBlocked: _stage.BlowEnded(BlowEnd.GuardedPerfectly); break;
                case DuelEventType.StrikeHitPlayer:      _stage.BlowEnded(BlowEnd.Hit); break;
                case DuelEventType.StrikeParried:        _stage.KnockedAside(BlowOf(e.Side, false)); break;

                case DuelEventType.BlowFeinted:
                case DuelEventType.StrikeInterrupted:
                    _blowBegan = false;
                    _stage.BlowPulled();
                    break;

                case DuelEventType.StrikeReflected:
                    _stage.BlowEnded(BlowEnd.GuardedPerfectly);
                    _stage.EnemyStruck(Slash.Up, SpellWeight, staggers: false);
                    break;

                case DuelEventType.GuardBroken:    _stage.GuardBroken(Fighter.Enemy); break;
                case DuelEventType.OpeningStarted: _stage.Opened(e.Amount); break;
                case DuelEventType.OpeningEnded:   _stage.OpeningClosed(); break;

                case DuelEventType.PlayerDodged:
                    _stage.PlayerSteps(StepOf((Evasion)e.Detail), GameConfig.DodgeDurationSeconds);
                    break;

                case DuelEventType.EvasionPhaseChanged:
                    if ((EvasionPhase)e.Detail == EvasionPhase.Rise) _stage.PlayerRises();
                    break;

                // ── What the player lands. How the casting looks is another's work; the enemy answers it here. ──

                case DuelEventType.PlayerJabHit:
                    _stage.SlashMissed(Slash.Up);
                    _stage.EnemyStruck(Slash.Up, JabWeight, staggers: !e.Flag && !Striking);
                    break;

                case DuelEventType.PlayerSlashHit:
                    if (!e.Flag && !Striking) { _stage.SlashLanded(SlashOf(e.Detail), heavy: false); break; }
                    _stage.SlashMissed(SlashOf(e.Detail));
                    _stage.EnemyStruck(SlashOf(e.Detail), TradeWeight, staggers: false);
                    break;

                case DuelEventType.PlayerHeavyHit: _stage.SlashLanded(Slash.Down, heavy: true); break;
                case DuelEventType.CounterHit:     _stage.EnemyStruck(Slash.Up, CounterWeight, staggers: false); break;

                case DuelEventType.PlayerSpellHit:
                    _stage.EnemyStruck(Slash.Up, SpellWeight, staggers: !Striking);
                    break;

                case DuelEventType.AttackDeflected:
                    _stage.SlashMissed(Attempted(e));
                    // Thrown at a blow on its way it is a parry that failed, and the blow comes on.
                    if (!Striking) _stage.GuardWorn(Fighter.Enemy, _engine.Front?.GuardFraction ?? 0f);
                    break;

                case DuelEventType.AttackSlipped:
                    _stage.SlashMissed(Attempted(e));
                    _stage.EnemySlips();
                    break;

                case DuelEventType.AttackParried:
                    _stage.SlashMissed(Attempted(e));
                    _stage.PlayerThrown();
                    break;

                // ── Endings ───────────────────────────────────────────────────

                case DuelEventType.Finisher: _stage.Finisher(SlashOf(e.Detail)); break;

                case DuelEventType.KillingBlow:
                    _over = e.Flag;
                    _stage.Finisher(SlashOf(e.Detail));
                    _stage.EnemyDies();
                    break;

                case DuelEventType.PlayerDied:
                    _over = true;
                    _stage.PlayerDies();
                    break;
            }
        }

        private bool Striking => _engine.Front != null && _engine.Front.State == EnemyState.Telegraph;

        private static Slash Attempted(DuelEvent e)
            => (PlayerAttack)e.Detail == PlayerAttack.Slash ? SlashOf(e.Count) : (PlayerAttack)e.Detail == PlayerAttack.Heavy ? Slash.Down : Slash.Up;

        // ── The two vocabularies ──────────────────────────────────────────────

        /// <summary>A great overhead has a wind-up of its own; the other heavy blows are told by their colour.</summary>
        public static Blow BlowOf(StrikeSide side, bool heavy) => side switch
        {
            StrikeSide.Left   => Blow.Left,
            StrikeSide.Right  => Blow.Right,
            StrikeSide.Low    => Blow.Low,
            StrikeSide.Thrust => Blow.Thrust,
            _                 => heavy ? Blow.Heavy : Blow.Overhead,
        };

        /// <summary>An attack with no direction of its own, as a spell or a heavy, drives straight through.</summary>
        private static Slash SlashOf(int direction) => direction switch
        {
            (int)SlashDirection.Left  => Slash.Left,
            (int)SlashDirection.Right => Slash.Right,
            (int)SlashDirection.Up    => Slash.Up,
            _                         => Slash.Down,
        };

        private static Step StepOf(Evasion evasion) => evasion switch
        {
            Evasion.Left  => Step.Left,
            Evasion.Right => Step.Right,
            Evasion.Duck  => Step.Duck,
            _             => Step.Back,
        };
    }
}
