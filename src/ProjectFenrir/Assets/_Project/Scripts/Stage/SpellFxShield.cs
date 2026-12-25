using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The element held in the shape of a round shield before the forearm. It spreads from the hand, loses
    /// pieces to every blow and closes again, throws a ring outwards on a perfect block and goes to pieces
    /// when the guard is beaten.
    /// </summary>
    internal sealed class SpellFxShield
    {
        private const int   Spokes = 48, Rings = 7;
        private const float Dome = 0.24f;                // how far its middle stands out, against its radius
        private const float SpreadRate = 21f, LetGoSeconds = 0.16f, ShatterSeconds = 0.26f;
        private const float ShatterSize = 1.55f, EchoSeconds = 0.24f, EchoSize = 2.1f;
        private const float TornByBlow = 0.42f, MendsPerSecond = 0.55f;
        private const float HeatEasing = 7f;
        private const float WarmSeconds = 0.10f;         // drawn once, unseen, as in SpellFxBodies

        private static readonly int Seed = Shader.PropertyToID("_Seed"), Grow = Shader.PropertyToID("_Grow"), Fade = Shader.PropertyToID("_Fade"),
            Torn = Shader.PropertyToID("_Torn"), Hot = Shader.PropertyToID("_Hot"), Hit = Shader.PropertyToID("_Hit"),
            Edge = Shader.PropertyToID("_EdgeColour"), Body = Shader.PropertyToID("_BodyColour"), Core = Shader.PropertyToID("_CoreColour");

        private readonly MeshRenderer _view, _echo;
        private readonly Material _look, _echoLook;
        private float _grown, _gone = 1f, _goneIn, _torn, _hot = 1f, _radius, _swell, _echoAge = 1f, _seed, _warm = WarmSeconds;
        private Vector4 _hit = new Vector4(0f, 0f, 10f, 0f);

        public bool Up { get; private set; }
        /// <summary>1 as it is raised, more while its rim is torn: how alive its edge should burn.</summary>
        public float Grown => Up ? _grown : 0f;
        public Vector3 At => _view.transform.position;
        public float Radius => _radius;

        public SpellFxShield(Transform root, StageMaterials materials, in SpellColours colours)
        {
            var maker = new MeshMaker();
            maker.Grid(Spokes + 1, Rings, (c, r) => { Vector2 q = On(c, r); return new Vector3(q.x, q.y, Dome * (1f - q.sqrMagnitude)); }, On);
            Mesh mesh = materials.Own(maker.Build("Shield"));
            (_view, _look)     = Make(root, "Shield", mesh, materials, colours);
            (_echo, _echoLook) = Make(root, "ShieldEcho", mesh, materials, colours);
        }

        private static Vector2 On(int spoke, int ring)
        {
            float turn = spoke / (float)Spokes * 2f * Mathf.PI, r = ring / (Rings - 1f);
            return new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * r;
        }

        private static (MeshRenderer, Material) Make(Transform root, string name, Mesh mesh, StageMaterials materials, in SpellColours colours)
        {
            Material look = materials.Make("SpellShield");
            look.SetColor(Edge, colours.Edge);
            look.SetColor(Body, colours.Body);
            look.SetColor(Core, colours.Core);
            look.SetFloat(Fade, 1f);
            return (StageParts.Renderer(root, name, mesh, look), look);
        }

        // ── What happens to it ────────────────────────────────────────────────

        public void Raise()
        {
            if (Up) return;
            Up = true;
            _grown = _gone = _goneIn = _torn = _swell = 0f;
            _seed = Mathf.Repeat(_seed + 0.381966f, 1f);
            _look.SetFloat(Seed, _seed);
            _look.SetFloat(Fade, 0f);
            _view.enabled = true;
        }

        public void LetGo()
        {
            if (Up) _goneIn = LetGoSeconds;
            Up = false;
        }

        public void Shatter()
        {
            if (Up) _goneIn = ShatterSeconds;
            Up    = false;
            _torn = 1f;
            _swell = ShatterSize - 1f;
        }

        /// <param name="where">On the disc, -1 to 1.</param>
        public void Strike(Vector2 where, float weight, bool perfect)
        {
            _hit = new Vector4(where.x, where.y, 0f, Mathf.Clamp(weight, 0.4f, 1.4f));
            if (!perfect) { _torn = Mathf.Min(1f, _torn + TornByBlow * weight); return; }
            _torn = 0f;
            _echoAge = 0f;
            _echo.enabled = true;
            _echoLook.SetFloat(Seed, _seed);
            _echoLook.SetFloat(Hot, Mathf.Max(1f, _hot));
        }

        public void Place(Vector3 at, Quaternion turn, float radius)
        {
            _radius = radius;
            _view.transform.SetPositionAndRotation(at, turn);
        }

        /// <param name="hot">0 embers, 1 fire, 2 white.</param>
        public void Advance(float seconds, float hot)
        {
            _hot   += (hot - _hot) * (1f - Mathf.Exp(-HeatEasing * seconds));
            _hit.z += seconds;
            _torn   = Mathf.Max(0f, _torn - MendsPerSecond * seconds);
            _echoAge += seconds / EchoSeconds;
            if (Up) _grown += (1f - _grown) * (1f - Mathf.Exp(-SpreadRate * seconds));
            else    _gone  += seconds / Mathf.Max(0.01f, _goneIn);
            if (_warm > 0f) { _warm -= seconds; return; }

            _view.enabled = Up || _gone < 1f;
            _echo.enabled = _echoAge < 1f;
            if (_echo.enabled)
            {
                float out0 = 1f - (1f - _echoAge) * (1f - _echoAge);
                _echo.transform.SetPositionAndRotation(_view.transform.position, _view.transform.rotation);
                _echo.transform.localScale = Vector3.one * (_radius * Mathf.Lerp(1f, EchoSize, out0));
                _echoLook.SetFloat(Fade, 0.25f + 0.75f * _echoAge);
            }
            if (!_view.enabled) return;
            _view.transform.localScale = Vector3.one * (_radius * (1f + (Up ? 0f : _swell * Mathf.Sqrt(Mathf.Clamp01(_gone)))));
            _look.SetFloat(Grow, _grown);
            _look.SetFloat(Fade, Up ? 0f : Mathf.Clamp01(_gone));
            _look.SetFloat(Torn, _torn);
            _look.SetFloat(Hot, _hot);
            _look.SetVector(Hit, _hit);
        }
    }
}
