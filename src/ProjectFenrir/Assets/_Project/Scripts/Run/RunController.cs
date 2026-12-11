using System;
using System.Collections.Generic;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Evolution;
using Fenrir.Save;
using Fenrir.Traits;

namespace Fenrir.Run
{
    public enum ShrineOutcome { Evolved, Silent, AlreadyAnswered }

    public readonly struct ShrineResult
    {
        public readonly ShrineOutcome Outcome;
        public readonly string EvolutionId;
        public readonly string JournalLine;

        public ShrineResult(ShrineOutcome outcome, string evolutionId, string journalLine)
        {
            Outcome     = outcome;
            EvolutionId = evolutionId;
            JournalLine = journalLine;
        }
    }

    /// <summary>
    /// Owns the rules of a run: which stage the player is on, what each choice does to the
    /// save and to the trait signals, and how a run starts and ends. Screens call into this;
    /// it never touches a screen. No UnityEngine dependency.
    /// </summary>
    public sealed class RunController
    {
        private readonly ISaveManager _save;
        private readonly ITraitAccumulator _accumulator;
        private readonly EnemyRoster _roster;
        private readonly Action<BehaviorEvent> _emit;
        private readonly RunStage[] _stages;

        public RunController(ISaveManager save, ITraitAccumulator accumulator, EnemyRoster roster,
                             Action<BehaviorEvent> emit, RunStage[] stages = null)
        {
            _save        = save;
            _accumulator = accumulator;
            _roster      = roster;
            _emit        = emit ?? (_ => { });
            _stages      = stages ?? RunPath.Build();
        }

        private RunData       Run       => _save.Current.Run;
        private CharacterData Character => _save.Current.Character;

        public IReadOnlyList<RunStage> Stages => _stages;
        public bool     HasActiveRun => Run.Active;
        public bool     IsComplete   => Run.Active && Run.StageIndex >= _stages.Length;
        public int      StageIndex   => Run.StageIndex;
        public RunStage CurrentStage => Run.StageIndex < _stages.Length ? _stages[Run.StageIndex] : null;
        public float    PlayerHp     => Run.PlayerHp;
        public bool     HasEvolved   => !string.IsNullOrEmpty(Character.CurrentEvolution);

        // ── Run lifecycle ─────────────────────────────────────────────────────

        /// <summary>
        /// Begins a fresh run: neutral traits, no form, full health. The element is not
        /// touched; it belongs to the slot seed and is set once at Awakening.
        /// </summary>
        public void StartNewRun(int seed)
        {
            RunData run = Run;
            run.Active     = true;
            run.Number    += 1;
            run.Seed       = seed;
            run.StageIndex = 0;
            run.PendingNodeId = "";
            run.PlayerHp   = GameConfig.PlayerMaxHp;
            run.Kills.Clear();
            run.Deaths.Clear();
            run.Choices.Clear();

            Character.CurrentEvolution = "";
            Character.Traits = TraitProfile.Neutral();
            _accumulator.Rebind(Character.Traits);
            _save.MarkDirty();
        }

        /// <summary>Closes a finished run and records what the player became. Returns the form id, or "" if unevolved.</summary>
        public string FinishRun()
        {
            if (!Run.Active) return "";

            string form = Character.CurrentEvolution ?? "";
            CodexData codex = _save.Current.Codex;
            codex.RunsCompleted++;
            if (form.Length == 0) codex.RunsUnevolved++;
            else if (!codex.Forms.Contains(form)) codex.Forms.Add(form);

            Run.Active = false;
            _save.MarkDirty();
            return form;
        }

        // ── Entering a node ───────────────────────────────────────────────────

        /// <summary>
        /// The node the player had already committed to when the game was last closed, or null.
        /// Re-entering it must not call <see cref="Choose"/> again: that would repeat its signals.
        /// </summary>
        public RunNode PendingNode
        {
            get
            {
                RunStage stage = CurrentStage;
                if (stage == null || string.IsNullOrEmpty(Run.PendingNodeId)) return null;
                foreach (RunNode node in stage.Options)
                    if (node.Id == Run.PendingNodeId) return node;
                return null;
            }
        }

        /// <summary>Commits to one option of the current stage and fires its entry signals.</summary>
        public RunNode Choose(int optionIndex)
        {
            RunStage stage = CurrentStage ?? throw new InvalidOperationException("The run has no stages left.");
            if (optionIndex < 0 || optionIndex >= stage.Options.Length)
                throw new ArgumentOutOfRangeException(nameof(optionIndex));

            RunNode node = stage.Options[optionIndex];
            Run.PendingNodeId = node.Id;
            Run.Choices.Add(node.Id);
            foreach (Func<BehaviorEvent> signal in node.OnChosen) _emit(signal());
            _save.MarkDirty();
            return node;
        }

        // ── Non-combat nodes ──────────────────────────────────────────────────

