using Fenrir.Config;
using Fenrir.Duel;
using UnityEngine;

namespace Fenrir.Presentation
{
    /// <summary>
    /// What this player has already been shown. Kept on the device rather than in the save, so
    /// neither a new character nor a lost save teaches the controls a second time.
    /// </summary>
    public static class OnboardingProgress
    {
        private const string LessonKey  = "fenrir_lesson_steps";
        private const string SpellsKey  = "fenrir_spells_told_level";
        private const string DeathsKey  = "fenrir_deaths_seen";
        private const string ShrinesKey = "fenrir_shrines_seen";

        /// <summary>Every key used here, for the playthrough to clear its own copies of.</summary>
        internal static readonly string[] Keys = { LessonKey, SpellsKey, DeathsKey, ShrinesKey };

        /// <summary>A fight outside any run is on: nothing it teaches or announces is kept, and it announces nothing.</summary>
        internal static bool Paused;

        /// <summary>The lesson from where it was left, or null once it is finished or skipped.</summary>
        public static DuelLesson ResumeLesson()
        {
            var lesson = new DuelLesson(PlayerPrefs.GetInt(DevicePrefs.Key(LessonKey), 0));
            return lesson.Active ? lesson : null;
        }

        public static void Store(DuelLesson lesson) => Write(LessonKey, lesson.DoneSteps);

        /// <summary>The level up to which this run's spells have been announced.</summary>
        public static int SpellsToldLevel
        {
            get => Paused ? int.MaxValue : PlayerPrefs.GetInt(DevicePrefs.Key(SpellsKey), 0);
            set => Write(SpellsKey, value);
        }

        /// <summary>Levels start over with a run, so later spells are news again; the first one never is.</summary>
        public static void StartRun()
        {
            if (SpellsToldLevel > GameConfig.PlayerStartLevel) SpellsToldLevel = GameConfig.PlayerStartLevel;
        }

        /// <summary>Counts a death sequence starting; true if the player has seen enough of them to skip it.</summary>
        public static bool MaySkipDeath() => CountSeen(DeathsKey);

        /// <summary>As <see cref="MaySkipDeath"/>, for a shrine's answer.</summary>
        public static bool MaySkipShrine() => CountSeen(ShrinesKey);

        private static bool CountSeen(string key)
        {
            int seen = PlayerPrefs.GetInt(DevicePrefs.Key(key), 0);
            if (seen >= GameConfig.SequencesBeforeSkip) return true;
            Write(key, seen + 1);
            return false;
        }

        private static void Write(string key, int value)
        {
            if (Paused) return;
            PlayerPrefs.SetInt(DevicePrefs.Key(key), value);
            PlayerPrefs.Save();
        }
    }
}
