using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>The marks the player's casts leave: up to four small fires burning on the enemy's chest.</summary>
    public sealed class EnemyMarks : MonoBehaviour
    {
        public const int Most = 4;

        private static readonly Vector2[] Places = { new Vector2(-0.10f, 0.06f), new Vector2(0.11f, 0.10f), new Vector2(0.04f, -0.09f), new Vector2(-0.13f, -0.15f) };
        private const float Proud = 0.24f;                 // metres in front of the chest's middle
        private const float FlameWide = 0.085f, FlameTall = 0.17f, FlameStrength = 1.5f;
        private const float GlowSize = 0.20f, GlowStrength = 0.8f;
        private const float LightsIn = 0.10f, DiesIn = 0.22f, FlaresTo = 1.9f;

        private readonly Transform[] _views = new Transform[Most];
        private readonly Material[] _flames = new Material[Most], _glows = new Material[Most];
        private readonly float[] _burning = new float[Most], _flare = new float[Most];
        private int _lit;

        public static EnemyMarks Create(Transform host, StageMaterials materials, Mesh flame, Mesh disc, Color accent)
        {
            var root = new GameObject("Marks");
            root.transform.SetParent(host, false);
            var marks = root.AddComponent<EnemyMarks>();
            for (int i = 0; i < Most; i++)
            {
                Transform view = new GameObject("Mark").transform;
                view.SetParent(root.transform, false);
                marks._views[i]  = view;
                marks._flames[i] = materials.Glow(StageMaterials.GlowShape.Flame, accent, 0f, i * 0.31f);
                marks._glows[i]  = materials.Glow(StageMaterials.GlowShape.Disc, accent, 0f);
                Transform burning = StageParts.Renderer(view, "Flame", flame, marks._flames[i]).transform;
                burning.localPosition = new Vector3(0f, -0.03f, 0f);
                burning.localScale    = new Vector3(FlameWide, FlameTall, 1f);
                StageParts.Renderer(view, "Glow", disc, marks._glows[i]).transform.localScale = Vector3.one * GlowSize;
                view.gameObject.SetActive(false);
            }
            return marks;
        }

        public void Show(int marks)
        {
            for (int i = _lit; i < Mathf.Min(marks, Most); i++) _flare[i] = FlaresTo;
            _lit = Mathf.Clamp(marks, 0, Most);
        }

        public void Advance(float seconds, Transform chest, Transform eye)
        {
            Vector3 towards = Vector3.ProjectOnPlane(eye.position - chest.position, Vector3.up).normalized;
            Vector3 across  = Vector3.Cross(Vector3.up, towards);
            for (int i = 0; i < Most; i++)
            {
                bool lit = i < _lit;
                _burning[i] = Mathf.MoveTowards(_burning[i], lit ? 1f : 0f, seconds / (lit ? LightsIn : DiesIn));
                _flare[i]   = Mathf.MoveTowards(_flare[i], 1f, seconds * 3f);
                bool seen = _burning[i] > 0f;
                if (_views[i].gameObject.activeSelf != seen) _views[i].gameObject.SetActive(seen);
                if (!seen) continue;
                // They sit on the body and go where it goes, but stand upright and face the player.
                _views[i].position = chest.position + towards * Proud + across * Places[i].x + Vector3.up * Places[i].y;
                _views[i].rotation = eye.rotation;
                _views[i].localScale = Vector3.one * (_burning[i] * _flare[i]);
                _flames[i].SetFloat(StageMaterials.Id.Strength, FlameStrength * _burning[i]);
                _glows[i].SetFloat(StageMaterials.Id.Strength, GlowStrength * _burning[i] * _flare[i]);
            }
        }
    }
}
