using Fenrir.Config;
using Fenrir.Entities.Player;

namespace Fenrir.Combat
{
    /// <summary>Everything the classifier needs to know about the moment the player died.</summary>
    public readonly struct DeathContext
    {
        public readonly bool  InCombat;
        public readonly float SecondsSinceCombatStart;
        public readonly int   PriorDeathsToThisEnemy;
        public readonly bool  AttackedWhileLowHp;
        public readonly int   UnblockedHitsTaken;
        public readonly bool  DodgedThisFight;
        public readonly int   AwareEnemyCount;
        public readonly float MaxDamageFractionDealt;

        public DeathContext(bool inCombat, float secondsSinceCombatStart, int priorDeathsToThisEnemy,
                            bool attackedWhileLowHp, int unblockedHitsTaken, bool dodgedThisFight,
                            int awareEnemyCount, float maxDamageFractionDealt)
        {
            InCombat                = inCombat;
            SecondsSinceCombatStart = secondsSinceCombatStart;
            PriorDeathsToThisEnemy  = priorDeathsToThisEnemy;
            AttackedWhileLowHp      = attackedWhileLowHp;
            UnblockedHitsTaken      = unblockedHitsTaken;
            DodgedThisFight         = dodgedThisFight;
            AwareEnemyCount         = awareEnemyCount;
            MaxDamageFractionDealt  = maxDamageFractionDealt;
        }
    }

    /// <summary>
    /// Pure death classification. First matching rule wins, in this order:
    /// Ambush → Pattern failure → Sacrifice → Reckless → Overwhelmed.
    /// Kept free of scene dependencies so the priority order is unit-testable.
    /// </summary>
    public static class DeathClassifier
    {
        public static PlayerDeathType Classify(in DeathContext ctx)
        {
            if (ctx.InCombat && ctx.SecondsSinceCombatStart < GameConfig.DeathAmbushWindowSeconds)
                return PlayerDeathType.Ambush;

            if (ctx.PriorDeathsToThisEnemy >= GameConfig.DeathPatternFailPriorDeaths)
                return PlayerDeathType.PatternFail;

            if (ctx.AttackedWhileLowHp && IsSacrifice(ctx))
                return PlayerDeathType.Sacrifice;

            // Reckless is taking clean hits without ever dodging, not merely taking clean hits.
            if (ctx.UnblockedHitsTaken >= GameConfig.DeathRecklessHitsMin && !ctx.DodgedThisFight)
                return PlayerDeathType.Reckless;

            return PlayerDeathType.Overwhelmed;
        }

        /// <summary>Fighting on at low HP only reads as sacrifice against a group or a clearly stronger foe.</summary>
        private static bool IsSacrifice(in DeathContext ctx)
        {
            bool groupFight  = ctx.AwareEnemyCount >= GameConfig.SacrificeGroupEnemyMin;
            bool minorDamage = ctx.MaxDamageFractionDealt < GameConfig.SacrificeMinorDamageMax;
            return groupFight || minorDamage;
        }
    }
}
