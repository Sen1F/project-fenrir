using Fenrir.Awakening;
using Fenrir.Config;
using NUnit.Framework;
using UnityEngine;

namespace Fenrir.Tests.EditMode
{
    /// <summary>
    /// Slot seed and reroll rules (AWAKENING_SYSTEM.md). Off device these go to PlayerPrefs, so a
    /// slot far from the real ones is used and its keys are removed after each test.
    /// </summary>
    public class ElementSeedServiceTests
    {
        private const int TestSlot = 9001;

        [SetUp]
        public void SetUp() => DeleteKeys();

        [TearDown]
        public void TearDown() => DeleteKeys();

        private static void DeleteKeys()
        {
            PlayerPrefs.DeleteKey(string.Format(GameConfig.KeychainSlotSeedKey, TestSlot));
            PlayerPrefs.DeleteKey(string.Format(GameConfig.KeychainSlotRerollKey, TestSlot));
        }

        [Test]
        public void SlotElement_IsTheSameEveryTime()
        {
            Element first = new ElementSeedService().GetSlotElement(TestSlot);
            for (int i = 0; i < 10; i++)
                Assert.AreEqual(first, new ElementSeedService().GetSlotElement(TestSlot));
        }

        [Test]
        public void Reroll_IsUnspentAtFirst()
        {
            Assert.IsFalse(new ElementSeedService().IsRerollUsed(TestSlot));
        }

        [Test]
        public void Reroll_IsSpentTheMomentItIsRolled_AndSurvivesALostSave()
        {
            var seeds = new ElementSeedService();
            Element seedElement = seeds.GetSlotElement(TestSlot);
            seeds.Reroll(TestSlot, seedElement);

            // A new service with no save behind it stands for a deleted save or a reinstall.
            Assert.IsTrue(new ElementSeedService().IsRerollUsed(TestSlot));
        }

        [Test]
        public void Reroll_DoesNotChangeTheSlotElement()
        {
            var seeds = new ElementSeedService();
            Element seedElement = seeds.GetSlotElement(TestSlot);
            seeds.Reroll(TestSlot, seedElement);

            // Delete and recreate returns the original, pre-reroll element.
            Assert.AreEqual(seedElement, new ElementSeedService().GetSlotElement(TestSlot));
        }

        [Test]
        public void Reroll_NeverReturnsTheCurrentElement()
        {
            var seeds = new ElementSeedService();
            for (int i = 0; i < 50; i++)
                Assert.AreNotEqual(Element.Fire, seeds.Reroll(TestSlot, Element.Fire));
        }
    }
}
