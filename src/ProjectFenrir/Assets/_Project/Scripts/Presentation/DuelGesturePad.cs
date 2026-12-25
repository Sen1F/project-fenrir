using System;
using Fenrir.Duel;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// Invisible touch surface over the enemy. Reports a finger going down, a swipe in one of four
    /// directions, and a release that was not a swipe, with how long the finger was held. The
    /// screen decides what a tap or a hold means. Only the first finger down is tracked, so a stray
    /// second touch cannot break a gesture in progress.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DuelGesturePad : Graphic, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private const float SwipeThresholdInches = 0.18f;
        private const float FallbackDpi          = 160f;
        private const int   NoPointer            = int.MinValue;

        public event Action Pressed;
        public event Action<SlashDirection> Swiped;
        /// <summary>Finger lifted without swiping; the argument is how long it was down, in seconds.</summary>
        public event Action<float> Released;

        private int     _pointer = NoPointer;
        private Vector2 _start;
        private float   _downAt;
        private bool    _swiped;

        /// <summary>A finger is down and has not yet become a swipe.</summary>
        public bool  IsHolding   => _pointer != NoPointer && !_swiped;
        public float HeldSeconds => _pointer != NoPointer ? Time.unscaledTime - _downAt : 0f;

        public static DuelGesturePad Create(Transform parent)
        {
            RectTransform rect = Ui.Rect(parent, "GesturePad");
            var pad = rect.gameObject.AddComponent<DuelGesturePad>();
            pad.color = Ui.Clear;
            pad.raycastTarget = true;
            return pad;
        }

        private static float ThresholdPixels
        {
            get
            {
                float dpi = Screen.dpi > 0f ? Screen.dpi : FallbackDpi;
                return dpi * SwipeThresholdInches;
            }
        }

        /// <summary>Forgets the finger in flight without reporting a release.</summary>
        public void ResetGesture()
        {
            _pointer = NoPointer;
            _swiped  = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_pointer != NoPointer) return;

            _pointer = eventData.pointerId;
            _start   = eventData.position;
            _downAt  = Time.unscaledTime;
            _swiped  = false;
            Pressed?.Invoke();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _pointer || _swiped) return;

            Vector2 travel = eventData.position - _start;
            if (travel.sqrMagnitude < ThresholdPixels * ThresholdPixels) return;

            // Recognised the moment it crosses the threshold, not on release, so a parry is not late.
            _swiped = true;
            SlashDirection direction;
            if (Mathf.Abs(travel.x) >= Mathf.Abs(travel.y))
                direction = travel.x < 0f ? SlashDirection.Left : SlashDirection.Right;
            else
                direction = travel.y > 0f ? SlashDirection.Up : SlashDirection.Down;
            Swiped?.Invoke(direction);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _pointer) return;

            bool  swiped = _swiped;
            float held   = HeldSeconds;
            _pointer = NoPointer;
            _swiped  = false;
            if (!swiped) Released?.Invoke(held);
        }

        protected override void OnDisable()
        {
            ResetGesture();
            base.OnDisable();
        }

        // Nothing to draw: the pad exists only to catch touches.
        protected override void OnPopulateMesh(VertexHelper vh) => vh.Clear();
    }
}
