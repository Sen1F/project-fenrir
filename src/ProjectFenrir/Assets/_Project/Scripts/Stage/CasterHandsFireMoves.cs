using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// Fire's moves, from the straight, explosive boxing styles: a fist from the hip, the heel of the
    /// palm, the edge of the hand, a hook, each driven by a turn of the hips. The two hands have their own takes in
    /// their own order, so left and right never mirror each other.
    /// </summary>
    internal static class CasterHandsFireMoves
    {
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static HandPose P(Vector3 at, Vector3 fingers, Vector3 palm, FingerShape shape) => new HandPose(at, fingers, palm, shape);
        private static HandPose P(Vector3 at, Vector3 fingers, Vector3 palm, FingerShape shape, Vector3 shoulder, Vector3 elbow)
            => new HandPose(at, fingers, palm, shape, shoulder, elbow);

        private static readonly Vector3 Out = V(0.62f, -0.78f, -0.05f), Low = V(0.25f, -0.97f, 0f), Tucked = V(0.10f, -0.95f, -0.30f);

        // A blow is given by where the wrist is and the way the forearm points. The wrist is locked: the fist goes on
        // along the arm, turned at most a little towards the enemy's breast.
        private static HandPose A(Vector3 at, Vector3 along, Vector3 palm, FingerShape shape, Vector3 shoulder, float bend = MostBend)
            => B(at, along, Vector3.RotateTowards(along.normalized, (Breast - at).normalized, bend * Mathf.Deg2Rad, 0f), palm, shape, shoulder);
        private static HandPose B(Vector3 at, Vector3 along, Vector3 fingers, Vector3 palm, FingerShape shape, Vector3 shoulder)
            => new HandPose(at, fingers, palm, shape, shoulder, Vector3.down) { Along = along.normalized };
        private const float MostBend = 9.5f;
        private static readonly Vector3 Breast = V(0.16f, 0f, 2.82f);     // about where it is from the caster's eyes, once they have turned with the blow

        // ── Stance ────────────────────────────────────────────────────────────
        // One hand up before the face, the other loaded at the ribs, both closed. The enemy is seen between them.

        // The stance is the chamber: from either of these a blow needs no winding up.

        private static readonly HandPose Lead    = A(V(0.110f, -0.130f, 0.440f), V(-0.20f, 0.62f, 0.76f), V(-0.95f, -0.10f, 0.20f), FingerShape.Fist, V(0.015f, -0.010f, -0.035f), 25f);
        private static readonly HandPose Chamber = A(V(0.200f, -0.190f, 0.340f), V(-0.14f, 0.42f, 0.90f), V(-0.85f, 0.45f, 0.10f), FingerShape.Fist, V(0f, 0f, -0.050f));
        /// <summary>The same fist drawn in harder, while the other one strikes.</summary>
        public static readonly HandPose Loaded   = A(V(0.210f, -0.202f, 0.292f), V(-0.14f, 0.42f, 0.90f), V(-0.75f, 0.60f, 0.10f), FingerShape.Fist, V(0.005f, 0f, -0.104f));
        public static readonly HandPose LeftWalk   = P(V(0.265f, -0.335f, 0.430f), V(-0.08f, 0.10f, 0.99f), V(-0.90f, -0.35f, 0.10f), FingerShape.Relaxed);
        public static readonly HandPose RightWalk  = P(V(0.255f, -0.305f, 0.420f), V(-0.16f, 0.22f, 0.96f), V(-0.80f, 0.55f, 0.10f), FingerShape.Relaxed);

        // The guard: a shield on the forearm, held across and away from the body; the other fist is drawn
        // back to the ribs, loaded.
        public static readonly HandPose LeftShield  = P(V(0.035f, -0.203f, 0.500f), V(-0.88f, 0.42f, 0.30f), V(-0.25f, 0.16f, -0.95f), FingerShape.Fist, V(0.01f, 0.03f, 0.08f), Out);
        public static readonly HandPose RightShield = P(V(0.050f, -0.198f, 0.495f), V(-0.84f, 0.48f, 0.28f), V(-0.30f, 0.12f, -0.95f), FingerShape.Clench, V(0.01f, 0.03f, 0.08f), Out);

        // Pouring: a palm driven forward on a long breath, braced from below.
        public static readonly HandPose LeftPour  = P(V(0.105f, -0.145f, 0.565f), V(-0.02f, 0.80f, 0.60f), V(0.02f, -0.50f, 0.86f), FingerShape.Push, V(-0.03f, 0.03f, 0.09f), Low);
        public static readonly HandPose RightPour = P(V(0.120f, -0.135f, 0.550f), V(0.22f, 0.86f, 0.46f), V(0.05f, -0.38f, 0.92f), FingerShape.Claw, V(-0.04f, 0.04f, 0.10f), Out);

        // Gathering in one hand, drawn back to the hip; in both, the heart of it between the palms.
        public static readonly HandPose LeftGather  = P(V(0.215f, -0.200f, 0.400f), V(-0.45f, 0.40f, 0.80f), V(-0.42f, 0.86f, -0.20f), FingerShape.Cup);
        public static readonly HandPose RightGather = P(V(0.250f, -0.185f, 0.365f), V(-0.40f, 0.70f, 0.59f), V(-0.80f, 0.10f, 0.55f), FingerShape.Claw, V(0.02f, 0f, -0.05f), Tucked);
        public static readonly HandPose LeftBoth    = P(V(0.115f, -0.150f, 0.455f), V(-0.30f, 0.45f, 0.84f), V(-0.55f, -0.80f, 0.20f), FingerShape.Claw, V(0f, 0.02f, 0.02f), Out);
        public static readonly HandPose RightBoth   = P(V(0.110f, -0.235f, 0.440f), V(-0.30f, 0.30f, 0.90f), V(-0.45f, 0.88f, -0.10f), FingerShape.Claw, Vector3.zero, Low);

        // Drawing: low and open, palms to the burning ground; the breath in lifts them.
        public static readonly HandPose LeftDraw   = P(V(0.300f, -0.215f, 0.470f), V(0.22f, 0.10f, 0.97f), V(-0.25f, -0.95f, 0.15f), FingerShape.Claw);
        public static readonly HandPose RightDraw  = P(V(0.285f, -0.230f, 0.455f), V(0.10f, 0.20f, 0.97f), V(-0.45f, -0.86f, 0.22f), FingerShape.Claw);
        public static readonly HandPose LeftFull   = P(V(0.255f, -0.160f, 0.455f), V(0.10f, 0.72f, 0.68f), V(-0.55f, 0.55f, -0.45f), FingerShape.Cup);
        public static readonly HandPose RightFull  = P(V(0.245f, -0.175f, 0.440f), V(-0.05f, 0.66f, 0.75f), V(-0.62f, 0.52f, -0.42f), FingerShape.Cup);

        // Hurt, and falling.
        public static readonly HandPose LeftFlung  = P(V(0.265f, -0.095f, 0.440f), V(0.45f, 0.85f, 0.20f), V(-0.30f, 0.15f, 0.94f), FingerShape.Push, V(0.03f, 0f, -0.06f), Out);
        public static readonly HandPose RightFlung = P(V(0.285f, -0.170f, 0.400f), V(0.10f, 0.70f, 0.70f), V(-0.85f, 0.40f, -0.25f), FingerShape.Clench, V(0.02f, 0f, -0.08f), Out);
        public static readonly HandPose LeftFallen  = P(V(0.300f, -0.300f, 0.480f), V(0.20f, 0.15f, 0.97f), V(-0.10f, 0.98f, -0.15f), FingerShape.Relaxed);
        public static readonly HandPose RightFallen = P(V(0.330f, -0.420f, 0.400f), V(-0.30f, -0.10f, 0.95f), V(-0.40f, -0.90f, -0.10f), FingerShape.Relaxed);

        // ── Straight blows ────────────────────────────────────────────────────

        // The rear hand's, from the ribs with the whole body: the fist turns over late, and the whole arm
        // lies along the blow.
        private static readonly HandTake Punch = new HandTake
        {
            Look = ThrownLook.Straight, Straight = true, Whip = 1.9f, Set = 8f / 60f,
            Wind = A(V(0.205f, -0.195f, 0.325f), V(-0.14f, 0.40f, 0.91f), V(-0.60f, 0.80f, 0.05f), FingerShape.Fist, V(-0.030f, 0.024f, 0f)),
            Past = A(V(0.030f, -0.110f, 0.680f), V(-0.200f, 0.092f, 0.97f), V(-0.25f, -0.95f, 0f), FingerShape.Fist, V(-0.075f, 0.066f, 0.064f)),
            Hips = V(1.0f, -4.0f, 1.2f), Weight = V(-0.015f, -0.025f, 0.080f),
        };
        // The leading hand's: from the guard, thumb up, no further back than it is.
        public static readonly HandTake Jab = new HandTake
        {
            Look = ThrownLook.Cinder, Straight = true, Whip = 1.3f, Set = 6f / 60f,
            Wind = A(V(0.114f, -0.135f, 0.430f), V(-0.20f, 0.52f, 0.83f), V(-0.95f, -0.10f, 0.20f), FingerShape.Fist, V(-0.012f, 0.020f, 0.004f)),
            Past = A(V(0.050f, -0.056f, 0.655f), V(-0.215f, 0.110f, 0.96f), V(-0.90f, -0.42f, 0f), FingerShape.Fist, V(-0.065f, 0.080f, 0.062f)),
            Hips = V(0.4f, -2.6f, 0.8f), Weight = V(-0.006f, -0.010f, 0.055f),
        };
        // The heel of the hand, fingers up.
        private static readonly HandTake PalmStrike = new HandTake
        {
            Straight = true,
            Look = ThrownLook.Bloom,
            Wind    = P(V(0.190f, -0.150f, 0.330f), V(-0.12f, 0.92f, -0.10f), V(-0.30f, 0.05f, 0.95f), FingerShape.Clench, V(0.02f, 0f, -0.04f), Tucked),
            Past    = P(V(0.050f, -0.125f, 0.590f), V(0.10f, 0.96f, 0.22f), V(0.02f, -0.20f, 0.98f), FingerShape.Push, V(-0.05f, 0.04f, 0.13f), Low),
            Hips = V(-0.4f, -1.2f, 0.3f), Weight = V(0f, 0.004f, 0.038f),
        };
        // Palm laid on its side, from the centre line: the second hand of a pair.
        private static readonly HandTake SidePalm = new HandTake
        {
            Straight = true,
            Look = ThrownLook.Bloom,
            Wind    = P(V(0.080f, -0.190f, 0.350f), V(0.55f, 0.70f, 0.30f), V(-0.45f, 0.10f, 0.88f), FingerShape.Clench, V(0f, 0f, -0.03f), Out),
            Past    = P(V(0.060f, -0.085f, 0.590f), V(0.86f, 0.42f, 0.18f), V(-0.12f, -0.12f, 0.98f), FingerShape.Push, V(-0.04f, 0.05f, 0.12f), Out),
            Hips = V(0.2f, -1.1f, -0.4f), Weight = V(0.006f, 0f, 0.036f),
        };

        // ── Across ────────────────────────────────────────────────────────────

        // Inwards, elbow high.
        private static readonly HandTake Hook = new HandTake
        {
            Straight = true,
            Look = ThrownLook.Hook,
            Wind    = P(V(0.355f, -0.060f, 0.370f), V(0.10f, 0.20f, 0.97f), V(-0.65f, -0.74f, 0.20f), FingerShape.Fist, V(0.05f, 0.02f, -0.04f), Out),
            Past    = P(V(0.065f, -0.035f, 0.555f), V(-0.72f, 0.38f, 0.58f), V(-0.30f, -0.90f, 0.20f), FingerShape.Fist, V(-0.04f, 0.06f, 0.10f), Out),
            Hips = V(0.2f, -2.2f, 1.1f), Weight = V(-0.014f, -0.004f, 0.022f),
        };
        // The same turn of the elbow on a lower line, under a raised guard.
        private static readonly HandTake LowHook = new HandTake
        {
            Straight = true,
            Look = ThrownLook.Hook,
            Wind    = P(V(0.345f, -0.165f, 0.385f), V(0.22f, 0.30f, 0.93f), V(-0.82f, -0.45f, 0.32f), FingerShape.Clench, V(0.05f, 0f, -0.04f), Out),
            Past    = P(V(0.060f, -0.105f, 0.565f), V(-0.66f, 0.44f, 0.61f), V(-0.45f, -0.84f, 0.12f), FingerShape.Fist, V(-0.04f, 0.04f, 0.10f), Out),
            Hips = V(-0.4f, -2.0f, 0.7f), Weight = V(-0.012f, 0f, 0.024f),
        };
        // Outwards with the edge of the hand, from the other shoulder through the enemy: a wing opening. The elbow
        // goes first; the hand is still pointing back when it crosses the middle, and stops as a blade, edge out.
        private static readonly HandTake WingUp = new HandTake
        {
            Look = ThrownLook.Wing, Tilt = 0.35f, Whip = 1.7f, Slow = 1.13f,
            Wind    = B(V(-0.120f, -0.085f, 0.375f), V(-0.52f, 0.82f, 0.22f), V(-0.55f, 0.82f, 0.05f), V(-0.35f, -0.20f, -0.90f), FingerShape.Blade, V(-0.050f, 0.030f, -0.020f)),
            Through = B(V(0.040f, -0.085f, 0.545f), V(-0.36f, 0.34f, 0.87f), V(-0.42f, 0.36f, 0.83f), V(-0.20f, -0.95f, 0.10f), FingerShape.Blade, V(-0.005f, 0.050f, 0.030f)),
            Past    = B(V(0.215f, -0.070f, 0.620f), V(0.16f, 0.23f, 0.96f), V(0.28f, 0.27f, 0.92f), V(-0.50f, -0.80f, 0.35f), FingerShape.Blade, V(0.045f, 0.065f, 0.060f)),
            Hips = V(-0.6f, 4.0f, -1.2f), Weight = V(0.025f, -0.004f, 0.060f),
        };
        // The other wing: from above the far shoulder and down across.
        private static readonly HandTake WingDown = new HandTake
        {
            Look = ThrownLook.Wing, Tilt = -0.40f, Whip = 1.7f, Slow = 1.13f,
            Wind    = B(V(-0.115f, -0.045f, 0.385f), V(-0.50f, 0.84f, 0.20f), V(-0.52f, 0.85f, 0.04f), V(-0.35f, -0.15f, -0.92f), FingerShape.Blade, V(-0.050f, 0.040f, -0.020f)),
            Through = B(V(0.045f, -0.080f, 0.550f), V(-0.36f, 0.32f, 0.88f), V(-0.42f, 0.30f, 0.86f), V(-0.15f, -0.97f, 0.10f), FingerShape.Blade, V(-0.005f, 0.050f, 0.030f)),
            Past    = B(V(0.225f, -0.110f, 0.610f), V(0.17f, 0.17f, 0.97f), V(0.29f, 0.16f, 0.94f), V(-0.40f, -0.90f, 0.20f), FingerShape.Blade, V(0.045f, 0.060f, 0.065f)),
            Hips = V(0.8f, 3.8f, -1.2f), Weight = V(0.025f, -0.022f, 0.060f),
        };

        // ── Rising ────────────────────────────────────────────────────────────

        private static readonly HandTake Uppercut = new HandTake
        {
            Straight = true,
            Look = ThrownLook.Wick,
            Wind    = P(V(0.200f, -0.305f, 0.385f), V(-0.10f, 0.02f, 0.99f), V(-0.30f, 0.95f, 0.05f), FingerShape.Fist, V(0.03f, -0.03f, -0.03f), Tucked),
            Past    = P(V(0.090f, -0.110f, 0.545f), V(-0.10f, 0.74f, 0.66f), V(-0.15f, 0.64f, -0.75f), FingerShape.Fist, V(-0.05f, 0.06f, 0.10f), Low),
            Hips = V(-1.8f, -1.0f, 0.5f), Weight = V(-0.004f, 0.020f, 0.024f),
        };
        // Closer to the middle, knuckles to the enemy.
        private static readonly HandTake InnerLift = new HandTake
        {
            Straight = true,
            Look = ThrownLook.Wick,
            Wind    = P(V(0.150f, -0.300f, 0.400f), V(0.05f, 0.05f, 0.99f), V(-0.75f, 0.65f, 0.05f), FingerShape.Clench, V(0.02f, -0.03f, -0.02f), Low),
            Past    = P(V(0.080f, -0.130f, 0.555f), V(-0.02f, 0.66f, 0.75f), V(-0.72f, 0.45f, -0.52f), FingerShape.Fist, V(-0.04f, 0.05f, 0.11f), Low),
            Hips = V(-1.7f, -0.7f, -0.4f), Weight = V(0.004f, 0.018f, 0.026f),
        };

        // ── Falling ───────────────────────────────────────────────────────────

        // The closed hand comes over and its fingers flick apart: the coals fly out of it.
        private static readonly HandTake Scatter = new HandTake
        {
            Straight = true,
            Look = ThrownLook.Coals,
            Wind    = P(V(0.205f, 0.070f, 0.400f), V(-0.20f, 0.93f, 0.30f), V(-0.60f, -0.35f, 0.70f), FingerShape.Fist, V(0.02f, 0.12f, 0.02f), Out),
            Past    = P(V(0.095f, -0.060f, 0.585f), V(-0.12f, 0.50f, 0.86f), V(-0.22f, -0.84f, 0.50f), FingerShape.Push, V(-0.04f, 0.06f, 0.12f), Out),
            Hips = V(2.0f, -1.0f, 0.4f), Weight = V(-0.004f, -0.026f, 0.024f),
        };
        // The same from across the body, as if sowing.
        private static readonly HandTake Sow = new HandTake
        {
            Straight = true,
            Look = ThrownLook.Coals,
            Wind    = P(V(0.020f, 0.030f, 0.420f), V(-0.55f, 0.80f, 0.24f), V(-0.30f, -0.45f, 0.84f), FingerShape.Clench, V(-0.02f, 0.10f, 0.02f), Out),
            Past    = P(V(0.100f, -0.070f, 0.585f), V(-0.02f, 0.44f, 0.90f), V(0.05f, -0.88f, 0.47f), FingerShape.Push, V(-0.02f, 0.05f, 0.12f), Out),
            Hips = V(1.7f, 0.8f, -0.4f), Weight = V(0.006f, -0.022f, 0.026f),
        };

        // ── The great ones ────────────────────────────────────────────────────

        // Both palms together, out of the hips.
        private static readonly HandTake GreatPalm = new HandTake
        {
            Straight = true,
            Wind    = P(V(0.175f, -0.195f, 0.320f), V(-0.20f, 0.80f, 0.40f), V(-0.40f, -0.20f, 0.88f), FingerShape.Claw, V(0.03f, 0f, -0.08f), Tucked),
            Past    = P(V(0.075f, -0.115f, 0.610f), V(0.28f, 0.92f, 0.20f), V(-0.02f, -0.18f, 0.98f), FingerShape.Push, V(-0.05f, 0.05f, 0.15f), Low),
            Slow = 1.25f, Set = 0.300f, Hips = V(1.2f, 0f, 0f), Weight = V(0f, -0.012f, 0.040f),
        };

        // ── The parry: the forearm goes up, and three claws of fire rake along the blade ──

        private static readonly HandTake TalonOut = new HandTake
        {
            Wind    = P(V(0.040f, -0.130f, 0.430f), V(-0.40f, 0.88f, 0.26f), V(-0.40f, -0.10f, -0.91f), FingerShape.Clench, V(-0.03f, 0.02f, 0.03f), Out),
            Through = P(V(0.165f, -0.030f, 0.530f), V(0.08f, 0.95f, 0.30f), V(-0.42f, -0.20f, 0.88f), FingerShape.Claw, V(0.01f, 0.06f, 0.11f), Out),
            Past    = P(V(0.310f, -0.115f, 0.460f), V(0.48f, 0.78f, 0.40f), V(-0.30f, -0.35f, 0.89f), FingerShape.Claw, V(0.05f, 0.03f, 0.05f), Out),
            Hips = V(0f, 1.8f, -0.9f), Weight = V(0.010f, 0f, 0.030f), Set = 0.140f,
        };
        private static readonly HandTake TalonIn = new HandTake
        {
            Wind    = P(V(0.260f, -0.110f, 0.430f), V(0.12f, 0.95f, 0.28f), V(-0.75f, -0.05f, 0.66f), FingerShape.Clench, V(0.03f, 0.02f, 0.02f), Out),
            Through = P(V(0.090f, -0.030f, 0.530f), V(-0.10f, 0.95f, 0.30f), V(-0.62f, -0.18f, 0.76f), FingerShape.Claw, V(-0.02f, 0.06f, 0.11f), Out),
            Past    = P(V(-0.060f, -0.120f, 0.470f), V(-0.52f, 0.76f, 0.39f), V(-0.72f, -0.30f, 0.62f), FingerShape.Claw, V(-0.06f, 0.03f, 0.06f), Out),
            Hips = V(0f, -1.8f, 0.9f), Weight = V(-0.010f, 0f, 0.030f), Set = 0.140f,
        };
        // Under a falling blade: the forearm lies across, the claws go up over it.
        private static readonly HandTake TalonUp = new HandTake
        {
            Wind    = P(V(0.130f, -0.180f, 0.430f), V(-0.62f, 0.66f, 0.42f), V(-0.10f, -0.50f, 0.86f), FingerShape.Clench, V(-0.02f, 0f, 0.03f), Out),
            Through = P(V(0.140f, -0.035f, 0.525f), V(-0.66f, 0.70f, 0.28f), V(-0.12f, -0.42f, 0.90f), FingerShape.Claw, V(-0.02f, 0.10f, 0.10f), Out),
            Past    = P(V(0.225f, -0.005f, 0.480f), V(-0.30f, 0.90f, 0.30f), V(-0.10f, -0.36f, 0.93f), FingerShape.Claw, V(0f, 0.10f, 0.06f), Out),
            Hips = V(-1.4f, 0f, 0.6f), Weight = V(0f, 0.014f, 0.026f), Set = 0.140f,
        };
        private static readonly HandTake TalonDown = new HandTake
        {
            Wind    = P(V(0.140f, -0.050f, 0.430f), V(-0.40f, 0.78f, 0.48f), V(-0.50f, -0.60f, 0.62f), FingerShape.Clench, V(0f, 0.04f, 0.02f), Out),
            Through = P(V(0.120f, -0.170f, 0.540f), V(-0.40f, 0.30f, 0.87f), V(-0.15f, -0.95f, 0.26f), FingerShape.Claw, V(-0.02f, -0.02f, 0.10f), Out),
            Past    = P(V(0.200f, -0.215f, 0.490f), V(-0.10f, 0.20f, 0.97f), V(-0.10f, -0.98f, 0.15f), FingerShape.Claw, V(0f, -0.02f, 0.06f), Out),
            Hips = V(1.4f, 0.4f, 0f), Weight = V(0f, -0.022f, 0.022f), Set = 0.140f,
        };

        // ── Which hand does what, in which order ──────────────────────────────

        public static readonly HandTake[] Heavies = { Punch, PalmStrike, Punch, SidePalm };
        private static readonly HandTake[] LeftIn  = { LowHook, Hook },    RightIn  = { Hook, LowHook };
        private static readonly HandTake[] LeftOut = { WingDown, WingUp }, RightOut = { WingUp, WingDown };
        private static readonly HandTake[] LeftUp  = { InnerLift, Uppercut }, RightUp = { Uppercut, InnerLift };
        private static readonly HandTake[] LeftDown = { Sow, Scatter }, RightDown = { Scatter, Sow };
        private static readonly HandTake[] Both = { GreatPalm };

        public static HandTake[] For(CasterHandsArm arm, CastKind kind, Slash way)
        {
            bool left = arm.Index == 0;
            if (kind == CastKind.Great || kind == CastKind.Burst) return Both;
            return way switch
            {
                Slash.Up   => left ? LeftUp : RightUp,
                Slash.Down => left ? LeftDown : RightDown,
                // Inwards for the right hand is to the left of the screen, and the other way round.
                Slash.Left => left ? LeftOut : RightIn,
                _          => left ? LeftIn : RightOut,
            };
        }

        public static HandPose Waits(bool leads) => leads ? Lead : Chamber;

        // The claws go against the blade, so which way the arm goes depends on which arm it is.
        public static HandTake Parry(CasterHandsArm arm, Blow blow) => blow switch
        {
            Blow.Overhead => TalonUp,
            Blow.Heavy    => TalonUp,
            Blow.Low      => TalonDown,
            Blow.Left     => arm.Side < 0f ? TalonOut : TalonIn,
            Blow.Right    => arm.Side < 0f ? TalonIn : TalonOut,
            _             => TalonOut,
        };
    }
}
