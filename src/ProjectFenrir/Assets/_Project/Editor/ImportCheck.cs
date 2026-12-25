using System;
using System.Collections.Generic;
using System.IO;
using Fenrir.Config;
using Fenrir.Duel;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Fenrir.Editor
{
    /// <summary>
    /// Looks over a fresh import: import errors, art and sound that did not become what the game loads,
    /// a scene with missing scripts, configs that do not parse. Compile errors never get this far:
    /// Unity stops before running any method, and tools/unity-verify.sh reads them from the log.
    /// </summary>
    public static class ImportCheck
    {
        private const string Prefix         = "[Import] ";
        private const string AssetsFolder   = "Assets/";
        private const string BootstrapScene = "Assets/_Project/Scenes/Bootstrap.unity";
        private const string ArtFolder      = "Assets/_Project/Resources/Art";
        private const string AudioFolder    = "Assets/_Project/Resources/Audio";
        private const string ConfigFolder   = "Config";

        [MenuItem("Fenrir/Check the import")]
        public static void Report() => PlayerBuilds.Run(() =>
        {
            var problems = new List<string>();
            CheckImportLogs(problems);
            int sprites = CheckType<Sprite>(ArtFolder, "*.png", problems);
            int clips   = CheckType<AudioClip>(AudioFolder, "*.wav", problems);
            CheckConfigs(problems);
            CheckScene(problems);

            foreach (string problem in problems) Debug.LogError(Prefix + problem);
            if (problems.Count > 0) throw new InvalidOperationException($"{problems.Count} problems with the import.");
            Debug.Log($"{Prefix}clean: {sprites} sprites, {clips} sounds.");
        });

        private static void CheckImportLogs(List<string> problems)
        {
            foreach (string path in AssetDatabase.GetAllAssetPaths())
            {
                if (!path.StartsWith(AssetsFolder, StringComparison.Ordinal)) continue;
                ImportLog log = AssetImporter.GetImportLog(path);
                if (log == null) continue;
                foreach (ImportLog.ImportLogEntry entry in log.logEntries)
                    if ((entry.flags & ImportLogFlags.Error) != 0) problems.Add($"{path}: {entry.message}");
            }
        }

        private static int CheckType<T>(string folder, string pattern, List<string> problems) where T : UnityEngine.Object
        {
            int count = 0;
            foreach (string file in Directory.GetFiles(folder, pattern, SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                if (AssetDatabase.LoadAssetAtPath<T>(path) == null) problems.Add($"{path} was not imported as a {typeof(T).Name}");
                count++;
            }
            if (count == 0) problems.Add($"{folder} holds no {pattern} files");
            return count;
        }

        private static void CheckConfigs(List<string> problems)
        {
            Parse("TraitWeights.json",        ConfigLoader.ParseTraitWeights,        problems);
            Parse("EvolutionSignatures.json", ConfigLoader.ParseEvolutionSignatures, problems);
            Parse("EnemyDefinitions.json",    EnemyRoster.Parse,                     problems);
            Parse("Spells.json",              SpellBook.Parse,                       problems);
        }

        private static void Parse<T>(string file, Func<string, T> parse, List<string> problems)
        {
            try
            {
                parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, ConfigFolder, file)));
            }
            catch (Exception ex)
            {
                problems.Add($"{file}: {ex.Message}");
            }
        }

        private static void CheckScene(List<string> problems)
        {
            Scene scene = EditorSceneManager.OpenScene(BootstrapScene, OpenSceneMode.Single);
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) > 0)
                        problems.Add($"{BootstrapScene}: '{child.name}' has a missing script");
        }
    }
}
