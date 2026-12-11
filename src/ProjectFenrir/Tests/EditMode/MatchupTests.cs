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
        public void EachFamily_IsMinusTwoAgainstItsStrongTag_AndPlusTwoAgainstItsWeakTag(
            FormLibrary.Family family, EnemyTag strong, EnemyTag weak)
        {
            // Earth against Water is neither same nor opposite, so only the form term counts.
            Assert.AreEqual(-2, Matchup(Enemy(Element.Earth, strong), Element.Water, family));
            Assert.AreEqual(2, Matchup(Enemy(Element.Earth, weak), Element.Water, family));
        }

        [Test]
        public void FormTerm_WeakAgainstBothTags_IsPlusThree()
        {
            var weak = new[] { EnemyTag.Brute, EnemyTag.Armoured };
            Assert.AreEqual(3, DifficultyScale.FormTerm(weak, null, weak));
            Assert.AreEqual(2, DifficultyScale.FormTerm(new[] { EnemyTag.Brute, EnemyTag.Swift }, null, weak));
        }

        [Test]
        public void FormTerm_StrongAndWeakTogether_Cancel()
            => Assert.AreEqual(0, DifficultyScale.FormTerm(new[] { EnemyTag.Swift, EnemyTag.Ranged },
                                                           new[] { EnemyTag.Swift }, new[] { EnemyTag.Ranged }));

        [Test]
        public void Matchup_IsKeptBetweenMinusTwoAndPlusFour()
        {
            var tags = new[] { EnemyTag.Brute, EnemyTag.Armoured };
            Assert.AreEqual(GameConfig.MatchupMin,
                DifficultyScale.Matchup(Enemy(Element.Fire, EnemyTag.Swift), Element.Water, new[] { EnemyTag.Swift }, null));
            Assert.AreEqual(GameConfig.MatchupMax,
                DifficultyScale.Matchup(Enemy(Element.Fire, tags), Element.Fire, null, tags));
        }

        [Test]
        public void UnevolvedCharacter_GetsNoFormTerm()
        {
            Assert.AreEqual(1, Matchup(Enemy(Element.Fire, EnemyTag.Swift), Element.Fire, null));
            Assert.AreEqual(-1, Matchup(Enemy(Element.Fire, EnemyTag.Brute, EnemyTag.Armoured), Element.Water, null));
        }

        [Test]
        public void SameLevelStandardEnemy_RunsFromExactlyTwoToExactlyEight()
        {
            int low = DifficultyScale.Matchup(Enemy(Element.Fire, EnemyTag.Swift), Element.Water,
                                              FormLibrary.StrongAgainst(FormLibrary.Family.Insight),
                                              FormLibrary.WeakAgainst(FormLibrary.Family.Insight));
            Assert.AreEqual(2, DifficultyScale.Rating(5, 5, EnemyRank.Standard, low), "Water Insight against the Ash Wolf");

            var tags = new[] { EnemyTag.Brute, EnemyTag.Armoured };
            int high = DifficultyScale.Matchup(Enemy(Element.Fire, tags), Element.Fire, null, tags);
            Assert.AreEqual(8, DifficultyScale.Rating(5, 5, EnemyRank.Standard, high));
        }

        [Test]
        public void ShippedFamilies_TopOutAtSeven_BecauseNoFamilyIsWeakAgainstTwoTags()
        {
            // Documents the data as written: the +3 row needs a family weak against both of an
            // enemy's tags, and every family has one weak tag.
            var roster = new[]
            {
                Enemy(Element.Fire, EnemyTag.Swift), Enemy(Element.Fire, EnemyTag.Swift, EnemyTag.Ranged),
                Enemy(Element.Fire, EnemyTag.Brute), Enemy(Element.Fire, EnemyTag.Brute, EnemyTag.Armoured),
            };
            int best = int.MinValue;
            foreach (FormLibrary.Family family in System.Enum.GetValues(typeof(FormLibrary.Family)))
                foreach (EnemyDefinition enemy in roster)
                    best = System.Math.Max(best, Matchup(enemy, Element.Fire, family));
            Assert.AreEqual(3, best);
        }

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
