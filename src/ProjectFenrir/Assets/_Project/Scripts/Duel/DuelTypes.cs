using System.Collections.Generic;
using Fenrir.Config;
using Fenrir.Entities.Player;

namespace Fenrir.Duel
{
    public enum DuelOutcome { Ongoing, Won, Lost }

    public enum EnemyState { Idle, Telegraph, Recover, Staggered, Stunned, Dead }

    /// <summary>What just happened in a duel. The presentation layer turns these into motion, flashes and sound.</summary>
    public enum DuelEventType
    {
        TelegraphStarted,   // Enemy, Side, Amount = telegraph seconds, Flag = unblockable
        StrikeDodged,       // Enemy, Side
        StrikeBlocked,      // Enemy, Side, Amount = damage taken
        StrikePerfectBlocked,
        StrikeCountered,
        StrikeHitPlayer,    // Enemy, Side, Amount = damage taken
        PlayerLightHit,     // Enemy, Amount = damage dealt
        PlayerHeavyHit,
        PlayerAbilityHit,
        PlayerDodged,       // Side
        ChargeStarted,
        CounterOpened,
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

        public DuelEvent(DuelEventType type, int enemy = -1, StrikeSide side = StrikeSide.Center,
                         float amount = 0f, bool flag = false)
        {
            Type   = type;
            Enemy  = enemy;
            Side   = side;
            Amount = amount;
            Flag   = flag;
        }
    }

    /// <summary>Everything needed to start one fight.</summary>
    public sealed class DuelSetup
    {
        public readonly List<EnemyDefinition> Enemies = new();
        public Element PlayerElement = Element.Fire;
        public float   PlayerHp      = GameConfig.PlayerMaxHp;
        public float   PlayerMaxHp   = GameConfig.PlayerMaxHp;
        /// <summary>Deaths to each enemy id earlier in this run; drives pattern-failure classification.</summary>
        public readonly Dictionary<string, int> PriorDeathsByEnemyId = new();
        public int Seed;
    }

    /// <summary>Live state of one enemy in a duel. Mutated only by DuelEngine.</summary>
    public sealed class DuelEnemy
    {
        public EnemyDefinition Definition { get; }
        public float      Hp              { get; internal set; }
        public EnemyState State           { get; internal set; } = EnemyState.Idle;
        public int        Phase           { get; internal set; }
        public bool       ArmourActive    { get; internal set; }
        public Strike     CurrentStrike   { get; internal set; }
        public float      DamageTaken     { get; internal set; }

        internal float StateTimer;
        internal float TelegraphLength;
        internal AttackPattern Pattern;
        internal int   StrikeIndex;
        internal float StaggerImmuneUntil;
        internal List<AttackPattern> Patterns = new();
        internal bool  CanEnrage;

        public bool  IsDead       => State == EnemyState.Dead;
        public float HpFraction   => Hp / Definition.MaxHealth;
        /// <summary>0 at the start of a wind-up, 1 at the moment of impact.</summary>
        public float TelegraphProgress =>
            State == EnemyState.Telegraph && TelegraphLength > 0f
                ? 1f - (StateTimer < 0f ? 0f : StateTimer) / TelegraphLength
                : 0f;

        internal DuelEnemy(EnemyDefinition definition)
        {
            Definition = definition;
            Hp         = definition.MaxHealth;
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
