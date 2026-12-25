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
    /// The Char Ravine and its duel as a screen of the game: an element answers, the player walks to
    /// the enemy by tap, click or key, and fights it as often as they like without walking again.
    /// What may happen when is decided by <see cref="StageDuelFlow"/>; this class shows it.
    /// Reads nothing of the run and saves nothing to it.
    /// </summary>
    public sealed class StageScreen : SliceScreen
    {
        private const string PlaceId      = "char_ravine";
        private const string LeaveCaption = "Leave";
        private const string BackCaption  = "Turn back";
        private const string PauseHint    = "Esc";
        private const string PausedTitle  = "Paused";
        private const string PausedLine   = "Leave, and the ravine begins again at its mouth.";
        private const string ResumeCaption = "Go on";
        private const string LostTitle    = "You fall";
        private const string WonTitle     = "It falls to ash";
        private const string AgainCaption = "Again";
        private const string OtherCaption = "Another element";

        // ── Layout ────────────────────────────────────────────────────────────
        // Kept to the top corners: the thumbs rest on the lower ones.
        private const float ButtonWidth    = 0.12f, ButtonTop = 0.965f, ButtonEdge = 0.02f;
        private const float NameWidth      = 0.4f, NameTop = 0.96f, NameBottom = 0.89f;
        private const float BackHalfWidth  = 0.09f, BackBottom = 0.03f;
        private const float LabelWidth     = 520f, LabelHeight = 60f, LabelRise = 0.085f;
        private const float LabelFar       = 0.55f;    // how strong a mark's name is when nobody points at it
        private static readonly Vector2 PauseSize   = new Vector2(128f, 128f);
        private static readonly Vector2 PauseOffset = new Vector2(-36f, -4f);
        private const float BarWidth = 10f, BarHeight = 40f, BarApart = 13f, BarAlpha = 0.7f, HintTop = 0.28f;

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
        private IStageFight   _fight;
        private Element       _builtFor;
        private bool          _fought;       // the place has seen a fight and must be made afresh for the next
        private float         _dark, _shown;

        private Action    _onLeave;
        private TouchPad  _pad;
        private Button    _leave, _back, _pause;
        private Text      _name;
        private Image     _veil;
        private RectTransform _fightLayer;
        private StageDuelFlowChoice _choice;
        private StageDuelFlowMenu   _paused, _lost, _won;
        private const int MostWays = 4;
        private readonly Text[] _labels = new Text[MostWays];
        private Camera _hiddenCamera;
        private int _frameRateBefore, _syncBefore;

        public PlaceWalker   Walker => _view.Walker;
        public StageDuelFlow Flow   => _flow;
        /// <summary>The fight under way or just ended; null before the first one in this place.</summary>
        public IStageFight   Fight  => _fight;
        public bool Finished => _flow.Phase == StageDuelPhase.Lost || _flow.Phase == StageDuelPhase.Won;

        /// <summary>Takes the first element, then whichever way on is most nearly straight ahead.</summary>
        public void GoOn()
        {
            if (_flow.Phase == StageDuelPhase.Choosing) Choose(StageDuelFlow.Elements[0]);
            else Walk(_view.Walker.Towards(0, back: false));
        }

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

            _choice = new StageDuelFlowChoice(Root, Choose);
            _leave = Ui.TextButton(Root, "Leave", LeaveCaption, Leave);
            Ui.Anchor((RectTransform)_leave.transform, ButtonEdge, ButtonTop - Ui.TouchHeight, ButtonEdge + ButtonWidth, ButtonTop);

            _lost   = AfterAFight("Lost", LostTitle, LostVeil).Anywhere();
            _won    = AfterAFight("Won", WonTitle, WonVeil);
            _paused = new StageDuelFlowMenu(Root, "Paused", PausedTitle, PausedVeil)
                .With(ResumeCaption, () => _flow.Resume()).With(LeaveCaption, Leave);
        }

        private StageDuelFlowMenu AfterAFight(string name, string title, float veil)
            => new StageDuelFlowMenu(Root, name, title, veil)
                .With(AgainCaption, () => _flow.Again()).With(OtherCaption, () => _flow.ChooseAnother()).With(LeaveCaption, Leave);

        private Button BuildPause()
        {
            Button button = Ui.TextButton(Root, "Pause", "", () => _flow.Pause());
            var rect = (RectTransform)button.transform;
            Ui.Pin(rect, Vector2.one, PauseSize, PauseOffset);
            foreach (float x in new[] { -BarApart, BarApart })
                Ui.Pin(Ui.Solid(rect, "Bar", Ui.WithAlpha(Ui.Bone, BarAlpha)).rectTransform,
                       new Vector2(0.5f, 0.5f), new Vector2(BarWidth, BarHeight), new Vector2(x, 0f));
            if (!Application.isMobilePlatform)
                Ui.Anchor(Ui.Label(rect, "Hint", PauseHint, Ui.SmallSize, Ui.Faint).rectTransform, 0f, 0f, 1f, HintTop);
            return button;
        }

        // ── Coming and going ──────────────────────────────────────────────────

        public void Show(Action onLeave)
        {
            _onLeave = onLeave;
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

            Feedback.Ambience(SoundCue.AmbienceForest);
            _flow.Enter();
            _dark = 0f;
            Rebuild();
            ShowState(0f);
        }

        protected internal override void OnHidden()
        {
            _flow.Leave();
            if (_view != null) Destroy(_view.gameObject);
            _view  = null;
            _fight = null;
            _choice.Clear();
            _paused.Clear();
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

        /// <summary>What stands there does not fit what comes next: the enemy is dead, or the hands hold another element.</summary>
        private bool Stale => _flow.Phase switch
        {
            StageDuelPhase.Choosing => _fought,
            StageDuelPhase.Walking  => _fought || _builtFor != _flow.Element,
            StageDuelPhase.Facing   => _fought || _builtFor != _flow.Element,
            StageDuelPhase.Lost     => _fought && _flow.AnswersOpen,   // while the words are read, so that "again" need not wait
            _                       => false,
        };

        private void Rebuild()
        {
            // At once, not at the end of the frame: a place gives back the pipeline's settings as it
            // goes, which must happen before the next one borrows them.
            if (_view != null) DestroyImmediate(_view.gameObject);
            _fight    = null;
            _fought   = false;
            _builtFor = _flow.Element;
            _view = PlaceView.Create(null, PlaceId, StageQuality.ForThisMachine(), ElementPalette.ColourOf(_builtFor));
            _view.Walker.Arrived += OnArrived;
            _name.text = _view.Scene.Place.Name;
            if (_flow.AtEnemy) _view.Walker.Stand(_view.Scene.Place.Points.Find(point => point.HasEnemy).Id);
            if (_flow.Phase == StageDuelPhase.Walking) _shown = 0f;
            else _view.Walker.CloseWays();
        }

        private bool Choose(Element element)
        {
            if (!_flow.Choose(element)) return false;
            Feedback.Play(SoundCue.UiConfirm, HapticCue.Light);
            if (_flow.Phase == StageDuelPhase.Walking && !Stale)
            {
                _shown = 0f;
                _view.Walker.Stand(_view.Walker.At.Id);     // marks the ways on, closed while choosing
            }
            return true;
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

        // The one place that knows which fight it is. The real one takes this line over.
        private IStageFight CreateFight() => StageDuelFlowStandIn.Create(_view);

        private void BeginFight(Element element, bool withLesson, Action<bool> onEnded)
        {
            _fought = true;
            _fight  = CreateFight();
            _fight.Begin(element, withLesson, onEnded);
        }

        // ── Each frame ────────────────────────────────────────────────────────

        private void Update()
        {
            if (_view == null) return;
            float seconds = Mathf.Min(Time.unscaledDeltaTime, LongestFrame);
            _shown += seconds;

            ReadKeys();
            if (_view == null) return;      // a key may have left the place

            _flow.Advance(seconds, ready: !Stale);
            bool fighting = _flow.Phase == StageDuelPhase.Fighting;
            if (_fight is Behaviour body) body.enabled = fighting && !_flow.Paused;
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
            bool escape = keys != null && keys.escapeKey.wasPressedThisFrame;
            if (_flow.Paused)
            {
                if (!escape) { if (!_flow.Resuming) _paused.Read(); }
                else if (_flow.Resuming) _flow.Pause();
                else _flow.Resume();
                return;
            }

            switch (_flow.Phase)
            {
                case StageDuelPhase.Choosing:
                    if (escape) Leave(); else _choice.Read();
                    break;
                case StageDuelPhase.Lost:
                case StageDuelPhase.Won:
                    if (!_flow.AnswersOpen) break;
                    if (escape) Leave();
                    else (_flow.Phase == StageDuelPhase.Won ? _won : _lost).Read();
                    break;
                default:
                    if (escape) _flow.Pause();
                    else if (keys != null && MayWalk) ReadWalkingKeys(keys);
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

        // The dark after a defeat, and whatever hides the place being made afresh.
        private void DrawVeil(float seconds)
        {
            // A frame late on purpose: making the place holds the picture still, and what it holds must be the dark.
            if (Stale && _dark >= 1f) Rebuild();
            bool dark = Stale || _flow.Phase == StageDuelPhase.Lost && _flow.AnswersOpen;
            _dark = Mathf.MoveTowards(_dark, dark ? 1f : 0f, seconds / VeilSeconds);
            _veil.color = Ui.WithAlpha(Ui.Ink, _dark);
        }

        private void ShowState(float seconds)
        {
            StageDuelPhase phase = _flow.Phase;
            bool answering = _flow.AnswersOpen;
            _choice.Show(phase == StageDuelPhase.Choosing && !Stale, _flow.Element);
            _lost.Show(phase == StageDuelPhase.Lost && answering, _flow.LostLine);
            _won.Show(phase == StageDuelPhase.Won && answering, _flow.WonLine);
            _paused.Show(_flow.Paused && !_flow.Resuming, PausedLine);
            _choice.Advance(seconds);
            _lost.Advance(seconds);
            _won.Advance(seconds);
            _paused.Advance(seconds);

            bool fight = phase == StageDuelPhase.Fighting;
            _leave.gameObject.SetActive(phase == StageDuelPhase.Choosing);
            _fightLayer.gameObject.SetActive(fight);
            _pause.gameObject.SetActive(fight || phase == StageDuelPhase.Walking || phase == StageDuelPhase.Facing);
            _back.gameObject.SetActive(MayWalk && _view.Walker.Towards(0, back: true) != null);
        }

        // A mouse lights what it points at. A finger has nothing to hover with.
        private void ReadPointer()
        {
            Mouse mouse = Application.isMobilePlatform ? null : Mouse.current;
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
                label.text  = way.To.Title;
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
