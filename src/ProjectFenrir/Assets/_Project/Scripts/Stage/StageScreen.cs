using System;
using Fenrir.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Fenrir.Stage
{
    /// <summary>
    /// A 3D place as a screen of the game: tap a mark, or point and click, or use the keys, to walk;
    /// reach the enemy and the written exchange plays. Until the rules of the duel are joined to it
    /// this is only reached from the title of a development build.
    /// </summary>
    public sealed class StageScreen : SliceScreen
    {
        private const string PlaceId       = "char_ravine";
        private const string LeaveCaption  = "Leave";
        private const string AgainCaption  = "Again";
        private const string BackCaption   = "Turn back";

        // ── Layout ────────────────────────────────────────────────────────────
        // Kept to the top corners: the thumbs rest on the lower ones.
        private const float ButtonWidth    = 0.12f, ButtonTop = 0.965f, ButtonEdge = 0.02f;
        private const float NameWidth      = 0.4f, NameTop = 0.96f, NameBottom = 0.89f;
        private const float BackHalfWidth  = 0.09f, BackBottom = 0.03f;
        private const float LabelWidth     = 520f, LabelHeight = 60f, LabelRise = 0.085f;
        private const float LabelFar       = 0.55f;    // how strong a mark's name is when nobody points at it

        // ── Touch ─────────────────────────────────────────────────────────────
        private const float TapReach       = 0.17f;    // of the screen's height
        private const float HoverReach     = 0.12f;
        private const float NameSeconds    = 3.5f;
        private const float DuelDelay      = 0.5f;
        private const float LongestFrame   = 1f / 20f; // a hitch must not jump the picture

        private PlaceView _view;
        private DemoDuel  _demo;
        private Action    _onLeave;
        private TouchPad  _pad;
        private Button    _leave, _again, _back;
        private Text      _name;
        private readonly Text[] _labels = new Text[MostWays];
        private const int MostWays = 4;
        private float _shown, _duelIn;
        private Camera _hiddenCamera;
        private int _frameRateBefore, _syncBefore;

        public PlaceWalker Walker => _view.Walker;
        public bool Finished => _demo != null && _demo.Done;

        /// <summary>Takes whichever way on is most nearly straight ahead.</summary>
        public void GoOn() => Walk(_view.Walker.Towards(0, back: false));

        private bool Fighting => _demo != null && !_demo.Done;

        protected override void Build()
        {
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

            _leave = Ui.TextButton(Root, "Leave", LeaveCaption, Leave);
            Ui.Anchor((RectTransform)_leave.transform, ButtonEdge, ButtonTop - Ui.TouchHeight, ButtonEdge + ButtonWidth, ButtonTop);
            _again = Ui.TextButton(Root, "Again", AgainCaption, Restart);
            Ui.Anchor((RectTransform)_again.transform, 1f - ButtonEdge - ButtonWidth, ButtonTop - Ui.TouchHeight, 1f - ButtonEdge, ButtonTop);
            _back = Ui.TextButton(Root, "Back", BackCaption, () => Walk(_view.Walker.Towards(0, back: true)));
            Ui.Anchor((RectTransform)_back.transform, 0.5f - BackHalfWidth, BackBottom, 0.5f + BackHalfWidth, BackBottom + Ui.TouchHeight);
        }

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
            Restart();
        }

        protected internal override void OnHidden()
        {
            TearDown();
            Cursor.visible = true;
            QualitySettings.vSyncCount  = _syncBefore;
            Application.targetFrameRate = _frameRateBefore;
            if (_hiddenCamera != null) _hiddenCamera.enabled = true;
            App.Backdrop.gameObject.SetActive(true);
        }

        private void TearDown()
        {
            if (_view != null) Destroy(_view.gameObject);
            _view = null;
            _demo = null;
        }

        private void Restart()
        {
            TearDown();
            _view = PlaceView.Create(null, PlaceId, StageQuality.ForThisMachine(), App.Accent);
            _view.Walker.Arrived += OnArrived;
            _name.text = _view.Scene.Place.Name;
            _shown  = 0f;
            _duelIn = -1f;
            _again.gameObject.SetActive(false);
        }

        private void Leave()
        {
            Action callback = _onLeave;
            _onLeave = null;
            callback?.Invoke();
        }

        // ── Walking ───────────────────────────────────────────────────────────

        private void OnTap(Vector2 screen)
        {
            if (_view == null || _view.Walker.Walking || Fighting) return;
            Walk(_view.Walker.Nearest(ToShare(screen), TapReach));
        }

        private void Walk(PlaceWalker.Way way)
        {
            if (way == null || Fighting) return;
            if (_view.Walker.Go(way)) Feedback.Play(SoundCue.UiConfirm);
        }

        private void OnArrived(PlacePoint point)
        {
            if (!point.HasEnemy) return;
            _view.Walker.CloseWays();
            _view.Duel.Begin();
            _duelIn = DuelDelay;
        }

        private static Vector2 ToShare(Vector2 screen) => new Vector2(screen.x / Screen.width, screen.y / Screen.height);

        // ── Each frame ────────────────────────────────────────────────────────

        private void Update()
        {
            if (_view == null) return;
            float seconds = Mathf.Min(Time.unscaledDeltaTime, LongestFrame);
            _shown += seconds;
            float played = _view.Advance(seconds);

            if (_duelIn >= 0f && (_duelIn -= seconds) < 0f) _demo = DemoDuel.Written();
            if (_demo != null)
            {
                bool wasDone = _demo.Done;
                _demo.Tick(new HeardStage(_view.Duel), played);
                if (_demo.Done && !wasDone) _again.gameObject.SetActive(true);
            }

            ReadKeys();
            ReadPointer();
            ShowLabels();
        }

        private void ReadKeys()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            if (keys.escapeKey.wasPressedThisFrame) { Leave(); return; }
            if (_view.Walker.Walking || Fighting) return;

            PlaceWalker walker = _view.Walker;
            if      (keys.leftArrowKey.wasPressedThisFrame  || keys.aKey.wasPressedThisFrame) Walk(walker.Towards(-1, back: false));
            else if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) Walk(walker.Towards(1, back: false));
            else if (keys.upArrowKey.wasPressedThisFrame    || keys.wKey.wasPressedThisFrame) Walk(walker.Towards(0, back: false));
            else if (keys.downArrowKey.wasPressedThisFrame  || keys.sKey.wasPressedThisFrame) Walk(walker.Towards(0, back: true));
        }

        // A mouse lights what it points at. A finger has nothing to hover with.
        private void ReadPointer()
        {
            bool duel = _duelIn >= 0f || Fighting;
            Mouse mouse = Application.isMobilePlatform ? null : Mouse.current;
            if (mouse == null) return;
            Cursor.visible = !duel;
            _view.Walker.Hovered = duel || !_pad.Pointed ? null : _view.Walker.Nearest(ToShare(mouse.position.ReadValue()), HoverReach);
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
                bool seen = i < walker.Ways.Count && walker.OnScreen(walker.Ways[i], out Vector2 at);
                label.enabled = seen;
                if (!seen) continue;
                PlaceWalker.Way way = walker.Ways[i];
                walker.OnScreen(way, out at);
                label.text  = way.To.Title;
                label.color = Ui.WithAlpha(Ui.Bone, way == walker.Hovered ? 1f : LabelFar);
                label.rectTransform.anchoredPosition = new Vector2((at.x - safe.x) / safe.width * area.width,
                                                                   ((at.y - safe.y) / safe.height + LabelRise) * area.height);
            }
            _back.gameObject.SetActive(!walker.Walking && !Fighting && _duelIn < 0f && walker.Towards(0, back: true) != null);
            _name.color = Ui.WithAlpha(Ui.Bone, Mathf.Clamp01(NameSeconds - _shown));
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
