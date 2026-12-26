using UnityEngine;

namespace Fenrir.Stage
{
    internal enum CastKind { Bolt, Lash, Burst, Great }

    /// <summary>What a light cast looks like in the air, matched to the move that throws it.</summary>
    internal enum ThrownLook { Plain, Cinder, Straight, Bloom, Wing, Hook, Wick, Coals }

    /// <summary>
    /// One way a hand strikes: the chamber it is loaded in, what it passes over, and the shape it ends and
    /// is held in. A straight blow goes from the first to the last by the shortest way. Written for the
    /// right hand.
    /// </summary>
    internal sealed class HandTake
    {
        public HandPose Wind, Through, Past;
        public bool     Straight;
        public ThrownLook Look;
        public float    Whip = 1.5f;                  // how far the wrist trails behind the elbow
        public float    Opens;                        // the share of the drive after which the fingers change
        public bool     Home;                         // comes back to the ribs in one pull, not to the guard
        public Vector3  Draws;                        // metres it is drawn further back when there is time to be seen
        public Pace     Loads = Pace.Snap, Drives = Pace.Drive;
        /// <summary>A sweep: its fire is made on the way, by whatever leads it, and not thrown at the end.</summary>
        public bool     Sweeps => Look == ThrownLook.Wing || Look == ThrownLook.Hook || Look == ThrownLook.Wick || Look == ThrownLook.Coals;
        public float    Slow = 1f;                    // against the usual moment of full reach
        public float    Set  = 7f / 60f, Back = 7f / 60f;     // seconds it stands at full reach, and takes to come back
        public Vector3  Hips = new Vector3(0f, -4f, 1.5f);           // degrees the view turns with the body
        public Vector3  Weight = new Vector3(0f, -0.012f, 0.080f);   // metres the body goes with it
    }

    /// <summary>Something thrown, on its way.</summary>
    internal struct Shot
    {
        public bool     On, Out, Let;                 // out: there is fire of it; let: the hand has let that go
        public CastKind Kind;
        public ThrownLook Look;
        public int      Arm, Body, Tail, Lamp;        // the tail joins a cut to the hand that made it
        public Slash    Way;
        public float    Age, Leaves, Lands, Power;    // seconds since the call
        public float    Held;                         // until then the hand is still drawing it: a cut's fire is made by the edge as it goes
        public Vector3  From, Bend, Target, Last;
        public Vector3  CutFrom;                      // where the edge began, in the view
        public Vector2  Line;                         // the way the hand went, across the view
        public float    Carry, Size;
    }

    /// <summary>
    /// How one element is cast: its stance, its moves and what it looks like in the air. CasterHands keeps
    /// the time and the arms; everything an element does its own way is here.
    /// </summary>
    internal abstract class CasterHandsStyle
    {
        protected const float ChainSeconds = 1.15f;   // a cast within this long of the last follows on from it

        protected SpellFxKit Fx;
        protected CasterHandsArm[] Arms;

        public abstract SpellColours Colours { get; }

        public virtual void Take(SpellFxKit fx, CasterHandsArm[] arms)
        {
            Fx   = fx;
            Arms = arms;
        }

        // ── The body ──────────────────────────────────────────────────────────

        /// <summary>How the hand is held when no move is under way, and how firmly.</summary>
        public abstract HandPose Rest(CasterHandsArm arm, in CasterStance stance, out float hz);

        /// <summary>Where a hand waits for the next blow: out in front, or loaded at the ribs.</summary>
        public abstract HandPose Waits(CasterHandsArm arm, bool leads);

        /// <summary>The move for a cast. Follows on from this hand's last one.</summary>
        public abstract HandTake Throwing(CasterHandsArm arm, CastKind kind, Slash way, in CasterStance stance);
        /// <summary>What the other hand does while this one strikes: it is loaded for the next blow.</summary>
        public abstract HandPose Loads(CasterHandsArm arm);
        /// <summary>The hand that pours, set against what it lets out.</summary>
        public abstract HandPose Braces(CasterHandsArm arm);
        public abstract HandTake Parry(CasterHandsArm arm, Blow blow);

        // ── The element ───────────────────────────────────────────────────────

        /// <summary>Everything that burns, flows or falls by itself: called every frame.</summary>
        public abstract void Live(CasterHandsArm arm, in CasterStance stance, float seconds);
        public abstract void Leave(ref Shot shot);
        /// <summary>Called instead of <see cref="Fly"/> while a hand is still drawing the cast.</summary>
        public virtual void Draw(ref Shot shot, float seconds) { }
        /// <summary>The hand has stopped and what it drew goes on alone.</summary>
        public virtual void Release(ref Shot shot) { }
        public abstract void Fly(ref Shot shot, Vector3 at, float share, float seconds);
        public abstract void Land(ref Shot shot, Vector3 at);
        /// <param name="travel">The way the blade was going.</param>
        public abstract void Split(CasterHandsArm arm, Vector3 at, Vector3 travel);
        /// <summary>The edge of what is held up against a blow, in the picture. False while nothing is.</summary>
        /// <param name="weight">Of an ordinary blow that bends it; 0 for the edge as it stands.</param>
        public abstract bool GuardEdge(float weight, out Oval edge);
        /// <param name="place">Where in the picture the blow meets the guard.</param>
        public abstract void GuardStruck(float weight, bool perfect, Vector2 place);
        /// <summary>A blow went through the guard.</summary>
        public abstract void GuardBeaten();
        public abstract void Fail(CasterHandsArm arm);

        /// <summary>The next of a hand's takes, or the first if it has been still for a while.</summary>
        protected static HandTake Next(CasterHandsArm arm, HandTake[] takes)
        {
            arm.Chain = arm.SinceCast < ChainSeconds ? arm.Chain + 1 : 0;
            return takes[arm.Chain % takes.Length];
        }
    }

    /// <summary>What the whole body is doing.</summary>
    internal struct CasterStance
    {
        public bool  Ready, Guarding, Drawing, Fallen;
        public int   Lead;            // the hand held out before the other, which is chambered at the ribs
        public float Drawn;           // energy held while drawing, 0..1
        public float GuardJolt;       // what is left of the last blow on the guard, 0..1
        public float Clock, Breath;   // -1 out to 1 in
        public Vector3 GuardAt;
        public Vector3 Carried;       // how far the eyes' lag and the last blow have moved what the hands hold
        public int   HeatStage;       // 0 embers, 1 fire, 2 white
        public float HeatLeft;
    }
}
