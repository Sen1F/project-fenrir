using System.Collections.Generic;
using NUnit.Framework;
using Fenrir.Config;
using Fenrir.Duel;

namespace Fenrir.Tests.EditMode
{
    /// <summary>
    /// The rules that make a duel flow (COMBAT_MODEL.md): strings of blows, which answer meets which
    /// blow, the enemy's guard and how it breaks, pressing a guarding enemy, combos and the finisher.
    /// </summary>
    public class DuelFlowTests
    {
        private const float Step = 1f / 60f;
        private const float Slash = GameConfig.BaseSlashDamage;

        private List<DuelEvent> _events;

        [SetUp]
        public void SetUp() => _events = new List<DuelEvent>();

        // ── Builders ──────────────────────────────────────────────────────────

        private static Strike Blow(StrikeSide side, float tell = 0.6f, bool heavy = false, bool feint = false)
            => new Strike(side, tell, feint ? 0f : 1f, unblockable: heavy, feint: feint);

        private static AttackPattern String(string id, params Strike[] blows) => new AttackPattern(id, blows);

        private static EnemyDefinition Swordsman(float hp, params AttackPattern[] strings) => new EnemyDefinition
        {
            Id = "swordsman", DisplayName = "Swordsman", Element = Element.Lightning,
            MaxHealth = hp, BaseAttack = 10f, MoveSpeed = 4.5f, Strings = strings,
        };

        private static EnemyDefinition Swordsman(params Strike[] blows) => Swordsman(100000f, String("only", blows));

        /// <summary>Guards for the whole test.</summary>
        private static EnemyDefinition Dummy()
        {
            EnemyDefinition dummy = Swordsman(Blow(StrikeSide.Left));
            dummy.MoveSpeed = 0.001f;
            return dummy;
        }

        private DuelEngine Fight(EnemyDefinition enemy, int seed = 7)
        {
            var setup = new DuelSetup { PlayerElement = Element.Water, Seed = seed };
            setup.Enemies.Add(enemy);
            var engine = new DuelEngine(setup, null);
            engine.OnEvent += _events.Add;
            return engine;
        }

        // ── Driving ───────────────────────────────────────────────────────────

        private static void Advance(DuelEngine engine, float seconds)
        {
            for (float t = 0f; t < seconds; t += Step) engine.Tick(Step);
        }

        /// <summary>Ticks to just inside the given time before the next contact of a blow not yet answered.</summary>
        private static void ToImpact(DuelEngine engine, float before)
        {
            for (int guard = 0; guard < 6000 && engine.Front.State != EnemyState.Telegraph; guard++) engine.Tick(Step);
            Assert.AreEqual(EnemyState.Telegraph, engine.Front.State, "the enemy never attacked");
            while (engine.Front.SecondsToImpact - Step >= before) engine.Tick(Step);
        }

        private void Until(DuelEngine engine, DuelEventType type)
        {
            for (int guard = 0; guard < 6000 && !Has(type); guard++) engine.Tick(Step);
            Assert.IsTrue(Has(type), $"{type} never happened");
        }

        private static void UntilFree(DuelEngine engine)
        {
            for (int guard = 0; guard < 600 && !engine.CanAct; guard++) engine.Tick(Step);
        }

        private void ParryNext(DuelEngine engine)
        {
            int before = CountOf(DuelEventType.StrikeParried);
            ToImpact(engine, 0.15f);
            engine.Slash(DuelRules.ParryFor(engine.Front.CurrentStrike.Side));
            for (int guard = 0; guard < 60 && CountOf(DuelEventType.StrikeParried) == before; guard++) engine.Tick(Step);
            Assert.AreEqual(before + 1, CountOf(DuelEventType.StrikeParried), "the parry missed");
        }

        private void EvadeNext(DuelEngine engine, Evasion evasion)
        {
            ToImpact(engine, 0.15f);
            engine.Evade(evasion);
            Advance(engine, 0.2f);
        }

        /// <summary>Parries until the guard breaks, pressing in between so it cannot recover.</summary>
        private void BreakGuard(DuelEngine engine)
        {
            for (int i = 0; i < 20 && !Has(DuelEventType.GuardBroken); i++) ParryNext(engine);
            Assert.IsTrue(Has(DuelEventType.GuardBroken), "the guard never broke");
        }

        private bool Has(DuelEventType type) => _events.Exists(e => e.Type == type);
        private int  CountOf(DuelEventType type) => _events.FindAll(e => e.Type == type).Count;
        private DuelEvent Last(DuelEventType type) => _events.FindLast(e => e.Type == type);

        // ── Strings ───────────────────────────────────────────────────────────

