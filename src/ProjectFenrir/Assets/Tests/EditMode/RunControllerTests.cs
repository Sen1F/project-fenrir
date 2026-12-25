using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Entities.Player;
using Fenrir.Evolution;
using Fenrir.Run;
using Fenrir.Save;
using Fenrir.Traits;

namespace Fenrir.Tests.EditMode
{
    public class RunControllerTests
    {
        private sealed class MemorySave : ISaveManager
        {
            public SaveData Current { get; } = new SaveData();
            public bool IsDirty { get; private set; }
            public void MarkDirty() => IsDirty = true;
            public Task SaveAsync() => Task.CompletedTask;
            public Task<bool> LoadAsync() => Task.FromResult(false);
        }

        private MemorySave _save;
        private TraitAccumulator _accumulator;
        private List<BehaviorEvent> _emitted;
        private RunController _run;

        [SetUp]
        public void SetUp()
        {
            _save = new MemorySave();
            _save.Current.Character.CurrentElement = Element.Fire;
            _emitted = new List<BehaviorEvent>();

            var signatures = new EvolutionSignaturesConfig();
            signatures.Signatures["inferno"] = new EvolutionSignature
            {
                Element = "Fire",
                Thresholds = { ["Aggression"] = new TraitThreshold { Min = 60f } },
            };
            signatures.Signatures["plasma"] = new EvolutionSignature
            {
                Element = "Fire",
                Thresholds = { ["Wisdom"] = new TraitThreshold { Min = 60f } },
            };

            _accumulator = new TraitAccumulator(_save.Current.Character.Traits, new TraitWeightsConfig(),
                                                new EvolutionChecker(signatures));
            _run = new RunController(_save, _accumulator, Roster(), evt =>
            {
                _emitted.Add(evt);
                _accumulator.Process(evt);
            });
            _run.StartNewRun(seed: 11);
        }

        private static EnemyRoster Roster()
        {
            var roster = new EnemyRoster();
            foreach (string id in new[] { RunPath.WolfId, RunPath.SpriteId, RunPath.StagId,
                                          RunPath.RevenantId, RunPath.WispId, RunPath.BossId })
            {
                roster.Add(new EnemyDefinition
                {
                    Id = id, DisplayName = id, Element = Element.Fire, MaxHealth = 30f, BaseAttack = 10f,
                    MoveSpeed = 4.5f, Behaviours = new[] { "Lunge" }, IsBoss = id == RunPath.BossId,
                });
            }
            return roster;
        }

        private int Count<T>() where T : BehaviorEvent => _emitted.FindAll(e => e is T).Count;

        private static DuelResult Win(float hp, params string[] killed)
        {
            var result = new DuelResult { Outcome = DuelOutcome.Won, PlayerHp = hp };
            result.KilledEnemyIds.AddRange(killed);
            return result;
        }

        private static DuelResult Loss(string killedBy)
            => new DuelResult { Outcome = DuelOutcome.Lost, DeathType = PlayerDeathType.Overwhelmed, KilledById = killedBy };

        private RunNode EnterStage(int index, int option = 0)
        {
            _save.Current.Run.StageIndex = index;
            return _run.Choose(option);
        }

        private int StageOf(string nodeId, out int option)
        {
            for (int i = 0; i < _run.Stages.Count; i++)
                for (int j = 0; j < _run.Stages[i].Options.Length; j++)
                    if (_run.Stages[i].Options[j].Id == nodeId) { option = j; return i; }
            option = -1;
            return -1;
        }

        private RunNode Enter(string nodeId)
        {
            int stage = StageOf(nodeId, out int option);
            Assert.GreaterOrEqual(stage, 0, $"no node '{nodeId}' on the path");
            return EnterStage(stage, option);
        }

        // ── Path integrity ────────────────────────────────────────────────────

        [Test]
        public void EveryEnemyOnThePath_ExistsInTheRoster()
        {
            EnemyRoster roster = Roster();
            foreach (RunStage stage in _run.Stages)
                foreach (RunNode node in stage.Options)
                    foreach (string id in node.EnemyIds)
                        Assert.IsTrue(roster.TryGet(id, out _), $"{node.Id} references unknown enemy '{id}'");
        }

