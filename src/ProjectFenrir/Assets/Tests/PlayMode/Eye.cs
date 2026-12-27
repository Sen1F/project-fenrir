using System;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>
    /// Renders the game's canvas into a texture shaped like a phone screen. The Editor draws no
    /// Game view in batch mode, and an overlay canvas can only be captured from one, so the canvas
    /// is given a camera of its own instead. Layout, order and raycasts are unchanged by that.
    /// </summary>
    internal sealed class Eye
    {
        // A 19.5:9 phone at the canvas's reference height, near enough.
        public const int Width  = 1920;
        public const int Height = 886;

        private const float PlaneDistance = 10f;
        private const float HalfHeight    = 5f;
        private const float CanvasBeyondLens = 0.004f;
        private const int   DepthBits     = 24;
        private const int   SampleStep    = 37;      // prime, so the samples do not line up with the layout
        private const int   BlankSpread   = 3;       // of 255

        private readonly string _folder;
        private Camera _camera;
        private RenderTexture _target;
        private Texture2D _copy;
        private int _count;

        public int Taken { get; private set; }
        public int Blank { get; private set; }

        public Eye(string folder)
        {
            _folder = folder;
            Directory.CreateDirectory(folder);
        }

        private void Prepare()
        {
            if (_target != null) return;
            _target = new RenderTexture(Width, Height, DepthBits, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _target.Create();
            _copy = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        }

        /// <summary>Sees a 3D place through its own lens, with the canvas just in front of it.</summary>
        public void LookThrough(Camera lens, Canvas canvas)
        {
            Prepare();
            _camera = lens;
            lens.targetTexture   = _target;
            canvas.renderMode    = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera   = lens;
            canvas.planeDistance = lens.nearClipPlane + CanvasBeyondLens;
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>Takes over a freshly built canvas. The camera belongs to the app and dies with it.</summary>
        public void LookAt(Canvas canvas)
        {
            Prepare();
            var eye = new GameObject("PlaythroughCamera");
            eye.transform.SetParent(canvas.transform.parent, false);
            _camera = eye.AddComponent<Camera>();
            _camera.clearFlags       = CameraClearFlags.SolidColor;
            _camera.backgroundColor  = Color.black;
            _camera.orthographic     = true;
            _camera.orthographicSize = HalfHeight;
            _camera.targetTexture    = _target;

            canvas.renderMode    = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera   = _camera;
            canvas.planeDistance = PlaneDistance;
            Canvas.ForceUpdateCanvases();
        }

        public Vector2 CentreOf(RectTransform rect)
            => RectTransformUtility.WorldToScreenPoint(_camera, rect.TransformPoint(rect.rect.center));

        public Vector2 PointIn(RectTransform rect, float x, float y)
        {
            Rect r = rect.rect;
            var local = new Vector3(Mathf.Lerp(r.xMin, r.xMax, x), Mathf.Lerp(r.yMin, r.yMax, y), 0f);
            return RectTransformUtility.WorldToScreenPoint(_camera, rect.TransformPoint(local));
        }

        /// <summary>Draws one frame now, whether or not the Editor is drawing any.</summary>
        public void Render()
        {
            if (_camera == null) return;
            Canvas.ForceUpdateCanvases();
            _camera.Render();
        }

        public string Shoot(string name)
        {
            if (_camera == null) return "";
            Render();

            RenderTexture before = RenderTexture.active;
            RenderTexture.active = _target;
            _copy.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
            _copy.Apply();
            RenderTexture.active = before;

            Taken++;
            if (IsBlank(_copy)) Blank++;

            string file = $"{++_count:000}_{Clean(name)}.png";
            File.WriteAllBytes(Path.Combine(_folder, file), _copy.EncodeToPNG());
            return file;
        }

        private static bool IsBlank(Texture2D image)
        {
            Color32[] pixels = image.GetPixels32();
            int low = 255, high = 0;
            for (int i = 0; i < pixels.Length; i += SampleStep)
            {
                int value = Mathf.Max(pixels[i].r, Mathf.Max(pixels[i].g, pixels[i].b));
                if (value < low) low = value;
                if (value > high) high = value;
            }
            return high - low <= BlankSpread;
        }

        private static string Clean(string name)
        {
            char[] characters = name.ToLowerInvariant().ToCharArray();
            for (int i = 0; i < characters.Length; i++)
                if (!char.IsLetterOrDigit(characters[i])) characters[i] = '_';
            string text = new string(characters);
            return text.Length <= 60 ? text : text.Substring(0, 60);
        }

        public void Close()
        {
            if (_target != null)
            {
                _target.Release();
                Object.Destroy(_target);
            }
            if (_copy != null) Object.Destroy(_copy);
            _target = null;
            _copy = null;
        }
    }
}
