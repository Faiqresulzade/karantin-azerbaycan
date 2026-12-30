// Baku Quarantine - keyfiyyət səviyyələrinin runtime parametrləri (URP asset-ləri ProjectSetup yaradır; bunlar oyun
// zamanı tətbiq olunanlardır). Hamısı bir yerdədir ki, performans balansı tək cədvəldən idarə olunsun.
//   TargetHeight - 3D səhnənin render hündürlüyü (piksel); dinamik çözünürlük bundan aşağı enə bilər, yuxarı yox
//   Fps          - hədəf kadr tezliyi (zəif cihazda sabit 30 FPS dəyişkən 40-50-dən rahatdır)
//   Lights       - eyni anda yanan küçə lampası işıqlarının sayı (qalanları yalnız halo ilə görünür)
//   DecorCull/PropsCull/FoliageCull - kamera qatlarının kəsilmə məsafəsi (0 = uzaq müstəviyə qədər)
//   FarClip      - duman (exp2, sıxlıq 0.016-0.019) ~140 m-də artıq tam örtür, ondan uzağı çəkmək boşunadır
//   Fx...        - döyüş effektləri (HitFx, QuadFx, StreetFx): Fx - hissəcik sayı əmsalı, FxShots - bir kadrda effekt verən güllə sayı,
//                  FxDist - xırda qəlpə/damcı bu məsafəyə qədər, FxSmoke - saniyədə lülə tüstüsü topası, FxStains - eyni anda qan ləkəsi,
//                  FxTracers - qırma atəşində görünən iz, FxScreen - bir hissəciyin tuta biləcəyi ekran payı (üst-üstə çəkilmə Mali-də ən bahalı şeydir),
//                  FxBounce - qığılcım və qəlpə yerə dəyib sıçrayır, FxLight - atəş real işıqla işıqlandırır (aşağıda yalnız additiv parıltı)
using UnityEngine;

namespace BakuQuarantine.Core
{
    public struct PerfTier
    {
        public string Name;
        public int TargetHeight, Fps, Lights, LampShadows;
        public float MinScale;                    // dinamik çözünürlüyün aşağı həddi (TargetHeight-ə nisbətən)
        public float DecorCull, PropsCull, FoliageCull, FarClip;
        public bool SoftParticles, Bloom, FilmGrain, Chromatic, Fxaa, Cones, Mist, FoliageShadows, PropShadows;
        public float Rain, Dust;                  // 0..1 sıxlıq
        public float Fx, FxDist, FxSmoke, FxScreen;
        public int FxShots, FxStains, FxTracers;
        public bool FxBounce, FxLight;
    }

    public static class PerfTiers
    {
        public static readonly PerfTier[] All =
        {
            new PerfTier { Name = "Low", TargetHeight = 540, Fps = 30, Lights = 2, LampShadows = 0, MinScale = 0.8f,
                DecorCull = 30f, PropsCull = 70f, FoliageCull = 90f, FarClip = 160f,
                SoftParticles = false, Bloom = false, FilmGrain = false, Chromatic = false, Fxaa = false, Cones = false, Mist = false,
                FoliageShadows = false, PropShadows = false, Rain = 0f, Dust = 0.25f,
                Fx = 0.5f, FxDist = 16f, FxSmoke = 3.5f, FxScreen = 0.5f, FxShots = 2, FxStains = 20, FxTracers = 2, FxBounce = false, FxLight = false },
            new PerfTier { Name = "Medium", TargetHeight = 720, Fps = 60, Lights = 4, LampShadows = 0, MinScale = 0.7f,
                DecorCull = 50f, PropsCull = 110f, FoliageCull = 140f, FarClip = 220f,
                SoftParticles = false, Bloom = true, FilmGrain = false, Chromatic = false, Fxaa = false, Cones = true, Mist = true,
                FoliageShadows = false, PropShadows = true, Rain = 0.35f, Dust = 0.5f,
                Fx = 0.8f, FxDist = 26f, FxSmoke = 7f, FxScreen = 0.7f, FxShots = 4, FxStains = 44, FxTracers = 3, FxBounce = false, FxLight = false },
            new PerfTier { Name = "High", TargetHeight = 900, Fps = 60, Lights = 6, LampShadows = 0, MinScale = 0.65f,
                DecorCull = 85f, PropsCull = 180f, FoliageCull = 240f, FarClip = 300f,
                SoftParticles = true, Bloom = true, FilmGrain = true, Chromatic = false, Fxaa = true, Cones = true, Mist = true,
                FoliageShadows = true, PropShadows = true, Rain = 0.8f, Dust = 1f,
                Fx = 1.25f, FxDist = 40f, FxSmoke = 14f, FxScreen = 0.9f, FxShots = 6, FxStains = 64, FxTracers = 6, FxBounce = true, FxLight = true },
            new PerfTier { Name = "Ultra", TargetHeight = 1260, Fps = 60, Lights = 8, LampShadows = 1, MinScale = 0.6f,
                DecorCull = 0f, PropsCull = 0f, FoliageCull = 0f, FarClip = 400f,
                SoftParticles = true, Bloom = true, FilmGrain = true, Chromatic = true, Fxaa = false, Cones = true, Mist = true,
                FoliageShadows = true, PropShadows = true, Rain = 1f, Dust = 1f,
                Fx = 1.8f, FxDist = 60f, FxSmoke = 22f, FxScreen = 1f, FxShots = 8, FxStains = 96, FxTracers = 8, FxBounce = true, FxLight = true },
        };

        public static PerfTier Current => All[Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, All.Length - 1)];
        public static int Level => Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, All.Length - 1);
    }
}
