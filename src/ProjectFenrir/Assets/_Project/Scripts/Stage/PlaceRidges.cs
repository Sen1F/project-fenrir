using System.Collections.Generic;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The hills beyond a place, one behind another, with what is left of their forest: flat shapes that the
    /// haze sets apart, and the pockets of fire on them.
    /// </summary>
    public sealed class PlaceRidges
    {
        // ── Slopes ────────────────────────────────────────────────────────────
        private const int   Columns       = 64, Rows = 5;
        private const float FootBelow     = 6f;       // metres from the lowest crest down to the foot
        private const float RoughScale    = 1.6f;     // bumps across the spread of a slope
        private const float RoughHeight   = 0.13f;    // of its greatest rise
        private const float SlopeOpen     = 0.55f, SlopeLit = 0.45f, TreeOpen = 0.16f;

        // ── Trees ─────────────────────────────────────────────────────────────
        private const float ShortestTree  = 0.35f;    // of the tallest
        private const float TrunkWidth    = 0.020f;   // half of it, of the height
        private const float LeastWidth    = 0.0007f;  // half of it, for each metre it is away: thinner is not seen
        private const float BrokenShare   = 0.35f, BrokenTop = 0.55f;
        private const float MostLean      = 0.07f;
        private const float BranchReach   = 0.11f, BranchWidth = 0.35f;
        private const int   MostBranches  = 6;
        private const float ClumpScale    = 5f, ClumpLeast = 0.40f;       // stands of them, with bare ground between
        private const float ValleyKeeps   = 0.25f;    // of the trees where the slope is lowest, which is behind the enemy
        private const int   MostTries     = 12;
        private const float RootDepth     = 0.4f;

        // ── Fire ──────────────────────────────────────────────────────────────
        private const float LightPerSize  = 5f;       // metres it lights for each metre of flame
        private const float EmbersLie     = 1.4f;     // coals on the slope, for as much light as falls there
        private const float FlamesBefore  = 0.3f;     // metres in front of the slope

        private readonly PlaceDefinition _place;
        private readonly System.Random _random;

        public PlaceRidges(PlaceDefinition place)
        {
            _place  = place;
            _random = new System.Random(place.Seed + 1);
        }

        private static float Crest(PlaceTreeline line, float x)
        {
            float away  = Mathf.Abs(x - line.Valley) / line.Spread;
            float climb = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(away)) * (x < line.Valley ? line.Left : line.Right);
            float rough = StageNoise.Layered(new Vector3(x / line.Spread * RoughScale + line.Z, line.Z, 3f), 4) * Mathf.Max(line.Left, line.Right) * RoughHeight;
            return line.Base + climb + rough;
        }

        /// <summary>A spot on a slope: 0 down is its crest, 1 its foot.</summary>
        public static Vector3 On(PlaceTreeline line, float x, float down)
            => new Vector3(x, Mathf.Lerp(Crest(line, x), line.Base - FootBelow, Mathf.Pow(down, 1.25f)), line.Z - down * line.Depth);

        public Mesh Build()
        {
            var maker = new MeshMaker();
            foreach (PlaceTreeline line in _place.Treelines)
            {
                maker.Grid(Columns + 1, Rows, (c, r) => On(line, Mathf.Lerp(-line.HalfWidth, line.HalfWidth, c / (float)Columns), 1f - r / (Rows - 1f)), (c, r) => Vector2.zero);
                for (int i = 0; i < line.Trees; i++) AddTree(maker, line);
            }
            maker.SmoothNormals();
            var fires = new List<(Vector3 at, float reach, float power)>();
            foreach (PlaceTreeline line in _place.Treelines)
                foreach (PlaceSlopeFire fire in line.Fires)
                    fires.Add((On(line, fire.X, fire.Down) + new Vector3(0f, fire.Size * 0.5f, -FlamesBefore), fire.Size * LightPerSize + fire.Width * 0.5f, fire.Power));
            maker.Paint((p, n, was) =>
            {
                float lit = 0f;
                foreach ((Vector3 at, float reach, float power) in fires)
                {
                    float fade = Mathf.Clamp01(1f - (p - at).magnitude / reach);
                    lit += fade * fade * power;
                }
                return new Color(was.r > 0f ? SlopeOpen : TreeOpen, lit, was.r * Mathf.Clamp01(lit * EmbersLie), was.r * SlopeLit);
            });
            return maker.Build("Ridges");
        }

        private void AddTree(MeshMaker maker, PlaceTreeline line)
        {
            float x = 0f;
            for (int tries = 0; tries < MostTries; tries++)
            {
                x = Next(-line.HalfWidth, line.HalfWidth);
                float clump = StageNoise.Value(x / line.Spread * ClumpScale + line.Z, 0f, 5f);
                float side  = Mathf.Lerp(ValleyKeeps, 1f, Mathf.Clamp01(Mathf.Abs(x - line.Valley) / line.Spread * 2f));
                if (clump > ClumpLeast && Next(0f, 1f) < side) break;
            }
            float size   = Next(0f, 1f);
            float height = line.Height * Mathf.Lerp(ShortestTree, 1f, size * size);
            bool  broken = Next(0f, 1f) < BrokenShare;
            float half   = Mathf.Max(height * TrunkWidth * Next(0.6f, 1.3f), line.Z * LeastWidth);
            if (broken) height *= Next(0.3f, 0.7f);
            float lean   = Next(-MostLean, MostLean) * height;
            Vector3 foot = On(line, x, Next(0f, 0.6f)) + Vector3.down * RootDepth, top = foot + new Vector3(lean, height, 0f);
            Stake(maker, foot, top, half, broken ? half * BrokenTop : 0f);

            int branches = _random.Next(broken ? 0 : 2, broken ? 3 : MostBranches + 1);
            for (int b = 0; b < branches; b++)
            {
                float up    = Next(0.35f, 0.95f), side = _random.Next(2) == 0 ? -1f : 1f;
                float reach = height * BranchReach * Next(0.4f, 1f) * (1.35f - up);
                Vector3 root = Vector3.Lerp(foot, top, up);
                Stake(maker, root, root + new Vector3(side * reach, reach * Next(-0.2f, 0.9f), 0f), half * BranchWidth, 0f);
            }
        }

        // Flat, facing the player. Black, which says that it is a tree.
        private static void Stake(MeshMaker maker, Vector3 from, Vector3 to, float half, float halfTop)
        {
            Vector3 across = Vector3.Cross(Vector3.forward, (to - from).normalized) * -1f;
            int a = maker.Vertex(from - across * half, Vector2.zero, Color.black);
            int b = maker.Vertex(to - across * halfTop, Vector2.zero, Color.black);
            int d = maker.Vertex(from + across * half, Vector2.zero, Color.black);
            if (halfTop <= 0f) { maker.Triangle(a, b, d); return; }
            maker.Quad(a, b, maker.Vertex(to + across * halfTop, Vector2.zero, Color.black), d);
        }

        public void AddFires(PlaceFlames flames)
        {
            foreach (PlaceTreeline line in _place.Treelines)
                foreach (PlaceSlopeFire fire in line.Fires)
                    flames.Pocket(x => On(line, fire.X + x, fire.Down) + Vector3.back * FlamesBefore, fire.Width, fire.Size, fire.Power);
        }

        private float Next(float from, float to) => Mathf.Lerp(from, to, (float)_random.NextDouble());
    }
}
