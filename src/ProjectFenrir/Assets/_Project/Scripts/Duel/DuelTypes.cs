using System.Collections.Generic;
using Fenrir.Config;
using Fenrir.Entities.Player;

namespace Fenrir.Duel
{
    public enum DuelOutcome { Ongoing, Won, Lost }

    /// <summary>
    /// Idle is the guard between chains. An enemy is open (attacks land) while it recovers after
    /// a chain, is staggered or is stunned; in every other living state it guards.
    /// </summary>
    public enum EnemyState { Idle, Telegraph, Recover, Staggered, Stunned, Dead }

    /// <summary>
    /// Swipe direction. A swipe against a blow parries it: left against a blow from the left, right
    /// against one from the right, up against an overhead, down against a low sweep, and either side
    /// against a thrust.
    /// </summary>
    public enum SlashDirection { Left, Right, Up, Down }

    /// <summary>How the player moves out of a blow's path. Which blows each one avoids is in DuelRules.</summary>
    public enum Evasion { Left, Right, Duck, Back }

    /// <summary>Where a caster's evasion is: dropping (not yet protected), protected, rising (no evasion, no guard), or over.</summary>
    public enum EvasionPhase { None, Drop, Protected, Rise }

    /// <summary>How the player met a blow; the enemy remembers the last few and answers a habit.</summary>
    public enum AnswerKind { None, Sidestep, Duck, Back, Guard, Parry }

    /// <summary>What wore an enemy's guard down.</summary>
    public enum GuardWear { Parry, PerfectGuard, Evade, Press, Heavy, Trade }

    /// <summary>
    /// Where an enemy with strings is in its round: it stalks at a distance, closes in with its first
    /// blow, stays in reach for the string and what follows, and draws off again.
    /// </summary>
    public enum EnemyMovement { InReach, Stalking, Closing, DrawingOff }

    /// <summary>What an enemy is in this encounter; sets the rank modifier of its rating.</summary>
    public enum EnemyRank { Minion, Standard, Boss }

    /// <summary>Sequences inside one opening that change what an attack does (COMBAT_MODEL.md §4).</summary>
    public enum ComboPattern { Rend, Cleave, Feint, Read }

    /// <summary>The player attack an event refers to.</summary>
    public enum PlayerAttack { Jab, Slash, Heavy }

    /// <summary>What just happened in a duel. The presentation layer turns these into motion, flashes and sound.</summary>
    public enum DuelEventType
    {
        // A blow begins. Contact falls Amount seconds later (DuelEnemy.SecondsToImpact is exact and
        // includes a delayed blow's held beat). Enemy, Side, Amount = visible wind-up seconds,
        // Flag = cannot be guarded or parried, Detail = index in the string, Count = blows in the string.
        TelegraphStarted,
        // Contact, one of these per blow:
        StrikeDodged,       // Enemy, Side; Flag = avoided by a spell's evade; Detail = (int)Evasion
        StrikeBlocked,      // Enemy, Side, Amount = damage taken
        StrikePerfectBlocked, // Enemy, Side
        StrikeParried,      // Enemy, Side, Detail = (int)SlashDirection of the swipe: the blow is knocked aside and the string goes on
        StrikeReflected,    // Enemy, Side, Amount = damage thrown back
        StrikeHitPlayer,    // Enemy, Side, Amount = damage taken
        StrikeInterrupted,  // Enemy: its wind-up was cancelled and it returned to guard
        // The player's attacks. Count = step of the combo inside an opening (1 for the first), 0
        // outside one. Flag = landed while the enemy was winding up, at reduced damage.
        PlayerJabHit,       // Enemy, Amount = damage dealt
        PlayerSlashHit,     // Enemy, Amount = damage dealt, Detail = (int)SlashDirection
        PlayerHeavyHit,     // Enemy, Amount = damage dealt
        CounterHit,         // Enemy, Amount = damage dealt by a parry's counter
        // The enemy caught the attack on its guard. Enemy, Detail = (int)PlayerAttack,
        // Count = (int)SlashDirection for a slash, Flag = thrown into a blow about to land (a parry attempt).
        AttackDeflected,
        PatternTriggered,   // Enemy, Detail = (int)ComboPattern
        SpellCast,          // Detail = slot (0-2, or -1 for the ultimate), Flag = ultimate
        PlayerSpellHit,     // Enemy, Amount = damage dealt, Detail = slot as above
        PlayerHealed,       // Amount = health restored this step
        PlayerDodged,       // Side
        ChargeStarted,
        OpeningStarted,     // Enemy, Amount = seconds the enemy stays open
        OpeningEnded,       // Enemy
        EnemyStaggered,
        EnemyStunned,
        EnemyDied,
        FrontChanged,       // Enemy = new front index
        PhaseChanged,       // Enemy, Amount = new phase index
        ArmourBroken,
        PlayerDied,
        Won,
        StringStarted,      // Enemy, Count = blows in the string
        StringEnded,        // Enemy, Flag = it is left off balance (an opening follows)
        BlowFeinted,        // Enemy, Side: the wind-up was a fake; the next blow starts at once
        GuardWorn,          // Enemy, Amount = share of its guard left, Detail = (int)GuardWear
        GuardBroken,        // Enemy: its guard is gone and the long opening begins
        AttackSlipped,      // Enemy, Detail = (int)PlayerAttack, Count = (int)SlashDirection: it stepped out of a repeated attack
        AttackParried,      // Enemy, Detail = (int)PlayerAttack, Count = (int)SlashDirection: it knocked the player's blade away and strikes back
        Finisher,           // Enemy, Amount = damage dealt, Detail = (int)SlashDirection, or -1 for a heavy: it is thrown back and the opening ends
        KillingBlow,        // Enemy, Detail = (int)SlashDirection or -1, Flag = it was the last enemy; raised before EnemyDied

