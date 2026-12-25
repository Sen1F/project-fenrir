using System.Collections.Generic;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The light a blade leaves behind it. Remembers where the blade was and stretches a ribbon over
    /// those places, curved between them so a fast cut stays a clean arc at any frame rate.
    /// </summary>
    public sealed class BladeTrail : MonoBehaviour
    {
        private const float Life       = 0.17f;    // seconds of the past that stay visible
        private const int   Between    = 5;        // extra strips between two remembered places
        private const int   MostPlaces = 24;

        private struct Place { public Vector3 Base, Tip; public float Age, Power; }

        private readonly List<Place> _places = new();
        private readonly List<Vector3> _positions = new();
        private readonly List<Vector2> _uvs = new();
        private readonly List<Color> _colours = new();
        private readonly List<int> _triangles = new();
        private Transform _base, _tip;
        private Mesh _mesh;
        private MeshRenderer _renderer;

        /// <param name="space">The trail is remembered in this space: the world for the enemy, the camera for the player.</param>
        public static BladeTrail Create(Transform space, Transform bladeBase, Transform bladeTip, Material material)
        {
            var mesh = new Mesh { name = "Trail" };
            mesh.MarkDynamic();
            MeshRenderer renderer = StageParts.Renderer(space, "Trail", mesh, material);
            var trail = renderer.gameObject.AddComponent<BladeTrail>();
            trail._renderer = renderer;
            trail._mesh = mesh;
            trail._base = bladeBase;
            trail._tip  = bladeTip;
            return trail;
        }

        /// <param name="power">How brightly the blade marks the air right now, 0 for not at all.</param>
        public void Advance(float seconds, float power)
        {
            for (int i = _places.Count - 1; i >= 0; i--)
            {
                Place place = _places[i];
                place.Age += seconds;
                if (place.Age > Life) _places.RemoveAt(i);
                else _places[i] = place;
            }
            if (seconds > 0f)
            {
                _places.Add(new Place { Base = transform.InverseTransformPoint(_base.position), Tip = transform.InverseTransformPoint(_tip.position), Power = power });
                if (_places.Count > MostPlaces) _places.RemoveAt(0);
            }
            Draw();
        }

        private void Draw()
        {
            bool any = false;
            foreach (Place place in _places) any |= place.Power > 0f;
            _renderer.enabled = any && _places.Count > 1;
            if (!_renderer.enabled) return;

            _positions.Clear();
            _uvs.Clear();
            _colours.Clear();
            _triangles.Clear();
            for (int i = 0; i < _places.Count - 1; i++)
            {
                Place a = _places[Mathf.Max(0, i - 1)], b = _places[i], c = _places[i + 1], d = _places[Mathf.Min(_places.Count - 1, i + 2)];
                int steps = i == _places.Count - 2 ? Between + 1 : Between;
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)Between;
                    float young = 1f - Mathf.Lerp(b.Age, c.Age, t) / Life;
                    var colour = new Color(1f, 1f, 1f, Mathf.Lerp(b.Power, c.Power, t));
                    Strip(Curve(a.Base, b.Base, c.Base, d.Base, t), Curve(a.Tip, b.Tip, c.Tip, d.Tip, t), Mathf.Clamp01(young), colour);
                }
            }
            _mesh.Clear();
            _mesh.SetVertices(_positions);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetColors(_colours);
            _mesh.SetTriangles(_triangles, 0);
        }

        private void Strip(Vector3 low, Vector3 high, float young, Color colour)
        {
            int v = _positions.Count;
            _positions.Add(low);
            _positions.Add(high);
            _uvs.Add(new Vector2(young, 0f));
            _uvs.Add(new Vector2(young, 1f));
            _colours.Add(colour);
            _colours.Add(colour);
            if (v == 0) return;
            _triangles.Add(v - 2); _triangles.Add(v - 1); _triangles.Add(v + 1);
            _triangles.Add(v - 2); _triangles.Add(v + 1); _triangles.Add(v);
        }

        private static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
            => 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));

        public void Forget() => _places.Clear();

        private void OnDestroy() => Destroy(_mesh);
    }
}
