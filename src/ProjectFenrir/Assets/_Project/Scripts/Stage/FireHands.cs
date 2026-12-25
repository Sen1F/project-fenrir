using System.Collections.Generic;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The player's two bare hands with the element burning in them, seen from behind. Hung on the camera
    /// but always a little late, which is what gives them weight. Poses are in the camera's space: x to
    /// the right of the screen, y up, z ahead, in metres. Stands in for the finished casting hands.
    /// </summary>
    public sealed class FireHands : MonoBehaviour
    {
        private const float UpperArm = 0.40f, ForeArm = 0.36f;
        private static readonly Vector3 Shoulder = new Vector3(0.27f, -0.42f, -0.10f);
        private static readonly Vector3 Elbow    = new Vector3(0.35f, -0.90f, 0.35f);    // from the shoulder: where it points

        private const float LagStiffness = 3.6f, LagDamping = 0.7f;
        private const float LagPerMetre  = 0.13f;      // how far the hands trail behind a step
        private const float LagPerDegree = 0.0035f;
        private const float SwayRate     = 0.21f, SwaySize = 0.007f;
        private const float RestSeconds  = 0.34f, DrawSeconds = 0.55f, GuardSeconds = 0.10f;
        private const float JumpIntoCast = 0.55f;      // a cast is already on its way when it is first seen

        // How high the fire in a hand burns, 0..1 and beyond.
        private const float FireAtRest = 0.75f, FireLowered = 0.55f, FireGuarding = 0.28f, FireSpent = 0.06f, FireDead = 0f;
        private const float FireFlared = 1.5f, FireGathered = 1.1f;
        private const float FireRises = 2.6f, FireFalls = 9f;          // per second

        private struct Pose
        {
            public Vector3 At, Fingers, Palm;
            public float Curl;

            public Pose(Vector3 at, Vector3 fingers, Vector3 palm, float curl)
            {
                At = at; Fingers = fingers.normalized; Palm = palm.normalized; Curl = curl;
            }

            public static Pose Lerp(Pose a, Pose b, float t) => new Pose(
                Vector3.Lerp(a.At, b.At, t), Vector3.Slerp(a.Fingers, b.Fingers, t), Vector3.Slerp(a.Palm, b.Palm, t), Mathf.Lerp(a.Curl, b.Curl, t));

            public Pose Moved(Vector3 by) => new Pose(At + by, Fingers, Palm, Curl);
        }

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // ── Poses, all for the right hand; the left is its mirror ─────────────

        private static readonly Pose Lowered   = new Pose(V(0.24f, -0.275f, 0.46f), V(-0.25f, 0.25f, 0.95f), V(-0.35f, 0.92f, -0.10f), 0.45f);
        private static readonly Pose Carried   = new Pose(V(0.21f, -0.215f, 0.48f), V(-0.28f, 0.42f, 0.86f), V(-0.42f, 0.84f, -0.32f), 0.50f);
        private static readonly Pose Guarding  = new Pose(V(0.115f, -0.135f, 0.46f), V(-0.42f, 0.90f, 0.10f), V(-0.05f, 0.05f, 1f), 0.16f);
        private static readonly Pose Shoved    = new Pose(V(0.125f, -0.175f, 0.35f), V(-0.38f, 0.90f, -0.15f), V(-0.05f, 0.20f, 1f), 0.30f);
        private static readonly Pose Flung     = new Pose(V(0.40f, -0.14f, 0.44f), V(0.55f, 0.75f, 0.25f), V(-0.35f, 0.20f, 0.90f), 0.45f);
        private static readonly Pose Tucked    = new Pose(V(0.20f, -0.20f, 0.42f), V(-0.35f, 0.75f, 0.55f), V(-0.75f, 0.10f, -0.60f), 0.75f);
        private static readonly Pose Fallen    = new Pose(V(0.30f, -0.52f, 0.42f), V(0.10f, -0.20f, 1f), V(0f, -1f, 0f), 0.35f);
        private static readonly Pose Thrown    = new Pose(V(0.085f, -0.095f, 0.62f), V(-0.10f, 0.93f, 0.34f), V(-0.05f, -0.30f, 0.95f), 0.10f);
        private static readonly Pose Flared    = new Pose(V(0.19f, -0.10f, 0.48f), V(-0.12f, 0.88f, 0.46f), V(-0.55f, 0.40f, -0.70f), 0.35f);
        private static readonly Pose Gathering = new Pose(V(0.105f, -0.175f, 0.44f), V(-0.08f, 0.55f, 0.83f), V(-0.95f, 0.25f, -0.15f), 0.40f);
        private static readonly Pose Beaten    = new Pose(V(0.20f, 0.00f, 0.56f), V(0.28f, 0.93f, 0.20f), V(0.35f, 0.05f, 0.93f), 0.08f);
        private static readonly Pose BeatenUp  = new Pose(V(0.10f, 0.07f, 0.54f), V(-0.30f, 0.90f, 0.10f), V(0f, 0.55f, 0.83f), 0.08f);
        private static readonly Pose BeatenDown = new Pose(V(0.13f, -0.26f, 0.60f), V(-0.35f, 0.10f, 0.93f), V(0f, -1f, 0.10f), 0.08f);
        private const float SweepAside = 0.17f, SweepUp = 0.13f;    // how far a shaped cast carries the hand with it
        private const float BeatenPast = 0.09f;

        private struct Moment { public float At; public Pose Pose; }

        /// <summary>One arm, its fire and what it is in the middle of.</summary>
        private sealed class Arm
        {
            public float Side;                     // 1 right, -1 left
            public Transform Upper, Fore, Hand, Fire;
            public readonly Transform[] Bends = new Transform[3];
            public Transform Heart;                // where the fire sits
            public ActorSkin Skin;
            public Material[] Flames;
            public Material Halo;
            public Transform HaloView;

            public Pose Shown, From;
            public readonly List<Moment> Motion = new();
            public float Time, Back = RestSeconds, Burning, FireHeld;
        }

        private readonly Arm[] _arms = new Arm[2];      // right, left
        private Color _accent;
        private bool _guarding, _dead, _ready;
        private float _charge;
        private int _next;
        private Spring3 _lag = new Spring3(LagStiffness, LagDamping);
        private float _clock;
        private Vector3 _walk;

        /// <summary>Between the two hands: where a guard is struck.</summary>
        public Vector3 Middle => (_arms[0].Heart.position + _arms[1].Heart.position) * 0.5f;

        public static FireHands Create(StageCamera eyes, StageMaterials materials, Color accent)
        {
            var root = new GameObject("FireHands");
            root.transform.SetParent(eyes.Head, false);
            var hands = root.AddComponent<FireHands>();
            hands._accent = accent;
            for (int i = 0; i < hands._arms.Length; i++)
            {
                Arm arm = hands._arms[i] = new Arm { Side = i == 0 ? 1f : -1f, Shown = Lowered, From = Lowered, Burning = FireLowered };
                hands.Build(arm, materials);
                hands.Show(arm);
            }
            return hands;
        }

        // ── What they do ──────────────────────────────────────────────────────

        private Pose Rest => _dead ? Fallen : _guarding ? Guarding : _charge > 0f ? Gathering : _ready ? Carried : Lowered;

        /// <summary>Up and burning for a fight, or low for a walk.</summary>
        public void Ready(bool ready)
        {
            if (_ready == ready) return;
            _ready = ready;
            foreach (Arm arm in _arms) if (arm.Motion.Count == 0) Settle(arm, DrawSeconds);
        }

        public void Guard(bool up)
        {
            if (_guarding == up) return;
            _guarding = up;
            foreach (Arm arm in _arms) Settle(arm, up ? GuardSeconds : RestSeconds);
        }

        /// <summary>Fire drawn together between the hands, 0..1; 0 lets it go.</summary>
        public void Gather(float charge)
        {
            bool was = _charge > 0f;
            _charge = charge;
            if (was != charge > 0f)
                foreach (Arm arm in _arms) if (arm.Motion.Count == 0) Settle(arm, RestSeconds);
        }

        /// <summary>Throws fire. The hands take turns; a great one leaves both. Returns where it leaves them.</summary>
        public Vector3 Cast(Slash way, bool great)
        {
            _charge = 0f;
            Vector3 sweep = way switch
            {
                Slash.Left  => new Vector3(-SweepAside, 0f, 0f),
                Slash.Right => new Vector3(SweepAside, 0f, 0f),
                Slash.Up    => new Vector3(0f, SweepUp, 0f),
                _           => new Vector3(0f, -SweepUp, 0f),
            };
            if (great)
            {
                foreach (Arm arm in _arms) Release(arm, Vector3.zero, 0.30f);
                return Middle;
            }
            // A cast to one side comes from the other hand, across the body; the rest take turns.
            _next = way == Slash.Left ? 0 : way == Slash.Right ? 1 : 1 - _next;
            Arm hand = _arms[_next];
            Release(hand, new Vector3(sweep.x * hand.Side, sweep.y, 0f), 0.13f);
            return hand.Heart.position;
        }

        private void Release(Arm arm, Vector3 sweep, float held)
        {
            // The first frame is already mid-throw: the hand jumps into it, never up to it.
            arm.Shown = Pose.Lerp(arm.Shown, Thrown, JumpIntoCast);
            Show(arm);
            Begin(arm, 0.045f, Thrown);
            Then(arm, 0.045f + held, Thrown.Moved(sweep));
            arm.Burning  = FireSpent;
            arm.FireHeld = held;
        }

        /// <summary>A spell that stays with the player: both hands blaze up.</summary>
        public void Flare()
        {
            foreach (Arm arm in _arms)
            {
                Begin(arm, 0.12f, Flared);
                Then(arm, 0.38f, Flared);
                arm.Burning = FireFlared;
            }
        }

        /// <summary>The fire beats a blow aside. Returns where they meet.</summary>
        public Vector3 Beat(Blow blow)
        {
            (Pose meet, Vector3 past) = blow switch
            {
                Blow.Low      => (BeatenDown, new Vector3(0f, -BeatenPast, 0f)),
                Blow.Overhead => (BeatenUp, new Vector3(0f, BeatenPast, 0f)),
                _             => (Beaten, new Vector3(BeatenPast, 0f, 0f)),
            };
            bool both = blow == Blow.Low || blow == Blow.Overhead;
            Vector3 at = Vector3.zero;
            int met = 0;
            foreach (Arm arm in _arms)
            {
                // A blow from the left is met by the left hand.
                if (!both && arm.Side > 0f == (blow == Blow.Left)) continue;
                arm.Shown = Pose.Lerp(arm.Shown, meet, 0.75f);
                Show(arm);
                Begin(arm, 0.03f, meet);
                Then(arm, 0.15f, meet.Moved(past));
                Then(arm, 0.24f, meet.Moved(past));
                arm.Burning = FireFlared;
                at += arm.Heart.position;
                met++;
            }
            return at / met;
        }

        public void TakeOnGuard(float weight)
        {
            foreach (Arm arm in _arms) Begin(arm, 0.05f, Pose.Lerp(Guarding, Shoved, weight));
        }

        /// <summary>Thrown back by a blow, 0..1.</summary>
        public void Reel(float weight)
        {
            foreach (Arm arm in _arms)
            {
                Begin(arm, 0.07f, Pose.Lerp(Carried, Flung, weight));
                Then(arm, 0.22f, Pose.Lerp(Carried, Flung, weight * 0.8f));
            }
        }

        public void Tuck(float seconds)
        {
            if (_guarding) return;
            foreach (Arm arm in _arms)
            {
                Begin(arm, 0.12f, Tucked);
                Then(arm, Mathf.Max(0.16f, seconds), Tucked);
            }
        }

        public void Drop()
        {
            _dead = true;
            foreach (Arm arm in _arms)
            {
                Begin(arm, 0.10f, Flung);
                arm.Back = 0.8f;
            }
        }

        /// <summary>The rise and fall of a walk, passed on to the hands.</summary>
        public void Walk(Vector3 offset) => _walk = offset;

        private static void Begin(Arm arm, float at, Pose pose)
        {
            Settle(arm, RestSeconds);
            Then(arm, at, pose);
        }

        private static void Then(Arm arm, float at, Pose pose) => arm.Motion.Add(new Moment { At = at, Pose = pose });

        /// <summary>From wherever it is, back to rest.</summary>
        private static void Settle(Arm arm, float seconds)
        {
            arm.Motion.Clear();
            arm.From = arm.Shown;
            arm.Time = 0f;
            arm.Back = seconds;
        }

        // ── Time ──────────────────────────────────────────────────────────────

        public void Advance(float fight, float real, StageCamera eyes)
        {
            _clock += real;
            _lag.Target = -eyes.Sideways * LagPerMetre + new Vector3(eyes.Kick.y, -eyes.Kick.x, 0f) * LagPerDegree;
            _lag.Advance(fight);
            transform.localPosition = _lag.Value + _walk;

            foreach (Arm arm in _arms)
            {
                arm.Time += fight;
                Pose before = arm.From;
                float start = 0f;
                int i = 0;
                while (i < arm.Motion.Count && arm.Time >= arm.Motion[i].At)
                {
                    before = arm.Motion[i].Pose;
                    start  = arm.Motion[i].At;
                    i++;
                }
                bool resting = i == arm.Motion.Count;
                float end = resting ? start + arm.Back : arm.Motion[i].At;
                float t = Mathf.Clamp01((arm.Time - start) / Mathf.Max(1e-4f, end - start));
                arm.Shown = Pose.Lerp(before, resting ? Rest : arm.Motion[i].Pose, resting ? Mathf.SmoothStep(0f, 1f, t) : 1f - (1f - t) * (1f - t));
                if (resting && t >= 1f && arm.Motion.Count > 0) Settle(arm, RestSeconds);

                Pose shown = arm.Shown;
                float still = _clock * SwayRate + arm.Side;
                arm.Shown = shown.Moved(new Vector3(StageNoise.Value(still, 1f, 0f) - 0.5f, StageNoise.Value(still, 9f, 0f) - 0.5f, 0f) * (SwaySize * 2f));
                Show(arm);
                arm.Shown = shown;
                Burn(arm, fight, eyes);
            }
        }

        private void Burn(Arm arm, float seconds, StageCamera eyes)
        {
            arm.FireHeld -= seconds;
            float wanted = _dead ? FireDead : arm.FireHeld > 0f ? FireSpent : _guarding ? FireGuarding
                         : _charge > 0f ? FireAtRest + FireGathered * _charge : _ready ? FireAtRest : FireLowered;
            arm.Burning = Mathf.MoveTowards(arm.Burning, wanted, (wanted > arm.Burning ? FireRises : FireFalls * Mathf.Max(0.2f, arm.Burning - wanted)) * seconds);

            // Flames stand upright whatever the hand does.
            arm.Fire.position   = arm.Heart.position;
            arm.Fire.rotation   = Quaternion.identity;
            arm.Fire.localScale = Vector3.one * Mathf.Max(0.01f, Mathf.Sqrt(Mathf.Max(0f, arm.Burning)));
            foreach (Material m in arm.Flames) m.SetFloat(StageMaterials.Id.Strength, FlameStrength * Mathf.Clamp01(arm.Burning * 2.5f));
            arm.Halo.SetFloat(StageMaterials.Id.Strength, HaloStrength * arm.Burning * Shader.GetGlobalVector(StageMaterials.Id.Flicker).z);
            arm.HaloView.rotation = eyes.Head.rotation;
            arm.Skin.Body.SetFloat(StageMaterials.Id.Heat, PalmHeat * Mathf.Min(1.2f, arm.Burning));
        }

        private void Show(Arm arm)
        {
            Vector3 Mirror(Vector3 v) => new Vector3(v.x * arm.Side, v.y, v.z);
            Vector3 fingers = Mirror(arm.Shown.Fingers), palm = Mirror(arm.Shown.Palm);
            TwoBone.Reach(arm.Upper, arm.Fore, arm.Hand, Mirror(Shoulder), Mirror(arm.Shown.At), Mirror(Shoulder + Elbow), UpperArm, ForeArm);
            arm.Hand.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(palm, fingers).normalized, fingers);
            for (int i = 0; i < arm.Bends.Length; i++) arm.Bends[i].localRotation = Quaternion.Euler(CurlDegrees[i] * arm.Shown.Curl, 0f, 0f);
        }

        // ── Shape ─────────────────────────────────────────────────────────────

        private const float PalmLength = 0.094f, FirstBone = 0.044f, SecondBone = 0.027f, ThirdBone = 0.021f;
        private static readonly float[] CurlDegrees  = { 62f, 78f, 55f };
        private static readonly float[] FingerAcross = { -0.0315f, -0.0105f, 0.0105f, 0.0300f };    // from the thumb's side
        private static readonly float[] FingerSize   = { 0.95f, 1.05f, 1.00f, 0.84f };
        private const float FingerSplay = 0.12f;
        private const int   FlameSheets = 3;
        private const float FlameWide = 0.115f, FlameTall = 0.20f, FlameStrength = 1.7f, FlameApart = 0.018f;
        private const float HaloSize = 0.34f, HaloStrength = 0.42f;
        private const float PalmHeat = 0.42f, PalmGlow = 0.55f;

        private void Build(Arm arm, StageMaterials materials)
        {
            ActorSkin skin = arm.Skin = ActorSkin.Bare(materials, _accent);
            Transform Joint(string label, Transform parent, Vector3 at)
            {
                Transform joint = new GameObject(label).transform;
                joint.SetParent(parent, false);
                joint.localPosition = at;
                return joint;
            }
            arm.Upper    = Joint("Upper", transform, Vector3.zero);
            arm.Fore     = Joint("Fore", transform, Vector3.zero);
            arm.Hand     = Joint("Hand", transform, Vector3.zero);
            arm.Bends[0] = Joint("Knuckles", arm.Hand, new Vector3(0f, PalmLength, 0f));
            arm.Bends[1] = Joint("Middles", arm.Bends[0], new Vector3(0f, FirstBone, 0f));
            arm.Bends[2] = Joint("Tips", arm.Bends[1], new Vector3(0f, SecondBone, 0f));
            arm.Heart    = Joint("Heart", arm.Hand, new Vector3(0f, 0.075f, 0.045f));

            Color lit = new Color(1f, 0f, 0f, 0f), dim = new Color(0.55f, 0f, 0f, 0f);
            void Part(Transform joint, Material material, bool warm, System.Action<MeshMaker> build)
            {
                var maker = new MeshMaker();
                build(maker);
                maker.SmoothNormals();
                // The side the fire is on glows with it.
                if (warm) maker.Paint((p, n, was) => new Color(was.r, 0f, PalmGlow * Mathf.Clamp01(n.z * 0.9f + 0.1f), 0f));
                StageParts.Renderer(joint, joint.name, materials.Own(maker.Build(joint.name)), material);
            }
            Ring R(float x, float y, float z, float right, float forward, Color paint, float square = 0f)
                => new Ring(new Vector3(x, y, z), right, forward, square) { Colour = paint };

            // A sleeve wound with cloth, its end a little open round the wrist.
            Part(arm.Fore, skin.Cloth, false, m => m.Loft(new[]
            {
                R(0f, -0.06f, 0f, 0.060f, 0.062f, dim), R(0f, 0.04f, 0f, 0.058f, 0.060f, lit), R(0f, 0.11f, 0f, 0.050f, 0.053f, lit), R(0f, 0.115f, 0f, 0.053f, 0.056f, lit),
                R(0f, 0.19f, 0f, 0.045f, 0.047f, lit), R(0f, 0.195f, 0f, 0.048f, 0.050f, lit), R(0f, 0.262f, 0f, 0.040f, 0.041f, lit), R(0f, 0.268f, 0f, 0.043f, 0.043f, lit),
                R(0f, 0.300f, 0f, 0.041f, 0.039f, lit), R(0f, 0.298f, 0f, 0.034f, 0.032f, dim),
            }, 18, false, false));
            Part(arm.Fore, skin.Body, false, m => m.Loft(new[]
            {
                R(0f, 0.27f, 0f, 0.029f, 0.026f, dim), R(0f, 0.32f, 0f, 0.0265f, 0.022f, lit), R(0f, ForeArm + 0.008f, 0f, 0.0260f, 0.0195f, lit),
            }, 14, false, false));

            Part(arm.Hand, skin.Body, true, m =>
            {
                m.Loft(new[]
                {
                    R(0f, -0.010f, 0f, 0.0250f, 0.0185f, lit, 0.1f), R(0f, 0.012f, 0.001f, 0.0310f, 0.0185f, lit, 0.2f), R(0f, 0.045f, 0f, 0.0395f, 0.0165f, lit, 0.35f),
                    R(0f, 0.078f, -0.001f, 0.0415f, 0.0145f, lit, 0.45f), R(0f, PalmLength + 0.002f, -0.001f, 0.0395f, 0.0115f, lit, 0.4f), R(0f, PalmLength + 0.007f, 0f, 0.0330f, 0.0070f, dim, 0.3f),
                }, 20);
                // The ball of the thumb, and the thumb.
                float s = -arm.Side;
                m.Loft(new[]
                {
                    R(s * 0.014f, 0.002f, 0.012f, 0.010f, 0.007f, lit), R(s * 0.024f, 0.020f, 0.014f, 0.0165f, 0.0125f, lit), R(s * 0.040f, 0.042f, 0.018f, 0.0135f, 0.0120f, lit),
                    R(s * 0.053f, 0.062f, 0.024f, 0.0110f, 0.0105f, lit), R(s * 0.061f, 0.080f, 0.031f, 0.0108f, 0.0098f, lit), R(s * 0.066f, 0.098f, 0.038f, 0.0092f, 0.0078f, lit),
                    R(s * 0.068f, 0.106f, 0.041f, 0.0045f, 0.0038f, lit),
                }, 12);
            });

            void Fingers(Transform joint, float from, float length, float thick, float thin, bool tip) => Part(joint, skin.Body, true, m =>
            {
                for (int i = 0; i < FingerAcross.Length; i++)
                {
                    float size = FingerSize[i], x = FingerAcross[i] * arm.Side;
                    Ring At(float y, float wide) => R(x + x * FingerSplay * (from + y) / PalmLength, y, 0f, wide * size, wide * size * 0.92f, lit);
                    // A little thicker at each knuckle.
                    m.Loft(tip
                        ? new[] { At(-0.004f, thick * 0.98f), At(0.002f, thick * 1.03f), At(length * 0.5f * size, thick * 0.98f), At(length * 0.85f * size, thin), At(length * size, thin * 0.5f) }
                        : new[] { At(-0.005f, thick), At(0.002f, thick * 1.06f), At(length * 0.45f, (thick + thin) * 0.48f), At(length, thin * 1.04f), At(length + 0.004f, thin * 0.95f) }, 10);
                }
            });
            Fingers(arm.Bends[0], 0f, FirstBone, 0.0102f, 0.0094f, tip: false);
            Fingers(arm.Bends[1], FirstBone, SecondBone, 0.0094f, 0.0086f, tip: false);
            Fingers(arm.Bends[2], FirstBone + SecondBone, ThirdBone, 0.0086f, 0.0072f, tip: true);
            BuildFire(arm, materials);
        }

        private void BuildFire(Arm arm, StageMaterials materials)
        {
            arm.Fire = new GameObject("Fire").transform;
            arm.Fire.SetParent(transform, false);
            var sheet = new MeshMaker();
            sheet.Grid(2, 2, (c, r) => new Vector3(c - 0.5f, r, 0f), (c, r) => new Vector2(c, r));
            Mesh flame = materials.Own(sheet.Build("Flame"));
            arm.Flames = new Material[FlameSheets];
            for (int i = 0; i < FlameSheets; i++)
            {
                arm.Flames[i] = materials.Glow(StageMaterials.GlowShape.Flame, _accent, FlameStrength, i * 0.37f + (arm.Side > 0f ? 0f : 0.19f));
                Transform view = StageParts.Renderer(arm.Fire, "Flame", flame, arm.Flames[i]).transform;
                float share = 1f - i * 0.22f;
                view.localPosition = new Vector3((i - 1) * FlameApart, -0.028f, (i - 1) * FlameApart);
                view.localScale    = new Vector3(FlameWide * share, FlameTall * share, 1f);
            }
            var disc = new MeshMaker();
            disc.Grid(2, 2, (c, r) => new Vector3(c - 0.5f, r - 0.5f, 0f), (c, r) => new Vector2(c, r));
            arm.Halo     = materials.Glow(StageMaterials.GlowShape.Disc, _accent, HaloStrength);
            arm.HaloView = StageParts.Renderer(arm.Fire, "Halo", materials.Own(disc.Build("Halo")), arm.Halo).transform;
            arm.HaloView.localPosition = new Vector3(0f, 0.035f, 0f);
            arm.HaloView.localScale    = Vector3.one * HaloSize;
        }
    }
}
