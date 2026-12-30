// Karantin Azərbaycan - APK-ya düşən şeyder variantlarının təmizlənməsi.
// 2026-12-22 (emulator yoxlaması): "Universal Render Pipeline/Lit" 11 520 variantla yığılırdı - APK-da 36 MB, açılanda 474 MB mətn.
// Unity onu 16 MB-lıq hissələrlə yaddaşda saxlayır, yəni zəif telefonda yüzlərlə MB boş yerə gedirdi və yüklənmə uzanırdı.
// Oyunda yalnız dörd keyfiyyət səviyyəsinin (ProjectSetup.Tiers) işıqlandırma kombinasiyaları lazımdır. Tapılmayan variant istənsə,
// Unity ən yaxınını seçir - ekran boş qalmır.
//   Low: kölgəsiz | Medium: sərt kölgə | High: yumşaq kölgə | Ultra: iki kaskad + yumşaq, lampa kölgəsi və SSAO bir yerdə
//   Low/Medium/High "Shadowmask" rejimindədir (LIGHTMAP_SHADOW_MIXING + SHADOWS_SHADOWMASK), Ultra "Distance Shadowmask" (yalnız ikinci)
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace BakuQuarantine.EditorTools
{
    public sealed class ShaderStripper : IPreprocessShaders
    {
        public int callbackOrder => 1000;                                 // URP-nin öz təmizləməsindən sonra

        static readonly SortedDictionary<string, int[]> Count = new SortedDictionary<string, int[]>();
        static int _litSeen, _litKept;
        /// <summary>Lit şeyderinin işıqlandırma variantlarının hamısı atılıb: silah, zombi və maşınlar oyunda görünməz (1.0.64 belə çıxmışdı).</summary>
        public static bool LitLost => _litSeen > 0 && _litKept == 0;

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            int before = data.Count;
            if (shader.name.StartsWith("Hidden/TerrainEngine/")) data.Clear();                       // oyunda Terrain yoxdur
            else if (shader.name == "Universal Render Pipeline/Lit")
            {
                var space = shader.keywordSpace;
                bool forward = snippet.passName == "ForwardLit";
                for (int i = data.Count - 1; i >= 0; i--)
                {
                    var set = data[i].shaderKeywordSet;
                    bool On(string k) { var w = space.FindKeyword(k); return w.isValid && set.IsEnabled(w); }
                    if (On("INSTANCING_ON") || (forward && Drop(On))) data.RemoveAt(i);
                }
                if (forward) { _litSeen += before; _litKept += data.Count; }
            }
            else if (shader.name == "BakuQuarantine/TownWall" && snippet.passName == "ForwardLit")
            {
                // yaxın plan (_BQ_SURF_HQ) High və Ultra-da həmişə açıqdır, yumşaq kölgə də yalnız oradadır: birincisiz ikincisi heç vaxt istənmir
                var space = shader.keywordSpace;
                for (int i = data.Count - 1; i >= 0; i--)
                {
                    var set = data[i].shaderKeywordSet;
                    bool On(string k) { var w = space.FindKeyword(k); return w.isValid && set.IsEnabled(w); }
                    if (On("_SHADOWS_SOFT") && !On("_BQ_SURF_HQ")) data.RemoveAt(i);
                }
            }
            if (!Count.TryGetValue(shader.name, out var c)) Count[shader.name] = c = new int[2];
            c[0] += before; c[1] += data.Count;
        }

        /// <summary>Oyunda heç vaxt istənməyən işıqlandırma kombinasiyası.</summary>
        public static bool Drop(System.Func<string, bool> on)
        {
            if (on("_LIGHT_COOKIES") || !on("FOG_EXP2")) return true;     // işıq naxışı yoxdur; bütün xəritələr dumanlıdır
            bool main = on("_MAIN_LIGHT_SHADOWS"), cascade = on("_MAIN_LIGHT_SHADOWS_CASCADE"), soft = on("_SHADOWS_SOFT");
            bool lamp = on("_ADDITIONAL_LIGHT_SHADOWS"), mix = on("LIGHTMAP_SHADOW_MIXING"), mask = on("SHADOWS_SHADOWMASK");
            if (!mask) return true;                                       // xəritələr həmişə bake olunur (işıqsız yığımda hər şey atılır - LitLost)
            if (cascade) return !soft || mix;                             // Ultra
            if (main) return lamp || !mix;                                // Medium, High
            return false;
        }

        /// <summary>SRP Batcher olduğu üçün GPU instancing lazım deyil: materiallarda söndürülür ki, onun variantları da yığılmasın.</summary>
        public static void NoInstancing()
        {
            int n = 0;
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                if (m == null || !m.enableInstancing) continue;
                m.enableInstancing = false; EditorUtility.SetDirty(m); n++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[BQ-CI] Instancing söndürüldü: {n} material");
        }

        public static void Report()
        {
            foreach (var kv in Count) if (kv.Value[0] != kv.Value[1] || kv.Value[1] > 200) Debug.Log($"[BQ-CI] Şeyder variantları: {kv.Key}: {kv.Value[0]} -> {kv.Value[1]}");
        }
    }
}
