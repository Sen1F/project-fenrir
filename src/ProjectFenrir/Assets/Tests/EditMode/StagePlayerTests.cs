using System;
using System.Collections.Generic;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Stage;
using Hand = Fenrir.Casting.Hand;
using NUnit.Framework;

namespace Fenrir.Tests.EditMode
{
    /// <summary>The scripted player's parts by themselves: chance, keys, fingers, books and verdict.</summary>
    [TestFixture]
    public class StagePlayerTests
    {
        private const float Frame = 1f / 60f;

        // ── Chance ────────────────────────────────────────────────────────────

        [Test]
        public void Dice_RepeatForASeed_AndDifferForAnother()
        {
            var a = new PlayDice(7, 1, 2);
            var b = new PlayDice(7, 1, 2);
            float first = a.Share();
            Assert.AreEqual(first, b.Share(), 0f);
            Assert.AreNotEqual(first, new PlayDice(8, 1, 2).Share());
            Assert.AreNotEqual(first, new PlayDice(7, 2, 2).Share());
            Assert.AreNotEqual(first, new PlayDice(7, 1, 3).Share());
        }

        [Test]
        public void Dice_StayInRange()
        {
            float sum = 0f;
            for (int i = 0; i < 2000; i++)
            {
                var dice = new PlayDice(1, 0, i);
                float around = dice.Around(0.24f, 0.03f);
                Assert.GreaterOrEqual(around, 0.1799f);
                Assert.LessOrEqual(around, 0.3001f);
                Assert.Less(dice.Below(5), 5);
                sum += around;
            }
            Assert.AreEqual(0.24f, sum / 2000f, 0.003f);
        }

        // ── Keys ──────────────────────────────────────────────────────────────

        [Test]
        public void EveryMove_HasARow_AndCanBeGivenInBothRigs()
        {
            foreach (PlayMove move in Enum.GetValues(typeof(PlayMove)))
            {
                PlayRow row = StagePlayerMoves.Of(move);
                foreach (Hand hand in row.ByHand ? new[] { Hand.Left, Hand.Right } : new[] { Hand.Both })
                    foreach (PlayRig rig in Enum.GetValues(typeof(PlayRig)))
                        Assert.IsTrue(Array.Exists(row.Ways, way => way.Fits(rig, hand)), $"{move} {hand} {rig}");
            }
        }

        private static (StagePlayerFingers fingers, StagePlayerLedger ledger) Hands(PlayRig rig)
        {
            var ledger = new StagePlayerLedger();
            var fingers = new StagePlayerFingers(rig, ledger, (move, hand, any) => true, move => 0f);
            fingers.Rest(0.8f, 0.5f, atOnce: true);
            return (fingers, ledger);
        }

        [Test]
        public void ATrackpad_NeverUsesTheRightButton()
        {
            foreach (PlayMove move in Enum.GetValues(typeof(PlayMove)))
                foreach (Hand hand in new[] { Hand.Left, Hand.Right })
                    for (int turn = 0; turn < 3; turn++)
                    {
                        StagePlayerFingers fingers = Hands(PlayRig.Trackpad).fingers;
                        Assert.IsNotNull(fingers.Do(new PlayOrder(move, hand, 0.3f), 0f));
                        for (int i = 0; i < 30; i++)
                        {
                            fingers.Step(i * Frame, Frame);
                            Assert.IsFalse(fingers.Down.Contains(PlayGesture.MouseRight), $"{move} {hand}");
                        }
                    }
        }

        // ── Fingers ───────────────────────────────────────────────────────────

        [Test]
        public void AFlick_MovesPastTheThresholdWhileDown_AndComesBackWithTheButtonUp()
        {
            StagePlayerFingers fingers = Hands(PlayRig.Mouse).fingers;
            fingers.Do(new PlayOrder(PlayMove.FlickLeft, Hand.Right), 0f);
            float most = 0f;
            for (int i = 0; i < 60; i++)
            {
                float before = fingers.X;
                fingers.Step(i * Frame, Frame);
                if (fingers.Down.Contains(PlayGesture.MouseRight)) most = Math.Max(most, 0.8f - fingers.X);
                else if (i > 0) Assert.GreaterOrEqual(fingers.X, before);
            }
            Assert.Greater(most, GameConfig.FlickScreenFraction);
            Assert.IsTrue(fingers.AtRest);
            Assert.AreEqual(0, fingers.Down.Count);
        }