        [Test]
        public void AString_ThrowsEveryBlowInOrder_OneFlowingIntoTheNext()
        {
            DuelEngine engine = Fight(Swordsman(Blow(StrikeSide.Left), Blow(StrikeSide.Low, 0.4f), Blow(StrikeSide.Thrust, 0.5f)));
            Until(engine, DuelEventType.StringEnded);

            List<DuelEvent> blows = _events.FindAll(e => e.Type == DuelEventType.TelegraphStarted);
            Assert.AreEqual(3, blows.Count);
            Assert.AreEqual(StrikeSide.Left, blows[0].Side);
            Assert.AreEqual(StrikeSide.Low, blows[1].Side);
            Assert.AreEqual(StrikeSide.Thrust, blows[2].Side);
            Assert.AreEqual(0.4f, blows[1].Amount, 0.001f, "each blow reports its own wind-up");
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(i, blows[i].Detail, "index in the string");
                Assert.AreEqual(3, blows[i].Count, "length of the string");
            }
            Assert.AreEqual(3, Last(DuelEventType.StringStarted).Count);
            Assert.AreEqual(3, CountOf(DuelEventType.StrikeHitPlayer), "nothing between the blows but their wind-ups");
        }

        [Test]
        public void TheSameStringIsNotThrownTwiceRunning()
        {
            EnemyDefinition enemy = Swordsman(100000f,
                String("a", Blow(StrikeSide.Left)), String("b", Blow(StrikeSide.Right)), String("c", Blow(StrikeSide.Overhead)));
            enemy.BaseAttack = 0f;
            DuelEngine engine = Fight(enemy);
            string last = "";
            for (int i = 0; i < 12; i++)
            {
                ToImpact(engine, 0.3f);
                Assert.AreNotEqual(last, engine.Front.CurrentStringId);
                last = engine.Front.CurrentStringId;
                Until(engine, DuelEventType.StringEnded);
                _events.Clear();
            }
        }

        [Test]
        public void AString_IsKnownOnlyFromItsRating_AndItsExchange()
        {
            AttackPattern late = String("late", Blow(StrikeSide.Right));
            late.MinExchange = 2;
            AttackPattern hard = String("hard", Blow(StrikeSide.Overhead));
            hard.MinRating = GameConfig.RatingMax;
            EnemyDefinition enemy = Swordsman(100000f, String("first", Blow(StrikeSide.Left)), late, hard);
            enemy.BaseAttack = 0f;
            DuelEngine engine = Fight(enemy);

            var thrown = new List<string>();
            for (int i = 0; i < 10; i++)
            {
                ToImpact(engine, 0.3f);
                thrown.Add(engine.Front.CurrentStringId);
                Until(engine, DuelEventType.StringEnded);
                _events.Clear();
            }
            Assert.AreEqual("first", thrown[0]);
            Assert.AreEqual("first", thrown[1]);
            Assert.IsTrue(thrown.Contains("late"));
            Assert.IsFalse(thrown.Contains("hard"), "above this enemy's rating");
        }

        [Test]
        public void AFeint_ShowsItsWindup_LandsNothing_AndTheNextBlowFollowsAtOnce()
        {
            DuelEngine engine = Fight(Swordsman(Blow(StrikeSide.Overhead, 0.3f, feint: true), Blow(StrikeSide.Low, 0.5f)));
            Until(engine, DuelEventType.BlowFeinted);
            Assert.AreEqual(0, CountOf(DuelEventType.StrikeHitPlayer));
            Assert.AreEqual(EnemyState.Telegraph, engine.Front.State);
            Assert.AreEqual(StrikeSide.Low, engine.Front.CurrentStrike.Side);
        }

        [Test]
        public void AHabit_IsAnswered_ByTheStringThatCountersIt()
        {
            AttackPattern breaker = String("breaker", Blow(StrikeSide.Overhead, 0.9f, heavy: true));
            breaker.Counters = AnswerKind.Guard;
            EnemyDefinition enemy = Swordsman(100000f,
                String("a", Blow(StrikeSide.Left), Blow(StrikeSide.Right), Blow(StrikeSide.Left)),
                String("b", Blow(StrikeSide.Right), Blow(StrikeSide.Left), Blow(StrikeSide.Right)), breaker);
            enemy.BaseAttack = 0.1f;
            DuelEngine engine = Fight(enemy);

            engine.SetBlock(true);
            Until(engine, DuelEventType.StringEnded);                 // three blows guarded
            _events.Clear();
            ToImpact(engine, 0.5f);
            Assert.AreEqual("breaker", engine.Front.CurrentStringId, "guarding everything brings the blow that cannot be guarded");
            Advance(engine, 0.6f);
            Assert.IsTrue(Has(DuelEventType.StrikeHitPlayer), "and the guard does not stop it");
        }

        // ── Which answer meets which blow ─────────────────────────────────────

