using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Stage;
using NUnit.Framework;

namespace Fenrir.Tests.EditMode
{
    /// <summary>The real rules shown on a stage: every blow must be seen to land when it lands.</summary>
    [TestFixture]
    public class StageDuelTests
    {
        private const float Limit = 120f;

        private sealed class Watcher : IDuelStage
        {
            public float Clock, Worst;
            public int Begun, Landed, Pulled, Lost, Slips, Thrown, Breaks, Openings, Closings;
            public bool Died, Fell;
            public readonly HashSet<Blow> Kinds = new();
            public int Casts, Arrived, Pourings, Marked, Rushes, Changes;
            public bool Drew;
            private readonly List<(CastLook look, float at)> _flying = new();
            private float _due = -1f;

            private void Met()
            {
                if (_due < 0f) { Lost++; return; }
                Landed++;
                Worst = Math.Max(Worst, Math.Abs(Clock - _due));
                _due = -1f;
            }

            public float Advance(float seconds) { Clock += seconds; return seconds; }
            public void BlowStarted(Blow blow, float untilContact, bool canBeGuarded)
            {
                Begun++;
                Kinds.Add(blow);
                _due = Clock + untilContact;
            }
            public void BlowEnded(BlowEnd end) => Met();
            public void KnockedAside(Blow blow) => Met();
            public void BlowPulled() { Pulled++; _due = -1f; }
            public void Approaches() { }
            public void Taunts() { }
            public void EnemySlips() => Slips++;
            public void PlayerThrown() => Thrown++;
            public void GuardWorn(Fighter whose, float left) { }
            public void GuardBroken(Fighter whose) => Breaks++;
            public void Opened(float seconds) => Openings++;
            public void OpeningClosed() => Closings++;
            public void PlayerSteps(Step step, float seconds) { }
            public void PlayerGuards(bool up) { }
            public void SlashLanded(Slash slash, bool heavy) { }
            public void SlashMissed(Slash slash) { }
            public void Finisher(Slash slash) { }
            public void CastThrown(Stage.Hand hand, CastLook look, Slash way, float untilItLands, string spell)
            {
                Casts++;
                _flying.Add((look, Clock + untilItLands));
            }
            public void CastLanded(CastLook look, Slash way, bool open, bool staggers)
            {
                // A pour is one flame that goes on burning: it has no throw for each bite.
                if (look == CastLook.Pour) return;
                int which = _flying.FindIndex(f => f.look == look);
                if (which < 0) { Lost++; return; }
                Arrived++;
                Worst = Math.Max(Worst, Math.Abs(Clock - _flying[which].at));
                _flying.RemoveAt(which);
            }
            public void Pours(Stage.Hand hand, bool on) { if (on) Pourings++; }
            public void Draws(bool on) => Drew |= on;
            public void EnemyMarked(int marks) => Marked = Math.Max(Marked, marks);
            public void EnemyRushes() => Rushes++;
            public void EnemyChanges() => Changes++;
            public void EnemyDies() => Died = true;
            public void PlayerDies() => Fell = true;
        }

        private static string Read(string name, [CallerFilePath] string here = "")
        {
            string assets = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", ".."));
            return File.ReadAllText(Path.Combine(assets, "StreamingAssets", "Config", name));
        }

        private static EnemyDefinition Swordsman() => EnemyRoster.Parse(Read("EnemyDefinitions.json")).Get("ash_revenant");

        private static (Watcher seen, DuelEngine engine) Fight(int seed, float frame, Action<DuelEngine, float> play, bool casts = false)
        {
            var setup = new DuelSetup { PlayerLevel = 4, PlayerHp = PlayerBuild.MaxHp(4), PlayerMaxHp = PlayerBuild.MaxHp(4), ScaleToBuild = true, Seed = seed };
            if (casts)
            {
                setup.PlayerElement = Element.Fire;
                setup.Kit = CastingBook.Parse(Read("Casting.json")).KitFor(Element.Fire);
                setup.Spells.AddRange(SpellBook.Parse(Read("Spells.json")).ForElement(Element.Fire));
            }
            EnemyDefinition enemy = Swordsman();
            setup.AddEnemy(enemy, enemy.Level, DifficultyScale.DefaultRank(enemy, 1));
            var engine = new DuelEngine(setup, _ => { });
            var seen   = new Watcher();
            var duel   = new StageDuel(seen, engine);
            engine.OnEvent += duel.Handle;
            while (engine.Outcome == DuelOutcome.Ongoing && seen.Clock < Limit)
            {
                play(engine, seen.Clock);
                engine.Tick(seen.Advance(frame));
                duel.AfterTick();
            }
            return (seen, engine);
        }

