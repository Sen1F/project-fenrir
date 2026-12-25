using System.Collections.Generic;
using Fenrir.Config;

namespace Fenrir.Duel
{
    /// <summary>
    /// Where a blow comes from, as the player sees it. Center is the overhead. Low is a sweep at the
    /// legs and Thrust a straight lunge.
    /// </summary>
    public enum StrikeSide { Left, Center, Right, Low, Thrust, Overhead = Center }

    /// <summary>One telegraphed strike inside an attack pattern.</summary>
    public readonly struct Strike
    {
        public readonly StrikeSide Side;
        public readonly float TelegraphSeconds;
        public readonly float DamageMultiplier;
        public readonly bool  Unblockable;
        public readonly bool  Projectile;
        /// <summary>A fake: the wind-up shows, nothing lands, and the next blow starts at once.</summary>
        public readonly bool  Feint;

        public Strike(StrikeSide side, float telegraphSeconds, float damageMultiplier,
                      bool unblockable = false, bool projectile = false, bool feint = false)
        {
            Feint            = feint;
            Side             = side;
            TelegraphSeconds = telegraphSeconds;
            DamageMultiplier = damageMultiplier;
            Unblockable      = unblockable;
            Projectile       = projectile;
        }
    }

    /// <summary>A named sequence of strikes an enemy performs without pausing.</summary>
    /// <summary>When an enemy throws a string: in the ordinary round, as its rush at a player drawing energy, or from a distance.</summary>
    public enum StringUse { Ordinary, Rush, Thrown }

    public sealed class AttackPattern
    {
        public readonly string   Name;
        public readonly Strike[] Strikes;
        /// <summary>Which of the creature's attacks this is drawn as; the name unless set.</summary>
        public string AttackId;
        /// <summary>The lowest rating at which the enemy knows this string.</summary>
        public int    MinRating = GameConfig.RatingMin;
        /// <summary>Strings the enemy must already have thrown in the fight before it uses this one.</summary>
        public int    MinExchange;
        /// <summary>The habit this string answers: chosen when the player keeps meeting blows this way.</summary>
        public AnswerKind Counters = AnswerKind.None;
        public StringUse Use = StringUse.Ordinary;
        /// <summary>Known only once the enemy has changed (EnemyDefinition.ChangeAtHealth).</summary>
        public bool AfterChange;
        /// <summary>The same string with its other ending after the first blow, or null if it has only one.</summary>
        public AttackPattern Forked;
        /// <summary>For a forked string, the one it is the other ending of.</summary>
        public AttackPattern Base;

        public AttackPattern(string name, params Strike[] strikes)
        {
            Name     = name;
            AttackId = name;
            Strikes  = strikes;
        }
    }

    /// <summary>
    /// Maps the behaviour names used in EnemyDefinitions.json to concrete attack patterns.
    /// Movement behaviours (Patrol, Chase, Graze, Float) have no pattern in a face-off.
    /// Telegraph lengths and multipliers are first-pass feel values.
    /// </summary>
    public static class AttackLibrary
    {
        public const string Enrage  = "Enrage";
        public const string Berserk = "Berserk";

        // Attack ids: the behaviour names in EnemyDefinitions.json, also each pattern's Name.
        public const string Lunge        = "Lunge";
        public const string RangedBurst  = "RangedBurst";
        public const string Charge       = "Charge";
        public const string SlowCombo    = "SlowCombo";
        public const string SpiralBurst  = "SpiralBurst";
        public const string HeavySlam    = "HeavySlam";
        public const string BurningSwipe = "BurningSwipe";
        public const string InfernoAura  = "InfernoAura";
        public const string MeteorPlunge = "MeteorPlunge";

        private static readonly Dictionary<string, AttackPattern> Patterns = new()
        {
            [Lunge]        = new AttackPattern(Lunge,
                                   new Strike(StrikeSide.Center, 0.60f, 1.0f)),
            [RangedBurst]  = new AttackPattern(RangedBurst,
                                   new Strike(StrikeSide.Left,   0.55f, 0.6f, projectile: true),
                                   new Strike(StrikeSide.Right,  0.45f, 0.6f, projectile: true),
                                   new Strike(StrikeSide.Left,   0.45f, 0.6f, projectile: true)),
            [Charge]       = new AttackPattern(Charge,
                                   new Strike(StrikeSide.Center, 1.00f, 1.5f)),
            [SlowCombo]    = new AttackPattern(SlowCombo,
                                   new Strike(StrikeSide.Left,   0.80f, 1.0f),
                                   new Strike(StrikeSide.Right,  0.80f, 1.0f)),
            [SpiralBurst]  = new AttackPattern(SpiralBurst,
                                   new Strike(StrikeSide.Left,   0.45f, 0.7f, projectile: true),
                                   new Strike(StrikeSide.Right,  0.40f, 0.7f, projectile: true),
                                   new Strike(StrikeSide.Left,   0.40f, 0.7f, projectile: true)),
            [HeavySlam]    = new AttackPattern(HeavySlam,
                                   new Strike(StrikeSide.Center, 1.20f, 1.5f)),
            [BurningSwipe] = new AttackPattern(BurningSwipe,
                                   new Strike(StrikeSide.Right,  0.70f, 1.0f),
                                   new Strike(StrikeSide.Left,   0.70f, 1.0f)),
            [InfernoAura]  = new AttackPattern(InfernoAura,
                                   new Strike(StrikeSide.Left,   0.50f, 0.6f),
                                   new Strike(StrikeSide.Center, 0.50f, 0.6f),
                                   new Strike(StrikeSide.Right,  0.50f, 0.6f)),
            [MeteorPlunge] = new AttackPattern(MeteorPlunge,
                                   new Strike(StrikeSide.Center, 2.00f, 2.5f, unblockable: true)),
        };

        /// <summary>Behaviours the file may list that deliberately have no attack pattern.</summary>
        private static readonly HashSet<string> NonAttackBehaviours = new()
        {
            "Patrol", "Chase", "Graze", "Float", Enrage, Berserk,
        };

        /// <summary>True for every behaviour name the duel understands, attacking or not.</summary>
        public static bool IsKnownBehaviour(string behaviour)
            => Patterns.ContainsKey(behaviour) || NonAttackBehaviours.Contains(behaviour);

        /// <summary>Used when a definition lists no attacking behaviour, so every enemy can fight.</summary>
        private static readonly AttackPattern Fallback = Patterns[Lunge];

        public static List<AttackPattern> PatternsFor(IEnumerable<string> behaviours)
        {
            var result = new List<AttackPattern>();
            foreach (string behaviour in behaviours)
                if (Patterns.TryGetValue(behaviour, out AttackPattern pattern)) result.Add(pattern);

            if (result.Count == 0) result.Add(Fallback);
            return result;
        }

        public static bool HasEnrage(IEnumerable<string> behaviours)
        {
            foreach (string behaviour in behaviours)
                if (behaviour == Enrage || behaviour == Berserk) return true;
            return false;
        }
    }
}
