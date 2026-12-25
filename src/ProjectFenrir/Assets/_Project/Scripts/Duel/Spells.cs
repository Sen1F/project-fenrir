using System;
using System.Collections.Generic;
using Fenrir.Config;

namespace Fenrir.Duel
{
    /// <summary>
    /// The fixed set of things a spell can do (COMBAT_MODEL.md §5). A spell is a cost and a list
    /// of these, applied in order to the front enemy unless stated.
    /// </summary>
    public enum SpellEffectType
    {
        Damage,         // Amount × slash damage, through the guard, element modifiers apply
        Stun,           // stuns for Seconds; the enemy is open
        Slow,           // wind-ups take Amount longer (0.5 = 50%) for Seconds
        Heal,           // restores Amount of maximum health over Seconds (0 = at once)
        Shield,         // the next Hits hits taken are cut by Amount
        Reflect,        // the next Hits strikes that would land are thrown back for Amount × slash
        Haste,          // recoveries Amount shorter for Seconds
        Interrupt,      // cancels a wind-up and returns the enemy to guard; a boss only if AffectsBoss
        Evade,          // strikes landing within Seconds pass through
        ExtendOpening,  // the next opening lasts Amount longer
        Empower,        // the next Hits slashes that land deal Amount more
    }

    public sealed class SpellEffect
    {
        public SpellEffectType Type;
        public float Amount;
        public float Seconds;
        public int   Hits;
        public bool  AffectsBoss;
    }

    public sealed class SpellDefinition
    {
        public string  Id          = "";
        public string  Name        = "";
        public Element Element     = Element.Fire;
        /// <summary>Set on a form's changed spell: it replaces the element's spell with the same unlock level.</summary>
        public string  Form        = "";
        public float   Cost;
        /// <summary>Share of maximum health paid on top of the energy; it never kills.</summary>
        public float   HealthCost;
        public int     UnlockLevel = 1;
        public bool    IsUltimate;
        /// <summary>For a caster: whether the spell is gathered and let go, or pours while the hand is held.</summary>
        public Fenrir.Casting.CastDelivery Delivery = Fenrir.Casting.CastDelivery.Gather;
        /// <summary>For a caster: slashes of damage added for each mark the spell spends.</summary>
        public float   PerMark;
        /// <summary>For a caster: while what this spell strengthens is still unspent, the element's temper does not cool.</summary>
        public bool    HoldsTemper;
        /// <summary>For a caster: seconds it gathers. 0 = the element's usual time.</summary>
        public float   Gather;
        public SpellEffect[] Effects = Array.Empty<SpellEffect>();
    }

    /// <summary>Every spell and ultimate, from StreamingAssets/Config/Spells.json.</summary>
    public sealed class SpellBook
    {
        private readonly List<SpellDefinition> _spells = new();
        private readonly Dictionary<string, SpellDefinition> _formSpells = new();
        private readonly Dictionary<Element, SpellDefinition> _ultimates = new();

        /// <summary>The elements' own spells; a form's changed spells are counted apart.</summary>
        public int SpellCount    => _spells.Count;
        public int FormSpellCount => _formSpells.Count;
        public int UltimateCount => _ultimates.Count;

        /// <summary>The element's spells in slot order (by unlock level), with the form's changed spell in its slot.</summary>
        public List<SpellDefinition> ForElement(Element element, string form = "")
        {
            var result = _spells.FindAll(s => s.Element == element);
            if (FormSpell(form) is SpellDefinition changed && changed.Element == element)
                result[result.FindIndex(s => s.UnlockLevel == changed.UnlockLevel)] = changed;
            result.Sort((a, b) => a.UnlockLevel.CompareTo(b.UnlockLevel));
            return result;
        }

        /// <summary>The spell a form changes, or null.</summary>
        public SpellDefinition FormSpell(string form)
            => form != null && _formSpells.TryGetValue(form, out SpellDefinition spell) ? spell : null;

