#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Fenrir.Stage
{
    /// <summary>
    /// Which strings the enemy threw in a fight and how often, both endings of one together. No string
    /// coming twice running is not enough: two in turn for a whole fight are just as dull.
    /// </summary>
    public sealed class StagePlayerStrings
    {
        public const int    JudgedFrom = 10;          // strings; fewer say nothing about their mixture
        public const double MostOfOne  = 1.0 / 3.0;
        public const double MostOfTwo  = 1.0 / 2.0;

        private readonly Dictionary<string, int> _times = new();
        public int All { get; private set; }

        public void Thrown(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            _times.TryGetValue(name, out int before);
            _times[name] = before + 1;
            All++;
        }

        /// <summary>The most frequent first, by name where they are level.</summary>
        public List<KeyValuePair<string, int>> Sorted()
        {
            var sorted = new List<KeyValuePair<string, int>>(_times);
            sorted.Sort((a, b) => a.Value != b.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key));
            return sorted;
        }

        /// <summary>The share the most frequent ones, so many of them, have of all.</summary>
        public double Share(int most)
        {
            int n = 0;
            List<KeyValuePair<string, int>> sorted = Sorted();
            for (int i = 0; i < most && i < sorted.Count; i++) n += sorted[i].Value;
            return All > 0 ? n / (double)All : 0.0;
        }

        /// <summary>What is wrong with the mixture; empty if nothing is.</summary>
        public string Fault()
        {
            if (All < JudgedFrom) return "";
            List<KeyValuePair<string, int>> sorted = Sorted();
            if (Share(1) > MostOfOne) return $"{sorted[0].Key} was {sorted[0].Value} of its {All} strings (limit a third)";
            if (Share(2) > MostOfTwo) return $"{sorted[0].Key} and {sorted[1].Key} were {sorted[0].Value + sorted[1].Value} of its {All} strings (limit a half)";
            return "";
        }

        public override string ToString()
        {
            if (All == 0) return "no strings";
            var each = new List<string>();
            foreach (KeyValuePair<string, int> one in Sorted()) each.Add($"{one.Key} {one.Value}");
            return $"{All} strings: {string.Join(", ", each)}; the commonest {Percent(Share(1))}, the two commonest {Percent(Share(2))}";
        }

        private static string Percent(double share) => Math.Round(share * 100.0).ToString(CultureInfo.InvariantCulture) + "%";
    }
}
#endif
