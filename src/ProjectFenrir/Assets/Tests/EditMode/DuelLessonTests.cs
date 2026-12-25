using System;
using System.Collections.Generic;
using NUnit.Framework;
using Fenrir.Config;
using Fenrir.Duel;

namespace Fenrir.Tests.EditMode
{
    public class DuelLessonTests
    {
        private const float Frame = 1f / 60f;

        private static EnemyDefinition Wolf() => new EnemyDefinition
        {
            Id = "ash_wolf", DisplayName = "Ash Wolf", Element = Element.Fire, Level = 1,
            MaxHealth = 80f, BaseAttack = 12f, MoveSpeed = 4.5f, Behaviours = new[] { "Patrol", "Chase", "Lunge" },
        };

        /// <summary>The first fight of a run, as RunController builds it.</summary>
        private static DuelEngine FirstFight(DuelLesson lesson, Element element = Element.Water, int seed = 7,
                                             List<DuelEvent> events = null)
        {
            var setup = new DuelSetup { PlayerElement = element, ScaleToBuild = true, Seed = seed };
            setup.AddEnemy(Wolf(), 1, EnemyRank.Standard);
            var engine = new DuelEngine(setup, null);
            engine.OnEvent += lesson.On;
            if (events != null) engine.OnEvent += events.Add;
            return engine;
        }

        /// <summary>Runs frames until the condition holds. Returns the real seconds it took, or -1 if it never did.</summary>
        private static float RunUntil(DuelEngine engine, DuelLesson lesson, Func<bool> condition, float limit = 60f)
        {
            for (float t = 0f; t < limit; t += Frame)
            {
                float scale = lesson.TimeScale(engine);
                if (condition()) return t;
                engine.Tick(Frame * scale);
            }
            return -1f;
        }

        private static StrikeSide Away(StrikeSide side) => side == StrikeSide.Left ? StrikeSide.Right : StrikeSide.Left;

        private static SlashDirection Toward(StrikeSide side) => side == StrikeSide.Left ? SlashDirection.Left
            : side == StrikeSide.Right ? SlashDirection.Right : SlashDirection.Up;

        /// <summary>Someone who has never played: does what the cue says, two seconds after it appears.</summary>
        private static void PlayAsNewcomer(DuelEngine engine, DuelLesson lesson, float reaction)
        {
            LessonCue seen = LessonCue.None;
            float since = 0f;
            for (float t = 0f; t < 180f && lesson.Active && engine.Outcome == DuelOutcome.Ongoing; t += Frame)
            {
                float scale = lesson.TimeScale(engine);
                if (lesson.Cue != seen) { seen = lesson.Cue; since = 0f; }
                since += Frame;

                if (since >= reaction)
                {
                    switch (lesson.Cue)
                    {
                        case LessonCue.DodgeNow: engine.Dodge(Away(lesson.HeldSide)); break;
                        case LessonCue.Strike:   if (engine.Front.IsOpen) engine.Jab(); break;
                        case LessonCue.Slash:    if (engine.Front.IsOpen) engine.Slash(SlashDirection.Left); break;
                        case LessonCue.GuardNow: engine.SetBlock(true); break;
                        case LessonCue.ParryNow: engine.Slash(Toward(lesson.HeldSide)); break;
                        case LessonCue.Heavy:
                            if (engine.IsChargeReady) engine.AttackRelease(); else engine.AttackPress();
                            break;
                    }
                }
                if (engine.Front.State != EnemyState.Telegraph) engine.SetBlock(false);
                engine.Tick(Frame * scale);
            }
        }

        [Test]
        public void ANewcomerWhoFollowsTheCues_LearnsEverything_InOneFight()
        {
            foreach (Element element in new[] { Element.Fire, Element.Water, Element.Earth, Element.Air })
                for (int seed = 0; seed < 25; seed++)
                {
                    var lesson = new DuelLesson();
                    DuelEngine engine = FirstFight(lesson, element, seed);
                    PlayAsNewcomer(engine, lesson, reaction: 2f);

                    Assert.IsFalse(lesson.Active, $"{element} seed {seed} stopped at {lesson.Current}");
                    Assert.AreEqual(DuelOutcome.Ongoing, engine.Outcome, $"{element} seed {seed}");
                    Assert.Greater(engine.PlayerHp, 0.5f * engine.PlayerMaxHp, $"{element} seed {seed} was hurt too much");
                }
        }

        [Test]
        public void TheFirstStrike_WaitsForTheDodge()
        {
            var lesson = new DuelLesson();
            var events = new List<DuelEvent>();
            DuelEngine engine = FirstFight(lesson, events: events);

            Assert.GreaterOrEqual(RunUntil(engine, lesson, () => lesson.Cue == LessonCue.DodgeNow), 0f);
            for (float t = 0f; t < 5f; t += Frame) engine.Tick(Frame * lesson.TimeScale(engine));
            Assert.AreEqual(LessonCue.DodgeNow, lesson.Cue, "still waiting after five seconds");
            Assert.IsFalse(events.Exists(e => e.Type == DuelEventType.StrikeHitPlayer));

            Assert.IsTrue(engine.Dodge(Away(lesson.HeldSide)));
            Assert.GreaterOrEqual(RunUntil(engine, lesson, () => lesson.Current == LessonStep.Slash, 2f), 0f);
        }

