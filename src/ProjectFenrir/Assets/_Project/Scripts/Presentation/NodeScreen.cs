using System;
using System.Collections;
using Fenrir.Run;
using Fenrir.Stage;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// A single thing met on the path: the beat before a fight, an object to read, a creature
    /// to spare or hunt, or a waystone. The zone is set by the app before any Show call.
    /// </summary>
    public sealed class NodeScreen : SliceScreen
    {
        private enum Mode { Encounter, Lore, Creature, Waystone }

        // ── Text ──────────────────────────────────────────────────────────────
        private const string FaceItLabel   = "Face it";
        private const string ContinueLabel = "Continue";
        private const string RestLine      = "You rest. For a while, nothing finds you.";
        private const string WaystoneArt   = "waystone";

        // ── Layout (fractions of the screen) ──────────────────────────────────
        private const float EncounterArtLeft   = 0.30f;
        private const float EncounterArtBottom = 0.36f;
        private const float BossArtLeft        = 0.22f;
        private const float BossArtBottom      = 0.33f;
        private const float ObjectArtLeft      = 0.34f;
        private const float ObjectArtBottom    = 0.40f;
        private const float ArtTop             = 0.93f;
        private const float BandBottom         = -0.18f;
        private const float BandTop            = 0.50f;
        private const float BandSpill          = 0.05f;
        private const float TextSide           = 0.12f;
        private const float BodySide           = 0.15f;
        private const float TitleBottom        = 0.28f;
        private const float TitleTop           = 0.38f;
        private const float PromptBottom       = 0.19f;
        private const float PromptTop          = 0.28f;
        private const float RevealBottom       = 0.11f;
        private const float RevealTop          = 0.28f;
        private const float ChoicesLeft        = 0.25f;
        private const float ChoicesBottom      = 0.045f;
        private const float ChoicesTop         = ChoicesBottom + Ui.TouchHeight;
        private const float ChoiceSplit        = 0.46f;
        private const float SingleChoiceInset  = 0.27f;
        private const float AffordLeft         = 0.35f;
        private const float AffordBottom       = 0.055f;
        private const float AffordTop          = 0.10f;

        // ── Look ──────────────────────────────────────────────────────────────
        private const float BandAlpha          = 0.62f;
        private const float EncounterDim       = 0.45f;
        private const float BossDim            = 0.65f;
        private const float ObjectDim          = 0.30f;
        private const float RestDim            = 0.15f;
        private const float AffordAlpha        = 0.65f;
        private const float EmergeStartScale   = 0.90f;
        private const float RevealGlow         = 1.25f;
        private const float SwellGlow          = 2.6f;
        private const float SwellScale         = 1.04f;
        private const float CreatureLeftAlpha  = 0.25f;
        private const float BreathPeriod       = 5.2f;
        private const float BreathGlow         = 0.14f;
        private const float BreathScale        = 0.015f;

        // ── Timing (seconds) ──────────────────────────────────────────────────
        private const float DimSeconds           = 1.4f;
        private const float EmergeSeconds        = 2.4f;
        private const float BossEmergeSeconds    = 3.4f;
        private const float GlowDelay            = 0.6f;
        private const float GlowSeconds          = 2.0f;
        private const float TitleDelay           = 1.2f;
        private const float TitleFadeSeconds     = 1.2f;
        private const float PromptDelay          = 0.5f;
        private const float PromptFadeSeconds    = 1.3f;
        private const float EncounterInputDelay  = 0.8f;
        private const float FaceItDelay          = 2.6f;
        private const float AffordFadeSeconds    = 1.2f;
        private const float ObjectArtSeconds     = 1.6f;
        private const float ObjectTitleDelay     = 0.8f;
        private const float ChoicesDelay         = 0.7f;
        private const float ChoicesFadeSeconds   = 1.0f;
        private const float ChoicesInputDelay    = 0.3f;
        private const float ClearSeconds         = 0.7f;
        private const float RevealFadeSeconds    = 1.8f;
        private const float CreatureLeaveSeconds = 3.0f;
        private const float ContinueDelay        = 1.2f;
        private const float SwellSeconds         = 3.0f;
        private const float RestLineDelay        = 1.2f;
        private const float RestLineSeconds      = 1.6f;
        private const float RestHoldSeconds      = 1.6f;

        private Mode _mode;
        private RunNode _node;
        private Action _onBegin;
        private Action<bool> _onLoreResolved;
        private Action _onSpare;
        private Action _onHunt;
        private Action _onRest;

        private bool _committed;
        private bool _resolved;
        private Action _tapAction;
        private float _glowScale;
        private float _artScale = 1f;

        private Image _catcher;
        private RectTransform _artHolder;
        private CanvasGroup _artGroup;
        private LayeredArt _art;
        private Image _band;
        private CanvasGroup _bandGroup;
        private Text _title;
        private CanvasGroup _titleGroup;
        private Text _prompt;
        private CanvasGroup _promptGroup;
        private Text _reveal;
        private CanvasGroup _revealGroup;
        private RectTransform _choices;
        private CanvasGroup _choicesGroup;
        private Button _accept;
        private Button _decline;
        private readonly StageDuelFlowFocus _focus = new(padOnly: true);
        private Text _afford;
        private CanvasGroup _affordGroup;

        // ── Public API ────────────────────────────────────────────────────────

        public void ShowEncounter(RunNode node, Action onBegin)
        {
            Reset(Mode.Encounter, node);
            _onBegin = onBegin;
            App.Present(this);
        }

        public void ShowLore(RunNode node, Action<bool> onResolved)
        {
            Reset(Mode.Lore, node);
            _onLoreResolved = onResolved;
            App.Present(this);
        }

        public void ShowCreature(RunNode node, Action onSpare, Action onHunt)
        {
            Reset(Mode.Creature, node);
            _onSpare = onSpare;
            _onHunt  = onHunt;
            App.Present(this);
        }

        public void ShowWaystone(RunNode node, Action onRest)
        {
            Reset(Mode.Waystone, node);
            _onRest = onRest;
            App.Present(this);
        }

        // ── Build ─────────────────────────────────────────────────────────────

        protected override void Build()
        {
            // Sits beneath everything so buttons still take their own taps.
            _catcher = Ui.Solid(Root, "TapCatcher", Ui.Clear);
            TapArea tap = _catcher.gameObject.AddComponent<TapArea>();
            tap.Clicked = OnTap;

            _artHolder = Ui.Rect(Root, "ArtHolder");
            _artGroup = Ui.Group(_artHolder.gameObject);
            _artGroup.blocksRaycasts = false;
            _art = LayeredArt.Create(_artHolder, "Art");

            _band = Ui.Picture(Root, "Band", Art.Get("glow_soft"), Ui.WithAlpha(Ui.Ink, BandAlpha));
            _band.preserveAspect = false;
            Ui.Anchor(_band.rectTransform, -BandSpill, BandBottom, 1f + BandSpill, BandTop);
            _bandGroup = Ui.Group(_band.gameObject);

            _title = Ui.Label(Root, "Title", "", Ui.HeadingSize, Ui.Bone);
            Ui.Anchor(_title.rectTransform, TextSide, TitleBottom, 1f - TextSide, TitleTop);
            _titleGroup = Ui.Group(_title.gameObject);

            _prompt = Ui.Label(Root, "Prompt", "", Ui.BodySize, Ui.Faint);
            Ui.Anchor(_prompt.rectTransform, BodySide, PromptBottom, 1f - BodySide, PromptTop);
            _promptGroup = Ui.Group(_prompt.gameObject);

            _reveal = Ui.Label(Root, "Reveal", "", Ui.BodySize, Ui.Bone);
            Ui.Anchor(_reveal.rectTransform, BodySide, RevealBottom, 1f - BodySide, RevealTop);
            _revealGroup = Ui.Group(_reveal.gameObject);

            _choices = Ui.Rect(Root, "Choices");
            Ui.Anchor(_choices, ChoicesLeft, ChoicesBottom, 1f - ChoicesLeft, ChoicesTop);
            _choicesGroup = Ui.Group(_choices.gameObject);
            _accept  = Ui.TextButton(_choices, "Accept", "", OnAccept);
            _decline = Ui.TextButton(_choices, "Decline", "", OnDecline);
            Ui.Anchor((RectTransform)_decline.transform, 1f - ChoiceSplit, 0f, 1f, 1f);
            _focus.Add(_accept);
            _focus.Add(_decline);

            _afford = Ui.Label(Root, "Afford", "", Ui.SmallSize, Ui.Faint);
            Ui.Anchor(_afford.rectTransform, AffordLeft, AffordBottom, 1f - AffordLeft, AffordTop);
            _affordGroup = Ui.Group(_afford.gameObject);
        }

        private void Reset(Mode mode, RunNode node)
        {
            _mode = mode;
            _node = node;
            _onBegin = null;
            _onLoreResolved = null;
            _onSpare = null;
            _onHunt = null;
            _onRest = null;
            _committed = false;
            _resolved = false;
            _tapAction = null;
            _catcher.raycastTarget = false;

            bool boss = mode == Mode.Encounter && node.Kind == NodeKind.Boss;
            float artLeft   = mode == Mode.Encounter ? (boss ? BossArtLeft : EncounterArtLeft) : ObjectArtLeft;
            float artBottom = mode == Mode.Encounter ? (boss ? BossArtBottom : EncounterArtBottom) : ObjectArtBottom;
            Ui.Anchor(_artHolder, artLeft, artBottom, 1f - artLeft, ArtTop);

            string artName = mode == Mode.Waystone && string.IsNullOrEmpty(node.Art) ? WaystoneArt : node.Art;
            _art.SetArt(artName);
            _art.SetAccent(mode == Mode.Waystone ? App.Accent : Ui.Ember);
            _art.SetGlowLevel(0f);
            _glowScale = 0f;
            _artScale = mode == Mode.Encounter ? EmergeStartScale : 1f;
            _art.Rect.localScale = new Vector3(_artScale, _artScale, 1f);

            _title.text  = node.Title;
            _title.fontSize = boss ? Ui.TitleSize : Ui.HeadingSize;
            _prompt.text = node.Prompt;
            _reveal.text = mode == Mode.Waystone ? RestLine : node.Reveal;
            _reveal.fontStyle = mode == Mode.Lore ? FontStyle.Italic : FontStyle.Normal;
            _afford.text = mode == Mode.Encounter ? FaceItLabel : ContinueLabel;

            bool single = mode == Mode.Waystone;
            Ui.SetCaption(_accept, node.AcceptLabel);
            Ui.SetCaption(_decline, node.DeclineLabel);
            _decline.gameObject.SetActive(!single);
            Ui.Anchor((RectTransform)_accept.transform,
                      single ? SingleChoiceInset : 0f, 0f, single ? 1f - SingleChoiceInset : ChoiceSplit, 1f);
            _focus.Set(_accept);
            _accept.interactable = true;
            _decline.interactable = true;

            _artGroup.alpha = 0f;
            _bandGroup.alpha = 0f;
            _titleGroup.alpha = 0f;
            _promptGroup.alpha = 0f;
            _revealGroup.alpha = 0f;
            _choicesGroup.alpha = 0f;
            _choicesGroup.blocksRaycasts = false;
            _affordGroup.alpha = 0f;
        }

        // ── Sequences ─────────────────────────────────────────────────────────

        protected internal override void OnShown()
        {
            if (_node == null) return;
            StartCoroutine(_mode == Mode.Encounter ? Emerge() : Approach());
        }

        protected internal override void OnHidden()
        {
            _tapAction = null;
            _catcher.raycastTarget = false;
        }

        private IEnumerator Emerge()
        {
            bool boss = _node.Kind == NodeKind.Boss;
            float emerge = boss ? BossEmergeSeconds : EmergeSeconds;
            SetDim(boss ? BossDim : EncounterDim, DimSeconds);

            StartCoroutine(Fx.Fade(_artGroup, 1f, emerge));
            StartCoroutine(Fx.Over(emerge, t => _artScale = Mathf.Lerp(EmergeStartScale, 1f, Fx.EaseOut(t))));
            StartCoroutine(Delayed(GlowDelay, Fx.Over(GlowSeconds, t => _glowScale = Fx.EaseInOut(t))));
            StartCoroutine(Delayed(EncounterInputDelay, Open(Begin)));
            StartCoroutine(Delayed(FaceItDelay, Fx.Fade(_affordGroup, AffordAlpha, AffordFadeSeconds)));

            yield return Fx.Wait(TitleDelay);
            StartCoroutine(Fx.Fade(_bandGroup, 1f, TitleFadeSeconds));
            StartCoroutine(Fx.Fade(_titleGroup, 1f, TitleFadeSeconds));
            yield return Fx.Wait(PromptDelay);
            yield return Fx.Fade(_promptGroup, 1f, PromptFadeSeconds);
        }

        private IEnumerator Approach()
        {
            SetDim(ObjectDim, DimSeconds);
            StartCoroutine(Fx.Fade(_artGroup, 1f, ObjectArtSeconds));
            StartCoroutine(Fx.Over(GlowSeconds, t => _glowScale = Fx.EaseInOut(t)));

            yield return Fx.Wait(ObjectTitleDelay);
            StartCoroutine(Fx.Fade(_bandGroup, 1f, TitleFadeSeconds));
            StartCoroutine(Fx.Fade(_titleGroup, 1f, TitleFadeSeconds));
            yield return Fx.Wait(PromptDelay);
            StartCoroutine(Fx.Fade(_promptGroup, 1f, PromptFadeSeconds));
            yield return Fx.Wait(ChoicesDelay);
            StartCoroutine(Fx.Fade(_choicesGroup, 1f, ChoicesFadeSeconds));
            yield return Fx.Wait(ChoicesInputDelay);
            if (!_committed) _choicesGroup.blocksRaycasts = true;
        }

        /// <summary>
        /// The peaceful answer: let the words in, then wait for the player to move on.
        /// Call <see cref="Settle"/> before starting it, never from inside it.
        /// </summary>
        private IEnumerator Reveal(Action onContinue)
        {
            StartCoroutine(Fx.Fade(_choicesGroup, 0f, ClearSeconds));
            yield return Fx.Fade(_promptGroup, 0f, ClearSeconds);

            float fromGlow = _glowScale;
            StartCoroutine(Fx.Over(RevealFadeSeconds, t => _glowScale = Mathf.Lerp(fromGlow, RevealGlow, Fx.EaseInOut(t))));
            if (_mode == Mode.Creature) StartCoroutine(Fx.Fade(_artGroup, CreatureLeftAlpha, CreatureLeaveSeconds));
            yield return Fx.Fade(_revealGroup, 1f, RevealFadeSeconds);

            yield return Fx.Wait(ContinueDelay);
            StartCoroutine(Open(() => Finish(onContinue)));
            yield return Fx.Fade(_affordGroup, AffordAlpha, AffordFadeSeconds);
        }

        /// <summary>Call <see cref="Settle"/> before starting it, never from inside it.</summary>
        private IEnumerator Rest()
        {
            Feedback.Play(SoundCue.Waystone);
            StartCoroutine(Fx.Fade(_choicesGroup, 0f, ClearSeconds));
            StartCoroutine(Fx.Fade(_promptGroup, 0f, ClearSeconds));
            SetDim(RestDim, SwellSeconds);

            float fromGlow = _glowScale;
            StartCoroutine(Fx.Over(SwellSeconds, t =>
            {
                float eased = Fx.EaseInOut(t);
                _glowScale = Mathf.Lerp(fromGlow, SwellGlow, eased);
                _artScale  = Mathf.Lerp(1f, SwellScale, eased);
            }));

            yield return Fx.Wait(RestLineDelay);
            yield return Fx.Fade(_revealGroup, 1f, RestLineSeconds);
            yield return Fx.Wait(Mathf.Max(0f, SwellSeconds - RestLineDelay - RestLineSeconds) + RestHoldSeconds);
            Finish(_onRest);
        }

        /// <summary>
        /// Accepting mid-entrance cuts the entrance short, so bring what it left half-faded fully in.
        /// Stops every coroutine on the screen, so a coroutine that called it would stop itself.
        /// </summary>
        private void Settle()
        {
            StopAllCoroutines();
            _choicesGroup.blocksRaycasts = false;
            StartCoroutine(Fx.Fade(_artGroup, 1f, ClearSeconds));
            StartCoroutine(Fx.Fade(_bandGroup, 1f, ClearSeconds));
            StartCoroutine(Fx.Fade(_titleGroup, 1f, ClearSeconds));
        }

        private static IEnumerator Delayed(float seconds, IEnumerator then)
        {
            yield return Fx.Wait(seconds);
            yield return then;
        }

        private IEnumerator Open(Action onTap)
        {
            if (_resolved) yield break;
            _tapAction = onTap;
            _catcher.raycastTarget = true;
        }

        // ── Input ─────────────────────────────────────────────────────────────

        private void Update()
        {
            float wave = Mathf.Sin(Time.time * (2f * Mathf.PI / BreathPeriod));
            _art.SetGlowLevel(_glowScale * (1f + BreathGlow * wave));
            float scale = _artScale * (1f + BreathScale * wave);
            _art.Rect.localScale = new Vector3(scale, scale, 1f);

            if (_tapAction == null)
            {
                _focus.Read();
                return;
            }
            Keyboard keyboard = Keyboard.current;
            bool key = keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame);
            if (key || PadInUse.Confirms) OnTap();
        }

        private void OnTap() => _tapAction?.Invoke();

        private void Begin()
        {
            Feedback.Play(SoundCue.UiConfirm);
            Finish(_onBegin);
        }

        private void OnAccept()
        {
            if (_committed || _resolved) return;
            _committed = true;
            Settle();
            switch (_mode)
            {
                case Mode.Lore:
                    Action<bool> lore = _onLoreResolved;
                    StartCoroutine(Reveal(() => lore?.Invoke(true)));
                    break;
                case Mode.Creature:
                    StartCoroutine(Reveal(_onSpare));
                    break;
                case Mode.Waystone:
                    StartCoroutine(Rest());
                    break;
            }
        }

        private void OnDecline()
        {
            if (_committed || _resolved) return;
            _committed = true;
            _choicesGroup.blocksRaycasts = false;
            switch (_mode)
            {
                case Mode.Lore:
                    Action<bool> lore = _onLoreResolved;
                    Finish(() => lore?.Invoke(false));
                    break;
                case Mode.Creature:
                    Finish(_onHunt);
                    break;
            }
        }

        private void Finish(Action callback)
        {
            if (_resolved) return;
            _resolved = true;
            _tapAction = null;
            _catcher.raycastTarget = false;
            _choicesGroup.blocksRaycasts = false;
            callback?.Invoke();
        }

        private void SetDim(float amount, float seconds)
        {
            if (App.Backdrop != null) App.Backdrop.SetDim(amount, seconds);
        }

        private sealed class TapArea : MonoBehaviour, IPointerClickHandler
        {
            public Action Clicked;
            public void OnPointerClick(PointerEventData eventData) => Clicked?.Invoke();
        }
    }
}
