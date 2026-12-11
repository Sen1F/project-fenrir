using System;
using System.IO;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using Fenrir.Config;
using Fenrir.Duel;

namespace Fenrir.Tests.EditMode
{
    public class SpellBookTests
    {
        private static string ShippedFilePath([CallerFilePath] string thisFile = "")
            => Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", "Assets", "StreamingAssets",
                            "Config", "Spells.json");

        private const string Valid =
            "{\"Id\":\"fire_surge\",\"Name\":\"Fire Surge\",\"Element\":\"Fire\",\"UnlockLevel\":1,\"Cost\":50,"
          + "\"Effects\":[{\"Type\":\"Damage\",\"Amount\":2.5}]}";

        private static string Book(params string[] spells) => "{\"Spells\":[" + string.Join(",", spells) + "]}";

        private static FormatException AssertThrows(string json)
            => Assert.Throws<FormatException>(() => SpellBook.Parse(json));

        [Test]
        public void ShippedFile_GivesEachCommonElementThreeSpellsAtLevelsOneThreeFive_AndAnUltimate()
        {
            SpellBook book = SpellBook.Parse(File.ReadAllText(ShippedFilePath()));

            foreach (Element element in new[] { Element.Fire, Element.Water, Element.Earth, Element.Air })
            {
                var spells = book.ForElement(element);
                Assert.AreEqual(3, spells.Count, element.ToString());
                Assert.AreEqual(1, spells[0].UnlockLevel);
                Assert.AreEqual(3, spells[1].UnlockLevel);
                Assert.AreEqual(5, spells[2].UnlockLevel);

                SpellDefinition ultimate = book.UltimateFor(element);
                Assert.IsNotNull(ultimate, element.ToString());
                Assert.IsTrue(ultimate.IsUltimate);
                Assert.AreEqual(GameConfig.EnergyMax, ultimate.Cost, 0.001f);
            }
            Assert.AreEqual(12, book.SpellCount);
        }

        [Test]
        public void ShippedFile_FireSurgeInterruptsThenDamages()
        {
            SpellDefinition surge = SpellBook.Parse(File.ReadAllText(ShippedFilePath())).ForElement(Element.Fire)[0];
            Assert.AreEqual("Fire Surge", surge.Name);
            Assert.AreEqual(50f, surge.Cost, 0.001f);
            Assert.AreEqual(SpellEffectType.Interrupt, surge.Effects[0].Type);
            Assert.IsFalse(surge.Effects[0].AffectsBoss);
            Assert.AreEqual(SpellEffectType.Damage, surge.Effects[1].Type);
            Assert.AreEqual(2.5f, surge.Effects[1].Amount, 0.001f);
        }

        [Test]
        public void ValidEntry_Loads()
            => Assert.AreEqual(1, SpellBook.Parse(Book(Valid)).SpellCount);

        [Test]
        public void UnknownEffect_Throws_NamingIt()
        {
            FormatException ex = AssertThrows(Book(Valid.Replace("\"Damage\"", "\"Smite\"")));
            Assert.IsTrue(ex.Message.Contains("Smite") && ex.Message.Contains("fire_surge"), ex.Message);
        }

        [Test]
        public void NumericEffectName_Throws()
            => AssertThrows(Book(Valid.Replace("\"Damage\"", "\"3\"")));

        [Test]
        public void MissingCost_Throws()
            => AssertThrows(Book(Valid.Replace("\"Cost\":50,", "")));

        [TestCase("0")]
        [TestCase("150")]
        public void CostOutOfRange_Throws(string cost)
            => AssertThrows(Book(Valid.Replace("\"Cost\":50", "\"Cost\":" + cost)));

        [Test]
        public void NoEffects_Throws()
            => AssertThrows(Book(Valid.Replace("{\"Type\":\"Damage\",\"Amount\":2.5}", "")));

        [Test]
        public void EffectWithoutItsNumber_Throws()
            => AssertThrows(Book(Valid.Replace(",\"Amount\":2.5", "")));

        [Test]
        public void EffectNumberAsText_Throws()
            => AssertThrows(Book(Valid.Replace("\"Amount\":2.5", "\"Amount\":\"2.5\"")));

        [Test]
        public void HasteOfAHundredPercent_Throws()
            => AssertThrows(Book(Valid.Replace("{\"Type\":\"Damage\",\"Amount\":2.5}",
                                               "{\"Type\":\"Haste\",\"Amount\":1,\"Seconds\":5}")));

        [Test]
        public void ShieldWithoutHits_Throws()
            => AssertThrows(Book(Valid.Replace("{\"Type\":\"Damage\",\"Amount\":2.5}",
                                               "{\"Type\":\"Shield\",\"Amount\":0.7}")));

        [Test]
        public void DuplicateId_Throws()
            => AssertThrows(Book(Valid, Valid.Replace("\"UnlockLevel\":1", "\"UnlockLevel\":3")));

        [Test]
        public void TwoSpellsOfOneElementAtTheSameLevel_Throw()
            => AssertThrows(Book(Valid, Valid.Replace("fire_surge", "fire_two")));

        [Test]
        public void UnknownElement_Throws()
            => AssertThrows(Book(Valid.Replace("\"Fire\"", "\"Plasma\"")));

        [Test]
        public void NoneElement_Throws()
            => AssertThrows(Book(Valid.Replace("\"Fire\"", "\"None\"")));

        [Test]
        public void SecondUltimateForAnElement_Throws()
        {
            string ultimate = "{\"Id\":\"u1\",\"Name\":\"U\",\"Element\":\"Fire\",\"Cost\":100,"
                            + "\"Effects\":[{\"Type\":\"Stun\",\"Seconds\":1.5}]}";
            AssertThrows("{\"Ultimates\":[" + ultimate + "," + ultimate.Replace("u1", "u2") + "]}");
        }

        [Test]
        public void RootNotAnObject_Throws()
            => AssertThrows("[]");
    }
}
