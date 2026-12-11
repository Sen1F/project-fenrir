using UnityEditor;
using UnityEngine;

namespace Fenrir.Editor
{
    /// <summary>
    /// Imports everything under Resources/Art as an uncompressed, clamped sprite with alpha.
    /// The images are thin white masks: block compression fringes their edges, and mipmaps
    /// are wasted on full-screen UI.
    /// </summary>
    public sealed class ArtImportSettings : AssetPostprocessor
    {
        private const string ArtFolder = "Assets/_Project/Resources/Art/";
        private const int MaxSize = 2048;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtFolder)) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType         = TextureImporterType.Sprite;
            importer.spriteImportMode    = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled       = false;
            importer.wrapMode            = TextureWrapMode.Clamp;
            importer.filterMode          = FilterMode.Bilinear;
            importer.maxTextureSize      = MaxSize;
            importer.textureCompression  = TextureImporterCompression.Uncompressed;
        }
    }
}