        [TestCase(StrikeSide.Left,     Evasion.Right, true)]
        [TestCase(StrikeSide.Left,     Evasion.Left,  false)]
        [TestCase(StrikeSide.Left,     Evasion.Duck,  true)]
        [TestCase(StrikeSide.Left,     Evasion.Back,  true)]
        [TestCase(StrikeSide.Right,    Evasion.Left,  true)]
        [TestCase(StrikeSide.Right,    Evasion.Right, false)]
        [TestCase(StrikeSide.Right,    Evasion.Duck,  true)]
        [TestCase(StrikeSide.Overhead, Evasion.Left,  true)]
        [TestCase(StrikeSide.Overhead, Evasion.Right, true)]
        [TestCase(StrikeSide.Overhead, Evasion.Duck,  false)]
        [TestCase(StrikeSide.Overhead, Evasion.Back,  false)]
        [TestCase(StrikeSide.Low,      Evasion.Back,  true)]
        [TestCase(StrikeSide.Low,      Evasion.Duck,  false)]
        [TestCase(StrikeSide.Low,      Evasion.Left,  false)]
        [TestCase(StrikeSide.Thrust,   Evasion.Left,  true)]
        [TestCase(StrikeSide.Thrust,   Evasion.Right, true)]
        [TestCase(StrikeSide.Thrust,   Evasion.Duck,  false)]
        [TestCase(StrikeSide.Thrust,   Evasion.Back,  false)]
        public void EachBlow_IsAvoidedOnlyByTheRightMove(StrikeSide blow, Evasion evasion, bool safe)
        {
            DuelEngine engine = Fight(Swordsman(Blow(blow)));
            EvadeNext(engine, evasion);
            Assert.AreEqual(safe, Has(DuelEventType.StrikeDodged));
            Assert.AreEqual(!safe, Has(DuelEventType.StrikeHitPlayer));
            if (safe) Assert.AreEqual((int)evasion, Last(DuelEventType.StrikeDodged).Detail);
        }

        [TestCase(StrikeSide.Left,     SlashDirection.Left)]
        [TestCase(StrikeSide.Right,    SlashDirection.Right)]
        [TestCase(StrikeSide.Overhead, SlashDirection.Up)]
        [TestCase(StrikeSide.Low,      SlashDirection.Down)]
        [TestCase(StrikeSide.Thrust,   SlashDirection.Left)]
        [TestCase(StrikeSide.Thrust,   SlashDirection.Right)]
        public void EachBlow_IsParriedByASwipeAgainstIt(StrikeSide blow, SlashDirection swipe)
        {
            DuelEngine engine = Fight(Swordsman(Blow(blow)));
            ToImpact(engine, 0.15f);
            engine.Slash(swipe);
            Advance(engine, 0.2f);
            Assert.IsTrue(Has(DuelEventType.StrikeParried));
            Assert.IsFalse(Has(DuelEventType.StrikeHitPlayer));
        }

        [Test]
        public void AHeavyBlow_CanBeNeitherGuardedNorParried_OnlyAvoided()
        {
            DuelEngine guarded = Fight(Swordsman(Blow(StrikeSide.Overhead, 0.9f, heavy: true)));
            guarded.SetBlock(true);
            Until(guarded, DuelEventType.StrikeHitPlayer);
            Assert.IsTrue(Last(DuelEventType.TelegraphStarted).Flag, "the blow says so when it starts");

            _events.Clear();
            DuelEngine parried = Fight(Swordsman(Blow(StrikeSide.Overhead, 0.9f, heavy: true)));
            ToImpact(parried, 0.15f);
            parried.Slash(SlashDirection.Up);
            Advance(parried, 0.2f);
            Assert.IsTrue(Has(DuelEventType.StrikeHitPlayer));

            _events.Clear();
            DuelEngine avoided = Fight(Swordsman(Blow(StrikeSide.Overhead, 0.9f, heavy: true)));
            EvadeNext(avoided, Evasion.Left);
            Assert.IsTrue(Has(DuelEventType.StrikeDodged));
        }

        // ── Parry inside a string, and the guard ──────────────────────────────

        [Test]
        public void AParryInsideAString_KnocksTheBlowAside_AndTheStringGoesOn()
        {
            DuelEngine engine = Fight(Swordsman(Blow(StrikeSide.Left), Blow(StrikeSide.Right), Blow(StrikeSide.Overhead)));
            ParryNext(engine);
            Assert.AreEqual(EnemyState.Telegraph, engine.Front.State, "the next blow is already coming");
            Assert.AreEqual(1, engine.Front.StrikeIndex);
            Assert.IsTrue(engine.CanAct, "and the player is free to meet it");
            ParryNext(engine);
            ParryNext(engine);
            Assert.AreEqual(3, CountOf(DuelEventType.StrikeParried));
            Assert.AreEqual(GameConfig.EnemyGuardMax - 3 * GameConfig.GuardWearParry, engine.Front.Guard, 0.001f);
            Assert.AreEqual(0, CountOf(DuelEventType.StrikeHitPlayer));
        }

