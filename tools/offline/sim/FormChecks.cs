// The checks of COMBAT_MODEL.md section 9 ("What the simulator checks"), for every form.
// A rating is set directly, so the form's matchup never enters: what is measured is the passive
// and the changed spell alone. Prints every number and exits with 1 if a check fails.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Run;

public static partial class Sim
{
    private const double FormMiss = 0.2;             // the reference player's
    private const int    EvenRating = GameConfig.RatingEven, HardRating = 7;
    private const double OneInputMaxWins = 5, ReferenceMaxGain = 5, OwnMaxGain = 15;   // percentage points
    private const double Noise = 2;                  // about one standard error of a difference at the default fights
    private const float  OneInputSeconds = 180f;     // a longer fight counts as a loss
    private const double ParryOnlyMaxWins = 10;      // fought to the end, some take several minutes
    private const float  ParryOnlySeconds = 900f;    // long enough that nearly every such fight is decided

    private static Bot FormBot(string name, Defence defence, Offence offence, Func<DuelEngine, int, bool> mayCast = null)
        => new() { Name = name, Defence = defence, Offence = offence, CastsSpells = mayCast != null, MayCast = mayCast, Miss = FormMiss };

    private static bool IsLow(DuelEngine engine) => engine.PlayerHp / engine.PlayerMaxHp < GameConfig.SacrificeHpThreshold;

    /// <summary>
    /// The way each form wants to fight. A bot that casts saves its energy for the spell its form
    /// changes, so the spell is measured and not crowded out by a cheaper one.
    /// </summary>
    private static readonly Dictionary<string, Bot> OwnBots = new()
    {
        ["inferno"]         = FormBot("slash, Fire Surge",    Defence.Dodge,        Offence.Slash,    (e, slot) => slot == 0),
        ["phoenix_flame"]   = FormBot("slash, Kindle if low", Defence.Dodge,        Offence.Slash,    (e, slot) => slot == 1 && IsLow(e) && e.EmpoweredSlashesLeft == 0),
        ["plasma"]          = FormBot("patterns, Backdraft",  Defence.Dodge,        Offence.Patterns, (e, slot) => slot == 2 && e.ReflectHitsLeft == 0),
        ["abyssal_current"] = FormBot("slash, Undertow",      Defence.Dodge,        Offence.Slash,    (e, slot) => slot == 2 && !e.Front.IsOpen),
        ["tidal_wrath"]     = FormBot("patterns, full bar",   Defence.Dodge,        Offence.Patterns),
        ["mirror_surface"]  = FormBot("perfect block",        Defence.PerfectBlock, Offence.Slash),
        ["bedrock"]         = FormBot("block, Stoneskin",     Defence.Block,        Offence.Slash,    (e, slot) => slot == 1 && e.ShieldHitsLeft == 0),
        ["verdant_growth"]  = FormBot("slash, Faultline",     Defence.Dodge,        Offence.Slash,    (e, slot) => slot == 2 && !e.NextOpeningExtended && !e.Front.IsOpen),
        ["seismic"]         = FormBot("heavy, then slash",    Defence.Dodge,        Offence.Heavy),
        ["galeform"]        = FormBot("dodge, Wind Dash",     Defence.Dodge,        Offence.Slash,    (e, slot) => slot == 0 && !e.CanDodge),
        ["tempest"]         = FormBot("parry",                Defence.Parry,        Offence.Slash),
        ["whisper"]         = FormBot("patterns",             Defence.Dodge,        Offence.Patterns),
    };

    /// <summary>Playing against the form must gain nothing over an unevolved character.</summary>
    private static readonly Dictionary<string, Bot> AgainstBots = new()
    {
        ["galeform"] = FormBot("block", Defence.Block, Offence.Slash),
        ["tempest"]  = FormBot("dodge", Defence.Dodge, Offence.Slash),
        ["bedrock"]  = FormBot("dodge, Stoneskin", Defence.Dodge, Offence.Slash, (e, slot) => slot == 1 && e.ShieldHitsLeft == 0),
    };

    /// <summary>
    /// Parries only: the answer that also hits back, so a form is also held to not making it much
    /// better at a hard rating.
    /// </summary>
    private static readonly Bot ParryOnly =
        new() { Name = "parry", Defence = Defence.Parry, Offence = Offence.Nothing, Miss = FormMiss, NeverDodges = true };

