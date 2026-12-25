using Fenrir.Config;
using UnityEngine;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The player's sound and haptics switches, both on until turned off. A property of the device,
    /// not of the run, so they live in PlayerPrefs and not in the save.
    /// </summary>
    public static class FeedbackSettings
    {
        public const string SoundKey   = "fenrir_sound";
        public const string HapticsKey = "fenrir_haptics";
        private const string On  = "1";
        private const string Off = "0";

        // Kept in memory because the sound player asks every frame.
        private static bool? _sound;
        private static bool? _haptics;

        public static bool SoundOn
        {
            get => _sound ??= Read(SoundKey);
            set { _sound = value; Write(SoundKey, value); }
        }

        public static bool HapticsOn
        {
            get => _haptics ??= Read(HapticsKey);
            set { _haptics = value; Write(HapticsKey, value); }
        }

        private static bool Read(string key) => PlayerPrefs.GetString(DevicePrefs.Key(key), On) != Off;

        private static void Write(string key, bool value)
        {
            PlayerPrefs.SetString(DevicePrefs.Key(key), value ? On : Off);
            PlayerPrefs.Save();
        }
    }
}
