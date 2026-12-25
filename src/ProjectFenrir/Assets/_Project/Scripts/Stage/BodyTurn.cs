using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The turn of the hips behind a blow, as the eyes feel it: a little back while the fist is loaded,
    /// into the blow just ahead of the arm, dead still until it has met something, and back.
    /// </summary>
    internal sealed class BodyTurn
    {
        private const float Coil = 0.24f;             // of the turn, the other way, while loading
        private const float Leads = 0.80f;            // it has arrived in this share of the time the arm takes
        private const float DrivePower = 1.5f;

        private Vector3 _fromDegrees, _fromMetres, _degrees, _metres;
        private float _time = 100f, _wind, _drive, _set, _back;

        public Vector3 Degrees { get; private set; }
        public Vector3 Metres  { get; private set; }

        public void Strike(Vector3 degrees, Vector3 metres, float wind, float drive, float set, float back)
        {
            (_fromDegrees, _fromMetres) = (Degrees, Metres);
            (_degrees, _metres) = (degrees, metres);
            (_wind, _drive, _set, _back) = (Mathf.Max(1e-3f, wind), Mathf.Max(1e-3f, drive * Leads), set + drive * (1f - Leads), Mathf.Max(1e-3f, back));
            _time = 0f;
        }

        /// <summary>The blow has met something: the body gives way at once, while the fist still stands.</summary>
        public void Meets()
        {
            float over = _wind + _drive + _set;
            if (_time >= _wind + _drive && _time < over) _time = over;
        }

        public void Advance(float seconds)
        {
            _time += seconds;
            float t = _time;
            if (t < _wind) { Show(1f - t / _wind, -Coil * t / _wind); return; }
            t -= _wind;
            if (t < _drive) { Show(0f, Mathf.Lerp(-Coil, 1f, Mathf.Pow(t / _drive, DrivePower))); return; }
            t -= _drive;
            if (t < _set) { Show(0f, 1f); return; }
            t = Mathf.Clamp01((t - _set) / _back);
            Show(0f, 1f - t * t * (3f - 2f * t));
        }

        private void Show(float before, float now)
        {
            Degrees = _fromDegrees * before + _degrees * now;
            Metres  = _fromMetres * before + _metres * now;
        }
    }
}
