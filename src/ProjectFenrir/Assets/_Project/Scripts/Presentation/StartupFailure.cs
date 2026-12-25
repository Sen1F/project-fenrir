using System;
using UnityEngine;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// Shown instead of a black screen when the game cannot start. Depends on nothing the game
    /// loads: no services, configs or save.
    /// </summary>
    public static class StartupFailure
    {
        public const string ContentMessage = "Part of the game is missing or damaged. Install it again to repair it. Your save is not affected.";
        public const string SaveMessage    = "Your save is there, but it cannot be opened right now. Nothing has been changed.";
        public const string UnknownMessage = "Something went wrong while starting. Close the game and open it again.";

        private const string HeadingText  = "The forest is out of reach";
        private const string RetryCaption = "Try again";

        /// <param name="retry">Runs when the player asks to try again; null when trying again cannot help.</param>
        public static void Show(Transform host, string message, Action retry = null)
        {
            RectTransform canvas = CanvasRig.Create(host, "StartupFailure");
            canvas.GetComponent<Canvas>().sortingOrder = 1;   // over whatever had been built before it failed
            Ui.Solid(canvas, "Ground", Ui.Ink);
            Ui.Anchor(Ui.Label(canvas, "Heading", HeadingText, Ui.HeadingSize, Ui.Bone).rectTransform, 0.1f, 0.62f, 0.9f, 0.76f);
            Ui.Anchor(Ui.Label(canvas, "Message", message, Ui.BodySize, Ui.Bone).rectTransform, 0.15f, 0.42f, 0.85f, 0.60f);
            if (retry == null) return;

            Button button = Ui.TextButton(canvas, "Retry", RetryCaption, () =>
            {
                UnityEngine.Object.Destroy(canvas.gameObject);
                retry();
            });
            Ui.Anchor((RectTransform)button.transform, 0.38f, 0.22f, 0.62f, 0.22f + Ui.TouchHeight);
        }
    }
}
