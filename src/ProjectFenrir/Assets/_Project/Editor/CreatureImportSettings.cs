using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Fenrir.Editor
{
    /// <summary>
    /// Imports the fighting creatures under Resources/Creatures: a plain skeleton, the clips by the names
    /// the stage asks for, and the model's own materials, of which only the names are used.
    /// </summary>
    public sealed class CreatureImportSettings : AssetPostprocessor
    {
        private const string Folder = "Assets/_Project/Resources/Creatures/";
        private const string Shader = "Fenrir/Stage/Actor";
        private const float  TurnError = 0.05f, MoveError = 0.05f;   // tighter than Unity's own: a sword two metres long shows every degree
        private static readonly string[] Loops = { "idle", "guard", "open", "prowl", "stalk_left", "stalk_right", "stalk_forward", "stalk_back" };

        // Raise when the settings below change: it makes Unity reimport what it already has.
        public override uint GetVersion() => 2;

        private bool Ours => assetPath.StartsWith(Folder);

        private void OnPreprocessModel()
        {
            if (!Ours) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType         = ModelImporterAnimationType.Generic;
            importer.avatarSetup           = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.materialImportMode    = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation      = ModelImporterMaterialLocation.InPrefab;
            importer.importCameras         = false;
            importer.importLights          = false;
            importer.importVisibility      = false;
            importer.importBlendShapes     = false;
            importer.isReadable            = false;
            importer.optimizeGameObjects   = false;     // the stage blends the joints itself
            importer.animationCompression  = ModelImporterAnimationCompression.KeyframeReduction;
            importer.animationRotationError = TurnError;
            importer.animationPositionError = MoveError;
        }

        private void OnPreprocessAnimation()
        {
            if (!Ours) return;
            var importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                // Blender writes "Armature|idle".
                clip.name     = clip.name.Substring(clip.name.LastIndexOf('|') + 1);
                clip.loopTime = Loops.Contains(clip.name);
            }
            importer.clipAnimations = clips;
        }

        // The stage dresses the creature itself. Without this the default shader would go into every build.
        private void OnPostprocessMaterial(Material material)
        {
            if (!Ours) return;
            Shader stage = UnityEngine.Shader.Find(Shader);
            if (stage != null) material.shader = stage;
        }
    }
}
