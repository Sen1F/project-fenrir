using System;
using Fenrir.Config;
using Fenrir.Save;
using UnityEngine;

namespace Fenrir.Core
{
    /// <summary>
    /// Drives the top-level game loop:
    ///   - Pause / resume (Time.timeScale + SceneRouter state)
    ///   - Application focus / pause / quit → auto-save, flushed to disk before returning
    ///
    /// Bus clearing on scene transitions lives in SceneRouter.TransitionAsync
    /// (before activation) so new-scene Awake/OnEnable subscriptions survive.
    /// </summary>
    public class GameLoop : MonoBehaviour
    {
        public bool IsPaused { get; private set; }

        // ── Pause / Resume ────────────────────────────────────────────────────

        public void Pause()
        {
            if (IsPaused) return;
            IsPaused       = true;
            Time.timeScale = 0f;
            SceneRouter.SetPaused(true);
            Debug.Log("[GameLoop] Paused");
        }

        public void Resume()
        {
            if (!IsPaused) return;
            IsPaused       = false;
            Time.timeScale = 1f;
            SceneRouter.SetPaused(false);
            Debug.Log("[GameLoop] Resumed");
        }

        public void TogglePause() { if (IsPaused) Resume(); else Pause(); }

        // ── Application lifecycle ─────────────────────────────────────────────

        private void OnApplicationPause(bool paused)  { if (paused)   FlushSave(); }
        private void OnApplicationFocus(bool focused) { if (!focused) FlushSave(); }
        private void OnApplicationQuit()              { FlushSave(); }

        /// <summary>
        /// Saves and waits for the file to reach disk before returning. Unity stops running the
        /// main thread once these callbacks return (iOS suspends the app soon after), so a save
        /// left to finish later may never finish. The save does no work on the main thread, so
        /// waiting here cannot deadlock.
        /// </summary>
        private static void FlushSave()
        {
            if (!ServiceLocator.TryGet<ISaveManager>(out ISaveManager save) || !save.IsDirty) return;

            try
            {
                if (save.SaveAsync().Wait(GameConfig.SaveFlushTimeoutMs))
                    Debug.Log("[GameLoop] Auto-saved.");
                else
                    Debug.LogWarning("[GameLoop] Auto-save still writing after the timeout.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GameLoop] Auto-save failed: {ex.Message}");
            }
        }
    }
}
