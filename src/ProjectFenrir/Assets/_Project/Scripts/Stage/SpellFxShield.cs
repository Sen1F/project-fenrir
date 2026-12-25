using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fenrir.Stage
{
    /// <summary>
    /// The element held in the shape of a round shield before the forearm: plates of molten glass in three
    /// depths with a wolf burnt into them, and a crown of flame. It catches at the fist and spirals
    /// outwards; blows tip and crack its plates and knock some out for a while; let go, it is drawn back
    /// into the fist; beaten, it goes dark and falls to the ground in pieces. The shader moves the plates.
    /// </summary>
    internal sealed class SpellFxShield
    {
        // The rules' guard counts from the press, so most of it is there within a few frames.
        private const float FormSeconds = 0.12f, FormsFrom = 0.22f, LetGoSeconds = 0.15f, BrokenSeconds = 1.35f;
        private const float TornByBlow = 0.42f, MendsPerSecond = 0.55f;
        private const float HeatEasing = 7f;
        private const float WarmSeconds = 0.10f;         // drawn once, unseen, as in SpellFxBodies
        private const float LagSeconds = 0.05f, MostLag = 0.38f, LagEasing = 14f;
        private const float LongAgo = 10f;
        private const float Unculled = 60f;              // pieces fall far from where the shield was

        // Of the plates in each depth, from the one nearest the eye: how many, how far out, half their size.
        private static readonly int[]   Plates  = { 13, 9, 6 };
        private static readonly float[] Outwards = { 0.79f, 0.53f, 0.25f }, Broad = { 0.240f, 0.235f, 0.205f }, Long = { 0.240f, 0.235f, 0.215f };
        private const int   CrownColumns = 72, CrownRows = 7, CrownSheets = 2;
        private const float Chipped = 0.13f;

        private static readonly Vector2[] Shard =
        {
            new Vector2(0f, 1.36f), new Vector2(0.60f, 0.62f), new Vector2(0.98f, -0.10f), new Vector2(0.60f, -0.90f),
            new Vector2(-0.10f, -1.04f), new Vector2(-0.84f, -0.64f), new Vector2(-1.02f, 0.16f), new Vector2(-0.56f, 0.72f),
        };

        private static readonly int Seed = Id("_Seed"), Grow = Id("_Grow"), Gone = Id("_Gone"), Broken = Id("_Broken"), Torn = Id("_Torn"), Hot = Id("_Hot"),
            Hit = Id("_Hit"), Perfect = Id("_Perfect"), Fist = Id("_Fist"), Trail = Id("_Trail"), Ground = Id("_Ground"), Over = Id("_Over"), Marks = Id("_Marks"), Face = Id("_WolfFace"),
            Edge = Id("_EdgeColour"), Body = Id("_BodyColour"), Core = Id("_CoreColour");
        private static int Id(string name) => Shader.PropertyToID(name);

        private readonly MeshRenderer _view, _crown, _pieces;       // whole, the flames behind it, and the last one that broke
        private readonly Material _look, _crownLook, _piecesLook;
        private float _grown, _gone = 1f, _torn, _hot = 1f, _radius = 0.1f, _seed, _warm = WarmSeconds, _broken = LongAgo, _perfect = LongAgo;
        private Vector4 _hit = new Vector4(0f, 0f, LongAgo, 0f);
        private Vector3 _fist, _before, _lag;

        public bool Up { get; private set; }
        public float Grown => Up ? _grown : 0f;
        public Vector3 At => _view.transform.position;
        public float Radius => _radius;

        public SpellFxShield(Transform root, StageMaterials materials, float ground, in SpellColours colours)
        {
            Mesh mesh = materials.Own(BuildPlates()), flames = materials.Own(BuildCrown());
            Texture2D face = materials.Own(WolfDrawing.FromFront());
            (_view, _look)         = Make(root, "Shield", mesh, materials, colours, face, ground);
            (_pieces, _piecesLook) = Make(root, "ShieldPieces", mesh, materials, colours, face, ground);
            (_crown, _crownLook)   = Make(_view.transform, "ShieldCrown", flames, materials, colours, face, ground);
            _crownLook.SetFloat(Over, (float)CompareFunction.Always);
            _crownLook.SetFloat(Marks, (float)StencilOp.Keep);
            _crownLook.renderQueue = _look.renderQueue - 1;
            _look.SetFloat(Gone, 1f);
            _crownLook.SetFloat(Gone, 1f);
            _piecesLook.SetFloat(Broken, LongAgo);
        }

        private static (MeshRenderer, Material) Make(Transform root, string name, Mesh mesh, StageMaterials materials, in SpellColours colours, Texture face, float ground)
        {
            Material look = materials.Make("SpellShield");
            look.SetColor(Edge, colours.Edge);
            look.SetColor(Body, colours.Body);
            look.SetColor(Core, colours.Core);
            look.SetTexture(Face, face);
            look.SetFloat(Ground, ground);
            return (StageParts.Renderer(root, name, mesh, look), look);
        }

        // ── Its mesh ──────────────────────────────────────────────────────────

        private static Mesh BuildPlates()
        {
            var at = new List<Vector3>();
            var plate = new List<Vector4>();
            var shape = new List<Vector2>();
            var triangles = new List<int>();
            var random = new System.Random(7);
            float Any() => (float)random.NextDouble();
            for (int ring = 0; ring < Plates.Length; ring++)
            for (int i = 0; i < Plates[ring]; i++)
            {
                var own = new Vector4((i + 0.30f * (Any() - 0.5f)) / Plates[ring] * 2f * Mathf.PI, Outwards[ring] * (1f + 0.08f * (Any() - 0.5f)), Plates.Length - 1 - ring, Any());
                var half = new Vector2(Broad[ring] * (0.92f + 0.2f * Any()), Long[ring] * (0.90f + 0.25f * Any()));
                int middle = at.Count;
                at.Add(Vector3.zero); plate.Add(own); shape.Add(new Vector2(0f, Any()));
                for (int k = 0; k < Shard.Length; k++)
                {
                    at.Add(Vector2.Scale(Shard[k] + new Vector2(Any() - 0.5f, Any() - 0.5f) * (2f * Chipped), half));
                    plate.Add(own);
                    shape.Add(new Vector2(1f, Any()));
                    triangles.AddRange(new[] { middle, middle + 1 + k, middle + 1 + (k + 1) % Shard.Length });
                }
            }
            return Finish("Shield", at, plate, shape, triangles);
        }

        // Two sheets of flame, one behind the other.
        private static Mesh BuildCrown()
        {
            var at = new List<Vector3>();
            var plate = new List<Vector4>();
            var shape = new List<Vector2>();
            var triangles = new List<int>();
            for (int sheet = CrownSheets - 1; sheet >= 0; sheet--)
            {
                int first = at.Count;
                for (int r = 0; r < CrownRows; r++)
                for (int c = 0; c <= CrownColumns; c++)
                {
                    at.Add(new Vector3(c / (float)CrownColumns, r / (CrownRows - 1f), 0f));
                    plate.Add(new Vector4(0f, 0f, Plates.Length + sheet, 0f));
                    shape.Add(Vector2.zero);
                }
                for (int r = 0; r < CrownRows - 1; r++)
                for (int c = 0; c < CrownColumns; c++)
                {
                    int a = first + r * (CrownColumns + 1) + c, b = a + CrownColumns + 1;
                    triangles.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
                }
            }
            return Finish("ShieldCrown", at, plate, shape, triangles);
        }

        private static Mesh Finish(string name, List<Vector3> at, List<Vector4> plate, List<Vector2> shape, List<int> triangles)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(at);
            mesh.SetUVs(0, plate);
            mesh.SetUVs(1, shape);
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * Unculled);
            mesh.UploadMeshData(true);
            return mesh;
        }

        // ── What happens to it ────────────────────────────────────────────────

        public void Raise()
        {
            if (Up) return;
            Up = true;
            _grown = FormsFrom;
            _gone = _torn = 0f;
            _hit.z = _perfect = LongAgo;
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
        }

        /// <param name="where">On the disc, -1 to 1.</param>
        public void Strike(Vector2 where, float weight, bool perfect)
        {
            if (perfect) { _torn = 0f; _perfect = 0f; return; }
            _hit  = new Vector4(where.x, where.y, 0f, Mathf.Clamp(weight, 0.4f, 1.4f));
            _torn = Mathf.Min(1f, _torn + TornByBlow * weight);
        }

        public void Place(Vector3 at, Quaternion turn, float radius, Vector3 fist)
        {
            _radius = radius;
            _fist   = fist;
            _view.transform.SetPositionAndRotation(at, turn);
            _view.transform.localScale = Vector3.one * radius;
        }

        /// <param name="hot">0 embers, 1 fire, 2 white.</param>
        public void Advance(float seconds, float hot)
        {
            _hot     += (hot - _hot) * (1f - Mathf.Exp(-HeatEasing * seconds));
            _hit.z   += seconds;
            _perfect += seconds;
            _broken  += seconds;
            _torn     = Mathf.Max(0f, _torn - MendsPerSecond * seconds);
            if (Up) _grown = Mathf.Min(1f, _grown + seconds * (1f - FormsFrom) / FormSeconds);
            else    _gone += seconds / LetGoSeconds;
            if (_warm > 0f) { _warm -= seconds; return; }

            _pieces.enabled = _broken < BrokenSeconds;
            if (_pieces.enabled) _piecesLook.SetFloat(Broken, _broken);

            _view.enabled = _crown.enabled = Up || _gone < 1f;
            if (!_view.enabled) return;
            Transform view = _view.transform;
            // The crown stays behind as the arm moves, and swings after it.
            Vector3 speed = _grown < 1f ? Vector3.zero : (view.position - _before) / Mathf.Max(1e-4f, seconds);
            _before = view.position;
            Vector3 lag = Vector3.ClampMagnitude(view.InverseTransformVector(speed) * -LagSeconds, MostLag);
            _lag += (lag - _lag) * (1f - Mathf.Exp(-LagEasing * seconds));
            Tell(_look, view);
            Tell(_crownLook, view);
        }

        private void Tell(Material look, Transform view)
        {
            look.SetFloat(Seed, _seed);
            look.SetFloat(Grow, _grown);
            look.SetFloat(Gone, Up ? 0f : Mathf.Clamp01(_gone));
            look.SetFloat(Torn, _torn);
            look.SetFloat(Hot, _hot);
            look.SetFloat(Perfect, _perfect);
            look.SetVector(Hit, _hit);
            look.SetVector(Fist, view.InverseTransformPoint(_fist));
            look.SetVector(Trail, _lag);
        }
    }
}