        [Test]
        public void NodeIds_AreUnique_AndFightsHaveEnemies()
        {
            var seen = new HashSet<string>();
            foreach (RunStage stage in _run.Stages)
            {
                Assert.GreaterOrEqual(stage.Options.Length, 1);
                Assert.LessOrEqual(stage.Options.Length, 2);
                foreach (RunNode node in stage.Options)
                {
                    Assert.IsTrue(seen.Add(node.Id), $"duplicate node id '{node.Id}'");
                    if (node.Kind == NodeKind.Fight || node.Kind == NodeKind.Boss || node.Kind == NodeKind.Creature)
                        Assert.Greater(node.EnemyIds.Length, 0, $"{node.Id} has no enemy");
                }
            }
        }

        [Test]
        public void ThePath_HasTwelveStages_WithAShrineAfterTheAshwoodWaystone_AndOneBeforeTheBoss()
        {
            Assert.AreEqual(12, _run.Stages.Count);
            Assert.AreEqual(StageOf("waystone_ashwood", out _) + 1, StageOf("shrine_ashwood", out _));
            Assert.Less(StageOf("shrine_ravine", out _), StageOf("boss_emberlord", out _));

            int shrines = 0;
            foreach (RunStage stage in _run.Stages)
                if (stage.Options[0].Kind == NodeKind.Shrine) shrines++;
            Assert.AreEqual(2, shrines);
        }

        [Test]
        public void EveryFormInTheLibrary_HasANameAndAJournalLine()
        {
            foreach (string id in FormLibrary.AllIds)
            {
                Assert.IsTrue(FormLibrary.TryGet(id, out FormLibrary.Form form));
                Assert.IsFalse(string.IsNullOrEmpty(form.Name));
                Assert.IsFalse(string.IsNullOrEmpty(form.JournalLine));
            }
        }

        [Test]
        public void EveryCommonElement_HasThreeForms()
        {
            foreach (Element element in new[] { Element.Fire, Element.Water, Element.Earth, Element.Air })
                Assert.AreEqual(3, FormLibrary.IdsFor(element).Count, element.ToString());
        }

        [Test]
        public void PendingNode_IsSetByChoosing_AndClearedByResolving()
        {
            Assert.IsNull(_run.PendingNode);

            RunNode node = Enter("lore_tree");
            Assert.AreEqual(node.Id, _run.PendingNode.Id);

            _run.ResolveLore(read: false);
            Assert.IsNull(_run.PendingNode);
        }

        // ── Lifecycle ─────────────────────────────────────────────────────────

        [Test]
        public void StartNewRun_ResetsTraitsFormAndProgress_ButKeepsElement()
        {
            _accumulator.Profile.Set(TraitKey.Aggression, 90f);
            _save.Current.Character.CurrentEvolution = "inferno";
            _save.Current.Run.StageIndex = 5;
            _save.Current.Run.PlayerHp = 12f;

            _run.StartNewRun(seed: 12);

            Assert.AreEqual(GameConfig.TraitNeutral, _accumulator.Profile.Get(TraitKey.Aggression), 0.001f);
            Assert.AreEqual("", _save.Current.Character.CurrentEvolution);
            Assert.AreEqual(0, _run.StageIndex);
            Assert.AreEqual(GameConfig.PlayerMaxHp, _run.PlayerHp, 0.001f);
            Assert.AreEqual(Element.Fire, _save.Current.Character.CurrentElement);
            Assert.AreEqual(2, _save.Current.Run.Number);
        }

        [Test]
        public void StartNewRun_KeepsTheAccumulatorPointedAtTheSavedProfile()
        {
            // Regression guard: the saved profile and the one receiving signals must be the same object.
            _run.StartNewRun(seed: 13);
            _accumulator.Process(new HeavyAttackLandedEvent());

            Assert.Greater(_save.Current.Character.Traits.Get(TraitKey.Aggression), GameConfig.TraitNeutral);
        }

        [Test]
        public void FinishRun_RecordsTheFormOnce()
        {
            _save.Current.Character.CurrentEvolution = "inferno";
            Assert.AreEqual("inferno", _run.FinishRun());
            Assert.IsFalse(_run.HasActiveRun);

            _run.StartNewRun(seed: 14);
            _save.Current.Character.CurrentEvolution = "inferno";
            _run.FinishRun();

            Assert.AreEqual(1, _save.Current.Codex.Forms.Count);
            Assert.AreEqual(2, _save.Current.Codex.RunsCompleted);
            Assert.AreEqual(0, _save.Current.Codex.RunsUnevolved);
        }

        [Test]
        public void FinishRun_Unevolved_IsCounted()
        {
            Assert.AreEqual("", _run.FinishRun());
            Assert.AreEqual(1, _save.Current.Codex.RunsUnevolved);
            Assert.AreEqual(0, _save.Current.Codex.Forms.Count);
        }