    /// <summary>One input all fight long. None may be enough on its own.</summary>
    private static readonly Bot[] OneInputBots =
    {
        new() { Name = "tap",        Defence = Defence.None,         Offence = Offence.Mash,             Miss = 1 },
        new() { Name = "heavy",      Defence = Defence.None,         Offence = Offence.HeavyOnly,        Miss = 1 },
        new() { Name = "block+dmg",  Defence = Defence.Block,        Offence = Offence.DamageSpellsOnly, Miss = 0, NeverDodges = true },
        new() { Name = "block+any",  Defence = Defence.Block,        Offence = Offence.AnySpellOnly,     Miss = 0, NeverDodges = true },
        new() { Name = "perfect",    Defence = Defence.PerfectBlock, Offence = Offence.Nothing,          Miss = FormMiss, NeverDodges = true },
        new() { Name = "dodge",      Defence = Defence.Dodge,        Offence = Offence.Nothing,          Miss = 0, NeverGuards = true },
        ParryOnly,
    };

    private static double WinRate(Tally tally) => 100.0 * tally.Wins / tally.Fights;
    private static double HealthLost(Tally tally) => tally.Wins == 0 ? 100 : 100 * tally.HpLostInWins / tally.Wins;

    private static int CheckForms(EnemyRoster roster, SpellBook spells, int fights, string only)
    {
        EnemyDefinition wolf = roster.Get(RunPath.WolfId);
        var failures = new List<string>();
        var forms = FormLibrary.AllIds.Where(f => only.Length == 0 || f == only).ToArray();
        Element ElementOf(string form) => FormLibrary.TryGet(form, out FormLibrary.Form f) ? f.Element : Element.None;

        // Cells are independent, so they are fought side by side.
        Tally[] Fight(IEnumerable<Func<Tally>> cells) => cells.AsParallel().AsOrdered().Select(cell => cell()).ToArray();
        Func<Tally> Cell(Element element, string form, int rating, Bot bot, float maxSeconds = MaxFightSeconds)
            => () => FightMany(wolf, rating, bot, spells, element, fights, form: form, maxSeconds: maxSeconds);

        Console.WriteLine($"Every form against one Ash Wolf at a set rating, level {CalibrationLevel}, {fights} fights per cell, no ultimate.");
        Console.WriteLine($"Gains are over an unevolved character of the same element and bot. Limits: reference +{ReferenceMaxGain}, own way +{OwnMaxGain} points at rating {HardRating}.\n");
        Console.WriteLine($"{"form",-16} {"bot",-20} {"r4 win",7} {"(gain)",7} {"r4 lost",8} {"(gain)",7} {"r7 win",7} {"(gain)",7} {"r7 lost",7}");
        foreach (string form in forms)
        {
            Element element = ElementOf(form);
            var bots = new List<(Bot Bot, double Limit)> { (Reference(FormMiss), ReferenceMaxGain), (OwnBots[form], OwnMaxGain) };
            if (AgainstBots.TryGetValue(form, out Bot against)) bots.Add((against, 0));

            double referenceHard = 0;
            for (int i = 0; i < bots.Count; i++)
            {
                (Bot bot, double limit) = bots[i];
                Tally[] t = Fight(new[]
                {
                    Cell(element, form, EvenRating, bot), Cell(element, "", EvenRating, bot),
                    Cell(element, form, HardRating, bot), Cell(element, "", HardRating, bot),
                });
                double gain = WinRate(t[2]) - WinRate(t[3]);
                if (i == 0) referenceHard = WinRate(t[2]);
                string verdict = "";
                if (gain > limit + Noise) verdict = $"over +{limit}";
                else if (i == 1 && WinRate(t[2]) < referenceHard - Noise) verdict = "own way is no better than the reference";
                if (verdict.Length > 0) failures.Add($"{form}, {bot.Name}: {verdict}");

                string kind = i == 0 ? "reference" : i == 1 ? bot.Name : "against: " + bot.Name;
                Console.WriteLine($"{(i == 0 ? form : ""),-16} {kind,-20} {WinRate(t[0]),6:F0}% {WinRate(t[0]) - WinRate(t[1]),7:+0;-0;0} "
                                + $"{HealthLost(t[0]),7:F0}% {HealthLost(t[0]) - HealthLost(t[1]),7:+0;-0;0} "
                                + $"{WinRate(t[2]),6:F1}% {gain,7:+0.0;-0.0;0} {HealthLost(t[2]) - HealthLost(t[3]),7:+0;-0;0}  {verdict}");
            }
        }

        Console.WriteLine($"\nOne input only at rating {EvenRating}, ultimate included, win % (limit {OneInputMaxWins}%; over {OneInputSeconds:F0} s is a loss):");
        Console.WriteLine($"{"",-16} " + string.Join(" ", OneInputBots.Select(b => $"{b.Name,9}")));
        var rows = new[] { Element.Fire, Element.Water, Element.Earth, Element.Air }.Select(e => (Form: "", Element: e))
                   .Concat(forms.Select(f => (Form: f, Element: ElementOf(f)))).ToArray();
        foreach ((string form, Element element) in rows)
        {
            string who = form.Length > 0 ? form : element + ", none";
            Tally[] t = Fight(OneInputBots.Select(bot => (Func<Tally>)(() =>
                FightMany(wolf, EvenRating, bot, spells, element, fights, form: form, withUltimate: true, maxSeconds: OneInputSeconds))));
            Console.WriteLine($"{who,-16} " + string.Join(" ", t.Select(x => $"{WinRate(x),8:F0}%")));
            for (int i = 0; i < t.Length; i++)
                if (WinRate(t[i]) > OneInputMaxWins) failures.Add($"{who}: {OneInputBots[i].Name} only wins {WinRate(t[i]):F0}%");
        }

        Console.WriteLine($"\nParries only, up to {ParryOnlySeconds:F0} s, win % (gain over unevolved; limit +{OwnMaxGain} at rating {HardRating}):");
        foreach (string form in forms)
        {
            Element element = ElementOf(form);
            Tally[] t = Fight(new[]
            {
                Cell(element, form, EvenRating, ParryOnly, ParryOnlySeconds), Cell(element, "", EvenRating, ParryOnly, ParryOnlySeconds),
                Cell(element, form, HardRating, ParryOnly, ParryOnlySeconds), Cell(element, "", HardRating, ParryOnly, ParryOnlySeconds),
            });
            double gain = WinRate(t[2]) - WinRate(t[3]);
            Console.WriteLine($"{form,-16} r4 {WinRate(t[0]),3:F0}% {WinRate(t[0]) - WinRate(t[1]),4:+0;-0;0}   r7 {WinRate(t[2]),3:F0}% {gain,4:+0;-0;0}");
            if (WinRate(t[0]) > ParryOnlyMaxWins + Noise) failures.Add($"{form}: parries only win {WinRate(t[0]):F0}% at rating {EvenRating}");
            if (gain > OwnMaxGain + Noise) failures.Add($"{form}: parries only gain {gain:F0} points at rating {HardRating}");
        }

        if (forms.Contains("phoenix_flame")) KindleLoop(wolf, spells, fights);

        Console.WriteLine(failures.Count == 0 ? "\nAll checks hold." : "\nFailed:\n  " + string.Join("\n  ", failures));
        return failures.Count == 0 ? 0 : 1;
    }

    /// <summary>Phoenix Flame: what Kindle costs in health against what the passive gives back, per fight.</summary>
    private static void KindleLoop(EnemyDefinition wolf, SpellBook spells, int fights)
    {
        const string form = "phoenix_flame";
        Bot bot = OwnBots[form];
        Console.WriteLine("\nPhoenix Flame, health per fight as a share of the maximum:");
        foreach (int rating in new[] { EvenRating, HardRating })
        {
            double paid = 0, healed = 0;
            FightMany(wolf, rating, bot, spells, Element.Fire, fights, form: form, watch: engine =>
            {
                engine.OnEvent += e =>
                {
                    // The cost is taken before the event, and never leaves less than the survival health.
                    if (e.Type == DuelEventType.PlayerHealed) healed += e.Amount / engine.PlayerMaxHp;
                    else if (e.Type == DuelEventType.SpellCast && engine.SpellAt(e.Detail) is SpellDefinition spell)
                        paid += spell.HealthCost;
                };
            });
            Console.WriteLine($"  rating {rating}: Kindle costs up to {paid / fights:P0}, the passive heals {healed / fights:P0}");
        }
    }
}
