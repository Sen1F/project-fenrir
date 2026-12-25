// Plays duels and whole runs with scripted bots.
//   run [miss]              whole runs per play style: run length, deaths, end-of-run traits, forms
//   forms, traits           which style reaches which form: FormsSim.cs
//   calibrate [fights] [miss]  one enemy at each rating 1-10, many times: win rate and health lost
//   forms [fights] [form]   the checks of COMBAT_MODEL.md section 9 for every form (FormChecks.cs)
// Bots read the screen as a person would: a delayed strike can bait them, and they miss a share of
// reactions. They still react on the exact frame, so real players will land short of these numbers.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Evolution;
using Fenrir.Run;
using Fenrir.Save;
using Fenrir.Traits;

public sealed class MemorySave : ISaveManager
{
    public SaveData Current { get; } = new SaveData();
    public bool IsDirty { get; private set; }
    public void MarkDirty() => IsDirty = true;
    public Task SaveAsync() => Task.CompletedTask;
    public Task<bool> LoadAsync() => Task.FromResult(false);
}

public enum Defence { Dodge, Block, PerfectBlock, Parry, Mixed, None }
public enum Offence { Slash, Patterns, Jab, Heavy, Mash, HeavyOnly, DamageSpellsOnly, AnySpellOnly, Nothing }

/// <summary>How a bot fights.</summary>
public sealed class Bot
{
    public string  Name = "";
    public Defence Defence = Defence.Dodge;
    public Offence Offence = Offence.Slash;
    /// <summary>Chance per strike that the bot does not react at all.</summary>
    public double  Miss = 0.2;
    /// <summary>Chance that a delayed strike makes the bot answer at the visible top of the wind-up.</summary>
    public double  Bait = 0.5;
    /// <summary>Seconds the bot takes to notice an opening.</summary>
    public float   Notice = 0.15f;
    public bool    CastsSpells;
    public bool    SpellsOnlyWhenFull;
    /// <summary>Answers an unblockable strike with its usual defence instead of switching to a dodge.</summary>
    public bool    NeverDodges;
    /// <summary>Takes the hit when a dodge is still cooling down, instead of raising the guard.</summary>
    public bool    NeverGuards;
    /// <summary>Which slots the bot casts, and when; null casts whatever it can afford.</summary>
    public Func<DuelEngine, int, bool> MayCast;

    public Bot With(double miss) { var copy = (Bot)MemberwiseClone(); copy.Miss = miss; return copy; }
}

/// <summary>Run choices, unchanged from the trait-sizing simulator.</summary>
public sealed class Style
{
    public string Name = "";
    public Bot Bot = new();
    public bool ReadsLore, SparesCreature, FightsPacks, GoesAtNight, TakesHiddenPath;
}

public static partial class Sim
{
    private const float Step = 1f / 60f;
    private const float MaxFightSeconds = 300f;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Bot Reference(double miss) => new() { Name = "reference", Defence = Defence.Dodge, Offence = Offence.Slash, Miss = miss };

    private static Bot[] Bots(double miss) => new[]
    {
        Reference(miss),
        new Bot { Name = "dodger",    Defence = Defence.Dodge,        Offence = Offence.Slash,    Miss = miss },
        new Bot { Name = "blocker",   Defence = Defence.Block,        Offence = Offence.Slash,    Miss = miss },
        new Bot { Name = "perfect",   Defence = Defence.PerfectBlock, Offence = Offence.Slash,    Miss = miss },
        new Bot { Name = "parrier",   Defence = Defence.Parry,        Offence = Offence.Slash,    Miss = miss },
        new Bot { Name = "mixed",     Defence = Defence.Mixed,        Offence = Offence.Patterns, Miss = miss },
        new Bot { Name = "heavy",     Defence = Defence.Dodge,        Offence = Offence.Heavy,    Miss = miss },
        new Bot { Name = "patterns",  Defence = Defence.Dodge,        Offence = Offence.Patterns, Miss = miss },
        new Bot { Name = "spells",    Defence = Defence.Dodge,        Offence = Offence.Slash,    Miss = miss, CastsSpells = true },
        new Bot { Name = "heavy-only", Defence = Defence.None,       Offence = Offence.HeavyOnly,        Miss = 1.0 },
        new Bot { Name = "turtle",    Defence = Defence.Block,        Offence = Offence.DamageSpellsOnly, Miss = 0.0, NeverDodges = true },
        new Bot { Name = "parry-only", Defence = Defence.Parry,       Offence = Offence.Nothing,  Miss = miss, NeverDodges = true },
        new Bot { Name = "tapper",    Defence = Defence.None,         Offence = Offence.Mash,     Miss = 1.0 },
    };

