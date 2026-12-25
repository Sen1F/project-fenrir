using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fenrir.Casting;
using Fenrir.Config;
using Fenrir.Duel;

/// <summary>
/// A Fire caster against one enemy: how many tries a learning player needs, and what styles that
/// should not win do. `offline-sim.sh caster [enemy] [players] [rating]`.
/// </summary>
public static partial class Sim
{
    private enum CasterStyle { SpendsWell, Hoards, FreeCastsOnly, WeaponOnly, DrawsAtEveryChance }

    private sealed class CasterTally
    {
        public bool Won; public float Seconds; public int Breaks; public float HpLeft;
    }

    private static void Caster(EnemyRoster roster, SpellBook spells, string config, string id, int players, int rating)
    {
        EnemyDefinition enemy = roster.Get(id);
        ElementKit kit = CastingBook.Parse(File.ReadAllText(Path.Combine(config, "Casting.json"))).KitFor(Element.Fire);
        EnemyRank rank = enemy.IsBoss ? EnemyRank.Boss : EnemyRank.Standard;

        CasterTally One(CasterStyle style, double miss, int seed)
        {
            var setup = new DuelSetup
            {
                PlayerElement = Element.Fire, PlayerLevel = CalibrationLevel, ScaleToBuild = true, Seed = 17 + seed * 7919,
                PlayerMaxHp = PlayerBuild.MaxHp(CalibrationLevel), PlayerHp = PlayerBuild.MaxHp(CalibrationLevel), Kit = kit,
            };
            int matchup = DifficultyScale.Matchup(enemy, Element.Fire, setup.StrongAgainst, setup.WeakAgainst);
            setup.AddEnemy(enemy, CalibrationLevel + rating - GameConfig.RatingEven - DifficultyScale.RankModifier(rank) - matchup, rank);
            setup.Spells.AddRange(spells.ForElement(Element.Fire));
            var engine = new DuelEngine(setup, null);
            var tally = new CasterTally();
            engine.OnEvent += e => { if (e.Type == DuelEventType.GuardBroken) tally.Breaks++; };
            PlayCaster(engine, style, miss, new Random(4000 + seed));
            tally.Won = engine.Outcome == DuelOutcome.Won;
            tally.Seconds = engine.Time;
            tally.HpLeft = engine.PlayerHp / engine.PlayerMaxHp;
            return tally;
        }

        string Row(CasterStyle style, double startMiss)
        {
            var tries = new List<int>();
            double seconds = 0, breaks = 0; int wins = 0, first = 0;
            for (int p = 0; p < players; p++)
            {
                int attempt = 0; bool won = false;
                while (!won && attempt < TriesCap)
                {
                    double miss = Math.Max(startMiss * LearnFloor, startMiss * Math.Pow(LearnPerDeath, attempt));
                    CasterTally t = One(style, miss, p * 131 + attempt * 7);
                    attempt++;
                    won = t.Won;
                    if (won) { wins++; seconds += t.Seconds; breaks += t.Breaks; if (attempt == 1) first++; }
                }
                tries.Add(won ? attempt : TriesCap + 1);
            }
            tries.Sort();
            int median = tries[tries.Count / 2];
            return $"median {(median > TriesCap ? "never" : median.ToString(Inv)),5}   first try {100.0 * first / players,4:F0}%   "
                 + $"ever {100.0 * wins / players,4:F0}%   winning fight {(wins > 0 ? seconds / wins : 0),4:F0}s with {(wins > 0 ? breaks / wins : 0),4:F1} breaks";
        }

        {
            var probe = new DuelSetup { PlayerElement = Element.Fire, PlayerLevel = CalibrationLevel, ScaleToBuild = true, Kit = kit };
            int matchup = DifficultyScale.Matchup(enemy, Element.Fire, probe.StrongAgainst, probe.WeakAgainst);
            probe.AddEnemy(enemy, CalibrationLevel + rating - GameConfig.RatingEven - DifficultyScale.RankModifier(rank) - matchup, rank);
            var e = new DuelEngine(probe, null);
            Console.WriteLine($"{id} at rating {rating} against a level {CalibrationLevel} Fire caster: health {e.Front.MaxHp / e.SlashDamage:F1} S, "
                            + $"a blow {e.Front.StrikeUnit / e.PlayerMaxHp:P0} of the player's health. {players} players per row, up to {TriesCap} tries.");
        }
        foreach (double miss in new[] { 0.35, 0.20, 0.10, 0.05 })
            Console.WriteLine($"  spends well, misses {miss,4:P0}   {Row(CasterStyle.SpendsWell, miss)}");
        Console.WriteLine("Styles that should not be the safe way (missing 10%):");
        Console.WriteLine($"  hoards, never spends        {Row(CasterStyle.Hoards, 0.10)}");
        Console.WriteLine($"  free casts only             {Row(CasterStyle.FreeCastsOnly, 0.10)}");
        Console.WriteLine($"  conjures and only cuts      {Row(CasterStyle.WeaponOnly, 0.10)}");
        Console.WriteLine($"  draws at every chance       {Row(CasterStyle.DrawsAtEveryChance, 0.10)}");
    }

    private static CastWay WayAgainst(StrikeSide side) => side switch
    {
        StrikeSide.Left  => CastWay.Left,
        StrikeSide.Right => CastWay.Right,
        StrikeSide.Low   => CastWay.Falling,
        StrikeSide.Thrust => CastWay.Left,
        _ => CastWay.Rising,
    };

