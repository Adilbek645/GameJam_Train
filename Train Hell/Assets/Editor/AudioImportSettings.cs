using UnityEditor;
using UnityEngine;

/// <summary>
/// Импорт звуков из Resources/Audio: музыка — потоком (Vorbis, не держит память и не грузит сцену),
/// эффекты — распакованы в память (играются без задержки, их много и они короткие).
/// </summary>
class AudioImportSettings : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith("Assets/Resources/Audio/")) return;
        var importer = (AudioImporter)assetImporter;
        bool music = assetPath.Contains("/Music/") || assetPath.EndsWith("train_rumble.wav");
        var s = importer.defaultSampleSettings;
        s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
        s.quality = 0.7f;
        importer.defaultSampleSettings = s;
        importer.forceToMono = !music;
        importer.loadInBackground = music;
    }
}
