using System;
using System.Collections.Generic;
using System.IO;
using Fenrir.Config;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using Fenrir.Duel;

namespace Fenrir.Tests.EditMode
{
    public class EnemyRosterTests
    {
        private static string ShippedFilePath([CallerFilePath] string thisFile = "")
            => Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", "StreamingAssets",
                            "Config", "EnemyDefinitions.json");

        private const string Valid =
            "{\"Id\":\"ash_wolf\",\"DisplayName\":\"Ash Wolf\",\"Element\":\"Fire\",\"MaxHealth\":80,"
          + "\"BaseAttack\":12,\"MoveSpeed\":4.5,\"Behaviours\":[\"Patrol\",\"Lunge\"]}";

        private static string Roster(params string[] enemies) => "{\"Enemies\":[" + string.Join(",", enemies) + "]}";

        private static FormatException AssertThrows(string json)
            => Assert.Throws<FormatException>(() => EnemyRoster.Parse(json));

        [Test]
        public void ShippedFile_Loads()
        {
            EnemyRoster roster = EnemyRoster.Parse(File.ReadAllText(ShippedFilePath()));

            Assert.AreEqual(6, roster.Count);
            EnemyDefinition boss = roster.Get("emberlord");
            Assert.IsTrue(boss.IsBoss);
            Assert.AreEqual(3, boss.Phases.Length);
        }

        [Test]
        public void ValidEntry_Loads()
            => Assert.AreEqual(1, EnemyRoster.Parse(Roster(Valid)).Count);

        [Test]
        public void ZeroMaxHealth_Throws_NamingTheEnemyAndField()
        {
            FormatException ex = AssertThrows(Roster(Valid.Replace("\"MaxHealth\":80", "\"MaxHealth\":0")));
            Assert.IsTrue(ex.Message.Contains("ash_wolf") && ex.Message.Contains("MaxHealth"), ex.Message);
        }

        [Test]
        public void ZeroMoveSpeed_Throws_NamingTheEnemyAndField()
        {
            FormatException ex = AssertThrows(Roster(Valid.Replace("\"MoveSpeed\":4.5", "\"MoveSpeed\":0")));
            Assert.IsTrue(ex.Message.Contains("ash_wolf") && ex.Message.Contains("MoveSpeed"), ex.Message);
        }

        [Test]
        public void MisspelledBehaviour_Throws_NamingTheEnemyAndBehaviour()
        {
            FormatException ex = AssertThrows(Roster(Valid.Replace("\"Lunge\"", "\"Lunj\"")));
            Assert.IsTrue(ex.Message.Contains("ash_wolf") && ex.Message.Contains("Lunj"), ex.Message);
        }

        [Test]
        public void MisspelledPhaseBehaviour_Throws()
        {
            string boss = "{\"Id\":\"emberlord\",\"DisplayName\":\"E\",\"Element\":\"Fire\",\"MaxHealth\":1200,"
                        + "\"BaseAttack\":35,\"MoveSpeed\":3,\"Phases\":[{\"PhaseIndex\":0,\"HealthThreshold\":1,"
                        + "\"Behaviours\":[\"HeavySlamm\"]}]}";
            FormatException ex = AssertThrows("{\"Bosses\":[" + boss + "]}");
            Assert.IsTrue(ex.Message.Contains("emberlord") && ex.Message.Contains("HeavySlamm"), ex.Message);
        }

        [Test]
        public void DuplicateId_Throws()
        {
            FormatException ex = AssertThrows(Roster(Valid, Valid));
            Assert.IsTrue(ex.Message.Contains("ash_wolf"), ex.Message);
        }

        [Test]
        public void ShippedFile_GivesTheRevenantStrings_OfEveryBlow_ThatGrowWithItsRating()
        {
            EnemyDefinition revenant = EnemyRoster.Parse(File.ReadAllText(ShippedFilePath())).Get("ash_revenant");
            Assert.GreaterOrEqual(revenant.Strings.Length, 8);

            var sides = new HashSet<StrikeSide>();
            bool heavy = false, feint = false;
            int longestEasy = 0, longestHard = 0;
            foreach (AttackPattern blows in revenant.Strings)
            {
                if (blows.Use != StringUse.Thrown) Assert.GreaterOrEqual(blows.Strikes.Length, 2, blows.Name);
                if (blows.Use == StringUse.Ordinary) Assert.IsNotNull(blows.Forked, blows.Name + " forks after its first blow");
                Assert.LessOrEqual(blows.Strikes.Length, 5, blows.Name);
                foreach (Strike blow in blows.Strikes)
                {
                    sides.Add(blow.Side);
                    heavy |= blow.Unblockable;
                    feint |= blow.Feint;
                    // What the fastest rating leaves of the tell before the floor applies.
                    if (!blow.Feint) Assert.Greater(blow.TelegraphSeconds / revenant.TempoFactor, GameConfig.MinTellSeconds, blows.Name);
                }
                if (blows.MinRating <= 2) longestEasy = Math.Max(longestEasy, blows.Strikes.Length);
                longestHard = Math.Max(longestHard, blows.Strikes.Length);
            }
            Assert.AreEqual(5, sides.Count, "left, right, overhead, low and thrust");
            Assert.IsTrue(heavy, "a blow that cannot be guarded");
            Assert.IsTrue(feint, "a fake");
            Assert.Greater(longestHard, longestEasy);

            foreach (AnswerKind habit in new[] { AnswerKind.Guard, AnswerKind.Sidestep, AnswerKind.Duck, AnswerKind.Back, AnswerKind.Parry })
                Assert.IsTrue(Array.Exists(revenant.Strings, blows => blows.Counters == habit), $"an answer to {habit}");
        }

