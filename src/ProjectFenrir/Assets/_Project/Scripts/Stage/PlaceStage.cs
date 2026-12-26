using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fenrir.Stage
{
    /// <summary>
    /// A place standing in the scene: its ground, rock and trees, its sky, fog, fires and embers, and
    /// the light they share. Built from a <see cref="PlaceDefinition"/>, and gone when destroyed.
    /// </summary>
    public sealed class PlaceStage : MonoBehaviour
    {
        private const string ConfigFolder = "Config/Places";

        // ── Palette ───────────────────────────────────────────────────────────
        private static readonly Color RockColour = new Color(0.215f, 0.205f, 0.200f);
        private static readonly Color AshColour  = new Color(0.250f, 0.250f, 0.265f);
        private static readonly Color BarkColour = new Color(0.125f, 0.108f, 0.100f);
        private static readonly Color DirtColour = new Color(0.170f, 0.152f, 0.142f);
        private static readonly Color GroundAshColour = new Color(0.320f, 0.296f, 0.280f);

        private static readonly Color SunColour   = new Color(0.66f, 0.78f, 1.00f) * 0.95f;
        private static readonly Color SkyColour   = new Color(0.26f, 0.32f, 0.43f) * 1.10f;
        private static readonly Color KeyColour   = new Color(0.50f, 0.57f, 0.72f) * 0.80f;
        private static readonly Color FireColour  = new Color(1.00f, 0.40f, 0.12f) * 2.2f;
        private static readonly Color EmberColour = new Color(1.00f, 0.30f, 0.05f) * 3.2f;
        private static readonly Color FogColdColour = new Color(0.052f, 0.078f, 0.122f);
        private static readonly Color FogHotColour  = new Color(0.112f, 0.164f, 0.250f);
        private static readonly Color FlameColour   = new Color(1.00f, 0.42f, 0.10f);

        // ── Air ───────────────────────────────────────────────────────────────
        private const float FogDensity   = 0.027f;
        private const float FogFalloff   = 0.17f;
        private const float FogMost      = 0.965f;
        private const float SheetSpread  = 1.6f;      // metres between the sheets of one layer
        private static readonly Vector3 EmberBox = new Vector3(15f, 7f, 15f);
        private const float EmberSize    = 0.016f;
        private const float EmberBounds  = 200f;

        // ── Fire ──────────────────────────────────────────────────────────────
        private const float FlickerDepth = 0.24f;
        private const float FlickerRate  = 5.5f;
        private const int   FlickerParts = 4;
        private const float FlameStrength = 1.7f;
        private const float LightsWithin  = 12f;      // metres from the enemy: further off, a fire does not light it

        private const float Fill         = 1.9f;      // how much more of the sky's light reaches the place than the fighters
        private const float GroundScale  = 0.13f, GroundBump = 0.75f, GroundRim = 0.35f, GroundAsh = 0.8f;
        private const float BarkBump     = 1.7f, BarkRim = 1.3f, BarkAsh = 0.2f;
        private const float RockScale    = 0.21f, RockStretch = 1.0f, RockBump = 1.35f, RockRim = 1.0f, RockAsh = 0.55f;
        private const int   GroundQueue  = 1990;      // before anything whose shadow lies on it
        private const int   DomeDetail   = 24;

        private StageMaterials _materials;
        private PlaceRidges _ridges;
        private float _clock;

        public PlaceDefinition Place { get; private set; }
        public PlaceTerrain Terrain { get; private set; }
        public StageMaterials Materials => _materials;
        public StageQuality Quality { get; private set; }
        public int Triangles { get; private set; }

        public static PlaceDefinition Load(string id)
            => PlaceReader.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, ConfigFolder, id + ".json")));

        public static PlaceStage Create(Transform host, PlaceDefinition place, StageQuality quality)
        {
            var root = new GameObject(place.Id);
            root.transform.SetParent(host, false);
            var stage = root.AddComponent<PlaceStage>();
            stage.Place     = place;
            stage.Quality   = quality;
            stage.Terrain   = new PlaceTerrain(place);
            stage._ridges   = new PlaceRidges(place);
            stage._materials = new StageMaterials(quality);
            stage.SetLight();
            stage.BuildLand();
            stage.BuildSky();
            stage.BuildFog();
            stage.BuildFires();
            stage.BuildEmbers();
            stage.Tick(0f);
            return stage;
        }

        private void SetLight()
        {
            Shader.SetGlobalVector(StageMaterials.Id.SunDir, PlaceTerrain.SunDirection);
            Shader.SetGlobalColor(StageMaterials.Id.SunColor, SunColour);
            Shader.SetGlobalColor(StageMaterials.Id.SkyColor, SkyColour);
            Shader.SetGlobalColor(StageMaterials.Id.KeyColor, KeyColour);
            Shader.SetGlobalColor(StageMaterials.Id.FireColor, FireColour);
            Shader.SetGlobalColor(StageMaterials.Id.EmberColor, EmberColour);
            Shader.SetGlobalColor(StageMaterials.Id.FogCold, FogColdColour);
            Shader.SetGlobalColor(StageMaterials.Id.FogHot, FogHotColour);
            Shader.SetGlobalVector(StageMaterials.Id.Fog, new Vector4(FogDensity * Quality.FogDensity, FogFalloff, 0f, FogMost));
        }

        private void BuildLand()
        {
            var scenery = new PlaceScenery(Place, Terrain, Quality);

            Material ground = _materials.Solid(DirtColour, GroundAshColour, GroundAsh, GroundScale, 1f, GroundBump, GroundRim);
            ground.renderQueue = GroundQueue;
            ground.SetFloat(StageMaterials.Id.Trodden, 1f);
            Material rock = _materials.Solid(RockColour, AshColour, RockAsh, RockScale, RockStretch, RockBump, RockRim);

            Material bark = _materials.Solid(BarkColour, AshColour, BarkAsh, 1f, 1f, BarkBump, BarkRim);
            bark.SetFloat(StageMaterials.Id.OwnUv, 1f);

            foreach (Material each in new[] { ground, rock, bark }) each.SetFloat(StageMaterials.Id.Fill, Fill);
            Add("Ground", scenery.Ground(), ground);
            Add("Rock", scenery.Rock(), rock);
            Add("Trees", scenery.Trees(), bark);
            Add("Ridges", _ridges.Build(), rock);
        }

        private void BuildSky()
        {
            var maker = new MeshMaker();
            maker.Grid(DomeDetail + 1, DomeDetail / 2 + 1, (c, r) =>
            {
                float turn = c / (float)DomeDetail * 2f * Mathf.PI;
                float rise = Mathf.Lerp(-0.35f, 0.5f, r / (DomeDetail / 2f)) * Mathf.PI;
                return new Vector3(Mathf.Cos(turn) * Mathf.Cos(rise), Mathf.Sin(rise), Mathf.Sin(turn) * Mathf.Cos(rise));
            }, (c, r) => Vector2.zero);
            Mesh dome = maker.Build("Sky");
            Unculled(Add("Sky", dome, _materials.Make("StageSky")));
        }

        private void BuildFog()
        {
            foreach (PlaceFog fog in Place.Fog)
            {
                int sheets = Quality.FogSheetsPerLayer;
                for (int i = 0; i < sheets; i++)
                {
                    Material m = _materials.Make("StageFogSheet");
                    m.SetVector(StageMaterials.Id.Size, new Vector4(fog.Width, fog.Height, 0f, 0f));
                    m.SetFloat(StageMaterials.Id.Density, fog.Density / Mathf.Sqrt(sheets));
                    m.SetFloat(StageMaterials.Id.Drift, fog.Drift * (1f + i * 0.6f));
                    m.SetFloat(StageMaterials.Id.Warmth, fog.Warmth);

                    var maker = new MeshMaker();
                    float z = fog.At.Z + i * SheetSpread, half = fog.Width * 0.5f;
                    maker.Grid(2, 2, (c, r) => new Vector3(fog.At.X + (c == 0 ? -half : half), fog.Bottom + r * fog.Height, z),
                               (c, r) => new Vector2(c, r));
                    Add("Fog", maker.Build("Fog"), m);
                }
            }
        }

        private void BuildFires()
        {
            var flames = new PlaceFlames(Place.Seed);
            foreach (PlaceFire fire in Place.Fires)
                flames.Pocket(x => Terrain.OnGround(new Spot(fire.At.X + x, fire.At.Z)), fire.Width, fire.Size, fire.Power);
            _ridges.AddFires(flames);
            LightTheEnemy();
            if (flames.Any) Unculled(Add("Fires", flames.Build(), _materials.Glow(StageMaterials.GlowShape.Fires, FlameColour, FlameStrength)));
        }

        // The strongest fire to each side of where the enemy stands. Without one that side stays cold.
        private void LightTheEnemy()
        {
            var pockets = new Vector4[2];
            foreach (PlacePoint point in Place.Points)
            {
                if (!point.HasEnemy) continue;
                foreach (PlaceFire fire in Place.Fires)
                {
                    float share = fire.Power * (1f - fire.At.DistanceTo(point.EnemyAt) / LightsWithin);
                    int   side  = fire.At.X < point.EnemyAt.X ? 0 : 1;
                    if (share <= pockets[side].w) continue;
                    Vector3 at = Terrain.OnGround(fire.At) + Vector3.up * fire.Size;
                    pockets[side] = new Vector4(at.x, at.y, at.z, share);
                }
            }
            Shader.SetGlobalVectorArray(StageMaterials.Id.Pockets, pockets);
        }

        private void BuildEmbers()
        {
            Material m = _materials.Make("StageEmber");
            m.SetVector(StageMaterials.Id.Box, EmberBox);
            m.SetFloat(StageMaterials.Id.Size, EmberSize);
            Unculled(Add("Embers", SpeckMesh.Build(Quality.Embers, Place.Seed), m));
        }

        private MeshRenderer Add(string label, Mesh mesh, Material material)
        {
            Triangles += (int)(mesh.GetIndexCount(0) / 3);
            _materials.Own(mesh);
            return StageParts.Renderer(transform, label, mesh, material);
        }

        // Drawn where the shader puts it, not where the mesh lies.
        private static void Unculled(MeshRenderer renderer)
            => renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * EmberBounds);

        private void Update() => Tick(Time.unscaledDeltaTime);

        private void Tick(float seconds)
        {
            _clock += seconds;
            Shader.SetGlobalFloat(StageMaterials.Id.Time, _clock);
            Vector4 flicker = Vector4.one;
            for (int i = 0; i < FlickerParts; i++)
                flicker[i] = 1f + (StageNoise.Value(_clock * FlickerRate, i * 9.7f, 0f) - 0.5f) * 2f * FlickerDepth
                                + (StageNoise.Value(_clock * FlickerRate * 0.23f, i * 5.1f, 3f) - 0.5f) * FlickerDepth;
            Shader.SetGlobalVector(StageMaterials.Id.Flicker, flicker);
        }

        private void OnDestroy() => _materials?.Dispose();
    }

    /// <summary>Quads that carry only random numbers, for the shaders that fly their own sparks.</summary>
    public static class SpeckMesh
    {
        public static Mesh Build(int count, int seed)
        {
            var random   = new System.Random(seed);
            var points   = new Vector3[count * 4];
            var seeds    = new Vector4[count * 4];
            var corners  = new Vector2[count * 4];
            var indices  = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                var s = new Vector4((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
                for (int k = 0; k < 4; k++)
                {
                    seeds[i * 4 + k]   = s;
                    corners[i * 4 + k] = new Vector2(k == 0 || k == 1 ? -1f : 1f, k == 0 || k == 3 ? -1f : 1f);
                }
                int v = i * 4, t = i * 6;
                indices[t] = v; indices[t + 1] = v + 1; indices[t + 2] = v + 2;
                indices[t + 3] = v; indices[t + 4] = v + 2; indices[t + 5] = v + 3;
            }
            var mesh = new Mesh { name = "Specks", vertices = points, tangents = seeds, uv = corners };
            mesh.SetIndices(indices, MeshTopology.Triangles, 0);
            return mesh;
        }
    }

    public static class StageParts
    {
        /// <summary>A mesh in the scene that takes no light, casts no shadow and asks for no probes.</summary>
        public static MeshRenderer Renderer(Transform parent, string label, Mesh mesh, Material material)
        {
            var part = new GameObject(label);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            Quiet(renderer);
            return renderer;
        }

        public static void Quiet(Renderer renderer)
        {
            renderer.shadowCastingMode    = ShadowCastingMode.Off;
            renderer.receiveShadows       = false;
            renderer.lightProbeUsage      = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
    }
}