        // The caster (SPELLCASTING.md). In these events Side names the hand: Left, Right, or Center
        // for both together. A cast that lands raises CastLanded and then the hit events above: a
        // bolt is a jab, a sweep or a cut a slash, a great cast a heavy.
        HandsChanged,       // a hand changed what it does or holds; read DuelEngine.Hands
        CastGathering,      // Side = hand: it began to draw the element in; the shape is not yet known
        CastReleased,       // Side = hand, Enemy = target, Detail = (int)CastShape, Count = (int)CastWay, Amount = seconds until it lands, Flag = a cut with the conjured weapon
        CastLanded,         // Side = hand, Enemy, Detail = (int)CastShape, Count = (int)CastWay, Flag = a cut: the instant it counts
        CastEnded,          // Side = hand, Detail = (int)CastShape, Count = (int)CastEnd: it will not land
        StreamStarted,      // Side = hand, Enemy, Amount = seconds until it first lands
        StreamEnded,        // Side = hand, Count = (int)CastEnd, or -1 when simply let go
        SpellChosen,        // Side = hand, Detail = what it now holds (Caster.ChoiceElement, a spell, Caster.ChoiceWard)
        WeaponConjured,     // Side = hand
        WeaponDropped,      // Side = hand, Flag = shattered by its own finisher
        ChannelStarted,     // Enemy, Detail = (int)StringUse: what the enemy in front will come with, Amount = seconds until it does, Flag = under threat
        ChannelStep,        // Amount = energy drawn in this step
        ChannelEnded,       // Amount = energy drawn in all, Flag = ended by a blow
        StatusChanged,      // Enemy (-1 = the player), Detail = (int)StatusKind, Count = stacks now (0 = gone), Amount = seconds it lasts
        StatusHurt,         // Enemy, Detail = (int)StatusKind, Amount = damage dealt
        StatusSpent,        // Enemy, Detail = (int)StatusKind, Count = stacks spent, Amount = damage dealt; Flag = Amount is health restored instead
        RangeChanged,       // Enemy, Detail = (int)EnemyMovement it begins, Amount = seconds the movement takes; DuelEnemy.Distance says how far it is at every moment
        SpellLanded,         // Enemy, Detail = slot: a spell's effects on its target apply at this instant
        EnemyChanged,        // Enemy: it has passed the health at which it changes, once in a fight
        EnemyWary,           // Enemy, Detail = the punish it expects (as in PunishAnswered): sent as its guard breaks
        PunishAnswered,      // Enemy, Detail = 1 great cast, 2 drawing, 10 + slot a spell: the third equal punish of a broken guard; it got away
        TemperChanged,       // Detail = the stage now, Count = the stage before, Flag = the top stage ran out
        WeaponFading,
        // A caster's evasion moved on. Detail = (int)EvasionPhase now begun (None = free again),
        // Count = (int)Evasion, Amount = seconds that phase lasts, Flag = a blow was evaded by it.
        EvasionPhaseChanged,        // Side = hand, Amount = share of its uses left, Count = uses left: the weapon is about to dissipate
        Spared,              // Enemy (-1 = the player): in practice, a blow that would have ended it made it whole again instead
    }

