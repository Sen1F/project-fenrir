using System.Collections.Generic;
using Fenrir.Config;
using Fenrir.Duel;

namespace Fenrir.Presentation
{
    /// <summary>
    /// Decides what a duel sounds and feels like: the Heard and Felt columns of COMBAT_MODEL.md §10.
    /// Holds no engine types, so the whole sheet is tested offline. The screen passes every duel
    /// event to <see cref="Handle"/> and calls <see cref="Frame"/> once a frame.
    /// </summary>
    public sealed class DuelFeedback
    {
        /// <summary>The last part of an opening, in which its bar is ember and the falling tone sounds.</summary>
        public const float OpeningWarnFraction = 0.3f;
        // Shorter openings (after a clean hit) are nearly over while their rising tone still sounds.
        private const float OpeningWarnMinSeconds = 0.6f;

        // Every touch starts a charge and a tap drops it again; past this the finger is really holding.
        private const float ChargeHumFrom = 0.45f;

        private const float SidePan         = 0.75f;
        private const float DodgePan        = 0.4f;
        private const float OpenCrackle     = 0.35f;
        private const float OpeningDelay    = 0.16f;   // lets the ring or crack that caused the opening speak first
        private const float CounterDelay    = 0.09f;
        private const float OverheadProjectilePitch = 1.15f;
        // A sweep at the legs sounds lower than a side blow and a thrust higher, so the ear can
        // tell them apart as the eye does.
        private const float LowWindupPitch    = 0.8f;
        private const float ThrustWindupPitch = 1.25f;
        private const float ParriedPitch      = 0.7f;
        private const float GuardWornVolume   = 0.5f;
        private const float WindupDeflectVolume     = 0.4f;   // usually a parry attempt; keep it quiet
        private const float HeavyDeflectPitch       = 0.8f;
        private const float JabDeflectPitch         = 1.15f;
        private const float SlashUpPitch            = 1.12f;
        private const float SlashDownPitch          = 0.88f;
        private const float SlashLeftPitch          = 0.97f;
        private const float SlashRightPitch         = 1.03f;

        public const int ChargeVoice = 0;
        public static int WindupVoice(int enemy) => ChargeVoice + 1 + enemy;

        private enum Charge { None, Rising, Ready }

        private readonly IFeedbackOutput _out;
        private readonly HashSet<int> _stalled = new();   // enemies whose delayed strike is on its held note

        private DuelEngine _engine;
        private bool      _over;            // the player is dead: nothing more is heard or felt
        private HapticCue _felt;
        private bool      _rend, _read;
        private Charge    _charge;
        private float     _openingTotal;
        private bool      _openingWarned;
        private bool      _ultimateReady;

        public DuelFeedback(IFeedbackOutput output) => _out = output;

        public void Begin(DuelEngine engine)
        {
            _engine = engine;
            _over = _rend = _read = _openingWarned = _ultimateReady = false;
            _felt = HapticCue.None;
            _charge = Charge.None;
            _openingTotal = 0f;
            _stalled.Clear();
            _out.BeginFight();
        }

        /// <summary>The screen is leaving. One-shots ring on; anything held stops.</summary>
        public void End()
        {
            _engine = null;
            _out.ReleaseAll();
            _out.SetCrackle(0f);
        }

        public void SpellDenied() => _out.Play(SoundCue.SpellDenied);

        // ── Events ────────────────────────────────────────────────────────────

