using System;
using System.Collections;
using Fenrir.Awakening;
using Fenrir.Config;
using Fenrir.Core;
using Fenrir.Duel;
using Fenrir.Run;
using Fenrir.Save;
using Fenrir.Stage;
using Fenrir.Traits;
using UnityEngine;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The slice's shell: builds the canvas and every screen in code, then walks the player
    /// through title, awakening, the run's stages and the summary, or into the ravine
    /// and back. All rules live in <see cref="RunController"/> and <see cref="DuelEngine"/>; this
    /// class only decides which screen is up and passes results between the two.
    /// </summary>
    public sealed class SliceApp : MonoBehaviour
    {
        private const float ScreenFadeSeconds = 0.35f;
        private const float DimChangeSeconds  = 0.6f;
        private const string SaveSetAsideNotice = "Your last save could not be read. It has been kept aside, and you begin again.";
        private const string RunDroppedNotice   = "Your last run belongs to another version and cannot go on. All you have become is kept.";
        private const float TitleDim          = 0.35f;
        private const float SummaryDim        = 0.6f;
        private const int   TargetFrameRate   = 60;

        private ISaveManager      _save;
        private ITraitAccumulator _accumulator;
        private ElementSeedService _seeds;
        private RunController     _run;

        private RectTransform _safeArea;
        private Rect          _appliedSafeArea;
        private SliceScreen   _current;
        private Coroutine     _fade;
        private string        _notice;

        private TitleScreen     _title;
        private CodexScreen     _codex;
        private JournalScreen   _journal;
        private SettingsScreen  _settings;
        private AwakeningScreen _awakening;
        private PathScreen      _path;
        private NodeScreen      _node;
        private DuelScreen      _duel;
        private ShrineScreen    _shrine;
        private DeathScreen     _death;
        private StageScreen     _stage;
        private SummaryScreen   _summary;

        public Backdrop Backdrop { get; private set; }
        public Element  PlayerElement => Character.CurrentElement;
        public Color    Accent        => Character.HasAwakened ? ElementPalette.ColourOf(PlayerElement) : Ui.Ember;

        private CharacterData Character => _save.Current.Character;
        private RunData       Run       => _save.Current.Run;

        // ── Start-up ──────────────────────────────────────────────────────────

        /// <summary>What became of the save at start-up. Set before the first frame; told once, on the title.</summary>
        public SaveLoadStatus SaveStatus { get; set; } = SaveLoadStatus.Loaded;

        private void Start()
        {
            Application.targetFrameRate = TargetFrameRate;
            LockToLandscape();
            _notice = SaveStatus switch
            {
                SaveLoadStatus.SetAside   => SaveSetAsideNotice,
                SaveLoadStatus.RunDropped => RunDroppedNotice,
                _                         => null,
            };

            try
            {
                Begin();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                StartupFailure.Show(transform, StartupFailure.UnknownMessage);
            }
        }

        private void Begin()
        {
            _save        = ServiceLocator.Get<ISaveManager>();
            _accumulator = ServiceLocator.Get<ITraitAccumulator>();
            _seeds       = ServiceLocator.Get<ElementSeedService>();
            _run         = new RunController(_save, _accumulator, ServiceLocator.Get<EnemyRoster>(), Emit,
                                             spells: ServiceLocator.Get<SpellBook>());

            SoundPlayer.Create(transform);
            _run.LeveledUp += _ => Feedback.Play(SoundCue.LevelUp, HapticCue.TripleTap);

            BuildCanvas();
            ShowTitle();
            if (Debug.isDebugBuild && StageTour.Asked != null)
            {
                _stage.Show(ShowTitle);
                StageTour.Begin(_stage, StageTour.Asked);
            }
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (StageBench.Asked != null)
            {
                _stage.Show(ShowTitle);
                StageBench.Begin(_stage, StageBench.Asked);
            }
#endif
        }

        private static void LockToLandscape()
        {
            Screen.autorotateToPortrait           = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft      = true;
            Screen.autorotateToLandscapeRight     = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
        }

        private void BuildCanvas()
        {
            RectTransform canvasRect = CanvasRig.Create(transform, "SliceCanvas");
            // The forest bleeds to the physical edges; everything interactive stays inside the safe area.
            Backdrop  = Backdrop.Create(canvasRect);
            _safeArea = Ui.Rect(canvasRect, "SafeArea");
            ApplySafeArea();

            _title     = AddScreen<TitleScreen>();
            _codex     = AddScreen<CodexScreen>();
            _journal   = AddScreen<JournalScreen>();
            _settings  = AddScreen<SettingsScreen>();
            _awakening = AddScreen<AwakeningScreen>();
            _path      = AddScreen<PathScreen>();
            _node      = AddScreen<NodeScreen>();
            _duel      = AddScreen<DuelScreen>();
            _shrine    = AddScreen<ShrineScreen>();
            _death     = AddScreen<DeathScreen>();
            _summary   = AddScreen<SummaryScreen>();
            _stage     = AddScreen<StageScreen>();
        }

        private T AddScreen<T>() where T : SliceScreen
        {
            T screen = Ui.Rect(_safeArea, typeof(T).Name).gameObject.AddComponent<T>();
            screen.Init(this);
            return screen;
        }

        private void Update()
        {
            if (_safeArea != null && Screen.safeArea != _appliedSafeArea) ApplySafeArea();
            PadInUse.EachFrame();
        }

        private void ApplySafeArea()
        {
            Rect safe = Screen.safeArea;
            _appliedSafeArea = safe;
            if (Screen.width <= 0 || Screen.height <= 0) return;

            _safeArea.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            _safeArea.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            _safeArea.offsetMin = Vector2.zero;
            _safeArea.offsetMax = Vector2.zero;
        }

        private void OnApplicationPause(bool paused)
        {
            // The ravine has nothing of the run in it, so the run's file is left alone there.
            if (!paused || _save == null || _current == _stage) return;
            // Waited for: iOS may never run this process again once the callback returns.
            _save.MarkDirty();
            _save.SaveAsync().Wait(GameConfig.SaveFlushTimeoutMs);
        }

        // ── Screen switching ──────────────────────────────────────────────────

        /// <summary>Makes <paramref name="screen"/> the only visible screen, fading it in.</summary>
        public void Present(SliceScreen screen)
        {
            // Cycled even when re-presenting the same screen, so its old coroutines always stop.
            if (_current != null)
            {
                _current.OnHidden();
                _current.gameObject.SetActive(false);
            }

            _current = screen;
            screen.Group.alpha = 0f;
            screen.gameObject.SetActive(true);
            Art.Sweep();

            if (_fade != null) StopCoroutine(_fade);
            _fade = StartCoroutine(FadeIn(screen.Group));

            screen.OnShown();
        }

        // Deaf while it fades in: the second tap of a double tap on the last screen must not land here.
        private static IEnumerator FadeIn(CanvasGroup group)
        {
            group.blocksRaycasts = false;
            yield return Fx.Fade(group, 1f, ScreenFadeSeconds);
            group.blocksRaycasts = true;
        }

        // ── Title and meta screens ────────────────────────────────────────────

        // A trial build for the Mac shows the ravine alone; the run through the forest is another game until the
        // two are joined, and is still reached with this word.
        private const string ForestWord = "-forest";
        private static bool RavineOnly => Debug.isDebugBuild && !Application.isEditor && !Application.isMobilePlatform
                                          && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), ForestWord) < 0;

        private void ShowTitle()
        {
            Art.Hold(System.Array.Empty<string>());
            Feedback.Ambience(SoundCue.AmbienceForest);
            Backdrop.SetZone(Backdrop.ZoneTitle, night: false);
            Backdrop.SetAccent(Accent);
            Backdrop.SetDim(TitleDim, DimChangeSeconds);

            Element known = Character.HasAwakened ? PlayerElement : Element.None;
            _title.Show(_run.HasActiveRun, RavineOnly, Run.Number, _notice,
                        onContinue: EnterStage,
                        onNewRun:   BeginNewRun,
                        onCodex:    () => _codex.Show(_save.Current.Codex, known, ShowTitle),
                        onJournal:  () => _journal.Show(Character.JournalEntries, ShowTitle),
                        onSettings: () => _settings.Show(ShowTitle),
                        onStage:    () => _stage.Show(ShowTitle),
                        onPractise: () => _stage.Show(ShowTitle, practise: true));
            _notice = null;
        }

        private void BeginNewRun()
        {
            if (Character.HasAwakened)
            {
                StartRun();
                return;
            }

            int slot = Character.SlotIndex;
            // Closed after the reroll but before accepting it: what was given up must not come back.
            bool rolled = Character.RerollUsed && PlayerElement != Element.None;
            Element offered = rolled ? PlayerElement : _seeds.GetSlotElement(slot);
            bool canReroll  = !Character.RerollUsed && !_seeds.IsRerollUsed(slot);
            _awakening.Show(offered, canReroll, current => Reroll(slot, current), (playerName, element, rerolled) =>
            {
                Character.Name           = playerName;
                Character.CurrentElement = element;
                Character.RerollUsed    |= rerolled;
                Character.HasAwakened    = true;
                StartRun();
            });
        }

        private Element Reroll(int slot, Element current)
        {
            Character.CurrentElement = _seeds.Reroll(slot, current);
            Character.RerollUsed     = true;
            Save();
            return Character.CurrentElement;
        }

        private void StartRun()
        {
            _run.StartNewRun(Environment.TickCount);
            OnboardingProgress.StartRun();
            Backdrop.SetAccent(Accent);
            Save();
            EnterStage();
        }

        // ── The run ───────────────────────────────────────────────────────────

        private void EnterStage()
        {
            Art.Hold(System.Array.Empty<string>());   // whatever was fought here is over
            if (_run.IsComplete)
            {
                FinishRun();
                return;
            }

            Backdrop.SetDim(0f, DimChangeSeconds);
            RunStage stage = _run.CurrentStage;

            // Closed mid-encounter last time: go back into it without choosing again.
            RunNode pending = _run.PendingNode;
            if (pending != null)
            {
                Backdrop.SetZone(stage.Zone, pending.IsNight);
                EnterNode(pending);
                return;
            }

            if (stage.IsFork)
            {
                Backdrop.SetZone(stage.Zone, night: false);
                _path.Show(stage, _run.StageIndex, _run.Stages.Count, option => Commit(stage, option));
            }
            else
            {
                Commit(stage, 0);
            }
        }

        private void Commit(RunStage stage, int option)
        {
            RunNode node = _run.Choose(option);
            Run.InDuel = false;
            Save();
            Backdrop.SetZone(stage.Zone, node.IsNight);
            EnterNode(node);
        }

        private void EnterNode(RunNode node)
        {
            Feedback.Ambience(node.Kind == NodeKind.Boss ? SoundCue.AmbienceBoss : SoundCue.AmbienceForest);
            switch (node.Kind)
            {
                case NodeKind.Lore:
                    _node.ShowLore(node, read => { _run.ResolveLore(read); Advance(); });
                    break;

                // Hunting was already chosen when the fight was left; it may not be taken back.
                case NodeKind.Creature when Run.InDuel:
                    _node.ShowEncounter(node, () => StartDuel(node));
                    break;

                case NodeKind.Creature:
                    _node.ShowCreature(node,
                        onSpare: () => { _run.SpareCreature(); Advance(); },
                        onHunt:  () => StartDuel(node));
                    break;

                case NodeKind.Waystone:
                    _node.ShowWaystone(node, () => { _run.Rest(); Advance(); });
                    break;

                case NodeKind.Shrine:
                    _shrine.Show(node, PlayerElement, TouchShrine, OnboardingProgress.MaySkipShrine, EnterStage);
                    break;

                default:
                    _node.ShowEncounter(node, () => StartDuel(node));
                    break;
            }

            // Loads behind the card, so the fight starts with every frame in memory.
            Art.Hold(CreatureFrames.For(node.EnemyIds));
        }

        private ShrineResult TouchShrine()
        {
            ShrineResult result = _run.ResolveShrine();
            // Saved before the sequence plays: a form, once given, must survive the app closing.
            Save();
            return result;
        }

        private void StartDuel(RunNode node, bool restarted = false)
        {
            Art.FinishHold();
            // The boss teaches nothing: a player who has reached it has done without the lesson.
            DuelLesson lesson = node.Kind == NodeKind.Boss ? null : OnboardingProgress.ResumeLesson();
            _run.EnterDuel(teaching: lesson != null);
            Save();

            // The encounter card dims the forest for its text; the fight wants it back.
            Backdrop.SetDim(0f, DimChangeSeconds);
            _duel.Begin(node, _run.BuildDuel(node), lesson, restarted, _run.HoldDuelSignal,
                        result => FinishDuel(node, result, lesson),
                        onQuit: () =>
                        {
                            if (lesson != null && lesson.Skipped) _run.EndForgiveness();
                            Save();
                            ShowTitle();
                        });
        }

        private void FinishDuel(RunNode node, DuelResult result, DuelLesson lesson)
        {
            if (lesson != null && lesson.Skipped) _run.EndForgiveness();
            bool startOver = _run.FightIsForgiven && result.Outcome == DuelOutcome.Lost;

            _run.CompleteDuel(result);

            if (startOver)
            {
                StartDuel(node, restarted: true);
                return;
            }

            if (result.Outcome == DuelOutcome.Lost)
            {
                Save();
                _death.Show(result.DeathType, node.EnemyIds.Length > 1, OnboardingProgress.MaySkipDeath(),
                            () => StartDuel(node));
                return;
            }

            Advance();
        }

        private void Advance()
        {
            Save();
            EnterStage();
        }

        private void FinishRun()
        {
            CodexData codex = _save.Current.Codex;
            bool alreadyKnown = codex.Forms.Contains(Character.CurrentEvolution);

            string form = _run.FinishRun();
            Save();

            Backdrop.SetDim(SummaryDim, DimChangeSeconds);
            _summary.Show(form, PlayerElement, form.Length > 0 && !alreadyKnown,
                          Run, codex, ShowTitle);
        }

        // ── Plumbing ──────────────────────────────────────────────────────────

        /// <summary>
        /// The single route a behaviour signal takes: into the trait accumulator, then onto the
        /// bus for listeners such as the event log. The accumulator is deliberately not also a
        /// bus subscriber, which would count every signal twice.
        /// </summary>
        private void Emit(BehaviorEvent signal)
        {
            _accumulator.Process(signal);
            BehaviorEventBus.EmitDynamic(signal);
        }

        private void Save()
        {
            _save.MarkDirty();
            _ = _save.SaveAsync();
        }
    }
}
