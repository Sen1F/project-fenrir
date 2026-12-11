using UnityEngine;

namespace Fenrir.Config
{
    /// <summary>
    /// Display name, flavour line and placeholder colour per element.
    /// Shared by the reveal screen, energy bar and enemy tinting so they never drift.
    /// </summary>
    public static class ElementPalette
    {
        private static readonly Color[] Colours =
        {
            new(1.00f, 0.35f, 0.10f), // Fire
            new(0.20f, 0.55f, 1.00f), // Water
            new(0.60f, 0.45f, 0.20f), // Earth
            new(0.75f, 0.95f, 1.00f), // Air
            new(0.80f, 0.80f, 0.10f), // Lightning
            new(0.60f, 0.60f, 0.65f), // Metal
            new(0.55f, 0.85f, 1.00f), // Ice
            new(0.25f, 0.75f, 0.25f), // Nature
            new(1.00f, 0.95f, 0.65f), // Light
            new(0.30f, 0.10f, 0.45f), // Darkness
            new(0.15f, 0.15f, 0.30f), // Shadow
            new(0.65f, 0.40f, 1.00f), // Space
            new(0.90f, 0.90f, 0.60f), // Time
            new(0.90f, 0.30f, 0.50f), // Life
            new(0.20f, 0.20f, 0.20f), // Death
        };

        private static readonly string[] Subtitles =
        {
            "The ember stirs within you.",
            "The current flows through your veins.",
            "You are unmoving. Unbreakable.",
            "You are the wind that never settles.",
            "The storm has chosen its vessel.",
            "Cold and precise. Nothing bends you.",
            "The frost remembers every moment.",
            "Root and branch. You grow.",
            "You carry a warmth that cannot be extinguished.",
            "The dark knows your name.",
            "You move unseen. Unforgotten.",
            "Distance is just a thought away.",
            "Time bends to your patience.",
            "Every breath you take is a gift you give.",
            "All things end. You simply understand it.",
        };

        private static readonly Color NeutralColour = new(0.6f, 0.6f, 0.6f);

        public static Color ColourOf(Element element)
        {
            int i = (int)element;
            return element != Element.None && i < Colours.Length ? Colours[i] : NeutralColour;
        }

        public static string DisplayName(Element element)
            => element == Element.None ? "UNKNOWN" : element.ToString().ToUpperInvariant();

        public static string Subtitle(Element element)
        {
            int i = (int)element;
            return element != Element.None && i < Subtitles.Length ? Subtitles[i] : string.Empty;
        }
    }
}
