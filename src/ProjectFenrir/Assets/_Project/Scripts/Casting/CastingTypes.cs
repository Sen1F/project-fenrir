using System;
using System.Collections.Generic;
using Fenrir.Config;

namespace Fenrir.Casting
{
    /// <summary>
    /// The two hands are alike: each holds a spell of the player's choosing and casts it on its own.
    /// Both is never a hand to give an order to; it names a cast the two made together.
    /// </summary>
    public enum Hand { Left = 0, Right = 1, Both = 2 }

    /// <summary>What one hand is doing. What it does limits the other (SPELLCASTING.md, "Hands").</summary>
    public enum HandState
    {
        Empty,
        Gathering,   // drawing the element in: a cast not yet let go, or the great cast charging
        Casting,     // letting a cast go: from release until it leaves the hand
        Streaming,   // pouring the element while held
        Warding,     // holding a ward up, or raised in the bare guard
        Armed,       // holding the conjured weapon, at rest
        Recovering,  // after a cast, before the hand is free
        Channelling, // open and still, drawing energy in
    }

    /// <summary>The shapes an element can be given. Shape times element is a cast.</summary>
    public enum CastShape
    {
        Bolt,    // quick, free, builds energy
        Sweep,   // a shaped cast in one of four ways; also the deflection of a blow it meets
        Stream,  // poured while held; drains energy
        Great,   // both hands gather, then release
        Ward,    // a ward held in a hand; the bare guard needs no cast
        Burst,   // a spell of the element, or its ultimate: data in Spells.json
        Weapon,  // a cut with the conjured weapon
    }

    /// <summary>The way a sweep or a cut travels. Its numbers match Fenrir.Duel.SlashDirection.</summary>
    public enum CastWay { Left = 0, Right = 1, Rising = 2, Falling = 3, None = -1 }

    /// <summary>Where a cast is in its life. The seconds of each phase are in <see cref="CastTimes"/>.</summary>
    public enum CastPhase { None, Gather, Release, Flight, Landing, Recovery }

    /// <summary>How a cast ended when it did not land.</summary>
    public enum CastEnd
    {
        Cancelled,  // dropped for a defence, or let go too early
        Broken,     // a blow struck the caster first
        Fizzled,    // not enough energy
    }

    /// <summary>
    /// States that last, on an enemy or on the player. They build in stacks by use and a finisher
    /// spends them. What each does is data (<see cref="StatusDefinition"/>).
    /// </summary>
    public enum StatusKind { Burning, Soaked, Staggered, Slowed, Hastened, Shielded }

    /// <summary>
    /// The exact seconds of a cast. Gather runs from the first touch; at its end the cast is let go
    /// (the release), leaves the hand <see cref="Release"/> seconds later and lands after the flight.
    /// The hand is free again <see cref="Recover"/> seconds after the cast left it.
    /// </summary>
    public readonly struct CastTimes
    {
        public readonly float Gather;
        public readonly float Release;
        public readonly float Flight;
        public readonly float Recover;

        public CastTimes(float gather, float release, float flight, float recover)
        {
            Gather = gather; Release = release; Flight = flight; Recover = recover;
        }

        /// <summary>From the moment the cast is let go to the instant it counts in the rules.</summary>
        public float ReleaseToLanding => Release + Flight;
        /// <summary>From the first touch to the landing.</summary>
        public float Total => Gather + Release + Flight;
    }

    /// <summary>One shape in one element's hands: its seconds, what it costs and what it does on landing.</summary>
    public sealed class ShapeDefinition
    {
        public CastShape Shape;
        public float Gather;
        public float Release;
        /// <summary>Flight to an enemy that has closed in, and to one stalking at a distance.</summary>
        public float FlightNear;
        public float FlightFar;
        public float Recover;
        /// <summary>Energy paid when the cast is let go. For a stream: energy a second.</summary>
        public float Cost;
        /// <summary>Multiplies the damage of this kind of attack (a bolt is a jab, a sweep a slash, a great cast a heavy).</summary>
        public float Damage = 1f;
        /// <summary>Multiplies what this kind of attack wears off a standing guard.</summary>
        public float Wear = 1f;
        /// <summary>How many are thrown at once; each lands on its own.</summary>
        public int   Count = 1;
        /// <summary>Seconds between the landings of a stream, and between several thrown at once.</summary>
        public float Interval;
        /// <summary>The state it leaves on a body it reaches, and how many stacks. A guard that catches it takes none.</summary>
        public StatusKind? Status;
        public int   Stacks;
        /// <summary>Landing in an opening, it spends the target's stacks like a finisher does.</summary>
        public bool  Spends;

