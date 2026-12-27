using System;
using System.Collections;
using Fenrir.Stage;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The first screen: the name, one line of mood and the ways in. The ravine and its duel come
    /// first, the run through the forest second. Starting a new run while one is in progress asks
    /// before it throws that run away.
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
        private const string StageCaption     = "Enter the ravine";
        private const string PractiseCaption  = "Practise first";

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
        private const float HaloAlphaLow      = 0.03f;
        private const float HaloAlphaHigh     = 0.07f;
        private const float HaloBreathSeconds = 6f;

        private const float ButtonXMin        = 0.34f;
        private const float ButtonXMax        = 0.66f;
        private const float ButtonTop         = 0.50f;
        private const float ButtonGap         = 0.02f;
        // The run's one or two buttons share the row under the ravine; Forms, Journal and Settings the last.
        private const float SharedRowXMin     = 0.22f;
        private const float SharedRowXMax     = 0.78f;
        private const float SharedGap         = 0.015f;

        private const float FirstDelay        = 0.25f;
        private const float Stagger           = 0.18f;
        private const float FadeSeconds       = 0.9f;
        private const float RisePixels        = 18f;
        private const float ConfirmFadeSeconds = 0.35f;

        private RectTransform _titleBlock, _subtitleBlock, _ruleBlock;
        private Image _halo, _rule;
        private Text _subtitle;
        private Button _continue, _newRun, _forms, _journal, _settings, _stage, _practise, _keep;
        private readonly StageDuelFlowFocus _focus = new();
        private RectTransform _menu;
        private CanvasGroup _confirm;
        private CanvasGroup[] _staggered;

        private bool _canContinue;
        private Action _onContinue, _onNewRun, _onCodex, _onJournal, _onSettings, _onStage, _onPractise;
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
            _stage    = Ui.TextButton(_menu, "Stage", StageCaption, () => Fire(_onStage));
            _practise = Ui.TextButton(_menu, "Practise", PractiseCaption, () => Fire(_onPractise));
            _continue = Ui.TextButton(_menu, "Continue", ContinueCaption, () => Fire(_onContinue));
            _newRun   = Ui.TextButton(_menu, "NewRun", NewRunCaption, OnNewRunTapped);
            _forms    = Ui.TextButton(_menu, "Forms", FormsCaption, () => Fire(_onCodex));
            _journal  = Ui.TextButton(_menu, "Journal", JournalCaption, () => Fire(_onJournal));
            _settings = Ui.TextButton(_menu, "Settings", SettingsCaption, () => Fire(_onSettings));
            BuildConfirm();
            foreach (Button button in new[] { _stage, _practise, _continue, _newRun, _forms, _journal, _settings }) _focus.Add(button);

            _staggered = new[]
            {
                Ui.Group(_titleBlock.gameObject), Ui.Group(_subtitleBlock.gameObject), Ui.Group(_ruleBlock.gameObject),
                Ui.Group(_stage.gameObject), Ui.Group(_practise.gameObject), Ui.Group(_continue.gameObject), Ui.Group(_newRun.gameObject),
                Ui.Group(_forms.gameObject), Ui.Group(_journal.gameObject), Ui.Group(_settings.gameObject),
            };
        }

        private void BuildConfirm()
        {
            RectTransform panel = Ui.Rect(Root, "Confirm");
            _confirm = Ui.Group(panel.gameObject);
            Ui.Anchor(Ui.Label(panel, "Question", AbandonQuestion, Ui.BodySize, Ui.Bone).rectTransform,
                      TextXMin, RowBottom(0), TextXMax, RowBottom(0) + Ui.TouchHeight);
            // The harmless answer sits where the finger already is.
            _keep = Ui.TextButton(panel, "Keep", KeepCaption, () => ShowConfirm(false));
            Button abandon = Ui.TextButton(panel, "Abandon", AbandonCaption, () => Fire(_onNewRun));
            PlaceRow(_keep, 1);
            PlaceRow(abandon, 2);
            _focus.Add(_keep);
            _focus.Add(abandon);
        }

        /// <param name="onStage">The way into the ravine.</param>
        /// <param name="onPractise">The same enemy, slower and unable to kill.</param>
        /// <param name="ravineOnly">Nothing but the ravine is offered.</param>
        /// <param name="notice">Something the player must be told once, in place of the subtitle; null for none.</param>
        public void Show(bool canContinue, bool ravineOnly, int runNumber, string notice, Action onContinue, Action onNewRun,
                         Action onCodex, Action onJournal, Action onSettings, Action onStage, Action onPractise)
        {
            _canContinue = canContinue;
            _onContinue  = onContinue;
            _onNewRun    = onNewRun;
            _onCodex     = onCodex;
            _onJournal   = onJournal;
            _onSettings  = onSettings;
            _onStage     = onStage;
            _onPractise  = onPractise;
            _done        = false;

            Color accent = App.Accent;
            _rule.color = Ui.WithAlpha(accent, RuleAlpha);
            _halo.color = Ui.WithAlpha(accent, HaloAlphaLow);

            Ui.SetCaption(_continue, runNumber > 0 ? string.Format(ContinueRunFormat, runNumber) : ContinueCaption);
            _subtitle.text  = notice ?? SubtitleText;
            _subtitle.color = notice != null ? Ui.Bone : Ui.Faint;

            foreach (Button button in new[] { _newRun, _forms, _journal, _settings }) button.gameObject.SetActive(!ravineOnly);
            _continue.gameObject.SetActive(canContinue && !ravineOnly);
            if (ravineOnly)
            {
                PlaceRow(_stage, 0);
                PlaceRow(_practise, 1);
            }
            else
            {
                PlaceShared(_stage, 0, 0, 2);
                PlaceShared(_practise, 0, 1, 2);
            }
            if (canContinue)
            {
                PlaceShared(_continue, 1, 0, 2);
                PlaceShared(_newRun, 1, 1, 2);
            }
            else PlaceRow(_newRun, 1);
            PlaceShared(_forms, 2, 0, 3);
            PlaceShared(_journal, 2, 1, 3);
            PlaceShared(_settings, 2, 2, 3);
            _focus.Set(_stage);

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

        private static void PlaceShared(Button button, int row, int column, int columns)
        {
            float width = (SharedRowXMax - SharedRowXMin - SharedGap * (columns - 1)) / columns;
            float left  = SharedRowXMin + column * (width + SharedGap);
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
            _focus.Set(asking ? _keep : _newRun);
            if (asking) StartCoroutine(RevealConfirm());
        }

        private void Update()
        {
            if (_done) return;
            Keyboard keys = Keyboard.current;
            bool back = keys != null && keys.escapeKey.wasPressedThisFrame || PadInUse.GoesBack;
            if (back && _confirm.gameObject.activeSelf) ShowConfirm(false);
            else _focus.Read();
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
