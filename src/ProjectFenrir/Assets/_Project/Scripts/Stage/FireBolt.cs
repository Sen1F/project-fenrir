using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// Fire on its way from one fighter to the other. What it does waits until it is there, in the order
    /// it was asked for; with nothing in the air everything happens at once.
    /// </summary>
    public sealed class FireBolt : MonoBehaviour
    {
        /// <summary>Seconds from the hand to the enemy: long enough to be seen, too short to be out of step with the rules.</summary>
        public const float Flight = 0.09f;

        private const float PastSeconds = 0.22f;     // a bolt that meets nothing flies on this long
        private const float CoreSize = 0.17f, GlowSize = 0.60f, GreatSize = 1.9f;
        private const float CoreStrength = 2.6f, GlowStrength = 0.9f, TrailStrength = 2.2f;
        private const float TrailHalf = 0.055f;
        private const float Bow = 0.55f;             // metres a shaped cast swings out to its side on the way
        private static readonly Color Hot = new Color(1f, 0.86f, 0.55f);

        private readonly List<Action> _onLanding = new();
        private Transform _body;
        private BladeTrail _trail;
        private Vector3 _from, _to, _bow;
        private float _age, _flight = Flight;
        private bool _flying, _past;

        public static FireBolt Create(Transform host, StageMaterials materials, Color accent)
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

            var disc = new MeshMaker();
            disc.Grid(2, 2, (c, r) => new Vector3(c - 0.5f, r - 0.5f, 0f), (c, r) => new Vector2(c, r));
            Mesh mesh = materials.Own(disc.Build("Bolt"));
            void Light(string label, Color colour, float size, float strength)
                => StageParts.Renderer(bolt._body, label, mesh, materials.Glow(StageMaterials.GlowShape.Disc, colour, strength)).transform.localScale = Vector3.one * size;
            Light("Glow", accent, GlowSize, GlowStrength);
            Light("Core", Hot, CoreSize, CoreStrength);
            bolt._trail = BladeTrail.Create(root.transform, Marker(-TrailHalf), Marker(TrailHalf),
                                            materials.Glow(StageMaterials.GlowShape.Trail, Color.Lerp(accent, Hot, 0.35f), TrailStrength));
            bolt._body.gameObject.SetActive(false);
            return bolt;
        }

        /// <param name="way">The side it swings out to on its way.</param>
        /// <param name="flight">Seconds until it is there.</param>
        public void Throw(Vector3 from, Vector3 to, Vector3 way, bool great, float flight = Flight)
        {
            Land();
            (_from, _to, _bow) = (from, to, way * Bow);
            _flight = Mathf.Max(flight, 0.01f);
            _age    = 0f;
            _flying = true;
            _past   = false;
            _trail.Forget();
            _body.localScale = Vector3.one * (great ? GreatSize : 1f);
            _body.position   = from;
            _body.gameObject.SetActive(true);
        }

        /// <summary>It will meet nothing where it was thrown, and flies on.</summary>
        public void Miss() => _past = true;

        /// <summary>Do this when it lands.</summary>
        public void Then(Action what)
        {
            if (_flying && _age < _flight) _onLanding.Add(what);
            else what();
        }

        /// <summary>It is there now, whatever is left of the way.</summary>
        public void Land()
        {
            _age = Mathf.Max(_age, _flight);
            if (_onLanding.Count == 0) return;
            var due = new List<Action>(_onLanding);
            _onLanding.Clear();
            foreach (Action what in due) what();
        }

        /// <summary>As if it had never been thrown.</summary>
        public void Forget()
        {
            _onLanding.Clear();
            _flying = false;
            _body.gameObject.SetActive(false);
            _trail.Forget();
        }

        public void Advance(float seconds, Transform eye)
        {
            if (_flying)
            {
                _age += seconds;
                float t = _age / _flight;
                Vector3 at = Vector3.LerpUnclamped(_from, _to, _past ? t : Mathf.Min(1f, t)) + _bow * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                _body.SetPositionAndRotation(at, eye.rotation);
                if (_age >= _flight)
                {
                    Land();
                    if (!_past || _age >= _flight + PastSeconds)
                    {
                        _flying = false;
                        _body.gameObject.SetActive(false);
                    }
                }
            }
            _trail.Advance(seconds, _flying ? 1f : 0f);
        }
    }
}
