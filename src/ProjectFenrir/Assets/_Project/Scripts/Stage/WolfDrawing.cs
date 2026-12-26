using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The wolf in the shield: no drawing laid on it, but the way its veins run. The guide lines of a head are broken
    /// up into cracks, thick and thin by turns, gone out in places, with twigs running off them, and no two sides
    /// alike. They become a picture of distances to the nearest crack, so the shader can make them glow and flicker.
    /// Made once, when the hands are.
    /// </summary>
    internal static class WolfDrawing
    {
        // The part of the shield the picture covers, and the distance from black to white, as in SpellShield.shader.
        // One unit is half the shield's width.
        private const int   Wide = 512, High = 256;
        private const float Left = -1f, Low = 0.10f, Across = 2f, Up = 1f, Reach = 0.08f;
        // Where the head is on the shield, how large and how tilted: beside the hand that bears it, both ears at the edge.
        private const float Size = 0.36f, Tilt = -24f * Mathf.Deg2Rad;
        private static readonly Vector2 Middle = new Vector2(0.350f, 0.510f);

        private const int    Halvings = 3, StepsPerWidth = 4;
        private const double Bends = 0.10, Jagged = 0.24, GoesOut = 0.07, Twigs = 0.22;     // shares of a length; chances
        private const double TwigsUpTo = 2.0;     // only thinner cracks have twigs, or they would cross the eyes
        private const float  Out = -0.004f, EyesWithin = 0.22f;      // of a crack that has gone out; round the middle of the head
        private const int    HeadSeed = 11, JawSeed = 400;

        private readonly struct Crack { public readonly double Half; public readonly Vector2[] Way; public Crack(double half, Vector2[] way) { Half = half; Way = way; } }
        private readonly struct Piece { public readonly Vector2 A, B; public readonly float WideA, WideB; public Piece(Vector2 a, Vector2 b, double wideA, double wideB) { A = a; B = b; WideA = (float)wideA; WideB = (float)wideB; } }

        // The right half of the head seen from the front, its eyes a little above the middle. First the half-width in
        // hundredths, then the points.
        private static readonly Crack[] Head =
        {
            C(3f, .6f, .16f, .67f, .38f, .58f, .64f, .56f, .76f),
            C(2.6f, .565f, .7f, .42f, .52f, .27f, .32f),
            C(1.3f, .54f, .52f, .47f, .32f),
            C(3.6f, .055f, 0f, .2f, .155f, .44f, .235f, .6f, .16f),
            C(1.4f, .02f, .52f, .03f, .3f, .02f, .1f),
            C(1.1f, .1f, .3f, .2f, .42f, .26f, .6f),
            C(1.8f, .46f, .02f, .34f, -.09f, .22f, -.24f),
            C(1.8f, .085f, -.04f, .085f, -.19f, .17f, -.33f),
            C(3.4f, 0f, -.335f, .07f, -.325f, .145f, -.345f),
            C(2.6f, 0f, -.435f, .06f, -.4f, .115f, -.375f),
            C(2.7f, 0f, -.49f, .07f, -.545f, .2f, -.5f, .37f, -.3f),
            C(2.3f, .175f, -.51f, .155f, -.625f),
            C(1.9f, .62f, .14f, .86f, .04f, 1.22f, .08f, 1.60f, -.04f),
            C(1.7f, .56f, -.06f, .78f, -.17f, 1.12f, -.18f, 1.50f, -.36f),
            C(1.8f, .47f, -.19f, .64f, -.36f, .95f, -.48f, 1.20f, -.74f),
            C(1.6f, .37f, -.3f, .5f, -.53f, .68f, -.78f),
        };
        private static readonly Crack[] Jaw =
        {
            C(2.3f, 0f, -.665f, .11f, -.65f, .25f, -.54f, .37f, -.35f),
            C(1.7f, .1f, -.65f, .11f, -.57f),
            C(1.2f, 0f, -.665f, .04f, -.75f, .12f, -.88f),
        };
        private static readonly Vector2[] Eye = { new Vector2(.12f, -.015f), new Vector2(.18f, .045f), new Vector2(.27f, .09f), new Vector2(.41f, .115f), new Vector2(.37f, .055f), new Vector2(.3f, .012f), new Vector2(.21f, -.012f) };

        private static Crack C(float half, params float[] xy)
        {
            var way = new Vector2[xy.Length / 2];
            for (int i = 0; i < way.Length; i++) way[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            return new Crack(half, way);
        }

        /// <summary>Red the head, green its lower jaw, which opens, blue the eyes.</summary>
        public static Texture2D Veins()
        {
            float[] head = Field(Broken(Head, HeadSeed)), jaw = Field(Broken(Jaw, JawSeed));
            Vector2[] right = Array.ConvertAll(Eye, Place), left = Array.ConvertAll(Eye, p => Place(new Vector2(-p.x, p.y)));
            var pixels = new Color32[Wide * High];
            for (int i = 0; i < pixels.Length; i++)
            {
                Vector2 at = At(i % Wide, i / Wide);
                float eyes = (at - Middle).sqrMagnitude < EyesWithin * EyesWithin ? Mathf.Max(Within(at, right), Within(at, left)) : -Reach;
                pixels[i] = new Color(head[i] / Reach + 0.5f, jaw[i] / Reach + 0.5f, eyes / Reach + 0.5f, 1f);
            }
            var texture = new Texture2D(Wide, High, TextureFormat.RGBA32, true, true) { name = "WolfVeins", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static Vector2 At(int x, int y) => new Vector2(Left + Across * (x + 0.5f) / Wide, Low + Up * (y + 0.5f) / High);
        private static Vector2 Place(Vector2 p)
        {
            float c = Mathf.Cos(Tilt), s = Mathf.Sin(Tilt);
            return Middle + new Vector2(p.x * c - p.y * s, p.x * s + p.y * c) * Size;
        }

        // The same every time: the head was chosen by eye among many.
        private sealed class Chance
        {
            private int _n;
            public Chance(int seed) => _n = seed;
            public double Next() { double v = Math.Sin(++_n * 12.9898) * 43758.5453; return v - Math.Floor(v); }
            public double Off() => Next() - 0.5;
        }

        private static List<Piece> Broken(Crack[] lines, int seed)
        {
            var chance = new Chance(seed);
            var pieces = new List<Piece>();
            for (int side = 1; side >= -1; side -= 2)
                foreach (Crack line in lines)
                {
                    var way = new List<Vector2>();
                    foreach (Vector2 p in line.Way) way.Add(new Vector2(p.x * side, p.y));
                    for (int level = 0; level < Halvings; level++) way = Halved(way, level == 0 ? Bends : Jagged, chance);
                    double[] half = Widths(way.Count - 1, line.Half * 0.01, chance);
                    for (int i = 0; i < way.Count - 1; i++)
                    {
                        Vector2 a = way[i], b = way[i + 1];
                        pieces.Add(new Piece(Place(a), Place(b), Shown(half[i]), Shown(half[i + 1])));
                        if (chance.Next() >= Twigs || line.Half >= TwigsUpTo) continue;
                        double turn = 0.5 + 0.7 * chance.Next();
                        if (chance.Next() >= 0.5) turn = -turn;
                        double lasts = 0.05 + 0.16 * chance.Next(), way0 = Math.Atan2(b.y - a.y, b.x - a.x) + turn;
                        var middle = new Vector2((float)(b.x + Math.Cos(way0) * lasts * 0.5 + chance.Off() * 0.03), (float)(b.y + Math.Sin(way0) * lasts * 0.5 + chance.Off() * 0.03));
                        var end    = new Vector2((float)(b.x + Math.Cos(way0 + 0.4 * chance.Off()) * lasts), (float)(b.y + Math.Sin(way0 + 0.4 * chance.Off()) * lasts));
                        pieces.Add(new Piece(Place(b), Place(middle), line.Half * 0.0045 * Size, line.Half * 0.003 * Size));
                        pieces.Add(new Piece(Place(middle), Place(end), line.Half * 0.003 * Size, 0.0002));
                    }
                }
            return pieces;
        }
        private static double Shown(double half) => half > 0.0 ? half * Size : Out;

        private static List<Vector2> Halved(List<Vector2> way, double by, Chance chance)
        {
            var finer = new List<Vector2> { way[0] };
            for (int i = 1; i < way.Count; i++)
            {
                Vector2 a = way[i - 1], b = way[i], along = b - a;
                finer.Add((a + b) * 0.5f + new Vector2(-along.y, along.x) * (float)(chance.Off() * by));
                finer.Add(b);
            }
            return finer;
        }

        // Thick and thin by turns, slowly, and thin at its end; here and there it has gone out.
        private static double[] Widths(int pieces, double half, Chance chance)
        {
            var turns = new double[pieces / StepsPerWidth + 2];
            for (int i = 0; i < turns.Length; i++) turns[i] = 0.28 + 1.05 * Math.Pow(chance.Next(), 1.2);
            var widths = new double[pieces + 1];
            for (int i = 0; i <= pieces; i++)
            {
                int turn = i / StepsPerWidth;
                double share = i / (double)StepsPerWidth - turn;
                share *= share * (3.0 - 2.0 * share);
                widths[i] = half * (turns[turn] * (1.0 - share) + turns[turn + 1] * share) * Math.Min(1.0, (1.0 - i / (double)pieces) * 2.6 + 0.05);
            }
            for (int i = 1; i < pieces; i++)
            {
                if (chance.Next() >= GoesOut) continue;
                widths[i] = 0.0;
                widths[i - 1] *= 0.5;
                widths[i + 1] *= 0.5;
            }
            return widths;
        }

        // How far inside the nearest crack each point is, negative outside; no further than the picture can tell.
        private static float[] Field(List<Piece> pieces)
        {
            var field = new float[Wide * High];
            Array.Fill(field, -Reach);
            foreach (Piece p in pieces)
            {
                float margin = Reach * 0.5f + Mathf.Max(p.WideA, p.WideB);
                int x0 = Mathf.Max(0, (int)((Mathf.Min(p.A.x, p.B.x) - margin - Left) / Across * Wide)), x1 = Mathf.Min(Wide - 1, (int)((Mathf.Max(p.A.x, p.B.x) + margin - Left) / Across * Wide));
                int y0 = Mathf.Max(0, (int)((Mathf.Min(p.A.y, p.B.y) - margin - Low) / Up * High)), y1 = Mathf.Min(High - 1, (int)((Mathf.Max(p.A.y, p.B.y) + margin - Low) / Up * High));
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float share = Nearest(At(x, y), p.A, p.B, out float off);
                    ref float best = ref field[y * Wide + x];
                    best = Mathf.Max(best, Mathf.Lerp(p.WideA, p.WideB, share) - off);
                }
            }
            return field;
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
