using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Traits;

namespace Fenrir.Tests.EditMode
{
    /// <summary>The caster at its edges: two hands at once, inputs that cross, a guard, a hit or a frame in the middle of a cast.</summary>
    public class CasterEdgeTests
    {
        private const float Step = 1f / 60f;
        private const int Kindle = 1;

        private List<DuelEvent> _events;
        private List<BehaviorEvent> _signals;

        [SetUp]
        public void SetUp()
        {
            _events  = new List<DuelEvent>();
            _signals = new List<BehaviorEvent>();
        }

        private static string Shipped(string file, [CallerFilePath] string thisFile = "")
            => File.ReadAllText(Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", "StreamingAssets", "Config", file));

        private static ElementKit Fire() => CastingBook.Parse(Shipped("Casting.json")).KitFor(Element.Fire);

        private static EnemyDefinition Swordsman(float tell = 0.6f, float speed = 4.5f, float health = 100000f) => new EnemyDefinition
        {
            Id = "swordsman", DisplayName = "Swordsman", Element = Element.Lightning,
            MaxHealth = health, BaseAttack = 10f, MoveSpeed = speed,
            Strings = new[] { new AttackPattern("only", new[] { new Strike(StrikeSide.Left, tell, 1f) }) },
        };

        /// <summary>An enemy that stalks for three seconds and then takes as long again over its blow.</summary>
        private static EnemyDefinition Idler(float health = 100000f) => Swordsman(tell: 3f, speed: 0.001f, health: health);

        private DuelEngine Fight(EnemyDefinition enemy, float? energy = null, float guard = 1f, float? hp = null)
        {
            var setup = new DuelSetup
            {
                PlayerElement = Element.Fire, PlayerLevel = 5, Seed = 7, Kit = Fire(), CasterEnergy = energy, EnemyGuardStart = guard,
            };
            if (hp is float health) setup.PlayerHp = health;
            setup.Enemies.Add(enemy);
            setup.Spells.AddRange(SpellBook.Parse(Shipped("Spells.json")).ForElement(Element.Fire));
            var engine = new DuelEngine(setup, _signals.Add);
            engine.OnEvent += _events.Add;
            return engine;
        }

        private static void Advance(DuelEngine engine, float seconds, float step = Step)
        {
            for (float left = seconds; left > 1e-5f; left -= step) engine.Tick(Math.Min(step, left));
        }

        private int Count(DuelEventType type) => _events.FindAll(e => e.Type == type).Count;
        private DuelEvent Last(DuelEventType type) => _events.FindLast(e => e.Type == type);

        private static void BreakGuard(DuelEngine engine)
        {
            engine.Bolt();
            Advance(engine, 0.8f);
            Assert.IsTrue(engine.Front.IsOpen, "the guard should be broken");
        }

        private void UntilHit(DuelEngine engine)
        {
            int before = Count(DuelEventType.StrikeHitPlayer);
            while (Count(DuelEventType.StrikeHitPlayer) == before) engine.Tick(Step);
        }

        // ── Energy ────────────────────────────────────────────────────────────

        [Test]
        public void AHeldGuardAllowsNoDrawingAfterASpellLetGoTooEarly()
        {
            DuelEngine engine = Fight(Idler(), energy: 0f);
            engine.Choose(Hand.Right, Kindle);
            engine.HandPress(Hand.Right);
            Advance(engine, 0.3f);
            engine.SetBlock(true);
            engine.HandPress(Hand.Right);
            Advance(engine, 0.3f);
            engine.HandRelease(Hand.Right);
            engine.Channel(true);
            Advance(engine, 1.2f);
            Assert.IsFalse(engine.IsBlocking && engine.IsChannelling);
            Assert.AreEqual(0f, engine.Energy);
        }

        // ── Two hands, crossing inputs ────────────────────────────────────────

        [TestCase(true)]
        [TestCase(false)]
        public void AFlickMadeWhileReelingIsASweepAndNotABolt(bool letGoBeforeFree)
        {
            DuelEngine engine = Fight(Swordsman(tell: 0.5f));
            UntilHit(engine);
            Advance(engine, 0.1f);
            Assert.IsTrue(engine.IsReeling);
            engine.HandPress(Hand.Right);
            engine.HandFlick(Hand.Right, CastWay.Left);
            if (letGoBeforeFree) engine.HandRelease(Hand.Right);
            Advance(engine, 0.15f);
            engine.HandRelease(Hand.Right);
            Advance(engine, 0.6f);
            Assert.AreEqual(1, Count(DuelEventType.CastReleased));
            Assert.AreEqual((int)CastShape.Sweep, Last(DuelEventType.CastReleased).Detail);
        }

        [Test]
        public void AHeldPressThatDriftsThrowsNoSweepAfterThePour()
        {
            DuelEngine engine = Fight(Idler(), guard: 0.01f);
            BreakGuard(engine);
            _events.Clear();
            engine.HandPress(Hand.Right);
            Advance(engine, 0.7f);
            Assert.IsTrue(engine.IsStreaming);
            Assert.IsFalse(engine.HandFlick(Hand.Right, CastWay.Left));
            engine.HandRelease(Hand.Right);
            Advance(engine, 0.8f);
            Assert.AreEqual(0, Count(DuelEventType.CastReleased));
        }

        [TestCase(0, false)]   // it pours
        [TestCase(1, false)]   // it gathers a spell
        [TestCase(0, true)]    // both hands gather the great cast
        public void AFlickThatCameTooLateNeverFiresAfterTheHold(int slot, bool bothHands)
        {
            foreach (Hand hand in new[] { Hand.Left, Hand.Right })
            {
                _events.Clear();
                DuelEngine engine = Fight(Idler());
                engine.Choose(hand, slot);
                engine.HandPress(hand);
                if (bothHands) engine.HandPress(hand == Hand.Left ? Hand.Right : Hand.Left);
                Advance(engine, 0.24f, 0.004f);
                Assert.IsFalse(engine.HandFlick(hand, CastWay.Left));
                Advance(engine, 0.05f);
                engine.HandRelease(hand);
                Advance(engine, 0.8f);
                Assert.AreEqual(0, Count(DuelEventType.CastReleased), hand.ToString());
            }
        }

        [Test]
        public void LettingATapGoDoesNotReplaceAKeptEvasion()
        {
            DuelEngine engine = Fight(Idler());
            engine.Bolt(Hand.Right);
            Advance(engine, 0.15f);
            engine.HandPress(Hand.Right);
            Assert.IsFalse(engine.CanDodge);
            engine.Evade(Evasion.Left);
            engine.HandRelease(Hand.Right);
            Advance(engine, 0.3f);
            Assert.AreEqual(1, Count(DuelEventType.PlayerDodged));
        }

        [Test]
        public void OnlyTheHandWithTheWeaponLetsItsHeavyCutGo()
        {
            DuelEngine engine = Fight(Idler());
            engine.Conjure(Hand.Right);
            Advance(engine, 0.5f);
            engine.HandPress(Hand.Right);
            Advance(engine, 0.5f);
            Assert.IsTrue(engine.Hands.GatheringGreat);
            engine.HandPress(Hand.Left);
            engine.HandRelease(Hand.Left);
            Assert.IsTrue(engine.Hands.GatheringGreat);
        }

        [Test]
        public void APourStopsWhenLetGoWhileTheOtherHandGathersItsHeavyCut()
        {
            DuelEngine engine = Fight(Idler());
            engine.Conjure(Hand.Right);
            Advance(engine, 0.5f);
            engine.HandPress(Hand.Left);
            engine.HandPress(Hand.Right);
            Advance(engine, 0.7f);
            Assert.IsTrue(engine.IsStreaming);
            float energy = engine.Energy;
            engine.HandRelease(Hand.Left);
            Assert.IsFalse(engine.IsStreaming);
            Assert.IsTrue(engine.Hands.GatheringGreat);
            Advance(engine, 1f);
            Assert.AreEqual(energy, engine.Energy);
        }

        [Test]
        public void AStepBackWhilePouringAlsoDropsTheOtherHandsSpell()
        {
            DuelEngine engine = Fight(Idler());
            engine.Choose(Hand.Left, Kindle);
            engine.HandPress(Hand.Left);
            engine.HandPress(Hand.Right);
            Advance(engine, 0.4f);
            Assert.IsTrue(engine.IsStreaming);
            Assert.AreEqual(HandState.Gathering, engine.Hands.StateOf(Hand.Left));
            engine.Evade(Evasion.Back);
            Assert.IsFalse(engine.IsStreaming);
            Assert.IsNull(engine.Hands.InHand(Hand.Left));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void APourThatHasEndedDoesNotHoldBackAStep(bool letGo)
        {
            DuelEngine engine = Fight(Idler());
            engine.HandPress(Hand.Right);
            Advance(engine, GameConfig.StreamAfterSeconds + (letGo ? 0.6f : 1.62f), 0.01f);
            if (letGo) engine.HandRelease(Hand.Right);
            Assert.IsFalse(engine.IsStreaming);
            Assert.IsTrue(engine.CanDodge);
        }

        /// <summary>A sidestep that evades nothing, from the press to being free again.</summary>
        private static float SidestepSeconds
            => GameConfig.EvasionProtectTo[(int)Evasion.Left] + GameConfig.EvasionRiseSeconds[(int)Evasion.Left];

        [Test]
        public void ASpellIsCarriedThroughOneStepOnlyAlsoWhilePouring()
        {
            DuelEngine engine = Fight(Idler());
            engine.Choose(Hand.Left, Kindle);
            engine.HandPress(Hand.Left);
            engine.HandPress(Hand.Right);
            Advance(engine, 0.4f);
            engine.Evade(Evasion.Left);
            Assert.IsNotNull(engine.Hands.InHand(Hand.Left));
            Advance(engine, SidestepSeconds + 0.02f);
            engine.Evade(Evasion.Right);
            Assert.IsNull(engine.Hands.InHand(Hand.Left));
        }

        [Test]
        public void ForgettingThePressesOfAReadyGreatCastCostsNothing()
        {
            DuelEngine engine = Fight(Idler());
            engine.HandPress(Hand.Left);
            engine.HandPress(Hand.Right);
            Advance(engine, 1.1f);
            Assert.IsTrue(engine.Hands.GreatReady);
            engine.HandForget(Hand.Left);
            engine.HandForget(Hand.Right);
            Advance(engine, 0.8f);
            Assert.AreEqual(GameConfig.EnergyMax, engine.Energy);
            Assert.AreEqual(0, Count(DuelEventType.CastReleased));
            Assert.IsTrue(engine.Hands.BothFree);
        }

        // ── Never a swallowed input ───────────────────────────────────────────

        [Test]
        public void DrawingAskedForAMomentTooEarlyBegins()
        {
            DuelEngine engine = Fight(Idler(), energy: 0f);
            engine.Bolt();
            Advance(engine, 0.2f);
            engine.Channel(true);
            Advance(engine, 0.3f);
            Assert.IsTrue(engine.IsChannelling);
        }

        [Test]
        public void DrawingHeldThroughAStepBeginsWhenItEnds()
        {
            DuelEngine engine = Fight(Idler(), energy: 0f);
            engine.Evade(Evasion.Left);
            Assert.IsTrue(engine.Channel(true));
            Advance(engine, SidestepSeconds - 0.02f);
            Assert.IsFalse(engine.IsChannelling);
            Advance(engine, 0.04f);
            Assert.IsTrue(engine.IsChannelling);
        }

        [Test]
        public void DrawingLetGoBeforeItCouldBeginDoesNotBegin()
        {
            DuelEngine engine = Fight(Idler(), energy: 0f);
            engine.Bolt();
            Advance(engine, 0.2f);
            engine.Channel(true);
            engine.Channel(false);
            Advance(engine, 0.3f);
            Assert.IsFalse(engine.IsChannelling);
        }

        [Test]
        public void ConjuringWithABusyHandHappensWhenItIsFree()
        {
            DuelEngine engine = Fight(Idler());
            engine.Bolt(Hand.Right);
            Advance(engine, 0.2f);
            engine.Conjure(Hand.Right);
            Advance(engine, 0.3f);
            Assert.IsTrue(engine.IsArmed);
        }

        [Test]
        public void ASpellCanBeChosenWhileTheHandRecovers()
        {
            DuelEngine engine = Fight(Idler());
            engine.Bolt(Hand.Right);
            Advance(engine, 0.2f);
            Assert.IsTrue(engine.Choose(Hand.Right, Kindle));
        }

        [Test]
        public void ASpellChosenWhileTheHandCastsIsKept()
        {
            DuelEngine engine = Fight(Idler());
            engine.Bolt(Hand.Right);
            Advance(engine, 0.05f);
            Assert.IsTrue(engine.ChooseNext(Hand.Right));
            Assert.AreEqual(0, engine.Hands.ChoiceOf(Hand.Right));
            engine.HandPress(Hand.Right);                       // the next press, already waiting, is for the new spell
            Advance(engine, 0.2f);
            Assert.AreEqual(Kindle, engine.Hands.ChoiceOf(Hand.Right));
            Assert.AreEqual(1, Count(DuelEventType.SpellChosen));
            Advance(engine, 0.5f);
            Assert.IsFalse(engine.IsStreaming);
            Assert.AreEqual(HandState.Gathering, engine.Hands.StateOf(Hand.Right));
        }

        [Test]
        public void ASpellChosenDuringALongPourIsForgottenAfterTheUsualTime()
        {
            DuelEngine engine = Fight(Idler());
            engine.HandPress(Hand.Right);
            Advance(engine, 0.4f);
            engine.ChooseNext(Hand.Right);
            Advance(engine, GameConfig.InputBufferSeconds + 0.05f);
            engine.HandRelease(Hand.Right);
            Advance(engine, 0.5f);
            Assert.AreEqual(0, engine.Hands.ChoiceOf(Hand.Right));
        }

        // ── Weapon ────────────────────────────────────────────────────────────

        [Test]
        public void AWeaponWhoseLastCutIsKnockedAwayIsGone()
        {
            DuelEngine engine = Fight(Swordsman(tell: 1f), hp: 100f);
            engine.Conjure();
            Advance(engine, 0.5f);
            while (engine.Hands.WeaponUsesLeft > 1)
            {
                if (engine.PlayerHp < 50f) engine.Evade(Evasion.Right);
                engine.Bolt();
                Advance(engine, 0.5f);
            }
            while (engine.Front.State != EnemyState.Telegraph) engine.Tick(Step);
            while (engine.Front.State == EnemyState.Telegraph && engine.Front.SecondsToImpact > 0.11f) engine.Tick(0.002f);
            engine.Bolt();
            UntilHit(engine);
            Assert.IsTrue(_events.Exists(e => e.Type == DuelEventType.CastEnded && e.Count == (int)CastEnd.Broken), "the cut should be knocked away");
            Assert.AreEqual(0f, engine.WeaponLeft);
            Assert.IsFalse(engine.IsArmed);
        }

        [Test]
        public void PouringAtDeathsDoorCountsAsAttacking()
        {
            DuelEngine engine = Fight(Idler(), hp: 8f);
            while (engine.Front.State != EnemyState.Telegraph) engine.Tick(Step);
            Advance(engine, 1.9f);
            engine.HandPress(Hand.Right);
            Advance(engine, 2f);
            Assert.AreEqual(DuelOutcome.Lost, engine.Outcome);
            Assert.AreEqual(1, Count(DuelEventType.SpellCast));
            Assert.AreEqual(Fenrir.Entities.Player.PlayerDeathType.Sacrifice, engine.Result.DeathType);
        }

        // ── What is told ──────────────────────────────────────────────────────

        [Test]
        public void AKillingPourReportsNoDirection()
        {
            DuelEngine engine = Fight(Idler(health: 60f), guard: 0.01f);
            engine.Sweep(CastWay.Rising);
            Advance(engine, 0.8f);
            Assert.IsTrue(engine.Front.IsOpen);
            engine.HandPress(Hand.Right);
            Advance(engine, 1.9f);
            Assert.AreEqual(DuelOutcome.Won, engine.Outcome);
            Assert.AreEqual(-1, Last(DuelEventType.KillingBlow).Detail);
        }

        // ── Any frame time ────────────────────────────────────────────────────

        [TestCase(CastShape.Bolt)]
        [TestCase(CastShape.Sweep)]
        [TestCase(CastShape.Great)]
        [TestCase(CastShape.Stream)]
        public void ACastLandsAtTheSameInstantAtAnyFrameTime(CastShape shape)
        {
            float slow = LandsAt(shape, 0.12f), quick = LandsAt(shape, 0.004f);
            Assert.AreEqual(quick, slow, 0.005f);
        }

        private float LandsAt(CastShape shape, float step)
        {
            _events.Clear();
            DuelEngine engine = Fight(Idler());
            float at = -1f;
            engine.OnEvent += e =>
            {
                if (at < 0f && (e.Type == DuelEventType.CastLanded || e.Type == DuelEventType.SpellLanded)) at = engine.Time;
            };
            if (shape == CastShape.Bolt) engine.Bolt();
            else if (shape == CastShape.Sweep) engine.Sweep(CastWay.Left);
            else engine.HandPress(Hand.Right);
            if (shape == CastShape.Great) engine.HandPress(Hand.Left);
            Advance(engine, 1.2f, step);
            engine.HandRelease(Hand.Right);
            Advance(engine, 0.96f, step);
            Assert.Greater(at, 0f);
            return at;
        }

        /// <summary>
        /// Random inputs, the same ones at the same instants, at a long frame and at a thirtieth of it:
        /// the same things happen at the same times. Where two things fall on one instant (a bolt kept
        /// through a hit lands exactly with a blow 0.42 s behind it) either may come first, and the two
        /// fights are compared no further.
        /// </summary>
        [Test]
        public void TheSameInputsGiveTheSameFightAtAnyFrameTime()
        {
            const float Beat = 0.1234f, OneInstant = 0.01f;
            int compared = 0;
            for (int seed = 0; seed < 60; seed++)
            {
                List<(float At, string What)> slow = Played(seed, Beat, 1), quick = Played(seed, Beat, 30);
                for (int i = 0; i < Math.Min(slow.Count, quick.Count); i++)
                {
                    if (slow[i].What != quick[i].What) break;
                    Assert.AreEqual(quick[i].At, slow[i].At, OneInstant,
                                    $"seed {seed} parts at event {i} of {quick.Count}: {quick[i]} | {slow[i]}");
                    compared++;
                }
            }
            Assert.Greater(compared, 15000);
        }

        private static List<(float At, string What)> Played(int seed, float beat, int frames)
        {
            var log = new List<(float, string)>();
            DuelEngine engine = RandomFight(seed);
            engine.OnEvent += e =>
            {
                if (e.Type != DuelEventType.HandsChanged && e.Type != DuelEventType.RangeChanged)
                    log.Add((engine.Time, $"{e.Type} {e.Side} {e.Detail} {e.Count} {e.Flag} {Math.Round(engine.Energy)}"));
            };
            var random = new Random(seed);
            for (int i = 0; i < 300; i++)
            {
                RandomInput(engine, random);
                for (int f = 0; f < frames; f++) engine.Tick(beat / frames);
            }
            return log;
        }

        private static DuelEngine RandomFight(int seed)
        {
            // Both live long enough for every kind of moment to come up.
            var setup = new DuelSetup
            {
                PlayerElement = Element.Fire, PlayerLevel = 5, Seed = seed, Kit = Fire(), PlayerMaxHp = 20000f, PlayerHp = 20000f,
            };
            EnemyDefinition enemy = EnemyRoster.Parse(Shipped("EnemyDefinitions.json")).Get("ash_revenant");
            enemy.MaxHealth = 20000f;
            setup.AddEnemy(enemy, 9, EnemyRank.Standard);
            setup.Spells.AddRange(SpellBook.Parse(Shipped("Spells.json")).ForElement(Element.Fire));
            return new DuelEngine(setup, null);
        }

        private static void RandomInput(DuelEngine engine, Random random)
        {
            var hand = (Hand)random.Next(2);
            var way  = (CastWay)random.Next(4);
            switch (random.Next(16))
            {
                case 0: case 1: case 2: engine.HandPress(hand); break;
                case 3: case 4: engine.HandRelease(hand); break;
                case 5: engine.HandFlick(hand, way); break;
                case 6: engine.Bolt(hand); break;
                case 7: engine.Sweep(way, hand); break;
                case 8: engine.ChooseNext(hand); break;
                case 9: engine.Conjure(hand); break;
                case 10: engine.Channel(true); break;
                case 11: engine.Channel(false); break;
                case 12: engine.Evade((Evasion)random.Next(4)); break;
                case 13: engine.SetBlock(true); break;
                case 14: engine.SetBlock(false); break;
            }
        }

        /// <summary>Whatever the hands do, energy only rises while the player draws, and nobody draws while stepping, guarding or casting.</summary>
        [Test]
        public void OnlyDrawingGivesEnergyWhateverIsPressed()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                DuelEngine engine = RandomFight(seed);
                var random = new Random(seed);
                float before = engine.Energy;
                engine.OnTick += () =>
                {
                    if (engine.IsChannelling)
                        Assert.IsFalse(engine.IsBlocking || engine.IsDodging || engine.IsReeling || engine.Hands.Casting,
                                       $"seed {seed} at {engine.Time}: drawing while defending or casting");
                    if (engine.Energy > before) Assert.IsTrue(engine.IsChannelling, $"seed {seed} at {engine.Time}: energy from nowhere");
                    before = engine.Energy;
                };
                for (int i = 0; i < 2000 && engine.Outcome == DuelOutcome.Ongoing; i++)
                {
                    int presses = random.Next(4);
                    for (int n = 0; n < presses; n++) RandomInput(engine, random);
                    before = engine.Energy;
                    engine.Tick(0.004f + 0.05f * (float)random.NextDouble());
                }
            }
        }
    }
}
