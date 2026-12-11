using System;
using System.Collections.Generic;
using Fenrir.Evolution;
using Fenrir.Traits;

namespace Fenrir.Config
{
    /// <summary>
    /// Builds config objects from JSON text. Invalid content throws <see cref="FormatException"/>
    /// rather than loading partially, so a typo cannot silently weaken or disable a rule.
    /// </summary>
    public static class ConfigLoader
    {
        private const string WeightsKey    = "Weights";
        private const string SignaturesKey = "Signatures";
        private const string ElementKey    = "Element";
        private const string ThresholdsKey = "Thresholds";
        private const string MinKey        = "Min";
        private const string MaxKey        = "Max";

        public static TraitWeightsConfig ParseTraitWeights(string json)
        {
            Dictionary<string, object> entries = ReadSection(json, WeightsKey);

            var config = new TraitWeightsConfig();
            // The file replaces the C# defaults entirely; merging would hide removed entries.
            config.Weights.Clear();

            foreach (KeyValuePair<string, object> entry in entries)
            {
                string where = $"weights entry '{entry.Key}'";
                var deltas = new Dictionary<string, float>();

                foreach (KeyValuePair<string, object> delta in AsObject(entry.Value, where))
                {
                    RequireTraitName(delta.Key, where);
                    deltas[delta.Key] = AsFloat(delta.Value, $"'{delta.Key}' in {where}");
                }

                config.Weights[entry.Key] = deltas;
            }

            return config;
        }

        public static EvolutionSignaturesConfig ParseEvolutionSignatures(string json)
        {
            Dictionary<string, object> entries = ReadSection(json, SignaturesKey);

            var config = new EvolutionSignaturesConfig();
            foreach (KeyValuePair<string, object> entry in entries)
                config.Signatures[entry.Key] = ReadSignature(entry.Value, $"signature '{entry.Key}'");

            return config;
        }

        // ── Private ──────────────────────────────────────────────────────────

        private static EvolutionSignature ReadSignature(object value, string where)
        {
            Dictionary<string, object> fields = AsObject(value, where);

            if (!fields.TryGetValue(ElementKey, out object rawElement) || !(rawElement is string element))
                throw new FormatException($"Missing string '{ElementKey}' in {where}.");

            if (!IsEnumName<Element>(element))
                throw new FormatException($"Unknown element '{element}' for key '{ElementKey}' in {where}.");

            if (!fields.TryGetValue(ThresholdsKey, out object rawThresholds))
                throw new FormatException($"Missing '{ThresholdsKey}' in {where}.");

            Dictionary<string, object> thresholds = AsObject(rawThresholds, $"'{ThresholdsKey}' of {where}");

            // With no thresholds every profile qualifies, and evolution is permanent.
            if (thresholds.Count == 0)
                throw new FormatException($"Empty '{ThresholdsKey}' in {where}.");

            var signature = new EvolutionSignature { Element = element };
            foreach (KeyValuePair<string, object> threshold in thresholds)
            {
                RequireTraitName(threshold.Key, where);
                signature.Thresholds[threshold.Key] =
                    ReadThreshold(threshold.Value, $"threshold '{threshold.Key}' of {where}");
            }

            return signature;
        }

        private static TraitThreshold ReadThreshold(object value, string where)
        {
            Dictionary<string, object> fields = AsObject(value, where);

            var threshold = new TraitThreshold
            {
                Min = ReadBound(fields, MinKey, where),
                Max = ReadBound(fields, MaxKey, where)
            };

            if (!threshold.Min.HasValue && !threshold.Max.HasValue)
                throw new FormatException($"Neither '{MinKey}' nor '{MaxKey}' set in {where}.");

            return threshold;
        }

        private static float? ReadBound(Dictionary<string, object> fields, string key, string where)
        {
            if (!fields.TryGetValue(key, out object value) || value == null) return null;
            return AsFloat(value, $"'{key}' in {where}");
        }

        private static Dictionary<string, object> ReadSection(string json, string key)
        {
            Dictionary<string, object> root = AsObject(JsonLite.Parse(json), "the root value");

            if (!root.TryGetValue(key, out object section))
                throw new FormatException($"Missing top-level key '{key}'.");

            return AsObject(section, $"top-level key '{key}'");
        }

        private static Dictionary<string, object> AsObject(object value, string where) =>
            value as Dictionary<string, object>
            ?? throw new FormatException($"Expected an object for {where}.");

        private static float AsFloat(object value, string where)
        {
            if (value is double number && !float.IsInfinity((float)number))
                return (float)number;

            throw new FormatException($"Expected a number in float range for {where}.");
        }

        private static void RequireTraitName(string name, string where)
        {
            if (!IsEnumName<TraitKey>(name))
                throw new FormatException($"Unknown trait '{name}' in {where}.");
        }

        // Compares names only: Enum.TryParse would also accept numeric strings such as "3".
        private static bool IsEnumName<T>(string name) where T : struct, Enum
        {
            foreach (string candidate in Enum.GetNames(typeof(T)))
                if (string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase))
                    return true;

            return false;
        }
    }
}
