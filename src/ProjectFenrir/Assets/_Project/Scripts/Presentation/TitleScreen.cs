using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The first screen: the name, one line of mood and the ways in. Starting a new run while one
    /// is in progress asks before it throws that run away.
    /// </summary>
    public sealed class TitleScreen : SliceScreen
    {
        private const string TitleText        = "F E N R I R";
        private const string SubtitleText     = "The forest is still burning. It remembers who walks it.";
        private const string ContinueCaption  = "Continue";
        private const string ContinueRunFormat = "Continue  ·  run {0}";
        private const string NewRunCaption    = "Begin a new run";
        private const string AbandonQuestion  = "A run is in progress. Beginning a new one gives it up.";
        private const string KeepCaption      = "Keep walking";
        private const string AbandonCaption   = "Give it up";
        private const string FormsCaption     = "Forms";
        private const string JournalCaption   = "Journal";
        private const string SettingsCaption  = "Settings";
        private const string StageCaption     = "3D stage";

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

        private const float ButtonXMin        = 0.34f;
        private const float ButtonXMax        = 0.66f;
        private const float ButtonTop         = 0.50f;
        private const float ButtonGap         = 0.02f;
        // Forms, Journal and Settings share the row under the main buttons.
        private const float SmallRowXMin      = 0.22f;
        private const float SmallRowXMax      = 0.78f;
        private const float SmallGap          = 0.015f;

        // Only in development builds: out of the way, in the top corner.
        private const float StageXMin         = 0.86f, StageXMax = 0.98f, StageTop = 0.965f;

        private const float FirstDelay        = 0.25f;
        private const float Stagger           = 0.18f;
        private const float FadeSeconds       = 0.9f;
        private const float RisePixels        = 18f;
        private const float ConfirmFadeSeconds = 0.35f;

        private RectTransform _titleBlock, _subtitleBlock, _ruleBlock;
        private Image _halo, _rule;
        private Text _subtitle;
        private Button _continue, _newRun, _forms, _journal, _settings, _stage;
        private RectTransform _menu;
        private CanvasGroup _confirm;
        private CanvasGroup[] _staggered;

        private bool _canContinue;
        private Action _onContinue, _onNewRun, _onCodex, _onJournal, _onSettings, _onStage;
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
            _subtitle = Ui.Label(_subtitleBlock, "Text", SubtitleText, Ui.SmallSize, Ui.Faint);
            _subtitle.fontStyle = FontStyle.Italic;

            _ruleBlock = Ui.Rect(Root, "Rule");
            Ui.Anchor(_ruleBlock, 0.5f - RuleHalfWidth, RuleY - RuleThickness, 0.5f + RuleHalfWidth, RuleY + RuleThickness);
            _rule = Ui.Solid(_ruleBlock, "Line", Ui.Ember);

            _menu     = Ui.Rect(Root, "Menu");
            _continue = Ui.TextButton(_menu, "Continue", ContinueCaption, () => Fire(_onContinue));
            _newRun   = Ui.TextButton(_menu, "NewRun", NewRunCaption, OnNewRunTapped);
            _forms    = Ui.TextButton(_menu, "Forms", FormsCaption, () => Fire(_onCodex));
            _journal  = Ui.TextButton(_menu, "Journal", JournalCaption, () => Fire(_onJournal));
            _settings = Ui.TextButton(_menu, "Settings", SettingsCaption, () => Fire(_onSettings));
            _stage    = Ui.TextButton(_menu, "Stage", StageCaption, () => Fire(_onStage));
            Ui.Anchor((RectTransform)_stage.transform, StageXMin, StageTop - Ui.TouchHeight, StageXMax, StageTop);
            BuildConfirm();

            _staggered = new[]
            {
                Ui.Group(_titleBlock.gameObject), Ui.Group(_subtitleBlock.gameObject), Ui.Group(_ruleBlock.gameObject),
                Ui.Group(_continue.gameObject), Ui.Group(_newRun.gameObject),
                Ui.Group(_forms.gameObject), Ui.Group(_journal.gameObject), Ui.Group(_settings.gameObject), Ui.Group(_stage.gameObject),
            };
        }

        private void BuildConfirm()
        {
            RectTransform panel = Ui.Rect(Root, "Confirm");
            _confirm = Ui.Group(panel.gameObject);
            Ui.Anchor(Ui.Label(panel, "Question", AbandonQuestion, Ui.BodySize, Ui.Bone).rectTransform,
                      TextXMin, RowBottom(0), TextXMax, RowBottom(0) + Ui.TouchHeight);
            // The harmless answer sits where the finger already is.
            PlaceRow(Ui.TextButton(panel, "Keep", KeepCaption, () => ShowConfirm(false)), 1);
            PlaceRow(Ui.TextButton(panel, "Abandon", AbandonCaption, () => Fire(_onNewRun)), 2);
        }

        /// <param name="onStage">The way to the 3D stage, or null to leave its button out.</param>
        /// <param name="notice">Something the player must be told once, in place of the subtitle; null for none.</param>
        public void Show(bool canContinue, int runNumber, string notice, Action onContinue, Action onNewRun,
                         Action onCodex, Action onJournal, Action onSettings, Action onStage = null)
        {
            _canContinue = canContinue;
            _onContinue  = onContinue;
            _onNewRun    = onNewRun;
            _onCodex     = onCodex;
            _onJournal   = onJournal;
            _onSettings  = onSettings;
            _onStage     = onStage;
            _done        = false;

            Color accent = App.Accent;
            _rule.color = Ui.WithAlpha(accent, RuleAlpha);
            _halo.color = Ui.WithAlpha(accent, HaloAlphaLow);

            Ui.SetCaption(_continue, runNumber > 0 ? string.Format(ContinueRunFormat, runNumber) : ContinueCaption);
            _subtitle.text  = notice ?? SubtitleText;
            _subtitle.color = notice != null ? Ui.Bone : Ui.Faint;

            _stage.gameObject.SetActive(onStage != null);
            _continue.gameObject.SetActive(canContinue);
            int row = 0;
            if (canContinue) PlaceRow(_continue, row++);
            PlaceRow(_newRun, row++);
            PlaceSmall(_forms, row, 0);
            PlaceSmall(_journal, row, 1);
            PlaceSmall(_settings, row, 2);

            _menu.gameObject.SetActive(true);
            _confirm.gameObject.SetActive(false);

            foreach (CanvasGroup group in _staggered)
            {
                group.alpha = 0f;
                group.blocksRaycasts = false;   // no button may be pressed before it can be seen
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

        private static float RowBottom(int row) => ButtonTop - row * (Ui.TouchHeight + ButtonGap) - Ui.TouchHeight;

        private static void PlaceRow(Button button, int row)
            => Ui.Anchor((RectTransform)button.transform, ButtonXMin, RowBottom(row), ButtonXMax, RowBottom(row) + Ui.TouchHeight);

        private static void PlaceSmall(Button button, int row, int column)
        {
            float width = (SmallRowXMax - SmallRowXMin - SmallGap * 2f) / 3f;
            float left  = SmallRowXMin + column * (width + SmallGap);
            Ui.Anchor((RectTransform)button.transform, left, RowBottom(row), left + width, RowBottom(row) + Ui.TouchHeight);
        }

        private void OnNewRunTapped()
        {
            if (_canContinue) ShowConfirm(true);
            else              Fire(_onNewRun);
        }

        private void ShowConfirm(bool asking)
        {
            if (_done) return;
            _menu.gameObject.SetActive(!asking);
            _confirm.gameObject.SetActive(asking);
            if (asking) StartCoroutine(RevealConfirm());
        }

        // Deaf until it is fully drawn, so a double tap on "Begin a new run" cannot answer it.
        private IEnumerator RevealConfirm()
        {
            _confirm.alpha = 0f;
            _confirm.blocksRaycasts = false;
            yield return Fx.Fade(_confirm, 1f, ConfirmFadeSeconds);
            _confirm.blocksRaycasts = true;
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
            group.blocksRaycasts = true;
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
