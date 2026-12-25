using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Fenrir.Tests.PlayMode
{
    /// <summary>
    /// Watches the console and writes what happened to the output folder as it happens, so a run
    /// that hangs or crashes still leaves its story behind.
    /// </summary>
    internal sealed class Report
    {
        // Set by tools/unity-verify.sh. Without it, the same git-ignored folder is used.
        private const string FolderVariable = "FENRIR_VERIFY_OUT";
        private const string DefaultFolder  = "../../../build/verify";
        private const string ArtFolder      = "Assets/_Project/Resources/Art/";
        private const string LogFile        = "playthrough.txt";
        private const float  BytesPerMegabyte = 1024f * 1024f;

        // The Editor's own complaints about its account and services, nothing to do with the game.
        private static readonly string[] EditorNoise = { "[Licensing", "[Package Manager", "[Collab", "Curl error", "[usbmuxd]" };

        private readonly object _gate = new();
        private readonly List<string> _errors = new();
        private readonly HashSet<string> _warnings = new();
        private readonly string _logPath;
        private readonly List<string> _frameLines = new();

        public string Folder { get; }
        public float PeakArtMegabytes     { get; private set; }
        public float PeakTextureMegabytes { get; private set; }

        public Report()
        {
            string folder = Environment.GetEnvironmentVariable(FolderVariable);
            Folder = string.IsNullOrEmpty(folder)
                ? Path.GetFullPath(Path.Combine(Application.dataPath, DefaultFolder))
                : folder;
            Directory.CreateDirectory(Folder);
            _logPath = Path.Combine(Folder, LogFile);
        }

        // ── Console ───────────────────────────────────────────────────────────

        // The threaded callback also delivers what is logged off the main thread, where saves are written.
        public void Listen()     => Application.logMessageReceivedThreaded += OnLog;
        public void StopListening() => Application.logMessageReceivedThreaded -= OnLog;

        private void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Log) return;
            lock (_gate)
            {
                if (type == LogType.Warning) _warnings.Add(FirstLine(message));
                else if (!EditorNoise.Any(noise => message.StartsWith(noise, StringComparison.Ordinal)))
                    _errors.Add($"{type}: {message}\n{stack}");
            }
        }

        /// <summary>The first error logged so far, or null.</summary>
        public string FirstError
        {
            get { lock (_gate) return _errors.Count > 0 ? _errors[0] : null; }
        }

        private static string FirstLine(string text)
        {
            int end = text.IndexOf('\n');
            return end < 0 ? text : text.Substring(0, end);
        }

        // ── Story ─────────────────────────────────────────────────────────────

        public void Begin(string title) => File.AppendAllText(_logPath, $"\n== {title}\n");

        public void Say(string line)
            => File.AppendAllText(_logPath, string.Format(CultureInfo.InvariantCulture, "{0,7:F1}s  {1}\n", Pace.Now, line));

        // ── Frames ────────────────────────────────────────────────────────────

        public void Frames(string fight, List<float> seconds)
        {
            if (seconds.Count == 0) return;
            seconds.Sort();
            float mean = seconds.Average() * 1000f;
            float p95  = seconds[(int)((seconds.Count - 1) * 0.95f)] * 1000f;
            float worst = seconds[seconds.Count - 1] * 1000f;
            string line = string.Format(CultureInfo.InvariantCulture, "{0}: {1} frames, mean {2:F1} ms, 95th {3:F1} ms, worst {4:F1} ms",
                                        fight, seconds.Count, mean, p95, worst);
            _frameLines.Add(line);
            Say("frames  " + line);
        }

        // ── Textures ──────────────────────────────────────────────────────────

        /// <summary>
        /// Adds up the game's own images that are loaded now, at the size the GPU holds them in this
        /// build target's format. The engine's total is kept too, but in the Editor it includes the Editor.
        /// </summary>
        public void MeasureTextures()
        {
            float art = 0f;
#if UNITY_EDITOR
            foreach (Texture2D texture in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                if (!AssetDatabase.GetAssetPath(texture).StartsWith(ArtFolder, StringComparison.Ordinal)) continue;
                art += GraphicsFormatUtility.ComputeMipmapSize(texture.width, texture.height, texture.graphicsFormat);
            }
#endif
            PeakArtMegabytes     = Mathf.Max(PeakArtMegabytes, art / BytesPerMegabyte);
            PeakTextureMegabytes = Mathf.Max(PeakTextureMegabytes, Texture.currentTextureMemory / BytesPerMegabyte);
        }

        // ── End ───────────────────────────────────────────────────────────────

        public void Finish(string outcome, Eye eye)
        {
            var text = new StringBuilder();
            text.AppendLine();
            text.AppendLine($"RESULT  {outcome}");
            text.AppendLine($"  screenshots: {eye.Taken} ({eye.Blank} with nothing on them)");
            text.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "  peak texture memory: {0:F0} MB of game art, {1:F0} MB in all including the Editor's own",
                PeakArtMegabytes, PeakTextureMegabytes));
            text.AppendLine("  frame times (this Mac, in the Editor; not a phone):");
            foreach (string line in _frameLines) text.AppendLine("    " + line);
            lock (_gate)
            {
                text.AppendLine($"  warnings logged: {_warnings.Count}");
                foreach (string warning in _warnings) text.AppendLine("    " + warning);
            }
            File.AppendAllText(_logPath, text.ToString());
        }
    }
}