        [Test]
        public void ARunThatMeetsNoSignature_FinishesUnchanged_AndTheCodexCountsIt()
        {
            Enter("shrine_ashwood");
            Assert.AreEqual(ShrineOutcome.Silent, _run.ResolveShrine().Outcome);
            Enter("shrine_ravine");
            Assert.AreEqual(ShrineOutcome.Silent, _run.ResolveShrine().Outcome);
            Enter("boss_emberlord");
            _run.CompleteDuel(Win(50f, RunPath.BossId));

            Assert.IsTrue(_run.IsComplete);
            Assert.AreEqual("", _run.FinishRun());
            Assert.AreEqual(1, _save.Current.Codex.RunsUnevolved);
            Assert.AreEqual(1, _save.Current.Codex.RunsCompleted);
        }

        // ── The forgiven first fight ──────────────────────────────────────────

        [Test]
        public void AForgivenLoss_LeavesNoTrace()
        {
            Enter("threshold_wolf");
            _run.EnterDuel(teaching: true);
            _run.HoldDuelSignal(new DeathOverwhelmedEvent());
            _run.CompleteDuel(Loss(RunPath.WolfId));

            Assert.IsTrue(_run.FightIsForgiven);
            Assert.AreEqual(0, Count<DeathOverwhelmedEvent>());
            Assert.AreEqual(0, _save.Current.Run.Deaths.Count);
            Assert.AreEqual("threshold_wolf", _run.PendingNode.Id);
        }

        [Test]
        public void TheFirstFight_StaysForgiven_WhenTheLessonEndsBeforeTheFightIsWon()
        {
            Enter("threshold_wolf");
            _run.EnterDuel(teaching: true);
            _run.CompleteDuel(Loss(RunPath.WolfId));

            // Every step was done in the lost attempt, so nothing is left to teach in this one.
            _run.EnterDuel(teaching: false);
            Assert.IsTrue(_run.FightIsForgiven);
            _run.CompleteDuel(Loss(RunPath.WolfId));
            Assert.AreEqual(0, _save.Current.Run.Deaths.Count);

            _run.EnterDuel(teaching: false);
            _run.CompleteDuel(Win(20f, RunPath.WolfId));
            Assert.AreEqual(_run.PlayerMaxHp, _run.PlayerHp, 0.001f, "its wounds do not last");
            Assert.IsFalse(_run.FightIsForgiven);
        }

        [Test]
        public void ASkippedLesson_AndLaterFights_AreNotForgiven()
        {
            Enter("threshold_wolf");
            _run.EnterDuel(teaching: true);
            _run.EndForgiveness();
            _run.CompleteDuel(Loss(RunPath.WolfId));
            Assert.AreEqual(1, _save.Current.Run.Deaths.Count);

            Enter("ashwood_sprite");
            _run.EnterDuel(teaching: true);
            Assert.IsFalse(_run.FightIsForgiven);
        }

        [Test]
        public void ANewRun_IsNotForgiven_ByTheOneBefore()
        {
            Enter("threshold_wolf");
            _run.EnterDuel(teaching: true);
            _run.StartNewRun(seed: 12);
            Enter("threshold_wolf");
            _run.EnterDuel(teaching: false);
            Assert.IsFalse(_run.FightIsForgiven);
        }

        // ── Save from an older version ────────────────────────────────────────

        [Test]
        public void AnOlderSave_LosesOnlyItsRunInProgress()
        {
            SaveData old = _save.Current;
            old.Version = "0.2.0";
            old.Run.StageIndex = 11;
            old.Run.PendingNodeId = "shrine_sanctum";
            old.Character.HasAwakened = true;
            old.Character.RerollUsed = true;
            old.Character.CurrentEvolution = "inferno";
            old.Character.Traits.Set(TraitKey.Aggression, 90f);
            old.Character.JournalEntries.Add("a line");
            old.Codex.Forms.Add("inferno");
            old.Codex.RunsCompleted = 4;

            old.Upgrade();

            Assert.AreEqual(SaveData.CurrentVersion, old.Version);
            Assert.IsFalse(old.Run.Active);
            Assert.AreEqual(0, old.Run.StageIndex);
            Assert.AreEqual(1, old.Run.Number, "the run count goes on");
            Assert.AreEqual("", old.Character.CurrentEvolution);
            Assert.AreEqual(GameConfig.TraitNeutral, old.Character.Traits.Get(TraitKey.Aggression), 0.001f);
            Assert.AreEqual(Element.Fire, old.Character.CurrentElement);
            Assert.IsTrue(old.Character.HasAwakened && old.Character.RerollUsed);
            Assert.AreEqual(1, old.Character.JournalEntries.Count);
            Assert.AreEqual(1, old.Codex.Forms.Count);
            Assert.AreEqual(4, old.Codex.RunsCompleted);
        }

