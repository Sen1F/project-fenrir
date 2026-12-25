using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Fenrir.Editor
{
    /// <summary>
    /// The builds tools/unity-verify.sh asks for, each a batch-mode entry point that sets the exit
    /// code itself. Also in the menu, for building from an open Editor.
    /// </summary>
    public static class PlayerBuilds
    {
        private const string OutputVariable      = "FENRIR_BUILD_OUT";
        private const string DevelopmentVariable = "FENRIR_DEVELOPMENT";
        private const string DefaultOutput       = "../../build";      // from the Unity project folder; git-ignored
        private const string BootstrapScene      = "Assets/_Project/Scenes/Bootstrap.unity";

        // The superseded 3D scenes stay in the project but never in a player.
        private static readonly string[] Scenes = { BootstrapScene };

        [MenuItem("Fenrir/Build/Mac app")]
        public static void BuildMac()
            => Run(() => Build(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX, "macos/Fenrir.app"));

        [MenuItem("Fenrir/Build/Xcode project for a device")]
        public static void BuildIosDevice() => Run(() => BuildIos(iOSSdkVersion.DeviceSDK, "ios-device"));

        [MenuItem("Fenrir/Build/Xcode project for the simulator")]
        public static void BuildIosSimulator() => Run(() => BuildIos(iOSSdkVersion.SimulatorSDK, "ios-simulator"));

        private static void BuildIos(iOSSdkVersion sdk, string folder)
        {
            iOSSdkVersion before = PlayerSettings.iOS.sdkVersion;
            using (PlayerConfiguration.SigningTeam())
            {
                try
                {
                    PlayerSettings.iOS.sdkVersion = sdk;
                    Build(BuildTargetGroup.iOS, BuildTarget.iOS, folder);
                }
                finally
                {
                    PlayerSettings.iOS.sdkVersion = before;
                }
            }
        }

        private static void Build(BuildTargetGroup group, BuildTarget target, string name)
        {
            if (!BuildPipeline.IsBuildTargetSupported(group, target))
                throw new InvalidOperationException($"{target} support is not installed for this Unity version. Add it in the Unity Hub.");

            PlayerConfiguration.Apply();

            string output = Path.Combine(OutputFolder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes           = Scenes,
                locationPathName = output,
                targetGroup      = group,
                target           = target,
                options          = Development ? BuildOptions.Development : BuildOptions.None,
            });

            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"The {target} build {summary.result.ToString().ToLowerInvariant()} with {summary.totalErrors} errors.");
            Debug.Log($"[Build] {target} built at {output} in {summary.totalTime.TotalSeconds:F0} s, {summary.totalWarnings} warnings.");
        }

        private static string OutputFolder
        {
            get
            {
                string folder = Environment.GetEnvironmentVariable(OutputVariable);
                return string.IsNullOrEmpty(folder) ? Path.GetFullPath(DefaultOutput) : folder;
            }
        }

        private static bool Development => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(DevelopmentVariable));

        /// <summary>In batch mode an exception from -executeMethod is easy to lose; this makes it the exit code.</summary>
        internal static void Run(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex) when (Application.isBatchMode)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
                return;
            }
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
    }
}