    public static int Main(string[] args)
    {
        string config = args[0];
        EnemyRoster roster = EnemyRoster.Parse(File.ReadAllText(Path.Combine(config, "EnemyDefinitions.json")));
        SpellBook spells = SpellBook.Parse(File.ReadAllText(Path.Combine(config, "Spells.json")));

        string mode = args.Length > 1 && !char.IsDigit(args[1][0]) ? args[1] : "run";
        int at = mode == "run" && (args.Length < 2 || char.IsDigit(args[1][0])) ? 1 : 2;
        string Arg(int i, string fallback) => args.Length > at + i ? args[at + i] : fallback;

        if (mode == "calibrate")
        {
            Calibrate(roster, spells, int.Parse(Arg(0, "300"), Inv), double.Parse(Arg(1, "0.2"), Inv));
            return 0;
        }

        if (mode == "flow")
        {
            Flow(roster, spells, int.Parse(Arg(0, "200"), Inv), double.Parse(Arg(1, "0.2"), Inv));
            return 0;
        }

        if (mode == "formfights") return CheckForms(roster, spells, int.Parse(Arg(0, "1000"), Inv), Arg(1, ""));

        TraitWeightsConfig weights = ConfigLoader.ParseTraitWeights(File.ReadAllText(Path.Combine(config, "TraitWeights.json")));
        EvolutionSignaturesConfig signatures = ConfigLoader.ParseEvolutionSignatures(File.ReadAllText(Path.Combine(config, "EvolutionSignatures.json")));
        if (mode == "forms")
        {
            FormsSim.Forms(roster, spells, weights, signatures, int.Parse(Arg(0, "60"), Inv), double.Parse(Arg(1, "0.2"), Inv));
            return 0;
        }
        if (mode == "traits")
        {
            FormsSim.Traits(roster, spells, weights, int.Parse(Arg(0, "60"), Inv), double.Parse(Arg(1, "0.2"), Inv));
            return 0;
        }
        if (mode == "reference")
        {
            ReferenceRuns(roster, spells, weights, signatures, int.Parse(Arg(0, "20"), Inv), double.Parse(Arg(1, "0.2"), Inv));
            return 0;
        }
        Runs(roster, spells, weights, signatures, double.Parse(Arg(0, "0.2"), Inv));
        return 0;
    }

    // ── Calibration ───────────────────────────────────────────────────────────

    private sealed class Tally
    {
        public int Fights, Wins;
        public double HpLostInWins, Seconds;
        public void Add(DuelEngine engine, float startHp)
        {
            Fights++;
            Seconds += engine.Time;
            if (engine.Outcome != DuelOutcome.Won) return;
            Wins++;
            HpLostInWins += (startHp - engine.PlayerHp) / engine.PlayerMaxHp;
        }
        public string Row => Wins == 0
            ? $"{100.0 * Wins / Fights,5:F0}%      -  {Seconds / Fights,5:F0}s"
            : $"{100.0 * Wins / Fights,5:F0}%  {100.0 * HpLostInWins / Wins,4:F0}%  {Seconds / Fights,5:F0}s";
    }

    private const int CalibrationLevel = 5;

