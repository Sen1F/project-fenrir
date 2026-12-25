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

    /// <summary>Swipe direction. Left, right and up also parry a left, right or overhead strike.</summary>
    public enum SlashDirection { Left, Right, Up, Down }

    /// <summary>What an enemy is in this encounter; sets the rank modifier of its rating.</summary>
    public enum EnemyRank { Minion, Standard, Boss }

    /// <summary>Sequences inside one opening that change what an attack does (COMBAT_MODEL.md §4).</summary>
    public enum ComboPattern { Rend, Cleave, Feint, Read }

    /// <summary>The player attack an event refers to.</summary>
    public enum PlayerAttack { Jab, Slash, Heavy }

    /// <summary>What just happened in a duel. The presentation layer turns these into motion, flashes and sound.</summary>
    public enum DuelEventType
    {
        TelegraphStarted,   // Enemy, Side, Amount = visible wind-up seconds, Flag = unblockable
        StrikeDodged,       // Enemy, Side; Flag = avoided by a spell's evade
        StrikeBlocked,      // Enemy, Side, Amount = damage taken
        StrikePerfectBlocked, // Enemy, Side
        StrikeParried,      // Enemy, Side
        StrikeReflected,    // Enemy, Side, Amount = damage thrown back
        StrikeHitPlayer,    // Enemy, Side, Amount = damage taken
        StrikeInterrupted,  // Enemy: its wind-up was cancelled and it returned to guard
        PlayerJabHit,       // Enemy, Amount = damage dealt
        PlayerSlashHit,     // Enemy, Amount = damage dealt, Detail = (int)SlashDirection
        PlayerHeavyHit,     // Enemy, Amount = damage dealt
        CounterHit,         // Enemy, Amount = damage dealt by a parry's counter
        AttackDeflected,    // Enemy, Amount = damage dealt, Detail = (int)PlayerAttack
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
    }

    public readonly struct DuelEvent
    {
        public readonly DuelEventType Type;
        public readonly int           Enemy;
        public readonly StrikeSide    Side;
        public readonly float         Amount;
        public readonly bool          Flag;
        public readonly int           Detail;

        public DuelEvent(DuelEventType type, int enemy = -1, StrikeSide side = StrikeSide.Center,
                         float amount = 0f, bool flag = false, int detail = 0)
        {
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
        /// <summary>Strikes in the chain under way, and the index of the current one.</summary>
        public int        ChainLength     { get; internal set; }
        public int        StrikeIndex     { get; internal set; }
        /// <summary>
        /// Id of the attack winding up or striking (an <see cref="AttackLibrary"/> id, the pattern's
        /// name); empty once the chain ends, is interrupted or the enemy is opened.
        /// </summary>
        public string     CurrentAttackId => State == EnemyState.Telegraph && Pattern != null ? Pattern.Name : "";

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
        internal int   ArmourHits;
        internal float SlowUntil = float.NegativeInfinity;
        internal float SlowFactor = 1f;
        internal readonly List<int> Sequence = new();

        // Scaled numbers (equal to the definition's raw numbers in an unscaled duel).
        internal float StrikeUnit;
        internal float WindupScale = 1f;
        internal int   MaxChain = int.MaxValue;
        internal bool  DelayedStrikes;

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
