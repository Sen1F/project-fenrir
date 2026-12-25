using System.IO;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Run;

namespace Fenrir.Tests.EditMode
{
    public class MatchupTests
    {
        private static EnemyDefinition Enemy(Element element, params EnemyTag[] tags)
            => new EnemyDefinition { Id = "enemy", Element = element, Tags = tags };

        private static int Matchup(EnemyDefinition enemy, Element player, FormLibrary.Family? family)
            => family is FormLibrary.Family f
                ? DifficultyScale.Matchup(enemy, player, FormLibrary.StrongAgainst(f), FormLibrary.WeakAgainst(f))
                : DifficultyScale.Matchup(enemy, player, null, null);

        [Test]
        public void ElementTerm_OppositeIsMinusOne_SameIsPlusOne_OtherwiseZero()
        {
            Assert.AreEqual(-1, DifficultyScale.ElementTerm(Element.Water, Element.Fire));
            Assert.AreEqual(-1, DifficultyScale.ElementTerm(Element.Fire, Element.Water));
            Assert.AreEqual(1, DifficultyScale.ElementTerm(Element.Fire, Element.Fire));
            Assert.AreEqual(0, DifficultyScale.ElementTerm(Element.Earth, Element.Fire));
            Assert.AreEqual(0, DifficultyScale.ElementTerm(Element.None, Element.Fire));
        }

        [TestCase(FormLibrary.Family.Force,     EnemyTag.Brute,    EnemyTag.Swift)]
        [TestCase(FormLibrary.Family.Insight,   EnemyTag.Swift,    EnemyTag.Armoured)]
        [TestCase(FormLibrary.Family.Endurance, EnemyTag.Armoured, EnemyTag.Ranged)]
        [TestCase(FormLibrary.Family.Wandering, EnemyTag.Ranged,   EnemyTag.Brute)]
        public void EachFamily_IsMinusTwoAgainstItsStrongTag_AndPlusThreeAgainstItsWeakTag(
            FormLibrary.Family family, EnemyTag strong, EnemyTag weak)
        {
            // Earth against Water is neither same nor opposite, so only the form term counts.
            Assert.AreEqual(-2, Matchup(Enemy(Element.Earth, strong), Element.Water, family));
            Assert.AreEqual(3, Matchup(Enemy(Element.Earth, weak), Element.Water, family));
        }

        [Test]
        public void FormTerm_WeakIsFlat_HowEverManyTagsMatch()
        {
            var weak = new[] { EnemyTag.Brute, EnemyTag.Armoured };
            Assert.AreEqual(GameConfig.MatchupFormWeak, DifficultyScale.FormTerm(weak, null, weak));
            Assert.AreEqual(GameConfig.MatchupFormWeak, DifficultyScale.FormTerm(new[] { EnemyTag.Brute, EnemyTag.Swift }, null, weak));
        }

        [Test]
        public void FormTerm_StrongAndWeakTogether_AddUp()
            => Assert.AreEqual(1, DifficultyScale.FormTerm(new[] { EnemyTag.Swift, EnemyTag.Ranged },
                                                           new[] { EnemyTag.Swift }, new[] { EnemyTag.Ranged }));

        [TestCase(FormLibrary.Family.Force,     -2)]
        [TestCase(FormLibrary.Family.Insight,    1)]
        [TestCase(FormLibrary.Family.Endurance, -2)]
        [TestCase(FormLibrary.Family.Wandering,  1)]
        public void AgainstABoss_WeaknessCountsOnlyPlusOne_AndStrengthStaysMinusTwo(FormLibrary.Family family, int expected)
        {
            EnemyDefinition boss = EnemyRoster.Parse(File.ReadAllText(ShippedRosterPath())).Get(RunPath.BossId);
            Assert.AreEqual(expected, Matchup(boss, Element.Earth, family));
        }

        [Test]
        public void TheEmberlord_IsAtMostANine_ForAnyFormAtItsOwnLevel()
        {
            EnemyDefinition boss = EnemyRoster.Parse(File.ReadAllText(ShippedRosterPath())).Get(RunPath.BossId);
            foreach (string id in FormLibrary.AllIds)
            {
                FormLibrary.TryGet(id, out FormLibrary.Form form);
                int rating = DifficultyScale.Rating(boss.Level, boss.Level, EnemyRank.Boss,
                                                    Matchup(boss, form.Element, form.Family));
                // Only Plasma has both the element and the form against it.
                Assert.LessOrEqual(rating, id == "plasma" ? 9 : 8, id);
                Assert.GreaterOrEqual(rating, 5, id);
            }
        }

