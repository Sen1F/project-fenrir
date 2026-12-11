// Plays whole runs with scripted play styles and prints where the hidden traits end up.
// Used to size evolution thresholds for a single run and to check run length.
// Bots execute perfectly, so real players will land short of these numbers.
using System;
using System.Collections.Generic;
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

public sealed class Style
{
    public string Name = "";
    public bool Dodges, Blocks, PerfectBlocks, Counters, PrefersHeavy, AbilityOnlyWhenFull, UsesAbility = true;
    public bool ReadsLore, SparesCreature, FightsPacks, GoesAtNight, TakesHiddenPath;
    /// <summary>Chance per incoming strike that the bot fails to react (human error).</summary>
    public double Sloppiness;
}

public static class Sim
{
    private const float Step = 1f / 60f;

    public static int Main(string[] args)
    {
        string config = args[0];
        TraitWeightsConfig weights = ConfigLoader.ParseTraitWeights(File.ReadAllText(Path.Combine(config, "TraitWeights.json")));
        EvolutionSignaturesConfig signatures = ConfigLoader.ParseEvolutionSignatures(File.ReadAllText(Path.Combine(config, "EvolutionSignatures.json")));
        EnemyRoster roster = EnemyRoster.Parse(File.ReadAllText(Path.Combine(config, "EnemyDefinitions.json")));
        double sloppiness = args.Length > 1 ? double.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture) : 0.0;

        var styles = new[]
        {
            new Style { Name = "Aggressor", PrefersHeavy = true, FightsPacks = true, GoesAtNight = true },
            new Style { Name = "Patient",   Dodges = true, PerfectBlocks = true, AbilityOnlyWhenFull = true, ReadsLore = true, SparesCreature = true },
            new Style { Name = "Guardian",  Blocks = true, Counters = true, PrefersHeavy = true, SparesCreature = true, FightsPacks = true },
            new Style { Name = "Explorer",  Dodges = true, ReadsLore = true, TakesHiddenPath = true, GoesAtNight = true, SparesCreature = true },
            new Style { Name = "Scholar",   Counters = true, PrefersHeavy = true, ReadsLore = true, TakesHiddenPath = true, AbilityOnlyWhenFull = true },
            new Style { Name = "Martyr",    Blocks = true, SparesCreature = true, TakesHiddenPath = true, ReadsLore = true, GoesAtNight = true, UsesAbility = false },
            new Style { Name = "Sentinel",  Blocks = true, PrefersHeavy = true, SparesCreature = true, FightsPacks = true },
            new Style { Name = "Duelist",   PerfectBlocks = true, PrefersHeavy = true, FightsPacks = true, GoesAtNight = true },
        };

