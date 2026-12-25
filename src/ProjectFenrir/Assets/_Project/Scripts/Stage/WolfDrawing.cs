using System.Threading.Tasks;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The wolf of the shield, drawn in a few strokes: its face from the front, and its head from the side
    /// with a jaw that opens. Each becomes a picture of distances to the nearest edge, so the shaders can
    /// make the lines glow, char and burn away. Drawn once, when the hands are made.
    /// </summary>
    internal static class WolfDrawing
    {
        private const int   Size  = 256;
        private const float Reach = 0.25f;           // the distance that makes the whole step from black to white
        // Of the side view, as in SpellJaws.shader.
        public static readonly Vector2 HeadFrom = new Vector2(-1.0f, -0.75f), HeadSpan = new Vector2(1.8f, 1.6f);

        // Strokes as x, y and half-width at each point. The face is given by its right half.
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

        private static readonly Vector2[] Skull =
        {
            V(.66f, .12f), V(.62f, .20f), V(.52f, .215f), V(.34f, .235f), V(.20f, .32f), V(.08f, .40f), V(-.01f, .43f), V(-.05f, .60f), V(-.16f, .76f), V(-.22f, .60f),
            V(-.25f, .44f), V(-.40f, .50f), V(-.42f, .40f), V(-.62f, .42f), V(-.62f, .30f), V(-.86f, .26f), V(-.72f, .14f), V(-.90f, .00f), V(-.70f, -.06f), V(-.80f, -.24f),
            V(-.56f, -.22f), V(-.56f, -.36f), V(-.38f, -.28f), V(-.24f, -.20f), V(-.10f, -.04f), V(.04f, .02f), V(.14f, -.01f), V(.17f, -.07f), V(.20f, .00f), V(.27f, .01f),
            V(.30f, -.06f), V(.33f, .02f), V(.43f, .03f), V(.485f, -.17f), V(.53f, .04f), V(.57f, -.02f), V(.60f, .05f),
        };
        private static readonly Vector2[] Jaw =
        {
            V(-.30f, -.16f), V(-.12f, -.05f), V(.02f, -.045f), V(.06f, .01f), V(.09f, -.055f), V(.16f, -.06f), V(.19f, .00f), V(.22f, -.07f), V(.34f, -.075f), V(.40f, .10f),
            V(.45f, -.075f), V(.50f, -.10f), V(.49f, -.17f), V(.38f, -.215f), V(.18f, -.225f), V(.00f, -.27f), V(-.14f, -.36f), V(-.30f, -.36f),
        };
        private static readonly Vector3[][] Lines =
        {
            new[] { S(.16f, .20f, .004f), S(.24f, .165f, .024f), S(.33f, .17f, .004f) },         // eye
            new[] { S(.38f, .14f, .004f), S(.48f, .12f, .014f), S(.58f, .14f, .004f) },          // a snarl
            new[] { S(.30f, .08f, .004f), S(.42f, .075f, .012f), S(.52f, .09f, .004f) },
            new[] { S(-.09f, .44f, .004f), S(-.14f, .60f, .014f), S(-.17f, .44f, .004f) },
            new[] { S(.05f, .10f, .004f), S(-.10f, .05f, .018f), S(-.22f, -.10f, .004f) },       // fur
            new[] { S(-.08f, .24f, .004f), S(-.26f, .18f, .018f), S(-.44f, .02f, .004f) },
            new[] { S(-.22f, .36f, .004f), S(-.42f, .30f, .016f), S(-.62f, .12f, .004f) },
        };

        private static Vector3 S(float x, float y, float half) => new Vector3(x, y, half);
        private static Vector2 V(float x, float y) => new Vector2(x, y);

        /// <summary>From -1 to 1 both ways: red the strokes, green the eyes.</summary>
        public static Texture2D FromFront() => Draw("WolfFace", new Vector2(-1f, -1f), new Vector2(2f, 2f), p =>
        {
            p.x = Mathf.Abs(p.x);
            return (Mathf.Max(OnStrokes(p, Face), Within(p, Nose)), Within(p, Eye), -1f);
        });

        /// <summary>Red the skull, green the lower jaw where it would close, blue the lines on them.</summary>
        public static Texture2D FromTheSide() => Draw("WolfHead", HeadFrom, HeadSpan, p => (Within(p, Skull), Within(p, Jaw), OnStrokes(p, Lines)));

        private static Texture2D Draw(string name, Vector2 from, Vector2 span, System.Func<Vector2, (float, float, float)> far)
        {
            var pixels = new Color32[Size * Size];
            Parallel.For(0, Size, y =>
            {
                for (int x = 0; x < Size; x++)
                {
                    (float r, float g, float b) = far(from + Vector2.Scale(span, new Vector2((x + 0.5f) / Size, (y + 0.5f) / Size)));
                    pixels[y * Size + x] = new Color(r / Reach + 0.5f, g / Reach + 0.5f, b / Reach + 0.5f, 1f);
                }
            });
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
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