        public SpellDefinition UltimateFor(Element element)
            => _ultimates.TryGetValue(element, out SpellDefinition ultimate) ? ultimate : null;

        public static SpellBook Parse(string json)
        {
            if (JsonLite.Parse(json) is not Dictionary<string, object> root)
                throw new FormatException("Spells: root must be an object.");

            var book = new SpellBook();
            var ids  = new HashSet<string>();
            foreach (object entry in ListOf(root, "Spells"))
            {
                SpellDefinition spell = Read(entry, ultimate: false, ids);
                if (spell.Form.Length > 0)
                {
                    if (book._formSpells.ContainsKey(spell.Form))
                        throw new FormatException($"Spells: more than one changed spell for '{spell.Form}'.");
                    book._formSpells[spell.Form] = spell;
                    continue;
                }
                if (book._spells.Exists(s => s.Element == spell.Element && s.UnlockLevel == spell.UnlockLevel))
                    throw new FormatException($"Spells: two {spell.Element} spells unlock at level {spell.UnlockLevel}.");
                book._spells.Add(spell);
            }
            // After the loop, so a changed spell may stand before the one it replaces.
            foreach (SpellDefinition spell in book._formSpells.Values)
                if (!book._spells.Exists(s => s.Element == spell.Element && s.UnlockLevel == spell.UnlockLevel))
                    throw new FormatException($"Spells: '{spell.Id}' replaces no {spell.Element} spell at level {spell.UnlockLevel}.");

            foreach (object entry in ListOf(root, "Ultimates"))
            {
                SpellDefinition spell = Read(entry, ultimate: true, ids);
                if (book._ultimates.ContainsKey(spell.Element))
                    throw new FormatException($"Spells: more than one {spell.Element} ultimate.");
                book._ultimates[spell.Element] = spell;
            }
            return book;
        }

        private static SpellDefinition Read(object entry, bool ultimate, HashSet<string> ids)
        {
            if (entry is not Dictionary<string, object> map)
                throw new FormatException("Spells: each entry must be an object.");

            string id = Text(map, "Id", "?");
            if (id.Length == 0) throw new FormatException("Spells: an entry has an empty 'Id'.");
            if (!ids.Add(id)) throw new FormatException($"Spells: duplicate Id '{id}'.");
            if (!Enum.TryParse(Text(map, "Element", id), true, out Element element) || element == Element.None)
                throw new FormatException($"Spells: unknown element in '{id}'.");

            var spell = new SpellDefinition
            {
                Id = id, Name = Text(map, "Name", id), Element = element, IsUltimate = ultimate,
                Form = map.ContainsKey("Form") ? Text(map, "Form", id) : "",
                Cost = Number(map, "Cost", id), HealthCost = Optional(map, "HealthCost", id),
                PerMark = Optional(map, "PerMark", id), Gather = Optional(map, "Gather", id),
                UnlockLevel = ultimate ? GameConfig.PlayerStartLevel : (int)Number(map, "UnlockLevel", id),
            };
            if (map.ContainsKey("Delivery") && !Enum.TryParse(Text(map, "Delivery", id), false, out spell.Delivery))
                throw new FormatException($"Spells: 'Delivery' in '{id}' must be Gather or Pour.");
            spell.HoldsTemper = map.TryGetValue("HoldsTemper", out object holds) && holds is bool held && held;
            if (spell.PerMark < 0f || spell.Gather < 0f)
                throw new FormatException($"Spells: 'PerMark' and 'Gather' in '{id}' must be at least 0.");
            if (!(spell.Cost > 0f) || spell.Cost > GameConfig.EnergyMax)
                throw new FormatException($"Spells: 'Cost' in '{id}' must be above 0 and at most {GameConfig.EnergyMax}.");
            if (!(spell.HealthCost >= 0f) || spell.HealthCost >= 1f)
                throw new FormatException($"Spells: 'HealthCost' in '{id}' must be at least 0 and below 1.");
            if (map.ContainsKey("Form") && (ultimate || !FormTraits.IsForm(spell.Form)))
                throw new FormatException($"Spells: '{id}' names " + (ultimate ? "a form, which an ultimate cannot." : $"an unknown form '{spell.Form}'."));
            if (spell.UnlockLevel < GameConfig.PlayerStartLevel)
                throw new FormatException($"Spells: 'UnlockLevel' in '{id}' must be at least {GameConfig.PlayerStartLevel}.");

            var effects = new List<SpellEffect>();
            foreach (object raw in ListOf(map, "Effects")) effects.Add(ReadEffect(raw, id));
            if (effects.Count == 0) throw new FormatException($"Spells: '{id}' has no 'Effects'.");
            spell.Effects = effects.ToArray();
            return spell;
        }

