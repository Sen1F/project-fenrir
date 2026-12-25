using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// A duel control: acts on touch-down, since waiting for release would make a dodge late, and
    /// reports the release so it can be held. A framed panel with a caption, a detail line and a
    /// fill that rises from the bottom. Tracks one finger.
    /// </summary>
    internal sealed class DuelButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private const int   NoPointer      = int.MinValue;
        private const float FrameThickness = 3f;
        private const float CaptionTop     = 0.92f;
        private const float CaptionBottom  = 0.42f;
        private const float DetailTop      = 0.42f;
        private const float DetailBottom   = 0.08f;

        public event Action Down;
        public event Action Up;

        public RectTransform Rect       { get; private set; }
        public Image         Background { get; private set; }
        public Image         Fill       { get; private set; }
        public Text          Caption    { get; private set; }
        public Text          Detail     { get; private set; }
        public bool          Held       => _pointer != NoPointer;

        private readonly Image[] _frame = new Image[4];
        private int _pointer = NoPointer;

        public static DuelButton Create(Transform parent, string name, string caption, int captionSize, bool withDetail)
        {
            RectTransform rect = Ui.Rect(parent, name);
            var background = rect.gameObject.AddComponent<Image>();
            background.sprite = Art.White;
            background.color = Ui.Clear;
            background.raycastTarget = true;

            var button = rect.gameObject.AddComponent<DuelButton>();
            button.Rect = rect;
            button.Background = background;

            button.Fill = Ui.Solid(rect, "Fill", Ui.Clear);
            button.Fill.sprite = Art.White;
            button.Fill.type = Image.Type.Filled;
            button.Fill.fillMethod = Image.FillMethod.Vertical;
            button.Fill.fillOrigin = (int)Image.OriginVertical.Bottom;
            button.Fill.fillAmount = 0f;

            string[] sides = { "Top", "Bottom", "Left", "Right" };
            for (int i = 0; i < 4; i++) button._frame[i] = Ui.Solid(rect, "Frame" + sides[i], Ui.Clear);
            PlaceFrame(button._frame);

            button.Caption = Ui.Label(rect, "Caption", caption, captionSize, Ui.Bone);
            button.Detail  = Ui.Label(rect, "Detail", "", Ui.SmallSize, Ui.Faint);
            if (withDetail)
            {
                Ui.Anchor(button.Caption.rectTransform, 0f, CaptionBottom, 1f, CaptionTop);
                Ui.Anchor(button.Detail.rectTransform, 0f, DetailBottom, 1f, DetailTop);
            }
            else
            {
                button.Detail.gameObject.SetActive(false);
            }
            return button;
        }

        private static void PlaceFrame(Image[] frame)
        {
            // Top, bottom, left, right: thin strips pinned inside the edges.
            SetStrip(frame[0].rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, FrameThickness), new Vector2(0.5f, 1f));
            SetStrip(frame[1].rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, FrameThickness), new Vector2(0.5f, 0f));
            SetStrip(frame[2].rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(FrameThickness, 0f), new Vector2(0f, 0.5f));
            SetStrip(frame[3].rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(FrameThickness, 0f), new Vector2(1f, 0.5f));
        }

        private static void SetStrip(RectTransform rect, Vector2 min, Vector2 max, Vector2 size, Vector2 pivot)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
        }

        public void SetFrameColour(Color colour)
        {
            for (int i = 0; i < _frame.Length; i++) _frame[i].color = colour;
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        }

        /// <summary>Lets go of a held press, reporting it, so a listener never sees one stuck on.</summary>
        public void ResetPress()
        {
            if (_pointer == NoPointer) return;
            _pointer = NoPointer;
            Up?.Invoke();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_pointer != NoPointer) return;
            _pointer = eventData.pointerId;
            Down?.Invoke();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _pointer) return;
            _pointer = NoPointer;
            Up?.Invoke();
        }

        private void OnDisable() => ResetPress();
    }
}
