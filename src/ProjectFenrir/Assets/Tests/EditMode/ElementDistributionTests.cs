using System;
using System.Collections.Generic;
using NUnit.Framework;
using Fenrir.Awakening;
using Fenrir.Config;

namespace Fenrir.Tests.EditMode
{
    public class ElementDistributionTests
    {
        [Test]
        public void SameSeed_AlwaysProducesSameElement()
        {
            Guid seed = Guid.NewGuid();
            Element first  = ElementDistribution.Derive(seed);
            Element second = ElementDistribution.Derive(seed);
            Assert.AreEqual(first, second);
        }

        [Test]
        public void DifferentSeeds_ProduceDiverseElements()
        {
            var seen = new HashSet<Element>();
            for (int i = 0; i < 1000; i++)
                seen.Add(ElementDistribution.Derive(Guid.NewGuid()));

            // In MVP, only Common elements (Fire/Water/Earth/Air) are active.
            // We should see all four given enough samples.
            Assert.GreaterOrEqual(seen.Count, 4,
                "At least 4 distinct elements expected from 1000 seeds.");
        }

        [Test]
        public void CommonBand_ContainsAllFourElements()
        {
            // Force seeds into the Common band by constructing GUIDs
            // whose first 8 bytes yield a value below 0.930 * long.MaxValue.
            // Simpler: just use enough random seeds — statistically certain at N=5000.
            var seen = new HashSet<Element>();
            for (int i = 0; i < 5000; i++)
                seen.Add(ElementDistribution.Derive(Guid.NewGuid()));

            Assert.IsTrue(seen.Contains(Element.Fire),  "Fire missing from distribution");
            Assert.IsTrue(seen.Contains(Element.Water), "Water missing from distribution");
            Assert.IsTrue(seen.Contains(Element.Earth), "Earth missing from distribution");
            Assert.IsTrue(seen.Contains(Element.Air),   "Air missing from distribution");
        }

        [Test]
        public void CommonElements_AreRoughlyEvenlySplit()
        {
            // Regression: reading GUID bytes directly gave every seed the same element.
            const int Samples = 8000;
            var counts = new Dictionary<Element, int>();
            for (int i = 0; i < Samples; i++)
            {
                Element element = ElementDistribution.Derive(Guid.NewGuid());
                counts.TryGetValue(element, out int count);
                counts[element] = count + 1;
            }

            // Each Common element should take about a quarter; allow a wide band for chance.
            foreach (Element element in new[] { Element.Fire, Element.Water, Element.Earth, Element.Air })
            {
                counts.TryGetValue(element, out int count);
                Assert.Greater(count, Samples * 18 / 100, $"{element} is under-represented");
                Assert.Less(count, Samples * 32 / 100, $"{element} is over-represented");
            }
        }

        [Test]
        public void CommonElements_EachTakeAQuarter_IncludingTheFallbackFromRarerBands()
        {
            // Regression: rolls in the rarer bands all fell back to Air, giving it about 30%.
            const int Samples = 40000;
            var rng    = new Random(20261211);
            var bytes  = new byte[16];
            var counts = new Dictionary<Element, int>();
            for (int i = 0; i < Samples; i++)
            {
                rng.NextBytes(bytes);
                Element element = ElementDistribution.Derive(new Guid(bytes));
                counts.TryGetValue(element, out int count);
                counts[element] = count + 1;
            }

            Assert.AreEqual(4, counts.Count, "only Common elements are expected");
            foreach (Element element in new[] { Element.Fire, Element.Water, Element.Earth, Element.Air })
            {
                counts.TryGetValue(element, out int count);
                double share = (double)count / Samples;
                Assert.AreEqual(0.25, share, 0.015, $"{element} share");
            }
        }

        [Test]
        public void KnownSeeds_KeepTheirElementForever()
        {
            // A seed's element is the player's identity. These pins fail if the mapping ever changes.
            Assert.AreEqual(Element.Air,   ElementDistribution.Derive(new Guid("3f2504e0-4f89-41d3-9a0c-0305e82c3301")));
            Assert.AreEqual(Element.Earth, ElementDistribution.Derive(Guid.Empty));
            Assert.AreEqual(Element.Water, ElementDistribution.Derive(new Guid("6ba7b810-9dad-11d1-80b4-00c04fd430c8")));
        }

        [Test]
        public void GuidEmpty_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => ElementDistribution.Derive(Guid.Empty));
        }

        [Test]
        public void Result_IsDefinedElement()
        {
            for (int i = 0; i < 100; i++)
            {
                Element result = ElementDistribution.Derive(Guid.NewGuid());
                Assert.IsTrue(Enum.IsDefined(typeof(Element), result),
                    $"Got undefined Element value: {result}");
                Assert.AreNotEqual(Element.None, result,
                    "Distribution must never return Element.None");
            }
        }
    }
}