        // Someone who knows the enemy by heart: out of the way of every blow at the last moment.
        private static void Avoid(DuelEngine rules, float clock)
        {
            const float lastMoment = 0.15f;
            DuelEnemy enemy = rules.Front;
            if (enemy == null || enemy.State != EnemyState.Telegraph || enemy.CurrentStrike.Feint || enemy.SecondsToImpact > lastMoment) return;
            rules.Evade(enemy.CurrentStrike.Side switch
            {
                StrikeSide.Left => Evasion.Right,
                StrikeSide.Low  => Evasion.Back,
                _               => Evasion.Left,
            });
        }

        [TestCase(1, 1f / 60f)]
        [TestCase(2, 1f / 60f)]
        [TestCase(3, 1f / 30f)]
        [TestCase(4, 1f / 120f)]
        public void EveryBlow_LandsOnScreenInTheFrameItLandsInTheRules(int seed, float frame)
        {
            (Watcher seen, _) = Fight(seed, frame, Avoid);
            Assert.Greater(seen.Landed, 20);
            Assert.AreEqual(0, seen.Lost, "a blow landed that was never seen to begin");
            Assert.LessOrEqual(seen.Worst, frame + 0.001f);
            Assert.GreaterOrEqual(seen.Kinds.Count, 5);
            Assert.Greater(seen.Pulled, 0, "its fakes should be seen as fakes");
        }

        [TestCase(1, 1f / 60f)]
        [TestCase(2, 1f / 30f)]
        [TestCase(3, 1f / 120f)]
        public void EveryCast_ArrivesOnScreenWhenItWasSaidTo(int seed, float frame)
        {
            StagePlayerBench player = null;
            (Watcher seen, _) = Fight(seed, frame, (rules, _) =>
            {
                player ??= new StagePlayerBench(rules, PlayStyle.Good, seed);
                player.Look(frame);
                player.Give(frame);
            }, casts: true);
            player?.Dispose();
            Assert.Greater(seen.Arrived, 5);
            Assert.AreEqual(0, seen.Lost, "something landed that was never seen to set off");
            Assert.LessOrEqual(seen.Worst, Math.Max(frame, 1f / 60f) + 0.001f);     // finer than anybody sees
            Assert.Greater(seen.Pourings, 0);
            Assert.Greater(seen.Marked, 0);
            Assert.IsTrue(seen.Drew);
            Assert.LessOrEqual(seen.Changes, 1);
        }

        [Test]
        public void ADefeat_IsShown()
        {
            (Watcher seen, DuelEngine engine) = Fight(5, 1f / 60f, (_, _) => { });
            Assert.AreEqual(DuelOutcome.Lost, engine.Outcome);
            Assert.IsTrue(seen.Fell);
            Assert.IsFalse(seen.Died);
        }

        [Test]
        public void AWin_IsShown_WithEveryOpeningClosed()
        {
            (Watcher seen, DuelEngine engine) = Fight(6, 1f / 60f, (rules, clock) =>
            {
                Avoid(rules, clock);
                if (rules.CanAct && rules.Front.State != EnemyState.Telegraph) rules.Slash((SlashDirection)((int)(clock * 3f) % 4));
            });
            Assert.AreEqual(DuelOutcome.Won, engine.Outcome);
            Assert.IsTrue(seen.Died);
            Assert.Greater(seen.Breaks, 0);
            Assert.GreaterOrEqual(seen.Closings, seen.Openings - 1);
            Assert.LessOrEqual(seen.Worst, 1f / 60f + 0.001f);
        }
    }
}