        [Test]
        public void TheGuard_BreaksWhenWornToNothing_AndGivesTheLongOpening()
        {
            DuelEngine engine = Fight(Swordsman(Blow(StrikeSide.Left), Blow(StrikeSide.Right), Blow(StrikeSide.Overhead),
                                                Blow(StrikeSide.Low), Blow(StrikeSide.Thrust)));
            BreakGuard(engine);

            Assert.AreEqual(4, CountOf(DuelEventType.StrikeParried));
            Assert.IsTrue(engine.Front.Broken);
            Assert.IsTrue(engine.Front.IsOpen);
            Assert.AreEqual(GameConfig.GuardBreakSeconds, Last(DuelEventType.OpeningStarted).Amount, 0.001f);
            Assert.AreEqual(0f, Last(DuelEventType.GuardWorn).Amount, 0.001f);
            Assert.AreEqual("", engine.Front.CurrentStringId, "the string ends where the guard breaks");

            Until(engine, DuelEventType.OpeningEnded);
            Assert.IsFalse(engine.Front.Broken);
            Assert.AreEqual(GameConfig.EnemyGuardMax, engine.Front.Guard, 0.001f, "it stands again with its guard whole");
        }

        [Test]
        public void EveryGoodAnswer_WearsTheGuard_AParryMost_APlainGuardNotAtAll()
        {
            float Worn(System.Action<DuelEngine> answer)
            {
                _events.Clear();
                DuelEngine engine = Fight(Swordsman(Blow(StrikeSide.Left)));
                answer(engine);
                Until(engine, DuelEventType.StringEnded);
                return GameConfig.EnemyGuardMax - engine.Front.Guard;
            }

            Assert.AreEqual(GameConfig.GuardWearParry, Worn(ParryNext), 0.001f);
            Assert.AreEqual(GameConfig.GuardWearEvade, Worn(e => EvadeNext(e, Evasion.Duck)), 0.001f);
            Assert.AreEqual(GameConfig.GuardWearPerfectGuard, Worn(e => { ToImpact(e, 0.1f); e.SetBlock(true); }), 0.001f);
            Assert.AreEqual(0f, Worn(e => e.SetBlock(true)), 0.001f);
        }

        [Test]
        public void TheGuard_ComesBackWhenLeftAlone_MoreSlowlyTheMoreHurtTheEnemy()
        {
            float Recovered(bool hurt)
            {
                _events.Clear();
                EnemyDefinition dummy = Dummy();
                dummy.MaxHealth = 200f;
                DuelEngine engine = Fight(dummy);
                if (hurt)
                {
                    engine.AttackPress();
                    Advance(engine, GameConfig.HeavyAttackChargeSeconds + Step);
                    engine.AttackRelease();                               // staggers it
                    while (engine.Front.IsOpen)
                    {
                        engine.Slash(SlashDirection.Left);
                        engine.Tick(Step);
                    }
                    Assert.Less(engine.Front.HpFraction, 0.8f);
                }
                Advance(engine, 15f);                                     // long enough for a full guard either way
                Assert.AreEqual(GameConfig.EnemyGuardMax, engine.Front.Guard, 0.001f);

                engine.Slash(SlashDirection.Up);
                float worn = engine.Front.Guard;
                Advance(engine, GameConfig.GuardRecoverDelaySeconds * 0.5f);
                Assert.AreEqual(worn, engine.Front.Guard, 0.001f, "not before the delay");
                Advance(engine, GameConfig.GuardRecoverDelaySeconds * 0.5f + 0.3f);
                return engine.Front.Guard - worn;
            }

            float healthy = Recovered(false), hurt = Recovered(true);
            Assert.Greater(healthy, 0f);
            Assert.Greater(healthy, hurt);
        }

        [Test]
        public void SteppingBack_GivesTheEnemySomeGuardBack()
        {
            DuelEngine engine = Fight(Dummy());
            engine.Slash(SlashDirection.Left);
            float worn = engine.Front.Guard;
            Advance(engine, GameConfig.DeflectRecoverSeconds);
            engine.Evade(Evasion.Back);
            Assert.AreEqual(System.Math.Min(GameConfig.EnemyGuardMax, worn + GameConfig.StepBackGuardReturn), engine.Front.Guard, 0.001f);
        }

        // ── After a string ────────────────────────────────────────────────────

        [Test]
        public void AStringWhoseLastBlowMissed_LeavesTheEnemyOffBalance()
        {
            DuelEngine engine = Fight(Swordsman(Blow(StrikeSide.Left), Blow(StrikeSide.Overhead)));
            EvadeNext(engine, Evasion.Duck);
            EvadeNext(engine, Evasion.Left);
            Assert.IsTrue(Last(DuelEventType.StringEnded).Flag);
            Assert.AreEqual(EnemyState.Recover, engine.Front.State);
            Assert.AreEqual(GameConfig.StringRecoverSeconds, Last(DuelEventType.OpeningStarted).Amount, 0.001f);
        }