    private static Tally FightMany(EnemyDefinition enemy, int rating, Bot bot, SpellBook spells, Element element,
                                   int fights, EnemyRank rank = EnemyRank.Standard, string form = "",
                                   bool withUltimate = false, float maxSeconds = MaxFightSeconds, Action<DuelEngine> watch = null)
    {
        var tally = new Tally();
        var rng = new Random(1000 + rating);
        for (int i = 0; i < fights; i++)
        {
            var setup = new DuelSetup
            {
                PlayerElement = element, PlayerLevel = CalibrationLevel, ScaleToBuild = true, Seed = 17 + i * 7919,
                PlayerMaxHp = PlayerBuild.MaxHp(CalibrationLevel), PlayerHp = PlayerBuild.MaxHp(CalibrationLevel),
                PlayerForm = form,
            };
            // The level is chosen so the rating, matchup included, is the one under test.
            int matchup = DifficultyScale.Matchup(enemy, element, setup.StrongAgainst, setup.WeakAgainst);
            int level = CalibrationLevel + rating - GameConfig.RatingEven - DifficultyScale.RankModifier(rank) - matchup;
            setup.AddEnemy(enemy, level, rank);
            setup.Spells.AddRange(spells.ForElement(element, form));
            if (withUltimate) setup.Ultimate = spells.UltimateFor(element);
            var engine = new DuelEngine(setup, null);
            watch?.Invoke(engine);
            if (engine.Enemies[0].Rating != rating)
                throw new InvalidOperationException($"{enemy.Id} at level {level} is a {engine.Enemies[0].Rating}, not a {rating}");
            PlayDuel(engine, bot, rng, maxSeconds);
            tally.Add(engine, setup.PlayerHp);
        }
        return tally;
    }

    private static void Calibrate(EnemyRoster roster, SpellBook spells, int fights, double miss)
    {
        EnemyDefinition wolf = roster.Get(RunPath.WolfId);
        var elements = new[] { Element.Fire, Element.Water, Element.Earth, Element.Air };
        Console.WriteLine($"Reference player (dodges, slashes in openings, misses {miss:P0} of reactions), level {CalibrationLevel},");
        Console.WriteLine($"against one Ash Wolf at each rating, {fights} fights per cell. win% / health lost in a win / mean fight length");
        Console.WriteLine($"{"rating",6}  " + string.Join("  ", elements.Select(e => $"{e,-20}")));
        for (int rating = 1; rating <= 10; rating++)
        {
            var cells = elements.Select(e => FightMany(wolf, rating, Reference(miss), spells, e, fights).Row);
            Console.WriteLine($"{rating,6}  " + string.Join("  ", cells.Select(c => $"{c,-20}")));
        }

        Console.WriteLine($"\nEvery bot at ratings 4 and 7 (Fire, Ash Wolf, {fights} fights):");
        foreach (Bot bot in Bots(miss))
            Console.WriteLine($"  {bot.Name,-10} r4 {FightMany(wolf, 4, bot, spells, Element.Fire, fights).Row}   "
                            + $"r7 {FightMany(wolf, 7, bot, spells, Element.Fire, fights).Row}");

        Console.WriteLine($"\nEach creature as a lone rating 4 (reference, Fire, {fights} fights):");
        foreach (string id in new[] { RunPath.WolfId, RunPath.SpriteId, RunPath.StagId, RunPath.WispId, RunPath.RevenantId })
            Console.WriteLine($"  {id,-14} {FightMany(roster.Get(id), 4, Reference(miss), spells, Element.Fire, fights).Row}");

        EnemyDefinition boss = roster.Get(RunPath.BossId);
        foreach (int rating in new[] { 7, 8 })
            Console.WriteLine($"  {RunPath.BossId,-14} rating {rating}: "
                            + FightMany(boss, rating, Reference(miss), spells, Element.Fire, Math.Max(20, fights / 5), EnemyRank.Boss).Row);
    }

