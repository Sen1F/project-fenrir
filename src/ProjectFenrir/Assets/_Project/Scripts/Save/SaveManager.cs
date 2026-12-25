using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Fenrir.Save
{
    public class SaveManager : ISaveManager
    {
        public SaveData Current { get; private set; } = new SaveData();

        private readonly string _savePath;
        private readonly object _gate = new();
        private Task _writeChain = Task.CompletedTask;

        // Counts MarkDirty calls; a write records the count its snapshot was taken at. A change
        // marked while a write is under way therefore stays dirty until a later write covers it.
        private int _markCount;
        private int _savedMark;

        private const string TempSuffix    = ".tmp";
        private const string CorruptSuffix = ".corrupt";
        private const string NewerSuffix   = ".newer";

        /// <summary>What the last <see cref="LoadAsync"/> came to.</summary>
        public SaveLoadStatus LastLoad { get; private set; } = SaveLoadStatus.NoSave;

        /// <summary>Where the save lives when set; null means the app's own folder. Set by the automated playthrough.</summary>
        internal static string FolderOverride;

        public SaveManager(string overridePath = null)
        {
            _savePath = overridePath
                ?? Path.Combine(FolderOverride ?? Application.persistentDataPath, Config.GameConfig.SaveFileName);
        }

        /// <summary>
        /// Snapshots the save on the calling thread, then writes it on a worker thread. Writes are
        /// queued behind one another, so overlapping requests never write the file at once.
        /// No step waits for Unity's main thread: once iOS backgrounds the app the player loop
        /// stops, and a write that needed it to finish would be left half done until the app
        /// came back, or lost if iOS ended it. Callers may therefore block on the returned task.
        /// </summary>
        public Task SaveAsync()
        {
            // Writing now would replace a save that is only out of reach for the moment.
            if (LastLoad == SaveLoadStatus.Unreadable) return Task.CompletedTask;

            string json;
            int mark = Volatile.Read(ref _markCount);
            try
            {
                Current.Version    = SaveData.CurrentVersion;
                Current.SavedAtUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                json = JsonUtility.ToJson(Current, prettyPrint: true);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Save failed: {ex}");
                return Task.CompletedTask;
            }

            lock (_gate)
            {
                _writeChain = _writeChain.ContinueWith(_ => Write(json, mark), CancellationToken.None,
                                                       TaskContinuationOptions.None, TaskScheduler.Default);
                return _writeChain;
            }
        }

        private void Write(string json, int mark)
        {
            try
            {
                // Written beside the save and swapped in, so a kill mid-write cannot leave half a file.
                string temp = _savePath + TempSuffix;
                File.WriteAllText(temp, json);
                if (File.Exists(_savePath)) File.Delete(_savePath);
                File.Move(temp, _savePath);

                Volatile.Write(ref _savedMark, mark);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Save failed: {ex}");
            }
        }

        public async Task<bool> LoadAsync()
        {
            // A kill between deleting the old save and moving the new one in leaves only the
            // temp file; it was written in full before the delete, so it is the latest save.
            string temp = _savePath + TempSuffix;
            if (!File.Exists(_savePath) && File.Exists(temp))
            {
                try
                {
                    File.Move(temp, _savePath);
                    Debug.LogWarning("[SaveManager] Recovered an interrupted save.");
                }
                catch (Exception ex)
                {
                    // Carrying on would start a new game and overwrite the only copy.
                    Debug.LogError($"[SaveManager] Could not recover the interrupted save: {ex}");
                    LastLoad = SaveLoadStatus.Unreadable;
                    return false;
                }
            }

            if (!File.Exists(_savePath))
            {
                Debug.Log("[SaveManager] No save file found — starting fresh.");
                LastLoad = SaveLoadStatus.NoSave;
                return false;
            }

            string json;
            try
            {
                json = await File.ReadAllTextAsync(_savePath);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] The save could not be opened: {ex}");
                LastLoad = SaveLoadStatus.Unreadable;
                return false;
            }

            SaveData loaded = Parse(json);
            if (loaded == null)
            {
                LastLoad = TrySetAside() ? SaveLoadStatus.SetAside : SaveLoadStatus.Unreadable;
                return false;
            }

            if (SaveMigration.IsNewer(loaded.Version)) KeepCopy();
            string from = loaded.Version;
            LastLoad = SaveMigration.Apply(loaded);
            Current  = loaded;
            Debug.Log($"[SaveManager] Loaded save v{from}: {LastLoad}");
            return true;
        }

        private static SaveData Parse(string json)
        {
            try
            {
                SaveData data = JsonUtility.FromJson<SaveData>(json);
                if (data == null) Debug.LogError("[SaveManager] The save file is empty.");
                return data;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] The save file could not be parsed: {ex.Message}");
                return null;
            }
        }

        /// <summary>Moves a broken save out of the way, so it can still be looked at or repaired.</summary>
        private bool TrySetAside()
        {
            try
            {
                string aside = _savePath + CorruptSuffix;
                for (int i = 2; File.Exists(aside); i++) aside = _savePath + CorruptSuffix + i;
                File.Move(_savePath, aside);
                Debug.LogWarning($"[SaveManager] Moved the broken save to {Path.GetFileName(aside)}.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] The broken save could not be moved aside: {ex}");
                return false;
            }
        }

        private void KeepCopy()
        {
            try
            {
                File.Copy(_savePath, _savePath + NewerSuffix, overwrite: true);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] The newer save could not be copied: {ex}");
            }
        }

        public void MarkDirty() => Interlocked.Increment(ref _markCount);

        public bool IsDirty => Volatile.Read(ref _savedMark) != Volatile.Read(ref _markCount);
    }
}
