using System.Threading.Tasks;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>Repeatable noise for shaping scenery, and the one texture every surface shares.</summary>
    public static class StageNoise
    {
        private const float Lacunarity = 2.03f;   // just off 2, so octaves never line up
        private const float Gain       = 0.5f;

        // ── The shared surface texture ────────────────────────────────────────
        private const int   GrainCells     = 6;     // across the texture, at the coarsest
        private const int   GrainOctaves   = 6;
        private const int   CrackCells     = 7;
        private const int   FineCrackCells = 17;
        private const float FineCrackShare = 0.45f;
        private const float CrackWarp      = 0.35f; // in cells: bends the cracks out of straight lines
        private const float CrackWidth     = 0.55f; // in cells: distance at which the crack value reaches 1
        private const float SlopeStrength  = 0.0055f; // times the texture's side, so a finer texture is no flatter
        private const float HeightFromCracks = 0.55f;
        private const int   Anisotropy     = 4;

        private static float Hash(int x, int y, int z)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)z * 2147483647u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        /// <summary>Smooth noise in 0..1.</summary>
        public static float Value(float x, float y, float z)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y), zi = Mathf.FloorToInt(z);
            float u = Smooth(x - xi), v = Smooth(y - yi), w = Smooth(z - zi);
            float a = Mathf.Lerp(Mathf.Lerp(Hash(xi, yi, zi), Hash(xi + 1, yi, zi), u),
                                 Mathf.Lerp(Hash(xi, yi + 1, zi), Hash(xi + 1, yi + 1, zi), u), v);
            float b = Mathf.Lerp(Mathf.Lerp(Hash(xi, yi, zi + 1), Hash(xi + 1, yi, zi + 1), u),
                                 Mathf.Lerp(Hash(xi, yi + 1, zi + 1), Hash(xi + 1, yi + 1, zi + 1), u), v);
            return Mathf.Lerp(a, b, w);
        }

        /// <summary>Layered noise in about -1..1.</summary>
        public static float Layered(Vector3 p, int octaves)
        {
            float sum = 0f, weight = 1f, total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum   += (Value(p.x, p.y, p.z) * 2f - 1f) * weight;
                total += weight;
                weight *= Gain;
                p *= Lacunarity;
            }
            return sum / total;
        }

        /// <summary>Red: height. Green: distance from the nearest crack, 0 in it. Blue and alpha: slope.</summary>
        public static Texture2D BuildSurface(int size)
        {
            int n = size;
            var height = new float[n * n];
            var cracks = new float[n * n];
            Parallel.For(0, n, y =>
            {
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, v = y / (float)n;
                    float grain = TiledGrain(u, v);
                    float warp  = (grain - 0.5f) * CrackWarp;
                    float wide  = TiledCrack(u, v, CrackCells, warp);
                    float fine  = TiledCrack(u, v, FineCrackCells, warp);
                    float crack = Mathf.Min(wide, Mathf.Lerp(1f, fine, FineCrackShare));
                    cracks[y * n + x] = crack;
                    height[y * n + x] = Mathf.Lerp(grain, grain * crack, HeightFromCracks);
                }
            });

            float slope = SlopeStrength * n;
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = height[y * n + (x + 1) % n] - height[y * n + (x + n - 1) % n];
                float dy = height[(y + 1) % n * n + x] - height[(y + n - 1) % n * n + x];
                pixels[y * n + x] = new Color(height[y * n + x], cracks[y * n + x], 0.5f - dx * slope, 0.5f - dy * slope);
            }

            var texture = new Texture2D(n, n, TextureFormat.RGBA32, true, true)
            {
                name = "StageSurface", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = Anisotropy,
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static float TiledGrain(float u, float v)
        {
            float sum = 0f, weight = 1f, total = 0f;
            int cells = GrainCells;
            for (int i = 0; i < GrainOctaves; i++)
            {
                sum   += TiledValue(u * cells, v * cells, cells, i) * weight;
                total += weight;
                weight *= Gain;
                cells  *= 2;
            }
            return sum / total;
        }

        private static float TiledValue(float x, float y, int cells, int layer)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float u = Smooth(x - xi), v = Smooth(y - yi);
            int x0 = Wrap(xi, cells), x1 = Wrap(xi + 1, cells), y0 = Wrap(yi, cells), y1 = Wrap(yi + 1, cells);
            return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, layer), Hash(x1, y0, layer), u),
                              Mathf.Lerp(Hash(x0, y1, layer), Hash(x1, y1, layer), u), v);
        }

        // The gap between the nearest two of a scatter of points: 0 along the line between them.
        private static float TiledCrack(float u, float v, int cells, float warp)
        {
            float x = u * cells + warp, y = v * cells - warp;
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float nearest = float.MaxValue, second = float.MaxValue;
            for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                int cx = Wrap(xi + i, cells), cy = Wrap(yi + j, cells);
                float px = xi + i + Hash(cx, cy, cells), py = yi + j + Hash(cx, cy, cells + 1);
                float d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                if (d < nearest) { second = nearest; nearest = d; }
                else if (d < second) second = d;
            }
            return Mathf.Clamp01((second - nearest) / CrackWidth);
        }

        private static int Wrap(int i, int cells) => (i % cells + cells) % cells;
    }
}