        [Test]
        public void TwoHands_GoDownAsFarApartAsAsked()
        {
            StagePlayerFingers fingers = Hands(PlayRig.Mouse).fingers;
            fingers.Do(new PlayOrder(PlayMove.Great, Hand.Both, new PlayTiming { Hold = 0.5f, Apart = 0.08f }), 0f);
            int first = -1, both = -1;
            for (int i = 0; i < 20; i++)
            {
                fingers.Step(i * Frame, Frame);
                if (first < 0 && fingers.Down.Count == 1) first = i;
                if (both < 0 && fingers.Down.Count == 2) both = i;
            }
            Assert.AreEqual(0, first);
            Assert.AreEqual(5, both);
        }

        [Test]
        public void ABusyFinger_DoesNothingElse()
        {
            StagePlayerFingers fingers = Hands(PlayRig.Mouse).fingers;
            Assert.IsNotNull(fingers.Do(new PlayOrder(PlayMove.Hold, Hand.Right, 1f), 0f));
            Assert.IsNull(fingers.Do(new PlayOrder(PlayMove.Tap, Hand.Right), 0.1f));
            Assert.IsNotNull(fingers.Do(new PlayOrder(PlayMove.Tap, Hand.Left), 0.1f));
        }

        // ── The ledger ────────────────────────────────────────────────────────

        private static DuelEvent Bolt(Hand hand)
            => new(DuelEventType.CastReleased, 0, hand == Hand.Left ? StrikeSide.Left : StrikeSide.Right, detail: (int)CastShape.Bolt, count: (int)CastWay.None);

        private static PlayFate FateOf(bool free, Action<StagePlayerLedger> then)
        {
            var ledger = new StagePlayerLedger();
            PlayInput input = ledger.Begin(PlayMove.Tap, Hand.Left, false, 0f, free);
            ledger.Count(input, 0f);
            then?.Invoke(ledger);
            for (int i = 1; i < 80; i++) ledger.Look(i * Frame, (move, hand, any) => free);
            return input.Fate;
        }

        [Test]
        public void TheLedger_TellsWhatBecameOfAnInput()
        {
            Assert.AreEqual(PlayFate.Done,        FateOf(true,  l => l.Hear(Bolt(Hand.Left), Frame)));
            Assert.AreEqual(PlayFate.Kept,        FateOf(false, l => l.Hear(Bolt(Hand.Left), 0.2f)));
            Assert.AreEqual(PlayFate.Lost,        FateOf(true,  null));
            Assert.AreEqual(PlayFate.Lost,        FateOf(true,  l => l.Hear(Bolt(Hand.Right), Frame)));
            Assert.AreEqual(PlayFate.Refused,     FateOf(false, null));
            Assert.AreEqual(PlayFate.Interrupted, FateOf(true,  l => l.Hear(new DuelEvent(DuelEventType.StrikeHitPlayer, 0), Frame)));
            Assert.AreEqual(PlayFate.Replaced,    FateOf(false, l => l.Count(l.Begin(PlayMove.FlickUp, Hand.Left, false, 0.05f, false), 0.05f)));
        }

        [Test]
        public void ASecondAnswer_AndOneNobodyAskedFor_AreDoubled()
        {
            var ledger = new StagePlayerLedger();
            ledger.Count(ledger.Begin(PlayMove.Tap, Hand.Left, false, 0f, true), 0f);
            ledger.Hear(Bolt(Hand.Left), 0.02f);
            Assert.AreEqual(0, ledger.Repeated);
            ledger.Hear(Bolt(Hand.Left), 0.10f);
            ledger.Hear(Bolt(Hand.Right), 0.12f);
            Assert.AreEqual(2, ledger.Repeated);
            Assert.AreEqual(1, ledger.Unasked.Count);
            Assert.AreEqual(20.0, ledger.Lateness().Average, 0.01);
        }