    // ── Dead time ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Share of each fight in which the player has neither a blow to answer nor an opening to use:
    /// no enemy is winding up and the front enemy is not open. Reference player, each creature as a
    /// lone enemy at ratings 4 and 7 (the boss at 7 and 8).
    /// </summary>
    private static void Flow(EnemyRoster roster, SpellBook spells, int fights, double miss)
    {
        Console.WriteLine($"Dead time: no blow to answer and no opening to use. Reference player, misses {miss:P0}, {fights} fights per cell.");
        Console.WriteLine($"{"enemy",-14} {"rating",6} {"dead",6} {"blows",6} {"open",6} {"win",5} {"seconds",8}");
        foreach (string id in new[] { RunPath.WolfId, RunPath.SpriteId, RunPath.StagId, RunPath.WispId, RunPath.RevenantId, RunPath.BossId })
        {
            EnemyDefinition enemy = roster.Get(id);
            EnemyRank rank = enemy.IsBoss ? EnemyRank.Boss : EnemyRank.Standard;
            foreach (int rating in enemy.IsBoss ? new[] { 7, 8 } : new[] { 4, 7 })
            {
                double dead = 0, blows = 0, open = 0, total = 0;
                Tally tally = FightMany(enemy, rating, Reference(miss), spells, Element.Water, fights, rank, watch: engine =>
                {
                    float last = 0f;
                    engine.OnEvent += _ => Sample();
                    engine.OnTick  += Sample;
                    void Sample()
                    {
                        float span = engine.Time - last;
                        if (span <= 0f) return;
                        last = engine.Time;
                        total += span;
                        bool blow = false;
                        foreach (DuelEnemy e in engine.Enemies) blow |= e.State == EnemyState.Telegraph;
                        if (blow) blows += span;
                        else if (engine.Front != null && engine.Front.IsOpen) open += span;
                        else dead += span;
                    }
                });
                Console.WriteLine($"{id,-14} {rating,6} {100 * dead / total,5:F0}% {100 * blows / total,5:F0}% {100 * open / total,5:F0}% "
                                + $"{100.0 * tally.Wins / tally.Fights,4:F0}% {tally.Seconds / tally.Fights,8:F0}");
            }
        }
    }

    // ── Whole runs ────────────────────────────────────────────────────────────

    private static void Runs(EnemyRoster roster, SpellBook spells, TraitWeightsConfig weights,
                             EvolutionSignaturesConfig signatures, double miss)
    {
        var styles = new[]
        {
            new Style { Name = "Aggressor", Bot = new Bot { Defence = Defence.Dodge, Offence = Offence.Heavy, CastsSpells = true }, FightsPacks = true, GoesAtNight = true },
            new Style { Name = "Patient",   Bot = new Bot { Defence = Defence.PerfectBlock, CastsSpells = true, SpellsOnlyWhenFull = true }, ReadsLore = true, SparesCreature = true },
            new Style { Name = "Guardian",  Bot = new Bot { Defence = Defence.Block, Offence = Offence.Heavy, CastsSpells = true }, SparesCreature = true, FightsPacks = true },
            new Style { Name = "Explorer",  Bot = new Bot { Defence = Defence.Dodge, CastsSpells = true }, ReadsLore = true, TakesHiddenPath = true, GoesAtNight = true, SparesCreature = true },
            new Style { Name = "Scholar",   Bot = new Bot { Defence = Defence.Parry, Offence = Offence.Patterns, CastsSpells = true, SpellsOnlyWhenFull = true }, ReadsLore = true, TakesHiddenPath = true },
            new Style { Name = "Martyr",    Bot = new Bot { Defence = Defence.Block }, SparesCreature = true, TakesHiddenPath = true, ReadsLore = true, GoesAtNight = true },
            new Style { Name = "Sentinel",  Bot = new Bot { Defence = Defence.Block, Offence = Offence.Heavy, CastsSpells = true }, SparesCreature = true, FightsPacks = true },
            new Style { Name = "Duelist",   Bot = new Bot { Defence = Defence.Mixed, Offence = Offence.Patterns, CastsSpells = true }, FightsPacks = true, GoesAtNight = true },
        };

        Console.WriteLine($"miss={miss}");
        foreach (Element element in new[] { Element.Fire, Element.Water, Element.Earth, Element.Air })
        {
            Console.WriteLine($"\n=== {element} ===");
            Console.WriteLine($"{"style",-10} {"min",5} {"deaths",6} {"lvl",3}  "
                            + string.Join(" ", Enum.GetNames(typeof(TraitKey)).Select(n => n.Substring(0, 4).PadLeft(5)))
                            + "  ashwood -> ravine");
            foreach (Style style in styles)
            {
                style.Bot = style.Bot.With(miss);
                Run(style, element, weights, signatures, roster, spells);
            }
        }
    }

