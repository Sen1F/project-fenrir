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

    /// <summary>What a form family can be strong or weak against (COMBAT_MODEL.md §7, Matchup).</summary>
    public enum EnemyTag { Swift, Ranged, Brute, Armoured }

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
        /// <summary>
        /// At this share of its health it changes, once: it knows the strings marked for after the
        /// change and stalks less. 0 = it never does.
        /// </summary>
        public float    ChangeAtHealth;
        /// <summary>On its health when the player is a caster, whose fight is tuned apart from the sword's.</summary>
        public float    CasterHealthScale = 1f;

        // COMBAT_MODEL.md §7: the level it usually fights at, and three factors that keep its
        // character on the difficulty scale. Health and BaseAttack apply only to unscaled duels.
        public int      Level        = 1;
        public float    HealthFactor = 1f;
        public float    DamageFactor = 1f;
        /// <summary>Above 1 is quicker: wind-ups and the gap between chains are divided by it.</summary>
        public float    TempoFactor  = 1f;
        public EnemyTag[] Tags       = Array.Empty<EnemyTag>();
        /// <summary>
        /// The strings of blows it fights with (COMBAT_MODEL.md, "Strings"). An enemy with none
        /// attacks with the patterns its behaviours name in <see cref="AttackLibrary"/>.
        /// </summary>
        public AttackPattern[] Strings = Array.Empty<AttackPattern>();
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
            foreach (object entry in ListOf(root, "Enemies")) AddUnique(roster, ReadDefinition(entry, isBoss: false));
            foreach (object entry in ListOf(root, "Bosses"))  AddUnique(roster, ReadDefinition(entry, isBoss: true));
            return roster;
        }

        private static void AddUnique(EnemyRoster roster, EnemyDefinition definition)
        {
            if (roster._byId.ContainsKey(definition.Id))
                throw new FormatException($"EnemyDefinitions: duplicate Id '{definition.Id}'.");
            roster.Add(definition);
        }

        /// <summary>Rejects values that would break the duel: health fractions divide by MaxHealth, the attack gap by MoveSpeed.</summary>
        private static void Validate(EnemyDefinition definition)
        {
            string id = definition.Id;
            if (id.Length == 0)
                throw new FormatException("EnemyDefinitions: an entry has an empty 'Id'.");
            if (!(definition.MaxHealth > 0f))
                throw new FormatException($"EnemyDefinitions: 'MaxHealth' in '{id}' must be above 0.");
            if (!(definition.MoveSpeed > 0f))
                throw new FormatException($"EnemyDefinitions: 'MoveSpeed' in '{id}' must be above 0.");
            if (definition.Level < 1)
                throw new FormatException($"EnemyDefinitions: 'Level' in '{id}' must be at least 1.");
            if (!(definition.CasterHealthScale > 0f))
                throw new FormatException($"EnemyDefinitions: 'CasterHealthScale' in '{id}' must be above 0.");
            if (!(definition.HealthFactor > 0f))
                throw new FormatException($"EnemyDefinitions: 'HealthFactor' in '{id}' must be above 0.");
            if (!(definition.DamageFactor > 0f))
                throw new FormatException($"EnemyDefinitions: 'DamageFactor' in '{id}' must be above 0.");
            if (!(definition.TempoFactor > 0f))
                throw new FormatException($"EnemyDefinitions: 'TempoFactor' in '{id}' must be above 0.");

            CheckBehaviours(definition.Behaviours, id, "Behaviours");
            foreach (EnemyPhase phase in definition.Phases)
                CheckBehaviours(phase.Behaviours, id, $"Phases[{phase.PhaseIndex}].Behaviours");
        }

        private static void CheckBehaviours(string[] behaviours, string id, string field)
        {
            foreach (string behaviour in behaviours)
                if (!AttackLibrary.IsKnownBehaviour(behaviour))
                    throw new FormatException($"EnemyDefinitions: unknown behaviour '{behaviour}' in '{field}' of '{id}'.");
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
                Level        = (int)Optional(map, "Level", id, 1f),
                HealthFactor = Optional(map, "HealthFactor", id, 1f),
                DamageFactor = Optional(map, "DamageFactor", id, 1f),
                TempoFactor  = Optional(map, "TempoFactor", id, 1f),
                Tags         = TagsOf(map, id),
                Strings      = StringsOf(map, id),
                ChangeAtHealth = Optional(map, "ChangeAtHealth", id, 0f),
                CasterHealthScale = Optional(map, "CasterHealthScale", id, 1f),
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
            Validate(definition);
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

        private static float Optional(Dictionary<string, object> map, string key, string owner, float fallback)
        {
            if (!map.TryGetValue(key, out object value)) return fallback;
            return value is double number ? (float)number
                : throw new FormatException($"EnemyDefinitions: '{key}' in '{owner}' must be a number.");
        }

        private static AttackPattern[] StringsOf(Dictionary<string, object> map, string owner)
        {
            var strings = new List<AttackPattern>();
            foreach (object raw in ListOf(map, "Strings"))
            {
                if (raw is not Dictionary<string, object> entry)
                    throw new FormatException($"EnemyDefinitions: each string of '{owner}' must be an object.");
                string name = Text(entry, "Id");
                if (strings.Exists(s => s.Name == name))
                    throw new FormatException($"EnemyDefinitions: duplicate string '{name}' in '{owner}'.");

                List<Strike> blows = BlowsOf(entry, "Blows", name, owner);
                if (blows.Count == 0)
                    throw new FormatException($"EnemyDefinitions: string '{name}' of '{owner}' has no blows.");
                CheckBlows(blows, name, owner);

                var pattern = new AttackPattern(name, blows.ToArray())
                {
                    MinRating   = (int)Optional(entry, "MinRating", owner, GameConfig.RatingMin),
                    MinExchange = (int)Optional(entry, "MinExchange", owner, 0f),
                };
                if (entry.TryGetValue("Attack", out object attack) && attack is string attackId) pattern.AttackId = attackId;
                if (entry.TryGetValue("Use", out object use))
                {
                    if (use is not string useText || !Enum.TryParse(useText, false, out pattern.Use) || pattern.Use.ToString() != useText)
                        throw new FormatException($"EnemyDefinitions: unknown 'Use' in string '{name}' of '{owner}'.");
                }
                if (entry.TryGetValue("Counters", out object counters))
                {
                    if (counters is not string text || !Enum.TryParse(text, false, out AnswerKind kind)
                        || kind.ToString() != text || kind == AnswerKind.None)
                        throw new FormatException($"EnemyDefinitions: unknown 'Counters' in string '{name}' of '{owner}'.");
                    pattern.Counters = kind;
                }
                pattern.AfterChange = Flag(entry, "AfterChange");
                if (entry.ContainsKey("Fork"))
                {
                    // The other ending: the same first blow, then these.
                    var other = new List<Strike> { blows[0] };
                    other.AddRange(BlowsOf(entry, "Fork", name, owner));
                    if (other.Count < 2)
                        throw new FormatException($"EnemyDefinitions: 'Fork' of string '{name}' in '{owner}' has no blows.");
                    CheckBlows(other, name, owner);
                    pattern.Forked = new AttackPattern(name, other.ToArray())
                    {
                        AttackId = pattern.AttackId, MinRating = pattern.MinRating, MinExchange = pattern.MinExchange,
                        Counters = pattern.Counters, Use = pattern.Use, AfterChange = pattern.AfterChange, Base = pattern,
                    };
                }
                strings.Add(pattern);
            }
            if (strings.Count > 0 && !strings.Exists(s => s.Use == StringUse.Ordinary && s.MinRating <= GameConfig.RatingMin && s.MinExchange == 0))
                throw new FormatException($"EnemyDefinitions: '{owner}' needs a string it knows at every rating from the first exchange.");
            return strings.ToArray();
        }

        private static List<Strike> BlowsOf(Dictionary<string, object> entry, string key, string name, string owner)
        {
            var blows = new List<Strike>();
            foreach (object rawBlow in ListOf(entry, key))
            {
                if (rawBlow is not Dictionary<string, object> blow)
                    throw new FormatException($"EnemyDefinitions: each blow of '{name}' in '{owner}' must be an object.");
                string sideText = Text(blow, "Side");
                if (!Enum.TryParse(sideText, false, out StrikeSide side) || !Enum.IsDefined(typeof(StrikeSide), side)
                    || char.IsDigit(sideText[0]))
                    throw new FormatException($"EnemyDefinitions: unknown side '{sideText}' in string '{name}' of '{owner}'.");
                float tell = Number(blow, "Tell", owner);
                if (!(tell > 0f))
                    throw new FormatException($"EnemyDefinitions: 'Tell' in string '{name}' of '{owner}' must be above 0.");
                bool feint = Flag(blow, "Feint");
                blows.Add(new Strike(side, tell, feint ? 0f : Number(blow, "Damage", owner),
                                     unblockable: Flag(blow, "Heavy"), projectile: Flag(blow, "Projectile"), feint: feint));
            }
            return blows;
        }

        /// <summary>A string never ends on a fake, and never holds two low blows running: the second could not be read in time.</summary>
        private static void CheckBlows(List<Strike> blows, string name, string owner)
        {
            if (blows[blows.Count - 1].Feint)
                throw new FormatException($"EnemyDefinitions: string '{name}' of '{owner}' ends on a feint.");
            for (int i = 1; i < blows.Count; i++)
                if (blows[i].Side == StrikeSide.Low && blows[i - 1].Side == StrikeSide.Low)
                    throw new FormatException($"EnemyDefinitions: string '{name}' of '{owner}' has two low blows running.");
        }

        private static bool Flag(Dictionary<string, object> map, string key)
            => map.TryGetValue(key, out object value) && value is bool flag && flag;

        private static EnemyTag[] TagsOf(Dictionary<string, object> map, string owner)
        {
            var tags = new List<EnemyTag>();
            foreach (object item in ListOf(map, "Tags"))
            {
                // The name must round-trip: Enum.TryParse also accepts "0".
                if (item is not string text || !Enum.TryParse(text, false, out EnemyTag tag) || tag.ToString() != text)
                    throw new FormatException($"EnemyDefinitions: unknown tag '{item}' in '{owner}'.");
                if (!tags.Contains(tag)) tags.Add(tag);
            }
            return tags.ToArray();
        }

        private static string[] Strings(Dictionary<string, object> map, string key)
        {
            var result = new List<string>();
            foreach (object item in ListOf(map, key))
                if (item is string text) result.Add(text);
            return result.ToArray();
        }
    }
}
