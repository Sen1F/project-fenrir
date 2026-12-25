using System;
using System.IO;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The hand made by tools/art/blender/make_hands.py, read once for both hands: the left one is the
    /// right one mirrored, so they share one file and one map.
    /// </summary>
    internal sealed class CasterHandsModel
    {
        private const string MeshFile = "Stage/caster_hand", MapFile = "Stage/caster_hand_map";
        private const uint   Magic      = 0x4E414843;
        private const int    Anisotropy = 4;

        public int[]     Parents { get; private set; }
        public Vector3[] Origins { get; private set; }
        public Vector3[] Ways    { get; private set; }    // along each bone
        public Vector3[] Backs   { get; private set; }    // out of the back of the hand
        public Texture2D Map     { get; private set; }

        private Vector3[]    _positions, _normals;
        private Vector4[]    _tangents;
        private Vector2[]    _uvs;
        private Color32[]    _colours;
        private BoneWeight[] _weights;
        private int[]        _triangles;

        public static CasterHandsModel Load(StageMaterials materials)
        {
            TextAsset file = Resources.Load<TextAsset>(MeshFile), map = Resources.Load<TextAsset>(MapFile);
            if (file == null || map == null) throw new InvalidOperationException($"Resources/{MeshFile} or its map is missing.");
            var model = new CasterHandsModel();
            using (var reader = new BinaryReader(new MemoryStream(file.bytes))) model.Read(reader);
            model.Map = materials.Own(new Texture2D(2, 2, TextureFormat.RGBA32, true, true) { name = "CasterHandMap" });
            model.Map.LoadImage(map.bytes, true);
            model.Map.anisoLevel = Anisotropy;
            return model;
        }

        private void Read(BinaryReader r)
        {
            if (r.ReadUInt32() != Magic) throw new InvalidDataException($"Resources/{MeshFile} is not a hand.");
            int vertices = r.ReadInt32(), indices = r.ReadInt32(), bones = r.ReadInt32();
            Vector3 Three() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            float Part() => r.ReadInt16() / (float)short.MaxValue;

            Parents = new int[bones];
            Origins = new Vector3[bones];
            Ways    = new Vector3[bones];
            Backs   = new Vector3[bones];
            for (int i = 0; i < bones; i++) { Parents[i] = r.ReadInt32(); Origins[i] = Three(); Ways[i] = Three(); Backs[i] = Three(); }

            _positions = new Vector3[vertices];
            _normals   = new Vector3[vertices];
            _tangents  = new Vector4[vertices];
            _uvs       = new Vector2[vertices];
            _colours   = new Color32[vertices];
            _weights   = new BoneWeight[vertices];
            _triangles = new int[indices];
            for (int i = 0; i < vertices; i++) _positions[i] = Three();
            for (int i = 0; i < vertices; i++) _normals[i]   = new Vector3(Part(), Part(), Part());
            for (int i = 0; i < vertices; i++) _tangents[i]  = new Vector4(Part(), Part(), Part(), Part());
            for (int i = 0; i < vertices; i++) _uvs[i]       = new Vector2(r.ReadSingle(), r.ReadSingle());
            for (int i = 0; i < vertices; i++) _colours[i]   = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
            for (int i = 0; i < vertices; i++)
                _weights[i] = new BoneWeight { boneIndex0 = r.ReadByte(), boneIndex1 = r.ReadByte(), boneIndex2 = r.ReadByte(), boneIndex3 = r.ReadByte() };
            for (int i = 0; i < vertices; i++)
            {
                float a = r.ReadUInt16(), b = r.ReadUInt16(), c = r.ReadUInt16(), d = r.ReadUInt16(), all = a + b + c + d;
                _weights[i].weight0 = a / all;
                _weights[i].weight1 = b / all;
                _weights[i].weight2 = c / all;
                _weights[i].weight3 = d / all;
            }
            for (int i = 0; i < indices; i++) _triangles[i] = r.ReadUInt16();
            AddUpperArm();
        }

        // The model ends a hand's breadth beyond the elbow. What is there is drawn out into an upper arm, with a bone
        // of its own after all the others.
        private const float ElbowAt = -0.25f, LongerBeyond = 4.2f, Blend = 0.02f;
        private const float SleeveFrom = -0.12f, SleeveWidth = 0.56f, SleeveShade = 0.26f, ShadeFrom = -0.05f, ShadeTo = -0.20f;      // of its width and light as modelled: a wide, bright cuff would draw the eye from the fist

        private void AddUpperArm()
        {
            for (int i = 0; i < _positions.Length; i++)
            {
                if (_colours[i].a > 127)
                {
                    float slim = Mathf.Lerp(1f, SleeveWidth, Mathf.InverseLerp(SleeveFrom, ElbowAt, _positions[i].y));
                    _positions[i].x *= slim;
                    _positions[i].z *= slim;
                    _colours[i].r = (byte)(_colours[i].r * Mathf.Lerp(1f, SleeveShade, Mathf.InverseLerp(ShadeFrom, ShadeTo, _positions[i].y)));
                }
                float beyond = ElbowAt - _positions[i].y;
                if (beyond < -Blend) continue;
                float share = Mathf.Clamp01((beyond + Blend) / (2f * Blend));
                _weights[i] = new BoneWeight { boneIndex0 = Parents.Length, weight0 = share, boneIndex1 = 0, weight1 = 1f - share };
                if (beyond > 0f) _positions[i].y = ElbowAt - beyond * LongerBeyond;
            }
        }

        public Mesh Build(bool left)
        {
            var positions = (Vector3[])_positions.Clone();
            var normals   = (Vector3[])_normals.Clone();
            var tangents  = (Vector4[])_tangents.Clone();
            var triangles = (int[])_triangles.Clone();
            if (left)
            {
                for (int i = 0; i < positions.Length; i++)
                {
                    positions[i].x = -positions[i].x;
                    normals[i].x   = -normals[i].x;
                    tangents[i].x  = -tangents[i].x;
                    tangents[i].w  = -tangents[i].w;
                }
                for (int i = 0; i < triangles.Length; i += 3) (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
            }
            return new Mesh
            {
                name = left ? "LeftHand" : "RightHand", vertices = positions, normals = normals, tangents = tangents,
                uv = _uvs, colors32 = _colours, boneWeights = _weights, triangles = triangles,
            };
        }
    }
}
