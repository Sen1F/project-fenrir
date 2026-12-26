using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>Sparks and a small bloom of light where a blow lands. A few bursts are kept and used in turn.</summary>
    public sealed class ContactSparks : MonoBehaviour
    {
        private const int   Bursts       = 6;
        private const float Forever      = 100f;
        private const float FlareSeconds = 0.13f;
        private const float FlareSize    = 0.75f;
        public  const float QuarterView  = 0.37f;     // a quarter of the picture's width, for each metre away
        private const float Bounds       = 100f;
        private const float WarmSeconds  = 0.10f;     // all are drawn once, burnt out, so the first real burst does not wait for the graphics card

        private struct Burst { public MeshRenderer View; public Material Material; public float Age, Life; }

        private readonly Burst[] _bursts = new Burst[Bursts];
        private MeshRenderer _flare;
        private Material _flareMaterial;
        private float _flareAge = Forever, _flareStrength, _flareSize, _flareWidest;
        private int _next;

        public static ContactSparks Create(Transform host, StageMaterials materials, StageQuality quality, float ground)
        {
            var root = new GameObject("Sparks");
            root.transform.SetParent(host, false);
            var sparks = root.AddComponent<ContactSparks>();
            Mesh mesh = materials.Own(SpeckMesh.Build(quality.SparksPerBurst, Bursts));
            for (int i = 0; i < Bursts; i++)
            {
                Material material = materials.Make("StageSpark");
                material.SetFloat(StageMaterials.Id.Ground, ground);
                MeshRenderer view = StageParts.Renderer(root.transform, "Burst", mesh, material);
                view.localBounds = new Bounds(Vector3.zero, Vector3.one * Bounds);
                material.SetFloat(StageMaterials.Id.Age, Forever);
                sparks._bursts[i] = new Burst { View = view, Material = material, Age = Forever, Life = Forever + WarmSeconds };
            }

            var maker = new MeshMaker();
            maker.Grid(2, 2, (c, r) => new Vector3(c - 0.5f, r - 0.5f, 0f), (c, r) => new Vector2(c, r));
            sparks._flareMaterial = materials.Glow(StageMaterials.GlowShape.Disc, Color.white, 0f);
            sparks._flare = StageParts.Renderer(root.transform, "Flare", materials.Own(maker.Build("Flare")), sparks._flareMaterial);
            sparks._flare.enabled = false;
            return sparks;
        }

        /// <param name="aim">The way most of them fly; its length says how tightly.</param>
        /// <param name="power">1 for an ordinary meeting of blades.</param>
        /// <param name="widest">The most its bloom of light covers, for each metre it is away: close to the eyes it would fill the view.</param>
        public void Fly(Vector3 at, Vector3 aim, Color colour, float power, float flare = 1f, float widest = float.MaxValue)
        {
            ref Burst burst = ref _bursts[_next];
            _next = (_next + 1) % Bursts;
            burst.Age  = 0f;
            burst.Life = 0.55f + 0.25f * power;
            burst.View.transform.position = at;
            burst.View.enabled = true;
            burst.Material.SetVector(StageMaterials.Id.Aim, new Vector4(aim.x, aim.y, aim.z, 0.75f));
            burst.Material.SetFloat(StageMaterials.Id.Life, burst.Life);
            burst.Material.SetFloat(StageMaterials.Id.Speed, 4.2f + 3.2f * power);
            burst.Material.SetFloat(StageMaterials.Id.Size, 0.0042f + 0.0022f * power);
            burst.Material.SetColor(StageMaterials.Id.Color, colour * 2.2f);
            burst.Material.SetFloat(StageMaterials.Id.Age, 0f);

            if (flare <= 0f) return;
            _flareAge = 0f;
            _flareStrength = 0.8f * flare;
            _flareSize = FlareSize * (0.6f + 0.4f * power);
            _flareWidest = widest;
            _flareMaterial.SetColor(StageMaterials.Id.Color, colour);
            _flare.transform.position = at;
            _flare.enabled = true;
        }

        public void Advance(float seconds, Transform eye)
        {
            for (int i = 0; i < Bursts; i++)
            {
                ref Burst burst = ref _bursts[i];
                if (!burst.View.enabled) continue;
                burst.Age += seconds;
                burst.Material.SetFloat(StageMaterials.Id.Age, burst.Age);
                burst.View.enabled = burst.Age < burst.Life;
            }
            if (!_flare.enabled) return;
            _flareAge += seconds;
            float left = 1f - _flareAge / FlareSeconds;
            _flare.enabled = left > 0f;
            _flareMaterial.SetFloat(StageMaterials.Id.Strength, _flareStrength * Mathf.Max(0f, left) * left);
            _flare.transform.rotation = eye.rotation;
            _flare.transform.localScale = Vector3.one * Mathf.Min(_flareSize * (1.3f - 0.3f * left), _flareWidest * Vector3.Dot(_flare.transform.position - eye.position, eye.forward));
        }
    }
}
