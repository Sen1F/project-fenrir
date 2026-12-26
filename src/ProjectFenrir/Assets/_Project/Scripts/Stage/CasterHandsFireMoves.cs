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
        private const float MostBend = 9.5f, Aimed = 16f;     // the elbow is under the fist, so at full reach the knuckles are turned onto the line
        private static readonly Vector3 Breast = V(0.16f, 0f, 2.82f);     // about where it is from the caster's eyes, once they have turned with the blow

        // ── Stance ────────────────────────────────────────────────────────────
        // One hand up before the face, the other loaded at the ribs, both closed. The enemy is seen between them.

        // The stance is the chamber: from either of these a blow needs no winding up.

        // The left one is lower: the enemy often carries its blade low on that side.
        private static readonly HandPose LeftLead = A(V(0.130f, -0.165f, 0.440f), V(-0.17f, 0.62f, 0.76f), V(-0.82f, -0.55f, 0.15f), FingerShape.Fist, V(0.015f, -0.010f, -0.035f), 25f);
        private static readonly HandPose RightLead = A(V(0.110f, -0.130f, 0.440f), V(-0.17f, 0.62f, 0.76f), V(-0.82f, -0.55f, 0.15f), FingerShape.Fist, V(0.015f, -0.010f, -0.035f), 25f);
        private static readonly HandPose Chamber = A(V(0.198f, -0.168f, 0.345f), V(-0.14f, 0.42f, 0.90f), V(-0.70f, -0.70f, 0.10f), FingerShape.Fist, V(0f, 0f, -0.050f));
        /// <summary>The same fist drawn in harder, while the other one strikes.</summary>
        public static readonly HandPose Loaded   = A(V(0.206f, -0.162f, 0.302f), V(-0.14f, 0.42f, 0.90f), V(-0.62f, -0.78f, 0.10f), FingerShape.Fist, V(0.005f, 0f, -0.104f));
        public static readonly HandPose LeftWalk   = P(V(0.265f, -0.335f, 0.430f), V(-0.08f, 0.10f, 0.99f), V(-0.90f, -0.35f, 0.10f), FingerShape.Relaxed);
        public static readonly HandPose RightWalk  = P(V(0.255f, -0.305f, 0.420f), V(-0.16f, 0.22f, 0.96f), V(-0.80f, 0.55f, 0.10f), FingerShape.Relaxed);

        // The guard: an open hand held up behind the shield, its fingers spread against it, low enough that the enemy is
        // seen over them; the other fist is drawn back to the ribs, loaded.
        public static readonly HandPose LeftShield  = B(V(0.174f, -0.254f, 0.560f), V(-0.30f, 0.42f, 0.86f), V(-0.22f, 0.80f, 0.56f), V(-0.10f, -0.55f, 0.83f), FingerShape.Warding, V(-0.03f, 0.03f, 0.08f));
        public static readonly HandPose RightShield = B(V(0.180f, -0.250f, 0.550f), V(-0.34f, 0.40f, 0.85f), V(-0.36f, 0.78f, 0.51f), V(-0.22f, -0.50f, 0.84f), FingerShape.Bearing, V(-0.03f, 0.03f, 0.08f));

        // Pouring: the hand of the palm strike, its middle on the line to the enemy, held low so that the enemy's
        // body and weapon are seen over it all the while.
        public static readonly HandPose LeftPour  = B(V(0.112f, -0.210f, 0.585f), V(-0.12f, 0.34f, 0.93f), V(0.40f, 0.80f, -0.40f), V(-0.02f, 0.42f, 0.90f), FingerShape.Heel, V(-0.060f, 0.045f, 0.070f));
        public static readonly HandPose RightPour = B(V(0.100f, -0.215f, 0.600f), V(-0.10f, 0.34f, 0.93f), V(0.22f, 0.86f, -0.42f), V(-0.05f, 0.42f, 0.90f), FingerShape.Heel, V(-0.060f, 0.045f, 0.070f));

        // Gathering in one hand, drawn back to the hip; in both, the heart of it between the palms.
        public static readonly HandPose LeftGather  = P(V(0.215f, -0.200f, 0.400f), V(-0.45f, 0.40f, 0.80f), V(-0.42f, 0.86f, -0.20f), FingerShape.Cup);
        public static readonly HandPose RightGather = P(V(0.250f, -0.185f, 0.365f), V(-0.40f, 0.70f, 0.59f), V(-0.80f, 0.10f, 0.55f), FingerShape.Claw, V(0.02f, 0f, -0.05f), Tucked);
        public static readonly HandPose LeftBoth    = P(V(0.115f, -0.150f, 0.455f), V(-0.30f, 0.45f, 0.84f), V(-0.55f, -0.80f, 0.20f), FingerShape.Claw, V(0f, 0.02f, 0.02f), Out);
        public static readonly HandPose RightBoth   = P(V(0.110f, -0.235f, 0.440f), V(-0.30f, 0.30f, 0.90f), V(-0.45f, 0.88f, -0.10f), FingerShape.Claw, Vector3.zero, Low);

        // Drawing: the claws reach out wide for the fire and are raked in. What they are raked into is the stance's own
        // chamber, both fists at the ribs.
        public static readonly HandPose LeftDraw  = B(V(0.262f, -0.170f, 0.455f), V(0.05f, 0.34f, 0.94f), V(-0.02f, 0.44f, 0.90f), V(-0.72f, -0.52f, 0.46f), FingerShape.Talon, V(0.020f, 0.010f, 0f));
        public static readonly HandPose RightDraw = B(V(0.255f, -0.180f, 0.445f), V(0.05f, 0.36f, 0.93f), V(-0.06f, 0.46f, 0.89f), V(-0.68f, -0.58f, 0.45f), FingerShape.Talon, V(0.020f, 0.010f, 0f));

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
            Look = ThrownLook.Straight, Straight = true, Whip = 1.9f, Set = 8f / 60f, Draws = V(0.026f, 0.012f, -0.042f),
            Wind = A(V(0.203f, -0.170f, 0.330f), V(-0.14f, 0.40f, 0.91f), V(-0.70f, -0.70f, 0.10f), FingerShape.Fist, V(-0.030f, 0.024f, 0f)),
            Past = A(V(0.030f, -0.105f, 0.680f), V(-0.090f, 0.200f, 0.975f), V(-0.25f, -0.95f, 0f), FingerShape.Fist, V(-0.075f, 0.066f, 0.064f), Aimed),
            Hips = V(1.0f, -4.0f, 1.2f), Weight = V(-0.015f, -0.025f, 0.080f),
        };
        // The leading hand's: from the guard, thumb up, no further back than it is.
        public static readonly HandTake Jab = new HandTake
        {
            Look = ThrownLook.Cinder, Straight = true, Whip = 1.3f, Set = 4f / 60f, Back = 6f / 60f, Home = true, Draws = V(0.022f, -0.002f, -0.036f),
            Wind = A(V(0.114f, -0.135f, 0.430f), V(-0.17f, 0.52f, 0.83f), V(-0.80f, -0.58f, 0.15f), FingerShape.Fist, V(-0.012f, 0.020f, 0.004f)),
            Past = A(V(0.050f, -0.056f, 0.655f), V(-0.100f, 0.220f, 0.97f), V(-0.45f, -0.90f, 0f), FingerShape.Fist, V(-0.065f, 0.080f, 0.062f), Aimed),
            Hips = V(0.4f, -2.6f, 0.8f), Weight = V(-0.006f, -0.010f, 0.055f),
        };
        // The heel of the hand from the breast. The fingers stay shut on the way and are thrown back only as it
        // lands, leaning away from the enemy: an open hand carried up would be a greeting, one held upright a halt.
        private static readonly HandTake PalmStrike = new HandTake
        {
            Look = ThrownLook.Bloom, Straight = true, Whip = 1.6f, Opens = 0.45f, Set = 6f / 60f, Draws = V(0.026f, 0.012f, -0.042f),
            Wind    = B(V(0.190f, -0.165f, 0.335f), V(-0.14f, 0.44f, 0.89f), V(-0.12f, 0.52f, 0.85f), V(-0.50f, -0.80f, 0.35f), FingerShape.Fist, V(-0.030f, 0.020f, 0f)),
            Past    = B(V(0.050f, -0.150f, 0.645f), V(-0.08f, 0.22f, 0.97f), V(0.40f, 0.77f, -0.50f), V(0.05f, 0.52f, 0.85f), FingerShape.Heel, V(-0.075f, 0.055f, 0.070f)),
            Hips = V(1.4f, -3.4f, 1.0f), Weight = V(-0.012f, -0.030f, 0.075f),
        };

        // ── Across ────────────────────────────────────────────────────────────

        // Inwards round a raised guard: the elbow comes up level with the fist, wide, and the turn of the body brings
        // the forearm in like a gate. The knuckles stop on the enemy and never go past the middle.
        private static readonly HandTake Hook = new HandTake
        {
            Look = ThrownLook.Hook, Drives = Pace.Lash, Whip = 1f, Slow = 1.12f, Loads = Pace.Swing, Set = 6f / 60f, Draws = V(0.030f, 0.004f, -0.030f),
            Wind    = B(V(0.318f, -0.085f, 0.375f), V(-0.35f, 0.10f, 0.93f), V(-0.40f, 0.08f, 0.91f), V(-0.35f, -0.93f, -0.05f), FingerShape.Fist, V(0.050f, 0.060f, -0.020f)),
            Through = B(V(0.232f, -0.085f, 0.512f), V(-0.76f, 0.10f, 0.64f), V(-0.84f, 0.08f, 0.53f), V(-0.18f, -0.95f, -0.15f), FingerShape.Fist, V(0f, 0.080f, 0.050f)),
            Past    = B(V(0.095f, -0.078f, 0.535f), V(-0.93f, 0.10f, 0.35f), V(-0.98f, 0.06f, 0.20f), V(-0.05f, -0.92f, -0.38f), FingerShape.Fist, V(-0.050f, 0.080f, 0.080f)),
            Hips = V(0.6f, -4.6f, 1.2f), Weight = V(-0.030f, -0.010f, 0.060f),
        };
        // The same gate a hand lower, into the ribs, the knuckles turned further over.
        private static readonly HandTake LowHook = new HandTake
        {
            Look = ThrownLook.Hook, Drives = Pace.Lash, Whip = 1f, Slow = 1.12f, Loads = Pace.Swing, Set = 6f / 60f, Draws = V(0.030f, -0.004f, -0.030f),
            Wind    = B(V(0.318f, -0.115f, 0.375f), V(-0.35f, 0.16f, 0.92f), V(-0.40f, 0.14f, 0.90f), V(-0.45f, -0.88f, -0.05f), FingerShape.Fist, V(0.050f, 0.050f, -0.020f)),
            Through = B(V(0.232f, -0.118f, 0.516f), V(-0.76f, 0.16f, 0.63f), V(-0.84f, 0.12f, 0.53f), V(-0.24f, -0.94f, -0.10f), FingerShape.Fist, V(0f, 0.065f, 0.050f)),
            Past    = B(V(0.095f, -0.108f, 0.540f), V(-0.92f, 0.17f, 0.35f), V(-0.97f, 0.12f, 0.20f), V(-0.06f, -0.95f, -0.30f), FingerShape.Fist, V(-0.050f, 0.065f, 0.080f)),
            Hips = V(1.6f, -4.2f, 1.0f), Weight = V(-0.028f, -0.026f, 0.060f),
        };
        // Outwards with the edge of the hand: a wing opening. The hand is laid flat over the other forearm, palm down,
        // and never raised; from there the edge leads all the way. The hand that crosses the enemy is the hand that
        // stops: a last turn of the wrist would show the way instead of cutting it.
        private static readonly HandTake WingUp = new HandTake
        {
            Look = ThrownLook.Wing, Whip = 1f, Slow = 1.12f, Loads = Pace.Swing,
            Wind    = B(V(-0.075f, -0.105f, 0.385f), V(-0.93f, 0.26f, 0.10f), V(-0.95f, 0.24f, 0f), V(-0.05f, -0.97f, -0.22f), FingerShape.Blade, V(-0.050f, 0.050f, 0f)),
            Through = B(V(0.080f, -0.090f, 0.560f), V(-0.30f, 0.24f, 0.92f), V(0.10f, 0.12f, 0.99f), V(0.05f, -0.98f, 0.10f), FingerShape.Blade, V(-0.005f, 0.050f, 0.030f)),
            Past    = B(V(0.250f, -0.080f, 0.580f), V(0.60f, 0.35f, 0.72f), V(0.60f, 0.12f, 0.79f), V(0.10f, -0.91f, 0.40f), FingerShape.Blade, V(0.055f, 0.065f, 0.060f)),
            Hips = V(-0.6f, 4.0f, -1.2f), Weight = V(0.025f, -0.004f, 0.060f),
        };
        // The other wing: from a little higher, and down across.
        private static readonly HandTake WingDown = new HandTake
        {
            Look = ThrownLook.Wing, Whip = 1f, Slow = 1.12f, Loads = Pace.Swing,
            Wind    = B(V(-0.070f, -0.085f, 0.390f), V(-0.91f, 0.32f, 0.12f), V(-0.94f, 0.26f, 0f), V(-0.05f, -0.97f, -0.22f), FingerShape.Blade, V(-0.050f, 0.055f, 0f)),
            Through = B(V(0.085f, -0.085f, 0.560f), V(-0.30f, 0.24f, 0.92f), V(0.10f, 0.08f, 0.99f), V(0.05f, -0.98f, 0.10f), FingerShape.Blade, V(-0.005f, 0.050f, 0.030f)),
            Past    = B(V(0.246f, -0.110f, 0.580f), V(0.60f, 0.31f, 0.74f), V(0.60f, 0.06f, 0.80f), V(0.10f, -0.91f, 0.40f), FingerShape.Blade, V(0.055f, 0.060f, 0.065f)),
            Hips = V(0.8f, 3.8f, -1.2f), Weight = V(0.025f, -0.022f, 0.060f),
        };

        // ── Rising ────────────────────────────────────────────────────────────

        // From the hip straight up under the chin, elbow under the fist, and the body rises with it.
        private static readonly HandTake Uppercut = new HandTake
        {
            Look = ThrownLook.Wick, Drives = Pace.Lash, Whip = 1f, Slow = 1.12f, Loads = Pace.Swing, Set = 6f / 60f, Draws = V(0.012f, -0.020f, -0.036f),
            Wind    = B(V(0.162f, -0.282f, 0.360f), V(-0.10f, 0.30f, 0.95f), V(-0.08f, 0.38f, 0.92f), V(-0.45f, 0.82f, -0.34f), FingerShape.Fist, V(0.020f, -0.020f, -0.020f)),
            Through = B(V(0.145f, -0.215f, 0.500f), V(-0.08f, 0.68f, 0.73f), V(-0.07f, 0.85f, 0.52f), V(-0.65f, 0.55f, -0.52f), FingerShape.Fist, V(-0.020f, 0.025f, 0.050f)),
            Past    = B(V(0.098f, -0.080f, 0.545f), V(-0.06f, 0.90f, 0.43f), V(-0.10f, 0.98f, 0.17f), V(-0.80f, 0.10f, -0.59f), FingerShape.Fist, V(-0.050f, 0.065f, 0.082f)),
            Hips = V(-3.0f, -1.6f, 0.6f), Weight = V(-0.006f, 0.040f, 0.050f),
        };
        // The other fist rises closer to the middle, its knuckles turned to the enemy.
        private static readonly HandTake InnerLift = new HandTake
        {
            Look = ThrownLook.Wick, Drives = Pace.Lash, Whip = 1f, Slow = 1.12f, Loads = Pace.Swing, Set = 6f / 60f, Draws = V(0.012f, -0.020f, -0.036f),
            Wind    = B(V(0.144f, -0.284f, 0.362f), V(-0.06f, 0.32f, 0.95f), V(-0.04f, 0.40f, 0.91f), V(-0.62f, 0.70f, -0.34f), FingerShape.Fist, V(0.015f, -0.020f, -0.015f)),
            Through = B(V(0.128f, -0.220f, 0.505f), V(-0.06f, 0.66f, 0.75f), V(-0.06f, 0.83f, 0.55f), V(-0.80f, 0.40f, -0.44f), FingerShape.Fist, V(-0.020f, 0.025f, 0.050f)),
            Past    = B(V(0.086f, -0.086f, 0.558f), V(-0.06f, 0.88f, 0.47f), V(-0.10f, 0.97f, 0.20f), V(-0.90f, 0.02f, -0.42f), FingerShape.Fist, V(-0.050f, 0.060f, 0.082f)),
            Hips = V(-2.8f, -1.4f, -0.5f), Weight = V(0.004f, 0.038f, 0.052f),
        };

        // ── Falling ───────────────────────────────────────────────────────────

        // The fist is shut on the coals beside the jaw and whipped down; the fingers snap apart in the last frame and
        // throw them at the enemy's face and feet. No higher than that: a raised arm would hide half the view.
        private static readonly HandTake Scatter = new HandTake
        {
            Look = ThrownLook.Coals, Whip = 1f, Opens = 0.60f, Slow = 1.12f, Loads = Pace.Swing, Set = 5f / 60f, Draws = V(0.012f, 0.010f, -0.030f),
            Wind    = B(V(0.226f, -0.022f, 0.372f), V(-0.12f, 0.88f, 0.42f), V(-0.14f, 0.90f, 0.40f), V(-0.50f, -0.42f, 0.76f), FingerShape.Fist, V(0.025f, 0.040f, 0f)),
            Through = B(V(0.168f, -0.020f, 0.535f), V(-0.14f, 0.62f, 0.77f), V(-0.12f, 0.38f, 0.92f), V(-0.24f, -0.84f, 0.48f), FingerShape.Fist, V(-0.010f, 0.050f, 0.060f)),
            Past    = B(V(0.102f, -0.166f, 0.582f), V(-0.14f, 0.12f, 0.98f), V(-0.30f, 0.10f, 0.95f), V(-0.05f, -0.99f, 0.08f), FingerShape.Flung, V(-0.050f, 0.040f, 0.100f)),
            Hips = V(3.2f, -1.4f, 0.5f), Weight = V(-0.006f, -0.040f, 0.050f),
        };
        // The other hand's comes from further in, and falls a little outwards.
        private static readonly HandTake Sow = new HandTake
        {
            Look = ThrownLook.Coals, Whip = 1f, Opens = 0.60f, Slow = 1.12f, Loads = Pace.Swing, Set = 5f / 60f, Draws = V(0.006f, 0.010f, -0.030f),
            Wind    = B(V(0.204f, -0.014f, 0.374f), V(-0.18f, 0.87f, 0.42f), V(-0.20f, 0.89f, 0.40f), V(-0.64f, -0.36f, 0.68f), FingerShape.Fist, V(0.015f, 0.040f, 0f)),
            Through = B(V(0.152f, -0.016f, 0.540f), V(-0.14f, 0.60f, 0.78f), V(-0.11f, 0.36f, 0.93f), V(-0.32f, -0.81f, 0.48f), FingerShape.Fist, V(-0.010f, 0.050f, 0.060f)),
            Past    = B(V(0.110f, -0.170f, 0.584f), V(-0.08f, 0.12f, 0.99f), V(-0.12f, 0.06f, 0.99f), V(0.06f, -0.99f, 0.06f), FingerShape.Flung, V(-0.040f, 0.040f, 0.100f)),
            Hips = V(3.2f, -0.8f, -0.4f), Weight = V(0f, -0.040f, 0.050f),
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

        // ── The parry: a claw on the blade, held, and raked away down its length into a fist at the hip ──
        // The claw stays below the enemy's eyes and to one side of them: what it does next must be seen.

        private static readonly HandPose Hip = A(V(0.232f, -0.186f, 0.375f), V(-0.04f, 0.32f, 0.95f), V(-0.75f, -0.65f, 0.10f), FingerShape.Fist, V(0.020f, -0.010f, -0.030f));
        private static readonly HandTake TalonOut = new HandTake
        {
            Through = B(V(0.185f, -0.085f, 0.520f), V(0.02f, 0.50f, 0.86f), V(-0.10f, 0.62f, 0.78f), V(-0.86f, -0.18f, 0.40f), FingerShape.Talon, V(0.010f, 0.030f, 0.080f)),
            Past = Hip, Hips = V(1.0f, 2.4f, -0.8f), Weight = V(0.012f, -0.014f, 0.030f),
        };
        private static readonly HandTake TalonIn = new HandTake
        {
            Through = B(V(0.045f, -0.128f, 0.500f), V(-0.62f, 0.32f, 0.71f), V(-0.50f, 0.40f, 0.77f), V(-0.45f, -0.72f, 0.45f), FingerShape.Talon, V(-0.050f, 0.030f, 0.090f)),
            Past = Hip, Hips = V(1.0f, 2.6f, -0.8f), Weight = V(0.014f, -0.014f, 0.030f),
        };
        // Under a falling blade the claw goes up beside the face, and pulls it down past the shoulder.
        private static readonly HandTake TalonUp = new HandTake
        {
            Through = B(V(0.168f, -0.055f, 0.500f), V(-0.10f, 0.72f, 0.68f), V(-0.28f, 0.80f, 0.52f), V(-0.50f, 0.05f, 0.86f), FingerShape.Talon, V(0.005f, 0.045f, 0.080f)),
            Past = Hip, Hips = V(2.2f, 1.6f, -0.6f), Weight = V(0.008f, -0.022f, 0.030f),
        };
        private static readonly HandTake TalonDown = new HandTake
        {
            Through = B(V(0.130f, -0.195f, 0.540f), V(-0.16f, 0.20f, 0.97f), V(-0.20f, 0.05f, 0.98f), V(-0.15f, -0.96f, 0.10f), FingerShape.Talon, V(-0.020f, 0f, 0.090f)),
            Past = Hip, Hips = V(1.4f, 2.0f, -0.6f), Weight = V(0.010f, -0.018f, 0.030f),
        };

        // ── Which hand does what, in which order ──────────────────────────────

        public static readonly HandTake[] Heavies = { Punch, PalmStrike };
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

        public static HandPose Waits(bool leads, bool left) => !leads ? Chamber : left ? LeftLead : RightLead;

        // The claws go against the blade, so which way the arm goes depends on which arm it is.
        public static HandTake Parry(CasterHandsArm arm, Blow blow) => blow switch
        {
            Blow.Overhead => TalonUp,
            Blow.Heavy    => TalonUp,
            Blow.Low      => TalonDown,
            Blow.Left     => arm.Side < 0f ? TalonOut : TalonIn,
            Blow.Right    => arm.Side < 0f ? TalonIn : TalonOut,
            _             => TalonIn,      // a thrust comes down the middle
        };
    }
}