        [Test]
        public void AnAnswer_IsNotCreditedToAPressThatWasTurnedDown()
        {
            var ledger = new StagePlayerLedger();
            PlayInput refused = ledger.Begin(PlayMove.Draw, Hand.Both, false, 0f, false);
            ledger.Count(refused, 0f);
            PlayInput done = ledger.Begin(PlayMove.Draw, Hand.Both, false, 0.5f, true);
            ledger.Count(done, 0.5f);
            ledger.Hear(new DuelEvent(DuelEventType.ChannelStarted, 0), 0.52f);
            Assert.AreEqual(PlayFate.Done, done.Fate);
            Assert.AreEqual(PlayFate.Waiting, refused.Fate);
        }

        [Test]
        public void AnAnswer_IsCreditedToTheWishThatWasKept_NotToOneItReplaced()
        {
            static DuelEvent Ducked() => new(DuelEventType.PlayerDodged, side: StrikeSide.Center, detail: (int)Evasion.Duck);
            var ledger = new StagePlayerLedger();
            PlayInput Give(PlayMove move, float now, bool free)
            {
                PlayInput input = ledger.Begin(move, Hand.Right, false, now, free);
                ledger.Count(input, now);
                return input;
            }
            PlayInput replaced = Give(PlayMove.Duck, 0f, false);
            Give(PlayMove.FlickDown, 0.17f, false);
            PlayInput done = Give(PlayMove.Duck, 0.48f, true);
            ledger.Hear(Ducked(), 0.50f);
            Assert.AreEqual(PlayFate.Done, done.Fate);
            Assert.AreEqual(PlayFate.Waiting, replaced.Fate);
            Give(PlayMove.Duck, 0.88f, false);
            ledger.Hear(Ducked(), 1.15f);
            Assert.AreEqual(20.0, ledger.Lateness().Longest, 0.01);
        }

        [Test]
        public void ADelayOfTheGames_IsStillFound()
        {
            var ledger = new StagePlayerLedger();
            ledger.Count(ledger.Begin(PlayMove.Duck, Hand.Right, false, 0f, true), 0f);
            ledger.Hear(new DuelEvent(DuelEventType.PlayerDodged, side: StrikeSide.Center, detail: (int)Evasion.Duck), 0.6f);
            Assert.AreEqual(600.0, ledger.Lateness().Longest, 0.01);
        }

        [TestCase(PlayMove.Hold)]
        [TestCase(PlayMove.Great)]
        public void AHoldLetGoEarly_IsATap(PlayMove move)
        {
            (StagePlayerFingers fingers, StagePlayerLedger ledger) = Hands(PlayRig.Mouse);
            fingers.Do(new PlayOrder(move, Hand.Right, 0.1f), 0f);
            for (int i = 0; i < 12; i++) fingers.Step(i * Frame, Frame);
            if (move == PlayMove.Great) ledger.Hear(Bolt(Hand.Left), 0.2f);
            ledger.Hear(Bolt(Hand.Right), 0.2f);
            Assert.AreEqual(0, ledger.Repeated);
            Assert.AreEqual(1, ledger.CountOf(i => i.Move == PlayMove.Tap && i.Answered));
        }

        // A press on a busy hand is timed by the game from when that hand is free; on a free one it has no excuse.
        [TestCase(false, 0)]
        [TestCase(true, 1)]
        public void ALongHoldReadAsATap_IsAFault_OnlyIfTheHandWasFree(bool free, int faults)
        {
            var ledger = new StagePlayerLedger();
            ledger.Count(ledger.Begin(PlayMove.Hold, Hand.Right, false, 0f, free), 0.22f);
            ledger.Hear(Bolt(Hand.Right), 0.5f);
            Assert.AreEqual(faults, ledger.Repeated);
        }

