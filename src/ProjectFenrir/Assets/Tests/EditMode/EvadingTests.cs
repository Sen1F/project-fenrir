using NUnit.Framework;
using Fenrir.Stage;
using UnityEngine;

namespace Fenrir.Tests.EditMode
{
    /// <summary>The course of the view in an evasion, in frames of a sixtieth of a second.</summary>
    public class EvadingTests
    {
        private const float Frame = 1f / 60f, Depth = 0.74f;
        private static readonly Vector3 Duck = Vector3.down * Depth;

        private static float After(ref Evading body, int frames)
        {
            for (int i = 0; i < frames; i++) body.Advance(Frame);
            return -body.Value.y;
        }

        [Test]
        public void ItMovesAtOnce_AndIsAThirdOfTheWayDownInThreeFrames()
        {
            var body = new Evading();
            body.Begin(Duck, 1f);
            Assert.Greater(After(ref body, 1), 0.02f);
            Assert.AreEqual(Depth / 3f, After(ref body, 2), 0.05f);
        }

        [Test]
        public void ItGoesTooDeepByThreeCentimetres_AndIsCaughtThere()
        {
            var body = new Evading();
            body.Begin(Duck, 1f);
            Assert.AreEqual(Depth + 0.031f, After(ref body, 8), 0.004f);
            Assert.AreEqual(Depth, After(ref body, 8), 0.002f);
            Assert.AreEqual(Depth, After(ref body, 20), 0.002f);
        }

        [Test]
        public void ToldToRiseTooSoon_ItGoesDownFirst_AndRisesMoreSlowlyThanItFell()
        {
            var body = new Evading();
            body.Begin(Duck, 1f);
            After(ref body, 4);
            body.Rise();
            Assert.Greater(After(ref body, 5), Depth * 0.95f);
            Assert.Greater(After(ref body, 9), 0.1f);
            Assert.AreEqual(0f, After(ref body, 7), 0.001f);
        }

        [Test]
        public void ASecondEvasionBeginsWhereTheFirstHasGotTo()
        {
            var body = new Evading();
            body.Begin(Duck, 1f);
            float deep = After(ref body, 12);
            body.Begin(Vector3.right, 1f);
            Assert.AreEqual(deep, -body.Value.y, 0.001f);
        }
    }
}
