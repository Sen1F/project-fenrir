using System;

namespace Fenrir.Save
{
    /// <summary>What loading the save came to, so the player can be told when something was lost.</summary>
    public enum SaveLoadStatus
    {
        NoSave,
        Loaded,
        /// <summary>From another version: character and codex kept, the run in progress dropped.</summary>
        RunDropped,
        /// <summary>Not a save any more: moved aside, and the game starts fresh.</summary>
        SetAside,
        /// <summary>The file exists but could not be opened or moved. Nothing may be written over it.</summary>
        Unreadable,
    }

    /// <summary>
    /// Fits a loaded save to this version of the game. The character and codex outlive a version;
    /// a run in progress does not, since its stages and numbers may have changed under it.
    /// No UnityEngine dependency.
    /// </summary>
    public static class SaveMigration
    {
        public static SaveLoadStatus Apply(SaveData data)
        {
            if (Compare(data.Version, SaveData.CurrentVersion) == 0) return SaveLoadStatus.Loaded;

            bool hadRun = data.Run != null && data.Run.Active;
            data.Run     = new RunData { Number = data.Run?.Number ?? 0 };
            data.Version = SaveData.CurrentVersion;
            return hadRun ? SaveLoadStatus.RunDropped : SaveLoadStatus.Loaded;
        }

        /// <summary>Written by a later version of the game than this one, so it may hold things this one would lose.</summary>
        public static bool IsNewer(string version) => Compare(version, SaveData.CurrentVersion) > 0;

        /// <summary>A version that cannot be read counts as older than any that can.</summary>
        private static int Compare(string a, string b)
        {
            bool knownA = Version.TryParse(a, out Version va), knownB = Version.TryParse(b, out Version vb);
            if (knownA && knownB) return va.CompareTo(vb);
            return knownA.CompareTo(knownB);
        }
    }
}
