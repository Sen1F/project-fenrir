namespace Fenrir.Presentation
{
    /// <summary>
    /// Plays haptics through HapticsPlugin.swift on an iOS device, and in a pad wherever one is played with.
    /// Call from the main thread: the UIKit generators behind it require it.
    /// </summary>
    public static class Haptics
    {
#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void Haptics_Prepare();

        // A C# int is Swift's Int32, not its Int.
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void Haptics_Play(int cue);
#endif

        /// <summary>Wakes the haptic hardware so the first tap of a fight is not late.</summary>
        public static void Prepare()
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (FeedbackSettings.HapticsOn) Haptics_Prepare();
#endif
        }

        public static void Play(HapticCue cue)
        {
            if (cue == HapticCue.None || !FeedbackSettings.HapticsOn) return;
            PadInUse.Feel(cue);
#if UNITY_IOS && !UNITY_EDITOR
            Haptics_Play((int)cue);
#endif
        }
    }
}