    public readonly struct DuelEvent
    {
        public readonly DuelEventType Type;
        public readonly int           Enemy;
        public readonly StrikeSide    Side;
        public readonly float         Amount;
        public readonly bool          Flag;
        public readonly int           Detail;
        public readonly int           Count;

        public DuelEvent(DuelEventType type, int enemy = -1, StrikeSide side = StrikeSide.Center,
                         float amount = 0f, bool flag = false, int detail = 0, int count = 0)
        {
            Count  = count;
            Type   = type;
            Enemy  = enemy;
            Side   = side;
            Amount = amount;
            Flag   = flag;
            Detail = detail;
        }
    }

    /// <summary>Everything needed to start one fight.</summary>
    public sealed class DuelSetup
    {
        public readonly List<EnemyDefinition> Enemies = new();
        /// <summary>Per-enemy level, parallel to Enemies; a missing or 0 entry uses the definition's level.</summary>
        public readonly List<int> EnemyLevels = new();
        /// <summary>Per-enemy rank, parallel to Enemies; a missing or null entry is derived (boss, pack minion or standard).</summary>
        public readonly List<EnemyRank?> EnemyRanks = new();

        public Element PlayerElement = Element.Fire;
        public int     PlayerLevel   = GameConfig.PlayerStartLevel;
        /// <summary>Evolution id, or "" when unevolved. The ultimate needs a form.</summary>
        public string  PlayerForm    = "";
        /// <summary>Enemy tags the player's form family is strong / weak against; empty when unevolved.</summary>
        public readonly List<EnemyTag> StrongAgainst = new();
        public readonly List<EnemyTag> WeakAgainst   = new();
        public float   PlayerHp      = GameConfig.PlayerMaxHp;
        public float   PlayerMaxHp   = GameConfig.PlayerMaxHp;

        /// <summary>
        /// True: enemy health, damage, wind-ups and chain length come from the difficulty rating
        /// against the player's level (COMBAT_MODEL.md §7). False: the definition's raw numbers,
        /// for tests that need exact values.
        /// </summary>
        public bool ScaleToBuild;

        /// <summary>The player's spells in slot order; locked ones are included and refused by level.</summary>
        public readonly List<SpellDefinition> Spells = new();
        public SpellDefinition Ultimate;

        /// <summary>
        /// What the player's element casts with (CastingBook.KitFor). With a kit the player is a
        /// caster and every attack has a gather, a flight and a landing. Without one the attacks
        /// land at once, as they did before casting; the older tests and the 2D slice still use that.
        /// </summary>
        public Fenrir.Casting.ElementKit Kit;
        /// <summary>What the player's form and traits change about casting; null changes nothing.</summary>
        public Fenrir.Casting.CastModifiers CastModifiers;
        /// <summary>The energy a caster begins with. Null = full.</summary>
        public float? CasterEnergy;
        /// <summary>
        /// The share of its guard the enemy begins with. Below 1 for a player who was defeated without
        /// ever breaking it, until the first break.
        /// </summary>
        public float EnemyGuardStart = 1f;
        /// <summary>Multiplies every warning of the enemies and the pauses between their strings. 1 in a real fight.</summary>
        public float EnemySlowness = 1f;
        /// <summary>
        /// Nothing is at stake: whoever would fall is whole again instead, so the fight goes on until it is
        /// left, and the enemy never comes to expect what a broken guard is punished with.
        /// </summary>
        public bool  Practice;

        /// <summary>Deaths to each enemy id earlier in this run; drives pattern-failure classification.</summary>
        public readonly Dictionary<string, int> PriorDeathsByEnemyId = new();
        public int Seed;

