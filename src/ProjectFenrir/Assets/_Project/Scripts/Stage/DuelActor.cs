using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Fenrir.Stage
{
    /// <summary>
    /// The enemy on the stage: picks the clip, keeps its blows on the rules' beat, carries one movement
    /// into the next, keeps it turned towards the player and makes the blade, and only the blade, glow as a
    /// blow draws near. Uses the creature's model when there is one and the stand-in until then.
    /// </summary>
    public sealed class DuelActor : MonoBehaviour
    {
        // How long one movement goes on inside the next. A blow takes what its tell can spare.
        private const float BlowBlendShare = 0.45f, BlowBlendLeast = 0.16f, BlowBlendMost = 0.36f;
        private const float BlowJoinShare = 0.65f;    // of the tell: by then the old movement is gone, however far off it was
        private const float LongestJoin   = 0.55f;
        private const float QuickJoin     = 0.20f;    // out of one blow into another that no link was made for
        private const float ReadyInClip   = 0.24f;    // a blow's own clip stands ready this long before it draws back
        private const float ReactBlend    = 0.11f;
        private const float StanceBlend   = 0.38f;
        private const float OpenBlend     = 0.28f;

        // It leans out of a cut, is driven back by the great ones, and never stops facing the player.
        private const float SlipSeconds   = 0.42f, SlipAside = 0.10f, SlipBack = 0.10f, SlipLean = 19f;
        private const float DrivenStiffness = 1.15f, DrivenDamping = 0.95f, DrivenMetres = 0.55f;
        private const float FacingShare   = 0.85f, FacingRate = 5.5f;

        // Between strings it is never still: it draws off, circles, and stands a moment.
        private const float Standoff      = 2.4f;     // metres: the furthest it keeps away
        private const float RangeSlack    = 0.15f;
        private const float ProwlFrom     = 0.5f;
        private const float CircleWidest  = 0.75f, CircleLeast = 0.9f, CircleMost = 2.0f, PauseLeast = 0.5f, PauseMost = 1.3f;
        private const float PlainSpeed    = 0.65f, SpeedUp = 3.2f;       // metres per second, and per second again
        private const float HurryMost     = 1.7f, HurryOver = 1.2f;      // of its own pace, when it is this many metres off
        private const float LeastStride   = 0.35f;
        private const float ClosedBy      = 0.80f;    // of a blow's tell: the way is closed before it lands
        private const float RushFrom      = 0.7f, RunBlend = 0.16f;       // metres that make a run worth it
        private const float ShiftSpeed    = 2.4f, ShiftUp = 9f;     // metres per second, and per second again, while its arms do something else

        // From here to contact it is committed: the blade goes where the player was.
        private const float CommitSeconds = 0.26f, CommittedAfter = 0.20f;
        private const float TenseDegrees  = 1.6f, TenseRate = 1.3f, TenseEase = 6f;    // the life in a body that hangs gathered

        private const float HeatSeconds   = 0.55f;    // the blade reaches full heat over this long before contact
        private const float HeatCooling   = 3.2f;     // per second
        private const float HeavyHeat     = 1.5f;
        private const float VeinsLent     = 0.45f;    // the share of the armour's fire that goes into the blade at full heat
        private const float BladeDarkens  = 0.12f, BladeDarkest = 0.08f;     // seconds, and what is left of its cracks, while the other hand throws
        private const float CheckedSeconds = 0.26f;   // how much of being knocked aside a blade shows that is only thrown back
        // A blade that is met stops where it is met. Seconds of its clip, about the contact, in which that place is looked for.
        private const float MetBefore     = 0.024f, MetAfter = 0.012f, PassesAfter = 0.05f;
        private const int   MetLooks      = 6, MetHalvings = 4;
        private const float AwayCosts     = 12f;      // for each second off the contact, against the distance: a claw goes a little out of its way rather than let the blade leap back
        private const float PassesBy      = 0.05f;    // a blade that comes no nearer than this is not held up
        private const float AsideJoins    = 0.05f, AsideWithin = 0.12f;    // seconds: how long the change to being thrown aside takes at the least, and how far into that movement it may begin
        private const int   AsideLooks    = 8;
        private const float ReboundClip   = 0.17f, ReboundSeconds = 0.22f;    // of a blow that goes back the way it came
        // The next blow of a string is drawn from where the guard threw the last one, not straight back through the guard.
        private const float BounceSeconds = 0.15f, BounceNeeds = 0.45f;     // and how long a tell must be to spare that
        private const float HurtSeconds   = 0.45f;
        private const float DeathBurnsAfter   = 4.9f;
        private const float DeathBurnSeconds  = 2.4f;

        private static readonly Color BlowHeat  = new Color(1.00f, 0.42f, 0.10f);
        // Cannot be guarded: a colour nothing else on the stage has.
        private static readonly Color HeavyHeatColour = new Color(1.00f, 0.08f, 0.10f) * 1.5f;

        private IActorBody _body;
        private PoseBlend _blend;

        private string _clip = ActorClips.Idle;
        private string _stance = ActorClips.Idle;
        private float  _time;
        private bool   _dead;
        private string _bridge;       // played once, between what it is doing and its stance

        private Vector3 _home;
        private float _back, _aside, _range, _closeBack, _closeAside, _slipSide, _slipLeft, _facing;
        private float _speed, _stride = 1f, _roamLeft;
        private int _circling;                        // -1 left, 1 right, 0 standing
        private Steps _rush;                          // null for a creature that has none
        private Footing _feet;
        private Spring3 _driven = new Spring3(DrivenStiffness, DrivenDamping);

        private bool  _blowing;
        private BlowPacing _pacing;
        private float _blowElapsed, _blowUntil, _heatMost, _tense;
        private float _heat, _hurt, _veins, _bladeVeins, _dark;
        private bool  _throws;
        private float _leaveAt = float.MaxValue;      // seconds into a clip that is not played to its end

        public IActorBody Body => _body;
        /// <summary>The hand without the sword, for what it throws.</summary>
        public Transform OffHand { get; private set; }
        /// <summary>What it is doing is a throw, from the first moment of the warning on.</summary>
        public bool Throwing => _blowing && _throws;
        public bool UsesModel => _body is ModelBody;
        public string Clip => _clip;
        public float ClipTime => _time;
        /// <summary>How fast the blade is moving at the player, 0..1: how bright its trail should be.</summary>
        public float Swinging { get; private set; }

        public static DuelActor Create(Transform host, string creature, StageMaterials materials, Vector3 at)
        {
            var root = new GameObject(creature);
            root.transform.SetParent(host, false);
            root.transform.localPosition = at;
            var actor = root.AddComponent<DuelActor>();
            actor._home = at;
            actor._body = (IActorBody)ModelBody.TryCreate(creature, root.transform, materials) ?? new StandInBody(root.transform, materials);
            actor._blend = new PoseBlend(actor._body.Joints, actor._body.BladeTip);
            actor.OffHand = Array.Find(actor._body.Joints, joint => joint.name.ToLowerInvariant().Replace('_', '.').Contains("hand.l")) ?? actor._body.Chest;
            if (actor._body.Has(ActorClips.Rush)) actor._rush = new Steps(actor._body, ActorClips.Rush, root.transform);
            foreach (Material m in actor._body.Skin.All) m.SetFloat(StageMaterials.Id.ShadowGround, at.y);
            actor._veins = actor._body.Skin.Metal.GetFloat(StageMaterials.Id.Veins);
            actor._bladeVeins = actor._body.Skin.Blade.GetFloat(StageMaterials.Id.Veins);
            actor._feet = Footing.For(actor._body.Joints);
            actor.Advance(0f);
            return actor;
        }

        // ── Where it stands ───────────────────────────────────────────────────

        /// <summary>Metres behind its mark: 0 is where its blows reach the player.</summary>
        public float Distance => _back;

        /// <summary>A clip it stands or walks in went on from one of its seconds to another.</summary>
        public System.Action<string, float, float> Walked { private get; set; }

        /// <summary>Where it waits before the two have met.</summary>
        public float Furthest => Standoff;

        /// <summary>On its feet and whole, this far behind its mark, at ease or on guard.</summary>
        public void Wait(float metres, bool onGuard)
        {
            _blowing = _pulled = _dead = false;
            _kindling = 1f;
            _bridge  = null;
            _stance  = onGuard ? ActorClips.Guard : ActorClips.Idle;
            _slipLeft = _hurt = _heat = _deadFor = _facing = _aside = _speed = _tense = _roamLeft = 0f;
            _circling = 0;
            _driven  = new Spring3(DrivenStiffness, DrivenDamping);
            _flinchAge = float.PositiveInfinity;
            _flinchFrom = _flinchTo = Vector3.zero;
            _back    = _range = metres;
            foreach (Material m in _body.Skin.All)
            {
                m.SetFloat(StageMaterials.Id.Burn, 0f);
                m.SetFloat(StageMaterials.Id.ShadowAlpha, ShadowAlpha);
            }
            _blend = new PoseBlend(_body.Joints, _body.BladeTip);
            _feet?.Forget();
            Play(_stance, 0f);
            Advance(0f);
        }

        /// <summary>
        /// How far behind its mark it should be. It walks there when nothing else is going on; a blow
        /// closes whatever is left of the way by itself.
        /// </summary>
        public void Range(float metres) => _range = Mathf.Clamp(metres, 0f, Standoff);

        /// <summary>Seconds it needs to walk from where it is to where it should be.</summary>
        public float SecondsToRange => Mathf.Abs(_range - _back) / SpeedOf(_range < _back ? ActorClips.StalkForward : ActorClips.StalkBack);

        private float SpeedOf(string clip) => _body.Has(clip) && _body.Timing(clip).Speed > 0f ? _body.Timing(clip).Speed : PlainSpeed;

        private bool Roams => !_dead && _bridge == null && ActorClips.Loops(_clip) && _stance != ActorClips.Open && _stance != ActorClips.Idle;

        // The clip steps on the spot at a known speed; it is played as much faster or slower as the body moves.
        private void Roam(float seconds)
        {
            float off = _range - _back;
            bool walks = _clip == ActorClips.StalkBack || _clip == ActorClips.StalkForward;
            string clip;
            if (Mathf.Abs(off) > (walks ? RangeSlack * 0.3f : RangeSlack))
            {
                clip = off < 0f ? ActorClips.StalkForward : ActorClips.StalkBack;
                _circling = 0;
                _roamLeft = 0f;
            }
            else if (_range < ProwlFrom) clip = ActorClips.Guard;
            else
            {
                _roamLeft -= seconds;
                if (_circling != 0 && Mathf.Abs(_aside) > CircleWidest && (int)Mathf.Sign(_aside) == _circling) _roamLeft = 0f;
                if (_roamLeft <= 0f)
                {
                    // Stands and goes in turn, back towards the middle when it has gone far.
                    _circling = _circling != 0 ? 0 : Mathf.Abs(_aside) > CircleWidest * 0.4f ? -(int)Mathf.Sign(_aside) : Random.value < 0.5f ? -1 : 1;
                    _roamLeft = _circling == 0 ? Random.Range(PauseLeast, PauseMost) : Random.Range(CircleLeast, CircleMost);
                }
                clip = _circling < 0 ? ActorClips.StalkLeft : _circling > 0 ? ActorClips.StalkRight : ActorClips.Prowl;
            }

            bool moves = clip != ActorClips.Guard && clip != ActorClips.Prowl;
            float pace = SpeedOf(clip) * (_circling == 0 ? Mathf.Lerp(1f, HurryMost, Mathf.Abs(off) / HurryOver) : 1f);
            _speed  = Mathf.MoveTowards(_clip == clip ? _speed : 0f, moves ? pace : 0f, SpeedUp * seconds);
            _stride = moves ? Mathf.Max(LeastStride, _speed / SpeedOf(clip)) : 1f;
            if (_circling != 0) _aside += _circling * _speed * seconds;
            else if (moves)     _back = Mathf.MoveTowards(_back, _range, _speed * seconds);

            if (!_body.Has(clip)) clip = ActorClips.Guard;
            _stance = clip;
            if (_clip != clip) Play(clip, StanceBlend);
        }

        /// <summary>Leans out of a cut: 1 to the right of the screen, -1 to the left.</summary>
        public void Slip(float side)
        {
            _slipSide = side;
            _slipLeft = SlipSeconds;
        }

        // A hit is felt whatever its arms are doing: the body is knocked aside over its feet within three frames
        // and comes back, laid over the movement under way, whose own time it does not touch.
        private const float FlinchIn = 0.05f, FlinchBack = 0.12f;      // seconds
        private const float FlinchAside = 0.75f;                       // of it goes to the side, the rest away from the player
        private const float FlinchLeans = 0.6f;                        // of it comes from leaning at the ankles, the rest from the whole body
        private const float ChestHeight = 1.35f, FlinchTurns = 90f;    // metres; degrees of the chest for each metre
        private Vector3 _flinchFrom, _flinchTo;
        private float _flinchAge = float.PositiveInfinity;

        /// <param name="way">Where it is knocked on the screen: -1 left, 1 right, 0 straight back.</param>
        /// <param name="metres">How far, at the chest.</param>
        public void Knock(int way, float metres)
        {
            _flinchFrom = Flinched;
            _flinchTo   = new Vector3(way * FlinchAside, 0f, way == 0 ? 1f : Mathf.Sqrt(1f - FlinchAside * FlinchAside)) * metres;
            _flinchAge  = 0f;
        }

        private Vector3 Flinched => _flinchAge < FlinchIn
            ? Vector3.Lerp(_flinchFrom, _flinchTo, Mathf.Sin(_flinchAge / FlinchIn * Mathf.PI * 0.5f))
            : _flinchTo * Mathf.Exp((FlinchIn - _flinchAge) / FlinchBack);

        /// <summary>Seconds of the picture until the blow under way arrives; no end when there is none.</summary>
        public float UntilContact => _blowing && _blowElapsed < _blowUntil ? _blowUntil - _blowElapsed : float.PositiveInfinity;

        /// <summary>Driven back by a blow, and then comes forward again. 1 is the most.</summary>
        public void Drive(float share) => _driven.Push(Vector3.forward * (DrivenMetres * share));

        private void Stand(float seconds, Vector3 player)
        {
            _driven.Advance(seconds);
            _slipLeft = Mathf.Max(0f, _slipLeft - seconds);
            float lean = Mathf.Sin(_slipLeft / SlipSeconds * Mathf.PI) * _slipSide;
            Vector3 at = _home + new Vector3(_aside + lean * SlipAside, 0f, _back + Rushed + Mathf.Abs(lean) * SlipBack + Mathf.Max(0f, _driven.Value.z));
            Vector3 flinch = Flinched;
            at += flinch * (1f - FlinchLeans);

            bool committed = _blowing && _blowElapsed > _blowUntil - CommitSeconds && _blowElapsed < _blowUntil + CommittedAfter;
            if (!committed && !_dead)
            {
                Vector3 to = player - at;
                float wanted = to.z < 0f ? Mathf.Atan2(-to.x, -to.z) * Mathf.Rad2Deg * FacingShare : 0f;
                _facing = Mathf.Lerp(wanted, _facing, Mathf.Exp(-FacingRate * seconds));
            }
            transform.localPosition = at;
            transform.localRotation = Quaternion.Euler(new Vector3(flinch.z, 0f, -flinch.x) * (FlinchLeans / ChestHeight * Mathf.Rad2Deg)) * Quaternion.Euler(0f, -_facing, -lean * SlipLean);
        }

        // ── What it does ──────────────────────────────────────────────────────

        /// <summary>The pose it falls back to when nothing else is going on.</summary>
        public void Stand(string stance, float blend = StanceBlend)
        {
            _stance = stance;
            if (!_blowing && ActorClips.Loops(_clip) && _clip != stance) Play(stance, blend);
        }

        // A blow is shown as one stretch of time made of two clips: what is left of the movement it comes
        // out of, and its own. Its pacing knows only the stretch.
        private string _lead, _main;                  // _lead is null when there is nothing to come out of
        private float  _leadFrom, _leadLasts, _mainFrom;
        private Blow   _blow;
        private bool   _pulled, _closes;
        private float  _kindling = 1f, _kindled = 1f;

        /// <summary>The ember in it burns this many times as high from now on.</summary>
        public void Kindle(float times) => _kindling = times;
        private readonly Dictionary<string, List<string>> _takes = new();

        /// <summary>A take of this clip, never the same twice running; null when the creature has none.</summary>
        private string Take(string clip)
        {
            if (!_takes.TryGetValue(clip, out List<string> takes))
            {
                takes = new List<string>();
                foreach (string take in ActorClips.Takes(clip)) if (_body.Has(take)) takes.Add(take);
                _takes[clip] = takes;
            }
            if (takes.Count == 0) return null;
            // The last one shown stands at the end and is left out of the draw.
            int pick = Random.Range(0, Mathf.Max(1, takes.Count - 1));
            string chosen = takes[pick];
            takes.RemoveAt(pick);
            takes.Add(chosen);
            return chosen;
        }

        public void Strike(Blow blow, float untilContact, bool canBeGuarded)
        {
            string lead = null, main = null;
            float leadFrom = 0f, leadLasts = 0f, mainFrom = 0f, join = 0f;
            if (_blowing && _clip == _main && _blowElapsed >= _blowUntil)
            {
                // Out of the swing of the last blow, which is played until it is spent.
                main      = Take(ActorClips.Link(_blow, blow));
                leadLasts = _body.Timing(_clip).Chain - _time;
                if (main == null) mainFrom = ReadyInClip;
                if (main != null && leadLasts > 0f) (lead, leadFrom) = (_clip, _time);
                else (leadLasts, join) = (0f, QuickJoin);
            }
            else if (_clip == ActorClips.Rush && !_blowing)
            {
                main = Take(ActorClips.RushInto(blow));
                if (main != null) (lead, leadFrom, leadLasts) = (_clip, _time, Mathf.Max(0f, _body.Timing(_clip).Chain - _time));
            }
            else if (_pulled) mainFrom = ReadyInClip;       // it is drawn back already
            _bounceLeft = BounceLeft(untilContact);
            Begin(lead, leadFrom, leadLasts, main ?? Take(ActorClips.For(blow)), mainFrom, join, untilContact);
            _blow     = blow;
            _throws   = false;
            _heatMost = canBeGuarded ? 1f : HeavyHeat;
            _guardable = canBeGuarded;
            _body.Skin.Blade.SetColor(StageMaterials.Id.HeatColor, canBeGuarded ? BlowHeat : HeavyHeatColour);
        }

        /// <summary>Throws something from where it stands: it leaves the hand after this many seconds. False when it cannot.</summary>
        public bool Throw(float untilItLeaves)
        {
            string clip = Take(ActorClips.Thrown);
            if (clip == null) return false;
            _bounceLeft = 0f;
            Begin(null, 0f, 0f, clip, 0f, 0f, untilItLeaves);
            _heatMost = 0f;
            _throws   = true;
            _closes   = false;
            return true;
        }

        private void Begin(string lead, float leadFrom, float leadLasts, string main, float mainFrom, float join, float untilContact)
        {
            bool goesOn  = lead != null && lead == _clip;
            (_lead, _leadFrom, _leadLasts, _main, _mainFrom) = (lead, leadFrom, leadLasts, main, mainFrom);
            _pacing      = BlowPacing.Fit(leadLasts + _body.Timing(main).Contact - mainFrom, untilContact);
            _blowElapsed = 0f;
            _blowUntil   = Mathf.Max(untilContact, 0f);
            _blowing     = true;
            _pulled      = false;
            _bridge      = null;
            _stance      = ActorClips.Guard;
            _closes      = true;
            _stopsAt     = float.NaN;
            _rebound     = -1f;
            _leaveAt     = float.MaxValue;
            _closeBack   = _back;
            _closeAside  = _aside;
            _speed       = 0f;
            float start  = _pacing.Start;
            int ground   = Ground(_clip, lead ?? main);
            Find(start);
            if (_bounceLeft > 0f) return;           // the blow is taken up once it has been thrown back
            if (goesOn && start <= 0f) return;      // the same movement, still under way
            float blend  = join > 0f ? join : Mathf.Clamp(untilContact * BlowBlendShare, BlowBlendLeast, BlowBlendMost);
            _blend.Change(ahead => PoseAt(start + ahead), blend, Mathf.Max(blend, untilContact * BlowJoinShare), ground);
            Settle();
        }

        /// <summary>The joint that carries a run over the ground, when one of these two movements is a run; otherwise -1.</summary>
        private int Ground(string from, string to) => _rush != null && (from == ActorClips.Rush || to == ActorClips.Rush) ? _rush.Joint : -1;

        // Which clip this moment of the stretch falls in. A link begins in the very pose its lead ends in.
        private void Find(float at)
            => (_clip, _time) = _lead != null && at < _leadLasts ? (_lead, _leadFrom + at) : (_main, _mainFrom + at - _leadLasts);

        private void PoseAt(float at)
        {
            if (_lead != null && at < _leadLasts) _body.Pose(_lead, _leadFrom + at);
            else _body.Pose(_main, _mainFrom + at - _leadLasts);
        }

        /// <summary>A run carries the body over the ground itself; taking that away leaves it to cover just what there is to cover.</summary>
        private float Rushed => _clip == ActorClips.Rush && _rush != null ? -_rush.Left(_time) : 0f;

        private float RunLeft => Mathf.Clamp01(_rush.Left(_time) / _rush.Travel);

        /// <summary>How high the movement holds a foot: near nothing when it should stand still. 0 the left, 1 the right.</summary>
        internal float FootHeight(int leg) => _feet?.Height(leg) ?? 0f;

        internal string FootDoing(int leg) => _feet?.Doing(leg) ?? "";

        /// <summary>Sets off at a run for where its blows reach. A creature that cannot, or is there already, does nothing.</summary>
        public void Run()
        {
            if (_rush == null || _blowing || _dead || _clip == ActorClips.Rush || _back < RushFrom) return;
            _bridge = null;
            (_runBack, _runAside) = (_back, _aside);
            Play(ActorClips.Rush, RunBlend);
        }
        private float _runBack, _runAside;

        /// <summary>Breaks off a blow and stands ready for the next.</summary>
        public void Pull()
        {
            _blowing = false;
            _pulled  = true;
            _stance  = ActorClips.Guard;
            Play(_stance, StanceBlend);
        }

        /// <summary>Its blow is met as it lands, and the blade goes back the way it came.</summary>
        public void Aside(Blow blow)
        {
            // Made from the very pose the blow meets the player in, except for those that share another's.
            bool same = _blowing && OwnAside(blow);
            string clip = Take(ActorClips.Aside(blow));
            React(clip, ActorClips.Guard, 0f, same ? AsideJoins : ReactBlend, same ? NearestIn(clip) : 0f);
        }

        private static bool OwnAside(Blow blow) => blow == Blow.Left || blow == Blow.Right || blow == Blow.Overhead;

        // The moment of being thrown aside in which the blade is nearest to where it is now.
        private float NearestIn(string clip)
        {
            Vector3 tip = _body.BladeTip.position;
            float best = float.MaxValue, at = 0f;
            for (int i = 0; i <= AsideLooks; i++)
            {
                float time = AsideWithin * i / AsideLooks;
                _body.Pose(clip, time);
                float off = (_body.BladeTip.position - tip).sqrMagnitude;
                if (off < best) (best, at) = (off, time);
            }
            return at;
        }

        /// <summary>Its blow bounces off a guard: the blade goes back too, but not far, and it has it in hand again at once.</summary>
        /// <param name="off">As in <see cref="Met"/>, for the guard as this blow bends it.</param>
        public void Checked(Blow blow, Func<Vector3, Vector3, float> off)
        {
            if (_throws) return;
            StopWhereMet(off, first: true);
            if (_blowing && _clip == _main && !OwnAside(blow))
            {
                // No clip was made for these: it goes back the way it came.
                _blowing     = _pulled = false;
                _bridge      = null;
                _stance      = ActorClips.Guard;
                _rebound     = 0f;
                _reboundFrom = _time;
                return;
            }
            Aside(blow);
            _leaveAt = _time + CheckedSeconds;
        }
        private float _rebound = -1f, _reboundFrom;      // seconds since it was thrown back; below 0 when it was not

        private void Rebound(float seconds)
        {
            Swinging = 0f;
            _rebound += seconds;
            float left = Mathf.Clamp01(1f - _rebound / ReboundSeconds);
            _time = ReboundAt(_rebound);
            if (left <= 0f) Play(_stance, StanceBlend);
        }

        private float ReboundAt(float seconds)
        {
            float left = Mathf.Clamp01(1f - seconds / ReboundSeconds);
            return Mathf.Max(0f, _reboundFrom - ReboundClip * (1f - left * left));
        }

        // What is left of being thrown back when the next blow begins; none after anything else.
        private float BounceLeft(float untilContact)
        {
            bool back = _rebound >= 0f;
            if (_blowing || untilContact < BounceNeeds || !back && _leaveAt == float.MaxValue) return 0f;
            (_bounce, _bouncesBack) = (_clip, back);
            _bounceAt = back ? _rebound : _time;
            return BounceSeconds - (back ? _rebound : _time - (_leaveAt - CheckedSeconds));
        }
        private string _bounce;
        private bool   _bouncesBack;
        private float  _bounceAt, _bounceLeft;

        // The blow keeps its own time meanwhile, so it lands when it is due.
        private void Bounce(float seconds)
        {
            _bounceLeft -= seconds;
            _bounceAt   += seconds;
            if (_bounceLeft > 0f)
            {
                _body.Pose(_bounce, _bouncesBack ? ReboundAt(_bounceAt) : _bounceAt);
                return;
            }
            float from = _blowElapsed - seconds, left = _blowUntil - from;
            _blend.Change(ahead => PoseAt(_pacing.At(from + ahead)), Mathf.Clamp(left * BlowBlendShare, BlowBlendLeast, BlowBlendMost), left * BlowJoinShare);
            _body.Pose(_clip, _time);
        }

        /// <summary>Its blow is caught by a claw where the two are nearest, and thrown aside from there.</summary>
        public void Caught(Blow blow, Func<Vector3, Vector3, float> off)
        {
            StopWhereMet(off, first: false);
            Aside(blow);
        }

        /// <summary>
        /// How far a blade between two places, hilt first, is from what the player holds up against it: 0 or less once it
        /// touches. Null while nothing is held up. Its blow then stops there by itself, or it would be seen to go through
        /// in the last frame before the rules say that it was blocked.
        /// </summary>
        public Func<Vector3, Vector3, float> Met { private get; set; }
        private float _stopsAt = float.NaN;
        private bool  _guardable;

        // What is shown of the movement under way: all of it, unless something stands in the way.
        private float Reached()
        {
            if (Met == null || !_blowing || _throws || !_guardable || _clip != _main) return _time;
            float contact = _body.Timing(_main).Contact;
            if (_time < contact - MetBefore || _time > contact + PassesAfter) return _time;
            if (!(_stopsAt < float.MaxValue))
            {
                _stopsAt = WhereMet(Met, first: true);
                if (float.IsPositiveInfinity(_stopsAt) || OffAt(_stopsAt, Met) > PassesBy) _stopsAt = float.PositiveInfinity;
            }
            return Mathf.Min(_time, _stopsAt);
        }

        private float OffAt(float time, Func<Vector3, Vector3, float> off)
        {
            _body.Pose(_main, time);
            return off(_body.BladeBase.position, _body.BladeTip.position);
        }

        /// <param name="first">The first moment it touches; otherwise the one in which it is nearest.</param>
        private float WhereMet(Func<Vector3, Vector3, float> off, bool first)
        {
            float contact = _body.Timing(_main).Contact, from = contact - MetBefore, to = contact + MetAfter, step = (MetBefore + MetAfter) / MetLooks, least = float.PositiveInfinity, at = float.PositiveInfinity;
            float Gap(float time) => time < from || time > to ? float.PositiveInfinity : OffAt(time, off) + (first ? 0f : Mathf.Abs(time - contact) * AwayCosts);
            for (int i = 0; i <= MetLooks; i++)
            {
                float time = Mathf.Min(from + step * i, to), gap = Gap(time);
                if (gap < least) (least, at) = (gap, time);
                if (!first || gap > 0f) continue;
                if (i == 0) return time;
                float before = time - step;
                for (int n = 0; n < MetHalvings; n++)
                {
                    float middle = (before + time) * 0.5f;
                    if (Gap(middle) <= 0f) time = middle; else before = middle;
                }
                return time;
            }
            for (int n = 0; n < MetHalvings && !float.IsPositiveInfinity(at); n++)
            {
                step *= 0.5f;
                float sooner = Gap(at - step), later = Gap(at + step);
                if (sooner < least && sooner <= later) (least, at) = (sooner, at - step);
                else if (later < least) (least, at) = (later, at + step);
            }
            return at;
        }

        // Shown at once: this frame has not been drawn yet, and has the blade past the place already.
        private void StopWhereMet(Func<Vector3, Vector3, float> off, bool first)
        {
            if (!_blowing || _throws || _clip != _main) return;
            float at = WhereMet(off, first);
            if (!float.IsPositiveInfinity(at)) _time = at;
            _body.Pose(_main, _time);
            _blend.Apply(0f);
            _blend.Still();
            Settle();
        }

        /// <summary>Marked by a hit that does not stop it.</summary>
        public void Flinch(float hurt) => _hurt = Mathf.Max(_hurt, hurt);

        /// <summary>Gathers itself, once it has got over a great blow if it is still reeling from one.</summary>
        public void Recover()
        {
            _stance = ActorClips.Guard;
            if (_clip == ActorClips.FinisherHit) _bridge = ActorClips.Recover;
            else React(ActorClips.Recover, ActorClips.Guard, 0f, OpenBlend);
        }

        /// <summary>Hurt while it is open: another take of the same hit each time.</summary>
        public void Reel(Slash way, string then, float hurt) => React(Take(ActorClips.For(way)), then, hurt);

        /// <summary>Its guard is hit or broken from one side of the screen: -1 the left, 1 the right, 0 neither.</summary>
        public void Jolt(string clip, int side, string then, float hurt = 0f)
        {
            string sided = ActorClips.From(clip, side);
            React(_body.Has(sided) ? sided : clip, then, hurt);
        }

        /// <summary>Whatever it was doing is cut short by this.</summary>
        /// <param name="from">Seconds into the clip at which it begins.</param>
        public void React(string clip, string then, float hurt = 0f, float blend = ReactBlend, float from = 0f)
        {
            _blowing = _pulled = false;
            _bridge  = null;
            _stance  = then;
            _hurt    = Mathf.Max(_hurt, hurt);
            Play(clip, blend, from);
        }

        public void Gesture(string clip)
        {
            if (_blowing) return;
            Play(clip, StanceBlend);
        }

        public void Die()
        {
            React(ActorClips.Death, ActorClips.Death, 1f);
            _dead = true;
        }

        private void Play(string clip, float blend, float from = 0f)
        {
            int ground = Ground(_clip, clip);
            _clip   = clip;
            _time   = from;
            _rebound = -1f;
            _bounceLeft = 0f;
            _stride = 1f;
            _leaveAt = float.MaxValue;
            if (blend <= 0f) return;
            _blend.Change(ahead => _body.Pose(clip, from + ahead), blend, LongestJoin, ground);
            Settle();
        }

        // A change may come after this frame has been set out. The joints are as they were; where the body
        // stands and what its feet do go by the new movement, and must be put right before anybody looks.
        private void Settle()
        {
            Stand(0f, _player);
            _feet?.Advance(0f, _dead);
        }
        private Vector3 _player;

        /// <summary>It takes a hit, or stands open after one: its feet stay where they are as long as its legs reach.</summary>
        private bool Struck => !_blowing && !_dead && (_clip == _stance ? _stance == ActorClips.Open : _clip != ActorClips.Rush && !ActorClips.Loops(_clip));

        // ── Time ──────────────────────────────────────────────────────────────

        /// <param name="player">Where the player's eyes are, in the place's own space; it turns to face them.</param>
        /// <param name="felt">Seconds that pass for a hit it has just taken: that goes on while the picture stands still.</param>
        public void Advance(float seconds, Vector3? player = null, float? felt = null)
        {
            _flinchAge += felt ?? seconds;
            if (_blowing) AdvanceBlow(seconds);
            else
            {
                if (_clip == ActorClips.Rush) (_back, _aside) = (_runBack * RunLeft, _runAside * RunLeft);
                else if (Roams) Roam(seconds);
                else if (!_dead && _stance != ActorClips.Open)
                {
                    float off = Mathf.Abs(_range - _back);
                    _speed = Mathf.MoveTowards(_speed, Mathf.Min(ShiftSpeed, off * ShiftUp), ShiftUp * seconds);
                    _back  = Mathf.MoveTowards(_back, _range, _speed * seconds);
                }
                if (_rebound >= 0f) Rebound(seconds);
                else AdvanceClip(seconds * _stride);
            }
            if (_bounceLeft > 0f) Bounce(seconds);
            else _body.Pose(_clip, Reached());
            _blend.Apply(seconds);
            Tense(seconds);
            Vector3 flinch = Flinched * FlinchTurns;
            _body.Chest.rotation = Quaternion.Euler(flinch.z, 0f, -flinch.x) * _body.Chest.rotation;
            _player = player ?? _home + Vector3.back;
            Stand(seconds, _player);
            _feet?.Advance(seconds, _dead, Struck, UntilContact);
            Colour(seconds);
        }

        // Muscles about to let go are never quite still.
        private void Tense(float seconds)
        {
            bool gathered = _blowing && _pacing.Gathered(_blowElapsed);
            _tense = Mathf.MoveTowards(_tense, gathered ? 1f : 0f, TenseEase * seconds);
            if (_tense <= 0f) return;
            float t = _blowElapsed * TenseRate, most = TenseDegrees * 2f * _tense;
            _body.Chest.localRotation *= Quaternion.Euler((StageNoise.Value(t, 2f, 0f) - 0.5f) * most, (StageNoise.Value(t, 7f, 0f) - 0.5f) * most, 0f);
        }

        private void AdvanceBlow(float seconds)
        {
            _blowElapsed += seconds;
            Find(_pacing.At(_blowElapsed));
            if (_closes)
            {
                float left = _lead == ActorClips.Rush
                    ? _clip == _lead ? RunLeft / Mathf.Max(0.01f, _rush.Left(_leadFrom) / _rush.Travel) : 0f
                    : 1f - Mathf.SmoothStep(0f, 1f, _blowElapsed / Mathf.Max(0.05f, _blowUntil * ClosedBy));
                _back  = _closeBack * left;
                _aside = _closeAside * left;
            }

            ClipTiming timing = _body.Timing(_clip);
            Swinging = _clip == _main && !_throws ? Mathf.Clamp01(1f - Mathf.Abs(_time - timing.Contact - SwingCentre) / SwingHalf) : 0f;
            if (_clip != _main || _time < timing.Length) return;
            _blowing = false;
            Swinging = 0f;
            Play(_stance, StanceBlend);
        }
        private const float SwingCentre = 0.02f, SwingHalf = 0.24f;    // seconds of clip about contact

        private void AdvanceClip(float seconds)
        {
            Swinging = 0f;
            float from = _time, length = Mathf.Min(_body.Timing(_clip).Length, _leaveAt);
            _time += seconds;
            Walked?.Invoke(_clip, from, _time < length ? _time : ActorClips.Loops(_clip) ? _time % length : length);
            if (_time < length) return;
            if (ActorClips.Loops(_clip) && _clip == _stance) _time %= length;
            else if (_dead) _time = length;
            else if (_bridge != null)
            {
                string bridge = _bridge;
                _bridge = null;
                Play(bridge, OpenBlend);
            }
            else Play(_stance, _stance == ActorClips.Open ? OpenBlend : StanceBlend);
        }

        private float _deadFor;

        private void Colour(float seconds)
        {
            bool near = _blowing && _blowElapsed < _blowUntil + 0.12f;
            float target = near ? _heatMost * Mathf.Clamp01(1f - (_blowUntil - _blowElapsed) / HeatSeconds) : 0f;
            _heat = target > _heat ? target : Mathf.Max(target, _heat - HeatCooling * seconds);
            _hurt = Mathf.Max(0f, _hurt - seconds / HurtSeconds);
            _body.Skin.Blade.SetFloat(StageMaterials.Id.Heat, _heat);
            _body.Skin.Body.SetFloat(StageMaterials.Id.Hurt, _hurt);
            _body.Skin.Cloth.SetFloat(StageMaterials.Id.Hurt, _hurt);

            if (!Mathf.Approximately(_kindled, _kindling))
            {
                _kindled = Mathf.MoveTowards(_kindled, _kindling, seconds / KindleSeconds);
                _body.Skin.Ember.SetFloat(StageMaterials.Id.Glow, _kindled);
            }
            // A warning is read off the blade, so the cracks in the armour burn lower while it heats.
            _body.Skin.Metal.SetFloat(StageMaterials.Id.Veins, _veins * _kindled * (1f - VeinsLent * Mathf.Clamp01(_heat)));

            // A throw is told by the hand that holds the fire; a sword that glows meanwhile would be taken for the blow.
            _dark = Mathf.MoveTowards(_dark, Throwing ? 1f : 0f, seconds / BladeDarkens);
            _body.Skin.Blade.SetFloat(StageMaterials.Id.Veins, _bladeVeins * Mathf.Lerp(1f, BladeDarkest, _dark));

            if (!_dead) return;
            _deadFor += seconds;
            float burn = Mathf.Clamp01((_deadFor - DeathBurnsAfter) / DeathBurnSeconds);
            foreach (Material m in _body.Skin.All)
            {
                m.SetFloat(StageMaterials.Id.Burn, burn);
                m.SetFloat(StageMaterials.Id.ShadowAlpha, ShadowAlpha * (1f - burn));
            }
        }
        private const float ShadowAlpha = 0.7f, KindleSeconds = 0.8f;

        private void OnDestroy() => (_body as IDisposable)?.Dispose();

        /// <summary>How much of its way a clip that covers ground has still to go, read off the body itself.</summary>
        private sealed class Steps
        {
            private const int   Samples = 48;
            private const float Whole   = 0.8f;    // the joint that covers this share of the way is the one that carries the rest

            private readonly float[] _left = new float[Samples + 1];
            private readonly float _length;

            public int Joint { get; } = -1;
            public float Travel { get; }

            public Steps(IActorBody body, string clip, Transform root)
            {
                ClipTiming timing = body.Timing(clip);
                (_length, Travel) = (timing.Length, Mathf.Max(0.01f, timing.Travel));
                Transform[] joints = body.Joints;
                float Behind(int i) => root.InverseTransformPoint(joints[i].position).z;

                body.Pose(clip, _length);
                var end = new float[joints.Length];
                for (int i = 0; i < end.Length; i++) end[i] = Behind(i);
                body.Pose(clip, 0f);
                for (int i = 0; i < end.Length && Joint < 0; i++)
                    if (Behind(i) - end[i] > Travel * Whole) Joint = i;
                for (int s = 0; s <= Samples && Joint >= 0; s++)
                {
                    body.Pose(clip, _length * s / Samples);
                    _left[s] = Mathf.Max(0f, Behind(Joint) - end[Joint]);
                }
            }

            public float Left(float time)
            {
                float at = Mathf.Clamp01(time / _length) * Samples;
                int s = Mathf.Min((int)at, Samples - 1);
                return Mathf.Lerp(_left[s], _left[s + 1], at - s);
            }
        }
    }
}
