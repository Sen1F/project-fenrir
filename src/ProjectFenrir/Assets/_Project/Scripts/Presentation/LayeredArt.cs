using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// A silhouette with its glow drawn over it: "&lt;name&gt;_body" in near-black and
    /// "&lt;name&gt;_glow" in the accent colour, falling back to a single "&lt;name&gt;" image
    /// for objects that have no separate glow. Used for creatures, shrines and waystones.
    /// Its images are borrowed from <see cref="Art"/>: while hidden it gives them up when asked,
    /// and takes them back when it is next enabled.
    /// </summary>
    public sealed class LayeredArt : MonoBehaviour
    {
        private const float HaloAlpha = 0.22f;
        private const float HaloScale = 1.25f;

        private static readonly List<LayeredArt> All = new();

        private Image _halo;
        private Image _body;
        private Image _glow;
        private Color _accent = Ui.Ember;
        private float _glowLevel = 1f;
        private string _name;
        private bool _givenUp;

        public RectTransform Rect { get; private set; }
        public Image Body => _body;
        public Image Glow => _glow;

        /// <summary>Creates an empty layered image that fills <paramref name="parent"/>; position it via <see cref="Rect"/>.</summary>
        public static LayeredArt Create(Transform parent, string name)
        {
            RectTransform rect = Ui.Rect(parent, name);
            var art = rect.gameObject.AddComponent<LayeredArt>();
            art.Rect  = rect;
            art._halo = Ui.Picture(rect, "Halo", Art.Get("glow_soft"), Ui.Clear);
            art._halo.rectTransform.localScale = new Vector3(HaloScale, HaloScale, 1f);
            art._body = Ui.Picture(rect, "Body", Art.Blank, Ui.Ink);
            art._glow = Ui.Picture(rect, "Glow", Art.Blank, Ui.Ember);
            All.Add(art);
            return art;
        }

        /// <summary>Swaps the image set, e.g. "ash_wolf", "shrine" or "lore_tree".</summary>
        public void SetArt(string name)
        {
            _name = name;
            _givenUp = false;
            bool layered = Art.Has(name + CreatureFrames.BodySuffix);
            _body.sprite = layered ? Art.Borrow(name + CreatureFrames.BodySuffix) : Art.Borrow(name);
            _glow.sprite = layered ? Art.Borrow(name + CreatureFrames.GlowSuffix) : Art.Blank;
            Apply();
        }

        /// <summary>
        /// Adds every sprite now on screen to <paramref name="shown"/>. Hidden instances let go of
        /// theirs, so no image is left pointing at a sprite that is then unloaded.
        /// </summary>
        internal static void CollectShown(HashSet<Sprite> shown)
        {
            for (int i = All.Count - 1; i >= 0; i--)
            {
                LayeredArt art = All[i];
                if (art == null) All.RemoveAt(i);
                else if (art.gameObject.activeInHierarchy)
                {
                    shown.Add(art._body.sprite);
                    shown.Add(art._glow.sprite);
                }
                else art.GiveUp();
            }
        }

        private void GiveUp()
        {
            if (_name == null) return;
            _body.sprite = Art.Blank;
            _glow.sprite = Art.Blank;
            _givenUp = true;
        }

        private void OnEnable()
        {
            if (_givenUp) SetArt(_name);
        }

        public void SetAccent(Color accent)
        {
            _accent = accent;
            Apply();
        }

        /// <summary>0 = glow off, 1 = normal, above 1 = flared (alpha is clamped; the halo keeps growing).</summary>
        public void SetGlowLevel(float level)
        {
            _glowLevel = Mathf.Max(0f, level);
            Apply();
        }

        public void SetBodyColour(Color colour) => _body.color = colour;

        private void Apply()
        {
            _glow.color = Ui.WithAlpha(_accent, Mathf.Clamp01(_glowLevel));
            _halo.color = Ui.WithAlpha(_accent, Mathf.Clamp01(HaloAlpha * _glowLevel));
        }
    }
}
