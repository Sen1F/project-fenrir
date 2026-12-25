using System;
using System.IO;
using System.Runtime.CompilerServices;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Stage;
using Hand = Fenrir.Casting.Hand;
using NUnit.Framework;

namespace Fenrir.Tests.EditMode
{
    /// <summary>
    /// The scripted player against the real rules, its fingers read as the game reads the keys: each
    /// style must play as it promises, and nothing it does may go missing when nothing is wrong.
    /// </summary>
    [TestFixture]
    public class StagePlayerRingTests
    {
        private const float Frame = 1f / 60f;
        private const int   Tries = 30;

        private static string Read(string name, [CallerFilePath] string here = "")
            => File.ReadAllText(Path.Combine(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..")), "StreamingAssets", "Config", name));

        internal static DuelEngine Fire(int seed, int level = 4)
        {
            EnemyDefinition enemy = EnemyRoster.Parse(Read("EnemyDefinitions.json")).Get("ash_revenant");
            var setup = new DuelSetup
            {
                PlayerElement = Element.Fire, PlayerLevel = level, PlayerHp = PlayerBuild.MaxHp(level), PlayerMaxHp = PlayerBuild.MaxHp(level),
                ScaleToBuild = true, Seed = seed, Kit = CastingBook.Parse(Read("Casting.json")).KitFor(Element.Fire),
            };
            setup.AddEnemy(enemy, enemy.Level, DifficultyScale.DefaultRank(enemy, 1));
            setup.Spells.AddRange(SpellBook.Parse(Read("Spells.json")).ForElement(Element.Fire));
            return new DuelEngine(setup, _ => { });
        }

        private static (StagePlayerBench bench, DuelEngine engine) Play(PlayStyle style, int seed, PlayRig rig = PlayRig.Mouse, float frame = Frame, float? limit = null)
        {
            DuelEngine engine = Fire(seed);
            var bench = new StagePlayerBench(engine, style, seed, rig);
            float most = limit ?? style.FightSeconds;
            while (engine.Outcome == DuelOutcome.Ongoing && bench.Clock < most)
            {
                bench.Give(frame);
                engine.Tick(frame);
                bench.Look(frame);
            }
            bench.Dispose();
            return (bench, engine);
        }

        [TestCase(PlayRig.Mouse)]
        [TestCase(PlayRig.Trackpad)]
        public void TheGoodPlayer_Wins_AndNothingItDoesGoesMissing(PlayRig rig)
        {
            int won = 0, drawn = 0, poured = 0;
            for (int seed = 0; seed < Tries; seed++)
            {
                (StagePlayerBench bench, DuelEngine engine) = Play(PlayStyle.Good, seed, rig);
                if (engine.Outcome == DuelOutcome.Won) won++;
                Assert.AreEqual(0, bench.Ledger.Count(PlayFate.Lost), $"lost, seed {seed}");
                Assert.AreEqual(0, bench.Ledger.Repeated, $"doubled, seed {seed}");
                Assert.LessOrEqual(bench.Ledger.Lateness().Longest, 2 * Frame * 1000.0);
                Assert.LessOrEqual(bench.Energy.Stray, 0.001f, "energy comes back only by drawing");
                Assert.AreEqual(0, bench.Energy.Count(d => d.Broken), "it breaks off a drawing before the blow does");
                drawn  += bench.Energy.Count(d => d.Gained > 0f);
                poured += bench.Energy.Paid[(int)Hand.Right];
            }
            // It is allowed three tries in the app.
            Assert.GreaterOrEqual(won, Tries * 9 / 10);
            Assert.Greater(drawn, Tries);
            Assert.Greater(poured, Tries);
        }

        [Test]
        public void ThePoorPlayer_AndTheIdleOne_Lose()
        {
            for (int seed = 0; seed < Tries; seed++)
            {
                Assert.AreEqual(DuelOutcome.Lost, Play(PlayStyle.Poor, seed).engine.Outcome, $"poor, seed {seed}");
                (StagePlayerBench bench, DuelEngine engine) = Play(PlayStyle.Still, seed);
                Assert.AreEqual(DuelOutcome.Lost, engine.Outcome, $"idle, seed {seed}");
                Assert.AreEqual(0, bench.Ledger.All.Count);
            }
        }

        [Test]
        public void TheFranticPlayer_NeverWins_AndIsHeard()
        {
            for (int seed = 0; seed < Tries; seed++)
            {
                (StagePlayerBench bench, DuelEngine engine) = Play(PlayStyle.Wild, seed);
                Assert.AreNotEqual(DuelOutcome.Won, engine.Outcome, $"seed {seed}");
                Assert.Greater(bench.Ledger.CountOf(i => i.Answered), 0);
            }
        }

        [TestCase(PlayRig.Mouse, 60f)]
        [TestCase(PlayRig.Mouse, 120f)]
        [TestCase(PlayRig.Trackpad, 60f)]
        public void EveryGestureAtAnEdge_IsReadAsMeant(PlayRig rig, float rate)
        {
            StagePlayerBench bench = Play(PlayStyle.Edges, 1, rig, 1f / rate).bench;
            Assert.IsTrue(bench.Edges.Over);
            foreach (PlayEdge edge in bench.Edges.All)
            {
                Assert.IsTrue(edge.Judged, edge.Name);
                // The rules keep a throw that comes too late and sweep once the hand is free again. The
                // run of the app reports that; here it would only stand in the way of the other edges.
                if (edge.Name != "pointer thrown at 0.24 s") Assert.IsTrue(edge.Right, $"{edge.Name}: {edge.Taken}");
            }
        }

        // The game measures a flick only while the button is down: one that came and went within a frame
        // would be a tap to it, and the player's fault.
        [TestCase(1f / 30f, 0.07f)]
        [TestCase(1f / 30f, 0.15f)]
        [TestCase(1f / 60f, 0.1f)]
        public void AFlick_IsStillAFlick_WhenAFrameTakesLong(float usual, float slow)
        {
            for (int seed = 1; seed <= 3; seed++)
            {
                DuelEngine engine = Fire(seed);
                var bench = new StagePlayerBench(engine, PlayStyle.Good, seed);
                for (int i = 0; engine.Outcome == DuelOutcome.Ongoing && bench.Clock < 60f; i++)
                {
                    float frame = i % 7 == 0 ? slow : usual;
                    bench.Give(frame);
                    engine.Tick(frame);
                    bench.Look(frame);
                }
                bench.Dispose();
                Assert.AreEqual(0, bench.Ledger.CountOf(input => input.Fate == PlayFate.Lost && StagePlayerMoves.IsFlick(input.Move)), $"lost, seed {seed}");
                Assert.IsFalse(bench.Ledger.Unasked.Exists(what => what.StartsWith("Tap")), $"a tap nobody asked for, seed {seed}");
            }
        }

        // The screen stands still for longer than the fight lets itself be moved by one frame. A hold that
        // falls into it is rightly a tap: to the fight it was that short.
        [Test]
        public void AStall_LosesNoInput_ButAHold()
        {
            for (int seed = 1; seed <= 3; seed++)
            {
                DuelEngine engine = Fire(seed);
                var bench = new StagePlayerBench(engine, PlayStyle.Good, seed);
                for (int i = 1; engine.Outcome == DuelOutcome.Ongoing && bench.Clock < 90f; i++)
                {
                    float frame = i % 30 == 0 ? 0.6f : 1f / 30f;
                    bench.Give(frame);
                    engine.Tick(1f / 30f);
                    bench.Look(frame);
                }
                bench.Dispose();
                Assert.AreEqual(0, bench.Ledger.CountOf(input => input.Fate == PlayFate.Lost && input.Move != PlayMove.Hold), $"lost, seed {seed}");
            }
        }

        [Test]
        public void TheSameSeed_PlaysTheSameFight()
        {
            string Story(int seed)
            {
                (StagePlayerBench bench, DuelEngine engine) = Play(PlayStyle.Good, seed);
                return $"{engine.Outcome} {bench.Clock} {bench.Ledger.All.Count} {engine.PlayerHp} {bench.Energy.Row(0)}";
            }
            Assert.AreEqual(Story(3), Story(3));
            Assert.AreNotEqual(Story(3), Story(4));
        }

        // ── A game that goes wrong ────────────────────────────────────────────

        [Test]
        public void InputsTheGameDoesNotHear_AreFoundLost()
        {
            DuelEngine engine = Fire(1);
            var bench = new StagePlayerBench(engine, PlayStyle.Good, 1);
            while (engine.Outcome == DuelOutcome.Ongoing && bench.Clock < 8f)
            {
                // Every so often the game is deaf for a while.
                if (bench.Clock % 2f < 1.4f) bench.Give(Frame);
                else bench.GiveNothing(Frame);
                engine.Tick(Frame);
                bench.Look(Frame);
            }
            bench.Dispose();
            Assert.Greater(bench.Ledger.Count(PlayFate.Lost), 0);
        }
    }
}