        Console.WriteLine($"sloppiness={sloppiness}");
        foreach (Element element in new[] { Element.Fire, Element.Water, Element.Earth, Element.Air })
        {
            Console.WriteLine($"\n=== {element} ===");
            Console.WriteLine($"{"style",-10} {"min",5} {"deaths",6}  " + string.Join(" ", Enum.GetNames(typeof(TraitKey)).Select(n => n.Substring(0, 4).PadLeft(5))) + "  ravine -> sanctum");
            foreach (Style style in styles)
            {
                style.Sloppiness = sloppiness;
                Run(style, element, weights, signatures, roster);
            }
        }
        return 0;
    }

    private static void Run(Style style, Element element, TraitWeightsConfig weights,
                            EvolutionSignaturesConfig signatures, EnemyRoster roster)
    {
        var save = new MemorySave();
        save.Current.Character.CurrentElement = element;
        var accumulator = new TraitAccumulator(save.Current.Character.Traits, weights, new EvolutionChecker(signatures));
        var controller = new RunController(save, accumulator, roster, accumulator.Process);
        controller.StartNewRun(seed: 1234);
        Bind(accumulator.Process);

        var rng = new Random(99);
        float seconds = 0f;
        int deaths = 0;
        string ravine = "-", sanctum = "-";
        string atRavine = "";

        controller_giveUp = false;
        while (!controller.IsComplete && !controller_giveUp)
        {
            RunStage stage = controller.CurrentStage;
            int option = PickOption(stage, style);
            RunNode node = controller.Choose(option);
            seconds += 20f;   // reading and choosing

            switch (node.Kind)
            {
                case NodeKind.Lore:     controller.ResolveLore(style.ReadsLore); break;
                case NodeKind.Waystone: controller.Rest(); break;
                case NodeKind.Creature:
                    if (style.SparesCreature) controller.SpareCreature();
                    else Fight(controller, node, style, rng, ref seconds, ref deaths);
                    break;
                case NodeKind.Shrine:
                    ShrineResult result = controller.ResolveShrine();
                    string text = result.Outcome == ShrineOutcome.Evolved ? result.EvolutionId
                                : result.Outcome == ShrineOutcome.Silent  ? "silent" : "(done)";
                    if (node.Id == "shrine_ravine") { ravine = text; atRavine = Traits(accumulator.Profile); }
                    else sanctum = text;
                    break;
                default:
                    Fight(controller, node, style, rng, ref seconds, ref deaths);
                    break;
            }
        }

        Console.WriteLine($"{style.Name,-10} {seconds / 60f,5:F1} {deaths,6}  {Traits(accumulator.Profile)}  {ravine} -> {sanctum}");
    }

    private static string Traits(TraitProfile profile)
        => string.Join(" ", ((TraitKey[])Enum.GetValues(typeof(TraitKey))).Select(k => profile.Get(k).ToString("F0").PadLeft(5)));

    private static int PickOption(RunStage stage, Style style)
    {
        if (!stage.IsFork) return 0;
        for (int i = 0; i < stage.Options.Length; i++)
        {
            RunNode node = stage.Options[i];
            if (node.Id == "lore_tree"     && style.ReadsLore)       return i;
            if (node.Id == "threshold_pack" && style.FightsPacks && !style.ReadsLore) return i;
            if (node.Id == "creature_stag" && (style.SparesCreature || !style.ReadsLore)) return i;
            if (node.Id == "lore_camp"     && style.ReadsLore && !style.SparesCreature)  return i;
            if (node.Id == "night_wisp"    && style.GoesAtNight)     return i;
            if (node.Id == "wait_for_dawn" && !style.GoesAtNight)    return i;
            if (node.Id == "lore_doctrine" && style.TakesHiddenPath) return i;
            if (node.Id == "fields_pack"   && !style.TakesHiddenPath) return i;
        }
        return stage.Options.Length - 1;
    }

    private static void Fight(RunController controller, RunNode node, Style style, Random rng,
                              ref float seconds, ref int deaths)
    {
        int attempts = 0;
        while (true)
        {
            // After two deaths on a stage the bot plays to survive, as a person would.
            bool survival = attempts >= 2;
            var engine = new DuelEngine(controller.BuildDuel(node), controller_emit);
            PlayDuel(engine, style, survival, rng);
            seconds += engine.Time + 8f;
            controller.CompleteDuel(engine.Result);
            if (engine.Outcome == DuelOutcome.Won) return;
            deaths++;
            attempts++;
            if (attempts > 40) { Console.WriteLine($"  !! {style.Name} gave up on {node.Id} after {attempts} deaths"); controller_giveUp = true; return; }
        }
    }

    // Set per run so DuelEngine signals reach that run's accumulator.
    [ThreadStatic] private static Action<BehaviorEvent> controller_emit;
    private static bool controller_giveUp;
    public static void Bind(Action<BehaviorEvent> emit) => controller_emit = emit;

    private static void PlayDuel(DuelEngine engine, Style style, bool survival, Random rng)
    {
        var reacted = new HashSet<long>();
        var ignored = new HashSet<long>();
        var decided = new HashSet<long>();
        bool holding = false;
        long strikeSerial = 0;
        var serialByEnemy = new Dictionary<int, long>();
        engine.OnEvent += e => { if (e.Type == DuelEventType.TelegraphStarted) serialByEnemy[e.Enemy] = ++strikeSerial; };

        for (int tick = 0; tick < 60 * 600 && engine.Outcome == DuelOutcome.Ongoing; tick++)
        {
            bool wantBlock = false;
            bool threatened = false;

            for (int i = 0; i < engine.Enemies.Count; i++)
            {
                DuelEnemy enemy = engine.Enemies[i];
                if (enemy.State != EnemyState.Telegraph) continue;

                float remaining = (1f - enemy.TelegraphProgress) * enemy.CurrentStrike.TelegraphSeconds;
                long serial = serialByEnemy.TryGetValue(i, out long s) ? s : 0;
                if (ignored.Contains(serial)) continue;
                // One roll per strike: does the player miss this one entirely?
                if (decided.Add(serial) && rng.NextDouble() < style.Sloppiness) { ignored.Add(serial); continue; }

                Strike strike = enemy.CurrentStrike;
                StrikeSide away = strike.Side == StrikeSide.Left ? StrikeSide.Right : StrikeSide.Left;
                bool dodges = style.Dodges || survival || strike.Unblockable;

                if (remaining <= 0.45f) threatened = true;

                if (style.Counters && !strike.Unblockable && !survival)
                {
                    if (remaining <= 0.15f && !reacted.Contains(serial)) { if (holding) { engine.AttackRelease(); holding = false; } if (engine.Counter()) reacted.Add(serial); }
                }
                else if (style.PerfectBlocks && !strike.Unblockable && !survival)
                {
                    if (remaining <= 0.10f) wantBlock = true;
                }
                else if (style.Blocks && !strike.Unblockable && !survival)
                {
                    if (remaining <= 0.60f) wantBlock = true;
                }
                else if (dodges)
                {
                    if (remaining <= 0.12f && !reacted.Contains(serial))
                    {
                        if (engine.CanDodge) { if (holding) holding = false; engine.Dodge(away); reacted.Add(serial); }
                        else wantBlock = true;
                    }
                }
            }

            if (wantBlock && holding) { engine.AttackRelease(); holding = false; }
            engine.SetBlock(wantBlock);

            if (!wantBlock)
            {
                bool wantAbility = style.UsesAbility && (style.AbilityOnlyWhenFull ? engine.Energy >= GameConfig.EnergyMax : engine.CanUseAbility);
                if (wantAbility && !holding && engine.Ability()) { }
                else if (style.PrefersHeavy && !(threatened && (style.Counters || style.Blocks)))
                {
                    if (!holding) { engine.AttackPress(); holding = engine.IsCharging; }
                    else if (engine.IsChargeReady) { engine.AttackRelease(); holding = false; }
                    else if (!engine.IsCharging) holding = false;
                }
                else if (!threatened || !(style.Dodges || style.Counters || style.Blocks || style.PerfectBlocks))
                {
                    engine.AttackPress();
                    engine.AttackRelease();
                }
            }

            engine.Tick(Step);
        }
    }
}
