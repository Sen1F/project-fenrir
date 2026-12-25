using System;
using System.Collections;
using Fenrir.Config;
using Fenrir.Run;
using UnityEngine;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// A shrine on the path. Touching it either answers with an evolution, stays cold, or
    /// shows that it has already answered. The screen never says why. Once a few answers have been
    /// watched, a tap goes straight to the words.
    /// </summary>
    public sealed class ShrineScreen : SliceScreen
    {
        private const string ShrineArt     = "shrine";
        private const string ContinueText  = "continue";

        // Dormant: the stone barely remembers its colour.
        private const float DormantGlow        = 0.18f;
        private const float DormantBreath      = 0.05f;
        private const float DormantBreathSpeed = 0.6f;
        private const float ColdGlow           = 0.06f;
        private const float IntroFadeSeconds   = 1.2f;
        private const float TouchFadeSeconds   = 0.6f;

        // Resistance (0–3 s): the glow forces its way up and the frame trembles harder.
        private const float ResistSeconds       = 3f;
        private const float ResistPeakGlow      = 1.8f;
        private const float ResistFlicker       = 0.45f;
        private const float ResistFlickerSpeed  = 9f;
        private const float ResistShakeMax      = 22f;
        private const float ResistGrowth        = 1.06f;
        private const float ResistTintMax       = 0.22f;

        // Break (3–6 s): colour floods everything, then drains into black.
        private const float BreakFlashSeconds   = 1.2f;
        private const float BreakFloodSeconds   = 0.18f;
        private const float BreakFloodAlpha     = 0.92f;
        private const float BreakGlow           = 3f;
        private const float BreakShake          = 48f;
        private const float BreakShakeSeconds   = 1.4f;
        private const float BreakNudge          = 1f;   // Backdrop kicks are normalised; 1 is the hardest
        private const float BreakHoldSeconds    = 1f;
        private const float BreakDrainSeconds   = 2f;

        // Stillness (6–8 s): the name alone, then the line beneath it.
        private const float NameFadeSeconds     = 1.4f;
        private const float LineDelaySeconds    = 0.4f;
        private const float LineFadeSeconds     = 1.2f;
        private const float ContinueDelay       = 1.2f;
        private const float ContinueFadeSeconds = 1.6f;
        private const float ContinueAlpha       = 0.45f;
        private const float RestoreSeconds      = 1.6f;
        private const float LeaveFadeSeconds    = 1f;

        // Silent and already answered.
        private const float SilentBeatSeconds   = 2.6f;
        private const float SilentCoolSeconds   = 2f;
        private const float PulseUpSeconds      = 0.35f;
        private const float PulseDownSeconds    = 0.9f;
        private const float PulseGlow           = 0.55f;
        private const float OutcomeLineSeconds  = 1.6f;

        private RectTransform _stage;
        private LayeredArt _shrine;
        private Text _title;
        private Text _prompt;
        private Button _accept;
        private CanvasGroup _acceptGroup;
        private Text _outcomeLine;
        private Image _flood;
        private Image _black;
        private Text _formName;
        private Text _formLine;
        private Text _continue;
        private Button _catcher;

        private RunNode _node;
        private Color _colour;
        private Func<ShrineResult> _touch;
        private Func<bool> _maySkip;
        private Action _onDone;
        private ShrineResult _result;

        private bool _touched;
        private bool _breathing;
        private bool _nameShown;
        private bool _continueShown;
        private bool _fastForward;
        private bool _finished;
        private bool _dimmed;
        private bool _skippable;

        protected override void Build()
        {
            _stage = Ui.Rect(Root, "Stage");

            _shrine = LayeredArt.Create(_stage, "Shrine");
            Ui.Anchor(_shrine.Rect, 0.36f, 0.30f, 0.64f, 0.82f);

            _title = Ui.Label(_stage, "Title", "", Ui.HeadingSize, Ui.Bone);
            Ui.Anchor(_title.rectTransform, 0.10f, 0.84f, 0.90f, 0.94f);

            _prompt = Ui.Label(_stage, "Prompt", "", Ui.BodySize, Ui.Faint);
            Ui.Anchor(_prompt.rectTransform, 0.15f, 0.18f, 0.85f, 0.28f);

            _outcomeLine = Ui.Label(_stage, "OutcomeLine", "", Ui.BodySize, Ui.Bone);
            _outcomeLine.fontStyle = FontStyle.Italic;
            Ui.Anchor(_outcomeLine.rectTransform, 0.15f, 0.16f, 0.85f, 0.28f);

            _accept = Ui.TextButton(_stage, "Accept", "", OnAccept);
            Ui.Anchor((RectTransform)_accept.transform, 0.36f, 0.045f, 0.64f, 0.045f + Ui.TouchHeight);
            _acceptGroup = Ui.Group(_accept.gameObject);

            _flood = Ui.Solid(Root, "Flood", Ui.Clear);
            _black = Ui.Solid(Root, "Black", Ui.WithAlpha(Ui.Ink, 0f));

            _formName = Ui.Label(Root, "FormName", "", Ui.TitleSize, Ui.Bone);
            Ui.Anchor(_formName.rectTransform, 0.10f, 0.50f, 0.90f, 0.66f);

            _formLine = Ui.Label(Root, "FormLine", "", Ui.BodySize, Ui.Bone);
            _formLine.fontStyle = FontStyle.Italic;
            Ui.Anchor(_formLine.rectTransform, 0.15f, 0.36f, 0.85f, 0.48f);

            _continue = Ui.Label(Root, "Continue", ContinueText, Ui.SmallSize, Ui.Faint);
            Ui.Anchor(_continue.rectTransform, 0.40f, 0.07f, 0.60f, 0.13f);

            // Invisible full-screen catcher; only active while a tap means something.
            Image catcherImage = Ui.Solid(Root, "Catcher", Ui.Clear);
            catcherImage.raycastTarget = true;
            _catcher = catcherImage.gameObject.AddComponent<Button>();
            _catcher.transition = Selectable.Transition.None;
            _catcher.navigation = new Navigation { mode = Navigation.Mode.None };
            _catcher.onClick.AddListener(OnCatcherTap);
        }

        /// <param name="maySkip">Asked once, when the answer begins: may the player tap through it?</param>
        public void Show(RunNode node, Element element, Func<ShrineResult> touch, Func<bool> maySkip, Action onDone)
        {
            _maySkip = maySkip;
            _node   = node;
            _colour = ElementPalette.ColourOf(element);
            _touch  = touch;
            _onDone = onDone;

            StopAllCoroutines();
            _touched = _nameShown = _continueShown = _fastForward = _finished = _dimmed = _skippable = false;
            _breathing = false;

            _stage.anchoredPosition = Vector2.zero;
            _stage.localScale = Vector3.one;
            Ui.Group(_stage.gameObject).alpha = 1f;

            _shrine.SetArt(ShrineArt);
            _shrine.SetAccent(_colour);
            _shrine.SetBodyColour(Ui.Ink);
            _shrine.SetGlowLevel(0f);
            _shrine.Rect.localScale = Vector3.one;

            _title.text  = node != null ? node.Title : "";
            _prompt.text = node != null ? node.Prompt : "";
            _title.color  = Ui.WithAlpha(Ui.Bone, 0f);
            _prompt.color = Ui.WithAlpha(Ui.Faint, 0f);
            Ui.SetCaption(_accept, node != null ? node.AcceptLabel : "");
            _accept.interactable = false;
            _acceptGroup.alpha = 0f;

            _outcomeLine.text = "";
            _outcomeLine.color = Ui.WithAlpha(Ui.Bone, 0f);
            _flood.color = Ui.WithAlpha(_colour, 0f);
            _black.color = Ui.WithAlpha(Ui.Ink, 0f);
            _formName.text = "";
            _formName.color = Ui.WithAlpha(_colour, 0f);
            _formLine.text = "";
            _formLine.color = Ui.WithAlpha(Ui.Bone, 0f);
            _continue.color = Ui.WithAlpha(Ui.Faint, 0f);
            _catcher.gameObject.SetActive(false);

            App.Present(this);
        }

        protected internal override void OnShown() => StartCoroutine(Arrive());

        protected internal override void OnHidden()
        {
            // Never leave the forest black if the screen is taken away mid-sequence.
            if (_dimmed) App.Backdrop.SetDim(0f, 0f);
            _dimmed = false;
            _breathing = false;
        }

        // ── Arrival ───────────────────────────────────────────────────────────

        private IEnumerator Arrive()
        {
            StartCoroutine(Fx.Fade(_title, Ui.Bone.a, IntroFadeSeconds));
            StartCoroutine(Fx.Fade(_prompt, Ui.Faint.a, IntroFadeSeconds));
            yield return Fx.Over(IntroFadeSeconds, t => _shrine.SetGlowLevel(DormantGlow * Fx.EaseInOut(t)));
            _breathing = true;
            StartCoroutine(Breathe());
            yield return Fx.Fade(_acceptGroup, 1f, IntroFadeSeconds);
            if (!_touched) _accept.interactable = true;
        }

        private IEnumerator Breathe()
        {
            float phase = 0f;
            while (_breathing)
            {
                phase += Time.deltaTime * DormantBreathSpeed;
                _shrine.SetGlowLevel(DormantGlow + Mathf.Sin(phase * Mathf.PI * 2f) * DormantBreath);
                yield return null;
            }
        }

        private void OnAccept()
        {
            if (_touched || _touch == null) return;
            _touched = true;
            _breathing = false;
            _accept.interactable = false;

            _result = _touch();
            _touch = null;
            _skippable = _maySkip != null && _maySkip();
            StartCoroutine(Answer());
        }

        private IEnumerator Answer()
        {
            StartCoroutine(Fx.Fade(_acceptGroup, 0f, TouchFadeSeconds));
            yield return Fx.Fade(_prompt, 0f, TouchFadeSeconds);
            _shrine.SetGlowLevel(DormantGlow);
            // Not sooner: the second tap of a double tap on the button would skip the answer unseen.
            _catcher.gameObject.SetActive(_skippable);

            switch (_result.Outcome)
            {
                case ShrineOutcome.Evolved:         yield return Evolve(); break;
                case ShrineOutcome.Silent:          yield return Silent(); break;
                case ShrineOutcome.AlreadyAnswered: yield return Answered(); break;
            }
        }

        // ── Evolved ───────────────────────────────────────────────────────────

        private IEnumerator Evolve()
        {
            float seed = UnityEngine.Random.value * 100f;
            Feedback.Play(SoundCue.ShrineResist);

            // Resistance: the glow climbs unevenly, as if pushing against something.
            yield return Fx.Over(ResistSeconds, t =>
            {
                float rise = Fx.EaseIn(t);
                float flicker = (Mathf.PerlinNoise(seed, t * ResistSeconds * ResistFlickerSpeed) - 0.5f) * 2f;
                float level = Mathf.Lerp(DormantGlow, ResistPeakGlow, rise) + flicker * ResistFlicker * rise;
                _shrine.SetGlowLevel(level);
                _shrine.Rect.localScale = Vector3.one * Mathf.Lerp(1f, ResistGrowth, rise);
                _stage.anchoredPosition = UnityEngine.Random.insideUnitCircle * (ResistShakeMax * rise);
                _flood.color = Ui.WithAlpha(_colour, ResistTintMax * rise * Mathf.Clamp01(0.6f + flicker * 0.4f));
            });
            _stage.anchoredPosition = Vector2.zero;

            // Break: the element takes the whole screen.
            Feedback.Play(SoundCue.ShrineBreak, HapticCue.Medium);
            App.Backdrop.Flash(_colour, BreakFlashSeconds);
            App.Backdrop.Nudge(UnityEngine.Random.insideUnitCircle.normalized * BreakNudge);
            _shrine.SetGlowLevel(BreakGlow);
            StartCoroutine(Fx.Shake(_stage, BreakShake, BreakShakeSeconds));
            yield return Fx.Fade(_flood, BreakFloodAlpha, BreakFloodSeconds);
            yield return Fx.Wait(BreakHoldSeconds);

            // Drain the colour into black; the forest goes with it.
            _dimmed = true;
            App.Backdrop.SetDim(1f, BreakDrainSeconds);
            StartCoroutine(Fx.Fade(_flood, 0f, BreakDrainSeconds));
            StartCoroutine(Fx.Fade(Ui.Group(_stage.gameObject), 0f, BreakDrainSeconds));
            yield return Fx.Fade(_black, 1f, BreakDrainSeconds);

            // Stillness.
            _formName.text = FormLibrary.NameOf(_result.EvolutionId);
            _formLine.text = _result.JournalLine;
            yield return Fx.Fade(_formName, 1f, NameFadeSeconds);
            _nameShown = true;
            _catcher.gameObject.SetActive(true);

            if (!_fastForward) yield return WaitOrSkip(LineDelaySeconds);
            if (_fastForward) _formLine.color = Ui.WithAlpha(Ui.Bone, Ui.Bone.a);
            else yield return Fx.Fade(_formLine, Ui.Bone.a, LineFadeSeconds);

            if (!_fastForward) yield return WaitOrSkip(ContinueDelay);
            _continueShown = true;
            yield return Fx.Fade(_continue, ContinueAlpha, ContinueFadeSeconds);
        }

        private IEnumerator WaitOrSkip(float seconds)
        {
            for (float t = 0f; t < seconds && !_fastForward; t += Time.deltaTime) yield return null;
        }

        // ── Silent ────────────────────────────────────────────────────────────

        private IEnumerator Silent()
        {
            Feedback.Play(SoundCue.ShrineSilent);
            // Long enough that the player starts to expect something.
            StartCoroutine(Fx.Over(SilentCoolSeconds, t => _shrine.SetGlowLevel(Mathf.Lerp(DormantGlow, ColdGlow, Fx.EaseInOut(t)))));
            yield return Fx.Wait(SilentBeatSeconds);
            yield return ShowOutcomeLine();
        }

        // ── Already answered ──────────────────────────────────────────────────

        private IEnumerator Answered()
        {
            Feedback.Play(SoundCue.ShrineAnswered);
            yield return Fx.Over(PulseUpSeconds, t => _shrine.SetGlowLevel(Mathf.Lerp(DormantGlow, PulseGlow, Fx.EaseOut(t))));
            yield return Fx.Over(PulseDownSeconds, t => _shrine.SetGlowLevel(Mathf.Lerp(PulseGlow, DormantGlow, Fx.EaseInOut(t))));
            yield return ShowOutcomeLine();
        }

        private IEnumerator ShowOutcomeLine()
        {
            _outcomeLine.text = _result.JournalLine;
            yield return Fx.Fade(_outcomeLine, Ui.Bone.a, OutcomeLineSeconds);
            _catcher.gameObject.SetActive(true);
            _continueShown = true;
            yield return Fx.Fade(_continue, ContinueAlpha, ContinueFadeSeconds);
        }

        // ── Skipped ───────────────────────────────────────────────────────────

        /// <summary>The state each sequence ends in, without the way there.</summary>
        private void ShowAnswerAtOnce()
        {
            _acceptGroup.alpha = 0f;
            _prompt.color = Ui.WithAlpha(_prompt.color, 0f);
            _stage.anchoredPosition = Vector2.zero;
            _shrine.Rect.localScale = Vector3.one;

            if (_result.Outcome == ShrineOutcome.Evolved)
            {
                _dimmed = true;
                App.Backdrop.SetDim(1f, 0f);
                Ui.Group(_stage.gameObject).alpha = 0f;
                _flood.color = Ui.WithAlpha(_colour, 0f);
                _black.color = Ui.WithAlpha(Ui.Ink, 1f);
                _formName.text  = FormLibrary.NameOf(_result.EvolutionId);
                _formName.color = Ui.WithAlpha(_colour, 1f);
                _formLine.text  = _result.JournalLine;
                _formLine.color = Ui.Bone;
            }
            else
            {
                _shrine.SetGlowLevel(_result.Outcome == ShrineOutcome.Silent ? ColdGlow : DormantGlow);
                _outcomeLine.text  = _result.JournalLine;
                _outcomeLine.color = Ui.Bone;
            }

            _nameShown = _continueShown = true;
            StartCoroutine(Fx.Fade(_continue, ContinueAlpha, ContinueFadeSeconds));
        }

        // ── Leaving ───────────────────────────────────────────────────────────

        private void OnCatcherTap()
        {
            if (_finished) return;
            if (_skippable && !_nameShown && !_continueShown)
            {
                StopAllCoroutines();
                ShowAnswerAtOnce();
                return;
            }
            if (!_continueShown)
            {
                // Once the name is up, a tap only hurries the rest; it never cuts the name short.
                if (_nameShown) _fastForward = true;
                return;
            }
            _finished = true;
            _catcher.gameObject.SetActive(false);
            StopAllCoroutines();
            StartCoroutine(Leave());
        }

        private IEnumerator Leave()
        {
            StartCoroutine(Fx.Fade(_continue, 0f, LeaveFadeSeconds));
            StartCoroutine(Fx.Fade(_outcomeLine, 0f, LeaveFadeSeconds));
            StartCoroutine(Fx.Fade(_formLine, 0f, LeaveFadeSeconds));
            yield return Fx.Fade(_formName, 0f, LeaveFadeSeconds);

            if (_dimmed)
            {
                App.Backdrop.SetDim(0f, RestoreSeconds);
                yield return Fx.Fade(_black, 0f, RestoreSeconds);
                _dimmed = false;
            }

            Action done = _onDone;
            _onDone = null;
            done?.Invoke();
        }
    }
}