        public void Handle(DuelEvent e)
        {
            if (_engine == null || _over) return;
            float pan = PanOf(e.Side);

            switch (e.Type)
            {
                case DuelEventType.TelegraphStarted:
                    StartWindup(e, pan);
                    break;

                case DuelEventType.StrikeDodged:
                    EndWindup(e.Enemy);
                    _out.Play(SoundCue.StrikeMiss, pan);
                    break;

                case DuelEventType.StrikeBlocked:
                    EndWindup(e.Enemy);
                    _out.Play(SoundCue.Block, pan);
                    Feel(HapticCue.Light);
                    break;

                case DuelEventType.StrikePerfectBlocked:
                    EndWindup(e.Enemy);
                    _out.Play(SoundCue.PerfectBlock, pan);
                    Feel(HapticCue.Medium);
                    break;

                case DuelEventType.StrikeParried:
                    EndWindup(e.Enemy);
                    _out.Play(SoundCue.Parry, pan);
                    Feel(HapticCue.DoubleTap);
                    break;

                case DuelEventType.CounterHit:
                    _out.Play(SoundCue.Counter, delay: CounterDelay);
                    break;

                case DuelEventType.StrikeReflected:
                    EndWindup(e.Enemy);
                    _out.Play(SoundCue.Reflect, pan);
                    Feel(HapticCue.Light);
                    break;

                case DuelEventType.StrikeHitPlayer:
                    EndWindup(e.Enemy);
                    _out.Play(SoundCue.HitTaken, pan);
                    Feel(HapticCue.Heavy);
                    break;

                case DuelEventType.StrikeInterrupted:
                case DuelEventType.BlowFeinted:
                    EndWindup(e.Enemy);
                    break;

                case DuelEventType.GuardWorn:
                    // A parry and a perfect guard have their own sounds; pressing its guard has only this.
                    if ((GuardWear)e.Detail == GuardWear.Press || (GuardWear)e.Detail == GuardWear.Heavy)
                        _out.Play(SoundCue.Deflect, volume: GuardWornVolume);
                    break;

                case DuelEventType.GuardBroken:
                    _out.Play(SoundCue.ArmourBreak);
                    Feel(HapticCue.Medium);
                    break;

                case DuelEventType.AttackSlipped:
                    _out.Play(SoundCue.StrikeMiss);
                    break;

                case DuelEventType.AttackParried:
                    _out.Play(SoundCue.Parry, pitch: ParriedPitch);
                    Feel(HapticCue.Medium);
                    break;

                case DuelEventType.Finisher:
                    _out.Play(SoundCue.Cleave);
                    Feel(HapticCue.Medium);
                    break;

                case DuelEventType.PlayerDodged:
                    _out.Play(SoundCue.Dodge, e.Side == StrikeSide.Left ? -DodgePan : DodgePan);
                    break;

                case DuelEventType.PlayerJabHit:
                    _out.Play(SoundCue.Jab);
                    break;

                case DuelEventType.PlayerSlashHit:
                    _out.Play(_rend ? SoundCue.Rend : _read ? SoundCue.Read : SoundCue.Slash,
                              pitch: PitchOf((SlashDirection)e.Detail));
                    if (_rend) Feel(HapticCue.Medium);
                    _rend = _read = false;
                    break;

                case DuelEventType.PlayerHeavyHit:
                    _out.Play(SoundCue.Heavy);
                    Feel(HapticCue.Medium);
                    break;

                case DuelEventType.AttackDeflected:
                    Deflected(e);
                    break;

                case DuelEventType.PatternTriggered:
                    Pattern((ComboPattern)e.Detail);
                    break;

                case DuelEventType.SpellCast:
                    _out.Play(SpellCue(_engine.PlayerElement, e.Flag));
                    Feel(e.Flag ? HapticCue.Medium : HapticCue.Light);
                    break;

                case DuelEventType.OpeningStarted:
                    EndWindup(e.Enemy);      // a stagger or a stun can cut a wind-up short
                    if (e.Enemy == _engine.FrontIndex) OpeningBegins(e);
                    break;

                case DuelEventType.OpeningEnded:
                    if (e.Enemy == _engine.FrontIndex) _rend = _read = false;
                    break;

                case DuelEventType.EnemyStaggered:
                    _out.Play(SoundCue.EnemyStagger);
                    break;

                case DuelEventType.EnemyDied:
                    EndWindup(e.Enemy);
                    // A parry or a heavy that kills has already announced an opening nobody will see.
                    if (e.Enemy == _engine.FrontIndex)
                    {
                        _out.Cancel(SoundCue.Opening);
                        _out.Cancel(SoundCue.OpeningEnding);
                    }
                    _out.Play(SoundCue.EnemyDeath);
                    Feel(HapticCue.Medium);
                    break;

                case DuelEventType.FrontChanged:
                    _openingTotal  = _engine.Front != null ? _engine.Front.OpeningTimeLeft : 0f;
                    _openingWarned = false;
                    break;

                case DuelEventType.PhaseChanged:
                    _out.Play(SoundCue.PhaseChange);
                    break;

                case DuelEventType.ArmourBroken:
                    _out.Play(SoundCue.ArmourBreak);
                    break;

                case DuelEventType.PlayerDied:
                    // The blow and everything after it give way to the ringing.
                    _over = true;
                    _out.Silence();
                    _out.Play(SoundCue.PlayerDeath);
                    Feel(HapticCue.Heavy);
                    break;

                case DuelEventType.Won:
                    // Not over yet: the blow that won is raised after this event and must be heard.
                    _out.ReleaseAll();
                    break;

                // ChargeStarted fires on every tap, so the hum is started from Frame. EnemyStunned
                // follows a parry, a perfect block or a spell, which have their own sounds.
            }
        }

