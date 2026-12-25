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
        private readonly SpellBook _spells;
        private readonly List<BehaviorEvent> _duelSignals = new();

        /// <summary>Raised with the new level each time the run gains one.</summary>
        public event Action<int> LeveledUp;

        /// <param name="spells">Spells.json; without it duels have no spells.</param>
        public RunController(ISaveManager save, ITraitAccumulator accumulator, EnemyRoster roster,
                             Action<BehaviorEvent> emit, RunStage[] stages = null, SpellBook spells = null)
        {
            _save        = save;
            _accumulator = accumulator;
            _roster      = roster;
            _emit        = emit ?? (_ => { });
            _stages      = stages ?? RunPath.Build();
            _spells      = spells;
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
        public int      PlayerLevel  => Run.Level;
        public float    Xp           => Run.Xp;
        public float    PlayerMaxHp  => PlayerBuild.MaxHp(Run.Level);
        /// <summary>Total XP at which the next level arrives.</summary>
        public float    XpForNextLevel => PlayerBuild.XpForLevel(Run.Level + 1);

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
            run.InDuel     = false;
            run.Forgiven   = false;
            run.Level      = GameConfig.PlayerStartLevel;
            run.Xp         = 0f;
            run.PlayerHp   = PlayerBuild.MaxHp(run.Level);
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
            foreach (Func<BehaviorEvent> signal in node.OnChosen)
                _emit(signal());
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
            if (read && node != null)
                foreach (Func<BehaviorEvent> signal in node.OnRead) _emit(signal());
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
            Run.PlayerHp = PlayerMaxHp;
            _emit(new ExtendedSafeZoneEvent());
            Advance();
        }

        // ── Combat ────────────────────────────────────────────────────────────

        /// <summary>
        /// The sink for a duel's trait signals. They are held until the duel ends: a fight closed
        /// midway is fought again from the start, so what happened in it must leave no trace.
        /// </summary>
        public void HoldDuelSignal(BehaviorEvent signal) => _duelSignals.Add(signal);

        private void ReleaseDuelSignals()
        {
            foreach (BehaviorEvent signal in _duelSignals) _emit(signal);
            _duelSignals.Clear();
        }

        /// <summary>Losing the pending fight starts it over without counting, and its wounds do not last.</summary>
        public bool FightIsForgiven => Run.Forgiven;

        /// <summary>
        /// Marks the pending fight as begun, so a resumed run goes back to it. A first fight begun with
        /// the lesson unfinished stays forgiven after that: the last step is often done long before the win.
        /// </summary>
        /// <param name="teaching">The lesson is still unfinished as this attempt starts.</param>
        public void EnterDuel(bool teaching)
        {
            Run.InDuel = true;
            if (teaching && Run.StageIndex == 0) Run.Forgiven = true;
            _save.MarkDirty();
        }

        /// <summary>The player skipped the lesson, and the forgiveness with it.</summary>
        public void EndForgiveness()
        {
            Run.Forgiven = false;
            _save.MarkDirty();
        }

        public DuelSetup BuildDuel(RunNode node)
        {
            _duelSignals.Clear();
            Element element = Character.CurrentElement;
            var setup = new DuelSetup
            {
                PlayerElement = element,
                PlayerLevel   = Run.Level,
                PlayerForm    = Character.CurrentEvolution ?? "",
                PlayerHp      = Run.PlayerHp,
                PlayerMaxHp   = PlayerMaxHp,
                ScaleToBuild  = true,
                // Varies by stage and by attempt so a retried fight does not replay identically.
                Seed          = unchecked(Run.Seed * 31 + Run.StageIndex * 7 + TotalDeaths()),
            };

            foreach (string id in node.EnemyIds)
            {
                EnemyDefinition definition = _roster.Get(id);
                int level = node.EnemyLevel > 0 ? node.EnemyLevel : definition.Level;
                setup.AddEnemy(definition, level, DifficultyScale.DefaultRank(definition, node.EnemyIds.Length));
                setup.PriorDeathsByEnemyId[id] = Tally(Run.Deaths, id);
            }

            if (FormLibrary.TryGet(setup.PlayerForm, out FormLibrary.Form form))
            {
                setup.StrongAgainst.AddRange(FormLibrary.StrongAgainst(form.Family));
                setup.WeakAgainst.AddRange(FormLibrary.WeakAgainst(form.Family));
            }

            if (_spells != null)
            {
                setup.Spells.AddRange(_spells.ForElement(element, setup.PlayerForm));
                setup.Ultimate = _spells.UltimateFor(element);
            }
            return setup;
        }

        /// <summary>
        /// Applies a finished duel. A win advances the path. A loss keeps the player on the
        /// same stage, to retry the fight at the health it was entered with; only waystones heal.
        /// A forgiven loss changes nothing at all.
        /// </summary>
        public void CompleteDuel(DuelResult result)
        {
            if (result.Outcome == DuelOutcome.Ongoing) return;
            if (Run.Forgiven && result.Outcome == DuelOutcome.Lost)
            {
                _duelSignals.Clear();
                return;
            }
            ReleaseDuelSignals();

            if (result.Outcome == DuelOutcome.Won)
            {
                // Set first: a level gained from this stage adds its health on top.
                Run.PlayerHp = Run.Forgiven ? PlayerMaxHp : result.PlayerHp;
                // Only a won fight counts its kills: a lost one resets, and its enemies return.
                foreach (string id in result.KilledEnemyIds)
                {
                    int kills = Increment(Run.Kills, id);
                    if (kills == GameConfig.KillsForHuntedRepeat) _emit(new CreatureHuntedRepeatEvent());
                }
                if (PendingNode?.Kind == NodeKind.Creature) _emit(new CreatureHuntedEvent());

                // Winning clears the pattern-failure count for everything beaten in this fight.
                foreach (string id in result.KilledEnemyIds) Reset(Run.Deaths, id);
                Run.InDuel = Run.Forgiven = false;
                Advance();
                return;
            }

            // Winning clears the count, so this is the number of deaths in this fight.
            int deaths = Increment(Run.Deaths, result.KilledById);
            float least = Math.Min(1f, GameConfig.RetryMinHealthShare + GameConfig.RetryMinHealthPerDeath * (deaths - 1));
            Run.PlayerHp = Math.Max(Run.PlayerHp, least * PlayerMaxHp);
            _save.MarkDirty();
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

        // ── Level ─────────────────────────────────────────────────────────────

        /// <summary>Adds XP and applies any levels it completes; each level's extra health arrives with it.</summary>
        public void AwardXp(float amount)
        {
            if (amount <= 0f) return;
            Run.Xp += amount;
            while (Run.Xp >= PlayerBuild.XpForLevel(Run.Level + 1))
            {
                float before = PlayerMaxHp;
                Run.Level++;
                Run.PlayerHp += PlayerMaxHp - before;
                LeveledUp?.Invoke(Run.Level);
            }
            _save.MarkDirty();
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private void Advance()
        {
            AwardXp(GameConfig.XpPerStage);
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
