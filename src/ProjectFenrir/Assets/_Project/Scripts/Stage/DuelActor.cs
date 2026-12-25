using System;
using UnityEngine;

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
        private const float ReactBlend    = 0.11f;
        private const float StanceBlend   = 0.38f;
        private const float OpenBlend     = 0.28f;

        // It leans out of a cut, is driven back by the great ones, and never stops facing the player.
        private const float SlipSeconds   = 0.42f, SlipAside = 0.46f, SlipBack = 0.18f, SlipLean = 13f;
        private const float DrivenStiffness = 1.15f, DrivenDamping = 0.95f, DrivenMetres = 0.85f;
        private const float FacingShare   = 0.85f, FacingRate = 5.5f;
        private const float WalkRate      = 1.15f;    // of the clip's own speed
        private const float WalkEase      = 0.35f, WalkLeast = 0.25f;     // seconds of clip over which it slows to a stop
        private const float LeastWalk     = 0.15f;    // metres
        private const float ProwlFrom     = 0.6f;
        private const float SlideSpeed    = 1.6f, LongestStep = 2.4f;    // for a body whose steps are not known
        private const float ClosedBy      = 0.80f;    // of a blow's tell: the way is closed before it lands
        // From here to contact it is committed: the blade goes where the player was.
        private const float CommitSeconds = 0.26f, CommittedAfter = 0.20f;

        private const float HeatSeconds   = 0.55f;    // the blade reaches full heat over this long before contact
        private const float HeatCooling   = 3.2f;     // per second
        private const float HeavyHeat     = 1.5f;
        private const float HurtSeconds   = 0.45f;
        private const float DeathBurnsAfter   = 1.0f;
        private const float DeathBurnSeconds  = 2.4f;

        /// <summary>How far from its mark each moment of a walking clip has the body, read off the body itself.</summary>
        private struct StepsOfClip
        {
            private const int   Samples = 96;
            private const float Whole   = 0.8f;    // the joint that covers this share of the way is the one that carries the rest

            public int Joint { get; private set; }
            public bool Known => _left != null;
            private float[] _left;
            private float _length;

            public static StepsOfClip Of(IActorBody body, string clip, Transform root)
            {
                var steps = new StepsOfClip { Joint = -1 };
                ClipTiming timing = body.Timing(clip);
                if (timing.Travel <= 0f) return steps;
                Transform[] joints = body.Joints;
                float Behind(int i) => root.InverseTransformPoint(joints[i].position).z;

                body.Pose(clip, timing.Length);
                var end = new float[joints.Length];
                for (int i = 0; i < end.Length; i++) end[i] = Behind(i);
                body.Pose(clip, 0f);
                for (int i = 0; i < end.Length && steps.Joint < 0; i++)
                    if (Behind(i) - end[i] > timing.Travel * Whole) steps.Joint = i;
                if (steps.Joint < 0) return steps;

                steps._length = timing.Length;
                steps._left   = new float[Samples + 1];
                float least = float.MaxValue;
                for (int s = 0; s <= Samples; s++)
                {
                    body.Pose(clip, timing.Length * s / Samples);
                    least = Mathf.Min(least, Mathf.Max(0f, Behind(steps.Joint) - end[steps.Joint]));
                    steps._left[s] = least;
                }
                return steps;
            }

            public float Left(float time)
            {
                float at = Mathf.Clamp01(time / _length) * Samples;
                int s = Mathf.Min((int)at, Samples - 1);
                return Mathf.Lerp(_left[s], _left[s + 1], at - s);
            }

            /// <summary>The first moment it is this near.</summary>
            public float TimeAt(float metres)
            {
                for (int s = 0; s < Samples; s++)
                    if (_left[s + 1] <= metres + 0.001f)
                        return _length * (s + (_left[s] > metres ? Mathf.InverseLerp(_left[s], _left[s + 1], metres) : 0f)) / Samples;
                return _length;
            }
        }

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
        private float _back, _range, _closeFrom, _slipSide, _slipLeft, _facing;
        private bool _walking;
        private StepsOfClip _steps;
        private Spring3 _driven = new Spring3(DrivenStiffness, DrivenDamping);

        private bool  _blowing;
        private BlowPacing _pacing;
        private float _blowElapsed, _blowUntil, _heatMost;
        private float _heat, _hurt;

        public IActorBody Body => _body;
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
            actor._steps = StepsOfClip.Of(actor._body, ActorClips.Approach, root.transform);
            foreach (Material m in actor._body.Skin.All) m.SetFloat(StageMaterials.Id.ShadowGround, at.y);
            actor.Advance(0f);
            return actor;
        }

        // ── Where it stands ───────────────────────────────────────────────────

        /// <summary>Metres behind its mark: 0 is where its blows reach the player.</summary>
        public float Distance => _walking ? _steps.Left(_time) : _back;

        /// <summary>The furthest it can stand and still walk up to its mark step by step.</summary>
        public float Furthest => _body.Timing(ActorClips.Approach).Travel;

        /// <summary>On its feet and whole, this far behind its mark, at ease or on guard.</summary>
        public void Wait(float metres, bool onGuard)
        {
            _blowing = _dead = _walking = false;
            _held = _bridge = null;
            _stance  = onGuard ? ActorClips.Guard : ActorClips.Idle;
            _slipLeft = _hurt = _heat = _deadFor = _facing = 0f;
            _driven  = new Spring3(DrivenStiffness, DrivenDamping);
            _back    = _range = metres;
            foreach (Material m in _body.Skin.All)
            {
                m.SetFloat(StageMaterials.Id.Burn, 0f);
                m.SetFloat(StageMaterials.Id.ShadowAlpha, ShadowAlpha);
            }
            _blend = new PoseBlend(_body.Joints, _body.BladeTip);
            Play(_stance, 0f);
            Advance(0f);
        }

        /// <summary>
        /// How far behind its mark it should be. It walks there when nothing else is going on; a blow
        /// closes whatever is left of the way by itself.
        /// </summary>
        public void Range(float metres) => _range = Mathf.Clamp(metres, 0f, Mathf.Max(Furthest, LongestStep));

        /// <summary>Seconds it needs to walk from where it is to where it should be.</summary>
        public float SecondsToRange => _steps.Known ? Mathf.Abs(_steps.TimeAt(_range) - _steps.TimeAt(Distance)) / WalkRate : Mathf.Abs(_range - _back) / SlideSpeed;

        // Every step of the approach is planted where it falls, so any stretch of the way is a stretch
        // of that clip, and the way back is the same steps taken backwards.
        private void Walk(float seconds)
        {
            if (!_steps.Known) { _back = Mathf.MoveTowards(_back, _range, SlideSpeed * seconds); return; }
            if (!_walking)
            {
                if (Mathf.Abs(_range - _back) < LeastWalk) return;
                float from = _steps.TimeAt(_back);
                _back    = 0f;
                _walking = true;
                Play(ActorClips.Approach, StanceBlend, from, ground: true);
            }
            float to = _steps.TimeAt(_range);
            float rate = WalkRate * Mathf.Clamp01(Mathf.Abs(to - _time) / WalkEase + WalkLeast);
            _time = Mathf.MoveTowards(_time, to, rate * seconds);
            if (Mathf.Abs(_time - to) > 0.001f) return;
            _stance = Resting;
            StopWalking();
            Play(_stance, StanceBlend, 0f, ground: true);
        }

        private void StopWalking()
        {
            if (!_walking) return;
            _back    = _steps.Left(_time);
            _walking = false;
        }

        private string Resting => _back > ProwlFrom && _body.Has(ActorClips.Prowl) ? ActorClips.Prowl : ActorClips.Guard;

        /// <summary>Leans out of a cut: 1 to the right of the screen, -1 to the left.</summary>
        public void Slip(float side)
        {
            _slipSide = side;
            _slipLeft = SlipSeconds;
        }

        /// <summary>Driven back by a blow, and then comes forward again. 1 is the most.</summary>
        public void Drive(float share) => _driven.Push(Vector3.forward * (DrivenMetres * share));

        private void Stand(float seconds, Vector3 player)
        {
            _driven.Advance(seconds);
            _slipLeft = Mathf.Max(0f, _slipLeft - seconds);
            float lean = Mathf.Sin(_slipLeft / SlipSeconds * Mathf.PI) * _slipSide;
            Vector3 at = _home + new Vector3(lean * SlipAside, 0f, _back + Mathf.Abs(lean) * SlipBack + Mathf.Max(0f, _driven.Value.z));

            bool committed = _blowing && _held == null && _blowElapsed > _blowUntil - CommitSeconds && _blowElapsed < _blowUntil + CommittedAfter;
            if (!committed && !_dead)
            {
                Vector3 to = player - at;
                float wanted = to.z < 0f ? Mathf.Atan2(-to.x, -to.z) * Mathf.Rad2Deg * FacingShare : 0f;
                _facing = Mathf.Lerp(wanted, _facing, Mathf.Exp(-FacingRate * seconds));
            }
            transform.localPosition = at;
            transform.localRotation = Quaternion.Euler(0f, -_facing, -lean * SlipLean);
        }

        // ── What it does ──────────────────────────────────────────────────────

        /// <summary>The pose it falls back to when nothing else is going on.</summary>
        public void Stand(string stance, float blend = StanceBlend)
        {
            _stance = stance;
            if (!_blowing && ActorClips.Loops(_clip) && _clip != stance) Play(stance, blend);
        }

        public void Strike(Blow blow, float untilContact, bool canBeGuarded)
        {
            string clip = ActorClips.For(blow);
            // Out of the swing of the last blow, if the creature knows how.
            if (_blowing && _held == null && _blowElapsed >= _blowUntil)
            {
                string link = ActorClips.Link(_blow, blow);
                if (_body.Has(link)) clip = link;
            }
            _blow        = blow;
            _pacing      = BlowPacing.Fit(_body.Timing(clip).Contact, untilContact);
            _blowElapsed = 0f;
            _blowUntil   = Mathf.Max(untilContact, 0f);
            _blowing     = true;
            _bridge      = null;
            _stance      = ActorClips.Guard;
            _heatMost    = canBeGuarded ? 1f : HeavyHeat;
            _blowBlend   = Mathf.Clamp(untilContact * BlowBlendShare, BlowBlendLeast, BlowBlendMost);
            _body.Skin.Blade.SetColor(StageMaterials.Id.HeatColor, canBeGuarded ? BlowHeat : HeavyHeatColour);
            _held        = null;
            bool walked  = _walking;
            StopWalking();
            _closeFrom   = _back;
            if (walked && _pacing.Hold > 0f) Play(_stance, StanceBlend, 0f, ground: true);
            if (_pacing.Hold <= 0f) Play(clip, _blowBlend, _pacing.Start, ground: walked, most: _blowUntil * BlowJoinShare);
            else _held = clip;
        }
        private string _held;
        private Blow   _blow;
        private float  _blowBlend;

        /// <summary>Breaks off a blow and stands ready for the next.</summary>
        public void Pull()
        {
            _blowing = false;
            _held    = null;
            _stance  = ActorClips.Guard;
            Play(_stance, StanceBlend);
        }

        /// <summary>Marked by a hit that does not stop it.</summary>
        public void Flinch(float hurt) => _hurt = Mathf.Max(_hurt, hurt);

        /// <summary>Gathers itself, once it has got over a great blow if it is still reeling from one.</summary>
        public void Recover()
        {
            _stance = ActorClips.Guard;
            if (_clip == ActorClips.FinisherHit) _bridge = ActorClips.Recover;
            else React(ActorClips.Recover, ActorClips.Guard);
        }

        /// <summary>Whatever it was doing is cut short by this.</summary>
        public void React(string clip, string then, float hurt = 0f)
        {
            _blowing = false;
            _held    = _bridge = null;
            _stance  = then;
            _hurt    = Mathf.Max(_hurt, hurt);
            bool walked = _walking;
            StopWalking();
            Play(clip, ReactBlend, 0f, ground: walked);
        }

        public void Gesture(string clip)
        {
            if (_blowing || _walking) return;
            Play(clip, StanceBlend);
        }

        public void Die()
        {
            React(ActorClips.Death, ActorClips.Death, 1f);
            _dead = true;
        }

        /// <param name="ground">The ground is counted from another spot from here on.</param>
        private void Play(string clip, float blend, float from = 0f, bool ground = false, float most = LongestJoin)
        {
            _clip = clip;
            _time = from;
            if (blend > 0f) _blend.Change(ahead => _body.Pose(clip, from + ahead), blend, most, ground ? _steps.Joint : -1);
        }

        // ── Time ──────────────────────────────────────────────────────────────

        /// <param name="player">Where the player's eyes are, in the place's own space; it turns to face them.</param>
        public void Advance(float seconds, Vector3? player = null)
        {
            if (_blowing) AdvanceBlow(seconds);
            else if (_walking || MayWalk) Walk(seconds);
            if (!_blowing && !_walking) AdvanceClip(seconds);
            _body.Pose(_clip, _time);
            _blend.Apply(seconds);
            Stand(seconds, player ?? _home + Vector3.back);
            Colour(seconds);
        }

        private bool MayWalk => !_dead && ActorClips.Loops(_clip) && _stance != ActorClips.Open && _stance != ActorClips.Idle;

        private void AdvanceBlow(float seconds)
        {
            float was = _blowElapsed;
            _blowElapsed += seconds;
            if (_closeFrom > 0f)
            {
                float gone = Mathf.SmoothStep(0f, 1f, _blowElapsed / Mathf.Max(0.05f, _blowUntil * ClosedBy));
                _back = _closeFrom * (1f - gone);
            }
            if (_held != null)
            {
                if (_blowElapsed < _pacing.Hold) { AdvanceClip(seconds); return; }
                string clip = _held;
                _held = null;
                Play(clip, _blowBlend, _pacing.Start, most: (_blowUntil - _blowElapsed) * BlowJoinShare);
            }

            float contact = _body.Timing(_clip).Contact, length = _body.Timing(_clip).Length;
            _time = _pacing.At(_blowElapsed);
            Swinging = Mathf.Clamp01(1f - Mathf.Abs(_time - contact - SwingCentre) / SwingHalf);
            if (_time < length || was >= _blowElapsed) return;
            _blowing = false;
            Swinging = 0f;
            Play(_stance, StanceBlend);
        }
        private const float SwingCentre = 0.02f, SwingHalf = 0.24f;    // seconds of clip about contact

        private void AdvanceClip(float seconds)
        {
            Swinging = 0f;
            _time += seconds;
            float length = _body.Timing(_clip).Length;
            if (_time < length) return;
            if (_stance == ActorClips.Guard || _stance == ActorClips.Prowl) _stance = Resting;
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
            bool near = _blowing && _held == null && _blowElapsed < _blowUntil + 0.12f;
            float target = near ? _heatMost * Mathf.Clamp01(1f - (_blowUntil - _blowElapsed) / HeatSeconds) : 0f;
            _heat = target > _heat ? target : Mathf.Max(target, _heat - HeatCooling * seconds);
            _hurt = Mathf.Max(0f, _hurt - seconds / HurtSeconds);
            _body.Skin.Blade.SetFloat(StageMaterials.Id.Heat, _heat);
            _body.Skin.Body.SetFloat(StageMaterials.Id.Hurt, _hurt);
            _body.Skin.Cloth.SetFloat(StageMaterials.Id.Hurt, _hurt);

            if (!_dead) return;
            _deadFor += seconds;
            float burn = Mathf.Clamp01((_deadFor - DeathBurnsAfter) / DeathBurnSeconds);
            foreach (Material m in _body.Skin.All)
            {
                m.SetFloat(StageMaterials.Id.Burn, burn);
                m.SetFloat(StageMaterials.Id.ShadowAlpha, ShadowAlpha * (1f - burn));
            }
        }
        private const float ShadowAlpha = 0.7f;

        private void OnDestroy() => (_body as IDisposable)?.Dispose();
    }
}