        public CastTimes Times(bool near) => new CastTimes(Gather, Release, near ? FlightNear : FlightFar, Recover);
    }

    /// <summary>The weapon an element conjures: paid for once, it fills one hand until it is let go or shatters.</summary>
    public sealed class WeaponDefinition
    {
        public string Name = "";
        /// <summary>Energy to conjure it. Holding it costs nothing.</summary>
        public float Cost;
        public float Gather;
        /// <summary>A cut replaces a bolt (quick) or a sweep (in a way); a held cut replaces the great cast and costs nothing more.</summary>
        public float CutDamage  = 1f;
        public float CutWear    = 1f;
        public float CutRecover = 1f;
        /// <summary>A cut has no flight. Against an enemy at a distance the caster first steps in, for this long.</summary>
        public float Reach;
        /// <summary>Multiplies the wear and the counter hit of a deflection made with the weapon.</summary>
        public float Deflect = 1f;
        public StatusKind? Status;
        public int   Stacks;
        /// <summary>Its finisher shatters it in a burst worth this many slashes; it can be conjured again for its price. 0 = it never shatters.</summary>
        public float Shatter;
    }

    /// <summary>
    /// The ward a hand can hold: stronger than the bare guard, and paid for while it is up. Two hands
    /// warding together stop more, and may stop a heavy blow.
    /// </summary>
    public sealed class WardDefinition
    {
        /// <summary>Energy a second for each hand holding it up.</summary>
        public float Drain;
        /// <summary>Share of a blow one warding hand stops, and both together.</summary>
        public float Reduction;
        public float BothReduction;
        /// <summary>It stops a heavy blow too, which the bare guard never does.</summary>
        public bool  StopsHeavy;
    }

    /// <summary>What a lasting state does, per stack.</summary>
    public sealed class StatusDefinition
    {
        public StatusKind Kind;
        public int   MaxStacks = 1;
        /// <summary>Seconds it lasts after the last stack was added.</summary>
        public float Seconds;
        /// <summary>Every this many seconds it hurts for <see cref="Damage"/> × the caster's base damage × stacks.</summary>
        public float TickSeconds;
        public float Damage;
        /// <summary>Share of its guard's recovery the target loses, per stack.</summary>
        public float GuardRecoverCut;
        /// <summary>Share by which the target's wind-ups lengthen, per stack.</summary>
        public float WindupSlow;
        /// <summary>At this many stacks the target staggers and the stacks are spent. 0 = never.</summary>
        public int   StaggerAt;
        /// <summary>What a finisher earns for each stack it spends: damage × base damage, and a share of maximum health restored.</summary>
        public float FinisherDamage;
        public float FinisherHeal;
    }

    /// <summary>Everything one element casts with.</summary>
    public sealed class ElementKit
    {
        public Element Element;
        public ShapeDefinition Bolt;
        public ShapeDefinition Sweep;
        public ShapeDefinition Stream;
        public ShapeDefinition Great;
        public WeaponDefinition Weapon;
        public WardDefinition Ward;
        /// <summary>Times of a spell that names none of its own.</summary>
        public ShapeDefinition Burst;
        public readonly Dictionary<StatusKind, StatusDefinition> Statuses = new();