    /// <summary>
    /// The calibration's reference player through whole runs, per element: does every element finish,
    /// and what does it meet the boss at. Same retry rule as the style runs.
    /// </summary>
    private static void ReferenceRuns(EnemyRoster roster, SpellBook spells, TraitWeightsConfig weights,
                                      EvolutionSignaturesConfig signatures, int runs, double miss)
    {
        var paths = new[]
        {
            new Style { Name = "fights all", Bot = Reference(miss), FightsPacks = true, GoesAtNight = true },
            new Style { Name = "quiet",      Bot = Reference(miss), ReadsLore = true, SparesCreature = true, TakesHiddenPath = true },
        };
        Console.WriteLine($"Reference player (dodges, slashes, no spells, misses {miss:P0}; half that after two deaths in a fight), {runs} runs per cell");
        Console.WriteLine($"{"element",-8} {"path",-11} {"won",5} {"deaths",7} {"boss lvl",9} {"boss rating",12} {"boss deaths",12} {"minutes",8}  forms");
        foreach (Element element in new[] { Element.Fire, Element.Water, Element.Earth, Element.Air })
            foreach (Style path in paths)
            {
                int won = 0;
                double deaths = 0, level = 0, rating = 0, bossDeaths = 0, minutes = 0;
                var forms = new Dictionary<string, int>();
                for (int i = 0; i < runs; i++)
                {
                    RunOutcome outcome = Run(path, element, weights, signatures, roster, spells, 1234 + i * 101, print: false);
                    if (outcome.Won) won++;
                    deaths += outcome.Deaths; level += outcome.BossLevel; rating += outcome.BossRating;
                    bossDeaths += outcome.BossDeaths; minutes += outcome.Seconds / 60f;
                    forms[outcome.Form] = forms.TryGetValue(outcome.Form, out int n) ? n + 1 : 1;
                }
                Console.WriteLine($"{element,-8} {path.Name,-11} {won,2}/{runs,-2} {deaths / runs,7:F1} {level / runs,9:F1} {rating / runs,12:F1} "
                                + $"{bossDeaths / runs,12:F1} {minutes / runs,8:F1}  "
                                + string.Join(" ", forms.OrderByDescending(f => f.Value).Select(f => $"{f.Key}:{f.Value}")));
            }
    }

    private struct RunOutcome
    {
        public bool Won;
        public int Deaths, BossLevel, BossRating, BossDeaths;
        public float Seconds;
        public string Form;
    }

    private static int _bossLevel, _bossRating, _bossDeaths;