        [Test]
        public void ThePointer_StaysPut_InTheFrameAButtonComesUp()
        {
            StagePlayerFingers fingers = Hands(PlayRig.Mouse).fingers;
            fingers.Rest(0.5f, 0.5f, atOnce: true);
            fingers.Do(new PlayOrder(PlayMove.Tap, Hand.Right), 0f);
            fingers.Rest(0.9f, 0.9f);
            int i = 0;
            do fingers.Step(i * Frame, Frame); while (fingers.Down.Count > 0 && ++i < 60);
            Assert.AreEqual(0.5f, fingers.X, 1e-4f);
            fingers.Step(++i * Frame, Frame);
            Assert.IsTrue(fingers.X > 0.5f);
        }

        // ── Contact ───────────────────────────────────────────────────────────

        [Test]
        public void ABladeThatArrivesLate_IsMeasured()
        {
            var contacts = new StagePlayerContacts();
            // The clip's contact is at 0.5 and it plays at the fight's own speed, 0.1 behind it.
            for (int i = 0; i <= 30; i++) contacts.Watch("cut", Math.Max(0f, i * Frame - 0.1f), 0.5f, i * Frame);
            contacts.Landed(0.5f);
            Assert.AreEqual(100.0, contacts.Gaps.Longest, 1.0);
            contacts.Watch("idle", 0f, 0f, 0.6f);
            contacts.Landed(0.6f);
            Assert.AreEqual(1, contacts.Unseen);
        }

        [Test]
        public void AThrowThatEndsTheFight_IsWaitedFor()
        {
            var contacts = new StagePlayerContacts();
            contacts.ThrowLanded(4.49f);
            Assert.IsTrue(contacts.ThrowDue);
            contacts.ThrowArrived(4.50f);
            Assert.IsFalse(contacts.ThrowDue);
            contacts.Close();
            Assert.AreEqual(1, contacts.Thrown);
            Assert.AreEqual(0, contacts.NeverCame);
        }

        [Test]
        public void AThrow_IsJudgedByItsArrival()
        {
            var contacts = new StagePlayerContacts();
            contacts.ThrowArrived(1.00f);
            contacts.ThrowLanded(1.02f);
            Assert.AreEqual(20.0, contacts.Gaps.Longest, 0.5);
            // Late on screen: found all the same.
            contacts.ThrowLanded(3.0f);
            contacts.Watch("guard", 0f, 0f, 3.1f);
            contacts.ThrowArrived(3.2f);
            Assert.AreEqual(200.0, contacts.Gaps.Longest, 0.5);
            Assert.AreEqual(2, contacts.Thrown);
            // One that was broken off in the air is nobody's fault; one that lands unseen is.
            contacts.ThrowArrived(5f);
            contacts.Watch("guard", 0f, 0f, 6.5f);
            contacts.ThrowLanded(7f);
            contacts.Watch("guard", 0f, 0f, 8.5f);
            Assert.AreEqual(1, contacts.NeverCame);
            contacts.ThrowLanded(9f);
            contacts.Close();
            Assert.AreEqual(2, contacts.NeverCame);
            Assert.AreEqual(2, contacts.Gaps.Count);
        }

        // ── The way in and the brief ──────────────────────────────────────────

        [Test]
        public void TheCommandLine_IsRead()
        {
            Assert.IsNull(PlayRequest.Read(new[] { "game" }));
            PlayRequest request = PlayRequest.Read(new[] { "game", "-stagePlayer", "/x", "-stagePlayerStyle", "poor", "-stagePlayerHands", "trackpad", "-stagePlayerSeed", "9", "-stagePlayerSeconds", "80" });
            Assert.AreEqual("/x", request.Folder);
            Assert.IsTrue(ReferenceEquals(PlayStyle.Poor, request.Style));
            Assert.AreEqual(PlayRig.Trackpad, request.Rig);
            Assert.AreEqual(9, request.Seed);
            Assert.AreEqual(80f, request.Seconds, 0f);
            Assert.AreEqual("", request.Trouble);
            Assert.AreNotEqual("", PlayRequest.Read(new[] { "game", "-stagePlayer", "/x", "-stagePlayerStyle", "nobody" }).Trouble);
            Assert.IsTrue(PlayRequest.Read(new[] { "game", "-watchDuel" }).Style.ForShow);
        }

