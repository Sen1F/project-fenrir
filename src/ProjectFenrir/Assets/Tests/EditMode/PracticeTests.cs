using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Presentation;
using Fenrir.Run;
using Fenrir.Stage;
using Hand = Fenrir.Casting.Hand;

namespace Fenrir.Tests.EditMode
{
    /// <summary>Practice against the real Revenant: slower, never fatal, one thing at a time, and nothing of it kept.</summary>
    public class PracticeTests
    {
        private const float Step = 1f / 60f;
        private const int   Level = 4;

        private readonly List<DuelEvent> _events = new();

        private static string Shipped(string file, [CallerFilePath] string thisFile = "")
            => Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", "StreamingAssets", "Config", file);

        private DuelEngine Fight(bool practice, int seed = 11)
        {
            float health = PlayerBuild.MaxHp(Level);
            var setup = new DuelSetup
            {
                PlayerElement = Element.Fire, PlayerLevel = Level, PlayerHp = health, PlayerMaxHp = health, ScaleToBuild = true, Seed = seed,
                Kit = CastingBook.Parse(File.ReadAllText(Shipped("Casting.json"))).KitFor(Element.Fire),
            };
            if (practice) (setup.Practice, setup.EnemySlowness) = (true, GameConfig.PracticeSlowness);
            EnemyDefinition enemy = EnemyRoster.Parse(File.ReadAllText(Shipped("EnemyDefinitions.json"))).Get("ash_revenant");
            setup.AddEnemy(enemy, enemy.Level, DifficultyScale.DefaultRank(enemy, 1));
            setup.Spells.AddRange(SpellBook.Parse(File.ReadAllText(Shipped("Spells.json"))).ForElement(Element.Fire));
            _events.Clear();
            var engine = new DuelEngine(setup, _ => { });
            engine.OnEvent += _events.Add;
            return engine;
        }

        private static void Pass(DuelEngine engine, float seconds, Action each = null)
        {
            for (float t = 0f; t < seconds && engine.Outcome == DuelOutcome.Ongoing; t += Step)
            {
                each?.Invoke();
                engine.Tick(Step);
            }
        }

        private int Count(DuelEventType type) => _events.FindAll(e => e.Type == type).Count;

        // ── The fight ─────────────────────────────────────────────────────────

        [Test]
        public void SomebodyWhoDoesNothingFallsInTheRealFightAndNeverInPractice()
        {
            DuelEngine real = Fight(practice: false);
            Pass(real, 120f);
            Assert.AreEqual(DuelOutcome.Lost, real.Outcome);

            DuelEngine practice = Fight(practice: true);
            Pass(practice, 240f);
            Assert.AreEqual(DuelOutcome.Ongoing, practice.Outcome);
            Assert.Greater(Count(DuelEventType.Spared), 1);
            Assert.AreEqual(0, Count(DuelEventType.PlayerDied));
            Assert.Greater(practice.PlayerHp, 0f);
        }

        [Test]
        public void EveryWarningIsLongerByTheSameShare()
        {
            DuelEngine real = Fight(false), slow = Fight(true);
            DuelEvent First(DuelEngine engine)
            {
                _events.Clear();
                while (Count(DuelEventType.TelegraphStarted) == 0) engine.Tick(Step);
                return _events.Find(e => e.Type == DuelEventType.TelegraphStarted);
            }
            DuelEvent before = First(real);
            DuelEvent after  = First(slow);
            Assert.AreEqual(before.Side, after.Side, "the same seed begins with the same blow");
            Assert.AreEqual(before.Amount * GameConfig.PracticeSlowness, after.Amount, 0.001f);
        }

        [Test]
        public void TheEnemyIsWholeAgainInsteadOfFalling()
        {
            DuelEngine engine = Fight(practice: true);
            using var player = new StagePlayerBench(engine, PlayStyle.Good, 3);
            Pass(engine, 600f, () => { player.Look(Step); player.Give(Step); });
            Assert.AreEqual(DuelOutcome.Ongoing, engine.Outcome);
            Assert.IsTrue(_events.Exists(e => e.Type == DuelEventType.Spared && e.Enemy == 0), "a good player should have beaten it by then");
            Assert.AreEqual(0, Count(DuelEventType.KillingBlow));
            Assert.AreEqual(0, Count(DuelEventType.EnemyWary), "it comes to expect nothing");
        }

        // ── The lesson ────────────────────────────────────────────────────────

        [Test]
        public void AGoodPlayerGetsThroughEveryStepInAFewMinutes()
        {
            DuelEngine engine = Fight(practice: true);
            var lesson = new PracticeLesson(engine);
            using var player = new StagePlayerBench(engine, PlayStyle.Good, 3);
            var reached = new List<string>();
            PracticeStep last = lesson.Step;
            Pass(engine, 420f, () =>
            {
                player.Look(Step);
                player.Give(Step);
                // This player never raises a guard for its own sake, so that one is passed over.
                if (lesson.Step == PracticeStep.Guard) lesson.Skip();
                if (lesson.Step != last) reached.Add($"{last = lesson.Step} at {engine.Time:F0} s");
            });
            Assert.AreEqual(PracticeStep.Free, lesson.Step, string.Join(", ", reached));
        }