        [Test]
        public void ACurrentSave_KeepsItsRun()
        {
            Enter("fields_revenant");
            _save.Current.Upgrade();
            Assert.IsTrue(_run.HasActiveRun);
            Assert.AreEqual("fields_revenant", _run.PendingNode.Id);
        }

        // ── Nodes ─────────────────────────────────────────────────────────────

        [Test]
        public void ReadingLore_FiresTheSignal_WalkingOnDoesNot()
        {
            Enter("lore_tree");
            int stage = _run.StageIndex;
            _run.ResolveLore(read: true);
            Assert.AreEqual(1, Count<LoreObjectReadEvent>());
            Assert.AreEqual(stage + 1, _run.StageIndex);

            Enter("lore_camp");
            _run.ResolveLore(read: false);
            Assert.AreEqual(1, Count<LoreObjectReadEvent>());
        }

        [Test]
        public void SparingTheStag_FiresMercySignal()
        {
            Enter("creature_stag");
            _run.SpareCreature();
            Assert.AreEqual(1, Count<CreatureSparedEvent>());
        }

        [Test]
        public void PressingOnAtNight_FiresNightAndDangerSignals()
        {
            Enter("night_wisp");
            Assert.AreEqual(1, Count<NightExplorationEvent>());
            Assert.AreEqual(1, Count<ExtendedDangerZoneEvent>());
        }

        [Test]
        public void HiddenPath_FiresSecretSignalOnEntry()
        {
            Enter("lore_doctrine");
            Assert.AreEqual(1, Count<SecretAreaDiscoveredEvent>());
        }

        [TestCase(true)]
        [TestCase(false)]
        public void HiddenPath_CountsAsReadOnEntry_AndReadingDoesNotRepeatIt(bool read)
        {
            Enter("lore_doctrine");
            Assert.AreEqual(1, Count<LoreObjectReadEvent>());

            _run.ResolveLore(read);
            Assert.AreEqual(1, Count<LoreObjectReadEvent>());
            Assert.AreEqual(1, Count<SecretAreaDiscoveredEvent>());
        }

        [TestCase("lore_tree", false)]
        [TestCase("wait_for_dawn", false)]
        [TestCase("lore_doctrine", false)]
        [TestCase("threshold_pack", true)]
        [TestCase("night_wisp", true)]
        [TestCase("fields_pack", true)]
        public void AForkWithAWayAroundAFight_SaysWhetherTheFightWasTaken(string nodeId, bool sought)
        {
            Enter(nodeId);
            Assert.AreEqual(sought ? 1 : 0, Count<FightSoughtEvent>());
            Assert.AreEqual(sought ? 0 : 1, Count<FightAvoidedEvent>());
        }

        [Test]
        public void TheCamp_CountsOnlyWhenRead_AndTheTreeWhenApproached()
        {
            Enter("lore_camp");
            _run.ResolveLore(read: false);
            Assert.AreEqual(0, Count<CampReadEvent>());
            Enter("lore_camp");
            _run.ResolveLore(read: true);
            Assert.AreEqual(1, Count<CampReadEvent>());

            Enter("lore_tree");
            Assert.AreEqual(1, Count<PathLeftEvent>());
        }

        [Test]
        public void HuntingTheStag_CostsMercy_OnceItIsDead()
        {
            Enter("creature_stag");
            _run.CompleteDuel(Loss(RunPath.StagId));
            Assert.AreEqual(0, Count<CreatureHuntedEvent>());

            _run.CompleteDuel(Win(50f, RunPath.StagId));
            Assert.AreEqual(1, Count<CreatureHuntedEvent>());
            Assert.Less(_accumulator.Profile.Get(TraitKey.Mercy), GameConfig.TraitNeutral);
        }

        [Test]
        public void DirectPath_FiresNoHiddenPathSignals()
        {
            Enter("fields_pack");
            Assert.AreEqual(0, Count<SecretAreaDiscoveredEvent>());
            Assert.AreEqual(0, Count<LoreObjectReadEvent>());
        }

        [Test]
        public void Resting_RestoresHealth()
        {
            _save.Current.Run.PlayerHp = 7f;
            Enter("waystone_ashwood");
            _run.Rest();

            Assert.AreEqual(_run.PlayerMaxHp, _run.PlayerHp, 0.001f);
            Assert.AreEqual(1, Count<ExtendedSafeZoneEvent>());
        }

