using System.Collections.Generic;
using UnityEngine;

namespace Fenrir.Presentation
{
    /// <summary>
    /// Loads images from Resources/Art by name. Every image is a white-on-transparent mask,
    /// coloured by whoever draws it. A missing image yields an invisible sprite and one
    /// warning, so absent art never crashes a screen or shows as a white block.
    ///
    /// Two lifetimes. <see cref="Get"/> is for images a screen assigns once and keeps: they stay
    /// loaded. <see cref="Borrow"/> is for the large creature and object images, which only
    /// <see cref="LayeredArt"/> shows: <see cref="Sweep"/> unloads them once they are neither on
    /// screen nor held for the current fight. All of them together would take several hundred
    /// megabytes, so nothing else may keep a borrowed sprite.
    /// </summary>
    public static class Art
    {
        private const string Folder = "Art/";
        private const float PixelsPerUnit = 100f;

        private sealed class Entry
        {
            public Sprite Sprite;
            public bool   Created;   // made here from a plain texture, so destroyed rather than unloaded
            public bool   Pinned;
        }

        private static readonly Dictionary<string, Entry> Cache = new();
        private static readonly HashSet<string> Held = new();
        private static readonly HashSet<string> Warned = new();
        private static readonly HashSet<Sprite> Shown = new();
        private static readonly List<string> Released = new();
        private static Sprite _blank;
        private static Sprite _white;

        /// <summary>Fully transparent 1×1 sprite.</summary>
        public static Sprite Blank => _blank != null ? _blank : _blank = OnePixel(new Color(1f, 1f, 1f, 0f));

        /// <summary>Opaque white 1×1 sprite, for bars and flat fills that need a sprite.</summary>
        public static Sprite White => _white != null ? _white : _white = OnePixel(Color.white);

        /// <summary>Whether the image exists. Probing is silent: callers use it to pick a fallback.</summary>
        public static bool Has(string name) => Load(name).Sprite != Blank;

        /// <summary>An image that stays loaded for as long as the app runs.</summary>
        public static Sprite Get(string name)
        {
            Entry entry = Load(name);
            entry.Pinned = true;
            return Checked(name, entry);
        }

        /// <summary>An image <see cref="Sweep"/> may unload later. For <see cref="LayeredArt"/> only.</summary>
        internal static Sprite Borrow(string name) => Checked(name, Load(name));

        // ── The current fight ─────────────────────────────────────────────────

        /// <summary>
        /// Replaces the set of images kept for the current fight and starts loading the new ones in
        /// the background. An empty set lets the last fight's go at the next <see cref="Sweep"/>.
        /// Call it after the screen has its own art: a direct load can wait for the queue.
        /// </summary>
        public static void Hold(ICollection<string> names)
        {
            Held.Clear();
            foreach (string name in names) Held.Add(name);

            foreach (string name in Held)
            {
                if (Cache.ContainsKey(name)) continue;
                string wanted = name;
                ResourceRequest request = Resources.LoadAsync<Sprite>(Folder + wanted);
                request.completed += _ => Arrived(wanted, request.asset as Sprite);
            }
        }

        /// <summary>
        /// Loads whatever part of the held set has not arrived, so that a player who starts the fight
        /// at once waits here rather than at the first wind-up.
        /// </summary>
        public static void FinishHold()
        {
            foreach (string name in Held) Load(name);
        }

        /// <summary>
        /// Unloads every borrowed image that is neither shown nor held. Call it when the old screen is
        /// off and the new one has its art.
        /// </summary>
        public static void Sweep()
        {
            Shown.Clear();
            LayeredArt.CollectShown(Shown);

            Released.Clear();
            foreach (KeyValuePair<string, Entry> pair in Cache)
            {
                Entry entry = pair.Value;
                if (entry.Pinned || entry.Sprite == Blank) continue;
                if (Held.Contains(pair.Key) || Shown.Contains(entry.Sprite)) continue;
                Released.Add(pair.Key);
            }

            foreach (string name in Released)
            {
                Entry entry = Cache[name];
                Cache.Remove(name);
                Unload(entry.Sprite, entry.Created);
            }
            Shown.Clear();
        }

        private static void Arrived(string name, Sprite sprite)
        {
            // Null when the image does not exist; the direct load settles what stands in for it.
            if (sprite == null || Cache.ContainsKey(name)) return;

            if (Held.Contains(name)) Cache[name] = new Entry { Sprite = sprite };
            else Unload(sprite, created: false);   // the fight was over before it arrived
        }

        private static void Unload(Sprite sprite, bool created)
        {
            if (sprite == null) return;
            Texture2D texture = sprite.texture;
            // UnloadAsset takes only what came from disk.
            if (created) Object.Destroy(sprite);
            else Resources.UnloadAsset(sprite);
            if (texture != null) Resources.UnloadAsset(texture);
        }

        // ── Loading ───────────────────────────────────────────────────────────

        private static Sprite Checked(string name, Entry entry)
        {
            if (entry.Sprite == Blank && !string.IsNullOrEmpty(name) && Warned.Add(name))
                Debug.LogWarning($"[Art] Missing image '{name}' in Resources/{Folder}");
            return entry.Sprite;
        }

        private static Entry Load(string name)
        {
            name ??= "";
            if (Cache.TryGetValue(name, out Entry cached)) return cached;

            var entry = new Entry();
            if (name.Length > 0)
            {
                entry.Sprite = Resources.Load<Sprite>(Folder + name);
                if (entry.Sprite == null)
                {
                    // Images not imported as sprites still load as plain textures.
                    Texture2D texture = Resources.Load<Texture2D>(Folder + name);
                    if (texture != null)
                    {
                        texture.wrapMode = TextureWrapMode.Clamp;
                        entry.Sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                                                     new Vector2(0.5f, 0.5f), PixelsPerUnit, 0, SpriteMeshType.FullRect);
                        entry.Created = true;
                    }
                }
            }

            if (entry.Sprite == null) entry.Sprite = Blank;

            Cache[name] = entry;
            return entry;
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
