using System.Collections.Generic;
using Fenrir.Config;

namespace Fenrir.Run
{
    /// <summary>
    /// Display name and journal line for each Tier 1 form. Keys match EvolutionSignatures.json.
    /// Journal lines are the character's inner voice: vague, never a system message.
    /// The four MVP lines are from EVOLUTION_SYSTEM.md; the other eight are first drafts.
    /// </summary>
    public static class FormLibrary
    {
        public readonly struct Form
        {
            public readonly Element Element;
            public readonly string  Name;
            public readonly string  JournalLine;

            public Form(Element element, string name, string journalLine)
            {
                Element     = element;
                Name        = name;
                JournalLine = journalLine;
            }
        }

        private static readonly Dictionary<string, Form> Forms = new()
        {
            ["inferno"]         = new Form(Element.Fire, "Inferno",
                "The fire feels different. Less like something I carry. More like something that knows me."),
            ["phoenix_flame"]   = new Form(Element.Fire, "Phoenix Flame",
                "I burned for something other than myself today. It did not hurt the way I expected."),
            ["plasma"]          = new Form(Element.Fire, "Plasma",
                "I wanted to know what was inside the flame. Now it wants to know what is inside me."),

            ["abyssal_current"] = new Form(Element.Water, "Abyssal Current",
                "I noticed something in the water today. It moved before I did."),
            ["tidal_wrath"]     = new Form(Element.Water, "Tidal Wrath",
                "I thought water was patient. It was only waiting for me to stop being."),
            ["mirror_surface"]  = new Form(Element.Water, "Mirror Surface",
                "The water shows me who is standing behind me now. I find I do not mind."),

            ["bedrock"]         = new Form(Element.Earth, "Bedrock",
                "I don't move the same way anymore. The ground doesn't resist me. It remembers."),
            ["verdant_growth"]  = new Form(Element.Earth, "Verdant Growth",
                "Something green came up where I rested. I did not plant it."),
            ["seismic"]         = new Form(Element.Earth, "Seismic",
                "The ground used to hold me up. Now it follows me."),

            ["galeform"]        = new Form(Element.Air, "Galeform",
                "I reached the other side before I decided to."),
            ["tempest"]         = new Form(Element.Air, "Tempest",
                "The wind stopped going around things. So did I."),
            ["whisper"]         = new Form(Element.Air, "Whisper",
                "I was in the clearing a long time before anything noticed. I think I prefer it."),
        };

        public const string ShrineSilentLine  = "The stone is cold. Whatever it is waiting for, it has not seen it in me yet.";
        public const string ShrineAnsweredLine = "The stone is quiet. It has already answered.";

        public static IEnumerable<string> AllIds => Forms.Keys;

        /// <summary>The forms a given element can become, in display order.</summary>
        public static List<string> IdsFor(Element element)
        {
            var ids = new List<string>();
            foreach (KeyValuePair<string, Form> pair in Forms)
                if (pair.Value.Element == element) ids.Add(pair.Key);
            return ids;
        }

        public static bool TryGet(string evolutionId, out Form form) => Forms.TryGetValue(evolutionId, out form);

        public static string NameOf(string evolutionId)
            => Forms.TryGetValue(evolutionId, out Form form) ? form.Name : evolutionId;
    }
}
