using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// One forearm and hand: the skinned mesh and its bones. In every bone +Y runs along it and +Z
    /// comes out of the palm.
    /// </summary>
    internal sealed class CasterHandsRig
    {
        public const int Fingers = 5;              // thumb, index, middle, ring, little

        private const int    Fore = 0, Wrist = 1, FirstFinger = 2, PartsPerFinger = 3;
        public const float   UpperArm = 0.42f;     // longer than life: a cast must reach
        public const float   ForeArm  = 0.25f;     // as the model has it
        /// <summary>Where the right arm hangs from, in the camera's space.</summary>
        public static readonly Vector3 Shoulder = new Vector3(0.215f, -0.335f, -0.020f);
        private const float  Straightest = 0.998f;
        private const float  Unculled = 4f;

        // The furthest each joint bends, in degrees.
        private static readonly Vector3 ThumbFlex = new Vector3(28f, 42f, 55f), FingerFlex = new Vector3(82f, 100f, 72f);
        private const float SpreadCentre = 1.2f, SpreadShare = -0.8f;   // which finger stays put, and how the rest fan out
        private static readonly Vector3 PalmCentre = new Vector3(0f, 0.058f, 0.016f);
        private const float TipReach = 0.021f;

        private readonly Transform[] _bones;
        private readonly Quaternion[] _rest;
        private readonly float _side, _foreArm;
        private readonly Transform _upper;

        /// <summary>As last shown, in the pose's space: for whoever measures a blow.</summary>
        public Vector3 ShoulderAt { get; private set; }
        public float   ElbowAngle { get; private set; }
        public float   WristBend  { get; private set; }

        public Material Skin { get; }
        public Transform Hand => _bones[Wrist];
        /// <summary>Just above the hollow of the hand, where what it holds floats.</summary>
        public Transform PalmPoint { get; }
        public Vector3 Palm => PalmPoint.position;
        public Vector3 PalmWay => Hand.forward;
        public Vector3 FingerWay => Hand.up;
        /// <summary>Out of the fist on the thumb's side: where a held weapon points.</summary>
        public Vector3 ThumbWay => Hand.right * -_side;
        /// <summary>The front of a closed fist.</summary>
        public Vector3 Front => (Joint(1, 0) + Joint(2, 0) + Joint(3, 0) + Joint(4, 0)) * 0.25f + FingerWay * FrontOfFist;
        private const float FrontOfFist = 0.022f;
        /// <summary>The middle of the hand's cutting edge, below the little finger, and the way it cuts.</summary>
        public Vector3 Edge => Vector3.Lerp(Joint(4, 0), Tip(4), 0.4f);
        public Vector3 EdgeWay => -ThumbWay;
        public Vector3 Tip(int finger) => _bones[FirstFinger + finger * PartsPerFinger + 2].TransformPoint(0f, TipReach, 0f);
        /// <summary>A place on the forearm: 0 at the elbow, 1 at the wrist.</summary>
        public Vector3 OnForearm(float along) => _bones[Fore].TransformPoint(0f, _foreArm * along, 0f);
        public Vector3 Joint(int finger, int part) => _bones[FirstFinger + finger * PartsPerFinger + part].position;

        public CasterHandsRig(Transform root, StageMaterials materials, CasterHandsModel model, bool left)
        {
            _side = left ? -1f : 1f;
            var holder = new GameObject(left ? "LeftHand" : "RightHand").transform;
            holder.SetParent(root, false);
            int count = model.Parents.Length;
            _bones = new Transform[count + 1];     // the last one is the upper arm, which the model has no bone for
            _rest  = new Quaternion[count];
            var poses = new Matrix4x4[count + 1];
            var turns = new Quaternion[count];
            for (int i = 0; i < count; i++)
            {
                Vector3 at = Side(model.Origins[i]);
                turns[i] = Quaternion.LookRotation(-Side(model.Backs[i]), Side(model.Ways[i]));
                int parent = model.Parents[i];
                Quaternion under = parent < 0 ? Quaternion.identity : turns[parent];
                Transform bone = new GameObject("Bone" + i).transform;
                bone.SetParent(parent < 0 ? holder : _bones[parent], false);
                _rest[i] = Quaternion.Inverse(under) * turns[i];
                bone.localRotation = _rest[i];
                bone.localPosition = parent < 0 ? at : Quaternion.Inverse(under) * (at - Side(model.Origins[parent]));
                _bones[i] = bone;
                poses[i] = Matrix4x4.TRS(at, turns[i], Vector3.one).inverse;
            }
            _upper = _bones[count] = new GameObject("Upper").transform;
            _upper.SetParent(_bones[Fore], false);
            poses[count] = poses[Fore];
            PalmPoint = new GameObject("Palm").transform;
            PalmPoint.SetParent(Hand, false);
            PalmPoint.localPosition = PalmCentre;
            _foreArm = model.Origins[Wrist].y - model.Origins[Fore].y;

            Mesh mesh = materials.Own(model.Build(left));
            mesh.bindposes = poses;
            Skin = materials.Make("CasterSkin");
            Skin.SetTexture(MapId, model.Map);
            var view = new GameObject("Skin").AddComponent<SkinnedMeshRenderer>();
            view.transform.SetParent(holder, false);
            view.sharedMesh     = mesh;
            view.bones          = _bones;
            view.sharedMaterial = Skin;
            view.localBounds    = new Bounds(Vector3.zero, Vector3.one * Unculled);
            view.skinnedMotionVectors = false;
            StageParts.Quiet(view);
        }
        private static readonly int MapId = Shader.PropertyToID("_Map");

        private Vector3 Side(Vector3 v) => new Vector3(v.x * _side, v.y, v.z);

        /// <summary>The way the forearm points, for a wrist, a shoulder and the side the elbow is held to.</summary>
        public static Vector3 Bend(Vector3 wrist, Vector3 shoulder, Vector3 elbowWay)
        {
            Vector3 line = wrist - shoulder, way = line.normalized;
            float far  = Mathf.Clamp(line.magnitude, UpperArm - ForeArm + 0.01f, (UpperArm + ForeArm) * Straightest);
            float near = (UpperArm * UpperArm + far * far - ForeArm * ForeArm) / (2f * far);
            float off  = Mathf.Sqrt(Mathf.Max(0f, UpperArm * UpperArm - near * near));
            return (way * (far - near) - Vector3.ProjectOnPlane(elbowWay, way).normalized * off).normalized;
        }

        /// <param name="shoulder">Where the arm hangs from, in the same space as the pose.</param>
        public void Show(in HandPose pose, Vector3 shoulder)
        {
            shoulder += pose.Shoulder;
            // The upper arm goes from there to wherever the shoulder is: only its lower end is ever in view.
            Vector3 along = pose.Along.normalized, elbow = pose.At - along * _foreArm;
            ShoulderAt = shoulder;
            ElbowAngle = Vector3.Angle(shoulder - elbow, along);
            WristBend  = Vector3.Angle(along, pose.Turn * Vector3.up);

            // The forearm rolls with the hand: the wrist itself hardly twists.
            Vector3 across = Vector3.ProjectOnPlane(pose.Turn * Vector3.right, along);
            Quaternion fore = Quaternion.LookRotation(Vector3.Cross(across, along), along);
            _bones[Fore].localPosition  = elbow;
            _bones[Fore].localRotation  = fore;
            _bones[Wrist].localRotation = Quaternion.Inverse(fore) * pose.Turn;
            _upper.localRotation = Quaternion.Inverse(fore) * Quaternion.FromToRotation(along, (elbow - shoulder).normalized) * fore;

            for (int f = 0; f < Fingers; f++)
            {
                bool thumb = f == 0;
                float knuckle = thumb ? pose.Thumb.x : pose.Base[f - 1];
                float middle  = thumb ? pose.Thumb.y : pose.Tips[f - 1];
                float end     = thumb ? pose.Thumb.z : pose.Tips[f - 1];
                Vector3 flex  = thumb ? ThumbFlex : FingerFlex;
                float fan     = thumb ? 0f : pose.Spread * (f - 1 - SpreadCentre) * SpreadShare * _side;
                int first = FirstFinger + f * PartsPerFinger;
                _bones[first].localRotation     = _rest[first] * (thumb ? Quaternion.AngleAxis(pose.Tuck.x * _side, Vector3.up) * Quaternion.AngleAxis(pose.Tuck.y * _side, Vector3.forward) : Quaternion.Euler(0f, 0f, fan)) * Quaternion.Euler(flex.x * knuckle, 0f, 0f);
                _bones[first + 1].localRotation = _rest[first + 1] * Quaternion.Euler(flex.y * middle, 0f, 0f);
                _bones[first + 2].localRotation = _rest[first + 2] * Quaternion.Euler(flex.z * end, 0f, 0f);
            }
        }
    }
}
