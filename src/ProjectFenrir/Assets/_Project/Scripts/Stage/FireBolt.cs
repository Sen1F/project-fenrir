using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>Something burning on its way from one fighter to the other: there exactly when it was said to be.</summary>
    public sealed class FireBolt : MonoBehaviour
    {
        private const float CoreSize = 0.15f, GlowSize = 0.52f;
        private const float CoreStrength = 2.6f, GlowStrength = 0.85f, TrailStrength = 2.0f;
        private const float TrailHalf = 0.05f;
        private const float Bow = 0.55f;             // metres a shaped cast swings out to its side on the way
        private const float FlameWide = 0.42f, FlameTall = 0.62f, FlameStrength = 2.0f, FlameSinks = 0.10f;     // about a hand that holds it
        private static readonly Color Hot = new Color(1f, 0.86f, 0.55f);

        private Transform _body;
        private GameObject _flame;
        private BladeTrail _trail;
        private Vector3 _from, _to, _bow;
        private float _age, _flight;

        public bool Flying { get; private set; }
        /// <summary>Seconds until it is there; below nothing once it has been.</summary>
        public float Left => _flight - _age;

        /// <param name="flame">For one that is seen burning in the hand before it is thrown.</param>
        public static FireBolt Create(Transform host, StageMaterials materials, Mesh disc, Color accent, Mesh flame = null)
        {
            var root = new GameObject("FireBolt");
            root.transform.SetParent(host, false);
            var bolt = root.AddComponent<FireBolt>();
            bolt._body = new GameObject("Body").transform;
            bolt._body.SetParent(root.transform, false);
            Transform Marker(float y)
            {
                Transform marker = new GameObject("Marker").transform;
                marker.SetParent(bolt._body, false);
                marker.localPosition = new Vector3(0f, y, 0f);
                return marker;
            }
            void Light(string label, Color colour, float size, float strength)
                => StageParts.Renderer(bolt._body, label, disc, materials.Glow(StageMaterials.GlowShape.Disc, colour, strength)).transform.localScale = Vector3.one * size;
            Light("Glow", accent, GlowSize, GlowStrength);
            Light("Core", Hot, CoreSize, CoreStrength);
            if (flame != null)
            {
                Transform held = StageParts.Renderer(bolt._body, "Flame", flame, materials.Glow(StageMaterials.GlowShape.Flame, accent, FlameStrength)).transform;
                held.localScale    = new Vector3(FlameWide, FlameTall, 1f);
                held.localPosition = Vector3.down * FlameSinks;
                bolt._flame = held.gameObject;
            }
            bolt._trail = BladeTrail.Create(root.transform, Marker(-TrailHalf), Marker(TrailHalf),
                                            materials.Glow(StageMaterials.GlowShape.Trail, Color.Lerp(accent, Hot, 0.35f), TrailStrength));
            bolt._body.gameObject.SetActive(false);
            return bolt;
        }

        /// <summary>It burns in a hand, not thrown yet.</summary>
        public void Carry(Vector3 at, float size, Transform eye)
        {
            Flying = false;
            _body.localScale = Vector3.one * size;
            _body.SetPositionAndRotation(at, Quaternion.Euler(0f, eye.eulerAngles.y, 0f));
            _body.gameObject.SetActive(true);
            if (_flame != null) _flame.SetActive(true);
        }

        /// <param name="way">The side it swings out to on its way, no longer than 1.</param>
        /// <param name="flight">Seconds until it is there.</param>
        public void Throw(Vector3 from, Vector3 to, Vector3 way, float size, float flight)
        {
            (_from, _to, _bow) = (from, to, way * Bow);
            _flight = Mathf.Max(flight, 0.01f);
            _age    = 0f;
            Flying  = true;
            _trail.Forget();
            _body.localScale = Vector3.one * size;
            _body.position   = from;
            if (_flame != null) _flame.SetActive(false);
            _body.gameObject.SetActive(true);
        }

        public void Forget()
        {
            Flying = false;
            _body.gameObject.SetActive(false);
            _trail.Forget();
        }

        public void Advance(float seconds, Transform eye)
        {
            _age += seconds;
            if (Flying)
            {
                float t = Mathf.Min(1f, _age / _flight);
                _body.SetPositionAndRotation(Vector3.Lerp(_from, _to, t) + _bow * Mathf.Sin(t * Mathf.PI), eye.rotation);
                if (t >= 1f)
                {
                    Flying = false;
                    _body.gameObject.SetActive(false);
                }
            }
            _trail.Advance(seconds, Flying ? 1f : 0f);
        }
    }
}