        /// <summary>Lore object: reading fires the signal; walking on does nothing.</summary>
        public void ResolveLore(bool read)
        {
            RunNode node = PendingNode;
            bool alreadyRead = node != null && node.ReadOnEntry;
            if (read && !alreadyRead) _emit(new LoreObjectReadEvent());
            Advance();
        }

        /// <summary>Creature left alone. Hunting it instead is a fight; see BuildDuel.</summary>
        public void SpareCreature()
        {
            _emit(new CreatureSparedEvent());
            Advance();
        }

        public void Rest()
        {
            Run.PlayerHp = GameConfig.PlayerMaxHp;
            _emit(new ExtendedSafeZoneEvent());
            Advance();
        }

        // ── Combat ────────────────────────────────────────────────────────────

        public DuelSetup BuildDuel(RunNode node)
        {
            var setup = new DuelSetup
            {
                PlayerElement = Character.CurrentElement,
                PlayerHp      = Run.PlayerHp,
                PlayerMaxHp   = GameConfig.PlayerMaxHp,
                // Varies by stage and by attempt so a retried fight does not replay identically.
                Seed          = unchecked(Run.Seed * 31 + Run.StageIndex * 7 + TotalDeaths()),
            };

            foreach (string id in node.EnemyIds)
            {
                setup.Enemies.Add(_roster.Get(id));
                setup.PriorDeathsByEnemyId[id] = Tally(Run.Deaths, id);
            }
            return setup;
        }

        /// <summary>
        /// Applies a finished duel. A win advances the path. A loss keeps the player on the
        /// same stage with full health: they wake at the last waystone and the fight resets.
        /// </summary>
        public void CompleteDuel(DuelResult result)
        {
            if (result.Outcome == DuelOutcome.Won)
            {
                // Only a won fight counts its kills: a lost one resets, and its enemies return.
                foreach (string id in result.KilledEnemyIds)
                {
                    int kills = Increment(Run.Kills, id);
                    if (kills == GameConfig.KillsForHuntedRepeat) _emit(new CreatureHuntedRepeatEvent());
                }

                Run.PlayerHp = result.PlayerHp;
                // Winning clears the pattern-failure count for everything beaten in this fight.
                foreach (string id in result.KilledEnemyIds) Reset(Run.Deaths, id);
                Advance();
                return;
            }

            if (result.Outcome == DuelOutcome.Lost)
            {
                Increment(Run.Deaths, result.KilledById);
                Run.PlayerHp = GameConfig.PlayerMaxHp;
                _save.MarkDirty();
            }
        }

        // ── Shrine ────────────────────────────────────────────────────────────

        /// <summary>
        /// Touching a shrine. The best-fitting eligible signature wins and is permanent for
        /// the run; with none eligible the shrine stays silent and leaves only a journal hint.
        /// </summary>
        public ShrineResult ResolveShrine()
        {
            ShrineResult result;

            if (HasEvolved)
            {
                result = new ShrineResult(ShrineOutcome.AlreadyAnswered, Character.CurrentEvolution,
                                          FormLibrary.ShrineAnsweredLine);
            }
            else
            {
                EvolutionCandidate[] candidates = _accumulator.CheckEligibility(Character.CurrentElement);
                if (candidates == null || candidates.Length == 0)
                {
                    result = new ShrineResult(ShrineOutcome.Silent, "", FormLibrary.ShrineSilentLine);
                    AddJournalEntry(result.JournalLine);
                }
                else
                {
                    string id = candidates[0].EvolutionId;
                    Character.CurrentEvolution = id;
                    _accumulator.Profile.ApplyEvolutionCarryover();

                    string line = FormLibrary.TryGet(id, out FormLibrary.Form form) ? form.JournalLine : "";
                    if (line.Length > 0) AddJournalEntry(line);

                    _emit(new EvolutionCompleteEvent { EvolutionId = id });
                    result = new ShrineResult(ShrineOutcome.Evolved, id, line);
                }
            }

            Advance();
            return result;
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private void Advance()
        {
            Run.StageIndex++;
            Run.PendingNodeId = "";
            _save.MarkDirty();
        }

        private void AddJournalEntry(string line)
        {
            if (!Character.JournalEntries.Contains(line)) Character.JournalEntries.Add(line);
        }

        private int TotalDeaths()
        {
            int total = 0;
            foreach (EnemyTally tally in Run.Deaths) total += tally.Count;
            return total;
        }

        private static int Tally(List<EnemyTally> list, string id)
        {
            foreach (EnemyTally tally in list)
                if (tally.EnemyId == id) return tally.Count;
            return 0;
        }

        private static int Increment(List<EnemyTally> list, string id)
        {
            foreach (EnemyTally tally in list)
                if (tally.EnemyId == id) return ++tally.Count;

            list.Add(new EnemyTally { EnemyId = id, Count = 1 });
            return 1;
        }

        private static void Reset(List<EnemyTally> list, string id)
        {
            foreach (EnemyTally tally in list)
                if (tally.EnemyId == id) tally.Count = 0;
        }
    }
}
