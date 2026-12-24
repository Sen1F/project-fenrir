using System.Collections.Generic;
using UnityEngine;

namespace Fenrir.Presentation
{
    /// <summary>
    /// Loads images from Resources/Art by name. Every image is a white-on-transparent mask,
    /// coloured by whoever draws it. A missing image yields an invisible sprite and one
    /// warning, so absent art never crashes a screen or shows as a white block.
    /// </summary>
    public static class Art
    {
        private const string Folder = "Art/";
        private const float PixelsPerUnit = 100f;

        private static readonly Dictionary<string, Sprite> Cache = new();
        private static readonly HashSet<string> Warned = new();
        private static Sprite _blank;
        private static Sprite _white;

        /// <summary>Fully transparent 1×1 sprite.</summary>
        public static Sprite Blank => _blank != null ? _blank : _blank = OnePixel(new Color(1f, 1f, 1f, 0f));

        /// <summary>Opaque white 1×1 sprite, for bars and flat fills that need a sprite.</summary>
        public static Sprite White => _white != null ? _white : _white = OnePixel(Color.white);

        /// <summary>Whether the image exists. Probing is silent: callers use it to pick a fallback.</summary>
        public static bool Has(string name) => Load(name) != Blank;

        public static Sprite Get(string name)
        {
            Sprite sprite = Load(name);
            if (sprite == Blank && !string.IsNullOrEmpty(name) && Warned.Add(name))
                Debug.LogWarning($"[Art] Missing image '{name}' in Resources/{Folder}");
            return sprite;
        }

        private static Sprite Load(string name)
        {
            if (string.IsNullOrEmpty(name)) return Blank;
            if (Cache.TryGetValue(name, out Sprite cached)) return cached;

            Sprite sprite = Resources.Load<Sprite>(Folder + name);
            if (sprite == null)
            {
                // Images not imported as sprites still load as plain textures.
                Texture2D texture = Resources.Load<Texture2D>(Folder + name);
                if (texture != null)
                {
                    texture.wrapMode = TextureWrapMode.Clamp;
                    sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                                           new Vector2(0.5f, 0.5f), PixelsPerUnit, 0, SpriteMeshType.FullRect);
                }
            }

            if (sprite == null) sprite = Blank;

            Cache[name] = sprite;
            return sprite;
        }

        private static Sprite OnePixel(Color colour)
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixel(0, 0, colour);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
        }
    }
}
