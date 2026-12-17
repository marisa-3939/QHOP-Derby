using UnityEditor;
using UnityEngine;

// Keep all eight stems resident as compressed Vorbis. Avoid a disk seek on
// each scene change or decoding 8 full stereo songs to PCM at load time.
internal sealed class SkyMusicImport : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith("Assets/Resources/SkyRaceMusic/")) return;
        var importer = (AudioImporter)assetImporter;
        importer.loadInBackground = false;
        var settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.CompressedInMemory;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        settings.quality = .86f;
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;
    }
}
