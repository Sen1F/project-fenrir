using System;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The enemy on the stage: picks the clip, keeps its blows on the rules' beat, blends from pose to
    /// pose and makes the blade glow as a blow draws near. Uses the creature's model when there is one
    /// and the stand-in until then.
    /// </summary>
    public sealed class DuelActor : MonoBehaviour
    {
        private const float BlowBlend     = 0.14f;
        private const float ReactBlend    = 0.05f;
        private const float StanceBlend   = 0.22f;
        private const float OpenBlend     = 0.16f;

        private const float HeatSeconds   = 0.55f;    // the blade reaches full heat over this long before contact
        private const float HeatCooling   = 3.2f;     // per second
        private const float HeavyHeat     = 1.5f;
        private const float HurtSeconds   = 0.45f;
        private const float DeathBurnsAfter   = 1.0f;
        private const float DeathBurnSeconds  = 2.4f;

        private static readonly Color BlowHeat  = new Color(1.00f, 0.42f, 0.10f);
        // Cannot be guarded: a colour nothing else on the stage has.
        private static readonly Color HeavyHeatColour = new Color(1.00f, 0.08f, 0.10f) * 1.5f;

        private IActorBody _body;
        private Vector3[] _fromPositions;
        private Quaternion[] _fromRotations;
        private float _blend = 1f, _blendSeconds;

        private string _clip = ActorClips.Idle;
        private string _stance = ActorClips.Idle;
        private float  _time;
        private bool   _dead;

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
            actor._body = (IActorBody)ModelBody.TryCreate(creature, root.transform, materials) ?? new StandInBody(root.transform, materials);
            actor._fromPositions = new Vector3[actor._body.Joints.Length];
            actor._fromRotations = new Quaternion[actor._body.Joints.Length];
            foreach (Material m in actor._body.Skin.All) m.SetFloat(StageMaterials.Id.ShadowGround, at.y);
            actor.Advance(0f);
            return actor;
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
            _pacing      = BlowPacing.Fit(_body.Timing(clip).Contact, untilContact);
            _blowElapsed = 0f;
            _blowUntil   = Mathf.Max(untilContact, 0f);
            _blowing     = true;
            _stance      = ActorClips.Guard;
            _heatMost    = canBeGuarded ? 1f : HeavyHeat;
            _body.Skin.Metal.SetColor(StageMaterials.Id.HeatColor, canBeGuarded ? BlowHeat : HeavyHeatColour);
            if (_pacing.Hold <= 0f) Play(clip, BlowBlend, _pacing.Start);
            else _held = clip;
        }
        private string _held;

        /// <summary>Whatever it was doing is cut short by this.</summary>
        public void React(string clip, string then, float hurt = 0f)
        {
            _blowing = false;
            _held    = null;
            _stance  = then;
            _hurt    = Mathf.Max(_hurt, hurt);
            Play(clip, ReactBlend);
        }

        public void Gesture(string clip)
        {
            if (!_blowing) Play(clip, StanceBlend);
        }

        public void Die()
        {
            React(ActorClips.Death, ActorClips.Death, 1f);
            _dead = true;
        }

        private void Play(string clip, float blend, float from = 0f)
        {
            Transform[] joints = _body.Joints;
            for (int i = 0; i < joints.Length; i++)
            {
                _fromPositions[i] = joints[i].localPosition;
                _fromRotations[i] = joints[i].localRotation;
            }
            _blend = 0f;
            _blendSeconds = blend;
            _clip = clip;
            _time = from;
        }

        // ── Time ──────────────────────────────────────────────────────────────

        public void Advance(float seconds)
        {
            if (_blowing) AdvanceBlow(seconds);
            else          AdvanceClip(seconds);

            _body.Pose(_clip, _time);
            _blend = _blendSeconds > 0f ? Mathf.Min(1f, _blend + seconds / _blendSeconds) : 1f;
            if (_blend < 1f)
            {
                float t = _blend * _blend * (3f - 2f * _blend);
                Transform[] joints = _body.Joints;
                for (int i = 0; i < joints.Length; i++)
                {
                    joints[i].localPosition = Vector3.Lerp(_fromPositions[i], joints[i].localPosition, t);
                    joints[i].localRotation = Quaternion.Slerp(_fromRotations[i], joints[i].localRotation, t);
                }
            }
            Colour(seconds);
        }

        private void AdvanceBlow(float seconds)
        {
            float was = _blowElapsed;
            _blowElapsed += seconds;
            if (_held != null)
            {
                if (_blowElapsed < _pacing.Hold) { AdvanceClip(seconds); return; }
                string clip = _held;
                _held = null;
                Play(clip, BlowBlend);
            }

            float contact = _body.Timing(_clip).Contact, length = _body.Timing(_clip).Length;
            _time = _blowElapsed < _blowUntil ? _pacing.At(_blowElapsed) : contact + (_blowElapsed - _blowUntil);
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
            if (ActorClips.Loops(_clip) && _clip == _stance) _time %= length;
            else if (_dead) _time = length;
            else Play(_stance, _stance == ActorClips.Open ? OpenBlend : StanceBlend);
        }

        private float _deadFor;

        private void Colour(float seconds)
        {
            bool near = _blowing && _held == null && _blowElapsed < _blowUntil + 0.12f;
            float target = near ? _heatMost * Mathf.Clamp01(1f - (_blowUntil - _blowElapsed) / HeatSeconds) : 0f;
            _heat = target > _heat ? target : Mathf.Max(target, _heat - HeatCooling * seconds);
            _hurt = Mathf.Max(0f, _hurt - seconds / HurtSeconds);
            _body.Skin.Metal.SetFloat(StageMaterials.Id.Heat, _heat);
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
