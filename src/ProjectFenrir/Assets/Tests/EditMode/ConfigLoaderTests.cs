using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using NUnit.Framework;
using Fenrir.Config;
using Fenrir.Evolution;

namespace Fenrir.Tests.EditMode
{
    public class ConfigLoaderTests
    {
        private const float Delta = 0.0001f;

        // ── JsonLite: values ─────────────────────────────────────────────────

        [Test]
        public void Parse_String_ReturnsString()
        {
            Assert.AreEqual("ember", (string)JsonLite.Parse("\"ember\""));
            Assert.AreEqual("", (string)JsonLite.Parse("\"\""));
        }

        [Test]
        public void Parse_Number_ReturnsDouble()
        {
            object value = JsonLite.Parse("42");

            Assert.IsTrue(value is double);
            Assert.AreEqual(42.0, (double)value, Delta);
            Assert.AreEqual(0.0, (double)JsonLite.Parse("0"), Delta);
            Assert.AreEqual(3.25, (double)JsonLite.Parse("3.25"), Delta);
        }

        [Test]
        public void Parse_NegativeNumbers()
        {
            Assert.AreEqual(-7.0, (double)JsonLite.Parse("-7"), Delta);
            Assert.AreEqual(-1.5, (double)JsonLite.Parse("-1.5"), Delta);
            Assert.AreEqual(-0.25, (double)JsonLite.Parse("-0.25"), Delta);
        }

        [Test]
        public void Parse_Exponents()
        {
            Assert.AreEqual(1000.0, (double)JsonLite.Parse("1e3"), Delta);
            Assert.AreEqual(2500.0, (double)JsonLite.Parse("2.5E+3"), Delta);
            Assert.AreEqual(0.012, (double)JsonLite.Parse("1.2e-2"), Delta);
            Assert.AreEqual(-400.0, (double)JsonLite.Parse("-4e2"), Delta);
        }

        [Test]
        public void Parse_Number_IgnoresCurrentCulture()
        {
            CultureInfo original = Thread.CurrentThread.CurrentCulture;
            var commaDecimal = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            commaDecimal.NumberFormat.NumberDecimalSeparator = ",";
            commaDecimal.NumberFormat.NumberGroupSeparator = ".";

            try
            {
                Thread.CurrentThread.CurrentCulture = commaDecimal;
                Assert.AreEqual(1.5, (double)JsonLite.Parse("1.5"), Delta);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = original;
            }
        }

        [Test]
        public void Parse_BooleansAndNull()
        {
            Assert.IsTrue((bool)JsonLite.Parse("true"));
            Assert.IsFalse((bool)JsonLite.Parse("false"));
            Assert.IsNull(JsonLite.Parse("null"));
        }

        [Test]
        public void Parse_EmptyContainers()
        {
            Assert.AreEqual(0, ((Dictionary<string, object>)JsonLite.Parse("{}")).Count);
            Assert.AreEqual(0, ((List<object>)JsonLite.Parse("[ ]")).Count);
        }

        [Test]
        public void Parse_Array_KeepsOrderAndMixedTypes()
        {
            var list = (List<object>)JsonLite.Parse("[1, \"two\", true, null, {}, []]");

            Assert.AreEqual(6, list.Count);
            Assert.AreEqual(1.0, (double)list[0], Delta);
            Assert.AreEqual("two", (string)list[1]);
            Assert.IsTrue((bool)list[2]);
            Assert.IsNull(list[3]);
            Assert.IsTrue(list[4] is Dictionary<string, object>);
            Assert.IsTrue(list[5] is List<object>);
        }

        [Test]
        public void Parse_NestedStructures()
        {
            var root = (Dictionary<string, object>)JsonLite.Parse(
                "{\"a\":{\"b\":[{\"c\":[[1,2],[3]]}]},\"d\":false}");

            var a = (Dictionary<string, object>)root["a"];
            var b = (List<object>)a["b"];
            var c = (List<object>)((Dictionary<string, object>)b[0])["c"];

            Assert.AreEqual(2, c.Count);
            Assert.AreEqual(3.0, (double)((List<object>)c[1])[0], Delta);
            Assert.IsFalse((bool)root["d"]);
        }