    private static RunOutcome Run(Style style, Element element, TraitWeightsConfig weights,
                                  EvolutionSignaturesConfig signatures, EnemyRoster roster, SpellBook spells,
                                  int seed = 1234, bool print = true)
    {
        var save = new MemorySave();
        save.Current.Character.CurrentElement = element;
        var accumulator = new TraitAccumulator(save.Current.Character.Traits, weights, new EvolutionChecker(signatures));
        var controller = new RunController(save, accumulator, roster, accumulator.Process, spells: spells);
        controller.StartNewRun(seed: seed);
        _bossLevel = _bossRating = _bossDeaths = 0;

        var rng = new Random(99 + seed - 1234);   // 99 for the default seed, as before
        float seconds = 0f;
        int deaths = 0;
        string ashwood = "-", ravine = "-";
        bool gaveUp = false;

        while (!controller.IsComplete && !gaveUp)
        {
            RunStage stage = controller.CurrentStage;
            RunNode node = controller.Choose(PickOption(stage, style));
            seconds += 20f;   // reading and choosing

            switch (node.Kind)
            {
                case NodeKind.Lore:     controller.ResolveLore(style.ReadsLore); break;
                case NodeKind.Waystone: controller.Rest(); break;
                case NodeKind.Creature:
                    if (style.SparesCreature) controller.SpareCreature();
                    else gaveUp = !Fight(controller, node, style, controller.HoldDuelSignal, rng, ref seconds, ref deaths);
                    break;
                case NodeKind.Shrine:
                    ShrineResult result = controller.ResolveShrine();
                    string text = result.Outcome == ShrineOutcome.Evolved ? result.EvolutionId
                                : result.Outcome == ShrineOutcome.Silent  ? "silent" : "(done)";
                    if (node.Id == "shrine_ashwood") ashwood = text; else ravine = text;
                    break;
                default:
                    gaveUp = !Fight(controller, node, style, controller.HoldDuelSignal, rng, ref seconds, ref deaths);
                    break;
            }
        }

        if (print)
            Console.WriteLine($"{style.Name,-10} {seconds / 60f,5:F1} {deaths,6} {controller.PlayerLevel,3}  {Traits(accumulator.Profile)}  {ashwood} -> {ravine}");
        string form = save.Current.Character.CurrentEvolution;
        return new RunOutcome
        {
            Won = controller.IsComplete && !gaveUp, Deaths = deaths, Seconds = seconds,
            BossLevel = _bossLevel, BossRating = _bossRating, BossDeaths = _bossDeaths,
            Form = string.IsNullOrEmpty(form) ? "unevolved" : form,
        };
    }

    private static string Traits(TraitProfile profile)
        => string.Join(" ", ((TraitKey[])Enum.GetValues(typeof(TraitKey))).Select(k => profile.Get(k).ToString("F0").PadLeft(5)));

    private static int PickOption(RunStage stage, Style style)
    {
        if (!stage.IsFork) return 0;
        for (int i = 0; i < stage.Options.Length; i++)
        {
            RunNode node = stage.Options[i];
            if (node.Id == "lore_tree"      && style.ReadsLore)       return i;
            if (node.Id == "threshold_pack" && style.FightsPacks && !style.ReadsLore) return i;
            if (node.Id == "creature_stag"  && (style.SparesCreature || !style.ReadsLore)) return i;
            if (node.Id == "lore_camp"      && style.ReadsLore && !style.SparesCreature)  return i;
            if (node.Id == "night_wisp"     && style.GoesAtNight)     return i;
            if (node.Id == "wait_for_dawn"  && !style.GoesAtNight)    return i;
            if (node.Id == "lore_doctrine"  && style.TakesHiddenPath) return i;
            if (node.Id == "fields_pack"    && !style.TakesHiddenPath) return i;
        }
        return stage.Options.Length - 1;
    }

    /// <summary>Fights until won; false if the bot gives up. After two deaths it plays carefully, as a person would.</summary>
    private static bool Fight(RunController controller, RunNode node, Style style, Action<BehaviorEvent> emit,
                              Random rng, ref float seconds, ref int deaths)
    {
        for (int attempts = 0; attempts <= 40; attempts++)
        {
            Bot bot = attempts >= 2 ? style.Bot.With(style.Bot.Miss / 2) : style.Bot;
            var engine = new DuelEngine(controller.BuildDuel(node), emit);
            bool boss = engine.Front.Rank == EnemyRank.Boss;
            if (boss && attempts == 0) { _bossLevel = controller.PlayerLevel; _bossRating = engine.Front.Rating; }
            PlayDuel(engine, bot, rng);
            seconds += engine.Time + 8f;
            controller.CompleteDuel(engine.Result);
            if (engine.Outcome == DuelOutcome.Won) return true;
            deaths++;
            if (boss) _bossDeaths++;
        }
        Console.WriteLine($"  !! {style.Name} gave up on {node.Id}");
        return false;
    }

    // ── One duel ──────────────────────────────────────────────────────────────

    private sealed class Read
    {
        public bool Missed, Baited, Answered;
        public Defence Answer;
    }

