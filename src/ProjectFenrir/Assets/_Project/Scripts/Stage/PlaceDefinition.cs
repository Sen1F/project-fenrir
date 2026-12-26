using System;
using System.Collections.Generic;

namespace Fenrir.Stage
{
    /// <summary>A spot on the ground, in metres. The player looks along +Z at the start of a place.</summary>
    public readonly struct Spot
    {
        public readonly float X, Z;
        public Spot(float x, float z) { X = x; Z = z; }

        public float DistanceTo(Spot other)
        {
            float x = other.X - X, z = other.Z - Z;
            return (float)Math.Sqrt(x * x + z * z);
        }
    }

    /// <summary>Somewhere the player can stand, with the fixed camera that is used there.</summary>
    public sealed class PlacePoint
    {
        public string Id = "";
        /// <summary>What the marker is called when the player may go there.</summary>
        public string Title = "";
        public Spot   At;
        /// <summary>What the camera looks at: a spot, and a height above the ground at the origin.</summary>
        public Spot   LookAt;
        public float  LookHeight;
        public float  EyeHeight;
        public float  FieldOfView;
        /// <summary>The enemy that waits here, or empty.</summary>
        public string Enemy = "";
        /// <summary>Where that enemy stands. The point itself is where the player fights it from.</summary>
        public Spot   EnemyAt;

        public bool HasEnemy => Enemy.Length > 0;
    }

    /// <summary>A path between two points, walked either way. It bends through its via spots.</summary>
    public sealed class PlaceLink
    {
        public string From = "";
        public string To   = "";
        public Spot[] Via  = Array.Empty<Spot>();
        /// <summary>False where going back makes no sense, such as a drop.</summary>
        public bool   BothWays = true;
    }

    public sealed class PlaceHill
    {
        public Spot  At;
        public float Radius, Height;
    }

    public sealed class PlaceFlat
    {
        public Spot  At;
        public float Radius, Fade;
    }

    /// <summary>One rock wall, as the line of its foot.</summary>
    public sealed class PlaceWall
    {
        public Spot[] Foot = Array.Empty<Spot>();
        public float  Height, Lean;
    }

    public sealed class PlaceRock
    {
        public Spot  At;
        public float Radius, Height, Turn;
    }

    /// <summary>A burnt tree. Lean is in degrees towards Turn; Glow is how much of it still burns inside; Broken ones have lost their top.</summary>
    public sealed class PlaceTrunk
    {
        public Spot  At;
        public float Height, Girth, Lean, Turn, Glow;
        public bool  Fallen, Broken;
    }

    public sealed class PlaceFire
    {
        public Spot  At;
        public float Size, Reach, Power;
        /// <summary>Metres its flames are spread over, across the view.</summary>
        public float Width;
    }

    /// <summary>A sheet of drifting fog standing across the view.</summary>
    public sealed class PlaceFog
    {
        public Spot  At;
        public float Bottom, Width, Height, Density, Drift, Warmth;
    }

    /// <summary>
    /// A hillside of burnt forest far off, seen only as a shape. Its crest is at Base over the valley and climbs
    /// by Left and Right to the sides, over Spread metres; the slope comes Depth metres towards the player.
    /// </summary>
    public sealed class PlaceTreeline
    {
        public float Z, HalfWidth, Base, Valley, Left, Right, Spread, Depth;
        /// <summary>Of its tallest trees.</summary>
        public float Height;
        public int   Trees;
        public List<PlaceSlopeFire> Fires = new();
    }

    /// <summary>A pocket of fire on a far slope. Down is 0 at the crest and 1 at the foot.</summary>
    public sealed class PlaceSlopeFire
    {
        public float X, Down, Width, Size, Power;
    }

    /// <summary>
    /// A place as data: where the player can stand, how those spots join, what each camera sees and
    /// what the scenery is made of. Nothing here knows how any of it is drawn.
    /// </summary>
    public sealed class PlaceDefinition
    {
        public string Id   = "";
        public string Name = "";
        public int    Seed;
        public string Start = "";

        public List<PlacePoint> Points = new();
        public List<PlaceLink>  Links  = new();

        // Ground: a sheet between these edges that rises to the walls and falls away past DropZ.
        public float West, East, South, North, DropZ;

        public List<PlaceHill>     Hills     = new();
        public List<PlaceFlat>     Flats     = new();
        /// <summary>Where the trodden ground goes on past the ways the player can take.</summary>
        public Spot[]              Trail     = Array.Empty<Spot>();
        public List<PlaceWall>     Walls     = new();
        public List<PlaceRock>     Rocks     = new();
        public List<PlaceTrunk>    Trunks    = new();
        public List<PlaceFire>     Fires     = new();
        public List<PlaceFog>      Fog       = new();
        public List<PlaceTreeline> Treelines = new();

        public PlacePoint Point(string id)
        {
            foreach (PlacePoint point in Points)
                if (point.Id == id) return point;
            return null;
        }

        /// <summary>The links that can be taken from a point, and where each leads.</summary>
        public List<(PlaceLink link, PlacePoint to)> WaysFrom(string id)
        {
            var ways = new List<(PlaceLink, PlacePoint)>();
            foreach (PlaceLink link in Links)
            {
                if (link.From == id) ways.Add((link, Point(link.To)));
                else if (link.To == id && link.BothWays) ways.Add((link, Point(link.From)));
            }
            return ways;
        }

        /// <summary>The spots walked through from one end of a link to the other, both ends included.</summary>
        public Spot[] Route(PlaceLink link, string from)
        {
            var spots = new List<Spot> { Point(link.From).At };
            spots.AddRange(link.Via);
            spots.Add(Point(link.To).At);
            if (link.From != from) spots.Reverse();
            return spots.ToArray();
        }
    }
}
