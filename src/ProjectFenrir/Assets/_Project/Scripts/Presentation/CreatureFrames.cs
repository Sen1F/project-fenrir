using System.Collections.Generic;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The images one creature needs in a duel, by name. Free of UnityEngine so that the offline
    /// tests can check every one of them exists on disk.
    /// </summary>
    public static class CreatureFrames
    {
        public const string BodySuffix = "_body";
        public const string GlowSuffix = "_glow";

        /// <summary>
        /// Frame suffix per pose, in the order of DuelEnemyView's Pose enum; a side is where the
        /// blow comes from as the player sees it.
        /// </summary>
        public static readonly string[] Suffixes =
        {
            "", "_windup_left", "_windup_center", "_windup_right", "_strike_left", "_strike_center", "_strike_right",
            "_recover", "_stagger", "_windup_plunge", "_strike_plunge",
        };

        /// <summary>
        /// Body and glow of every frame of the given creatures, each once. Only the boss has the
        /// plunge frames, so a caller must accept that some names have no image.
        /// </summary>
        public static List<string> For(IEnumerable<string> creatureIds)
        {
            var names = new List<string>();
            var seen = new HashSet<string>();
            foreach (string id in creatureIds)
            {
                if (!seen.Add(id)) continue;
                foreach (string suffix in Suffixes)
                {
                    names.Add(id + suffix + BodySuffix);
                    names.Add(id + suffix + GlowSuffix);
                }
            }
            return names;
        }
    }
}
