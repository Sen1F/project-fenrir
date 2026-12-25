using System;
using UnityEngine;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>Sound and haptics, on or off. Each button shows its state and flips it.</summary>
    public sealed class SettingsScreen : SliceScreen
    {
        private const string HeadingText   = "Settings";
        private const string SoundFormat   = "Sound  ·  {0}";
        private const string HapticsFormat = "Haptics  ·  {0}";
        private const string On = "on", Off = "off";
        private const string BackCaption   = "Back";

        private const float BackdropDim = 0.6f;
        private const float DimSeconds  = 0.8f;
        private const float ButtonLeft = 0.34f, ButtonRight = 0.66f;
        private const float SoundBottom = 0.50f, HapticsBottom = 0.34f;

        private Button _sound, _haptics;
        private Action _onBack;
        private bool _done;

        protected override void Build()
        {
            Text heading = Ui.Label(Root, "Heading", HeadingText, Ui.HeadingSize, Ui.Bone);
            Ui.Anchor(heading.rectTransform, 0.1f, 0.76f, 0.9f, 0.88f);

            _sound = Ui.TextButton(Root, "Sound", "", () =>
            {
                FeedbackSettings.SoundOn = !FeedbackSettings.SoundOn;
                Refresh();
            });
            Ui.Anchor((RectTransform)_sound.transform, ButtonLeft, SoundBottom, ButtonRight, SoundBottom + Ui.TouchHeight);

            _haptics = Ui.TextButton(Root, "Haptics", "", () =>
            {
                FeedbackSettings.HapticsOn = !FeedbackSettings.HapticsOn;
                Refresh();
            });
            Ui.Anchor((RectTransform)_haptics.transform, ButtonLeft, HapticsBottom, ButtonRight, HapticsBottom + Ui.TouchHeight);

            Ui.PlaceBack(Ui.TextButton(Root, "Back", BackCaption, OnBack));
        }

        public void Show(Action onBack)
        {
            _onBack = onBack;
            _done   = false;
            Refresh();
            App.Present(this);
        }

        protected internal override void OnShown() => App.Backdrop.SetDim(BackdropDim, DimSeconds);

        private void Refresh()
        {
            Ui.SetCaption(_sound,   string.Format(SoundFormat,   FeedbackSettings.SoundOn   ? On : Off));
            Ui.SetCaption(_haptics, string.Format(HapticsFormat, FeedbackSettings.HapticsOn ? On : Off));
        }

        private void OnBack()
        {
            if (_done) return;
            _done = true;
            _onBack?.Invoke();
        }
    }
}
