using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// Carries a body from one movement into the next without a stop between them. At the change, how far
    /// each joint is from the new movement and how fast it was going are noted, and both die away together.
    /// So an arm that was still swinging swings on, slows and joins the new movement; a plain cross-fade
    /// would freeze it for a moment, which is what makes a body look like a machine.
    /// </summary>
    public sealed class PoseBlend
    {
        private const float Settled    = 6f;      // the offset is under two hundredths after this many of its own time constants
        private const float FastestTurn = 14f;    // radians per second, as carried over
        private const float FastestMove = 3.5f;   // metres per second
        // Metres per second at which the tip of the sword may be brought across to a new movement. A swing is
        // two to three times as fast, so a guard thrown up never looks quicker than a blow.
        private const float FastestJoin = 18f;
        private const float LeastFrame  = 1e-4f;  // seconds: shorter says nothing about speed

        private readonly Transform[] _joints;
        private readonly Transform _tip;
        private readonly Quaternion[] _turn;
        private readonly Vector3[] _move, _turnSpeed, _moveSpeed;
        private readonly Vector3[] _turnOff, _turnOffSpeed, _moveOff, _moveOffSpeed;
        private readonly Quaternion[] _nextTurn;
        private readonly Vector3[] _nextMove;
        private float _rate, _time;
        private bool _known, _blending;

        /// <param name="tip">The part that travels furthest: how far it is off decides how long a change takes.</param>
        public PoseBlend(Transform[] joints, Transform tip)
        {
            _joints = joints;
            _tip    = tip;
            int n = joints.Length;
            (_turn, _nextTurn) = (new Quaternion[n], new Quaternion[n]);
            (_move, _turnSpeed, _moveSpeed, _nextMove) = (new Vector3[n], new Vector3[n], new Vector3[n], new Vector3[n]);
            (_turnOff, _turnOffSpeed, _moveOff, _moveOffSpeed) = (new Vector3[n], new Vector3[n], new Vector3[n], new Vector3[n]);
        }

        /// <summary>The body will take up another movement.</summary>
        /// <param name="pose">Puts the joints where the new movement has them, this many seconds after its start.</param>
        /// <param name="seconds">How long the old one takes to die away, at the least.</param>
        /// <param name="most">And at the most, however far the two are apart.</param>
        /// <param name="ground">The joint that carries the body over the ground, when the new movement counts that
        /// ground from another spot; -1 when it does not. Its place is taken up at once.</param>
        /// <param name="fastest">Metres per second at which the tip of the sword may be brought across.</param>
        public void Change(System.Action<float> pose, float seconds, float most, int ground = -1, float fastest = FastestJoin)
        {
            if (!_known) return;
            const float ahead = 1f / 60f;
            pose(ahead);
            for (int i = 0; i < _joints.Length; i++)
            {
                _nextTurn[i] = _joints[i].localRotation;
                _nextMove[i] = _joints[i].localPosition;
            }
            pose(0f);
            Vector3 joined = _tip.position;
            for (int i = 0; i < _joints.Length; i++)
            {
                Quaternion turn = _joints[i].localRotation;
                Vector3 move = _joints[i].localPosition;
                _turnOff[i]      = Turned(turn, _turn[i]);
                _turnOffSpeed[i] = Vector3.ClampMagnitude(_turnSpeed[i] - Turned(turn, _nextTurn[i]) / ahead, FastestTurn);
                _moveOff[i]      = i != ground ? _move[i] - move : Vector3.zero;
                _moveOffSpeed[i] = i != ground ? Vector3.ClampMagnitude(_moveSpeed[i] - (_nextMove[i] - move) / ahead, FastestMove) : Vector3.zero;
                // Nothing moves until time does.
                _joints[i].localRotation = _turn[i];
                _joints[i].localPosition = i != ground ? _move[i] : move;
            }
            // An offset that dies away like this is at its fastest at distance × rate / e.
            float needed = Vector3.Distance(joined, _tip.position) * Settled / (fastest * (float)System.Math.E);
            _rate     = Settled / Mathf.Max(Mathf.Clamp(needed, seconds, Mathf.Max(seconds, most)), ahead);
            _time     = 0f;
            _blending = true;
        }

        /// <summary>Something has stopped it dead: what comes next takes nothing over from the speed it had.</summary>
        public void Still()
        {
            System.Array.Clear(_turnSpeed, 0, _turnSpeed.Length);
            System.Array.Clear(_moveSpeed, 0, _moveSpeed.Length);
        }

        /// <summary>It is knocked: whatever comes next takes over the speed of this movement.</summary>
        /// <param name="over">Its first seconds, that the speed is taken from.</param>
        /// <param name="times">How many times as fast.</param>
        public void Knock(System.Action<float> pose, float over, float times)
        {
            if (!_known) return;
            pose(0f);
            for (int i = 0; i < _joints.Length; i++) (_nextTurn[i], _nextMove[i]) = (_joints[i].localRotation, _joints[i].localPosition);
            pose(over);
            for (int i = 0; i < _joints.Length; i++)
            {
                _turnSpeed[i] = Turned(_nextTurn[i], _joints[i].localRotation) * (times / over);
                _moveSpeed[i] = (_joints[i].localPosition - _nextMove[i]) * (times / over);
            }
        }

        /// <summary>Call each frame once the joints stand as the movement has them.</summary>
        public void Apply(float seconds)
        {
            if (_blending)
            {
                _time += seconds;
                float fade = Mathf.Exp(-_rate * _time);
                for (int i = 0; i < _joints.Length; i++)
                {
                    Vector3 turn = (_turnOff[i] + (_turnOffSpeed[i] + _rate * _turnOff[i]) * _time) * fade;
                    _joints[i].localRotation = Turn(turn) * _joints[i].localRotation;
                    _joints[i].localPosition += (_moveOff[i] + (_moveOffSpeed[i] + _rate * _moveOff[i]) * _time) * fade;
                }
                if (_rate * _time > Settled * 2f) _blending = false;
            }

            bool timed = _known && seconds > LeastFrame;
            for (int i = 0; i < _joints.Length; i++)
            {
                Quaternion turn = _joints[i].localRotation;
                Vector3 move = _joints[i].localPosition;
                if (timed)
                {
                    _turnSpeed[i] = Turned(_turn[i], turn) / seconds;
                    _moveSpeed[i] = (move - _move[i]) / seconds;
                }
                _turn[i] = turn;
                _move[i] = move;
            }
            _known = true;
        }

        /// <summary>From one turn to another the short way: an axis as long as the angle, in radians.</summary>
        private static Vector3 Turned(Quaternion from, Quaternion to)
        {
            Quaternion d = to * Quaternion.Inverse(from);
            if (d.w < 0f) d = new Quaternion(-d.x, -d.y, -d.z, -d.w);
            var axis = new Vector3(d.x, d.y, d.z);
            float sine = axis.magnitude;
            return sine < 1e-6f ? axis * 2f : axis * (2f * Mathf.Atan2(sine, d.w) / sine);
        }

        private static Quaternion Turn(Vector3 axis)
        {
            float angle = axis.magnitude;
            return angle < 1e-6f ? Quaternion.identity : Quaternion.AngleAxis(angle * Mathf.Rad2Deg, axis / angle);
        }
    }
}
