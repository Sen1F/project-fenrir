using System;
using Fenrir.Config;
using Fenrir.Presentation;
using Fenrir.Run;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Fenrir.Stage
{
    /// <summary>
    /// The Char Ravine and its duel as a screen of the game: the player walks to the enemy by tap,
    /// click or key, and fights it as often as they like without walking again.
    /// What may happen when is decided by <see cref="StageDuelFlow"/>; this class shows it.
    /// Reads nothing of the run and saves nothing to it.
    /// </summary>
    public sealed class StageScreen : SliceScreen
    {
        private const string PlaceId      = "char_ravine";
        private const string LeaveCaption = "Leave";
        private const string BackCaption  = "Turn back";
        // With a pad the way it would take is named together with the button that takes it.
        private const string PadWayFormat  = "Cross  ·  {0}";
        private const string PadBackCaption = "Circle  ·  Turn back";
        private const string PausedTitle  = "Paused";
        private const string PractisedLine = "Nothing here is counted.";
        private const string RealCaption  = "The real fight";
        private const string PausedLine   = "Leave, and the ravine begins again at its mouth.";
        private const string ResumeCaption = "Go on";
        private const string LostTitle    = "You fall";
        private const string WonTitle     = "It falls to ash";
        private const string AgainCaption = "Again";

        // ── Layout ────────────────────────────────────────────────────────────
        // Kept to the top corners: the thumbs rest on the lower ones.
        private const float NameWidth      = 0.4f, NameTop = 0.96f, NameBottom = 0.89f;
        private const float BackHalfWidth  = 0.09f, BackBottom = 0.03f;
        private const float LabelWidth     = 520f, LabelHeight = 60f, LabelRise = 0.085f;
        private const float LabelFar       = 0.55f;    // how strong a mark's name is when nobody points at it
        private static readonly Vector2 PauseOffset = new Vector2(-24f, -20f);
        private const float PauseTouched = 128f, PauseClicked = 56f;     // a finger needs room, a pointer or the Escape key none
        private const float BarWidth = 5f, BarHeight = 20f, BarApart = 7f, BarAlpha = 0.32f;

        // ── Veils ─────────────────────────────────────────────────────────────
        private const float VeilOverhang   = 0.2f;     // past the safe area, to the edges of the glass
        private const float VeilSeconds    = 0.28f;
        private const float PausedVeil     = 0.72f, LostVeil = 0f, WonVeil = 0.45f;   // a defeat has the dark behind it already

        // ── Touch ─────────────────────────────────────────────────────────────
        private const float TapReach       = 0.17f;    // of the screen's height
        private const float HoverReach     = 0.12f;
        private const float NameSeconds    = 3.5f;
        private const float LongestFrame   = 1f / 20f; // a hitch must not jump the picture

        private StageDuelFlow _flow;
        private PlaceView     _view;
        private StageFight    _fight;
        private bool          _fought;       // the place has seen a fight and must be put right for the next
        private float         _dark, _shown;

        private Action    _onLeave;
        private bool      _practise;
        private TouchPad  _pad;
        private Button    _back, _pause;
        private Text      _name;
        private Image     _veil;
        private RectTransform _fightLayer;
        private StageDuelFlowMenu   _paused, _practised, _lost, _won;
        private const int MostWays = 4;
        private readonly Text[] _labels = new Text[MostWays];
        private Camera _hiddenCamera;
        private readonly PadStick _stick = new();
        private PlaceWalker.Way _padWay;     // the way a pad has marked
        private bool _padNamed;              // the way back names a pad's button
        private int _frameRateBefore, _syncBefore;

        public PlaceWalker   Walker => _view.Walker;
        public StageDuelFlow Flow   => _flow;
        /// <summary>The fight under way or just ended; null before the first one in this place.</summary>
        public IStageFight   Fight  => _fight;
        public bool Finished => _flow.Phase == StageDuelPhase.Lost || _flow.Phase == StageDuelPhase.Won;

        /// <summary>Takes whichever way on is most nearly straight ahead.</summary>
        public void GoOn() => Walk(_view.Walker.Towards(0, back: false));

        private bool MayWalk => _flow.Phase == StageDuelPhase.Walking && !_flow.Paused && !Stale && !_view.Walker.Walking;

        // ── Widgets ───────────────────────────────────────────────────────────

        protected override void Build()
        {
            _flow = new StageDuelFlow(new StageDuelFlowRecord(), BeginFight, () => _fight?.Abandon());

            RectTransform pad = Ui.Rect(Root, "Pad");
            Image surface = pad.gameObject.AddComponent<Image>();
            surface.color = Ui.Clear;
            _pad = pad.gameObject.AddComponent<TouchPad>();
            _pad.Tapped = OnTap;

            for (int i = 0; i < _labels.Length; i++)
            {
                _labels[i] = Ui.Label(Root, "WayName", "", Ui.SmallSize, Ui.Bone);
                Ui.Pin(_labels[i].rectTransform, Vector2.zero, new Vector2(LabelWidth, LabelHeight), Vector2.zero);
                _labels[i].rectTransform.pivot = new Vector2(0.5f, 0.5f);
            }

            _name = Ui.Label(Root, "PlaceName", "", Ui.BodySize, Ui.Bone);
            Ui.Anchor(_name.rectTransform, 0.5f - NameWidth * 0.5f, NameBottom, 0.5f + NameWidth * 0.5f, NameTop);
            _back = Ui.TextButton(Root, "Back", BackCaption, () => Walk(_view.Walker.Towards(0, back: true)));
            Ui.Anchor((RectTransform)_back.transform, 0.5f - BackHalfWidth, BackBottom, 0.5f + BackHalfWidth, BackBottom + Ui.TouchHeight);

            // Whatever the fight draws and touches goes here, under the pause.
            _fightLayer = Ui.Rect(Root, "Fight");
            _pause = BuildPause();

            _veil = Ui.Solid(Root, "Veil", Ui.Clear);
            Ui.Anchor(_veil.rectTransform, -VeilOverhang, -VeilOverhang, 1f + VeilOverhang, 1f + VeilOverhang);

            _lost   = AfterAFight("Lost", LostTitle, LostVeil).Anywhere();
            _won    = AfterAFight("Won", WonTitle, WonVeil);
            _paused = new StageDuelFlowMenu(Root, "Paused", PausedTitle, PausedVeil)
                .With(ResumeCaption, () => _flow.Resume()).With(LeaveCaption, Leave);
            _practised = new StageDuelFlowMenu(Root, "PracticePaused", PausedTitle, PausedVeil)
                .With(ResumeCaption, () => _flow.Resume()).With(RealCaption, () => _flow.FightForReal()).With(LeaveCaption, Leave);
        }

        private StageDuelFlowMenu AfterAFight(string name, string title, float veil)
            => new StageDuelFlowMenu(Root, name, title, veil)
                .With(AgainCaption, () => _flow.Again()).With(LeaveCaption, Leave);

        private Button BuildPause()
        {
            Button button = Ui.TextButton(Root, "Pause", "", () => _flow.Pause());
            var rect = (RectTransform)button.transform;
            Ui.Pin(rect, Vector2.one, Vector2.one * (Application.isMobilePlatform ? PauseTouched : PauseClicked), PauseOffset);
            // Only the two bars are seen; the square around them answers but has no colour until it is pointed at.
            ColorBlock colours = button.colors;
            colours.normalColor = colours.selectedColor = colours.disabledColor = Ui.Clear;
            button.colors = colours;
            foreach (float x in new[] { -BarApart, BarApart })
                Ui.Pin(Ui.Solid(rect, "Bar", Ui.WithAlpha(Ui.Bone, BarAlpha)).rectTransform,
                       new Vector2(0.5f, 0.5f), new Vector2(BarWidth, BarHeight), new Vector2(x, 0f));
            return button;
        }

        // ── Coming and going ──────────────────────────────────────────────────

        /// <param name="practise">Straight to the enemy, for practice, instead of the walk and the fight itself.</param>
        public void Show(Action onLeave, bool practise = false)
        {
            _onLeave  = onLeave;
            _practise = practise;
            App.Present(this);
        }

        protected internal override void OnShown()
        {
            App.Backdrop.gameObject.SetActive(false);
            _hiddenCamera = Camera.main != null ? Camera.main : Camera.allCamerasCount > 0 ? Camera.allCameras[0] : null;
            if (_hiddenCamera != null) _hiddenCamera.enabled = false;
            _frameRateBefore = Application.targetFrameRate;
            _syncBefore = QualitySettings.vSyncCount;

            StageQuality quality = StageQuality.ForThisMachine();
            QualitySettings.vSyncCount  = quality.FrameRate == 0 ? 1 : 0;
            Application.targetFrameRate = quality.FrameRate == 0 ? -1 : quality.FrameRate;

            Feedback.Ambience(_practise ? SoundCue.AmbienceBoss : SoundCue.AmbienceForest);
            if (_practise) _flow.EnterPractice();
            else _flow.Enter();
            _dark = 0f;
            Rebuild();
            ShowState(0f);
        }

        protected internal override void OnHidden()
        {
            _flow.Leave();
            DropFight();
            if (_view != null) Destroy(_view.gameObject);
            _view  = null;
            _paused.Clear();
            _practised.Clear();
            _lost.Clear();
            _won.Clear();

            Cursor.visible = true;
            QualitySettings.vSyncCount  = _syncBefore;
            Application.targetFrameRate = _frameRateBefore;
            if (_hiddenCamera != null) _hiddenCamera.enabled = true;
            App.Backdrop.gameObject.SetActive(true);
        }

        private void Leave()
        {
            _flow.Leave();
            Action callback = _onLeave;
            _onLeave = null;
            callback?.Invoke();
        }

        // Something that keeps playing in the background, such as a scripted tour, means to.
        private void OnApplicationFocus(bool focused) { if (!focused && !Application.runInBackground) _flow.LoseFocus(); }
        private void OnApplicationPause(bool paused)  { if (paused) _flow.LoseFocus(); }

        // ── The place ─────────────────────────────────────────────────────────

        /// <summary>What stands there does not fit what comes next: the enemy is dead, or bears the marks of a fight.</summary>
        private bool Stale => _flow.Phase switch
        {
            StageDuelPhase.Walking  => _fought,
            StageDuelPhase.Facing   => _fought,
            StageDuelPhase.Lost     => _fought && _flow.AnswersOpen,   // while the words are read, so that "again" need not wait
            _                       => false,
        };

        private void Rebuild()
        {
            DropFight();
            Color accent = ElementPalette.ColourOf(_flow.Element);
            if (_view == null)
            {
                _view = PlaceView.Create(null, PlaceId, StageQuality.ForThisMachine(), accent);
                _view.Walker.Arrived += OnArrived;
                _name.text = _view.Scene.Place.Name;
            }
            else _view.Restore(accent, waiting: !_fought);
            _fought = false;
            if (_flow.AtEnemy) _view.Walker.Stand(_view.Scene.Place.Points.Find(point => point.HasEnemy).Id);
            if (_flow.Phase == StageDuelPhase.Walking) _shown = 0f;
            else _view.Walker.CloseWays();
        }

        // ── Walking ───────────────────────────────────────────────────────────

        private void OnTap(Vector2 screen)
        {
            if (_view != null && MayWalk) Walk(_view.Walker.Nearest(ToShare(screen), TapReach));
        }

        private void Walk(PlaceWalker.Way way)
        {
            if (way == null || !MayWalk) return;
            if (_view.Walker.Go(way)) Feedback.Play(SoundCue.UiConfirm);
        }

        private void OnArrived(PlacePoint point)
        {
            if (!point.HasEnemy) return;
            _view.Walker.CloseWays();
            Feedback.Ambience(SoundCue.AmbienceBoss);
            _flow.Arrive();
        }

        private static Vector2 ToShare(Vector2 screen) => new Vector2(screen.x / Screen.width, screen.y / Screen.height);

        // ── The fight ─────────────────────────────────────────────────────────

        // What is pressed in the breath before the enemy comes up is kept as what is pressed while it does.
        private DuelCasterInput _early = new();

        private void DropFight()
        {
            if (_fight != null) Destroy(_fight.gameObject);
            _fight = null;
        }

        private void BeginFight(Element element, bool withLesson, Action<bool> onEnded)
        {
            _fought = true;
            DropFight();
            _fight  = StageFight.Create(App, _fightLayer, _view);
            _fight.Practising = _flow.Practising;
            DuelCasterInput early = _early;
            _early = new DuelCasterInput();      // the other is the fight's own from now on
            _fight.Begin(element, withLesson, onEnded, early);
        }

        // ── Each frame ────────────────────────────────────────────────────────

        private void Update()
        {
            if (_view == null) return;
            float seconds = Mathf.Min(Time.unscaledDeltaTime, LongestFrame);
            _shown += seconds;

            if (_flow.Phase != StageDuelPhase.Facing || _flow.Paused) _early.ReleaseAll(null);
            else _early.Wait();
            ReadKeys();
            if (_view == null) return;      // a key may have left the place

            _flow.Advance(seconds, ready: !Stale);
            bool fighting = _flow.Phase == StageDuelPhase.Fighting;
            if (_fight != null) _fight.enabled = fighting && !_flow.Paused;
            // A fight moves the picture itself, so that its rules and what is seen share one clock.
            if (!fighting && !_flow.Paused) _view.Advance(seconds);

            DrawVeil(seconds);
            ShowState(seconds);
            ReadPointer();
            ShowLabels();
        }

        private void ReadKeys()
        {
            Keyboard keys = Keyboard.current;
            bool escape = keys != null && keys.escapeKey.wasPressedThisFrame, pause = escape || PadInUse.Pauses;
            // Whoever holds a dead pad cannot defend themselves.
            if (PadInUse.Pulled) _flow.LoseFocus();
            if (_flow.Paused)
            {
                if (!pause && (_flow.Resuming || !PadInUse.GoesBack)) { if (!_flow.Resuming) (_flow.Practising ? _practised : _paused).Read(); }
                else if (_flow.Resuming) _flow.Pause();
                else _flow.Resume();
                return;
            }

            switch (_flow.Phase)
            {
                case StageDuelPhase.Lost:
                case StageDuelPhase.Won:
                    if (!_flow.AnswersOpen) break;
                    StageDuelFlowMenu menu = _flow.Phase == StageDuelPhase.Won ? _won : _lost;
                    // The same button steps aside in a fight, and is still being pressed by whoever has just fallen:
                    // it points at the way out and does not take it.
                    if (PadInUse.GoesBack) menu.MarkLast();
                    if (escape) Leave();
                    else menu.Read();
                    break;
                default:
                    if (pause) _flow.Pause();
                    else if (_flow.Phase == StageDuelPhase.Fighting)
                    {
                        if (PadInUse.Skips || keys != null && keys.enterKey.wasPressedThisFrame) _fight.Practice?.Skip();
                    }
                    else if (MayWalk)
                    {
                        ReadWalkingPad();
                        if (keys != null) ReadWalkingKeys(keys);
                    }
                    break;
            }
        }

        private void ReadWalkingKeys(Keyboard keys)
        {
            PlaceWalker walker = _view.Walker;
            if      (keys.leftArrowKey.wasPressedThisFrame  || keys.aKey.wasPressedThisFrame) Walk(walker.Towards(-1, back: false));
            else if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) Walk(walker.Towards(1, back: false));
            else if (keys.upArrowKey.wasPressedThisFrame    || keys.wKey.wasPressedThisFrame) Walk(walker.Towards(0, back: false));
            else if (keys.downArrowKey.wasPressedThisFrame  || keys.sKey.wasPressedThisFrame) Walk(walker.Towards(0, back: true));
        }

        // A pad marks a way first and then takes it. Deaf while the screen comes up, as a finger is: the button that
        // opened it may still be going down.
        private void ReadWalkingPad()
        {
            PlaceWalker walker = _view.Walker;
            bool offered = false;
            foreach (PlaceWalker.Way way in walker.Ways) offered |= way == _padWay;
            if (!offered) _padWay = walker.Towards(0, back: false);

            Vector2 push = PadInUse.Moves(_stick);
            if (push.x != 0f)       _padWay = walker.Towards(push.x < 0f ? -1 : 1, back: false) ?? _padWay;
            else if (push.y > 0f)   _padWay = walker.Towards(0, back: false) ?? _padWay;
            if (!Group.blocksRaycasts) return;
            if (PadInUse.Confirms)      Walk(_padWay);
            else if (PadInUse.GoesBack) Walk(walker.Towards(0, back: true));
        }

        // The dark after a defeat, and whatever hides the place being made afresh.
        private void DrawVeil(float seconds)
        {
            // In the dark, so that nobody sees the dead get up.
            if (Stale && _dark >= 1f) Rebuild();
            bool dark = Stale || _flow.Phase == StageDuelPhase.Lost && _flow.AnswersOpen;
            _dark = Mathf.MoveTowards(_dark, dark ? 1f : 0f, seconds / VeilSeconds);
            _veil.color = Ui.WithAlpha(Ui.Ink, _dark);
        }

        private void ShowState(float seconds)
        {
            StageDuelPhase phase = _flow.Phase;
            bool answering = _flow.AnswersOpen;
            _lost.Show(phase == StageDuelPhase.Lost && answering, _flow.LostLine(_fight != null ? _fight.Lesson : ""));
            _won.Show(phase == StageDuelPhase.Won && answering, _flow.WonLine(_fight != null ? _fight.Tally : ""));
            bool paused = _flow.Paused && !_flow.Resuming;
            _paused.Show(paused && !_flow.Practising, PausedLine);
            _practised.Show(paused && _flow.Practising, PractisedLine);
            _lost.Advance(seconds);
            _won.Advance(seconds);
            _paused.Advance(seconds);
            _practised.Advance(seconds);

            bool fight = phase == StageDuelPhase.Fighting;
            _fightLayer.gameObject.SetActive(fight);
            _pause.gameObject.SetActive(fight || phase == StageDuelPhase.Walking || phase == StageDuelPhase.Facing);
            _back.gameObject.SetActive(MayWalk && _view.Walker.Towards(0, back: true) != null);
            if (_padNamed == PadInUse.Last) return;
            _padNamed = PadInUse.Last;
            Ui.SetCaption(_back, _padNamed ? PadBackCaption : BackCaption);
        }

        // A mouse lights what it points at. A finger has nothing to hover with.
        private void ReadPointer()
        {
            Mouse mouse = Application.isMobilePlatform ? null : Mouse.current;
            if (PadInUse.Last)
            {
                Cursor.visible = false;
                _view.Walker.Hovered = MayWalk ? _padWay : null;
                return;
            }
            if (mouse == null) return;
            Vector2 at = mouse.position.ReadValue();
            bool duel = !_flow.Paused && (_flow.Phase == StageDuelPhase.Facing || _flow.Phase == StageDuelPhase.Fighting);
            Cursor.visible = !duel || RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_pause.transform, at);
            _view.Walker.Hovered = MayWalk && _pad.Pointed ? _view.Walker.Nearest(ToShare(at), HoverReach) : null;
        }

        private void ShowLabels()
        {
            PlaceWalker walker = _view.Walker;
            Rect area = Root.rect;
            var safe = new Rect(Screen.safeArea.x / Screen.width, Screen.safeArea.y / Screen.height,
                                Screen.safeArea.width / Screen.width, Screen.safeArea.height / Screen.height);
            for (int i = 0; i < _labels.Length; i++)
            {
                Text label = _labels[i];
                Vector2 at = default;
                bool seen = i < walker.Ways.Count && walker.OnScreen(walker.Ways[i], out at);
                label.enabled = seen;
                if (!seen) continue;
                PlaceWalker.Way way = walker.Ways[i];
                label.text  = PadInUse.Last && way == walker.Hovered ? string.Format(PadWayFormat, way.To.Title) : way.To.Title;
                label.color = Ui.WithAlpha(Ui.Bone, way == walker.Hovered ? 1f : LabelFar);
                label.rectTransform.anchoredPosition = new Vector2((at.x - safe.x) / safe.width * area.width,
                                                                   ((at.y - safe.y) / safe.height + LabelRise) * area.height);
            }
            _name.color = Ui.WithAlpha(Ui.Bone, _flow.Phase == StageDuelPhase.Walking ? Mathf.Clamp01(NameSeconds - _shown) : 0f);
        }

        /// <summary>The whole screen as something to tap; also knows whether the mouse is over it and not over a button.</summary>
        private sealed class TouchPad : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
        {
            public Action<Vector2> Tapped;
            public bool Pointed { get; private set; }

            public void OnPointerClick(PointerEventData e) => Tapped?.Invoke(e.position);
            public void OnPointerEnter(PointerEventData e) => Pointed = true;
            public void OnPointerExit(PointerEventData e)  => Pointed = false;
        }
    }
}
