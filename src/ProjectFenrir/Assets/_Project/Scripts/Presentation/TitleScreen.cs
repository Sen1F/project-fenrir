using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The first screen: the name, one line of mood and the four ways in. Starting a new run
    /// while one is in progress asks once before it throws that run away.
    /// </summary>
    public sealed class TitleScreen : SliceScreen
    {
        private const string TitleText        = "F E N R I R";
        private const string SubtitleText     = "The forest is still burning. It remembers who walks it.";
        private const string ContinueCaption  = "Continue";
        private const string ContinueRunFormat = "Continue  ·  run {0}";
        private const string NewRunCaption    = "Begin a new run";
        private const string AbandonCaption   = "Abandon the run in progress?";
        private const string FormsCaption     = "Forms";
        private const string JournalCaption   = "Journal";

        private const int   TitleFontSize     = 150;
        private const float BackdropDim       = 0.35f;
        private const float DimSeconds        = 1.2f;

        private const float TextXMin          = 0.10f;
        private const float TextXMax          = 0.90f;
        private const float TitleYMin         = 0.64f;
        private const float TitleYMax         = 0.84f;
        private const float SubtitleYMin      = 0.56f;
        private const float SubtitleYMax      = 0.63f;
        private const float RuleY             = 0.545f;
        private const float RuleHalfWidth     = 0.08f;
        private const float RuleThickness     = 0.002f;
        private const float RuleAlpha         = 0.6f;
        private const float HaloXMin          = 0.25f;
        private const float HaloXMax          = 0.75f;
        private const float HaloYMin          = 0.50f;
        private const float HaloYMax          = 0.98f;
        private const float HaloAlphaLow      = 0.10f;
        private const float HaloAlphaHigh     = 0.20f;
        private const float HaloBreathSeconds = 6f;

        private const float ButtonXMin        = 0.36f;
        private const float ButtonXMax        = 0.64f;
        private const float ButtonTop         = 0.47f;
        private const float ButtonHeight      = 0.075f;
        private const float ButtonGap         = 0.022f;

        private const float FirstDelay        = 0.25f;
        private const float Stagger           = 0.18f;
        private const float FadeSeconds       = 0.9f;
        private const float RisePixels        = 18f;
        private const float ConfirmTintSeconds = 0.25f;

        private RectTransform _titleBlock, _subtitleBlock, _ruleBlock;
        private Image _halo, _rule;
        private Button _continue, _newRun, _forms, _journal;
        private Text _newRunLabel;
        private CanvasGroup[] _staggered;

        private bool _canContinue;
        private Action _onContinue, _onNewRun, _onCodex, _onJournal;
        private bool _confirming;
        private bool _done;

        protected override void Build()
        {
            _halo = Ui.Picture(Root, "Halo", Art.Get("glow_soft"), Ui.Clear);
            Ui.Anchor(_halo.rectTransform, HaloXMin, HaloYMin, HaloXMax, HaloYMax);
            _halo.preserveAspect = false;

            _titleBlock = Ui.Rect(Root, "Title");
            Ui.Anchor(_titleBlock, TextXMin, TitleYMin, TextXMax, TitleYMax);
            Ui.Label(_titleBlock, "Text", TitleText, TitleFontSize, Ui.Bone);

            _subtitleBlock = Ui.Rect(Root, "Subtitle");
            Ui.Anchor(_subtitleBlock, TextXMin, SubtitleYMin, TextXMax, SubtitleYMax);
            Text subtitle = Ui.Label(_subtitleBlock, "Text", SubtitleText, Ui.SmallSize, Ui.Faint);
            subtitle.fontStyle = FontStyle.Italic;

            _ruleBlock = Ui.Rect(Root, "Rule");
            Ui.Anchor(_ruleBlock, 0.5f - RuleHalfWidth, RuleY - RuleThickness, 0.5f + RuleHalfWidth, RuleY + RuleThickness);
            _rule = Ui.Solid(_ruleBlock, "Line", Ui.Ember);

            _continue = Ui.TextButton(Root, "Continue", ContinueCaption, () => Fire(_onContinue));
            _newRun   = Ui.TextButton(Root, "NewRun", NewRunCaption, OnNewRunTapped);
            _forms    = Ui.TextButton(Root, "Forms", FormsCaption, () => Fire(_onCodex));
            _journal  = Ui.TextButton(Root, "Journal", JournalCaption, () => Fire(_onJournal));
            _newRunLabel = _newRun.GetComponentInChildren<Text>(true);

            _staggered = new[]
            {
                Ui.Group(_titleBlock.gameObject), Ui.Group(_subtitleBlock.gameObject), Ui.Group(_ruleBlock.gameObject),
                Ui.Group(_continue.gameObject), Ui.Group(_newRun.gameObject),
                Ui.Group(_forms.gameObject), Ui.Group(_journal.gameObject),
            };
        }

        public void Show(bool canContinue, int runNumber, Action onContinue, Action onNewRun, Action onCodex, Action onJournal)
        {
            _canContinue = canContinue;
            _onContinue  = onContinue;
            _onNewRun    = onNewRun;
            _onCodex     = onCodex;
            _onJournal   = onJournal;
            _confirming  = false;
            _done        = false;

            Color accent = App.Accent;
            _rule.color = Ui.WithAlpha(accent, RuleAlpha);
            _halo.color = Ui.WithAlpha(accent, HaloAlphaLow);

            Ui.SetCaption(_continue, runNumber > 0 ? string.Format(ContinueRunFormat, runNumber) : ContinueCaption);
            Ui.SetCaption(_newRun, NewRunCaption);
            _newRunLabel.color = Ui.Bone;

            _continue.gameObject.SetActive(canContinue);
            int slot = 0;
            if (canContinue) PlaceButton(_continue, slot++);
            PlaceButton(_newRun, slot++);
            PlaceButton(_forms, slot++);
            PlaceButton(_journal, slot);

            foreach (CanvasGroup group in _staggered)
            {
                group.alpha = 0f;
                ((RectTransform)group.transform).anchoredPosition = new Vector2(0f, -RisePixels);
            }

            App.Present(this);
        }

        protected internal override void OnShown()
        {
            if (App.Backdrop != null) App.Backdrop.SetDim(BackdropDim, DimSeconds);

            float delay = FirstDelay;
            foreach (CanvasGroup group in _staggered)
            {
                if (!group.gameObject.activeSelf) continue;
                StartCoroutine(Reveal(group, delay));
                delay += Stagger;
            }
            StartCoroutine(Breathe());
        }

        private void PlaceButton(Button button, int slot)
        {
            float top = ButtonTop - slot * (ButtonHeight + ButtonGap);
            Ui.Anchor((RectTransform)button.transform, ButtonXMin, top - ButtonHeight, ButtonXMax, top);
        }

        private void OnNewRunTapped()
        {
            if (_done) return;
            if (_canContinue && !_confirming)
            {
                _confirming = true;
                Ui.SetCaption(_newRun, AbandonCaption);
                if (isActiveAndEnabled) StartCoroutine(Fx.Tint(_newRunLabel, Ui.Ember, ConfirmTintSeconds));
                return;
            }
            Fire(_onNewRun);
        }

        private void Fire(Action callback)
        {
            if (_done) return;
            _done = true;
            callback?.Invoke();
        }

        private IEnumerator Reveal(CanvasGroup group, float delay)
        {
            yield return Fx.Wait(delay);
            var rect = (RectTransform)group.transform;
            StartCoroutine(Fx.Move(rect, Vector2.zero, FadeSeconds));
            yield return Fx.Fade(group, 1f, FadeSeconds);
        }

        // The glow behind the name rises and falls slowly, like an ember being breathed on.
        private IEnumerator Breathe()
        {
            float start = Time.time;
            while (true)
            {
                float wave = 0.5f - 0.5f * Mathf.Cos((Time.time - start) * (2f * Mathf.PI / HaloBreathSeconds));
                _halo.color = Ui.WithAlpha(_halo.color, Mathf.Lerp(HaloAlphaLow, HaloAlphaHigh, wave));
                yield return null;
            }
        }
    }
}
