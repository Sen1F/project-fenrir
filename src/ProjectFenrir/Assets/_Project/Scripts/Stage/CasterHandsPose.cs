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
        public Vector3    Along;     // the way the forearm points, elbow to wrist
        public Vector2    Tuck;      // degrees the thumb is laid over, across the palm and towards the fingers

        public static readonly Vector3 ElbowDown = new Vector3(0.42f, -0.90f, -0.05f);

        public HandPose(Vector3 at, Vector3 fingers, Vector3 palm, FingerShape shape) : this(at, fingers, palm, shape, Vector3.zero, ElbowDown) { }

        public HandPose(Vector3 at, Vector3 fingers, Vector3 palm, FingerShape shape, Vector3 shoulder, Vector3 elbow)
        {
            Shoulder = shoulder;
            Along    = CasterHandsRig.Bend(at, CasterHandsRig.Shoulder + shoulder, elbow);
            At     = at;
            Turn   = Quaternion.LookRotation(Vector3.ProjectOnPlane(palm, fingers), fingers);
            Base   = shape.Base;
            Tips   = shape.Tips;
            Thumb  = shape.Thumb;
            Tuck   = shape.Tuck;
            Spread = shape.Spread;
        }

        public HandPose Mirror()
        {
            HandPose m = this;
            m.At.x = -At.x;
            m.Shoulder.x = -Shoulder.x;
            m.Along.x    = -Along.x;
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
            m.Base = shape.Base; m.Tips = shape.Tips; m.Thumb = shape.Thumb; m.Tuck = shape.Tuck; m.Spread = shape.Spread;
            return m;
        }

        public static HandPose Lerp(in HandPose a, in HandPose b, float t) => new HandPose
        {
            At = Vector3.Lerp(a.At, b.At, t), Turn = Quaternion.Slerp(a.Turn, b.Turn, t), Base = Vector4.Lerp(a.Base, b.Base, t),
            Tips = Vector4.Lerp(a.Tips, b.Tips, t), Thumb = Vector3.Lerp(a.Thumb, b.Thumb, t), Spread = Mathf.Lerp(a.Spread, b.Spread, t),
            Shoulder = Vector3.Lerp(a.Shoulder, b.Shoulder, t), Along = Vector3.Slerp(a.Along, b.Along, t), Tuck = Vector2.Lerp(a.Tuck, b.Tuck, t),
        };
    }

    internal readonly struct FingerShape
    {
        public readonly Vector4 Base, Tips;
        public readonly Vector3 Thumb;
        public readonly Vector2 Tuck;
        public readonly float Spread;

        public FingerShape(Vector4 knuckles, Vector4 tips, Vector3 thumb, float spread, Vector2 tuck = default)
        {
            Tuck = tuck;
            Base = knuckles; Tips = tips; Thumb = thumb; Spread = spread;
        }

        public static readonly FingerShape Relaxed = new(new Vector4(0.16f, 0.22f, 0.30f, 0.38f), new Vector4(0.26f, 0.32f, 0.36f, 0.40f), new Vector3(0.15f, 0.20f, 0.15f), 2f);
        public static readonly FingerShape Claw    = new(new Vector4(0.00f, 0.05f, 0.10f, 0.14f), new Vector4(0.42f, 0.46f, 0.48f, 0.50f), new Vector3(0.00f, 0.35f, 0.30f), 8f);
        public static readonly FingerShape Clench  = new(new Vector4(0.42f, 0.50f, 0.58f, 0.64f), new Vector4(0.72f, 0.78f, 0.82f, 0.85f), new Vector3(0.35f, 0.50f, 0.40f), 1f);
        // Shut tight, the thumb locked over the first two fingers.
        public static readonly FingerShape Fist    = new(new Vector4(1.20f, 1.22f, 1.24f, 1.26f), new Vector4(1.10f, 1.12f, 1.14f, 1.16f), new Vector3(0.55f, 1.55f, 1.10f), -5f, new Vector2(38f, 20f));
        public static readonly FingerShape Grip    = new(new Vector4(0.66f, 0.70f, 0.74f, 0.80f), new Vector4(0.78f, 0.80f, 0.82f, 0.84f), new Vector3(0.80f, 0.60f, 0.35f), -1f);
        public static readonly FingerShape Push    = new(new Vector4(-0.14f, -0.12f, -0.10f, -0.08f), new Vector4(0.10f, 0.09f, 0.09f, 0.11f), new Vector3(-0.20f, 0.05f, 0.00f), 11f);
        public static readonly FingerShape Blade   = new(new Vector4(0f, 0f, 0f, 0f), new Vector4(0.03f, 0.03f, 0.03f, 0.03f), new Vector3(0.55f, 1.50f, 1.00f), -13f, new Vector2(50f, 14f));
        // The heel of the hand in front, the fingers drawn back out of its way.
        public static readonly FingerShape Heel    = new(new Vector4(-0.02f, -0.02f, 0f, 0.02f), new Vector4(0.52f, 0.50f, 0.52f, 0.56f), new Vector3(0.15f, 0.70f, 0.50f), 1f, new Vector2(14f, 5f));
        // Hooked to tear, and to press against something.
        public static readonly FingerShape Talon   = new(new Vector4(0.02f, 0.05f, 0.09f, 0.13f), new Vector4(0.52f, 0.56f, 0.58f, 0.62f), new Vector3(-0.10f, 0.35f, 0.40f), 10f);
        public static readonly FingerShape Brace   = new(new Vector4(-0.02f, -0.02f, 0f, 0.02f), new Vector4(0.42f, 0.40f, 0.42f, 0.46f), new Vector3(0.15f, 0.70f, 0.50f), 6f, new Vector2(14f, 5f));
        // Thrown apart, as far as they go.
        public static readonly FingerShape Flung   = new(new Vector4(-0.12f, -0.10f, -0.08f, -0.04f), new Vector4(0.10f, 0.08f, 0.09f, 0.14f), new Vector3(-0.25f, 0f, 0f), 18f);
        // Held against a shield: open, with some give left in the fingers.
        public static readonly FingerShape Warding = new(new Vector4(-0.10f, -0.06f, -0.03f, 0.02f), new Vector4(0.14f, 0.12f, 0.14f, 0.20f), new Vector3(-0.25f, 0.05f, 0.05f), 15f);
        public static readonly FingerShape Bearing = new(new Vector4(-0.04f, 0.02f, 0.05f, 0.10f), new Vector4(0.24f, 0.20f, 0.24f, 0.30f), new Vector3(-0.15f, 0.10f, 0.15f), 12f);
        public static readonly FingerShape Cup     = new(new Vector4(0.12f, 0.16f, 0.20f, 0.24f), new Vector4(0.34f, 0.36f, 0.38f, 0.42f), new Vector3(-0.05f, 0.25f, 0.25f), 6f);
    }

    /// <summary>How a leg of a blow is travelled.</summary>
    internal enum Pace
    {
        Drive,      // gathers speed all the way and stops dead
        Lash,       // the same, with more of the way left for the last moment: for a short arc
        Snap,       // at full speed at once, and brakes hard
        Swing,      // nearly even: quick, but never a jump
        Even,       // starts and ends gently, for what is not a blow
        Hold,       // stands where it is, under strain
    }

    /// <summary>
    /// Moves a hand in one of two ways. A blow is a script: every leg of it takes exactly the time it is
    /// given and ends exactly where it should, so it can stop hard. Everything else is a pull: the hand is
    /// drawn to a place with a strength of its own and settles there as a weight does.
    /// Every finger answers at its own pace, so they never move as one.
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
        private static readonly Vector4 FingerPaces = new Vector4(1.00f, 0.90f, 0.79f, 0.70f);

        private struct Key { public float At, Hz, Damping; public HandPose Pose; }

        private readonly Key[] _keys = new Key[MostKeys];
        private int   _count, _next;
        private float _time, _until, _sinceEnd = WakeSeconds;
        private Key   _now;

        private HandPose _shown;
        private Vector3  _speed, _spin, _thumbSpeed, _shoulderSpeed, _elbowSpeed;
        private Vector4  _baseSpeed, _tipSpeed;
        private float    _spreadSpeed;

        // ── A blow ────────────────────────────────────────────────────────────

        private const int   MostLegs = 9;
        private const float DrivePower = 1.7f, LashPower = 2.05f, SnapPower = 2.6f, SwingPower = 1.12f;
        private const float FingersBy = 0.7f;                   // of a leg: the fist is closed before it arrives
        private const float StrainSize = 0.0016f, StrainRate = 13f, StrainFades = 9f, SetsForward = 0.006f;
        // Only the fist is dead in a stop: the shoulder sinks on behind it, and the elbow with it.
        private const float SinksOver = 5f / 60f, ElbowSinks = 0.05f;
        private static readonly Vector3 Sinks = new Vector3(0f, -0.012f, 0.011f);

        private struct Leg { public string Name; public float Seconds, Whip, Opens; public Pace Pace; public bool Arc; public HandPose Over, To; }
        private readonly Leg[] _legs = new Leg[MostLegs];
        private int   _legCount, _leg;
        private float _legTime;
        private HandPose _legFrom;

        public bool Scripted => _leg < _legCount;

        /// <summary>What part of a blow the hand is in, for whoever measures it.</summary>
        public string Part => !Scripted ? "rest" : _legs[_leg].Name;
        /// <summary>Seconds a blow must still stand before the next may take the hand away: it is never cut off as it lands.</summary>
        public float Owes => Scripted && _legs[_leg].Name == Stands ? Mathf.Max(0f, LeastStop - _legTime) : 0f;
        public const string Chamber = "chamber", Drives = "drive", Stands = "stop", Return = "return";
        private const float LeastStop = 3f / 60f;

        /// <summary>Starts a blow from wherever the hand is now. Its legs follow.</summary>
        public HandMotion Script()
        {
            _legCount = _leg = 0;
            _legTime  = 0f;
            _legFrom  = _shown;
            _count = _next = 0;
            _time  = _until = 0f;
            return this;
        }

        /// <param name="whip">How far the wrist and the fingers trail behind the arm: 1 not at all.</param>
        /// <param name="opens">The share of the way after which the fingers change; 0 for at once.</param>
        public HandMotion Go(string part, float seconds, in HandPose to, Pace pace, float whip = 1f, float opens = 0f) => Add(new Leg { Name = part, Seconds = seconds, To = to, Pace = pace, Whip = whip, Opens = opens });
        public HandMotion Arc(string part, float seconds, in HandPose over, in HandPose to, Pace pace, float whip = 1f, float opens = 0f) => Add(new Leg { Name = part, Seconds = seconds, Over = over, To = to, Pace = pace, Whip = whip, Opens = opens, Arc = true });
        public HandMotion Hold(string part, float seconds) => Add(new Leg { Name = part, Seconds = seconds, Pace = Pace.Hold, Whip = 1f });

        private HandMotion Add(in Leg leg)
        {
            if (_legCount < MostLegs && leg.Seconds > 0f) _legs[_legCount++] = leg;
            return this;
        }

        private void Drop() => _legCount = _leg = 0;

        /// <returns>The seconds left over when the last leg is done.</returns>
        private float Play(float seconds)
        {
            while (Scripted && seconds > 0f)
            {
                ref Leg leg = ref _legs[_leg];
                float dt = Mathf.Min(seconds, leg.Seconds - _legTime);
                seconds  -= dt;
                _legTime += dt;
                Show(leg, Mathf.Clamp01(_legTime / leg.Seconds));
                if (_legTime < leg.Seconds - 1e-5f) continue;
                _leg++;
                _legTime = 0f;
                if (leg.Pace != Pace.Hold) _legFrom = _shown;     // a held fist is left from where it was struck, and the arm from where it has sunk to
                else { _legFrom.Shoulder = _shown.Shoulder; _legFrom.Along = _shown.Along; }
            }
            if (Scripted) return 0f;
            _speed = _spin = _thumbSpeed = _shoulderSpeed = _elbowSpeed = Vector3.zero;
            _baseSpeed = _tipSpeed = Vector4.zero;
            _spreadSpeed = 0f;
            _sinceEnd = WakeSeconds;
            return seconds;
        }

        private void Show(in Leg leg, float t)
        {
            if (leg.Pace == Pace.Hold)
            {
                // Every muscle against every other: it shakes a little and is still pressing on.
                float left = Mathf.Exp(-StrainFades * _legTime), turn = _legTime * StrainRate * 2f * Mathf.PI;
                _shown = _legFrom;
                _shown.At += new Vector3(Mathf.Sin(turn) * StrainSize, Mathf.Sin(turn * 1.31f + 1f) * StrainSize, 0f) * left + new Vector3(0f, 0f, SetsForward * t);
                if (leg.Name != Stands) return;
                float sunk = Mathf.SmoothStep(0f, 1f, _legTime / SinksOver);
                _shown.Shoulder += Sinks * sunk;
                _shown.Along     = (_shown.Along + Vector3.up * (ElbowSinks * sunk)).normalized;
                return;
            }
            bool drives = leg.Pace == Pace.Drive || leg.Pace == Pace.Lash;
            float u = drives ? Mathf.Pow(t, leg.Pace == Pace.Lash ? LashPower : DrivePower) : leg.Pace == Pace.Snap ? 1f - Mathf.Pow(1f - t, SnapPower) : leg.Pace == Pace.Swing ? 1f - Mathf.Pow(1f - t, SwingPower) : t * t * (3f - 2f * t);
            // The shoulder is thrown in first, then the arm unfolds, and the wrist comes last.
            float first = drives ? 1f - (1f - t) * (1f - t) : u;
            float late = Mathf.Pow(u, leg.Whip), early = 1f - Mathf.Pow(1f - u, leg.Whip), closed = leg.Opens > 0f ? Mathf.Clamp01((u - leg.Opens) / (1f - leg.Opens)) : Mathf.Clamp01(u / FingersBy);
            HandPose a = _legFrom, b = leg.To;
            if (leg.Arc)
            {
                Vector3 bow = leg.Over.At * 2f - (a.At + b.At) * 0.5f;
                _shown.At       = Vector3.Lerp(Vector3.Lerp(a.At, bow, u), Vector3.Lerp(bow, b.At, u), u);
                _shown.Turn     = late < 0.5f ? Quaternion.Slerp(a.Turn, leg.Over.Turn, late * 2f) : Quaternion.Slerp(leg.Over.Turn, b.Turn, late * 2f - 1f);
                _shown.Shoulder = Vector3.Lerp(a.Shoulder, b.Shoulder, first);
                _shown.Along    = early < 0.5f ? Vector3.Slerp(a.Along, leg.Over.Along, early * 2f) : Vector3.Slerp(leg.Over.Along, b.Along, early * 2f - 1f);
            }
            else
            {
                _shown.At       = Vector3.Lerp(a.At, b.At, u);
                _shown.Turn     = Quaternion.Slerp(a.Turn, b.Turn, late);
                _shown.Shoulder = Vector3.Lerp(a.Shoulder, b.Shoulder, first);
                _shown.Along    = Vector3.Slerp(a.Along, b.Along, early);
            }
            _shown.Base   = Vector4.Lerp(a.Base, b.Base, closed);
            _shown.Tips   = Vector4.Lerp(a.Tips, b.Tips, closed);
            _shown.Thumb  = Vector3.Lerp(a.Thumb, b.Thumb, closed);
            _shown.Spread = Mathf.Lerp(a.Spread, b.Spread, closed);
            _shown.Tuck   = Vector2.Lerp(a.Tuck, b.Tuck, closed);
        }

        // ── A pull ────────────────────────────────────────────────────────────

        public ref readonly HandPose Shown => ref _shown;
        /// <summary>A move is still being played.</summary>
        public bool Busy => Scripted || _time < _until;

        /// <summary>The move has done what it was for and only lingers.</summary>
        public bool Lingers => Busy && _next >= _count && _count > 0 && _time >= _keys[_count - 1].At + LingerAfter;

        public void Stand(in HandPose pose) => _shown = pose;

        /// <summary>Starts a move that lets the hand go back to rest after this long.</summary>
        public HandMotion Begin(float seconds)
        {
            Drop();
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

        public void Stop()
        {
            Drop();
            _until = _time = 0f;
        }

        /// <summary>Goes back to rest at once, without drifting first.</summary>
        public void GoHome()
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
            if (Scripted) seconds = Play(seconds);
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
            _elbowSpeed     += ((to.Along - _shown.Along) * (s * s) - _elbowSpeed * (1.8f * s)) * dt;
            _shown.Along    += _elbowSpeed * dt;
            _shown.Tuck     += (to.Tuck - _shown.Tuck) * (1f - Mathf.Exp(-w * dt));

            for (int i = 0; i < 4; i++)
            {
                float f = w * FingerPace * FingerPaces[i];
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
