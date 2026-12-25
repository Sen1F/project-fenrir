using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;

namespace Fenrir.Tests.EditMode
{
    /// <summary>A caster's evasions have weight (SPELLCASTING.md, "Evasions"), and every string can still be survived.</summary>
    public class CasterEvasionTests
    {
        private const float Step = 1f / 60f;

        private List<DuelEvent> _events;

        [SetUp]
        public void SetUp() => _events = new List<DuelEvent>();

        private static string Shipped(string file, [CallerFilePath] string thisFile = "")
            => Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", "StreamingAssets", "Config", file);

        private static ElementKit Fire() => CastingBook.Parse(File.ReadAllText(Shipped("Casting.json"))).KitFor(Element.Fire);

        private static EnemyDefinition Swordsman(float tell = 1f, float speed = 4.5f) => new EnemyDefinition
        {
            Id = "swordsman", DisplayName = "Swordsman", Element = Element.Lightning,
            MaxHealth = 100000f, BaseAttack = 10f, MoveSpeed = speed,
            Strings = new[] { new AttackPattern("only", new[] { new Strike(StrikeSide.Left, tell, 1f) }) },
        };

        private DuelEngine Fight(EnemyDefinition enemy, bool caster = true, string form = "", Element element = Element.Fire)
        {
            var setup = new DuelSetup { PlayerElement = element, Seed = 7, Kit = caster ? Fire() : null, PlayerForm = form };
            setup.Enemies.Add(enemy);
            var engine = new DuelEngine(setup, null);
            engine.OnEvent += _events.Add;
            return engine;
        }

        private static void Advance(DuelEngine engine, float seconds)
        {
            for (float t = 0f; t < seconds - 1e-5f; t += Step) engine.Tick(Step);
        }

        private static void Until(DuelEngine engine, Func<bool> when)
        {
            for (int i = 0; i < 3600 && !when(); i++) engine.Tick(Step);
            Assert.IsTrue(when());
        }

        private int Count(DuelEventType type) => _events.FindAll(e => e.Type == type).Count;

        private static float From(Evasion evasion) => GameConfig.EvasionProtectFrom[(int)evasion];
        private static float To(Evasion evasion)   => GameConfig.EvasionProtectTo[(int)evasion];
        private static float Rise(Evasion evasion) => GameConfig.EvasionRiseSeconds[(int)evasion];

