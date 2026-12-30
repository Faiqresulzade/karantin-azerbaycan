// Karantin Azərbaycan - şəhər səthlərinin yaxın planı (Assets/Shaders/TownWall.shader, _BQ_SURF_HQ): yalnız High və Ultra.
// Dənə və hörgü xəritəsi (tools/textures/town_surface.py) materiallara bağlı deyil, Resources-dən qlobal qoyulur: Low və Medium-da
// yaddaşa heç yüklənmir, şeyderin o hissəsi də ayrıca variantdır. Səviyyə dəyişəndə (menyu və ya PerfGovernor) yenidən tətbiq olunur.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public static class TownSurface
    {
        const string Keyword = "_BQ_SURF_HQ";
        static readonly int DetailId = Shader.PropertyToID("_BQDetail"), StoneId = Shader.PropertyToID("_BQStone");
        static Texture2DArray _detail, _stone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init() { QualityAutoSelector.OnTierChanged -= Apply; QualityAutoSelector.OnTierChanged += Apply; Apply(); }

        /// <summary>Cari keyfiyyət səviyyəsinə görə qoyur. Redaktorda (ekran şəkilləri) səviyyə dəyişəndən sonra əl ilə çağırılır.</summary>
        public static void Apply()
        {
            bool on = PerfTiers.Level >= 2;
            if (on)
            {
                if (_detail == null) _detail = Resources.Load<Texture2DArray>("Town/T_TownDetail");
                if (_stone == null) _stone = Resources.Load<Texture2DArray>("Town/T_TownStone");
                on = _detail != null && _stone != null;
                if (on) { Shader.SetGlobalTexture(DetailId, _detail); Shader.SetGlobalTexture(StoneId, _stone); }
                else Debug.LogWarning("[BQ] Səthin yaxın plan teksturaları tapılmadı (Resources/Town)");
            }
            if (on) Shader.EnableKeyword(Keyword); else Shader.DisableKeyword(Keyword);
            if (!on)
            {
                if (_detail != null) { Resources.UnloadAsset(_detail); _detail = null; }
                if (_stone != null) { Resources.UnloadAsset(_stone); _stone = null; }
            }
            // CI-nın proqram renderi anizotrop süzgəcdə verilən yamacı saymır, hörgü sıralarının sərhədində boz cizgi qalır. Yalnız orada söndürülür.
            if (SystemInfo.graphicsDeviceName != null && SystemInfo.graphicsDeviceName.Contains("llvmpipe")) Texture.SetGlobalAnisotropicFilteringLimits(1, 1);
        }
    }
}
