using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fenrir.Stage
{
    internal enum PuffKind { Tongue = 0, Speck = 1, Smoke = 2, Glow = 3 }

    /// <summary>One small piece of an element in the air. Whoever throws it says how it lives.</summary>
    internal struct Puff
    {
        public PuffKind Kind;
        public Vector3  At, Speed;
        public float    Life, From, To;      // seconds, and its half-width when born and when gone
        public float    Heat;                // 0 dull, 1 the element's usual colour, above 1 its bright heart
        public float    Long;                // length against width along the way it flies
        public float    Lift, Drag, Curl;    // metres a second each second upwards; share of speed lost a second; wandering
        public Transform Pull;               // drawn to this, if anything
        public float    PullStrength;
        public int      On;                  // 1 left hand, 2 right: it burns there, goes along and dies if left behind; 0 for the open air
    }

    /// <summary>
    /// Every flame, spark and wisp of the player's casts: one pool, one mesh, one draw. The pieces are
    /// moved here and shaped by the shader. Nothing is allocated once it exists.
    /// </summary>
    internal sealed class SpellFxSwarm
    {
        private const float NearFades = 0.27f;   // metres from the eye: closer, a wisp would fill the view
        private const int   MacMost = 1100, PhoneMost = 480;
        private const float FullRichness = 90f;          // the sparks a burst has on the best machine
        private const float Unculled = 200f;
        private const float Leash = 0.105f, LeftBehindSeconds = 0.07f;   // a flame further than this from its hand has nothing left to burn
        // Above a fist that rests, flames draw together. One that wandered off sideways would hang in the air beside the arm.
        private const float Beside = 0.030f, WiderBySpeed = 0.03f;       // metres from the palm, and more for each metre a second the hand moves
        private const float SidewaysLeast = 0.04f, SidewaysByRise = 0.35f;     // metres a second, and for each it rises
        private const float GoesAlong = 0.80f;           // of the hand's movement, when young; less as it ages
        private const float CurlRate = 2.3f, CurlSize = 5.5f;
        private const float SlowestStretch = 0.25f;      // metres a second below which a piece simply stands upright
        private const float SpeedStretch = 0.10f, MostStretch = 2.4f;

        [StructLayout(LayoutKind.Sequential)]
        private struct Corner { public Vector3 At; public Vector4 Shape; public Vector4 Look; }

        private struct Piece { public Puff What; public float Age, Seed, Lean; }

        private readonly Piece[] _pieces;
        private readonly Mesh _mesh;
        private readonly MeshRenderer _view;
        private NativeArray<Corner> _corners;
        private readonly Vector3[] _hands = new Vector3[2], _handMoved = new Vector3[2];
        private int _count;
        private uint _random = 0x9E3779B9;

        /// <summary>How many pieces an effect may throw here, against the best machine.</summary>
        public float Richness { get; }
        /// <summary>Fewer pieces are drawn a little larger, so a flame keeps its body.</summary>
        public float Fill { get; }
        public int Count => _count;

        public SpellFxSwarm(Transform root, Material material, StageQuality quality)
        {
            Richness = Mathf.Clamp(quality.SparksPerBurst / FullRichness, 0.4f, 1f);
            Fill     = Mathf.Lerp(1.22f, 1f, Richness);
            int most = Mathf.RoundToInt(Mathf.Lerp(PhoneMost, MacMost, Mathf.InverseLerp(0.4f, 1f, Richness)));
            _pieces  = new Piece[most];
            _corners = new NativeArray<Corner>(most * 4, Allocator.Persistent);

            _mesh = new Mesh { name = "Swarm" };
            _mesh.MarkDynamic();
            _mesh.SetVertexBufferParams(most * 4,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4));
            var indices = new ushort[most * 6];
            for (int i = 0; i < most; i++)
            {
                int v = i * 4, t = i * 6;
                indices[t]     = (ushort)v; indices[t + 1] = (ushort)(v + 1); indices[t + 2] = (ushort)(v + 2);
                indices[t + 3] = (ushort)v; indices[t + 4] = (ushort)(v + 2); indices[t + 5] = (ushort)(v + 3);
            }
            _mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
            _mesh.SetIndexBufferData(indices, 0, 0, indices.Length);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * Unculled);
            _view = StageParts.Renderer(root, "Swarm", _mesh, material);
            // Drawn once at the start, too small to see: the first real flame must not wait for the graphics card.
            Throw(new Puff { At = root.position, Life = 0.1f, Long = 1f });
        }

        // ── Throwing ──────────────────────────────────────────────────────────

        public float Random01()
        {
            _random ^= _random << 13;
            _random ^= _random >> 17;
            _random ^= _random << 5;
            return (_random & 0xFFFFFF) / (float)0x1000000;
        }

        public float Range(float a, float b) => a + (b - a) * Random01();

        public Vector3 Within()
        {
            Vector3 v;
            do v = new Vector3(Random01() * 2f - 1f, Random01() * 2f - 1f, Random01() * 2f - 1f);
            while (v.sqrMagnitude > 1f);
            return v;
        }

        /// <summary>
        /// How many pieces to throw this frame for a steady rate, given for the best machine. What is left
        /// over is carried on, so a thin flow stays even at any frame rate.
        /// </summary>
        public int Due(ref float carried, float perSecond, float seconds)
        {
            carried += perSecond * Richness * seconds;
            int whole = (int)carried;
            carried -= whole;
            return whole;
        }

        public int Some(float count) => Mathf.CeilToInt(count * Richness);

        public void Throw(in Puff puff)
        {
            int at = _count;
            if (at < _pieces.Length) _count++;
            else at = (int)(Random01() * _pieces.Length);     // full: something already dying makes room
            _pieces[at] = new Piece { What = puff, Seed = Random01(), Lean = Range(-0.35f, 0.35f) };
            if (puff.Kind == PuffKind.Speck) return;
            _pieces[at].What.From *= Fill;
            _pieces[at].What.To   *= Fill;
        }

        public void Clear() => _count = 0;

        /// <summary>Where a hand is now. Call it every frame, before new flames are born on it.</summary>
        public void Track(int hand, Vector3 at)
        {
            _handMoved[hand] = at - _hands[hand];
            _hands[hand]     = at;
        }

        // ── Time ──────────────────────────────────────────────────────────────

        public void Advance(float seconds, float clock, float ground, Transform eye)
        {
            for (int i = _count - 1; i >= 0; i--)
            {
                ref Piece p = ref _pieces[i];
                bool newborn = p.Age <= 0f;
                p.Age += seconds;
                if (p.Age >= p.What.Life) { _pieces[i] = _pieces[--_count]; continue; }

                ref Puff w = ref p.What;
                w.Speed.y += w.Lift * seconds;
                w.Speed   *= Mathf.Exp(-w.Drag * seconds);
                if (w.Curl > 0f)
                {
                    float t = clock * CurlRate + p.Seed * 40f;
                    w.Speed += new Vector3(Mathf.Sin(t * 2.1f + w.At.y * 9f), Mathf.Sin(t * 1.3f + w.At.x * 7f) * 0.4f, Mathf.Cos(t * 1.7f + w.At.y * 8f)) * (w.Curl * CurlSize * seconds);
                }
                if (w.Pull != null)
                {
                    Vector3 to = w.Pull.position - w.At;
                    float near = to.magnitude;
                    w.Speed += to * (w.PullStrength * seconds / Mathf.Max(0.05f, near));
                    if (near < 0.03f) p.Age = w.Life;       // it has arrived
                }
                if (w.On > 0)
                {
                    // One born this frame was born where the hand is now.
                    if (!newborn) w.At += _handMoved[w.On - 1] * (GoesAlong * (1f - p.Age / w.Life));
                    Vector3 from = w.At - _hands[w.On - 1];
                    if (from.sqrMagnitude > Leash * Leash) p.Age += seconds * w.Life / LeftBehindSeconds;
                    // Level with the ground in every direction: what drifts towards the eye is seen to drift outwards too.
                    float hand = seconds > 1e-5f ? _handMoved[w.On - 1].magnitude / seconds : 0f, rise = w.Speed.y;
                    Vector3 level = new Vector3(w.Speed.x, 0f, w.Speed.z), away = new Vector3(from.x, 0f, from.z);
                    float most = hand + SidewaysLeast + SidewaysByRise * Mathf.Max(0f, rise), off = away.magnitude;
                    if (off > Beside + hand * WiderBySpeed) level -= away * (Mathf.Max(0f, Vector3.Dot(level, away) / off - hand) / off);
                    level = Vector3.ClampMagnitude(level, most);
                    w.Speed = new Vector3(level.x, rise, level.z);
                }
                w.At += w.Speed * seconds;
                if (w.At.y < ground + 0.01f) { w.At.y = ground + 0.01f; w.Speed.y = Mathf.Abs(w.Speed.y) * 0.3f; }
            }
            _view.enabled = _count > 0;
            if (_count > 0) Draw(eye);
        }

        private void Draw(Transform eye)
        {
            Vector3 eyeAt = eye.position, right = eye.right, up = eye.up, ahead = eye.forward;
            for (int i = 0; i < _count; i++)
            {
                ref Piece p = ref _pieces[i];
                ref Puff w = ref p.What;
                float age  = Mathf.Clamp01(p.Age / w.Life);
                float half = Mathf.Lerp(w.From, w.To, 1f - (1f - age) * (1f - age));

                // Along the way it flies as the eye sees it; what hardly moves stands up, leaning a little.
                Vector3 toEye = (eyeAt - w.At).normalized;
                Vector3 flat  = Vector3.ProjectOnPlane(w.Speed, toEye);
                float   fast  = flat.magnitude;
                Vector3 still = up + right * p.Lean;
                Vector3 along = Vector3.Lerp(still, fast > 1e-4f ? flat / fast : still, Mathf.InverseLerp(0f, SlowestStretch * 2f, fast));
                along = Vector3.ProjectOnPlane(along, toEye).normalized;
                Vector3 side = Vector3.Cross(along, toEye);
                float length = half * (w.Long + (w.Kind == PuffKind.Smoke || w.Kind == PuffKind.Glow ? 0f : Mathf.Min(MostStretch, fast * SpeedStretch * w.Long)));

                Vector3 a = side * half, b = along * length;
                // A flame hangs from its root, everything else from its middle.
                Vector3 centre = w.Kind == PuffKind.Tongue ? w.At + b * 0.55f : w.At;
                float beyond = Vector3.Dot(centre - eyeAt, ahead);
                var look = new Vector4((float)w.Kind, w.Heat, Mathf.Clamp01((beyond - NearFades) * 6f), length / Mathf.Max(1e-4f, half));
                int v = i * 4;
                _corners[v]     = new Corner { At = centre - a - b, Shape = new Vector4(-1f, -1f, p.Seed, age), Look = look };
                _corners[v + 1] = new Corner { At = centre - a + b, Shape = new Vector4(-1f, 1f, p.Seed, age), Look = look };
                _corners[v + 2] = new Corner { At = centre + a + b, Shape = new Vector4(1f, 1f, p.Seed, age), Look = look };
                _corners[v + 3] = new Corner { At = centre + a - b, Shape = new Vector4(1f, -1f, p.Seed, age), Look = look };
            }
            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
            _mesh.SetVertexBufferData(_corners, 0, 0, _count * 4, 0, quiet);
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, _count * 6) { vertexCount = _count * 4 }, quiet);
        }

        public void Dispose()
        {
            if (_corners.IsCreated) _corners.Dispose();
            if (_mesh != null) Object.Destroy(_mesh);
        }
    }
}