        [Test]
        public void AStringThatWasOnlyGuarded_EarnsNoOpening()
        {
            DuelEngine engine = Fight(Swordsman(Blow(StrikeSide.Left), Blow(StrikeSide.Overhead)));
            engine.SetBlock(true);
            Until(engine, DuelEventType.StringEnded);
            Assert.IsFalse(Last(DuelEventType.StringEnded).Flag);
            Assert.IsFalse(Has(DuelEventType.OpeningStarted));
            Assert.AreEqual(EnemyState.Idle, engine.Front.State);
        }

        [Test]
        public void AStringThatLandedABlow_EarnsNoOpening_EvenIfItsLastMissed()
        {
            DuelEngine engine = Fight(Swordsman(Blow(StrikeSide.Left), Blow(StrikeSide.Overhead, 0.8f)));
            Until(engine, DuelEventType.StrikeHitPlayer);
            EvadeNext(engine, Evasion.Left);
            Assert.IsTrue(Has(DuelEventType.StrikeDodged));
            Assert.IsFalse(Has(DuelEventType.OpeningStarted));
        }

        // ── Attacking at any moment ───────────────────────────────────────────

        [Test]
        public void ASlashAtTheGuard_DoesNoDamage_ButWearsIt()
        {
            DuelEngine engine = Fight(Dummy());
            engine.Slash(SlashDirection.Left);
            Assert.AreEqual(engine.Front.MaxHp, engine.Front.Hp, 0.001f);
            Assert.AreEqual(GameConfig.EnemyGuardMax - GameConfig.GuardWearSlash, engine.Front.Guard, 0.001f);
            Assert.AreEqual((int)GuardWear.Press, Last(DuelEventType.GuardWorn).Detail);
            Assert.AreEqual((int)SlashDirection.Left, Last(DuelEventType.AttackDeflected).Count);
        }

        [Test]
        public void TheEnemy_StepsOutOfAnAttackThatRepeatsTheLast()
        {
            DuelEngine engine = Fight(Dummy());
            engine.Slash(SlashDirection.Left);
            UntilFree(engine);
            engine.Slash(SlashDirection.Left);
            Assert.IsTrue(Has(DuelEventType.AttackSlipped));
            Assert.AreEqual(GameConfig.EnemyGuardMax - GameConfig.GuardWearSlash, engine.Front.Guard, 0.001f, "only the first one wore it");
            Assert.Greater(GameConfig.WhiffRecoverSeconds, GameConfig.DeflectRecoverSeconds, "and missing costs time");
        }

        [Test]
        public void AGreedyThirdAttack_IsKnockedAway_AndTheEnemyStrikesBackAtOnce()
        {
            DuelEngine engine = Fight(Dummy());
            engine.Slash(SlashDirection.Left);
            UntilFree(engine);
            engine.Slash(SlashDirection.Right);
            UntilFree(engine);
            Assert.AreEqual(2, CountOf(DuelEventType.AttackDeflected));

            engine.Slash(SlashDirection.Up);
            Assert.IsTrue(Has(DuelEventType.AttackParried));
            Assert.IsTrue(engine.IsReeling);
            Assert.IsFalse(engine.CanDodge);
            Advance(engine, GameConfig.RiposteDelaySeconds + Step);
            Assert.AreEqual(EnemyState.Telegraph, engine.Front.State, "the enemy that would have waited strikes now");
            Advance(engine, GameConfig.PlayerParriedSeconds);
            Assert.IsTrue(engine.CanDodge, "the player is free again before that blow lands");
            Assert.AreEqual(0, CountOf(DuelEventType.StrikeHitPlayer));
        }

        [Test]
        public void AnAttackEarlyInAWindup_LandsAtReducedDamage_AndTheBlowStillComes()
        {
            DuelEngine engine = Fight(Swordsman(Blow(StrikeSide.Overhead, 0.9f)));
            ToImpact(engine, 0.8f);
            float before = engine.Front.Hp;
            engine.Slash(SlashDirection.Left);
            Assert.AreEqual(Slash * GameConfig.TradeDamageFraction, before - engine.Front.Hp, 0.001f);
            Assert.IsTrue(Last(DuelEventType.PlayerSlashHit).Flag);
            Assert.AreEqual(GameConfig.EnemyGuardMax - GameConfig.GuardWearTrade, engine.Front.Guard, 0.001f);
            Until(engine, DuelEventType.StrikeHitPlayer);
        }

        [Test]
        public void ASwipeIntoABlowAboutToLand_IsTheParryAttempt_AndHitsNothing()
        {
            DuelEngine engine = Fight(Swordsman(Blow(StrikeSide.Overhead, 0.9f)));
            ToImpact(engine, 0.15f);
            float before = engine.Front.Hp;
            engine.Slash(SlashDirection.Left);       // the wrong way
            Assert.AreEqual(before, engine.Front.Hp, 0.001f);
            Assert.IsTrue(Last(DuelEventType.AttackDeflected).Flag);
            Until(engine, DuelEventType.StrikeHitPlayer);
        }

