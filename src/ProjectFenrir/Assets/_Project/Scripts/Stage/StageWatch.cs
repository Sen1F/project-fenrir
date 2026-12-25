using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Presentation;
using Fenrir.Run;
using Fenrir.Save;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fenrir.Stage
{
    /// <summary>
    /// For development builds: started with "-watchDuel" the game shows itself. From the title into the
    /// ravine and on to the enemy; there a <see cref="WatchedPlayer"/> loses once, tries again and wins,
    /// at the game's own speed. It then stays where a player would be left. Escape closes it at any time.
    /// The player's own save and settings are never opened.
    /// </summary>
    public sealed class StageWatch : MonoBehaviour
    {
        private const string Argument     = "-watchDuel";
        private const string FolderName   = "FenrirWatch";
        private const string KeyPrefix    = "watch.";
        private const float  TitleSeconds = 3f;
        private const float  LookSeconds  = 1.4f;     // at each stop on the way
        private const float  ReadSeconds  = 2.5f;     // over each question
        private const double Late = 0.95, Worst = 0.99;

        private readonly List<double> _frames = new();
        private readonly Dictionary<DuelEventType, int> _heard = new();
        private StageScreen _screen;
        private DuelEngine _engine;
        private WatchedPlayer _player;
        private int _fights;
        private float _played;      // of the fight's own time

        public static bool Asked => Debug.isDebugBuild && Array.IndexOf(Environment.GetCommandLineArgs(), Argument) >= 0;

        // Before anything has looked for the save.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void KeepApart()
        {
            if (!Asked) return;
            string folder = Path.Combine(Application.temporaryCachePath, FolderName);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            SaveManager.FolderOverride = folder;
            DevicePrefs.Prefix = KeyPrefix;
        }

        /// <param name="enter">What the title's way into the ravine does.</param>
        public static void Begin(StageScreen screen, Action enter)
        {
            var watch = new GameObject("Watch").AddComponent<StageWatch>();
            watch._screen = screen;
            Application.runInBackground = true;
            // The lesson slows a fight down until each thing is done.
            _ = new StageDuelFlowRecord { Tries = 0, LessonGiven = true };
            watch.StartCoroutine(watch.Run(enter));
        }

        private IEnumerator Run(Action enter)
        {
            yield return new WaitForSecondsRealtime(TitleSeconds);
            enter();
            while (_screen.Flow.Phase != StageDuelPhase.Choosing || !_screen.Flow.AnswersOpen) yield return null;
            yield return new WaitForSecondsRealtime(ReadSeconds);
            _screen.GoOn();
            while (_screen.Flow.Phase == StageDuelPhase.Walking)
            {
                yield return new WaitForSecondsRealtime(LookSeconds);
                _screen.GoOn();
                do yield return null; while (_screen.Flow.Phase == StageDuelPhase.Walking && _screen.Walker.Walking);
            }

            while (_screen.Flow.Phase != StageDuelPhase.Won)
            {
                if (_screen.Flow.Phase == StageDuelPhase.Lost && _screen.Flow.AnswersOpen)
                {
                    yield return new WaitForSecondsRealtime(ReadSeconds);
                    _screen.Flow.Again();
                }
                yield return null;
            }
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) { Application.Quit(); return; }

            DuelEngine engine = _screen.Fight?.Engine;
            if (engine != _engine)
            {
                Finish();
                if (engine != null) TakeOver(engine);
            }
            // Its hands move with the rules' own time, which stands still while a blow bites.
            if (_engine == null || _engine.Time <= 0f) return;
            _player.Advance(_engine.Time - _played);
            _played = _engine.Time;
            _frames.Add(Time.unscaledDeltaTime * 1000.0);
        }

        private void TakeOver(DuelEngine engine)
        {
            _engine = engine;
            _played = 0f;
            _frames.Clear();
            _heard.Clear();
            ((StageFight)_screen.Fight).HandsOff = true;
            _player = new WatchedPlayer(engine, loses: _fights++ == 0, Environment.TickCount);
            engine.OnEvent += Hear;
        }

        private void Hear(DuelEvent e) => _heard[e.Type] = _heard.TryGetValue(e.Type, out int n) ? n + 1 : 1;

        private void Finish()
        {
            if (_engine == null) return;
            _engine.OnEvent -= Hear;
            _player.Dispose();
            _frames.Sort();
            double At(double share) => _frames.Count == 0 ? 0 : _frames[Mathf.Min(_frames.Count - 1, (int)(_frames.Count * share))];
            var line = new StringBuilder($"[Watch] fight {_fights}: {_engine.Outcome} after {_engine.Time:F1} s of rules; ");
            line.Append($"{Screen.width}x{Screen.height}, {At(0.5):F1} ms a frame, {At(Late):F1} at 95%, {At(Worst):F1} at 99%;");
            foreach (KeyValuePair<DuelEventType, int> pair in _heard) line.Append($" {pair.Key} {pair.Value}");
            Debug.Log(line.ToString());
            _engine = null;
            _player = null;
        }

        private void OnApplicationQuit()
        {
            Finish();
            foreach (string key in OnboardingProgress.Keys) PlayerPrefs.DeleteKey(DevicePrefs.Key(key));
            StageDuelFlowRecord.Forget();
        }
    }
}
