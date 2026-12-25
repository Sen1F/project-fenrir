using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Fenrir.Stage;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>
    /// Walks the 3D place and plays the written exchange in it, one fixed frame at a time, taking
    /// pictures as it goes. Pictures and a short report go to stage/ in the verify folder. Any error
    /// in the console fails it.
    /// </summary>
    public sealed class StageTests
    {
        private const string OutputVariable = "FENRIR_VERIFY_OUT";
        private const string PlaceId        = "char_ravine";
        private const float  Frame          = 1f / 60f;
        private const float  WalkLimit      = 20f;
        private const float  DemoLimit      = 90f;
        private const int    TimeoutMs      = 15 * 60 * 1000;
        private const int    TimedFrames    = 240;
        private static readonly Color Accent = new Color(1f, 0.45f, 0.12f);

        // Moments of the exchange worth a picture: seconds after the beat of that name.
        private static readonly (string beat, float after)[] Moments =
        {
            ("it steps in", 0.5f),
            ("left begins", 0.55f), ("step right", 0.16f), ("left misses", 0.03f),
            ("right begins", 0.45f), ("right on the guard", 0.05f),
            ("overhead begins", 0.70f), ("overhead parried", 0.05f), ("overhead parried", 0.22f), ("cut on its guard", 0.06f),
            ("thrust begins", 0.55f), ("thrust misses", 0.02f),
            ("low begins", 0.62f), ("low misses", 0.02f), ("right goes over", 0.02f),
            ("left lands", 0.05f), ("it taunts", 0.8f),
            ("heavy begins", 1.05f), ("heavy misses", 0.02f),
            ("left parried", 0.05f), ("right parried", 0.12f), ("its guard breaks", 0.10f), ("its guard breaks", 0.6f),
            ("cut right", 0.05f), ("cut left", 0.05f), ("cut up", 0.06f), ("heavy cut down", 0.07f),
            ("finisher", 0.05f), ("finisher", 0.6f), ("it falls", 0.1f), ("it falls", 1.2f), ("it falls", 2.6f), ("over", 0.0f),
        };

        private string _folder;
        private readonly StringBuilder _report = new();
        private readonly List<string> _errors = new();
        private PlaceView _view;
        private RenderTexture _target;
        private Texture2D _copy;
        private int _taken;

        [SetUp]
        public void SetUp()
        {
            string root = Environment.GetEnvironmentVariable(OutputVariable);
            if (string.IsNullOrEmpty(root)) root = Path.Combine(Application.temporaryCachePath, "verify");
            _folder = Path.Combine(root, "stage");
            Directory.CreateDirectory(_folder);
            _errors.Clear();
            Application.logMessageReceived += Listen;
            Application.runInBackground = true;
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;   // a photo must not catch a stand-in shader
#endif
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= Listen;
            if (_view != null) Object.Destroy(_view.gameObject);
            if (_target != null) Object.Destroy(_target);
            if (_copy != null) Object.Destroy(_copy);
        }

        private void Listen(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _errors.Add(message);
        }

        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator The_place_can_be_walked_and_the_duel_seen([Values("phone", "mac")] string level)
        {
            bool phone = level == "phone";
            Build(phone ? StageQuality.Phone : StageQuality.Mac, phone ? 2436 : 2560, phone ? 1125 : 1600, level);
            yield return null;

            foreach (string id in new[] { "mouth", "split", "ledge", "hollow", "threshold", "duel" })
            {
                _view.Walker.Stand(id);
                Settle(1.2f);
                Shoot($"{level}_point_{id}");
                yield return null;
            }

            _view.Walker.Stand("mouth");
            foreach (string id in new[] { "split", "ledge", "threshold", "duel" })
            {
                PlaceWalker.Way way = null;
                foreach (PlaceWalker.Way option in _view.Walker.Ways) if (option.To.Id == id) way = option;
                Assert.IsNotNull(way, $"there should be a way to {id}");
                Assert.IsTrue(_view.Walker.Go(way));
                float walked = 0f;
                bool pictured = false;
                while (_view.Walker.Walking && walked < WalkLimit)
                {
                    _view.Advance(Frame);
                    walked += Frame;
                    if (pictured || walked < 2f || level != "phone") continue;
                    pictured = true;
                    Shoot($"{level}_walk_to_{id}");
                }
                Assert.AreEqual(id, _view.Walker.At.Id);
                Assert.IsFalse(_view.Walker.Walking, $"the walk to {id} should end");
                Note($"{level}: walked to {id} in {walked:F1} s");
                yield return null;
            }

            yield return PlayDemo(level);
            CollectionAssert.IsEmpty(_errors);
        }

        private IEnumerator PlayDemo(string level)
        {
            _view.Duel.Begin();
            Settle(0.7f);
            DemoDuel demo = DemoDuel.Written();
            var due = new List<(float at, string label)>();
            foreach ((string beat, float after) in Moments)
                foreach (DemoDuel.Beat written in demo.Beats)
                    if (written.Label == beat) { due.Add((written.At + after, $"{beat} {after:F2}")); break; }
            due.Sort((a, b) => a.at.CompareTo(b.at));

            float real = 0f;
            int next = 0;
            while ((!demo.Done || next < due.Count) && real < DemoLimit)
            {
                float played = _view.Advance(Frame);
                demo.Tick(_view.Duel, played);
                real += Frame;
                while (next < due.Count && demo.Clock >= due[next].at)
                {
                    Shoot($"{level}_{next:00}_{due[next].label}");
                    next++;
                    yield return null;
                }
            }
            Assert.IsTrue(demo.Done, "the exchange should finish");
            Note($"{level}: exchange {demo.Clock:F1} s of fight in {real:F1} s, hit-stop {real - demo.Clock:F2} s");
        }

        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator Frames_are_timed([Values("phone", "mac")] string level)
        {
            bool phone = level == "phone";
            Build(phone ? StageQuality.Phone : StageQuality.Mac, phone ? 2436 : 2560, phone ? 1125 : 1600, level);
            _view.Walker.Stand("duel");
            _view.Duel.Begin();
            DemoDuel demo = DemoDuel.Written();
            yield return null;

            var script = new List<double>();
            var whole  = new List<double>();
            var clock  = new System.Diagnostics.Stopwatch();
            for (int i = 0; i < TimedFrames; i++)
            {
                clock.Restart();
                demo.Tick(_view.Duel, _view.Advance(Frame));
                script.Add(clock.Elapsed.TotalMilliseconds);
                _view.Eyes.Camera.Render();
                // Reading one pixel back waits for the graphics card, so this is the whole cost of a frame.
                RenderTexture.active = _target;
                _copy.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                whole.Add(clock.Elapsed.TotalMilliseconds);
                RenderTexture.active = null;
                if (i % 30 == 0) yield return null;
            }
            Note($"{level}: {_target.width}x{_target.height}, game code {Middle(script):F2} ms, code + drawing + waiting for the card {Middle(whole):F2} ms median, {Slowest(whole):F2} ms at the 95th percentile (in the Editor)");
            CollectionAssert.IsEmpty(_errors);
        }

        // ── Tools ─────────────────────────────────────────────────────────────

        private void Build(StageQuality quality, int width, int height, string level)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            _view = PlaceView.Create(null, PlaceId, quality, Accent);
            Note($"{level}: built in {clock.ElapsedMilliseconds} ms, {_view.Scene.Triangles} triangles of scenery, {(_view.Duel.Enemy.UsesModel ? "the model" : "the stand-in")} for the enemy");
            _target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _target.Create();
            _copy = new Texture2D(width, height, TextureFormat.RGB24, false);
            _view.Eyes.Camera.targetTexture = _target;
        }

        private void Settle(float seconds)
        {
            for (float t = 0f; t < seconds; t += Frame) _view.Advance(Frame);
        }

        private void Shoot(string name)
        {
            _view.Eyes.Camera.Render();
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = _target;
            _copy.ReadPixels(new Rect(0f, 0f, _target.width, _target.height), 0, 0);
            _copy.Apply();
            RenderTexture.active = before;
            File.WriteAllBytes(Path.Combine(_folder, $"{name.Replace(' ', '_')}.png"), _copy.EncodeToPNG());
            _taken++;
        }

        private static double Middle(List<double> values)  { var v = new List<double>(values); v.Sort(); return v[v.Count / 2]; }
        private static double Slowest(List<double> values) { var v = new List<double>(values); v.Sort(); return v[(int)(v.Count * 0.95)]; }

        private void Note(string line)
        {
            Debug.Log("[Stage] " + line);
            File.AppendAllText(Path.Combine(_folder, "report.txt"), line + "\n");
        }
    }
}
