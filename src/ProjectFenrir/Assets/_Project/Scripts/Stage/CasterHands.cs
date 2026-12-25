using Fenrir.Config;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The player's two bare hands, with their element alive in them. Hung on the camera but always a
    /// little late, which gives them weight. This keeps the time: which arm does what, when a cast leaves
    /// the hand and that it lands exactly when the rules said. How it moves and what it looks like is the
    /// element's own, in a <see cref="CasterHandsStyle"/>.
    /// </summary>
    public sealed class CasterHands : MonoBehaviour, ICasterHands
    {
        private const int   MostShots    = 6;
        private const float LeaveShare   = 0.42f, SoonestLeave = 0.030f, LatestLeave = 0.105f;   // of a flight; the rest is spent in the air
        private const float WindShare    = 0.50f;     // of the time before a cast leaves, spent winding up
        private const float WindJump     = 0.18f;     // a light cast answers at once: part of the wind-up is skipped
        private const float PastAfter    = 0.050f;
        private const float FollowsAfter = 1f / 60f;  // the element leaves a frame after the hand has arrived
        private const float BendUp       = 0.05f, BendSide = 0.10f;

        private const float LagStiffness = 3.6f, LagDamping = 0.7f, LagPerMetre = 0.13f, LagPerDegree = 0.0035f;
        private const float BreathSeconds = 4.4f, DrawBreathSeconds = 3.0f;
        private const float GutterSeconds = 0.55f, FlareSeconds = 0.32f, JoltSeconds = 0.28f, HurtSeconds = 0.5f;
        private const float GlowEasing = 9f;
        private const float WayHz = 3.6f;             // how briskly a hand makes way
        private const float CounterSeconds = 0.30f;
        private const float DrawBreaks = 0.25f;       // energy held above which letting go of it is seen to snap
        private static readonly Vector3 OpenGuard = new Vector3(0f, -0.10f, 0.60f);     // where a blow would meet a guard that is not up
        private static readonly Vector3 Shoulder = new Vector3(0.215f, -0.335f, -0.020f);
        private static readonly Vector3 CounterMove = new Vector3(0.012f, -0.018f, -0.050f);
        private static readonly int ChargeId = Shader.PropertyToID("_Charge"), HurtId = Shader.PropertyToID("_Hurt");

        private readonly CasterHandsArm[] _arms = new CasterHandsArm[2];
        private readonly Shot[] _shots = new Shot[MostShots];
        private CasterHandsStyle _style;
        private SpellFxKit _fx;
        private StageCamera _eyes;
        private Transform _root;
        private CasterStance _stance;
        private Spring3 _lag = new Spring3(LagStiffness, LagDamping);
        private Vector3 _walk;
        private float _breathTime, _hurt;
        private const float ClashAside = 0.30f, ClashOver = 0.16f, ClashUp = 0.06f, ClashAhead = 1.15f, ClashNearness = 0.28f;   // where the stage lets the blades meet, and how far towards it the claws do
        private const float HeatRise = 9f, HeatFall = 4f;

        /// <summary>The element of this run decides everything about how the hands move and burn.</summary>
        /// <param name="host">What the effects live in: the place, not the camera.</param>
        public static CasterHands Create(Transform host, StageCamera eyes, StageMaterials materials, StageQuality quality, Element element, float ground)
        {
            var root = new GameObject("CasterHands");
            root.transform.SetParent(host, false);
            var hands = root.AddComponent<CasterHands>();
            hands._eyes = eyes;
            hands._root = new GameObject("Arms").transform;
            hands._root.SetParent(eyes.Head, false);
            hands._style = StyleOf(element);
            hands._fx = new SpellFxKit(root.transform, eyes.Head, materials, quality, ground, hands._style.Colours);
            CasterHandsModel model = CasterHandsModel.Load(materials);
            for (int i = 0; i < hands._arms.Length; i++) hands._arms[i] = new CasterHandsArm(i, hands._root, materials, model);
            hands._style.Take(hands._fx, hands._arms);
            hands._stance.HeatStage = 1;     // until the rules say otherwise it simply burns
            hands._stance.HeatLeft  = float.PositiveInfinity;
            foreach (CasterHandsArm arm in hands._arms) arm.Motion.Stand(hands._style.Rest(arm, hands._stance, out _));
            hands.Advance(0f);
            return hands;
        }

        // The other elements get a style of their own as they are built. Until then all burn.
        private static CasterHandsStyle StyleOf(Element element) => new CasterHandsFire();

        // ── What the stage tells them ─────────────────────────────────────────

        /// <summary>Whose body the element clings to, where a cast lands on it.</summary>
        public void Face(Transform enemyChest) => _fx.Victim = enemyChest;

        /// <summary>Up for a fight, or low and quiet for a walk.</summary>
        public void Ready(bool ready) => _stance.Ready = ready;

        /// <summary>
        /// A blow of the enemy's is on its way and must be seen: a hand whose cast is out goes back to its side
        /// at once instead of lingering in the middle of the view.
        /// </summary>
        public void MakeWay(bool on) => _makesWay = on;
        private bool _makesWay;

        /// <summary>The body throws itself out of the way and the arms are pressed in: metres in, up and forward for each.</summary>
        public void Pressed(Vector3 by, float most) => _pressed.Begin(by, most);
        public void Released() => _pressed.Rise();
        private Evading _pressed;

        /// <summary>The rise and fall of a walk, passed on to the hands.</summary>
        public void Walk(Vector3 offset) => _walk = offset;

        public void Hide(bool hidden)
        {
            gameObject.SetActive(!hidden);
            _root.gameObject.SetActive(!hidden);
            if (hidden) _fx.Light.Dark();
        }

        /// <summary>Where a guarded blow meets the hands.</summary>
        public Vector3 GuardAt => _stance.GuardAt;

        // ── What they hold ────────────────────────────────────────────────────

        public void Hold(Hand hand, string spell)
        {
            Carried carried = CarriedFor(spell);
            Each(hand, arm =>
            {
                if (arm.Carries != carried) arm.Flare = Mathf.Max(arm.Flare, 0.6f);
                arm.Carries = carried;
            });
        }

        private static Carried CarriedFor(string spell)
        {
            if (string.IsNullOrEmpty(spell)) return Carried.Loose;
            if (spell.StartsWith("fire_surge")) return Carried.Stream;
            if (spell.StartsWith("backdraft"))  return Carried.Whirl;
            if (spell.StartsWith("kindle"))     return Carried.Kindled;
            return Carried.Loose;
        }

        // ── Casting ───────────────────────────────────────────────────────────

        public void Bolt(Hand hand, Vector3 target, float flight) => Throwing(hand, CastKind.Bolt, Slash.Up, target, flight, 1f);
        public void Shape(Hand hand, Slash way, Vector3 target, float flight) => Throwing(hand, CastKind.Lash, way, target, flight, 1f);

        public void Great(Hand hand, Vector3 target, float flight)
        {
            LetCharge(hand);
            Throwing(hand, CastKind.Great, Slash.Up, target, flight, hand == Hand.Both ? 1.4f : 1f);
        }

        public void Spell(Hand hand, string id, Vector3 target, float flight)
        {
            LetCharge(hand);
            if (CarriedFor(id) == Carried.Kindled) { Each(hand, arm => arm.Flare = 1.8f); return; }
            Throwing(hand, CastKind.Burst, Slash.Up, target, flight, 0.8f);
        }

        public void Stream(Hand hand, bool on, Vector3 target)
        {
            for (int i = 0; i < _arms.Length; i++)
            {
                if (!Has(hand, i)) continue;
                CasterHandsArm arm = _arms[i];
                if (on && !arm.Pours) { arm.PourTime = 0f; arm.Motion.Stop(); arm.Flare = 1f; }
                arm.Pours  = on;
                arm.PourAt = target;
            }
        }

        public void Gather(Hand hand, float charge)
        {
            for (int i = 0; i < _arms.Length; i++)
            {
                if (!Has(hand, i)) continue;
                if (charge > 0f && _arms[i].Charge <= 0f) _arms[i].Motion.Stop();
                _arms[i].Charge = Mathf.Clamp01(charge);
            }
        }

        private void LetCharge(Hand hand) => Each(hand, arm => { arm.Charge = 0f; arm.Pours = false; });

        private void Throwing(Hand hand, CastKind kind, Slash way, Vector3 target, float flight, float power)
        {
            if (_stance.Fallen) return;
            float leaves = Mathf.Clamp(flight * LeaveShare, Mathf.Min(SoonestLeave, flight), LatestLeave);
            for (int i = 0; i < _arms.Length; i++)
            {
                if (!Has(hand, i)) continue;
                CasterHandsArm arm = _arms[i];
                HandTake take = _style.Throwing(arm, kind, way);
                float out0 = Mathf.Min(leaves * take.Slow, flight * 0.6f);
                Play(arm, take, out0, WindJump);
                arm.SinceCast = 0f;
                // Two hands throw one great fire: the right one carries it.
                if (hand == Hand.Both && i == 0) continue;
                Launch(new Shot { On = true, Kind = kind, Look = take.Look, Tilt = take.Tilt, Arm = i, Way = way, Target = target, Leaves = Mathf.Min(out0 + FollowsAfter, flight * 0.65f), Lands = flight, Power = power, Body = -1 });
            }
        }

        private void Play(CasterHandsArm arm, HandTake take, float leaves, float jump)
        {
            HandPose wind = Sided(arm, take.Wind), through = Sided(arm, take.Through), past = Sided(arm, take.Past);
            arm.Motion.Jump(wind, jump);
            arm.Motion.Begin(leaves + PastAfter + take.Stays)
                .To(0f, wind, take.WindHz, 0.85f)
                .To(leaves * WindShare, through, take.ThroughHz, 0.72f)
                .To(leaves + PastAfter, past, take.PastHz, 0.62f);

            // The body turns with the arm, and the other hand is drawn back as this one goes out.
            Vector3 hips = take.Hips;
            _eyes.Knock(new Vector3(hips.x, hips.y * arm.Side, hips.z * arm.Side), new Vector3(take.Weight.x * arm.Side, take.Weight.y, take.Weight.z));
            CasterHandsArm other = _arms[1 - arm.Index];
            if (other.Free)
                other.Motion.Begin(CounterSeconds).To(0f, _style.Rest(other, _stance, out _).Moved(new Vector3(CounterMove.x * other.Side, CounterMove.y, CounterMove.z)), 4.5f, 0.8f);
        }

        private static HandPose Sided(CasterHandsArm arm, in HandPose pose) => arm.Side < 0f ? pose.Mirror() : pose;

        private void Launch(in Shot shot)
        {
            int free = 0;
            for (int i = 0; i < MostShots; i++)
            {
                if (!_shots[i].On) { free = i; break; }
                if (_shots[i].Age > _shots[free].Age) free = i;
            }
            if (_shots[free].On && _shots[free].Body >= 0) _fx.Bodies.Hide(_shots[free].Body);
            _shots[free] = shot;
        }

        // ── Defence ───────────────────────────────────────────────────────────

        /// <summary>A shield of the element on the forearm: the left one's, if both hands are asked for.</summary>
        public void Ward(Hand hand, bool up)
        {
            for (int i = 0; i < _arms.Length; i++)
            {
                bool bears = up && (hand == Hand.Both ? i == 0 : (int)hand == i);
                if (!up && !Has(hand, i)) continue;
                if (up && !_stance.Guarding) _arms[i].Motion.Stop();
                _arms[i].Wards = bears;
            }
            _stance.Guarding = _arms[0].Wards || _arms[1].Wards;
        }

        public void WardStruck(float weight, bool perfect)
        {
            _stance.GuardJolt = perfect ? 0.35f : Mathf.Clamp(weight, 0.4f, 1.4f);
            _style.GuardStruck(weight, perfect);
            foreach (CasterHandsArm arm in _arms)
            {
                float share = arm.Wards ? 1f : 0.35f;     // the shield arm takes it, the other feels it
                arm.Motion.Push(new Vector3(arm.Side * 0.15f, perfect ? 0.10f : -0.35f, perfect ? 0.7f : -1.6f) * (weight * share), new Vector3(-70f, arm.Side * 40f, 0f) * (weight * share));
            }
        }

        public void Deflect(Hand hand, Blow blow)
        {
            // The way each blow travels across the view, as the stage shows it.
            Vector2 travel = blow switch
            {
                Blow.Left     => new Vector2(1f, 0f),
                Blow.Right    => new Vector2(-1f, 0f),
                Blow.Overhead => new Vector2(0f, -1f),
                Blow.Heavy    => new Vector2(-0.49f, -0.87f),
                Blow.Low      => new Vector2(-0.96f, 0.28f),
                _             => Vector2.zero,
            };
            for (int i = 0; i < _arms.Length; i++)
            {
                if (!Has(hand, i)) continue;
                CasterHandsArm arm = _arms[i];
                HandTake take = _style.Parry(arm, blow);
                arm.Motion.Jump(Sided(arm, take.Through), 0.55f);
                Play(arm, take, 0.03f, 0f);
                Pose(arm);
                Vector2 way  = travel == Vector2.zero ? new Vector2(-arm.Side, 0f) : travel;     // a thrust is swept aside
                Vector3 clash = _fx.Eye.TransformPoint(-way.x * ClashAside, ClashUp - way.y * ClashOver, ClashAhead);
                _style.Split(arm, Vector3.Lerp(arm.Rig.OnForearm(1.05f), clash, ClashNearness), _fx.Eye.TransformDirection(way));
                arm.SinceCast = 0f;
            }
        }

        // ── Heat ──────────────────────────────────────────────────────────────

        public void Heat(int stage, float left)
        {
            _stance.HeatStage = Mathf.Clamp(stage, 0, 2);
            _stance.HeatLeft  = left;
        }

        // ── Drawing, conjuring ────────────────────────────────────────────────

        public void Channel(bool on, float energy)
        {
            if (on != _stance.Drawing)
            {
                foreach (CasterHandsArm arm in _arms)
                {
                    arm.Motion.Stop();
                    if (!on && _stance.Drawn > DrawBreaks) arm.Flare = 1.2f;
                }
                _breathTime = 0f;
            }
            _stance.Drawing = on;
            _stance.Drawn   = on ? Mathf.Clamp01(energy) : 0f;
        }

        public void Conjure(Hand hand, bool held) => Each(hand, arm => arm.Flare = held ? 1.6f : 0.8f);

        public void Shatter(Hand hand, Vector3 target) => Throwing(hand, CastKind.Burst, Slash.Down, target, 0.12f, 1.2f);

        public void Cut(Hand hand, Slash way, bool heavy)
            => Throwing(hand, CastKind.Lash, way, _fx.Victim != null ? _fx.Victim.position : _fx.Eye.position + _fx.Eye.forward * 2f, 0.05f, heavy ? 1.3f : 1f);

        // ── What befalls them ─────────────────────────────────────────────────

        public void Fizzle(Hand hand) => Each(hand, arm =>
        {
            arm.Charge = 0f;
            arm.Pours  = false;
            _style.Fail(arm);
            arm.Motion.Push(new Vector3(0f, -0.25f, -0.7f), new Vector3(-150f, arm.Side * 60f, 0f));
        });

        public void Throw(float weight)
        {
            _hurt = Mathf.Max(_hurt, Mathf.Clamp01(weight));
            if (_fx.Shield.Up) _style.GuardBeaten();     // still up if the guard was lowered in this same frame
            _stance.Guarding = _stance.Drawing = false;
            _stance.Drawn = 0f;
            foreach (CasterHandsArm arm in _arms)
            {
                arm.Charge = 0f;
                arm.Pours = arm.Wards = false;
                arm.Guttered = Mathf.Max(arm.Guttered, weight);
                HandPose rest = _style.Rest(arm, _stance, out _), flung = Sided(arm, arm.Index == 0 ? CasterHandsFireMoves.LeftFlung : CasterHandsFireMoves.RightFlung);
                // One hand is flung out, the other pulled in, and they do not come back together.
                arm.Motion.Begin(0.42f + 0.14f * arm.Index)
                    .To(0f, HandPose.Lerp(rest, flung, weight), 4.6f, 0.62f)
                    .To(0.20f + 0.08f * arm.Index, HandPose.Lerp(rest, flung, weight * 0.55f), 3.0f, 0.8f);
            }
        }

        public void Drop()
        {
            Throw(1f);
            foreach (CasterHandsArm arm in _arms) _style.Fail(arm);
            _stance.Fallen = true;
        }

        // ── Time ──────────────────────────────────────────────────────────────

        public void Advance(float seconds)
        {
            _stance.Clock += seconds;
            _fx.Hot += (_stance.HeatStage - _fx.Hot) * (1f - Mathf.Exp(-(_stance.HeatStage > _fx.Hot ? HeatRise : HeatFall) * seconds));
            _breathTime   += seconds;
            float cycle = _breathTime / (_stance.Drawing ? DrawBreathSeconds : BreathSeconds) * 2f * Mathf.PI;
            // In quicker than out, as people breathe.
            _stance.Breath    = Mathf.Sin(cycle - 0.35f * Mathf.Cos(cycle));
            _stance.GuardJolt = Mathf.Max(0f, _stance.GuardJolt - seconds / JoltSeconds);
            _hurt             = Mathf.Max(0f, _hurt - seconds / HurtSeconds);

            _lag.Target = -_eyes.Sideways * LagPerMetre + new Vector3(_eyes.Kick.y, -_eyes.Kick.x, 0f) * LagPerDegree;
            _lag.Advance(seconds);
            _pressed.Advance(seconds);
            _root.localPosition = _lag.Value + _walk;

            foreach (CasterHandsArm arm in _arms)
            {
                HandPose rest = _style.Rest(arm, _stance, out float hz);
                if (_makesWay && arm.Motion.Lingers) arm.Motion.Return();
                arm.Motion.Advance(seconds, rest, _makesWay ? Mathf.Max(hz, WayHz) : hz);
                Pose(arm);
                arm.Track(seconds);
                _fx.Swarm.Track(arm.Index, arm.Rig.Palm);
                arm.Flare    = Mathf.Max(0f, arm.Flare - seconds / FlareSeconds);
                arm.Guttered = Mathf.Max(0f, arm.Guttered - seconds / GutterSeconds);
                arm.Glow    += (arm.GlowWanted - arm.Glow) * (1f - Mathf.Exp(-GlowEasing * seconds));
                arm.Rig.Skin.SetFloat(ChargeId, arm.Glow);
                arm.Rig.Skin.SetFloat(HurtId, _hurt);
            }
            if (_stance.Guarding) _stance.GuardAt = _fx.Shield.At;
            else _stance.GuardAt = _fx.Eye.TransformPoint(OpenGuard);

            for (int i = 0; i < MostShots; i++) if (_shots[i].On) Advance(ref _shots[i], seconds);
            foreach (CasterHandsArm arm in _arms) _style.Live(arm, _stance, seconds);
            _fx.Advance(seconds);
        }

        private void Pose(CasterHandsArm arm) => arm.Rig.Show(arm.Motion.Shown.Moved(Vector3.Scale(_pressed.Value, new Vector3(-arm.Side, 1f, 1f))), new Vector3(Shoulder.x * arm.Side, Shoulder.y, Shoulder.z));

        private void Advance(ref Shot shot, float seconds)
        {
            shot.Age += seconds;
            if (!shot.Out && shot.Age >= shot.Leaves)
            {
                CasterHandsArm arm = _arms[shot.Arm];
                shot.Out  = true;
                shot.From = shot.Last = arm.Rig.Palm + arm.Rig.FingerWay * 0.03f;
                shot.Bend = _fx.Eye.up * BendUp + _fx.Eye.right * (arm.Side * BendSide);
                _style.Leave(ref shot);
                Loosed++;
                LooseWay = (shot.Target - shot.From).normalized;
            }
            if (!shot.Out) return;

            float share = Mathf.Clamp01((shot.Age - shot.Leaves) / Mathf.Max(1e-4f, shot.Lands - shot.Leaves));
            Vector3 middle = (shot.From + shot.Target) * 0.5f + shot.Bend;
            Vector3 at = Vector3.Lerp(Vector3.Lerp(shot.From, middle, share), Vector3.Lerp(middle, shot.Target, share), share);
            _style.Fly(ref shot, at, share, seconds);
            shot.Last = at;
            if (shot.Age < shot.Lands) return;
            shot.On = false;
            _style.Land(ref shot, shot.Target);
            Landed++;
        }

        // ── Measured ──────────────────────────────────────────────────────────

        /// <summary>One arm as it is now, in the camera's space: a blow is judged by these numbers.</summary>
        public readonly struct Reading
        {
            public readonly Vector3 Wrist, Shoulder, Knuckles, FistWay;
            public readonly float Elbow, Bend;     // degrees: at the elbow, and of the wrist against the forearm
            public readonly string Part;
            internal Reading(CasterHandsArm arm, Transform eye)
            {
                Transform holder = arm.Rig.Hand.parent.parent;
                Wrist    = eye.InverseTransformPoint(arm.Rig.Hand.position);
                Shoulder = eye.InverseTransformPoint(holder.TransformPoint(arm.Rig.ShoulderAt));
                Knuckles = eye.InverseTransformPoint(arm.Rig.Joint(2, 0));
                FistWay  = eye.InverseTransformDirection(arm.Rig.FingerWay);
                Elbow    = arm.Rig.ElbowAngle;
                Bend     = arm.Rig.WristBend;
                Part     = arm.Motion.Part;
            }
        }
        public Reading Read(Hand hand) => new Reading(_arms[(int)hand], _fx.Eye);
        /// <summary>Casts that have left a hand so far, and the way the last one went, in the world.</summary>
        public int Loosed { get; private set; }
        public Vector3 LooseWay { get; private set; }
        /// <summary>Casts that have landed so far.</summary>
        public int Landed { get; private set; }

        // ── Small tools ───────────────────────────────────────────────────────

        private static bool Has(Hand hand, int arm) => hand == Hand.Both || (int)hand == arm;

        // For what happens once. What may be called every frame loops by hand, so nothing is allocated.
        private void Each(Hand hand, System.Action<CasterHandsArm> act)
        {
            for (int i = 0; i < _arms.Length; i++) if (Has(hand, i)) act(_arms[i]);
        }

        private void OnDestroy()
        {
            _fx?.Dispose();
            if (_root != null) Destroy(_root.gameObject);
        }
    }
}