        [Test]
        public void TheRoute_GoesOnwardOnly()
        {
            Assert.GreaterOrEqual(StagePlayerRoute.Rank("Stage", ""), 0);
            Assert.GreaterOrEqual(StagePlayerRoute.Rank("", "Again"), 0);
            foreach (string no in new[] { "Leave", "Another element", "Begin a run", "Settings", "" }) Assert.Less(StagePlayerRoute.Rank(no, no), 0);
        }

        [Test]
        public void TheBrief_CatchesWhatTheOwnerRuledOut()
        {
            var good = new StagePlayerBrief();
            good.Fight(Element.Fire, casts: true);
            good.Quality("mac", "mac");
            good.Hands(new[] { "FireHands/Arms/LeftHand", "FireHands/ConjuredSword/Blade" });
            good.Close(fought: true);
            Assert.AreEqual(0, good.Broken.Count, string.Join(" ", good.Broken));

            var bad = new StagePlayerBrief();
            bad.ElementAsked();
            bad.Fight(Element.Water, casts: false);
            bad.Quality("phone", "mac");
            bad.Hands(new[] { "PlayerHands/Sword/Blade" });
            bad.Hands(new[] { "PlayerHands/Sword/Blade" });
            bad.Close(fought: true);
            Assert.AreEqual(5, bad.Broken.Count);

            var empty = new StagePlayerBrief();
            empty.Hands(new string[0]);
            empty.Close(fought: true);
            Assert.AreEqual(1, empty.Broken.Count);
        }

        // ── The verdict ───────────────────────────────────────────────────────

        private static StagePlayerReport Clean(PlayStyle style)
        {
            var report = new StagePlayerReport { Request = new PlayRequest { Style = style, Power = "mains" }, MemoryStart = 500, MemoryFight = 600, MemoryMost = 640, MemoryEnd = 620 };
            for (int i = 0; i < 300; i++) report.FightFrames.Add(16.7);
            report.Contacts.Watch("cut", 0.40f, 0.5f, 0.40f);
            report.Contacts.Watch("cut", 0.48f, 0.5f, 0.48f);
            report.Contacts.Landed(0.5f);
            report.Inputs.Count(report.Inputs.Begin(PlayMove.Tap, Hand.Left, false, 0f, true), 0f);
            report.Inputs.Hear(Bolt(Hand.Left), 0.017f);
            report.Fights.Add(new PlayedFight { Ending = style.MustLose ? PlayEnding.Lost : PlayEnding.Won, Element = "Fire" });
            if (style.MustRetry) report.Fights.Add(new PlayedFight { Ending = PlayEnding.GivenUp, Element = "Fire" });
            return report;
        }

        [Test]
        public void ACleanRun_Passes_ForEachStyle()
        {
            foreach (PlayStyle style in new[] { PlayStyle.Good, PlayStyle.Poor, PlayStyle.Still })
            {
                StagePlayerReport report = Clean(style);
                Assert.AreEqual("", string.Join(" ", report.Reasons()), style.Name);
                Assert.IsTrue(report.Text().StartsWith("RESULT  pass"));
            }
        }

