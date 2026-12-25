using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Evolution;
using Fenrir.Run;
using Fenrir.Save;
using Fenrir.Traits;
using Random = System.Random;

namespace Fenrir.Tests.EditMode
{
    /// <summary>
    /// Whole runs on the shipped config, closed and reopened before and after every choice and in the
    /// middle of every fight. Each must end with the same save as the same run played in one sitting.
    /// </summary>
    public class RunResumeTests
    {
        private const float Step = 1f / 60f;
        private const int   Seeds = 12;
        private const int   AbandonedSteps = 400;
        private const int   DeathsBeforeCare = 4;     // a careless player who keeps losing starts to pay attention
        private const int   CarefulPercent = 95;
        private const int   MaxNodesEntered = 500;
        private const int   MaxFightSteps = 200000;

        private sealed class MemorySave : ISaveManager
        {
            public SaveData Current { get; set; } = new SaveData();
            public bool IsDirty { get; private set; }
            public void MarkDirty() => IsDirty = true;
            public Task SaveAsync() => Task.CompletedTask;
            public Task<bool> LoadAsync() => Task.FromResult(false);
        }

        private TraitWeightsConfig _weights;
        private EvolutionSignaturesConfig _signatures;
        private EnemyRoster _roster;
        private SpellBook _spells;

        private MemorySave _save;
        private RunController _run;
        private int _losses;

        [SetUp]
        public void SetUp()
        {
            _weights    = ConfigLoader.ParseTraitWeights(Config("TraitWeights.json"));
            _signatures = ConfigLoader.ParseEvolutionSignatures(Config("EvolutionSignatures.json"));
            _roster     = EnemyRoster.Parse(Config("EnemyDefinitions.json"));
            _spells     = SpellBook.Parse(Config("Spells.json"));
            _losses     = 0;
        }