    private static readonly SlashDirection[] PlainCycle = { SlashDirection.Left, SlashDirection.Right, SlashDirection.Down, SlashDirection.Up };
    private static readonly SlashDirection[] RendCycle  = { SlashDirection.Up, SlashDirection.Down };

    private static SlashDirection Toward(StrikeSide side) => side switch
    {
        StrikeSide.Left  => SlashDirection.Left,
        StrikeSide.Right => SlashDirection.Right,
        _                => SlashDirection.Up,
    };

    public static void PlayDuel(DuelEngine engine, Bot bot, Random rng, float maxSeconds = MaxFightSeconds)
    {
        var reads = new Dictionary<int, Read>();   // by enemy, for its current wind-up
        var openSince = new Dictionary<int, float>();
        int slashes = 0;
        bool holding = false;

        engine.OnEvent += e =>
        {
            if (e.Type == DuelEventType.TelegraphStarted)
            {
                DuelEnemy striker = engine.Enemies[e.Enemy];
                Defence answer = bot.Defence == Defence.Mixed
                    ? (Defence)rng.Next(4)                       // dodge, block, perfect block or parry
                    : bot.Defence;
                if (striker.CurrentStrike.Unblockable && answer != Defence.None && !bot.NeverDodges) answer = Defence.Dodge;
                reads[e.Enemy] = new Read
                {
                    Missed = rng.NextDouble() < bot.Miss,
                    Baited = striker.CurrentStrikeDelayed && rng.NextDouble() < bot.Bait,
                    Answer = answer,
                };
            }
            else if (e.Type == DuelEventType.OpeningStarted && !openSince.ContainsKey(e.Enemy)) openSince[e.Enemy] = engine.Time;
            else if (e.Type == DuelEventType.OpeningEnded || e.Type == DuelEventType.EnemyDied) openSince.Remove(e.Enemy);
            else if (e.Type == DuelEventType.OpeningStarted) { }
        };

        for (float t = 0f; t < maxSeconds && engine.Outcome == DuelOutcome.Ongoing; t += Step)
        {
            bool wantBlock = false;
            float soonest = float.PositiveInfinity;   // seconds to the next impact as the bot sees it

            for (int i = 0; i < engine.Enemies.Count; i++)
            {
                DuelEnemy enemy = engine.Enemies[i];
                if (enemy.State != EnemyState.Telegraph || !reads.TryGetValue(i, out Read read)) continue;

                // What the eye sees: the wind-up's visible length; a baited bot ignores the held beat.
                float seen = read.Baited
                    ? (1f - enemy.TelegraphProgress) * enemy.WindupSeconds
                    : enemy.SecondsToImpact;
                soonest = Math.Min(soonest, seen);
                if (read.Missed || read.Answered) continue;

                switch (read.Answer)
                {
                    case Defence.Dodge:
                        if (seen <= 0.12f)
                        {
                            if (engine.CanDodge)
                            {
                                if (holding) { engine.AttackCancel(); holding = false; }
                                engine.Dodge(enemy.CurrentStrike.Side == StrikeSide.Left ? StrikeSide.Right : StrikeSide.Left);
                                read.Answered = true;
                            }
                            else if (!bot.NeverGuards) wantBlock = true;   // dodge still cooling down: guard instead
                        }
                        break;
                    case Defence.Block:
                        if (seen <= 0.6f) wantBlock = true;
                        break;
                    case Defence.PerfectBlock:
                        if (seen <= 0.1f) wantBlock = true;
                        break;
                    case Defence.Parry:
                        if (seen <= 0.15f)
                        {
                            if (holding) { engine.AttackCancel(); holding = false; }
                            if (engine.Slash(Toward(enemy.CurrentStrike.Side))) read.Answered = true;
                            else if (seen <= 0.1f) wantBlock = true;
                        }
                        break;
                }
            }

            if (wantBlock && holding) { engine.AttackCancel(); holding = false; }
            engine.SetBlock(wantBlock);

            if (!wantBlock) Attack(engine, bot, soonest, openSince, ref slashes, ref holding);
            engine.Tick(Step);
        }
    }

