using System.Collections.Generic;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The element held as a wide, shallow pane before the open hand: a burning edge round glass so thin that the
    /// enemy is read through it, and a wolf's head in the way its veins run. It spreads out of the hand; a blow bends its
    /// edge and cracks it; let go, it is drawn back into the hand; beaten, it goes dark and falls in splinters.
    /// The shader moves all of it.
    /// </summary>
    internal sealed class SpellFxShield
    {
        // The rules' guard counts from the press, so most of it is there within a few frames.
        private const float FormSeconds = 0.12f, FormsFrom = 0.22f, LetGoSeconds = 0.10f, BrokenSeconds = 1.35f;
        // Seconds of the rules, not of the picture: a stop must not keep the light in the way of the next warning.
        private const float FlashSeconds = 0.10f;
        private const float OrdinaryWakes = 0.7f;         // how far an ordinary block wakes the wolf
        private const float TornByBlow = 0.42f, MendsPerSecond = 0.55f;
        private const float HeatEasing = 7f;
        private const float WarmSeconds = 0.10f;         // drawn once, unseen, as in SpellFxBodies
        private const float LagSeconds = 0.05f, MostLag = 0.25f, LagEasing = 14f;
        private const float LongAgo = 10f;
        private const float Unculled = 60f;              // pieces fall far from where the shield was
        private const float Deep = 0.10f;                // metres its middle stands before its edge
        // As in the shader: where the bright line of its edge runs, and how an ordinary blow bends it in and towards the player.
        private const float Rim = 0.982f, DentIn = 0.13f, DentBack = 0.7f, DentFades = 9f, DentRings = 20f;
        private const int   Nearing = 4;

        // Rings of splinters round the middle one. All corners lie on the same columns, so whole it has no seams.
        private const int Columns = 96, RowsPerRing = 3;
        private static readonly float[] Rings  = { 0f, 0.30f, 0.62f, 1.10f };     // a little past its edge, so that the light of a blow on it is drawn whole
        private static readonly int[]   Pieces = { 5, 9, 14 };
        private const float RingJitter = 0.05f, SideJitter = 0.5f;
        // The flames stand on the part of the edge that is in view.
        private const int   FlameColumns = 72, FlameRows = 5;
        private const float FlamesFrom = -0.06f, FlamesTo = 0.56f;      // turns

        private static readonly int Seed = Id("_Seed"), Grow = Id("_Grow"), Gone = Id("_Gone"), Broken = Id("_Broken"), Torn = Id("_Torn"), Hot = Id("_Hot"),
            Hit = Id("_Hit"), Flash = Id("_Flash"), Palm = Id("_Palm"), Trail = Id("_Trail"), Ground = Id("_Ground"), Veins = Id("_WolfVeins"), Wakes = Id("_Wakes"),
            Edge = Id("_EdgeColour"), Body = Id("_BodyColour"), Core = Id("_CoreColour");
        private static int Id(string name) => Shader.PropertyToID(name);

        private readonly MeshRenderer _view, _pieces;       // whole, and the last one that broke
        private readonly Material _look, _piecesLook;
        private float _grown, _gone = 1f, _torn, _hot = 1f, _seed, _warm = WarmSeconds, _broken = LongAgo, _left, _wakes;
        private Vector4 _hit = new Vector4(0f, 1f, LongAgo, 0f);
        private bool _perfect;
        private Vector3 _palm, _before, _lag;

        public bool Up { get; private set; }
        public float Grown => Up ? _grown : 0f;
        public Vector3 At => _view.transform.position;
        /// <summary>The middle of the edge that faces a blow from above.</summary>
        public Vector3 Meets => At + ToEdge(Mathf.PI * 0.5f);
        /// <summary>What is left of the light of a perfect block, 1 to 0.</summary>
        public float Flashes => _perfect ? _left : 0f;

        public SpellFxShield(Transform root, StageMaterials materials, float ground, in SpellColours colours)
        {
            Mesh mesh = materials.Own(Build());
            Texture2D veins = materials.Own(WolfDrawing.Veins());
            (_view, _look)         = Make(root, "Shield", mesh, materials, colours, veins, ground);
            (_pieces, _piecesLook) = Make(root, "ShieldPieces", mesh, materials, colours, veins, ground);
            _look.SetFloat(Gone, 1f);
            _piecesLook.SetFloat(Broken, LongAgo);
        }

        private static (MeshRenderer, Material) Make(Transform root, string name, Mesh mesh, StageMaterials materials, in SpellColours colours, Texture veins, float ground)
        {
            Material look = materials.Make("SpellShield");
            look.SetColor(Edge, colours.Edge);
            look.SetColor(Body, colours.Body);
            look.SetColor(Core, colours.Core);
            look.SetTexture(Veins, veins);
            look.SetFloat(Ground, ground);
            return (StageParts.Renderer(root, name, mesh, look), look);
        }

        // ── Its mesh ──────────────────────────────────────────────────────────

        private static Mesh Build()
        {
            var at = new List<Vector3>();
            var cell = new List<Vector3>();
            var lip = new List<Vector2>();
            var triangles = new List<int>();
            var random = new System.Random(7);
            float Any() => (float)random.NextDouble();

            // Where each ring lies at each column. The outermost is the edge itself and stays round.
            float Reach(int ring, int column)
            {
                if (ring == 0 || ring == Rings.Length - 1) return Rings[ring];
                float turn = column / (float)Columns * 2f * Mathf.PI;
                return Rings[ring] + RingJitter * (Mathf.Sin(turn * 3f + ring) + 0.6f * Mathf.Sin(turn * 7f + ring * 2f));
            }
            Vector3 On(float reach, int column)
            {
                float turn = column / (float)Columns * 2f * Mathf.PI;
                return new Vector3(Mathf.Cos(turn) * reach, Mathf.Sin(turn) * reach, 0f);
            }

            for (int ring = 0; ring < Pieces.Length; ring++)
            {
                int count = Pieces[ring];
                var sides = new int[count + 1];
                for (int k = 0; k < count; k++) sides[k] = Mathf.RoundToInt((k + SideJitter * (Any() - 0.5f)) * Columns / count);
                sides[count] = sides[0] + Columns;
                for (int k = 0; k < count; k++)
                {
                    int from = sides[k], to = sides[k + 1], middle = (from + to) / 2, first = at.Count;
                    Vector3 centre = On((Reach(ring, middle) + Reach(ring + 1, middle)) * 0.5f, middle);
                    centre.z = Any();
                    for (int r = 0; r < RowsPerRing; r++)
                    for (int c = from; c <= to; c++)
                    {
                        float share = r / (RowsPerRing - 1f);
                        at.Add(On(Mathf.Lerp(Reach(ring, c), Reach(ring + 1, c), share), c));
                        cell.Add(centre);
                        lip.Add(new Vector2((c - from) / (float)(to - from) * 2f - 1f, share * 2f - 1f));
                    }
                    Weave(triangles, first, to - from + 1, RowsPerRing);
                }
            }

            int flames = at.Count;
            for (int r = 0; r < FlameRows; r++)
            for (int c = 0; c < FlameColumns; c++)
            {
                at.Add(new Vector3(Mathf.Lerp(FlamesFrom, FlamesTo, c / (FlameColumns - 1f)), r / (FlameRows - 1f), 1f));
                cell.Add(Vector3.zero);
                lip.Add(Vector2.zero);
            }
            Weave(triangles, flames, FlameColumns, FlameRows);

            var mesh = new Mesh { name = "Shield" };
            mesh.SetVertices(at);
            mesh.SetUVs(0, cell);
            mesh.SetUVs(1, lip);
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * Unculled);
            mesh.UploadMeshData(true);
            return mesh;
        }

        private static void Weave(List<int> triangles, int first, int columns, int rows)
        {
            for (int r = 0; r < rows - 1; r++)
            for (int c = 0; c < columns - 1; c++)
            {
                int a = first + r * columns + c, b = a + columns;
                triangles.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
            }
        }

        // ── What happens to it ────────────────────────────────────────────────

        public void Raise()
        {
            if (Up) return;
            Up = true;
            _grown = FormsFrom;
            _gone = _torn = _left = 0f;
            _hit.z = LongAgo;
            _lag = Vector3.zero;
            _seed = Mathf.Repeat(_seed + 0.381966f, 1f);
        }

        public void LetGo() => Up = false;

        public void Shatter()
        {
            if (!Up) return;
            Up = false;
            _gone = 1f;
            _broken = 0f;
            _pieces.transform.SetPositionAndRotation(_view.transform.position, _view.transform.rotation);
            _pieces.transform.localScale = _view.transform.localScale;
            _piecesLook.SetFloat(Seed, _seed);
            _piecesLook.SetFloat(Hot, _hot);
            _piecesLook.SetVector(Hit, _hit);
            _piecesLook.SetVector(Palm, _palm);
        }

        /// <summary>Its edge as an eye that looks straight at it sees it.</summary>
        /// <param name="dent">How far it is bent in: 0 not at all, 1 by an ordinary blow at its height.</param>
        public Oval EdgeSeen(Transform eye, float dent)
        {
            Vector3 at = eye.InverseTransformPoint(At), size = _view.transform.localScale;
            float ahead = at.z + (1f - Rim * Rim - DentBack * dent) * Deep, half = Rim * (1f - DentIn * dent) / ahead;
            return new Oval(new Vector2(at.x, at.y) / ahead, new Vector2(Mathf.Abs(size.x), size.y) * half);
        }

        /// <summary>How far an ordinary blow of this weight bends it, as it lands.</summary>
        public static float Dent(float weight) => Mathf.Clamp(weight, 0.4f, 1.4f);

        /// <param name="place">Where in the picture the blow meets it: the light is drawn there, however far the pane gives.</param>
        public void Strike(Transform eye, Vector2 place, float weight, bool perfect)
        {
            float dent = perfect ? 0f : Dent(weight);
            Vector3 at = eye.InverseTransformPoint(At), size = _view.transform.localScale;
            Vector2 on = Vector2.zero;
            for (int i = 0; i < Nearing; i++)
            {
                float ahead = at.z + (1f - on.sqrMagnitude - DentBack * dent) * Deep;
                on = new Vector2((place.x * ahead - at.x) / size.x, (place.y * ahead - at.y) / size.y) / (1f - DentIn * dent);
                on = Vector2.ClampMagnitude(on, 1f);
            }
            _hit = new Vector4(on.x, on.y, perfect ? LongAgo : 0f, dent);
            _perfect = perfect;
            _left    = 1f;
            _wakes   = perfect ? 1f : OrdinaryWakes * Mathf.Clamp01(weight);
            if (perfect) _torn = 0f;
            else _torn = Mathf.Min(1f, _torn + TornByBlow * weight);
            Lit();     // this frame has not been drawn yet
        }

        /// <summary>Where the light of the last blow on it is drawn, in the world.</summary>
        public Vector3 StruckAt
        {
            get
            {
                float near = Mathf.Exp(-_hit.z * DentFades) * Mathf.Cos(_hit.z * DentRings) * _hit.w;
                Vector2 on = _hit;
                return _view.transform.TransformPoint(on.x * (1f - DentIn * near), on.y * (1f - DentIn * near), 1f - on.sqrMagnitude - near * DentBack);
            }
        }

        /// <summary>Off its middle to its edge, in the world.</summary>
        /// <param name="turn">Radians as the player sees it: 0 to the right, then upwards.</param>
        public Vector3 ToEdge(float turn) => _view.transform.rotation * new Vector3(Mathf.Cos(turn) * Mathf.Abs(_view.transform.localScale.x), Mathf.Sin(turn) * _view.transform.localScale.y, 0f);

        /// <param name="half">Half its width and height, metres. A width below 0 mirrors it, for the other hand.</param>
        public void Place(Vector3 at, Quaternion turn, Vector2 half, Vector3 palm)
        {
            _view.transform.SetPositionAndRotation(at, turn);
            _view.transform.localScale = new Vector3(half.x, half.y, Deep);
            _palm = _view.transform.InverseTransformPoint(palm);
        }

        /// <param name="rules">Seconds of the rules, which go on through a stop.</param>
        /// <param name="hot">0 embers, 1 fire, 2 white.</param>
        public void Advance(float seconds, float rules, float hot)
        {
            _hot    += (hot - _hot) * (1f - Mathf.Exp(-HeatEasing * seconds));
            _hit.z  += seconds;
            _broken += seconds;
            _left    = Mathf.Max(0f, _left - rules / FlashSeconds);
            _torn    = Mathf.Max(0f, _torn - MendsPerSecond * seconds);
            if (Up) _grown = Mathf.Min(1f, _grown + seconds * (1f - FormsFrom) / FormSeconds);
            else    _gone += seconds / LetGoSeconds;
            if (_warm > 0f) { _warm -= seconds; return; }

            _pieces.enabled = _broken < BrokenSeconds;
            if (_pieces.enabled) _piecesLook.SetFloat(Broken, _broken);

            _view.enabled = Up || _gone < 1f;
            if (!_view.enabled) return;
            Transform view = _view.transform;
            // The flames stay behind as the arm moves, and swing after it.
            Vector3 speed = _grown < 1f ? Vector3.zero : (view.position - _before) / Mathf.Max(1e-4f, seconds);
            _before = view.position;
            Vector3 lag = Vector3.ClampMagnitude(view.InverseTransformVector(speed) * -LagSeconds, MostLag);
            _lag += (lag - _lag) * (1f - Mathf.Exp(-LagEasing * seconds));
            _look.SetFloat(Seed, _seed);
            _look.SetFloat(Grow, _grown);
            _look.SetFloat(Gone, Up ? 0f : Mathf.Clamp01(_gone));
            _look.SetFloat(Hot, _hot);
            _look.SetVector(Palm, _palm);
            _look.SetVector(Trail, _lag);
            Lit();
        }

        private void Lit()
        {
            _look.SetFloat(Torn, _torn);
            _look.SetFloat(Flash, Flashes);
            _look.SetFloat(Wakes, _wakes * _left * _left);
            _look.SetVector(Hit, _hit);
        }
    }
}