        private static string Config(string file, [CallerFilePath] string thisFile = "")
            => File.ReadAllText(Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", "StreamingAssets", "Config", file));

        [TestCase(Element.Fire)]
        [TestCase(Element.Water)]
        [TestCase(Element.Earth)]
        [TestCase(Element.Air)]
        public void ARunClosedAndReopenedEverywhere_EndsLikeOneThatNeverWas(Element element)
        {
            for (int seed = 1; seed <= Seeds; seed++)
                Assert.AreEqual(Play(element, seed, reopening: false), Play(element, seed, reopening: true), $"seed {seed}");
            Assert.Greater(_losses, 0, "retries are part of what is compared");
        }

        // ── Playing ───────────────────────────────────────────────────────────

        private void Open(SaveData data)
        {
            _save = new MemorySave { Current = data };
            var traits = new TraitAccumulator(data.Character.Traits, _weights, new EvolutionChecker(_signatures));
            _run = new RunController(_save, traits, _roster, traits.Process, spells: _spells);
        }

        private void Reopen() => Open((SaveData)Copy(_save.Current));

        private string Play(Element element, int seed, bool reopening)
        {
            var data = new SaveData();
            data.Character.CurrentElement = element;
            Open(data);
            _run.StartNewRun(seed);

            var choices = new Random(seed);
            int skill = seed % 3 * 40;
            for (int entered = 0; !_run.IsComplete; entered++)
            {
                Assert.Less(entered, MaxNodesEntered, "the run does not end");
                if (reopening) Reopen();
                RunNode node = _run.PendingNode ?? _run.Choose(choices.Next(_run.CurrentStage.Options.Length));
                if (reopening) { Reopen(); node = _run.PendingNode; }

                bool hunting = node.Kind == NodeKind.Creature && (_save.Current.Run.InDuel || choices.Next(2) == 0);
                if (node.Kind == NodeKind.Lore)                      _run.ResolveLore(choices.Next(2) == 0);
                else if (node.Kind == NodeKind.Waystone)             _run.Rest();
                else if (node.Kind == NodeKind.Shrine)               _run.ResolveShrine();
                else if (node.Kind == NodeKind.Creature && !hunting) _run.SpareCreature();
                else Fight(node, seed * 1000 + entered, skill, reopening);
            }
            if (reopening) Reopen();
            _run.FinishRun();
            return Describe(_save.Current);
        }

        private void Fight(RunNode node, int seed, int skill, bool reopening)
        {
            _run.EnterDuel(teaching: false);
            if (reopening)
            {
                Drive(new DuelEngine(_run.BuildDuel(node), _run.HoldDuelSignal), seed + 1, skill, AbandonedSteps);
                if (seed % 2 == 0) Reopen();    // the app was closed; otherwise the player only went to the title
                node = _run.PendingNode;
            }

            int deaths = _save.Current.Run.Deaths.Sum(tally => tally.Count);
            var engine = new DuelEngine(_run.BuildDuel(node), _run.HoldDuelSignal);
            Drive(engine, seed, deaths > DeathsBeforeCare ? CarefulPercent : skill, MaxFightSteps);
            Assert.AreNotEqual(DuelOutcome.Ongoing, engine.Outcome, $"{node.Id} does not end");
            if (engine.Outcome == DuelOutcome.Lost) _losses++;
            _run.CompleteDuel(engine.Result);
        }

        /// <summary>Answers a share of the strikes and presses everything else at random.</summary>
        private static void Drive(DuelEngine engine, int seed, int skill, int steps)
        {
            var random = new Random(seed);
            for (int i = 0; i < steps && engine.Outcome == DuelOutcome.Ongoing; i++)
            {
                Act(engine, random, skill);
                engine.Tick(Step);
            }
        }

        private static void Act(DuelEngine engine, Random random, int skill)
        {
            foreach (DuelEnemy enemy in engine.Enemies)
            {
                if (enemy.SecondsToImpact > 0.13f || random.Next(100) >= skill) continue;
                if (enemy.CurrentStrike.Unblockable || random.Next(2) == 0) engine.Evade(DuelRules.EvasionFor(enemy.CurrentStrike.Side));
                else engine.SetBlock(true);
                return;
            }
            if (engine.IsBlocking && random.Next(20) == 0) engine.SetBlock(false);
            if (random.Next(6) != 0) return;

            switch (random.Next(8))
            {
                case 0: case 1: case 2: if (engine.Front.IsOpen) engine.Slash((SlashDirection)random.Next(4)); break;
                case 3: engine.Jab(); break;
                case 4: engine.AttackPress(); break;
                case 5: engine.AttackRelease(); break;
                case 6: engine.CastSpell(random.Next(3)); break;
                case 7: engine.CastUltimate(); break;
            }
        }

        // ── The save as JsonUtility sees it ───────────────────────────────────

        private static bool IsPlain(Type type) => type.IsPrimitive || type.IsEnum || type == typeof(string);

        /// <summary>The fields that reach the save file; anything else is lost when the app closes.</summary>
        private static IEnumerable<FieldInfo> SavedFields(Type type)
            => type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                   .Where(f => !f.IsDefined(typeof(NonSerializedAttribute))
                               && (f.IsPublic || f.IsDefined(typeof(SerializeField))));

        private static object Copy(object source)
        {
            if (source == null || IsPlain(source.GetType())) return source;
            (source as ISerializationCallbackReceiver)?.OnBeforeSerialize();
            object copy = Activator.CreateInstance(source.GetType());
            if (source is IList items)
            {
                foreach (object item in items) ((IList)copy).Add(Copy(item));
                return copy;
            }
            foreach (FieldInfo field in SavedFields(source.GetType())) field.SetValue(copy, Copy(field.GetValue(source)));
            (copy as ISerializationCallbackReceiver)?.OnAfterDeserialize();
            return copy;
        }

        private static string Describe(object value)
        {
            if (value == null) return "null";
            if (value is float number) return number.ToString("F3");
            if (IsPlain(value.GetType())) return value.ToString();
            (value as ISerializationCallbackReceiver)?.OnBeforeSerialize();
            if (value is IList items) return "[" + string.Join(", ", items.Cast<object>().Select(Describe)) + "]";
            return "{" + string.Join(", ", SavedFields(value.GetType())
                .Where(f => !f.Name.EndsWith("Utc"))
                .Select(f => f.Name + ": " + Describe(f.GetValue(value)))) + "}";
        }
    }
}