        // ── Openings: combo, finisher, killing blow ───────────────────────────

        [Test]
        public void EachAttackInAnOpening_IsAStepOfTheCombo_WithItsDirection()
        {
            DuelEngine engine = Fight(Swordsman(Blow(StrikeSide.Left), Blow(StrikeSide.Right), Blow(StrikeSide.Overhead),
                                                Blow(StrikeSide.Low), Blow(StrikeSide.Thrust)));
            BreakGuard(engine);
            var directions = new[] { SlashDirection.Left, SlashDirection.Up, SlashDirection.Right };
            for (int i = 0; i < directions.Length; i++)
            {
                UntilFree(engine);
                engine.Slash(directions[i]);
                DuelEvent hit = Last(DuelEventType.PlayerSlashHit);
                Assert.AreEqual(i + 1, hit.Count);
                Assert.AreEqual((int)directions[i], hit.Detail);
                Assert.IsFalse(hit.Flag);
                Assert.AreEqual(Slash, hit.Amount, 0.001f);
            }
            Assert.AreEqual(3, engine.Front.Combo);
        }

        [Test]
        public void SlashesInAnOpening_ChainWithoutAGap_WhenSwipedEarly()
        {
            DuelEngine engine = Fight(Swordsman(Blow(StrikeSide.Left), Blow(StrikeSide.Right), Blow(StrikeSide.Overhead),
                                                Blow(StrikeSide.Low), Blow(StrikeSide.Thrust)));
            BreakGuard(engine);
            UntilFree(engine);
            var directions = new[] { SlashDirection.Left, SlashDirection.Up, SlashDirection.Right, SlashDirection.Down };
            int next = 0;
            float start = engine.Time;
            // A swipe every 0.25 s against a 0.3 s recovery: each is made early and none is lost.
            for (float t = 0f; next < directions.Length; t += Step)
            {
                if (t >= next * 0.25f) engine.Slash(directions[next++]);
                engine.Tick(Step);
            }
            Advance(engine, GameConfig.SlashRecoverSeconds);
            Assert.AreEqual(4, CountOf(DuelEventType.PlayerSlashHit));
            Assert.AreEqual(4, engine.Front.Combo);
        }

        [Test]
        public void TheFinisher_IsTheSlashThatEndsACombo_AndThrowsTheEnemyBack()
        {
            DuelEngine engine = Fight(Swordsman(Blow(StrikeSide.Left), Blow(StrikeSide.Right), Blow(StrikeSide.Overhead),
                                                Blow(StrikeSide.Low), Blow(StrikeSide.Thrust)));
            BreakGuard(engine);
            UntilFree(engine);
            engine.Slash(SlashDirection.Left);
            UntilFree(engine);
            engine.Slash(SlashDirection.Up);
            Assert.IsFalse(Has(DuelEventType.Finisher), "not while the opening has time left");

            while (engine.Front.OpeningTimeLeft > GameConfig.FinisherWindowSeconds) engine.Tick(Step);
            engine.Slash(SlashDirection.Right);

            DuelEvent finisher = Last(DuelEventType.Finisher);
            Assert.AreEqual(DuelEventType.Finisher, finisher.Type);
            Assert.AreEqual((int)SlashDirection.Right, finisher.Detail);
            Assert.AreEqual(Slash * GameConfig.FinisherDamageMultiplier, finisher.Amount, 0.001f);
            Assert.IsTrue(Has(DuelEventType.OpeningEnded), "the opening ends on the finisher");
            Assert.AreEqual(EnemyState.Idle, engine.Front.State);
            Assert.AreEqual(GameConfig.EnemyGuardMax, engine.Front.Guard, 0.001f);

            _events.Clear();
            Advance(engine, GameConfig.StringGapSeconds + Step);
            Assert.IsTrue(Has(DuelEventType.StringStarted), "and the next exchange follows straight away");
        }

        [Test]
        public void ASlashLateInAnOpening_IsNoFinisher_WithoutAComboBehindIt()
        {
            DuelEngine engine = Fight(Swordsman(Blow(StrikeSide.Left), Blow(StrikeSide.Right), Blow(StrikeSide.Overhead),
                                                Blow(StrikeSide.Low), Blow(StrikeSide.Thrust)));
            BreakGuard(engine);
            while (engine.Front.OpeningTimeLeft > GameConfig.FinisherWindowSeconds) engine.Tick(Step);
            engine.Slash(SlashDirection.Right);
            Assert.IsFalse(Has(DuelEventType.Finisher));
            Assert.Greater(GameConfig.FinisherMinCombo, 0);
        }

