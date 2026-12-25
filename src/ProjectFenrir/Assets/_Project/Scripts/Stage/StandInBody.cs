using System.Collections.Generic;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// A hooded swordsman put together in code, standing in for a creature whose model is not here
    /// yet. It has every clip the contract names, so the whole duel can be seen without one.
    /// </summary>
    public sealed class StandInBody : IActorBody
    {
        // ── Build, in metres ──────────────────────────────────────────────────
        private const float ThighLength = 0.56f, ShinLength = 0.56f, AnkleHeight = 0.09f;
        private const float HipHalf = 0.13f;
        private const float UpperArm = 0.40f, ForeArm = 0.40f;
        private const float ShoulderHalf = 0.34f, ShoulderHeight = 0.28f;    // from the chest joint
        private const float NeckHeight = 0.42f;
        private const float LowerHandDown = 0.26f;                           // the second hand, along the hilt
        private const float BladeStart = 0.14f, BladeLength = 1.42f, BladeHalf = 0.062f, BladeThick = 0.014f;
        private const int   Round = 14;

        private readonly Dictionary<string, StandInPoses.Clip> _clips = StandInPoses.Build();
        private readonly Transform _root, _hips, _chest, _head, _sword;
        private readonly Transform _thighLeft, _shinLeft, _footLeft, _thighRight, _shinRight, _footRight;
        private readonly Transform _upperLeft, _foreLeft, _handLeft, _upperRight, _foreRight, _handRight;
        private readonly StageMaterials _materials;
        private readonly Material _plate, _cloth, _metal, _ember;
        private readonly List<Renderer> _renderers = new();

        public Transform[] Joints { get; }
        public Renderer[] Renderers { get; }
        public ActorSkin Skin { get; }
        public Transform BladeBase { get; }
        public Transform BladeTip { get; }
        public Transform Chest => _chest;

        public StandInBody(Transform root, StageMaterials materials)
        {
            _root      = root;
            _materials = materials;
            Skin   = ActorSkin.Revenant(materials);
            _plate = Skin.Body;
            _cloth = Skin.Cloth;
            _metal = Skin.Metal;
            _ember = Skin.Ember;

            _hips  = Joint("Hips");
            _chest = Joint("Chest");
            _head  = Joint("Head");
            _sword = Joint("Sword");
            (_thighLeft, _shinLeft, _footLeft)    = (Joint("ThighLeft"), Joint("ShinLeft"), Joint("FootLeft"));
            (_thighRight, _shinRight, _footRight) = (Joint("ThighRight"), Joint("ShinRight"), Joint("FootRight"));
            (_upperLeft, _foreLeft, _handLeft)    = (Joint("UpperArmLeft"), Joint("ForearmLeft"), Joint("HandLeft"));
            (_upperRight, _foreRight, _handRight) = (Joint("UpperArmRight"), Joint("ForearmRight"), Joint("HandRight"));
            Joints = new[]
            {
                _hips, _chest, _head, _sword, _thighLeft, _shinLeft, _footLeft, _thighRight, _shinRight, _footRight,
                _upperLeft, _foreLeft, _handLeft, _upperRight, _foreRight, _handRight,
            };

            BuildTorso();
            BuildHead();
            BuildLimbs();
            BuildSword();
            Renderers = _renderers.ToArray();

            BladeBase = Marker(_sword, BladeStart + 0.1f);
            BladeTip  = Marker(_sword, BladeStart + BladeLength);
            Pose(ActorClips.Idle, 0f);
        }

        // ── Posing ────────────────────────────────────────────────────────────

        public bool Has(string clip) => _clips.ContainsKey(clip);
        public ClipTiming Timing(string clip) => _clips[clip].Timing;

        public void Pose(string clip, float time)
        {
            FigurePose p = _clips[clip].At(time);
            Quaternion hipsTurn = Quaternion.Euler(p.HipsTurn);
            Vector3 hips = new Vector3(0f, FigurePose.HipHeight, 0f) + p.Hips;
            _hips.localPosition = hips;
            _hips.localRotation = hipsTurn;

            Quaternion chestTurn = hipsTurn * Quaternion.Euler(p.ChestTurn);
            Vector3 chest = hips + hipsTurn * Quaternion.Euler(p.ChestTurn * 0.5f) * new Vector3(0f, FigurePose.ChestHeight, 0f);
            _chest.localPosition = chest;
            _chest.localRotation = chestTurn;

            _head.localPosition = chest + chestTurn * new Vector3(0f, NeckHeight, -0.03f);
            _head.localRotation = chestTurn * Quaternion.Euler(p.HeadTurn);

            Vector3 blade = p.Blade.normalized;
            _sword.localPosition = p.Grip;
            _sword.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(p.Flat, blade).normalized, blade);

            // The hand on the left of the screen is this figure's right: it leads.
            Arm(_upperLeft, _foreLeft, _handLeft, chest + chestTurn * new Vector3(-ShoulderHalf, ShoulderHeight, 0f), p.Grip, -1f, chestTurn);
            Arm(_upperRight, _foreRight, _handRight, chest + chestTurn * new Vector3(ShoulderHalf, ShoulderHeight, 0f),
                p.Grip - blade * LowerHandDown, 1f, chestTurn);
            Leg(_thighLeft, _shinLeft, _footLeft, hips + hipsTurn * new Vector3(-HipHalf, -0.04f, 0f), p.FootLeft, -1f);
            Leg(_thighRight, _shinRight, _footRight, hips + hipsTurn * new Vector3(HipHalf, -0.04f, 0f), p.FootRight, 1f);
        }

        private static void Arm(Transform upper, Transform fore, Transform hand, Vector3 shoulder, Vector3 grip, float side, Quaternion turn)
        {
            Vector3 elbow = shoulder + turn * new Vector3(side * 0.8f, -0.9f, 0.25f);
            TwoBone.Reach(upper, fore, hand, shoulder, grip, elbow, UpperArm, ForeArm);
            hand.localRotation = fore.localRotation;
        }

        private static void Leg(Transform thigh, Transform shin, Transform foot, Vector3 hip, Vector3 sole, float side)
        {
            Vector3 ankle = sole + Vector3.up * AnkleHeight;
            TwoBone.Reach(thigh, shin, foot, hip, ankle, new Vector3(sole.x + side * 0.25f, 0.6f, -2f), ThighLength, ShinLength);
            foot.localRotation = Quaternion.Euler(0f, side * -16f, 0f);
        }

        // ── Shape ─────────────────────────────────────────────────────────────

        private Transform Joint(string label)
        {
            var joint = new GameObject(label).transform;
            joint.SetParent(_root, false);
            return joint;
        }

        private static Transform Marker(Transform parent, float up)
        {
            var marker = new GameObject("Marker").transform;
            marker.SetParent(parent, false);
            marker.localPosition = new Vector3(0f, up, 0f);
            return marker;
        }

        // Shade, embers, blade edge, how freely it hangs: what the actor shader reads from the colour.
        private static Color Paint(float shade, float ember = 0f, float edge = 0f, float hang = 0f) => new Color(shade, ember, edge, hang);

        private static Ring R(float x, float y, float z, float right, float forward, Color paint, float square = 0f)
            => new Ring(new Vector3(x, y, z), right, forward, square) { Colour = paint };

        private void Part(Transform joint, Material material, float facet, System.Action<MeshMaker> build)
        {
            var maker = new MeshMaker();
            build(maker);
            if (facet > 0f) maker.Facet(0, facet);
            else            maker.SmoothNormals();
            Mesh mesh = _materials.Own(maker.Build(joint.name));
            _renderers.Add(StageParts.Renderer(joint, joint.name + "Part", mesh, material));
        }

        private void BuildTorso()
        {
            Color lit = Paint(1f), cracked = Paint(0.95f, 0.85f), dark = Paint(0.5f);
            Part(_chest, _plate, 0.35f, m =>
            {
                m.Loft(new[]
                {
                    R(0f, -0.36f, 0f, 0.20f, 0.15f, dark), R(0f, -0.24f, 0f, 0.195f, 0.15f, cracked), R(0f, -0.10f, -0.01f, 0.245f, 0.185f, cracked, 0.2f),
                    R(0f, 0.06f, -0.015f, 0.300f, 0.215f, cracked, 0.3f), R(0f, 0.20f, 0f, 0.310f, 0.205f, lit, 0.3f), R(0f, 0.31f, 0.01f, 0.235f, 0.165f, lit, 0.2f),
                    R(0f, 0.39f, 0.01f, 0.125f, 0.120f, dark),
                }, Round);
                // Ridge down the breastplate, and a collar that hides the neck.
                m.Loft(new[] { R(0f, -0.20f, -0.165f, 0.020f, 0.02f, lit), R(0f, 0.04f, -0.225f, 0.035f, 0.03f, lit), R(0f, 0.22f, -0.200f, 0.020f, 0.02f, lit) }, 4);
                m.Loft(new[] { R(0f, 0.28f, 0f, 0.240f, 0.19f, lit), R(0f, 0.36f, 0.01f, 0.215f, 0.18f, lit), R(0f, 0.45f, 0.03f, 0.235f, 0.20f, lit) }, Round, false, false);
            });
            // Shoulders: three plates a side, each over the last.
            foreach (float side in new[] { -1f, 1f })
                Part(side < 0f ? _upperLeft : _upperRight, _plate, 0.55f, m =>
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 0.02f + i * 0.10f, grow = 1f - i * 0.17f;
                        m.Loft(new[]
                        {
                            R(0f, y - 0.13f, 0f, 0.060f * grow, 0.070f * grow, lit), R(0f, y - 0.07f, 0f, 0.135f * grow, 0.150f * grow, lit),
                            R(0f, y + 0.03f, 0f, 0.165f * grow, 0.180f * grow, lit), R(0f, y + 0.11f, 0f, 0.172f * grow, 0.186f * grow, Paint(0.7f)),
                        }, 10, true, false);
                    }
                    m.Loft(new[] { R(0f, -0.05f, 0f, 0.075f, 0.080f, dark), R(0f, UpperArm, 0f, 0.060f, 0.065f, dark) }, 8);
                });

            Part(_hips, _plate, 0.35f, m => m.Loft(new[]
            {
                R(0f, -0.14f, 0f, 0.205f, 0.165f, dark), R(0f, -0.02f, 0f, 0.225f, 0.180f, lit, 0.2f), R(0f, 0.05f, 0f, 0.215f, 0.170f, lit, 0.2f), R(0f, 0.12f, 0f, 0.185f, 0.145f, dark),
            }, Round));
            Part(_hips, _cloth, 0f, m => Skirt(m));
            Part(_chest, _cloth, 0f, m => Cape(m));
        }

        // Strips of burnt cloth from the belt, no two the same length.
        private static void Skirt(MeshMaker m)
        {
            const int strips = 11, rows = 6;
            for (int s = 0; s < strips; s++)
            {
                float from = s / (float)strips, wide = 1.18f / strips;
                float length = 0.52f + 0.34f * StageNoise.Value(s * 3.1f, 2f, 0f);
                m.Grid(3, rows, (c, r) =>
                {
                    float up = r / (rows - 1f), down = 1f - up;
                    float narrow = Mathf.Lerp(0.45f, 1f, up);
                    float angle = (from + wide * (0.5f + (c / 2f - 0.5f) * narrow)) * 2f * Mathf.PI;
                    float flare = 1f + down * 0.42f + (s % 2) * 0.03f;
                    return new Vector3(Mathf.Cos(angle) * 0.225f * flare, 0.02f - down * length, Mathf.Sin(angle) * 0.185f * flare);
                }, (c, r) => new Vector2(from * 2f + c * 0.06f, r * 0.12f), flip: false);
            }
            m.Paint((p, n, was) => Paint(Mathf.Clamp01(0.95f + p.y * 0.5f), Mathf.Clamp01((-p.y - 0.5f) * 2.2f), 0f, Mathf.Clamp01(-p.y * 1.6f)));
        }

        private static void Cape(MeshMaker m)
        {
            const int columns = 13, rows = 9;
            m.Grid(columns, rows, (c, r) =>
            {
                float across = c / (columns - 1f) * 2f - 1f, down = 1f - r / (rows - 1f);
                float ragged = 1.18f + 0.26f * StageNoise.Value(c * 1.7f, 4f, 0f);
                float half   = Mathf.Lerp(0.30f, 0.56f, down);
                float fold   = Mathf.Sin(across * 9f) * 0.035f * down;
                return new Vector3(across * half, 0.34f - down * ragged, 0.17f + down * 0.20f - across * across * 0.10f + fold);
            }, (c, r) => new Vector2(c * 0.08f, r * 0.14f));
            m.Paint((p, n, was) => Paint(0.8f, Mathf.Clamp01((-p.y - 0.62f) * 2.4f), 0f, Mathf.Clamp01((0.34f - p.y) * 0.9f)));
        }

        private void BuildHead()
        {
            Color lit = Paint(1f), dark = Paint(0.04f);
            // The hood: rings that grow back from the brow, left open where the face should be.
            Part(_head, _cloth, 0f, m =>
            {
                const int around = 17, deep = 7;
                m.Grid(around, deep, (c, r) =>
                {
                    float turn  = Mathf.Lerp(-0.80f, 0.80f, c / (around - 1f)) * Mathf.PI;   // 0 is straight up
                    float back  = r / (deep - 1f);
                    float close = Mathf.Sqrt(Mathf.Max(0f, 1f - back * back * 0.96f));
                    float brow  = Mathf.Max(0f, Mathf.Cos(turn)) * (1f - back) * 0.07f;
                    return new Vector3(Mathf.Sin(turn) * 0.158f * Mathf.Lerp(1f, 1.10f, Mathf.Sin(back * Mathf.PI)) * close,
                                       0.12f + Mathf.Cos(turn) * 0.205f * close + (1f - back) * 0.012f,
                                       -0.165f - brow + back * 0.36f);
                }, (c, r) => new Vector2(c * 0.05f, r * 0.07f), flip: true);
                m.Paint((p, n, was) => Paint(Mathf.Clamp01(0.55f + p.y * 1.6f)));
            });
            // Nothing inside it but the dark.
            Part(_head, _plate, 0f, m => m.Loft(new[]
            {
                R(0f, -0.10f, 0f, 0.075f, 0.075f, dark), R(0f, 0.02f, -0.02f, 0.112f, 0.115f, dark), R(0f, 0.14f, -0.02f, 0.130f, 0.120f, dark),
                R(0f, 0.25f, 0f, 0.095f, 0.095f, dark), R(0f, 0.31f, 0.02f, 0.020f, 0.02f, dark),
            }, 10));
            Part(_head, _ember, 0f, m =>
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    Color glow = Paint(1f, 1f);
                    var ring = new Ring(new Vector3(side * 0.050f, 0.128f, -0.142f), 0f, 0f) { Colour = glow };
                    ring.Right = new Vector3(0.026f, side * 0.007f, 0f);
                    ring.Forward = new Vector3(0f, 0.0065f, 0f);
                    Ring tip = ring;
                    tip.Centre += new Vector3(0f, 0f, -0.010f);
                    tip.Right *= 0.5f;
                    tip.Forward *= 0.5f;
                    m.Loft(new[] { tip, ring }, 8);
                    m.Loft(new[] { ring, tip }, 8);
                }
            });
        }

        private void BuildLimbs()
        {
            Color lit = Paint(1f), cracked = Paint(0.95f, 0.6f), dark = Paint(0.55f);
            foreach (Transform fore in new[] { _foreLeft, _foreRight })
                Part(fore, _plate, 0.45f, m => m.Loft(new[]
                {
                    R(0f, -0.05f, 0f, 0.080f, 0.085f, lit), R(0f, 0.02f, 0f, 0.092f, 0.095f, lit), R(0f, 0.12f, 0f, 0.075f, 0.080f, cracked),
                    R(0f, ForeArm - 0.09f, 0f, 0.056f, 0.060f, cracked), R(0f, ForeArm - 0.04f, 0f, 0.078f, 0.080f, lit), R(0f, ForeArm, 0f, 0.066f, 0.070f, dark),
                }, 9));
            foreach (Transform hand in new[] { _handLeft, _handRight })
                Part(hand, _plate, 0.6f, m => m.Loft(new[]
                {
                    R(0f, -0.045f, 0f, 0.048f, 0.052f, dark, 0.5f), R(0f, 0.01f, 0f, 0.060f, 0.062f, lit, 0.6f), R(0f, 0.06f, 0f, 0.050f, 0.054f, lit, 0.6f),
                }, 8));

            foreach (Transform thigh in new[] { _thighLeft, _thighRight })
                Part(thigh, _plate, 0.35f, m => m.Loft(new[]
                {
                    R(0f, -0.04f, 0f, 0.115f, 0.120f, dark), R(0f, 0.20f, 0f, 0.112f, 0.115f, lit), R(0f, ThighLength - 0.08f, 0f, 0.082f, 0.088f, lit), R(0f, ThighLength, 0f, 0.075f, 0.080f, dark),
                }, 9));
            foreach (Transform shin in new[] { _shinLeft, _shinRight })
                Part(shin, _plate, 0.45f, m =>
                {
                    m.Loft(new[]
                    {
                        R(0f, -0.06f, 0f, 0.090f, 0.100f, lit), R(0f, 0.04f, 0.01f, 0.108f, 0.120f, lit), R(0f, 0.18f, 0f, 0.086f, 0.095f, cracked),
                        R(0f, ShinLength - 0.06f, 0f, 0.056f, 0.062f, cracked), R(0f, ShinLength, 0f, 0.064f, 0.070f, dark),
                    }, 9);
                });
            foreach (Transform foot in new[] { _footLeft, _footRight })
                Part(foot, _plate, 0.5f, m => m.Loft(new[]
                {
                    R(0f, -AnkleHeight, -0.075f, 0.066f, 0.175f, dark, 0.4f), R(0f, -0.03f, -0.060f, 0.064f, 0.155f, lit, 0.3f), R(0f, 0.05f, 0.005f, 0.062f, 0.070f, lit),
                }, 10));
        }

        private void BuildSword()
        {
            Color steel = Paint(1f, 0.5f), edge = Paint(1f, 0f, 1f), dark = Paint(0.5f);
            Part(_sword, Skin.Blade, 1f, m =>
            {
                // A long diamond section with a chipped, narrowing outline; the outer corners are the edge.
                const int rows = 12;
                for (int face = 0; face < 2; face++)
                {
                    float z = face == 0 ? -BladeThick : BladeThick;
                    m.Grid(5, rows, (c, r) =>
                    {
                        float up = r / (rows - 1f);
                        float half = BladeHalf * Mathf.Lerp(1.12f, 0.78f, up) * (up > 0.9f ? Mathf.InverseLerp(1f, 0.9f, up) : 1f);
                        half *= 1f - 0.14f * StageNoise.Value(up * 17f, c < 2 ? 3f : 8f, 1f);
                        float across = c / 2f - 1f;
                        return new Vector3(across * half, BladeStart + up * BladeLength, Mathf.Abs(across) > 0.9f ? 0f : z * (Mathf.Abs(across) > 0.4f ? 0.9f : 0.55f));
                    }, (c, r) => new Vector2(c * 0.05f, r * 0.12f), flip: face == 1);
                }
                m.Paint((p, n, was) => Mathf.Abs(p.z) < 0.001f && p.y > BladeStart ? edge : steel);
            });
            Part(_sword, Skin.Blade, 0.6f, m =>
            {
                var bar = new Ring(new Vector3(-0.21f, BladeStart - 0.045f, 0f), 0f, 0f) { Colour = Paint(0.8f), Square = 0.4f };
                bar.Right   = new Vector3(0f, 0.018f, 0f);
                bar.Forward = new Vector3(0f, 0f, -0.020f);
                Ring middle = bar, end = bar;
                middle.Centre.x = 0f;
                middle.Centre.y -= 0.02f;
                middle.Right *= 1.9f;
                middle.Forward *= 1.6f;
                end.Centre.x = 0.21f;
                m.Loft(new[] { bar, middle, end }, 6);
                m.Loft(new[] { R(0f, -0.40f, 0f, 0.020f, 0.020f, dark), R(0f, -0.10f, 0f, 0.023f, 0.023f, dark), R(0f, 0.10f, 0f, 0.020f, 0.020f, dark) }, 7);
                m.Loft(new[] { R(0f, -0.47f, 0f, 0.012f, 0.012f, steel), R(0f, -0.43f, 0f, 0.036f, 0.036f, steel), R(0f, -0.39f, 0f, 0.018f, 0.018f, steel) }, 7);
            });
        }
    }
}
