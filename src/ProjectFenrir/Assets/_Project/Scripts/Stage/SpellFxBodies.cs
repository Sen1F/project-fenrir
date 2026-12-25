using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>The large shapes a cast can take, as numbered in SpellBody.shader.</summary>
    internal enum BodyShape { Orb = 0, Crescent = 1, Ward = 2, Jet = 3, GroundRing = 4, Claws = 5 }

    /// <summary>The colours of an element, from its cold edge to its bright heart.</summary>
    internal struct SpellColours { public Color Edge, Body, Core, Smoke, Light; }

    /// <summary>
    /// The large shapes a cast is built round, made once and used in turn. One that is let go comes apart
    /// by itself and then hides, so only what is seen is drawn.
    /// </summary>
    internal sealed class SpellFxBodies
    {
        private const int Orbs = 4, Crescents = 4, Wards = 2, Jets = 5, Rings = 1, ClawSets = 2;
        private const float Unculled = 100f;
        // Each shape is drawn once, faded out, as the fight is built: the graphics card prepares what it has
        // never drawn at first sight, and that must not happen in the middle of a cast.
        private const float WarmSeconds = 0.10f;
        private const int OrbColumns = 24, OrbRows = 14, FanColumns = 28, FanRows = 6, JetColumns = 20;

        private static class Id
        {
            public static readonly int Shape = Shader.PropertyToID("_Shape"), Point = Shader.PropertyToID("_Point"), Seed = Shader.PropertyToID("_Seed"), Grow = Shader.PropertyToID("_Grow"),
                Fade = Shader.PropertyToID("_Fade"), Power = Shader.PropertyToID("_Power"), From = Shader.PropertyToID("_From"), To = Shader.PropertyToID("_To"),
                Hit = Shader.PropertyToID("_Hit"), Edge = Shader.PropertyToID("_EdgeColour"), Body = Shader.PropertyToID("_BodyColour"), Core = Shader.PropertyToID("_CoreColour");
        }

        private struct Body
        {
            public BodyShape Shape;
            public MeshRenderer View;
            public Transform At;
            public Material Look;
            public bool Used;
            public float Fade, FadeSeconds;     // it comes apart over FadeSeconds, once that is above 0
            public Vector3 Drift;
        }

        private readonly Body[] _bodies = new Body[Orbs + Crescents + Wards + Jets + Rings + ClawSets];
        private int _filled;
        private float _seed, _warm = WarmSeconds;

        public SpellFxBodies(Transform root, StageMaterials materials, SpellColours colours)
        {
            Mesh pane = Sheet(materials, "Pane", 2, 2, (x, y) => new Vector3(x * 2f - 1f, y * 2f - 1f, 0f), 0f);
            Add(BodyShape.Orb, Orb(materials), Orbs, root, materials, colours);
            Add(BodyShape.Crescent, Sheet(materials, "Fan", FanColumns, FanRows, (x, y) => new Vector3(x, y, 0f), 0f), Crescents, root, materials, colours);
            Add(BodyShape.Ward, pane, Wards, root, materials, colours);
            Add(BodyShape.Jet, Sheet(materials, "Jet", JetColumns, 2, (x, y) => new Vector3(x, y, 0f), -1f), Jets, root, materials, colours);
            Add(BodyShape.GroundRing, Sheet(materials, "Ring", 2, 2, (x, y) => new Vector3(x * 2f - 1f, 0f, y * 2f - 1f), 0f), Rings, root, materials, colours);
            Add(BodyShape.Claws, Claws(materials), ClawSets, root, materials, colours);
        }

        private void Add(BodyShape shape, Mesh mesh, int count, Transform root, StageMaterials materials, SpellColours colours)
        {
            for (int i = 0; i < count; i++)
            {
                Material look = materials.Make("SpellBody");
                look.SetFloat(Id.Shape, (float)shape);
                look.SetColor(Id.Edge, colours.Edge);
                look.SetColor(Id.Body, colours.Body);
                look.SetColor(Id.Core, colours.Core);
                MeshRenderer view = StageParts.Renderer(root, shape.ToString(), mesh, look);
                look.SetFloat(Id.Fade, 1f);
                look.SetFloat(Id.Power, 0f);
                view.localBounds = new Bounds(Vector3.zero, Vector3.one * Unculled);
                _bodies[_filled++] = new Body { Shape = shape, View = view, At = view.transform, Look = look };
            }
        }

        // ── Using one ─────────────────────────────────────────────────────────

        /// <summary>A free shape of this kind, or the one nearest its end.</summary>
        public int Take(BodyShape shape)
        {
            int best = -1;
            for (int i = 0; i < _bodies.Length; i++)
            {
                if (_bodies[i].Shape != shape) continue;
                if (!_bodies[i].Used) { best = i; break; }
                if (best < 0 || _bodies[i].Fade > _bodies[best].Fade) best = i;
            }
            ref Body b = ref _bodies[best];
            b.Used  = true;
            b.Fade  = b.FadeSeconds = 0f;
            b.Drift = Vector3.zero;
            b.View.enabled = true;
            _seed = Mathf.Repeat(_seed + 0.381966f, 1f);
            b.Look.SetFloat(Id.Seed, _seed);
            b.Look.SetFloat(Id.Fade, 0f);
            b.Look.SetFloat(Id.Grow, 1f);
            b.Look.SetFloat(Id.Power, 1f);
            b.Look.SetFloat(Id.Point, 0f);
            b.Look.SetVector(Id.Hit, new Vector4(0f, 0f, 10f, 0f));
            return best;
        }

        public void Place(int body, Vector3 at, Quaternion turn, Vector3 size)
        {
            Transform t = _bodies[body].At;
            t.SetPositionAndRotation(at, turn);
            t.localScale = size;
        }

        public void Grow(int body, float grow)   => _bodies[body].Look.SetFloat(Id.Grow, Mathf.Clamp01(grow));
        public void Power(int body, float power) => _bodies[body].Look.SetFloat(Id.Power, power);
        /// <summary>1 makes a stream a straight spear that ends in a point.</summary>
        public void Point(int body, float point) => _bodies[body].Look.SetFloat(Id.Point, point);
        public void Fade(int body, float fade)   => _bodies[body].Look.SetFloat(Id.Fade, Mathf.Clamp01(fade));
        public void Struck(int body, Vector2 where, float age, float weight) => _bodies[body].Look.SetVector(Id.Hit, new Vector4(where.x, where.y, age, weight));

        public void Span(int body, Vector3 from, float fromWidth, Vector3 to, float toWidth)
        {
            _bodies[body].Look.SetVector(Id.From, new Vector4(from.x, from.y, from.z, fromWidth));
            _bodies[body].Look.SetVector(Id.To, new Vector4(to.x, to.y, to.z, toWidth));
        }

        /// <summary>Lets it come apart, still drifting this way.</summary>
        public void LetGo(int body, float seconds, Vector3 drift = default)
        {
            _bodies[body].FadeSeconds = Mathf.Max(0.01f, seconds);
            _bodies[body].Drift = drift;
        }

        public void Hide(int body)
        {
            _bodies[body].Used = false;
            _bodies[body].View.enabled = false;
        }

        public void Advance(float seconds)
        {
            if (_warm > 0f && (_warm -= seconds) <= 0f)
                foreach (Body b in _bodies) if (!b.Used) b.View.enabled = false;
            for (int i = 0; i < _bodies.Length; i++)
            {
                ref Body b = ref _bodies[i];
                if (!b.Used || b.FadeSeconds <= 0f) continue;
                b.Fade += seconds / b.FadeSeconds;
                b.At.position += b.Drift * seconds;
                if (b.Fade >= 1f) Hide(i);
                else b.Look.SetFloat(Id.Fade, b.Fade);
            }
        }

        // ── Meshes ────────────────────────────────────────────────────────────

        private static Mesh Orb(StageMaterials materials)
        {
            var maker = new MeshMaker();
            maker.Grid(OrbColumns + 1, OrbRows + 1, (c, r) =>
            {
                float turn = c / (float)OrbColumns * 2f * Mathf.PI, rise = (r / (float)OrbRows - 0.5f) * Mathf.PI;
                return new Vector3(Mathf.Cos(turn) * Mathf.Cos(rise), Mathf.Sin(rise), Mathf.Sin(turn) * Mathf.Cos(rise)) * 0.5f;
            }, (c, r) => new Vector2(c / (float)OrbColumns, r / (float)OrbRows));
            return materials.Own(maker.Build("Orb"));
        }

        // Three strips in one: x runs along the claw, y says which one it is.
        private static Mesh Claws(StageMaterials materials)
        {
            var maker = new MeshMaker();
            for (int claw = -1; claw <= 1; claw++)
            {
                int which = claw;
                maker.Grid(JetColumns, 2, (c, r) => new Vector3(c / (JetColumns - 1f), which, 0f), (c, r) => new Vector2(c / (JetColumns - 1f), r * 2f - 1f));
            }
            return materials.Own(maker.Build("Claws"));
        }

        private static Mesh Sheet(StageMaterials materials, string name, int columns, int rows, System.Func<float, float, Vector3> at, float lowest)
        {
            var maker = new MeshMaker();
            maker.Grid(columns, rows, (c, r) => at(c / (columns - 1f), r / (rows - 1f)),
                       (c, r) => new Vector2(c / (columns - 1f), Mathf.Lerp(lowest, 1f, r / (rows - 1f))));
            return materials.Own(maker.Build(name));
        }
    }
}
