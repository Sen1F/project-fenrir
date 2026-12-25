using System;
using System.Collections.Generic;
using Fenrir.Config;

namespace Fenrir.Casting
{
    /// <summary>
    /// Every element's kit, from StreamingAssets/Config/Casting.json. Bad content throws: a fight
    /// never starts on half a rule set.
    /// </summary>
    public sealed class CastingBook
    {
        private readonly Dictionary<Element, ElementKit> _kits = new();

        public int KitCount => _kits.Count;

        /// <summary>The kit of an element, or null if the file has none for it.</summary>
        public ElementKit KitFor(Element element) => _kits.TryGetValue(element, out ElementKit kit) ? kit : null;

        public static CastingBook Parse(string json)
        {
            if (JsonLite.Parse(json) is not Dictionary<string, object> root)
                throw new FormatException("Casting: root must be an object.");

            var statuses = new Dictionary<StatusKind, StatusDefinition>();
            foreach (object entry in ListOf(root, "Statuses"))
            {
                StatusDefinition status = ReadStatus(Map(entry, "a status"));
                if (statuses.ContainsKey(status.Kind)) throw new FormatException($"Casting: status '{status.Kind}' is defined twice.");
                statuses[status.Kind] = status;
            }

            var book = new CastingBook();
            foreach (object entry in ListOf(root, "Kits"))
            {
                Dictionary<string, object> map = Map(entry, "a kit");
                string name = Text(map, "Element", "a kit");
                if (!Enum.TryParse(name, true, out Element element) || element == Element.None)
                    throw new FormatException($"Casting: unknown element '{name}'.");
                if (book._kits.ContainsKey(element)) throw new FormatException($"Casting: two kits for {element}.");

                var kit = new ElementKit
                {
                    Element = element,
                    Bolt    = ReadShape(map, "Bolt", CastShape.Bolt, name, statuses),
                    Sweep   = ReadShape(map, "Sweep", CastShape.Sweep, name, statuses),
                    Stream  = ReadShape(map, "Stream", CastShape.Stream, name, statuses),
                    Great   = ReadShape(map, "Great", CastShape.Great, name, statuses),
                    Burst   = ReadShape(map, "Burst", CastShape.Burst, name, statuses),
                    Weapon  = ReadWeapon(map, name, statuses),
                    Ward    = map.ContainsKey("Ward") ? ReadWard(map, name) : null,
                };
                foreach (KeyValuePair<StatusKind, StatusDefinition> status in statuses) kit.Statuses[status.Key] = status.Value;
                ReadRules(map, kit, name, statuses);

                Require(kit.Stream.Interval > 0f, $"{name} Stream", "'Interval' above 0");
                Require(kit.Great.Cost > 0f, $"{name} Great", "'Cost' above 0");
                Require(kit.Great.Gather > 0f, $"{name} Great", "'Gather' above 0");
                Require(kit.Bolt.Cost == 0f && kit.Sweep.Cost == 0f, name, "a free Bolt and Sweep, so an empty caster is never helpless");
                book._kits[element] = kit;
            }
            if (book._kits.Count == 0) throw new FormatException("Casting: no 'Kits'.");
            return book;
        }

