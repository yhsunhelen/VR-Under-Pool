using UnityEditor;
using UnityEngine;

namespace TMUC.EditorTools
{
    /// <summary>Score loops stream from disk instead of being decompressed into memory (Quest).</summary>
    class MusicImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Resources/Music/")) return;
            var imp = (AudioImporter)assetImporter;
            var s = imp.defaultSampleSettings;
            s.loadType = AudioClipLoadType.Streaming; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = .6f;
            imp.defaultSampleSettings = s;
        }
    }
}
