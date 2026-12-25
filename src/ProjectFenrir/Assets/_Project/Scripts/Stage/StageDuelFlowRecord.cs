using Fenrir.Config;
using Fenrir.Run;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>What the ravine remembers. Kept on the device beside what the player has been shown, and never in the run's save.</summary>
    internal sealed class StageDuelFlowRecord : IStageDuelRecord
    {
        private const string TriesKey  = "fenrir_ravine_tries";
        private const string LessonKey = "fenrir_ravine_lesson";

        public int Tries
        {
            get => PlayerPrefs.GetInt(DevicePrefs.Key(TriesKey), 0);
            set => Write(TriesKey, value);
        }

        public bool LessonGiven
        {
            get => PlayerPrefs.GetInt(DevicePrefs.Key(LessonKey), 0) != 0;
            set => Write(LessonKey, value ? 1 : 0);
        }

        internal static void Forget()
        {
            foreach (string key in new[] { TriesKey, LessonKey }) PlayerPrefs.DeleteKey(DevicePrefs.Key(key));
            PlayerPrefs.Save();
        }

        private static void Write(string key, int value)
        {
            PlayerPrefs.SetInt(DevicePrefs.Key(key), value);
            PlayerPrefs.Save();
        }
    }
}
