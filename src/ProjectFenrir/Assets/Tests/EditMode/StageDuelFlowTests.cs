using System;
using System.Collections.Generic;
using Fenrir.Config;
using Fenrir.Run;
using NUnit.Framework;

namespace Fenrir.Tests.EditMode
{
    [TestFixture]
    public class StageDuelFlowTests
    {
        private const float Frame = 1f / 60f;

        private sealed class Record : IStageDuelRecord
        {
            public int  Tries       { get; set; }
            public bool LessonGiven { get; set; }
        }

        /// <summary>A fight that only ends when told to, and as often as it is told.</summary>
        private sealed class StandInFight
        {
            public readonly List<(Element Element, bool Lesson)> Begun = new();
            public readonly List<Action<bool>> Endings = new();
            public int Abandoned;
            public bool EndsAtOnce;

            public void Begin(Element element, bool withLesson, Action<bool> onEnded)
            {
                Begun.Add((element, withLesson));
                Endings.Add(onEnded);
                if (EndsAtOnce) onEnded(false);
            }

            public void Abandon() => Abandoned++;
            public void End(bool won) => Endings[Endings.Count - 1](won);
        }

        private Record _record;
        private StandInFight _fight;
        private StageDuelFlow _flow;

        [SetUp]
        public void SetUp()
        {
            _record = new Record();
            Reopen();
        }

        /// <summary>The game closed and opened again: only the record is left.</summary>
        private void Reopen()
        {
            _fight = new StandInFight();
            _flow  = new StageDuelFlow(_record, _fight.Begin, _fight.Abandon);
        }

        private void Pass(float seconds, bool ready = true)
        {
            for (float t = 0f; t < seconds + Frame; t += Frame) _flow.Advance(Frame, ready);
        }

        private void WalkIn(Element element = Element.Fire)
        {
            _flow.Enter();
            Pass(StageDuelFlow.ChoiceDeafSeconds);
            Assert.IsTrue(_flow.Choose(element));
            Assert.AreEqual(StageDuelPhase.Walking, _flow.Phase);
            _flow.Arrive();
        }

        private void Fight(Element element = Element.Fire)
        {
            WalkIn(element);
            Pass(StageDuelFlow.FacingSeconds);
            Assert.AreEqual(StageDuelPhase.Fighting, _flow.Phase);
        }

        private void Lose()
        {
            _fight.End(false);
            Pass(StageDuelFlow.LostSeconds);
        }

        private void Win()
        {
            _fight.End(true);
            Pass(StageDuelFlow.WonSeconds);
        }

        // ── The way in ────────────────────────────────────────────────────────

        [Test]
        public void Fire_IsOfferedFirst()
        {
            _flow.Enter();
            Assert.AreEqual(Element.Fire, StageDuelFlow.Elements[0]);
            Assert.AreEqual(Element.Fire, _flow.Element);
        }

        [TestCase(Element.Fire)]
        [TestCase(Element.Water)]
        [TestCase(Element.Earth)]
        [TestCase(Element.Air)]
        public void TheElementChosen_IsTheOneFoughtWith(Element element)
        {
            Fight(element);
            Assert.AreEqual(element, _fight.Begun[0].Element);
        }

        [Test]
        public void AnElementNotOffered_IsNotTaken()
        {
            _flow.Enter();
            Pass(StageDuelFlow.ChoiceDeafSeconds);
            Assert.IsFalse(_flow.Choose(Element.Shadow));
            Assert.AreEqual(StageDuelPhase.Choosing, _flow.Phase);
        }

        [Test]
        public void TheKeyThatOpenedTheRavine_DoesNotAlsoChoose()
        {
            _flow.Enter();
            Assert.IsFalse(_flow.Choose(Element.Fire));
        }