        public ShapeDefinition Of(CastShape shape) => shape switch
        {
            CastShape.Bolt   => Bolt,
            CastShape.Sweep  => Sweep,
            CastShape.Stream => Stream,
            CastShape.Great  => Great,
            CastShape.Burst  => Burst,
            _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, "This shape has no definition of its own."),
        };
    }

    /// <summary>
    /// Where forms and hidden traits hook in: every number here multiplies the kit's, or adds to it.
    /// The default changes nothing.
    /// </summary>
    public sealed class CastModifiers
    {
        public float GatherScale  = 1f;
        public float FlightScale  = 1f;
        public float RecoverScale = 1f;
        public float CostScale    = 1f;
        /// <summary>Multiplies how fast channelling draws energy in.</summary>
        public float ChannelScale = 1f;
        /// <summary>Added to the stacks a cast leaves, when it leaves any.</summary>
        public int   ExtraStacks;
        public static readonly CastModifiers None = new();
    }

    /// <summary>One cast, from the first touch until it lands or ends. Read-only to everyone but the caster.</summary>
    public sealed class Cast
    {
        /// <summary>The hand that made it; Both for the great cast, a spell cast by the two together and a cut.</summary>
        public Hand      Hand    { get; internal set; }
        public CastShape Shape   { get; internal set; }
        public CastWay   Way     { get; internal set; } = CastWay.None;
        public CastPhase Phase   { get; internal set; }
        public CastTimes Times   { get; internal set; }
        /// <summary>A cut with the conjured weapon rather than a thrown cast.</summary>
        public bool      Cut     { get; internal set; }
        /// <summary>The spell slot of a burst (-1 for the ultimate), otherwise unused.</summary>
        public int       Slot    { get; internal set; }
        /// <summary>
        /// Judged when the cast was let go, shown when it lands: the target was open then, and it was
        /// in time to be the finisher. A cast let go into an opening counts as landing in it.
        /// </summary>
        public bool      Open     { get; internal set; }
        public bool      Finisher { get; internal set; }
        /// <summary>Which of several thrown at once, or which landing of a stream, from 0.</summary>
        public int       Index   { get; internal set; }
        /// <summary>Seconds left in the phase it is in.</summary>
        public float     PhaseLeft { get; internal set; }
        /// <summary>The definition it was made from; null for a spell that brings its own effects.</summary>
        public ShapeDefinition Definition { get; internal set; }
        /// <summary>Seconds until it lands, while it is being let go or is in flight; infinity before that.</summary>
        public float SecondsToLanding => Phase == CastPhase.Release ? PhaseLeft + Times.Flight
                                       : Phase == CastPhase.Flight  ? PhaseLeft
                                       : float.PositiveInfinity;
    }

    /// <summary>What the caster needs from the fight it is in, and what it tells it.</summary>
    public interface ICastHost
    {
        float Energy { get; }
        /// <summary>The enemy the casts are aimed at has closed in.</summary>
        bool  TargetNear { get; }
        /// <summary>Pays energy if there is enough. False, and nothing paid, if there is not.</summary>
        bool  Spend(float energy);
        /// <summary>Energy drawn in by channelling, the one way it comes back in a fight.</summary>
        void  Gain(float energy);
        /// <summary>
        /// A hand holding one of the element's spells was pressed. The fight checks that it may be
        /// cast, takes its price and answers with <see cref="Caster.BeginSpell"/>; false if it may not.
        /// </summary>
        bool  SpellPressed(Hand hand, int slot);

        /// <summary>A hand changed what it is doing or what it holds.</summary>
        void HandsChanged();
        /// <summary>The cast was let go: it lands <see cref="Cast.SecondsToLanding"/> from now.</summary>
        void Released(Cast cast);
        /// <summary>The instant the cast counts in the rules.</summary>
        void Landed(Cast cast);
        /// <summary>The cast ended without landing.</summary>
        void Ended(Cast cast, CastEnd how);
        void StreamChanged(Hand hand, bool on, CastEnd? how);
        /// <summary>The weapon was conjured into a hand, or left it (shattered: broken by its own finisher).</summary>
        void WeaponChanged(Hand hand, bool held, bool shattered);
        void ChannelChanged(bool on);
    }
}
