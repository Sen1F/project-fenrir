using System.Collections.Generic;
using Fenrir.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Fenrir.Stage
{
    /// <summary>
    /// Lets the keys and the mouse share a handful of buttons: one of them is marked, the arrows move
    /// the mark, Return or Space presses it, and the mouse takes it along. Fingers need no mark, so a
    /// phone shows none until a key is pressed.
    /// </summary>
    internal sealed class StageDuelFlowFocus
    {
        private const float MarkInset     = 0.06f;    // of the button's width
        private const float MarkThickness = 5f;       // reference pixels
        private const float AcrossCost    = 2f;       // straight ahead beats nearer but aside

        private readonly List<Button> _buttons = new();
        private readonly List<Image>  _marks   = new();
        private Button _at;
        private Vector2 _mouse;
        private bool _shown = !Application.isMobilePlatform;

        public void Add(Button button)
        {
            Image mark = Ui.Solid(button.transform, "Focus", Ui.Ember);
            RectTransform rect = mark.rectTransform;
            Ui.Anchor(rect, MarkInset, 0f, 1f - MarkInset, 0f);
            rect.pivot     = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(0f, MarkThickness);
            mark.enabled = false;
            _buttons.Add(button);
            _marks.Add(mark);
        }

        public void Set(Button button) => _at = button;

        /// <summary>Call once a frame while the buttons are the thing being asked.</summary>
        public void Read()
        {
            if (!Usable(_at)) _at = _buttons.Find(Usable);
            FollowMouse();

            Keyboard keys = Keyboard.current;
            Vector2 way = keys == null ? Vector2.zero : WayOf(keys);
            if (way != Vector2.zero)
            {
                _shown = true;
                _at = Next(way) ?? _at;
            }
            Button at = _at;
            for (int i = 0; i < _marks.Count; i++) _marks[i].enabled = _shown && _buttons[i] == at;

            if (keys != null && Confirmed(keys) && at != null && Listening(at)) at.onClick.Invoke();
        }

        public static bool Confirmed(Keyboard keys)
            => keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame;

        private static Vector2 WayOf(Keyboard keys)
        {
            if (keys.upArrowKey.wasPressedThisFrame    || keys.wKey.wasPressedThisFrame) return Vector2.up;
            if (keys.downArrowKey.wasPressedThisFrame  || keys.sKey.wasPressedThisFrame) return Vector2.down;
            if (keys.leftArrowKey.wasPressedThisFrame  || keys.aKey.wasPressedThisFrame) return Vector2.left;
            if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) return Vector2.right;
            return Vector2.zero;
        }

        // Only when it moves: a mouse left lying on a button must not hold the mark against the keys.
        private void FollowMouse()
        {
            if (Application.isMobilePlatform || Mouse.current == null) return;
            Vector2 mouse = Mouse.current.position.ReadValue();
            if (mouse == _mouse) return;
            _mouse = mouse;
            Button under = _buttons.Find(b => Usable(b) && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)b.transform, mouse));
            if (under != null) _at = under;
        }

        private Button Next(Vector2 way)
        {
            if (_at == null) return null;
            Vector2 from = Middle(_at);
            Button best = null;
            float least = float.MaxValue;
            foreach (Button button in _buttons)
            {
                if (button == _at || !Usable(button)) continue;
                Vector2 gap = Middle(button) - from;
                float along = Vector2.Dot(gap, way);
                if (along < 1f) continue;
                float cost = along + AcrossCost * Mathf.Abs(gap.x * way.y - gap.y * way.x);
                if (cost >= least) continue;
                least = cost;
                best  = button;
            }
            return best;
        }

        private static Vector2 Middle(Button button)
        {
            var rect = (RectTransform)button.transform;
            return rect.TransformPoint(rect.rect.center);
        }

        private static bool Usable(Button button) => button != null && button.isActiveAndEnabled && button.interactable;

        // A key must wait for whatever a finger waits for: a button still fading in is deaf to both.
        private static bool Listening(Button button)
        {
            foreach (CanvasGroup group in button.GetComponentsInParent<CanvasGroup>())
                if (!group.blocksRaycasts || !group.interactable) return false;
            return true;
        }
    }
}
