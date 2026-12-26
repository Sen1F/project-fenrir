using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The enemy's blade as the player sees it: a line across the picture. Places in the picture are metres aside and
    /// up for each metre ahead of the eye, so 0.1 is the same step anywhere on it.
    /// </summary>
    public readonly struct BladeLine
    {
        private const float Nearest = 0.20f;                      // metres ahead of the eye: what is closer is beside the player, not before them
        private const float SeenAside = 0.70f, SeenUp = 0.42f;    // a little inside the edge of the picture on the narrowest screen

        /// <summary>The ends of what is in the picture: towards the enemy's hand, and towards the point.</summary>
        public readonly Vector2 Hilt, Point;
        public readonly bool Seen;

        /// <param name="hilt">In the eye's own space, as is the other.</param>
        public BladeLine(Vector3 hilt, Vector3 point)
        {
            Hilt = Point = new Vector2(0f, 0f);
            Seen = false;
            if (hilt.z < Nearest && point.z < Nearest) return;
            if (hilt.z < Nearest) hilt = At(point, hilt, (point.z - Nearest) / (point.z - hilt.z));
            else if (point.z < Nearest) point = At(hilt, point, (hilt.z - Nearest) / (hilt.z - point.z));
            Vector2 a = new Vector2(hilt.x / hilt.z, hilt.y / hilt.z), b = new Vector2(point.x / point.z, point.y / point.z);
            float from = 0f, to = 1f;
            Seen  = Cut(a.x, b.x, SeenAside, ref from, ref to) && Cut(a.y, b.y, SeenUp, ref from, ref to);
            Hilt  = Seen ? Along(a, b, from) : a;
            Point = Seen ? Along(a, b, to) : b;
        }

        private static Vector3 At(Vector3 a, Vector3 b, float share) => new Vector3(a.x + (b.x - a.x) * share, a.y + (b.y - a.y) * share, a.z + (b.z - a.z) * share);
        private static Vector2 Along(Vector2 a, Vector2 b, float share) => new Vector2(a.x + (b.x - a.x) * share, a.y + (b.y - a.y) * share);

        // Keeps the share of the line that lies between -most and most.
        private static bool Cut(float a, float b, float most, ref float from, ref float to)
        {
            float way = b - a;
            if (Mathf.Abs(way) < 1e-6f) return Mathf.Abs(a) <= most;
            float one = (-most - a) / way, two = (most - a) / way;
            from = Mathf.Max(from, Mathf.Min(one, two));
            to   = Mathf.Min(to, Mathf.Max(one, two));
            return from <= to;
        }

        /// <summary>The place on it that lies nearest to another in the picture.</summary>
        public Vector2 NearestTo(Vector2 place) => Along(Hilt, Point, Share(Hilt, Point, place));

        private static float Share(Vector2 a, Vector2 b, Vector2 to)
        {
            float x = b.x - a.x, y = b.y - a.y, all = x * x + y * y;
            return all < 1e-10f ? 0f : Mathf.Clamp01(((to.x - a.x) * x + (to.y - a.y) * y) / all);
        }

        /// <summary>How far outside an oval it passes: 0 as it touches the edge, down to -1 in the very middle.</summary>
        public float Outside(in Oval oval)
        {
            Vector2 a = oval.Within(Hilt), b = oval.Within(Point);
            return Oval.Far(Along(a, b, Share(a, b, new Vector2(0f, 0f)))) - 1f;
        }

        /// <summary>
        /// Where it cuts the edge of an oval: at the crossing nearest to its point. If it only passes by, the place that
        /// comes nearest; if the edge is crossed out of view, where it leaves the picture.
        /// </summary>
        public Vector2 Meets(in Oval oval)
        {
            Vector2 a = oval.Within(Hilt), b = oval.Within(Point);
            float x = b.x - a.x, y = b.y - a.y, all = x * x + y * y, half = a.x * x + a.y * y, off = a.x * a.x + a.y * a.y - 1f;
            float under = half * half - all * off;
            if (all < 1e-10f) return Point;
            if (under <= 0f) return Along(Hilt, Point, Share(a, b, new Vector2(0f, 0f)));
            float root = Mathf.Pow(under, 0.5f), far = (-half + root) / all, near = (-half - root) / all;
            if (far >= 0f && far <= 1f) return Along(Hilt, Point, far);
            if (near >= 0f && near <= 1f) return Along(Hilt, Point, near);
            return near < 0f && far > 1f ? Point : Along(Hilt, Point, Share(a, b, new Vector2(0f, 0f)));
        }
    }

    /// <summary>The edge of something round held up before the eyes, in the picture.</summary>
    public readonly struct Oval
    {
        public readonly Vector2 Middle, Half;
        public Oval(Vector2 middle, Vector2 half) { Middle = middle; Half = half; }

        /// <summary>A place against its middle and size: the edge is at 1.</summary>
        public Vector2 Within(Vector2 place) => new Vector2((place.x - Middle.x) / Half.x, (place.y - Middle.y) / Half.y);
        public static float Far(Vector2 within) => Mathf.Pow(within.x * within.x + within.y * within.y, 0.5f);
    }
}
