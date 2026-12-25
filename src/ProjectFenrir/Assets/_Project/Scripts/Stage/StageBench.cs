#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Fenrir.Stage
{
    /// <summary>
    /// For development builds: "-stageBench file" walks to the enemy, stops the fight in the middle of its first
    /// string and draws that one picture over and over, each time with something left out, to tell what a frame is
    /// spent on. Runs without waiting for the display. Closes when it is done.
    /// </summary>
    public sealed class StageBench : MonoBehaviour
    {
        private const string Argument = "-stageBench";
        private const int    Settle = 20, Counted = 90, FullBloom = 6;
        private const float  IntoTheFight = 2.4f, Patience = 60f;
        private static readonly float[] Scales = { 1f, 0.83f, 0.75f, 0.67f, 0.5f };

        private StageScreen _screen;
        private string _file;
        private readonly FrameTiming[] _timing = new FrameTiming[1];

        public static string Asked
        {
            get
            {
                string[] words = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(words, Argument);
                return at >= 0 && at + 1 < words.Length ? words[at + 1] : null;
            }
        }

        public static void Begin(StageScreen screen, string file)
        {
            var bench = screen.gameObject.AddComponent<StageBench>();
            (bench._screen, bench._file) = (screen, file);
            File.WriteAllText(file, "");
            Application.runInBackground = true;
            bench.StartCoroutine(bench.Run());
        }

        private IEnumerator Run()
        {
            float began = Time.realtimeSinceStartup;
            yield return new WaitForSecondsRealtime(1f);
            while (!_screen.Walker.At.HasEnemy && Time.realtimeSinceStartup - began < Patience)
            {
                if (!_screen.Walker.Walking) _screen.GoOn();
                yield return null;
            }
            while ((_screen.Fight?.Engine == null || _screen.Fight.Engine.Time < IntoTheFight) && Time.realtimeSinceStartup - began < Patience) yield return null;

            QualitySettings.vSyncCount  = 0;
            Application.targetFrameRate = -1;
            UniversalRenderPipelineAsset pipeline = UniversalRenderPipeline.asset;
            Camera eyes = Camera.allCameras[0];
            foreach (Camera camera in Camera.allCameras) if (camera.GetComponent<StageCamera>() != null) eyes = camera;
            UniversalAdditionalCameraData data = eyes.GetUniversalAdditionalCameraData();
            float scale = pipeline.renderScale;
            int samples = pipeline.msaaSampleCount;
            Note($"{Screen.width}x{Screen.height}, scale {scale:F2}, {samples} samples, {SystemInfo.graphicsDeviceName}");

            yield return Measure("running, as shipped");
            _screen.Flow.Pause();
            yield return Measure("standing still, as shipped");
            foreach (float each in Scales) { pipeline.renderScale = each; yield return Measure($"scale {each:F2}"); }
            pipeline.renderScale = scale;
            foreach (int each in new[] { 1, 2 }) { pipeline.msaaSampleCount = each; yield return Measure($"{each} samples"); }
            pipeline.msaaSampleCount = samples;
            var stage = eyes.GetComponent<StageCamera>();
            if (stage != null)
            {
                stage.Bloom(fromQuarter: false, FullBloom);
                yield return Measure("bloom from half the size");
                stage.Bloom(StageQuality.Mac.BloomFromQuarter, StageQuality.Mac.BloomIterations);
            }
            data.renderPostProcessing = false;
            yield return Measure("no finish (bloom, grading)");
            data.renderPostProcessing = true;

            var kinds = new SortedDictionary<string, List<Renderer>>(StringComparer.Ordinal);
            foreach (Renderer part in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!part.enabled || part.sharedMaterial == null) continue;
                string kind = part.sharedMaterial.shader.name + (part is SkinnedMeshRenderer ? " (skinned)" : "");
                if (!kinds.TryGetValue(kind, out List<Renderer> parts)) kinds[kind] = parts = new List<Renderer>();
                parts.Add(part);
            }
            foreach (KeyValuePair<string, List<Renderer>> kind in kinds)
            {
                foreach (Renderer part in kind.Value) part.enabled = false;
                yield return Measure($"without {kind.Key} x{kind.Value.Count}");
                foreach (Renderer part in kind.Value) part.enabled = true;
            }
            eyes.enabled = false;
            yield return Measure("no 3D at all");
            Application.Quit();
        }

        private IEnumerator Measure(string what)
        {
            for (int i = 0; i < Settle; i++) yield return null;
            double frame = 0, gpu = 0, main = 0, render = 0;
            int timed = 0;
            for (int i = 0; i < Counted; i++)
            {
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                frame += Time.unscaledDeltaTime * 1000.0;
                if (FrameTimingManager.GetLatestTimings(1, _timing) == 0) continue;
                timed++;
                gpu    += _timing[0].gpuFrameTime;
                main   += _timing[0].cpuMainThreadFrameTime - _timing[0].cpuMainThreadPresentWaitTime;
                render += _timing[0].cpuRenderThreadFrameTime;
            }
            timed = Mathf.Max(1, timed);
            Note(string.Format(CultureInfo.InvariantCulture, "{0,6:F2} ms a frame  {1,6:F2} gpu  {2,6:F2} main  {3,6:F2} render   {4}",
                               frame / Counted, gpu / timed, main / timed, render / timed, what));
        }

        private void Note(string line) => File.AppendAllText(_file, line + "\n");
    }
}
#endif
