using System;
using UnityEngine;

namespace Fenrir.Save
{
    /// <summary>
    /// Bridges Unity C# to native iOS Keychain for tamper-resistant per-slot storage: the slot
    /// seed and the slot's reroll flag. Both are written once and never replaced.
    /// In Editor and non-iOS builds, falls back to PlayerPrefs (dev only).
    /// </summary>
    public static class KeychainBridge
    {
        /// <summary>Put before every PlayerPrefs key, so the automated playthrough never meets a real slot. Not used on device.</summary>
        internal static string KeyPrefix = "";

#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern string Keychain_GetSeed(string key);

        // Swift's Bool is one byte; the default bool marshalling reads four.
        [System.Runtime.InteropServices.DllImport("__Internal")]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.I1)]
        private static extern bool Keychain_SetSeed(string key, string value);
#endif

        public static Guid GetOrCreateSeed(int slotIndex)
        {
            string key = string.Format(Config.GameConfig.KeychainSlotSeedKey, slotIndex);
            string existing = Read(key);

            if (!string.IsNullOrEmpty(existing) && Guid.TryParse(existing, out Guid parsed))
                return parsed;

            Guid newSeed = Guid.NewGuid();
            if (Write(key, newSeed.ToString()))
            {
                Debug.Log($"[KeychainBridge] Generated new seed for slot {slotIndex}");
                return newSeed;
            }

            // The write is add-only, so it fails when an entry exists that the read above could
            // not return. That entry is the slot's permanent seed: read it again, never replace it.
            string retry = Read(key);
            if (!string.IsNullOrEmpty(retry) && Guid.TryParse(retry, out Guid stored))
                return stored;

            Debug.LogError($"[KeychainBridge] Could not read or store the seed for slot {slotIndex}; using an unsaved one this session.");
            return newSeed;
        }

        public static bool IsRerollUsed(int slotIndex)
            => Read(string.Format(Config.GameConfig.KeychainSlotRerollKey, slotIndex)) == Config.GameConfig.KeychainFlagSet;

        /// <summary>Spends the slot's reroll. A failed write is treated as success when the flag is already set.</summary>
        public static void MarkRerollUsed(int slotIndex)
        {
            string key = string.Format(Config.GameConfig.KeychainSlotRerollKey, slotIndex);
            if (!Write(key, Config.GameConfig.KeychainFlagSet) && Read(key) != Config.GameConfig.KeychainFlagSet)
                Debug.LogError($"[KeychainBridge] Could not record the spent reroll for slot {slotIndex}.");
        }

        private static string Read(string key)
        {
#if UNITY_IOS && !UNITY_EDITOR
            return Keychain_GetSeed(key);
#else
            return PlayerPrefs.GetString(KeyPrefix + key, null);
#endif
        }

        /// <summary>Adds the entry; returns false if it could not be stored (on iOS, also when one already exists).</summary>
        private static bool Write(string key, string value)
        {
#if UNITY_IOS && !UNITY_EDITOR
            return Keychain_SetSeed(key, value);
#else
            PlayerPrefs.SetString(KeyPrefix + key, value);
            PlayerPrefs.Save();
            return true;
#endif
        }
    }
}
