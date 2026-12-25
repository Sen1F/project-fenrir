using System.Threading.Tasks;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>What every cast is made with: pieces in the air, large shapes, light and sparks.</summary>
    internal sealed class SpellFxKit
    {
        private const int   NoiseSize = 128, NoiseCells = 5, NoiseOctaves = 4;
        private const float NoiseContrast = 1.75f;
        private static readonly int NoiseId = Shader.PropertyToID("_SpellNoise"),
            Edge = Shader.PropertyToID("_EdgeColour"), Body = Shader.PropertyToID("_BodyColour"), Core = Shader.PropertyToID("_CoreColour"), Smoke = Shader.PropertyToID("_SmokeColour");

        public readonly SpellFxSwarm  Swarm;
        public readonly SpellFxBodies Bodies;
        public readonly SpellFxShield Shield;
        public readonly SpellFxJaws   Jaws;
        public readonly SpellFxLight  Light = new();
        public readonly SpellFxScorch Scorch = new();
        public readonly ContactSparks Sparks;
        public readonly SpellColours  Colours;
        public readonly Transform     Eye;
        public readonly float         Ground;

        public float Clock { get; private set; }
        /// <summary>0 embers, 1 the element as it is, 2 white; eased, so nothing jumps.</summary>
        public float Hot = 1f;
        /// <summary>What burns goes on burning on this: the enemy's chest. Null for nobody.</summary>
        public Transform Victim;

        public SpellFxKit(Transform root, Transform eye, StageMaterials materials, StageQuality quality, float ground, in SpellColours colours)
        {
            Eye     = eye;
            Ground  = ground;
            Colours = colours;
            Shader.SetGlobalTexture(NoiseId, materials.Own(Noise()));
            Material look = materials.Make("SpellSwarm");
            look.SetColor(Edge, colours.Edge);
            look.SetColor(Body, colours.Body);
            look.SetColor(Core, colours.Core);
            look.SetColor(Smoke, colours.Smoke);
            Swarm  = new SpellFxSwarm(root, look, quality);
            Bodies = new SpellFxBodies(root, materials, colours);
            Shield = new SpellFxShield(root, materials, ground, colours);
            Jaws   = new SpellFxJaws(root, materials, colours);
            Sparks = ContactSparks.Create(root, materials, quality, ground);
        }

        public void Advance(float seconds)
        {
            Clock += seconds;
            Bodies.Advance(seconds);
            Shield.Advance(seconds, Hot);
            Jaws.Advance(seconds, Eye);
            Sparks.Advance(seconds, Eye);
            Light.Advance(seconds, Clock);
            Scorch.Advance(seconds, Victim);
            Swarm.Advance(seconds, Clock, Ground, Eye);
        }

        public void Dispose()
        {
            Swarm.Dispose();
            Light.Dark();
            Scorch.Clear();
        }

        // Soft and without cracks, unlike the stage's surface: flames show every hard line in their noise.
        private static Texture2D Noise()
        {
            const int n = NoiseSize;
            var pixels = new Color32[n * n];
            Parallel.For(0, n, y =>
            {
                for (int x = 0; x < n; x++)
                    pixels[y * n + x] = new Color(Layered(x / (float)n, y / (float)n, 0), Layered(x / (float)n, y / (float)n, 50), 0f, 1f);
            });
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "SpellNoise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static float Layered(float u, float v, int layer)
        {
            float sum = 0f, weight = 1f, total = 0f;
            int cells = NoiseCells;
            for (int i = 0; i < NoiseOctaves; i++)
            {
                // Blended with itself one tile over, so the borders meet.
                float x = u * cells, y = v * cells, z = layer + i * 3.7f;
                float a = StageNoise.Value(x, y, z), b = StageNoise.Value(x - cells, y, z), c = StageNoise.Value(x, y - cells, z), d = StageNoise.Value(x - cells, y - cells, z);
                sum   += Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v) * weight;
                total += weight;
                weight *= 0.5f;
                cells  *= 2;
            }
            return Mathf.Clamp01((sum / total - 0.5f) * NoiseContrast + 0.5f);
        }
    }
}
