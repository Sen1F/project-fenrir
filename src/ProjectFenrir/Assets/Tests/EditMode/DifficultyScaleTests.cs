using NUnit.Framework;
using Fenrir.Config;
using Fenrir.Duel;

namespace Fenrir.Tests.EditMode
{
    public class DifficultyScaleTests
    {
        [Test]
        public void SameLevelStandardEnemy_IsAFour()
        {
            for (int level = 1; level <= 8; level++)
                Assert.AreEqual(4, DifficultyScale.Rating(level, level, EnemyRank.Standard));
        }

        [Test]
        public void Rating_AddsTheLevelDifferenceAndTheRankModifier()
        {
            Assert.AreEqual(5, DifficultyScale.Rating(4, 3, EnemyRank.Standard));
            Assert.AreEqual(2, DifficultyScale.Rating(3, 5, EnemyRank.Standard));
            Assert.AreEqual(3, DifficultyScale.Rating(2, 2, EnemyRank.Minion));
            Assert.AreEqual(7, DifficultyScale.Rating(6, 6, EnemyRank.Boss), "the Emberlord for a player who fought everything");
            Assert.AreEqual(8, DifficultyScale.Rating(6, 5, EnemyRank.Boss), "and for one who avoided fights");
            Assert.AreEqual(2, DifficultyScale.Rating(4, 5, EnemyRank.Minion), "the Ember Fields pack");
        }

        [Test]
        public void Rating_IsClampedBetweenOneAndTen()
        {
            Assert.AreEqual(GameConfig.RatingMin, DifficultyScale.Rating(1, 9, EnemyRank.Minion));
            Assert.AreEqual(GameConfig.RatingMax, DifficultyScale.Rating(12, 1, EnemyRank.Boss));
            Assert.AreEqual(GameConfig.RatingMax, DifficultyScale.Rating(10, 4, EnemyRank.Standard));
        }

        [Test]
        public void DefaultRank_BossMinionOrStandard()
        {
            var wolf = new EnemyDefinition { Id = "wolf" };
            var boss = new EnemyDefinition { Id = "boss", IsBoss = true };
            Assert.AreEqual(EnemyRank.Standard, DifficultyScale.DefaultRank(wolf, 1));
            Assert.AreEqual(EnemyRank.Minion,   DifficultyScale.DefaultRank(wolf, 3));
            Assert.AreEqual(EnemyRank.Boss,     DifficultyScale.DefaultRank(boss, 1));
        }

        // Calibrated values; COMBAT_MODEL.md's draft had 3 openings and 8 hits at rating 4.
        [TestCase(1, 2.5f, 8.25f, 1.18f, 1)]
        [TestCase(4, 4f, 6f, 1.00f, 2)]
        [TestCase(6, 5f, 4.5f, 0.88f, 2)]
        [TestCase(7, 5.5f, 3.75f, 0.82f, 3)]
        [TestCase(10, 9f, 1.5f, 0.64f, 3)]
        public void Table_GivesTheCalibratedNumbers(int rating, float openings, float hits, float windup, int chain)
        {
            Assert.AreEqual(openings, DifficultyScale.OpeningsToKill(rating), 0.0001f);
            Assert.AreEqual(hits,     DifficultyScale.CleanHitsToKill(rating), 0.0001f);
            Assert.AreEqual(windup,   DifficultyScale.WindupScale(rating), 0.0001f);
            Assert.AreEqual(chain,    DifficultyScale.LongestChain(rating));
        }

        [Test]
        public void DelayedStrikes_FromRatingSix()
        {
            Assert.IsFalse(DifficultyScale.HasDelayedStrikes(5));
            Assert.IsTrue(DifficultyScale.HasDelayedStrikes(6));
            Assert.IsTrue(DifficultyScale.HasDelayedStrikes(10));
        }

        [Test]
        public void EnemyNumbers_FollowTheReferenceBuildOfThePlayersLevel()
        {
            var wolf = new EnemyDefinition { Id = "wolf", HealthFactor = 1f, DamageFactor = 1f };
            float openings4 = DifficultyScale.OpeningsToKill(4), hits4 = DifficultyScale.CleanHitsToKill(4);
            Assert.AreEqual(openings4 * 4f * 15f, DifficultyScale.EnemyMaxHp(wolf, 4, 1), 0.001f);
            Assert.AreEqual(openings4 * 4f * 15f * 1.3f, DifficultyScale.EnemyMaxHp(wolf, 4, 6), 0.001f);
            Assert.AreEqual(125f / hits4 * GameConfig.DifficultyEnemyDamage, DifficultyScale.StrikeUnit(wolf, 4, PlayerBuild.MaxHp(6)), 0.001f);

            var boss = new EnemyDefinition { Id = "boss", IsBoss = true, HealthFactor = 1f };
            Assert.AreEqual(DifficultyScale.OpeningsToKill(7) * 4f * 15f * GameConfig.BossHealthMultiplier,
                            DifficultyScale.EnemyMaxHp(boss, 7, 1), 0.001f);
        }

        // ── Level ─────────────────────────────────────────────────────────────

        [Test]
        public void Level_GrowsSlashDamageAndHealthSlightly()
        {
            Assert.AreEqual(15f, PlayerBuild.SlashDamage(1), 0.001f);
            Assert.AreEqual(15f * 1.3f, PlayerBuild.SlashDamage(6), 0.001f);
            Assert.AreEqual(100f, PlayerBuild.MaxHp(1), 0.001f);
            Assert.AreEqual(125f, PlayerBuild.MaxHp(6), 0.001f);
        }

        [Test]
        public void XpThresholds_AreOneTwoAndAHalfFourAndAHalfSevenTen()
        {
            Assert.AreEqual(0f,   PlayerBuild.XpForLevel(1), 0.0001f);
            Assert.AreEqual(1f,   PlayerBuild.XpForLevel(2), 0.0001f);
            Assert.AreEqual(2.5f, PlayerBuild.XpForLevel(3), 0.0001f);
            Assert.AreEqual(4.5f, PlayerBuild.XpForLevel(4), 0.0001f);
            Assert.AreEqual(7f,   PlayerBuild.XpForLevel(5), 0.0001f);
            Assert.AreEqual(10f,  PlayerBuild.XpForLevel(6), 0.0001f);
            Assert.AreEqual(1.5f, PlayerBuild.XpToNext(2), 0.0001f);
        }

        [Test]
        public void LevelForXp_ReachesEachLevelExactlyAtItsThreshold()
        {
            Assert.AreEqual(1, PlayerBuild.LevelForXp(0.99f));
            Assert.AreEqual(2, PlayerBuild.LevelForXp(1f));
            Assert.AreEqual(5, PlayerBuild.LevelForXp(9.5f));
            Assert.AreEqual(6, PlayerBuild.LevelForXp(10f));
        }
    }
}
