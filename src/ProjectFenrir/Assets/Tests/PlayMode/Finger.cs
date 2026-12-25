using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>
    /// One finger on the glass. Finds what is under it with the event system's own raycast and
    /// sends the events the UI input module would send for a touch, in the same order, so a
    /// control that is covered, disabled or off screen cannot be pressed here either.
    /// Works without window focus, which real device input in the Editor does not.
    /// </summary>
    internal sealed class Finger
    {
        private static readonly List<RaycastResult> Hits = new();

        private readonly int _id;
        private PointerEventData _data;
        private GameObject _entered;

        public Finger(int id) => _id = id;

        public bool IsDown => _data != null;

        /// <summary>The first thing a touch at this point would meet, or null.</summary>
        public static GameObject Under(Vector2 position)
        {
            EventSystem events = EventSystem.current;
            return events == null ? null : Raycast(new PointerEventData(events) { position = position }).gameObject;
        }

        private static RaycastResult Raycast(PointerEventData data)
        {
            Hits.Clear();
            EventSystem.current.RaycastAll(data, Hits);
            foreach (RaycastResult hit in Hits)
                if (hit.gameObject != null) return hit;
            return default;
        }

        public void Down(Vector2 position)
        {
            if (IsDown) Up();

            EventSystem events = EventSystem.current;
            _data = new PointerEventData(events)
            {
                pointerId        = _id,
                position         = position,
                pressPosition    = position,
                button           = PointerEventData.InputButton.Left,
                eligibleForClick = true,
                useDragThreshold = true,
                clickCount       = 1,
                clickTime        = Time.unscaledTime,
            };
            RaycastResult hit = Raycast(_data);
            _data.pointerCurrentRaycast = hit;
            _data.pointerPressRaycast   = hit;

            GameObject over = hit.gameObject;
            _entered = ExecuteEvents.ExecuteHierarchy(over, _data, ExecuteEvents.pointerEnterHandler);

            GameObject selectable = ExecuteEvents.GetEventHandler<ISelectHandler>(over);
            if (selectable != events.currentSelectedGameObject) events.SetSelectedGameObject(null, _data);

            GameObject click   = ExecuteEvents.GetEventHandler<IPointerClickHandler>(over);
            GameObject pressed = ExecuteEvents.ExecuteHierarchy(over, _data, ExecuteEvents.pointerDownHandler);
            _data.pointerPress    = pressed != null ? pressed : click;
            _data.rawPointerPress = over;
            _data.pointerClick    = click;
            _data.pointerDrag     = ExecuteEvents.GetEventHandler<IDragHandler>(over);
            if (_data.pointerDrag != null)
                ExecuteEvents.Execute(_data.pointerDrag, _data, ExecuteEvents.initializePotentialDrag);
        }

        public void Move(Vector2 position)
        {
            if (!IsDown) return;

            _data.delta    = position - _data.position;
            _data.position = position;
            _data.pointerCurrentRaycast = Raycast(_data);
            if (_data.pointerDrag == null) return;

            if (!_data.dragging)
            {
                float threshold = EventSystem.current.pixelDragThreshold;
                if ((position - _data.pressPosition).sqrMagnitude < threshold * threshold) return;
                ExecuteEvents.Execute(_data.pointerDrag, _data, ExecuteEvents.beginDragHandler);
                _data.dragging = true;
            }

            // A press that turns into a drag of something else is let go, as the input module does.
            if (_data.pointerPress != _data.pointerDrag)
            {
                ExecuteEvents.Execute(_data.pointerPress, _data, ExecuteEvents.pointerUpHandler);
                _data.eligibleForClick = false;
                _data.pointerPress     = null;
                _data.rawPointerPress  = null;
            }
            ExecuteEvents.Execute(_data.pointerDrag, _data, ExecuteEvents.dragHandler);
        }

        public void Up()
        {
            if (!IsDown) return;

            PointerEventData data = _data;
            _data = null;
            if (EventSystem.current == null) return;

            data.pointerCurrentRaycast = Raycast(data);
            ExecuteEvents.Execute(data.pointerPress, data, ExecuteEvents.pointerUpHandler);

            GameObject click = ExecuteEvents.GetEventHandler<IPointerClickHandler>(data.pointerCurrentRaycast.gameObject);
            if (data.eligibleForClick && click != null && click == data.pointerClick)
                ExecuteEvents.Execute(click, data, ExecuteEvents.pointerClickHandler);

            if (data.dragging) ExecuteEvents.Execute(data.pointerDrag, data, ExecuteEvents.endDragHandler);
            ExecuteEvents.Execute(_entered, data, ExecuteEvents.pointerExitHandler);
            _entered = null;
        }

        /// <summary>Forgets the touch without sending anything: what it was on has been destroyed.</summary>
        public void Drop()
        {
            _data = null;
            _entered = null;
        }
    }
}
