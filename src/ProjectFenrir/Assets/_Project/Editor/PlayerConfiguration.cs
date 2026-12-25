using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Fenrir.Editor
{
    /// <summary>
    /// Everything a player build is set to, in one place. Applied before every build, so what is in
    /// the project settings by accident cannot reach a player. The result is kept in the repository,
    /// except the signing team, which is read from the environment and taken out again.
    /// </summary>
    public static class PlayerConfiguration
    {
        public const string TeamVariable = "FENRIR_APPLE_TEAM_ID";

        private const string ProductName   = "Fenrir";
        private const string BundleId      = "com.fenrir.projectfenrir";
        private const string IosVersion    = "16.0";
        private const string IconPath      = "Assets/_Project/Branding/icon.png";
        private const string LaunchPath    = "Assets/_Project/Branding/launch.png";
        private const string SettingsAsset = "ProjectSettings/ProjectSettings.asset";
        private const int    Arm64         = 1;      // PlayerSettings.SetArchitecture takes a bare number
        private const int    BrandingSize  = 2048;
        private const float  LaunchFill    = 100f;   // percent of the screen

        // A Mac fills the display it is on. This is the window it shrinks to when asked for one.
        private const int WindowWidth  = 1600;
        private const int WindowHeight = 900;

        // The same near-black as the game's own background, so the launch screen has no edge.
        private static readonly Color Ink = new Color(0.030f, 0.025f, 0.030f, 1f);

        private static readonly IconKind[] IosIcons =
            { IconKind.Application, IconKind.Settings, IconKind.Notification, IconKind.Spotlight, IconKind.Store };

        public static void Apply()
        {
            PlayerSettings.productName = ProductName;
            PlayerSettings.SplashScreen.backgroundColor = Ink;

            ApplyLandscape();
            ApplyMac();
            ApplyIos();
            ApplyBranding();
            AssetDatabase.SaveAssets();
        }

        private static void ApplyLandscape()
        {
            PlayerSettings.defaultInterfaceOrientation           = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft      = true;
            PlayerSettings.allowedAutorotateToLandscapeRight     = true;
            PlayerSettings.allowedAutorotateToPortrait           = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        }

        private static void ApplyMac()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, BundleId);
            // The Mac build is for trying the game quickly, and only Mono is installed for it.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.fullScreenMode      = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.allowFullscreenSwitch     = true;
            PlayerSettings.defaultScreenWidth  = WindowWidth;
            PlayerSettings.defaultScreenHeight = WindowHeight;
            PlayerSettings.resizableWindow     = true;
        }

        private static void ApplyIos()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetArchitecture(NamedBuildTarget.iOS, Arm64);
            PlayerSettings.iOS.targetOSVersionString        = IosVersion;
            PlayerSettings.iOS.simulatorSdkArchitecture     = AppleMobileArchitectureSimulator.ARM64;
            PlayerSettings.iOS.appleEnableAutomaticSigning  = true;
        }

        // ── Icon and launch screen ────────────────────────────────────────────

        private static void ApplyBranding()
        {
            Texture2D icon   = LoadBranding(IconPath);
            Texture2D launch = LoadBranding(LaunchPath);

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            foreach (IconKind kind in IosIcons)
            {
                int sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.iOS, kind).Length;
                if (sizes == 0) continue;    // the iOS module is not installed
                var icons = new Texture2D[sizes];
                Array.Fill(icons, icon);
                PlayerSettings.SetIcons(NamedBuildTarget.iOS, icons, kind);
            }

            PlayerSettings.iOS.SetiPhoneLaunchScreenType(iOSLaunchScreenType.ImageAndBackgroundRelative);
            PlayerSettings.iOS.SetiPadLaunchScreenType(iOSLaunchScreenType.ImageAndBackgroundRelative);
            PlayerSettings.iOS.SetLaunchScreenImage(launch, iOSLaunchScreenImageType.iPhonePortraitImage);
            PlayerSettings.iOS.SetLaunchScreenImage(launch, iOSLaunchScreenImageType.iPhoneLandscapeImage);
            PlayerSettings.iOS.SetLaunchScreenImage(launch, iOSLaunchScreenImageType.iPadImage);

            // The colour round the image has no setter of its own.
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(SettingsAsset);
            if (assets.Length == 0) throw new BuildFailedException($"{SettingsAsset} could not be opened.");
            var settings = new SerializedObject(assets[0]);
            Find(settings, "iOSLaunchScreenBackgroundColor").colorValue     = Ink;
            Find(settings, "iOSLaunchScreeniPadBackgroundColor").colorValue = Ink;
            Find(settings, "iOSLaunchScreenFillPct").floatValue             = LaunchFill;
            Find(settings, "iOSLaunchScreeniPadFillPct").floatValue         = LaunchFill;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SerializedProperty Find(SerializedObject settings, string name)
            => settings.FindProperty(name) ?? throw new BuildFailedException($"The project settings have no '{name}' any more.");

        private static Texture2D LoadBranding(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                throw new BuildFailedException($"{path} is missing. tools/art/branding.py makes it.");

            if (importer.mipmapEnabled || importer.textureCompression != TextureImporterCompression.Uncompressed
                || importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.mipmapEnabled      = false;
                importer.npotScale          = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize     = BrandingSize;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ── Signing ───────────────────────────────────────────────────────────

        /// <summary>Signs with the team named in the environment, if any. Undone when disposed: a team id is not for the repository.</summary>
        public static IDisposable SigningTeam() => new Team();

        private sealed class Team : IDisposable
        {
            public Team() => Set(Environment.GetEnvironmentVariable(TeamVariable) ?? "");
            public void Dispose() => Set("");

            private static void Set(string id)
            {
                PlayerSettings.iOS.appleDeveloperTeamID = id;
                AssetDatabase.SaveAssets();
            }
        }
    }
}
