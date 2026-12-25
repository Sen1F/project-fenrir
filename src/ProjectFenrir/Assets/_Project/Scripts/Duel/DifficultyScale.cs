using System;
using System.Collections.Generic;
using Fenrir.Config;

namespace Fenrir.Duel
{
    /// <summary>What a level gives the player (COMBAT_MODEL.md §6). A reference build is level only.</summary>
    public static class PlayerBuild
    {
        public static float SlashDamage(int level)
            => GameConfig.BaseSlashDamage * (1f + GameConfig.SlashDamagePerLevel * (Math.Max(1, level) - 1));

        public static float MaxHp(int level)
            => (GameConfig.PlayerMaxHp + GameConfig.PlayerMaxHpPerLevel * (Math.Max(1, level) - 1))
               * GameConfig.DifficultyPlayerHealth;

        /// <summary>XP needed to go from this level to the next.</summary>
        public static float XpToNext(int level)
            => GameConfig.XpToNextBase + GameConfig.XpToNextPerLevel * (Math.Max(1, level) - 1);

        /// <summary>Total XP at which a run reaches this level: 0, 1, 2.5, 4.5, 7, 10 ...</summary>
        public static float XpForLevel(int level)
        {
            float total = 0f;
            for (int l = 1; l < level; l++) total += XpToNext(l);
            return total;
        }

        public static int LevelForXp(float xp)
        {
            int level = GameConfig.PlayerStartLevel;
            while (xp >= XpForLevel(level + 1)) level++;
            return level;
        }
    }

    /// <summary>
    /// The 1-10 rating and the enemy numbers it sets (COMBAT_MODEL.md §7). Numbers are measured
    /// against a reference build of the player's level, so form and spells are the player's to keep.
    /// </summary>
    public static class DifficultyScale
    {
        public static int RankModifier(EnemyRank rank) => rank switch
        {
            EnemyRank.Minion => GameConfig.RankModifierMinion,
            EnemyRank.Boss   => GameConfig.RankModifierBoss,
            _                => GameConfig.RankModifierStandard,
        };

        public static int Rating(int enemyLevel, int playerLevel, EnemyRank rank, int matchup = 0)
        {
            int raw = GameConfig.RatingEven + (enemyLevel - playerLevel) + RankModifier(rank) + matchup;
            return Math.Max(GameConfig.RatingMin, Math.Min(GameConfig.RatingMax, raw));
        }

        /// <summary>Opposite element −1, same element +1; anything else 0.</summary>
        public static int ElementTerm(Element player, Element enemy)
        {
            if (player == Element.None || enemy == Element.None) return 0;
            if (player == enemy) return GameConfig.MatchupElementSame;
            return ElementExtensions.AreOpposites(player, enemy) ? GameConfig.MatchupElementOpposite : 0;
        }

        /// <summary>
        /// The form family's tags against the enemy's: weak against any of them +3, strong against
        /// any −2; both on one enemy add up. Against a boss weak counts only +1. Empty lists (an
        /// unevolved character) give 0.
        /// </summary>
        public static int FormTerm(EnemyTag[] enemyTags, IList<EnemyTag> strongAgainst, IList<EnemyTag> weakAgainst,
                                   bool boss = false)
        {
            int strong = 0, weak = 0;
            foreach (EnemyTag tag in enemyTags)
            {
                if (strongAgainst != null && strongAgainst.Contains(tag)) strong++;
                if (weakAgainst   != null && weakAgainst.Contains(tag))   weak++;
            }

            int weakTerm = boss ? GameConfig.MatchupFormWeakBoss : GameConfig.MatchupFormWeak;
            return (strong > 0 ? GameConfig.MatchupFormStrong : 0) + (weak > 0 ? weakTerm : 0);
        }

        public static int Matchup(EnemyDefinition enemy, Element player, IList<EnemyTag> strongAgainst, IList<EnemyTag> weakAgainst)
        {
            int sum = ElementTerm(player, enemy.Element) + FormTerm(enemy.Tags, strongAgainst, weakAgainst, enemy.IsBoss);
            return Math.Max(GameConfig.MatchupMin, Math.Min(GameConfig.MatchupMax, sum));
        }

        /// <summary>Boss for a boss; minion for each member of a pack; standard for a lone creature.</summary>
        public static EnemyRank DefaultRank(EnemyDefinition definition, int enemiesInFight)
            => definition.IsBoss ? EnemyRank.Boss : enemiesInFight > 1 ? EnemyRank.Minion : EnemyRank.Standard;

        private static int Row(int rating) => Math.Max(GameConfig.RatingMin, Math.Min(GameConfig.RatingMax, rating)) - 1;

        public static float OpeningsToKill(int rating)  => GameConfig.OpeningsToKillByRating[Row(rating)];
        public static float CleanHitsToKill(int rating) => GameConfig.CleanHitsToKillByRating[Row(rating)];
        public static float WindupScale(int rating)
            => GameConfig.WindupScaleByRating[Row(rating)] * GameConfig.DifficultyTellLength;
        public static int   LongestChain(int rating)    => GameConfig.LongestChainByRating[Row(rating)];
        public static bool  HasDelayedStrikes(int rating) => rating >= GameConfig.DelayedStrikesFromRating;

        /// <summary>Damage a reference build of this level deals in one standard opening.</summary>
        public static float ReferenceOpeningDamage(int playerLevel)
            => GameConfig.ReferenceSlashesPerOpening * PlayerBuild.SlashDamage(playerLevel);

        public static float EnemyMaxHp(EnemyDefinition definition, int rating, int playerLevel)
        {
            float hp = OpeningsToKill(rating) * ReferenceOpeningDamage(playerLevel) * definition.HealthFactor;
            return definition.IsBoss ? hp * GameConfig.BossHealthMultiplier : hp;
        }

        /// <summary>Damage of a strike with multiplier 1, before blocks and boss phases.</summary>
        public static float StrikeUnit(EnemyDefinition definition, int rating, float playerMaxHp)
            => playerMaxHp / CleanHitsToKill(rating) * definition.DamageFactor * GameConfig.DifficultyEnemyDamage;
    }
}