        [Test]
        public void Matchup_IsKeptBetweenMinusTwoAndPlusFour()
        {
            var tags = new[] { EnemyTag.Brute, EnemyTag.Armoured };
            Assert.AreEqual(GameConfig.MatchupMin,
                DifficultyScale.Matchup(Enemy(Element.Fire, EnemyTag.Swift), Element.Water, new[] { EnemyTag.Swift }, null));
            Assert.AreEqual(GameConfig.MatchupMax,
                DifficultyScale.Matchup(Enemy(Element.Fire, tags), Element.Fire, null, tags));
            Assert.AreEqual(GameConfig.MatchupMax, 4);
            Assert.AreEqual(GameConfig.MatchupMin, -2);
        }

        [Test]
        public void UnevolvedCharacter_GetsNoFormTerm()
        {
            Assert.AreEqual(1, Matchup(Enemy(Element.Fire, EnemyTag.Swift), Element.Fire, null));
            Assert.AreEqual(-1, Matchup(Enemy(Element.Fire, EnemyTag.Brute, EnemyTag.Armoured), Element.Water, null));
        }

        [Test]
        public void SameLevelStandardEnemy_ReachesExactlyTwoAndExactlyEight_WithShippedEnemiesAndForms()
        {
            EnemyDefinition wolf = EnemyRoster.Parse(File.ReadAllText(ShippedRosterPath())).Get("ash_wolf");

            Assert.AreEqual(2, RatingFor(wolf, Element.Water, "abyssal_current"), "Water Insight: opposite −1, strong −2");
            Assert.AreEqual(8, RatingFor(wolf, Element.Fire, "inferno"), "Fire Force: same +1, weak +3");
            Assert.AreEqual(5, RatingFor(wolf, Element.Fire, ""), "unevolved Fire: element only");
        }

        private static int RatingFor(EnemyDefinition enemy, Element element, string formId)
        {
            int matchup = FormLibrary.TryGet(formId, out FormLibrary.Form form)
                ? DifficultyScale.Matchup(enemy, element, FormLibrary.StrongAgainst(form.Family), FormLibrary.WeakAgainst(form.Family))
                : DifficultyScale.Matchup(enemy, element, null, null);
            return DifficultyScale.Rating(5, 5, EnemyRank.Standard, matchup);
        }

        private static string ShippedRosterPath([CallerFilePath] string thisFile = "")
            => Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", "StreamingAssets",
                            "Config", "EnemyDefinitions.json");

        [Test]
        public void EveryForm_HasAFamily_FromTheTable()
        {
            Assert.AreEqual(FormLibrary.Family.Force,     FormOf("inferno"));
            Assert.AreEqual(FormLibrary.Family.Force,     FormOf("tidal_wrath"));
            Assert.AreEqual(FormLibrary.Family.Force,     FormOf("seismic"));
            Assert.AreEqual(FormLibrary.Family.Force,     FormOf("tempest"));
            Assert.AreEqual(FormLibrary.Family.Insight,   FormOf("plasma"));
            Assert.AreEqual(FormLibrary.Family.Insight,   FormOf("abyssal_current"));
            Assert.AreEqual(FormLibrary.Family.Insight,   FormOf("whisper"));
            Assert.AreEqual(FormLibrary.Family.Endurance, FormOf("phoenix_flame"));
            Assert.AreEqual(FormLibrary.Family.Endurance, FormOf("mirror_surface"));
            Assert.AreEqual(FormLibrary.Family.Endurance, FormOf("bedrock"));
            Assert.AreEqual(FormLibrary.Family.Wandering, FormOf("verdant_growth"));
            Assert.AreEqual(FormLibrary.Family.Wandering, FormOf("galeform"));
        }

        private static FormLibrary.Family FormOf(string id)
        {
            Assert.IsTrue(FormLibrary.TryGet(id, out FormLibrary.Form form), id);
            return form.Family;
        }
    }
}