    /// <summary>
    /// A person sees their health drop: nobody pays health for a spell whose last cast is still
    /// waiting to be used, or when paying would leave them close to death.
    /// </summary>
    private static bool CanSpareHealth(DuelEngine engine, SpellDefinition spell)
        => spell.HealthCost <= 0f
        || (engine.EmpoweredSlashesLeft == 0
            && engine.PlayerHp / engine.PlayerMaxHp - spell.HealthCost >= GameConfig.SacrificeHpThreshold);

    private static void Attack(DuelEngine engine, Bot bot, float soonest, Dictionary<int, float> openSince,
                               ref int slashes, ref bool holding)
    {
        if (bot.Offence == Offence.Mash)
        {
            engine.Jab();
            return;
        }

        // One input, whatever the enemy is doing.
        if (bot.Offence == Offence.HeavyOnly)
        {
            if (holding)
            {
                if (engine.IsChargeReady) { engine.AttackRelease(); holding = false; }
                else if (!engine.IsCharging) holding = false;
            }
            else if (engine.CanAct)
            {
                engine.AttackPress();
                holding = engine.IsCharging;
            }
            return;
        }

        if (bot.Offence == Offence.Nothing) return;

        if (bot.Offence == Offence.DamageSpellsOnly || bot.Offence == Offence.AnySpellOnly)
        {
            if (!engine.CanAct) return;
            if (engine.CanCastUltimate) { engine.CastUltimate(); return; }
            for (int slot = 0; slot < engine.SpellCount; slot++)
                if (engine.CanCastSpell(slot) && (bot.Offence == Offence.AnySpellOnly || engine.SpellAt(slot).Effects.Any(e => e.Type == SpellEffectType.Damage)))
                {
                    engine.CastSpell(slot);
                    return;
                }
            return;
        }

        DuelEnemy front = engine.Front;
        // Never start something that would still be recovering when the next strike lands.
        bool safe = soonest > GameConfig.SpellCastSeconds + 0.15f;

        if (bot.CastsSpells && safe && engine.CanAct)
        {
            if (engine.CanCastUltimate) { engine.CastUltimate(); return; }
            for (int slot = engine.SpellCount - 1; slot >= 0; slot--)
            {
                if (!engine.CanCastSpell(slot) || bot.MayCast?.Invoke(engine, slot) == false) continue;
                if (bot.MayCast == null && !CanSpareHealth(engine, engine.SpellAt(slot))) continue;
                if (bot.SpellsOnlyWhenFull && engine.Energy < GameConfig.EnergyMax) break;
                engine.CastSpell(slot);
                return;
            }
        }

        if (bot.Offence == Offence.Heavy)
        {
            if (holding)
            {
                if (engine.IsChargeReady) { engine.AttackRelease(); holding = false; }
                else if (!engine.IsCharging) holding = false;
                return;
            }
            float chargeAndSwing = GameConfig.HeavyAttackChargeSeconds + GameConfig.HeavyRecoverSeconds;
            if (front.IsGuarding && front.CanBeStaggered(engine.Time) && soonest > chargeAndSwing && engine.CanAct)
            {
                engine.AttackPress();
                holding = engine.IsCharging;
                return;
            }
        }

        if (!front.IsOpen || !engine.CanAct) return;
        if (!openSince.TryGetValue(engine.FrontIndex, out float since) || engine.Time - since < bot.Notice) return;
        float recovery = bot.Offence == Offence.Jab ? GameConfig.JabRecoverSeconds : GameConfig.SlashRecoverSeconds;
        if (soonest <= recovery + 0.1f) return;

        switch (bot.Offence)
        {
            case Offence.Jab:      engine.Jab(); break;
            case Offence.Patterns: engine.Slash(RendCycle[slashes++ % RendCycle.Length]); break;
            default:               engine.Slash(PlainCycle[slashes++ % PlainCycle.Length]); break;
        }
    }
}
