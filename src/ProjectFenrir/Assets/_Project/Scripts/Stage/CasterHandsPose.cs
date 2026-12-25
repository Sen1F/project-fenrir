using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// How one hand is held, in the camera's space: x to the right of the screen, y up, z ahead, in
    /// metres. Every pose is written for the right hand; <see cref="Mirror"/> gives the left one.
    /// A curl of 0 is a straight finger, 1 is closed; a little below 0 bends it back.
    /// </summary>
    internal struct HandPose
    {
        public Vector3    At;        // the wrist
        public Quaternion Turn;      // +Y where the fingers point, +Z out of the palm
        public Vector4    Base;      // index, middle, ring, little, at the knuckle
        public Vector4    Tips;      // the same, beyond it
        public Vector3    Thumb;     // its three joints
        public float      Spread;    // degrees between neighbours
        public Vector3    Shoulder;  // how far the whole arm is thrown in, off its usual place
        public Vector3    Elbow;     // the way the elbow points

        public static readonly Vector3 ElbowDown = new Vector3(0.42f, -0.90f, -0.05f);

        public HandPose(Vector3 at, Vector3 fingers, Vector3 palm, FingerShape shape) : this(at, fingers, palm, shape, Vector3.zero, ElbowDown) { }

        public HandPose(Vector3 at, Vector3 fingers, Vector3 palm, FingerShape shape, Vector3 shoulder, Vector3 elbow)
        {
            Shoulder = shoulder;
            Elbow    = elbow;
            At     = at;
            Turn   = Quaternion.LookRotation(Vector3.ProjectOnPlane(palm, fingers), fingers);
            Base   = shape.Base;
            Tips   = shape.Tips;
            Thumb  = shape.Thumb;
            Spread = shape.Spread;
        }

        public HandPose Mirror()
        {
            HandPose m = this;
            m.At.x = -At.x;
            m.Shoulder.x = -Shoulder.x;
            m.Elbow.x    = -Elbow.x;
            m.Turn = new Quaternion(Turn.x, -Turn.y, -Turn.z, Turn.w);
            return m;
        }

        public HandPose Moved(Vector3 by)
        {
            HandPose m = this;
            m.At += by;
            return m;
        }

        public HandPose With(FingerShape shape)
        {
            HandPose m = this;
            m.Base = shape.Base; m.Tips = shape.Tips; m.Thumb = shape.Thumb; m.Spread = shape.Spread;
            return m;
        }

        public static HandPose Lerp(in HandPose a, in HandPose b, float t) => new HandPose
        {
            At = Vector3.Lerp(a.At, b.At, t), Turn = Quaternion.Slerp(a.Turn, b.Turn, t), Base = Vector4.Lerp(a.Base, b.Base, t),
            Tips = Vector4.Lerp(a.Tips, b.Tips, t), Thumb = Vector3.Lerp(a.Thumb, b.Thumb, t), Spread = Mathf.Lerp(a.Spread, b.Spread, t),
            Shoulder = Vector3.Lerp(a.Shoulder, b.Shoulder, t), Elbow = Vector3.Lerp(a.Elbow, b.Elbow, t),
        };
    }

    internal readonly struct FingerShape
    {
        public readonly Vector4 Base, Tips;
        public readonly Vector3 Thumb;
        public readonly float Spread;

        public FingerShape(Vector4 knuckles, Vector4 tips, Vector3 thumb, float spread)
        {
            Base = knuckles; Tips = tips; Thumb = thumb; Spread = spread;
        }

        public static readonly FingerShape Relaxed = new(new Vector4(0.16f, 0.22f, 0.30f, 0.38f), new Vector4(0.26f, 0.32f, 0.36f, 0.40f), new Vector3(0.15f, 0.20f, 0.15f), 2f);
        public static readonly FingerShape Claw    = new(new Vector4(0.00f, 0.05f, 0.10f, 0.14f), new Vector4(0.42f, 0.46f, 0.48f, 0.50f), new Vector3(0.00f, 0.35f, 0.30f), 8f);
        public static readonly FingerShape Clench  = new(new Vector4(0.42f, 0.50f, 0.58f, 0.64f), new Vector4(0.72f, 0.78f, 0.82f, 0.85f), new Vector3(0.35f, 0.50f, 0.40f), 1f);
        public static readonly FingerShape Fist    = new(new Vector4(0.92f, 0.96f, 1.00f, 1.00f), new Vector4(0.92f, 0.95f, 0.98f, 1.00f), new Vector3(0.75f, 0.80f, 0.60f), -2f);
        public static readonly FingerShape Grip    = new(new Vector4(0.66f, 0.70f, 0.74f, 0.80f), new Vector4(0.78f, 0.80f, 0.82f, 0.84f), new Vector3(0.80f, 0.60f, 0.35f), -1f);
        public static readonly FingerShape Push    = new(new Vector4(-0.14f, -0.12f, -0.10f, -0.08f), new Vector4(0.10f, 0.09f, 0.09f, 0.11f), new Vector3(-0.20f, 0.05f, 0.00f), 11f);
        public static readonly FingerShape Blade   = new(new Vector4(0.02f, 0.03f, 0.05f, 0.08f), new Vector4(0.10f, 0.11f, 0.13f, 0.17f), new Vector3(0.45f, 0.20f, 0.10f), 1f);
        public static readonly FingerShape Cup     = new(new Vector4(0.12f, 0.16f, 0.20f, 0.24f), new Vector4(0.34f, 0.36f, 0.38f, 0.42f), new Vector3(-0.05f, 0.25f, 0.25f), 6f);
    }

    /// <summary>
    /// Moves a hand from pose to pose by pulling it, never by setting it: each pose of a move is a place
    /// the hand is drawn to, with its own strength, so it speeds up, overshoots and settles as a weight
    /// does. Every finger answers at its own pace, so they never move as one.
    /// </summary>
    internal sealed class HandMotion
    {
        private const int   MostKeys    = 8;
        private const float LongestStep = 1f / 240f;
        private const float FingerPace  = 1.35f, TipPace = 0.80f, ThumbPace = 1.15f;    // against the wrist's
        private const float FingerDamping = 0.72f;
        private const float ShoulderPace  = 0.62f;     // the shoulder leads slowly, the hand whips after it
        private const float SettleHz = 2.0f, SettleDamping = 0.95f;
        private const float LingerAfter = 0.07f;   // the follow-through of a cast is seen, then it is over
        private const float WakeSeconds = 0.35f;    // the rest pose takes hold again over this long after a move
        private static readonly Vector4 Pace = new Vector4(1.00f, 0.90f, 0.79f, 0.70f);

        private struct Key { public float At, Hz, Damping; public HandPose Pose; }

        private readonly Key[] _keys = new Key[MostKeys];
        private int   _count, _next;
        private float _time, _until, _sinceEnd = WakeSeconds;
        private Key   _now;

        private HandPose _shown;
        private Vector3  _speed, _spin, _thumbSpeed, _shoulderSpeed, _elbowSpeed;
        private Vector4  _baseSpeed, _tipSpeed;
        private float    _spreadSpeed;

        public ref readonly HandPose Shown => ref _shown;
        /// <summary>A move is still being played.</summary>
        /// <summary>What part of a blow the hand is in, for whoever measures it.</summary>
        public string Part => Busy ? "move" : "rest";
        public bool Busy => _time < _until;

        /// <summary>The move has done what it was for and only lingers.</summary>
        public bool Lingers => Busy && _next >= _count && _count > 0 && _time >= _keys[_count - 1].At + LingerAfter;

        public void Stand(in HandPose pose) => _shown = pose;

        /// <summary>Starts a move that lets the hand go back to rest after this long.</summary>
        public HandMotion Begin(float seconds)
        {
            _count = _next = 0;
            _time  = 0f;
            _until = seconds;
            return this;
        }

        public HandMotion To(float at, in HandPose pose, float hz, float damping = 0.78f)
        {
            if (_count < MostKeys) _keys[_count++] = new Key { At = at, Pose = pose, Hz = hz, Damping = damping };
            return this;
        }

        public void Stop() => _until = _time = 0f;

        /// <summary>Goes back to rest at once, without drifting first.</summary>
        public void Return()
        {
            Stop();
            _sinceEnd = WakeSeconds;
        }

        /// <summary>For what must answer at once: the hand is already part of the way there.</summary>
        public void Jump(in HandPose pose, float share) => _shown = HandPose.Lerp(_shown, pose, share);

        public void Push(Vector3 metresPerSecond, Vector3 degreesPerSecond)
        {
            _speed += metresPerSecond;
            _spin  += degreesPerSecond * Mathf.Deg2Rad;
        }

        /// <param name="restHz">How firmly the rest pose holds: a ward is braced, an idle hand is not.</param>
        public void Advance(float seconds, in HandPose rest, float restHz)
        {
            while (seconds > 0f)
            {
                float dt = Mathf.Min(seconds, LongestStep);
                seconds -= dt;
                _time   += dt;
                while (_next < _count && _time >= _keys[_next].At) _now = _keys[_next++];
                if (Busy && _next > 0)
                {
                    _sinceEnd = 0f;
                    Pull(_now.Pose, _now.Hz, _now.Damping, dt);
                }
                else
                {
                    _sinceEnd += dt;
                    // Out of a move the hand drifts back at first; only then does the rest take hold.
                    Pull(rest, Mathf.Lerp(Mathf.Min(SettleHz, restHz), restHz, _sinceEnd / WakeSeconds), SettleDamping, dt);
                }
            }
        }

        private void Pull(in HandPose to, float hz, float damping, float dt)
        {
            float w = hz * 2f * Mathf.PI, pull = w * w, drag = 2f * damping * w;
            _speed    += ((to.At - _shown.At) * pull - _speed * drag) * dt;
            _shown.At += _speed * dt;

            Quaternion off = to.Turn * Quaternion.Inverse(_shown.Turn);
            if (off.w < 0f) off = new Quaternion(-off.x, -off.y, -off.z, -off.w);
            var left = new Vector3(off.x, off.y, off.z);
            float sine = left.magnitude;
            Vector3 error = sine < 1e-5f ? left * 2f : left * (2f * Mathf.Atan2(sine, off.w) / sine);
            _spin += (error * pull - _spin * drag) * dt;
            float turn = _spin.magnitude;
            if (turn > 1e-5f) _shown.Turn = (Quaternion.AngleAxis(turn * dt * Mathf.Rad2Deg, _spin / turn) * _shown.Turn).normalized;

            float s = w * ShoulderPace;
            _shoulderSpeed  += ((to.Shoulder - _shown.Shoulder) * (s * s) - _shoulderSpeed * (1.8f * s)) * dt;
            _shown.Shoulder += _shoulderSpeed * dt;
            _elbowSpeed     += ((to.Elbow - _shown.Elbow) * (s * s) - _elbowSpeed * (1.8f * s)) * dt;
            _shown.Elbow    += _elbowSpeed * dt;

            for (int i = 0; i < 4; i++)
            {
                float f = w * FingerPace * Pace[i];
                _baseSpeed[i]  += ((to.Base[i] - _shown.Base[i]) * f * f - 2f * FingerDamping * f * _baseSpeed[i]) * dt;
                _shown.Base[i] += _baseSpeed[i] * dt;
                f *= TipPace;
                _tipSpeed[i]   += ((to.Tips[i] - _shown.Tips[i]) * f * f - 2f * FingerDamping * f * _tipSpeed[i]) * dt;
                _shown.Tips[i] += _tipSpeed[i] * dt;
            }
            float t = w * ThumbPace;
            _thumbSpeed   += ((to.Thumb - _shown.Thumb) * (t * t) - _thumbSpeed * (2f * FingerDamping * t)) * dt;
            _shown.Thumb  += _thumbSpeed * dt;
            _spreadSpeed  += ((to.Spread - _shown.Spread) * t * t - 2f * FingerDamping * t * _spreadSpeed) * dt;
            _shown.Spread += _spreadSpeed * dt;
        }
    }
}
