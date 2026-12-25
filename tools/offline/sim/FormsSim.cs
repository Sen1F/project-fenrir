// Which play style reaches which form (the evidence behind EvolutionSignatures.json).
//   forms [seeds] [miss]    form reached per element and style, at which shrine, with give-ups and mean deaths per fight
//   traits [seeds] [miss]   CSV of the hidden traits at both shrines with no form ever given, for sizing thresholds
// Styles differ in how they fight and in what they choose at the forks; both feed the traits.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Evolution;
using Fenrir.Run;
using Fenrir.Traits;

public enum Fork { Peaceful, Fight, Random }

/// <summary>One way to play a run. The stag stage is the only fork with two peaceful answers.</summary>
public sealed class PlayStyle
{
    public string Name = "";
    public string About = "";
    public Bot    Bot = new();
    public Fork   Pack, Night, Hidden;      // Peaceful: the tree, waiting for dawn, the hidden path
    public string Stag = "spare";           // spare, hunt, camp or random
    public bool   Reads = true;
}

public static class FormsSim
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly Element[] Elements = { Element.Fire, Element.Water, Element.Earth, Element.Air };
    private static readonly TraitKey[] Keys = (TraitKey[])Enum.GetValues(typeof(TraitKey));
    private const string FirstShrine = "shrine_ashwood";
    private const int    GiveUpAfter = 40;
    private const int    CarefulAfter = 2;   // deaths in one fight before a player starts paying attention

    private static PlayStyle[] Styles() => new[]
    {
        new PlayStyle { Name = "Berserker", About = "breaks guards, blocks only half the time, never dodges, takes every fight",
            Bot = new Bot { Defence = Defence.Block, Offence = Offence.Heavy, CastsSpells = true },
            Pack = Fork.Fight, Night = Fork.Fight, Hidden = Fork.Fight, Stag = "hunt", Reads = false },
        new PlayStyle { Name = "Brawler", About = "breaks guards, parries, takes every fight",
            Bot = new Bot { Defence = Defence.Parry, Offence = Offence.Heavy, CastsSpells = true },
            Pack = Fork.Fight, Night = Fork.Fight, Hidden = Fork.Fight, Stag = "hunt", Reads = false },
        new PlayStyle { Name = "Hunter", About = "dodges and slashes, takes every fight",
            Bot = new Bot { Defence = Defence.Dodge, Offence = Offence.Patterns, CastsSpells = true },
            Pack = Fork.Fight, Night = Fork.Fight, Hidden = Fork.Fight, Stag = "hunt", Reads = false },
        new PlayStyle { Name = "Firebrand", About = "parries, breaks guards, reads everything, goes by night",
            Bot = new Bot { Defence = Defence.Parry, Offence = Offence.Heavy, CastsSpells = true },
            Pack = Fork.Peaceful, Night = Fork.Fight, Hidden = Fork.Peaceful, Stag = "camp" },
        new PlayStyle { Name = "Scholar", About = "parries, saves energy, reads everything",
            Bot = new Bot { Defence = Defence.Parry, Offence = Offence.Patterns, CastsSpells = true, SpellsOnlyWhenFull = true },
            Pack = Fork.Peaceful, Night = Fork.Peaceful, Hidden = Fork.Peaceful, Stag = "camp" },
        new PlayStyle { Name = "Patient", About = "perfect blocks, saves energy, spares, rests",
            Bot = new Bot { Defence = Defence.PerfectBlock, Offence = Offence.Slash, CastsSpells = true, SpellsOnlyWhenFull = true },
            Pack = Fork.Peaceful, Night = Fork.Peaceful, Hidden = Fork.Fight, Stag = "spare" },
        new PlayStyle { Name = "Guardian", About = "blocks, takes the packs, spares, rests",
            Bot = new Bot { Defence = Defence.Block, Offence = Offence.Slash, CastsSpells = true },
            Pack = Fork.Fight, Night = Fork.Peaceful, Hidden = Fork.Fight, Stag = "spare", Reads = false },
        new PlayStyle { Name = "Keeper", About = "blocks, reads the tree and the camp, rests",
            Bot = new Bot { Defence = Defence.Block, Offence = Offence.Slash, CastsSpells = true },
            Pack = Fork.Peaceful, Night = Fork.Peaceful, Hidden = Fork.Fight, Stag = "camp" },
        new PlayStyle { Name = "Martyr", About = "blocks, spares, hidden path, goes by night",
            Bot = new Bot { Defence = Defence.Block, Offence = Offence.Slash },
            Pack = Fork.Peaceful, Night = Fork.Fight, Hidden = Fork.Peaceful, Stag = "spare" },
        new PlayStyle { Name = "Explorer", About = "dodges, reads, hidden path, goes by night",
            Bot = new Bot { Defence = Defence.Dodge, Offence = Offence.Slash, CastsSpells = true },
            Pack = Fork.Peaceful, Night = Fork.Fight, Hidden = Fork.Peaceful, Stag = "camp" },
        new PlayStyle { Name = "Pilgrim", About = "dodges, avoids every fight that can be avoided",
            Bot = new Bot { Defence = Defence.Dodge, Offence = Offence.Slash, CastsSpells = true },
            Pack = Fork.Peaceful, Night = Fork.Peaceful, Hidden = Fork.Peaceful, Stag = "spare" },
        new PlayStyle { Name = "Drifter", About = "a bit of every defence, a coin toss at every fork",
            Bot = new Bot { Defence = Defence.Mixed, Offence = Offence.Slash, CastsSpells = true },
            Pack = Fork.Random, Night = Fork.Random, Hidden = Fork.Random, Stag = "random" },
    };

    private sealed class Outcome
    {
        public string Form = "", Shrine = "", StuckAt = "";
        public int    Deaths;
        public bool   GaveUp;
        public float  EvolvedFights, Fights;
        public readonly List<float[]> AtShrine = new();
        public readonly Dictionary<string, int> DeathsAt = new();   // by node
    }

    // ── Reports ───────────────────────────────────────────────────────────────

    public static void Forms(EnemyRoster roster, SpellBook spells, TraitWeightsConfig weights,
                             EvolutionSignaturesConfig signatures, int seeds, double miss)
    {
        Console.WriteLine($"{seeds} runs per cell, bots miss {miss.ToString("P0", Inv)} of reactions. Share of runs per form; [n%] = given at the first shrine.");
        foreach (Element element in Elements)
        {
            Console.WriteLine($"\n=== {element} ===");
            var styleShares = new Dictionary<string, double>();
            foreach (PlayStyle style in Styles())
            {
                List<Outcome> runs = Many(style, element, roster, spells, weights, signatures, seeds, miss);
                var forms = runs.GroupBy(r => r.Form).OrderByDescending(g => g.Count()).ToList();
                foreach (var g in forms)
                    styleShares[g.Key] = styleShares.GetValueOrDefault(g.Key) + g.Count() / (double)seeds;

                Console.WriteLine($"{style.Name,-10} deaths {runs.Average(r => r.Deaths),5:F1}  gave up {Percent(runs.Count(r => r.GaveUp), seeds),4}  "
                    + $"fights evolved {Percent(runs.Sum(r => r.EvolvedFights), runs.Sum(r => r.Fights)),4}   "
                    + string.Join(", ", forms.Select(g => $"{Name(g.Key)} {Percent(g.Count(), seeds)}"
                        + (g.Key.Length > 0 ? $" [{Percent(g.Count(r => r.Shrine == FirstShrine), g.Count())}]" : "")))
                    + string.Concat(runs.Where(r => r.GaveUp).GroupBy(r => r.StuckAt).Select(g => $"  !{g.Key} {g.Count()}"))
                    + "   | " + string.Join(", ", runs.SelectMany(r => r.DeathsAt).GroupBy(d => d.Key)
                        .Select(g => (Node: g.Key, Mean: g.Sum(d => d.Value) / (double)seeds))
                        .Where(d => d.Mean >= 0.05).OrderByDescending(d => d.Mean)
                        .Select(d => $"{d.Node} {d.Mean.ToString("F1", Inv)}")));
            }
            int styles = Styles().Length;
            Console.WriteLine("  all styles: " + string.Join(", ", styleShares.OrderByDescending(s => s.Value)
                .Select(s => $"{Name(s.Key)} {Percent(s.Value, styles)}")));
        }
    }

    public static void Traits(EnemyRoster roster, SpellBook spells, TraitWeightsConfig weights, int seeds, double miss)
    {
        // No signatures: both shrines stay silent, so the values are the ones any threshold would be tested on.
        var none = new EvolutionSignaturesConfig();
        Console.WriteLine("element,style,seed,shrine," + string.Join(",", Keys));
        foreach (Element element in Elements)
            foreach (PlayStyle style in Styles())
            {
                List<Outcome> runs = Many(style, element, roster, spells, weights, none, seeds, miss);
                for (int i = 0; i < runs.Count; i++)
                    for (int s = 0; s < runs[i].AtShrine.Count; s++)
                        Console.WriteLine($"{element},{style.Name},{i},{s + 1}," + string.Join(",", runs[i].AtShrine[s].Select(v => v.ToString("F2", Inv))));
            }
    }

    private static string Name(string form) => form.Length == 0 ? "unevolved" : FormLibrary.NameOf(form);
    private static string Percent(double part, double whole) => whole <= 0 ? "-" : $"{100.0 * part / whole:F0}%";

    // ── Runs ──────────────────────────────────────────────────────────────────

    private static List<Outcome> Many(PlayStyle style, Element element, EnemyRoster roster, SpellBook spells,
                                      TraitWeightsConfig weights, EvolutionSignaturesConfig signatures, int seeds, double miss)
    {
        // The Berserker's guard is half-hearted at any skill.
        Bot bot = style.Bot.With(style.Name == "Berserker" ? Math.Max(0.5, miss) : miss);
        var runs = new List<Outcome>();
        for (int i = 0; i < seeds; i++) runs.Add(Play(style, bot, element, roster, spells, weights, signatures, 5000 + i * 101));
        return runs;
    }

    private static Outcome Play(PlayStyle style, Bot bot, Element element, EnemyRoster roster, SpellBook spells,
                                TraitWeightsConfig weights, EvolutionSignaturesConfig signatures, int seed)
    {
        var save = new MemorySave();
        save.Current.Character.CurrentElement = element;
        var accumulator = new TraitAccumulator(save.Current.Character.Traits, weights, new EvolutionChecker(signatures));
        var run = new RunController(save, accumulator, roster, accumulator.Process, spells: spells);
        run.StartNewRun(seed);

        var rng = new Random(seed);
        var outcome = new Outcome();
        while (!run.IsComplete && !outcome.GaveUp)
        {
            RunNode node = run.Choose(Pick(run.CurrentStage, style, rng, out bool hunt));
            switch (node.Kind)
            {
                case NodeKind.Lore:     run.ResolveLore(style.Reads); break;
                case NodeKind.Waystone: run.Rest(); break;
                case NodeKind.Creature when !hunt: run.SpareCreature(); break;
                case NodeKind.Shrine:
                    outcome.AtShrine.Add(Keys.Select(k => accumulator.Profile.Get(k)).ToArray());
                    ShrineResult result = run.ResolveShrine();
                    if (result.Outcome == ShrineOutcome.Evolved) outcome.Shrine = node.Id;
                    break;
                default:
                    Fight(run, node, bot, rng, outcome);
                    break;
            }
        }
        outcome.Form = save.Current.Character.CurrentEvolution ?? "";
        return outcome;
    }

    private static int Pick(RunStage stage, PlayStyle style, Random rng, out bool hunt)
    {
        hunt = false;
        if (!stage.IsFork) return 0;

        int stag = Array.FindIndex(stage.Options, n => n.Kind == NodeKind.Creature);
        if (stag >= 0)
        {
            string choice = style.Stag == "random" ? new[] { "spare", "hunt", "camp" }[rng.Next(3)] : style.Stag;
            hunt = choice == "hunt";
            return choice == "camp" ? 1 - stag : stag;
        }

        int fight = Array.FindIndex(stage.Options, n => n.Kind == NodeKind.Fight);
        Fork wish = stage.Options[fight].Id == "threshold_pack" ? style.Pack
                  : stage.Options[fight].IsNight                ? style.Night : style.Hidden;
        bool takeFight = wish == Fork.Fight || (wish == Fork.Random && rng.Next(2) == 0);
        return takeFight ? fight : 1 - fight;
    }

    private static void Fight(RunController run, RunNode node, Bot bot, Random rng, Outcome outcome)
    {
        outcome.Fights++;
        if (run.HasEvolved) outcome.EvolvedFights++;
        for (int attempt = 0; attempt <= GiveUpAfter; attempt++)
        {
            var engine = new DuelEngine(run.BuildDuel(node), run.HoldDuelSignal);
            Sim.PlayDuel(engine, attempt >= CarefulAfter ? bot.With(bot.Miss / 2) : bot, rng);
            run.CompleteDuel(engine.Result);
            if (engine.Outcome == DuelOutcome.Won) return;
            outcome.Deaths++;
            outcome.DeathsAt[node.Id] = outcome.DeathsAt.GetValueOrDefault(node.Id) + 1;
        }
        outcome.GaveUp = true;
        outcome.StuckAt = node.Id;
    }
}