        [Test]
        public void Parse_AllowsWhitespaceBetweenTokens()
        {
            var root = (Dictionary<string, object>)JsonLite.Parse(
                " \r\n\t{ \"a\" \n:\t[ 1 ,\r 2 ] , \"b\" : 3 } \n ");

            Assert.AreEqual(2, ((List<object>)root["a"]).Count);
            Assert.AreEqual(3.0, (double)root["b"], Delta);
        }

        [Test]
        public void Parse_SimpleEscapes()
        {
            var value = (string)JsonLite.Parse("\"q\\\" b\\\\ s\\/ \\b\\f\\n\\r\\t\"");

            Assert.AreEqual("q\" b\\ s/ \b\f\n\r\t", value);
        }

        [Test]
        public void Parse_UnicodeEscapes()
        {
            Assert.AreEqual("A", (string)JsonLite.Parse("\"\\u0041\""));
            Assert.AreEqual("\u00e9\u00C9", (string)JsonLite.Parse("\"\\u00e9\\u00C9\""));
            Assert.AreEqual("\uD83D\uDD25", (string)JsonLite.Parse("\"\\uD83D\\uDD25\""));
        }

        // ── JsonLite: malformed input ────────────────────────────────────────

        [Test]
        public void Parse_EmptyOrNullInput_Throws()
        {
            Assert.Throws<FormatException>(() => JsonLite.Parse(null));
            Assert.Throws<FormatException>(() => JsonLite.Parse(""));
            Assert.Throws<FormatException>(() => JsonLite.Parse("   "));
        }

