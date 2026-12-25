using Fenrir.Awakening;
using Fenrir.Config;
using Fenrir.Core;
using Fenrir.Duel;
using Fenrir.Run;
using Fenrir.Save;
using Fenrir.Traits;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The slice's shell: builds the canvas and every screen in code, then walks the player
    /// through title, awakening, the run's stages and the summary. All rules live in
    /// <see cref="RunController"/> and <see cref="DuelEngine"/>; this class only decides which
    /// screen is up and passes results between the two.
    /// </summary>
    public sealed class SliceApp : MonoBehaviour
    {
        private const float ReferenceWidth    = 1920f;
        private const float ReferenceHeight   = 1080f;
        // Landscape phones differ in width, not height, so scale by height and let anchors absorb the rest.
        private const float MatchHeight       = 1f;
        private const float ScreenFadeSeconds = 0.35f;
        private const float DimChangeSeconds  = 0.6f;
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

        private TitleScreen     _title;
        private CodexScreen     _codex;
        private JournalScreen   _journal;
        private AwakeningScreen _awakening;
        private PathScreen      _path;
        private NodeScreen      _node;
        private DuelScreen      _duel;
        private ShrineScreen    _shrine;
        private DeathScreen     _death;
        private SummaryScreen   _summary;

        public Backdrop Backdrop { get; private set; }
        public Element  PlayerElement => Character.CurrentElement;
        public Color    Accent        => ElementPalette.ColourOf(PlayerElement);

        private CharacterData Character => _save.Current.Character;

        // ── Start-up ──────────────────────────────────────────────────────────

        private void Start()
        {
            Application.targetFrameRate = TargetFrameRate;
            LockToLandscape();

            _save        = ServiceLocator.Get<ISaveManager>();
            _accumulator = ServiceLocator.Get<ITraitAccumulator>();
            _seeds       = ServiceLocator.Get<ElementSeedService>();
            _run         = new RunController(_save, _accumulator, ServiceLocator.Get<EnemyRoster>(), Emit,
                                             spells: ServiceLocator.Get<SpellBook>());

            SoundPlayer.Create(transform);
            _run.LeveledUp += _ => Feedback.Play(SoundCue.LevelUp, HapticCue.TripleTap);

            BuildCanvas();
            ShowTitle();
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
            EnsureCamera();
            EnsureEventSystem();

            var canvasObject = new GameObject("SliceCanvas", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);

            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode     = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight  = MatchHeight;

            canvasObject.AddComponent<GraphicRaycaster>();

            var canvasRect = (RectTransform)canvasObject.transform;
            // The forest bleeds to the physical edges; everything interactive stays inside the safe area.
            Backdrop  = Backdrop.Create(canvasRect);
            _safeArea = Ui.Rect(canvasRect, "SafeArea");
            ApplySafeArea();

            _title     = AddScreen<TitleScreen>();
            _codex     = AddScreen<CodexScreen>();
            _journal   = AddScreen<JournalScreen>();
            _awakening = AddScreen<AwakeningScreen>();
            _path      = AddScreen<PathScreen>();
            _node      = AddScreen<NodeScreen>();
            _duel      = AddScreen<DuelScreen>();
            _shrine    = AddScreen<ShrineScreen>();
            _death     = AddScreen<DeathScreen>();
            _summary   = AddScreen<SummaryScreen>();
        }

        private T AddScreen<T>() where T : SliceScreen
        {
            T screen = Ui.Rect(_safeArea, typeof(T).Name).gameObject.AddComponent<T>();
            screen.Init(this);
            return screen;
        }

        private void EnsureCamera()
        {
            // An overlay canvas needs no camera, but with none at all nothing clears the frame.
            if (Camera.allCamerasCount > 0) return;

            var cameraObject = new GameObject("SliceCamera");
            cameraObject.transform.SetParent(transform, false);
            var view = cameraObject.AddComponent<Camera>();
            view.clearFlags      = CameraClearFlags.SolidColor;
            view.backgroundColor = Color.black;
            view.cullingMask     = 0;
            view.orthographic    = true;
        }

        private void EnsureEventSystem()
        {
            EventSystem events = EventSystem.current;
            if (events == null)
            {
                var eventObject = new GameObject("EventSystem");
                eventObject.transform.SetParent(transform, false);
                events = eventObject.AddComponent<EventSystem>();
            }

            if (events.GetComponent<InputSystemUIInputModule>() != null) return;

            // The scene's event system may carry the legacy input module, which throws every
            // frame when only the Input System package is active and delivers no clicks. Disabled
            // first because Destroy waits for the end of the frame and the module would tick once more.
            foreach (BaseInputModule legacy in events.GetComponents<BaseInputModule>())
            {
                legacy.enabled = false;
                Destroy(legacy);
            }

            // A module added from code has no actions until told to take the defaults.
            events.gameObject.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private void Update()
        {
            if (_safeArea != null && Screen.safeArea != _appliedSafeArea) ApplySafeArea();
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
            if (paused && _save != null) Save();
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
            _fade = StartCoroutine(Fx.Fade(screen.Group, 1f, ScreenFadeSeconds));

            screen.OnShown();
        }

        // ── Title and meta screens ────────────────────────────────────────────

        private void ShowTitle()
        {
            Art.Hold(System.Array.Empty<string>());
            Feedback.Ambience(SoundCue.AmbienceForest);
            Backdrop.SetZone(RunPath.ZoneThreshold, night: false);
            Backdrop.SetAccent(Character.HasAwakened ? Accent : Ui.Ember);
            Backdrop.SetDim(TitleDim, DimChangeSeconds);

            _title.Show(_run.HasActiveRun, _save.Current.Run.Number,
                        onContinue: EnterStage,
                        onNewRun:   BeginNewRun,
                        onCodex:    () => _codex.Show(_save.Current.Codex, PlayerElement, ShowTitle),
                        onJournal:  () => _journal.Show(Character.JournalEntries, ShowTitle));
        }

        private void BeginNewRun()
        {
            if (Character.HasAwakened)
            {
                StartRun();
                return;
            }

            int slot = Character.SlotIndex;
            Element seedElement = _seeds.GetSlotElement(slot);
            bool canReroll = !Character.RerollUsed && !_seeds.IsRerollUsed(slot);
            _awakening.Show(seedElement, canReroll, current => _seeds.Reroll(slot, current), (playerName, element, rerolled) =>
            {
                Character.Name           = playerName;
                Character.CurrentElement = element;
                Character.RerollUsed    |= rerolled;
                Character.HasAwakened    = true;
                StartRun();
            });
        }

        private void StartRun()
        {
            _run.StartNewRun(System.Environment.TickCount);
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

                case NodeKind.Creature:
                    _node.ShowCreature(node,
                        onSpare: () => { _run.SpareCreature(); Advance(); },
                        onHunt:  () => StartDuel(node));
                    break;

                case NodeKind.Waystone:
                    _node.ShowWaystone(node, () => { _run.Rest(); Advance(); });
                    break;

                case NodeKind.Shrine:
                    _shrine.Show(node, PlayerElement, TouchShrine, EnterStage);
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

        private void StartDuel(RunNode node)
        {
            Art.FinishHold();
            bool firstFight = _run.StageIndex == 0;
            // The encounter card dims the forest for its text; the fight wants it back.
            Backdrop.SetDim(0f, DimChangeSeconds);
            _duel.Begin(node, _run.BuildDuel(node), firstFight, _run.HoldDuelSignal, result => FinishDuel(node, result));
        }

        private void FinishDuel(RunNode node, DuelResult result)
        {
            _run.CompleteDuel(result);

            if (result.Outcome == DuelOutcome.Lost)
            {
                Save();
                _death.Show(result.DeathType, () => StartDuel(node));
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
                          _save.Current.Run, codex, ShowTitle);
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