        [Test]
        public void AString_MustHaveBlows_KnownSides_AndNotEndOnAFake()
        {
            string Roster(string strings) => "{ \"Enemies\": [ { \"Id\": \"x\", \"DisplayName\": \"X\", \"Element\": \"Fire\", "
                + "\"MaxHealth\": 10, \"BaseAttack\": 1, \"MoveSpeed\": 1, \"Behaviours\": [], \"Strings\": [" + strings + "] } ] }";
            const string good = "{ \"Id\": \"a\", \"Blows\": [ { \"Side\": \"Low\", \"Tell\": 0.5, \"Damage\": 1 } ] }";

            Assert.AreEqual(StrikeSide.Low, EnemyRoster.Parse(Roster(good)).Get("x").Strings[0].Strikes[0].Side);
            Assert.Throws<FormatException>(() => EnemyRoster.Parse(Roster("{ \"Id\": \"a\", \"Blows\": [] }")));
            Assert.Throws<FormatException>(() => EnemyRoster.Parse(Roster(good + "," + good)), "the same id twice");
            Assert.Throws<FormatException>(() => EnemyRoster.Parse(Roster(
                "{ \"Id\": \"a\", \"Blows\": [ { \"Side\": \"Behind\", \"Tell\": 0.5, \"Damage\": 1 } ] }")));
            Assert.Throws<FormatException>(() => EnemyRoster.Parse(Roster(
                "{ \"Id\": \"a\", \"Blows\": [ { \"Side\": \"Low\", \"Tell\": 0.5, \"Feint\": true } ] }")));
            Assert.Throws<FormatException>(() => EnemyRoster.Parse(Roster(
                "{ \"Id\": \"a\", \"MinRating\": 5, \"Blows\": [ { \"Side\": \"Low\", \"Tell\": 0.5, \"Damage\": 1 } ] }")),
                "nothing it knows at the lowest rating");
        }

        [Test]
        public void ShippedFile_CarriesLevelsAndFactors()
        {
            EnemyRoster roster = EnemyRoster.Parse(File.ReadAllText(ShippedFilePath()));
            EnemyDefinition revenant = roster.Get("ash_revenant");
            Assert.AreEqual(4, revenant.Level);
            Assert.AreEqual(2.0f, revenant.HealthFactor, 0.001f);
            Assert.AreEqual(0.8f, revenant.DamageFactor, 0.001f);
            Assert.AreEqual(0.75f, revenant.TempoFactor, 0.001f);
            Assert.AreEqual(6, roster.Get("emberlord").Level);
            Assert.AreEqual(1, roster.Get("ash_wolf").Level);
        }

        [Test]
        public void ShippedFile_TagsEveryCreature()
        {
            EnemyRoster roster = EnemyRoster.Parse(File.ReadAllText(ShippedFilePath()));
            Assert.AreEqual("Swift", string.Join(",", roster.Get("ash_wolf").Tags));
            Assert.AreEqual("Swift,Ranged", string.Join(",", roster.Get("flame_sprite").Tags));
            Assert.AreEqual("Brute", string.Join(",", roster.Get("ember_stag").Tags));
            Assert.AreEqual("Swift,Ranged", string.Join(",", roster.Get("inferno_wisp").Tags));
            Assert.AreEqual("Brute,Armoured", string.Join(",", roster.Get("ash_revenant").Tags));
            Assert.AreEqual("Brute,Armoured", string.Join(",", roster.Get("emberlord").Tags));
        }

        [Test]
        public void MissingTags_MeansNone()
            => Assert.AreEqual(0, EnemyRoster.Parse(Roster(Valid)).Get("ash_wolf").Tags.Length);

        [TestCase("\"Tags\":[\"Fast\"]")]
        [TestCase("\"Tags\":[\"0\"]")]
        [TestCase("\"Tags\":[3]")]
        public void UnknownTag_Throws_NamingTheEnemy(string field)
        {
            FormatException ex = AssertThrows(Roster(Valid.Replace("\"MaxHealth\":80", field + ",\"MaxHealth\":80")));
            Assert.IsTrue(ex.Message.Contains("ash_wolf"), ex.Message);
        }

        [Test]
        public void MissingLevelAndFactors_DefaultToTheBaseline()
        {
            EnemyDefinition wolf = EnemyRoster.Parse(Roster(Valid)).Get("ash_wolf");
            Assert.AreEqual(1, wolf.Level);
            Assert.AreEqual(1f, wolf.HealthFactor, 0.001f);
            Assert.AreEqual(1f, wolf.DamageFactor, 0.001f);
            Assert.AreEqual(1f, wolf.TempoFactor, 0.001f);
        }

        [TestCase("\"HealthFactor\":0")]
        [TestCase("\"DamageFactor\":-1")]
        [TestCase("\"TempoFactor\":0")]
        [TestCase("\"Level\":0")]
        [TestCase("\"Level\":\"four\"")]
        public void BadLevelOrFactor_Throws_NamingTheEnemy(string field)
        {
            FormatException ex = AssertThrows(Roster(Valid.Replace("\"MaxHealth\":80", field + ",\"MaxHealth\":80")));
            Assert.IsTrue(ex.Message.Contains("ash_wolf"), ex.Message);
        }

        [Test]
        public void EveryBehaviourInTheShippedFile_IsKnown()
        {
            foreach (string name in new[] { "Patrol", "Chase", "Graze", "Float", "Enrage", "Berserk", "Lunge",
                                            "RangedBurst", "Charge", "SlowCombo", "SpiralBurst", "HeavySlam",
                                            "BurningSwipe", "InfernoAura", "MeteorPlunge" })
                Assert.IsTrue(AttackLibrary.IsKnownBehaviour(name), name);
            Assert.IsFalse(AttackLibrary.IsKnownBehaviour("Lunj"));
        }
    }
}
