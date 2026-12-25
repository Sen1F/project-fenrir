using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// Moving about a place: stands the player at a point, marks the ways on from it and walks them
    /// there. Knows nothing of fingers or keys; whoever does asks it which way they meant.
    /// </summary>
    public sealed class PlaceWalker : MonoBehaviour
    {
        // ── Walking ───────────────────────────────────────────────────────────
        private const float Pace         = 2.9f;      // metres per second at full stride
        private const float ShortestWalk = 1.6f;      // seconds
        private const float StrideLength = 0.82f;
        private const float BobHeight    = 0.036f, BobAside = 0.022f, BobRoll = 0.55f;
        private const float LookAhead    = 4.2f;
        private const float LookDown     = 0.35f;
        private const float TurnAtStart  = 0.22f, SettleFrom = 0.58f;   // shares of the walk
        private const int   CurveSteps   = 14;
        private const float HeightSmooth = 5f;        // per second: the head does not follow every bump

        // ── Marks ─────────────────────────────────────────────────────────────
        private const float MarkAhead    = 9.0f;      // a mark lies this far along the way, or at its end
        private const float MarkSize     = 1.25f;
        private const float MarkLift     = 0.06f;
        private const float MarkStrength = 0.85f, HoverStrength = 2.1f;
        private const float MarkFade     = 5f;        // per second
        private const float EdgeOfView   = 0.04f;     // of the screen
        private static readonly Color WayColour   = new Color(0.95f, 0.72f, 0.46f);
        private static readonly Color EnemyColour = new Color(1.00f, 0.20f, 0.06f);

        public sealed class Way
        {
            public PlacePoint To;
            public PlaceLink  Link;
            public Vector3    Mark;
            internal MeshRenderer View;
            internal Material Material;
            internal float Strength;
        }

        private PlaceStage _place;
        private StageCamera _eyes;
        private Mesh _markMesh;
        private readonly List<Way> _ways = new();

        private readonly List<Vector3> _route = new();
        private float _routeLength, _walked, _walkSeconds, _height, _stride;
        private PlacePoint _from;
        private Quaternion _startAim;

        /// <summary>What the player carries, which sways with the walk.</summary>
        public PlayerHands Hands { private get; set; }
        public PlacePoint At { get; private set; }
        public bool Walking { get; private set; }
        public Way Hovered { get; set; }
        public IReadOnlyList<Way> Ways => _ways;
        public event Action<PlacePoint> Arrived;

        public static PlaceWalker Create(PlaceStage place, StageCamera eyes, PlayerHands hands)
        {
            var root = new GameObject("Walker");
            root.transform.SetParent(place.transform, false);
            var walker = root.AddComponent<PlaceWalker>();
            walker._place = place;
            walker._eyes  = eyes;
            walker.Hands = hands;
            var maker = new MeshMaker();
            maker.Grid(2, 2, (c, r) => new Vector3(c - 0.5f, 0f, r - 0.5f), (c, r) => new Vector2(c, r));
            walker._markMesh = place.Materials.Own(maker.Build("Mark"));
            return walker;
        }

        // ── Standing ──────────────────────────────────────────────────────────

        public void Stand(string id)
        {
            At = _place.Place.Point(id);
            Walking = false;
            Vector3 eye = EyeAt(At);
            _height = eye.y;
            _eyes.Place(eye, LookOf(At), At.FieldOfView);
            _eyes.Bob(Vector3.zero, 0f);
            Hands.Walk(Vector3.zero);
            Hands.Ready(At.HasEnemy);
            MarkWays();
        }

        private Vector3 EyeAt(PlacePoint point) => _place.Terrain.OnGround(point.At) + Vector3.up * point.EyeHeight;
        private Vector3 LookOf(PlacePoint point) => new Vector3(point.LookAt.X, _place.Terrain.Height(point.LookAt.X, point.LookAt.Z) + point.LookHeight, point.LookAt.Z);

        private void MarkWays()
        {
            ClearWays();
            foreach ((PlaceLink link, PlacePoint to) in _place.Place.WaysFrom(At.Id))
            {
                List<Vector3> route = Smooth(_place.Place.Route(link, At.Id));
                Vector3 mark = to.HasEnemy ? _place.Terrain.OnGround(to.EnemyAt) : Along(route, Mathf.Min(MarkAhead, Length(route)));
                Material material = _place.Materials.Glow(StageMaterials.GlowShape.Mark, to.HasEnemy ? EnemyColour : WayColour, 0f, _ways.Count * 0.37f);
                MeshRenderer view = StageParts.Renderer(transform, "Mark", _markMesh, material);
                view.transform.position   = mark + Vector3.up * MarkLift;
                view.transform.rotation   = Quaternion.FromToRotation(Vector3.up, Slope(mark));
                view.transform.localScale = Vector3.one * MarkSize;
                _ways.Add(new Way { To = to, Link = link, Mark = mark, View = view, Material = material });
            }
        }

        private Vector3 Slope(Vector3 at)
        {
            const float d = 0.4f;
            PlaceTerrain land = _place.Terrain;
            return new Vector3(land.Height(at.x - d, at.z) - land.Height(at.x + d, at.z), 2f * d,
                               land.Height(at.x, at.z - d) - land.Height(at.x, at.z + d)).normalized;
        }

        /// <summary>No ways on from here, for as long as something else is going on.</summary>
        public void CloseWays() => ClearWays();

        private void ClearWays()
        {
            foreach (Way way in _ways)
            {
                Destroy(way.View.gameObject);
                Destroy(way.Material);
            }
            _ways.Clear();
            Hovered = null;
        }

        // ── Which way was meant ───────────────────────────────────────────────

        /// <summary>Where a way's mark is on the screen, 0..1 from the bottom left; false when it is out of view.</summary>
        public bool OnScreen(Way way, out Vector2 at)
        {
            Vector3 view = _eyes.Camera.WorldToViewportPoint(way.Mark);
            at = view;
            return view.z > 0f && view.x > EdgeOfView && view.x < 1f - EdgeOfView && view.y > EdgeOfView && view.y < 1f - EdgeOfView;
        }

        /// <summary>The way whose mark is nearest a point of the screen, within reach (a share of its height).</summary>
        public Way Nearest(Vector2 screen, float reach)
        {
            Way best = null;
            float aspect = _eyes.Camera.aspect;
            foreach (Way way in _ways)
            {
                if (!OnScreen(way, out Vector2 at)) continue;
                // The enemy itself is as good a thing to point at as the mark at its feet.
                float up = way.To.HasEnemy ? Mathf.Max(0f, at.y - screen.y) + Mathf.Max(0f, screen.y - at.y - EnemyReach) : Mathf.Abs(at.y - screen.y);
                float distance = new Vector2((at.x - screen.x) * aspect, up).magnitude;
                if (distance >= reach) continue;
                reach = distance;
                best  = way;
            }
            return best;
        }
        private const float EnemyReach = 0.45f;

        /// <summary>For keys: the leftmost, rightmost or straightest way ahead, or the one back.</summary>
        public Way Towards(int sideways, bool back)
        {
            Way best = null;
            float score = float.MaxValue;
            foreach (Way way in _ways)
            {
                Vector3 view = _eyes.Camera.WorldToViewportPoint(way.Mark);
                bool ahead = OnScreen(way, out _);
                if (back == ahead) continue;
                float s = back ? 0f : sideways == 0 ? Mathf.Abs(view.x - 0.5f) : -sideways * view.x;
                if (s >= score) continue;
                score = s;
                best  = way;
            }
            // Pressing left where the only way ahead lies to the right should not move the player.
            if (best != null && !back && sideways != 0)
            {
                float x = _eyes.Camera.WorldToViewportPoint(best.Mark).x - 0.5f;
                if (x * sideways <= 0f) return null;
            }
            return best;
        }

        // ── Walking ───────────────────────────────────────────────────────────

        public bool Go(Way way)
        {
            if (Walking || way == null || !_ways.Contains(way)) return false;
            _from = At;
            _route.Clear();
            _route.AddRange(Smooth(_place.Place.Route(way.Link, At.Id)));
            _routeLength = Length(_route);
            _walkSeconds = Mathf.Max(ShortestWalk, _routeLength / Pace);
            _walked      = 0f;
            _stride      = 0f;
            _startAim    = Quaternion.LookRotation(LookOf(_from) - EyeAt(_from));
            At           = way.To;
            Walking      = true;
            ClearWays();
            return true;
        }

        public void Advance(float seconds)
        {
            foreach (Way way in _ways)
            {
                float target = way == Hovered ? HoverStrength : MarkStrength;
                way.Strength = Mathf.MoveTowards(way.Strength, target, MarkFade * seconds);
                way.Material.SetFloat(StageMaterials.Id.Strength, way.Strength);
            }
            if (Walking) Walk(seconds);
        }

        private void Walk(float seconds)
        {
            float before = Eased(_walked);
            _walked = Mathf.Min(1f, _walked + seconds / _walkSeconds);
            float share = Eased(_walked), gone = share * _routeLength;
            float speed = seconds > 0f ? (share - before) * _routeLength / seconds : 0f;

            Vector3 ground = Along(_route, gone);
            float eye = Mathf.Lerp(_from.EyeHeight, At.EyeHeight, share);
            _height = Mathf.Lerp(ground.y + eye, _height, Mathf.Exp(-HeightSmooth * seconds));
            var position = new Vector3(ground.x, _height, ground.z);

            // From what the player was looking at, to the path ahead, to what the next camera frames.
            Vector3 ahead = Along(_route, Mathf.Min(_routeLength, gone + LookAhead)) + Vector3.up * (eye - LookDown);
            Quaternion along  = (ahead - position).sqrMagnitude > 0.25f ? Quaternion.LookRotation(ahead - position) : Quaternion.LookRotation(LookOf(At) - position);
            Quaternion settle = Quaternion.LookRotation(LookOf(At) - position);
            Quaternion aim = Quaternion.Slerp(_startAim, along, Smooth01(_walked / TurnAtStart));
            aim = Quaternion.Slerp(aim, settle, Smooth01((_walked - SettleFrom) / (1f - SettleFrom)));
            _eyes.Place(position, position + aim * Vector3.forward * LookAhead, Mathf.Lerp(_from.FieldOfView, At.FieldOfView, share));

            float weight = Mathf.Clamp01(speed / Pace);
            _stride += speed * seconds / StrideLength * Mathf.PI;
            var bob = new Vector3(Mathf.Sin(_stride) * BobAside, (Mathf.Abs(Mathf.Cos(_stride)) - 0.6f) * BobHeight, 0f) * weight;
            _eyes.Bob(bob, Mathf.Sin(_stride) * BobRoll * weight);
            Hands.Walk(new Vector3(-bob.x * 0.7f, -bob.y * 0.9f, 0f));

            if (_walked < 1f) return;
            Stand(At.Id);
            Arrived?.Invoke(At);
        }

        private static float Eased(float t) => Mathf.Lerp(t, Smooth01(t), 0.75f);

        private static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        // ── Routes ────────────────────────────────────────────────────────────

        private List<Vector3> Smooth(Spot[] spots)
        {
            var points = new List<Vector3>();
            for (int i = 0; i < spots.Length - 1; i++)
            {
                Spot a = spots[Mathf.Max(0, i - 1)], b = spots[i], c = spots[i + 1], d = spots[Mathf.Min(spots.Length - 1, i + 2)];
                for (int s = 0; s < CurveSteps; s++)
                {
                    float t = s / (float)CurveSteps;
                    points.Add(_place.Terrain.OnGround(new Spot(Curve(a.X, b.X, c.X, d.X, t), Curve(a.Z, b.Z, c.Z, d.Z, t))));
                }
            }
            points.Add(_place.Terrain.OnGround(spots[spots.Length - 1]));
            return points;
        }

        private static float Curve(float a, float b, float c, float d, float t)
            => 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);

        private static float Length(List<Vector3> route)
        {
            float length = 0f;
            for (int i = 1; i < route.Count; i++) length += Vector3.Distance(route[i - 1], route[i]);
            return length;
        }

        private static Vector3 Along(List<Vector3> route, float distance)
        {
            for (int i = 1; i < route.Count; i++)
            {
                float piece = Vector3.Distance(route[i - 1], route[i]);
                if (distance <= piece) return Vector3.Lerp(route[i - 1], route[i], piece > 0f ? distance / piece : 0f);
                distance -= piece;
            }
            return route[route.Count - 1];
        }
    }
}