        [Test]
        public void EachFault_FailsTheRun()
        {
            var faults = new Dictionary<string, Action<StagePlayerReport>>
            {
                ["not won"]     = r => r.Fights[0].Ending = PlayEnding.Lost,
                ["stopped"]     = r => r.Stopped = "It hung.",
                ["error"]       = r => { r.ErrorCount = 1; r.Errors.Add("Exception: x"); },
                ["brief"]       = r => r.Brief.ElementAsked(),
                ["ignored"]     = r => r.Ignored.Add("pressing 'Again'"),
                ["doubled"]     = r => r.Inputs.Hear(Bolt(Hand.Right), 3f),
                ["slow again"]  = r => r.Agains.Add(PlayLimits.Again + 0.1),
                ["slow frames"] = r => { for (int i = 0; i < 300; i++) r.FightFrames.Add(22); },
                ["a stutter"]   = r => r.FightFrames.Add(PlayLimits.FrameLongest + 1),
                ["contact"]     = r => { r.Contacts.Watch("cut", 0.2f, 0.5f, 1.0f); r.Contacts.Watch("cut", 0.3f, 0.5f, 1.1f); r.Contacts.Landed(1.1f); },
                ["throw"]       = r => { r.Contacts.ThrowLanded(2f); r.Contacts.Close(); },
                ["two in turn"] = r => { for (int i = 0; i < 22; i++) r.Fights[0].Strings.Thrown(i % 2 == 0 ? "a" : "b"); foreach (string s in new[] { "c", "d", "e", "f", "g" }) r.Fights[0].Strings.Thrown(s); },
                ["memory"]      = r => r.MemoryEnd = r.MemoryFight + PlayLimits.GrowthMb + 1,
            };
            foreach (KeyValuePair<string, Action<StagePlayerReport>> fault in faults)
            {
                StagePlayerReport report = Clean(PlayStyle.Good);
                fault.Value(report);
                Assert.IsFalse(report.Passed, fault.Key);
                Assert.IsTrue(report.Text().StartsWith("RESULT  FAIL"), fault.Key);
            }
        }

        [TestCase("aaabbccdd", "")]                     // too few to judge
        [TestCase("aaaabbbccc", "a was 4 of its 10")]
        [TestCase("aaabbbccdd", "a and b were 6 of its 10")]
        [TestCase("aaabbccdde", "")]                     // two are half, and no more
        [TestCase("aaaabbccddee", "")]                   // one is a third, and no more
        public void AFightOfTheSameStrings_IsFoundToRepeatItself(string thrown, string fault)
        {
            var strings = new StagePlayerStrings();
            foreach (char one in thrown) strings.Thrown(one.ToString());
            if (fault.Length == 0) Assert.AreEqual("", strings.Fault());
            else Assert.IsTrue(strings.Fault().StartsWith(fault), strings.Fault());
        }

        [TestCase(6f, 45, true)]        // it died soon: well played
        [TestCase(6f, 10, false)]
        [TestCase(40f, 60, false)]
        public void TheFranticPlayer_MayDieSoon_ButMustBeHeard(float seconds, int inputs, bool passes)
        {
            StagePlayerReport report = Clean(PlayStyle.Wild);
            report.Fights[0].Ending  = PlayEnding.Lost;
            report.Fights[0].Seconds = seconds;
            while (report.Inputs.All.Count < inputs) report.Inputs.Begin(PlayMove.Tap, Hand.Left, false, 0f, true);
            Assert.AreEqual(passes, report.Passed, string.Join(" ", report.Reasons()));
        }

        [TestCase("battery")]
        [TestCase("mains, low power mode")]
        [TestCase("")]
        public void SlowFrames_AreShownButNotJudged_UnlessOnMainsPower(string power)
        {
            StagePlayerReport report = Clean(PlayStyle.Good);
            for (int i = 0; i < 300; i++) report.FightFrames.Add(33.3);
            Assert.IsFalse(report.Passed);
            report.Request.Power = power;
            Assert.IsTrue(report.Passed);
            Assert.IsTrue(report.Text().Contains("NOT judged"));
        }

        [Test]
        public void TheJson_CanBeRead_AndAgreesWithTheText()
        {
            StagePlayerReport report = Clean(PlayStyle.Good);
            report.Edges = new StagePlayerEdges(PlayRig.Mouse);
            report.Agains.Add(1.25);
            report.Notes.Add("a \"quoted\" note\nover two lines");
            var json = (Dictionary<string, object>)JsonLite.Parse(report.Json());
            Assert.AreEqual(report.Passed, (bool)json["passed"]);
            Assert.AreEqual("good", (string)json["style"]);
            Assert.AreEqual(1, ((List<object>)json["againSeconds"]).Count);
            Assert.AreEqual(report.Edges.All.Count, ((List<object>)json["edges"]).Count);
        }
    }
}
