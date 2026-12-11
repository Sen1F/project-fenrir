using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace Fenrir.Save
{
    public class SaveManager : ISaveManager
    {
        public SaveData Current { get; private set; } = new SaveData();

        private bool _isDirty;
        private readonly string _savePath;
        private Task _writeChain = Task.CompletedTask;

        private const string TempSuffix = ".tmp";

        public SaveManager(string overridePath = null)
        {
            _savePath = overridePath
                ?? Path.Combine(Application.persistentDataPath, Config.GameConfig.SaveFileName);
        }

        /// <summary>
        /// Writes the save. Calls are queued behind one another, so overlapping requests
        /// (a stage ending while the app is being backgrounded) never write the file at once.
        /// </summary>
        public Task SaveAsync()
        {
            _writeChain = WriteAfterAsync(_writeChain);
            return _writeChain;
        }

        private async Task WriteAfterAsync(Task previous)
        {
            await previous;

            try
            {
                Current.Version    = SaveData.CurrentVersion;
                Current.SavedAtUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                string json = JsonUtility.ToJson(Current, prettyPrint: true);

                // Written beside the save and swapped in, so a kill mid-write cannot leave half a file.
                string temp = _savePath + TempSuffix;
                await File.WriteAllTextAsync(temp, json);
                if (File.Exists(_savePath)) File.Delete(_savePath);
                File.Move(temp, _savePath);

                _isDirty = false;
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
                    Debug.LogError($"[SaveManager] Could not recover the interrupted save: {ex}");
                }
            }

            if (!File.Exists(_savePath))
            {
                Debug.Log("[SaveManager] No save file found — starting fresh.");
                return false;
            }

            try
            {
                string json = await File.ReadAllTextAsync(_savePath);
                SaveData loaded = JsonUtility.FromJson<SaveData>(json);
                if (loaded == null)
                {
                    Debug.LogWarning("[SaveManager] Save file is empty — starting fresh.");
                    return false;
                }
                Current = loaded;
                Debug.Log($"[SaveManager] Loaded save v{Current.Version}");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Load failed: {ex}");
                return false;
            }
        }

        public void MarkDirty() => _isDirty = true;

        public bool IsDirty => _isDirty;
    }
}
