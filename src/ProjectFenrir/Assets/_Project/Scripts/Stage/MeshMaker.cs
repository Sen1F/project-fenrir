using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fenrir.Stage
{
    /// <summary>One cross-section of a lofted shape: an ellipse, squared off as Square goes from 0 to 1.</summary>
    public struct Ring
    {
        public Vector3 Centre, Right, Forward;    // the two half-axes
        public float   Square;
        public Color   Colour;

        public Ring(Vector3 centre, float right, float forward, float square = 0f)
        {
            Centre  = centre;
            Right   = new Vector3(right, 0f, 0f);
            Forward = new Vector3(0f, 0f, forward);
            Square  = square;
            Colour  = Color.white;
        }
    }

    /// <summary>
    /// Collects triangles for one mesh. Shapes are added one after another, so scenery that shares a
    /// material becomes a single draw. The vertex colour carries whatever the shader asks for.
    /// </summary>
    public sealed class MeshMaker
    {
        private const float WeldsPerMetre = 2000f;

        private readonly List<Vector3> _positions = new();
        private readonly List<Vector3> _normals   = new();
        private readonly List<Vector2> _uvs       = new();
        private readonly List<Color>   _colours   = new();
        private readonly List<int>     _triangles = new();

        public int Count => _positions.Count;
        public int TriangleCount => _triangles.Count / 3;

        public int Vertex(Vector3 position, Vector2 uv, Color colour)
        {
            _positions.Add(position);
            _normals.Add(Vector3.up);
            _uvs.Add(uv);
            _colours.Add(colour);
            return _positions.Count - 1;
        }

        public void Triangle(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        /// <summary>a, b, c, d run clockwise as seen from the front.</summary>
        public void Quad(int a, int b, int c, int d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }

        /// <summary>A sheet of columns by rows; its front is seen with columns running right and rows running up.</summary>
        public int Grid(int columns, int rows, Func<int, int, Vector3> at, Func<int, int, Vector2> uv, bool flip = false)
        {
            int first = Count;
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
                Vertex(at(c, r), uv(c, r), Color.white);
            for (int r = 0; r < rows - 1; r++)
            for (int c = 0; c < columns - 1; c++)
            {
                int a = first + r * columns + c, b = a + columns;
                if (flip) Quad(a, a + 1, b + 1, b);
                else      Quad(a, b, b + 1, a + 1);
            }
            return first;
        }

        /// <summary>Joins rings into a skin, each ring above the last. Metres round and along it are the texture coordinates.</summary>
        public int Loft(IReadOnlyList<Ring> rings, int sides, bool capBottom = true, bool capTop = true)
        {
            int first = Count;
            float along = 0f;
            for (int r = 0; r < rings.Count; r++)
            {
                Ring ring = rings[r];
                if (r > 0) along += Vector3.Distance(ring.Centre, rings[r - 1].Centre);
                float girth = Mathf.PI * (ring.Right.magnitude + ring.Forward.magnitude);
                for (int s = 0; s <= sides; s++)
                {
                    float turn = s / (float)sides;
                    Vertex(Around(ring, turn), new Vector2(turn * girth, along), ring.Colour);
                }
            }

            int width = sides + 1;
            for (int r = 0; r < rings.Count - 1; r++)
            for (int s = 0; s < sides; s++)
            {
                int a = first + r * width + s, b = a + width;
                Quad(a, b, b + 1, a + 1);
            }

            if (capBottom) Cap(rings[0], sides, up: false);
            if (capTop)    Cap(rings[rings.Count - 1], sides, up: true);
            return first;
        }

        public static Vector3 Around(Ring ring, float turn)
        {
            float angle = turn * 2f * Mathf.PI;
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            // From a circle towards the square that encloses it.
            float reach = 1f / Mathf.Max(Mathf.Abs(c), Mathf.Abs(s));
            float scale = Mathf.Lerp(1f, reach, ring.Square);
            return ring.Centre + ring.Right * (c * scale) + ring.Forward * (s * scale);
        }

        private void Cap(Ring ring, int sides, bool up)
        {
            int centre = Vertex(ring.Centre, Vector2.zero, ring.Colour);
            int rim = Count;
            for (int s = 0; s <= sides; s++)
            {
                Vector3 p = Around(ring, s / (float)sides);
                Vertex(p, new Vector2(p.x, p.z), ring.Colour);
            }
            for (int s = 0; s < sides; s++)
            {
                if (up) Triangle(centre, rim + s + 1, rim + s);
                else    Triangle(centre, rim + s, rim + s + 1);
            }
        }

        // ── Finishing ─────────────────────────────────────────────────────────

        /// <summary>
        /// Splits every triangle from <paramref name="firstTriangle"/> on so it can have its own light,
        /// then leans each corner's normal towards the face: 0 is smooth, 1 is cut stone.
        /// </summary>
        public void Facet(int firstTriangle, float amount)
        {
            SmoothNormals(firstTriangle);
            int end = _triangles.Count;
            for (int i = firstTriangle * 3; i < end; i += 3)
            {
                int a = _triangles[i], b = _triangles[i + 1], c = _triangles[i + 2];
                Vector3 face = Vector3.Cross(_positions[b] - _positions[a], _positions[c] - _positions[a]).normalized;
                for (int k = 0; k < 3; k++)
                {
                    int from = _triangles[i + k];
                    int copy = Vertex(_positions[from], _uvs[from], _colours[from]);
                    _normals[copy] = Vector3.Slerp(_normals[from], face, amount).normalized;
                    _triangles[i + k] = copy;
                }
            }
            DropUnused();
        }

        /// <summary>Averages the faces round each vertex, joining vertices that lie on the same spot.</summary>
        public void SmoothNormals(int firstTriangle = 0)
        {
            var sums = new Dictionary<Vector3Int, Vector3>();
            for (int i = firstTriangle * 3; i < _triangles.Count; i += 3)
            {
                Vector3 a = _positions[_triangles[i]], b = _positions[_triangles[i + 1]], c = _positions[_triangles[i + 2]];
                Vector3 face = Vector3.Cross(b - a, c - a);
                for (int k = 0; k < 3; k++)
                {
                    Vector3Int key = Key(_positions[_triangles[i + k]]);
                    sums.TryGetValue(key, out Vector3 sum);
                    sums[key] = sum + face;
                }
            }
            for (int i = firstTriangle * 3; i < _triangles.Count; i++)
                _normals[_triangles[i]] = sums[Key(_positions[_triangles[i]])].normalized;
        }

        private static Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * WeldsPerMetre);

        private void DropUnused()
        {
            var moved = new int[Count];
            Array.Fill(moved, -1);
            int kept = 0;
            foreach (int index in _triangles) moved[index] = 0;
            for (int i = 0; i < moved.Length; i++)
            {
                if (moved[i] < 0) continue;
                moved[i] = kept;
                _positions[kept] = _positions[i];
                _normals[kept]   = _normals[i];
                _uvs[kept]       = _uvs[i];
                _colours[kept]   = _colours[i];
                kept++;
            }
            int gone = _positions.Count - kept;
            _positions.RemoveRange(kept, gone);
            _normals.RemoveRange(kept, gone);
            _uvs.RemoveRange(kept, gone);
            _colours.RemoveRange(kept, gone);
            for (int i = 0; i < _triangles.Count; i++) _triangles[i] = moved[_triangles[i]];
        }

        /// <summary>
        /// Gives every vertex a colour worked out from its place, its normal and the colour it had. Runs on
        /// every core, so the function may only read.
        /// </summary>
        public void Paint(Func<Vector3, Vector3, Color, Color> colour)
        {
            var painted = new Color[Count];
            Parallel.For(0, painted.Length, i => painted[i] = colour(_positions[i], _normals[i], _colours[i]));
            _colours.Clear();
            _colours.AddRange(painted);
        }

        /// <summary>As <see cref="Paint"/>, for the vertices used by triangles from <paramref name="firstTriangle"/> on.</summary>
        public void PaintFrom(int firstTriangle, Func<Vector3, Vector3, Color, Color> colour)
        {
            var done = new HashSet<int>();
            for (int i = firstTriangle * 3; i < _triangles.Count; i++)
            {
                int v = _triangles[i];
                if (done.Add(v)) _colours[v] = colour(_positions[v], _normals[v], _colours[v]);
            }
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh
            {
                name = name,
                indexFormat = Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16,
            };
            mesh.SetVertices(_positions);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            var colours = new Color32[_colours.Count];
            for (int i = 0; i < colours.Length; i++) colours[i] = _colours[i];
            mesh.SetColors(colours);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