        [Test]
        public void TheFight_WaitsUntilTheEnemyStandsReady()
        {
            WalkIn();
            Pass(5f, ready: false);
            Assert.AreEqual(StageDuelPhase.Facing, _flow.Phase);
            Assert.AreEqual(0, _fight.Begun.Count);
            Pass(StageDuelFlow.FacingSeconds);
            Assert.AreEqual(1, _fight.Begun.Count);
        }

        [Test]
        public void ArrivingTwice_BeginsOneFight()
        {
            WalkIn();
            _flow.Arrive();
            Pass(3f);
            _flow.Arrive();
            Pass(3f);
            Assert.AreEqual(1, _fight.Begun.Count);
        }

        // ── Defeat and retry ──────────────────────────────────────────────────

        [Test]
        public void ADefeat_IsFeltBeforeItCanBeAnswered()
        {
            Fight();
            _fight.End(false);
            Assert.IsFalse(_flow.Again());
            Pass(StageDuelFlow.LostSeconds);
            Assert.IsTrue(_flow.Again());
        }

        [Test]
        public void Again_IsBackInTheFightWithinTwoSeconds_AndNeverWalks()
        {
            Fight();
            Lose();
            _flow.Again();
            float waited = 0f;
            while (_flow.Phase != StageDuelPhase.Fighting && waited < 5f)
            {
                Assert.AreNotEqual(StageDuelPhase.Walking, _flow.Phase);
                _flow.Advance(Frame, ready: true);
                waited += Frame;
            }
            Assert.Less(waited, 2f);
            Assert.AreEqual(2, _fight.Begun.Count);
        }

        [Test]
        public void Tries_CountUpToAWin_ThenStartOver()
        {
            Fight();
            Assert.AreEqual(1, _flow.Tries);
            for (int i = 2; i <= 4; i++)
            {
                Lose();
                _flow.Again();
                Pass(StageDuelFlow.FacingSeconds);
                Assert.AreEqual(i, _flow.Tries);
            }
            Win();
            Assert.AreEqual(4, _flow.Tries);
            _flow.Again();
            Pass(StageDuelFlow.FacingSeconds);
            Assert.AreEqual(1, _flow.Tries);
        }

        [Test]
        public void Tries_OutliveTheGameClosing()
        {
            Fight();
            Lose();
            Reopen();
            Fight();
            Assert.AreEqual(2, _flow.Tries);
        }

        [Test]
        public void AnotherElement_KeepsTheTriesAndSkipsTheWalk()
        {
            Fight();
            Lose();
            Assert.IsTrue(_flow.ChooseAnother());
            Pass(StageDuelFlow.ChoiceDeafSeconds);
            _flow.Choose(Element.Air);
            Assert.AreEqual(StageDuelPhase.Facing, _flow.Phase);
            Pass(StageDuelFlow.FacingSeconds);
            Assert.AreEqual(Element.Air, _fight.Begun[1].Element);
            Assert.AreEqual(2, _flow.Tries);
        }

        // ── The lesson ────────────────────────────────────────────────────────

        [Test]
        public void TheLesson_IsGivenOnTheFirstTryEver_AndNeverAgain()
        {
            Fight();
            Lose();
            _flow.Again();
            Pass(StageDuelFlow.FacingSeconds);
            Win();
            _flow.Leave();
            Reopen();
            Fight(Element.Water);
            Assert.IsFalse(_fight.Begun[0].Lesson);
        }

        [Test]
        public void TheLesson_ComesWithTheFirstFight_NotWithTheWalk()
        {
            WalkIn();
            _flow.Leave();
            Assert.IsFalse(_record.LessonGiven);
            Fight();
            Assert.IsTrue(_fight.Begun[0].Lesson);
        }

        // ── Endings that come wrong ───────────────────────────────────────────

        [Test]
        public void ASecondCallback_ChangesNothing()
        {
            Fight();
            _fight.End(false);
            _fight.End(true);
            Assert.AreEqual(StageDuelPhase.Lost, _flow.Phase);
            Assert.AreEqual(1, _record.Tries);
        }

