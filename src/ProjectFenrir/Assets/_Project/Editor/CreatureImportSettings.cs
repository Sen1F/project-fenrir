using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Fenrir.Editor
{
    /// <summary>
    /// Imports the fighting creatures under Resources/Creatures: a plain skeleton, the clips by the names
    /// the stage asks for, and the model's own materials, of which only the names are used. The images
    /// beside a model are numbers for the shader, not pictures: a surface in four channels, and a tint.
    /// </summary>
    public sealed class CreatureImportSettings : AssetPostprocessor
    {
        private const string Folder = "Assets/_Project/Resources/Creatures/";
        private const string Shader = "Fenrir/Stage/Actor";
        private const float  TurnError = 0.05f, MoveError = 0.05f;   // tighter than Unity's own: a sword two metres long shows every degree
        private static readonly string[] Loops = { "idle", "guard", "open", "prowl", "stalk_left", "stalk_right", "stalk_forward", "stalk_back" };

        private const string PlateImage = "_plate";
        private const int    MaxSize = 1024, Anisotropy = 4;

        // Raise when the settings below change: it makes Unity reimport what it already has.
        public override uint GetVersion() => 3;

        private bool Ours => assetPath.StartsWith(Folder);

        private void OnPreprocessTexture()
        {
            if (!Ours) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType         = TextureImporterType.Default;
            importer.sRGBTexture         = false;
            importer.alphaIsTransparency = false;
            importer.isReadable          = false;
            importer.mipmapEnabled       = true;
            importer.wrapMode            = TextureWrapMode.Repeat;
            importer.filterMode          = FilterMode.Trilinear;
            importer.anisoLevel          = Anisotropy;
            importer.maxTextureSize      = MaxSize;
            importer.textureCompression  = TextureImporterCompression.CompressedHQ;
            // The four channels of a surface have nothing to do with each other, which larger blocks assume.
            bool surface = System.IO.Path.GetFileNameWithoutExtension(assetPath).EndsWith(PlateImage);
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name               = NamedBuildTarget.iOS.TargetName,
                overridden         = true,
                maxTextureSize     = MaxSize,
                format             = surface ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_5x5,
                compressionQuality = (int)UnityEditor.TextureCompressionQuality.Normal,
            });
        }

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
