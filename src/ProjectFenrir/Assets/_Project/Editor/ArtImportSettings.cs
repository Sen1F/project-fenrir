using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Fenrir.Editor
{
    /// <summary>
    /// Imports everything under Resources/Art as a clamped sprite with alpha and no mipmaps, which
    /// are wasted on full-screen UI.
    ///
    /// On iOS the large masks use ASTC 4x4, a quarter of the uncompressed size. Coarser block
    /// compression fringes thin edges, but these masks are white under a soft alpha, which 4x4 blocks
    /// hold to within a few levels in 255. The small effect images and the vignette stay
    /// uncompressed: they are cheap, and their long gradients are where banding would show.
    /// Other platforms stay uncompressed.
    /// </summary>
    public sealed class ArtImportSettings : AssetPostprocessor
    {
        private const string ArtFolder = "Assets/_Project/Resources/Art/";
        private const int MaxSize = 2048;

        private static readonly string[] Uncompressed = { "glow_soft", "ember", "slash", "vignette" };

        // Raise when the settings below change: it makes Unity reimport what it already has.
        public override uint GetVersion() => 1;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtFolder)) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType         = TextureImporterType.Sprite;
            importer.spriteImportMode    = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.isReadable          = false;   // a readable texture keeps a second copy in memory
            importer.mipmapEnabled       = false;
            importer.wrapMode            = TextureWrapMode.Clamp;
            importer.filterMode          = FilterMode.Bilinear;
            importer.maxTextureSize      = MaxSize;
            importer.textureCompression  = TextureImporterCompression.Uncompressed;

            if (Array.IndexOf(Uncompressed, Path.GetFileNameWithoutExtension(assetPath)) >= 0) return;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name               = NamedBuildTarget.iOS.TargetName,
                overridden         = true,
                maxTextureSize     = MaxSize,
                format             = TextureImporterFormat.ASTC_4x4,
                compressionQuality = (int)UnityEditor.TextureCompressionQuality.Normal,
            });
        }
    }
}
