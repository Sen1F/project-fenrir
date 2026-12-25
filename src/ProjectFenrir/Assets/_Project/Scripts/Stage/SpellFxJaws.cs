using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>The wolf leaves the shield on a perfect block: a head of fire that leaps at the enemy, snaps its jaws and is gone.</summary>
    internal sealed class SpellFxJaws
    {
        private const float Seconds = 0.30f, WarmSeconds = 0.10f;
        private const float SmallAt = 0.15f, LargeAt = 0.40f;        // half its length, metres
        private const float OpensBy = 0.24f, ShutsFrom = 0.62f, ShutBy = 0.76f, FadesFrom = 0.68f;    // shares of its time
        private const float WideOpen = 0.80f;                        // radians
        private const float TurnedAway = 24f, MostRise = 26f;        // degrees
        private const int   Columns = 14, Rows = 12;
        private const float Swell = 0.20f;                           // how far its middle bulges towards the eye

        private static readonly int Edge = Id("_EdgeColour"), Body = Id("_BodyColour"), Core = Id("_CoreColour"), Head = Id("_WolfHead"),
            Open = Id("_Open"), Fade = Id("_Fade"), White = Id("_White");
        private static int Id(string name) => Shader.PropertyToID(name);

        private readonly MeshRenderer _view;
        private readonly Material _look;
        private Vector3 _from, _to;
        private float _age = 1f, _warm = WarmSeconds, _white, _side = 1f;

        public SpellFxJaws(Transform root, StageMaterials materials, in SpellColours colours)
        {
            var maker = new MeshMaker();
            Vector2 On(int c, int r) => WolfDrawing.HeadFrom + Vector2.Scale(WolfDrawing.HeadSpan, new Vector2(c / (Columns - 1f), r / (Rows - 1f)));
            maker.Grid(Columns, Rows, (c, r) => { Vector2 p = On(c, r); return new Vector3(p.x, p.y, -Swell * Mathf.Exp(-(p - new Vector2(-0.15f, 0.05f)).sqrMagnitude * 3f)); }, On);
            _look = materials.Make("SpellJaws");
            _look.SetColor(Edge, colours.Edge);
            _look.SetColor(Body, colours.Body);
            _look.SetColor(Core, colours.Core);
            _look.SetTexture(Head, materials.Own(WolfDrawing.FromTheSide()));
            _look.SetFloat(Fade, 1f);
            _view = StageParts.Renderer(root, "ShieldJaws", materials.Own(maker.Build("ShieldJaws")), _look);
        }

        public void Leap(Vector3 from, Vector3 to, float hot, Transform eye)
        {
            _from  = from;
            _to    = to;
            _age   = 0f;
            _side  = Vector3.Dot(to - from, eye.right) < 0f ? -1f : 1f;
            _white = Mathf.Clamp01(hot - 1f);
        }

        public void Advance(float seconds, Transform eye)
        {
            _age += seconds / Seconds;
            if (_warm > 0f) { _warm -= seconds; return; }
            _view.enabled = _age < 1f;
            if (!_view.enabled) return;
            float out0 = 1f - (1f - _age) * (1f - _age) * (1f - _age);
            Vector3 way = eye.InverseTransformDirection(_to - _from);
            float rise = Mathf.Clamp(Mathf.Atan2(way.y, Mathf.Abs(way.x)) * Mathf.Rad2Deg, 0f, MostRise);
            Transform view = _view.transform;
            view.SetPositionAndRotation(Vector3.Lerp(_from, _to, out0), eye.rotation * Quaternion.Euler(0f, -TurnedAway * _side, rise * _side));
            float size = Mathf.Lerp(SmallAt, LargeAt, out0);
            view.localScale = new Vector3(size * _side, size, size);
            float open = _age < ShutsFrom ? Mathf.SmoothStep(0.15f, 1f, _age / OpensBy) : 1f - Mathf.Clamp01((_age - ShutsFrom) / (ShutBy - ShutsFrom));
            _look.SetFloat(Open, open * WideOpen);
            _look.SetFloat(Fade, Mathf.Clamp01((_age - FadesFrom) / (1f - FadesFrom)));
            _look.SetFloat(White, _white);
        }
    }
}
