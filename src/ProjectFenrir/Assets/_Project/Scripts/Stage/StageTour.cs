using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// For development builds: started with "-stageTour folder" the game walks its own 3D place, plays
    /// the exchange, takes pictures, times every frame and closes. It shows what a finished build does,
    /// which the Editor cannot: shaders left out, the display's own shape, the true frame rate.
    /// </summary>
    public sealed class StageTour : MonoBehaviour
    {
        private const string Argument      = "-stageTour";
        private const string ReportName    = "tour.txt";
        private const float  LookSeconds   = 2.5f;
        private const float  PictureEvery  = 1.3f;
        private const float  LongestDuel   = 60f;
        private const float  SettleSeconds = 1f;      // building the place is not part of any frame's cost
        private const double Late = 0.95, Worst = 0.99;

        private readonly List<double> _frames = new();
        private StageScreen _screen;
        private string _folder;
        private bool _timing;
        private int _skip;

        /// <summary>The folder asked for on the command line, or null.</summary>
        public static string Asked
        {
            get
            {
                string[] words = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(words, Argument);
                return at >= 0 && at + 1 < words.Length ? words[at + 1] : null;
            }
        }

        public static void Begin(StageScreen screen, string folder)
        {
            var tour = screen.gameObject.AddComponent<StageTour>();
            tour._screen = screen;
            tour._folder = folder;
            Directory.CreateDirectory(folder);
            Application.runInBackground = true;
            tour.StartCoroutine(tour.Run());
        }

        private void Update()
        {
            // A picture stalls the frame it is taken in and the next one.
            if (_skip > 0) { _skip--; return; }
            if (_timing) _frames.Add(Time.unscaledDeltaTime * 1000.0);
        }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(SettleSeconds);
            _timing = true;
            int picture = 0;
            void Shoot(string label)
            {
                _skip = 3;
                ScreenCapture.CaptureScreenshot(Path.Combine(_folder, $"tour_{picture++:00}_{label}.png"));
            }

            while (!_screen.Walker.At.HasEnemy)
            {
                yield return new WaitForSecondsRealtime(LookSeconds);
                Shoot(_screen.Walker.At.Id);
                yield return new WaitForSecondsRealtime(0.2f);
                _screen.GoOn();
                while (_screen.Walker.Walking) yield return null;
            }
            Report("walk");

            float started = Time.unscaledTime;
            while (!_screen.Finished && Time.unscaledTime - started < LongestDuel)
            {
                yield return new WaitForSecondsRealtime(PictureEvery);
                Shoot("duel");
            }
            Report("duel");
            yield return new WaitForSecondsRealtime(SettleSeconds);
            Application.Quit();
        }

        private void Report(string part)
        {
            _frames.Sort();
            double At(double share) => _frames.Count == 0 ? 0 : _frames[Mathf.Min(_frames.Count - 1, (int)(_frames.Count * share))];
            File.AppendAllText(Path.Combine(_folder, ReportName), string.Format(CultureInfo.InvariantCulture,
                "{0}: {1}x{2} on {3}, {4} frames, {5:F2} ms median, {6:F2} ms at 95%, {7:F2} ms at 99%\n",
                part, Screen.width, Screen.height, SystemInfo.graphicsDeviceName, _frames.Count, At(0.5), At(Late), At(Worst)));
            _frames.Clear();
        }
    }
}