        [Test]
        public void Parse_MalformedObject_Throws()
        {
            Assert.Throws<FormatException>(() => JsonLite.Parse("{"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("{\"a\":1"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("{a:1}"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("{\"a\" 1}"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("{\"a\":}"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("{\"a\":1 \"b\":2}"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("{\"a\":1,}"));
        }

        [Test]
        public void Parse_MalformedArray_Throws()
        {
            Assert.Throws<FormatException>(() => JsonLite.Parse("["));
            Assert.Throws<FormatException>(() => JsonLite.Parse("[1"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("[1 2]"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("[1,]"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("[,1]"));
        }

        [Test]
        public void Parse_MalformedString_Throws()
        {
            Assert.Throws<FormatException>(() => JsonLite.Parse("\"open"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("\"trailing\\"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("\"bad \\x escape\""));
            Assert.Throws<FormatException>(() => JsonLite.Parse("\"\\u12\""));
            Assert.Throws<FormatException>(() => JsonLite.Parse("\"\\u12G4\""));
            Assert.Throws<FormatException>(() => JsonLite.Parse("\"raw\nnewline\""));
            Assert.Throws<FormatException>(() => JsonLite.Parse("'single'"));
        }

        [Test]
        public void Parse_MalformedNumber_Throws()
        {
            Assert.Throws<FormatException>(() => JsonLite.Parse("-"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("1."));
            Assert.Throws<FormatException>(() => JsonLite.Parse(".5"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("+1"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("01"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("1e"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("1e+"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("1e999"));
        }

        [Test]
        public void Parse_MalformedLiteral_Throws()
        {
            Assert.Throws<FormatException>(() => JsonLite.Parse("tru"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("False"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("nul"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("NaN"));
        }

        [Test]
        public void Parse_TrailingGarbage_Throws()
        {
            Assert.Throws<FormatException>(() => JsonLite.Parse("{} x"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("{}{}"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("[1]]"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("1 2"));
            Assert.Throws<FormatException>(() => JsonLite.Parse("truex"));
        }

        [Test]
        public void Parse_ExcessiveNesting_Throws()
        {
            Assert.Throws<FormatException>(() => JsonLite.Parse(new string('[', 100000)));
        }

        [Test]
        public void Parse_Error_ReportsCharacterPosition()
        {
            FormatException ex = Assert.Throws<FormatException>(() => JsonLite.Parse("[1, ?]"));

            Assert.IsTrue(ex.Message.Contains("position 4"));
        }

        // ── Trait weights ────────────────────────────────────────────────────

        [Test]
        public void TraitWeights_ReplaceDefaultsEntirely()
        {
            TraitWeightsConfig config = ConfigLoader.ParseTraitWeights(
                "{\"Weights\":{\"DodgeUsedEvent\":{\"Patience\":9.5,\"Aggression\":-4}}}");

            Assert.AreEqual(1, config.Weights.Count);
            Assert.IsFalse(config.Weights.ContainsKey("BossKilledEvent"));
            Assert.AreEqual(2, config.Weights["DodgeUsedEvent"].Count);
            Assert.AreEqual(9.5f, config.Weights["DodgeUsedEvent"]["Patience"], Delta);
            Assert.AreEqual(-4f, config.Weights["DodgeUsedEvent"]["Aggression"], Delta);
        }

        [Test]
        public void TraitWeights_EmptyObject_LeavesNoWeights()
        {
            TraitWeightsConfig config = ConfigLoader.ParseTraitWeights("{\"Weights\":{}}");

            Assert.AreEqual(0, config.Weights.Count);
        }

        [Test]
        public void TraitWeights_TraitNamesAreCaseInsensitive()
        {
            Assert.DoesNotThrow(() => ConfigLoader.ParseTraitWeights(
                "{\"Weights\":{\"DodgeUsedEvent\":{\"pATIENCE\":1}}}"));
        }

        [Test]
        public void TraitWeights_UnknownTrait_ThrowsNamingTraitAndEntry()
        {
            FormatException ex = Assert.Throws<FormatException>(() => ConfigLoader.ParseTraitWeights(
                "{\"Weights\":{\"DodgeUsedEvent\":{\"Courage\":1}}}"));

            Assert.IsTrue(ex.Message.Contains("Courage"));
            Assert.IsTrue(ex.Message.Contains("DodgeUsedEvent"));
        }

        [Test]
        public void TraitWeights_NumericTraitName_Throws()
        {
            Assert.Throws<FormatException>(() => ConfigLoader.ParseTraitWeights(
                "{\"Weights\":{\"DodgeUsedEvent\":{\"3\":1}}}"));
        }

        [Test]
        public void TraitWeights_MissingTopLevelKey_Throws()
        {
            FormatException ex = Assert.Throws<FormatException>(
                () => ConfigLoader.ParseTraitWeights("{\"Wieghts\":{}}"));

            Assert.IsTrue(ex.Message.Contains("Weights"));
        }

        [Test]
        public void TraitWeights_WrongShapes_Throw()
        {
            Assert.Throws<FormatException>(() => ConfigLoader.ParseTraitWeights("[]"));
            Assert.Throws<FormatException>(() => ConfigLoader.ParseTraitWeights("{\"Weights\":[]}"));
            Assert.Throws<FormatException>(() => ConfigLoader.ParseTraitWeights(
                "{\"Weights\":{\"DodgeUsedEvent\":2}}"));
            Assert.Throws<FormatException>(() => ConfigLoader.ParseTraitWeights(
                "{\"Weights\":{\"DodgeUsedEvent\":{\"Patience\":\"2\"}}}"));
            Assert.Throws<FormatException>(() => ConfigLoader.ParseTraitWeights(
                "{\"Weights\":{\"DodgeUsedEvent\":{\"Patience\":1e300}}}"));
        }

        // ── Evolution signatures ─────────────────────────────────────────────

        [Test]
        public void Signatures_MinOnly_LeavesMaxNull()
        {
            TraitThreshold threshold = ParseSingleThreshold("{\"Min\":70}");

            Assert.AreEqual(70f, threshold.Min.Value, Delta);
            Assert.IsNull(threshold.Max);
        }

        [Test]
        public void Signatures_MaxOnly_LeavesMinNull()
        {
            TraitThreshold threshold = ParseSingleThreshold("{\"Max\":35}");

            Assert.IsNull(threshold.Min);
            Assert.AreEqual(35f, threshold.Max.Value, Delta);
        }

        [Test]
        public void Signatures_MinAndMax_BothSet()
        {
            TraitThreshold threshold = ParseSingleThreshold("{\"Min\":40,\"Max\":60}");

            Assert.AreEqual(40f, threshold.Min.Value, Delta);
            Assert.AreEqual(60f, threshold.Max.Value, Delta);
        }

        [Test]
        public void Signatures_ElementAndTraitNamesAreCaseInsensitive()
        {
            Assert.DoesNotThrow(() => ConfigLoader.ParseEvolutionSignatures(
                "{\"Signatures\":{\"x\":{\"Element\":\"fire\",\"Thresholds\":{\"mercy\":{\"Max\":1}}}}}"));
        }

        [Test]
        public void Signatures_UnknownTrait_ThrowsNamingTraitAndEntry()
        {
            FormatException ex = AssertSignatureThrows(
                "{\"Element\":\"Fire\",\"Thresholds\":{\"Courage\":{\"Min\":1}}}");

            Assert.IsTrue(ex.Message.Contains("Courage"));
            Assert.IsTrue(ex.Message.Contains("test_entry"));
        }

        [Test]
        public void Signatures_UnknownElement_ThrowsNamingElementAndEntry()
        {
            FormatException ex = AssertSignatureThrows(
                "{\"Element\":\"Plasma\",\"Thresholds\":{\"Mercy\":{\"Min\":1}}}");

            Assert.IsTrue(ex.Message.Contains("Plasma"));
            Assert.IsTrue(ex.Message.Contains("test_entry"));
        }

        [Test]
        public void Signatures_ThresholdWithoutBounds_ThrowsNamingTraitAndEntry()
        {
            FormatException ex = AssertSignatureThrows(
                "{\"Element\":\"Fire\",\"Thresholds\":{\"Mercy\":{}}}");

            Assert.IsTrue(ex.Message.Contains("Mercy"));
            Assert.IsTrue(ex.Message.Contains("test_entry"));

            AssertSignatureThrows("{\"Element\":\"Fire\",\"Thresholds\":{\"Mercy\":{\"Min\":null}}}");
        }

        [Test]
        public void Signatures_NonNumericBound_Throws()
        {
            AssertSignatureThrows("{\"Element\":\"Fire\",\"Thresholds\":{\"Mercy\":{\"Min\":\"70\"}}}");
        }

        [Test]
        public void Signatures_MissingOrInvalidFields_Throw()
        {
            AssertSignatureThrows("{\"Thresholds\":{\"Mercy\":{\"Min\":1}}}");
            AssertSignatureThrows("{\"Element\":3,\"Thresholds\":{\"Mercy\":{\"Min\":1}}}");
            AssertSignatureThrows("{\"Element\":\"Fire\"}");
            AssertSignatureThrows("{\"Element\":\"Fire\",\"Thresholds\":{}}");
            AssertSignatureThrows("{\"Element\":\"Fire\",\"Thresholds\":{\"Mercy\":5}}");
        }

        [Test]
        public void Signatures_MissingTopLevelKey_Throws()
        {
            FormatException ex = Assert.Throws<FormatException>(
                () => ConfigLoader.ParseEvolutionSignatures("{}"));

            Assert.IsTrue(ex.Message.Contains("Signatures"));
        }

        [Test]
        public void Signatures_ShippedFile_LoadsAllFour()
        {
            EvolutionSignaturesConfig config = ConfigLoader.ParseEvolutionSignatures(ShippedSignatures);

            Assert.AreEqual(4, config.Signatures.Count);

            EvolutionSignature inferno = config.Signatures["inferno"];
            Assert.AreEqual("Fire", inferno.Element);
            Assert.AreEqual(4, inferno.Thresholds.Count);
            AssertMin(inferno, "Aggression", 70f);
            AssertMin(inferno, "Dominance", 65f);
            AssertMax(inferno, "Mercy", 35f);
            AssertMin(inferno, "Recklessness", 55f);

            EvolutionSignature abyssal = config.Signatures["abyssal_current"];
            Assert.AreEqual("Water", abyssal.Element);
            Assert.AreEqual(4, abyssal.Thresholds.Count);
            AssertMin(abyssal, "Patience", 70f);
            AssertMin(abyssal, "Wisdom", 65f);
            AssertMin(abyssal, "Curiosity", 60f);
            AssertMax(abyssal, "Aggression", 40f);

            EvolutionSignature bedrock = config.Signatures["bedrock"];
            Assert.AreEqual("Earth", bedrock.Element);
            Assert.AreEqual(4, bedrock.Thresholds.Count);
            AssertMin(bedrock, "Sacrifice", 70f);
            AssertMin(bedrock, "Loyalty", 65f);
            AssertMin(bedrock, "Dominance", 55f);
            AssertMax(bedrock, "Exploration", 40f);

            EvolutionSignature galeform = config.Signatures["galeform"];
            Assert.AreEqual("Air", galeform.Element);
            Assert.AreEqual(4, galeform.Thresholds.Count);
            AssertMin(galeform, "Exploration", 70f);
            AssertMin(galeform, "Curiosity", 65f);
            AssertMax(galeform, "Patience", 40f);
            AssertMin(galeform, "Recklessness", 50f);
        }

        // ── Helpers ──────────────────────────────────────────────────────────

        private static TraitThreshold ParseSingleThreshold(string thresholdJson)
        {
            EvolutionSignaturesConfig config = ConfigLoader.ParseEvolutionSignatures(
                "{\"Signatures\":{\"test_entry\":{\"Element\":\"Fire\",\"Thresholds\":{\"Mercy\":"
                + thresholdJson + "}}}}");

            return config.Signatures["test_entry"].Thresholds["Mercy"];
        }

        private static FormatException AssertSignatureThrows(string signatureJson) =>
            Assert.Throws<FormatException>(() => ConfigLoader.ParseEvolutionSignatures(
                "{\"Signatures\":{\"test_entry\":" + signatureJson + "}}"));

        private static void AssertMin(EvolutionSignature signature, string trait, float expected)
        {
            TraitThreshold threshold = signature.Thresholds[trait];
            Assert.AreEqual(expected, threshold.Min.Value, Delta);
            Assert.IsNull(threshold.Max);
        }

        private static void AssertMax(EvolutionSignature signature, string trait, float expected)
        {
            TraitThreshold threshold = signature.Thresholds[trait];
            Assert.IsNull(threshold.Min);
            Assert.AreEqual(expected, threshold.Max.Value, Delta);
        }

        // Verbatim copy of StreamingAssets/Config/EvolutionSignatures.json.
        private const string ShippedSignatures = @"{
  ""Signatures"": {
    ""inferno"": {
      ""Element"": ""Fire"",
      ""Thresholds"": {
        ""Aggression"":    { ""Min"": 70 },
        ""Dominance"":     { ""Min"": 65 },
        ""Mercy"":         { ""Max"": 35 },
        ""Recklessness"":  { ""Min"": 55 }
      }
    },
    ""abyssal_current"": {
      ""Element"": ""Water"",
      ""Thresholds"": {
        ""Patience"":      { ""Min"": 70 },
        ""Wisdom"":        { ""Min"": 65 },
        ""Curiosity"":     { ""Min"": 60 },
        ""Aggression"":    { ""Max"": 40 }
      }
    },
    ""bedrock"": {
      ""Element"": ""Earth"",
      ""Thresholds"": {
        ""Sacrifice"":     { ""Min"": 70 },
        ""Loyalty"":       { ""Min"": 65 },
        ""Dominance"":     { ""Min"": 55 },
        ""Exploration"":   { ""Max"": 40 }
      }
    },
    ""galeform"": {
      ""Element"": ""Air"",
      ""Thresholds"": {
        ""Exploration"":   { ""Min"": 70 },
        ""Curiosity"":     { ""Min"": 65 },
        ""Patience"":      { ""Max"": 40 },
        ""Recklessness"":  { ""Min"": 50 }
      }
    }
  }
}
";
    }
}