        /// <summary>What sets an element apart: its marks, what its answers wear, how it draws, and its pairs against enemies.</summary>
        private static void ReadRules(Dictionary<string, object> map, ElementKit kit, string name,
                                      Dictionary<StatusKind, StatusDefinition> statuses)
        {
            if (map.ContainsKey("Mark"))
            {
                string mark = Text(map, "Mark", name);
                if (!Enum.TryParse(mark, false, out StatusKind kind) || !statuses.TryGetValue(kind, out kit.Mark))
                    throw new FormatException($"Casting: {name} names an unknown 'Mark' '{mark}'.");
            }
            if (map.ContainsKey("MarksFrom"))
                foreach (object raw in ListOf(map, "MarksFrom"))
                {
                    if (!(raw is string text) || !Enum.TryParse(text, false, out MarkSource source) || !Enum.IsDefined(typeof(MarkSource), source))
                        throw new FormatException($"Casting: {name} has an unknown entry in 'MarksFrom'.");
                    kit.MarksFrom.Add(source);
                }
            Require(kit.MarksFrom.Count == 0 || kit.Mark != null, name, "a 'Mark' when it has 'MarksFrom'");

            if (map.ContainsKey("ParryWear"))        kit.ParryWear        = Number(map, "ParryWear", name);
            if (map.ContainsKey("PerfectGuardWear")) kit.PerfectGuardWear = Number(map, "PerfectGuardWear", name);
            if (map.ContainsKey("EvadeWear"))        kit.EvadeWear        = Number(map, "EvadeWear", name);
            kit.LateEvadeSeconds = Number(map, "LateEvadeSeconds", name, 0f);
            kit.LateEvadeWear    = Number(map, "LateEvadeWear", name, 0f);

            if (map.TryGetValue("Draw", out object rawDraw))
            {
                Dictionary<string, object> draw = Map(rawDraw, $"{name} Draw");
                var steps = new List<float>();
                foreach (object step in ListOf(draw, "Steps")) steps.Add(Convert.ToSingle(step, System.Globalization.CultureInfo.InvariantCulture));
                kit.Draw = new DrawDefinition
                {
                    StartSeconds    = Number(draw, "StartSeconds", name, GameConfig.ChannelStartSeconds),
                    StepSeconds     = Number(draw, "StepSeconds", name, GameConfig.ChannelStepSeconds),
                    HoldsThroughHit = Number(draw, "HoldsThroughHit", name, 0f),
                    Steps           = steps.ToArray(),
                };
                Require(steps.Count > 0 && steps.TrueForAll(s => s > 0f) && kit.Draw.StepSeconds > 0f && kit.Draw.StartSeconds >= 0f,
                        $"{name} Draw", "'Steps' above 0 and a 'StepSeconds' above 0");
            }

            if (map.TryGetValue("Temper", out object rawTemper))
            {
                string where = $"{name} Temper";
                Dictionary<string, object> temper = Map(rawTemper, where);
                var stages = new List<string>();
                foreach (object stage in ListOf(temper, "Stages")) stages.Add(stage as string ?? "");
                var up = new List<MarkSource>();
                foreach (object raw in ListOf(temper, "UpOn"))
                {
                    if (!(raw is string text) || !Enum.TryParse(text, false, out MarkSource source) || !Enum.IsDefined(typeof(MarkSource), source))
                        throw new FormatException($"Casting: {where} has an unknown entry in 'UpOn'.");
                    up.Add(source);
                }
                kit.Temper = new TemperDefinition
                {
                    Name        = Text(temper, "Name", where),
                    Stages      = stages.ToArray(),
                    UpOn        = up.ToArray(),
                    CoolSeconds = Number(temper, "CoolSeconds", where, 0f),
                    TopSeconds  = Number(temper, "TopSeconds", where, 0f),
                    PourScale   = Scales(temper, "PourScale", where, stages.Count),
                    GuardScale  = Scales(temper, "GuardScale", where, stages.Count),
                };
                Require(stages.Count >= 2 && !stages.Contains(""), where, "at least two named 'Stages'");
                Require(kit.Temper.CoolSeconds >= 0f && kit.Temper.TopSeconds >= 0f, where, "times of at least 0");
            }

            if (map.ContainsKey("Against"))
                foreach (object raw in ListOf(map, "Against"))
                {
                    Dictionary<string, object> against = Map(raw, $"{name} Against");
                    kit.Against.Add(new AgainstDefinition
                    {
                        Enemy           = Text(against, "Enemy", name),
                        EmpowerCasts    = (int)Number(against, "EmpowerCasts", name, 0f),
                        MarkEffectScale = Number(against, "MarkEffectScale", name, 1f),
                        GuardedPourMend = Number(against, "GuardedPourMend", name, 0f),
                    });
                }
        }

