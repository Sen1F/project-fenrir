using System;
using System.Collections.Generic;
using Fenrir.Config;

namespace Fenrir.Stage
{
    /// <summary>
    /// Reads a place from JSON and refuses one that could not be walked: an unknown field, a link to
    /// nowhere, a point the start does not reach. A typo then fails a test instead of leaving a hole.
    /// </summary>
    public static class PlaceReader
    {
        private const float DefaultEyeHeight = 1.65f;
        private const float DefaultLookHeight = 1.4f;
        private const float DefaultFieldOfView = 50f;
        private const float DefaultWallHeight = 10f;
        private const float MinFieldOfView = 20f, MaxFieldOfView = 90f;

        public static PlaceDefinition Parse(string json)
        {
            var root = new Node(JsonLite.Parse(json), "place");
            var place = new PlaceDefinition
            {
                Id    = root.Text("id"),
                Name  = root.Text("name"),
                Seed  = (int)root.Number("seed"),
                Start = root.Text("start"),
            };

            Node ground = root.Child("ground");
            place.West  = ground.Number("west");
            place.East  = ground.Number("east");
            place.South = ground.Number("south");
            place.North = ground.Number("north");
            place.DropZ = ground.Number("dropZ");
            foreach (Node n in ground.List("hills"))
                place.Hills.Add(new PlaceHill { At = n.Spot("at"), Radius = n.Number("radius"), Height = n.Number("height") });
            foreach (Node n in ground.List("flats"))
                place.Flats.Add(new PlaceFlat { At = n.Spot("at"), Radius = n.Number("radius"), Fade = n.Number("fade") });
            place.Trail = ground.Spots("trail");
            ground.Close();

            foreach (Node n in root.List("points")) place.Points.Add(ReadPoint(n));
            foreach (Node n in root.List("links"))
                place.Links.Add(new PlaceLink
                {
                    From = n.Text("from"), To = n.Text("to"), Via = n.Spots("via"), BothWays = n.Flag("bothWays", true),
                });

            foreach (Node n in root.List("walls"))
                place.Walls.Add(new PlaceWall { Foot = n.Spots("foot"), Height = n.Number("height", DefaultWallHeight), Lean = n.Number("lean", 0f) });
            foreach (Node n in root.List("rocks"))
                place.Rocks.Add(new PlaceRock { At = n.Spot("at"), Radius = n.Number("radius"), Height = n.Number("height"), Turn = n.Number("turn", 0f) });
            foreach (Node n in root.List("trunks"))
                place.Trunks.Add(new PlaceTrunk
                {
                    At = n.Spot("at"), Height = n.Number("height"), Girth = n.Number("girth"), Lean = n.Number("lean", 0f),
                    Turn = n.Number("turn", 0f), Glow = n.Number("glow", 0f), Fallen = n.Flag("fallen", false),
                    Broken = n.Flag("broken", false),
                });
            foreach (Node n in root.List("fires"))
            {
                float size = n.Number("size");
                place.Fires.Add(new PlaceFire { At = n.Spot("at"), Size = size, Reach = n.Number("reach"), Power = n.Number("power"), Width = n.Number("width", size) });
            }
            foreach (Node n in root.List("fog"))
                place.Fog.Add(new PlaceFog
                {
                    At = n.Spot("at"), Bottom = n.Number("bottom", 0f), Width = n.Number("width"), Height = n.Number("height"),
                    Density = n.Number("density"), Drift = n.Number("drift", 0f), Warmth = n.Number("warmth", 0f),
                });
            foreach (Node n in root.List("treelines"))
            {
                var line = new PlaceTreeline
                {
                    Z = n.Number("z"), HalfWidth = n.Number("halfWidth"), Base = n.Number("base", 0f), Valley = n.Number("valley", 0f),
                    Left = n.Number("left", 0f), Right = n.Number("right", 0f), Spread = n.Number("spread"), Depth = n.Number("depth"),
                    Height = n.Number("height"), Trees = (int)n.Number("trees"),
                };
                foreach (Node f in n.List("fires"))
                    line.Fires.Add(new PlaceSlopeFire { X = f.Number("x"), Down = f.Number("down"), Width = f.Number("width"), Size = f.Number("size"), Power = f.Number("power") });
                place.Treelines.Add(line);
            }
            root.Close();

            Check(place);
            return place;
        }

        private static PlacePoint ReadPoint(Node n)
        {
            var point = new PlacePoint
            {
                Id          = n.Text("id"),
                Title       = n.Text("title", ""),
                At          = n.Spot("at"),
                LookAt      = n.Spot("lookAt"),
                LookHeight  = n.Number("lookHeight", DefaultLookHeight),
                EyeHeight   = n.Number("eyeHeight", DefaultEyeHeight),
                FieldOfView = n.Number("fieldOfView", DefaultFieldOfView),
                Enemy       = n.Text("enemy", ""),
            };
            point.EnemyAt = point.HasEnemy ? n.Spot("enemyAt") : point.At;
            return point;
        }

        // ── What a place must be ──────────────────────────────────────────────

