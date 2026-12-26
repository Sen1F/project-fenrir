using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// Every fire of a place in one mesh, so that they are one draw. A pocket is a low line of fire that follows
    /// the ground, a shorter one in front of it, and the lit smoke above. Each corner stands at the middle of its
    /// pocket and carries in the tangent how far it is to the side, how high above that, where in its flicker
    /// it is and how strong, below 0 for smoke. The shader turns the pocket to the eye.
    /// </summary>
    public sealed class PlaceFlames
    {
        private const float ColumnEvery = 0.9f;      // metres
        private const int   MostColumns = 9;
        private const float FlameTall   = 1.7f;      // of its size: the tallest tongue there can be
        private const float InGround    = 0.10f;
        private const float FrontShare  = 0.55f, FrontTall = 0.62f, FrontNearer = 0.5f;    // the line before it: of its width, of its height, and metres for each metre of size
        private const float SmokeWide   = 1.35f, SmokeBeyond = 2.6f, SmokeTall = 4.6f, SmokeSinks = 0.16f, SmokeStrength = 0.24f;

        private readonly System.Random _random;
        private readonly List<Vector3> _middles = new();
        private readonly List<Vector4> _shapes  = new();
        private readonly List<Vector3> _places  = new();      // 0..1 across and up; sizes across
        private readonly List<int>     _indices = new();

        public PlaceFlames(int seed) => _random = new System.Random(seed);

        public bool Any => _middles.Count > 0;

        /// <param name="ground">The ground, by metres to the side of the middle of the pocket.</param>
        public void Pocket(Func<float, Vector3> ground, float width, float size, float power)
        {
            Vector3 middle = ground(0f);
            float smoke = width * SmokeWide + size * SmokeBeyond, rise = size * SmokeTall;
            Strip(middle, 1, smoke, 0f, _ => middle.y - rise * SmokeSinks, rise, size, -SmokeStrength * power);
            Line(ground, middle, width, 0f, size, size, power);

            float side = Next(-1f, 1f) * (1f - FrontShare) * 0.5f * width;
            Line(ground, middle + Vector3.back * (size * FrontNearer), width * FrontShare, side, size * FrontTall, size, power);
        }

        private void Line(Func<float, Vector3> ground, Vector3 middle, float width, float side, float tall, float size, float power)
            => Strip(middle, Mathf.Clamp(Mathf.CeilToInt(width / ColumnEvery), 1, MostColumns), width, side, x => ground(x).y - InGround * size, tall * FlameTall, tall, power);

        private void Strip(Vector3 middle, int columns, float width, float side, Func<float, float> foot, float tall, float size, float strength)
        {
            int first = _middles.Count;
            float phase = Next(0f, 1f);
            for (int c = 0; c <= columns; c++)
            {
                float across = c / (float)columns, x = side + (across - 0.5f) * width;
                for (int up = 0; up < 2; up++)
                {
                    _middles.Add(middle);
                    _shapes.Add(new Vector4(x, foot(x) - middle.y + up * tall, phase, strength));
                    _places.Add(new Vector3(across, up, width / size));
                }
            }
            for (int c = 0; c < columns; c++)
            {
                int v = first + c * 2;
                _indices.AddRange(new[] { v, v + 1, v + 3, v, v + 3, v + 2 });
            }
        }

        public Mesh Build()
        {
            var mesh = new Mesh { name = "Fires" };
            mesh.SetVertices(_middles);
            mesh.SetTangents(_shapes);
            mesh.SetUVs(0, _places);
            mesh.SetIndices(_indices, MeshTopology.Triangles, 0);
            return mesh;
        }

        private float Next(float from, float to) => Mathf.Lerp(from, to, (float)_random.NextDouble());
    }
}
