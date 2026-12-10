using UnityEditor;
using UnityEngine;

namespace MonsterKitchen.EditorTools
{
    /// <summary>
    /// Assets/_Project/Audio 아래 소리 파일 가져오기 설정: 효과음은 바로 재생되게 메모리에 풀어 두고,
    /// 배경음악은 압축해서 스트리밍한다(빌드 크기를 줄인다).
    /// </summary>
    public class AudioImportRules : AssetPostprocessor
    {
        public const string AudioRoot = "Assets/_Project/Audio/";

        public override uint GetVersion() => 1;

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(AudioRoot))
                return;
            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = true;
            var settings = importer.defaultSampleSettings;
            if (assetPath.Contains("/Music/"))
            {
                settings.loadType = AudioClipLoadType.Streaming;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.6f;
                importer.loadInBackground = true;
            }
            else
            {
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.8f;
            }
            importer.defaultSampleSettings = settings;
        }
    }
}
