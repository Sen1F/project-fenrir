using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;

namespace Fenrir.Tests.EditMode
{
    /// <summary>The player as a caster (SPELLCASTING.md): the two hands, marks, pouring, drawing, the weapon.</summary>
    public class CasterDuelTests
    {
        private const float Step = 1f / 60f;

        private List<DuelEvent> _events;

        [SetUp]
        public void SetUp() => _events = new List<DuelEvent>();

        private static string Shipped(string file, [CallerFilePath] string thisFile = "")
            => Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", "StreamingAssets", "Config", file);

        private static ElementKit Fire() => CastingBook.Parse(File.ReadAllText(Shipped("Casting.json"))).KitFor(Element.Fire);

        private static EnemyDefinition Swordsman(float tell = 0.6f, float speed = 4.5f) => new EnemyDefinition
        {
            Id = "swordsman", DisplayName = "Swordsman", Element = Element.Lightning,
            MaxHealth = 100000f, BaseAttack = 10f, MoveSpeed = speed,
            Strings = new[] { new AttackPattern("only", new[] { new Strike(StrikeSide.Left, tell, 1f) }) },
        };

        private DuelEngine Fight(EnemyDefinition enemy, float? energy = null, float guard = 1f)
        {
            var setup = new DuelSetup { PlayerElement = Element.Fire, Seed = 7, Kit = Fire(), CasterEnergy = energy, EnemyGuardStart = guard };
            setup.Enemies.Add(enemy);
            setup.Spells.AddRange(SpellBook.Parse(File.ReadAllText(Shipped("Spells.json"))).ForElement(Element.Fire));
            var engine = new DuelEngine(setup, null);
            engine.OnEvent += _events.Add;
            return engine;
        }

        private static void Advance(DuelEngine engine, float seconds)
        {
            for (float t = 0f; t < seconds; t += Step) engine.Tick(Step);
        }

        private int Count(DuelEventType type) => _events.FindAll(e => e.Type == type).Count;

        private static void BreakGuard(DuelEngine engine)
        {
            engine.Bolt();
            Advance(engine, 0.8f);
            Assert.IsTrue(engine.Front.IsOpen, "the guard should be broken");
        }

        [Test]
        public void TheShippedKitLoads()
        {
            ElementKit kit = Fire();
            Assert.AreEqual(0f, kit.Bolt.Cost);
            Assert.AreEqual(StatusKind.Burning, kit.Mark.Kind);
            Assert.IsTrue(kit.MarksFrom.Contains(MarkSource.Parry));
            Assert.AreEqual(20f, kit.Draw.StepEnergy(9));
        }

