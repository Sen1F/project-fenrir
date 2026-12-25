using System;
using System.Collections.Generic;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Stage;

namespace Fenrir.Presentation
{
    /// <summary>
    /// Decides what a duel sounds and feels like: the Heard and Felt columns of COMBAT_MODEL.md §10.
    /// Holds no engine types, so the whole sheet is tested offline. The screen passes every duel
    /// event to <see cref="Handle"/> and calls <see cref="Frame"/> once a frame.
    /// A fight against the Ash Revenant is heard through <see cref="StageSounds"/>: its own body and
    /// blade, the player's element, the ravine and the music. Every other fight keeps the common sounds.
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

        private const float LandOnGuardWeight = 0.3f;
        private const float LightWeight       = 0.25f;
        private const float ShapedWeight      = 0.45f;
        // The player nearing death thickens the music too, from this share of health down.
        private const float TensionFromHealth = 0.5f;
        private const float HealthTension     = 0.8f;

        public const int ChargeVoice = HeldVoices.Charge;
        public static int WindupVoice(int enemy) => HeldVoices.Windups + enemy;

        private enum Charge { None, Rising, Ready }

        private readonly IFeedbackOutput _out;
        private readonly HashSet<int> _stalled = new();   // enemies whose delayed strike is on its held note
        private readonly StageSounds _stageSounds;

        private DuelEngine _engine;
        private bool      _over;            // the player is dead: nothing more is heard or felt
        private HapticCue _felt;
        private bool      _rend, _read;
        private Charge    _charge;
        private float     _openingTotal;
        private bool      _openingWarned;
        private bool      _ultimateReady;

        /// <param name="stage">Shared with whoever else calls it; null makes one of its own.</param>
        public DuelFeedback(IFeedbackOutput output, StageSounds stage = null)
        {
            _out = output;
            _stageSounds = stage ?? new StageSounds(output);
        }

        /// <summary>The sounds of the fight on the stage, or null in a fight that has none of its own.</summary>
        public StageSounds Stage { get; private set; }

        public void Begin(DuelEngine engine)
        {
            _engine = engine;
            _over = _rend = _read = _openingWarned = _ultimateReady = false;
            _felt = HapticCue.None;
            _charge = Charge.None;
            _openingTotal = 0f;
            _stalled.Clear();
            _out.BeginFight();
            Stage = engine.Front != null && engine.Front.Definition.Id == StageSounds.Creature ? _stageSounds : null;
            Stage?.Begin(engine.PlayerElement);
        }

        /// <summary>The screen is leaving. One-shots ring on; anything held stops.</summary>
        public void End()
        {
            _engine = null;
            Stage?.End();
            Stage = null;
            _out.ReleaseAll();
            _out.SetCrackle(0f);
        }

        public void SpellDenied()
        {
            if (Stage != null) Stage.Fizzle(HandSide.Both);
            else               _out.Play(SoundCue.SpellDenied);
        }

        // ── Events ────────────────────────────────────────────────────────────

        public void Handle(DuelEvent e)
        {
            if (_engine == null || _over) return;
            Touch(e);
            if (Stage != null) HearOnStage(e);
            else               Hear(e);
        }

        /// <summary>What the hand feels, the same in every fight.</summary>
        private void Touch(DuelEvent e)
        {
            switch (e.Type)
            {
                case DuelEventType.TelegraphStarted when e.Flag:
                    Feel(HapticCue.Rumble);
                    break;

                case DuelEventType.StrikeBlocked:
                case DuelEventType.StrikeReflected:
                case DuelEventType.OpeningStarted when e.Enemy == _engine.FrontIndex:
                    Feel(HapticCue.Light);
                    break;

                case DuelEventType.StrikeParried:
                    Feel(HapticCue.DoubleTap);
                    break;

                case DuelEventType.StrikeHitPlayer:
                case DuelEventType.PlayerDied:
                    Feel(HapticCue.Heavy);
                    break;

                case DuelEventType.SpellCast:
                    Feel(e.Flag ? HapticCue.Medium : HapticCue.Light);
                    break;

                case DuelEventType.StrikePerfectBlocked:
                case DuelEventType.GuardBroken:
                case DuelEventType.AttackParried:
                case DuelEventType.Finisher:
                case DuelEventType.PlayerHeavyHit:
                case DuelEventType.EnemyDied:
                case DuelEventType.PlayerSlashHit when _rend:
                    Feel(HapticCue.Medium);
                    break;
            }
        }