        [Test]
        public void AnEvasionDropsProtectsRisesAndIsOver()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f));
            engine.Evade(Evasion.Duck);
            Assert.AreEqual(EvasionPhase.Drop, engine.Phase);
            Advance(engine, From(Evasion.Duck) + 0.03f);
            Assert.AreEqual(EvasionPhase.Protected, engine.Phase);
            Advance(engine, To(Evasion.Duck) - From(Evasion.Duck));
            Assert.AreEqual(EvasionPhase.Rise, engine.Phase);
            Advance(engine, Rise(Evasion.Duck));
            Assert.AreEqual(EvasionPhase.None, engine.Phase);

            List<DuelEvent> told = _events.FindAll(e => e.Type == DuelEventType.EvasionPhaseChanged);
            Assert.AreEqual(4, told.Count);
            Assert.AreEqual((int)EvasionPhase.Drop, told[0].Detail);
            Assert.AreEqual((int)EvasionPhase.Protected, told[1].Detail);
            Assert.AreEqual((int)EvasionPhase.Rise, told[2].Detail);
            Assert.AreEqual(Rise(Evasion.Duck), told[2].Amount, 0.001f);
            Assert.IsFalse(told[2].Flag, "nothing was evaded");
            Assert.AreEqual((int)EvasionPhase.None, told[3].Detail);
            Assert.AreEqual((int)Evasion.Duck, told[3].Count);
        }

        [Test]
        public void TheRiseAllowsNoEvasionAndNoGuardButKeepsWhatIsAsked()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f));
            engine.Evade(Evasion.Duck);
            Advance(engine, To(Evasion.Duck) + 0.03f);
            Assert.AreEqual(EvasionPhase.Rise, engine.Phase);
            Assert.IsFalse(engine.CanDodge);
            engine.SetBlock(true);
            engine.Tick(Step);
            Assert.IsFalse(engine.IsBlocking);
            engine.Evade(Evasion.Left);
            Assert.AreEqual(1, Count(DuelEventType.PlayerDodged));

            Advance(engine, Rise(Evasion.Duck));
            Assert.AreEqual(2, Count(DuelEventType.PlayerDodged), "the step asked for in the rise happens when it ends");
        }

        [Test]
        public void AGuardHeldThroughTheRiseIsUpWhenItEnds()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f));
            engine.Evade(Evasion.Left);
            Advance(engine, To(Evasion.Left) + 0.03f);
            engine.SetBlock(true);
            Advance(engine, Rise(Evasion.Left) - 0.05f);
            Assert.IsFalse(engine.IsBlocking);
            Advance(engine, 0.06f);
            Assert.IsTrue(engine.IsBlocking);
        }

        [Test]
        public void AStrikeIsAllowedInTheRise()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f));
            engine.Evade(Evasion.Duck);
            Advance(engine, To(Evasion.Duck) + 0.03f);
            Assert.AreEqual(EvasionPhase.Rise, engine.Phase);
            engine.Bolt();
            Advance(engine, 0.1f);
            Assert.AreEqual(EvasionPhase.Rise, engine.Phase);
            Assert.AreEqual(1, Count(DuelEventType.CastGathering) + Count(DuelEventType.CastReleased) > 0 ? 1 : 0);
        }

        [Test]
        public void TheDropDoesNotProtect()
        {
            DuelEngine engine = Fight(Swordsman());
            Until(engine, () => engine.Front.State == EnemyState.Telegraph && engine.Front.SecondsToImpact <= From(Evasion.Duck) - 0.02f);
            engine.Evade(Evasion.Duck);
            Advance(engine, 0.1f);
            Assert.Less(engine.PlayerHp, GameConfig.PlayerMaxHp);
        }

        [TestCase(0.34f)]
        [TestCase(0.10f)]
        public void AfterABlowIsEvadedTheCasterIsFreeAMomentLaterHoweverEarlyTheEvasion(float before)
        {
            DuelEngine engine = Fight(Swordsman());
            Until(engine, () => engine.Front.State == EnemyState.Telegraph && engine.Front.SecondsToImpact <= before);
            engine.Evade(Evasion.Duck);
            Until(engine, () => Count(DuelEventType.StrikeDodged) == 1);
            float passed = engine.Time;
            Assert.AreEqual(GameConfig.PlayerMaxHp, engine.PlayerHp);
            Assert.AreEqual(EvasionPhase.Rise, engine.Phase);
            DuelEvent rise = _events.FindLast(e => e.Type == DuelEventType.EvasionPhaseChanged);
            Assert.IsTrue(rise.Flag, "the rise says a blow was evaded");
            Assert.AreEqual(GameConfig.EvasionRiseAfterBlowSeconds, rise.Amount, 0.02f);

            Until(engine, () => engine.Phase == EvasionPhase.None);
            Assert.AreEqual(GameConfig.EvasionRiseAfterBlowSeconds, engine.Time - passed, 0.02f);
            Assert.IsTrue(engine.CanDodge);
        }

        [Test]
        public void AFormThatRepeatsEvasionsSoonerRisesSooner()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f), form: "galeform");
            engine.Evade(Evasion.Duck);
            float rise = Rise(Evasion.Duck) * GameConfig.GaleformDodgeRepeatSeconds / GameConfig.DodgeRepeatSeconds;
            Advance(engine, To(Evasion.Duck) + rise - 0.03f);
            Assert.AreEqual(EvasionPhase.Rise, engine.Phase);
            Advance(engine, 0.05f);
            Assert.AreEqual(EvasionPhase.None, engine.Phase);
        }

        [Test]
        public void AirIsProtectedForLonger()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f), element: Element.Air);
            engine.Evade(Evasion.Duck);
            Advance(engine, To(Evasion.Duck) + GameConfig.AirDodgeExtraSeconds - 0.03f);
            Assert.AreEqual(EvasionPhase.Protected, engine.Phase);
            Advance(engine, 0.05f);
            Assert.AreEqual(EvasionPhase.Rise, engine.Phase);
        }

        [Test]
        public void TheSwordsEvasionIsAsItWas()
        {
            DuelEngine engine = Fight(Swordsman(speed: 0.001f), caster: false);
            engine.Evade(Evasion.Duck);
            Assert.AreEqual(EvasionPhase.None, engine.Phase);
            Assert.IsTrue(engine.IsDodging);
            Advance(engine, GameConfig.DodgeRepeatSeconds + 0.02f);
            Assert.IsTrue(engine.CanDodge);
            Advance(engine, GameConfig.DodgeDurationSeconds - GameConfig.DodgeRepeatSeconds);
            Assert.IsFalse(engine.IsDodging);
            Assert.AreEqual(0, Count(DuelEventType.EvasionPhaseChanged));
        }

        // ── Every string can be survived ──────────────────────────────────────

        /// <summary>The evasion with the latest protection and the longest rise that avoids the blow.</summary>
        private static Evasion Hardest(StrikeSide side)
            => DuelRules.Avoids(Evasion.Duck, side) ? Evasion.Duck : DuelRules.EvasionFor(side);

        /// <summary>
        /// Every string and fork of the Revenant, alone and again and again, against a player who
        /// needs this long to react to each blow, ignores feints, and only evades. Unhurt.
        /// </summary>
        [Test]
        public void EveryStringOfTheRevenantCanBeSurvivedUnhurt()
        {
            var failed = new List<string>();
            int played = 0;
            foreach (int rating in new[] { 4, 8, 10 })
                foreach (float step in new[] { 0.016f, 0.033f })
                    foreach (float react in new[] { 0.20f, 0.24f })
                        played += Survive(rating, step, react, failed);
            Assert.AreEqual(0, failed.Count, string.Join("; ", failed));
            Assert.Greater(played, 12 * 15);
        }

        private static int Survive(int rating, float step, float react, List<string> failed)
        {
            string roster = File.ReadAllText(Shipped("EnemyDefinitions.json"));
            ElementKit kit = Fire();
            int played = 0;
            foreach (AttackPattern shipped in EnemyRoster.Parse(roster).Get("ash_revenant").Strings)
                foreach (AttackPattern each in shipped.Forked != null ? new[] { shipped, shipped.Forked } : new[] { shipped })
                {
                    EnemyDefinition enemy = EnemyRoster.Parse(roster).Get("ash_revenant");
                    enemy.Strings = new[] { new AttackPattern(each.Name, each.Strikes) };
                    enemy.ChangeAtHealth = 0f;

                    const int Level = 5;
                    var setup = new DuelSetup { PlayerElement = Element.Fire, PlayerLevel = Level, ScaleToBuild = true, Seed = 11, Kit = kit };
                    int matchup = DifficultyScale.Matchup(enemy, Element.Fire, setup.StrongAgainst, setup.WeakAgainst);
                    setup.AddEnemy(enemy, Level + rating - GameConfig.RatingEven - DifficultyScale.RankModifier(EnemyRank.Standard) - matchup, EnemyRank.Standard);
                    var engine = new DuelEngine(setup, null);

                    float toldAt = 0f; bool answered = false; int dodged = 0, strings = 0;
                    engine.OnEvent += e =>
                    {
                        if (e.Type == DuelEventType.TelegraphStarted) { toldAt = engine.Time; answered = false; }
                        else if (e.Type == DuelEventType.StrikeDodged) dodged++;
                        else if (e.Type == DuelEventType.StringEnded) strings++;
                    };
                    float full = engine.PlayerHp;
                    for (float t = 0f; t < 30f && engine.Outcome == DuelOutcome.Ongoing; t += step)
                    {
                        DuelEnemy front = engine.Front;
                        if (front.State == EnemyState.Telegraph && !front.CurrentStrike.Feint && !answered
                            && engine.Time - toldAt >= react - 1e-4f)
                        {
                            Evasion evasion = Hardest(front.CurrentStrike.Side);
                            if (front.SecondsToImpact <= To(evasion) - 0.005f && engine.CanDodge)
                            {
                                engine.Evade(evasion);
                                answered = true;
                            }
                        }
                        engine.Tick(step);
                    }
                    string what = $"{each.Name}{(each == shipped ? "" : " (fork)")} at rating {rating}, {step * 1000f:F0} ms steps, {react:F2} s to react";
                    if (engine.PlayerHp < full) failed.Add(what + ": hurt");
                    else if (strings < 3 || dodged < 3) failed.Add(what + $": only {strings} strings and {dodged} blows evaded");
                    played++;
                }
            return played;
        }
    }
}