        [Test]
        public void EnergyStartsFullAndFightingGivesNoneBack()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f), guard: 0.01f);
            Assert.AreEqual(GameConfig.EnergyMax, engine.Energy);
            engine.Bolt();
            Advance(engine, 0.8f);
            engine.HandPress(Hand.Right);
            Advance(engine, 0.7f);
            engine.HandRelease(Hand.Right);
            float after = engine.Energy;
            Assert.Less(after, GameConfig.EnergyMax);
            engine.Bolt(); Advance(engine, 0.6f);
            engine.Evade(Evasion.Left); Advance(engine, 0.6f);
            Assert.AreEqual(after, engine.Energy);
        }

        [Test]
        public void ATapIsABoltThatWearsAnIdleGuardAndLaysNoMark()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f));
            engine.HandPress(Hand.Left);
            Advance(engine, 0.05f);
            engine.HandRelease(Hand.Left);
            Advance(engine, 0.8f);
            Assert.AreEqual(1, Count(DuelEventType.CastLanded));
            Assert.Less(engine.Front.Guard, GameConfig.EnemyGuardMax);
            Assert.AreEqual(0, engine.Marks);
        }

        [Test]
        public void AFlickThatLandsDuringAStringLaysAMark()
        {
            DuelEngine engine = Fight(Swordsman(tell: 2f));
            while (engine.Front.State != EnemyState.Telegraph) engine.Tick(Step);
            engine.HandPress(Hand.Right);
            engine.HandFlick(Hand.Right, CastWay.Right);
            engine.HandRelease(Hand.Right);
            Advance(engine, 0.8f);
            Assert.AreEqual(1, engine.Marks);
        }

        [Test]
        public void AFlickAgainstTheBlowParriesAndLaysAMark()
        {
            DuelEngine engine = Fight(Swordsman(tell: 1f));
            while (engine.Front.State != EnemyState.Telegraph) engine.Tick(Step);
            Advance(engine, 0.9f);
            engine.Sweep(CastWay.Left);
            Advance(engine, 0.2f);
            Assert.AreEqual(1, Count(DuelEventType.StrikeParried));
            Assert.GreaterOrEqual(engine.Marks, 1);
            Assert.AreEqual(GameConfig.PlayerMaxHp, engine.PlayerHp);
        }

        [Test]
        public void HoldingPoursThePaidSpellInStepsAndSpendsMarks()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f), guard: 0.01f);
            engine.Front.Statuses.Add(Fire().Mark, 2);
            BreakGuard(engine);
            float hp = engine.Front.Hp;
            engine.HandPress(Hand.Right);
            Advance(engine, GameConfig.StreamAfterSeconds + 0.85f);
            engine.HandRelease(Hand.Right);
            Assert.AreEqual(GameConfig.EnergyMax - 25f, engine.Energy, 0.01f);
            Assert.AreEqual(0, engine.Marks);
            float slash = engine.SlashDamage;
            Assert.AreEqual((2 * 0.625f + 2 * 1.25f) * slash, hp - engine.Front.Hp, 0.05f * slash);
        }

        [Test]
        public void AnEvasionStopsAPourWithTheRestUnspent()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f), guard: 0.01f);
            BreakGuard(engine);
            engine.HandPress(Hand.Right);
            Advance(engine, GameConfig.StreamAfterSeconds + 0.45f);
            engine.Evade(Evasion.Left);
            Advance(engine, 1f);
            Assert.AreEqual(GameConfig.EnergyMax - 12.5f, engine.Energy, 0.01f);
            Assert.IsFalse(engine.IsStreaming);
        }

        [Test]
        public void APourWithoutEnergyFizzles()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f), energy: 5f);
            engine.HandPress(Hand.Right);
            Advance(engine, 1f);
            Assert.AreEqual(5f, engine.Energy);
            Assert.IsTrue(_events.Exists(e => e.Type == DuelEventType.StreamEnded && e.Count == (int)CastEnd.Fizzled));
        }

        [Test]
        public void DrawingGivesEnergyInGrowingStepsAndACastEndsIt()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f), energy: 0f);
            Assert.IsTrue(engine.Channel(true));
            Advance(engine, 1.05f);
            Assert.AreEqual(15f, engine.Energy, 0.01f);
            engine.Bolt();
            Assert.IsFalse(engine.IsChannelling);
            Advance(engine, 1f);
            Assert.AreEqual(15f, engine.Energy, 0.01f);
        }

        [Test]
        public void ACleanHitEndsDrawingKeepsWhatWasDrawnAndPutsOutAMark()
        {
            DuelEngine engine = Fight(Swordsman(tell: 0.9f), energy: 0f);
            engine.Front.Statuses.Add(Fire().Mark, 2);
            while (engine.Front.State != EnemyState.Telegraph) engine.Tick(Step);
            engine.Channel(true);
            Advance(engine, 1f);
            Assert.AreEqual(1, Count(DuelEventType.StrikeHitPlayer));
            Assert.IsFalse(engine.IsChannelling);
            Assert.AreEqual(5f, engine.Energy, 0.01f);
            Assert.AreEqual(1, engine.Marks);
            Assert.IsTrue(_events.Exists(e => e.Type == DuelEventType.ChannelEnded && e.Flag), "the event says a blow ended it");
        }

        [Test]
        public void TheSameSpellHeldInBothHandsIsTheGreatCast()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f), guard: 0.01f);
            engine.Front.Statuses.Add(Fire().Mark, 2);
            BreakGuard(engine);
            float hp = engine.Front.Hp;
            engine.HandPress(Hand.Left);
            engine.HandPress(Hand.Right);
            Advance(engine, 1.0f);
            Assert.IsTrue(engine.Hands.GreatReady);
            engine.HandRelease(Hand.Left);
            Advance(engine, 0.6f);
            Assert.AreEqual(GameConfig.EnergyMax - 80f, engine.Energy, 0.01f);
            Assert.AreEqual((3.5f + 2 * 1.5f) * engine.SlashDamage, hp - engine.Front.Hp, 0.01f);
        }

        [Test]
        public void AStepDropsAGreatCastAtNoCost()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f));
            engine.HandPress(Hand.Left);
            engine.HandPress(Hand.Right);
            Advance(engine, 1.0f);
            engine.Evade(Evasion.Left);
            Assert.IsFalse(engine.Hands.GatheringGreat);
            Assert.AreEqual(GameConfig.EnergyMax, engine.Energy);
        }

        [Test]
        public void TheWeaponIsPaidOnceLastsItsUsesAndThenDissipates()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f), guard: 0.01f);
            Assert.IsTrue(engine.Conjure());
            Advance(engine, 0.6f);
            Assert.AreEqual(GameConfig.EnergyMax - 50f, engine.Energy, 0.01f);
            Assert.AreEqual(1f, engine.WeaponLeft);
            BreakGuard(engine);
            for (int i = 0; i < 20 && engine.IsArmed; i++)
            {
                engine.Bolt();
                Advance(engine, 0.7f);
            }
            Assert.IsFalse(engine.IsArmed);
            Assert.AreEqual(2, Count(DuelEventType.WeaponFading));
            Assert.IsTrue(_events.Exists(e => e.Type == DuelEventType.WeaponDropped && e.Detail == 1 && !e.Flag));
            Assert.AreEqual(GameConfig.EnergyMax - 50f, engine.Energy, 0.01f);
        }

        [Test]
        public void AHeldCutShattersTheWeaponForDamage()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f), guard: 0.01f);
            engine.Conjure();
            Advance(engine, 0.6f);
            BreakGuard(engine);
            float hp = engine.Front.Hp;
            engine.HandPress(Hand.Right);
            Advance(engine, 1.0f);
            engine.HandRelease(Hand.Right);
            Advance(engine, 0.6f);
            Assert.IsFalse(engine.IsArmed);
            Assert.IsTrue(_events.Exists(e => e.Type == DuelEventType.WeaponDropped && e.Flag));
            Assert.Greater(hp - engine.Front.Hp, 0f);
        }

        [Test]
        public void ACastLowersTheGuardWhichReturnsByItselfButNotPerfect()
        {
            DuelEngine engine = Fight(Swordsman(tell: 1.2f));
            while (engine.Front.State != EnemyState.Telegraph) engine.Tick(Step);
            engine.SetBlock(true);
            engine.Tick(Step);
            Assert.IsTrue(engine.IsBlocking);
            engine.Bolt();
            engine.Tick(Step);
            Assert.IsFalse(engine.IsBlocking);
            while (Count(DuelEventType.StrikeBlocked) + Count(DuelEventType.StrikePerfectBlocked) + Count(DuelEventType.StrikeHitPlayer) == 0)
                engine.Tick(Step);
            Assert.AreEqual(1, Count(DuelEventType.StrikeBlocked));
        }

        [Test]
        public void ATapWhileReelingIsKeptNotSwallowed()
        {
            DuelEngine engine = Fight(Swordsman(tell: 0.5f));
            while (Count(DuelEventType.StrikeHitPlayer) == 0) engine.Tick(Step);
            Assert.IsTrue(engine.IsReeling);
            Advance(engine, GameConfig.PlayerHitStunSeconds - 0.15f);
            engine.HandPress(Hand.Right);
            engine.HandRelease(Hand.Right);
            Advance(engine, 0.8f);
            Assert.GreaterOrEqual(Count(DuelEventType.CastReleased), 1);
        }

        [Test]
        public void TheEnemySaysHowFarItIs()
        {
            DuelEngine engine = Fight(Swordsman(tell: 1f));
            Assert.AreEqual(EnemyMovement.Stalking, engine.Front.Movement);
            while (engine.Front.State != EnemyState.Telegraph) engine.Tick(Step);
            Advance(engine, 0.6f);
            Assert.AreEqual(EnemyMovement.InReach, engine.Front.Movement);
            Assert.IsTrue(engine.Front.Near);
            Assert.GreaterOrEqual(Count(DuelEventType.RangeChanged), 2);
        }

        [Test]
        public void HeatRisesWithFlicksInAStringCoolsAndWhiteFlaresOut()
        {
            DuelEngine engine = Fight(Swordsman(tell: 3f));
            Assert.AreEqual("Cold", engine.Temper.StageName);
            while (engine.Front.State != EnemyState.Telegraph) engine.Tick(Step);
            engine.Sweep(CastWay.Right);
            Advance(engine, 0.7f);
            Assert.AreEqual("Flame", engine.Temper.StageName);
            engine.Sweep(CastWay.Left);
            Advance(engine, 0.7f);
            Assert.AreEqual("White", engine.Temper.StageName);
            Assert.Greater(engine.Temper.PourScale, 1f);
            Assert.Less(engine.Temper.GuardScale, 1f);
        }

        [Test]
        public void HeatCoolsWhenLeftAlone()
        {
            var heat = new Temper(Fire().Temper);
            heat.Raise();
            Assert.IsFalse(heat.Tick(1.9f, out _));
            Assert.IsTrue(heat.Tick(0.2f, out bool spent));
            Assert.IsFalse(spent);
            Assert.AreEqual(0, heat.Stage);
        }

        [Test]
        public void HeldHeatDoesNotCoolButWhiteStillFlaresOut()
        {
            var heat = new Temper(Fire().Temper) { Held = true };
            heat.Raise();
            Assert.IsFalse(heat.Tick(10f, out _));
            Assert.AreEqual(1, heat.Stage);
            heat.Raise();
            Assert.IsTrue(heat.Tick(4.1f, out bool spent));
            Assert.IsTrue(spent);
        }

        [Test]
        public void TheShippedKindleKeepsTheHeat()
        {
            List<SpellDefinition> fire = SpellBook.Parse(File.ReadAllText(Shipped("Spells.json"))).ForElement(Element.Fire);
            Assert.IsTrue(fire[1].HoldsTemper);
            Assert.IsFalse(fire[0].HoldsTemper);
        }

        [Test]
        public void WhiteHeatFlaresOutToColdHoweverItIsFed()
        {
            var heat = new Temper(Fire().Temper);
            heat.Raise(); heat.Raise();
            bool spent = false;
            for (int i = 0; i < 5 && !spent; i++) { heat.Raise(); heat.Tick(1f, out spent); }
            Assert.IsTrue(spent);
            Assert.AreEqual(0, heat.Stage);
        }

        [Test]
        public void DrawingOutsideAnOpeningBringsTheEnemyOnAtOnceButNotAlwaysWithARush()
        {
            EnemyDefinition enemy = Swordsman(speed: 0.001f);
            enemy.BaseAttack = 0.001f;
            enemy.Strings = new[]
            {
                enemy.Strings[0],
                new AttackPattern("rush_a", new Strike(StrikeSide.Thrust, 0.5f, 1f)) { Use = StringUse.Rush },
                new AttackPattern("rush_b", new Strike(StrikeSide.Low, 0.5f, 1f)) { Use = StringUse.Rush },
            };
            DuelEngine engine = Fight(enemy, energy: 0f);
            List<string> thrown = DrawAtEveryPause(engine, 7);
            Assert.AreEqual("rush only only rush only only rush", string.Join(" ", thrown.ConvertAll(id => id.Substring(0, 4))));
            Assert.AreNotEqual(thrown[0], thrown[3], "and never the same rush twice running");
        }

        [Test]
        public void TheShippedRevenantStaysVariedAgainstAPlayerWhoDrawsInEveryPause()
        {
            EnemyDefinition revenant = EnemyRoster.Parse(File.ReadAllText(Shipped("EnemyDefinitions.json"))).Get("ash_revenant");
            revenant.BaseAttack = 0.001f;
            List<string> thrown = DrawAtEveryPause(Fight(revenant, energy: 0f), 24);
            for (int i = 1; i < thrown.Count; i++) Assert.AreNotEqual(thrown[i - 1], thrown[i], "twice running, at " + i);
            foreach (string id in new HashSet<string>(thrown))
                Assert.LessOrEqual(thrown.FindAll(t => t == id).Count, 6, id + " in " + string.Join(" ", thrown));
            Assert.GreaterOrEqual(new HashSet<string>(thrown).Count, 6, string.Join(" ", thrown));
        }

        /// <summary>The strings an enemy throws at a player who draws whenever it stalks, each begun within the notice time.</summary>
        private static List<string> DrawAtEveryPause(DuelEngine engine, int strings)
        {
            var thrown = new List<string>();
            engine.OnEvent += e => { if (e.Type == DuelEventType.TelegraphStarted && e.Detail == 0) thrown.Add(engine.Front.CurrentStringId.Split('/')[0]); };
            while (thrown.Count < strings)
            {
                int before = thrown.Count;
                Assert.IsTrue(engine.Channel(true));
                Assert.LessOrEqual(engine.Front.SecondsToString, GameConfig.ChannelNoticeSeconds);
                Advance(engine, GameConfig.ChannelNoticeSeconds + 0.1f);
                Assert.AreEqual(before + 1, thrown.Count, "it comes within the notice time");
                Assert.AreEqual(EnemyState.Telegraph, engine.Front.State, "and with a warning of its own");
                engine.Channel(false);
                while (engine.Front.State != EnemyState.Idle) engine.Tick(Step);
                Advance(engine, 0.2f);
            }
            return thrown;
        }

        [Test]
        public void AStringForksAfterItsFirstBlow()
        {
            var string1 = new AttackPattern("only", new Strike(StrikeSide.Left, 0.6f, 1f), new Strike(StrikeSide.Right, 0.6f, 1f));
            string1.Forked = new AttackPattern("only", new Strike(StrikeSide.Left, 0.6f, 1f), new Strike(StrikeSide.Low, 0.6f, 1f)) { Base = string1 };
            EnemyDefinition enemy = Swordsman();
            enemy.Strings = new[] { string1 };
            DuelEngine engine = Fight(enemy);
            var seconds = new HashSet<StrikeSide>();
            engine.OnEvent += e => { if (e.Type == DuelEventType.TelegraphStarted && e.Detail == 1) seconds.Add(e.Side); };
            Advance(engine, 40f);
            Assert.IsTrue(seconds.Contains(StrikeSide.Right) && seconds.Contains(StrikeSide.Low));
        }

        [Test]
        public void TheThirdEqualPunishOfABrokenGuardIsAnswered()
        {
            DuelEngine engine = Fight(Swordsman(tell: 1f));
            for (int round = 0; round < 3; round++)
            {
                // Parry every blow, and lash during each warning, until the guard breaks.
                bool lashed = false;
                for (int step = 0; step < 3600 && !(engine.Front.IsOpen && engine.Front.Broken); step++)
                {
                    DuelEnemy foe = engine.Front;
                    if (foe.State != EnemyState.Telegraph) lashed = false;
                    else if (!lashed && foe.SecondsToImpact > 0.6f) { engine.Sweep(CastWay.Right, Hand.Right); lashed = true; }
                    else if (foe.SecondsToImpact <= 0.1f && engine.Hands.IsFree(Hand.Left)) engine.Sweep(CastWay.Left, Hand.Left);
                    engine.Tick(Step);
                }
                Assert.IsTrue(engine.Front.IsOpen && engine.Front.Broken, "round " + round);
                Assert.AreEqual(round == 2 ? 1 : 0, Count(DuelEventType.EnemyWary), "it shows that it is ready as its guard breaks");
                Advance(engine, 0.4f);
                engine.HandPress(Hand.Right);
                Advance(engine, GameConfig.StreamAfterSeconds + 0.1f);
                if (round == 2)
                {
                    Assert.AreEqual(0, Count(DuelEventType.PunishAnswered), "never on the same frame");
                    Advance(engine, GameConfig.PunishAnswerBeatSeconds);
                }
                engine.HandRelease(Hand.Right);
                if (round < 2)
                {
                    Assert.AreEqual(0, Count(DuelEventType.PunishAnswered));
                    while (engine.Front.IsOpen) engine.Tick(Step);
                }
            }
            Assert.AreEqual(1, Count(DuelEventType.PunishAnswered));
            Assert.IsFalse(engine.Front.IsOpen);
        }

        [Test]
        public void AWaryEnemyGivesTheFullOpeningToAnotherPunish()
        {
            DuelEngine engine = Fight(Swordsman(tell: 1f));
            for (int round = 0; round < 3; round++)
            {
                bool lashed = false;
                for (int step = 0; step < 3600 && !(engine.Front.IsOpen && engine.Front.Broken); step++)
                {
                    DuelEnemy foe = engine.Front;
                    if (foe.State != EnemyState.Telegraph) lashed = false;
                    else if (!lashed && foe.SecondsToImpact > 0.6f) { engine.Sweep(CastWay.Right, Hand.Right); lashed = true; }
                    else if (foe.SecondsToImpact <= 0.1f && engine.Hands.IsFree(Hand.Left)) engine.Sweep(CastWay.Left, Hand.Left);
                    engine.Tick(Step);
                }
                Advance(engine, 0.4f);
                if (round == 2)
                {
                    Assert.Greater(engine.Front.Wary, 0);
                    Assert.IsTrue(engine.Channel(true));
                    Advance(engine, 0.6f);
                    Assert.IsTrue(engine.Front.IsOpen, "drawing was not what it expected");
                    Assert.AreEqual(0, engine.Front.Wary);
                    break;
                }
                engine.HandPress(Hand.Right);
                Advance(engine, GameConfig.StreamAfterSeconds + 0.1f);
                engine.HandRelease(Hand.Right);
                while (engine.Front.IsOpen) engine.Tick(Step);
            }
            Assert.AreEqual(0, Count(DuelEventType.PunishAnswered));
        }

        [Test]
        public void TheShippedRevenantChangesOnceAtHalfHealth()
        {
            EnemyDefinition revenant = EnemyRoster.Parse(File.ReadAllText(Shipped("EnemyDefinitions.json"))).Get("ash_revenant");
            Assert.AreEqual(0.5f, revenant.ChangeAtHealth);
            Assert.IsTrue(System.Array.Exists(revenant.Strings, s => s.Use == StringUse.Thrown && s.Strikes.Length == 1));
            Assert.IsTrue(System.Array.FindAll(revenant.Strings, s => s.Use == StringUse.Rush).Length >= 2);
            Assert.AreEqual(2, System.Array.FindAll(revenant.Strings, s => s.AfterChange).Length);
        }

        [Test]
        public void DrawingWhileTheEnemyStandsIsSignalledOnceToTheHiddenTraits()
        {
            var setup = new DuelSetup { PlayerElement = Element.Fire, Seed = 7, Kit = Fire(), CasterEnergy = 0f };
            setup.Enemies.Add(Swordsman(speed: 0.001f));
            var signals = new List<Fenrir.Traits.BehaviorEvent>();
            var engine = new DuelEngine(setup, signals.Add);
            engine.Channel(true);
            Advance(engine, 0.4f);
            Assert.AreEqual(0, signals.FindAll(s => s is Fenrir.Traits.ChannelUnderThreatEvent).Count, "nothing drawn yet");
            Advance(engine, 0.3f);
            Assert.AreEqual(1, signals.FindAll(s => s is Fenrir.Traits.ChannelUnderThreatEvent).Count);
        }

        [Test]
        public void ACastersSpellsLeaveTheHandsAndTheInstantCastIsClosed()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f));
            Assert.IsFalse(engine.CanCastSpell(0));
            Assert.IsFalse(engine.CastSpell(0));
            Assert.IsFalse(engine.CastUltimate());
            Assert.AreEqual(GameConfig.EnergyMax, engine.Energy);
            Assert.AreEqual(0, Count(DuelEventType.SpellCast));
        }

        // ── Findings of the review ────────────────────────────────────────────

        [Test]
        public void AFlickRightAfterAFlickAttacksButDoesNotParry()
        {
            DuelEngine engine = Fight(Swordsman(tell: 1f));
            while (engine.Front.State != EnemyState.Telegraph) engine.Tick(Step);
            Advance(engine, 0.9f - GameConfig.FlickParryRearmSeconds + 0.1f);
            engine.Sweep(CastWay.Right, Hand.Right);
            Advance(engine, GameConfig.FlickParryRearmSeconds - 0.1f);
            engine.Sweep(CastWay.Left, Hand.Left);
            Advance(engine, 0.6f);
            Assert.AreEqual(0, Count(DuelEventType.StrikeParried));
            Assert.Less(engine.PlayerHp, GameConfig.PlayerMaxHp);
            Assert.AreEqual(2, Count(DuelEventType.CastReleased), "both flicks still attack");
        }

        [Test]
        public void AFlickParriesAgainOnceTheRearmTimeHasPassed()
        {
            DuelEngine engine = Fight(Swordsman(tell: 1f));
            while (engine.Front.State != EnemyState.Telegraph) engine.Tick(Step);
            Advance(engine, 0.9f - GameConfig.FlickParryRearmSeconds - 0.05f);
            engine.Sweep(CastWay.Right, Hand.Right);
            Advance(engine, GameConfig.FlickParryRearmSeconds + 0.05f);
            engine.Sweep(CastWay.Left, Hand.Left);
            Advance(engine, 0.2f);
            Assert.AreEqual(1, Count(DuelEventType.StrikeParried));
            Assert.AreEqual(GameConfig.PlayerMaxHp, engine.PlayerHp);
        }

        [Test]
        public void EveryBlowOfTheRevenantCanBeParriedAfterTheOneBefore()
        {
            EnemyDefinition revenant = EnemyRoster.Parse(File.ReadAllText(Shipped("EnemyDefinitions.json"))).Get("ash_revenant");
            float scale = DifficultyScale.WindupScale(GameConfig.RatingEven) / revenant.TempoFactor;
            foreach (AttackPattern pattern in revenant.Strings)
                foreach (AttackPattern each in pattern.Forked != null ? new[] { pattern, pattern.Forked } : new[] { pattern })
                    for (int i = 1; i < each.Strikes.Length; i++)
                        if (!each.Strikes[i].Feint && !each.Strikes[i - 1].Feint)
                            Assert.GreaterOrEqual(each.Strikes[i].TelegraphSeconds * scale, GameConfig.FlickParryRearmSeconds, each.Name);
        }

        [Test]
        public void AnEnemysHealthAgainstACasterIsItsOwnNumber()
        {
            EnemyDefinition enemy = Swordsman(speed: 0.001f);
            enemy.MaxHealth = 100f;
            enemy.CasterHealthScale = 1.5f;
            Assert.AreEqual(150f, Fight(enemy).Front.MaxHp, 0.01f);
            Assert.AreEqual(150f, Fight(enemy).Front.Hp, 0.01f);
            DuelEngine sword = Healer(enemy, null, health: 100f, caster: false);
            Assert.AreEqual(100f, sword.Front.MaxHp, 0.01f);
        }

        [Test]
        public void LightCastsDoLittleInAnOpening()
        {
            ElementKit kit = Fire();
            Assert.AreEqual(0.15f, kit.Bolt.Damage, 0.0001f);
            Assert.AreEqual(0.15f, kit.Sweep.Damage, 0.0001f);
        }

        [Test]
        public void AGuardTapDoesNotCutACastsRecovery()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f));
            ElementKit kit = Fire();
            engine.Sweep(CastWay.Left, Hand.Right);
            // Past the part of the recovery that nothing may cut.
            Advance(engine, kit.Sweep.Gather + kit.Sweep.Release + GameConfig.AttackCommitSeconds + 0.03f);
            engine.SetBlock(true);
            engine.Tick(Step);
            engine.SetBlock(false);
            engine.Tick(Step);
            Assert.IsFalse(engine.Hands.IsFree(Hand.Right), "the hand still recovers");
            Advance(engine, kit.Sweep.Recover);
            Assert.IsTrue(engine.Hands.IsFree(Hand.Right));
        }

        [Test]
        public void AStepAskedForWhileConjuringHappensWhenConjuringEnds()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f));
            Assert.Greater(Fire().Weapon.Gather, GameConfig.InputBufferSeconds, "or the kept input would do");
            Assert.IsTrue(engine.Conjure());
            engine.Tick(Step);
            engine.Evade(Evasion.Left);
            Assert.AreEqual(0, Count(DuelEventType.PlayerDodged));
            Advance(engine, Fire().Weapon.Gather + 0.05f);
            Assert.AreEqual(1, Count(DuelEventType.PlayerDodged));
            Assert.IsTrue(engine.IsArmed);
        }

        [Test]
        public void ASecondAskWhileConjuringIsIgnored()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f));
            Assert.IsTrue(engine.Conjure());
            Advance(engine, 0.1f);
            Assert.IsFalse(engine.Conjure());
            Advance(engine, 1f);
            Assert.IsTrue(engine.IsArmed);
            Assert.AreEqual(0, Count(DuelEventType.WeaponDropped));
            Assert.AreEqual(GameConfig.EnergyMax - Fire().Weapon.Cost, engine.Energy, 0.01f);
        }

        // ── Healing ───────────────────────────────────────────────────────────

        private static SpellDefinition Balm(float seconds = 0f) => new SpellDefinition
        {
            Id = "balm", Name = "Balm", Element = Element.Fire, Cost = 0f,
            Effects = new[] { new SpellEffect { Type = SpellEffectType.Heal, Amount = 0.5f, Seconds = seconds } },
        };

        private DuelEngine Healer(EnemyDefinition enemy, SpellDefinition spell, float health, string form = "", float guard = 1f, bool caster = true)
        {
            var setup = new DuelSetup
            {
                PlayerElement = Element.Fire, Seed = 7, Kit = caster ? Fire() : null, EnemyGuardStart = guard,
                PlayerHp = health, PlayerForm = form,
            };
            setup.Enemies.Add(enemy);
            if (spell != null) setup.Spells.Add(spell);
            var engine = new DuelEngine(setup, null);
            engine.OnEvent += _events.Add;
            return engine;
        }

        /// <summary>Stands still until a blow lands. Returns the health it took.</summary>
        private static float TakeABlow(DuelEngine engine)
        {
            float before = engine.PlayerHp;
            for (int i = 0; i < 3600 && engine.PlayerHp >= before; i++) engine.Tick(Step);
            Assert.Less(engine.PlayerHp, before, "a blow should have landed");
            Advance(engine, GameConfig.PlayerHitStunSeconds + 0.1f);
            return before - engine.PlayerHp;
        }

        private static void CastHeld(DuelEngine engine)
        {
            engine.HandPress(Hand.Right);
            Advance(engine, 1.2f);
            engine.HandRelease(Hand.Right);
            Advance(engine, 0.6f);
        }

        [Test]
        public void AHealGivesNothingBackWhenNothingWasTaken()
        {
            DuelEngine engine = Healer(Swordsman(speed: 0.001f), Balm(), health: 50f);
            CastHeld(engine);
            Assert.AreEqual(1, Count(DuelEventType.SpellLanded), "the spell was cast");
            Assert.AreEqual(50f, engine.PlayerHp, 0.001f);
            Assert.AreEqual(0, Count(DuelEventType.PlayerHealed));
        }

        [Test]
        public void AnInstantHealGivesBackOnlyWhatTheBlowTookAndOnlyOnce()
        {
            DuelEngine engine = Healer(Swordsman(tell: 5f), Balm(), health: 50f);
            float took = TakeABlow(engine);
            Assert.Less(took, 0.5f * engine.PlayerMaxHp, "the spell could heal more than the blow took");
            CastHeld(engine);
            Assert.AreEqual(50f, engine.PlayerHp, 0.001f, "all of the blow, none of the older wound");
            CastHeld(engine);
            Assert.AreEqual(50f, engine.PlayerHp, 0.001f, "the same health is not given back twice");
        }

        [Test]
        public void AHealOverTimeGivesBackOnlyWhatTheBlowTook()
        {
            DuelEngine engine = Healer(Swordsman(tell: 5f), Balm(seconds: 1f), health: 50f);
            float took = TakeABlow(engine);
            CastHeld(engine);
            Advance(engine, 1.2f);
            Assert.AreEqual(50f, engine.PlayerHp, 0.001f);
            Assert.Less(took, 0.5f * engine.PlayerMaxHp);
        }

        [Test]
        public void WhatAnExchangeTookCanNoLongerBeHealedTwoExchangesLater()
        {
            DuelEngine engine = Healer(Swordsman(tell: 2f), Balm(), health: 50f);
            float took = TakeABlow(engine);
            int strings = Count(DuelEventType.StringStarted);
            // Two more strings begin, and their blows are avoided.
            for (int i = 0; i < 3600 && Count(DuelEventType.StringStarted) < strings + 2; i++)
            {
                if (engine.Front.State == EnemyState.Telegraph && engine.Front.SecondsToImpact < 0.1f) engine.Evade(Evasion.Back);
                engine.Tick(Step);
            }
            Assert.AreEqual(strings + 2, Count(DuelEventType.StringStarted));
            Assert.AreEqual(50f - took, engine.PlayerHp, 0.001f, "the later blows were avoided");
            CastHeld(engine);
            Assert.AreEqual(50f - took, engine.PlayerHp, 0.001f);
        }

        [Test]
        public void AFormsLowHealthHealGivesNothingWithoutABlow()
        {
            DuelEngine engine = Healer(Swordsman(speed: 0.001f), null, health: 20f, form: "phoenix_flame", guard: 0.01f);
            BreakGuard(engine);
            engine.Bolt();
            Advance(engine, 0.8f);
            Assert.AreEqual(2, Count(DuelEventType.CastLanded));
            Assert.AreEqual(20f, engine.PlayerHp, 0.001f);
        }

        [Test]
        public void AFormsLowHealthHealGivesBackAtMostWhatTheBlowTook()
        {
            EnemyDefinition enemy = Swordsman(tell: 5f);
            enemy.BaseAttack = 5f;
            DuelEngine engine = Healer(enemy, null, health: 20f, form: "phoenix_flame", guard: 0.01f);
            float took = TakeABlow(engine);
            float hitHeal = GameConfig.PhoenixHitHeal * engine.PlayerMaxHp;
            Assert.Greater(took, hitHeal, "one hit's heal fits inside the blow");
            Assert.Less(took, 3f * hitHeal, "three would overfill it");
            for (int i = 0; i < 3600 && engine.Front.State != EnemyState.Telegraph; i++) engine.Tick(Step);
            for (int i = 0; i < 6 && !engine.Front.IsOpen; i++) { engine.Bolt(); Advance(engine, 0.5f); }
            Assert.IsTrue(engine.Front.IsOpen, "bolts thrown into the string should break the guard");
            engine.Bolt();
            Advance(engine, 0.5f);
            Assert.AreEqual(20f - took + hitHeal, engine.PlayerHp, 0.001f, "one hit in the opening heals in full");
            for (int i = 0; i < 3; i++) { engine.Bolt(); Advance(engine, 0.5f); }
            Assert.AreEqual(20f, engine.PlayerHp, 0.001f, "and further hits stop at what the blow took");
        }

        [Test]
        public void HealthPaidForASpellCanBeWonBackAndNoMore()
        {
            var pact = new SpellDefinition { Id = "pact", Name = "Pact", Element = Element.Fire, Cost = 0f, HealthCost = 0.05f };
            DuelEngine engine = Healer(Swordsman(speed: 0.001f), pact, health: 20f, form: "phoenix_flame", guard: 0.01f);
            CastHeld(engine);
            float paid = 20f - engine.PlayerHp;
            float hitHeal = GameConfig.PhoenixHitHeal * engine.PlayerMaxHp;
            Assert.AreEqual(0.05f * engine.PlayerMaxHp, paid, 0.001f);
            Assert.Greater(paid, hitHeal);
            Assert.Less(paid, 2f * hitHeal);
            BreakGuard(engine);
            engine.Bolt();
            Advance(engine, 0.5f);
            Assert.AreEqual(20f - paid + hitHeal, engine.PlayerHp, 0.001f, "a hit heals some of what was paid");
            for (int i = 0; i < 3; i++) { engine.Bolt(); Advance(engine, 0.5f); }
            Assert.AreEqual(20f, engine.PlayerHp, 0.001f, "and no more than was paid comes back");
        }

        [Test]
        public void TheSwordFightsHealingIsNotLimited()
        {
            DuelEngine engine = Healer(Swordsman(speed: 0.001f), Balm(), health: 50f, caster: false);
            Assert.IsTrue(engine.CastSpell(0));
            Assert.AreEqual(100f, engine.PlayerHp, 0.001f);
        }

        [Test]
        public void WithoutAKitTheOldSwordStays()
        {
            var setup = new DuelSetup { PlayerElement = Element.Fire, Seed = 7 };
            setup.Enemies.Add(Swordsman());
            var engine = new DuelEngine(setup, null);
            Assert.IsFalse(engine.IsCaster);
            Assert.AreEqual(0f, engine.Energy);
            Assert.IsTrue(engine.Jab());
        }
    }
}
