using System.Threading.Tasks;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The wolf of the shield, its face drawn in a few strokes. It becomes a picture of distances to the
    /// nearest edge, so the shader can make the lines glow and fade. Drawn once, when the hands are made.
    /// </summary>
    internal static class WolfDrawing
    {
        private const int   Size  = 256;
        private const float Reach = 0.25f;           // the distance that makes the whole step from black to white

        // Strokes as x, y and half-width at each point, for its right half.
        private static readonly Vector3[][] Face =
        {
            new[] { S(.13f, .40f, .012f), S(.36f, .80f, .030f), S(.50f, .66f, .034f), S(.55f, .30f, .020f) },         // ear
            new[] { S(.27f, .42f, .006f), S(.38f, .62f, .020f), S(.43f, .40f, .006f) },
            new[] { S(.00f, .46f, .006f), S(.05f, .30f, .022f), S(.00f, .16f, .006f) },                               // forehead
            new[] { S(.05f, .05f, .030f), S(.20f, .17f, .042f), S(.44f, .27f, .008f) },                               // brow
            new[] { S(.55f, .30f, .020f), S(.66f, .06f, .030f), S(.50f, .05f, .008f) },                               // three tufts of the cheek
            new[] { S(.52f, .03f, .010f), S(.56f, -.18f, .028f), S(.42f, -.17f, .008f) },
            new[] { S(.43f, -.19f, .010f), S(.42f, -.40f, .028f), S(.30f, -.36f, .008f) },
            new[] { S(.10f, .00f, .008f), S(.13f, -.16f, .022f), S(.20f, -.28f, .012f) },                             // muzzle
            new[] { S(.00f, -.44f, .010f), S(.05f, -.50f, .020f), S(.17f, -.44f, .024f), S(.29f, -.30f, .008f) },     // lip
            new[] { S(.13f, -.47f, .028f), S(.135f, -.62f, .003f) },                                                  // fang
            new[] { S(.00f, -.74f, .020f), S(.10f, -.71f, .018f), S(.22f, -.56f, .006f) },                            // chin
        };
        private static readonly Vector2[] Nose = { V(-.2f, -.43f), V(.05f, -.40f), V(.115f, -.31f), V(.09f, -.275f), V(-.2f, -.27f) };
        private static readonly Vector2[] Eye  = { V(.100f, .010f), V(.19f, .110f), V(.340f, .155f), V(.29f, .050f), V(.19f, -.002f) };

        private static Vector3 S(float x, float y, float half) => new Vector3(x, y, half);
        private static Vector2 V(float x, float y) => new Vector2(x, y);

        /// <summary>From -1 to 1 both ways: red the strokes, green the eyes.</summary>
        public static Texture2D FromFront()
        {
            var pixels = new Color32[Size * Size];
            Parallel.For(0, Size, y =>
            {
                for (int x = 0; x < Size; x++)
                {
                    var p = new Vector2(Mathf.Abs((x + 0.5f) / Size * 2f - 1f), (y + 0.5f) / Size * 2f - 1f);
                    pixels[y * Size + x] = new Color(Mathf.Max(OnStrokes(p, Face), Within(p, Nose)) / Reach + 0.5f, Within(p, Eye) / Reach + 0.5f, 0f, 1f);
                }
            });
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true) { name = "WolfFace", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        // How far inside the nearest stroke; negative outside.
        private static float OnStrokes(Vector2 p, Vector3[][] strokes)
        {
            float best = -9f;
            foreach (Vector3[] stroke in strokes)
                for (int i = 1; i < stroke.Length; i++)
                {
                    float t = Nearest(p, stroke[i - 1], stroke[i], out float off);
                    best = Mathf.Max(best, Mathf.Lerp(stroke[i - 1].z, stroke[i].z, t) - off);
                }
            return best;
        }

        private static float Within(Vector2 p, Vector2[] outline)
        {
            float best = 9f;
            bool within = false;
            for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
            {
                Vector2 a = outline[j], b = outline[i];
                Nearest(p, a, b, out float off);
                best = Mathf.Min(best, off);
                if (a.y > p.y != b.y > p.y && p.x < a.x + (p.y - a.y) * (b.x - a.x) / (b.y - a.y)) within = !within;
            }
            return within ? best : -best;
        }

        private static float Nearest(Vector2 p, Vector2 a, Vector2 b, out float off)
        {
            Vector2 way = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, way) / Mathf.Max(1e-9f, way.sqrMagnitude));
            off = (p - a - way * t).magnitude;
            return t;
        }
    }
}