        [Test]
        public void AStepIsDoneByDoingItOftenEnough_AndOnlyInItsTurn()
        {
            DuelEngine engine = Fight(practice: true);
            var lesson = new PracticeLesson(engine);
            Assert.AreEqual(PracticeStep.Evade, lesson.Step);

            // Answers every blow with the guard: not what is being taught yet.
            Pass(engine, 30f, () => engine.SetBlock(true));
            Assert.Greater(Count(DuelEventType.StrikeBlocked) + Count(DuelEventType.StrikePerfectBlocked), 3);
            Assert.AreEqual(PracticeStep.Evade, lesson.Step);
            Assert.AreEqual(0, lesson.Done);

            lesson.Skip();
            Assert.AreEqual(PracticeStep.Guard, lesson.Step);
            Pass(engine, 30f, () => engine.SetBlock(true));
            Assert.AreEqual(PracticeStep.Parry, lesson.Step);
            engine.SetBlock(false);

            foreach (PracticeStep next in new[] { PracticeStep.Break, PracticeStep.Pour, PracticeStep.Draw, PracticeStep.Free, PracticeStep.Free })
            {
                lesson.Skip();
                Assert.AreEqual(next, lesson.Step);
            }
        }

        [Test]
        public void DrawingCountsOnceForEachTimeEnergyWasDrawn()
        {
            DuelEngine engine = Fight(practice: true);
            var lesson = new PracticeLesson(engine);
            while (lesson.Step != PracticeStep.Draw) lesson.Skip();
            engine.HandPress(Hand.Right);
            Pass(engine, 1.5f);
            engine.HandRelease(Hand.Right);
            Pass(engine, 0.5f);
            Assert.Less(engine.Energy, GameConfig.EnergyMax);
            int done = lesson.Done;
            for (int tries = 0; tries < 20 && lesson.Done == done; tries++)
            {
                engine.Channel(true);
                Pass(engine, 0.7f);
                engine.Channel(false);
                Pass(engine, 0.3f);
            }
            Assert.AreEqual(done + 1, lesson.Done);
        }

        [Test]
        public void AfterAHitALineNamesTheBlowAndWhatBeatsIt()
        {
            DuelEngine engine = Fight(practice: true);
            var lesson = new PracticeLesson(engine);
            Pass(engine, 30f, () =>
            {
                lesson.Tick(Step);
                if (Count(DuelEventType.StrikeHitPlayer) == 0) Assert.IsFalse(lesson.WasHit);
            });
            engine = Fight(practice: true);
            lesson = new PracticeLesson(engine);
            while (Count(DuelEventType.StrikeHitPlayer) == 0) engine.Tick(Step);
            Assert.IsTrue(lesson.WasHit);
            Assert.IsTrue(PracticeWords.HitLineFor(lesson, pad: true).StartsWith(DuelTally.NameOf(lesson.HitFrom, lesson.HitHeavy)));
            Assert.IsTrue(PracticeWords.HitLineFor(lesson, pad: true).Contains("Circle"));
            Assert.IsFalse(PracticeWords.HitLineFor(lesson, pad: false).Contains("Circle"));
            lesson.Tick(GameConfig.PracticeHitLineSeconds + Step);
            Assert.IsFalse(lesson.WasHit);
            Assert.AreEqual("", PracticeWords.HitLineFor(lesson, pad: true));
            Assert.IsTrue(PracticeWords.LineFor(lesson, pad: true).Length > 0, "what to do stays on screen");
        }

        [Test]
        public void EachStepHasALineForEitherDevice()
        {
            DuelEngine engine = Fight(practice: true);
            var lesson = new PracticeLesson(engine);
            for (; lesson.Step != PracticeStep.Free; lesson.Skip())
            {
                Assert.IsTrue(PracticeWords.LineFor(lesson, pad: true).Length > 0);
                Assert.AreNotEqual(PracticeWords.LineFor(lesson, pad: true), PracticeWords.LineFor(lesson, pad: false), lesson.Step.ToString());
            }
            Assert.AreEqual("", PracticeWords.LineFor(lesson, pad: true));
        }

        // ── Around it ─────────────────────────────────────────────────────────

        private sealed class Record : IStageDuelRecord
        {
            public int  Tries       { get; set; }
            public bool LessonGiven { get; set; }
        }

        [Test]
        public void PracticeIsNotCounted_AndLeadsToTheRealFightAtAnyTime()
        {
            var record = new Record { Tries = 2 };
            int begun = 0, abandoned = 0;
            StageDuelFlow flow = null;
            flow = new StageDuelFlow(record, (_, lesson, _) => { begun++; Assert.AreEqual(!flow.Practising, lesson); }, () => abandoned++);

            flow.EnterPractice();
            Assert.IsTrue(flow.AtEnemy, "there is no walk to practise");
            flow.Advance(StageDuelFlow.FacingSeconds + Step, ready: true);
            Assert.AreEqual(StageDuelPhase.Fighting, flow.Phase);
            Assert.AreEqual(2, record.Tries);
            Assert.IsFalse(record.LessonGiven);

            flow.Pause();
            flow.FightForReal();
            Assert.AreEqual(1, abandoned);
            Assert.IsFalse(flow.Practising || flow.Paused);
            Assert.AreEqual(StageDuelPhase.Facing, flow.Phase);
            flow.Advance(StageDuelFlow.FacingSeconds + Step, ready: true);
            Assert.AreEqual(2, begun);
            Assert.AreEqual(3, record.Tries);

            flow.FightForReal();
            Assert.AreEqual(StageDuelPhase.Fighting, flow.Phase, "it is the real one already");
        }
    }
}
