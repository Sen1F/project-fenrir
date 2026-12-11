using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// Full-screen invisible touch surface for the duel. Turns one finger into press, release
    /// and swipe events; draws nothing but still receives raycasts. Only the first finger down
    /// is tracked so a stray second touch cannot cancel a gesture in progress.
    /// </summary>
    public sealed class DuelGesturePad : Graphic, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private const float SwipeThresholdInches = 0.18f;
        private const float FallbackDpi          = 160f;
        private const int   NoPointer            = int.MinValue;

        public event Action Pressed;
        public event Action Released;
        public event Action SwipedLeft;
        public event Action SwipedRight;
        /// <summary>Block begins; lasts until <see cref="BlockEnded"/>.</summary>
        public event Action SwipedUp;
        public event Action BlockEnded;
        public event Action SwipedDown;

        private int     _pointer = NoPointer;
        private Vector2 _start;
        private bool    _swiped;
        private bool    _blocking;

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

        /// <summary>Forgets the finger in flight. Ends a held block so the listener never sees one stuck on.</summary>
        public void ResetGesture()
        {
            bool wasBlocking = _blocking;
            _pointer  = NoPointer;
            _swiped   = false;
            _blocking = false;
            if (wasBlocking) BlockEnded?.Invoke();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_pointer != NoPointer) return;

            _pointer = eventData.pointerId;
            _start   = eventData.position;
            _swiped  = false;
            Pressed?.Invoke();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _pointer || _swiped) return;

            Vector2 travel = eventData.position - _start;
            if (travel.sqrMagnitude < ThresholdPixels * ThresholdPixels) return;

            _swiped = true;
            if (Mathf.Abs(travel.x) >= Mathf.Abs(travel.y))
            {
                if (travel.x < 0f) SwipedLeft?.Invoke();
                else               SwipedRight?.Invoke();
            }
            else if (travel.y > 0f)
            {
                _blocking = true;
                SwipedUp?.Invoke();
            }
            else
            {
                SwipedDown?.Invoke();
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _pointer) return;

            bool swiped   = _swiped;
            bool blocking = _blocking;
            _pointer  = NoPointer;
            _swiped   = false;
            _blocking = false;

            if (blocking)    BlockEnded?.Invoke();
            else if (!swiped) Released?.Invoke();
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
