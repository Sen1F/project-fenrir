#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace Fenrir.Editor
{
    /// <summary>
    /// Readies the generated Xcode project for the Swift plugins. Compiled only when iOS is the build
    /// target, because the Xcode library comes with the iOS module.
    /// </summary>
    public static class IosXcodeProject
    {
        private const int    Order        = 100;
        private const string SwiftVersion = "5.0";

        [PostProcessBuild(Order)]
        public static void OnPostprocessBuild(BuildTarget target, string folder)
        {
            if (target != BuildTarget.iOS) return;

            string path = PBXProject.GetPBXProjectPath(folder);
            var project = new PBXProject();
            project.ReadFromFile(path);
            string app       = project.GetUnityMainTargetGuid();
            string framework = project.GetUnityFrameworkTargetGuid();

            foreach (string guid in new[] { app, framework })
                project.SetBuildProperty(guid, "SWIFT_VERSION", SwiftVersion);

            // The app carries the Swift libraries for the framework inside it. Two copies are
            // refused by the App Store.
            project.SetBuildProperty(app,       "ALWAYS_EMBED_SWIFT_STANDARD_LIBRARIES", "YES");
            project.SetBuildProperty(framework, "ALWAYS_EMBED_SWIFT_STANDARD_LIBRARIES", "NO");
            project.WriteToFile(path);

            string plistPath = Path.Combine(folder, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            // The game uses no encryption of its own; without this every upload asks.
            plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
            plist.WriteToFile(plistPath);
        }
    }
}
#endif
