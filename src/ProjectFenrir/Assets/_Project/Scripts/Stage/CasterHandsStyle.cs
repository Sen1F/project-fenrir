using UnityEngine;

namespace Fenrir.Stage
{
    internal enum CastKind { Bolt, Lash, Burst, Great }

    /// <summary>What a light cast looks like in the air, matched to the move that throws it.</summary>
    internal enum ThrownLook { Plain, Cinder, Straight, Bloom, Wing, Hook, Wick, Coals }

    /// <summary>
    /// One way a hand throws: where the blow is wound up, where the element leaves the hand, and where
    /// the hand ends, which is also where its next one can begin. Written for the right hand.
    /// </summary>
    internal sealed class HandTake
    {
        public HandPose Wind, Through, Past;
        public ThrownLook Look;
        public float Tilt;                            // of a sweep: 1 rises steeply, -1 falls
        public float WindHz = 11f, ThroughHz = 12f, PastHz = 6.5f;
        public float Slow = 1f;                       // against the usual moment of release
        public float Stays = 0.30f;                   // seconds the hand hangs in its last pose
        public Vector3 Hips = new Vector3(0f, -1f, 0.4f);    // degrees the body turns with it
        public Vector3 Weight = new Vector3(0f, -0.006f, 0.030f);  // metres it moves
    }

    /// <summary>Something thrown, on its way.</summary>
    internal struct Shot
    {
        public bool     On, Out;                      // out: it has left the hand
        public CastKind Kind;
        public ThrownLook Look;
        public float    Tilt;
        public int      Arm, Body, Lamp;
        public Slash    Way;
        public float    Age, Leaves, Lands, Power;    // seconds since the call
        public Vector3  From, Bend, Target, Last;
        public float    Carry;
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

        /// <summary>The move for a cast. Follows on from this hand's last one.</summary>
        public abstract HandTake Throwing(CasterHandsArm arm, CastKind kind, Slash way);
        public abstract HandTake Parry(CasterHandsArm arm, Blow blow);

        // ── The element ───────────────────────────────────────────────────────

        /// <summary>Everything that burns, flows or falls by itself: called every frame.</summary>
        public abstract void Live(CasterHandsArm arm, in CasterStance stance, float seconds);
        public abstract void Leave(ref Shot shot);
        public abstract void Fly(ref Shot shot, Vector3 at, float share, float seconds);
        public abstract void Land(ref Shot shot, Vector3 at);
        /// <param name="travel">The way the blade was going.</param>
        public abstract void Split(CasterHandsArm arm, Vector3 at, Vector3 travel);
        public abstract void GuardStruck(float weight, bool perfect);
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
        public float Drawn;           // energy held while drawing, 0..1
        public float GuardJolt;       // what is left of the last blow on the guard, 0..1
        public float Clock, Breath;   // -1 out to 1 in
        public Vector3 GuardAt;
        public int   HeatStage;       // 0 embers, 1 fire, 2 white
        public float HeatLeft;
    }
}