    private static void PlayCaster(DuelEngine engine, CasterStyle style, double miss, Random rng)
    {
        bool missed = false, answered = false, flicked = false, pouring = false, drawing = false;
        int answer = 0; Evasion move = Evasion.Left;
        int lash = 0, broken = 0; float openAt = -1f;
        bool drawFirst = false;   // every third broken guard is punished differently, so the enemy has no habit to answer

        engine.OnEvent += e =>
        {
            if (e.Type == DuelEventType.TelegraphStarted)
            {
                Strike blow = engine.Enemies[e.Enemy].CurrentStrike;
                missed   = rng.NextDouble() < miss;
                answered = false; flicked = false;
                answer   = blow.Unblockable ? 0 : rng.Next(3);        // evade, parry, guard
                var moves = new List<Evasion>();
                foreach (Evasion m in (Evasion[])Enum.GetValues(typeof(Evasion)))
                    if (DuelRules.Avoids(m, blow.Side)) moves.Add(m);
                move = moves[rng.Next(moves.Count)];
            }
            else if (e.Type == DuelEventType.OpeningStarted) openAt = engine.Time;
            else if (e.Type == DuelEventType.GuardBroken) { broken++; drawFirst = false; }
            // A player who reads that it is ready for the pour draws first instead; a missed read walks into the answer.
            else if (e.Type == DuelEventType.EnemyWary) drawFirst = style == CasterStyle.SpendsWell && e.Detail >= 10 && rng.NextDouble() >= miss;
        };

        void StopHands()
        {
            if (pouring) { engine.HandRelease(Hand.Right); pouring = false; }
            if (drawing) { engine.Channel(false); drawing = false; }
        }

        bool armedOnce = false;
        for (float t = 0f; t < MaxFightSeconds && engine.Outcome == DuelOutcome.Ongoing; t += Step)
        {
            DuelEnemy enemy = engine.Front;
            bool block = false;
            if (!engine.IsChannelling) drawing = false;
            if (!engine.IsStreaming && pouring && engine.Hands.IsFree(Hand.Right)) { engine.HandRelease(Hand.Right); pouring = false; }

            if (enemy.State == EnemyState.Telegraph)
            {
                float seen = enemy.SecondsToImpact;
                if (!enemy.CurrentStrike.Feint && !missed && !answered)
                {
                    if (answer == 0 && seen <= 0.12f) { StopHands(); if (engine.CanDodge) { engine.Evade(move); answered = true; } else block = true; }
                    else if (answer == 1 && seen <= 0.15f) { StopHands(); engine.Sweep(WayAgainst(enemy.CurrentStrike.Side), Hand.Left); answered = true; }
                    else if (answer == 2 && seen <= 0.15f) { StopHands(); block = true; if (seen <= 0.02f) answered = true; }
                }
                // A lash thrown early in the warning lays a mark and leaves time for the answer.
                if (!flicked && seen > 0.45f && style != CasterStyle.WeaponOnly && engine.Hands.IsFree(Hand.Right) && !pouring && !drawing)
                {
                    engine.Sweep(lash++ % 2 == 0 ? CastWay.Right : CastWay.Left, Hand.Right);
                    flicked = true;
                }
                else if (!flicked && seen > 0.45f && style == CasterStyle.WeaponOnly && engine.IsArmed && engine.Hands.IsFree(Hand.Right))
                {
                    engine.Bolt(Hand.Right);
                    flicked = true;
                }
            }
            else if (enemy.IsOpen)
            {
                float left = enemy.StateTimer;
                bool noticed = engine.Time - openAt >= 0.15f;
                bool spend = style == CasterStyle.SpendsWell || (style == CasterStyle.DrawsAtEveryChance && engine.Energy >= 99f);
                if (!noticed) { }
                else if (pouring) { if (left <= 0.3f) { engine.HandRelease(Hand.Right); pouring = false; } }
                else if (drawing)
                {
                    if (left <= 0.25f || (drawFirst && engine.Hands.ChannelSeconds >= 0.55f)) { engine.Channel(false); drawing = false; drawFirst = false; }
                }
                else if (drawFirst && engine.Hands.BothFree) drawing = engine.Channel(true);
                else if (style == CasterStyle.WeaponOnly) { if (engine.IsArmed && engine.Hands.IsFree(Hand.Right)) engine.Bolt(Hand.Right); }
                else if (spend && engine.Energy >= 12.5f && left > 0.7f && engine.Hands.IsFree(Hand.Right)) { engine.HandPress(Hand.Right); pouring = true; }
                else if (style != CasterStyle.FreeCastsOnly && style != CasterStyle.Hoards && engine.Energy < 60f && left > 0.8f && engine.Hands.BothFree)
                    drawing = engine.Channel(true);
                else if (engine.Hands.IsFree(Hand.Right)) engine.Sweep(lash++ % 2 == 0 ? CastWay.Right : CastWay.Left, Hand.Right);
            }
            else
            {
                StopHands();
                if (style == CasterStyle.WeaponOnly && !engine.IsArmed && engine.Energy >= 50f && !armedOnce) { engine.Conjure(); }
                else if (style == CasterStyle.DrawsAtEveryChance && engine.Energy < 100f && engine.Hands.BothFree) drawing = engine.Channel(true);
            }

            engine.SetBlock(block);
            engine.Tick(Step);
        }
    }
}
