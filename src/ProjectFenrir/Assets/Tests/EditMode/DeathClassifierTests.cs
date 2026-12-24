using NUnit.Framework;
using Fenrir.Combat;
using Fenrir.Config;
using Fenrir.Entities.Player;

namespace Fenrir.Tests.EditMode
{
    public class DeathClassifierTests
    {
        private const float LateInFight = GameConfig.DeathAmbushWindowSeconds + 10f;

        private static PlayerDeathType Classify(bool inCombat = true, float seconds = LateInFight, int priorDeaths = 0,
                                                bool attackedLow = false, int cleanHits = 0, bool dodged = false,
                                                int enemies = 1, float damageDealt = 0.5f)
            => DeathClassifier.Classify(new DeathContext(inCombat, seconds, priorDeaths, attackedLow, cleanHits,
                                                         dodged, enemies, damageDealt));

        [Test]
        public void DyingEarlyInAFight_IsAmbush()
            => Assert.AreEqual(PlayerDeathType.Ambush, Classify(seconds: GameConfig.DeathAmbushWindowSeconds - 1f));

        [Test]
        public void DyingEarlyOutsideCombat_IsNotAmbush()
            => Assert.AreEqual(PlayerDeathType.Overwhelmed,
                               Classify(inCombat: false, seconds: GameConfig.DeathAmbushWindowSeconds - 1f));

        [Test]
        public void RepeatedDeathsToOneEnemy_IsPatternFailure()
            => Assert.AreEqual(PlayerDeathType.PatternFail, Classify(priorDeaths: GameConfig.DeathPatternFailPriorDeaths));

        [Test]
        public void AttackingAtLowHpInAGroupFight_IsSacrifice()
            => Assert.AreEqual(PlayerDeathType.Sacrifice,
                               Classify(attackedLow: true, enemies: GameConfig.SacrificeGroupEnemyMin));

        [Test]
        public void AttackingAtLowHpAfterDoingLittleDamage_IsSacrifice()
            => Assert.AreEqual(PlayerDeathType.Sacrifice,
                               Classify(attackedLow: true, damageDealt: GameConfig.SacrificeMinorDamageMax / 2f));

        [Test]
        public void AttackingAtLowHpAloneAgainstAHurtFoe_IsNotSacrifice()
            => Assert.AreEqual(PlayerDeathType.Overwhelmed, Classify(attackedLow: true, damageDealt: 0.9f));

        [Test]
        public void CleanHitsWithoutEverDodging_IsReckless()
            => Assert.AreEqual(PlayerDeathType.Reckless, Classify(cleanHits: GameConfig.DeathRecklessHitsMin));

        [Test]
        public void CleanHitsAfterDodging_IsNotReckless()
            => Assert.AreEqual(PlayerDeathType.Overwhelmed,
                               Classify(cleanHits: GameConfig.DeathRecklessHitsMin, dodged: true));

        [Test]
        public void TooFewCleanHits_IsNotReckless()
            => Assert.AreEqual(PlayerDeathType.Overwhelmed, Classify(cleanHits: GameConfig.DeathRecklessHitsMin - 1));

        [Test]
        public void NothingElseMatching_IsOverwhelmed()
            => Assert.AreEqual(PlayerDeathType.Overwhelmed, Classify());

        // ── Order: Ambush → Pattern failure → Sacrifice → Reckless → Overwhelmed ──

        [Test]
        public void Ambush_BeatsEveryOtherType()
            => Assert.AreEqual(PlayerDeathType.Ambush,
                               Classify(seconds: 1f, priorDeaths: 5, attackedLow: true, cleanHits: 5, enemies: 3));

        [Test]
        public void PatternFailure_BeatsSacrificeAndReckless()
            => Assert.AreEqual(PlayerDeathType.PatternFail,
                               Classify(priorDeaths: GameConfig.DeathPatternFailPriorDeaths, attackedLow: true,
                                        cleanHits: 5, enemies: 3));

        [Test]
        public void Sacrifice_BeatsReckless()
            => Assert.AreEqual(PlayerDeathType.Sacrifice, Classify(attackedLow: true, cleanHits: 5, enemies: 3));
    }
}
