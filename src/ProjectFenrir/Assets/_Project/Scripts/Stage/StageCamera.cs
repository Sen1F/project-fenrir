using Fenrir.Presentation;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Fenrir.Stage
{
    /// <summary>
    /// The player's eyes. Holds one pose given to it (a fixed camera, or a step along a path) and adds
    /// the body's own weight on top: breathing, footfalls, steps off the line, and the kick of every
    /// blow given or taken, each of them sprung so that nothing starts or stops dead.
    /// </summary>
    public sealed class StageCamera : MonoBehaviour
    {
        // ── Lens ──────────────────────────────────────────────────────────────
        private const float NearClip       = 0.04f;
        private const float FarClip        = 160f;
        private const float WidestDesigned = 16f / 9f;   // narrower screens keep this much to either side
        private const int   Depth          = 10;

        // ── Body ──────────────────────────────────────────────────────────────
        private const float BreathSeconds  = 4.6f;
        private const float BreathRise     = 0.010f;
        private const float BreathTilt     = 0.22f;
        private const float DriftDegrees   = 0.35f;
        private const float DriftRate      = 0.16f;

        // Springs: stiffness is in cycles per second, damping is 1 where nothing overshoots.
        private const float StepStiffness  = 3.4f, StepDamping = 0.88f;
        private const float KickStiffness  = 4.4f, KickDamping = 0.52f;
        private const float ShakeDecay     = 7.5f;
        private const float ShakeRate      = 31f;
        private const float ShakeDegrees   = 1.7f;

        // ── Finish ────────────────────────────────────────────────────────────
        private const float BloomThreshold = 0.92f, BloomIntensity = 0.85f, BloomScatter = 0.62f;
        private const float VignetteAtRest = 0.30f, VignetteHurt = 0.24f, VignetteSmoothness = 0.55f;
        private const float HurtFade       = 1.9f;
        private const float Contrast       = 8f, Saturation = -10f, Exposure = 0.22f;
        private static readonly Color HurtColour = new Color(0.30f, 0.015f, 0.01f);

        private Camera _camera;
        private Transform _head;
        private Vignette _vignette;
        private VolumeProfile _profile;

        private Vector3 _position, _look;
        private float _fieldOfView = 50f;

        private Spring3 _step  = new Spring3(StepStiffness, StepDamping);
        private Spring3 _lean  = new Spring3(StepStiffness, StepDamping);
        private Spring3 _shove = new Spring3(KickStiffness, KickDamping);
        private Spring3 _kick  = new Spring3(KickStiffness, KickDamping);
        private Evading _evadeStep, _evadeLean;
        private Vector3 _bob;
        private float _bobRoll, _shake, _clock, _hurt;

        public Camera Camera => _camera;
        /// <summary>Things carried in the hands hang from this, a little behind the camera's own motion.</summary>
        public Transform Head => _head;
        /// <summary>How far the body is off its line, for the hands to lag behind.</summary>
        public Vector3 Sideways => _step.Value + _evadeStep.Value;
        public Vector3 Kick => _kick.Value;

        public static StageCamera Create(Transform host, StageQuality quality)
        {
            var root = new GameObject("StageCamera");
            root.transform.SetParent(host, false);
            var stage = root.AddComponent<StageCamera>();
            stage._head = root.transform;
            stage._camera = root.AddComponent<Camera>();
            stage._camera.nearClipPlane   = NearClip;
            stage._camera.farClipPlane    = FarClip;
            stage._camera.depth           = Depth;
            stage._camera.clearFlags      = CameraClearFlags.SolidColor;
            stage._camera.backgroundColor = Color.black;
            stage._camera.allowHDR        = true;
            stage._camera.allowMSAA       = true;
            stage._camera.useOcclusionCulling = false;

            UniversalAdditionalCameraData data = stage._camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.renderShadows        = false;
            data.requiresColorOption  = CameraOverrideOption.Off;
            data.requiresDepthOption  = CameraOverrideOption.Off;
            data.dithering            = true;    // the long dark gradients band without it
            stage.BuildFinish(quality);
            return stage;
        }

        private void BuildFinish(StageQuality quality)
        {
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = _profile.Add<Bloom>(true);
            bloom.threshold.value      = BloomThreshold;
            bloom.intensity.value      = BloomIntensity;
            bloom.scatter.value        = BloomScatter;
            bloom.highQualityFiltering.value = quality.FineBloom;
            bloom.tint.value           = Color.white;
            _bloom = bloom;
            Bloom(quality.BloomFromQuarter, quality.BloomIterations);

            _profile.Add<Tonemapping>(true).mode.value = TonemappingMode.ACES;
            var grade = _profile.Add<ColorAdjustments>(true);
            grade.postExposure.value = Exposure;
            grade.contrast.value     = Contrast;
            grade.saturation.value   = Saturation;
            grade.colorFilter.value  = Color.white;

            _vignette = _profile.Add<Vignette>(true);
            _vignette.intensity.value  = VignetteAtRest;
            _vignette.smoothness.value = VignetteSmoothness;
            _vignette.rounded.value    = false;

            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = _profile;
        }

        internal void Bloom(bool fromQuarter, int iterations)
        {
            _bloom.downscale.value     = fromQuarter ? BloomDownscaleMode.Quarter : BloomDownscaleMode.Half;
            _bloom.maxIterations.value = iterations;
        }
        private Bloom _bloom;

        // ── Where it stands ───────────────────────────────────────────────────

        public void Place(Vector3 position, Vector3 lookAt, float fieldOfView)
        {
            _position    = position;
            _look        = lookAt;
            _fieldOfView = fieldOfView;
        }

        public Vector3 Position => _position;

        /// <summary>The rise and sway of walking, in metres and degrees, given by whoever counts the steps.</summary>
        public void Bob(Vector3 offset, float roll)
        {
            _bob     = offset;
            _bobRoll = roll;
        }

        // ── What moves it ─────────────────────────────────────────────────────

        /// <summary>Where the body wants to be, off its line: metres, and degrees of lean.</summary>
        public void Lean(Vector3 offset, Vector3 degrees)
        {
            _step.Target = offset;
            _lean.Target = degrees;
        }

        /// <summary>Out of the way at once, down, and caught there until <see cref="Rise"/>.</summary>
        /// <param name="most">Seconds after which it gets up by itself.</param>
        public void Evade(Vector3 offset, Vector3 degrees, float most)
        {
            _evadeStep.Begin(offset, most);
            _evadeLean.Begin(degrees, most);
        }

        public void Rise()
        {
            _evadeStep.Rise();
            _evadeLean.Rise();
        }

        /// <summary>A knock: degrees and metres it would reach at its furthest, about.</summary>
        public void Knock(Vector3 degrees, Vector3 metres)
        {
            _kick.Push(degrees * ComfortSettings.ViewShare);
            _shove.Push(metres * ComfortSettings.ViewShare);
        }

        /// <summary>A strike has met something and the body feels it: there at once, then back. What carried it there is <see cref="Carry"/>.</summary>
        public void Strike(Vector3 degrees, Vector3 metres)
        {
            _kick.Meet(degrees * ComfortSettings.ViewShare);
            _shove.Meet(metres * ComfortSettings.ViewShare);
        }

        /// <summary>
        /// The body's own movement in a blow, degrees and metres, given anew each frame: unlike a knock it is
        /// not sprung, so it can stop dead.
        /// </summary>
        public void Carry(Vector3 degrees, Vector3 metres)
        {
            _carriedTurn = degrees;
            _carried     = metres;
        }
        private Vector3 _carried, _carriedTurn;

        public void Shake(float amount) => _shake = Mathf.Max(_shake, amount * ComfortSettings.ViewShare);

        public void Hurt(float amount) => _hurt = Mathf.Max(_hurt, amount);

        // ── Time ──────────────────────────────────────────────────────────────

        /// <param name="fight">Seconds of the fight, which a hit-stop holds back.</param>
        /// <param name="real">Seconds that really passed: the jolt of a hit goes on through its own stop.</param>
        public void Advance(float fight, float real)
        {
            _clock += real;
            _step.Advance(fight);
            _evadeStep.Advance(fight);
            _evadeLean.Advance(fight);
            _lean.Advance(fight);
            _shove.Advance(real);
            _kick.Advance(real);
            _shake = Mathf.Max(0f, _shake - _shake * ShakeDecay * real);
            _hurt  = Mathf.Max(0f, _hurt - HurtFade * real);

            float breath = Mathf.Sin(_clock * 2f * Mathf.PI / BreathSeconds);
            Quaternion aim = Quaternion.LookRotation(_look - _position);
            Vector3 offset = _step.Value + _evadeStep.Value + _shove.Value + _carried + _bob + new Vector3(0f, breath * BreathRise, 0f);
            // Turn with the step, so the enemy is still what the player looks at.
            Vector3 at = _position + Quaternion.Euler(0f, aim.eulerAngles.y, 0f) * offset;
            aim = Quaternion.Slerp(aim, Quaternion.LookRotation(_look - at), LookFollows);

            Vector3 turn = _lean.Value + _evadeLean.Value + _kick.Value + _carriedTurn;
            turn.x += breath * BreathTilt + Wander(0f) * DriftDegrees + Wander(ShakeSeed, ShakeRate) * _shake * ShakeDegrees;
            turn.y += Wander(5f) * DriftDegrees + Wander(ShakeSeed + 7f, ShakeRate) * _shake * ShakeDegrees;
            turn.z += _bobRoll + Wander(ShakeSeed + 13f, ShakeRate) * _shake * ShakeDegrees;

            _head.localPosition = at;
            _head.localRotation = aim * Quaternion.Euler(turn);
            _camera.fieldOfView = FitWidth(_fieldOfView);

            _vignette.intensity.value = VignetteAtRest + VignetteHurt * _hurt;
            _vignette.color.value     = Color.Lerp(Color.black, HurtColour, _hurt);
        }
        private const float LookFollows = 0.72f;
        private const float ShakeSeed   = 40f;

        private float Wander(float seed, float rate = DriftRate) => (StageNoise.Value(_clock * rate, seed, 0.5f) - 0.5f) * 2f;

        /// <summary>A place is framed by height. Only a screen narrower than 16:9 opens the lens to keep its sides.</summary>
        private float FitWidth(float vertical)
        {
            float aspect = _camera.aspect;
            if (aspect >= WidestDesigned) return vertical;
            float half = Mathf.Tan(vertical * 0.5f * Mathf.Deg2Rad) * WidestDesigned / aspect;
            return 2f * Mathf.Atan(half) * Mathf.Rad2Deg;
        }

        private void OnDestroy()
        {
            if (_profile != null) Destroy(_profile);
        }
    }

    /// <summary>A value that is pulled towards a target, or knocked and left to swing back.</summary>
    public struct Spring3
    {
        private const float LongestStep = 1f / 120f;

        private readonly float _pull, _drag, _reach;
        private Vector3 _speed;

        public Vector3 Value, Target;

        public Spring3(float cyclesPerSecond, float damping)
        {
            float w = cyclesPerSecond * 2f * Mathf.PI;
            _pull  = w * w;
            _drag  = 2f * damping * w;
            // The speed that carries it one unit out before it turns back.
            _reach = w * Mathf.Exp(damping / Mathf.Sqrt(Mathf.Max(0.01f, 1f - damping * damping)) * Mathf.Acos(Mathf.Clamp01(damping)));
            _speed = Value = Target = Vector3.zero;
        }

        public void Push(Vector3 furthest) => _speed += furthest * _reach;

        /// <summary>Is there at once, and has no speed left.</summary>
        public void Meet(Vector3 at)
        {
            Value  = at;
            _speed = Vector3.zero;
        }

        public void Advance(float seconds)
        {
            while (seconds > 0f)
            {
                float dt = Mathf.Min(seconds, LongestStep);
                _speed += ((Target - Value) * _pull - _speed * _drag) * dt;
                Value  += _speed * dt;
                seconds -= dt;
            }
        }
    }
}
