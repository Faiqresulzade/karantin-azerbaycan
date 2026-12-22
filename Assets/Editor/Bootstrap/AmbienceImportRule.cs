// Karantin Azərbaycan - uzun ətraf səsləri (külək, uzaq sirena) yaddaşda sıxılmış saxlanır: açılmış halda 17 MB tuturdu.
// Ayrıca sinifdir ki, AssetImportRules-un versiyası (bütün teksturaların yenidən importu) dəyişməsin.
using UnityEditor;
using UnityEngine;

namespace BakuQuarantine.EditorTools
{
    public sealed class AmbienceImportRule : AssetPostprocessor
    {
        public override int GetPostprocessOrder() => 10;                   // AssetImportRules-dan sonra
        public override uint GetVersion() => 1;

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Audio/Ambience/")) return;
            var ai = (AudioImporter)assetImporter;
            var s = ai.defaultSampleSettings;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            ai.defaultSampleSettings = s;
        }
    }
}
