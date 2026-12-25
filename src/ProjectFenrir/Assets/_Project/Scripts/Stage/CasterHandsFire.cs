using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// Fire: it lives on the hands, is dragged along by them and carries on when they stop. Straight and
    /// explosive when thrown; it goes on burning where it lands.
    /// </summary>
    internal sealed class CasterHandsFire : CasterHandsStyle
    {
        private static readonly SpellColours Palette = new SpellColours
        {
            Edge  = new Color(0.62f, 0.055f, 0.010f),
            Body  = new Color(2.10f, 0.50f, 0.065f),
            Core  = new Color(2.90f, 1.80f, 0.70f),
            Smoke = new Color(0.030f, 0.024f, 0.025f),
            Light = new Color(1.00f, 0.42f, 0.12f),
        };
        private static readonly Color Spark = new Color(1.00f, 0.40f, 0.09f);

        // ── On the hands: pieces a second ─────────────────────────────────────
        private const float FingerFlames = 115f, FlamesPerSpeed = 9f, FastestCounted = 4f, PalmFlames = 30f;
        private const float WalkShare = 0.40f, GuardShare = 0.30f;   // the fire of a guarding hand is in its shield
        private const float ColdSmaller = 0.40f, ColdDuller = 0.62f, ColdFewer = 0.60f, WhiteTighter = 0.12f, WhiteHotter = 0.60f, WhiteMore = 0.25f;
        private const float Dragged = 0.25f;          // of the hand's own speed, thrown on by the flame it carries
        private const float DraggedInABlow = 0.7f, FewerInABlow = 0.4f;     // or it would leave drops of fire hanging in its path
        private const float HandLight = 0.55f, HandLightRange = 2.6f, FlareLight = 1.1f;
        private const float RestGlow = 0.34f, FlareGlow = 0.75f, ChargeGlow = 0.9f;
        private const float WanderSize = 0.011f, WanderRate = 0.31f, WanderTurn = 5f, WanderFingers = 0.10f;
        private const float BreathRise = 0.007f, BreathReach = 0.004f;
        private const float RippleEvery = 5.3f, RippleSeconds = 0.9f, RippleCurl = 0.34f;

        // ── In the air ────────────────────────────────────────────────────────
        private const float BoltSize = 0.070f, BoltStretch = 2.4f, BoltFlameEvery = 0.026f;
        private const float LashTo = 0.46f, WingFlameEvery = 0.16f, WingTo = 0.80f, HookTo = 0.46f, LashFlameEvery = 0.055f;
        private const float GreatSize = 0.24f, GreatFlameEvery = 0.030f;

        // ── What goes on burning ──────────────────────────────────────────────
        private const int   Burns = 8;
        private const float BurnRate = 15f;
        private struct Burn { public bool On; public Vector3 Off; public float Left, All, Size, Carry; }
        private readonly Burn[] _burns = new Burn[Burns];
        private int _nextBurn;

        public override SpellColours Colours => Palette;

        // ── The body ──────────────────────────────────────────────────────────

        public override HandPose Rest(CasterHandsArm arm, in CasterStance stance, out float hz)
        {
            bool left = arm.Index == 0;
            HandPose pose;
            float live = 1f;
            if (stance.Fallen)      { pose = left ? CasterHandsFireMoves.LeftFallen : CasterHandsFireMoves.RightFallen; hz = 0.9f; live = 0f; }
            else if (arm.Pours)     { pose = left ? CasterHandsFireMoves.LeftPour : CasterHandsFireMoves.RightPour; hz = 5.5f; live = 0.35f; }
            else if (arm.Wards)     { pose = left ? CasterHandsFireMoves.LeftShield : CasterHandsFireMoves.RightShield; hz = 6.0f; live = 0.35f; }
            else if (arm.Charge > 0f)
            {
                bool both = Arms[1 - arm.Index].Charge > 0f;
                pose = both ? (left ? CasterHandsFireMoves.LeftBoth : CasterHandsFireMoves.RightBoth)
                            : (left ? CasterHandsFireMoves.LeftGather : CasterHandsFireMoves.RightGather);
                if (both) pose.At += new Vector3(0.020f, left ? 0.030f : -0.020f, -0.030f) * arm.Charge;
                hz = 4f;
                live = 0.4f;
            }
            else if (stance.Guarding) { pose = CasterHandsFireMoves.Waits(false); hz = 5.0f; live = 0.4f; }
            else if (stance.Drawing)
            {
                HandPose open = left ? CasterHandsFireMoves.LeftDraw : CasterHandsFireMoves.RightDraw;
                // Every pull ends nearer to the ribs and with the fist shut harder, until both only shake there.
                pose = HandPose.Lerp(open, CasterHandsFireMoves.Loaded, Mathf.Clamp01(stance.Drawn + (1f - stance.Drawn) * (stance.Breath * 0.5f + 0.5f)));
                hz = 4.5f;
                live = 0.3f;
            }
            else if (stance.Ready)  { pose = CasterHandsFireMoves.Waits(stance.Lead == arm.Index); hz = 5.0f; live = 0.4f; }
            else                    { pose = left ? CasterHandsFireMoves.LeftWalk : CasterHandsFireMoves.RightWalk; hz = 1.8f; }

            if (arm.Side < 0f) pose = pose.Mirror();
            Breathe(ref pose, arm, stance, live);
            if (arm.Wards) pose.At += new Vector3(0f, -0.030f, -0.075f) * stance.GuardJolt;
            return pose;
        }

        // Nothing alive holds still, and nothing alive moves in time with anything else.
        private void Breathe(ref HandPose pose, CasterHandsArm arm, in CasterStance stance, float live)
        {
            float t = stance.Clock * WanderRate + arm.Index * 31.7f;
            float Drift(float lane) => (StageNoise.Value(t, lane, 0.3f) + 0.5f * StageNoise.Value(t * 2.7f, lane, 4f) - 0.75f) * 1.33f;
            pose.At += new Vector3(Drift(1f), Drift(9f), Drift(17f)) * (WanderSize * live);
            pose.At += new Vector3(arm.Side * 0.002f, BreathRise, -BreathReach) * stance.Breath;
            pose.Turn = Quaternion.Euler(Drift(23f) * WanderTurn * live, Drift(29f) * WanderTurn * live, Drift(37f) * WanderTurn * live) * pose.Turn;

            // Now and then the fingers roll through the flame, little finger first.
            float ripple = Mathf.Repeat(stance.Clock + arm.Index * 2.1f, RippleEvery + arm.Index * 1.7f);
            for (int i = 0; i < 4; i++)
            {
                float wave = Mathf.Sin(Mathf.Clamp01((ripple - (3 - i) * 0.10f) / RippleSeconds) * Mathf.PI);
                float open = Mathf.Clamp01(1.05f - pose.Base[i]);     // a shut fist stays shut
                pose.Base[i] += (Drift(43f + i * 5f) * WanderFingers + wave * RippleCurl * 0.5f) * live * open;
                pose.Tips[i] += (Drift(71f + i * 5f) * WanderFingers + wave * RippleCurl) * live * open;
            }
            float strain = arm.Pours ? 0.0022f : 0.0030f * Mathf.Max(arm.Charge, stance.Drawing ? stance.Drawn : 0f);
            if (strain <= 0f) return;
            // Holding back that much fire shakes the arm.
            pose.At += new Vector3(StageNoise.Value(stance.Clock * 17f, arm.Index * 5f, 1f) - 0.5f, StageNoise.Value(stance.Clock * 19f, arm.Index * 5f, 2f) - 0.5f, StageNoise.Value(stance.Clock * 15f, arm.Index * 5f, 3f) - 0.5f) * (strain * 2f);
        }

        public override HandPose Waits(CasterHandsArm arm, bool leads)
        {
            HandPose pose = CasterHandsFireMoves.Waits(leads);
            return arm.Side < 0f ? pose.Mirror() : pose;
        }

        public override HandPose Loads(CasterHandsArm arm)
        {
            HandPose pose = CasterHandsFireMoves.Loaded;
            return arm.Side < 0f ? pose.Mirror() : pose;
        }

        // The hand in front jabs; the one at the ribs has the whole body behind it, and two ways to use it in turn.
        public override HandTake Throwing(CasterHandsArm arm, CastKind kind, Slash way, in CasterStance stance)
        {
            if (kind != CastKind.Bolt) return Next(arm, CasterHandsFireMoves.For(arm, kind, way));
            if (stance.Lead == arm.Index) return CasterHandsFireMoves.Jab;
            _heavies = stance.Clock - _heavyAt < ChainSeconds ? _heavies + 1 : 0;
            _heavyAt = stance.Clock;
            return CasterHandsFireMoves.Heavies[_heavies % CasterHandsFireMoves.Heavies.Length];
        }
        private int   _heavies;
        private float _heavyAt = -100f;
        public override HandPose Braces(CasterHandsArm arm)
        {
            HandPose pose = arm.Index == 0 ? CasterHandsFireMoves.LeftPour : CasterHandsFireMoves.RightPour;
            return arm.Side < 0f ? pose.Mirror() : pose;
        }
        public override HandTake Parry(CasterHandsArm arm, Blow blow) => CasterHandsFireMoves.Parry(arm, blow);

        // ── Living fire ───────────────────────────────────────────────────────

        private void Flame(Vector3 at, Vector3 speed, float life, float from, float to, float heat, float slim = 1.9f, float lift = 1.5f, float curl = 0.30f, float drag = 2.6f, int on = 0)
        {
            // What burns on the hands shows how hot the element runs; what is thrown was given its heat with the cast.
            float cold = on > 0 ? Mathf.Clamp01(1f - Fx.Hot) : 0f, white = on > 0 ? Mathf.Clamp01(Fx.Hot - 1f) : 0f;
            float size = 1f - ColdSmaller * cold - WhiteTighter * white;
            Fx.Swarm.Throw(new Puff { Kind = PuffKind.Tongue, On = on, At = at, Speed = speed, Life = life, From = from * size, To = to * size, Heat = heat * (1f - ColdDuller * cold + WhiteHotter * white),
                                      Long = slim * (1f + 0.35f * white), Lift = lift * (1f + white), Drag = drag, Curl = curl });
        }

        private void Ember(Vector3 at, Vector3 speed, float life, float size, float heat = 1.2f, float lift = 0.5f, float curl = 0.5f)
            => Fx.Swarm.Throw(new Puff { Kind = PuffKind.Speck, At = at, Speed = speed, Life = life, From = size, To = size * 0.5f, Heat = heat, Long = 1.6f, Lift = lift, Drag = 1.2f, Curl = curl });

        private void Smoke(Vector3 at, Vector3 speed, float life, float from, float to, float thick)
            => Fx.Swarm.Throw(new Puff { Kind = PuffKind.Smoke, At = at, Speed = speed, Life = life, From = from, To = to, Heat = thick, Long = 1f, Lift = 0.35f, Drag = 1.4f, Curl = 0.15f });

        public override void Live(CasterHandsArm arm, in CasterStance stance, float seconds)
        {
            SpellFxSwarm swarm = Fx.Swarm;
            CasterHandsRig rig = arm.Rig;
            float there = stance.Fallen ? 0f : (stance.Ready ? 1f : WalkShare) * (1f - arm.Guttered) * (1f - ColdFewer * Mathf.Clamp01(1f - Fx.Hot) + WhiteMore * Mathf.Clamp01(Fx.Hot - 1f));
            float fast  = Mathf.Min(FastestCounted, arm.Speed.magnitude);
            bool  spent = arm.Pours || arm.Charge > 0f;

            // Round the fingers. A hand that moves leaves more behind, so its path can be seen.
            float rate = (FingerFlames * (spent ? 0.45f : 1f) * (arm.Wards ? GuardShare : 1f) * (arm.Carries == Carried.Kindled ? 0.35f : 1f) + fast * FlamesPerSpeed + arm.Flare * 50f) * there * (arm.Striking > 0f ? FewerInABlow : 1f);
            for (int n = swarm.Due(ref arm.FlameCarry, rate, seconds); n > 0; n--)
            {
                int finger = (int)(swarm.Random01() * CasterHandsRig.Fingers);
                float along = Mathf.Sqrt(swarm.Random01());
                Vector3 at = Vector3.Lerp(rig.Joint(finger, 1), rig.Tip(finger), along) + swarm.Within() * 0.004f;
                // Born anywhere along this frame's movement, or a fast hand would leave rows of flames.
                at -= arm.Speed * (seconds * swarm.Random01());
                Flame(at, arm.Speed * (arm.Striking > 0f ? DraggedInABlow : Dragged) + Vector3.up * 0.10f + swarm.Within() * 0.07f, swarm.Range(0.20f, 0.42f),
                      swarm.Range(0.0090f, 0.0130f), swarm.Range(0.0120f, 0.0210f) * (1f + arm.Flare * 0.5f), swarm.Range(0.70f, 1.10f), swarm.Range(1.8f, 2.8f), on: arm.Index + 1);
            }
            Hold(arm, there * (spent ? 0f : arm.Wards ? GuardShare : 1f), seconds);
            if (arm.Charge > 0f || arm.Orb >= 0) Gathered(arm, seconds);
            if (arm.Pours || arm.Jet >= 0) Pour(arm, seconds);
            if (stance.Drawing) Draw(arm, stance, seconds);
            if (arm.Index == 0) { Guard(stance, seconds); Rake(seconds); ComeLate(seconds); KeepBurning(seconds); }

            arm.GlowWanted = RestGlow * there + arm.Flare * FlareGlow + arm.Charge * ChargeGlow + (arm.Pours ? 0.8f : 0f)
                           + (arm.Carries == Carried.Kindled ? 0.65f : 0f) + (stance.Drawing ? 0.35f + 0.6f * stance.Drawn : 0f);
            float power = HandLight * there + arm.Flare * FlareLight + arm.Charge * 0.9f + (arm.Pours ? 1.2f : 0f) + (stance.Drawing ? 0.5f * stance.Drawn : 0f);
            if (power > 0f) Fx.Light.Shine(arm.Index, rig.Palm + Vector3.up * 0.05f, Palette.Light, power, HandLightRange);
        }

        // The spell in the hand, by the shape of its fire.
        private void Hold(CasterHandsArm arm, float there, float seconds)
        {
            SpellFxSwarm swarm = Fx.Swarm;
            CasterHandsRig rig = arm.Rig;
            Vector3 palm = rig.Palm;
            float rate = arm.Carries switch { Carried.Stream => 34f, Carried.Kindled => 16f, Carried.Whirl => 30f, _ => PalmFlames };
            for (int n = swarm.Due(ref arm.PalmCarry, rate * there, seconds); n > 0; n--)
            {
                switch (arm.Carries)
                {
                    case Carried.Stream:       // a tight hissing jet, pointing where it will go
                    {
                        Vector3 way = (rig.PalmWay * 0.45f + rig.FingerWay).normalized;
                        Flame(palm + swarm.Within() * 0.006f, arm.Speed * 0.8f + way * swarm.Range(0.45f, 0.75f), swarm.Range(0.14f, 0.24f),
                              0.0085f, 0.0125f, swarm.Range(1.0f, 1.35f), 3.4f, 0.25f, 0.05f, 1.2f, arm.Index + 1);
                        break;
                    }
                    case Carried.Kindled:      // hardly a flame: the hand itself burns, and sheds embers
                        Ember(rig.Joint((int)(swarm.Random01() * 5f), 1) + swarm.Within() * 0.015f, arm.Speed * 0.6f + swarm.Within() * 0.16f, swarm.Range(0.5f, 1.0f), swarm.Range(0.0011f, 0.0021f), 1.3f, 0.35f, 0.9f);
                        break;
                    case Carried.Whirl:        // drawn inwards, round and round
                    {
                        float turn = swarm.Random01() * 2f * Mathf.PI;
                        Vector3 round = rig.Hand.right * Mathf.Cos(turn) + rig.FingerWay * Mathf.Sin(turn);
                        Vector3 past  = rig.Hand.right * -Mathf.Sin(turn) + rig.FingerWay * Mathf.Cos(turn);
                        swarm.Throw(new Puff { Kind = PuffKind.Tongue, At = palm + round * 0.070f + rig.PalmWay * 0.012f, Speed = arm.Speed + past * 0.42f, Life = 0.34f,
                                               From = 0.0100f, To = 0.0050f, Heat = 1.05f, Long = 2.6f, Drag = 0.4f, Pull = rig.PalmPoint, PullStrength = 3.0f });
                        break;
                    }
                    default:
                        Flame(palm + rig.PalmWay * 0.006f + swarm.Within() * 0.011f, arm.Speed * Dragged + Vector3.up * 0.16f, swarm.Range(0.26f, 0.46f),
                              swarm.Range(0.013f, 0.017f), swarm.Range(0.020f, 0.027f), swarm.Range(0.85f, 1.15f), 2.1f, 1.3f, on: arm.Index + 1);
                        break;
                }
            }
            for (int n = swarm.Due(ref arm.OtherCarry, 3.2f * there, seconds); n > 0; n--)
            {
                if (swarm.Random01() < 0.55f) Ember(palm + swarm.Within() * 0.03f, arm.Speed * 0.4f + Vector3.up * 0.2f + swarm.Within() * 0.15f, swarm.Range(0.5f, 1.1f), swarm.Range(0.0010f, 0.0018f));
                else Smoke(palm + Vector3.up * 0.09f + swarm.Within() * 0.02f, arm.Speed * 0.3f + Vector3.up * 0.18f, 0.9f, 0.018f, 0.050f, 0.30f);
            }
        }

        // ── Gathering, pouring, warding, drawing ──────────────────────────────

        private void Gathered(CasterHandsArm arm, float seconds)
        {
            CasterHandsArm other = Arms[1 - arm.Index];
            bool both = arm.Charge > 0f && other.Charge > 0f;
            // One heart between two hands: the right one carries it.
            if (arm.Charge <= 0f || (both && arm.Index == 0))
            {
                if (arm.Orb >= 0) Fx.Bodies.LetGo(arm.Orb, 0.18f);
                arm.Orb = -1;
                return;
            }
            if (arm.Orb < 0) arm.Orb = Fx.Bodies.Take(BodyShape.Orb);
            Vector3 at = both ? (arm.Rig.Palm + other.Rig.Palm) * 0.5f : arm.Rig.Palm + arm.Rig.PalmWay * 0.045f;
            float size = Mathf.Lerp(0.03f, both ? 0.150f : 0.085f, Mathf.Sqrt(arm.Charge)) * (1f + 0.05f * Mathf.Sin(Fx.Clock * 23f));
            Fx.Bodies.Place(arm.Orb, at, Quaternion.Euler(Fx.Clock * 70f, Fx.Clock * 110f, 0f), Vector3.one * size);
            Fx.Bodies.Power(arm.Orb, 0.35f + 0.85f * arm.Charge);
            for (int n = Fx.Swarm.Due(ref arm.PourCarry, 34f + 60f * arm.Charge, seconds); n > 0; n--)
            {
                Vector3 off = Fx.Swarm.Within().normalized;
                Flame(at + off * (size * 0.42f), Vector3.Cross(off, Fx.Eye.forward) * 0.25f + Vector3.up * 0.08f + arm.Speed * 0.6f, Fx.Swarm.Range(0.14f, 0.30f), size * 0.11f, size * 0.20f, 1.0f);
            }
        }

        private void Pour(CasterHandsArm arm, float seconds)
        {
            SpellFxSwarm swarm = Fx.Swarm;
            if (!arm.Pours || arm.PourTime < 0f)
            {
                arm.PourTime += seconds;     // nothing flows before the hand is there
                if (arm.Jet >= 0) Fx.Bodies.LetGo(arm.Jet, JetDies);
                arm.Jet = -1;
                return;
            }
            if (arm.Jet < 0) arm.Jet = Fx.Bodies.Take(BodyShape.Jet);
            arm.PourTime += seconds;
            // It swells as the shoulder is driven in, is fullest on the count, and thins again.
            float beat  = Mathf.Repeat(arm.PourTime + CasterHands.PourAfter + SwellsBefore, CasterHands.PourStep) / CasterHands.PourStep;
            float surge = Mathf.Sin(Mathf.Clamp01(beat * 1.6f) * Mathf.PI) * Mathf.Clamp01(arm.PourTime * 6f);
            Vector3 from = arm.Rig.Palm + arm.Rig.PalmWay * 0.02f, line = arm.PourAt - from, way = line.normalized;
            Fx.Bodies.Span(arm.Jet, from, 0.020f + 0.008f * surge, arm.PourAt, 0.115f + 0.045f * surge);
            Fx.Bodies.Grow(arm.Jet, arm.PourTime * 5.5f);
            Fx.Bodies.Point(arm.Jet, 1f - Mathf.Clamp01(arm.PourTime * 4f));     // it breaks out as a spear
            Fx.Bodies.Power(arm.Jet, 0.85f + 0.25f * surge);
            float speed = 8.5f, life = Mathf.Min(0.42f, line.magnitude / speed);
            for (int n = swarm.Due(ref arm.PourCarry, 95f + 75f * surge, seconds); n > 0; n--)
            {
                float pace = swarm.Range(0.75f, 1.1f);
                Flame(from + way * swarm.Range(0f, 0.12f), (way + swarm.Within() * 0.075f) * (speed * pace), life / pace * 0.96f, 0.014f, swarm.Range(0.050f, 0.095f), swarm.Range(0.75f, 1.15f), 1.7f, 0.8f, 0.6f, 0.2f);
            }
            if (arm.PourTime < life) return;
            if (swarm.Random01() < seconds * 55f * swarm.Richness)
            {
                Vector3 off = Vector3.ProjectOnPlane(swarm.Within(), way).normalized;
                Flame(arm.PourAt - way * 0.05f, off * swarm.Range(0.5f, 1.5f) - way * 0.2f, swarm.Range(0.18f, 0.34f), 0.030f, 0.060f, 0.9f);
                if (swarm.Random01() < 0.4f) Ember(arm.PourAt - way * 0.08f, off * swarm.Range(1f, 3f) - way, swarm.Range(0.3f, 0.6f), 0.004f, 1.3f, -2.5f);
            }
            if (swarm.Random01() < seconds * 3f) Catch(arm.PourAt + Vector3.ProjectOnPlane(swarm.Within() * 0.16f, way), 1.4f, 0.8f);
        }
        private const float SwellsBefore = 0.125f, JetDies = 3f / 60f;     // gone before the hand that poured it shuts

        // The shield hangs before the forearm that bears it and leans with it. Embers fall from its rim.
        private void Guard(in CasterStance stance, float seconds)
        {
            SpellFxShield shield = Fx.Shield;
            CasterHandsArm bearer = Arms[0].Shielded ? Arms[0] : Arms[1].Shielded ? Arms[1] : null;
            if (bearer == null)
            {
                if (shield.Up) DrawnBack(shield);
                shield.LetGo();
                return;
            }
            Vector3 ahead = Fx.Eye.forward;
            Vector3 out0  = (ahead - bearer.Rig.PalmWay * ShieldLean).normalized;
            Vector3 fist  = bearer.Rig.Joint(2, 0);
            shield.Place(bearer.Rig.OnForearm(ShieldAlong) + ahead * ShieldAhead + Fx.Eye.TransformVector(ShieldOff.x * bearer.Side, ShieldOff.y, 0f), Quaternion.LookRotation(out0, Fx.Eye.up), ShieldRadius, fist);
            shield.Raise();
            _bearer = bearer;
            SpellFxSwarm swarm = Fx.Swarm;
            for (int n = swarm.Due(ref _guardCarry, (10f + 12f * Mathf.Min(1.5f, Fx.Hot)) * shield.Grown, seconds); n > 0; n--)
            {
                Vector3 off = OnRim(swarm.Random01());
                Vector3 at = shield.At + off * (shield.Radius * RimShare);
                if (swarm.Random01() < 0.55f * Fx.Hot) Flame(at, (off * 0.35f + Fx.Eye.up * 0.5f) * swarm.Range(0.2f, 0.7f), swarm.Range(0.16f, 0.32f), 0.010f, swarm.Range(0.013f, 0.022f), swarm.Range(0.7f, 1.0f), 2.6f, 1.2f);
                else Ember(at, off * 0.25f + swarm.Within() * 0.2f, swarm.Range(0.4f, 0.9f), swarm.Range(0.0012f, 0.0024f), 1.2f, -0.5f);
            }
            Fx.Light.Shine(bearer.Index, shield.At, Palette.Light, 0.30f + 0.45f * Fx.Hot + 0.5f * stance.GuardJolt, HandLightRange);
        }

        private Vector3 OnRim(float share)
        {
            float turn = share * 2f * Mathf.PI;
            return Fx.Eye.right * Mathf.Cos(turn) + Fx.Eye.up * Mathf.Sin(turn);
        }
        private const float ShieldAlong = 1.02f, ShieldAhead = 0.095f, ShieldRadius = 0.150f, ShieldLean = 0.45f, RimShare = 0.92f;
        private static readonly Vector2 ShieldOff = new Vector2(0.050f, 0.050f);
        private CasterHandsArm _bearer;

        // Let go, it runs back into the fist as sparks.
        private void DrawnBack(SpellFxShield shield)
        {
            SpellFxSwarm swarm = Fx.Swarm;
            for (int n = swarm.Some(34); n > 0; n--)
            {
                Vector3 off = OnRim(swarm.Random01()) * (shield.Radius * swarm.Range(0.35f, 1f));
                swarm.Throw(new Puff { Kind = PuffKind.Speck, At = shield.At + off, Speed = Vector3.Cross(Fx.Eye.forward, off) * swarm.Range(2f, 6f) + swarm.Within() * 0.2f, Life = swarm.Range(0.18f, 0.36f),
                                       From = swarm.Range(0.0020f, 0.0042f), To = 0.0014f, Heat = 1.4f, Long = 2.6f, Drag = 1.5f, Pull = _bearer.Rig.PalmPoint, PullStrength = swarm.Range(9f, 16f) });
            }
            _bearer.Flare = Mathf.Max(_bearer.Flare, 0.7f);
        }
        private float _guardCarry;

        private void Draw(CasterHandsArm arm, in CasterStance stance, float seconds)
        {
            SpellFxSwarm swarm = Fx.Swarm;
            float inward = 0.45f + 0.55f * Mathf.Clamp01(stance.Breath + 0.4f);
            for (int n = swarm.Due(ref arm.PourCarry, (42f + 40f * stance.Drawn) * inward, seconds); n > 0; n--)
            {
                // From the ground at the player's side, never from between them and the enemy.
                Vector3 at = Fx.Eye.position + Vector3.ProjectOnPlane(Fx.Eye.forward, Vector3.up).normalized * swarm.Range(0.7f, 1.8f)
                           + Fx.Eye.right * (arm.Side * swarm.Range(0.45f, 1.5f));
                at.y = Fx.Ground + 0.03f;
                swarm.Throw(new Puff { Kind = swarm.Random01() < 0.72f ? PuffKind.Speck : PuffKind.Tongue, At = at, Speed = Vector3.up * swarm.Range(0.3f, 1.0f) + swarm.Within() * 0.4f,
                                       Life = 1.5f, From = swarm.Range(0.0025f, 0.0050f), To = 0.0035f, Heat = 1.3f, Long = 2.4f, Drag = 1.3f, Curl = 0.35f,
                                       Pull = arm.Rig.PalmPoint, PullStrength = swarm.Range(3.5f, 6.5f) });
            }
        }

        // ── Thrown ────────────────────────────────────────────────────────────

        public override void Leave(ref Shot shot)
        {
            CasterHandsArm arm = Arms[shot.Arm];
            SpellFxSwarm swarm = Fx.Swarm;
            Vector3 way = (shot.Target - shot.From).normalized;
            arm.Flare = Mathf.Max(arm.Flare, shot.Kind == CastKind.Great ? 1.6f : 1f);
            shot.Lamp = Fx.Light.Borrow();
            Vector3 path = shot.Target - shot.From;
            float   time = Mathf.Max(0.03f, shot.Lands - shot.Leaves);
            bool    fan  = shot.Kind == CastKind.Lash && shot.Look != ThrownLook.Coals;
            bool    spear = shot.Look == ThrownLook.Cinder || shot.Look == ThrownLook.Straight;
            if (shot.Look == ThrownLook.Coals) return;     // still shut in the fist
            bool    wick = shot.Look == ThrownLook.Wick;
            shot.Body = Fx.Bodies.Take(wick ? BodyShape.Jet : fan ? BodyShape.Crescent : spear ? BodyShape.Jet : BodyShape.Orb);
            Fx.Bodies.Power(shot.Body, fan ? 1.5f : spear ? (shot.Look == ThrownLook.Cinder ? NeedlePower : SpearPower) : 1.9f);
            if (spear)
            {
                Fx.Bodies.Point(shot.Body, 1f);
                Fx.Bodies.Grow(shot.Body, 1f);
                Spear(shot, shot.From, 0f);
            }
            switch (shot.Look)
            {
                case ThrownLook.Cinder:      // a needle, and the sparks come after it
                    Flash(shot.From, way);
                    for (int n = swarm.Some(12); n > 0; n--)
                    {
                        float late = time + swarm.Range(0.03f, 0.14f);
                        swarm.Throw(new Puff { Kind = PuffKind.Speck, At = shot.From + swarm.Within() * 0.012f, Speed = (path + swarm.Within() * 0.16f) / late, Life = late * 1.1f,
                                               From = swarm.Range(0.0024f, 0.0044f), To = 0.0030f, Heat = 1.6f, Long = 1.8f });
                    }
                    break;
                case ThrownLook.Straight:    // a spear as thick as the arm, and a wreath torn off the knuckles
                    Wreath(shot.From, way, 12, 0.6f, 0.020f, 0.034f);
                    Glow(shot.From + way * 0.06f, 0.11f, 0.09f, 0.9f);
                    break;
                case ThrownLook.Bloom:       // opens all at once in front of the palm
                    for (int n = swarm.Some(24); n > 0; n--)
                    {
                        Vector3 off = Vector3.ProjectOnPlane(swarm.Within(), way).normalized;
                        Flame(shot.From + way * 0.05f + off * 0.02f, off * swarm.Range(0.6f, 2.0f) + way * swarm.Range(1.4f, 3.4f), swarm.Range(0.09f, 0.20f), 0.018f, swarm.Range(0.026f, 0.042f), 1.2f, 1.7f, 0.8f, 0.6f, 6f);
                    }
                    Glow(shot.From + way * 0.12f, 0.12f, 0.11f, 0.7f);
                    break;
                case ThrownLook.Wick:
                    Fx.Bodies.Point(shot.Body, WickPoint);
                    Fx.Bodies.Grow(shot.Body, 1.2f);
                    Fx.Bodies.Power(shot.Body, 1.15f);
                    Column(ref shot);
                    break;
                case ThrownLook.Wing:        // nothing beside the cut itself, and what still ties it to the hand
                case ThrownLook.Hook:
                    shot.Tail = Fx.Bodies.Take(BodyShape.Jet);
                    Fx.Bodies.Point(shot.Tail, 1f);
                    Fx.Bodies.Grow(shot.Tail, 1.2f);
                    Fx.Bodies.Power(shot.Tail, TailPower);
                    Sheet(ref shot);
                    break;
                default:
                    Breath(shot.From, way, shot.Kind == CastKind.Great ? 26 : 11, 0.30f, 0.8f, 3.6f, 0.050f);
                    break;
            }
            for (int n = fan ? 0 : swarm.Some(5); n > 0; n--)
                Ember(shot.From, (way + swarm.Within() * 0.5f) * swarm.Range(1f, 4f), swarm.Range(0.25f, 0.6f), swarm.Range(0.0018f, 0.0034f), 1.4f, -1.2f);
        }

        // Short, white and outwards, a star round the knuckles: straight ahead the fist itself would hide it.
        private void Flash(Vector3 at, Vector3 way)
        {
            Glow(at, 0.17f, 0.055f, 2.2f);
            Vector3 up = Vector3.ProjectOnPlane(Fx.Eye.up, way).normalized;
            for (int i = 0; i < FlashRays; i++)
            {
                Vector3 off = Quaternion.AngleAxis(360f * (i + Fx.Swarm.Range(-0.25f, 0.25f)) / FlashRays, way) * up;
                Flame(at + off * 0.030f, off * Fx.Swarm.Range(0.5f, 1.2f), Fx.Swarm.Range(0.050f, 0.070f), 0.036f, 0.030f, 3.2f, 1.8f, 0f, 0f, 4f);
            }
        }
        private const int FlashRays = 9;

        // What the fist breaks through as it stops: a sleeve of fire that goes on where the fist stands.
        private void Wreath(Vector3 from, Vector3 way, int pieces, float outwards, float size, float grown)
        {
            for (int n = Fx.Swarm.Some(pieces); n > 0; n--)
            {
                Vector3 off = Vector3.ProjectOnPlane(Fx.Swarm.Within(), way).normalized;
                Flame(from + off * 0.022f, off * (outwards * Fx.Swarm.Range(0.5f, 1.2f)) + way * Fx.Swarm.Range(2.5f, 5.5f), Fx.Swarm.Range(0.06f, 0.13f), size, Fx.Swarm.Range(0.7f, 1f) * grown, 1.25f, 2.6f, 0.5f, 0.15f, 7f);
            }
        }

        // While the hand still cuts, the sheet reaches from where its edge or its knuckles began to where they are now.
        public override void Draw(ref Shot shot, float seconds)
        {
            CasterHandsRig rig = Arms[shot.Arm].Rig;
            if (shot.Look == ThrownLook.Coals)
            {
                // Too much for one fist: it leaks out between the fingers and stays behind in the air.
                Vector3 now = rig.Front, was = Fx.Eye.TransformPoint(shot.CutFrom);
                shot.CutFrom = Fx.Eye.InverseTransformPoint(now);
                for (int n = Fx.Swarm.Some(FistFlames); n > 0; n--)
                    Flame(Vector3.Lerp(was, now, Fx.Swarm.Random01()) + Fx.Swarm.Within() * 0.014f, (now - was).normalized * Fx.Swarm.Range(0.2f, 0.8f), Fx.Swarm.Range(0.04f, 0.08f), 0.018f, 0.010f, 1.7f, 2.2f, 0.4f, 0.1f, 4f);
                Fx.Light.Shine(shot.Lamp, now, Palette.Light, 1.15f, 3f);
                return;
            }
            if (shot.Look == ThrownLook.Wick) Column(ref shot);
            else Sheet(ref shot);
            bool wing = shot.Look == ThrownLook.Wing;
            Vector3 one = wing ? rig.Joint(4, 0) : rig.Joint(1, 0), two = wing ? rig.Tip(4) : rig.Joint(4, 0), back = wing ? -rig.EdgeWay : -rig.FingerWay;
            for (int n = Fx.Swarm.Some(EdgeFlames); n > 0; n--)
                Flame(Vector3.Lerp(one, two, Fx.Swarm.Random01()), back * Fx.Swarm.Range(0.2f, 0.9f) + Fx.Eye.up * 0.3f, Fx.Swarm.Range(0.06f, 0.11f), 0.018f, 0.024f, 1.6f, 2.2f, 0.5f, 0.1f, 5f);
        }

        // The fingers snap apart: a few heavy coals, each with a tail, spread over the enemy from face to feet.
        public override void Release(ref Shot shot)
        {
            // Once more where the hand has stopped, or it would set out from a frame behind it.
            if (shot.Look == ThrownLook.Wick) { Column(ref shot); return; }
            if (shot.Look != ThrownLook.Coals) { Sheet(ref shot); return; }
            SpellFxSwarm swarm = Fx.Swarm;
            CasterHandsRig rig = Arms[shot.Arm].Rig;
            shot.From = shot.Last = rig.Palm;
            shot.Bend = Vector3.zero;
            Vector3 path = shot.Target - shot.From, way = path.normalized;
            float   time = Mathf.Max(0.03f, shot.Lands - shot.Held);
            shot.Body = Fx.Bodies.Take(BodyShape.Orb);
            Fx.Bodies.Power(shot.Body, 1.9f);
            for (int k = -CoalsEachSide; k <= CoalsEachSide; k++)
            {
                if (k == 0) continue;     // the middle one is the body itself
                Vector3 to = path + CoalOff(k), from = rig.Tip(k < 0 ? 1 : 3);
                float   late = time * swarm.Range(1.0f, 1.12f), size = swarm.Range(0.034f, 0.046f);
                Vector3 speed = (to - (from - shot.From)) / late;
                swarm.Throw(new Puff { Kind = PuffKind.Speck, At = from, Speed = speed, Life = late * 1.15f, From = size, To = size * 0.8f, Heat = 2.2f, Long = 1.3f });
                for (int n = 0; n < CoalTail; n++)
                    swarm.Throw(new Puff { Kind = PuffKind.Tongue, At = from, Speed = speed * (0.97f - 0.11f * n), Life = late, From = size * (0.95f - 0.12f * n), To = size * 0.6f, Heat = 1.5f - 0.18f * n, Long = 3.0f, Curl = 0.05f });
            }
            Glow(shot.From + way * 0.05f, 0.13f, 0.07f, 1.1f);
            Breath(shot.From, way, 8, 0.6f, 0.8f, 2.6f, 0.028f);
        }

        private Vector3 CoalOff(int k) => Fx.Eye.right * (k * CoalSpread) + Fx.Eye.up * (k % 2 == 0 ? -0.24f : 0.13f);

        // A fist that rises pulls one tongue of fire up with it, from where it started to well over the knuckles, along
        // the inner side of the arm, which would hide it otherwise.
        private void Column(ref Shot shot)
        {
            Vector3 up = Fx.Eye.up, inside = Fx.Eye.right * (Arms[shot.Arm].Side < 0f ? BesideLeft : -BesideArm);
            Vector3 fist = Arms[shot.Arm].Rig.Front + inside, root = Vector3.Lerp(Fx.Eye.TransformPoint(shot.CutFrom) + inside, fist, 0.35f);
            shot.Line = Vector2.up;
            shot.From = shot.Last = fist;
            Fx.Bodies.Span(shot.Body, root, WickRoot, fist + up * WickTall, WickWide);
            // Loose flames all along it, or it would be a blade in the fist.
            for (int n = Fx.Swarm.Some(WickFlames); n > 0; n--)
                Flame(Vector3.Lerp(root, fist + up * WickTall, Fx.Swarm.Random01()) + Fx.Swarm.Within() * 0.014f, up * Fx.Swarm.Range(0.8f, 2.4f) + Fx.Swarm.Within() * 0.30f, Fx.Swarm.Range(0.07f, 0.15f), 0.020f, 0.030f, 1.3f, 2.2f, 0.9f, 0.3f, 3f);
            Fx.Light.Shine(shot.Lamp, fist, Palette.Light, 1.15f, 3f);
        }

        private void Sheet(ref Shot shot)
        {
            CasterHandsRig rig = Arms[shot.Arm].Rig;
            Vector3 edge = shot.Look == ThrownLook.Wing ? rig.Edge : rig.Front, eye = Fx.Eye.position;
            Vector3 a = eye + (Fx.Eye.TransformPoint(shot.CutFrom) - eye) * SheetAhead, b = eye + (edge - eye) * SheetAhead;
            // Behind a fist there is an arm, which would hide a cut that lies along it: it goes on past the knuckles.
            if (shot.Look != ThrownLook.Wing) b += Vector3.ProjectOnPlane(b - a, Fx.Eye.forward).normalized * PastFist;
            Vector3 line = Fx.Eye.InverseTransformDirection(b - a);
            shot.Line = new Vector2(line.x, line.y);
            shot.Size = Mathf.Max(LeastSheet, (b - a).magnitude * 0.5f);
            shot.From = shot.Last = (a + b) * 0.5f + Fx.Eye.forward * (shot.Size * SheetBows);
            PlaceCut(shot, shot.From, shot.Size);
            Fx.Bodies.Point(shot.Body, Held(shot) * (shot.Look == ThrownLook.Wing ? 1f : PastFistFull));
            Fx.Bodies.Grow(shot.Body, 1f);
            Tail(shot, shot.From, Fan(shot).sweep, shot.Size);
            Fx.Light.Shine(shot.Lamp, shot.From, Palette.Light, 1.15f, 3f);
        }

        // A cut bows towards the enemy whichever hand made it and whichever way it went.
        private void PlaceCut(in Shot shot, Vector3 at, float size)
        {
            (Vector3 sweep, Vector3 lick) = Fan(shot);
            lick = Vector3.ProjectOnPlane(lick, sweep).normalized;
            Fx.Bodies.Place(shot.Body, at, Quaternion.LookRotation(Vector3.Cross(sweep, lick) * Held(shot), lick), new Vector3(size, size * (shot.Look == ThrownLook.Hook ? HookTall : 1f), size));
        }

        // Which end of the shape the hand is at: 1 or -1, by whether its own axis runs with the cut or against it.
        private float Held(in Shot shot)
        {
            (Vector3 sweep, Vector3 lick) = Fan(shot);
            return Vector3.Dot(Vector3.Cross(sweep, lick), Fx.Eye.forward) < 0f ? -1f : 1f;
        }

        private void Tail(in Shot shot, Vector3 cut, Vector3 sweep, float size)
            => Fx.Bodies.Span(shot.Tail, shot.Look == ThrownLook.Wing ? Arms[shot.Arm].Rig.Edge : Arms[shot.Arm].Rig.Front, 0.020f, cut + sweep * (size * TailReach), 0.050f);
        private const float PastFist = 0.050f, PastFistFull = 0.35f, BesideArm = 0.040f, BesideLeft = -0.010f, WickTall = 0.150f, WickRoot = 0.010f, WickWide = 0.034f, WickFollows = 0.55f, WickPoint = 0.5f, WickFlames = 6f, HookTall = 1.5f;
        private const float TailPower = 1.2f, TailReach = 0.55f, TailLasts = 0.12f, TailHolds = 4f / 60f, EdgeFlames = 3f, SheetAhead = 1.06f, LeastSheet = 0.11f, SheetBows = 0.35f;

        // From the knuckles to the enemy in one line. Its root lets go of the fist once its point is well on its way.
        private void Spear(in Shot shot, Vector3 point, float share)
        {
            bool thick = shot.Look == ThrownLook.Straight;
            Vector3 way  = (shot.Target - shot.From).normalized;
            float   all   = Mathf.Max(1e-3f, shot.Lands - shot.Leaves), holds = Mathf.Min(RootHolds, RootSeconds / all);
            // The further it has to go, the more of its tail comes after it: it is a bolt, not a rope.
            float   comes = Mathf.Lerp(RootFollows, RootFollowsFar, Mathf.InverseLerp(NearFlight, FarFlight, all));
            // The view moves on under a fist that stands: the fire starts at the knuckles wherever they are now.
            Vector3 fist = Arms[shot.Arm].Motion.Part == HandMotion.Stands ? Arms[shot.Arm].Rig.Front : shot.From;
            Vector3 root = Vector3.Lerp(fist, shot.Target, Mathf.Clamp01((share - holds) / (1f - holds)) * comes);
            // It is a shape from the moment it leaves, not a spot that grows into one.
            Vector3 tip  = point + way * Mathf.Lerp(FirstLength * Vector3.Distance(shot.From, shot.Target), 0.05f, share);
            Fx.Bodies.Span(shot.Body, root, thick ? 0.036f : 0.034f, tip, thick ? 0.120f : 0.085f);
        }
        private const float RootSeconds = 4f / 60f, RootFollowsFar = 0.75f, NearFlight = 0.05f, FarFlight = 0.20f, RootHolds = 0.60f, RootFollows = 0.12f, FirstLength = 0.30f, SpearPower = 1.35f, NeedlePower = 2.0f, SpearLasts = 0.13f;

        // A short tongue of fire from the hand itself.
        private void Breath(Vector3 from, Vector3 way, int pieces, float wide, float slowest, float fastest, float size)
        {
            for (int n = Fx.Swarm.Some(pieces); n > 0; n--)
                Flame(from + Fx.Swarm.Within() * 0.012f, (way + Fx.Swarm.Within() * wide) * Fx.Swarm.Range(slowest, fastest), Fx.Swarm.Range(0.10f, 0.24f), 0.014f, Fx.Swarm.Range(size * 0.55f, size), 1.1f, 2.0f, 0.8f, 0.4f, 5f);
        }

        private void Glow(Vector3 at, float size, float life, float power)
            => Fx.Swarm.Throw(new Puff { Kind = PuffKind.Glow, At = at, Life = life, From = size * 0.6f, To = size, Heat = power, Long = 1f });

        private const float CoalSpread = 0.17f;
        private const int   CoalsEachSide = 2, CoalTail = 4, FistFlames = 7;

        public override void Fly(ref Shot shot, Vector3 at, float share, float seconds)
        {
            SpellFxSwarm swarm = Fx.Swarm;
            Vector3 step = at - shot.Last;
            float far = step.magnitude;
            Vector3 way = far > 1e-5f ? step / far : (shot.Target - shot.From).normalized;
            bool great = shot.Kind == CastKind.Great || shot.Kind == CastKind.Burst;
            float every;
            if (shot.Look == ThrownLook.Wick)
            {
                // It leans over onto the enemy as it goes, and its foot comes after it.
                Vector3 root = Vector3.Lerp(shot.From, shot.Target + Vector3.down * WickTall, share * WickFollows);
                for (int n = swarm.Some(WickFlames * 0.5f); n > 0; n--)
                    Flame(Vector3.Lerp(root, at + Fx.Eye.up * WickTall, swarm.Random01()) + swarm.Within() * 0.02f, Vector3.up * swarm.Range(0.6f, 1.8f) + swarm.Within() * 0.3f, swarm.Range(0.08f, 0.18f), 0.020f, 0.034f, 1.1f, 2.2f, 0.9f, 0.3f, 3f);
                Fx.Bodies.Span(shot.Body, root, WickRoot, at + Fx.Eye.up * (WickTall * (1f + 1.2f * share)), WickWide * (1f + 1.2f * share));
            }
            else if (shot.Kind == CastKind.Lash && shot.Look != ThrownLook.Coals)
            {
                (Vector3 sweep, Vector3 lick) = Fan(shot);
                float size = Mathf.Lerp(shot.Size, shot.Look == ThrownLook.Wing ? WingTo : shot.Look == ThrownLook.Hook ? HookTo : LashTo, share);
                PlaceCut(shot, at, size);
                Fx.Bodies.Point(shot.Body, Held(shot) * (shot.Look == ThrownLook.Wing ? 1f : PastFistFull) * (1f - share));
                if (shot.Tail >= 0) Tail(shot, at, sweep, size);
                if (shot.Tail >= 0 && shot.Age - shot.Held > TailHolds)
                {
                    Fx.Bodies.LetGo(shot.Tail, TailLasts);     // or it would hang there like a beam
                    shot.Tail = -1;
                }
                every = shot.Look == ThrownLook.Wing ? WingFlameEvery : LashFlameEvery;
                for (shot.Carry += far; shot.Carry > every; shot.Carry -= every)
                {
                    Vector3 on = at - way * (shot.Carry * swarm.Random01()) + sweep * (size * swarm.Range(-0.9f, 0.9f));
                    Flame(on, way * swarm.Range(1.0f, 3.0f) + sweep * 0.8f + lick * 0.3f, swarm.Range(0.14f, 0.30f), 0.022f, 0.040f, 0.95f, 2.0f, 1.2f);
                }
            }
            else if (shot.Look == ThrownLook.Cinder || shot.Look == ThrownLook.Straight) Spear(shot, at, share);
            else
            {
                (float wide, float stretch) = shot.Look switch
                {
                    ThrownLook.Bloom => (1.35f, 1.2f), ThrownLook.Coals => (0.55f, 1.4f), _ => (1f, BoltStretch),
                };
                float size = (great ? GreatSize : BoltSize) * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(share * 4f)) * (0.85f + 0.15f * shot.Power) * wide;
                Fx.Bodies.Place(shot.Body, at, Quaternion.LookRotation(way) * Quaternion.Euler(0f, 0f, Fx.Clock * 500f), new Vector3(size, size, size * (great ? 1.35f : stretch)));
                every = great ? GreatFlameEvery : BoltFlameEvery;
                for (shot.Carry += far; shot.Carry > every; shot.Carry -= every)
                    Flame(at - way * (shot.Carry + size * 0.4f) + swarm.Within() * (size * 0.30f), way * swarm.Range(0.6f, 2.2f) + swarm.Within() * 0.35f, swarm.Range(0.14f, great ? 0.46f : 0.32f),
                          size * (great ? 0.34f : 0.52f) * swarm.Range(0.8f, 1.25f), size * 0.22f, swarm.Range(0.95f, 1.35f), 2.1f, 1.0f, 0.5f);
            }
            Fx.Light.Shine(shot.Lamp, at, Palette.Light, great ? 2.6f : 1.15f, great ? 4.5f : 3f);
        }

        /// <summary>The way a lash was swept, and the way its flames trail.</summary>
        private (Vector3 sweep, Vector3 lick) Fan(in Shot shot)
        {
            Vector3 right = Fx.Eye.right, up = Fx.Eye.up, back = -Fx.Eye.forward;
            Vector3 sweep = (right * shot.Line.x + up * shot.Line.y).normalized;
            return (sweep, shot.Look == ThrownLook.Wick ? (right * (Arms[shot.Arm].Side * 0.85f) + back * 0.50f).normalized : (up * 0.90f + back * 0.45f).normalized);
        }

        // ── Landing ───────────────────────────────────────────────────────────

        public override void Land(ref Shot shot, Vector3 at)
        {
            SpellFxSwarm swarm = Fx.Swarm;
            Vector3 way = (shot.Target - shot.From).normalized, back = -way;
            bool great = shot.Kind == CastKind.Great || shot.Kind == CastKind.Burst;
            float p = shot.Power;
            if (!great) Glow(at + back * 0.12f, 0.22f, 0.10f, 1.1f);
            if (shot.Look == ThrownLook.Coals)
            {
                Fx.Bodies.LetGo(shot.Body, 0.05f);
                for (int k = -CoalsEachSide; k <= CoalsEachSide; k++)
                {
                    Vector3 on = at + CoalOff(k) + back * 0.05f;
                    for (int n = swarm.Some(4); n > 0; n--) Ember(on, back * swarm.Range(0.3f, 1.4f) + swarm.Within() * 1.4f, swarm.Range(0.25f, 0.6f), swarm.Range(0.002f, 0.004f), 1.5f, -3.5f);
                    for (int n = swarm.Some(3); n > 0; n--) Flame(on, swarm.Within() * 0.8f + back * 0.3f, swarm.Range(0.12f, 0.26f), 0.018f, 0.034f, 1.1f);
                    if (k % 2 == 0) Catch(on, 1.2f, 0.55f);
                }
                Fx.Scorch.Burn(Fx.Victim, at + Fx.Eye.right * CoalSpread, way, 0.050f);
                Fx.Scorch.Burn(Fx.Victim, at - Fx.Eye.right * CoalSpread, way, 0.045f);
                Fx.Sparks.Fly(at + back * 0.08f, back * 0.5f + Vector3.down * 0.2f, Spark, 0.7f * p, 0.30f);
            }
            else if (shot.Kind == CastKind.Lash)
            {
                (Vector3 sweep, Vector3 lick) = Fan(shot);
                Fx.Scorch.Burn(Fx.Victim, at + sweep * 0.09f, way, 0.075f);
                Fx.Scorch.Burn(Fx.Victim, at - sweep * 0.06f, way, 0.060f);
                if (shot.Look == ThrownLook.Wick)
                    // It climbs what it has hit.
                    for (int n = swarm.Some(16); n > 0; n--)
                        Flame(at + back * 0.06f + swarm.Within() * 0.06f + Vector3.down * 0.18f, Vector3.up * swarm.Range(1.0f, 3.4f), swarm.Range(0.18f, 0.36f), 0.022f, swarm.Range(0.026f, 0.044f), 1.2f, 3.0f, 1.2f, 0.2f, 3f);
                Fx.Bodies.LetGo(shot.Body, 0.26f, sweep * 0.7f + way * 0.3f);
                bool cut = shot.Look == ThrownLook.Wing;
                if (shot.Tail >= 0) Fx.Bodies.LetGo(shot.Tail, TailLasts);
                for (int n = swarm.Some((cut ? 9 : 18) * p); n > 0; n--)
                {
                    float along = swarm.Range(-0.36f, 0.36f);
                    Flame(at + sweep * along + back * 0.05f, sweep * (cut ? swarm.Range(2.0f, 4.0f) : swarm.Range(0.4f, 2.0f)) + lick * swarm.Range(0.1f, cut ? 0.3f : 0.7f) + back * 0.25f, swarm.Range(0.18f, 0.40f), 0.024f, swarm.Range(0.035f, 0.058f), 1.0f);
                }
                Fx.Sparks.Fly(at + back * 0.08f, sweep * 1.1f + back * 0.35f + Vector3.up * 0.2f, Spark, 0.85f * p, 0.40f);
                Catch(at + sweep * 0.14f + lick * 0.02f, 1.3f, 0.85f);
                Catch(at - sweep * 0.12f, 0.9f, 0.7f);
            }
            else
            {
                Fx.Bodies.LetGo(shot.Body, great ? 0.14f : shot.Look == ThrownLook.Cinder || shot.Look == ThrownLook.Straight ? SpearLasts : 0.09f);
                float reach = great ? 2.2f : 1f;
                Fx.Scorch.Burn(Fx.Victim, at, way, great ? 0.20f : 0.085f);
                for (int n = swarm.Some(great ? 46 : 24); n > 0; n--)
                {
                    Vector3 off = Vector3.ProjectOnPlane(swarm.Within(), way).normalized;
                    Flame(at + back * 0.05f + off * 0.03f, off * (swarm.Range(0.6f, 2.6f) * reach) + back * swarm.Range(0f, 0.9f), swarm.Range(0.10f, great ? 0.55f : 0.24f),
                          0.026f * Mathf.Sqrt(reach), swarm.Range(0.038f, 0.062f) * Mathf.Sqrt(reach), swarm.Range(1.0f, 1.5f), 1.8f, 1.4f, 0.4f, 4.2f);
                }
                if (shot.Look == ThrownLook.Cinder) _late = new Late { At = at + back * 0.10f, Way = back * 0.6f + Vector3.up * 0.35f, In = LateSeconds };
                else Fx.Sparks.Fly(at + back * 0.10f, back * 0.6f + Vector3.up * 0.35f, Spark, great ? 1.8f : 1.0f, great ? 0.9f : 0.45f);
                Catch(at, great ? 2.6f : 1.1f, great ? 1.4f : 0.85f);
                if (great)
                {
                    Catch(at + new Vector3(0.14f, 0.12f, 0f), 2.2f, 1.1f);
                    Catch(at + new Vector3(-0.15f, -0.10f, 0f), 2.4f, 1.2f);
                    int ring = Fx.Bodies.Take(BodyShape.GroundRing);
                    Fx.Bodies.Place(ring, new Vector3(at.x, Fx.Ground + 0.03f, at.z), Quaternion.identity, Vector3.one * 1.9f);
                    Fx.Bodies.Grow(ring, 0.55f);
                    Fx.Bodies.LetGo(ring, 0.6f);
                }
            }
            for (int n = swarm.Some(great ? 8 : 3); n > 0; n--)
                Smoke(at + Vector3.up * 0.10f + swarm.Within() * 0.08f, Vector3.up * swarm.Range(0.2f, 0.5f) + swarm.Within() * 0.2f, swarm.Range(0.6f, 1.1f), 0.05f, great ? 0.17f : 0.10f, 0.45f);
            Fx.Light.Burst(at + back * 0.30f, Palette.Light, great ? 4.2f : 2.7f, great ? 5f : 3f, great ? 0.07f : 0.05f);
        }

        // The sparks of the quickest blow, which come in after it.
        private struct Late { public Vector3 At, Way; public float In; }
        private const float LateSeconds = 0.075f;
        private Late _late;

        private void ComeLate(float seconds)
        {
            if (_late.In <= 0f || (_late.In -= seconds) > 0f) return;
            Fx.Sparks.Fly(_late.At, _late.Way, Spark, 1.0f, 0.40f);
        }

        /// <summary>Something goes on burning here, and moves with whoever it is on.</summary>
        private void Catch(Vector3 at, float seconds, float size)
        {
            Vector3 host = Fx.Victim != null ? Fx.Victim.position : Vector3.zero;
            _burns[_nextBurn] = new Burn { On = true, Off = at - host, Left = seconds, All = seconds, Size = size };
            _nextBurn = (_nextBurn + 1) % Burns;
        }

        private void KeepBurning(float seconds)
        {
            Vector3 host = Fx.Victim != null ? Fx.Victim.position : Vector3.zero;
            for (int i = 0; i < Burns; i++)
            {
                ref Burn b = ref _burns[i];
                if (!b.On) continue;
                b.Left -= seconds;
                b.On = b.Left > 0f;
                float left = Mathf.Clamp01(b.Left / b.All);
                for (int n = Fx.Swarm.Due(ref b.Carry, BurnRate * (0.35f + 0.65f * left), seconds); n > 0; n--)
                    Flame(host + b.Off + Fx.Swarm.Within() * (0.045f * b.Size), Vector3.up * 0.2f, Fx.Swarm.Range(0.24f, 0.46f), 0.016f * b.Size, Fx.Swarm.Range(0.026f, 0.040f) * b.Size * (0.4f + 0.6f * left), 0.55f + 0.5f * left, 2.0f);
            }
        }

        // ── Defence and failure ───────────────────────────────────────────────

        public override void Split(CasterHandsArm arm, Vector3 at, Vector3 travel)
        {
            SpellFxSwarm swarm = Fx.Swarm;
            arm.Flare = 0.8f;
            if (_claws >= 0) Fx.Bodies.LetGo(_claws, 0.06f);
            // Against the blade and a little downwards along it, as a paw strikes.
            Vector3 rake = (-travel + (Fx.Eye.right * (arm.Side * -0.35f) - Fx.Eye.up) * ClawsFall).normalized;
            _claws    = Fx.Bodies.Take(BodyShape.Claws);
            _clawAge  = 0f;
            _clawsWay = rake;
            Fx.Bodies.Grow(_claws, 0f);
            Fx.Bodies.Power(_claws, 1.15f);
            Fx.Bodies.Place(_claws, at + rake * (ClawsLong * ClawsAhead), Quaternion.LookRotation(Fx.Eye.forward, Vector3.Cross(Fx.Eye.forward, rake)), Vector3.one * ClawsLong);
            for (int n = swarm.Some(9); n > 0; n--)
                Flame(at + rake * swarm.Range(-0.10f, 0.06f) + swarm.Within() * 0.025f, rake * swarm.Range(0.5f, 2.2f) + swarm.Within() * 0.25f, swarm.Range(0.10f, 0.22f), 0.010f, swarm.Range(0.014f, 0.024f), 1.1f, 2.8f, 0.6f, 0.5f, 4f);
            // The sparks go on the way the blade was going.
            Fx.Sparks.Fly(at, travel * 1.2f + Fx.Eye.up * 0.15f + Fx.Eye.forward * 0.3f, Spark, 0.7f, 0.22f);
            Fx.Light.Burst(at, Palette.Light, 1.1f, 2.0f, 0.04f);
        }

        private void Rake(float seconds)
        {
            if (_claws < 0) return;
            _clawAge += seconds;
            Fx.Bodies.Grow(_claws, _clawAge / RakeSeconds);
            if (_clawAge < RakeSeconds) return;
            Fx.Bodies.LetGo(_claws, 0.12f, _clawsWay * 0.5f);
            _claws = -1;
        }
        private const float RakeSeconds = 0.11f, ClawsLong = 0.34f, ClawsFall = 0.30f, ClawsAhead = 0.22f;
        private int _claws = -1;
        private float _clawAge;
        private Vector3 _clawsWay;

        public override void GuardStruck(float weight, bool perfect)
        {
            SpellFxSwarm swarm = Fx.Swarm;
            SpellFxShield shield = Fx.Shield;
            float w = Mathf.Clamp(weight, 0.3f, 1.4f);
            // Somewhere in the upper half: that is where blades come from.
            float share = swarm.Range(0.12f, 0.40f);
            Vector3 off = OnRim(share);
            float turn = share * 2f * Mathf.PI;
            shield.Strike(new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * 0.55f, w, perfect);
            Vector3 at = shield.At + off * (shield.Radius * 0.55f);
            if (perfect)
            {
                // The wolf goes for the enemy's hands, and what it was made of streams after it.
                Vector3 towards = Fx.Eye.TransformVector(-_shieldSide * JawsReach.x, JawsReach.y, JawsReach.z);
                Fx.Jaws.Leap(shield.At, shield.At + towards, Fx.Hot, Fx.Eye);
                for (int n = swarm.Some(26); n > 0; n--)
                {
                    Vector3 way = OnRim(swarm.Random01());
                    Flame(shield.At + way * (shield.Radius * 0.7f), way * swarm.Range(0.1f, 0.9f) + towards * swarm.Range(1.0f, 4.2f), swarm.Range(0.12f, 0.28f), 0.012f, swarm.Range(0.012f, 0.022f), 1.3f, swarm.Range(2.4f, 4.2f), 0.5f, 0.6f, 3.5f);
                }
                Fx.Sparks.Fly(at, off * 0.8f + Fx.Eye.forward * 0.7f, Spark, 1.0f, 0.5f);
                foreach (CasterHandsArm arm in Arms) arm.Flare = 1.2f;
                Fx.Light.Burst(shield.At + towards * 0.7f, Palette.Light, 2.2f, 3.2f, 0.06f);
                return;
            }
            Shed(at, off, w);
            Fx.Sparks.Fly(at, off * 0.9f + Fx.Eye.up * 0.3f, Spark, 0.8f * w, 0.35f);
            Fx.Light.Burst(at, Palette.Light, 0.9f, 2.4f, 0.05f);
        }
        private static readonly Vector3 JawsReach = new Vector3(0.36f, 0.00f, 0.50f);
        private float _shieldSide => _bearer != null ? _bearer.Side : -1f;

        // Glowing splinters off the plates that were struck.
        private void Shed(Vector3 at, Vector3 off, float weight)
        {
            SpellFxSwarm swarm = Fx.Swarm;
            for (int n = swarm.Some(22f * weight); n > 0; n--)
            {
                Vector3 from = at + swarm.Within() * (ShieldRadius * 0.35f);
                Vector3 speed = off * swarm.Range(0.2f, 1.8f) + swarm.Within() * 0.9f - Fx.Eye.forward * swarm.Range(-0.3f, 0.4f);
                if (swarm.Random01() < 0.3f) Flame(from, speed, swarm.Range(0.14f, 0.32f), 0.012f, swarm.Range(0.010f, 0.018f), 1.1f, swarm.Range(1.6f, 3.0f), 0.4f, 0.8f, 3f);
                else Ember(from, speed * 1.2f, swarm.Range(0.35f, 0.8f), swarm.Range(0.0022f, 0.0060f), 1.45f, -4f);
            }
        }
        public override void GuardBeaten()
        {
            // The pieces do most of it: only a little fire and dust go with them.
            for (int n = Fx.Swarm.Some(16); n > 0; n--) Shed(Fx.Shield.At + OnRim(Fx.Swarm.Random01()) * (ShieldRadius * 0.7f), OnRim(Fx.Swarm.Random01()), 0.06f);
            for (int n = Fx.Swarm.Some(7); n > 0; n--) Smoke(Fx.Shield.At + Fx.Swarm.Within() * ShieldRadius, Fx.Swarm.Within() * 0.4f + Fx.Eye.up * 0.2f, Fx.Swarm.Range(0.7f, 1.3f), 0.03f, 0.08f, 0.5f);
            Fx.Shield.Shatter();
            Fx.Sparks.Fly(Fx.Shield.At, -Fx.Eye.forward * 0.3f + Fx.Eye.up * 0.1f, Spark, 0.9f, 0.4f);
        }

        // Rags of fire torn off the rim round this place, thrown outwards and past the player.
        public override void Fail(CasterHandsArm arm)
        {
            SpellFxSwarm swarm = Fx.Swarm;
            Vector3 palm = arm.Rig.Palm;
            arm.Guttered = 1f;
            for (int n = swarm.Some(5); n > 0; n--) Flame(palm + swarm.Within() * 0.02f, swarm.Within() * 0.7f + Vector3.up * 0.2f, swarm.Range(0.08f, 0.18f), 0.010f, 0.016f, 0.6f);
            for (int n = swarm.Some(9); n > 0; n--) Ember(palm, swarm.Within() * 1.3f + Vector3.up * 0.5f, swarm.Range(0.3f, 0.7f), 0.0016f, 0.9f, -2.2f);
            for (int n = swarm.Some(9); n > 0; n--) Smoke(palm + swarm.Within() * 0.03f, Vector3.up * swarm.Range(0.10f, 0.35f) + swarm.Within() * 0.18f, swarm.Range(0.7f, 1.3f), 0.022f, swarm.Range(0.060f, 0.095f), 0.75f);
        }
    }
}
