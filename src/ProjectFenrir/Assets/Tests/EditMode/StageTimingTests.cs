using System;
using System.Collections.Generic;
using System.Linq;
using Fenrir.Stage;
using NUnit.Framework;

namespace Fenrir.Tests.EditMode
{
    [TestFixture]
    public class StageTimingTests
    {
        private const float Contact = 0.8f;

        [TestCase(0.20f)]
        [TestCase(0.45f)]
        [TestCase(0.80f)]
        [TestCase(1.20f)]
        [TestCase(3.00f)]
        public void ABlow_ReachesItsContactExactlyWhenItIsDue(float untilContact)
        {
            BlowPacing pacing = BlowPacing.Fit(Contact, untilContact);
            Assert.AreEqual(Contact, pacing.At(untilContact), 0.0001f);
        }

        [TestCase(0.20f, 2.6f)]
        [TestCase(0.35f, 2.6f)]
        [TestCase(0.60f, 2.2f)]
        [TestCase(1.00f, 1.6f)]
        [TestCase(3.00f, 1.5f)]
        public void ABlow_MovesForwardWithoutAJump(float untilContact, float fastest)
        {
            BlowPacing pacing = BlowPacing.Fit(Contact, untilContact);
            const float step = 0.005f;
            float before = pacing.At(0f);
            for (float t = step; t < untilContact + 0.5f; t += step)
            {
                float now = pacing.At(t);
                Assert.GreaterOrEqual(now, before - 0.0001f, $"it runs backwards at {t}");
                Assert.LessOrEqual((now - before) / step, fastest * 1.45f, $"it jumps at {t}");
                before = now;
            }
        }

        [TestCase(0.60f)]
        [TestCase(1.00f)]
        [TestCase(1.60f)]
        public void TheSwing_KeepsNearlyItsOwnSpeed(float untilContact)
        {
            BlowPacing pacing = BlowPacing.Fit(Contact, untilContact);
            Assert.GreaterOrEqual(pacing.SwingRate, 0.9f);
            Assert.LessOrEqual(pacing.SwingRate, 1.5f);
            Assert.AreEqual(Contact - 0.1f * pacing.SwingRate, pacing.At(untilContact - 0.1f), 0.001f);
        }

        [Test]
        public void ALink_NeedsAContactOfItsOwn()
        {
            Assert.AreEqual("left_to_right", ActorClips.Link(Blow.Left, Blow.Right));
            Dictionary<string, ClipTiming> timings = ClipTiming.Parse(@"{ ""left_to_right"": { ""length"": 1.4, ""contact"": 0.6 } }");
            Assert.AreEqual(0.6f, timings["left_to_right"].Contact, 0.0001f);
            Assert.Throws<FormatException>(() => ClipTiming.Parse(@"{ ""left_to_right"": { ""length"": 1.4 } }"));
        }

        [Test]
        public void ASlowBlow_IsDrawnAtItsOwnSpeedAndHangsGathered()
        {
            BlowPacing pacing = BlowPacing.Fit(Contact, 2f);
            Assert.Greater(pacing.Hold, 0.8f);
            Assert.IsFalse(pacing.Gathered(0.3f));
            Assert.IsTrue(pacing.Gathered(1.2f));
            Assert.Less(pacing.At(1.5f) - pacing.At(1.0f), 0.05f, "it should hang there");
            Assert.Greater(pacing.At(1.0f), Contact * 0.5f, "drawn back, not standing at ease");
        }

        [Test]
        public void ABlow_CanBeLeftForTheNextOnceItsSwingIsSpent()
        {
            Dictionary<string, ClipTiming> timings = ClipTiming.Parse(
                @"{ ""blow_left"": { ""length"": 2, ""contact"": 0.8, ""chain"": 1.1 }, ""blow_low"": { ""length"": 2, ""contact"": 0.8 }, ""stalk_left"": { ""length"": 1.4, ""speed"": 0.55 } }");
            Assert.AreEqual(1.1f, timings["blow_left"].Chain, 0.0001f);
            Assert.Greater(timings["blow_low"].Chain, 0.8f);
            Assert.AreEqual(0.55f, timings["stalk_left"].Speed, 0.0001f);
            Assert.Throws<FormatException>(() => ClipTiming.Parse(@"{ ""blow_left"": { ""length"": 2, ""contact"": 0.8, ""chain"": 0.5 } }"));
        }

