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
        // Of a flight, spent before the fist is at full reach; the rest is the fire's own way.
        private const float ArriveShare = 0.62f, LatestArrive = 10f / 60f;
        private const float DriveSeconds = 4f / 60f, MostDriven = 0.80f;    // whatever time is left goes before it, in the chamber
        private const float LongChamber  = 0.075f, ChamberStands = 0.033f;  // with time to spare the loaded fist is seen to wait
        private const float ShortestFlight = 0.02f;  // of the fire itself
        private const float CutsAfter = 0.5f / 60f;   // of the drive: from then on the edge draws its fire
        private const float ViewHolds = 1f / 60f;     // before the view eases back, while the fist still stands
        private const float GuardAfter = 4f / 60f, GuardSeconds = 7f / 60f;   // a jab ends at the ribs: when nothing follows it, the other fist comes up to lead
        private const float BodyBack    = 11f / 60f;
        private const float HomeAfter   = 1.5f, HomeSeconds = 0.26f;     // still this long, the caster steps back into the first stance
        private const float FiresUp     = 0.7f;      // how much brighter the hand burns as it is loaded
        internal const float ParrySeconds = 2f / 60f;      // until the claw is on the blade
        private const float FollowsAfter = 1f / 60f;  // the element leaves a frame after the hand has arrived
        private const float BeforePalm   = 0.035f;
        private const float BendUp       = 0.05f, BendSide = 0.10f;

        private const float LagStiffness = 3.6f, LagDamping = 0.7f, LagPerMetre = 0.13f, LagPerDegree = 0.0035f;
        private const float BreathSeconds = 4.4f, DrawBreathSeconds = 0.5f;
        private const float GutterSeconds = 0.55f, FlareSeconds = 0.32f, JoltSeconds = 0.28f, HurtSeconds = 0.5f;
        private const float GlowEasing = 9f;
        private const float BraceHz = 3.2f, BraceDamping = 1f;
        private const float GiveHz = 5.5f, GiveDamping = 0.6f;
        private const float DrawBreaks = 0.25f;       // energy held above which letting go of it is seen to snap
        private static readonly Vector3 OpenGuard = new Vector3(0f, -0.10f, 0.60f);     // where a blow would meet a guard that is not up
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
        // A claw goes to the blade, wherever that is when it is met.
        private static readonly Vector3 Grip = new Vector3(0f, 0.085f, 0.035f);     // from the wrist, along the fingers and out of the palm: what the claw closes on
        private const float ClawReach = 0.17f, ClawsApart = 0.030f, ClawHighest = -0.05f, SecondLower = 0.07f;   // metres it goes out of its way, and two of them stay to either side of the blade; in the picture, so that the enemy is seen over it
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
        public void Ready(bool ready)
        {
            _stance.Ready = ready;
            _stance.Lead  = 0;
        }

        /// <summary>
        /// The enemy winds up for a blow: both fists are drawn in, the one in front also clears the middle, where
        /// a low blow is wound up, and an arm still flung wide from the last hit comes back at once.
        /// </summary>
        public void Brace(bool on) => _braced = on;
        private bool _braced;
        private Spring3 _brace = new Spring3(BraceHz, BraceDamping);
        private static readonly Vector3 DrawnIn = new Vector3(0f, -0.004f, -0.020f), OutOfSight = new Vector3(0.080f, -0.045f, 0f);
        private static readonly Vector3 LeftOutOfSight = new Vector3(0.065f, -0.020f, 0f);     // it waits lower than the right one, and any further it would leave the picture

        /// <summary>
        /// A strike of this arm has met the enemy. The fist stays where it is; the elbow and the body behind it
        /// give and settle, also while the picture stands still.
        /// </summary>
        public void Meets(int arm, float weight)
        {
            _met = arm;
            _give.Meet(ElbowGives * weight);
            _body.Meets();
        }
        private int _met = -1;
        private Spring3 _give = new Spring3(GiveHz, GiveDamping);
        private static readonly Vector3 ElbowGives = new Vector3(0.012f, -0.022f, -0.010f);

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
                if (on && !arm.Pours)
                {
                    // Driven into place shut, and opened there as the fire comes: a palm that drifts up is a greeting.
                    arm.PourTime = -PourAfter;
                    arm.PourStep = PourStep;
                    arm.Poured   = 0f;
                    arm.Counted  = 0;
                    arm.Motion.Script().Go(HandMotion.Drives, PourAfter, _style.Braces(arm), Pace.Drive, 1.2f, 0.45f);
                    arm.Flare = 1f;
                    _stance.Lead = i;
                    _changes = 0f;
                    CasterHandsArm other = _arms[1 - i];
                    if (hand != Hand.Both && other.Free && other.Striking <= 0f) other.Motion.Script().Go(HandMotion.Return, BackSeconds, _style.Loads(other), Pace.Even);
                }
                bool ends = !on && arm.Pours;
                arm.Pours  = on;
                if (ends) Back(arm, ShutsAfter);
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
            for (int i = 0; i < _arms.Length; i++)
            {
                if (!Has(hand, i)) continue;
                CasterHandsArm arm = _arms[i];
                HandTake take = _style.Throwing(arm, kind, way, _stance);
                float arrives = Mathf.Min(flight * ArriveShare * take.Slow, LatestArrive);
                float drive   = Mathf.Min(DriveSeconds, arrives * MostDriven);
                Play(arm, take, arrives - drive, drive, flight - arrives, alone: hand != Hand.Both);
                arm.SinceCast = 0f;
                // Two hands throw one great fire: the right one carries it.
                if (hand == Hand.Both && i == 0) continue;
                Vector3 cut = Sided(arm, take.Past).At / take.Past.At.z - Sided(arm, take.Wind).At / take.Wind.At.z;     // as it is seen
                float leaves = take.Sweeps ? arrives - drive + CutsAfter : Mathf.Max(arrives, Mathf.Min(arrives + FollowsAfter, flight - ShortestFlight));
                Launch(new Shot { On = true, Kind = kind, Look = take.Look, Arm = i, Way = way, Line = cut, Target = target, Held = take.Sweeps ? arrives : 0f, Leaves = leaves, Lands = flight, Power = power, Body = -1, Tail = -1 });
            }
        }

        // Loaded, driven, held, and back along the same line to where it can defend. The other hand goes to
        // the ribs in the same moment this one goes out: there it is loaded for the next blow.
        /// <param name="flies">Seconds the fire is on its way: the fist stands at least until it lands.</param>
        private void Play(CasterHandsArm arm, HandTake take, float wind, float drive, float flies, bool alone)
        {
            HandPose load = Sided(arm, take.Wind), past = Sided(arm, take.Past);
            float owed = Mathf.Min(arm.Motion.Owes, wind * 0.5f), waits = wind - owed > LongChamber ? ChamberStands : 0f;
            float set  = take.Home ? take.Set : Mathf.Max(take.Set, flies);     // a jab does not wait to see it land
            if (waits > 0f) load.At += new Vector3(take.Draws.x * arm.Side, take.Draws.y, take.Draws.z);
            arm.Motion.Script().Hold(HandMotion.Stands, owed).Go(HandMotion.Chamber, wind - owed - waits, load, take.Loads).Hold(HandMotion.Chamber, waits);
            if (take.Straight) arm.Motion.Go(HandMotion.Drives, drive, past, take.Drives, take.Whip, take.Opens);
            else               arm.Motion.Arc(HandMotion.Drives, drive, Sided(arm, take.Through), past, take.Drives, take.Whip, take.Opens);
            arm.Motion.Hold(HandMotion.Stands, set);
            if (take.Home) arm.Motion.Go(HandMotion.Return, take.Back, _style.Waits(arm, false), Pace.Snap).Hold(HandMotion.Chamber, GuardAfter);
            else           arm.Motion.Go(HandMotion.Return, take.Back, _style.Waits(arm, true), Pace.Even);
            arm.Striking = wind + drive;
            arm.Glow += FiresUp;

            float side = alone ? arm.Side : 0f;
            _body.Strike(new Vector3(take.Hips.x, take.Hips.y * side, take.Hips.z * side), new Vector3(take.Weight.x * side, take.Weight.y, take.Weight.z), wind, drive, Mathf.Min(set, ViewHolds), BodyBack);
            if (!alone) return;
            _stance.Lead = arm.Index;
            _changes = take.Home ? wind + drive + set + take.Back + GuardAfter : 0f;
            CasterHandsArm other = _arms[1 - arm.Index];
            if (other.Pours || other.Wards || other.Charge > 0f || other.Striking > 0f) return;
            float stands = Mathf.Max(wind, other.Motion.Owes);
            other.Motion.Script().Hold(HandMotion.Stands, stands).Go(HandMotion.Return, Mathf.Max(0.02f, wind + drive - stands), _style.Loads(other), Pace.Snap)
                 .Hold(HandMotion.Chamber, set).Go(HandMotion.Chamber, take.Back, _style.Waits(other, false), Pace.Even);
        }

        /// <summary>How much of the body's turn and step the view goes along with: 1 all of it, 0 for a still picture.</summary>
        public float ViewFollows = 1f;
        /// <summary>One arm as it is now, in the camera's space: a blow is judged by these numbers.</summary>
        public readonly struct Reading
        {
            public readonly Vector3 Wrist, Shoulder, Knuckles, FistWay, Palm, PalmWay, Edge, EdgeWay, Claw;     // the claw: what the hand closes on
            public readonly float Elbow, Bend;     // degrees: at the elbow, and of the wrist against the forearm
            public readonly string Part;
            public readonly float Poured;          // seconds a pour has run by its own reckoning
            public readonly int   Counted;         // counts of it shown so far
            internal Reading(CasterHandsArm arm, Transform eye)
            {
                Transform holder = arm.Rig.Hand.parent.parent;
                Wrist    = eye.InverseTransformPoint(arm.Rig.Hand.position);
                Shoulder = eye.InverseTransformPoint(holder.TransformPoint(arm.Rig.ShoulderAt));
                Knuckles = eye.InverseTransformPoint(arm.Rig.Joint(2, 0));
                FistWay  = eye.InverseTransformDirection(arm.Rig.FingerWay);
                Palm     = eye.InverseTransformPoint(arm.Rig.Palm);
                PalmWay  = eye.InverseTransformDirection(arm.Rig.PalmWay);
                Edge     = eye.InverseTransformPoint(arm.Rig.Edge);
                EdgeWay  = eye.InverseTransformDirection(arm.Rig.EdgeWay);
                Claw     = eye.InverseTransformPoint(arm.Rig.Hand.TransformPoint(Grip));
                Elbow    = arm.Rig.ElbowAngle;
                Bend     = arm.Rig.WristBend;
                Part     = arm.Motion.Part;
                Poured   = arm.Poured;
                Counted  = arm.Counted;
            }
        }
        public Reading Read(Hand hand) => new Reading(_arms[(int)hand], _fx.Eye);
        /// <summary>Casts that have left a hand so far, and the way the last one went, in the world: for a sweep, the line it cuts.</summary>
        public int Loosed { get; private set; }
        public Vector3 LooseWay { get; private set; }
        /// <summary>Casts that have landed so far.</summary>
        public int Landed { get; private set; }
        private readonly BodyTurn _body = new BodyTurn();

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
            if (_shots[free].On && _shots[free].Tail >= 0) _fx.Bodies.Hide(_shots[free].Tail);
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
            bool ends = _stance.Guarding && !up;
            _stance.Guarding = _arms[0].Wards || _arms[1].Wards;
            if (ends && !_stance.Guarding) foreach (CasterHandsArm arm in _arms) Back(arm);
        }

        // Out of a hold and into the stance in one go, the fist shutting on the way.
        private void Back(CasterHandsArm arm, float opens = 0f)
        {
            if (!_stance.Ready || _stance.Fallen || arm.Pours || arm.Striking > 0f || arm.Motion.Scripted) return;
            arm.Motion.Script().Go(HandMotion.Return, BackSeconds, _style.Waits(arm, _stance.Lead == arm.Index), Pace.Even, 1f, opens);
        }
        private const float BackSeconds = 8f / 60f, ShutsAfter = 0.40f;     // a hand that poured shuts only once its fire is out
        private const float GripSeconds = 3f / 60f, RakeSeconds = 5f / 60f, ParryRests = 5f / 60f;

        public void WardStruck(float weight, bool perfect) => WardStruck(weight, perfect, Blow.Overhead);

        public void WardStruck(float weight, bool perfect, Blow blow) => WardStruck(weight, perfect, Usual(blow));

        /// <param name="hilt">The enemy's blade as it lands, in the world: the blow is met where it cuts the edge of the guard.</param>
        public void WardStruck(float weight, bool perfect, Vector3 hilt, Vector3 point) => WardStruck(weight, perfect, Line(hilt, point));

        private void WardStruck(float weight, bool perfect, in BladeLine blade)
        {
            float w = Mathf.Clamp(weight, 0.4f, 1.2f);
            _stance.GuardJolt = perfect ? 0.35f : w;
            // An ordinary blow drives the wrist back towards the chest; a perfect block hardly moves it.
            _recoil.Push(perfect ? FirmRecoil : Recoil * w);
            Vector2 place = blade.Point;
            if (_style.GuardEdge(perfect ? 0f : weight, out Oval edge)) place = blade.Meets(edge);
            _style.GuardStruck(weight, perfect, place);
            _metByGuard = true;
            foreach (CasterHandsArm arm in _arms)
                if (!arm.Wards) arm.Motion.Push(new Vector3(arm.Side * 0.15f, perfect ? 0.10f : -0.35f, perfect ? 0.7f : -1.6f) * (weight * OtherFeels), new Vector3(-70f, arm.Side * 40f, 0f) * (weight * OtherFeels));
        }
        private const float RecoilHz = 3.2f, RecoilDamping = 0.62f, RecoilTurn = 260f, OtherFeels = 0.35f;     // degrees the hand is bent back for each metre
        private static readonly Vector3 Recoil = new Vector3(0.012f, -0.020f, -0.065f), FirmRecoil = new Vector3(0f, -0.003f, -0.020f);
        private Spring3 _recoil = new Spring3(RecoilHz, RecoilDamping);

        /// <summary>Where the last blow was blocked or parried, in the world: its light and its sparks are there.</summary>
        public Vector3 MetAt => _metByGuard ? _fx.Shield.StruckAt : _clashAt;
        private bool _metByGuard;
        private Vector3 _clashAt;

        /// <summary>How far a blade is from the edge of the guard, against its size: 0 or less once it touches; no end while there is none.</summary>
        /// <param name="weight">Of an ordinary blow, which bends it; 0 for the edge as it stands.</param>
        public float OffGuard(Vector3 hilt, Vector3 point, float weight)
        {
            if (!_style.GuardEdge(weight, out Oval edge)) return float.PositiveInfinity;
            BladeLine blade = Line(hilt, point);
            return blade.Seen ? blade.Outside(edge) : float.PositiveInfinity;
        }

        /// <summary>How far a blade is, in the picture, from the claws that will parry this blow.</summary>
        public float OffClaws(Hand hand, Blow blow, Vector3 hilt, Vector3 point)
        {
            BladeLine blade = Line(hilt, point);
            if (!blade.Seen) return float.PositiveInfinity;
            float off = 0f;
            for (int i = 0; i < _arms.Length; i++)
            {
                if (!Has(hand, i)) continue;
                Vector2 claw = Seen(_root.TransformPoint(Claw(Sided(_arms[i], _style.Parry(_arms[i], blow).Through), hand, i)));
                off += Vector2.Distance(claw, blade.NearestTo(claw));
            }
            return off;
        }

        private BladeLine Line(Vector3 hilt, Vector3 point) => new BladeLine(_fx.Eye.InverseTransformPoint(hilt), _fx.Eye.InverseTransformPoint(point));
        private Vector2 Seen(Vector3 world)
        {
            Vector3 at = _fx.Eye.InverseTransformPoint(world);
            return new Vector2(at.x, at.y) / at.z;
        }

        // Where the claw would close if the blade were just there; the second of two a little lower on it.
        private static Vector3 Claw(in HandPose pose, Hand hand, int arm)
        {
            Vector3 at = pose.At + pose.Turn * Grip;
            at.y = Mathf.Min(at.y, ClawHighest * at.z);
            if (hand == Hand.Both && arm == 0) at.y -= SecondLower * at.z;
            return at;
        }

        // A blade nobody has shown: about where the enemy's stands as each blow lands.
        private static BladeLine Usual(Blow blow) => blow switch
        {
            Blow.Left   => new BladeLine(new Vector3(0f, -0.21f, 2.3f), new Vector3(-0.55f, -0.20f, 0.72f)),
            Blow.Right  => new BladeLine(new Vector3(-0.07f, -0.25f, 2.3f), new Vector3(0.45f, -0.27f, 0.68f)),
            Blow.Low    => new BladeLine(new Vector3(0f, -0.60f, 2.0f), new Vector3(1.23f, -1.17f, 1.5f)),
            Blow.Thrust => new BladeLine(new Vector3(-0.06f, -0.21f, 1.9f), new Vector3(-0.09f, -0.10f, 0.55f)),
            _           => new BladeLine(new Vector3(-0.04f, -0.22f, 2.2f), new Vector3(-0.04f, -0.14f, 0.64f)),
        };

        public void Deflect(Hand hand, Blow blow) => Deflect(hand, blow, Usual(blow));

        /// <param name="hilt">The enemy's blade as it is caught, in the world.</param>
        public void Deflect(Hand hand, Blow blow, Vector3 hilt, Vector3 point) => Deflect(hand, blow, Line(hilt, point));

        private void Deflect(Hand hand, Blow blow, in BladeLine blade)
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
            _caught = blade;
            _catchIn = ParrySeconds;
            for (int i = 0; i < _arms.Length; i++)
            {
                _catches[i] = Has(hand, i);
                if (!_catches[i]) continue;
                CasterHandsArm arm = _arms[i];
                HandTake take = _style.Parry(arm, blow);
                HandPose grips = Sided(arm, take.Through);
                Vector3 claw = Claw(grips, hand, i), closes = grips.At + grips.Turn * Grip;
                Vector2 on = blade.NearestTo(Seen(_root.TransformPoint(claw)));
                Vector3 to = _root.InverseTransformPoint(_fx.Eye.TransformPoint(on.x * claw.z, on.y * claw.z, claw.z)) + Vector3.right * (hand == Hand.Both ? arm.Side * ClawsApart : 0f);
                grips = grips.Moved(Vector3.ClampMagnitude(to - closes, ClawReach));
                float side = hand == Hand.Both ? 0f : arm.Side;
                arm.Motion.Script().Go(HandMotion.Drives, ParrySeconds, grips, Pace.Snap).Hold(HandMotion.Stands, GripSeconds)
                   .Go(HandMotion.Return, RakeSeconds, Sided(arm, take.Past), Pace.Drive).Hold(HandMotion.Chamber, ParryRests).Go(HandMotion.Chamber, BackSeconds, _style.Waits(arm, true), Pace.Even);
                arm.Glow += FiresUp;
                _body.Strike(new Vector3(take.Hips.x, take.Hips.y * side, take.Hips.z * side), new Vector3(take.Weight.x * side, take.Weight.y, take.Weight.z), ParrySeconds + GripSeconds, RakeSeconds, ViewHolds, BodyBack);
                _stance.Lead = i;
                _changes = 0f;
                // The answer is loaded while this hand still holds the blade.
                CasterHandsArm other = _arms[1 - i];
                if (hand != Hand.Both && other.Free) other.Motion.Script().Go(HandMotion.Return, RakeSeconds, _style.Loads(other), Pace.Snap);
                _caughtWay = travel == Vector2.zero ? new Vector2(-arm.Side, 0f) : travel;     // a thrust is swept aside
                arm.SinceCast = 0f;
            }
        }

        // The sparks fly once the claw is on the blade, not when it sets out for it.
        private void Catch(float seconds)
        {
            if (_catchIn <= 0f || (_catchIn -= seconds) > CatchWithin) return;
            _catchIn = 0f;
            Vector3 middle = Vector3.zero;
            int claws = 0;
            foreach (CasterHandsArm arm in _arms)
            {
                if (!_catches[arm.Index]) continue;
                Vector3 claw = _fx.Eye.InverseTransformPoint(arm.Rig.Hand.TransformPoint(Grip));
                Vector2 on = _caught.NearestTo(new Vector2(claw.x, claw.y) / claw.z);
                Vector3 at = _fx.Eye.TransformPoint(on.x * claw.z, on.y * claw.z, claw.z);
                _style.Split(arm, at, _fx.Eye.TransformDirection(_caughtWay));
                middle += at;
                claws++;
            }
            if (claws == 0) return;
            _clashAt = middle / claws;
            _metByGuard = false;
            Catches++;
        }
        /// <summary>Counts the blades that a claw has closed on, at <see cref="MetAt"/>.</summary>
        public int Catches { get; private set; }
        private const float CatchWithin = 1e-3f;
        private readonly bool[] _catches = new bool[2];
        private BladeLine _caught;
        private Vector2 _caughtWay;
        private float _catchIn;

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
                foreach (CasterHandsArm arm in _arms) if (!on && _stance.Drawn > DrawBreaks) arm.Flare = 1.2f;
                _breathTime = on ? -DrawBreathSeconds * 0.25f : 0f;     // they reach out first
                _stance.Drawing = on;
                foreach (CasterHandsArm arm in _arms)
                {
                    if (!on && arm.Motion.Scripted) continue;     // a blow or a parry has ended the drawing: it goes on
                    arm.Motion.Stop();
                    if (!on) Back(arm);
                }
            }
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
            _changes = 0f;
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

        public void Advance(float seconds) => Advance(seconds, seconds);

        /// <param name="seconds">Seconds the picture shows, which a hit-stop holds back.</param>
        /// <param name="body">Seconds of the rules, for the body behind the fist, which goes on settling through the stop, and for a pour, which keeps to their counts.</param>
        public void Advance(float seconds, float body)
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
            _stance.Carried = _root.localPosition + _recoil.Value;

            _body.Advance(body);
            _give.Advance(body);
            _recoil.Advance(body);
            _brace.Target = _braced && _stance.Ready ? Vector3.one : Vector3.zero;
            _brace.Advance(seconds);
            _eyes.Carry(_body.Degrees * ViewFollows, _body.Metres * ViewFollows);
            if (_changes > 0f && (_changes -= seconds) <= 0f) ChangeLead();
            if (_stance.Lead != 0 && Still(_arms[0]) && Still(_arms[1]))
            {
                _stance.Lead = 0;
                foreach (CasterHandsArm arm in _arms) arm.Motion.Script().Go(HandMotion.Return, HomeSeconds, _style.Waits(arm, arm.Index == 0), Pace.Even);
            }

            foreach (CasterHandsArm arm in _arms)
            {
                arm.Striking = Mathf.Max(0f, arm.Striking - seconds);
                HandPose rest = _style.Rest(arm, _stance, out float hz);
                if (!arm.Pours && !arm.Wards)
                {
                    Vector3 by = arm.Index == _stance.Lead ? DrawnIn + (arm.Index == 0 ? LeftOutOfSight : OutOfSight) : DrawnIn;
                    rest.At += new Vector3(by.x * arm.Side, by.y, by.z) * _brace.Value.x;
                }
                if (_braced && arm.Motion.Lingers) arm.Motion.GoHome();
                arm.Motion.Advance(seconds, rest, hz);
                Press(arm, body);
                Pose(arm);
                arm.Track(seconds);
                _fx.Swarm.Track(arm.Index, arm.Rig.Palm);
                arm.Flare    = Mathf.Max(0f, arm.Flare - seconds / FlareSeconds);
                arm.Guttered = Mathf.Max(0f, arm.Guttered - seconds / GutterSeconds);
                arm.Glow    += (arm.GlowWanted - arm.Glow) * (1f - Mathf.Exp(-GlowEasing * seconds));
                arm.Rig.Skin.SetFloat(ChargeId, arm.Glow);
                arm.Rig.Skin.SetFloat(HurtId, _hurt);
            }
            Catch(seconds);
            if (_stance.Guarding) _stance.GuardAt = _fx.Shield.Meets;
            else _stance.GuardAt = _fx.Eye.TransformPoint(OpenGuard);

            for (int i = 0; i < MostShots; i++) if (_shots[i].On) Advance(ref _shots[i], seconds);
            foreach (CasterHandsArm arm in _arms) _style.Live(arm, _stance, seconds);
            _fx.Advance(seconds, body);
        }

        private void Pose(CasterHandsArm arm)
        {
            HandPose pose = arm.Motion.Shown.Moved(Vector3.Scale(_pressed.Value, new Vector3(-arm.Side, 1f, 1f)));
            if (arm.Index == _met)
            {
                Vector3 elbow = pose.Along.normalized * CasterHandsRig.ForeArm - Vector3.Scale(_give.Value, new Vector3(arm.Side, 1f, 1f));
                pose.Along = elbow.normalized;
            }
            if (arm.Wards)
            {
                pose.At  += _recoil.Value;
                pose.Turn = Quaternion.Euler(_recoil.Value.z * RecoilTurn, 0f, 0f) * pose.Turn;
            }
            pose.Shoulder += LeanWay * arm.Lean;
            pose.At       += LeanWay * (arm.Lean * HandGoes) + KickWay * arm.Kick;
            pose.Turn      = Quaternion.Euler(-KickTurn * arm.Kick, 0f, 0f) * pose.Turn;
            arm.Rig.Show(pose, new Vector3(CasterHandsRig.Shoulder.x * arm.Side, CasterHandsRig.Shoulder.y, CasterHandsRig.Shoulder.z));
        }

        // What pours pushes back. The hand is thrown back as it begins; then the shoulder is driven in behind it
        // ahead of every count of its damage, the hand kicks on the count, and a part of the ground won is kept.
        private void Press(CasterHandsArm arm, float seconds)
        {
            arm.Kick *= Mathf.Exp(-KickFades * seconds);
            if (!arm.Pours)
            {
                arm.Lean *= Mathf.Exp(-LeanFades * seconds);
                return;
            }
            float before = arm.Poured, now = arm.Poured = before + seconds;
            if (before < PourAfter && now >= PourAfter) { arm.Kick = 1f; Lunge(arm, 1f); }
            if (now >= (arm.Counted + 1) * arm.PourStep) Count(arm);
            int   counts = arm.Counted;
            float since  = Mathf.Max(0f, now - counts * arm.PourStep), until = arm.PourStep - since;
            if (until <= LeansOver && until + seconds > LeansOver) Lunge(arm, CountTurns);
            float settles = counts > 0 ? 1f - Mathf.SmoothStep(0f, 1f, (since - LeanStands) / LeanEases) : 0f;
            arm.Lean = LeanKept * Mathf.Min(counts, MostKept) + (counts > MostKept ? 1f : 1f - LeanKept) * settles + Mathf.SmoothStep(0f, 1f, 1f - until / LeansOver);
        }

        private static void Count(CasterHandsArm arm)
        {
            arm.Counted++;
            arm.Kick = CountKicks;
        }

        /// <summary>
        /// A step of a pour has just counted by the rules. The hand that is at that step is level with them again; it
        /// may be a frame off, and the last count ends the pour before the hand would have come to it.
        /// </summary>
        public void PourCounts()
        {
            foreach (CasterHandsArm arm in _arms)
            {
                if (!arm.Pours) continue;
                int count = Mathf.RoundToInt(arm.Poured / arm.PourStep);
                if (count < 1 || Mathf.Abs(arm.Poured - count * arm.PourStep) > CountWithin) continue;
                if (arm.Counted < count) Count(arm);
                arm.Poured = Mathf.Max(arm.Poured, count * arm.PourStep);
            }
        }

        // The body goes into it as well; of two hands that pour together only the first one says so.
        private void Lunge(CasterHandsArm arm, float share)
        {
            bool both = _arms[1 - arm.Index].Pours;
            if (both && arm.Index == 1) return;
            float side = both ? 0f : arm.Side;
            _body.Strike(new Vector3(PourHips.x, PourHips.y * side, 0f) * share, PourWeight * share, 0f, LeansOver, LeanStands, BodyBack);
        }
        /// <summary>Seconds between two counts of a pour's damage, the first of them one step after the call. A fight sets what its rules say.</summary>
        public float PourStep = 0.4f;
        private const float PourAfter = 5f / 60f, CountWithin = 3f / 60f;      // from the call until it flows; how far off a count is still that count
        private const float LeansOver = 6f / 60f, LeanStands = 3f / 60f, LeanEases = 12f / 60f, LeanKept = 0.4f, LeanFades = 12f, HandGoes = 0.45f;
        private const int   MostKept  = 3;
        private const float KickFades = 13f, KickTurn = 5f, CountKicks = 0.7f, CountTurns = 0.7f;
        private static readonly Vector3 LeanWay = new Vector3(0f, 0f, 0.020f), KickWay = new Vector3(0f, 0.005f, -0.017f);
        private static readonly Vector3 PourHips = new Vector3(0.7f, -1.5f, 0f), PourWeight = new Vector3(0f, -0.010f, 0.030f);

        private void Advance(ref Shot shot, float seconds)
        {
            shot.Age += seconds;
            if (!shot.Out && shot.Age >= shot.Leaves)
            {
                CasterHandsArm arm = _arms[shot.Arm];
                shot.Out  = true;
                shot.From = shot.Last = shot.Look == ThrownLook.Bloom ? arm.Rig.Palm + arm.Rig.PalmWay * BeforePalm : arm.Rig.Front;
                shot.Bend = shot.Look == ThrownLook.Cinder || shot.Look == ThrownLook.Straight ? Vector3.zero : _fx.Eye.up * BendUp + _fx.Eye.right * (arm.Side * BendSide);
                if (shot.Held > 0f) shot.CutFrom = _fx.Eye.InverseTransformPoint(shot.Look == ThrownLook.Wing ? arm.Rig.Edge : arm.Rig.Front);
                _style.Leave(ref shot);
                Loosed++;
                LooseWay = shot.Held > 0f ? _fx.Eye.TransformDirection(shot.Line).normalized : (shot.Target - shot.From).normalized;
            }
            if (!shot.Out) return;
            if (shot.Age < shot.Held) { _style.Draw(ref shot, seconds); return; }
            if (shot.Held > 0f && !shot.Let) { shot.Let = true; _style.Release(ref shot); }
            float gone = Mathf.Max(shot.Leaves, shot.Held);

            float share = Mathf.Clamp01((shot.Age - gone) / Mathf.Max(1e-4f, shot.Lands - gone));
            Vector3 middle = (shot.From + shot.Target) * 0.5f + shot.Bend;
            Vector3 at = Vector3.Lerp(Vector3.Lerp(shot.From, middle, share), Vector3.Lerp(middle, shot.Target, share), share);
            _style.Fly(ref shot, at, share, seconds);
            shot.Last = at;
            if (shot.Age < shot.Lands) return;
            shot.On = false;
            _style.Land(ref shot, shot.Target);
            Landed++;
        }

        private void ChangeLead()
        {
            CasterHandsArm to = _arms[1 - _stance.Lead];
            if (_stance.Fallen || _stance.Guarding || _stance.Drawing || to.Pours || to.Charge > 0f || to.Striking > 0f) return;
            _stance.Lead = to.Index;
            to.Motion.Script().Go(HandMotion.Chamber, GuardSeconds, _style.Waits(to, true), Pace.Even);
        }
        private float _changes;     // seconds until the fist at the ribs comes up to lead

        private bool Still(CasterHandsArm arm) => arm.Free && arm.SinceCast > HomeAfter && _stance.Ready;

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
