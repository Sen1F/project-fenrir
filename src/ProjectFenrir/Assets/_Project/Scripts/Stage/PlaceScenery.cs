using System.Collections.Generic;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// Turns a place's rock, ash and burnt wood into meshes, with the light baked into the vertex
    /// colours. Red: open to the sky. Green: firelight. Blue: how much of it still glows.
    /// Alpha: how much of the low sun reaches it.
    /// </summary>
    public sealed class PlaceScenery
    {
        // ── Walls ─────────────────────────────────────────────────────────────
        private const int   WallRows        = 16;
        private const float WallFootDepth   = 1.2f;     // how far below the ground a wall starts
        private const float WallTopDepth    = 7f;       // the shoulder that runs back from the edge
        private const float WallBulge       = 1.7f;
        private const float WallBulgeScale  = 0.20f;
        private const float WallStrata      = 0.55f;
        private const float WallStrataScale = 0.85f;
        private const float WallEdgeRise    = 3.4f;
        private const float WallEdgeScale   = 0.14f;
        private const float WallFacet       = 0.65f;
        private const float WallEmber       = 0.35f;

        // ── Rocks ─────────────────────────────────────────────────────────────
        private const int   RockCuts        = 11;
        private const float RockRough       = 0.13f;
        private const float RockRoughScale  = 1.3f;
        private const float RockFacet       = 0.55f;
        private const int   RockSides       = 9;     // times the detail level
        private const int   RockRings       = 5;

        // ── Trunks ────────────────────────────────────────────────────────────
        private const int   TrunkRings      = 12;
        private const float TrunkSink       = 0.4f;
        private const float RootFlare       = 1.5f;
        private const float RootReach       = 0.16f;    // share of the height
        private const float TrunkTaper      = 0.36f;
        private const float TrunkWander     = 0.85f;
        private const float BarkDepth       = 0.26f;
        private const float BarkScale       = 3.2f;
        private const float BarkRepeat      = 0.55f;    // texture repeats per metre round the trunk
        private const float BarkStretch     = 0.16f;    // and along it: long fissures
        private const float SplinterHeight  = 1.5f;
        private const float TrunkFacet      = 0.35f;
        private const int   MinBranches     = 4, MaxBranches = 9;
        private const float BranchFrom      = 0.30f;    // share of the height the lowest branch starts at
        private const float BranchLength    = 0.34f;    // share of the trunk's height
        private const float BranchGirth     = 0.30f;    // share of the trunk's girth
        private const int   BranchRings     = 6;

        // ── Ground ────────────────────────────────────────────────────────────
        private const float VeinScale       = 0.22f;
        private const float VeinThreshold   = 0.22f;
        private const float VeinStrength    = 1.7f;
        private const float VeinNearFire    = 0.9f;
        private const float VeinReach       = 0.45f;    // share of a fire's reach

        private readonly PlaceDefinition _place;
        private readonly PlaceTerrain _terrain;
        private readonly StageQuality _quality;
        private readonly System.Random _random;

        public PlaceScenery(PlaceDefinition place, PlaceTerrain terrain, StageQuality quality)
        {
            _place   = place;
            _terrain = terrain;
            _quality = quality;
            _random  = new System.Random(place.Seed);
        }

        // ── Ground ────────────────────────────────────────────────────────────

        public Mesh Ground()
        {
            var maker = new MeshMaker();
            int columns = Mathf.CeilToInt((_place.East - _place.West) / _quality.GroundStep) + 1;
            int rows    = Mathf.CeilToInt((_place.North - _place.South) / _quality.GroundStep) + 1;

            Vector3 At(int c, int r)
            {
                float x = Mathf.Lerp(_place.West, _place.East, c / (columns - 1f));
                float z = Mathf.Lerp(_place.South, _place.North, r / (rows - 1f));
                return new Vector3(x, _terrain.Height(x, z), z);
            }

            maker.Grid(columns, rows, At, (c, r) => Vector2.zero);
            maker.SmoothNormals();
            maker.Paint((p, n, _) => new Color(_terrain.Openness(p), _terrain.Fire(p, n), Veins(p), _terrain.Sun(p)));
            return maker.Build("Ground");
        }

        // Embers still alive under the ash: in drifts of their own, and thick round every fire.
        private float Veins(Vector3 p)
        {
            float wild = StageNoise.Layered(new Vector3(p.x * VeinScale, 0f, p.z * VeinScale) + _terrain.Shift, 3);
            float glow = Mathf.Max(0f, wild - VeinThreshold) * VeinStrength;
            foreach (PlaceFire fire in _place.Fires)
            {
                float d = new Vector2(p.x - fire.At.X, p.z - fire.At.Z).magnitude / (fire.Reach * VeinReach);
                glow += VeinNearFire * Mathf.Clamp01(1f - d);
            }
            // Where the player fights, the ground must not compete with the enemy.
            foreach (PlaceFlat flat in _place.Flats)
                glow *= Mathf.Clamp01((new Vector2(p.x - flat.At.X, p.z - flat.At.Z).magnitude - flat.Radius * 0.5f) / flat.Fade);
            return Mathf.Clamp01(glow);
        }

        // ── Everything that stands ────────────────────────────────────────────

        public Mesh Rock()
        {
            var maker = new MeshMaker();
            foreach (PlaceWall wall in _place.Walls) AddWall(maker, wall);
            foreach (PlaceRock rock in _place.Rocks) AddRock(maker, rock);
            return Lit(maker, "Rock");
        }

        public Mesh Trees()
        {
            var maker = new MeshMaker();
            foreach (PlaceTrunk trunk in _place.Trunks) AddTrunk(maker, trunk);
            return Lit(maker, "Trees");
        }

        private Mesh Lit(MeshMaker maker, string name)
        {
            maker.Paint((p, n, was) => new Color(_terrain.Openness(p), _terrain.Fire(p, n), was.b, _terrain.Sun(p + n * 0.1f)));
            return maker.Build(name);
        }

        private void AddWall(MeshMaker maker, PlaceWall wall)
        {
            int start = maker.TriangleCount;
            float from = wall.Foot[0].Z, to = wall.Foot[wall.Foot.Length - 1].Z;
            float side = Mathf.Sign(wall.Foot[0].X + wall.Foot[wall.Foot.Length - 1].X);
            int columns = Mathf.CeilToInt((to - from) / _quality.WallStep) + 1;

            Vector3 At(int c, int r)
            {
                float z    = Mathf.Lerp(from, to, c / (columns - 1f));
                float foot = PlaceTerrain.FootAt(wall, z);
                var   seat = new Vector3(foot, 0f, z) + _terrain.Shift;
                float edge = wall.Height + StageNoise.Layered(seat * WallEdgeScale, 3) * WallEdgeRise;
                bool  shoulder = r == WallRows - 1;
                float up   = Mathf.Min(1f, r / (WallRows - 2f));
                float y    = Mathf.Lerp(-WallFootDepth, edge, up) + (z > _place.DropZ ? _terrain.Height(foot, z) * (1f - up) : 0f);

                var at = new Vector3(foot, y, z) + _terrain.Shift;
                float bulge  = StageNoise.Layered(at * WallBulgeScale, 4) * WallBulge;
                // Ledges: the rock steps in and out by layer, a little askew.
                float layer  = StageNoise.Value(0f, (at.y + at.z * 0.12f) * WallStrataScale, _terrain.Shift.x);
                float strata = (layer - 0.5f) * 2f * WallStrata;
                float inward = bulge + strata - wall.Lean * up * up;
                return new Vector3(foot - side * inward + (shoulder ? side * WallTopDepth : 0f), y, z);
            }

            maker.Grid(columns, WallRows, At, (c, r) => Vector2.zero, flip: side < 0f ? false : true);
            maker.Facet(start, WallFacet);
            PaintEmbers(maker, start, p => WallEmber * Mathf.Clamp01(1f - p.y / 3f)
                                           * Mathf.Clamp01(StageNoise.Layered((p + _terrain.Shift) * WallBulgeScale, 2) * 3f));
        }

        // A boulder is what is left of a ball after a number of flat cuts, which gives it real faces.
        private void AddRock(MeshMaker maker, PlaceRock rock)
        {
            int start = maker.TriangleCount;
            Vector3 seat = _terrain.OnGround(rock.At);
            var cuts = new Vector4[RockCuts];
            for (int i = 0; i < cuts.Length; i++)
            {
                float y = Next(-0.25f, 1f), angle = (i + Next(0f, 0.8f)) / cuts.Length * 4f * Mathf.PI, flat = Mathf.Sqrt(1f - y * y);
                cuts[i] = new Vector4(Mathf.Cos(angle) * flat, y, Mathf.Sin(angle) * flat, Next(0.62f, 0.95f));
            }
            int sides = RockSides * _quality.RockDetail, count = RockRings * _quality.RockDetail;
            Quaternion turn = Quaternion.Euler(Next(-9f, 9f), rock.Turn, Next(-9f, 9f));

            maker.Grid(sides + 1, count + 1, (c, r) =>
            {
                float angle = c % sides / (float)sides * 2f * Mathf.PI;
                float rise  = Mathf.Lerp(-0.42f, 0.5f, r / (float)count) * Mathf.PI;
                var   way   = new Vector3(Mathf.Cos(angle) * Mathf.Cos(rise), Mathf.Sin(rise), Mathf.Sin(angle) * Mathf.Cos(rise));
                float reach = 1f;
                foreach (Vector4 cut in cuts)
                {
                    float towards = way.x * cut.x + way.y * cut.y + way.z * cut.z;
                    if (towards > 0.05f) reach = Mathf.Min(reach, cut.w / towards);
                }
                reach *= 1f + StageNoise.Layered((way * RockRoughScale + seat) * 1.7f, 3) * RockRough;
                return seat + turn * new Vector3(way.x * rock.Radius * reach, way.y * rock.Height * reach, way.z * rock.Radius * reach);
            }, (c, r) => Vector2.zero);
            maker.Facet(start, RockFacet);
            PaintEmbers(maker, start, _ => 0f);
        }

        private void AddTrunk(MeshMaker maker, PlaceTrunk trunk)
        {
            int start = maker.TriangleCount;
            Vector3 foot = _terrain.OnGround(trunk.At);
            Quaternion lay = trunk.Fallen
                ? Quaternion.Euler(0f, trunk.Turn, 0f) * Quaternion.Euler(88f, 0f, 0f)
                : Quaternion.Euler(0f, trunk.Turn, 0f) * Quaternion.Euler(trunk.Lean, 0f, 0f);
            if (trunk.Fallen) foot += Vector3.up * trunk.Girth * 0.7f;
            else              foot += Vector3.down * TrunkSink;

            Vector3 Spine(float up)
            {
                Vector3 bend = new Vector3(StageNoise.Value(up * 3.1f, foot.x, 1f) - 0.5f, 0f, StageNoise.Value(up * 3.1f, foot.z, 7f) - 0.5f);
                return foot + lay * (new Vector3(0f, up * trunk.Height, 0f) + bend * (up * TrunkWander * 2f));
            }

            Bark(maker, trunk.Girth, trunk.Height, TrunkRings, Spine, lay, flare: true, top: SplinterHeight);

            int branches = trunk.Fallen ? MinBranches : _random.Next(MinBranches, MaxBranches + 1);
            for (int i = 0; i < branches; i++)
            {
                float up     = Mathf.Lerp(BranchFrom, 0.92f, (i + Next(0f, 0.7f)) / branches);
                float length = trunk.Height * BranchLength * Next(0.25f, 1f) * (1.3f - up);
                Quaternion aim = lay * Quaternion.Euler(0f, Next(0f, 360f), 0f) * Quaternion.Euler(Next(38f, 74f), 0f, 0f);
                Vector3 root = Spine(up);
                float bend = Next(0.2f, 0.6f);
                Bark(maker, trunk.Girth * BranchGirth * Next(0.6f, 1.1f), length, BranchRings,
                     t => root + aim * new Vector3(Mathf.Sin(t * 7f + bend * 20f) * 0.05f * length, t * length, 0f)
                              + Vector3.up * (t * t * bend * length * 0.5f),
                     aim, flare: false, top: 0.1f);
            }

            maker.Facet(start, TrunkFacet);
            PaintEmbers(maker, start, p =>
            {
                float up = trunk.Fallen ? 0.4f : Mathf.Clamp01((p.y - foot.y) / trunk.Height);
                float patch = StageNoise.Value(p.x * 0.9f + 11f, p.y * 0.45f, p.z * 0.9f);
                return trunk.Glow * Mathf.Clamp01((patch - 0.42f) * 3.4f) * Mathf.Clamp01(1.25f - up * 1.3f);
            });
        }

        private void Bark(MeshMaker maker, float girth, float height, int rings, System.Func<float, Vector3> spine,
                          Quaternion lay, bool flare, float top)
        {
            int sides = flare ? _quality.TrunkSides : Mathf.Max(4, _quality.TrunkSides / 2);
            float round1 = Mathf.Max(1f, Mathf.Round(girth * 2f * Mathf.PI * BarkRepeat)), offset = Next(0f, 1f);
            maker.Grid(sides + 1, rings, (c, r) =>
            {
                float up    = r / (rings - 1f);
                float angle = c % sides / (float)sides * 2f * Mathf.PI;
                var   round = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 centre = spine(up);

                float ridge  = StageNoise.Value(round.x * BarkScale + centre.x, up * height * 0.35f, round.z * BarkScale + centre.z) - 0.5f;
                float radius = girth * Mathf.Lerp(1f, flare ? TrunkTaper : 0.15f, up) * (1f + ridge * 2f * BarkDepth);
                if (flare)
                {
                    float root = Mathf.Clamp01(1f - up / RootReach);
                    radius *= 1f + root * root * RootFlare * (0.6f + 0.8f * StageNoise.Value(round.x * 2f + centre.z, 0f, round.z * 2f));
                }
                Vector3 p = centre + lay * (round * radius);
                // The last ring ends in splinters rather than a flat cut.
                if (r == rings - 1)
                    p += lay * Vector3.up * (top * StageNoise.Value(c % sides * 3.7f, centre.x, centre.z)) - lay * (round * (radius * 0.5f));
                return p;
            }, (c, r) => new Vector2(c / (float)sides * round1 + offset, r / (rings - 1f) * height * BarkStretch + offset));
        }

        private static void PaintEmbers(MeshMaker maker, int firstTriangle, System.Func<Vector3, float> glow)
            => maker.PaintFrom(firstTriangle, (p, n, was) => new Color(0f, 0f, glow(p), 0f));

        private float Next(float from, float to) => Mathf.Lerp(from, to, (float)_random.NextDouble());

        // ── Far away ──────────────────────────────────────────────────────────

        private const float FarTrunkWidth  = 0.035f;   // of its height
        private const float FarHillScale   = 0.045f;
        private const float FarHillHeight  = 0.35f;
        private const float FarBranchReach = 0.13f;
        private const int   FarHillSteps   = 48;

        /// <summary>The burnt forest beyond the clearing, as flat shapes that only the fog will colour.</summary>
        public Mesh Treelines()
        {
            var maker = new MeshMaker();
            foreach (PlaceTreeline line in _place.Treelines)
            {
                float Hill(float x) => line.Base + line.Height * FarHillHeight * StageNoise.Value(x * FarHillScale + line.Z, line.Z, 3f);

                maker.Grid(FarHillSteps + 1, 2, (c, r) =>
                {
                    float x = Mathf.Lerp(-line.HalfWidth, line.HalfWidth, c / (float)FarHillSteps);
                    return new Vector3(x, r == 0 ? line.Base - line.Height : Hill(x), line.Z);
                }, (c, r) => Vector2.zero);

                for (int i = 0; i < line.Trees; i++)
                {
                    float x = Mathf.Lerp(-line.HalfWidth, line.HalfWidth, (i + Next(0.1f, 0.9f)) / line.Trees);
                    float height = line.Height * Next(0.45f, 1f);
                    float half   = height * FarTrunkWidth * Next(0.5f, 1f);
                    float lean   = Next(-0.07f, 0.07f) * height;
                    float foot   = Hill(x) - 1f;
                    Blade(maker, new Vector3(x, foot, line.Z), new Vector3(x + lean, foot + height, line.Z), half);

                    int branches = _random.Next(2, 6);
                    for (int b = 0; b < branches; b++)
                    {
                        float up   = Next(0.4f, 0.92f);
                        float side = _random.Next(2) == 0 ? -1f : 1f;
                        var   root = new Vector3(x + lean * up, foot + height * up, line.Z);
                        float reach = height * FarBranchReach * Next(0.4f, 1f) * (1.3f - up);
                        Blade(maker, root, root + new Vector3(side * reach, reach * Next(0.3f, 1.1f), 0f), half * 0.35f);
                    }
                }
            }
            maker.SmoothNormals();
            maker.Paint((p, n, was) => new Color(0.4f, 0f, 0f, 0f));
            return maker.Build("Treelines");
        }

        private static void Blade(MeshMaker maker, Vector3 from, Vector3 to, float half)
        {
            Vector3 across = Vector3.Cross(Vector3.forward, (to - from).normalized) * -half;
            int a = maker.Vertex(from - across, Vector2.zero, Color.white);
            int b = maker.Vertex(to, Vector2.zero, Color.white);
            int c = maker.Vertex(from + across, Vector2.zero, Color.white);
            maker.Triangle(a, b, c);
        }
    }
}