        [Test]
        public void OtherTakes_AreNamedByALetter()
        {
            List<string> takes = ActorClips.Takes("blow_left").ToList();
            Assert.AreEqual("blow_left", takes[0]);
            Assert.AreEqual("blow_left_b", takes[1]);
        }

        [Test]
        public void ABlowDueAtOnce_StartsAtItsContact()
            => Assert.AreEqual(Contact, BlowPacing.Fit(Contact, 0f).At(0f));

        [TestCase(@"{ ""clips"": { ""blow_left"": { ""length"": 1.5, ""contact"": 0.7 }, ""idle"": { ""length"": 2 } } }")]
        [TestCase(@"{ ""blow_left"": { ""length"": 1.5, ""contact"": 0.7 }, ""idle"": { ""length"": 2 } }")]
        public void Timings_AreReadWithOrWithoutTheOuterName(string json)
        {
            Dictionary<string, ClipTiming> timings = ClipTiming.Parse(json);
            Assert.AreEqual(0.7f, timings["blow_left"].Contact, 0.0001f);
            Assert.AreEqual(0f, timings["idle"].Contact);
        }

        [TestCase(@"{ ""blow_left"": { ""length"": 1.5 } }")]
        [TestCase(@"{ ""blow_left"": { ""length"": 1.5, ""contact"": 1.6 } }")]
        [TestCase(@"{ ""idle"": { ""length"": 0 } }")]
        public void ABlowWithoutAContactInsideIt_IsRefused(string json)
            => Assert.Throws<FormatException>(() => ClipTiming.Parse(json));

        [Test]
        public void EveryBlowSlashAndParry_HasAClipInTheSet()
        {
            foreach (Blow blow in Enum.GetValues(typeof(Blow)))
            {
                Assert.IsTrue(ActorClips.All.Contains(ActorClips.For(blow)));
                Assert.IsTrue(ActorClips.All.Contains(ActorClips.Aside(blow)));
            }
            foreach (Slash slash in Enum.GetValues(typeof(Slash))) Assert.IsTrue(ActorClips.All.Contains(ActorClips.For(slash)));
            Assert.AreEqual(ActorClips.All.Length, ActorClips.All.Distinct().Count());
        }

        // ── The written exchange ──────────────────────────────────────────────

        [Test]
        public void TheDemo_EndsEveryBlowOnTheInstantItGave()
        {
            var stage = new Listener();
            DemoDuel demo = DemoDuel.Written();
            const float frame = 1f / 60f;
            for (float t = 0f; !demo.Done && t < 60f; t += frame)
            {
                stage.Clock += frame;
                demo.Tick(stage, frame);
            }

            Assert.IsTrue(demo.Done);
            Assert.Greater(stage.Blows, 8);
            Assert.AreEqual(0, stage.Open, "every blow should have ended");
            Assert.LessOrEqual(stage.Worst, frame + 0.0001f);
            Assert.AreEqual(6, stage.Kinds.Count, "every kind of blow should be shown");
            Assert.IsTrue(stage.Died);
        }

        private sealed class Listener : IDuelStage
        {
            public float Clock, Worst;
            public int Blows, Open;
            public bool Died;
            public readonly HashSet<Blow> Kinds = new();
            private float _due;

            private void End()
            {
                Open--;
                Worst = Math.Max(Worst, Math.Abs(Clock - _due));
            }

            public float Advance(float seconds) => seconds;
            public void BlowStarted(Blow blow, float untilContact, bool canBeGuarded)
            {
                Blows++;
                Open++;
                Kinds.Add(blow);
                _due = Clock + untilContact;
            }
            public void BlowEnded(BlowEnd end) => End();
            public void KnockedAside(Blow blow) => End();
            public void Approaches() { }
            public void Taunts() { }
            public void GuardWorn(Fighter whose, float left) { }
            public void GuardBroken(Fighter whose) { }
            public void Opened(float seconds) { }
            public void OpeningClosed() { }
            public void PlayerSteps(Step step, float seconds) { }
            public void PlayerGuards(bool up) { }
            public void SlashLanded(Slash slash, bool heavy) { }
            public void SlashMissed(Slash slash) { }
            public void Finisher(Slash slash) { }
            public void EnemyDies() => Died = true;
            public void PlayerDies() { }
        }
    }
}