        /// <summary>One number for each stage of a temper, or none.</summary>
        private static float[] Scales(Dictionary<string, object> map, string key, string where, int stages)
        {
            if (!map.ContainsKey(key)) return Array.Empty<float>();
            var values = new List<float>();
            foreach (object raw in ListOf(map, key)) values.Add(Convert.ToSingle(raw, System.Globalization.CultureInfo.InvariantCulture));
            Require(values.Count == stages && values.TrueForAll(v => v >= 0f), where, $"one '{key}' of at least 0 for each stage");
            return values.ToArray();
        }

        private static StatusDefinition ReadStatus(Dictionary<string, object> map)
        {
            string name = Text(map, "Kind", "a status");
            if (!Enum.TryParse(name, false, out StatusKind kind) || !Enum.IsDefined(typeof(StatusKind), kind))
                throw new FormatException($"Casting: unknown status '{name}'.");
            var status = new StatusDefinition
            {
                Kind            = kind,
                MaxStacks       = (int)Number(map, "MaxStacks", name, 1f),
                Seconds         = Number(map, "Seconds", name),
                TickSeconds     = Number(map, "TickSeconds", name, 0f),
                Damage          = Number(map, "Damage", name, 0f),
                GuardRecoverCut = Number(map, "GuardRecoverCut", name, 0f),
                WindupSlow      = Number(map, "WindupSlow", name, 0f),
                StaggerAt       = (int)Number(map, "StaggerAt", name, 0f),
                FinisherDamage  = Number(map, "FinisherDamage", name, 0f),
                FinisherHeal    = Number(map, "FinisherHeal", name, 0f),
            };
            Require(status.MaxStacks >= 1 && status.Seconds > 0f, $"status {name}", "'MaxStacks' at least 1 and 'Seconds' above 0");
            Require(status.Damage <= 0f || status.TickSeconds > 0f, $"status {name}", "'TickSeconds' above 0 when it has 'Damage'");
            Require(status.StaggerAt <= status.MaxStacks, $"status {name}", "'StaggerAt' within 'MaxStacks'");
            return status;
        }

        private static ShapeDefinition ReadShape(Dictionary<string, object> kit, string key, CastShape shape, string owner,
                                                 Dictionary<StatusKind, StatusDefinition> statuses)
        {
            string where = $"{owner} {key}";
            if (!kit.TryGetValue(key, out object raw)) throw new FormatException($"Casting: {owner} has no '{key}'.");
            Dictionary<string, object> map = Map(raw, where);
            var definition = new ShapeDefinition
            {
                Shape      = shape,
                Gather     = Number(map, "Gather", where),
                Release    = Number(map, "Release", where),
                FlightNear = Number(map, "FlightNear", where),
                FlightFar  = Number(map, "FlightFar", where),
                Recover    = Number(map, "Recover", where),
                Cost       = Number(map, "Cost", where, 0f),
                Damage     = Number(map, "Damage", where, 0f),
                PerMark    = Number(map, "PerMark", where, 0f),
                Wear       = Number(map, "Wear", where, 0f),
                RowAt      = (int)Number(map, "RowAt", where, 0f),
                RowBonus   = Number(map, "RowBonus", where, 0f),
                Count      = (int)Number(map, "Count", where, 1f),
                Interval   = Number(map, "Interval", where, 0f),
                Stacks     = (int)Number(map, "Stacks", where, 0f),
                Spends     = map.TryGetValue("Spends", out object spends) && spends is bool b && b,
                Status     = StatusOf(map, where, statuses),
            };
            Require(definition.Gather >= 0f && definition.Release >= 0f && definition.Recover >= 0f, where, "times of at least 0");
            Require(definition.FlightNear >= 0f && definition.FlightFar >= definition.FlightNear, where,
                    "'FlightFar' at least 'FlightNear' at least 0");
            Require(definition.Cost >= 0f && definition.Damage >= 0f && definition.Wear >= 0f && definition.Count >= 1, where,
                    "'Cost', 'Damage' and 'Wear' of at least 0 and 'Count' of at least 1");
            Require(definition.Status == null || definition.Stacks >= 1, where, "'Stacks' of at least 1 with a 'Status'");
            return definition;
        }