        [Test]
        public void ADodgeTowardTheBlow_StillWorks_WhileItIsHeld()
        {
            var lesson = new DuelLesson();
            DuelEngine engine = FirstFight(lesson);
            RunUntil(engine, lesson, () => lesson.Cue == LessonCue.DodgeNow);
            engine.Dodge(lesson.HeldSide == StrikeSide.Center ? StrikeSide.Left : lesson.HeldSide);
            Assert.GreaterOrEqual(RunUntil(engine, lesson, () => lesson.Current == LessonStep.Slash, 2f), 0f);
        }

        [Test]
        public void APlayerWhoDoesNothing_IsNeverStuck()
        {
            foreach (int done in new[] { 0, 0b000111, 0b001111 })   // held at a dodge, a guard and a parry
            {
                var lesson = new DuelLesson(done);
                var events = new List<DuelEvent>();
                DuelEngine engine = FirstFight(lesson, events: events);
                Assert.GreaterOrEqual(RunUntil(engine, lesson, () => events.Exists(e => e.Type == DuelEventType.StrikeHitPlayer)),
                                      0f, $"no strike ever landed with steps {done}");
            }
        }

        [Test]
        public void DodgingOutOfAHeldGuard_LetsTimeRun()
        {
            var lesson = new DuelLesson(0b000111);
            DuelEngine engine = FirstFight(lesson);
            RunUntil(engine, lesson, () => lesson.Cue == LessonCue.GuardNow);
            engine.Dodge(StrikeSide.Left);
            Assert.AreEqual(1f, lesson.TimeScale(engine), 0f);
        }

        [Test]
        public void RestingAFingerOnTheScreen_DoesNotReleaseAHeldParry()
        {
            var lesson = new DuelLesson(0b001111);
            DuelEngine engine = FirstFight(lesson);
            RunUntil(engine, lesson, () => lesson.Cue == LessonCue.ParryNow);
            engine.AttackPress();
            Assert.AreEqual(GameConfig.LessonHoldTimeScale, lesson.TimeScale(engine), 0f);

            engine.AttackCancel();
            engine.Slash(Toward(lesson.HeldSide));
            Assert.GreaterOrEqual(RunUntil(engine, lesson, () => lesson.Current == LessonStep.Finished, 2f), 0f);
        }

        [Test]
        public void AFake_IsNeverHeldForAnAnswer()
        {
            EnemyDefinition enemy = Wolf();
            enemy.Strings = new[] { new AttackPattern("fake", new Strike(StrikeSide.Center, 0.4f, 0f, feint: true),
                                                              new Strike(StrikeSide.Left, 0.6f, 1f)) };
            foreach (int done in new[] { 0, 0b000111, 0b001111 })   // at the dodge, the guard and the parry
            {
                var lesson = new DuelLesson(done);
                var setup = new DuelSetup { PlayerElement = Element.Water, Seed = 7 };
                setup.Enemies.Add(enemy);
                var engine = new DuelEngine(setup, null);
                engine.OnEvent += lesson.On;
                bool held = false;
                RunUntil(engine, lesson, () =>
                {
                    held |= engine.Front.CurrentStrike.Feint && engine.Front.State == EnemyState.Telegraph
                            && (lesson.Cue == LessonCue.DodgeNow || lesson.Cue == LessonCue.GuardNow || lesson.Cue == LessonCue.ParryNow);
                    return engine.Front.State == EnemyState.Telegraph && !engine.Front.CurrentStrike.Feint;
                });
                Assert.IsFalse(held, $"told to answer a blow that never lands, with steps {done}");
                Assert.GreaterOrEqual(RunUntil(engine, lesson, () => lesson.Cue == LessonCue.DodgeNow
                    || lesson.Cue == LessonCue.GuardNow || lesson.Cue == LessonCue.ParryNow), 0f, "the real blow is held");
            }
        }

        [Test]
        public void SomethingDoneEarly_IsNotTaughtLater()
        {
            var lesson = new DuelLesson();
            lesson.On(new DuelEvent(DuelEventType.StrikeParried));
            lesson.On(new DuelEvent(DuelEventType.PlayerSlashHit));
            Assert.AreEqual(LessonStep.Dodge, lesson.Current);
            lesson.On(new DuelEvent(DuelEventType.StrikeDodged));
            Assert.AreEqual(LessonStep.Guard, lesson.Current, "a landed slash is also a strike in an opening");
            lesson.On(new DuelEvent(DuelEventType.StrikeBlocked));
            Assert.AreEqual(LessonStep.Finished, lesson.Current, "the heavy attack is no longer taught");
        }

