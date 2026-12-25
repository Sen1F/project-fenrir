using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// Fire's moves, from the straight, explosive boxing styles: a fist from the hip, the heel of the
    /// palm, a backfist, a hook, each driven by a turn of the hips. The two hands have their own takes in
    /// their own order, so left and right never mirror each other.
    /// </summary>
    internal static class CasterHandsFireMoves
    {
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static HandPose P(Vector3 at, Vector3 fingers, Vector3 palm, FingerShape shape) => new HandPose(at, fingers, palm, shape);
        private static HandPose P(Vector3 at, Vector3 fingers, Vector3 palm, FingerShape shape, Vector3 shoulder, Vector3 elbow)
            => new HandPose(at, fingers, palm, shape, shoulder, elbow);

        private static readonly Vector3 Out = V(0.62f, -0.78f, -0.05f), Low = V(0.25f, -0.97f, 0f), Tucked = V(0.10f, -0.95f, -0.30f);

        // ── Stance ────────────────────────────────────────────────────────────
        // The left hand leads, the right waits by the ribs.

        public static readonly HandPose LeftReady  = P(V(0.185f, -0.185f, 0.485f), V(-0.10f, 0.82f, 0.56f), V(-0.74f, -0.06f, 0.67f), FingerShape.Claw);
        public static readonly HandPose RightReady = P(V(0.225f, -0.225f, 0.430f), V(-0.34f, 0.70f, 0.63f), V(-0.72f, 0.26f, 0.64f), FingerShape.Cup);
        public static readonly HandPose LeftWalk   = P(V(0.265f, -0.335f, 0.430f), V(-0.08f, 0.10f, 0.99f), V(-0.90f, -0.35f, 0.10f), FingerShape.Relaxed);
        public static readonly HandPose RightWalk  = P(V(0.255f, -0.305f, 0.420f), V(-0.16f, 0.22f, 0.96f), V(-0.80f, 0.55f, 0.10f), FingerShape.Relaxed);

        // The guard: a shield on the forearm, held across and away from the body; the other fist is drawn
        // back to the ribs, loaded.
        public static readonly HandPose LeftShield  = P(V(0.035f, -0.172f, 0.500f), V(-0.74f, 0.58f, 0.34f), V(-0.25f, 0.16f, -0.95f), FingerShape.Fist, V(0.01f, 0.03f, 0.08f), Out);
        public static readonly HandPose RightShield = P(V(0.050f, -0.165f, 0.495f), V(-0.66f, 0.68f, 0.32f), V(-0.30f, 0.12f, -0.95f), FingerShape.Clench, V(0.01f, 0.03f, 0.08f), Out);
        public static readonly HandPose LeftBehind  = P(V(0.215f, -0.205f, 0.385f), V(-0.12f, 0.72f, 0.68f), V(-0.90f, 0.02f, 0.10f), FingerShape.Clench);
        public static readonly HandPose RightBehind = P(V(0.245f, -0.210f, 0.365f), V(-0.18f, 0.62f, 0.76f), V(-0.80f, 0.40f, -0.10f), FingerShape.Fist);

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

        // From the hip, turning over as it goes: palm up at the ribs, knuckles up at the end.
        private static readonly HandTake Punch = new HandTake
        {
            Wind    = P(V(0.225f, -0.205f, 0.300f), V(-0.10f, 0.12f, 0.98f), V(-0.25f, 0.95f, -0.15f), FingerShape.Fist, V(0.03f, 0f, -0.06f), Tucked),
            Through = P(V(0.055f, -0.080f, 0.605f), V(-0.24f, 0.44f, 0.87f), V(-0.12f, -0.89f, 0.42f), FingerShape.Fist, V(-0.06f, 0.05f, 0.14f), Low),
            Past    = P(V(0.070f, -0.110f, 0.555f), V(-0.24f, 0.52f, 0.82f), V(-0.42f, -0.78f, 0.40f), FingerShape.Clench, V(-0.04f, 0.03f, 0.09f), Low),
            Hips = V(0.3f, -1.5f, 0.7f), Weight = V(-0.008f, -0.008f, 0.040f),
        };
        // The leading hand's: short, upright, straight off the stance.
        private static readonly HandTake Jab = new HandTake
        {
            Wind    = P(V(0.175f, -0.150f, 0.400f), V(-0.15f, 0.30f, 0.94f), V(-0.95f, 0.05f, -0.15f), FingerShape.Clench, V(0.01f, 0f, -0.02f), Low),
            Through = P(V(0.075f, -0.065f, 0.610f), V(-0.22f, 0.44f, 0.87f), V(-0.96f, -0.14f, -0.20f), FingerShape.Fist, V(-0.04f, 0.05f, 0.13f), Low),
            Past    = P(V(0.120f, -0.120f, 0.530f), V(-0.18f, 0.60f, 0.78f), V(-0.93f, -0.05f, -0.10f), FingerShape.Clench, V(-0.02f, 0.02f, 0.06f), Low),
            WindHz = 13f, ThroughHz = 14f, Slow = 0.85f, Stays = 0.20f, Hips = V(0.2f, -0.8f, 0.3f), Weight = V(0f, -0.004f, 0.026f),
        };
        // The heel of the hand, fingers up.
        private static readonly HandTake PalmStrike = new HandTake
        {
            Wind    = P(V(0.190f, -0.150f, 0.330f), V(-0.12f, 0.92f, -0.10f), V(-0.30f, 0.05f, 0.95f), FingerShape.Cup, V(0.02f, 0f, -0.04f), Tucked),
            Through = P(V(0.050f, -0.125f, 0.590f), V(0.10f, 0.96f, 0.22f), V(0.02f, -0.20f, 0.98f), FingerShape.Push, V(-0.05f, 0.04f, 0.13f), Low),
            Past    = P(V(0.075f, -0.150f, 0.540f), V(0.02f, 0.86f, 0.50f), V(-0.10f, -0.45f, 0.89f), FingerShape.Claw, V(-0.03f, 0.02f, 0.08f), Low),
            Hips = V(-0.4f, -1.2f, 0.3f), Weight = V(0f, 0.004f, 0.038f),
        };
        // Palm laid on its side, from the centre line: the second hand of a pair.
        private static readonly HandTake SidePalm = new HandTake
        {
            Wind    = P(V(0.080f, -0.190f, 0.350f), V(0.55f, 0.70f, 0.30f), V(-0.45f, 0.10f, 0.88f), FingerShape.Cup, V(0f, 0f, -0.03f), Out),
            Through = P(V(0.060f, -0.085f, 0.590f), V(0.86f, 0.42f, 0.18f), V(-0.12f, -0.12f, 0.98f), FingerShape.Push, V(-0.04f, 0.05f, 0.12f), Out),
            Past    = P(V(0.110f, -0.115f, 0.535f), V(0.62f, 0.66f, 0.40f), V(-0.30f, -0.20f, 0.93f), FingerShape.Claw, V(-0.02f, 0.02f, 0.07f), Out),
            Hips = V(0.2f, -1.1f, -0.4f), Weight = V(0.006f, 0f, 0.036f),
        };

        // ── Across ────────────────────────────────────────────────────────────

        // Inwards, elbow high.
        private static readonly HandTake Hook = new HandTake
        {
            Wind    = P(V(0.355f, -0.060f, 0.370f), V(0.10f, 0.20f, 0.97f), V(-0.65f, -0.74f, 0.20f), FingerShape.Fist, V(0.05f, 0.02f, -0.04f), Out),
            Through = P(V(0.065f, -0.035f, 0.555f), V(-0.72f, 0.38f, 0.58f), V(-0.30f, -0.90f, 0.20f), FingerShape.Fist, V(-0.04f, 0.06f, 0.10f), Out),
            Past    = P(V(-0.085f, -0.120f, 0.440f), V(-0.84f, 0.46f, 0.28f), V(-0.36f, -0.80f, -0.35f), FingerShape.Clench, V(-0.08f, 0.04f, 0.08f), Out),
            Hips = V(0.2f, -2.2f, 1.1f), Weight = V(-0.014f, -0.004f, 0.022f),
        };
        // Inwards, open hand, low to high through the middle.
        private static readonly HandTake Slap = new HandTake
        {
            Wind    = P(V(0.330f, -0.190f, 0.400f), V(0.45f, 0.45f, 0.77f), V(-0.85f, 0.15f, 0.42f), FingerShape.Blade, V(0.04f, 0f, -0.03f), Low),
            Through = P(V(0.045f, -0.095f, 0.575f), V(-0.12f, 0.50f, 0.86f), V(-0.97f, 0.10f, -0.18f), FingerShape.Blade, V(-0.05f, 0.04f, 0.10f), Low),
            Past    = P(V(-0.120f, -0.090f, 0.480f), V(-0.72f, 0.62f, 0.32f), V(-0.55f, -0.20f, -0.81f), FingerShape.Relaxed, V(-0.08f, 0.04f, 0.07f), Low),
            Hips = V(-0.3f, -1.9f, 0.6f), Weight = V(-0.012f, 0f, 0.024f),
        };
        // Outwards, knuckles first, out of the crossed arm.
        private static readonly HandTake Backfist = new HandTake
        {
            Wind    = P(V(-0.090f, -0.110f, 0.375f), V(-0.72f, 0.60f, 0.34f), V(-0.20f, -0.45f, -0.87f), FingerShape.Fist, V(-0.05f, 0.02f, 0.03f), Out),
            Through = P(V(0.130f, -0.045f, 0.575f), V(0.10f, 0.58f, 0.80f), V(-0.90f, -0.30f, 0.32f), FingerShape.Fist, V(0f, 0.05f, 0.11f), Out),
            Past    = P(V(0.330f, -0.080f, 0.465f), V(0.66f, 0.58f, 0.47f), V(-0.60f, 0.05f, 0.80f), FingerShape.Clench, V(0.05f, 0.03f, 0.04f), Out),
            Hips = V(0.1f, 2.0f, -0.9f), Weight = V(0.012f, -0.004f, 0.020f),
        };
        // Outwards with the edge of the hand, palm down.
        private static readonly HandTake EdgeOut = new HandTake
        {
            Wind    = P(V(-0.130f, -0.075f, 0.395f), V(-0.70f, 0.62f, 0.35f), V(-0.35f, -0.70f, -0.62f), FingerShape.Blade, V(-0.05f, 0.02f, 0.03f), Out),
            Through = P(V(0.110f, -0.070f, 0.580f), V(0.05f, 0.22f, 0.97f), V(-0.20f, -0.95f, 0.22f), FingerShape.Blade, V(0f, 0.04f, 0.11f), Out),
            Past    = P(V(0.340f, -0.120f, 0.480f), V(0.74f, 0.16f, 0.65f), V(-0.10f, -0.97f, 0.22f), FingerShape.Relaxed, V(0.05f, 0.02f, 0.04f), Out),
            Hips = V(0.2f, 1.7f, -0.5f), Weight = V(0.010f, -0.006f, 0.022f),
        };

        // ── Rising ────────────────────────────────────────────────────────────

        private static readonly HandTake Uppercut = new HandTake
        {
            Wind    = P(V(0.200f, -0.305f, 0.385f), V(-0.10f, 0.02f, 0.99f), V(-0.30f, 0.95f, 0.05f), FingerShape.Fist, V(0.03f, -0.03f, -0.03f), Tucked),
            Through = P(V(0.090f, -0.110f, 0.545f), V(-0.10f, 0.74f, 0.66f), V(-0.15f, 0.64f, -0.75f), FingerShape.Fist, V(-0.05f, 0.06f, 0.10f), Low),
            Past    = P(V(0.080f, 0.045f, 0.450f), V(-0.12f, 0.98f, 0.10f), V(-0.20f, 0.05f, -0.97f), FingerShape.Clench, V(-0.05f, 0.10f, 0.08f), Low),
            Hips = V(-1.8f, -1.0f, 0.5f), Weight = V(-0.004f, 0.020f, 0.024f),
        };
        // The palm scoops the fire off the ground and throws it up.
        private static readonly HandTake Scoop = new HandTake
        {
            Wind    = P(V(0.255f, -0.300f, 0.430f), V(0.15f, -0.20f, 0.97f), V(-0.35f, 0.88f, 0.30f), FingerShape.Cup, V(0.03f, -0.03f, 0f), Low),
            Through = P(V(0.115f, -0.120f, 0.585f), V(-0.05f, 0.34f, 0.94f), V(-0.20f, 0.92f, -0.33f), FingerShape.Push, V(-0.03f, 0.05f, 0.11f), Low),
            Past    = P(V(0.150f, 0.070f, 0.490f), V(0.10f, 0.92f, 0.38f), V(-0.35f, 0.35f, -0.87f), FingerShape.Claw, V(-0.02f, 0.10f, 0.08f), Low),
            Hips = V(-1.6f, -0.6f, -0.4f), Weight = V(0.004f, 0.018f, 0.026f),
        };

        // ── Falling ───────────────────────────────────────────────────────────

        private static readonly HandTake Hammer = new HandTake
        {
            Wind    = P(V(0.205f, 0.085f, 0.400f), V(-0.20f, 0.93f, 0.30f), V(-0.95f, -0.15f, -0.10f), FingerShape.Fist, V(0.02f, 0.12f, 0.02f), Out),
            Through = P(V(0.090f, -0.055f, 0.580f), V(-0.18f, 0.52f, 0.84f), V(-0.97f, -0.05f, -0.18f), FingerShape.Fist, V(-0.04f, 0.06f, 0.12f), Out),
            Past    = P(V(0.075f, -0.235f, 0.500f), V(-0.20f, 0.22f, 0.95f), V(-0.95f, -0.22f, -0.15f), FingerShape.Clench, V(-0.03f, -0.02f, 0.09f), Low),
            Hips = V(2.0f, -1.0f, 0.4f), Weight = V(-0.004f, -0.026f, 0.024f),
        };
        // Palm pressed down and forward, as if closing a lid.
        private static readonly HandTake Press = new HandTake
        {
            Wind    = P(V(0.225f, 0.060f, 0.420f), V(-0.35f, 0.88f, 0.30f), V(-0.35f, -0.42f, 0.84f), FingerShape.Claw, V(0.02f, 0.10f, 0.01f), Out),
            Through = P(V(0.085f, -0.060f, 0.590f), V(-0.20f, 0.60f, 0.77f), V(-0.15f, -0.76f, 0.63f), FingerShape.Push, V(-0.03f, 0.06f, 0.12f), Out),
            Past    = P(V(0.095f, -0.220f, 0.530f), V(-0.30f, 0.12f, 0.94f), V(-0.10f, -0.98f, 0.10f), FingerShape.Claw, V(-0.03f, -0.02f, 0.09f), Out),
            Hips = V(1.8f, -0.7f, -0.3f), Weight = V(0.004f, -0.024f, 0.026f),
        };

        // ── The great ones ────────────────────────────────────────────────────

        // Both palms together, out of the hips.
        private static readonly HandTake GreatPalm = new HandTake
        {
            Wind    = P(V(0.175f, -0.195f, 0.320f), V(-0.20f, 0.80f, 0.40f), V(-0.40f, -0.20f, 0.88f), FingerShape.Claw, V(0.03f, 0f, -0.08f), Tucked),
            Through = P(V(0.075f, -0.115f, 0.610f), V(0.28f, 0.92f, 0.20f), V(-0.02f, -0.18f, 0.98f), FingerShape.Push, V(-0.05f, 0.05f, 0.15f), Low),
            Past    = P(V(0.105f, -0.145f, 0.560f), V(0.16f, 0.82f, 0.54f), V(-0.10f, -0.48f, 0.87f), FingerShape.Claw, V(-0.03f, 0.02f, 0.10f), Low),
            WindHz = 8f, ThroughHz = 13f, PastHz = 4.5f, Slow = 1.25f, Stays = 0.55f, Hips = V(1.2f, 0f, 0f), Weight = V(0f, -0.012f, 0.040f),
        };

        // ── The parry: a burst from the forearm, against the way the blow comes ──

        private static readonly HandTake SplitOut = new HandTake
        {
            Wind    = P(V(0.040f, -0.150f, 0.420f), V(-0.45f, 0.86f, 0.22f), V(-0.40f, -0.10f, -0.91f), FingerShape.Fist, V(-0.03f, 0f, 0.02f), Out),
            Through = P(V(0.185f, -0.055f, 0.510f), V(0.12f, 0.96f, 0.24f), V(-0.55f, 0.05f, 0.83f), FingerShape.Fist, V(0.02f, 0.05f, 0.10f), Out),
            Past    = P(V(0.275f, -0.080f, 0.460f), V(0.30f, 0.90f, 0.30f), V(-0.50f, 0f, 0.86f), FingerShape.Claw, V(0.04f, 0.03f, 0.05f), Out),
            Hips = V(0f, 1.6f, -0.8f), Weight = V(0.010f, 0f, 0.030f), Stays = 0.22f,
        };
        private static readonly HandTake SplitUp = new HandTake
        {
            Wind    = P(V(0.120f, -0.190f, 0.420f), V(-0.80f, 0.45f, 0.38f), V(-0.10f, -0.62f, 0.78f), FingerShape.Fist, V(-0.02f, 0f, 0.02f), Out),
            Through = P(V(0.080f, 0.035f, 0.510f), V(-0.90f, 0.32f, 0.28f), V(-0.10f, -0.60f, 0.79f), FingerShape.Fist, V(-0.02f, 0.10f, 0.10f), Out),
            Past    = P(V(0.120f, 0.065f, 0.470f), V(-0.74f, 0.58f, 0.34f), V(-0.10f, -0.45f, 0.88f), FingerShape.Claw, V(0f, 0.10f, 0.06f), Out),
            Hips = V(-1.4f, 0f, 0.6f), Weight = V(0f, 0.014f, 0.026f), Stays = 0.22f,
        };
        private static readonly HandTake SplitDown = new HandTake
        {
            Wind    = P(V(0.140f, -0.060f, 0.420f), V(-0.50f, 0.70f, 0.50f), V(-0.60f, -0.70f, 0.38f), FingerShape.Clench, V(0f, 0.04f, 0.02f), Out),
            Through = P(V(0.120f, -0.205f, 0.530f), V(-0.55f, 0.02f, 0.83f), V(-0.10f, -0.98f, -0.05f), FingerShape.Fist, V(-0.02f, -0.02f, 0.10f), Out),
            Past    = P(V(0.170f, -0.235f, 0.490f), V(-0.30f, 0.05f, 0.95f), V(-0.10f, -0.99f, 0f), FingerShape.Claw, V(0f, -0.02f, 0.06f), Out),
            Hips = V(1.4f, 0.4f, 0f), Weight = V(0f, -0.022f, 0.022f), Stays = 0.22f,
        };

        // ── Which hand does what, in which order ──────────────────────────────

        private static readonly HandTake[] LeftStraight = { Jab, SidePalm, Punch }, RightStraight = { Punch, PalmStrike, Jab };
        private static readonly HandTake[] LeftIn  = { Slap, Hook },    RightIn  = { Hook, Slap };
        private static readonly HandTake[] LeftOut = { EdgeOut, Backfist }, RightOut = { Backfist, EdgeOut };
        private static readonly HandTake[] LeftUp  = { Scoop, Uppercut }, RightUp = { Uppercut, Scoop };
        private static readonly HandTake[] LeftDown = { Press, Hammer }, RightDown = { Hammer, Press };
        private static readonly HandTake[] Both = { GreatPalm };

        public static HandTake[] For(CasterHandsArm arm, CastKind kind, Slash way)
        {
            bool left = arm.Index == 0;
            if (kind == CastKind.Great || kind == CastKind.Burst) return Both;
            if (kind == CastKind.Bolt) return left ? LeftStraight : RightStraight;
            return way switch
            {
                Slash.Up   => left ? LeftUp : RightUp,
                Slash.Down => left ? LeftDown : RightDown,
                // Inwards for the right hand is to the left of the screen, and the other way round.
                Slash.Left => left ? LeftOut : RightIn,
                _          => left ? LeftIn : RightOut,
            };
        }

        public static HandTake Parry(CasterHandsArm arm, Blow blow) => blow switch
        {
            Blow.Overhead => SplitUp,
            Blow.Heavy    => SplitUp,
            Blow.Low      => SplitDown,
            _             => SplitOut,
        };
    }
}
