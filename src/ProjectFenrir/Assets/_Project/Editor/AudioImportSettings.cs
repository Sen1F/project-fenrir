using UnityEditor;
using UnityEngine;

namespace Fenrir.Editor
{
    /// <summary>
    /// Imports everything under Resources/Audio. Short cues are decompressed on load, so they start
    /// without delay; the long ambience beds stay compressed in memory. Vorbis, unlike MP3, adds no
    /// padding, so a bed still loops without a gap.
    /// </summary>
    public sealed class AudioImportSettings : AssetPostprocessor
    {
        private const string AudioFolder     = "Assets/_Project/Resources/Audio/";
        private const string AmbiencePrefix  = "ambience_";
        private const float  AmbienceQuality = 0.6f;

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(AudioFolder)) return;

            bool ambience = System.IO.Path.GetFileName(assetPath).StartsWith(AmbiencePrefix);
            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = false;    // the files are mono; this option would also re-level them

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType          = ambience ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = ambience ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            settings.quality           = AmbienceQuality;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData  = true;
            importer.defaultSampleSettings = settings;
        }
    }
}