        [Test]
        public void TheLessonIsShort_AStepIsLeftBehindAfterItsHeldBlows_LearntOrNot()
        {
            var lesson = new DuelLesson();
            var events = new List<DuelEvent>();
            DuelEngine engine = FirstFight(lesson, events: events);
            // Someone who never answers: each held blow lands in the end.
            int Hits() => events.FindAll(e => e.Type == DuelEventType.StrikeHitPlayer).Count;
            Assert.GreaterOrEqual(RunUntil(engine, lesson, () => Hits() >= GameConfig.LessonHoldsPerStep), 0f);
            Assert.AreNotEqual(LessonStep.Dodge, lesson.Current, "the dodge has had its held blows");
            Assert.AreEqual(DuelOutcome.Ongoing, engine.Outcome);
        }

        [Test]
        public void AStrikeAvoidedByASpell_DoesNotTeachTheDodge()
        {
            var lesson = new DuelLesson();
            lesson.On(new DuelEvent(DuelEventType.StrikeDodged, flag: true));
            Assert.AreEqual(LessonStep.Dodge, lesson.Current);
        }

        [Test]
        public void Skipping_EndsItForGood_AndTimeRunsNormally()
        {
            var lesson = new DuelLesson();
            DuelEngine engine = FirstFight(lesson);
            RunUntil(engine, lesson, () => lesson.Cue == LessonCue.DodgeNow);
            lesson.Skip();
            Assert.IsFalse(lesson.Active);
            Assert.IsTrue(lesson.Skipped);
            Assert.AreEqual(1f, lesson.TimeScale(engine), 0f);
            Assert.AreEqual(LessonCue.None, lesson.Cue);
            Assert.IsFalse(new DuelLesson(lesson.DoneSteps).Active, "a stored finished lesson stays finished");
        }

        [Test]
        public void AStoredLesson_CarriesOnAtTheNextStep()
        {
            var lesson = new DuelLesson();
            lesson.On(new DuelEvent(DuelEventType.StrikeDodged));
            Assert.AreEqual(LessonStep.Slash, new DuelLesson(lesson.DoneSteps).Current);
        }

        [Test]
        public void NewSpells_AreThoseUnlockedSinceTheLastTelling()
        {
            var setup = new DuelSetup { PlayerLevel = 3 };
            setup.Enemies.Add(Wolf());
            foreach (int level in new[] { 1, 3, 5 })
                setup.Spells.Add(new SpellDefinition { Id = "s" + level, Name = "S" + level, Cost = 10f, UnlockLevel = level });
            var engine = new DuelEngine(setup, null);

            Assert.AreEqual(2, DuelLesson.NewSpells(engine, 0).Count);
            Assert.AreEqual("s3", DuelLesson.NewSpells(engine, 1)[0].Id);
            Assert.AreEqual(1, DuelLesson.NewSpells(engine, 1).Count);
            Assert.AreEqual(0, DuelLesson.NewSpells(engine, 3).Count);
        }

        // ── A caster's lesson ─────────────────────────────────────────────────

        [Test]
        public void ACastersLessonTeachesEvadeFlickPourDrawInThatOrder()
        {
            var lesson = new DuelLesson(caster: true);
            Assert.AreEqual(LessonStep.Dodge, lesson.Current);
            lesson.On(new DuelEvent(DuelEventType.StrikeDodged));
            Assert.AreEqual(LessonStep.Slash, lesson.Current);
            lesson.On(new DuelEvent(DuelEventType.CastLanded, detail: (int)Fenrir.Casting.CastShape.Bolt));
            Assert.AreEqual(LessonStep.Slash, lesson.Current, "a tap is not a flick");
            lesson.On(new DuelEvent(DuelEventType.CastLanded, detail: (int)Fenrir.Casting.CastShape.Sweep));
            Assert.AreEqual(LessonStep.Pour, lesson.Current);
            lesson.On(new DuelEvent(DuelEventType.SpellLanded, flag: false));
            Assert.AreEqual(LessonStep.Pour, lesson.Current, "poured into a standing guard");
            lesson.On(new DuelEvent(DuelEventType.SpellLanded, flag: true));
            Assert.AreEqual(LessonStep.Draw, lesson.Current);
            Assert.IsTrue(lesson.Active);
            lesson.On(new DuelEvent(DuelEventType.ChannelStep, amount: 5f));
            Assert.IsFalse(lesson.Active);
            Assert.AreEqual(LessonStep.Finished, lesson.Current);
        }

        [Test]
        public void ACastersLessonCanBeSkippedAndIsRememberedApartFromTheSwords()
        {
            var lesson = new DuelLesson(caster: true);
            lesson.Skip();
            Assert.IsFalse(lesson.Active);
            Assert.IsFalse(new DuelLesson(lesson.DoneSteps, caster: true).Active);
            Assert.IsTrue(new DuelLesson(new DuelLesson().DoneSteps, caster: true).Active, "the sword's untaught steps do not finish a caster's lesson");
        }
    }
}