        private void Hear(DuelEvent e)
        {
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
                    break;

                case DuelEventType.StrikePerfectBlocked:
                    EndWindup(e.Enemy);
                    _out.Play(SoundCue.PerfectBlock, pan);
                    break;

                case DuelEventType.StrikeParried:
                    EndWindup(e.Enemy);
                    _out.Play(SoundCue.Parry, pan);
                    break;

                case DuelEventType.CounterHit:
                    _out.Play(SoundCue.Counter, delay: CounterDelay);
                    break;

                case DuelEventType.StrikeReflected:
                    EndWindup(e.Enemy);
                    _out.Play(SoundCue.Reflect, pan);
                    break;

                case DuelEventType.StrikeHitPlayer:
                    EndWindup(e.Enemy);
                    _out.Play(SoundCue.HitTaken, pan);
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
                    break;

                case DuelEventType.AttackSlipped:
                    _out.Play(SoundCue.StrikeMiss);
                    break;

                case DuelEventType.AttackParried:
                    _out.Play(SoundCue.Parry, pitch: ParriedPitch);
                    break;

                case DuelEventType.Finisher:
                    _out.Play(SoundCue.Cleave);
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
                    _rend = _read = false;
                    break;

                case DuelEventType.PlayerHeavyHit:
                    _out.Play(SoundCue.Heavy);
                    break;

                case DuelEventType.AttackDeflected:
                    Deflected(e);
                    break;

                case DuelEventType.PatternTriggered:
                    Pattern((ComboPattern)e.Detail);
                    break;

                case DuelEventType.SpellCast:
                    _out.Play(SpellCue(_engine.PlayerElement, e.Flag));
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
        }

        // ── On the stage ──────────────────────────────────────────────────────

        private void HearOnStage(DuelEvent e)
        {
            switch (e.Type)
            {
                case DuelEventType.TelegraphStarted:
                    _stalled.Remove(e.Enemy);
                    if (_engine.Enemies[e.Enemy].CurrentStrike.Projectile) Stage.ShardStarted(e.Amount);
                    else Stage.BlowStarted(BlowOf(e.Side, e.Flag), e.Amount);
                    break;

                case DuelEventType.StrikeDodged:         Stage.BlowMissed();              break;
                case DuelEventType.StrikeBlocked:        Stage.BlowGuarded(false);        break;
                case DuelEventType.StrikePerfectBlocked: Stage.BlowGuarded(true);         break;
                case DuelEventType.StrikeHitPlayer:      Stage.BlowHit();                 break;
                case DuelEventType.StrikeInterrupted:    Stage.BlowStopped();             break;
                case DuelEventType.BlowFeinted:          Stage.BlowPulled();              break;
                case DuelEventType.StrikeParried:
                case DuelEventType.StrikeReflected:      Stage.Deflect(HandSide.Both);    break;

                case DuelEventType.GuardWorn:            Stage.GuardWorn(Fighter.Enemy, e.Amount); break;
                case DuelEventType.GuardBroken:          Stage.GuardBroken(Fighter.Enemy); break;

                case DuelEventType.CounterHit:           Stage.Landed(ShapedWeight, onGuard: false); break;
                case DuelEventType.PlayerJabHit:
                    Stage.Bolt(NextHand());
                    Stage.Landed(LightWeight, onGuard: false);
                    break;
                case DuelEventType.PlayerSlashHit:
                    Stage.Shape(NextHand(), (Slash)e.Detail);
                    Stage.Landed(ShapedWeight, onGuard: false);
                    break;
                case DuelEventType.PlayerHeavyHit:
                    Stage.Great(HandSide.Both);
                    Stage.Landed(1f, onGuard: false);
                    break;
                case DuelEventType.AttackDeflected:
                    if ((PlayerAttack)e.Detail == PlayerAttack.Slash) Stage.Shape(NextHand(), (Slash)e.Count);
                    else                                              Stage.Bolt(NextHand());
                    Stage.Landed(LandOnGuardWeight, onGuard: true);
                    break;
                case DuelEventType.AttackSlipped:        Stage.EnemySlips();              break;
                case DuelEventType.AttackParried:        Stage.PlayerThrown();            break;
                case DuelEventType.Finisher:             Stage.Finisher();                break;
                case DuelEventType.PlayerDodged:         Stage.Steps((Step)_engine.LastEvasion); break;
                case DuelEventType.SpellCast:            Stage.Spell(HandSide.Both, e.Detail, e.Flag); break;

                case DuelEventType.OpeningStarted:
                    Stage.BlowStopped();
                    if (e.Enemy != _engine.FrontIndex) break;
                    _openingTotal  = e.Amount;
                    _openingWarned = false;
                    Stage.Opened();
                    break;
                case DuelEventType.OpeningEnded:         Stage.OpeningClosed();           break;
                case DuelEventType.EnemyStaggered:       Stage.Staggered();               break;
                case DuelEventType.PhaseChanged:         Stage.Changes();                 break;
                case DuelEventType.EnemyDied:            Stage.EnemyDies();               break;
                case DuelEventType.PlayerDied:
                    _over = true;
                    Stage.PlayerDies();
                    break;
                case DuelEventType.Won:                  _out.ReleaseAll();               break;
            }
        }

