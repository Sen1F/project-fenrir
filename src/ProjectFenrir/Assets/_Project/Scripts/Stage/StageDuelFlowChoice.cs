using System;
using Fenrir.Config;
using Fenrir.Presentation;
using Fenrir.Run;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace Fenrir.Stage
{
    /// <summary>
    /// Four lights hanging low over the place, one for each element. The one meant burns up, the
    /// others go out. No page of its own: the ravine, or the enemy, stays in view behind them.
    /// </summary>
    internal sealed class StageDuelFlowChoice
    {
        // ── Layout ────────────────────────────────────────────────────────────
        private const float FirstX = 0.23f, Spacing = 0.18f, HalfWidth = 0.085f, Bottom = 0.10f, Top = 0.42f;
        private const float NameTop = 0.24f;          // of a light's own height
        private const float LineBottom = 0.44f, LineTop = 0.51f, HintBottom = 0.03f, HintTop = 0.08f, TextSide = 0.1f;
        private const float BandLeft = 0.02f, BandBottom = -0.12f, BandTop = 0.62f, BandAlpha = 0.6f;
        private const float CoreShare = 0.36f;

        // ── Look ──────────────────────────────────────────────────────────────
        private const float Idle = 0.45f, Meant = 0.95f, Taken = 1.5f;
        private const float StrengthRate = 4f;        // per second
        private const float FadeInSeconds = 0.4f, FadeOutSeconds = 0.55f;
        private const float BreathDepth = 0.12f, BreathRate = 1.7f, BreathApart = 1.3f;
        private const float SmallestScale = 0.75f, ScalePerStrength = 0.35f;
        private const float GlowAlpha = 0.62f;
        private const float NameStrength = 1.4f;      // a name is read before its light is chosen
        private static readonly Color Heart = new Color(1f, 0.96f, 0.90f);

        // ── Copy ──────────────────────────────────────────────────────────────
        private const string LineText = "Open your hands. What answers?";
        private const string HintText = "1  2  3  4,  or the arrows and Return";

        private sealed class Light
        {
            public Element Element;
            public RectTransform Rect, Flame;
            public Image Glow, Core;
            public Text Name;
            public float Strength;
        }

        private readonly CanvasGroup _group;
        private readonly Light[] _lights;
        private readonly Func<Element, bool> _choose;
        private bool _open;
        private int _meant, _taken = -1;
        private float _clock;
        private Vector2 _mouse;

        /// <param name="choose">Told of the choice; false if it is not to be taken yet.</param>
        public StageDuelFlowChoice(Transform parent, Func<Element, bool> choose)
        {
            _choose = choose;
            RectTransform panel = Ui.Rect(parent, "Choice");
            _group = Ui.Group(panel.gameObject);
            Image band = Ui.Solid(panel, "Band", Ui.WithAlpha(Ui.Ink, BandAlpha));
            band.sprite = Art.Get("glow_soft");
            Ui.Anchor(band.rectTransform, BandLeft, BandBottom, 1f - BandLeft, BandTop);
            Ui.Anchor(Ui.Label(panel, "Line", LineText, Ui.BodySize, Ui.Bone).rectTransform, TextSide, LineBottom, 1f - TextSide, LineTop);
            if (!Application.isMobilePlatform)
                Ui.Anchor(Ui.Label(panel, "Hint", HintText, Ui.SmallSize, Ui.Faint).rectTransform, TextSide, HintBottom, 1f - TextSide, HintTop);

            _lights = new Light[StageDuelFlow.Elements.Length];
            for (int i = 0; i < _lights.Length; i++) _lights[i] = Build(panel, i);
            _group.alpha = 0f;
            panel.gameObject.SetActive(false);
        }

        private Light Build(Transform parent, int index)
        {
            Element element = StageDuelFlow.Elements[index];
            float x = FirstX + index * Spacing;
            var light = new Light { Element = element, Rect = Ui.Rect(parent, element.ToString()) };
            Ui.Anchor(light.Rect, x - HalfWidth, Bottom, x + HalfWidth, Top);
            Image surface = light.Rect.gameObject.AddComponent<Image>();
            surface.color = Ui.Clear;
            var button = light.Rect.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => Take(index));

            light.Flame = Ui.Rect(light.Rect, "Flame");
            Ui.Anchor(light.Flame, 0f, NameTop, 1f, 1f);
            light.Glow = Ui.Picture(light.Flame, "Glow", Art.Get("glow_soft"), Ui.Clear);
            light.Core = Ui.Picture(light.Flame, "Core", Art.Get("glow_soft"), Ui.Clear);
            Ui.Anchor(light.Core.rectTransform, 0.5f - CoreShare * 0.5f, 0.5f - CoreShare * 0.5f, 0.5f + CoreShare * 0.5f, 0.5f + CoreShare * 0.5f);
            light.Name = Ui.Label(light.Rect, "Name", element.ToString(), Ui.BodySize, Ui.Bone);
            Ui.Anchor(light.Name.rectTransform, 0f, 0f, 1f, NameTop);
            return light;
        }

        /// <param name="last">The element held so far: marked first, for whoever only wants to go on.</param>
        public void Show(bool open, Element last)
        {
            if (open == _open) return;
            _open = open;
            _group.blocksRaycasts = open;
            if (!open) return;
            _taken = -1;
            _meant = Application.isMobilePlatform ? -1 : Math.Max(0, Array.IndexOf(StageDuelFlow.Elements, last));
            foreach (Light light in _lights) light.Strength = 0f;
            _group.gameObject.SetActive(true);
        }

        private void Take(int index)
        {
            if (!_open || !_choose(_lights[index].Element)) return;
            _taken = index;
        }

        public void Read()
        {
            if (!_open) return;
            if (!Application.isMobilePlatform && Mouse.current != null)
            {
                Vector2 mouse = Mouse.current.position.ReadValue();
                if (mouse != _mouse)
                    for (int i = 0; i < _lights.Length; i++)
                        if (RectTransformUtility.RectangleContainsScreenPoint(_lights[i].Rect, mouse)) _meant = i;
                _mouse = mouse;
            }

            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            for (int i = 0; i < _lights.Length; i++)
                if (Pressed(keys, Key.Digit1 + i) || Pressed(keys, Key.Numpad1 + i)) { Take(i); return; }
            if      (keys.leftArrowKey.wasPressedThisFrame  || keys.aKey.wasPressedThisFrame) _meant = Mathf.Max(0, _meant - 1);
            else if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) _meant = Mathf.Min(_lights.Length - 1, _meant + 1);
            else if (StageDuelFlowFocus.Confirmed(keys)) Take(Mathf.Max(0, _meant));
        }

        private static bool Pressed(Keyboard keys, Key key)
        {
            KeyControl control = keys[key];
            return control != null && control.wasPressedThisFrame;
        }

        public void Advance(float seconds)
        {
            if (!_group.gameObject.activeSelf) return;
            _clock += seconds;
            _group.alpha = Mathf.MoveTowards(_group.alpha, _open ? 1f : 0f, seconds / (_open ? FadeInSeconds : FadeOutSeconds));
            if (!_open && _group.alpha <= 0f) { _group.gameObject.SetActive(false); return; }

            for (int i = 0; i < _lights.Length; i++)
            {
                Light light = _lights[i];
                float target = _taken >= 0 ? (i == _taken ? Taken : 0f) : i == _meant ? Meant : Idle;
                light.Strength = Mathf.MoveTowards(light.Strength, target, StrengthRate * seconds);
                float breath = 1f + BreathDepth * Mathf.Sin(_clock * BreathRate + i * BreathApart);
                Color colour = ElementPalette.ColourOf(light.Element);
                light.Glow.color = Ui.WithAlpha(colour, Mathf.Clamp01(light.Strength * GlowAlpha * breath));
                light.Core.color = Ui.WithAlpha(Color.Lerp(colour, Heart, light.Strength * 0.5f), Mathf.Clamp01(light.Strength * breath));
                light.Name.color = Ui.WithAlpha(Ui.Bone, Mathf.Clamp01(light.Strength * NameStrength));
                light.Flame.localScale = Vector3.one * (SmallestScale + ScalePerStrength * light.Strength * breath);
            }
        }

        public void Clear()
        {
            _open = false;
            _group.alpha = 0f;
            _group.gameObject.SetActive(false);
        }
    }
}
