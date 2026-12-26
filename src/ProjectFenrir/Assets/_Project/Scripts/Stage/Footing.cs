using System;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// Keeps a foot that bears weight where it was put down. Movements running into one another, and a
    /// body that is shoved, would drag it over the ground; here it stays, and when the body has gone too
    /// far from it, it is lifted and set down again.
    /// </summary>
    internal sealed class Footing
    {
        private const float LowBelow   = 0.03f, HighAbove = 0.055f;      // metres a foot is above where it stands, by its ankle or its toes
        private const float StillBelow = 0.45f;                          // metres per second: slower than that it needs no lifting
        private const float StepAt     = 0.10f, StepAtOnce = 0.24f;      // metres off: the second does not wait for the other foot
        private const float StepAtStruck = 0.30f, StepAtOnceStruck = 0.42f;       // the same while it is being hit, when it stands its ground
        private const float StepSeconds = 0.17f, StepLift  = 0.08f, StepAhead = 0.35f;
        private const float SkimLift = 0.025f, SkimMost = 0.07f, SkimRate = 30f, GoingRate = 20f;    // a foot carried along low is picked up, by its speed
        private const float LetGoSeconds = 0.10f;
        private const float CarriedAbove = 1.0f, HoldsFor = 0.10f;       // while a blow comes: metres per second at which its movement moves the foot, and the seconds before the contact in which both stand
        private const float QuickestStep = 0.05f, DownBefore = 0.04f;
        private const float DownSeconds  = 0.35f;                         // a falling body gives up its feet over this long
        private const float Straightest  = 0.999f;

        private sealed class Leg
        {
            public Transform Thigh, Shin, Foot, Toe;
            public float Step = -1f, Lasts = StepSeconds, Skim, High;
            public bool Planted;
            public Vector3 At, From, Off, Wanted, Going;
        }

        private readonly Leg[] _legs;
        private readonly float _ankle, _toe;      // how high these are when it stands flat
        private float _weight = 1f;
        private bool _known, _struck;
        private float _untilContact = float.PositiveInfinity;

        private Footing(Leg[] legs, float ankle, float toe) => (_legs, _ankle, _toe) = (legs, ankle, toe);

        /// <summary>Null for a body whose legs cannot be found. The body stands at rest when this is called.</summary>
        public static Footing For(Transform[] joints)
        {
            Transform Find(string name) => Array.Find(joints, j => string.Equals(j.name.Replace('_', '.'), name, StringComparison.OrdinalIgnoreCase));
            var legs = new Leg[2];
            for (int i = 0; i < legs.Length; i++)
            {
                string side = i == 0 ? ".L" : ".R";
                legs[i] = new Leg { Thigh = Find("thigh" + side), Shin = Find("shin" + side), Foot = Find("foot" + side) };
                legs[i].Toe = Find("toe" + side) ?? legs[i].Foot;
                if (legs[i].Thigh == null || legs[i].Shin == null || legs[i].Foot == null) return null;
            }
            // It may stand with one heel raised: the lower of the two is flat.
            return new Footing(legs, Mathf.Min(legs[0].Foot.position.y, legs[1].Foot.position.y), Mathf.Min(legs[0].Toe.position.y, legs[1].Toe.position.y));
        }

        /// <summary>Metres this foot is above where it stands in the movement itself, before it is held to the ground: 0 the left, 1 the right.</summary>
        public float Height(int leg) => _legs[leg].High;

        /// <summary>What a foot is doing: "down" and held there, on a "step" of its own, or "free" to go with the movement.</summary>
        public string Doing(int leg) => _legs[leg].Step >= 0f ? "step" : _legs[leg].Planted ? "down" : "free";

        /// <summary>The body was put somewhere else: its feet are wherever its movement has them.</summary>
        public void Forget()
        {
            _known  = false;
            _weight = 1f;
        }

        /// <summary>Call once the body stands where this frame has it.</summary>
        /// <param name="struck">It is being hit, and does not shift its feet for less than a real push.</param>
        /// <param name="untilContact">Seconds until its blow lands, infinite when none is coming: it strikes from the ground, so its feet are down by then.</param>
        public void Advance(float seconds, bool falls, bool struck = false, float untilContact = float.PositiveInfinity)
        {
            _struck = struck;
            _untilContact = untilContact;
            _weight = falls ? Mathf.Max(0f, _weight - seconds / DownSeconds) : 1f;
            if (_weight <= 0f) return;
            foreach (Leg leg in _legs)
            {
                // A body that drops low would push its feet into the ground; its knees bend instead.
                Vector3 wanted = leg.Foot.position;
                leg.High = Mathf.Min(wanted.y - _ankle, leg.Toe.position.y - _toe);
                if (leg.High < 0f) wanted.y -= leg.High * _weight;
                if (!_known)
                {
                    (leg.Planted, leg.At, leg.Off, leg.Step) = (false, wanted, Vector3.zero, -1f);
                    leg.Wanted = wanted;
                    continue;
                }
                Vector3 shown = Place(leg, wanted, seconds, _legs[leg == _legs[0] ? 1 : 0].Step >= 0f);
                leg.Wanted = wanted;
                Reach(leg, Vector3.Lerp(wanted, shown, _weight));
            }
            _known = true;
        }

        private Vector3 Place(Leg leg, Vector3 wanted, float seconds, bool otherSteps)
        {
            float high = leg.High;
            float speed = seconds > 0f ? Flat(wanted - leg.Wanted).magnitude / seconds : 0f;
            // The blow's own movement steps, though low: a step made up here would only come down after it.
            bool carried = !float.IsInfinity(_untilContact) && speed > CarriedAbove;
            if (leg.Step >= 0f)
            {
                leg.Step += seconds / leg.Lasts;
                // Put down where the body will be by then.
                if (seconds > 0f) leg.Going = Vector3.Lerp(leg.Going, Flat(wanted - leg.Wanted) / seconds, 1f - Mathf.Exp(-GoingRate * seconds));
                Vector3 there = wanted + Vector3.ClampMagnitude(leg.Going * (Mathf.Clamp01(1f - leg.Step) * leg.Lasts), StepAhead);
                float share = Mathf.Clamp01(leg.Step);
                leg.At = Vector3.Lerp(leg.From, there, Mathf.SmoothStep(0f, 1f, share)) + Vector3.up * (StepLift * Mathf.Sqrt(Mathf.Sin(share * Mathf.PI)));
                if (leg.Step < 1f) return leg.At;
                leg.Step    = -1f;
                leg.Planted = high < HighAbove;
                leg.At      = wanted;
                return wanted;
            }

            if (leg.Planted)
            {
                Vector3 off = Flat(wanted - leg.At);
                // In the lunge the foot behind is drawn after the body on its toes. A step would take it off the ground as the blow lands.
                bool drawn = _untilContact < HoldsFor && OutOfReach(leg);
                if (high > HighAbove || carried || drawn)
                {
                    leg.Planted = false;
                    leg.Off     = -off;
                }
                else if (off.magnitude > StepsAt(otherSteps) || OutOfReach(leg))
                {
                    leg.From = leg.At;
                    leg.Step = 0f;
                    leg.Lasts = Mathf.Clamp(_untilContact - DownBefore, QuickestStep, StepSeconds);
                    leg.Going = Vector3.zero;
                    return leg.At;
                }
                else
                {
                    leg.At.y = wanted.y;
                    return leg.At;
                }
            }

            leg.Off *= Mathf.Exp(-seconds / (LetGoSeconds * 0.5f));
            leg.At   = wanted + leg.Off;
            leg.Skim = Mathf.Lerp(leg.Skim, high < HighAbove && speed > StillBelow ? Mathf.Min(SkimMost, speed * SkimLift) : 0f, 1f - Mathf.Exp(-SkimRate * seconds));
            leg.At.y += leg.Skim;
            // Down is down, however fast the movement goes on: from there it steps.
            if (seconds > 0f && high < LowBelow && !carried) leg.Planted = true;
            return leg.At;
        }

        private float StepsAt(bool otherSteps) => _struck || _untilContact < HoldsFor ? otherSteps ? StepAtOnceStruck : StepAtStruck : otherSteps ? StepAtOnce : StepAt;

        // The leg would pull the foot along; it steps instead.
        private static bool OutOfReach(Leg leg)
            => Vector3.Distance(leg.Thigh.position, leg.At) > (Vector3.Distance(leg.Thigh.position, leg.Shin.position) + Vector3.Distance(leg.Shin.position, leg.Foot.position)) * Straightest;

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // The knee keeps the way it points; the foot keeps its turn.
        private static void Reach(Leg leg, Vector3 to)
        {
            Vector3 hip = leg.Thigh.position, knee = leg.Shin.position, ankle = leg.Foot.position;
            if ((to - ankle).sqrMagnitude < 1e-8f) return;
            Quaternion foot = leg.Foot.rotation;
            float upper = Vector3.Distance(hip, knee), lower = Vector3.Distance(knee, ankle);
            float far = Mathf.Clamp(Vector3.Distance(hip, to), Mathf.Abs(upper - lower) + 0.01f, (upper + lower) * Straightest);

            Vector3 axis = Vector3.Cross(knee - hip, ankle - knee);
            if (axis.sqrMagnitude < 1e-8f) axis = leg.Thigh.right;
            axis.Normalize();
            float now  = Vector3.Angle(hip - knee, ankle - knee);
            float then = Mathf.Acos(Mathf.Clamp((upper * upper + lower * lower - far * far) / (2f * upper * lower), -1f, 1f)) * Mathf.Rad2Deg;
            leg.Shin.rotation  = Quaternion.AngleAxis(now - then, axis) * leg.Shin.rotation;
            leg.Thigh.rotation = Quaternion.FromToRotation(leg.Foot.position - hip, to - hip) * leg.Thigh.rotation;
            leg.Foot.rotation  = foot;
        }
    }
}
