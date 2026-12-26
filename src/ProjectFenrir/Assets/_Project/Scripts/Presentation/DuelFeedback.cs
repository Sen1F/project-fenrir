using System;
using System.Collections.Generic;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Stage;
using Hand = Fenrir.Casting.Hand;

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
        // A rush says first that it is one, and in its last part which blow it carries.
        private const float RushTellsBlowFrom = 0.45f;
        // From the end of its notice until that part, as near as can be known before it has picked a string.
        private const float RushClosesIn      = 0.27f;
        private const float WhiteWarnSeconds  = 1f;
        private const float MendedFrom        = 0.02f;   // less than this is the guard's own slow return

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

        // A caster on the stage.
        private readonly float[] _gatherFrom = new float[2], _gatherFor = new float[2];
        private bool  _greatGathering, _greatFull;
        private bool  _rushComes, _rushString;      // it has been heard to rush; the string under way is a rush
        private int   _blowToTell = -1;             // the enemy whose rush has yet to say which blow it carries
        private bool  _landedHard;                  // the last landing was as heavy as a finisher sounds
        private bool  _drawnFull, _whiteWarned;
        private float _whiteSince;
        private float _guardSeen;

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
            _greatGathering = _greatFull = _rushComes = _rushString = _landedHard = _drawnFull = _whiteWarned = false;
            _blowToTell = -1;
            _guardSeen = engine.Front?.GuardFraction ?? 0f;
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
                case DuelEventType.CastLanded when (CastShape)e.Detail == CastShape.Great:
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
            if (EndsABlow(e.Type)) _blowToTell = -1;
            if (_engine.IsCaster && HearCasting(e)) return;

            switch (e.Type)
            {
                case DuelEventType.StringStarted:
                    _rushString = (StringUse)e.Detail == StringUse.Rush;
                    break;
                case DuelEventType.TelegraphStarted:     BlowBegins(e);                   break;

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
                    _rushComes = false;
                    Stage.BlowStopped();
                    if (e.Enemy != _engine.FrontIndex) break;
                    _openingTotal  = e.Amount;
                    _openingWarned = false;
                    Stage.Opened();
                    break;
                case DuelEventType.OpeningEnded:         Stage.OpeningClosed();           break;
                case DuelEventType.EnemyStaggered:       Stage.Staggered();               break;
                case DuelEventType.PhaseChanged:
                case DuelEventType.EnemyChanged:         Stage.Changes();                 break;
                case DuelEventType.PunishAnswered:       Stage.EnemySlips();              break;
                case DuelEventType.EnemyDied:            Stage.EnemyDies();               break;
                case DuelEventType.PlayerDied:
                    _over = true;
                    Stage.PlayerDies();
                    break;
                case DuelEventType.Won:                  _out.ReleaseAll();               break;
            }
        }

        private HandSide _lastHand = HandSide.Left;

        /// <summary>Without a caster's hands in the rules, light casts go left and right in turn.</summary>
        private HandSide NextHand() => _lastHand = _lastHand == HandSide.Left ? HandSide.Right : HandSide.Left;

        private static Blow BlowOf(StrikeSide side, bool heavy) => heavy ? Blow.Heavy : side switch
        {
            StrikeSide.Left   => Blow.Left,
            StrikeSide.Right  => Blow.Right,
            StrikeSide.Low    => Blow.Low,
            StrikeSide.Thrust => Blow.Thrust,
            _                 => Blow.Overhead,
        };

        private static bool EndsABlow(DuelEventType type) => type switch
        {
            DuelEventType.StrikeDodged  or DuelEventType.StrikeBlocked   or DuelEventType.StrikePerfectBlocked
            or DuelEventType.StrikeParried or DuelEventType.StrikeReflected or DuelEventType.StrikeHitPlayer
            or DuelEventType.StrikeInterrupted or DuelEventType.BlowFeinted or DuelEventType.OpeningStarted
            or DuelEventType.EnemyDied or DuelEventType.PlayerDied or DuelEventType.Won => true,
            _ => false,
        };

        private void BlowBegins(DuelEvent e)
        {
            _stalled.Remove(e.Enemy);
            _blowToTell = -1;
            bool rushes = _rushString && e.Detail == 0 && e.Amount > RushTellsBlowFrom;
            if (_engine.Enemies[e.Enemy].CurrentStrike.Projectile) Stage.ShardStarted(e.Amount);
            else if (!rushes) Stage.BlowStarted(BlowOf(e.Side, e.Flag), e.Amount);
            else
            {
                if (!_rushComes) Stage.Rushes(e.Amount - RushTellsBlowFrom);
                _blowToTell = e.Enemy;
            }
            _rushComes = false;
        }

        /// <summary>The last part of a rush: now the blow it carries gathers as it always does.</summary>
        private void WatchRush()
        {
            if (_blowToTell < 0) return;
            DuelEnemy enemy = _engine.Enemies[_blowToTell];
            float left = (1f - enemy.TelegraphProgress) * enemy.WindupSeconds;
            if (left > RushTellsBlowFrom) return;
            _blowToTell = -1;
            Stage.BlowStarted(BlowOf(enemy.CurrentStrike.Side, enemy.CurrentStrike.Unblockable), left);
        }

        // ── The caster on the stage ───────────────────────────────────────────

        /// <summary>
        /// A cast is heard twice, leaving the hand and landing, each from its own event. True if the
        /// event has been dealt with here, which includes those of the sword that say it a second time.
        /// </summary>
        private bool HearCasting(DuelEvent e)
        {
            HandSide hand = HandOf(e.Side);
            switch (e.Type)
            {
                case DuelEventType.PlayerJabHit:
                case DuelEventType.PlayerSlashHit:
                case DuelEventType.PlayerHeavyHit:
                case DuelEventType.AttackDeflected:
                case DuelEventType.CounterHit:
                    return true;

                case DuelEventType.CastGathering:
                    int gathering = hand == HandSide.Right ? 1 : 0;
                    _gatherFrom[gathering] = _engine.Time - GameConfig.StreamAfterSeconds;   // the hold it grew out of counts
                    _gatherFor[gathering]  = e.Amount;
                    return true;
                case DuelEventType.CastReleased:         Released(hand, (CastShape)e.Detail, (CastWay)e.Count); return true;
                case DuelEventType.CastLanded:           Landed(hand, (CastShape)e.Detail, onGuard: !e.Flag);   return true;
                case DuelEventType.CastEnded:
                    Stage.Gather(hand, 0f);
                    if ((CastEnd)e.Count == CastEnd.Fizzled) Stage.Fizzle(hand);
                    return true;

                // A pour is heard from its stream; any other spell when it is paid for and let go.
                case DuelEventType.SpellCast:
                    if (!Pours(e.Detail)) Stage.Spell(hand, e.Detail, e.Flag);
                    return true;
                case DuelEventType.SpellLanded:          SpellLanded(hand, e);            return true;
                case DuelEventType.StreamStarted:        Stage.Stream(hand, true);        return true;
                case DuelEventType.StreamEnded:
                    Stage.Stream(hand, false);
                    if (e.Count == (int)CastEnd.Fizzled) Stage.Fizzle(hand);
                    return true;

                case DuelEventType.SpellChosen:          Stage.Choose(hand, KindOf(_engine.SpellAt(e.Detail))); return true;

                case DuelEventType.WeaponConjured:       Stage.Conjure(hand, true);       return true;
                case DuelEventType.WeaponFading:         Stage.WeaponThin();              return true;
                case DuelEventType.WeaponDropped:
                    if (e.Flag)             Stage.Shatter();
                    else if (e.Detail != 0) Stage.Dissipate();
                    else                    Stage.Conjure(hand, false);
                    return true;

                case DuelEventType.ChannelStarted:       DrawStarts(e.Detail == (int)StringUse.Rush); return true;
                case DuelEventType.ChannelStep:
                    if (e.Amount > 0f) Stage.DrawStep();
                    if (_engine.Energy >= GameConfig.EnergyMax && !_drawnFull) { _drawnFull = true; Stage.DrawFull(); }
                    return true;
                // The rules end it in the same instant as the blow that threw the player off balance.
                case DuelEventType.ChannelEnded:         Stage.DrawEnded(broken: e.Flag || _engine.IsReeling); return true;

                case DuelEventType.StatusChanged when e.Enemy == _engine.FrontIndex: Stage.Marks(_engine.Marks);              return true;
                case DuelEventType.StatusSpent   when e.Enemy == _engine.FrontIndex: Stage.Marks(_engine.Marks, spent: true); return true;

                case DuelEventType.TemperChanged:
                    if (e.Flag) Stage.WhiteOut((Heat)e.Detail);
                    else        Stage.Heat((Heat)e.Detail);
                    _whiteSince  = _engine.Time;
                    _whiteWarned = false;
                    return true;

                // A finisher bites as hard as the great cast does; after one of those only the enemy is left to hear.
                case DuelEventType.Finisher when _landedHard: Stage.Staggered();          return true;
                default:                                 return false;
            }
        }

        private void Released(HandSide hand, CastShape shape, CastWay way)
        {
            switch (shape)
            {
                case CastShape.Bolt:   Stage.Bolt(hand);                             break;
                case CastShape.Sweep:  Stage.Shape(hand, SlashOf(way));              break;
                case CastShape.Weapon: Stage.Cut(hand, SlashOf(way), heavy: false);  break;
                case CastShape.Great when hand != HandSide.Both:     // one hand: the held cut that shatters the weapon
                    Stage.Gather(hand, 0f);
                    Stage.Cut(hand, Slash.Down, heavy: true);
                    break;
                case CastShape.Great:  Stage.Great(hand);                            break;
                // A gathered spell was heard when it was paid for, an instant ago.
            }
        }

        private void Landed(HandSide hand, CastShape shape, bool onGuard)
        {
            _landedHard = shape == CastShape.Great;
            if (shape == CastShape.Great && hand != HandSide.Both) return;     // the weapon shatters now: that is the landing
            float weight = shape == CastShape.Great ? 1f : shape == CastShape.Bolt ? LightWeight : ShapedWeight;
            Stage.Landed(weight, onGuard);
        }

        private void SpellLanded(HandSide hand, DuelEvent e)
        {
            _landedHard = false;
            if (!Pours(e.Detail))
            {
                if (e.Amount <= 0f) return;      // it did its work on the caster
                _landedHard = true;
                Stage.Landed(1f, onGuard: !e.Flag);
                return;
            }

            // The rules stop the pour before its closing burst lands.
            if (hand != HandSide.Both && !_engine.Hands.IsStreaming((Hand)hand)) { Stage.PourBurst(hand); return; }
            Stage.PourStep(hand, e.Count);
            float guard = _engine.Enemies[e.Enemy].GuardFraction;
            if (!e.Flag && guard > _guardSeen + MendedFrom) Stage.GuardMends();
            _guardSeen = guard;
        }

        /// <summary>An enemy that waits answers drawing with its rush, which is heard from the moment it is provoked.</summary>
        private void DrawStarts(bool rushComes)
        {
            _drawnFull = false;
            Stage.DrawStarted();
            DuelEnemy front = _engine.Front;
            if (!rushComes || _rushComes || front == null || front.State != EnemyState.Idle) return;
            _rushComes = true;
            Stage.Rushes(Math.Max(0f, front.StateTimer) + RushClosesIn);
        }

        private void WatchCasting()
        {
            Caster hands = _engine.Hands;
            bool great = hands.GatheringGreat;
            if (great)
            {
                HandSide hand = (HandSide)hands.InHand(Hand.Left).Hand;
                if (!_greatGathering) { Stage.Gather(HandSide.Left, 0f); Stage.Gather(HandSide.Right, 0f); }
                Stage.Gather(hand, Math.Max(hands.GreatProgress, float.Epsilon));
                if (hands.GreatReady && !_greatFull) Feel(HapticCue.Light);
                _greatFull = hands.GreatReady;
            }
            else
            {
                _greatFull = false;
                for (int i = 0; i < 2; i++)
                {
                    Cast cast = hands.InHand((Hand)i);
                    bool gathers = cast != null && cast.Shape == CastShape.Burst && cast.Phase == CastPhase.Gather;
                    Stage.Gather((HandSide)i, gathers ? Math.Min(1f, (_engine.Time - _gatherFrom[i]) / Math.Max(_gatherFor[i], 1e-3f)) : 0f);
                }
            }
            _greatGathering = great;
            Stage.WeaponLeft(_engine.WeaponLeft);

            // White flares out after a set time, unless it cools first; only the flare is announced.
            Temper temper = _engine.Temper;
            if (temper == null || !temper.AtTop || _whiteWarned || temper.Definition.TopSeconds <= 0f) return;
            float left = _whiteSince + temper.Definition.TopSeconds - _engine.Time;
            if (left > WhiteWarnSeconds || temper.NextChangeIn < left - 0.01f) return;
            _whiteWarned = true;
            Stage.WhiteEnding();
        }

        private bool Pours(int slot) => slot >= 0 && _engine.SpellAt(slot)?.Delivery == CastDelivery.Pour;

        private static SpellKind KindOf(SpellDefinition spell)
        {
            if (spell == null) return SpellKind.Element;
            if (spell.Delivery == CastDelivery.Pour) return SpellKind.Pours;
            foreach (SpellEffect effect in spell.Effects)
            {
                if (effect.Type == SpellEffectType.Empower) return SpellKind.Strengthens;
                if (effect.Type == SpellEffectType.Reflect || effect.Type == SpellEffectType.Shield) return SpellKind.Ward;
            }
            return SpellKind.Gathers;
        }

        private static HandSide HandOf(StrikeSide side)
            => side == StrikeSide.Left ? HandSide.Left : side == StrikeSide.Right ? HandSide.Right : HandSide.Both;

        private static Slash SlashOf(CastWay way) => way switch
        {
            CastWay.Left    => Slash.Left,
            CastWay.Right   => Slash.Right,
            CastWay.Rising  => Slash.Up,
            _               => Slash.Down,
        };

        private void WatchStage(DuelEnemy front)
        {
            WatchRush();
            if (_engine.IsCaster) WatchCasting();
            Stage.Ward(_engine.IsBlocking);
            float health = _engine.PlayerMaxHp > 0f ? _engine.PlayerHp / _engine.PlayerMaxHp : 1f;
            Stage.Health(health);
            Stage.Energy(_engine.Energy / GameConfig.EnergyMax);
            if (front == null) return;
            float danger = HealthTension * Math.Max(0f, 1f - health / TensionFromHealth);
            _guardSeen = front.GuardFraction;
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
                    if (Stage == null || !_engine.IsCaster) WatchCharge();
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
}
