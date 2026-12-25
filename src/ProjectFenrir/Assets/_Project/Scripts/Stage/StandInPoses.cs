using System.Collections.Generic;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>How a figure stands at one moment. Metres, feet at the origin, facing -Z, towards the player.</summary>
    public struct FigurePose
    {
        public Vector3 Hips, HipsTurn;      // offset from standing, and degrees
        public Vector3 ChestTurn, HeadTurn; // degrees; negative X leans towards the player
        public Vector3 Grip, Blade, Flat;   // upper hand, where the blade points, and which way its flat faces
        public Vector3 FootLeft, FootRight; // of the screen

        public static FigurePose Lerp(FigurePose a, FigurePose b, float t)
        {
            // The hands swing round the chest rather than cutting through it.
            Vector3 pivotA = ChestOf(a), pivotB = ChestOf(b);
            Vector3 reachA = a.Grip - pivotA, reachB = b.Grip - pivotB;
            Vector3 aim = Vector3.Slerp(reachA.normalized, reachB.normalized, t);
            return new FigurePose
            {
                Hips      = Vector3.Lerp(a.Hips, b.Hips, t),
                HipsTurn  = Vector3.Lerp(a.HipsTurn, b.HipsTurn, t),
                ChestTurn = Vector3.Lerp(a.ChestTurn, b.ChestTurn, t),
                HeadTurn  = Vector3.Lerp(a.HeadTurn, b.HeadTurn, t),
                Grip      = Vector3.Lerp(pivotA, pivotB, t) + aim * Mathf.Lerp(reachA.magnitude, reachB.magnitude, t),
                Blade     = Vector3.Slerp(a.Blade.normalized, b.Blade.normalized, t),
                Flat      = Vector3.Slerp(a.Flat.normalized, b.Flat.normalized, t),
                FootLeft  = Vector3.Lerp(a.FootLeft, b.FootLeft, t),
                FootRight = Vector3.Lerp(a.FootRight, b.FootRight, t),
            };
        }

        public const float HipHeight = 1.08f, ChestHeight = 0.34f;

        private static Vector3 ChestOf(FigurePose p) => new Vector3(0f, HipHeight + ChestHeight, 0f) + p.Hips;
    }

    /// <summary>The motions of the stand-in, as a handful of key poses for each clip the contract names.</summary>
    public static class StandInPoses
    {
        public enum Ease { Smooth, Gather, Strike, Settle }

        public readonly struct Key
        {
            public readonly float Time;
            public readonly FigurePose Pose;
            public readonly Ease Into;
            public Key(float time, FigurePose pose, Ease into) { Time = time; Pose = pose; Into = into; }
        }

        public sealed class Clip
        {
            public ClipTiming Timing;
            public Key[] Keys;
            public float Breath;    // how much the figure rises and falls

            public FigurePose At(float time)
            {
                FigurePose pose = Between(time);
                if (Breath > 0f)
                {
                    float wave = Mathf.Sin(time / Timing.Length * 2f * Mathf.PI);
                    pose.Hips.y      += wave * 0.018f * Breath;
                    pose.ChestTurn.x += wave * 1.6f * Breath;
                    pose.HeadTurn.y  += Mathf.Sin(time / Timing.Length * 2f * Mathf.PI + 1f) * 2f * Breath;
                    pose.Grip.y      += wave * 0.022f * Breath;
                }
                return pose;
            }

            private FigurePose Between(float time)
            {
                if (time <= Keys[0].Time) return Keys[0].Pose;
                for (int i = 1; i < Keys.Length; i++)
                {
                    if (time > Keys[i].Time) continue;
                    float t = Mathf.InverseLerp(Keys[i - 1].Time, Keys[i].Time, time);
                    return FigurePose.Lerp(Keys[i - 1].Pose, Keys[i].Pose, Shape(t, Keys[i].Into));
                }
                return Keys[Keys.Length - 1].Pose;
            }

            private static float Shape(float t, Ease ease) => ease switch
            {
                Ease.Gather => 1f - (1f - t) * (1f - t) * (1f - t),
                Ease.Strike => t * t * t,
                Ease.Settle => 1f - (1f - t) * (1f - t),
                _           => t * t * (3f - 2f * t),
            };
        }

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        private static readonly Vector3 FlatToPlayer = V(0f, 0f, -1f), FlatUp = V(0f, 1f, 0f), FlatAside = V(1f, 0f, 0f);

        private static FigurePose Pose(Vector3 grip, Vector3 blade, Vector3 flat, Vector3 chest = default, Vector3 hips = default,
                                       Vector3 hipsTurn = default, Vector3 head = default, Vector3? left = null, Vector3? right = null)
            => new FigurePose
            {
                Grip = grip, Blade = blade, Flat = flat, ChestTurn = chest, HeadTurn = head, Hips = hips, HipsTurn = hipsTurn,
                FootLeft = left ?? V(-0.26f, 0f, -0.24f), FootRight = right ?? V(0.30f, 0f, 0.22f),
            };

        private static FigurePose Mirror(FigurePose p)
        {
            static Vector3 Flip(Vector3 v) => new Vector3(-v.x, v.y, v.z);
            static Vector3 Turn(Vector3 v) => new Vector3(v.x, -v.y, -v.z);
            return new FigurePose
            {
                Hips = Flip(p.Hips), HipsTurn = Turn(p.HipsTurn), ChestTurn = Turn(p.ChestTurn), HeadTurn = Turn(p.HeadTurn),
                Grip = Flip(p.Grip), Blade = Flip(p.Blade), Flat = Flip(p.Flat),
                FootLeft = Flip(p.FootRight), FootRight = Flip(p.FootLeft),
            };
        }

        // ── Stances ───────────────────────────────────────────────────────────

        private static readonly FigurePose Rest = Pose(V(0f, 1.42f, -0.42f), V(0.02f, -1f, -0.10f), FlatToPlayer,
            chest: V(-7f, 0f, 0f), head: V(-8f, 0f, 0f), left: V(-0.27f, 0f, -0.05f), right: V(0.27f, 0f, 0.05f));

        private static readonly FigurePose Ready = Pose(V(-0.16f, 1.18f, -0.46f), V(0.42f, 0.88f, -0.22f), FlatToPlayer,
            chest: V(-8f, 14f, 0f), hips: V(0f, -0.09f, 0f), head: V(-4f, -10f, 0f));

        private static readonly FigurePose Reeling = Pose(V(0.52f, 0.86f, -0.22f), V(0.62f, -0.74f, -0.18f), FlatToPlayer,
            chest: V(-24f, -12f, -9f), hips: V(0.05f, -0.27f, 0.12f), head: V(-20f, 8f, 8f), left: V(-0.34f, 0f, -0.32f), right: V(0.34f, 0f, 0.36f));

        private static readonly FigurePose Kneeling = Pose(V(0.16f, 1.02f, -0.44f), V(0.10f, -1f, -0.12f), FlatToPlayer,
            chest: V(-26f, 4f, 4f), hips: V(0f, -0.50f, 0.04f), head: V(-28f, 0f, 0f), left: V(-0.24f, 0f, -0.42f), right: V(0.26f, 0f, 0.52f));

        // ── Blows ─────────────────────────────────────────────────────────────

        private const float LungeStep = -0.62f;

        private static Clip SideBlow(bool fromLeft)
        {
            FigurePose gather = Pose(V(-0.66f, 1.52f, -0.02f), V(-0.62f, 0.76f, 0.16f), FlatToPlayer,
                chest: V(-2f, 42f, 5f), hips: V(-0.10f, -0.10f, 0.10f), hipsTurn: V(0f, 16f, 0f), head: V(-4f, -34f, 0f));
            FigurePose back = Pose(V(-0.74f, 1.44f, 0.12f), V(-0.88f, 0.42f, 0.30f), FlatToPlayer,
                chest: V(0f, 54f, 6f), hips: V(-0.12f, -0.14f, 0.12f), hipsTurn: V(0f, 20f, 0f), head: V(-4f, -44f, 0f));
            FigurePose land = Pose(V(-0.08f, 1.32f, -1.12f), V(-0.20f, 0.05f, -1f), FlatUp,
                chest: V(-14f, -6f, 0f), hips: V(0f, -0.20f, -0.42f), hipsTurn: V(0f, -8f, 0f), head: V(-4f, 4f, 0f), left: V(-0.24f, 0f, LungeStep), right: V(0.34f, 0f, 0.34f));
            FigurePose past = Pose(V(0.60f, 1.14f, -0.72f), V(0.92f, -0.16f, -0.34f), FlatUp,
                chest: V(-12f, -50f, -5f), hips: V(0.06f, -0.18f, -0.36f), hipsTurn: V(0f, -20f, 0f), head: V(-4f, 40f, 0f), left: V(-0.24f, 0f, LungeStep), right: V(0.34f, 0f, 0.34f));
            FigurePose end = Pose(V(0.58f, 1.34f, -0.24f), V(0.66f, 0.72f, 0.02f), FlatToPlayer,
                chest: V(-6f, -36f, 0f), hips: V(0.04f, -0.10f, -0.08f), head: V(-4f, 28f, 0f));
            return Blow(1.55f, 0.80f, fromLeft, gather, back, land, past, end);
        }

        private static Clip Blow(float length, float contact, bool asIs, FigurePose gather, FigurePose back, FigurePose land, FigurePose past, FigurePose end)
        {
            FigurePose F(FigurePose p) => asIs ? p : Mirror(p);
            return new Clip
            {
                Timing = new ClipTiming(length, contact),
                Keys = new[]
                {
                    new Key(0f, Ready, Ease.Smooth),
                    new Key(contact * 0.42f, F(gather), Ease.Gather),
                    new Key(contact * 0.74f, F(back), Ease.Smooth),
                    new Key(contact, F(land), Ease.Strike),
                    new Key(contact + 0.16f, F(past), Ease.Settle),
                    new Key(contact + 0.36f, F(past), Ease.Smooth),
                    new Key(length, F(end), Ease.Smooth),
                },
            };
        }

        private static Clip Overhead() => Blow(1.65f, 0.90f, true,
            Pose(V(-0.10f, 2.08f, -0.18f), V(0.10f, 0.98f, 0.20f), FlatToPlayer, V(6f, 6f, 0f), V(0f, 0f, 0.08f), default, V(-10f, 0f, 0f)),
            Pose(V(-0.04f, 2.16f, 0.06f), V(0.06f, 0.66f, 0.74f), FlatAside, V(14f, 4f, 0f), V(0f, 0.02f, 0.12f), default, V(-16f, 0f, 0f)),
            Pose(V(0f, 1.44f, -1.14f), V(0f, 0.12f, -1f), FlatAside, V(-24f, 0f, 0f), V(0f, -0.22f, -0.44f), default, V(4f, 0f, 0f), V(-0.24f, 0f, LungeStep), V(0.34f, 0f, 0.36f)),
            Pose(V(0f, 0.82f, -0.94f), V(0f, -0.42f, -0.9f), FlatAside, V(-36f, 0f, 0f), V(0f, -0.30f, -0.40f), default, V(16f, 0f, 0f), V(-0.24f, 0f, LungeStep), V(0.34f, 0f, 0.36f)),
            Pose(V(-0.10f, 1.10f, -0.56f), V(0.30f, 0.70f, -0.62f), FlatToPlayer, V(-16f, 8f, 0f), V(0f, -0.14f, -0.12f)));

        private static Clip Low() => Blow(1.60f, 0.85f, false,
            Pose(V(-0.62f, 0.98f, -0.10f), V(-0.90f, -0.22f, 0.10f), FlatToPlayer, V(-14f, 40f, 4f), V(-0.06f, -0.30f, 0.06f), V(0f, 16f, 0f), V(2f, -34f, 0f), V(-0.40f, 0f, -0.26f), V(0.38f, 0f, 0.26f)),
            Pose(V(-0.70f, 0.88f, 0.08f), V(-0.94f, -0.26f, 0.24f), FlatToPlayer, V(-16f, 52f, 6f), V(-0.08f, -0.38f, 0.08f), V(0f, 20f, 0f), V(4f, -44f, 0f), V(-0.42f, 0f, -0.26f), V(0.40f, 0f, 0.26f)),
            Pose(V(-0.06f, 0.74f, -1.02f), V(-0.14f, -0.24f, -1f), FlatUp, V(-26f, -4f, 0f), V(0f, -0.44f, -0.36f), V(0f, -8f, 0f), V(10f, 2f, 0f), V(-0.32f, 0f, LungeStep), V(0.42f, 0f, 0.38f)),
            Pose(V(0.58f, 0.72f, -0.66f), V(0.95f, -0.16f, -0.30f), FlatUp, V(-22f, -48f, -4f), V(0.06f, -0.38f, -0.30f), V(0f, -20f, 0f), V(6f, 38f, 0f), V(-0.32f, 0f, LungeStep), V(0.42f, 0f, 0.38f)),
            Pose(V(0.50f, 1.10f, -0.28f), V(0.72f, 0.60f, -0.06f), FlatToPlayer, V(-8f, -30f, 0f), V(0.02f, -0.14f, -0.06f), default, V(-4f, 22f, 0f)));

        private static Clip Thrust() => Blow(1.50f, 0.80f, true,
            Pose(V(-0.42f, 1.36f, 0.06f), V(0.16f, 0.10f, -1f), FlatUp, V(-6f, 38f, 0f), V(0f, -0.14f, 0.14f), V(0f, 14f, 0f), V(-2f, -34f, 0f)),
            Pose(V(-0.46f, 1.38f, 0.26f), V(0.18f, 0.06f, -1f), FlatUp, V(-4f, 48f, 0f), V(0f, -0.18f, 0.22f), V(0f, 18f, 0f), V(-2f, -44f, 0f)),
            Pose(V(-0.02f, 1.42f, -1.30f), V(0.01f, 0.06f, -1f), FlatUp, V(-20f, -10f, 0f), V(0f, -0.26f, -0.56f), V(0f, -10f, 0f), V(4f, 8f, 0f), V(-0.20f, 0f, LungeStep - 0.18f), V(0.30f, 0f, 0.40f)),
            Pose(V(0f, 1.38f, -1.26f), V(0.02f, 0.02f, -1f), FlatUp, V(-22f, -12f, 0f), V(0f, -0.28f, -0.54f), V(0f, -10f, 0f), V(6f, 8f, 0f), V(-0.20f, 0f, LungeStep - 0.18f), V(0.30f, 0f, 0.40f)),
            Pose(V(-0.20f, 1.22f, -0.40f), V(0.30f, 0.70f, -0.50f), FlatToPlayer, V(-8f, 18f, 0f), V(0f, -0.10f, -0.06f), default, V(-4f, -12f, 0f)));

        // Rises to its full height with the blade out to one side, so it cannot be mistaken for anything else.
        private static Clip Heavy() => Blow(2.10f, 1.35f, false,
            Pose(V(-0.52f, 1.96f, 0f), V(-0.80f, 0.60f, 0f), FlatToPlayer, V(8f, 30f, 8f), V(-0.04f, 0.03f, 0.10f), V(0f, 10f, 0f), V(-12f, -26f, 0f)),
            Pose(V(-0.50f, 2.14f, 0.18f), V(-0.62f, 0.70f, 0.34f), FlatToPlayer, V(16f, 44f, 10f), V(-0.06f, 0.04f, 0.18f), V(0f, 14f, 0f), V(-18f, -40f, 0f)),
            Pose(V(0f, 1.30f, -1.20f), V(-0.04f, -0.02f, -1f), V(0.7f, 0.7f, 0f), V(-28f, -8f, 0f), V(0f, -0.26f, -0.52f), V(0f, -10f, 0f), V(8f, 6f, 0f), V(-0.24f, 0f, LungeStep - 0.12f), V(0.36f, 0f, 0.40f)),
            Pose(V(0.42f, 0.70f, -0.86f), V(0.56f, -0.56f, -0.62f), V(0.7f, 0.7f, 0f), V(-38f, -40f, 0f), V(0.06f, -0.34f, -0.44f), V(0f, -18f, 0f), V(18f, 30f, 0f), V(-0.24f, 0f, LungeStep - 0.12f), V(0.36f, 0f, 0.40f)),
            Pose(V(0.44f, 1.12f, -0.32f), V(0.60f, 0.76f, -0.08f), FlatToPlayer, V(-8f, -30f, 0f), V(0.02f, -0.12f, -0.08f), default, V(-4f, 22f, 0f)));

        // ── Answers to the player ─────────────────────────────────────────────

        private static Clip Aside(bool left) => Reaction(0.95f, left,
            Pose(V(-0.72f, 1.56f, -0.24f), V(-0.90f, 0.40f, -0.05f), FlatToPlayer, V(10f, 44f, 16f), V(-0.12f, -0.08f, 0.22f), V(0f, 14f, 4f), V(8f, -20f, 8f)),
            Pose(V(-0.76f, 1.16f, -0.08f), V(-0.92f, -0.30f, 0f), FlatToPlayer, V(4f, 40f, 12f), V(-0.10f, -0.16f, 0.24f), V(0f, 12f, 3f), V(2f, -24f, 6f)), Ready);

        private static Clip Reaction(float length, bool asIs, FigurePose hit, FigurePose far, FigurePose end)
        {
            FigurePose F(FigurePose p) => asIs ? p : Mirror(p);
            return new Clip
            {
                Timing = new ClipTiming(length),
                Keys = new[]
                {
                    new Key(0f, F(FigurePose.Lerp(Ready, hit, 0.35f)), Ease.Smooth),
                    new Key(0.09f, F(hit), Ease.Gather),
                    new Key(length * 0.45f, F(far), Ease.Settle),
                    new Key(length, end, Ease.Smooth),
                },
            };
        }

        private static Clip Reel(bool left) => Reaction(0.62f, left,
            Pose(V(-0.10f, 1.04f, -0.36f), V(-0.55f, -0.76f, -0.20f), FlatToPlayer, V(-8f, 36f, 26f), V(-0.20f, -0.22f, 0.20f), V(0f, 10f, 8f), V(6f, 20f, 26f), V(-0.40f, 0f, -0.18f), V(0.30f, 0f, 0.36f)),
            Pose(V(0.10f, 0.94f, -0.28f), V(-0.30f, -0.90f, -0.20f), FlatToPlayer, V(-18f, 20f, 16f), V(-0.14f, -0.26f, 0.16f), V(0f, 6f, 4f), V(-6f, 10f, 14f), V(-0.40f, 0f, -0.18f), V(0.30f, 0f, 0.36f)), Reeling);

        private static Clip Still(FigurePose pose, float length, float breath) => new Clip
        {
            Timing = new ClipTiming(length), Breath = breath, Keys = new[] { new Key(0f, pose, Ease.Smooth) },
        };

        private static Clip Steps(float length, params (float at, FigurePose pose, Ease ease)[] steps)
        {
            var keys = new Key[steps.Length];
            for (int i = 0; i < steps.Length; i++) keys[i] = new Key(steps[i].at, steps[i].pose, steps[i].ease);
            return new Clip { Timing = new ClipTiming(length), Keys = keys };
        }

        // ── The set ───────────────────────────────────────────────────────────

        public static Dictionary<string, Clip> Build()
        {
            FigurePose stepIn = Ready;
            stepIn.Hips      += V(0f, -0.05f, -0.22f);
            stepIn.FootRight  = V(0.28f, 0.12f, -0.30f);
            FigurePose spread = Pose(V(-0.72f, 1.20f, -0.20f), V(-0.72f, -0.66f, -0.22f), FlatToPlayer, V(10f, 10f, 6f), V(0f, 0.02f, 0.02f), default, V(8f, -8f, 10f));
            FigurePose braced = Pose(V(-0.12f, 1.26f, -0.30f), V(0.62f, 0.76f, -0.04f), FlatToPlayer, V(4f, 10f, 0f), V(0f, -0.14f, 0.14f), default, V(-6f, -8f, 0f));
            FigurePose burst  = Pose(V(0.62f, 1.50f, 0f), V(0.90f, 0.36f, 0.20f), FlatToPlayer, V(22f, -22f, -10f), V(0f, -0.10f, 0.32f), default, V(20f, 8f, 0f), V(-0.34f, 0f, -0.10f), V(0.36f, 0f, 0.52f));
            FigurePose lifted = Pose(V(0.44f, 1.40f, -0.12f), V(0.80f, 0.40f, 0.10f), FlatToPlayer, V(26f, -6f, -4f), V(0f, -0.02f, 0.30f), default, V(28f, 0f, 0f), V(-0.30f, 0f, -0.16f), V(0.34f, 0f, 0.46f));
            FigurePose folded = Pose(V(0.30f, 0.92f, -0.46f), V(0.42f, -0.86f, -0.24f), FlatToPlayer, V(-44f, 0f, 0f), V(0f, -0.34f, 0f), default, V(-34f, 0f, 0f), V(-0.34f, 0f, -0.32f), V(0.34f, 0f, 0.36f));
            FigurePose spent  = Pose(V(0.22f, 0.62f, -0.50f), V(0.30f, -0.60f, -0.70f), FlatToPlayer, V(-58f, 6f, 8f), V(0f, -0.66f, 0f), default, V(-40f, 0f, 10f), V(-0.24f, 0f, -0.42f), V(0.26f, 0f, 0.52f));

            return new Dictionary<string, Clip>
            {
                [ActorClips.Idle]     = Still(Rest, 4.2f, 1f),
                [ActorClips.Guard]    = Still(Ready, 2.8f, 1f),
                [ActorClips.Open]     = Still(Reeling, 1.7f, 2.4f),
                [ActorClips.Approach] = Steps(0.9f, (0f, Ready, Ease.Smooth), (0.45f, stepIn, Ease.Smooth), (0.9f, Ready, Ease.Smooth)),
                [ActorClips.Taunt]    = Steps(1.8f, (0f, Ready, Ease.Smooth), (0.5f, spread, Ease.Gather), (1.25f, spread, Ease.Smooth), (1.8f, Ready, Ease.Smooth)),

                [ActorClips.For(Stage.Blow.Left)]     = SideBlow(true),
                [ActorClips.For(Stage.Blow.Right)]    = SideBlow(false),
                [ActorClips.For(Stage.Blow.Overhead)] = Overhead(),
                [ActorClips.For(Stage.Blow.Low)]      = Low(),
                [ActorClips.For(Stage.Blow.Thrust)]   = Thrust(),
                [ActorClips.For(Stage.Blow.Heavy)]    = Heavy(),

                [ActorClips.AsideLeft]  = Aside(true),
                [ActorClips.AsideRight] = Aside(false),
                [ActorClips.AsideUp]    = Reaction(0.95f, true,
                    Pose(V(-0.06f, 2.10f, 0.02f), V(0.24f, 0.90f, 0.40f), FlatToPlayer, V(20f, 0f, 0f), V(0f, -0.04f, 0.26f), default, V(14f, 0f, 0f)),
                    Pose(V(0.10f, 1.92f, 0.08f), V(0.50f, 0.70f, 0.46f), FlatToPlayer, V(14f, -8f, 0f), V(0f, -0.10f, 0.28f), default, V(6f, 0f, 0f)), Ready),

                [ActorClips.GuardHit]   = Steps(0.42f, (0f, Ready, Ease.Smooth), (0.07f, braced, Ease.Gather), (0.42f, Ready, Ease.Smooth)),
                [ActorClips.GuardBreak] = Steps(1.05f, (0f, braced, Ease.Smooth), (0.12f, burst, Ease.Gather), (0.50f, burst, Ease.Smooth), (1.05f, Reeling, Ease.Smooth)),

                [ActorClips.For(Slash.Left)]  = Reel(true),
                [ActorClips.For(Slash.Right)] = Reel(false),
                [ActorClips.For(Slash.Up)]    = Steps(0.62f, (0f, Reeling, Ease.Smooth), (0.09f, lifted, Ease.Gather), (0.62f, Reeling, Ease.Smooth)),
                [ActorClips.For(Slash.Down)]  = Steps(0.62f, (0f, Reeling, Ease.Smooth), (0.09f, folded, Ease.Gather), (0.62f, Reeling, Ease.Smooth)),

                [ActorClips.FinisherHit] = Steps(1.7f, (0f, Reeling, Ease.Smooth), (0.12f, lifted, Ease.Gather), (0.55f, lifted, Ease.Smooth), (1.2f, Kneeling, Ease.Smooth), (1.7f, Kneeling, Ease.Smooth)),
                [ActorClips.Recover]     = Steps(0.95f, (0f, Reeling, Ease.Smooth), (0.95f, Ready, Ease.Smooth)),
                [ActorClips.Death]       = Steps(3.0f, (0f, lifted, Ease.Smooth), (0.8f, Kneeling, Ease.Smooth), (1.6f, Kneeling, Ease.Smooth), (3.0f, spent, Ease.Smooth)),
            };
        }
    }
}
