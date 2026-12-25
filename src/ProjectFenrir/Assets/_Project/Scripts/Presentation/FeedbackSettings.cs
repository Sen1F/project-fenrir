using UnityEngine;

namespace Fenrir.Presentation
{
    /// <summary>The player's sound and haptics switches. Kept on the device, outside the save.</summary>
    public static class FeedbackSettings
    {
        private const string SoundKey   = "fenrir_sound_on";
        private const string HapticsKey = "fenrir_haptics_on";

        public static bool SoundOn
        {
            get => Read(SoundKey);
            set => Write(SoundKey, value);
        }

        public static bool HapticsOn
        {
            get => Read(HapticsKey);
            set => Write(HapticsKey, value);
        }

        private static bool Read(string key) => PlayerPrefs.GetInt(key, 1) != 0;

        private static void Write(string key, bool on)
        {
            PlayerPrefs.SetInt(key, on ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
