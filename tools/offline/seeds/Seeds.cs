using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Run;
using Fenrir.Stage;

/// <summary>
/// The scripted player against the real rules, set up as the app sets them up, for one seed after another:
/// what each fight will hold is known before an hour is spent recording it. The app also holds the picture
/// for a moment when a blow lands, which moves everything after it, so each seed is played several times
/// with holds of different lengths: what most of them show, the app will probably show too.
/// </summary>
public static class Seeds
{
    private const float Frame = 1f / 60f;
    private const string RedString = "last_rites";                // the one kept for after half health
    private const int   Level = 4;                                // as in StageFight
    private static readonly int[] Holds = { 0, 2, 3, 4, 5, 6, 7, 8 };   // frames

    private sealed class Seen
    {
        public DuelOutcome Outcome;
        public float Seconds;
        public int   Inputs, Fakes, Thrown, AfterPerfect;
        /// <summary>One fight with all that the review of the warnings asks for: see BLIND_ASKED in stage-record/cut.py.</summary>
        public bool ShowsAll => Red.Exists(r => r.StartsWith(RedString)) && Fakes >= 2 && Thrown >= 1 && AfterPerfect >= 4;
        public readonly List<string> Red = new();
        public readonly StagePlayerStrings Strings = new();
    }

    public static int Main(string[] args)
    {
        string config = args[0];
        int from = int.Parse(args[1]), to = int.Parse(args[2]);
        PlayStyle style = args[3] switch { "good" => PlayStyle.Good, "poor" => PlayStyle.Poor, "frantic" => PlayStyle.Wild, _ => throw new ArgumentException(args[3]) };
        bool best = args.Length > 4 && args[4] == "best";
        var rank = new List<(int seed, int all, int red, int won)>();
        var faults = new List<int>();
        double most = 0, two = 0;

        for (int seed = from; seed <= to; seed++)
        {
            var plays = Holds.Select(hold => Play(config, style, seed, hold)).ToList();
            Seen first = plays[0];
            int red = plays.Count(p => p.Red.Count > 0), own = plays.Count(p => p.Red.Exists(r => r.StartsWith(RedString))), won = plays.Count(p => p.Outcome == DuelOutcome.Won);
            rank.Add((seed, plays.Count(p => p.ShowsAll), red, won));
            string fault = first.Strings.Fault();
            if (fault.Length > 0) faults.Add(seed);
            if (first.Strings.All >= StagePlayerStrings.JudgedFrom)
            {
                most = Math.Max(most, first.Strings.Share(1));
                two  = Math.Max(two, first.Strings.Share(2));
            }
            if (best) continue;
            Console.WriteLine($"seed {seed}: {first.Outcome.ToString().ToLowerInvariant()} after {first.Seconds:0.0} s, {first.Inputs} inputs; {first.Fakes} fakes, {first.Thrown} thrown, "
                + $"{first.AfterPerfect} warnings right after a perfect guard; red: {(first.Red.Count > 0 ? string.Join(", ", first.Red) : "none")}, in {red} of {plays.Count} plays, by {RedString} in {own}; won {won} of {plays.Count}");
            Console.WriteLine($"   {first.Strings}{(fault.Length > 0 ? "   REPEATS ITSELF" : "")}");
        }
        if (best) { Console.WriteLine(string.Join(" ", rank.OrderByDescending(r => r.all).ThenByDescending(r => r.red).ThenByDescending(r => r.won).ThenBy(r => r.seed).Take(5).Select(r => r.seed))); return 0; }
        Console.WriteLine($"{faults.Count} of {to - from + 1} fights repeat themselves{(faults.Count > 0 ? ": seeds " + string.Join(", ", faults) : "")}. The largest shares: one string {most:P0}, two {two:P0}.");
        return 0;
    }

    private static Seen Play(string config, PlayStyle style, int seed, int hold)
    {
        string Read(string name) => File.ReadAllText(Path.Combine(config, name));
        EnemyDefinition enemy = EnemyRoster.Parse(Read("EnemyDefinitions.json")).Get("ash_revenant");
        var setup = new DuelSetup
        {
            PlayerElement = Element.Fire, PlayerLevel = Level, PlayerHp = PlayerBuild.MaxHp(Level), PlayerMaxHp = PlayerBuild.MaxHp(Level),
            ScaleToBuild = true, Seed = seed, Kit = CastingBook.Parse(Read("Casting.json")).KitFor(Element.Fire),
        };
        setup.Kit.Weapon = null;
        setup.AddEnemy(enemy, enemy.Level, DifficultyScale.DefaultRank(enemy, 1));
        setup.Spells.AddRange(SpellBook.Parse(Read("Spells.json")).ForElement(Element.Fire));
        var engine = new DuelEngine(setup, _ => { });

        var seen = new Seen();
        var bench = new StagePlayerBench(engine, style, unchecked(seed * 1000 + 1));       // the first fight of a run
        int held = 0;
        bool perfect = false;
        engine.OnEvent += e =>
        {
            switch (e.Type)
            {
                case DuelEventType.StringStarted:
                    seen.Strings.Thrown(StagePlayerStory.BaseOf(engine.Front));
                    if (e.Detail == (int)StringUse.Thrown) seen.Thrown++;
                    perfect = false;
                    break;
                case DuelEventType.TelegraphStarted:
                    if (e.Flag) seen.Red.Add($"{StagePlayerStory.StringOf(engine.Front)} {StagePlayerStory.Blow(e.Side)} at {engine.Time:0} s");
                    if (engine.Front.CurrentStrike.Feint) seen.Fakes++;
                    if (perfect) seen.AfterPerfect++;
                    perfect = false;
                    break;
                case DuelEventType.StrikePerfectBlocked: perfect = true; held = hold; break;
                case DuelEventType.StrikeHitPlayer:
                case DuelEventType.StrikeBlocked:
                case DuelEventType.StrikeParried:
                case DuelEventType.CastLanded:
                case DuelEventType.GuardBroken: held = hold; perfect = false; break;
            }
        };
        while (engine.Outcome == DuelOutcome.Ongoing && bench.Clock < style.FightSeconds)
        {
            bench.Give(Frame);
            if (held > 0) held--;
            else engine.Tick(Frame);
            bench.Look(Frame);
        }
        bench.Dispose();
        seen.Outcome = engine.Outcome;
        seen.Seconds = engine.Time;
        seen.Inputs  = bench.Ledger.All.Count;
        return seen;
    }
}
