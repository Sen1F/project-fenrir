using Fenrir.Config;
using Fenrir.Duel;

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

        // Until the rules say how near it is: it draws off while it waits and closes in with its strings.
        public const float StalkMetres = 1.7f;

        // How hard a hit throws the enemy, 0..1.
        private const float JabWeight = 0.35f, TradeWeight = 0.5f, CounterWeight = 0.8f, SpellWeight = 1f;

        private readonly IDuelStage _stage;
        private readonly DuelEngine _engine;
        private bool _blowBegan, _guarding, _over;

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
                    _stage.BlowStarted(BlowOf(strike.Side, strike.Unblockable), due, !strike.Unblockable);
                }
            }

            _stage.EnemyRange(_engine.Front != null && _engine.Front.State == EnemyState.Idle ? StalkMetres : 0f);

            bool guarding = _engine.IsBlocking;
            if (guarding != _guarding) _stage.PlayerGuards(guarding);
            _guarding = guarding;
        }

        public void Handle(DuelEvent e)
        {
            // The hit that killed is reported after the death it caused.
            if (_over) return;
            switch (e.Type)
            {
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
