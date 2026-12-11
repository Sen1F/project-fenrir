using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// Everything the character has written, newest first, in a scrolling column. Entries are
    /// pooled labels so the screen can be shown again and again without rebuilding.
    /// </summary>
    public sealed class JournalScreen : SliceScreen
    {
        private const string HeadingText     = "Journal";
        private const string EmptyText       = "The pages are empty. Nothing has happened to you yet.";
        private const string BackCaption     = "Back";

        private const float BackdropDim      = 0.6f;
        private const float DimSeconds       = 0.8f;

        private const float HeadingXMin      = 0.10f;
        private const float HeadingXMax      = 0.90f;
        private const float HeadingYMin      = 0.82f;
        private const float HeadingYMax      = 0.92f;
        private const float RuleY            = 0.81f;
        private const float RuleHalfWidth    = 0.06f;
        private const float RuleThickness    = 0.0015f;
        private const float RuleAlpha        = 0.6f;

        private const float ListXMin         = 0.18f;
        private const float ListXMax         = 0.82f;
        private const float ListYMin         = 0.18f;
        private const float ListYMax         = 0.78f;
        private const int   MaskSoftness     = 48;
        private const int   EntrySpacing     = 44;
        private const int   ListPadding      = 36;
        private const float EntryLineSpacing = 1.1f;
        private const float ScrollSensitivity = 30f;
        private const float DecelerationRate = 0.12f;

        private const float BackXMin         = 0.06f;
        private const float BackXMax         = 0.20f;
        private const float BackYMin         = 0.07f;
        private const float BackYMax         = 0.15f;

        private const float NewestAlpha      = 1f;
        private const float OlderAlpha       = 0.72f;
        private const int   StaggeredEntries = 6;
        private const float FirstDelay       = 0.15f;
        private const float Stagger          = 0.16f;
        private const float FadeSeconds      = 0.8f;
        private const float RisePixels       = 16f;

        private CanvasGroup _heading, _rule, _list, _backGroup;
        private Image _ruleLine;
        private ScrollRect _scroll;
        private RectTransform _content;
        private Text _empty;
        private readonly List<Text> _entries = new();
        private int _shown;
        private Action _onBack;
        private bool _done;

        protected override void Build()
        {
            RectTransform heading = Ui.Rect(Root, "Heading");
            Ui.Anchor(heading, HeadingXMin, HeadingYMin, HeadingXMax, HeadingYMax);
            Ui.Label(heading, "Text", HeadingText, Ui.HeadingSize, Ui.Bone);
            _heading = Ui.Group(heading.gameObject);

            RectTransform rule = Ui.Rect(Root, "Rule");
            Ui.Anchor(rule, 0.5f - RuleHalfWidth, RuleY - RuleThickness, 0.5f + RuleHalfWidth, RuleY + RuleThickness);
            _ruleLine = Ui.Solid(rule, "Line", Ui.Ember);
            _rule = Ui.Group(rule.gameObject);

            RectTransform list = Ui.Rect(Root, "List");
            Ui.Anchor(list, ListXMin, ListYMin, ListXMax, ListYMax);
            _list = Ui.Group(list.gameObject);

            // A clear image so drags anywhere in the column reach the ScrollRect, not just on text.
            var catcher = list.gameObject.AddComponent<Image>();
            catcher.color = Ui.Clear;

            RectTransform viewport = Ui.Rect(list, "Viewport");
            var mask = viewport.gameObject.AddComponent<RectMask2D>();
            mask.softness = new Vector2Int(0, MaskSoftness);

            _content = Ui.Rect(viewport, "Content");
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot     = new Vector2(0.5f, 1f);
            _content.sizeDelta = Vector2.zero;
            _content.anchoredPosition = Vector2.zero;

            var layout = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = EntrySpacing;
            layout.padding = new RectOffset(0, 0, ListPadding, ListPadding);
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = _content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit   = ContentSizeFitter.FitMode.PreferredSize;

            _scroll = list.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = viewport;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Elastic;
            _scroll.inertia = true;
            _scroll.decelerationRate = DecelerationRate;
            _scroll.scrollSensitivity = ScrollSensitivity;

            _empty = Ui.Label(list, "Empty", EmptyText, Ui.SmallSize, Ui.Faint);
            _empty.fontStyle = FontStyle.Italic;

            Button back = Ui.TextButton(Root, "Back", BackCaption, OnBack);
            Ui.Anchor((RectTransform)back.transform, BackXMin, BackYMin, BackXMax, BackYMax);
            _backGroup = Ui.Group(back.gameObject);
        }

        public void Show(IReadOnlyList<string> entries, Action onBack)
        {
            _onBack = onBack;
            _done   = false;
            _ruleLine.color = Ui.WithAlpha(App.Accent, RuleAlpha);

            int count = entries?.Count ?? 0;
            while (_entries.Count < count) _entries.Add(NewEntry(_entries.Count));

            for (int i = 0; i < _entries.Count; i++)
            {
                Text label = _entries[i];
                bool used = i < count;
                label.gameObject.SetActive(used);
                if (!used) continue;
                label.text = entries[count - 1 - i];
                label.color = Ui.WithAlpha(Ui.Bone, 0f);
            }
            _shown = count;
            _empty.gameObject.SetActive(count == 0);

            _scroll.StopMovement();
            _content.anchoredPosition = Vector2.zero;
            _scroll.verticalNormalizedPosition = 1f;

            foreach (CanvasGroup group in new[] { _heading, _rule, _list, _backGroup })
            {
                group.alpha = 0f;
                ((RectTransform)group.transform).anchoredPosition = new Vector2(0f, -RisePixels);
            }

            App.Present(this);
        }

        protected internal override void OnShown()
        {
            if (App.Backdrop != null) App.Backdrop.SetDim(BackdropDim, DimSeconds);

            // Lay the column out now it is active, so it opens on the newest entry.
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            _scroll.verticalNormalizedPosition = 1f;

            StartCoroutine(Reveal(_heading, FirstDelay));
            StartCoroutine(Reveal(_rule, FirstDelay + Stagger));
            StartCoroutine(Reveal(_list, FirstDelay + Stagger));

            float delay = FirstDelay + Stagger * 2f;
            for (int i = 0; i < _shown; i++)
            {
                float target = i == 0 ? NewestAlpha : OlderAlpha;
                StartCoroutine(FadeEntry(_entries[i], target, delay));
                if (i < StaggeredEntries) delay += Stagger;
            }
            StartCoroutine(Reveal(_backGroup, delay));
        }

        private Text NewEntry(int index)
        {
            Text label = Ui.Label(_content, "Entry" + index, string.Empty, Ui.BodySize, Ui.Bone, TextAnchor.UpperLeft);
            label.fontStyle = FontStyle.Italic;
            label.lineSpacing = EntryLineSpacing;
            return label;
        }

        private void OnBack()
        {
            if (_done) return;
            _done = true;
            _onBack?.Invoke();
        }

        private IEnumerator Reveal(CanvasGroup group, float delay)
        {
            yield return Fx.Wait(delay);
            StartCoroutine(Fx.Move((RectTransform)group.transform, Vector2.zero, FadeSeconds));
            yield return Fx.Fade(group, 1f, FadeSeconds);
        }

        private IEnumerator FadeEntry(Text label, float alpha, float delay)
        {
            yield return Fx.Wait(delay);
            yield return Fx.Fade(label, alpha, FadeSeconds);
        }
    }
}