        private void StartWindup(DuelEvent e, float pan)
        {
            bool projectile = _engine.Enemies[e.Enemy].CurrentStrike.Projectile;
            SoundCue cue = e.Flag                       ? SoundCue.WindupUnblockable
                         : projectile                   ? SoundCue.WindupProjectile
                         : e.Side == StrikeSide.Center  ? SoundCue.WindupOverhead
                         :                                SoundCue.WindupSide;
            float pitch = projectile && !e.Flag && e.Side == StrikeSide.Center ? OverheadProjectilePitch
                        : e.Side == StrikeSide.Low    ? LowWindupPitch
                        : e.Side == StrikeSide.Thrust ? ThrustWindupPitch
                        : 1f;

            _stalled.Remove(e.Enemy);
            _out.Hold(WindupVoice(e.Enemy), cue, pan, pitch, e.Amount);
            if (e.Flag) Feel(HapticCue.Rumble);
        }

        private void EndWindup(int enemy)
        {
            _stalled.Remove(enemy);
            _out.Release(WindupVoice(enemy));
        }

        private void OpeningBegins(DuelEvent e)
        {
            _openingTotal  = e.Amount;
            _openingWarned = false;
            bool afterChain = _engine.Enemies[e.Enemy].State == EnemyState.Recover;
            _out.Play(SoundCue.Opening, delay: afterChain ? 0f : OpeningDelay);
            Feel(HapticCue.Light);
        }

        private void Deflected(DuelEvent e)
        {
            var kind = (PlayerAttack)e.Detail;
            bool windup = e.Enemy >= 0 && _engine.Enemies[e.Enemy].State == EnemyState.Telegraph;
            float pitch = kind == PlayerAttack.Heavy ? HeavyDeflectPitch : kind == PlayerAttack.Jab ? JabDeflectPitch : 1f;
            _out.Play(SoundCue.Deflect, pitch: pitch,
                      volume: windup && kind != PlayerAttack.Heavy ? WindupDeflectVolume : 1f);
        }

        /// <summary>Rend and Read change the slash that follows this event; the others add to it.</summary>
        private void Pattern(ComboPattern pattern)
        {
            switch (pattern)
            {
                case ComboPattern.Rend:   _rend = true; break;
                case ComboPattern.Read:   _read = true; break;
                case ComboPattern.Feint:  _out.Play(SoundCue.Feint); break;
                case ComboPattern.Cleave: _out.Play(SoundCue.Cleave); break;
            }
        }

        // ── Per frame ─────────────────────────────────────────────────────────

        /// <param name="timeScale">How fast the fight is running: 0 in a hit-stop or a pause, 1 normally.</param>
        public void Frame(float timeScale)
        {
            if (_engine != null && !_over)
            {
                _out.SetHeldRate(timeScale);
                if (_engine.Outcome == DuelOutcome.Ongoing)
                {
                    WatchDelayedStrikes();
                    WatchCharge();
                    WatchOpening();
                    WatchUltimate();
                }

                DuelEnemy front = _engine.Front;
                _out.SetCrackle(front == null || front.IsDead ? 0f : front.IsOpen ? OpenCrackle : 1f);
            }

            // One tap per frame at most: a parry also opens the enemy, and only the parry should be felt.
            if (_felt == HapticCue.None) return;
            _out.Feel(_felt);
            _felt = HapticCue.None;
        }