        // ── Combat bookkeeping ────────────────────────────────────────────────

        [Test]
        public void BuildDuel_CarriesHealthElementAndPriorDeaths()
        {
            _save.Current.Run.PlayerHp = 40f;
            RunNode node = Enter("threshold_wolf");
            _run.CompleteDuel(Loss(RunPath.WolfId));
            _save.Current.Run.PlayerHp = 40f;

            DuelSetup setup = _run.BuildDuel(node);
            Assert.AreEqual(40f, setup.PlayerHp, 0.001f);
            Assert.AreEqual(Element.Fire, setup.PlayerElement);
            Assert.AreEqual(1, setup.Enemies.Count);
            Assert.AreEqual(1, setup.PriorDeathsByEnemyId[RunPath.WolfId]);
        }

        [Test]
        public void Winning_AdvancesAndKeepsRemainingHealth()
        {
            Enter("threshold_wolf");
            int stage = _run.StageIndex;
            _run.CompleteDuel(Win(63f, RunPath.WolfId));

            Assert.AreEqual(stage + 1, _run.StageIndex);
            // The first stage is also the first level, which adds its health on top.
            Assert.AreEqual(63f + GameConfig.PlayerMaxHpPerLevel, _run.PlayerHp, 0.001f);
        }

        [Test]
        public void Losing_StaysOnTheStage_AtTheHealthTheFightWasEnteredWith()
        {
            RunNode node = Enter("threshold_wolf");
            _save.Current.Run.PlayerHp = 60f;
            int stage = _run.StageIndex;
            _run.CompleteDuel(Loss(RunPath.WolfId));

            Assert.AreEqual(stage, _run.StageIndex);
            Assert.AreEqual(60f, _run.PlayerHp, 0.001f);
            Assert.AreEqual(60f, _run.BuildDuel(node).PlayerHp, 0.001f);
            Assert.IsTrue(_run.HasActiveRun, "death must not end the run");
        }

        [Test]
        public void LosingAfterLimpingIn_RetriesAtTheMinimumShare_SoTheRunCannotGetStuck()
        {
            _run.AwardXp(4.5f);   // level 4
            Enter("threshold_wolf");
            _save.Current.Run.PlayerHp = 1f;
            _run.CompleteDuel(Loss(RunPath.WolfId));
            Assert.AreEqual(GameConfig.RetryMinHealthShare * PlayerBuild.MaxHp(4), _run.PlayerHp, 0.001f);

            for (int i = 0; i < 20; i++) _run.CompleteDuel(Loss(RunPath.WolfId));
            Assert.AreEqual(PlayerBuild.MaxHp(4), _run.PlayerHp, 0.001f, "the least share rises with each death, up to full");
        }

        [Test]
        public void WinningAgainstAnEnemy_ClearsItsDeathCount()
        {
            RunNode node = Enter("threshold_wolf");
            _run.CompleteDuel(Loss(RunPath.WolfId));
            _run.CompleteDuel(Loss(RunPath.WolfId));
            Assert.AreEqual(2, _run.BuildDuel(node).PriorDeathsByEnemyId[RunPath.WolfId]);

            _run.CompleteDuel(Win(50f, RunPath.WolfId));
            _save.Current.Run.StageIndex = 0;
            Assert.AreEqual(0, _run.BuildDuel(node).PriorDeathsByEnemyId[RunPath.WolfId]);
        }

        [Test]
        public void ThirdKillOfOneType_FiresHuntedRepeatExactlyOnce()
        {
            Enter("threshold_wolf");
            _run.CompleteDuel(Win(90f, RunPath.WolfId));
            Assert.AreEqual(0, Count<CreatureHuntedRepeatEvent>());

            Enter("threshold_pack");
            _run.CompleteDuel(Win(80f, RunPath.WolfId, RunPath.WolfId));
            Assert.AreEqual(1, Count<CreatureHuntedRepeatEvent>());

            Enter("fields_pack");
            _run.CompleteDuel(Win(70f, RunPath.WolfId, RunPath.WolfId, RunPath.WolfId));
            Assert.AreEqual(1, Count<CreatureHuntedRepeatEvent>());
        }

