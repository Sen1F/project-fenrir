using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using Fenrir.Config;
using Fenrir.Evolution;
using Fenrir.Run;
using Fenrir.Traits;

namespace Fenrir.Tests.EditMode
{
    /// <summary>
    /// Holds the shipped trait weights and signatures to what the path can offer. Play styles are
    /// written as the signals they send; tools/offline-sim.sh forms measures the same with real fights.
    /// </summary>
    public class FormReachTests
    {
        private static string Shipped(string file, [CallerFilePath] string thisFile = "")
            => File.ReadAllText(Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", "StreamingAssets", "Config", file));

        private static TraitWeightsConfig Weights() => ConfigLoader.ParseTraitWeights(Shipped("TraitWeights.json"));
        private static EvolutionSignaturesConfig Signatures()
            => ConfigLoader.ParseEvolutionSignatures(Shipped("EvolutionSignatures.json"));

        [Test]
        public void ShippedWeights_MatchTheDefaultsTheGameFallsBackTo()
        {
            Dictionary<string, Dictionary<string, float>> shipped = Weights().Weights, fallback = new TraitWeightsConfig().Weights;
            Assert.AreEqual(fallback.Count, shipped.Count);
            foreach (KeyValuePair<string, Dictionary<string, float>> entry in fallback)
            {
                Assert.IsTrue(shipped.ContainsKey(entry.Key), entry.Key);
                Assert.AreEqual(entry.Value.Count, shipped[entry.Key].Count, entry.Key);
                foreach (KeyValuePair<string, float> delta in entry.Value)
                    Assert.AreEqual(delta.Value, shipped[entry.Key][delta.Key], 0.0001f, entry.Key);
            }
        }

        [Test]
        public void ShippedSignatures_CoverEveryForm_WithItsElement()
        {
            Dictionary<string, EvolutionSignature> signatures = Signatures().Signatures;
            int forms = 0;
            foreach (string id in FormLibrary.AllIds)
            {
                forms++;
                FormLibrary.TryGet(id, out FormLibrary.Form form);
                Assert.IsTrue(signatures.ContainsKey(id), id);
                Assert.AreEqual(form.Element.ToString(), signatures[id].Element, id);
            }
            Assert.AreEqual(forms, signatures.Count);
        }

        [Test]
        public void ANeutralPlayer_IsOfferedNothing()
        {
            var checker = new EvolutionChecker(Signatures());
            foreach (Element element in new[] { Element.Fire, Element.Water, Element.Earth, Element.Air })
                Assert.AreEqual(0, checker.Check(TraitProfile.Neutral(), element).Length, element.ToString());
        }

        // Signals as a style sends them by the second shrine: choices at the forks, then combat.
        private static readonly Dictionary<string, Func<BehaviorEvent[]>> StyleSignals = new()
        {
            // Every fight, guards broken, hits traded, never a dodge.
            ["fighter"] = () => Join(
                Of<FightSoughtEvent>(3), Of<CreatureHuntedEvent>(1), Of<CreatureHuntedRepeatEvent>(1),
                Of<NightExplorationEvent>(1), Of<ExtendedDangerZoneEvent>(1), Of<ExtendedSafeZoneEvent>(1),
                Of<CombatCompletedNoDodgeEvent>(7), Of<HitTakenNoDodgeEvent>(6), Of<BlockUsedEvent>(4), Of<CounterLandedEvent>(4)),
            // Reads and parries, goes by night, follows the hidden path.
            ["seeker"] = () => Join(
                Of<FightAvoidedEvent>(2), Of<PathLeftEvent>(1), Of<CampReadEvent>(1), Of<LoreObjectReadEvent>(3),
                Of<FightSoughtEvent>(1), Of<NightExplorationEvent>(1), Of<ExtendedDangerZoneEvent>(1),
                Of<SecretAreaDiscoveredEvent>(1), Of<ExtendedSafeZoneEvent>(1), Of<CombatCompletedNoDodgeEvent>(4),
                Of<LightMixEvent>(4), Of<CounterLandedEvent>(10), Of<HitTakenNoDodgeEvent>(2)),
            // Perfect blocks, saved energy, spares and rests.
            ["patient"] = () => Join(
                Of<FightAvoidedEvent>(2), Of<PathLeftEvent>(1), Of<LoreObjectReadEvent>(1), Of<CreatureSparedEvent>(1),
                Of<FightSoughtEvent>(1), Of<ExtendedSafeZoneEvent>(2), Of<CombatCompletedNoDodgeEvent>(4),
                Of<LightMixEvent>(4), Of<PerfectBlockEvent>(15), Of<AbilityUsedFullEnergyEvent>(5), Of<HitTakenNoDodgeEvent>(2)),
            // Holds the guard up, looks after what came before, rests.
            ["keeper"] = () => Join(
                Of<FightAvoidedEvent>(2), Of<PathLeftEvent>(1), Of<LoreObjectReadEvent>(2), Of<CampReadEvent>(1),
                Of<FightSoughtEvent>(1), Of<CreatureHuntedRepeatEvent>(1), Of<ExtendedSafeZoneEvent>(2),
                Of<CombatCompletedNoDodgeEvent>(4), Of<LightMixEvent>(4), Of<BlockUsedEvent>(12), Of<HitTakenNoDodgeEvent>(3)),
            // Goes around every fight it can.
            ["wanderer"] = () => Join(
                Of<FightAvoidedEvent>(3), Of<PathLeftEvent>(1), Of<LoreObjectReadEvent>(2), Of<CreatureSparedEvent>(1),
                Of<SecretAreaDiscoveredEvent>(1), Of<ExtendedSafeZoneEvent>(2), Of<DodgeUsedEvent>(3),
                Of<LightMixEvent>(3), Of<HitTakenNoDodgeEvent>(2)),
        };

        [TestCase("fighter", Element.Fire,  "inferno")]
        [TestCase("keeper",  Element.Fire,  "phoenix_flame")]
        [TestCase("seeker",  Element.Fire,  "plasma")]
        [TestCase("patient", Element.Water, "abyssal_current")]
        [TestCase("fighter", Element.Water, "tidal_wrath")]
        [TestCase("keeper",  Element.Water, "mirror_surface")]
        [TestCase("keeper",  Element.Earth, "bedrock")]
        [TestCase("wanderer", Element.Earth, "verdant_growth")]
        [TestCase("fighter", Element.Earth, "seismic")]
        [TestCase("seeker",  Element.Air,   "galeform")]
        [TestCase("fighter", Element.Air,   "tempest")]
        [TestCase("patient", Element.Air,   "whisper")]
        [TestCase("wanderer", Element.Water, "")]
        public void AStyle_ReachesItsForm(string style, Element element, string expected)
        {
            var accumulator = new TraitAccumulator(TraitProfile.Neutral(), Weights(), new EvolutionChecker(Signatures()));
            foreach (BehaviorEvent signal in StyleSignals[style]()) accumulator.Process(signal);

            EvolutionCandidate[] candidates = accumulator.CheckEligibility(element);
            Assert.AreEqual(expected, candidates.Length > 0 ? candidates[0].EvolutionId : "");
        }

        private static BehaviorEvent[] Of<T>(int count) where T : BehaviorEvent, new()
        {
            var signals = new BehaviorEvent[count];
            for (int i = 0; i < count; i++) signals[i] = new T();
            return signals;
        }

        private static BehaviorEvent[] Join(params BehaviorEvent[][] parts)
        {
            var all = new List<BehaviorEvent>();
            foreach (BehaviorEvent[] part in parts) all.AddRange(part);
            return all.ToArray();
        }
    }
}
