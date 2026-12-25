using System.Collections.Generic;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The player's own forearms and blade, seen from behind them. Hung on the camera but always a
    /// little late, which is what gives them weight. All poses are in the camera's space: x to the
    /// right of the screen, y up, z ahead, in metres.
    /// </summary>
    public sealed class PlayerHands : MonoBehaviour
    {
        private const float UpperArm = 0.40f, ForeArm = 0.36f;
        private const float BladeStart = 0.09f, BladeLength = 0.92f, BladeHalf = 0.030f, BladeThick = 0.0075f;
        private static readonly Vector3 ShoulderRight = new Vector3(0.27f, -0.42f, -0.10f);
        private static readonly Vector3 ShoulderLeft  = new Vector3(-0.27f, -0.42f, -0.10f);

        private const float LagStiffness = 3.6f, LagDamping = 0.7f;
        private const float LagPerMetre  = 0.13f;      // how far the hands trail behind a step
        private const float LagPerDegree = 0.0035f;
        private const float SwayRate     = 0.21f, SwaySize = 0.006f;
        private const float HeatCooling  = 3.5f;
        private const float DrawSeconds  = 0.55f;

        private struct Hold
        {
            public Vector3 Grip, Blade, Flat, Left;

            public Hold(Vector3 grip, Vector3 blade, Vector3 flat, Vector3 left)
            {
                Grip = grip; Blade = blade.normalized; Flat = flat.normalized; Left = left;
            }

            public static Hold Lerp(Hold a, Hold b, float t) => new Hold(
                Vector3.Lerp(a.Grip, b.Grip, t), Vector3.Slerp(a.Blade, b.Blade, t), Vector3.Slerp(a.Flat, b.Flat, t), Vector3.Lerp(a.Left, b.Left, t));

            /// <summary>The same moment seen in a mirror, but still held in the right hand.</summary>
            public Hold Flip() => new Hold(new Vector3(0.10f - Grip.x, Grip.y, Grip.z), new Vector3(-Blade.x, Blade.y, Blade.z),
                                           new Vector3(-Flat.x, Flat.y, Flat.z), Left);
        }

        private struct Moment { public float At; public Hold Hold; public bool Fast; }

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // ── Holds ─────────────────────────────────────────────────────────────

        private static readonly Vector3 LeftRest = V(-0.30f, -0.44f, 0.46f);
        private static readonly Hold Carried = new Hold(V(0.30f, -0.235f, 0.54f), V(0.03f, 0.40f, 0.92f), V(-0.70f, 0.68f, -0.2f), LeftRest);
        private static readonly Hold Lowered = new Hold(V(0.31f, -0.36f, 0.52f), V(-0.30f, 0.05f, 0.95f), V(-0.55f, 0.8f, -0.2f), LeftRest);
        private static readonly Hold Guarding = new Hold(V(0.30f, -0.175f, 0.54f), V(-0.95f, 0.27f, 0.16f), V(0f, 0.35f, -1f), V(-0.30f, -0.045f, 0.60f));
        private static readonly Hold Shoved   = new Hold(V(0.31f, -0.215f, 0.43f), V(-0.95f, 0.16f, 0.05f), V(0f, 0.55f, -1f), V(-0.30f, -0.115f, 0.47f));
        private static readonly Hold Flung    = new Hold(V(0.44f, -0.17f, 0.46f), V(0.80f, 0.45f, 0.40f), V(0f, 0.2f, -1f), V(-0.46f, -0.13f, 0.46f));
        private static readonly Hold Raised   = new Hold(V(0.36f, 0.09f, 0.46f), V(0.42f, 0.86f, -0.12f), V(-0.9f, 0.4f, 0f), V(0.33f, 0.00f, 0.46f));
        private static readonly Hold Tucked   = new Hold(V(0.31f, -0.19f, 0.47f), V(0.40f, 0.60f, 0.70f), V(-0.8f, 0.5f, -0.2f), V(-0.24f, -0.21f, 0.47f));
        private static readonly Hold Fallen   = new Hold(V(0.36f, -0.50f, 0.42f), V(0.70f, -0.10f, 0.70f), V(0f, 1f, 0f), V(-0.32f, -0.50f, 0.40f));

        // A cut to the left, from just before it bites: across the middle of the screen and out.
        private static readonly Hold CutIn     = new Hold(V(0.32f, 0.04f, 0.50f), V(0.62f, 0.52f, 0.60f), V(0f, 1f, -0.3f), LeftRest);
        private static readonly Hold CutBite   = new Hold(V(0.06f, -0.04f, 0.66f), V(-0.02f, 0.16f, 1f), V(0f, 1f, 0f), LeftRest);
        private static readonly Hold CutPast   = new Hold(V(-0.26f, -0.13f, 0.52f), V(-0.90f, -0.08f, 0.44f), V(0f, 1f, 0.1f), V(-0.36f, -0.32f, 0.34f));
        private static readonly Hold UpIn      = new Hold(V(0.20f, -0.30f, 0.50f), V(0.10f, -0.45f, 0.88f), V(-1f, 0f, 0f), LeftRest);
        private static readonly Hold UpBite    = new Hold(V(0.10f, -0.10f, 0.66f), V(0f, 0.20f, 1f), V(-1f, 0f, 0f), LeftRest);
        private static readonly Hold UpPast    = new Hold(V(0.12f, 0.14f, 0.48f), V(0.06f, 0.96f, 0.10f), V(-1f, 0f, 0f), LeftRest);
        private static readonly Hold DownIn    = new Hold(V(0.14f, 0.14f, 0.46f), V(0.05f, 0.80f, 0.55f), V(-1f, 0f, 0f), LeftRest);
        private static readonly Hold DownBite  = new Hold(V(0.08f, -0.02f, 0.68f), V(-0.02f, 0.14f, 1f), V(-1f, 0f, 0f), LeftRest);
        private static readonly Hold DownPast  = new Hold(V(0.06f, -0.32f, 0.52f), V(-0.06f, -0.55f, 0.80f), V(-1f, 0f, 0f), LeftRest);

        // The blade thrown at a blow from the left, and the bounce off it.
        private static readonly Hold ParryMeet = new Hold(V(-0.02f, -0.06f, 0.52f), V(-0.52f, 0.72f, 0.46f), V(0.7f, 0.5f, -0.5f), LeftRest);
        private static readonly Hold ParryPast = new Hold(V(-0.16f, 0.00f, 0.50f), V(-0.86f, 0.46f, 0.20f), V(0.4f, 0.8f, -0.5f), LeftRest);
        private static readonly Hold ParryUp   = new Hold(V(0.24f, 0.05f, 0.62f), V(-0.86f, 0.42f, 0.30f), V(0f, 0.5f, -1f), LeftRest);
        private static readonly Hold ParryUpPast = new Hold(V(0.24f, 0.10f, 0.58f), V(-0.50f, 0.80f, 0.32f), V(0f, 0.4f, -1f), LeftRest);

        // ── State ─────────────────────────────────────────────────────────────

        private readonly List<Moment> _motion = new();
        private float _time, _swing, _swingSeconds, _heat;
        private Hold _shown, _from;
        private bool _guarding, _dead, _ready;
        private Spring3 _lag = new Spring3(LagStiffness, LagDamping);
        private float _clock;
        private Vector3 _walk;

        private Transform _sword, _upperRight, _foreRight, _handRight, _upperLeft, _foreLeft, _handLeft;
        private ActorSkin _skin;
        private BladeTrail _trail;

        public Transform BladeTip { get; private set; }
        public Transform BladeMiddle { get; private set; }

        public static PlayerHands Create(StageCamera eyes, StageMaterials materials, Color accent)
        {
            var root = new GameObject("PlayerHands");
            root.transform.SetParent(eyes.Head, false);
            var hands = root.AddComponent<PlayerHands>();
            hands.Build(materials, accent);
            hands._shown = hands._from = Lowered;
            hands.Show(Lowered);
            return hands;
        }

        // ── What they do ──────────────────────────────────────────────────────

        public void Guard(bool up)
        {
            _guarding = up;
            if (_dead) return;
            Begin(up ? 0.09f : 0.20f, Rest);
        }

        /// <summary>The blade up and forward for a fight, or low and out of the way for a walk.</summary>
        public void Ready(bool ready)
        {
            if (_ready == ready || _dead) return;
            _ready = ready;
            Begin(DrawSeconds, Rest);
        }

        private Hold Rest => _guarding ? Guarding : _ready ? Carried : Lowered;

        /// <summary>A cut whose bite is now.</summary>
        public void Cut(Slash slash, bool heavy)
        {
            (Hold into, Hold bite, Hold past) = slash switch
            {
                Slash.Left  => (CutIn, CutBite, CutPast),
                Slash.Right => (CutIn.Flip(), CutBite.Flip(), CutPast.Flip()),
                Slash.Up    => (UpIn, UpBite, UpPast),
                _           => (DownIn, DownBite, DownPast),
            };
            float bite0 = heavy ? 0.055f : 0.04f;
            // The first frames are already mid-swing: the hands jump into the cut, never up to it.
            _shown = Hold.Lerp(_shown, into, 0.7f);
            Begin(bite0, bite, fast: true);
            Then(bite0 + 0.11f, past);
            Then(bite0 + (heavy ? 0.34f : 0.24f), past);
            Then(bite0 + (heavy ? 0.72f : 0.52f), Rest);
            Swing(bite0 + 0.16f, heavy ? 1f : 0.45f);
        }

        /// <summary>Two hands, over the shoulder. Bites after <paramref name="wait"/> seconds.</summary>
        public void GreatCut(Slash slash, float wait)
        {
            Begin(wait * 0.62f, Raised);
            Then(wait * 0.82f, Raised);
            (Hold bite, Hold past) = slash == Slash.Up ? (UpBite, UpPast) : slash == Slash.Down ? (DownBite, DownPast)
                                   : slash == Slash.Left ? (CutBite, CutPast) : (CutBite.Flip(), CutPast.Flip());
            Then(wait, bite, fast: true);
            Then(wait + 0.12f, past);
            Then(wait + 0.55f, past);
            Then(wait + 1.05f, Rest);
            Swing(wait + 0.2f, 1f);
        }

        public void Parry(Blow blow)
        {
            (Hold meet, Hold past) = blow switch
            {
                Blow.Left  => (ParryMeet, ParryPast),
                Blow.Right => (ParryMeet.Flip(), ParryPast.Flip()),
                Blow.Low   => (DownBite, DownPast),
                _          => (ParryUp, ParryUpPast),
            };
            _shown = Hold.Lerp(_shown, meet, 0.75f);
            Begin(0.03f, meet, fast: true);
            Then(0.14f, past);
            Then(0.26f, past);
            Then(0.52f, Rest);
            Swing(0.18f, 1f);
        }

        public void TakeOnGuard(float weight)
        {
            Begin(0.05f, Hold.Lerp(Guarding, Shoved, weight), fast: true);
            Then(0.32f, Rest);
        }

        public void Throw(float weight)
        {
            Begin(0.07f, Hold.Lerp(Carried, Flung, weight), fast: true);
            Then(0.22f, Hold.Lerp(Carried, Flung, weight * 0.8f));
            Then(0.62f, Rest);
        }

        public void Tuck(float seconds)
        {
            if (_guarding) return;
            Begin(0.12f, Tucked);
            Then(Mathf.Max(0.16f, seconds), Tucked);
            Then(seconds + 0.26f, Rest);
        }

        public void Drop()
        {
            _dead = true;
            Begin(0.10f, Flung, fast: true);
            Then(0.9f, Fallen);
        }

        /// <summary>The rise and fall of a walk, passed on to the hands.</summary>
        public void Walk(Vector3 offset) => _walk = offset;

        private void Begin(float at, Hold hold, bool fast = false)
        {
            _motion.Clear();
            _from = _shown;
            _time = 0f;
            Then(at, hold, fast);
        }

        private void Then(float at, Hold hold, bool fast = false) => _motion.Add(new Moment { At = at, Hold = hold, Fast = fast });

        private void Swing(float seconds, float heat)
        {
            _trail.Forget();
            _swing = _swingSeconds = seconds;
            _heat  = heat;
        }

        // ── Time ──────────────────────────────────────────────────────────────

        public void Advance(float fight, float real, StageCamera eyes)
        {
            _clock += real;
            _time  += fight;
            _swing  = Mathf.Max(0f, _swing - fight);
            if (_swing <= 0f) _heat = Mathf.Max(0f, _heat - HeatCooling * fight);
            _skin.Metal.SetFloat(StageMaterials.Id.Heat, _heat);

            if (_motion.Count > 0)
            {
                Hold before = _from;
                float start = 0f;
                int i = 0;
                while (i < _motion.Count - 1 && _time >= _motion[i].At)
                {
                    before = _motion[i].Hold;
                    start  = _motion[i].At;
                    i++;
                }
                float t = Mathf.Clamp01((_time - start) / Mathf.Max(1e-4f, _motion[i].At - start));
                _shown = Hold.Lerp(before, _motion[i].Hold, _motion[i].Fast ? t * t : 1f - (1f - t) * (1f - t));
            }

            _lag.Target = -eyes.Sideways * LagPerMetre + new Vector3(eyes.Kick.y, -eyes.Kick.x, 0f) * LagPerDegree;
            _lag.Advance(fight);
            var sway = new Vector3(StageNoise.Value(_clock * SwayRate, 1f, 0f) - 0.5f, StageNoise.Value(_clock * SwayRate, 9f, 0f) - 0.5f, 0f) * (SwaySize * 2f);
            transform.localPosition = _lag.Value + sway + _walk;

            Show(_shown);
            _trail.Advance(fight, _swing > 0f ? Mathf.Clamp01(_swing / _swingSeconds * 2f) : 0f);
        }

        private void Show(Hold hold)
        {
            _sword.localPosition = hold.Grip;
            _sword.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(hold.Flat, hold.Blade).normalized, hold.Blade);
            Arm(_upperRight, _foreRight, _handRight, ShoulderRight, hold.Grip, 1f);
            _handRight.localRotation = _sword.localRotation;
            Arm(_upperLeft, _foreLeft, _handLeft, ShoulderLeft, hold.Left, -1f);
            _handLeft.localRotation *= FistAcross;
        }

        // A closed hand lies across the forearm, not along it.
        private static readonly Quaternion FistAcross = Quaternion.Euler(0f, 0f, 78f);

        private static void Arm(Transform upper, Transform fore, Transform hand, Vector3 shoulder, Vector3 grip, float side)
        {
            TwoBone.Reach(upper, fore, hand, shoulder, grip, shoulder + new Vector3(side * 0.35f, -0.9f, 0.35f), UpperArm, ForeArm);
            hand.localRotation = fore.localRotation;
        }

        public void Hide(bool hidden) => gameObject.SetActive(!hidden);

        // ── Shape ─────────────────────────────────────────────────────────────

        private void Build(StageMaterials materials, Color accent)
        {
            _skin = ActorSkin.Player(materials, accent);
            Transform Joint(string label)
            {
                var joint = new GameObject(label).transform;
                joint.SetParent(transform, false);
                return joint;
            }
            (_upperRight, _foreRight, _handRight) = (Joint("UpperRight"), Joint("ForeRight"), Joint("HandRight"));
            (_upperLeft, _foreLeft, _handLeft)    = (Joint("UpperLeft"), Joint("ForeLeft"), Joint("HandLeft"));
            _sword = Joint("Sword");

            void Part(Transform joint, Material material, float facet, System.Action<MeshMaker> build)
            {
                var maker = new MeshMaker();
                build(maker);
                if (facet > 0f) maker.Facet(0, facet);
                else            maker.SmoothNormals();
                StageParts.Renderer(joint, joint.name, materials.Own(maker.Build(joint.name)), material);
            }

            Color lit = new Color(1f, 0f, 0f, 0f), dim = new Color(0.55f, 0f, 0f, 0f), glow = new Color(1f, 1f, 0f, 0f), edge = new Color(1f, 0f, 1f, 0f);
            Ring R(float y, float right, float forward, Color paint, float square = 0f, float z = 0f)
                => new Ring(new Vector3(0f, y, z), right, forward, square) { Colour = paint };

            foreach (Transform fore in new[] { _foreRight, _foreLeft })
            {
                // A wrapped sleeve under a plated bracer.
                Part(fore, _skin.Cloth, 0f, m => m.Loft(new[]
                {
                    R(-0.06f, 0.058f, 0.060f, dim), R(0.04f, 0.056f, 0.058f, lit), R(0.12f, 0.050f, 0.052f, lit), R(0.20f, 0.044f, 0.046f, dim), R(ForeArm - 0.02f, 0.032f, 0.034f, dim),
                }, 16, false, false));
                Part(fore, _skin.Body, 0.3f, m =>
                {
                    // One long plate, a raised rim at each end, and a short one over the wrist.
                    m.Loft(new[]
                    {
                        R(0.070f, 0.058f, 0.060f, dim), R(0.074f, 0.064f, 0.066f, lit), R(0.090f, 0.063f, 0.065f, lit), R(0.094f, 0.057f, 0.060f, lit),
                        R(0.190f, 0.050f, 0.054f, lit), R(0.270f, 0.042f, 0.046f, lit), R(0.274f, 0.046f, 0.050f, lit), R(0.286f, 0.045f, 0.049f, lit), R(0.290f, 0.036f, 0.040f, dim),
                    }, 14, false, false);
                    m.Loft(new[] { R(0.292f, 0.038f, 0.042f, dim), R(0.298f, 0.040f, 0.044f, lit), R(0.335f, 0.036f, 0.041f, lit), R(0.342f, 0.030f, 0.034f, dim) }, 12, false, false);
                });
            }
            BuildHand(Part, _handRight, R, lit, dim);
            BuildHand(Part, _handLeft, R, lit, dim);

            Part(_sword, _skin.Metal, 1f, m =>
            {
                const int rows = 14;
                for (int face = 0; face < 2; face++)
                {
                    float z = face == 0 ? -BladeThick : BladeThick;
                    m.Grid(5, rows, (c, r) =>
                    {
                        float up = r / (rows - 1f), across = c / 2f - 1f;
                        float half = BladeHalf * Mathf.Lerp(1.1f, 0.72f, up) * (up > 0.86f ? Mathf.Sqrt(Mathf.InverseLerp(1f, 0.86f, up)) : 1f);
                        float deep = Mathf.Abs(across) > 0.9f ? 0f : Mathf.Abs(across) > 0.4f ? 1f : 0.45f;   // a groove down the middle
                        return new Vector3(across * half, BladeStart + up * BladeLength, z * deep * Mathf.Lerp(1f, 0.55f, up));
                    }, (c, r) => new Vector2(c * 0.04f, r * 0.09f), flip: face == 1);
                }
                m.Paint((p, n, was) => Mathf.Abs(p.z) < 0.0005f ? edge : lit);
            });
            Part(_sword, _skin.Body, 0.5f, m =>
            {
                var from = new Ring(new Vector3(-0.105f, BladeStart + 0.012f, 0f), 0f, 0f, 0.3f) { Colour = lit };
                from.Right   = new Vector3(0f, 0.009f, 0f);
                from.Forward = new Vector3(0f, 0f, -0.011f);
                Ring middle = from, to = from;
                middle.Centre = new Vector3(0f, BladeStart - 0.012f, 0f);
                middle.Right *= 2f;
                middle.Forward *= 1.8f;
                to.Centre.x = 0.105f;
                m.Loft(new[] { from, middle, to }, 8);
                m.Loft(new[] { R(-0.145f, 0.010f, 0.010f, lit), R(-0.128f, 0.024f, 0.024f, lit), R(-0.108f, 0.013f, 0.013f, dim) }, 10);
            });
            Part(_sword, _skin.Cloth, 0f, m => m.Loft(new[] { R(-0.11f, 0.014f, 0.016f, dim), R(-0.02f, 0.0165f, 0.019f, lit), R(BladeStart - 0.02f, 0.0145f, 0.017f, dim) }, 10));
            // A sliver of the player's element, set in the guard.
            Part(_sword, _skin.Ember, 0f, m => m.Loft(new[] { R(BladeStart - 0.022f, 0.004f, 0.020f, glow), R(BladeStart - 0.008f, 0.008f, 0.023f, glow), R(BladeStart + 0.008f, 0.004f, 0.020f, glow) }, 8));

            BladeMiddle = Marker(0.55f);
            BladeTip    = Marker(1f);
            Material trail = materials.Glow(StageMaterials.GlowShape.Trail, Color.Lerp(accent, Color.white, 0.55f), TrailStrength);
            _trail = BladeTrail.Create(transform, Marker(0.30f), BladeTip, trail);
        }
        private const float TrailStrength = 1.9f;

        private Transform Marker(float share)
        {
            var marker = new GameObject("Marker").transform;
            marker.SetParent(_sword, false);
            marker.localPosition = new Vector3(0f, BladeStart + BladeLength * share, 0f);
            return marker;
        }

        private delegate Ring MakeRing(float y, float right, float forward, Color paint, float square = 0f, float z = 0f);

        // A closed gauntlet: four plated fingers wrapped round the hand's own Y, and the thumb over them.
        private void BuildHand(System.Action<Transform, Material, float, System.Action<MeshMaker>> part, Transform hand, MakeRing ring, Color lit, Color dim)
        {
            part(hand, _skin.Body, 0.35f, m =>
            {
                for (int i = 0; i < 4; i++)
                {
                    float y = -0.045f + i * 0.0235f, w = i == 1 || i == 2 ? 1.05f : 0.96f;
                    m.Loft(new[]
                    {
                        ring(y - 0.0112f, 0.022f * w, 0.028f * w, dim, 0.3f, 0.006f), ring(y - 0.006f, 0.029f * w, 0.035f * w, lit, 0.3f, 0.006f),
                        ring(y + 0.006f, 0.029f * w, 0.035f * w, lit, 0.3f, 0.006f), ring(y + 0.0112f, 0.022f * w, 0.028f * w, dim, 0.3f, 0.006f),
                    }, 12);
                }
                var root = new Ring(new Vector3(0.020f, 0.030f, -0.030f), 0f, 0f) { Colour = lit };
                root.Right   = new Vector3(0.008f, 0.010f, 0f);
                root.Forward = new Vector3(0f, 0f, 0.011f);
                Ring joint = root, end = root;
                joint.Centre = new Vector3(-0.006f, 0.046f, -0.040f);
                end.Centre   = new Vector3(-0.030f, 0.036f, -0.036f);
                end.Right   *= 0.7f;
                end.Forward *= 0.7f;
                m.Loft(new[] { end, joint, root }, 8);
            });
        }
    }
}
