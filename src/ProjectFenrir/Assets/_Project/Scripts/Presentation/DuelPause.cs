using System;
using Fenrir.Stage;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// The duel's pause: a small button in the top right corner and the panel it opens. While the
    /// panel is up the screen stops ticking the engine, so nothing depends on Unity's time scale.
    /// </summary>
    internal sealed class DuelPause
    {
        private static readonly Vector2 ButtonSize = new Vector2(128f, 128f);
        private static readonly Vector2 ButtonOffset = new Vector2(-36f, -4f);   // high, to clear the ultimate below it
        private const float BarWidth = 10f, BarHeight = 40f, BarOffset = 13f;
        private const float BarAlpha = 0.7f;

        private const float VeilAlpha    = 0.82f;
        private const float VeilOverhang = 0.2f;     // past the safe area, to the edges of the glass
        private const float ButtonLeft = 0.34f, ButtonRight = 0.66f;
        private const float ResumeBottom = 0.40f, LeaveBottom = 0.24f;
        // A wind-up frozen a moment before impact must not land the instant the panel closes.
        private const float ResumeSeconds = 0.6f;

        private const string TitleText     = "Paused";
        private const string LineText      = "Leave, and this fight will be waiting from its beginning.";
        private const string ResumeCaption = "Resume";
        private const string LeaveCaption  = "Quit to title";

        /// <summary>The player, not the system, asked to pause.</summary>
        public event Action Requested;
        public event Action Left;

        private readonly GameObject _button;
        private readonly RectTransform _panel;
        private readonly CanvasGroup _group;
        private readonly StageDuelFlowFocus _focus = new(padOnly: true);
        private readonly Button _resume;
        private float _resumeLeft;

        public DuelPause(Transform parent)
        {
            Button button = Ui.TextButton(parent, "Pause", "", () => Requested?.Invoke());
            _button = button.gameObject;
            var buttonRect = (RectTransform)button.transform;
            Ui.Pin(buttonRect, Vector2.one, ButtonSize, ButtonOffset);
            foreach (float x in new[] { -BarOffset, BarOffset })
                Ui.Pin(Ui.Solid(buttonRect, "Bar", Ui.WithAlpha(Ui.Bone, BarAlpha)).rectTransform,
                       new Vector2(0.5f, 0.5f), new Vector2(BarWidth, BarHeight), new Vector2(x, 0f));

            _panel = Ui.Rect(parent, "PausePanel");
            _group = Ui.Group(_panel.gameObject);
            Image veil = Ui.Solid(_panel, "Veil", Ui.WithAlpha(Ui.Ink, VeilAlpha));
            veil.raycastTarget = true;      // nothing under the panel may be touched
            Ui.Anchor(veil.rectTransform, -VeilOverhang, -VeilOverhang, 1f + VeilOverhang, 1f + VeilOverhang);

            Ui.Anchor(Ui.Label(_panel, "Title", TitleText, Ui.HeadingSize, Ui.Bone).rectTransform, 0.1f, 0.68f, 0.9f, 0.80f);
            Ui.Anchor(Ui.Label(_panel, "Line", LineText, Ui.SmallSize, Ui.Faint).rectTransform, 0.1f, 0.59f, 0.9f, 0.66f);
            _resume = Ui.TextButton(_panel, "Resume", ResumeCaption, Resume);
            Ui.Anchor((RectTransform)_resume.transform, ButtonLeft, ResumeBottom, ButtonRight, ResumeBottom + Ui.TouchHeight);
            Button leave = Ui.TextButton(_panel, "Leave", LeaveCaption, () => Left?.Invoke());
            Ui.Anchor((RectTransform)leave.transform, ButtonLeft, LeaveBottom, ButtonRight, LeaveBottom + Ui.TouchHeight);
            _focus.Add(_resume);
            _focus.Add(leave);
            Close();
        }

        private bool IsOpen => _panel.gameObject.activeSelf;

        public void Open()
        {
            _resumeLeft = 0f;
            _group.alpha = 1f;
            _group.blocksRaycasts = true;
            _focus.Set(_resume);
            _panel.gameObject.SetActive(true);
        }

        /// <summary>For a fight whose pause belongs to the screen around it.</summary>
        public void Remove()
        {
            Close();
            _button.SetActive(false);
        }

        public void Close()
        {
            _resumeLeft = 0f;
            _panel.gameObject.SetActive(false);
        }

        private void Resume()
        {
            if (_resumeLeft <= 0f) _resumeLeft = ResumeSeconds;
        }

        /// <summary>Whether the fight must stand still this frame. Also reads the Escape key and a pad's pause button.</summary>
        public bool Holds(float frame)
        {
            bool escape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame || PadInUse.Pauses;
            if (!IsOpen)
            {
                if (escape || PadInUse.Pulled) Requested?.Invoke();
                return IsOpen;
            }

            if (escape || PadInUse.GoesBack) Resume();
            else if (_resumeLeft <= 0f) _focus.Read();
            if (_resumeLeft <= 0f) return true;

            _resumeLeft -= frame;
            _group.alpha = Mathf.Clamp01(_resumeLeft / ResumeSeconds);
            if (_resumeLeft <= 0f) Close();
            return true;
        }
    }
}