        private HandSide _lastHand = HandSide.Left;

        /// <summary>Light casts go left and right in turn until the rules name the hand.</summary>
        private HandSide NextHand() => _lastHand = _lastHand == HandSide.Left ? HandSide.Right : HandSide.Left;

        private static Blow BlowOf(StrikeSide side, bool heavy) => heavy ? Blow.Heavy : side switch
        {
            StrikeSide.Left   => Blow.Left,
            StrikeSide.Right  => Blow.Right,
            StrikeSide.Low    => Blow.Low,
            StrikeSide.Thrust => Blow.Thrust,
            _                 => Blow.Overhead,
        };

        private void WatchStage(DuelEnemy front)
        {
            float health = _engine.PlayerMaxHp > 0f ? _engine.PlayerHp / _engine.PlayerMaxHp : 1f;
            Stage.Health(health);
            Stage.Energy(_engine.Energy / GameConfig.EnergyMax);
            if (front == null) return;
            float danger = HealthTension * Math.Max(0f, 1f - health / TensionFromHealth);
            Stage.Tension(Math.Max(1f - front.GuardFraction, danger));
            Stage.Breathes(_engine.Time, front.State == EnemyState.Idle);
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
                if (Stage != null && _engine.Outcome == DuelOutcome.Ongoing) WatchStage(front);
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
                if (Stage != null)
                {
                    if (!enemy.CurrentStrike.Unblockable) Stage.BlowHeld(enemy.SecondsToImpact);
                    continue;
                }
                SoundCue cue = enemy.CurrentStrike.Unblockable ? SoundCue.WindupUnblockable : SoundCue.WindupHeld;
                _out.Hold(WindupVoice(i), cue, PanOf(enemy.CurrentStrike.Side), 1f, enemy.SecondsToImpact);
            }
        }

        private void WatchCharge()
        {
            Charge now = _engine.IsChargeReady                                              ? Charge.Ready
                       : _engine.IsCharging && _engine.ChargeProgress >= ChargeHumFrom ? Charge.Rising
                       :                                                                      Charge.None;
            if (Stage != null) Stage.Gather(HandSide.Both, now == Charge.None ? 0f : _engine.ChargeProgress);
            if (now == _charge) return;
            _charge = now;
            if (Stage != null)
            {
                if (now == Charge.Ready) Feel(HapticCue.Light);
                return;
            }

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
        public static SoundCue SpellCue(Element element, bool ultimate) => CastSounds.Nearest(element) switch
        {
            Element.Fire  => ultimate ? SoundCue.UltimateFire  : SoundCue.SpellFire,
            Element.Water => ultimate ? SoundCue.UltimateWater : SoundCue.SpellWater,
            Element.Earth => ultimate ? SoundCue.UltimateEarth : SoundCue.SpellEarth,
            _             => ultimate ? SoundCue.UltimateAir   : SoundCue.SpellAir,
        };
    }

    /// <summary>Which hand a sound comes from; the numbers match the hands of the casting rules.</summary>
    public enum HandSide { Left = 0, Right = 1, Both = 2 }

    /// <summary>How hot the hands are. Heard in their loop at rest, and never shown as a number.</summary>
    public enum Heat { Cold = 0, Flame = 1, White = 2 }

    /// <summary>What kind of spell a hand was given.</summary>
    public enum SpellKind { Element, Pours, Gathers, Strengthens, Ward }

    /// <summary>
    /// The duel on the stage in sound: one call for each thing that happens, made at the instant it
    /// happens. Knows no rules. Calls that describe a state (Stream, Gather, Draw, Heat, Health...)
    /// may be made every frame; only a change is heard. tools/audio/CUES.md lists them.
    /// </summary>
    public sealed class StageSounds
    {
        /// <summary>The enemy these sounds were made for.</summary>
        public const string Creature = "ash_revenant";

        private const float SidePan = 0.75f;
        private const float HandPan = 0.3f;
        private const float StepPan = 0.4f;
        private const float RightHandPitch = 1.03f;     // two hands are never quite one sound

        private const float GuardStepDelay   = 0.07f;   // what struck the guard speaks first
        private const float OpeningDelay     = 0.16f;
        private const float StaggerDelay     = 0.10f;
        private const float LightVolume      = 0.7f;
        private const float HeavyHit         = 0.8f;    // from this weight the plate itself gives
        private const float VoiceFrom        = 0.4f;    // lighter hits draw no sound from it
        private const float LowPassPitch     = 0.82f;
        private const float ThrustPassPitch  = 1.18f;
        private const float HeavyCutPitch    = 0.8f;

        private const float GatherQuiet = 0.3f, GatherLowPitch = 0.8f, GatherHighPitch = 1.3f;
        private const float DrawQuiet   = 0.6f, DrawLowPitch   = 0.9f, DrawHighPitch   = 1.12f;
        private const int   LastStep    = 4;
        // Each step a tone or so above the last, by ear a small ladder: of the pour and of drawing.
        private static readonly float[] StepPitch = { 1f, 1.122f, 1.26f, 1.498f };

        private const float WeaponWornLevel = 0.55f, WeaponWornPitch = 0.84f;
        private const float EnergyLowRearms = 0.4f;
        private const float HeartFrom       = 0.3f, HeartQuiet = 0.45f, HeartFast = 1.3f;
        private const float DeathEndingDelay = 1.3f, VictoryEndingDelay = 1.8f;

        // The feet of the approach clip come down at these seconds, nearer each time.
        private static readonly float[] ApproachSteps = { 0.667f, 1.133f, 1.6f, 2.067f };
        private const float ApproachFrom = 0.4f;
        private static readonly float[] BreathGaps = { 2.6f, 3.4f, 2.9f, 3.9f };
        private const float BreathAfter = 0.8f;         // not at once when it draws off

        private readonly IFeedbackOutput _out;
        private Element  _element = Element.Fire;
        private bool     _fighting;
        private Blow     _blow;
        private bool     _shard;
        private float    _enemyGuard = 1f;
        private Heat     _heat;
        private readonly bool[]  _pouring   = new bool[2];
        private readonly float[] _gathered  = new float[2];
        private int      _weaponHand = -1;
        private int      _drawStep = -1;
        private bool     _energyWarned, _heartbeat, _warding;
        private int      _marks;
        private float    _breathAt;
        private int      _breaths;

        public StageSounds(IFeedbackOutput output) => _out = output;

        // ── The fight ─────────────────────────────────────────────────────────

        public void Begin(Element element)
        {
            _element = element;
            _fighting = true;
            _enemyGuard = 1f;
            _weaponHand = _drawStep = -1;
            _energyWarned = _heartbeat = _warding = _shard = false;
            _marks = _breaths = 0;
            _breathAt = 0f;
            for (int hand = 0; hand < 2; hand++) { _pouring[hand] = false; _gathered[hand] = 0f; }
            _heat = Presentation.Heat.Cold;
            Rest();
            _out.SetAmbience(SoundCue.AmbienceRavine);
            _out.SetTension(0f);
            _out.HushMusic(false);
            _out.SetMusic(true);
        }

        /// <summary>The fight is left. The ravine goes on: the player may still be standing in it.</summary>
        public void End()
        {
            _fighting = false;
            _out.SetMusic(false);
            _out.ReleaseAll();
        }

        public void EnemyDies()
        {
            _fighting = false;
            BlowStopped();
            _out.ReleaseAll();
            _out.SetMusic(false);
            _out.Cancel(SoundCue.Opening);
            _out.Cancel(SoundCue.OpeningEnding);
            _out.Play(SoundCue.RevenantDeath);
            _out.Play(SoundCue.VictoryEnding, delay: VictoryEndingDelay);
        }

        public void PlayerDies()
        {
            _fighting = false;
            _out.Silence();
            _out.Play(SoundCue.PlayerDeath);
            _out.Play(SoundCue.DefeatEnding, delay: DeathEndingDelay);
        }

        // ── Its blows ─────────────────────────────────────────────────────────

        /// <summary>A blow that lands in exactly this many seconds. Blows of a string follow one another the same way.</summary>
        public void BlowStarted(Blow blow, float untilContact)
        {
            _blow  = blow;
            _shard = false;
            Gathers(blow switch
            {
                Blow.Left     => SoundCue.GatherLeft,
                Blow.Right    => SoundCue.GatherRight,
                Blow.Overhead => SoundCue.GatherOverhead,
                Blow.Low      => SoundCue.GatherLow,
                Blow.Thrust   => SoundCue.GatherThrust,
                _             => SoundCue.GatherHeavy,
            }, PanOf(blow), untilContact);
        }

        /// <summary>It throws a burning shard, which reaches the player in this many seconds.</summary>
        public void ShardStarted(float untilContact)
        {
            _blow  = Blow.Thrust;
            _shard = true;
            Gathers(SoundCue.GatherThrown, 0f, untilContact);
        }

        /// <summary>It rushes in, and arrives in this many seconds.</summary>
        public void Rushes(float untilArrival) => Gathers(SoundCue.GatherRush, 0f, untilArrival);

        /// <summary>A blow kept back at its height for this long.</summary>
        public void BlowHeld(float untilContact) => Gathers(SoundCue.GatherHeld, PanOf(_blow), untilContact);

        private void Gathers(SoundCue cue, float pan, float seconds)
        {
            _out.HushMusic(false);
            _out.Hold(HeldVoices.Windups, cue, pan, 1f, seconds);
        }

        /// <summary>Its wind-up is over, however it ended. The calls below include this.</summary>
        public void BlowStopped() => _out.Release(HeldVoices.Windups);

        public void BlowPulled()
        {
            BlowStopped();
            _out.Play(SoundCue.RevenantFeint, PanOf(_blow));
        }

        /// <summary>It passes close, going on to the other side.</summary>
        public void BlowMissed()
        {
            BlowStopped();
            if (_shard) { _out.Play(SoundCue.ShardPass); return; }
            float pitch = _blow == Blow.Low || _blow == Blow.Heavy ? LowPassPitch : _blow == Blow.Thrust ? ThrustPassPitch : 1f;
            _out.Play(SoundCue.BladePass, -HandPan * Math.Sign(PanOf(_blow)), pitch);
        }

        public void BlowGuarded(bool perfect)
        {
            BlowStopped();
            _out.Play(Of(perfect ? CastSound.WardPerfect : CastSound.WardStruck), PanOf(_blow) * StepPan);
        }

        public void BlowHit()
        {
            BlowStopped();
            _out.Play(SoundCue.PlayerHurt, PanOf(_blow) * StepPan);
        }

        /// <summary>The parry: the blow is split and goes back the way it came.</summary>
        public void Deflect(HandSide hand)
        {
            BlowStopped();
            _out.Play(Of(CastSound.Deflect), PanOf(_blow) != 0f ? PanOf(_blow) : PanOf(hand));
        }

        // ── Its body ──────────────────────────────────────────────────────────

        /// <summary>One foot down. <paramref name="near"/> is 1 where its blade reaches and 0 as far off as it stalks.</summary>
        public void EnemyStep(float near, float delay = 0f)
        {
            near = Math.Min(1f, Math.Max(0f, near));
            // Close by there is plate and grit; from afar only weight and its echo.
            if (near > 0.15f) _out.Play(SoundCue.RevenantStep, volume: near, delay: delay);
            if (near < 0.85f) _out.Play(SoundCue.RevenantStepFar, volume: 1f - 0.5f * near, delay: delay);
        }

        public void Approaches()
        {
            _out.Play(SoundCue.RevenantCloak);
            for (int i = 0; i < ApproachSteps.Length; i++)
                EnemyStep(ApproachFrom + (1f - ApproachFrom) * i / (ApproachSteps.Length - 1), ApproachSteps[i]);
        }

        public void Taunts() => _out.Play(SoundCue.RevenantTaunt);

        /// <summary>It leans or rolls out of an attack it has seen too often.</summary>
        public void EnemySlips()
        {
            _out.Play(SoundCue.RevenantCloak);
            _out.Play(SoundCue.RevenantStep, volume: LightVolume, delay: StaggerDelay);
        }

        public void Staggered() => _out.Play(SoundCue.RevenantStagger, delay: StaggerDelay);

        /// <summary>At half its life it changes, once.</summary>
        public void Changes() => _out.Play(SoundCue.RevenantChanges);

        /// <summary>Call every frame with the fight's own time: between its strings it can be heard breathing.</summary>
        public void Breathes(float now, bool idle)
        {
            if (!idle) { _breathAt = now + BreathAfter; return; }
            if (now < _breathAt) return;
            if (_breathAt > 0f) _out.Play(SoundCue.RevenantBreath);
            _breathAt = now + BreathGaps[_breaths++ % BreathGaps.Length];
        }

        // ── Guards and openings ───────────────────────────────────────────────

        /// <summary>A guard took wear; <paramref name="left"/> is what remains, 0 to 1. The enemy's sounds higher and looser with each quarter gone.</summary>
        public void GuardWorn(Fighter whose, float left)
        {
            if (whose == Fighter.Player) return;        // the ward that took the blow has spoken
            _enemyGuard = left;
            _out.Play(GuardStep(left), delay: GuardStepDelay);
        }

        public static SoundCue GuardStep(float left)
            => left > 0.75f ? SoundCue.GuardSolid : left > 0.5f ? SoundCue.GuardCracked
             : left > 0.25f ? SoundCue.GuardThin  : SoundCue.GuardFailing;

        /// <summary>Its standing guard was given strength back, as when fire is poured into it.</summary>
        public void GuardMends() => _out.Play(SoundCue.GuardMends);

        /// <summary>The music drops away with it, until the next blow begins or the opening closes.</summary>
        public void GuardBroken(Fighter whose)
        {
            if (whose == Fighter.Enemy) _enemyGuard = 0f;
            _out.HushMusic(true);
            _out.Play(whose == Fighter.Enemy ? SoundCue.GuardBreak : SoundCue.PlayerWardBreak);
        }

        /// <summary>It can be struck. After a broken guard that has been said already.</summary>
        public void Opened()
        {
            if (_enemyGuard > 0f) _out.Play(SoundCue.Opening, delay: OpeningDelay);
        }

        public void OpeningClosed()
        {
            if (_enemyGuard <= 0f) _enemyGuard = 1f;
            _out.HushMusic(false);
        }

        /// <summary>How near something is to giving way, 0 to 1.</summary>
        public void Tension(float tension) => _out.SetTension(tension);

        // ── Marks ─────────────────────────────────────────────────────────────

        /// <summary>How many marks lie on it now. Each one lit is counted out; <paramref name="spent"/> is silent, the cast is heard.</summary>
        public void Marks(int count, bool spent = false)
        {
            if (count > _marks)
                _out.Play(count switch { 1 => SoundCue.MarkOne, 2 => SoundCue.MarkTwo, 3 => SoundCue.MarkThree, _ => SoundCue.MarkFour },
                          delay: GuardStepDelay);
            else if (count < _marks && !spent)
                _out.Play(SoundCue.MarkLost);
            _marks = count;
        }

        // ── The hands ─────────────────────────────────────────────────────────

        /// <summary>The heat in the hands: their loop changes, and the change itself is heard.</summary>
        public void Heat(Heat heat)
        {
            if (heat == _heat) return;
            _out.Play(Of(heat < _heat ? CastSound.HeatDown : heat == Presentation.Heat.White ? CastSound.HeatWhite : CastSound.HeatUp));
            _heat = heat;
            Rest();
        }

        /// <summary>Call one second before white flares out.</summary>
        public void WhiteEnding() => _out.Play(Of(CastSound.WhiteEnding));

        /// <summary>White has flared out, and left the hands this hot.</summary>
        public void WhiteOut(Heat left)
        {
            _out.Play(Of(CastSound.WhiteOut));
            _heat = left;
            Rest();
        }

        private void Rest()
        {
            if (!_fighting) return;
            SoundCue cue = Of(_heat switch
            {
                Presentation.Heat.Cold  => CastSound.RestCold,
                Presentation.Heat.Flame => CastSound.RestFlame,
                _                       => CastSound.RestWhite,
            });
            for (int hand = 0; hand < 2; hand++)
                if (hand != _weaponHand) _out.Hold(HeldVoices.Rest + hand, cue, PanOf((HandSide)hand), PitchOf((HandSide)hand), 0f);
        }

        public void Choose(HandSide hand, SpellKind kind) => _out.Play(kind switch
        {
            SpellKind.Pours       => SoundCue.ChooseStream,
            SpellKind.Gathers     => SoundCue.ChooseGreat,
            SpellKind.Strengthens => SoundCue.ChooseSpell,
            SpellKind.Ward        => SoundCue.ChooseWard,
            _                     => SoundCue.ChooseBolt,
        }, PanOf(hand));

        // ── Casts: call as they leave the hand ────────────────────────────────

        public void Bolt(HandSide hand) => FromHand(CastSound.Bolt, hand);

        public void Shape(HandSide hand, Slash way)
        {
            CastSound cast = way == Slash.Up ? CastSound.Rise : way == Slash.Down ? CastSound.Fall : CastSound.Sweep;
            float pan = way == Slash.Left ? -HandPan : way == Slash.Right ? HandPan : PanOf(hand);
            _out.Play(Of(cast), pan, PitchOf(hand));
        }

        public void Stream(HandSide hand, bool on)
        {
            int voice = VoiceOf(hand);
            if (_pouring[voice] == on) return;
            _pouring[voice] = on;
            if (on)
            {
                FromHand(CastSound.StreamStart, hand);
                _out.Hold(HeldVoices.Pour + voice, Of(CastSound.Stream), PanOf(hand), PitchOf(hand), 0f);
            }
            else
            {
                _out.Release(HeldVoices.Pour + voice);
                FromHand(CastSound.StreamEnd, hand);
            }
        }

        /// <summary>One paid step of the pour bites; the first is 0. Each sounds higher than the last.</summary>
        public void PourStep(HandSide hand, int index)
            => _out.Play(Of(CastSound.PourStep), PanOf(hand), StepPitch[Math.Min(Math.Max(index, 0), LastStep - 1)]);

        /// <summary>The pour let go at the end of an opening.</summary>
        public void PourBurst(HandSide hand) => FromHand(CastSound.PourBurst, hand);

        /// <summary>How full a gathered cast is, 0 to 1; 0 when it is let go or dropped. Full is told once.</summary>
        public void Gather(HandSide hand, float charge)
        {
            int voice = VoiceOf(hand);
            float before = _gathered[voice];
            _gathered[voice] = charge;
            if (charge <= 0f)
            {
                if (before > 0f) _out.Release(HeldVoices.Gather + voice);
                return;
            }
            if (before <= 0f) _out.Hold(HeldVoices.Gather + voice, Of(CastSound.Gather), PanOf(hand), 1f, 0f);
            float full = Math.Min(1f, charge);
            _out.SetHeld(HeldVoices.Gather + voice, Between(GatherQuiet, 1f, full), Between(GatherLowPitch, GatherHighPitch, full));
            if (charge >= 1f && before < 1f) _out.Play(SoundCue.ChargeFull, PanOf(hand));
        }

        public void Great(HandSide hand)
        {
            Gather(hand, 0f);
            FromHand(CastSound.Great, hand);
        }

        public void Kindle(HandSide hand)
        {
            Gather(hand, 0f);
            FromHand(CastSound.Kindle, hand);
        }

        /// <summary>A spell by its slot among the element's three, 0 to 2.</summary>
        public void Spell(HandSide hand, int slot, bool ultimate)
        {
            if (ultimate || CastSounds.Nearest(_element) != Element.Fire) _out.Play(DuelFeedback.SpellCue(_element, ultimate), PanOf(hand));
            else if (slot == 0) PourBurst(hand);
            else if (slot == 1) Kindle(hand);
            else                Great(hand);
        }

        /// <summary>The bare guard, or a ward held in the hand, goes up. Lowering it is silent.</summary>
        public void Ward(bool up)
        {
            if (up && !_warding) _out.Play(Of(CastSound.WardUp));
            _warding = up;
        }

        /// <summary>A cast that was not paid for: nothing in the hand.</summary>
        public void Fizzle(HandSide hand)
        {
            FromHand(CastSound.Fizzle, hand);
            _out.Play(SoundCue.EnergyEmpty, PanOf(hand));
        }

        // ── Landing: call at the instant it counts ────────────────────────────

        /// <param name="weight">0 to 1: how hard.</param>
        public void Landed(float weight, bool onGuard)
        {
            float volume = Between(LightVolume, 1f, Math.Min(1f, weight / HeavyHit));
            if (onGuard) { _out.Play(Of(CastSound.HitGuard), volume: volume); return; }
            _out.Play(Of(weight >= HeavyHit ? CastSound.HitHeavy : CastSound.HitArmour), volume: volume);
            if (weight >= VoiceFrom) _out.Play(SoundCue.RevenantHurt, delay: GuardStepDelay);
        }

        public void Finisher()
        {
            _out.Play(Of(CastSound.HitHeavy));
            Staggered();
        }

        // ── The conjured weapon ───────────────────────────────────────────────

        /// <summary>Taken up in a hand, or let go on purpose. Shatter and Dissipate end it by themselves.</summary>
        public void Conjure(HandSide hand, bool held)
        {
            if (held == (_weaponHand >= 0)) return;
            if (!held)
            {
                FromHand(CastSound.LetGo, (HandSide)_weaponHand);
                DropWeapon();
                return;
            }
            _weaponHand = VoiceOf(hand);
            _out.Release(HeldVoices.Rest + _weaponHand);
            FromHand(CastSound.Conjure, hand);
            _out.Hold(HeldVoices.Weapon, Of(CastSound.WeaponRest), PanOf(hand), 1f, 0f);
        }

        public void Cut(HandSide hand, Slash way, bool heavy)
            => _out.Play(Of(CastSound.Cut), way == Slash.Left ? -HandPan : way == Slash.Right ? HandPan : PanOf(hand),
                         heavy ? HeavyCutPitch : 1f);

        /// <summary>What is left of the weapon, 0 to 1: its hum sinks and thins with it.</summary>
        public void WeaponLeft(float left)
        {
            if (_weaponHand >= 0) _out.SetHeld(HeldVoices.Weapon, Between(WeaponWornLevel, 1f, left), Between(WeaponWornPitch, 1f, left));
        }

        /// <summary>It is nearly spent: the last moment to shatter it.</summary>
        public void WeaponThin() => _out.Play(Of(CastSound.WeaponThin), WeaponPan);

        public void Shatter()
        {
            _out.Play(Of(CastSound.Shatter));
            DropWeapon();
        }

        public void Dissipate()
        {
            _out.Play(Of(CastSound.Dissipate), WeaponPan);
            DropWeapon();
        }

        private float WeaponPan => _weaponHand < 0 ? 0f : PanOf((HandSide)_weaponHand);

        private void DropWeapon()
        {
            _weaponHand = -1;
            _out.Release(HeldVoices.Weapon);
            Rest();
        }

        // ── Drawing energy, and its price ─────────────────────────────────────

        public void DrawStarted()
        {
            if (_drawStep >= 0) return;
            _drawStep = 0;
            _out.Hold(HeldVoices.Draw, Of(CastSound.Draw), 0f, DrawLowPitch, 0f);
            _out.SetHeld(HeldVoices.Draw, DrawQuiet, DrawLowPitch);
        }

        /// <summary>A step was drawn: the breath deepens and a note climbs, four times and then no more.</summary>
        public void DrawStep()
        {
            DrawStarted();
            _drawStep = Math.Min(_drawStep + 1, LastStep);
            float deep = _drawStep / (float)LastStep;
            _out.SetHeld(HeldVoices.Draw, Between(DrawQuiet, 1f, deep), Between(DrawLowPitch, DrawHighPitch, deep));
            _out.Play(SoundCue.DrawStep, pitch: StepPitch[_drawStep - 1]);
        }

        /// <summary>There is no more to draw.</summary>
        public void DrawFull() => _out.Play(SoundCue.DrawFull);

        /// <param name="broken">A blow or a rush ended it, not the player.</param>
        public void DrawEnded(bool broken)
        {
            if (_drawStep < 0) return;
            _drawStep = -1;
            _out.Release(HeldVoices.Draw);
            if (broken) _out.Play(SoundCue.DrawBroken);
        }

        /// <summary>Energy as a share of full. Running low is told once, and again only after it has been well filled.</summary>
        public void Energy(float share)
        {
            if (share >= EnergyLowRearms) _energyWarned = false;
            else if (share < GameConfig.EnergyLowThreshold && !_energyWarned)
            {
                _energyWarned = true;
                _out.Play(SoundCue.EnergyLow);
            }
        }

        // ── The player's body ─────────────────────────────────────────────────

        public void Steps(Step step)
        {
            SoundCue cue = step == Step.Duck ? SoundCue.Duck : step == Step.Back ? SoundCue.StepBack : SoundCue.Sidestep;
            _out.Play(cue, step == Step.Left ? -StepPan : step == Step.Right ? StepPan : 0f);
        }

        /// <summary>Its steel beats the player's attack aside.</summary>
        public void PlayerThrown()
        {
            _out.Play(SoundCue.GuardSolid);
            _out.Play(SoundCue.BladePass, delay: GuardStepDelay);
        }

        /// <summary>Health as a share of full: near death a heartbeat, faster and closer the less is left.</summary>
        public void Health(float share)
        {
            bool near = share > 0f && share < HeartFrom;
            if (near != _heartbeat)
            {
                _heartbeat = near;
                if (near) _out.Hold(HeldVoices.Heart, SoundCue.NearDeath, 0f, 1f, 0f);
                else      _out.Release(HeldVoices.Heart);
            }
            if (near) _out.SetHeld(HeldVoices.Heart, Between(1f, HeartQuiet, share / HeartFrom), Between(HeartFast, 1f, share / HeartFrom));
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private SoundCue Of(CastSound cast) => CastSounds.Of(_element, cast);

        private void FromHand(CastSound cast, HandSide hand) => _out.Play(Of(cast), PanOf(hand), PitchOf(hand));

        private static int   VoiceOf(HandSide hand) => hand == HandSide.Right ? 1 : 0;
        private static float PanOf(HandSide hand)   => hand == HandSide.Left ? -HandPan : hand == HandSide.Right ? HandPan : 0f;
        private static float PitchOf(HandSide hand) => hand == HandSide.Right ? RightHandPitch : 1f;
        private static float PanOf(Blow blow)       => blow == Blow.Left ? -SidePan : blow == Blow.Right ? SidePan : 0f;
        private static float Between(float from, float to, float share) => from + (to - from) * Math.Min(1f, Math.Max(0f, share));
    }
}