        [Test]
        public void LostFights_DoNotCountTheirKills()
        {
            Enter("fields_pack");
            for (int i = 0; i < 3; i++)
            {
                DuelResult loss = Loss(RunPath.WolfId);
                loss.KilledEnemyIds.AddRange(new[] { RunPath.WolfId, RunPath.WolfId });
                _run.CompleteDuel(loss);
            }

            Assert.AreEqual(0, Count<CreatureHuntedRepeatEvent>());
            Assert.IsFalse(_save.Current.Run.Kills.Exists(t => t.Count > 0), "a lost fight resets, so nothing died");
        }

        [Test]
        public void ADuelsSignals_AreHeldUntilItEnds_WonOrLost()
        {
            RunNode node = Enter("threshold_wolf");
            _run.BuildDuel(node);
            _run.HoldDuelSignal(new HitTakenNoDodgeEvent());
            Assert.AreEqual(0, _emitted.Count);
            _run.CompleteDuel(Loss(RunPath.WolfId));
            Assert.AreEqual(1, Count<HitTakenNoDodgeEvent>());

            _run.BuildDuel(node);
            _run.HoldDuelSignal(new BlockUsedEvent());
            _run.CompleteDuel(Win(50f, RunPath.WolfId));
            Assert.AreEqual(1, Count<BlockUsedEvent>());
            Assert.AreEqual(1, Count<HitTakenNoDodgeEvent>(), "each signal counts once");
        }

        [Test]
        public void ADuelClosedMidway_LeavesNoSignals_WhenItIsFoughtAgain()
        {
            RunNode node = Enter("threshold_wolf");
            _run.BuildDuel(node);
            _run.HoldDuelSignal(new HitTakenNoDodgeEvent());
            Assert.AreEqual(GameConfig.TraitNeutral, _accumulator.Profile.Get(TraitKey.Recklessness), 0.001f);

            _run.BuildDuel(_run.PendingNode);
            _run.CompleteDuel(Win(50f, RunPath.WolfId));
            Assert.AreEqual(0, Count<HitTakenNoDodgeEvent>());
        }

        // ── Shrine ────────────────────────────────────────────────────────────

        [Test]
        public void Shrine_WithNoEligibleSignature_IsSilent_AndLeavesAHint()
        {
            Enter("shrine_ravine");
            ShrineResult result = _run.ResolveShrine();

            Assert.AreEqual(ShrineOutcome.Silent, result.Outcome);
            Assert.IsFalse(_run.HasEvolved);
            Assert.AreEqual(1, _save.Current.Character.JournalEntries.Count);
        }

        [Test]
        public void Shrine_Evolves_AppliesCarryover_AndWritesTheJournal()
        {
            _accumulator.Profile.Set(TraitKey.Aggression, 80f);
            Enter("shrine_ravine");
            ShrineResult result = _run.ResolveShrine();

            Assert.AreEqual(ShrineOutcome.Evolved, result.Outcome);
            Assert.AreEqual("inferno", result.EvolutionId);
            Assert.AreEqual("inferno", _save.Current.Character.CurrentEvolution);
            // 30% of the way back to neutral: 80 -> 71
            Assert.AreEqual(71f, _accumulator.Profile.Get(TraitKey.Aggression), 0.001f);
            Assert.AreEqual(1, _save.Current.Character.JournalEntries.Count);
            Assert.AreEqual(1, Count<EvolutionCompleteEvent>());
        }

        [Test]
        public void Shrine_PicksTheBestFittingForm()
        {
            _accumulator.Profile.Set(TraitKey.Aggression, 65f);   // fit 5
            _accumulator.Profile.Set(TraitKey.Wisdom, 85f);       // fit 25
            Enter("shrine_ravine");

            Assert.AreEqual("plasma", _run.ResolveShrine().EvolutionId);
        }

        [Test]
        public void SecondShrine_DoesNotChangeAnExistingForm()
        {
            _accumulator.Profile.Set(TraitKey.Aggression, 80f);
            Enter("shrine_ashwood");
            _run.ResolveShrine();

            _accumulator.Profile.Set(TraitKey.Wisdom, 100f);
            Enter("shrine_ravine");
            ShrineResult second = _run.ResolveShrine();

            Assert.AreEqual(ShrineOutcome.AlreadyAnswered, second.Outcome);
            Assert.AreEqual("inferno", _save.Current.Character.CurrentEvolution);
        }

        // ── Level and XP ──────────────────────────────────────────────────────

        [Test]
        public void ANewRun_StartsAtLevelOne_WithNoXp()
        {
            _save.Current.Run.Level = 5;
            _save.Current.Run.Xp = 8f;
            _run.StartNewRun(seed: 12);

            Assert.AreEqual(1, _run.PlayerLevel);
            Assert.AreEqual(0f, _run.Xp, 0.0001f);
            Assert.AreEqual(GameConfig.PlayerMaxHp, _run.PlayerHp, 0.001f);
        }

