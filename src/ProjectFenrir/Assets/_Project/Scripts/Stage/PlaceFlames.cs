using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// Every fire of a place in one mesh, so that they are one draw. Each corner carries the foot of its flame
    /// and, in the tangent, its width, its height, where in its flicker it is, and its strength; a strength
    /// below 0 is the lit smoke round a pocket. The shader turns them to the eye.
    /// </summary>
    public sealed class PlaceFlames
    {
        private const float PerWidth    = 4f;      // flames for each time a flame's size goes into the width
        private const int   Least       = 3, Most = 24;
        private const float FlameWide   = 1.25f, FlameTall = 1.2f, Smallest = 0.30f;
        private const float InGround    = 0.08f;
        private const float SmokeWide   = 1.5f, SmokeBeyond = 3.2f, SmokeTall = 4.2f, SmokeStrength = 0.30f;
        private const float BedWide     = 1.2f, BedTall = 1.1f, BedStrength = 1.1f;     // the coals the flames stand in

        private readonly System.Random _random;
        private readonly List<Vector3> _feet     = new();
        private readonly List<Vector4> _shapes   = new();
        private readonly List<Vector2> _corners  = new();
        private readonly List<int>     _indices  = new();

        public PlaceFlames(int seed) => _random = new System.Random(seed);

        public bool Any => _feet.Count > 0;

        /// <param name="ground">The ground, by metres to the side of the middle of the pocket.</param>
        public void Pocket(Func<float, Vector3> ground, float width, float size, float power)
        {
            Add(ground(0f) + Vector3.up * (size * 0.5f), width * SmokeWide + size * SmokeBeyond, size * SmokeTall, -SmokeStrength * power);
            Add(ground(0f), width * BedWide, size * BedTall, -BedStrength * power);
            int count = Mathf.Clamp(Mathf.RoundToInt(width / size * PerWidth), Least, Most);
            for (int i = 0; i < count; i++)
            {
                // Tallest towards the middle, and none like the next.
                float at   = Next(-0.5f, 0.5f), middle = 1f - Mathf.Abs(at) * 1.3f;
                float tall = size * Mathf.Lerp(Smallest, 1f, middle * Next(0.2f, 1f));
                Add(ground(at * width) + Vector3.down * (InGround * size), tall * FlameWide * Next(0.7f, 1.3f), tall * FlameTall, power);
            }
        }

        private void Add(Vector3 foot, float width, float height, float strength)
        {
            int v = _feet.Count;
            var shape = new Vector4(width, height, Next(0f, 1f), strength);
            for (int k = 0; k < 4; k++)
            {
                _feet.Add(foot);
                _shapes.Add(shape);
                _corners.Add(new Vector2(k == 0 || k == 1 ? 0f : 1f, k == 0 || k == 3 ? 0f : 1f));
            }
            _indices.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
        }

        public Mesh Build()
        {
            var mesh = new Mesh { name = "Fires" };
            mesh.SetVertices(_feet);
            mesh.SetTangents(_shapes);
            mesh.SetUVs(0, _corners);
            mesh.SetIndices(_indices, MeshTopology.Triangles, 0);
            return mesh;
        }

        private float Next(float from, float to) => Mathf.Lerp(from, to, (float)_random.NextDouble());
    }
}