        [Test]
        public void TheKillingBlow_IsRaisedBeforeTheDeath_WithItsDirection()
        {
            EnemyDefinition enemy = Swordsman(Slash * 0.5f, String("only", Blow(StrikeSide.Left)));
            DuelEngine engine = Fight(enemy);
            EvadeNext(engine, Evasion.Duck);
            Assert.IsTrue(engine.Front.IsOpen);
            engine.Slash(SlashDirection.Down);

            int killing = _events.FindIndex(e => e.Type == DuelEventType.KillingBlow);
            int died    = _events.FindIndex(e => e.Type == DuelEventType.EnemyDied);
            Assert.GreaterOrEqual(killing, 0);
            Assert.Less(killing, died);
            Assert.AreEqual((int)SlashDirection.Down, _events[killing].Detail);
            Assert.IsTrue(_events[killing].Flag, "it was the last enemy");
            Assert.AreEqual(DuelOutcome.Won, engine.Outcome);
        }

        [Test]
        public void NoBlowGivesLessThanTheShortestTell_AtTheHighestRating()
        {
            var setup = new DuelSetup { PlayerElement = Element.Water, ScaleToBuild = true, Seed = 3, PlayerHp = 1e6f, PlayerMaxHp = 1e6f };
            EnemyDefinition enemy = Swordsman(Blow(StrikeSide.Left, 0.3f), Blow(StrikeSide.Right, 0.2f));
            enemy.TempoFactor = 1.5f;
            enemy.DamageFactor = 0.0001f;
            setup.AddEnemy(enemy, GameConfig.RatingMax + 5, EnemyRank.Standard);
            var engine = new DuelEngine(setup, null);
            engine.OnEvent += _events.Add;
            Assert.AreEqual(GameConfig.RatingMax, engine.Front.Rating);
            for (int guard = 0; guard < 600 && CountOf(DuelEventType.TelegraphStarted) < 2; guard++) engine.Tick(Step);
            Assert.AreEqual(2, CountOf(DuelEventType.TelegraphStarted));
            foreach (DuelEvent blow in _events.FindAll(e => e.Type == DuelEventType.TelegraphStarted))
                Assert.GreaterOrEqual(blow.Amount, GameConfig.MinTellSeconds - 0.0001f);
        }

        // ── Input kept through a change of state, at any frame time ───────────

        [Test]
        public void AKeptSwipe_MeetsTheBlowWhereItIsNow_NotWhereTheFrameBegan()
        {
            // Free again 0.2 to 0.29 s before contact, so the kept swipe is a parry and never a trade as well.
            for (float lead = 0.50f; lead < 0.59f; lead += 0.005f)
                foreach (float step in new[] { 0.004f, Step, 0.05f, 0.07f, 0.2f })
                {
                    _events.Clear();
                    DuelEngine engine = Fight(Swordsman(Blow(StrikeSide.Overhead, 0.9f)));
                    ToImpact(engine, 0.6f);
                    engine.Tick(engine.Front.SecondsToImpact - lead);
                    engine.Slash(SlashDirection.Left);
                    engine.Tick(lead - 0.43f);
                    engine.Slash(SlashDirection.Up);
                    for (float t = 0f; t < 0.6f; t += step) engine.Tick(step);

                    Assert.AreEqual(1, CountOf(DuelEventType.PlayerSlashHit), $"lead {lead}, step {step}");
                    Assert.AreEqual(1, CountOf(DuelEventType.StrikeParried), $"lead {lead}, step {step}");
                }
        }

        [Test]
        public void AKeptSwipe_FollowsAParryAtOnce_HoweverLongTheFrame()
        {
            DuelEngine engine = Fight(Swordsman(Blow(StrikeSide.Left), Blow(StrikeSide.Right, 0.9f)));
            ToImpact(engine, 0.15f);
            engine.Slash(SlashDirection.Left);
            engine.Slash(SlashDirection.Up);
            float parried = 0f, slashed = 0f;
            engine.OnEvent += e =>
            {
                if (e.Type == DuelEventType.StrikeParried) parried = engine.Time;
                if (e.Type == DuelEventType.PlayerSlashHit) slashed = engine.Time;
            };
            engine.Tick(0.5f);
            Assert.Greater(slashed, 0f, "lost");
            Assert.AreEqual(parried, slashed, 0.002f);
        }

        [Test]
        public void AGuardHeldThroughAnEvasion_IsPerfectForTheSameMoment_HoweverLongTheFrame()
        {
            foreach (float step in new[] { 0.004f, Step, 0.3f })
            {
                _events.Clear();
                DuelEngine engine = Fight(Swordsman(Blow(StrikeSide.Overhead, 0.9f)));
                ToImpact(engine, 0.7f);
                engine.Tick(engine.Front.SecondsToImpact - 0.68f);
                engine.Evade(Evasion.Left);
                engine.Tick(0.2f);                                    // 0.48 s left; the evasion has 0.2 s to run
                engine.Slash(SlashDirection.Left);                    // recovering past the end of the evasion
                engine.SetBlock(true);
                for (float t = 0f; t < 0.5f; t += step) engine.Tick(step);
                Assert.IsTrue(Has(DuelEventType.StrikeBlocked), $"step {step}: the guard had been up for over {GameConfig.PerfectBlockWindow} s");
                Assert.IsFalse(Has(DuelEventType.StrikePerfectBlocked), $"step {step}");
            }
        }

