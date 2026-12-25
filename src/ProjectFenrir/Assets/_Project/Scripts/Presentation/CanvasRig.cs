using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The canvas everything is drawn on, with the camera and event system it needs. Apart from
    /// <see cref="SliceApp"/> so a message can still be shown when the game itself cannot start.
    /// </summary>
    public static class CanvasRig
    {
        private const float ReferenceWidth  = 1920f;
        private const float ReferenceHeight = 1080f;
        // Landscape phones differ in width, not height, so scale by height and let anchors absorb the rest.
        private const float MatchHeight     = 1f;

        public static RectTransform Create(Transform host, string name)
        {
            EnsureCamera(host);
            EnsureEventSystem(host);

            var canvasObject = new GameObject(name, typeof(RectTransform));
            canvasObject.transform.SetParent(host, false);

            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode     = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight  = MatchHeight;

            canvasObject.AddComponent<GraphicRaycaster>();
            return (RectTransform)canvasObject.transform;
        }

        private static void EnsureCamera(Transform host)
        {
            // An overlay canvas needs no camera, but with none at all nothing clears the frame.
            if (Camera.allCamerasCount > 0) return;

            var cameraObject = new GameObject("SliceCamera");
            cameraObject.transform.SetParent(host, false);
            var view = cameraObject.AddComponent<Camera>();
            view.clearFlags      = CameraClearFlags.SolidColor;
            view.backgroundColor = Color.black;
            view.cullingMask     = 0;
            view.orthographic    = true;
        }

        private static void EnsureEventSystem(Transform host)
        {
            EventSystem events = EventSystem.current;
            if (events == null)
            {
                var eventObject = new GameObject("EventSystem");
                eventObject.transform.SetParent(host, false);
                events = eventObject.AddComponent<EventSystem>();
            }

            if (events.GetComponent<InputSystemUIInputModule>() != null) return;

            // The scene's event system may carry the legacy input module, which throws every
            // frame when only the Input System package is active and delivers no clicks. Disabled
            // first because Destroy waits for the end of the frame and the module would tick once more.
            foreach (BaseInputModule legacy in events.GetComponents<BaseInputModule>())
            {
                legacy.enabled = false;
                Object.Destroy(legacy);
            }

            // A module added from code has no actions until told to take the defaults.
            events.gameObject.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }
    }
}