        private static SpellEffect ReadEffect(object raw, string id)
        {
            if (raw is not Dictionary<string, object> map)
                throw new FormatException($"Spells: an effect of '{id}' is not an object.");
            string type = Text(map, "Type", id);
            if (!Enum.TryParse(type, false, out SpellEffectType kind) || !Enum.IsDefined(typeof(SpellEffectType), kind))
                throw new FormatException($"Spells: unknown effect '{type}' in '{id}'.");

            var effect = new SpellEffect
            {
                Type        = kind,
                Amount      = Optional(map, "Amount", id),
                Seconds     = Optional(map, "Seconds", id),
                Hits        = (int)Optional(map, "Hits", id),
                AffectsBoss = map.TryGetValue("AffectsBoss", out object boss) && boss is bool b && b,
            };

            string where = $"{type} effect of '{id}'";
            switch (kind)
            {
                case SpellEffectType.Damage:
                case SpellEffectType.ExtendOpening:
                    Require(effect.Amount > 0f, where, "'Amount' above 0"); break;
                case SpellEffectType.Stun:
                case SpellEffectType.Evade:
                    Require(effect.Seconds > 0f, where, "'Seconds' above 0"); break;
                case SpellEffectType.Slow:
                    Require(effect.Amount > 0f && effect.Seconds > 0f, where, "'Amount' and 'Seconds' above 0"); break;
                case SpellEffectType.Heal:
                    Require(effect.Amount > 0f && effect.Amount <= 1f && effect.Seconds >= 0f, where,
                            "'Amount' in (0, 1] and 'Seconds' at least 0"); break;
                case SpellEffectType.Shield:
                    Require(effect.Amount > 0f && effect.Amount <= 1f && effect.Hits >= 1, where,
                            "'Amount' in (0, 1] and 'Hits' at least 1"); break;
                case SpellEffectType.Reflect:
                case SpellEffectType.Empower:
                    Require(effect.Amount > 0f && effect.Hits >= 1, where, "'Amount' above 0 and 'Hits' at least 1"); break;
                case SpellEffectType.Haste:
                    Require(effect.Amount > 0f && effect.Amount < 1f && effect.Seconds > 0f, where,
                            "'Amount' in (0, 1) and 'Seconds' above 0"); break;
            }
            return effect;
        }

        private static void Require(bool ok, string where, string what)
        {
            if (!ok) throw new FormatException($"Spells: {where} needs {what}.");
        }

        private static List<object> ListOf(Dictionary<string, object> map, string key)
            => map.TryGetValue(key, out object value) && value is List<object> list ? list : new List<object>();

        private static string Text(Dictionary<string, object> map, string key, string owner)
            => map.TryGetValue(key, out object value) && value is string text
                ? text
                : throw new FormatException($"Spells: missing text field '{key}' in '{owner}'.");

        private static float Number(Dictionary<string, object> map, string key, string owner)
            => map.TryGetValue(key, out object value) && value is double number
                ? (float)number
                : throw new FormatException($"Spells: missing number '{key}' in '{owner}'.");

        private static float Optional(Dictionary<string, object> map, string key, string owner)
        {
            if (!map.TryGetValue(key, out object value)) return 0f;
            return value is double number ? (float)number
                : throw new FormatException($"Spells: '{key}' in '{owner}' must be a number.");
        }
    }
}
