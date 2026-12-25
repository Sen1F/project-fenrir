using System.Collections.Generic;
using Fenrir.Config;
using Fenrir.Duel;

namespace Fenrir.Run
{
    /// <summary>
    /// Display name and journal line for each Tier 1 form. Keys match EvolutionSignatures.json.
    /// Journal lines are the character's inner voice: vague, never a system message.
    /// The four MVP lines are from EVOLUTION_SYSTEM.md; the other eight are first drafts.
    /// </summary>
    public static class FormLibrary
    {
        /// <summary>Forms grouped by the traits that lead to them (COMBAT_MODEL.md §7, Matchup).</summary>
        public enum Family { Force, Insight, Endurance, Wandering }

        public readonly struct Form
        {
            public readonly Element Element;
            public readonly string  Name;
            public readonly string  JournalLine;
            public readonly Family  Family;

            public Form(Element element, string name, Family family, string journalLine)
            {
                Element     = element;
                Name        = name;
                Family      = family;
                JournalLine = journalLine;
            }
        }

        private static readonly Dictionary<Family, EnemyTag[]> StrongTags = new()
        {
            [Family.Force]     = new[] { EnemyTag.Brute },
            [Family.Insight]   = new[] { EnemyTag.Swift },
            [Family.Endurance] = new[] { EnemyTag.Armoured },
            [Family.Wandering] = new[] { EnemyTag.Ranged },
        };

        private static readonly Dictionary<Family, EnemyTag[]> WeakTags = new()
        {
            [Family.Force]     = new[] { EnemyTag.Swift },
            [Family.Insight]   = new[] { EnemyTag.Armoured },
            [Family.Endurance] = new[] { EnemyTag.Ranged },
            [Family.Wandering] = new[] { EnemyTag.Brute },
        };

        public static EnemyTag[] StrongAgainst(Family family) => StrongTags[family];
        public static EnemyTag[] WeakAgainst(Family family)   => WeakTags[family];

        private static readonly Dictionary<string, Form> Forms = new()
        {
            ["inferno"]         = new Form(Element.Fire, "Inferno", Family.Force,
                "The fire feels different. Less like something I carry. More like something that knows me."),
            ["phoenix_flame"]   = new Form(Element.Fire, "Phoenix Flame", Family.Endurance,
                "I burned for something other than myself today. It did not hurt the way I expected."),
            ["plasma"]          = new Form(Element.Fire, "Plasma", Family.Insight,
                "I wanted to know what was inside the flame. Now it wants to know what is inside me."),

            ["abyssal_current"] = new Form(Element.Water, "Abyssal Current", Family.Insight,
                "I noticed something in the water today. It moved before I did."),
            ["tidal_wrath"]     = new Form(Element.Water, "Tidal Wrath", Family.Force,
                "I thought water was patient. It was only waiting for me to stop being."),
            ["mirror_surface"]  = new Form(Element.Water, "Mirror Surface", Family.Endurance,
                "The water shows me who is standing behind me now. I find I do not mind."),

            ["bedrock"]         = new Form(Element.Earth, "Bedrock", Family.Endurance,
                "I don't move the same way anymore. The ground doesn't resist me. It remembers."),
            ["verdant_growth"]  = new Form(Element.Earth, "Verdant Growth", Family.Wandering,
                "Something green came up where I rested. I did not plant it."),
            ["seismic"]         = new Form(Element.Earth, "Seismic", Family.Force,
                "The ground used to hold me up. Now it follows me."),

            ["galeform"]        = new Form(Element.Air, "Galeform", Family.Wandering,
                "I reached the other side before I decided to."),
            ["tempest"]         = new Form(Element.Air, "Tempest", Family.Force,
                "The wind stopped going around things. So did I."),
            ["whisper"]         = new Form(Element.Air, "Whisper", Family.Insight,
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
