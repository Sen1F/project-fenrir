using UnityEngine;

namespace Fenrir.Presentation
{
    /// <summary>
    /// One full-screen view. Widgets are created once in <see cref="Build"/>; each screen then
    /// exposes its own Show(...) method that stores what it needs, fills in its widgets and
    /// calls <c>App.Present(this)</c>. A screen reports back through the callbacks it was
    /// given and never decides what comes next.
    /// </summary>
    public abstract class SliceScreen : MonoBehaviour
    {
        protected SliceApp App { get; private set; }
        protected RectTransform Root { get; private set; }
        public CanvasGroup Group { get; private set; }

        internal void Init(SliceApp app)
        {
            App   = app;
            Root  = (RectTransform)transform;
            Group = Ui.Group(gameObject);
            Build();
            gameObject.SetActive(false);
        }

        /// <summary>Create all widgets under <see cref="Root"/>. Called once.</summary>
        protected abstract void Build();

        /// <summary>The screen has just become the visible one. Coroutines may be started here.</summary>
        protected internal virtual void OnShown() { }

        /// <summary>The screen is about to be deactivated. Its coroutines stop with it.</summary>
        protected internal virtual void OnHidden() { }
    }
}
