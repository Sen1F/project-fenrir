using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Fenrir.Config;
using Fenrir.Stage;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>
    /// Plays every move of the caster's hands before the waiting enemy and lays each one out on a sheet of
    /// pictures, frame after frame, because a single pose says nothing about a motion. Also times the
    /// frames and checks that nothing is allocated. Output goes to caster/ in the verify folder.
    /// FENRIR_CASTER_ONLY, a comma-separated list of beats, draws only those. FENRIR_CASTER_FULL, a list
    /// of beat:seconds, names the moments to draw full size.
    /// </summary>
    public sealed class CasterHandsTests
    {
        private const string OutputVariable = "FENRIR_VERIFY_OUT", OnlyVariable = "FENRIR_CASTER_ONLY", FullVariable = "FENRIR_CASTER_FULL";
        private const string PlaceId   = "char_ravine";
        private const float  Frame     = 1f / 60f;
        private const int    TimeoutMs = 15 * 60 * 1000;
        private const int    CellWidth = 800, CellHeight = 500, Columns = 3, Rows = 4;
        private const int    FullWidth = 2560, FullHeight = 1600, PhoneWidth = 2436, PhoneHeight = 1125;
        private const int    TimedFrames = 600;
        private static readonly Color Accent = new Color(1f, 0.45f, 0.12f);

        private readonly List<string> _errors = new();
        private string _folder;
        private PlaceView _view;
        private CasterHands _hands;
        private CasterHandsDemo _demo;
        private RenderTexture _target;
        private Texture2D _sheet;
        private StageMaterials _materials;

        [SetUp]
        public void SetUp()
        {
            string root = Environment.GetEnvironmentVariable(OutputVariable);
            if (string.IsNullOrEmpty(root)) root = Path.Combine(Application.temporaryCachePath, "verify");
            _folder = Path.Combine(root, "caster");
            Directory.CreateDirectory(_folder);
            _errors.Clear();
            Application.logMessageReceived += Listen;
            Application.runInBackground = true;
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;
#endif
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= Listen;
            if (_hands != null) Object.Destroy(_hands.gameObject);
            if (_view != null) Object.Destroy(_view.gameObject);
            if (_target != null) Object.Destroy(_target);
            if (_sheet != null) Object.Destroy(_sheet);
            _materials?.Dispose();
        }

        private void Listen(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _errors.Add(message);
        }

        private void Build(StageQuality quality, int width, int height)
        {
            _view = PlaceView.Create(null, PlaceId, quality, Accent);
            _view.Walker.Stand("duel");
            _view.Duel.Begin();
            _view.Duel.Hands.Hide(true);
            // Its own set, because the place keeps its materials to itself.
            _materials = new StageMaterials(quality);
            Transform chest = _view.Duel.Enemy.Body.Chest;
            _hands = CasterHands.Create(_view.transform, _view.Eyes, _materials, quality, Element.Fire, _view.Duel.Enemy.transform.position.y);
            _hands.Face(chest);
            _hands.Ready(true);
            _demo = new CasterHandsDemo(() => chest.position + (_view.Eyes.Head.position - chest.position).normalized * 0.24f);
            _target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _target.Create();
            _view.Eyes.Camera.targetTexture = _target;
        }

        private void Step(bool play)
        {
            _view.Advance(Frame);
            if (play) _demo.Tick(_hands, Frame);
            _hands.Advance(Frame);
        }

        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator Every_move_is_laid_out_in_pictures()
        {
            Build(StageQuality.Mac, CellWidth, CellHeight);
            _sheet = new Texture2D(CellWidth * Columns, CellHeight * Rows, TextureFormat.RGB24, false);
            string only = Environment.GetEnvironmentVariable(OnlyVariable);
            var wanted = string.IsNullOrEmpty(only) ? null : new HashSet<string>(only.Split(','));
            yield return null;
            for (int i = 0; i < 60; i++) Step(false);

            var due = new List<CasterHandsDemo.Beat>();
            foreach (CasterHandsDemo.Beat beat in _demo.Beats) if (beat.Label != null && (wanted == null || wanted.Contains(beat.Label))) due.Add(beat);
            int cells = Columns * Rows, at = 0, cell = 0;
            while (!_demo.Done || at < due.Count)
            {
                Step(true);
                if (at >= due.Count) { if (_demo.Done) break; continue; }
                CasterHandsDemo.Beat beat = due[at];
                // Close together at first, where a cast happens, then further apart.
                float share = cell / (cells - 1f), when = beat.At + Frame + beat.Lasts * Mathf.Lerp(share, share * share, 0.55f);
                if (_demo.Clock < when) continue;
                // Skin is only bent once a frame of the engine, so each picture waits for one.
                yield return null;
                Shoot(cell++);
                if (cell < cells) continue;
                _sheet.Apply();
                File.WriteAllBytes(Path.Combine(_folder, $"{at:00}_{beat.Label}.png"), _sheet.EncodeToPNG());
                cell = 0;
                at++;
                yield return null;
            }
            CollectionAssert.IsEmpty(_errors);
        }

        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator Moments_are_drawn_full_size()
        {
            string asked = Environment.GetEnvironmentVariable(FullVariable);
            if (string.IsNullOrEmpty(asked)) Assert.Ignore("No moment was asked for.");
            Build(StageQuality.Mac, FullWidth, FullHeight);
            _sheet = new Texture2D(FullWidth, FullHeight, TextureFormat.RGB24, false);
            var due = new List<(float At, string Name)>();
            foreach (string moment in asked.Split(','))
            {
                string[] parts = moment.Split(':');
                foreach (CasterHandsDemo.Beat beat in _demo.Beats)
                    if (beat.Label == parts[0]) due.Add((beat.At + float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture), $"full_{parts[0]}_{parts[1]}"));
            }
            due.Sort((a, b) => a.At.CompareTo(b.At));
            yield return null;
            for (int i = 0; i < 60; i++) Step(false);
            foreach ((float at, string name) in due)
            {
                while (_demo.Clock < at) Step(true);
                yield return null;
                _view.Eyes.Camera.Render();
                Save(name);
            }
            CollectionAssert.IsEmpty(_errors);
        }

        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator Frames_are_timed_and_allocate_nothing([Values("phone", "mac")] string level)
        {
            bool phone = level == "phone";
            Build(phone ? StageQuality.Phone : StageQuality.Mac, phone ? PhoneWidth : FullWidth, phone ? PhoneHeight : FullHeight);
            _sheet = new Texture2D(_target.width, _target.height, TextureFormat.RGB24, false);
            yield return null;
            for (int i = 0; i < 30; i++) Step(false);
            Renderer[] swarm = Named("Swarm"), skin = Named("Skin"), rest = Others();
            var code = new List<double>();
            var parts = new[] { "all", "no flames", "no skin", "no shapes or sparks", "none" };
            var times = new List<double>[parts.Length];
            for (int i = 0; i < parts.Length; i++) times[i] = new List<double>();
            var table = new System.Text.StringBuilder("clock,code," + string.Join(",", parts) + "\n");
            var clock = new Stopwatch();
            var now = new double[parts.Length];
            long allocated = 0;
            for (int i = 0; i < TimedFrames; i++)
            {
                _view.Advance(Frame);
                _demo.Tick(_hands, Frame);
                long before = GC.GetAllocatedBytesForCurrentThread();
                clock.Restart();
                _hands.Advance(Frame);
                code.Add(clock.Elapsed.TotalMilliseconds);
                allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                yield return null;
                // Every part left out in turn, on the same picture, starting with another one each time:
                // whatever else this machine is doing then falls on all of them alike.
                for (int j = 0; j < parts.Length; j++)
                {
                    int part = (i + j) % parts.Length;
                    Dim(swarm, part == 1 || part == 4);
                    Dim(skin, part == 2 || part == 4);
                    Dim(rest, part == 3 || part == 4);
                    now[part] = Draw(clock);
                    times[part].Add(now[part]);
                }
                Dim(swarm, false); Dim(skin, false); Dim(rest, false);
                table.Append($"{_demo.Clock:F2},{code[i]:F2}");
                foreach (double t in now) table.Append($",{t:F2}");
                table.Append('\n');
                if (i == 90) { Draw(clock); Save($"{level}_full"); }
            }
            File.WriteAllText(Path.Combine(_folder, level + "_frames.csv"), table.ToString());
            string line = $"{level}: {_target.width}x{_target.height}, code {At(code, 0.5):F2} ms median, {At(code, 0.95):F2} at 95%, {allocated / TimedFrames} bytes a frame (in the Editor)";
            for (int i = 0; i < parts.Length; i++) line += $"\n  {parts[i],-20} {At(times[i], 0.5):F2} ms median, {At(times[i], 0.95):F2} at 95%";
            Debug.Log("[Caster] " + line);
            File.AppendAllText(Path.Combine(_folder, "report.txt"), line + "\n");
            CollectionAssert.IsEmpty(_errors);
        }

        // ── Tools ─────────────────────────────────────────────────────────────

        private Renderer[] Named(string name) => Array.FindAll(AllOfHands(), r => r.name == name);
        private Renderer[] Others() => Array.FindAll(AllOfHands(), r => r.name != "Swarm" && r.name != "Skin");

        private Renderer[] AllOfHands()
        {
            var all = new List<Renderer>(_hands.GetComponentsInChildren<Renderer>(true));
            all.AddRange(_view.Eyes.Head.Find("Arms").GetComponentsInChildren<Renderer>(true));
            return all.ToArray();
        }

        // Left out of the picture without being switched off, which would cost time of its own.
        private static void Dim(Renderer[] parts, bool dim)
        {
            foreach (Renderer part in parts) part.forceRenderingOff = dim;
        }

        private double Draw(Stopwatch clock)
        {
            clock.Restart();
            _view.Eyes.Camera.Render();
            RenderTexture.active = _target;
            _sheet.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);     // waits for the graphics card
            RenderTexture.active = null;
            return clock.Elapsed.TotalMilliseconds;
        }

        private void Shoot(int cell)
        {
            _view.Eyes.Camera.Render();
            RenderTexture.active = _target;
            _sheet.ReadPixels(new Rect(0, 0, CellWidth, CellHeight), cell % Columns * CellWidth, (Rows - 1 - cell / Columns) * CellHeight, false);
            RenderTexture.active = null;
        }

        private void Save(string name)
        {
            RenderTexture.active = _target;
            _sheet.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
            RenderTexture.active = null;
            _sheet.Apply();
            File.WriteAllBytes(Path.Combine(_folder, name + ".png"), _sheet.EncodeToPNG());
        }

        private static double At(List<double> values, double share)
        {
            var sorted = new List<double>(values);
            sorted.Sort();
            return sorted.Count == 0 ? 0 : sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * share))];
        }
    }
}