        [Test]
        public void ACallbackFromTheLastFight_DoesNotEndThisOne()
        {
            Fight();
            Lose();
            _flow.Again();
            Pass(StageDuelFlow.FacingSeconds);
            _fight.Endings[0](true);
            Assert.AreEqual(StageDuelPhase.Fighting, _flow.Phase);
        }

        [Test]
        public void AFightThatEndsAsItBegins_IsStillOver()
        {
            _fight.EndsAtOnce = true;
            WalkIn();
            Pass(StageDuelFlow.FacingSeconds);
            Assert.AreEqual(StageDuelPhase.Lost, _flow.Phase);
        }

        // ── Leaving ───────────────────────────────────────────────────────────

        [Test]
        public void LeavingAFight_AbandonsItOnce_AndItsCallbackIsIgnored()
        {
            Fight();
            _flow.Leave();
            _flow.Leave();
            _fight.End(true);
            Assert.AreEqual(1, _fight.Abandoned);
            Assert.AreEqual(StageDuelPhase.Away, _flow.Phase);
            Assert.AreEqual(1, _record.Tries);
        }

        [Test]
        public void LeavingOutsideAFight_AbandonsNothing()
        {
            WalkIn();
            _flow.Leave();
            Fight();
            Win();
            _flow.Leave();
            Assert.AreEqual(0, _fight.Abandoned);
        }

        [Test]
        public void ComingBack_StartsAtTheMouth()
        {
            Fight();
            _flow.Pause();
            _flow.Leave();
            _flow.Enter();
            Assert.AreEqual(StageDuelPhase.Choosing, _flow.Phase);
            Assert.IsFalse(_flow.AtEnemy);
            Assert.IsFalse(_flow.Paused);
        }

        // ── Pausing ───────────────────────────────────────────────────────────

        [Test]
        public void TheFightsTime_LeavesOutThePause()
        {
            Fight();
            Pass(2f);
            float before = _flow.FightSeconds;
            _flow.Pause();
            Pass(10f);
            Assert.AreEqual(before, _flow.FightSeconds);
            _flow.Resume();
            Pass(StageDuelFlow.ResumeSeconds);
            Assert.IsFalse(_flow.Paused);
            Assert.Less(_flow.FightSeconds - before, 0.1f);
        }

        [Test]
        public void Resuming_GivesAMoment_AndCanBeTakenBack()
        {
            Fight();
            _flow.Pause();
            _flow.Resume();
            Assert.IsTrue(_flow.Paused);
            _flow.Pause();
            Pass(5f);
            Assert.IsTrue(_flow.Paused);
        }

        [Test]
        public void LosingFocus_StopsAFight_AndTheMomentBeforeIt()
        {
            WalkIn();
            _flow.LoseFocus();
            Pass(5f);
            Assert.AreEqual(StageDuelPhase.Facing, _flow.Phase);
            _flow.Resume();
            Pass(StageDuelFlow.ResumeSeconds + StageDuelFlow.FacingSeconds);
            _flow.LoseFocus();
            Assert.IsTrue(_flow.Paused);
        }

        [Test]
        public void LosingFocus_ElsewhereAsksNothing()
        {
            _flow.LoseFocus();
            _flow.Enter();
            _flow.LoseFocus();
            Assert.IsFalse(_flow.Paused);
            Fight();
            _fight.End(false);
            _flow.LoseFocus();
            Assert.IsFalse(_flow.Paused);
        }

        // ── What is said ──────────────────────────────────────────────────────

        [Test]
        public void AWin_TellsTheTriesAndTheTime()
        {
            Fight();
            Lose();
            _flow.Again();
            Pass(StageDuelFlow.FacingSeconds);
            Pass(65f);
            Win();
            Assert.IsTrue(_flow.WonLine.Contains("2 tries"), _flow.WonLine);
            Assert.IsTrue(_flow.WonLine.Contains("1:05"), _flow.WonLine);
        }
    }
}
