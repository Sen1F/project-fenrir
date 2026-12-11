using System.Collections.Generic;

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
            public readonly string Name;
            public readonly string JournalLine;
            public Form(string name, string journalLine) { Name = name; JournalLine = journalLine; }
        }

        private static readonly Dictionary<string, Form> Forms = new()
        {
            ["inferno"]         = new Form("Inferno",
                "The fire feels different. Less like something I carry. More like something that knows me."),
            ["phoenix_flame"]   = new Form("Phoenix Flame",
                "I burned for something other than myself today. It did not hurt the way I expected."),
            ["plasma"]          = new Form("Plasma",
                "I wanted to know what was inside the flame. Now it wants to know what is inside me."),

            ["abyssal_current"] = new Form("Abyssal Current",
                "I noticed something in the water today. It moved before I did."),
            ["tidal_wrath"]     = new Form("Tidal Wrath",
                "I thought water was patient. It was only waiting for me to stop being."),
            ["mirror_surface"]  = new Form("Mirror Surface",
                "The water shows me who is standing behind me now. I find I do not mind."),

            ["bedrock"]         = new Form("Bedrock",
                "I don't move the same way anymore. The ground doesn't resist me. It remembers."),
            ["verdant_growth"]  = new Form("Verdant Growth",
                "Something green came up where I rested. I did not plant it."),
            ["seismic"]         = new Form("Seismic",
                "The ground used to hold me up. Now it follows me."),

            ["galeform"]        = new Form("Galeform",
                "I reached the other side before I decided to."),
            ["tempest"]         = new Form("Tempest",
                "The wind stopped going around things. So did I."),
            ["whisper"]         = new Form("Whisper",
                "I was in the clearing a long time before anything noticed. I think I prefer it."),
        };

        public const string ShrineSilentLine  = "The stone is cold. Whatever it is waiting for, it has not seen it in me yet.";
        public const string ShrineAnsweredLine = "The stone is quiet. It has already answered.";

        public static IEnumerable<string> AllIds => Forms.Keys;

        public static bool TryGet(string evolutionId, out Form form) => Forms.TryGetValue(evolutionId, out form);

        public static string NameOf(string evolutionId)
            => Forms.TryGetValue(evolutionId, out Form form) ? form.Name : evolutionId;
    }
}
