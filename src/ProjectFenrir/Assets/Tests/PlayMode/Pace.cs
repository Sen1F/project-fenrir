using UnityEngine;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>
    /// How fast the game runs. Fast-forward fixes the game time that passes per frame and lets frames
    /// come as quickly as the machine can make them, so fights keep the small steps they are built for.
    /// </summary>
    internal static class Pace
    {
        private const float MenuStep = 0.1f;
        private const float DuelStep = 1f / 60f;

        /// <summary>Seconds of play so far. Keeps moving, at real speed, if the game stops its own clock.</summary>
        public static float Now   { get; private set; }
        public static float Delta { get; private set; }

        public static void Menus()    => Set(MenuStep);
        public static void Duel()     => Set(DuelStep);
        public static void RealTime() => Set(0f);

        private static void Set(float step)
        {
            Time.captureDeltaTime = step;
            // The game asks for 60; the limit would cap the fast-forward and hide what a frame costs.
            Application.targetFrameRate = -1;
        }

        /// <summary>Call once a frame.</summary>
        public static void Tick()
        {
            Delta = Mathf.Max(Time.deltaTime, Time.unscaledDeltaTime);
            Now += Delta;
        }

        public static void Restart() => Now = Delta = 0f;
    }
}
