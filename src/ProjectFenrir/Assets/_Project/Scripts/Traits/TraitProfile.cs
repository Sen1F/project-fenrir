using System;
using System.Collections.Generic;
using Fenrir.Config;
using UnityEngine;

namespace Fenrir.Traits
{
    [Serializable]
    public class TraitProfile : ISerializationCallbackReceiver
    {
        [Serializable]
        private struct TraitEntry { public string Key; public float Value; }

        [Serializable]
        private struct CountEntry { public string Key; public int Count; }

        // Unity's serializer skips dictionaries, so the two below would silently never reach
        // the save file. They are mirrored into these lists around every save and load.
        [SerializeField] private List<TraitEntry> _traits = new();
        [SerializeField] private List<CountEntry> _sessionCounts = new();

        [NonSerialized] public Dictionary<TraitKey, float> Traits = new();
        [NonSerialized] public Dictionary<string, int> SessionEventCounts = new();
        /// <summary>Unix timestamp. JsonUtility cannot serialize System.DateTime.</summary>
        public long LastUpdatedUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        public static TraitProfile Neutral()
        {
            var profile = new TraitProfile();
            foreach (TraitKey key in Enum.GetValues(typeof(TraitKey)))
                profile.Traits[key] = GameConfig.TraitNeutral;
            return profile;
        }

        public float Get(TraitKey key) =>
            Traits.TryGetValue(key, out float value) ? value : GameConfig.TraitNeutral;

        public void Set(TraitKey key, float value) =>
            Traits[key] = Math.Clamp(value, GameConfig.TraitMin, GameConfig.TraitMax);

        public void Apply(TraitKey key, float delta) =>
            Set(key, Get(key) + delta);

        /// <summary>
        /// Shifts all trait values 30% toward neutral on evolution.
        /// </summary>
        public void ApplyEvolutionCarryover()
        {
            foreach (TraitKey key in Enum.GetValues(typeof(TraitKey)))
            {
                float current = Get(key);
                float shifted = current + (GameConfig.TraitNeutral - current) * GameConfig.TraitEvolutionCarryover;
                Set(key, shifted);
            }
            SessionEventCounts.Clear();
        }

        public int GetSessionCount(string eventKey)
        {
            SessionEventCounts.TryGetValue(eventKey, out int count);
            return count;
        }

        public void IncrementSessionCount(string eventKey) =>
            SessionEventCounts[eventKey] = GetSessionCount(eventKey) + 1;

        // ── Serialization ────────────────────────────────────────────────────

        public void OnBeforeSerialize()
        {
            _traits.Clear();
            foreach (KeyValuePair<TraitKey, float> pair in Traits)
                _traits.Add(new TraitEntry { Key = pair.Key.ToString(), Value = pair.Value });

            _sessionCounts.Clear();
            foreach (KeyValuePair<string, int> pair in SessionEventCounts)
                _sessionCounts.Add(new CountEntry { Key = pair.Key, Count = pair.Value });
        }

        public void OnAfterDeserialize()
        {
            // Stored by name so reordering the TraitKey enum never scrambles a save.
            Traits = new Dictionary<TraitKey, float>();
            foreach (TraitEntry entry in _traits)
                if (Enum.TryParse(entry.Key, out TraitKey key)) Set(key, entry.Value);

            SessionEventCounts = new Dictionary<string, int>();
            foreach (CountEntry entry in _sessionCounts)
                if (!string.IsNullOrEmpty(entry.Key)) SessionEventCounts[entry.Key] = entry.Count;
        }
    }
}
