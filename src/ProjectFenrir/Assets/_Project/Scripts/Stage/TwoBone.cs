using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>Bends an arm or a leg so its end reaches a point.</summary>
    public static class TwoBone
    {
        private const float Straightest = 0.999f;   // never quite straight, or the joint pops

        /// <summary>
        /// Each limb part runs from its own origin along +Y. The joint between them bends towards
        /// <paramref name="pole"/>, given in the same space as the other points.
        /// </summary>
        public static void Reach(Transform upper, Transform lower, Transform end, Vector3 from, Vector3 to, Vector3 pole,
                                 float upperLength, float lowerLength)
        {
            Vector3 line = to - from;
            float distance = Mathf.Clamp(line.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.01f, (upperLength + lowerLength) * Straightest);
            Vector3 along = line.normalized;
            float cos  = (upperLength * upperLength + distance * distance - lowerLength * lowerLength) / (2f * upperLength * distance);
            float near = upperLength * cos;
            float off  = upperLength * Mathf.Sqrt(Mathf.Max(0f, 1f - cos * cos));
            Vector3 bend  = Vector3.ProjectOnPlane(pole - from, along).normalized;
            Vector3 joint = from + along * near + bend * off;
            Vector3 hand  = from + along * distance;

            Lay(upper, from, joint, bend);
            Lay(lower, joint, hand, bend);
            if (end != null) end.localPosition = hand;
        }

        /// <summary>Places a part so its +Y runs from one point to the other.</summary>
        public static void Lay(Transform part, Vector3 from, Vector3 to, Vector3 facing)
        {
            part.localPosition = from;
            Vector3 up = (to - from).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(facing, up);
            if (forward.sqrMagnitude < 1e-6f) forward = Vector3.ProjectOnPlane(Vector3.forward, up);
            part.localRotation = Quaternion.LookRotation(forward, up);
        }
    }
}
