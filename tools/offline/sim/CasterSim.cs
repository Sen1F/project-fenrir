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
    private enum CasterStyle { SpendsWell, Hoards, FreeCastsOnly, WeaponOnly, DrawsAtEveryChance, KindleThenPour, GreatCasts, WeaponAndDraw, MendsWhenHurt }

    /// <summary>Whether the simulated players act on the enemy showing that it is wary. Off for the "blind" rows.</summary>
    private static bool _casterReads = true;

    private sealed class CasterTally
    {
        public bool Won; public float Seconds; public int Breaks; public float HpLeft;
        public int Conjured, Shattered, RanOut; public float ShatterDamage;
        public int Heals; public float Healed;
    }

    /// <summary>The second slot's place in the hands of the player who heals: no Fire spell heals, so it borrows one.</summary>
    private const int MendSlot = 1;
    private const string MendId = "mend";

    private static void Caster(EnemyRoster roster, SpellBook spells, string config, string id, int players, int rating, string rows)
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
            if (style == CasterStyle.MendsWhenHurt)
                setup.Spells[MendSlot] = spells.ForElement(Element.Water).First(spell => spell.Id == MendId);
            var engine = new DuelEngine(setup, null);
            var tally = new CasterTally();
            engine.OnEvent += e =>
            {
                if (e.Type == DuelEventType.GuardBroken) tally.Breaks++;
                else if (e.Type == DuelEventType.WeaponConjured) tally.Conjured++;
                else if (e.Type == DuelEventType.WeaponDropped && e.Flag) tally.Shattered++;
                else if (e.Type == DuelEventType.WeaponDropped && e.Detail == 1) tally.RanOut++;
                else if (e.Type == DuelEventType.SpellLanded && e.Detail == MendSlot && style == CasterStyle.MendsWhenHurt) tally.Heals++;
                else if (e.Type == DuelEventType.PlayerHealed) tally.Healed += e.Amount / engine.PlayerMaxHp;
                else if (e.Type == DuelEventType.CastLanded && e.Detail == (int)CastShape.Great) tally.ShatterDamage += e.Amount / engine.SlashDamage;
            };
            PlayCaster(engine, style, miss, new Random(4000 + seed));
            tally.Won = engine.Outcome == DuelOutcome.Won;
            tally.Seconds = engine.Time;
            tally.HpLeft = engine.PlayerHp / engine.PlayerMaxHp;
            return tally;
        }

        string Row(CasterStyle style, double startMiss)
        {
            var tries = new List<int>();
            double seconds = 0, breaks = 0, conjured = 0, shattered = 0, ranOut = 0, shatterDamage = 0; int wins = 0, first = 0, fights = 0; double heals = 0, healed = 0, hpLeft = 0;
            for (int p = 0; p < players; p++)
            {
                int attempt = 0; bool won = false;
                while (!won && attempt < TriesCap)
                {
                    double miss = Math.Max(startMiss * LearnFloor, startMiss * Math.Pow(LearnPerDeath, attempt));
                    CasterTally t = One(style, miss, p * 131 + attempt * 7);
                    attempt++;
                    won = t.Won;
                    fights++; heals += t.Heals; healed += t.Healed; if (won) hpLeft += t.HpLeft;
                    if (won)
                    {
                        wins++; seconds += t.Seconds; breaks += t.Breaks; if (attempt == 1) first++;
                        conjured += t.Conjured; shattered += t.Shattered; ranOut += t.RanOut; shatterDamage += t.ShatterDamage;
                    }
                }
                tries.Add(won ? attempt : TriesCap + 1);
            }
            tries.Sort();
            int median = tries[tries.Count / 2];
            return $"median {(median > TriesCap ? "never" : median.ToString(Inv)),5}   first try {100.0 * first / players,4:F0}%   "
                 + $"ever {100.0 * wins / players,4:F0}%   winning fight {(wins > 0 ? seconds / wins : 0),4:F0}s with {(wins > 0 ? breaks / wins : 0),4:F1} breaks"
                 + (conjured > 0 ? $"   weapons {conjured / wins:F1}, shattered {shattered / wins:F1} for {shatterDamage / Math.Max(1, wins):F1} S in all, ran out {ranOut / wins:F1}" : "")
                 + (style == CasterStyle.MendsWhenHurt || rows == "heal" ? $"   health left {(wins > 0 ? hpLeft / wins : 0):P0}" : "")
                 + (style == CasterStyle.MendsWhenHurt ? $", heals {heals / fights:F1} a fight giving back {healed / fights:P0} of health" : "");
        }

        {
            var probe = new DuelSetup { PlayerElement = Element.Fire, PlayerLevel = CalibrationLevel, ScaleToBuild = true, Kit = kit };
            int matchup = DifficultyScale.Matchup(enemy, Element.Fire, probe.StrongAgainst, probe.WeakAgainst);
            probe.AddEnemy(enemy, CalibrationLevel + rating - GameConfig.RatingEven - DifficultyScale.RankModifier(rank) - matchup, rank);
            var e = new DuelEngine(probe, null);
            Console.WriteLine($"{id} at rating {rating} against a level {CalibrationLevel} Fire caster: health {e.Front.MaxHp / e.SlashDamage:F1} S, "
                            + $"a blow {e.Front.StrikeUnit / e.PlayerMaxHp:P0} of the player's health. {players} players per row, up to {TriesCap} tries.");
        }
        if (rows == "blind")
        {
            _casterReads = false;
            foreach (double miss in new[] { 0.20, 0.10 })
                Console.WriteLine($"  pours, never reads that it is wary, misses {miss,4:P0}   {Row(CasterStyle.SpendsWell, miss)}");
            return;
        }
        if (rows == "heal")
        {
            Console.WriteLine($"  pours, no heal, misses 10%            {Row(CasterStyle.SpendsWell, 0.10)}");
            Console.WriteLine($"  pours and heals when hurt, misses 10% {Row(CasterStyle.MendsWhenHurt, 0.10)}");
            return;
        }
        if (rows == "all")
        {
        foreach (double miss in new[] { 0.35, 0.20, 0.10, 0.05 })
            Console.WriteLine($"  spends well, misses {miss,4:P0}   {Row(CasterStyle.SpendsWell, miss)}");
        Console.WriteLine("Styles that should not be the safe way (missing 10%):");
        Console.WriteLine($"  hoards, never spends        {Row(CasterStyle.Hoards, 0.10)}");
        Console.WriteLine($"  free casts only             {Row(CasterStyle.FreeCastsOnly, 0.10)}");
        Console.WriteLine($"  conjures and only cuts      {Row(CasterStyle.WeaponOnly, 0.10)}");
        Console.WriteLine($"  draws at every chance       {Row(CasterStyle.DrawsAtEveryChance, 0.10)}");
        }
        Console.WriteLine("Loops, to see whether one beats the rest (missing 20%, 10%, 5%):");
        CasterStyle[] loops = rows == "weapon" ? new[] { CasterStyle.WeaponAndDraw }
                            : rows == "kindle" ? new[] { CasterStyle.SpendsWell, CasterStyle.KindleThenPour }
                            : new[] { CasterStyle.SpendsWell, CasterStyle.KindleThenPour, CasterStyle.GreatCasts, CasterStyle.WeaponAndDraw };
        foreach (CasterStyle loop in loops)
            foreach (double miss in rows == "weapon" || rows == "kindle" ? new[] { 0.10 } : new[] { 0.20, 0.10, 0.05 })
                Console.WriteLine($"  {loop,-16} misses {miss,4:P0}   {Row(loop, miss)}");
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
            else if (e.Type == DuelEventType.EnemyWary)
                drawFirst = _casterReads && rng.NextDouble() >= miss
                         && ((style == CasterStyle.SpendsWell && e.Detail >= 10) || (style == CasterStyle.GreatCasts && e.Detail == 1)
                             || (style == CasterStyle.KindleThenPour && e.Detail == 11));
        };

        bool mends = style == CasterStyle.MendsWhenHurt, hurt = false;
        float mendCost = mends ? engine.SpellAt(MendSlot).Cost : 0f;
        bool pours = style == CasterStyle.SpendsWell || style == CasterStyle.KindleThenPour || mends;
        bool weapon = style == CasterStyle.WeaponOnly || style == CasterStyle.WeaponAndDraw;
        bool holdLeft = false, holdRight = false; float heldAt = 0f; int wary = 0;
        if (style == CasterStyle.KindleThenPour) engine.Choose(Hand.Left, 1);
        if (mends) engine.Choose(Hand.Left, MendSlot);
        float lastHp = engine.PlayerHp;
        engine.OnEvent += e =>
        {
            if (e.Type == DuelEventType.GuardBroken) wary = 0;
            else if (e.Type == DuelEventType.EnemyWary && _casterReads && rng.NextDouble() >= miss) wary = e.Detail;
        };

        void StopHands()
        {
            if (holdLeft)  { engine.HandRelease(Hand.Left);  holdLeft = false; }
            if (holdRight) { engine.HandRelease(Hand.Right); holdRight = false; }
            if (pouring) { engine.HandRelease(Hand.Right); pouring = false; }
            if (drawing) { engine.Channel(false); drawing = false; }
        }

        bool armedOnce = false;
        for (float t = 0f; t < MaxFightSeconds && engine.Outcome == DuelOutcome.Ongoing; t += Step)
        {
            DuelEnemy enemy = engine.Front;
            bool block = false;
            if (engine.PlayerHp < lastHp) hurt = true;
            lastHp = engine.PlayerHp;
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
                if (!flicked && seen > 0.45f && !(weapon && engine.IsArmed) && style != CasterStyle.WeaponOnly && engine.Hands.IsFree(Hand.Right) && !pouring && !drawing)
                {
                    engine.Sweep(lash++ % 2 == 0 ? CastWay.Right : CastWay.Left, Hand.Right);
                    flicked = true;
                }
                else if (!flicked && seen > 0.45f && weapon && engine.IsArmed && engine.Hands.IsFree(Hand.Right))
                {
                    engine.Bolt(Hand.Right);
                    flicked = true;
                }
            }
            else if (enemy.IsOpen)
            {
                float left = enemy.StateTimer;
                bool noticed = engine.Time - openAt >= 0.15f;
                bool spend = pours || (style == CasterStyle.DrawsAtEveryChance && engine.Energy >= 99f);
                if (!noticed) { }
                else if (holdLeft && holdRight) { if (engine.Hands.GreatReady || left <= 0.3f) { engine.HandRelease(Hand.Left); engine.HandRelease(Hand.Right); holdLeft = holdRight = false; } }
                else if (holdRight) { if (engine.Hands.GreatReady || left <= 0.3f) { engine.HandRelease(Hand.Right); holdRight = false; } }
                else if (holdLeft) { if (engine.Time - heldAt >= 0.9f || left <= 0.3f) { engine.HandRelease(Hand.Left); holdLeft = false; } }
                else if (style == CasterStyle.KindleThenPour && !pouring && !drawing && !drawFirst && wary != 11 && engine.EmpoweredSlashesLeft == 0
                         && engine.Energy >= 45f && left > 1.7f && engine.Hands.IsFree(Hand.Left))
                { engine.HandPress(Hand.Left); holdLeft = true; heldAt = engine.Time; }
                else if (style == CasterStyle.GreatCasts && !drawing && !drawFirst && engine.Energy >= 80f && left > 1.5f && engine.Hands.BothFree)
                { engine.HandPress(Hand.Left); engine.HandPress(Hand.Right); holdLeft = holdRight = true; }
                else if (style == CasterStyle.WeaponAndDraw && !drawing && engine.IsArmed && (engine.Hands.WeaponUsesLeft <= 2 || engine.Marks >= 3) && left > 1.5f && engine.Hands.IsFree(Hand.Right))
                { engine.HandPress(Hand.Right); holdRight = true; }
                else if (style == CasterStyle.WeaponAndDraw && !drawing && !engine.IsArmed && engine.Energy >= 50f) engine.Conjure();
                else if (style == CasterStyle.WeaponAndDraw && !drawing && !engine.IsArmed && left > 0.8f && engine.Hands.BothFree) drawing = engine.Channel(true);
                else if (pouring) { if (left <= 0.3f) { engine.HandRelease(Hand.Right); pouring = false; } }
                else if (drawing)
                {
                    if (left <= 0.25f || (drawFirst && engine.Hands.ChannelSeconds >= 0.55f)) { engine.Channel(false); drawing = false; drawFirst = false; }
                }
                else if (drawFirst && engine.Hands.BothFree) drawing = engine.Channel(true);
                else if (weapon && !drawing && engine.IsArmed) { if (left > 0.4f && engine.Hands.IsFree(Hand.Right)) engine.Bolt(Hand.Right); }
                else if (style == CasterStyle.WeaponOnly) { }
                else if (spend && engine.Energy >= 12.5f && left > 0.7f && engine.Hands.IsFree(Hand.Right)) { engine.HandPress(Hand.Right); pouring = true; }
                else if (style != CasterStyle.FreeCastsOnly && style != CasterStyle.Hoards && engine.Energy < (style == CasterStyle.GreatCasts ? 80f : 60f) && left > 0.8f && engine.Hands.BothFree)
                    drawing = engine.Channel(true);
                else if (engine.Hands.IsFree(Hand.Right)) engine.Sweep(lash++ % 2 == 0 ? CastWay.Right : CastWay.Left, Hand.Right);
            }
            else if (mends && holdLeft)
            {
                // The heal is gathered between strings, as soon as the blow that hurt is over.
                if (engine.Time - heldAt >= 1f) { engine.HandRelease(Hand.Left); holdLeft = false; }
            }
            else
            {
                StopHands();
                if (mends && hurt && engine.Energy >= mendCost && engine.Hands.BothFree && engine.CanAct)
                { engine.HandPress(Hand.Left); holdLeft = true; heldAt = engine.Time; hurt = false; }
                else if (weapon && !engine.IsArmed && engine.Energy >= 50f && !armedOnce) { engine.Conjure(); }
                else if (style == CasterStyle.DrawsAtEveryChance && engine.Energy < 100f && engine.Hands.BothFree) drawing = engine.Channel(true);
            }

            engine.SetBlock(block);
            engine.Tick(Step);
        }
    }
}
