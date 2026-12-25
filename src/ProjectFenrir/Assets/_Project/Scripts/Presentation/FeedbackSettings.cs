using System.Globalization;
using Fenrir.Config;
using UnityEngine;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The player's sound and haptics switches, both on until turned off, and the volumes of music and
    /// of everything else, both full until turned down. A property of the device,
    /// not of the run, so they live in PlayerPrefs and not in the save.
    /// </summary>
    public static class FeedbackSettings
    {
        public const string SoundKey   = "fenrir_sound";
        public const string HapticsKey = "fenrir_haptics";
        public const string MusicVolumeKey   = "fenrir_volume_music";
        public const string EffectsVolumeKey = "fenrir_volume_effects";
        private const string On  = "1";
        private const string Off = "0";

        // Kept in memory because the sound player asks every frame.
        private static bool? _sound;
        private static bool? _haptics;
        private static float? _music;
        private static float? _effects;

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

        /// <summary>0 to 1.</summary>
        public static float MusicVolume
        {
            get => _music ??= ReadVolume(MusicVolumeKey);
            set { _music = Clamped(value); WriteVolume(MusicVolumeKey, _music.Value); }
        }

        /// <summary>0 to 1: every sound that is not music.</summary>
        public static float EffectsVolume
        {
            get => _effects ??= ReadVolume(EffectsVolumeKey);
            set { _effects = Clamped(value); WriteVolume(EffectsVolumeKey, _effects.Value); }
        }

        private static float Clamped(float volume) => Mathf.Clamp(volume, 0f, 1f);

        // Written the same way on every device, whatever its language does with a decimal point.
        private static float ReadVolume(string key)
            => float.TryParse(PlayerPrefs.GetString(DevicePrefs.Key(key), ""), NumberStyles.Float, CultureInfo.InvariantCulture, out float volume)
                ? Clamped(volume) : 1f;

        private static void WriteVolume(string key, float volume)
        {
            PlayerPrefs.SetString(DevicePrefs.Key(key), volume.ToString("0.###", CultureInfo.InvariantCulture));
            PlayerPrefs.Save();
        }

        private static bool Read(string key) => PlayerPrefs.GetString(DevicePrefs.Key(key), On) != Off;

        private static void Write(string key, bool value)
        {
            PlayerPrefs.SetString(DevicePrefs.Key(key), value ? On : Off);
            PlayerPrefs.Save();
        }
    }
}