        [Test]
        public void TheFirstStage_GivesTheFirstLevel()
        {
            Enter("threshold_wolf");
            _run.CompleteDuel(Win(80f, RunPath.WolfId));

            Assert.AreEqual(GameConfig.XpPerStage, _run.Xp, 0.0001f);
            Assert.AreEqual(2, _run.PlayerLevel);
            Assert.AreEqual(80f + GameConfig.PlayerMaxHpPerLevel, _run.PlayerHp, 0.001f, "the level's health arrives with it");
            Assert.AreEqual(GameConfig.PlayerMaxHp + GameConfig.PlayerMaxHpPerLevel, _run.PlayerMaxHp, 0.001f);
        }

        [Test]
        public void EveryStage_GivesTheSameXp_HoweverItIsResolved()
        {
            foreach (RunStage stage in _run.Stages)
                foreach (RunNode node in stage.Options)
                    foreach (bool peaceful in new[] { true, false })
                    {
                        _run.StartNewRun(seed: 5);
                        Enter(node.Id);
                        switch (node.Kind)
                        {
                            case NodeKind.Lore:     _run.ResolveLore(peaceful); break;
                            case NodeKind.Waystone: _run.Rest(); break;
                            case NodeKind.Shrine:   _run.ResolveShrine(); break;
                            case NodeKind.Creature when peaceful: _run.SpareCreature(); break;
                            default: _run.CompleteDuel(Win(50f, node.EnemyIds)); break;
                        }
                        Assert.AreEqual(GameConfig.XpPerStage, _run.Xp, 0.0001f, node.Id);
                    }
        }

        [Test]
        public void LostFights_GiveNoXp()
        {
            Enter("threshold_wolf");
            _run.CompleteDuel(Loss(RunPath.WolfId));
            Assert.AreEqual(0f, _run.Xp, 0.0001f);
        }

        [Test]
        public void LevelThresholds_AreOneTwoAndAHalfFourAndAHalfSevenTen()
        {
            var reached = new List<float>();
            _run.LeveledUp += level => reached.Add(_run.Xp);
            for (int i = 0; i < 27; i++) _run.AwardXp(0.5f);

            CollectionAssertAreEqual(new[] { 1f, 2.5f, 4.5f, 7f, 10f }, reached.GetRange(0, 5));
            Assert.AreEqual(7, _run.PlayerLevel, "13.5 XP is the seventh level");
        }

        private static void CollectionAssertAreEqual(float[] expected, List<float> actual)
        {
            Assert.AreEqual(expected.Length, actual.Count);
            for (int i = 0; i < expected.Length; i++) Assert.AreEqual(expected[i], actual[i], 0.0001f);
        }

        [Test]
        public void Resting_RestoresTheLevelsFullHealth()
        {
            _run.AwardXp(2.5f);   // level 3
            _save.Current.Run.PlayerHp = 7f;
            Enter("waystone_ashwood");
            _run.Rest();
            Assert.AreEqual(_run.PlayerMaxHp, _run.PlayerHp, 0.001f, "including any level the stage itself gave");
        }

        /// <summary>Walks the whole path with every fight won; returns the level on reaching the boss.</summary>
        private int LevelAtTheBoss(bool takeEveryFight)
        {
            while (!_run.IsComplete)
            {
                RunStage stage = _run.CurrentStage;
                int option = 0;
                if (stage.IsFork)
                {
                    for (int i = 0; i < stage.Options.Length; i++)
                    {
                        RunNode candidate = stage.Options[i];
                        // The stag is met either way: hunted on the fighting path, spared on the quiet one.
                        bool wanted = candidate.Kind == NodeKind.Creature
                                   || (candidate.Kind == NodeKind.Fight) == takeEveryFight;
                        if (wanted) { option = i; break; }
                    }
                }

                RunNode node = _run.Choose(option);
                switch (node.Kind)
                {
                    case NodeKind.Boss:     return _run.PlayerLevel;
                    case NodeKind.Lore:     _run.ResolveLore(true); break;
                    case NodeKind.Waystone: _run.Rest(); break;
                    case NodeKind.Shrine:   _run.ResolveShrine(); break;
                    case NodeKind.Creature:
                        if (takeEveryFight) _run.CompleteDuel(Win(_run.PlayerHp, node.EnemyIds));
                        else _run.SpareCreature();
                        break;
                    default: _run.CompleteDuel(Win(_run.PlayerHp, node.EnemyIds)); break;
                }
            }
            return -1;
        }