        public void AddEnemy(EnemyDefinition definition, int level, EnemyRank rank)
        {
            while (EnemyLevels.Count < Enemies.Count) EnemyLevels.Add(0);
            while (EnemyRanks.Count < Enemies.Count)  EnemyRanks.Add(null);
            Enemies.Add(definition);
            EnemyLevels.Add(level);
            EnemyRanks.Add(rank);
        }
    }

    /// <summary>Live state of one enemy in a duel. Mutated only by DuelEngine.</summary>
    public sealed class DuelEnemy
    {
        public EnemyDefinition Definition { get; }
        public int        Level           { get; }
        public EnemyRank  Rank            { get; }
        /// <summary>The build's matchup term against this enemy, −2 to +4; already inside Rating.</summary>
        public int        Matchup         { get; }
        /// <summary>How hard this enemy is for this player, 1 to 10; 4 is even. The screen decides whether to show it.</summary>
        public int        Rating          { get; }
        public float      MaxHp           { get; internal set; }
        public float      Hp              { get; internal set; }
        public EnemyState State           { get; internal set; } = EnemyState.Idle;
        public int        Phase           { get; internal set; }
        public bool       ArmourActive    { get; internal set; }
        public Strike     CurrentStrike   { get; internal set; }
        public float      DamageTaken     { get; internal set; }
        /// <summary>True when the current strike holds an extra beat at the top of its wind-up.</summary>
        public bool       CurrentStrikeDelayed { get; internal set; }
        /// <summary>What is left of its guard. Parries, clean evasions and pressure wear it; at nothing it breaks.</summary>
        public float      Guard           { get; internal set; } = GameConfig.EnemyGuardMax;
        public float      GuardFraction   => Guard / GameConfig.EnemyGuardMax;
        /// <summary>As far as the guard comes back when left alone. Lower than full only until its first break.</summary>
        public float      GuardCeiling    { get; internal set; } = GameConfig.EnemyGuardMax;
        /// <summary>Its guard is broken: the long opening is under way.</summary>
        public bool       Broken          { get; internal set; }
        /// <summary>The kind of string it will throw next, when something has provoked one out of the ordinary round.</summary>
        internal StringUse Provoked;
        /// <summary>Strings of other kinds since its last rush.</summary>
        internal int      SinceRush = GameConfig.StringsBetweenRushes;
        /// <summary>It has passed the health at which it changes (EnemyDefinition.ChangeAtHealth).</summary>
        public bool       Changed         { get; internal set; }
        /// <summary>
        /// With its guard broken, the punish it is ready for (1 great cast, 2 drawing, 10 + slot a
        /// spell), or 0. Anything else gets the full opening.
        /// </summary>
        public int        Wary            { get; internal set; }
        internal AttackPattern LastProvoked;
        /// <summary>
        /// It has caught as many attacks on its guard as it will: the next one it knocks away. A
        /// stance the player can read before being greedy.
        /// </summary>
        public bool       Braced          => State == EnemyState.Idle && PressCount >= GameConfig.PressLimit;
        /// <summary>Attacks landed in the opening under way.</summary>
        public int        Combo           { get; internal set; }
        /// <summary>Strings it has begun in this fight.</summary>
        public int        Exchanges       { get; internal set; }
        /// <summary>Id of the string under way; empty between strings.</summary>
        public string     CurrentStringId => State == EnemyState.Telegraph && Pattern != null ? Pattern.Name : "";
        /// <summary>Strikes in the chain under way, and the index of the current one.</summary>
        public int        ChainLength     { get; internal set; }
        public int        StrikeIndex     { get; internal set; }
        /// <summary>
        /// Id of the attack winding up or striking (an <see cref="AttackLibrary"/> id, the pattern's
        /// name); empty once the chain ends, is interrupted or the enemy is opened.
        /// </summary>
        public string     CurrentAttackId => State == EnemyState.Telegraph && Pattern != null ? Pattern.AttackId : "";

