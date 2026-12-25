using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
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
            public void EnemyDies() => Died = true;
            public void PlayerDies() => Fell = true;
        }

        private static EnemyDefinition Swordsman([CallerFilePath] string here = "")
        {
            string assets = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", ".."));
            return EnemyRoster.Parse(File.ReadAllText(Path.Combine(assets, "StreamingAssets", "Config", "EnemyDefinitions.json"))).Get("ash_revenant");
        }

        private static (Watcher seen, DuelEngine engine) Fight(int seed, float frame, Action<DuelEngine, float> play)
        {
            var setup = new DuelSetup { PlayerLevel = 4, PlayerHp = PlayerBuild.MaxHp(4), PlayerMaxHp = PlayerBuild.MaxHp(4), ScaleToBuild = true, Seed = seed };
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

        // What the watched duel promises: a defeat that takes a while, then a win with everything in it.
        [Test]
        public void TheWatchedPlayer_LosesWhenItShould_AndWinsWithEveryDefence()
        {
            const float frame = 1f / 60f;
            const int tries = 40;
            int won = 0, broken = 0;
            var seen = new HashSet<string>();
            for (int seed = 0; seed < tries; seed++)
            {
                foreach (bool loses in new[] { true, false })
                {
                    WatchedPlayer player = null;
                    (Watcher watched, DuelEngine engine) = Fight(seed, frame, (rules, _) =>
                    {
                        if (player == null)
                        {
                            player = new WatchedPlayer(rules, loses, seed);
                            rules.OnEvent += e =>
                            {
                                if (loses) return;
                                if (e.Type == DuelEventType.StrikeDodged) seen.Add(((Evasion)e.Detail).ToString());
                                else if (e.Type == DuelEventType.StrikeBlocked || e.Type == DuelEventType.StrikePerfectBlocked || e.Type == DuelEventType.StrikeParried) seen.Add(e.Type.ToString());
                                else if (e.Type == DuelEventType.GuardBroken) broken++;
                            };
                        }
                        player.Advance(frame);
                    });
                    if (loses)
                    {
                        Assert.AreEqual(DuelOutcome.Lost, engine.Outcome, $"seed {seed}");
                        Assert.Greater(watched.Clock, 7f, "too quick to be believed");
                    }
                    else if (engine.Outcome == DuelOutcome.Won) won++;
                }
            }
            Assert.GreaterOrEqual(won, tries - 2);
            Assert.GreaterOrEqual(broken, tries * 2);
            Assert.AreEqual(7, seen.Count, string.Join(", ", seen));
        }
    }
}