        private void WatchDelayedStrikes()
        {
            for (int i = 0; i < _engine.Enemies.Count; i++)
            {
                DuelEnemy enemy = _engine.Enemies[i];
                if (enemy.State != EnemyState.Telegraph || !enemy.CurrentStrikeDelayed
                    || enemy.TelegraphProgress < 1f || !_stalled.Add(i)) continue;
                // An unblockable strike stays a rumble; the held note belongs to strikes that can be parried.
                SoundCue cue = enemy.CurrentStrike.Unblockable ? SoundCue.WindupUnblockable : SoundCue.WindupHeld;
                _out.Hold(WindupVoice(i), cue, PanOf(enemy.CurrentStrike.Side), 1f, enemy.SecondsToImpact);
            }
        }

        private void WatchCharge()
        {
            Charge now = _engine.IsChargeReady                                              ? Charge.Ready
                       : _engine.IsCharging && _engine.ChargeProgress >= ChargeHumFrom ? Charge.Rising
                       :                                                                      Charge.None;
            if (now == _charge) return;
            _charge = now;

            switch (now)
            {
                case Charge.Rising:
                    float left = (1f - _engine.ChargeProgress) * GameConfig.HeavyAttackChargeSeconds;
                    _out.Hold(ChargeVoice, SoundCue.ChargeRise, 0f, 1f, left);
                    break;
                case Charge.Ready:
                    _out.Hold(ChargeVoice, SoundCue.ChargeReady, 0f, 1f, 0f);
                    Feel(HapticCue.Light);
                    break;
                default:
                    _out.Release(ChargeVoice);
                    break;
            }
        }

        private void WatchOpening()
        {
            DuelEnemy front = _engine.Front;
            if (front == null || !front.IsOpen) return;

            float left = front.OpeningTimeLeft;
            if (left > _openingTotal) _openingTotal = left;     // Cleave lengthens it without a new event
            if (left > _openingTotal * OpeningWarnFraction)
            {
                _openingWarned = false;
            }
            else if (!_openingWarned)
            {
                _openingWarned = true;
                if (_openingTotal >= OpeningWarnMinSeconds) _out.Play(SoundCue.OpeningEnding);
            }
        }

        /// <summary>Energy only, not whether the player is free this instant, or it would chime after every slash.</summary>
        private void WatchUltimate()
        {
            bool ready = UltimateAffordable(_engine);
            if (ready && !_ultimateReady)
            {
                _out.Play(SoundCue.UltimateReady);
                Feel(HapticCue.Light);
            }
            _ultimateReady = ready;
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        public static bool UltimateAffordable(DuelEngine engine)
            => engine.HasUltimate && engine.Energy >= engine.Ultimate.Cost;

        private void Feel(HapticCue cue)
        {
            if (Weight(cue) > Weight(_felt)) _felt = cue;
        }

        /// <summary>Which of two haptics in the same instant is felt.</summary>
        private static int Weight(HapticCue cue) => cue switch
        {
            HapticCue.Heavy     => 6,
            HapticCue.DoubleTap => 5,
            HapticCue.Rumble    => 4,
            HapticCue.TripleTap => 3,
            HapticCue.Medium    => 2,
            HapticCue.Light     => 1,
            _                   => 0,
        };

        private static float PanOf(StrikeSide side)
            => side == StrikeSide.Left ? -SidePan : side == StrikeSide.Right ? SidePan : 0f;

        private static float PitchOf(SlashDirection direction) => direction switch
        {
            SlashDirection.Up   => SlashUpPitch,
            SlashDirection.Down => SlashDownPitch,
            SlashDirection.Left => SlashLeftPitch,
            _                   => SlashRightPitch,
        };

        /// <summary>
        /// The four Common elements have their own sounds. The rarer ones cannot be drawn yet
        /// (ElementDistribution.MvpCommonOnly) and borrow the nearest.
        /// </summary>
        public static SoundCue SpellCue(Element element, bool ultimate)
        {
            switch (element)
            {
                case Element.Fire:
                case Element.Lightning:
                case Element.Light:
                    return ultimate ? SoundCue.UltimateFire : SoundCue.SpellFire;
                case Element.Water:
                case Element.Ice:
                case Element.Life:
                    return ultimate ? SoundCue.UltimateWater : SoundCue.SpellWater;
                case Element.Earth:
                case Element.Metal:
                case Element.Nature:
                case Element.Death:
                    return ultimate ? SoundCue.UltimateEarth : SoundCue.SpellEarth;
                default:
                    return ultimate ? SoundCue.UltimateAir : SoundCue.SpellAir;
            }
        }
    }
}
