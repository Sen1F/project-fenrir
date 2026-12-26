using System;
using Fenrir.Stage;
using UnityEngine;
using UnityEngine.UI;

namespace Fenrir.Presentation
{
    /// <summary>
    /// Sound, haptics on a phone or the full screen on a computer, and how much blows move the view. Each button shows its state and
    /// flips it.
    /// </summary>
    public sealed class SettingsScreen : SliceScreen
    {
        private const string HeadingText   = "Settings";
        private const string SoundFormat   = "Sound  ·  {0}";
        private const string HapticsFormat = "Haptics  ·  {0}";
        private const string ScreenFormat  = "Full screen  ·  {0}";
        private const string ViewFormat    = "View moves with blows  ·  {0}";
        private const string On = "on", Off = "off";
        private const string BackCaption   = "Back";

        private const float BackdropDim = 0.6f;
        private const float DimSeconds  = 0.8f;
        private const float ButtonLeft = 0.34f, ButtonRight = 0.66f;
        private const float SoundBottom = 0.56f, HapticsBottom = 0.40f, ViewBottom = 0.24f;

        // The window a computer gets when it leaves the full screen, as a share of the display.
        private const float WindowShare = 0.8f;

        private static bool OnComputer => !Application.isMobilePlatform;

        private Button _sound, _haptics, _view;
        private readonly StageDuelFlowFocus _focus = new(padOnly: true);
        private bool _fullScreen;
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
                if (OnComputer) SwitchScreen();
                else FeedbackSettings.HapticsOn = !FeedbackSettings.HapticsOn;
                Refresh();
            });
            Ui.Anchor((RectTransform)_haptics.transform, ButtonLeft, HapticsBottom, ButtonRight, HapticsBottom + Ui.TouchHeight);

            _view = Ui.TextButton(Root, "View", "", () =>
            {
                ComfortSettings.ViewMoves = !ComfortSettings.ViewMoves;
                Refresh();
            });
            Ui.Anchor((RectTransform)_view.transform, ButtonLeft, ViewBottom, ButtonRight, ViewBottom + Ui.TouchHeight);

            Button back = Ui.TextButton(Root, "Back", BackCaption, OnBack);
            Ui.PlaceBack(back);
            foreach (Button button in new[] { _sound, _haptics, _view, back }) _focus.Add(button);
        }

        public void Show(Action onBack)
        {
            _onBack = onBack;
            _done   = false;
            _fullScreen = Screen.fullScreen;
            Refresh();
            App.Present(this);
        }

        protected internal override void OnShown() => App.Backdrop.SetDim(BackdropDim, DimSeconds);

        private void Refresh()
        {
            Ui.SetCaption(_sound,   string.Format(SoundFormat,   FeedbackSettings.SoundOn   ? On : Off));
            Ui.SetCaption(_view,    string.Format(ViewFormat,    ComfortSettings.ViewMoves  ? On : Off));
            Ui.SetCaption(_haptics, OnComputer ? string.Format(ScreenFormat, _fullScreen ? On : Off)
                                               : string.Format(HapticsFormat, FeedbackSettings.HapticsOn ? On : Off));
        }

        // The change only takes hold at the end of the frame, so what was asked for is remembered.
        private void SwitchScreen()
        {
            _fullScreen = !_fullScreen;
            Resolution display = Screen.currentResolution;
            float share = _fullScreen ? 1f : WindowShare;
            Screen.SetResolution(Mathf.RoundToInt(display.width * share), Mathf.RoundToInt(display.height * share),
                                 _fullScreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        private void Update()
        {
            _focus.Read();
            if (PadInUse.GoesBack) OnBack();
        }

        private void OnBack()
        {
            if (_done) return;
            _done = true;
            _onBack?.Invoke();
        }
    }
}
