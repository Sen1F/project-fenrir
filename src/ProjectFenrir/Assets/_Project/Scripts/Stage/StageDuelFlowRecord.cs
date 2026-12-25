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
        private const string GuardKey  = "fenrir_ravine_guard";

        /// <summary>Every key used here, for a test or a scripted run to clear its own copies of.</summary>
        internal static readonly string[] Keys = { TriesKey, LessonKey, GuardKey };

        private const int   GuardStuck = 1, GuardBrokenOnce = 2;     // 0: nothing has happened yet
        private const float HalfWorn   = 0.5f;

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

        // Someone who has fallen without ever breaking its guard finds it half worn, until they have once.
        private int Guard
        {
            get => PlayerPrefs.GetInt(DevicePrefs.Key(GuardKey), 0);
            set => Write(GuardKey, value);
        }

        /// <summary>The share of its guard the enemy begins with.</summary>
        public float EnemyGuardStart => Guard == GuardStuck ? HalfWorn : 1f;

        public void NoteBreak() { if (Guard != GuardBrokenOnce) Guard = GuardBrokenOnce; }

        public void NoteDefeat() { if (Guard == 0) Guard = GuardStuck; }

        internal static void Forget()
        {
            foreach (string key in Keys) PlayerPrefs.DeleteKey(DevicePrefs.Key(key));
            PlayerPrefs.Save();
        }

        private static void Write(string key, int value)
        {
            PlayerPrefs.SetInt(DevicePrefs.Key(key), value);
            PlayerPrefs.Save();
        }
    }
}