        internal float StateTimer;
        internal float TelegraphLength;
        internal float StrikeDelay;
        internal AttackPattern Pattern;
        internal float StaggerImmuneUntil = float.NegativeInfinity;
        internal List<AttackPattern> Patterns = new();
        internal bool  CanEnrage;
        internal bool  CleanHitThisChain;
        internal bool  CleaveUsed;
        /// <summary>An attack was deflected since this enemy was last open.</summary>
        internal bool  GuardStruck;
        internal float GuardWornAt = float.NegativeInfinity;
        /// <summary>Attacks it has caught on its guard since it last attacked or was open, and the last one's direction.</summary>
        internal int   PressCount;
        internal int   LastPress = NoPress;
        internal const int NoPress = int.MinValue;
        /// <summary>The blow that just made contact was evaded or parried.</summary>
        internal bool  LastBlowBeaten;
        internal bool  UsesStrings;
        internal int   ArmourHits;
        internal float SlowUntil = float.NegativeInfinity;
        internal float SlowFactor = 1f;
        internal readonly List<int> Sequence = new();

        // Scaled numbers (equal to the definition's raw numbers in an unscaled duel).
        internal float StrikeUnit;
        internal float WindupScale = 1f;
        internal int   MaxChain = int.MaxValue;
        internal bool  DelayedStrikes;

        /// <summary>
        /// It has closed in. An enemy with strings stalks at a distance between them and closes in
        /// with the first blow; casts fly longer to a distant enemy. Others are always near.
        /// </summary>
        public bool  Near         => Distance <= GameConfig.NearDistance + GameConfig.NearTolerance;
        /// <summary>0 in reach, 1 at the distance it stalks at, and everything between while it moves.</summary>
        public float Distance     { get; internal set; }
        public EnemyMovement Movement { get; internal set; } = EnemyMovement.InReach;
        /// <summary>The lasting states the player's casts have left on it.</summary>
        public Fenrir.Casting.StatusBoard Statuses { get; } = new();

        public bool  IsDead       => State == EnemyState.Dead;
        public bool  IsOpen       => State == EnemyState.Recover || State == EnemyState.Staggered
                                     || State == EnemyState.Stunned;
        public bool  IsGuarding   => !IsDead && !IsOpen;
        /// <summary>Seconds until the opening closes; 0 while guarding.</summary>
        public float OpeningTimeLeft => IsOpen ? (StateTimer > 0f ? StateTimer : 0f) : 0f;
        public bool  CanBeStaggered(float time) => !IsDead && State != EnemyState.Stunned
                                     && State != EnemyState.Staggered && time >= StaggerImmuneUntil;
        public float HpFraction   => Hp / MaxHp;
        /// <summary>Visible wind-up length of the current strike, without a delayed strike's extra beat.</summary>
        public float WindupSeconds => State == EnemyState.Telegraph ? TelegraphLength : 0f;
        /// <summary>True time to impact, including any delay; infinity when not winding up.</summary>
        /// <summary>
        /// Seconds until it begins its next string, whose first warning starts then; infinity unless
        /// it stands between strings. After a draw has provoked it, this is the time to its rush.
        /// </summary>
        public float SecondsToString => State == EnemyState.Idle ? (StateTimer > 0f ? StateTimer : 0f) : float.PositiveInfinity;

        public float SecondsToImpact => State == EnemyState.Telegraph
            ? (StateTimer > 0f ? StateTimer : 0f) : float.PositiveInfinity;
        /// <summary>0 at the start of a wind-up, 1 at its top. A delayed strike holds at 1 before impact.</summary>
        public float TelegraphProgress
        {
            get
            {
                if (State != EnemyState.Telegraph || TelegraphLength <= 0f) return 0f;
                float left = StateTimer - StrikeDelay;
                if (left < 0f) left = 0f;
                float progress = 1f - left / TelegraphLength;
                return progress < 0f ? 0f : progress;
            }
        }

        internal DuelEnemy(EnemyDefinition definition, int level, EnemyRank rank, int matchup, int rating)
        {
            Definition = definition;
            Level      = level;
            Rank       = rank;
            Matchup    = matchup;
            Rating     = rating;
            MaxHp      = definition.MaxHealth;
            Hp         = MaxHp;
        }
    }

    /// <summary>Summary handed back to the run when a duel ends.</summary>
    public sealed class DuelResult
    {
        public DuelOutcome     Outcome;
        public float           PlayerHp;
        public PlayerDeathType DeathType = PlayerDeathType.None;
        /// <summary>Id of the enemy whose strike killed the player; empty on a win.</summary>
        public string          KilledById = "";
        public readonly List<string> KilledEnemyIds = new();
    }
}
