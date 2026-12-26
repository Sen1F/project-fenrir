using System;
using System.Collections;
using System.Collections.Generic;
using Fenrir.Run;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// A fork on the path: two ways through the trees, side by side. Neither is marked as the
    /// better one; both are drawn with the same weight and the same light.
    /// </summary>
    public sealed class PathScreen : SliceScreen
    {
        private const int OptionCount = 2;

        // ── Layout (fractions of the screen) ──────────────────────────────────
        private const float HeaderBandBottom = 0.70f;
        private const float ZoneBottom       = 0.89f;
        private const float ZoneTop          = 0.94f;
        private const float PromptBottom     = 0.77f;
        private const float PromptTop        = 0.88f;
        private const float TextSideMargin   = 0.12f;
        private const float OptionBottom     = 0.10f;
        private const float OptionTop        = 0.74f;
        private const float OptionOuter      = 0.07f;
        private const float OptionGap        = 0.02f;
        private const float ArtSideInset     = 0.16f;
        private const float ArtBottom        = 0.36f;
        private const float OptionBandBottom = -0.06f;
        private const float OptionBandTop    = 0.40f;
        private const float OptionBandSpill  = 0.04f;
        private const float TitleBottom      = 0.20f;
        private const float TitleTop         = 0.33f;
        private const float OptionPromptSide = 0.05f;
        private const float OptionPromptTop  = 0.20f;
        private const float MarksY           = 0.055f;
        private const float MarkSize         = 9f;
        private const float MarkSpacing      = 30f;
        private const float MarksRowHeight   = 24f;
        private const float MarkRotation     = 45f;

        // ── Look ──────────────────────────────────────────────────────────────
        private const float HeaderBandAlpha  = 0.55f;
        private const float OptionBandAlpha  = 0.60f;
        private const float BackdropDim      = 0.30f;
        private const float MarkPastAlpha    = 0.40f;
        private const float MarkFutureAlpha  = 0.14f;
        private const float MarkCurrentAlpha = 0.85f;
        private const float IdleGlow         = 0.70f;
        private const float FocusGlow        = 1.15f;
        private const float ChosenGlow       = 1.80f;
        private const float FocusScale       = 0.035f;
        private const float BreathPeriod     = 4.6f;
        private const float BreathGlow       = 0.12f;
        private const float BreathScale      = 0.012f;
        private const float FocusLerpRate    = 5f;
        private const float OptionPhaseShift = 1.7f;

        // ── Timing (seconds) ──────────────────────────────────────────────────
        private const float DimSeconds         = 1.2f;
        private const float ZoneFadeSeconds    = 1.2f;
        private const float PromptDelay        = 0.35f;
        private const float PromptFadeSeconds  = 1.4f;
        private const float OptionsDelay       = 0.5f;
        private const float OptionFadeSeconds  = 1.3f;
        private const float OptionGlowSeconds  = 2.0f;
        private const float OptionStagger      = 0.35f;
        private const float MarksDelay         = 0.6f;
        private const float MarksFadeSeconds   = 1.6f;
        private const float InputDelay         = 0.9f;
        private const float ChosenFlareSeconds = 0.5f;
        private const float RejectFadeSeconds  = 0.45f;
        private const float ChosenHoldSeconds  = 0.25f;

        private readonly OptionView[] _options = new OptionView[OptionCount];
        private readonly List<Image> _marks = new();

        private CanvasGroup _zoneGroup;
        private CanvasGroup _promptGroup;
        private CanvasGroup _marksGroup;
        private Image _headerBand;
        private Text _zone;
        private Text _prompt;
        private RectTransform _marksRow;

        private RunStage _stage;
        private int _stageIndex;
        private int _stageCount;
        private Action<int> _onChoose;
        private bool _chosen;
        private readonly PadStick _stick = new();
        private int _marked;      // by a pad, which has nothing to hover with
        private float _inputOpenAt;

        private sealed class OptionView
        {
            public RectTransform Panel;
            public CanvasGroup Group;
            public LayeredArt Art;
            public Image Band;
            public Text Title;
            public Text Prompt;
            public bool Hovered;
            public float Focus;
            public float GlowScale;
            public float Phase;
        }

        public void Show(RunStage stage, int stageIndex, int stageCount, Action<int> onChoose)
        {
            _stage      = stage;
            _stageIndex = stageIndex;
            _stageCount = stageCount;
            _onChoose   = onChoose;
            _chosen     = false;
            _inputOpenAt = float.MaxValue;
            _marked      = 0;

            _zone.text   = stage.Zone;
            _prompt.text = stage.ForkPrompt;
            _zoneGroup.alpha   = 0f;
            _promptGroup.alpha = 0f;

            for (int i = 0; i < OptionCount; i++)
            {
                OptionView view = _options[i];
                RunNode node = i < stage.Options.Length ? stage.Options[i] : null;
                view.Panel.gameObject.SetActive(node != null);
                view.Group.alpha = 0f;
                view.Hovered = false;
                view.Focus = 0f;
                view.GlowScale = 0f;
                view.Art.Rect.localScale = Vector3.one;
                if (node == null) continue;

                view.Art.SetArt(node.Art);
                view.Art.SetAccent(node.Kind == NodeKind.Waystone ? App.Accent : Ui.Ember);
                view.Art.SetGlowLevel(0f);
                view.Title.text  = node.Title;
                view.Prompt.text = node.Prompt;
            }

            BuildMarks(stageIndex, stageCount);
            _marksGroup.alpha = 0f;

            if (App.Backdrop != null) App.Backdrop.SetZone(stage.Zone, false);
            App.Present(this);
        }

        protected override void Build()
        {
            _headerBand = SoftBand(Root, "HeaderBand", HeaderBandAlpha);
            Ui.Anchor(_headerBand.rectTransform, 0f, HeaderBandBottom, 1f, 1f + (1f - HeaderBandBottom));

            _zone = Ui.Label(Root, "Zone", "", Ui.SmallSize, Ui.Faint);
            Ui.Anchor(_zone.rectTransform, TextSideMargin, ZoneBottom, 1f - TextSideMargin, ZoneTop);
            _zoneGroup = Ui.Group(_zone.gameObject);

            _prompt = Ui.Label(Root, "ForkPrompt", "", Ui.BodySize, Ui.Bone);
            Ui.Anchor(_prompt.rectTransform, TextSideMargin, PromptBottom, 1f - TextSideMargin, PromptTop);
            _promptGroup = Ui.Group(_prompt.gameObject);

            float half = 0.5f - OptionGap;
            _options[0] = BuildOption("Left", OptionOuter, half, 0);
            _options[1] = BuildOption("Right", 1f - half, 1f - OptionOuter, 1);

            _marksRow = Ui.Rect(Root, "Marks");
            Ui.Pin(_marksRow, new Vector2(0.5f, MarksY), new Vector2(0f, MarksRowHeight), Vector2.zero);
            _marksGroup = Ui.Group(_marksRow.gameObject);
            _marksGroup.blocksRaycasts = false;
        }

        private OptionView BuildOption(string name, float xMin, float xMax, int index)
        {
            var view = new OptionView { Phase = index * OptionPhaseShift };

            view.Panel = Ui.Rect(Root, name);
            Ui.Anchor(view.Panel, xMin, OptionBottom, xMax, OptionTop);
            view.Group = Ui.Group(view.Panel.gameObject);

            // The whole column is the target: on a phone the art is easier to hit than the words.
            Image hit = view.Panel.gameObject.AddComponent<Image>();
            hit.color = Ui.Clear;
            hit.raycastTarget = true;
            TapArea tap = view.Panel.gameObject.AddComponent<TapArea>();
            tap.Clicked = () => Choose(index);
            tap.Hovered = over => view.Hovered = over;

            view.Art = LayeredArt.Create(view.Panel, "Art");
            Ui.Anchor(view.Art.Rect, ArtSideInset, ArtBottom, 1f - ArtSideInset, 1f);

            view.Band = SoftBand(view.Panel, "Band", OptionBandAlpha);
            Ui.Anchor(view.Band.rectTransform, -OptionBandSpill, OptionBandBottom, 1f + OptionBandSpill, OptionBandTop);

            view.Title = Ui.Label(view.Panel, "Title", "", Ui.HeadingSize, Ui.Bone);
            Ui.Anchor(view.Title.rectTransform, 0f, TitleBottom, 1f, TitleTop);

            view.Prompt = Ui.Label(view.Panel, "Prompt", "", Ui.BodySize, Ui.Faint, TextAnchor.UpperCenter);
            Ui.Anchor(view.Prompt.rectTransform, OptionPromptSide, 0f, 1f - OptionPromptSide, OptionPromptTop);
            return view;
        }

        private static Image SoftBand(Transform parent, string name, float alpha)
        {
            Image band = Ui.Picture(parent, name, Art.Get("glow_soft"), Ui.WithAlpha(Ui.Ink, alpha));
            band.preserveAspect = false;
            return band;
        }

        private void BuildMarks(int stageIndex, int stageCount)
        {
            while (_marks.Count < stageCount)
            {
                Image mark = Ui.Picture(_marksRow, "Mark", Art.White, Ui.Bone);
                mark.preserveAspect = false;
                mark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, MarkRotation);
                _marks.Add(mark);
            }

            float start = -(stageCount - 1) * MarkSpacing * 0.5f;
            for (int i = 0; i < _marks.Count; i++)
            {
                Image mark = _marks[i];
                bool used = i < stageCount;
                mark.gameObject.SetActive(used);
                if (!used) continue;

                Ui.Pin(mark.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(MarkSize, MarkSize),
                       new Vector2(start + i * MarkSpacing, 0f));
                mark.color = i < stageIndex ? Ui.WithAlpha(Ui.Bone, MarkPastAlpha)
                           : i == stageIndex ? Ui.WithAlpha(Ui.Ember, MarkCurrentAlpha)
                           : Ui.WithAlpha(Ui.Bone, MarkFutureAlpha);
            }
        }

        protected internal override void OnShown()
        {
            _inputOpenAt = Time.time + InputDelay;
            if (App.Backdrop != null) App.Backdrop.SetDim(BackdropDim, DimSeconds);
            StartCoroutine(Enter());
        }

        private IEnumerator Enter()
        {
            StartCoroutine(Fx.Fade(_zoneGroup, 1f, ZoneFadeSeconds));
            yield return Fx.Wait(PromptDelay);
            StartCoroutine(Fx.Fade(_promptGroup, 1f, PromptFadeSeconds));
            yield return Fx.Wait(OptionsDelay);

            for (int i = 0; i < OptionCount; i++)
            {
                OptionView view = _options[i];
                if (!view.Panel.gameObject.activeSelf) continue;
                StartCoroutine(Fx.Fade(view.Group, 1f, OptionFadeSeconds));
                StartCoroutine(Fx.Over(OptionGlowSeconds, t => view.GlowScale = Fx.EaseInOut(t)));
                yield return Fx.Wait(OptionStagger);
            }

            yield return Fx.Wait(MarksDelay);
            yield return Fx.Fade(_marksGroup, 1f, MarksFadeSeconds);
        }

        private void Update()
        {
            float now = Time.time;
            float dt = Time.deltaTime;
            for (int i = 0; i < OptionCount; i++)
            {
                OptionView view = _options[i];
                if (!view.Panel.gameObject.activeSelf) continue;

                bool lit = PadInUse.Last ? i == _marked : view.Hovered;
                float target = !_chosen && lit ? 1f : 0f;
                view.Focus = Mathf.MoveTowards(view.Focus, target, FocusLerpRate * dt);

                float wave = Mathf.Sin(now * (2f * Mathf.PI / BreathPeriod) + view.Phase);
                float glow = Mathf.Lerp(IdleGlow, FocusGlow, Fx.EaseInOut(view.Focus));
                view.Art.SetGlowLevel(glow * view.GlowScale * (1f + BreathGlow * wave));
                float scale = 1f + BreathScale * wave + FocusScale * Fx.EaseInOut(view.Focus);
                view.Art.Rect.localScale = new Vector3(scale, scale, 1f);
            }

            Vector2 way = PadInUse.Moves(_stick);
            if (way.x != 0f) _marked = way.x < 0f ? 0 : OptionCount - 1;
            if (PadInUse.Confirms) Choose(_marked);

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) Choose(0);
            else if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame) Choose(1);
        }

        private void Choose(int index)
        {
            if (_chosen || Time.time < _inputOpenAt) return;
            if (_stage == null || index < 0 || index >= _stage.Options.Length) return;
            _chosen = true;
            Feedback.Play(SoundCue.UiConfirm);
            StopAllCoroutines();
            StartCoroutine(Commit(index));
        }

        private IEnumerator Commit(int index)
        {
            OptionView chosen = _options[index];
            chosen.Group.alpha = 1f;
            float fromGlow = chosen.GlowScale;
            StartCoroutine(Fx.Over(ChosenFlareSeconds,
                t => chosen.GlowScale = Mathf.Lerp(fromGlow, ChosenGlow / IdleGlow, Fx.EaseOut(t))));

            for (int i = 0; i < OptionCount; i++)
                if (i != index) StartCoroutine(Fx.Fade(_options[i].Group, 0f, RejectFadeSeconds));
            StartCoroutine(Fx.Fade(_promptGroup, 0f, RejectFadeSeconds));
            StartCoroutine(Fx.Fade(_marksGroup, 0f, RejectFadeSeconds));

            yield return Fx.Wait(Mathf.Max(ChosenFlareSeconds, RejectFadeSeconds) + ChosenHoldSeconds);

            Action<int> callback = _onChoose;
            _onChoose = null;
            callback?.Invoke(index);
        }

        /// <summary>Full-rect touch target that also reports hover, for the pointer on desktop builds.</summary>
        private sealed class TapArea : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler,
                                       IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
        {
            public Action Clicked;
            public Action<bool> Hovered;

            public void OnPointerClick(PointerEventData eventData) => Clicked?.Invoke();
            public void OnPointerEnter(PointerEventData eventData) => Hovered?.Invoke(true);
            public void OnPointerExit(PointerEventData eventData)  => Hovered?.Invoke(false);
            // A finger has no hover, so pressing lights the option instead.
            public void OnPointerDown(PointerEventData eventData)  => Hovered?.Invoke(true);
            public void OnPointerUp(PointerEventData eventData)
            {
                if (eventData.pointerId >= 0) Hovered?.Invoke(false);
            }
        }
    }
}
