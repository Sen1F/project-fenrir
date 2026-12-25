using System;
using System.Collections;
using Fenrir.Config;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The Awakening: the player names themselves, the hidden seed reveals their element,
    /// and they either accept it or spend the slot's single reroll. Happens once per slot.
    /// </summary>
    public sealed class AwakeningScreen : SliceScreen
    {
        // ── Copy ──────────────────────────────────────────────────────────────
        private const string PromptText       = "The ash is quiet. It waits for a name.";
        private const string PlaceholderText  = "your name";
        private const string SpeakCaption     = "Speak it";
        private const string FirstWhisper     = "The ash hears you, {0}. Something stirs.";
        private const string RerollWhisper    = "What you were given is gone. Something else stirs.";
        private const string AcceptCaption    = "Accept it";
        private const string AskCaption       = "Ask again";
        private const string WarningText      = "To ask again is to give this up for good. It will not come back, and you will not be asked twice.";
        private const string SurrenderCaption = "Give it up";
        private const string KeepCaption      = "Keep it";

        // ── Type ──────────────────────────────────────────────────────────────
        private const int RevealNameSize = 150;
        private const int FieldTextSize  = 64;

        // ── Backdrop dim (0 visible, 1 black) and own veil ───────────────────
        private const float NameDim        = 0.55f;
        private const float RevealDim      = 0.95f;
        private const float RevealRestDim  = 0.80f;
        private const float RevealVeil     = 0.55f;
        private const float RestVeil       = 0.35f;

        // ── Glow ──────────────────────────────────────────────────────────────
        private const float GlowStartScale   = 0.45f;
        private const float GlowPeakAlpha    = 0.95f;
        private const float GlowRestAlpha    = 0.70f;
        private const float GlowBreathScale  = 0.035f;
        private const float GlowBreathPeriod = 5.5f;
        private const float GlowCollapseScale = 0.2f;
        private const float GlowOutroScale   = 1.35f;
        private const float FlashAlpha       = 0.18f;

        // ── Timing, seconds ───────────────────────────────────────────────────
        private const float IntroDimSeconds    = 1.6f;
        private const float PromptFadeSeconds  = 1.6f;
        private const float FieldDelaySeconds  = 0.5f;
        private const float FieldFadeSeconds   = 1.0f;
        private const float NameOutSeconds     = 0.9f;
        private const float DarkenSeconds      = 1.4f;
        private const float DarkHoldSeconds    = 1.0f;
        private const float WhisperInSeconds   = 1.4f;
        private const float WhisperHoldSeconds = 1.4f;
        private const float WhisperOutSeconds  = 1.1f;
        private const float SwellSeconds       = 3.2f;
        private const float SettleSeconds      = 1.8f;
        private const float FlashSeconds       = 1.2f;
        private const float TitleFadeSeconds   = 1.8f;
        private const float SubtitleDelay      = 0.6f;
        private const float SubtitleFadeSeconds = 1.8f;
        private const float RestDimSeconds     = 3.0f;
        private const float ChoiceDelaySeconds = 0.9f;
        private const float ChoiceFadeSeconds  = 1.0f;
        private const float SwapFadeSeconds    = 0.45f;
        private const float CollapseSeconds    = 1.4f;
        private const float OutroSeconds       = 1.6f;
        private const float RejectShakePixels  = 14f;
        private const float RejectShakeSeconds = 0.35f;

        // ── Layout, fractions of the screen ───────────────────────────────────
        private const float PromptBottom = 0.86f, PromptTop = 0.94f;
        private const float FieldLeft = 0.32f, FieldRight = 0.68f, FieldBottom = 0.72f, FieldTop = 0.85f;
        private const float RuleHeight = 0.003f;
        private const float SpeakLeft = 0.42f, SpeakRight = 0.58f, SpeakBottom = 0.57f, SpeakTop = SpeakBottom + Ui.TouchHeight;
        private const float WhisperBottom = 0.46f, WhisperTop = 0.54f;
        private const float GlowLeft = 0.18f, GlowRight = 0.82f, GlowBottom = 0.02f, GlowTop = 0.98f;
        private const float TitleBottom = 0.50f, TitleTop = 0.66f;
        private const float SubtitleBottom = 0.40f, SubtitleTop = 0.48f;
        private const float WarningBottom = 0.25f, WarningTop = 0.34f;
        private const float ChoiceBottom = 0.08f, ChoiceTop = ChoiceBottom + Ui.TouchHeight;
        private const float PairLeftMin = 0.30f, PairLeftMax = 0.48f, PairRightMin = 0.52f, PairRightMax = 0.70f;
        private const float SoloMin = 0.41f, SoloMax = 0.59f;
        private const float TextMarginMin = 0.10f, TextMarginMax = 0.90f;
        private const float FieldTextInset = 0.02f;

        private enum Step { Name, Reveal, Choose, Confirm, Done }

        private Image _veil;

        private CanvasGroup _nameGroup;
        private Text _prompt;
        private InputField _field;
        private RectTransform _fieldRect;
        private Button _speak;
        private CanvasGroup _lowerGroup;
        private CanvasGroup _speakGroup;
        private Coroutine _shake;

        private Text _whisper;
        private Image _glow;
        private RectTransform _glowRect;
        private Text _title;
        private Text _subtitle;

        private CanvasGroup _choiceGroup;
        private Button _accept;
        private Button _ask;
        private CanvasGroup _confirmGroup;
        private Text _warning;

        private Element _element;
        private bool _canReroll;
        private bool _rerolled;
        private Func<Element, Element> _reroll;
        private Action<string, Element, bool> _onDone;
        private string _name;

        private Step _step;
        private bool _busy;
        private bool _doneFired;
        private bool _breathing;
        private float _breathClock;

        public void Show(Element seedElement, bool canReroll, Func<Element, Element> reroll, Action<string, Element, bool> onDone)
        {
            _element   = seedElement;
            _reroll    = reroll;
            _canReroll = canReroll && reroll != null;
            _onDone    = onDone;
            _rerolled  = false;
            _doneFired = false;
            _name      = string.Empty;

            ResetWidgets();
            App.Present(this);
        }

        protected override void Build()
        {
            _veil = Ui.Solid(Root, "Veil", Ui.WithAlpha(Ui.Ink, 0f));

            // Name step. Kept in the upper half so the iOS keyboard leaves it visible.
            _nameGroup = Ui.Group(Ui.Rect(Root, "Name").gameObject);
            _prompt = Ui.Label(_nameGroup.transform, "Prompt", PromptText, Ui.BodySize, Ui.Faint);
            Ui.Anchor(_prompt.rectTransform, TextMarginMin, PromptBottom, TextMarginMax, PromptTop);
            BuildField(_nameGroup.transform);
            _speak = Ui.TextButton(_nameGroup.transform, "Speak", SpeakCaption, TrySubmitName);
            Ui.Anchor((RectTransform)_speak.transform, SpeakLeft, SpeakBottom, SpeakRight, SpeakTop);
            // Field and button arrive after the prompt, so each gets its own fade.
            _lowerGroup = Ui.Group(_fieldRect.gameObject);
            _speakGroup = Ui.Group(_speak.gameObject);

            // Reveal.
            _glow = Ui.Picture(Root, "Glow", Art.Get("glow_soft"), Ui.Clear);
            _glowRect = _glow.rectTransform;
            Ui.Anchor(_glowRect, GlowLeft, GlowBottom, GlowRight, GlowTop);

            _whisper = Ui.Label(Root, "Whisper", string.Empty, Ui.BodySize, Ui.Bone);
            Ui.Anchor(_whisper.rectTransform, TextMarginMin, WhisperBottom, TextMarginMax, WhisperTop);
            _whisper.fontStyle = FontStyle.Italic;

            _title = Ui.Label(Root, "Element", string.Empty, RevealNameSize, Ui.Bone);
            Ui.Anchor(_title.rectTransform, TextMarginMin, TitleBottom, TextMarginMax, TitleTop);

            _subtitle = Ui.Label(Root, "Subtitle", string.Empty, Ui.BodySize, Ui.Bone);
            Ui.Anchor(_subtitle.rectTransform, TextMarginMin, SubtitleBottom, TextMarginMax, SubtitleTop);
            _subtitle.fontStyle = FontStyle.Italic;

            // Choices.
            _choiceGroup = Ui.Group(Ui.Rect(Root, "Choices").gameObject);
            _accept = Ui.TextButton(_choiceGroup.transform, "Accept", AcceptCaption, OnAccept);
            _ask    = Ui.TextButton(_choiceGroup.transform, "Ask", AskCaption, OnAsk);
            Ui.Anchor((RectTransform)_ask.transform, PairRightMin, ChoiceBottom, PairRightMax, ChoiceTop);

            _confirmGroup = Ui.Group(Ui.Rect(Root, "Confirm").gameObject);
            _warning = Ui.Label(_confirmGroup.transform, "Warning", WarningText, Ui.BodySize, Ui.Bone);
            Ui.Anchor(_warning.rectTransform, TextMarginMin, WarningBottom, TextMarginMax, WarningTop);
            Button surrender = Ui.TextButton(_confirmGroup.transform, "Surrender", SurrenderCaption, OnSurrender);
            Ui.Anchor((RectTransform)surrender.transform, PairLeftMin, ChoiceBottom, PairLeftMax, ChoiceTop);
            Button keep = Ui.TextButton(_confirmGroup.transform, "Keep", KeepCaption, OnKeep);
            Ui.Anchor((RectTransform)keep.transform, PairRightMin, ChoiceBottom, PairRightMax, ChoiceTop);
        }

        private void BuildField(Transform parent)
        {
            _fieldRect = Ui.Rect(parent, "Field");
            Ui.Anchor(_fieldRect, FieldLeft, FieldBottom, FieldRight, FieldTop);

            // Transparent but raycastable, so a tap anywhere on the line focuses the field.
            var hit = _fieldRect.gameObject.AddComponent<Image>();
            hit.color = Ui.Clear;

            Image rule = Ui.Solid(_fieldRect, "Rule", Ui.Faint);
            Ui.Anchor(rule.rectTransform, 0f, 0f, 1f, RuleHeight / (FieldTop - FieldBottom));

            Text placeholder = Ui.Label(_fieldRect, "Placeholder", PlaceholderText, FieldTextSize, Ui.WithAlpha(Ui.Ash, 0.8f));
            placeholder.fontStyle = FontStyle.Italic;
            Text text = Ui.Label(_fieldRect, "Text", string.Empty, FieldTextSize, Ui.Bone);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            foreach (Text t in new[] { placeholder, text })
                Ui.Anchor(t.rectTransform, FieldTextInset, FieldTextInset, 1f - FieldTextInset, 1f);

            _field = _fieldRect.gameObject.AddComponent<InputField>();
            _field.textComponent = text;
            _field.placeholder = placeholder;
            _field.targetGraphic = hit;
            _field.characterLimit = GameConfig.MaxNameLength;
            _field.lineType = InputField.LineType.SingleLine;
            _field.contentType = InputField.ContentType.Standard;
            _field.keyboardType = TouchScreenKeyboardType.Default;
            _field.customCaretColor = true;
            _field.caretColor = Ui.Bone;
            _field.selectionColor = Ui.WithAlpha(Ui.Ember, 0.3f);
            _field.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colours = _field.colors;
            colours.normalColor = colours.highlightedColor = colours.pressedColor = colours.selectedColor = Color.white;
            _field.colors = colours;

            _field.onValueChanged.AddListener(_ => RefreshSpeak());
            _field.onEndEdit.AddListener(_ =>
            {
                // The iOS keyboard ends editing on Done and on dismissal; only Done submits.
                TouchScreenKeyboard keyboard = _field.touchScreenKeyboard;
                if (keyboard != null && keyboard.status == TouchScreenKeyboard.Status.Done) TrySubmitName();
            });
        }

        private void ResetWidgets()
        {
            _step = Step.Name;
            _busy = true;
            _breathing = false;
            _breathClock = 0f;

            _veil.color = Ui.WithAlpha(Ui.Ink, 0f);

            SetGroup(_nameGroup, 0f, false);
            _prompt.color = Ui.WithAlpha(_prompt.color, 0f);
            _lowerGroup.alpha = 0f;
            _speakGroup.alpha = 0f;
            _fieldRect.anchoredPosition = Vector2.zero;
            _field.text = string.Empty;
            _field.interactable = true;
            RefreshSpeak();

            _whisper.text = string.Empty;
            _whisper.color = Ui.WithAlpha(Ui.Bone, 0f);
            _glow.color = Ui.Clear;
            _glowRect.localScale = Vector3.one;
            _title.color = Ui.WithAlpha(Ui.Bone, 0f);
            _subtitle.color = Ui.WithAlpha(Ui.Bone, 0f);

            SetGroup(_choiceGroup, 0f, false);
            SetGroup(_confirmGroup, 0f, false);
        }

        protected internal override void OnShown()
        {
            StartCoroutine(NameIntro());
        }

        protected internal override void OnHidden()
        {
            _breathing = false;
        }

        private void Update()
        {
            if (_breathing)
            {
                _breathClock += Time.deltaTime;
                float s = 1f + GlowBreathScale * Mathf.Sin(_breathClock * Mathf.PI * 2f / GlowBreathPeriod);
                _glowRect.localScale = new Vector3(s, s, 1f);
            }

            if (_step == Step.Name && !_busy)
            {
                Keyboard keyboard = Keyboard.current;
                if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                    TrySubmitName();
            }
        }

        // ── Step 1: name ──────────────────────────────────────────────────────

        private IEnumerator NameIntro()
        {
            App.Backdrop.SetDim(NameDim, IntroDimSeconds);
            _nameGroup.alpha = 1f;

            yield return Fx.Fade(_prompt, Ui.Faint.a, PromptFadeSeconds);
            yield return Fx.Wait(FieldDelaySeconds);
            StartCoroutine(Fx.Fade(_speakGroup, 1f, FieldFadeSeconds));
            yield return Fx.Fade(_lowerGroup, 1f, FieldFadeSeconds);

            SetGroup(_nameGroup, 1f, true);
            _busy = false;
            _field.ActivateInputField();
        }

        private void RefreshSpeak() => _speak.interactable = TrimmedName().Length > 0;

        private string TrimmedName() => (_field.text ?? string.Empty).Trim();

        private void TrySubmitName()
        {
            if (_step != Step.Name || _busy) return;

            string name = TrimmedName();
            if (name.Length == 0)
            {
                if (_shake != null) StopCoroutine(_shake);
                _fieldRect.anchoredPosition = Vector2.zero;
                _shake = StartCoroutine(Fx.Shake(_fieldRect, RejectShakePixels, RejectShakeSeconds));
                _field.ActivateInputField();
                return;
            }

            _name = name;
            _busy = true;
            _step = Step.Reveal;
            _field.DeactivateInputField();
            _field.interactable = false;
            SetGroup(_nameGroup, _nameGroup.alpha, false);
            StartCoroutine(Reveal(string.Format(FirstWhisper, _name), Fx.Fade(_nameGroup, 0f, NameOutSeconds)));
        }

        // ── Step 2: reveal ────────────────────────────────────────────────────

        private IEnumerator Reveal(string whisper, IEnumerator clearPrevious)
        {
            App.Backdrop.SetDim(RevealDim, DarkenSeconds);
            StartCoroutine(Fx.Fade(_veil, RevealVeil, DarkenSeconds));
            yield return clearPrevious;
            yield return Fx.Wait(DarkHoldSeconds);

            _whisper.text = whisper;
            yield return Fx.Fade(_whisper, 1f, WhisperInSeconds);
            yield return Fx.Wait(WhisperHoldSeconds);
            yield return Fx.Fade(_whisper, 0f, WhisperOutSeconds);

            Color colour = ElementPalette.ColourOf(_element);
            App.Backdrop.SetAccent(colour);

            _glow.color = Ui.WithAlpha(colour, 0f);
            _glowRect.localScale = new Vector3(GlowStartScale, GlowStartScale, 1f);
            Feedback.Play(SoundCue.Awakening);      // its peak falls SwellSeconds in, with the name
            yield return Fx.Over(SwellSeconds, t =>
            {
                float e = Fx.EaseInOut(t);
                float s = Mathf.Lerp(GlowStartScale, 1f, Fx.EaseOut(t));
                _glowRect.localScale = new Vector3(s, s, 1f);
                _glow.color = Ui.WithAlpha(colour, GlowPeakAlpha * e);
            });

            App.Backdrop.Flash(Ui.WithAlpha(colour, FlashAlpha), FlashSeconds);
            _breathClock = 0f;
            _breathing = true;
            StartCoroutine(Fx.Fade(_glow, GlowRestAlpha, SettleSeconds));
            App.Backdrop.SetDim(RevealRestDim, RestDimSeconds);
            StartCoroutine(Fx.Fade(_veil, RestVeil, RestDimSeconds));

            _title.text = Spaced(ElementPalette.DisplayName(_element));
            _subtitle.text = ElementPalette.Subtitle(_element);
            StartCoroutine(Fx.Fade(_title, 1f, TitleFadeSeconds));
            yield return Fx.Wait(SubtitleDelay);
            yield return Fx.Fade(_subtitle, Ui.Faint.a, SubtitleFadeSeconds);
            yield return Fx.Wait(ChoiceDelaySeconds);

            LayoutChoices();
            _step = Step.Choose;
            yield return Fx.Fade(_choiceGroup, 1f, ChoiceFadeSeconds);
            SetGroup(_choiceGroup, 1f, true);
            _busy = false;
        }

        // Letter-spaced capitals read as an inscription rather than a label.
        private static string Spaced(string word) => string.Join(" ", word.ToCharArray());

        private void LayoutChoices()
        {
            bool offerReroll = _canReroll && !_rerolled;
            _ask.gameObject.SetActive(offerReroll);
            if (offerReroll) Ui.Anchor((RectTransform)_accept.transform, PairLeftMin, ChoiceBottom, PairLeftMax, ChoiceTop);
            else Ui.Anchor((RectTransform)_accept.transform, SoloMin, ChoiceBottom, SoloMax, ChoiceTop);
        }

        // ── Step 3: choose ────────────────────────────────────────────────────

        private void OnAccept()
        {
            if (_step != Step.Choose || _busy || _doneFired) return;
            _busy = true;
            _step = Step.Done;
            SetGroup(_choiceGroup, _choiceGroup.alpha, false);
            StartCoroutine(Outro());
        }

        private IEnumerator Outro()
        {
            _breathing = false;
            Color colour = ElementPalette.ColourOf(_element);
            App.Backdrop.Flash(Ui.WithAlpha(colour, FlashAlpha), OutroSeconds);
            App.Backdrop.SetDim(0f, OutroSeconds);
            StartCoroutine(Fx.Fade(_choiceGroup, 0f, OutroSeconds));
            StartCoroutine(Fx.Fade(_subtitle, 0f, OutroSeconds));
            StartCoroutine(Fx.Fade(_title, 0f, OutroSeconds));
            StartCoroutine(Fx.Fade(_veil, 0f, OutroSeconds));
            StartCoroutine(Fx.Scale(_glowRect, GlowOutroScale, OutroSeconds));
            yield return Fx.Fade(_glow, 0f, OutroSeconds);

            if (_doneFired) yield break;
            _doneFired = true;
            _onDone?.Invoke(_name, _element, _rerolled);
        }

        private void OnAsk()
        {
            if (_step != Step.Choose || _busy || !_canReroll || _rerolled) return;
            _step = Step.Confirm;
            StartCoroutine(Swap(_choiceGroup, _confirmGroup));
        }

        private void OnKeep()
        {
            if (_step != Step.Confirm || _busy) return;
            _step = Step.Choose;
            StartCoroutine(Swap(_confirmGroup, _choiceGroup));
        }

        private void OnSurrender()
        {
            if (_step != Step.Confirm || _busy || _rerolled) return;
            _busy = true;
            _rerolled = true;
            _step = Step.Reveal;
            SetGroup(_confirmGroup, _confirmGroup.alpha, false);

            // The reroll is spent the instant it is confirmed; nothing after this can restore it.
            _element = _reroll(_element);
            StartCoroutine(Reveal(RerollWhisper, Collapse()));
        }

        private IEnumerator Collapse()
        {
            _breathing = false;
            StartCoroutine(Fx.Fade(_confirmGroup, 0f, CollapseSeconds));
            StartCoroutine(Fx.Fade(_title, 0f, CollapseSeconds));
            StartCoroutine(Fx.Fade(_subtitle, 0f, CollapseSeconds));
            StartCoroutine(Fx.Scale(_glowRect, GlowCollapseScale, CollapseSeconds));
            yield return Fx.Fade(_glow, 0f, CollapseSeconds);
        }

        private IEnumerator Swap(CanvasGroup from, CanvasGroup to)
        {
            _busy = true;
            SetGroup(from, from.alpha, false);
            yield return Fx.Fade(from, 0f, SwapFadeSeconds);
            yield return Fx.Fade(to, 1f, SwapFadeSeconds);
            SetGroup(to, 1f, true);
            _busy = false;
        }

        private static void SetGroup(CanvasGroup group, float alpha, bool live)
        {
            group.alpha = alpha;
            group.interactable = live;
            group.blocksRaycasts = live;
        }
    }
}
