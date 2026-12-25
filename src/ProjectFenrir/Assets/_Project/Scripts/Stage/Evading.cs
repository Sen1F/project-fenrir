using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The course of a body thrown out of the way. A third of the way is behind it in three frames of sixty and all of
    /// it in eight, with too much speed to stop there. It is caught, stays until told, and gets up more slowly than it fell.
    /// </summary>
    public struct Evading
    {
        public const float Down = 8f / 60f, Up = 14f / 60f;
        private const float Caught = 6f / 60f, TooFar = 0.042f;

        private Vector3 _from, _to;
        private float _age, _most, _upFor;
        private bool  _under, _rises, _up;

        /// <summary>From wherever it is now.</summary>
        /// <param name="most">Seconds after which it gets up if nobody says so.</param>
        public void Begin(Vector3 to, float most)
        {
            (_from, _to) = (Value, to);
            (_age, _most, _upFor) = (0f, most, 0f);
            (_under, _rises, _up) = (true, false, false);
        }

        /// <summary>It gets up, once it has been all the way down.</summary>
        public void Rise() => _rises = true;

        public void Advance(float seconds)
        {
            if (!_under) return;
            if (_up)
            {
                _upFor += seconds;
                if (_upFor >= Up) _under = false;
                return;
            }
            _age += seconds;
            if (_age < Down || !_rises && _age < _most) return;
            _from = Value;
            _up   = true;
        }

        public Vector3 Value
        {
            get
            {
                if (!_under) return Vector3.zero;
                if (_up) return _from * (1f - Mathf.SmoothStep(0f, 1f, _upFor / Up));
                if (_age < Down)
                {
                    float t = _age / Down;
                    return Vector3.LerpUnclamped(_from, _to, 0.5f * (t + Mathf.SmoothStep(0f, 1f, t)) * (1f + TooFar));
                }
                return _to * (1f + TooFar * (1f - Mathf.SmoothStep(0f, 1f, (_age - Down) / Caught)));
            }
        }
    }
}
