using System.Collections.Generic;
using System.Text.RegularExpressions;
using Fenrir.Duel;
using Fenrir.Stage;
using NUnit.Framework;

namespace Fenrir.Tests.EditMode
{
    /// <summary>The story of a fight, by which it is judged without having been watched.</summary>
    [TestFixture]
    public class StagePlayerStoryTests
    {
        private const float Frame = 1f / 60f;

        private static List<string> Tell(PlayStyle style, int seed)
        {
            var lines = new List<string>();
            DuelEngine engine = StagePlayerRingTests.Fire(seed);
            engine.OnEvent += e =>
            {
                if (StagePlayerStory.Of(e, engine) is string words) lines.Add($"{words} [{StagePlayerStory.Standing(engine)}]");
            };
            using var bench = new StagePlayerBench(engine, style, seed);
            while (engine.Outcome == DuelOutcome.Ongoing && bench.Clock < style.FightSeconds)
            {
                bench.Give(Frame);
                engine.Tick(Frame);
                bench.Look(Frame);
            }
            return lines;
        }

        [Test]
        public void AFight_IsToldWithItsStrings_Blows_Answers_Casts_AndDamage()
        {
            List<string> lines = Tell(PlayStyle.Good, 1);
            foreach (string part in new[] { "STRING ", "BLOW 1 of ", "answer: ", "cast bolt", "cast sweep", " damage, in an opening", " spent", "GUARD BROKEN", "energy, enemy " })
                Assert.IsTrue(lines.Exists(line => line.Contains(part)), part);
            // A number where a word belongs means an event the story misreads.
            Assert.IsFalse(lines.Exists(line => Regex.IsMatch(line, @"^cast \w+ -?\d")));
        }

        [Test]
        public void EveryLine_SaysHowBothStand()
        {
            List<string> lines = Tell(PlayStyle.Poor, 2);
            Assert.Greater(lines.Count, 0);
            foreach (string line in lines)
                Assert.IsTrue(Regex.IsMatch(line, @"\[player \d+% health \d+% energy, enemy \d+% health \d+% guard\]$"), line);
        }

        [Test]
        public void ToTheEnd_IsOneFightWithoutALimitThatMatters_AndLeavesTheStyleAlone()
        {
            PlayRequest request = PlayRequest.Read(new[] { "game", "-stagePlayer", "/x", "-stagePlayerStyle", "frantic", "-stagePlayerToTheEnd" });
            Assert.AreEqual("", request.Trouble ?? "");
            Assert.AreEqual(1, request.Style.MostFights);
            Assert.IsTrue(request.Style.Finishes);
            Assert.AreEqual(PlayStyle.EndlessSeconds, request.Style.FightSeconds);
            Assert.Greater(request.Seconds, request.Style.FightSeconds);
            Assert.Less(PlayStyle.Wild.FightSeconds, PlayStyle.EndlessSeconds);
            Assert.IsFalse(PlayStyle.Wild.Finishes);
        }
    }
}
