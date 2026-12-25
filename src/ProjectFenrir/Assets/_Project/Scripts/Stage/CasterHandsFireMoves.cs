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

        // ── Stance ────────────────────────────────────────────────────────────
        // The left hand leads, the right waits by the ribs.

        public static readonly HandPose LeftReady  = P(V(0.185f, -0.185f, 0.485f), V(-0.10f, 0.82f, 0.56f), V(-0.74f, -0.06f, 0.67f), FingerShape.Claw);
        public static readonly HandPose RightReady = P(V(0.225f, -0.225f, 0.430f), V(-0.34f, 0.70f, 0.63f), V(-0.72f, 0.26f, 0.64f), FingerShape.Cup);
        public static readonly HandPose LeftWalk   = P(V(0.265f, -0.335f, 0.430f), V(-0.08f, 0.10f, 0.99f), V(-0.90f, -0.35f, 0.10f), FingerShape.Relaxed);
        public static readonly HandPose RightWalk  = P(V(0.255f, -0.305f, 0.420f), V(-0.16f, 0.22f, 0.96f), V(-0.80f, 0.55f, 0.10f), FingerShape.Relaxed);

        // The guard: a shield on the forearm, held across and away from the body; the other fist is drawn
        // back to the ribs, loaded.
        public static readonly HandPose LeftShield  = P(V(0.035f, -0.203f, 0.500f), V(-0.88f, 0.42f, 0.30f), V(-0.25f, 0.16f, -0.95f), FingerShape.Fist, V(0.01f, 0.03f, 0.08f), Out);
        public static readonly HandPose RightShield = P(V(0.050f, -0.198f, 0.495f), V(-0.84f, 0.48f, 0.28f), V(-0.30f, 0.12f, -0.95f), FingerShape.Clench, V(0.01f, 0.03f, 0.08f), Out);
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
            Look = ThrownLook.Straight,
            Wind    = P(V(0.225f, -0.205f, 0.300f), V(-0.10f, 0.12f, 0.98f), V(-0.25f, 0.95f, -0.15f), FingerShape.Fist, V(0.03f, 0f, -0.06f), Tucked),
            Through = P(V(0.055f, -0.080f, 0.605f), V(-0.24f, 0.44f, 0.87f), V(-0.12f, -0.89f, 0.42f), FingerShape.Fist, V(-0.06f, 0.05f, 0.14f), Low),
            Past    = P(V(0.070f, -0.110f, 0.555f), V(-0.24f, 0.52f, 0.82f), V(-0.42f, -0.78f, 0.40f), FingerShape.Clench, V(-0.04f, 0.03f, 0.09f), Low),
            Hips = V(0.4f, -2.4f, 0.9f), Weight = V(-0.010f, -0.010f, 0.050f),
        };
        // The leading hand's: short, upright, straight off the stance.
        private static readonly HandTake Jab = new HandTake
        {
            Look = ThrownLook.Cinder,
            Wind    = P(V(0.175f, -0.150f, 0.400f), V(-0.15f, 0.30f, 0.94f), V(-0.95f, 0.05f, -0.15f), FingerShape.Clench, V(0.01f, 0f, -0.02f), Low),
            Through = P(V(0.075f, -0.065f, 0.610f), V(-0.22f, 0.44f, 0.87f), V(-0.96f, -0.14f, -0.20f), FingerShape.Fist, V(-0.04f, 0.05f, 0.13f), Low),
            Past    = P(V(0.120f, -0.120f, 0.530f), V(-0.18f, 0.60f, 0.78f), V(-0.93f, -0.05f, -0.10f), FingerShape.Clench, V(-0.02f, 0.02f, 0.06f), Low),
            WindHz = 14f, ThroughHz = 16f, PastHz = 8f, Slow = 0.80f, Stays = 0.12f, Hips = V(0.2f, -0.8f, 0.3f), Weight = V(0f, -0.004f, 0.026f),
        };
        // The heel of the hand, fingers up.
        private static readonly HandTake PalmStrike = new HandTake
        {
            Look = ThrownLook.Bloom,
            Wind    = P(V(0.190f, -0.150f, 0.330f), V(-0.12f, 0.92f, -0.10f), V(-0.30f, 0.05f, 0.95f), FingerShape.Clench, V(0.02f, 0f, -0.04f), Tucked),
            Through = P(V(0.050f, -0.125f, 0.590f), V(0.10f, 0.96f, 0.22f), V(0.02f, -0.20f, 0.98f), FingerShape.Push, V(-0.05f, 0.04f, 0.13f), Low),
            Past    = P(V(0.075f, -0.150f, 0.540f), V(0.02f, 0.86f, 0.50f), V(-0.10f, -0.45f, 0.89f), FingerShape.Claw, V(-0.03f, 0.02f, 0.08f), Low),
            Hips = V(-0.4f, -1.2f, 0.3f), Weight = V(0f, 0.004f, 0.038f),
        };
        // Palm laid on its side, from the centre line: the second hand of a pair.
        private static readonly HandTake SidePalm = new HandTake
        {
            Look = ThrownLook.Bloom,
            Wind    = P(V(0.080f, -0.190f, 0.350f), V(0.55f, 0.70f, 0.30f), V(-0.45f, 0.10f, 0.88f), FingerShape.Clench, V(0f, 0f, -0.03f), Out),
            Through = P(V(0.060f, -0.085f, 0.590f), V(0.86f, 0.42f, 0.18f), V(-0.12f, -0.12f, 0.98f), FingerShape.Push, V(-0.04f, 0.05f, 0.12f), Out),
            Past    = P(V(0.110f, -0.115f, 0.535f), V(0.62f, 0.66f, 0.40f), V(-0.30f, -0.20f, 0.93f), FingerShape.Claw, V(-0.02f, 0.02f, 0.07f), Out),
            Hips = V(0.2f, -1.1f, -0.4f), Weight = V(0.006f, 0f, 0.036f),
        };

        // ── Across ────────────────────────────────────────────────────────────

        // Inwards, elbow high.
        private static readonly HandTake Hook = new HandTake
        {
            Look = ThrownLook.Hook,
            Wind    = P(V(0.355f, -0.060f, 0.370f), V(0.10f, 0.20f, 0.97f), V(-0.65f, -0.74f, 0.20f), FingerShape.Fist, V(0.05f, 0.02f, -0.04f), Out),
            Through = P(V(0.065f, -0.035f, 0.555f), V(-0.72f, 0.38f, 0.58f), V(-0.30f, -0.90f, 0.20f), FingerShape.Fist, V(-0.04f, 0.06f, 0.10f), Out),
            Past    = P(V(-0.015f, -0.075f, 0.470f), V(-0.84f, 0.46f, 0.28f), V(-0.36f, -0.80f, -0.35f), FingerShape.Clench, V(-0.08f, 0.04f, 0.08f), Out),
            Stays = 0.16f, Hips = V(0.2f, -2.2f, 1.1f), Weight = V(-0.014f, -0.004f, 0.022f),
        };
        // The same turn of the elbow on a lower line, under a raised guard.
        private static readonly HandTake LowHook = new HandTake
        {
            Look = ThrownLook.Hook,
            Wind    = P(V(0.345f, -0.165f, 0.385f), V(0.22f, 0.30f, 0.93f), V(-0.82f, -0.45f, 0.32f), FingerShape.Clench, V(0.05f, 0f, -0.04f), Out),
            Through = P(V(0.060f, -0.105f, 0.565f), V(-0.66f, 0.44f, 0.61f), V(-0.45f, -0.84f, 0.12f), FingerShape.Fist, V(-0.04f, 0.04f, 0.10f), Out),
            Past    = P(V(-0.020f, -0.050f, 0.480f), V(-0.80f, 0.54f, 0.26f), V(-0.42f, -0.74f, -0.40f), FingerShape.Clench, V(-0.08f, 0.04f, 0.08f), Out),
            Stays = 0.16f, Hips = V(-0.4f, -2.0f, 0.7f), Weight = V(-0.012f, 0f, 0.024f),
        };
        // Outwards with the edge of the hand, from the far hip up: a wing opening.
        private static readonly HandTake WingUp = new HandTake
        {
            Look = ThrownLook.Wing, Tilt = 0.55f,
            Wind    = P(V(-0.060f, -0.170f, 0.420f), V(-0.72f, 0.36f, 0.59f), V(-0.30f, -0.70f, -0.62f), FingerShape.Blade, V(-0.05f, 0f, 0.03f), Out),
            Through = P(V(0.105f, -0.080f, 0.580f), V(0.05f, 0.42f, 0.91f), V(-0.35f, -0.85f, 0.40f), FingerShape.Blade, V(0f, 0.05f, 0.11f), Out),
            Past    = P(V(0.285f, -0.010f, 0.490f), V(0.62f, 0.66f, 0.42f), V(-0.40f, -0.62f, 0.68f), FingerShape.Blade, V(0.05f, 0.06f, 0.04f), Out),
            Hips = V(-0.7f, 2.0f, -0.9f), Weight = V(0.012f, 0.006f, 0.020f),
        };
        // The other wing: from the far shoulder down.
        private static readonly HandTake WingDown = new HandTake
        {
            Look = ThrownLook.Wing, Tilt = -0.50f,
            Wind    = P(V(-0.080f, -0.025f, 0.420f), V(-0.66f, 0.70f, 0.28f), V(-0.35f, -0.62f, -0.70f), FingerShape.Blade, V(-0.05f, 0.05f, 0.03f), Out),
            Through = P(V(0.115f, -0.085f, 0.580f), V(0.05f, 0.26f, 0.96f), V(-0.20f, -0.94f, 0.26f), FingerShape.Blade, V(0f, 0.04f, 0.11f), Out),
            Past    = P(V(0.290f, -0.180f, 0.490f), V(0.70f, 0.08f, 0.71f), V(-0.10f, -0.98f, 0.18f), FingerShape.Blade, V(0.05f, 0f, 0.04f), Out),
            Hips = V(0.9f, 1.8f, -0.4f), Weight = V(0.010f, -0.010f, 0.022f),
        };

        // ── Rising ────────────────────────────────────────────────────────────

        private static readonly HandTake Uppercut = new HandTake
        {
            Look = ThrownLook.Wick,
            Wind    = P(V(0.200f, -0.305f, 0.385f), V(-0.10f, 0.02f, 0.99f), V(-0.30f, 0.95f, 0.05f), FingerShape.Fist, V(0.03f, -0.03f, -0.03f), Tucked),
            Through = P(V(0.090f, -0.110f, 0.545f), V(-0.10f, 0.74f, 0.66f), V(-0.15f, 0.64f, -0.75f), FingerShape.Fist, V(-0.05f, 0.06f, 0.10f), Low),
            Past    = P(V(0.150f, -0.015f, 0.470f), V(-0.12f, 0.98f, 0.10f), V(-0.20f, 0.05f, -0.97f), FingerShape.Clench, V(-0.05f, 0.10f, 0.08f), Low),
            Stays = 0.15f, Hips = V(-1.8f, -1.0f, 0.5f), Weight = V(-0.004f, 0.020f, 0.024f),
        };
        // Closer to the middle, knuckles to the enemy.
        private static readonly HandTake InnerLift = new HandTake
        {
            Look = ThrownLook.Wick,
            Wind    = P(V(0.150f, -0.300f, 0.400f), V(0.05f, 0.05f, 0.99f), V(-0.75f, 0.65f, 0.05f), FingerShape.Clench, V(0.02f, -0.03f, -0.02f), Low),
            Through = P(V(0.080f, -0.130f, 0.555f), V(-0.02f, 0.66f, 0.75f), V(-0.72f, 0.45f, -0.52f), FingerShape.Fist, V(-0.04f, 0.05f, 0.11f), Low),
            Past    = P(V(0.165f, -0.025f, 0.485f), V(0.06f, 0.96f, 0.26f), V(-0.70f, 0.20f, -0.68f), FingerShape.Clench, V(-0.03f, 0.10f, 0.08f), Low),
            Stays = 0.15f, Hips = V(-1.7f, -0.7f, -0.4f), Weight = V(0.004f, 0.018f, 0.026f),
        };

        // ── Falling ───────────────────────────────────────────────────────────

        // The closed hand comes over and its fingers flick apart: the coals fly out of it.
        private static readonly HandTake Scatter = new HandTake
        {
            Look = ThrownLook.Coals,
            Wind    = P(V(0.205f, 0.070f, 0.400f), V(-0.20f, 0.93f, 0.30f), V(-0.60f, -0.35f, 0.70f), FingerShape.Fist, V(0.02f, 0.12f, 0.02f), Out),
            Through = P(V(0.095f, -0.060f, 0.585f), V(-0.12f, 0.50f, 0.86f), V(-0.22f, -0.84f, 0.50f), FingerShape.Push, V(-0.04f, 0.06f, 0.12f), Out),
            Past    = P(V(0.090f, -0.215f, 0.520f), V(-0.10f, 0.05f, 0.99f), V(-0.20f, -0.98f, 0.05f), FingerShape.Push, V(-0.03f, -0.02f, 0.09f), Low),
            ThroughHz = 14f, Hips = V(2.0f, -1.0f, 0.4f), Weight = V(-0.004f, -0.026f, 0.024f),
        };
        // The same from across the body, as if sowing.
        private static readonly HandTake Sow = new HandTake
        {
            Look = ThrownLook.Coals,
            Wind    = P(V(0.020f, 0.030f, 0.420f), V(-0.55f, 0.80f, 0.24f), V(-0.30f, -0.45f, 0.84f), FingerShape.Clench, V(-0.02f, 0.10f, 0.02f), Out),
            Through = P(V(0.100f, -0.070f, 0.585f), V(-0.02f, 0.44f, 0.90f), V(0.05f, -0.88f, 0.47f), FingerShape.Push, V(-0.02f, 0.05f, 0.12f), Out),
            Past    = P(V(0.215f, -0.205f, 0.510f), V(0.34f, 0.06f, 0.94f), V(0.10f, -0.99f, 0.05f), FingerShape.Push, V(0.02f, -0.02f, 0.08f), Out),
            ThroughHz = 14f, Hips = V(1.7f, 0.8f, -0.4f), Weight = V(0.006f, -0.022f, 0.026f),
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

        // ── The parry: the forearm goes up, and three claws of fire rake along the blade ──

        private static readonly HandTake TalonOut = new HandTake
        {
            Wind    = P(V(0.040f, -0.130f, 0.430f), V(-0.40f, 0.88f, 0.26f), V(-0.40f, -0.10f, -0.91f), FingerShape.Clench, V(-0.03f, 0.02f, 0.03f), Out),
            Through = P(V(0.165f, -0.030f, 0.530f), V(0.08f, 0.95f, 0.30f), V(-0.42f, -0.20f, 0.88f), FingerShape.Claw, V(0.01f, 0.06f, 0.11f), Out),
            Past    = P(V(0.310f, -0.115f, 0.460f), V(0.48f, 0.78f, 0.40f), V(-0.30f, -0.35f, 0.89f), FingerShape.Claw, V(0.05f, 0.03f, 0.05f), Out),
            Hips = V(0f, 1.8f, -0.9f), Weight = V(0.010f, 0f, 0.030f), Stays = 0.24f,
        };
        private static readonly HandTake TalonIn = new HandTake
        {
            Wind    = P(V(0.260f, -0.110f, 0.430f), V(0.12f, 0.95f, 0.28f), V(-0.75f, -0.05f, 0.66f), FingerShape.Clench, V(0.03f, 0.02f, 0.02f), Out),
            Through = P(V(0.090f, -0.030f, 0.530f), V(-0.10f, 0.95f, 0.30f), V(-0.62f, -0.18f, 0.76f), FingerShape.Claw, V(-0.02f, 0.06f, 0.11f), Out),
            Past    = P(V(-0.060f, -0.120f, 0.470f), V(-0.52f, 0.76f, 0.39f), V(-0.72f, -0.30f, 0.62f), FingerShape.Claw, V(-0.06f, 0.03f, 0.06f), Out),
            Hips = V(0f, -1.8f, 0.9f), Weight = V(-0.010f, 0f, 0.030f), Stays = 0.24f,
        };
        // Under a falling blade: the forearm lies across, the claws go up over it.
        private static readonly HandTake TalonUp = new HandTake
        {
            Wind    = P(V(0.130f, -0.180f, 0.430f), V(-0.62f, 0.66f, 0.42f), V(-0.10f, -0.50f, 0.86f), FingerShape.Clench, V(-0.02f, 0f, 0.03f), Out),
            Through = P(V(0.140f, -0.035f, 0.525f), V(-0.66f, 0.70f, 0.28f), V(-0.12f, -0.42f, 0.90f), FingerShape.Claw, V(-0.02f, 0.10f, 0.10f), Out),
            Past    = P(V(0.225f, -0.005f, 0.480f), V(-0.30f, 0.90f, 0.30f), V(-0.10f, -0.36f, 0.93f), FingerShape.Claw, V(0f, 0.10f, 0.06f), Out),
            Hips = V(-1.4f, 0f, 0.6f), Weight = V(0f, 0.014f, 0.026f), Stays = 0.24f,
        };
        private static readonly HandTake TalonDown = new HandTake
        {
            Wind    = P(V(0.140f, -0.050f, 0.430f), V(-0.40f, 0.78f, 0.48f), V(-0.50f, -0.60f, 0.62f), FingerShape.Clench, V(0f, 0.04f, 0.02f), Out),
            Through = P(V(0.120f, -0.170f, 0.540f), V(-0.40f, 0.30f, 0.87f), V(-0.15f, -0.95f, 0.26f), FingerShape.Claw, V(-0.02f, -0.02f, 0.10f), Out),
            Past    = P(V(0.200f, -0.215f, 0.490f), V(-0.10f, 0.20f, 0.97f), V(-0.10f, -0.98f, 0.15f), FingerShape.Claw, V(0f, -0.02f, 0.06f), Out),
            Hips = V(1.4f, 0.4f, 0f), Weight = V(0f, -0.022f, 0.022f), Stays = 0.24f,
        };

        // ── Which hand does what, in which order ──────────────────────────────

        private static readonly HandTake[] LeftStraight = { Jab, SidePalm, Punch }, RightStraight = { Punch, PalmStrike, Jab };
        private static readonly HandTake[] LeftIn  = { LowHook, Hook },    RightIn  = { Hook, LowHook };
        private static readonly HandTake[] LeftOut = { WingDown, WingUp }, RightOut = { WingUp, WingDown };
        private static readonly HandTake[] LeftUp  = { InnerLift, Uppercut }, RightUp = { Uppercut, InnerLift };
        private static readonly HandTake[] LeftDown = { Sow, Scatter }, RightDown = { Scatter, Sow };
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
