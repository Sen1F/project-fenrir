using System;
using Fenrir.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace Fenrir.Stage
{
    /// <summary>A few words over the place and the ways on from them, the first one marked: the pause, a defeat, a win.</summary>
    internal sealed class StageDuelFlowMenu
    {
        private const float VeilOverhang = 0.2f;      // past the safe area, to the edges of the glass
        private const float FadeSeconds  = 0.25f;
        private const float TitleBottom  = 0.72f, TitleTop = 0.84f, LineBottom = 0.63f, LineTop = 0.70f, TextSide = 0.1f;
        private const float ButtonHalf   = 0.16f, ButtonTop = 0.56f, ButtonGap = 0.02f;

        private readonly CanvasGroup _group;
        private readonly Image _veil;
        private readonly Text _line;
        private readonly StageDuelFlowFocus _focus = new();
        private Button _first;
        private int _rows;
        private bool _open;

        /// <param name="veil">How much of the place is hidden behind it, 0..1.</param>
        public StageDuelFlowMenu(Transform parent, string name, string title, float veil)
        {
            RectTransform panel = Ui.Rect(parent, name);
            _group = Ui.Group(panel.gameObject);
            _veil = Ui.Solid(panel, "Veil", Ui.WithAlpha(Ui.Ink, veil));
            _veil.raycastTarget = true;     // nothing under it may be touched
            Ui.Anchor(_veil.rectTransform, -VeilOverhang, -VeilOverhang, 1f + VeilOverhang, 1f + VeilOverhang);
            Ui.Anchor(Ui.Label(panel, "Title", title, Ui.HeadingSize, Ui.Bone).rectTransform, TextSide, TitleBottom, 1f - TextSide, TitleTop);
            _line = Ui.Label(panel, "Line", "", Ui.SmallSize, Ui.Faint);
            Ui.Anchor(_line.rectTransform, TextSide, LineBottom, 1f - TextSide, LineTop);
            _group.alpha = 0f;
            panel.gameObject.SetActive(false);
        }

        /// <summary>Adds a button under the last one. The first is the one a single key presses.</summary>
        public StageDuelFlowMenu With(string caption, Action act)
        {
            Button button = Ui.TextButton(_group.transform, caption, caption, act);
            float top = ButtonTop - _rows++ * (Ui.TouchHeight + ButtonGap);
            Ui.Anchor((RectTransform)button.transform, 0.5f - ButtonHalf, top - Ui.TouchHeight, 0.5f + ButtonHalf, top);
            _focus.Add(button);
            if (_first == null) _first = button;
            return this;
        }

        /// <summary>A tap or click beside the buttons presses the first one as well.</summary>
        public StageDuelFlowMenu Anywhere()
        {
            var catcher = _veil.gameObject.AddComponent<Button>();
            catcher.transition = Selectable.Transition.None;
            catcher.navigation = new Navigation { mode = Navigation.Mode.None };
            catcher.onClick.AddListener(() => _first.onClick.Invoke());
            return this;
        }

        public void Show(bool open, string line)
        {
            if (open == _open) return;
            _open = open;
            _group.blocksRaycasts = open;
            if (!open) return;
            _line.text = line;
            _focus.Set(_first);
            _group.gameObject.SetActive(true);
        }

        public void Advance(float seconds)
        {
            if (!_group.gameObject.activeSelf) return;
            _group.alpha = Mathf.MoveTowards(_group.alpha, _open ? 1f : 0f, seconds / FadeSeconds);
            if (!_open && _group.alpha <= 0f) _group.gameObject.SetActive(false);
        }

        public void Read()
        {
            if (_open) _focus.Read();
        }

        /// <summary>Marks the last way on.</summary>
        public void MarkLast() => _focus.SetLast();

        /// <summary>Gone at once, for a screen that is itself going.</summary>
        public void Clear()
        {
            _open = false;
            _group.alpha = 0f;
            _group.gameObject.SetActive(false);
        }
    }
}