        private static WeaponDefinition ReadWeapon(Dictionary<string, object> kit, string owner,
                                                   Dictionary<StatusKind, StatusDefinition> statuses)
        {
            string where = $"{owner} Weapon";
            if (!kit.TryGetValue("Weapon", out object raw)) throw new FormatException($"Casting: {owner} has no 'Weapon'.");
            Dictionary<string, object> map = Map(raw, where);
            var weapon = new WeaponDefinition
            {
                Name       = Text(map, "Name", where),
                Cost       = Number(map, "Cost", where),
                Gather     = Number(map, "Gather", where),
                CutDamage  = Number(map, "CutDamage", where, 1f),
                CutWear    = Number(map, "CutWear", where, 0f),
                CutRecover = Number(map, "CutRecover", where, 1f),
                Reach      = Number(map, "Reach", where, 0f),
                Deflect    = Number(map, "Deflect", where, 1f),
                Shatter    = Number(map, "Shatter", where, 0f),
                ShatterPerMark = Number(map, "ShatterPerMark", where, 0f),
                Uses       = (int)Number(map, "Uses", where, GameConfig.WeaponUses),
                Stacks     = (int)Number(map, "Stacks", where, 0f),
                Status     = StatusOf(map, where, statuses),
            };
            Require(weapon.Uses >= 1, where, "'Uses' of at least 1");
            Require(weapon.Cost > 0f, where, "'Cost' above 0: a weapon is paid for in energy");
            Require(weapon.Gather >= 0f && weapon.Reach >= 0f && weapon.CutRecover > 0f && weapon.Shatter >= 0f, where, "times of at least 0");
            return weapon;
        }

        private static WardDefinition ReadWard(Dictionary<string, object> kit, string owner)
        {
            string where = $"{owner} Ward";
            if (!kit.TryGetValue("Ward", out object raw)) throw new FormatException($"Casting: {owner} has no 'Ward'.");
            Dictionary<string, object> map = Map(raw, where);
            var ward = new WardDefinition
            {
                Drain         = Number(map, "Drain", where),
                Reduction     = Number(map, "Reduction", where),
                BothReduction = Number(map, "BothReduction", where),
                StopsHeavy    = map.TryGetValue("StopsHeavy", out object heavy) && heavy is bool b && b,
            };
            Require(ward.Drain > 0f, where, "'Drain' above 0: a ward is paid for while it is up");
            Require(ward.Reduction > 0f && ward.Reduction <= ward.BothReduction && ward.BothReduction <= 1f, where,
                    "'Reduction' above 0 and at most 'BothReduction', which is at most 1");
            return ward;
        }

        private static StatusKind? StatusOf(Dictionary<string, object> map, string where,
                                            Dictionary<StatusKind, StatusDefinition> statuses)
        {
            if (!map.TryGetValue("Status", out object raw)) return null;
            if (raw is not string name || !Enum.TryParse(name, false, out StatusKind kind) || !statuses.ContainsKey(kind))
                throw new FormatException($"Casting: {where} names a status that 'Statuses' does not define.");
            return kind;
        }

        private static void Require(bool ok, string where, string what)
        {
            if (!ok) throw new FormatException($"Casting: {where} needs {what}.");
        }

        private static List<object> ListOf(Dictionary<string, object> map, string key)
            => map.TryGetValue(key, out object value) && value is List<object> list ? list : new List<object>();

        private static Dictionary<string, object> Map(object raw, string what)
            => raw as Dictionary<string, object> ?? throw new FormatException($"Casting: {what} is not an object.");

        private static string Text(Dictionary<string, object> map, string key, string owner)
            => map.TryGetValue(key, out object value) && value is string text && text.Length > 0
                ? text
                : throw new FormatException($"Casting: missing text '{key}' in {owner}.");

        private static float Number(Dictionary<string, object> map, string key, string owner, float? fallback = null)
        {
            if (!map.TryGetValue(key, out object value))
                return fallback ?? throw new FormatException($"Casting: missing number '{key}' in {owner}.");
            return value is double number ? (float)number
                : throw new FormatException($"Casting: '{key}' in {owner} must be a number.");
        }
    }
}