        [Test]
        public void TheEmberlord_IsMetAtLevelSix_AsARatingSeven_WhetherFightsWereTakenOrAvoided()
        {
            foreach (bool takeEveryFight in new[] { true, false })
            {
                _run.StartNewRun(seed: 6);
                Assert.AreEqual(6, LevelAtTheBoss(takeEveryFight));
                Assert.AreEqual(7, DifficultyScale.Rating(6, _run.PlayerLevel, EnemyRank.Boss));
            }
        }

        [Test]
        public void BuildDuel_PassesLevelFormAndScaling()
        {
            _run.AwardXp(4.5f);   // level 4
            _save.Current.Character.CurrentEvolution = "inferno";
            DuelSetup setup = _run.BuildDuel(Enter("threshold_wolf"));

            Assert.AreEqual(4, setup.PlayerLevel);
            Assert.AreEqual("inferno", setup.PlayerForm);
            Assert.AreEqual(PlayerBuild.MaxHp(4), setup.PlayerMaxHp, 0.001f);
            Assert.IsTrue(setup.ScaleToBuild);
            Assert.AreEqual(1, setup.EnemyLevels[0]);
            Assert.AreEqual(EnemyRank.Standard, setup.EnemyRanks[0]);
        }

        [Test]
        public void BuildDuel_PassesTheFormFamilysTags_AndNoneWhenUnevolved()
        {
            DuelSetup plain = _run.BuildDuel(Enter("threshold_wolf"));
            Assert.AreEqual(0, plain.StrongAgainst.Count);
            Assert.AreEqual(0, plain.WeakAgainst.Count);

            _save.Current.Character.CurrentEvolution = "plasma";
            DuelSetup insight = _run.BuildDuel(Enter("threshold_wolf"));
            Assert.AreEqual("Swift", string.Join(",", insight.StrongAgainst));
            Assert.AreEqual("Armoured", string.Join(",", insight.WeakAgainst));
        }

        [Test]
        public void BuildDuel_PackMembersAreMinions_AndTheFieldsPackFightsAtItsOwnLevel()
        {
            DuelSetup setup = _run.BuildDuel(Enter("fields_pack"));
            Assert.AreEqual(3, setup.Enemies.Count);
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(RunPath.FieldsPackLevel, setup.EnemyLevels[i]);
                Assert.AreEqual(EnemyRank.Minion, setup.EnemyRanks[i]);
            }

            DuelSetup boss = _run.BuildDuel(Enter("boss_emberlord"));
            Assert.AreEqual(EnemyRank.Boss, boss.EnemyRanks[0]);
        }

        [Test]
        public void BuildDuel_GivesTheElementsSpells_AndItsUltimate()
        {
            var book = SpellBook.Parse(
                "{\"Spells\":[{\"Id\":\"fire_surge\",\"Name\":\"Fire Surge\",\"Element\":\"Fire\",\"UnlockLevel\":1,"
              + "\"Cost\":50,\"Effects\":[{\"Type\":\"Damage\",\"Amount\":2.5}]},"
              + "{\"Id\":\"water_jet\",\"Name\":\"Water Jet\",\"Element\":\"Water\",\"UnlockLevel\":1,"
              + "\"Cost\":50,\"Effects\":[{\"Type\":\"Damage\",\"Amount\":1.5}]}],"
              + "\"Ultimates\":[{\"Id\":\"fire_ultimate\",\"Name\":\"U\",\"Element\":\"Fire\",\"Cost\":100,"
              + "\"Effects\":[{\"Type\":\"Stun\",\"Seconds\":1.5}]}]}");
            var run = new RunController(_save, _accumulator, Roster(), null, spells: book);
            run.StartNewRun(seed: 3);

            _save.Current.Run.StageIndex = 0;
            DuelSetup setup = run.BuildDuel(run.Choose(0));
            Assert.AreEqual(1, setup.Spells.Count);
            Assert.AreEqual("fire_surge", setup.Spells[0].Id);
            Assert.AreEqual("fire_ultimate", setup.Ultimate.Id);
        }

        [Test]
        public void AfterTheLastStage_TheRunIsComplete()
        {
            Enter("boss_emberlord");
            Assert.AreEqual(_run.Stages.Count - 1, _run.StageIndex, "nothing follows the boss");
            _run.CompleteDuel(Win(50f, RunPath.BossId));

            Assert.IsTrue(_run.IsComplete);
            Assert.IsNull(_run.CurrentStage);
        }
    }
}