        private static void Check(PlaceDefinition place)
        {
            var ids = new HashSet<string>();
            foreach (PlacePoint point in place.Points)
            {
                if (!ids.Add(point.Id)) throw Bad(place, $"two points are called '{point.Id}'");
                if (point.FieldOfView < MinFieldOfView || point.FieldOfView > MaxFieldOfView)
                    throw Bad(place, $"the field of view at '{point.Id}' is {point.FieldOfView}");
                if (point.At.DistanceTo(point.LookAt) <= 0f) throw Bad(place, $"'{point.Id}' looks at its own feet");
                if (!Inside(place, point.At)) throw Bad(place, $"'{point.Id}' is off the ground");
            }
            if (!ids.Contains(place.Start)) throw Bad(place, $"it starts at '{place.Start}', which is not a point");

            foreach (PlaceLink link in place.Links)
            {
                if (!ids.Contains(link.From)) throw Bad(place, $"a link leaves '{link.From}', which is not a point");
                if (!ids.Contains(link.To))   throw Bad(place, $"a link leads to '{link.To}', which is not a point");
                if (link.From == link.To)     throw Bad(place, $"'{link.From}' is linked to itself");
            }

            var reached = new HashSet<string> { place.Start };
            var open = new Queue<string>();
            open.Enqueue(place.Start);
            while (open.Count > 0)
                foreach ((PlaceLink _, PlacePoint to) in place.WaysFrom(open.Dequeue()))
                    if (reached.Add(to.Id)) open.Enqueue(to.Id);
            foreach (string id in ids)
                if (!reached.Contains(id)) throw Bad(place, $"'{id}' cannot be reached from '{place.Start}'");

            foreach (PlaceWall wall in place.Walls)
                if (wall.Foot.Length < 2) throw Bad(place, "a wall needs at least two spots");
        }

        private static bool Inside(PlaceDefinition place, Spot spot)
            => spot.X > place.West && spot.X < place.East && spot.Z > place.South && spot.Z < place.North;

        private static FormatException Bad(PlaceDefinition place, string reason)
            => new FormatException($"Place '{place.Id}': {reason}.");

        // ── One JSON object, which knows where it is and which fields were read ─

        private sealed class Node
        {
            private readonly Dictionary<string, object> _fields;
            private readonly HashSet<string> _read = new();
            private readonly string _path;

            public Node(object value, string path)
            {
                _path   = path;
                _fields = value as Dictionary<string, object> ?? throw new FormatException($"{path} should be an object.");
            }

            private bool Take(string key, out object value)
            {
                _read.Add(key);
                return _fields.TryGetValue(key, out value);
            }

            private object Need(string key)
                => Take(key, out object value) ? value : throw new FormatException($"{_path} has no '{key}'.");

            public string Text(string key)
                => Need(key) is string { Length: > 0 } text ? text : throw Wrong(key, "some text");
            public string Text(string key, string otherwise)
                => !Take(key, out object value) ? otherwise : value as string ?? throw Wrong(key, "some text");

            public float Number(string key)
                => Need(key) is double number ? (float)number : throw Wrong(key, "a number");
            public float Number(string key, float otherwise)
                => !Take(key, out object value) ? otherwise : value is double number ? (float)number : throw Wrong(key, "a number");

            public bool Flag(string key, bool otherwise)
                => !Take(key, out object value) ? otherwise : value is bool flag ? flag : throw Wrong(key, "true or false");

            public Node Child(string key) => new Node(Need(key), $"{_path}.{key}");

            public Spot Spot(string key) => ToSpot(Need(key), key);

            public Spot[] Spots(string key)
            {
                if (!Take(key, out object value)) return Array.Empty<Spot>();
                if (!(value is List<object> list)) throw Wrong(key, "a list of [x, z] pairs");
                var spots = new Spot[list.Count];
                for (int i = 0; i < spots.Length; i++) spots[i] = ToSpot(list[i], $"{key}[{i}]");
                return spots;
            }

            private Spot ToSpot(object value, string key)
                => value is List<object> { Count: 2 } pair && pair[0] is double x && pair[1] is double z
                    ? new Spot((float)x, (float)z)
                    : throw Wrong(key, "an [x, z] pair");

            /// <summary>The objects in a list; each is checked for stray fields once the caller has read it.</summary>
            public IEnumerable<Node> List(string key)
            {
                if (!Take(key, out object value)) yield break;
                if (!(value is List<object> list)) throw Wrong(key, "a list");
                for (int i = 0; i < list.Count; i++)
                {
                    var node = new Node(list[i], $"{_path}.{key}[{i}]");
                    yield return node;
                    node.Close();
                }
            }

            /// <summary>Throws if a field was never asked for: most often a misspelt one.</summary>
            public void Close()
            {
                foreach (string key in _fields.Keys)
                    if (!_read.Contains(key)) throw new FormatException($"{_path} has an unknown field '{key}'.");
            }

            private FormatException Wrong(string key, string wanted) => new FormatException($"{_path}.{key} should be {wanted}.");
        }
    }
}
