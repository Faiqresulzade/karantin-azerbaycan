// Karantin Azərbaycan - şəhər səthlərinin yaxın planı (Assets/Shaders/TownWall.shader).
// Dənə (T_TownDetail) bütün səviyyələrdədir. Low və Medium onu yalnız kameraya yaxın pikseldə oxuyur (Near cədvəli, qlobal _BQNear - ayrıca variant yoxdur);
// High və Ultra hər yerdə, üstəlik hörgü xəritəsi ilə (_BQ_SURF_HQ, T_TownStone yalnız orada yüklənir). Teksturalar (tools/textures/town_surface.py) materiala
// bağlı deyil, Resources-dən qlobal qoyulur. Səviyyə dəyişəndə (menyu və ya PerfGovernor) yenidən tətbiq olunur.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public static class TownSurface
    {
        const string Keyword = "_BQ_SURF_HQ";
        static readonly int DetailId = Shader.PropertyToID("_BQDetail"), StoneId = Shader.PropertyToID("_BQStone"), NearId = Shader.PropertyToID("_BQNear");
        // Low, Medium: dənənin söndüyü məsafə (m), keçidin eni (m), güc. Az çözünürlükdə xırda dənə əriyir, ona görə Low-da güc çoxdur
        static readonly Vector3[] Near = { new Vector3(4.8f, 1.8f, 1.75f), new Vector3(8f, 3.5f, 1.4f) };
        static Texture2DArray _detail, _stone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init() { QualityAutoSelector.OnTierChanged -= Apply; QualityAutoSelector.OnTierChanged += Apply; Apply(); }

        /// <summary>Cari keyfiyyət səviyyəsinə görə qoyur. Redaktorda (ekran şəkilləri) səviyyə dəyişəndən sonra əl ilə çağırılır.</summary>
        public static void Apply()
        {
            int lv = PerfTiers.Level; bool best = lv >= Near.Length, hq = best && HeatGuard.FineSurface;      // telefon isinibsə səth Medium yolu ilə çəkilir
            if (_detail == null) _detail = Resources.Load<Texture2DArray>("Town/T_TownDetail");
            if (hq && _stone == null) _stone = Resources.Load<Texture2DArray>("Town/T_TownStone");
            if (_detail == null || (hq && _stone == null)) { Debug.LogWarning("[BQ] Səthin yaxın plan teksturaları tapılmadı (Resources/Town)"); hq = false; }
            if (_detail != null) Shader.SetGlobalTexture(DetailId, _detail);
            if (hq) { Shader.SetGlobalTexture(StoneId, _stone); Shader.EnableKeyword(Keyword); } else Shader.DisableKeyword(Keyword);
            // Low-da mip həddi üst mipi yükləmir (512 -> 256 px, 0.45 MB): şeyder LOD-u özü hesablayır, ona görə GPU-dakı real ölçünü bilməlidir
            var n = Near[Mathf.Min(lv, Near.Length - 1)];
            Shader.SetGlobalVector(NearId, _detail != null && !hq ? new Vector4(n.x, 1f / n.y, _detail.width >> _detail.activeMipmapLimit, n.z) : Vector4.zero);
            if (!best && _stone != null) { Resources.UnloadAsset(_stone); _stone = null; }
            // CI-nın proqram renderi anizotrop süzgəcdə verilən yamacı saymır, hörgü sıralarının sərhədində boz cizgi qalır. Yalnız orada söndürülür.
            if (SystemInfo.graphicsDeviceName != null && SystemInfo.graphicsDeviceName.Contains("llvmpipe")) Texture.SetGlobalAnisotropicFilteringLimits(1, 1);
        }
    }
}
