using Fenrir.Stage;
using NUnit.Framework;
using UnityEngine;

namespace Fenrir.Tests.EditMode
{
    [TestFixture]
    public class BladeLineTests
    {
        private const float Near = 0.001f;
        private static readonly Oval Guard = new Oval(new Vector2(-0.1f, -0.6f), new Vector2(0.5f, 0.4f));

        private static BladeLine Flat(float ax, float ay, float bx, float by) => new BladeLine(new Vector3(ax * 2f, ay * 2f, 2f), new Vector3(bx, by, 1f));

        [Test]
        public void APlace_IsSeenByHowFarAsideItIsForEachMetreAhead()
        {
            BladeLine blade = new BladeLine(new Vector3(0.2f, -0.2f, 2f), new Vector3(0.2f, -0.2f, 1f));
            Assert.AreEqual(0.1f, blade.Hilt.x, Near);
            Assert.AreEqual(0.2f, blade.Point.x, Near);
        }

        [Test]
        public void ABladeThatReachesPastTheEye_EndsBeforeIt()
        {
            BladeLine blade = new BladeLine(new Vector3(0f, -0.1f, 2f), new Vector3(0.01f, -0.1f, -1f));
            Assert.IsTrue(blade.Seen);
            Assert.Less(blade.Point.y, blade.Hilt.y);
        }

        [Test]
        public void WhatLeavesThePicture_IsCutOff()
        {
            BladeLine blade = Flat(0f, 0f, 0f, -2f);
            Assert.IsTrue(blade.Seen);
            Assert.Greater(blade.Point.y, -0.47f);
            Assert.IsFalse(Flat(0f, -1f, 0.5f, -2f).Seen);
        }

        [Test]
        public void ABladeAcrossTheEdge_MeetsItAtTheCrossingNearestItsPoint()
        {
            Vector2 at = Flat(0f, 0f, 0f, -0.4f).Meets(Guard);
            Assert.AreEqual(1f, Oval.Far(Guard.Within(at)), Near);
            Assert.AreEqual(0f, at.x, Near);
            // In on one side and out on the other: the far side is the one it cuts.
            Assert.Greater(Flat(-0.6f, -0.3f, 0.4f, -0.3f).Meets(Guard).x, 0f);
        }

        [Test]
        public void ABladeThatPassesBy_MeetsItWhereItComesNearest()
        {
            BladeLine blade = Flat(-0.5f, -0.1f, 0.5f, -0.1f);
            Assert.Greater(blade.Outside(Guard), 0f);
            Assert.AreEqual(-0.1f, blade.Meets(Guard).x, Near);
        }

        [Test]
        public void ABladeWhollyInside_MeetsItWhereItLeavesThePicture()
        {
            BladeLine blade = Flat(-0.1f, -0.35f, 0.1f, -1f);
            Assert.Less(blade.Outside(Guard), 0f);
            Assert.AreEqual(blade.Point.y, blade.Meets(Guard).y, Near);
        }

        [Test]
        public void TheNearestPlaceOnABlade_IsNeverPastItsEnds()
        {
            BladeLine blade = Flat(0f, 0f, 0.3f, 0f);
            Assert.AreEqual(0.3f, blade.NearestTo(new Vector2(0.6f, 0.2f)).x, Near);
            Assert.AreEqual(0.1f, blade.NearestTo(new Vector2(0.1f, 0.2f)).x, Near);
        }
    }
}
