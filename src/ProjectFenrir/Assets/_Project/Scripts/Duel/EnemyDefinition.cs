using System;
using System.Collections.Generic;
using Fenrir.Config;

namespace Fenrir.Duel
{
    /// <summary>One boss phase from EnemyDefinitions.json. Active while health is at or below the threshold.</summary>
    public sealed class EnemyPhase
    {
        public int      PhaseIndex;
        public float    HealthThreshold = 1f;
        public string[] Behaviours      = Array.Empty<string>();
    }

    /// <summary>An enemy or boss as described in StreamingAssets/Config/EnemyDefinitions.json.</summary>
    public sealed class EnemyDefinition
    {
        public string   Id          = "";
        public string   DisplayName = "";
        public Element  Element     = Element.Fire;
        public float    MaxHealth   = 1f;
        public float    BaseAttack;
        public float    MoveSpeed   = GameConfig.EnemyReferenceMoveSpeed;
        public string[] Behaviours  = Array.Empty<string>();
        public bool     IsBoss;
        public EnemyPhase[] Phases  = Array.Empty<EnemyPhase>();
    }

    /// <summary>Lookup of every enemy and boss by id.</summary>
    public sealed class EnemyRoster
    {
        private readonly Dictionary<string, EnemyDefinition> _byId = new();

        public int Count => _byId.Count;

        public void Add(EnemyDefinition definition) => _byId[definition.Id] = definition;

        public bool TryGet(string id, out EnemyDefinition definition) => _byId.TryGetValue(id, out definition);

        public EnemyDefinition Get(string id)
        {
            if (_byId.TryGetValue(id, out EnemyDefinition definition)) return definition;
            throw new KeyNotFoundException($"No enemy definition with id '{id}'.");
        }

        /// <summary>Parses the content of EnemyDefinitions.json.</summary>
        public static EnemyRoster Parse(string json)
        {
            if (JsonLite.Parse(json) is not Dictionary<string, object> root)
                throw new FormatException("EnemyDefinitions: root must be an object.");

            var roster = new EnemyRoster();
            foreach (object entry in ListOf(root, "Enemies")) roster.Add(ReadDefinition(entry, isBoss: false));
            foreach (object entry in ListOf(root, "Bosses"))  roster.Add(ReadDefinition(entry, isBoss: true));
            return roster;
        }

        private static EnemyDefinition ReadDefinition(object entry, bool isBoss)
        {
            if (entry is not Dictionary<string, object> map)
                throw new FormatException("EnemyDefinitions: each entry must be an object.");

            string id = Text(map, "Id");
            if (!Enum.TryParse(Text(map, "Element"), true, out Element element))
                throw new FormatException($"EnemyDefinitions: unknown element in '{id}'.");

            var definition = new EnemyDefinition
            {
                Id          = id,
                DisplayName = Text(map, "DisplayName"),
                Element     = element,
                MaxHealth   = Number(map, "MaxHealth", id),
                BaseAttack  = Number(map, "BaseAttack", id),
                MoveSpeed   = Number(map, "MoveSpeed", id),
                Behaviours  = Strings(map, "Behaviours"),
                IsBoss      = isBoss,
            };

            var phases = new List<EnemyPhase>();
            foreach (object raw in ListOf(map, "Phases"))
            {
                if (raw is not Dictionary<string, object> phase) continue;
                phases.Add(new EnemyPhase
                {
                    PhaseIndex      = (int)Number(phase, "PhaseIndex", id),
                    HealthThreshold = Number(phase, "HealthThreshold", id),
                    Behaviours      = Strings(phase, "Behaviours"),
                });
            }
            phases.Sort((a, b) => a.PhaseIndex.CompareTo(b.PhaseIndex));
            definition.Phases = phases.ToArray();
            return definition;
        }

        private static List<object> ListOf(Dictionary<string, object> map, string key)
            => map.TryGetValue(key, out object value) && value is List<object> list ? list : new List<object>();

        private static string Text(Dictionary<string, object> map, string key)
            => map.TryGetValue(key, out object value) && value is string text
                ? text
                : throw new FormatException($"EnemyDefinitions: missing text field '{key}'.");

        private static float Number(Dictionary<string, object> map, string key, string owner)
            => map.TryGetValue(key, out object value) && value is double number
                ? (float)number
                : throw new FormatException($"EnemyDefinitions: missing number '{key}' in '{owner}'.");

        private static string[] Strings(Dictionary<string, object> map, string key)
        {
            var result = new List<string>();
            foreach (object item in ListOf(map, key))
                if (item is string text) result.Add(text);
            return result.ToArray();
        }
    }
}
