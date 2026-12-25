using Fenrir.Core;

namespace Fenrir.Presentation
{
    /// <summary>
    /// One-line sound and haptic hooks for screens. Silent, never an error, when no player is
    /// registered. The duel goes through <see cref="DuelFeedback"/> instead.
    /// </summary>
    public static class Feedback
    {
        public static void Play(SoundCue cue, HapticCue haptic = HapticCue.None)
        {
            if (TryPlayer(out SoundPlayer player)) player.Play(cue);
            Haptics.Play(haptic);
        }

        /// <summary>Fades to a looping bed; asking for the one already playing changes nothing.</summary>
        public static void Ambience(SoundCue bed)
        {
            if (TryPlayer(out SoundPlayer player)) player.SetAmbience(bed);
        }

        // The locator outlives a destroyed component, which Unity reports as null.
        private static bool TryPlayer(out SoundPlayer player)
            => ServiceLocator.TryGet(out player) && player != null;
    }
}
