using System;
using UnityEngine;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// Builds every interface element in code. The slice has no prefabs and no scene-authored
    /// UI, so nothing here depends on assets being wired in the Editor.
    /// Layout is proportional (anchors as fractions of the parent) so it holds on any aspect.
    /// </summary>
    public static class Ui
    {
        // ── Palette ───────────────────────────────────────────────────────────
        public static readonly Color Ink    = new Color(0.030f, 0.025f, 0.030f, 1f);
        public static readonly Color Soot   = new Color(0.085f, 0.075f, 0.080f, 1f);
        public static readonly Color Ash    = new Color(0.360f, 0.330f, 0.330f, 1f);
        public static readonly Color Bone   = new Color(0.900f, 0.860f, 0.800f, 1f);
        public static readonly Color Faint  = new Color(0.900f, 0.860f, 0.800f, 0.55f);
        public static readonly Color Ember  = new Color(1.000f, 0.450f, 0.120f, 1f);
        public static readonly Color Blood  = new Color(0.750f, 0.100f, 0.080f, 1f);
        public static readonly Color Clear  = new Color(0f, 0f, 0f, 0f);

        // ── Type scale, in reference pixels (1920 × 1080 canvas) ──────────────
        public const int TitleSize   = 110;
        public const int HeadingSize = 60;
        public const int BodySize    = 38;
        /// <summary>The smallest text allowed: 11 pt on a phone 375 pt tall, where 1 pt is 2.88 of these pixels.</summary>
        public const int SmallSize   = 32;

        /// <summary>Height of a button as a fraction of the screen: 44 pt on the shortest phones, home indicator excluded.</summary>
        public const float TouchHeight = 0.125f;
        private const float BackLeft = 0.06f, BackRight = 0.20f, BackBottom = 0.04f;

        private const float ButtonIdleAlpha    = 0.10f;
        private const float ButtonHoverAlpha   = 0.20f;
        private const float ButtonPressedAlpha = 0.32f;
        private const float ButtonFadeSeconds  = 0.08f;
        private const string BuiltinFontName   = "LegacyRuntime.ttf";

        private static Font _font;

        /// <summary>Unity's built-in font. TextMesh Pro needs imported assets this project does not have.</summary>
        public static Font Font => _font != null ? _font : _font = Resources.GetBuiltinResource<Font>(BuiltinFontName);

        // ── Rects ─────────────────────────────────────────────────────────────

        /// <summary>A new empty rect that fills its parent.</summary>
        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            Stretch(rect);
            return rect;
        }

        public static void Stretch(RectTransform rect) => Anchor(rect, 0f, 0f, 1f, 1f);

        /// <summary>Places a rect by fractions of its parent: (0,0) is bottom-left, (1,1) top-right.</summary>
        public static void Anchor(RectTransform rect, float xMin, float yMin, float xMax, float yMax)
        {
            rect.anchorMin = new Vector2(xMin, yMin);
            rect.anchorMax = new Vector2(xMax, yMax);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot     = new Vector2(0.5f, 0.5f);
        }

        /// <summary>Fixed-size rect pinned to a point of its parent, in reference pixels.</summary>
        public static void Pin(RectTransform rect, Vector2 anchor, Vector2 size, Vector2 offset)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot     = anchor;
            rect.sizeDelta = size;
            rect.anchoredPosition = offset;
        }

        // ── Elements ──────────────────────────────────────────────────────────

        /// <summary>A flat colour block that fills its parent. Does not catch touches.</summary>
        public static Image Solid(Transform parent, string name, Color colour)
        {
            var image = Rect(parent, name).gameObject.AddComponent<Image>();
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>A tinted image that keeps its aspect ratio. Does not catch touches.</summary>
        public static Image Picture(Transform parent, string name, Sprite sprite, Color tint)
        {
            Image image = Solid(parent, name, tint);
            image.sprite = sprite;
            image.preserveAspect = true;
            return image;
        }

        public static Text Label(Transform parent, string name, string text, int size, Color colour,
                                 TextAnchor align = TextAnchor.MiddleCenter)
        {
            var label = Rect(parent, name).gameObject.AddComponent<Text>();
            label.font = Font;
            label.text = text;
            label.fontSize = size;
            label.color = colour;
            label.alignment = align;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.supportRichText = false;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>A quiet bordered text button. Position it with Anchor or Pin on its RectTransform.</summary>
        public static Button TextButton(Transform parent, string name, string label, Action onClick)
        {
            RectTransform rect = Rect(parent, name);
            var background = rect.gameObject.AddComponent<Image>();
            background.color = Color.white;

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            ColorBlock colours = button.colors;
            colours.normalColor      = new Color(Bone.r, Bone.g, Bone.b, ButtonIdleAlpha);
            colours.highlightedColor = new Color(Bone.r, Bone.g, Bone.b, ButtonHoverAlpha);
            colours.selectedColor    = colours.normalColor;
            colours.pressedColor     = new Color(Ember.r, Ember.g, Ember.b, ButtonPressedAlpha);
            colours.disabledColor    = new Color(Bone.r, Bone.g, Bone.b, ButtonIdleAlpha * 0.4f);
            colours.fadeDuration     = ButtonFadeSeconds;
            button.colors = colours;
            // Keyboard navigation would leave a button looking stuck in its selected state.
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            button.onClick.AddListener(() => Feedback.Play(SoundCue.UiTap));
            if (onClick != null) button.onClick.AddListener(() => onClick());

            Label(rect, "Label", label, BodySize, Bone);
            return button;
        }

        /// <summary>Puts a screen's Back button in its usual place, bottom left.</summary>
        public static void PlaceBack(Button button)
            => Anchor((RectTransform)button.transform, BackLeft, BackBottom, BackRight, BackBottom + TouchHeight);

        /// <summary>Changes the caption of a button made by <see cref="TextButton"/>.</summary>
        public static void SetCaption(Button button, string caption)
        {
            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null) label.text = caption;
        }

        public static CanvasGroup Group(GameObject target)
        {
            CanvasGroup group = target.GetComponent<CanvasGroup>();
            return group != null ? group : target.AddComponent<CanvasGroup>();
        }

        public static Color WithAlpha(Color colour, float alpha) => new Color(colour.r, colour.g, colour.b, alpha);
    }
}