        [Test]
        public void TheGuard_RecoversTheSame_HoweverLongTheFrame()
        {
            float After(float step)
            {
                DuelEngine engine = Fight(Dummy());
                engine.Slash(SlashDirection.Left);
                for (int i = 0; i < (int)System.Math.Round(1.8f / step); i++) engine.Tick(step);
                return engine.Front.Guard;
            }
            Assert.AreEqual(After(0.01f), After(0.6f), 0.05f);
        }

        [Test]
        public void AHeavyPressedDuringARecovery_ChargesAsSoonAsThePlayerIsFree_WhileItIsHeld()
        {
            DuelEngine engine = Fight(Dummy());
            engine.Slash(SlashDirection.Left);
            engine.AttackPress();
            Advance(engine, GameConfig.DeflectRecoverSeconds + Step);
            Assert.IsTrue(engine.IsCharging, "the key is still down");
            Assert.AreEqual(1, CountOf(DuelEventType.ChargeStarted));

            _events.Clear();
            DuelEngine tapped = Fight(Dummy());
            tapped.Slash(SlashDirection.Left);
            tapped.AttackPress();
            tapped.AttackRelease();
            Advance(tapped, GameConfig.DeflectRecoverSeconds + Step);
            Assert.IsFalse(tapped.IsCharging, "let go before it began");
        }

        [Test]
        public void RaisingTheGuard_ReplacesAKeptAttack()
        {
            DuelEngine engine = Fight(Dummy());
            engine.Slash(SlashDirection.Left);
            Advance(engine, 0.12f);
            engine.Slash(SlashDirection.Right);
            engine.SetBlock(true);
            Advance(engine, 0.1f);
            Assert.IsTrue(engine.IsBlocking);
            engine.SetBlock(false);
            Advance(engine, 0.5f);
            Assert.AreEqual(1, CountOf(DuelEventType.AttackDeflected), "the older swipe comes out after the guard");
        }

        [Test]
        public void AfterAnAttackIsKnockedAway_TheNextBlowCanStillBeAnswered_AtTheHighestRating()
        {
            var setup = new DuelSetup { PlayerElement = Element.Water, ScaleToBuild = true, Seed = 3 };
            EnemyDefinition enemy = Swordsman(100000f);             // no strings: it waits long enough to be pressed three times
            enemy.Behaviours  = new[] { AttackLibrary.SpiralBurst };
            enemy.TempoFactor = 1.25f;
            setup.AddEnemy(enemy, GameConfig.RatingMax + 5, EnemyRank.Standard);
            var engine = new DuelEngine(setup, null);
            engine.OnEvent += _events.Add;
            for (int i = 0; i < 6000 && !Has(DuelEventType.AttackParried); i++)
            {
                if (engine.Front.State == EnemyState.Idle && engine.CanAct) engine.Slash((SlashDirection)(i % 4));
                engine.Tick(Step);
            }
            Assert.IsTrue(Has(DuelEventType.AttackParried), "never greedy enough");
            _events.Clear();
            for (int i = 0; i < 60 && !Has(DuelEventType.StrikeDodged) && !Has(DuelEventType.StrikeHitPlayer); i++)
            {
                if (engine.Front.State == EnemyState.Telegraph && !Has(DuelEventType.PlayerDodged)) engine.Evade(Evasion.Duck);
                engine.Tick(Step);
            }
            Assert.IsTrue(Has(DuelEventType.StrikeDodged), "the blow landed before the player could move");
        }

        // ── The guard and death at the same instant ───────────────────────────

        [Test]
        public void AParryThatKills_AsTheGuardWouldBreak_IsADeathAndNoOpening()
        {
            EnemyDefinition enemy = Swordsman(100000f, String("only", Blow(StrikeSide.Left), Blow(StrikeSide.Right),
                                                              Blow(StrikeSide.Overhead), Blow(StrikeSide.Low)));
            float counter = Slash * GameConfig.CounterDamageMultiplier;
            int parries = (int)(GameConfig.EnemyGuardMax / GameConfig.GuardWearParry);
            enemy.MaxHealth = counter * (parries - 0.5f);
            DuelEngine engine = Fight(enemy);
            for (int i = 0; i < parries; i++) ParryNext(engine);

            Assert.AreEqual(DuelOutcome.Won, engine.Outcome);
            Assert.IsFalse(Has(DuelEventType.GuardBroken));
            Assert.IsFalse(Has(DuelEventType.OpeningStarted));
            Assert.AreEqual(1, CountOf(DuelEventType.EnemyDied));
            Assert.AreEqual(1, CountOf(DuelEventType.Won));
        }
    }
}
