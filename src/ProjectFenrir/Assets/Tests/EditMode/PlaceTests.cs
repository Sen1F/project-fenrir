using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Fenrir.Stage;
using NUnit.Framework;

namespace Fenrir.Tests.EditMode
{
    [TestFixture]
    public class PlaceTests
    {
        private const string Small = @"{
            ""id"": ""small"", ""name"": ""Small"", ""seed"": 1, ""start"": ""a"",
            ""ground"": { ""west"": -10, ""east"": 10, ""south"": -10, ""north"": 10, ""dropZ"": 8 },
            ""points"": [ { ""id"": ""a"", ""at"": [0, -5], ""lookAt"": [0, 0] },
                          { ""id"": ""b"", ""at"": [2, 0],  ""lookAt"": [0, 5] } ],
            ""links"":  [ { ""from"": ""a"", ""to"": ""b"", ""via"": [[1, -3], [2, -1]] } ] }";

        private static string Ravine([CallerFilePath] string thisFile = "")
            => File.ReadAllText(Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", "StreamingAssets", "Config", "Places", "char_ravine.json"));

        [Test]
        public void Ravine_HasOneForkAndOneEnemy()
        {
            PlaceDefinition place = PlaceReader.Parse(Ravine());

            Assert.AreEqual(1, place.Points.Count(p => p.HasEnemy));
            Assert.AreEqual("ash_revenant", place.Points.Single(p => p.HasEnemy).Enemy);
            // From the split there are two ways on besides the way back.
            Assert.AreEqual(3, place.WaysFrom("split").Count);
        }

        [Test]
        public void Ravine_EnemyStandsWithinReachOfThePlayer()
        {
            PlacePoint duel = PlaceReader.Parse(Ravine()).Points.Single(p => p.HasEnemy);
            float distance = duel.At.DistanceTo(duel.EnemyAt);
            Assert.GreaterOrEqual(distance, 2.5f);
            Assert.LessOrEqual(distance, 4f);
        }

        [Test]
        public void Ravine_NothingBurnsBehindTheEnemy()
        {
            // As the player sees it from where the fight is fought: hood and blade need something dark and cool behind them.
            const float Clear = 9f, Fullest = 1f;
            PlaceDefinition place = PlaceReader.Parse(Ravine());
            Spot eye = place.Points.Single(p => p.HasEnemy).At;

            void Keeps(float x, float z, float width, string name)
            {
                if (z <= eye.Z) return;
                float beside = Math.Abs(x - eye.X) - width * 0.5f;
                Assert.GreaterOrEqual(Math.Atan2(beside, z - eye.Z) * 180.0 / Math.PI, Clear, name);
            }
            foreach (PlaceFire fire in place.Fires) Keeps(fire.At.X, fire.At.Z, fire.Width, $"the fire at {fire.At.X}, {fire.At.Z}");
            foreach (PlaceTreeline line in place.Treelines)
                foreach (PlaceSlopeFire fire in line.Fires)
                {
                    Keeps(fire.X, line.Z - fire.Down * line.Depth, fire.Width, $"the fire on the slope at {fire.X}, {line.Z}");
                    Assert.LessOrEqual(fire.Down, Fullest);
                }
        }

        [Test]
        public void Route_RunsTheOtherWayRoundWhenWalkedBack()
        {
            PlaceDefinition place = PlaceReader.Parse(Small);
            PlaceLink link = place.Links[0];

            Spot[] there = place.Route(link, "a"), back = place.Route(link, "b");

            Assert.AreEqual(4, there.Length);
            Assert.AreEqual(-5f, there[0].Z);
            Assert.AreEqual(there[0].Z, back[3].Z);
            Assert.AreEqual(there[1].X, back[2].X);
        }

        [Test]
        public void OneWayLink_CannotBeWalkedBack()
        {
            PlaceDefinition place = PlaceReader.Parse(Small.Replace(@"""to"": ""b"",", @"""to"": ""b"", ""bothWays"": false,"));
            Assert.AreEqual(1, place.WaysFrom("a").Count);
            Assert.AreEqual(0, place.WaysFrom("b").Count);
        }

        [TestCase(@"""to"": ""b""", @"""to"": ""c""", "c")]
        [TestCase(@"""start"": ""a""", @"""start"": ""x""", "x")]
        [TestCase(@"""seed"": 1", @"""seed"": 1, ""sed"": 2", "sed")]
        [TestCase(@"""at"": [2, 0]", @"""at"": [2]", "at")]
        [TestCase(@"""at"": [2, 0]", @"""at"": [20, 0]", "b")]
        [TestCase(@"""id"": ""b""", @"""id"": ""a""", "a")]
        public void ABrokenPlace_IsRefusedAndNamesTheFault(string from, string to, string named)
        {
            var error = Assert.Throws<FormatException>(() => PlaceReader.Parse(Small.Replace(from, to)));
            Assert.IsTrue(error.Message.Contains(named), error.Message);
        }

        [Test]
        public void APointNothingLeadsTo_IsRefused()
        {
            string cut = Small.Substring(0, Small.IndexOf(@"""links""", StringComparison.Ordinal)) + @"""links"": [] }";
            Assert.Throws<FormatException>(() => PlaceReader.Parse(cut));
        }
    }
}
