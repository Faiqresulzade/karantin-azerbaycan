// Baku Quarantine - keyfiyyət səviyyəsinin seçilməsi və tətbiqi.
// Səviyyələr (ProjectSetup yaradır): 0 Low, 1 Medium, 2 High, 3 Ultra. Parametrlər: PerfTiers.
//  - Avto rejim (standart): ilk dəfə GPU adı + RAM ilə təxmin edilir, oyun zamanı PerfGovernor kadr tezliyinə baxıb
//    lazım olsa səviyyəni endirir və bunu yadda saxlayır (növbəti açılışda birbaşa düzgün səviyyə).
//  - Əl ilə: menyudan seçilən səviyyə sabit qalır (governor yalnız çözünürlüyü tənzimləyir).
using System;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BakuQuarantine.Core
{
    public static class QualityAutoSelector
    {
        const string PrefManual = "bq_quality_level";      // əl ilə seçilmiş səviyyə (köhnə açar - uyğunluq üçün)
        const string PrefMode = "bq_quality_mode";         // 0 = avto, 1 = əl ilə
        const string PrefAuto = "bq_quality_auto";         // avto rejimdə öyrənilmiş səviyyə
        const string PrefAutoGpu = "bq_quality_auto_gpu";  // hansı cihaz üçün öyrənilib (telefon dəyişəndə sıfırlanır)

        public static event Action OnTierChanged;
        public static bool IsAuto => PlayerPrefs.GetInt(PrefMode, PlayerPrefs.HasKey(PrefManual) ? 1 : 0) == 0;
        public static float BaseScale { get; private set; } = 1f;
        public static int DetectedLevel { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            QualitySettings.vSyncCount = 0;
            int max = QualitySettings.names.Length - 1;
            DetectedLevel = Mathf.Min(Detect(), 2);                          // Ultra yalnız əl ilə: iki kaskad, SSAO və MSAA ən güclü telefonu da bir neçə dəqiqəyə qızdırır
            int level;
            if (IsAuto)
            {
                string gpu = SystemInfo.graphicsDeviceName ?? "";
                bool same = PlayerPrefs.GetString(PrefAutoGpu, "") == gpu;
                level = same && PlayerPrefs.HasKey(PrefAuto) ? Mathf.Min(PlayerPrefs.GetInt(PrefAuto), DetectedLevel) : DetectedLevel;
            }
            else level = PlayerPrefs.GetInt(PrefManual, DetectedLevel);
            level = Mathf.Clamp(level, 0, max);
            QualitySettings.SetQualityLevel(level, true);
            Apply();
            Debug.Log($"[BQ] Keyfiyyət: {QualitySettings.names[level]} ({(IsAuto ? "avto" : "əl ilə")}, təxmin {QualitySettings.names[Mathf.Min(DetectedLevel, max)]}) | " +
                      $"RAM {SystemInfo.systemMemorySize} MB, GPU {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsMemorySize} MB), " +
                      $"CPU {SystemInfo.processorCount} nüvə {SystemInfo.processorFrequency} MHz, ekran {Screen.width}x{Screen.height}, API {SystemInfo.graphicsDeviceType}");
            PerfGovernor.Ensure();
        }

        /// <summary>GPU modelinə görə təxmin (RAM ilə məhdudlaşdırılır). Səhv olarsa PerfGovernor oyun zamanı düzəldir.</summary>
        public static int Detect()
        {
            int max = QualitySettings.names.Length - 1;
            return !Application.isMobilePlatform ? Mathf.Min(2, max) : Mathf.Clamp(Guess(SystemInfo.graphicsDeviceName, SystemInfo.systemMemorySize), 0, max);
        }

        /// <summary>GPU adı (GL_RENDERER) və RAM (MB) -> səviyyə 0-3. Governor yalnız endirir, ona görə yeni çiplər də burada olmalıdır.</summary>
        public static int Guess(string gpu, int ram)
        {
            string g = (gpu ?? "").ToLowerInvariant();
            int lv = 1;                                                       // naməlum GPU: Medium
            int cores = 0; var mc = Regex.Match(g, @"m[cp]\s?(\d+)"); if (mc.Success) cores = int.Parse(mc.Groups[1].Value);
            var m = Regex.Match(g, @"adreno[^0-9]*(\d{3})");
            if (m.Success)
            {
                int n = int.Parse(m.Groups[1].Value);
                if (n >= 820 || (n >= 730 && n < 800)) lv = 3;               // 730/740/750, 825/830/840: flaqman
                else if (n >= 800) lv = 2;                                    // 810 (SD 7s Gen 3)
                else if (n >= 640 && n < 700) lv = 2;                         // 640-690 (SD 855-888)
                else if (n >= 720 && n < 730) lv = 2;                         // 720/725 (SD 7 Gen)
                else if (n >= 618 && n < 640) lv = 1;                         // 618-630
                else if (n >= 700 && n < 720) lv = 1;                         // 702/710
                else if (n >= 540 && n < 600) lv = 1;                         // 540 (SD 835)
                else lv = 0;                                                  // 5xx aşağı, 610/612/613/616
            }
            else if (Regex.IsMatch(g, @"mali[- ]g1\b")) lv = g.Contains("pro") ? 2 : 3;      // Mali G1-Ultra/Premium/Pro
            else if (g.Contains("immortalis")) lv = 3;
            else if ((m = Regex.Match(g, @"mali-g(\d+)")).Success)
            {
                int n = int.Parse(m.Groups[1].Value);
                if (n >= 710 && n < 800) lv = cores >= 6 || cores == 0 ? 2 : 1;   // G710/G715/G720 (MC6-dan yuxarı)
                else if (n >= 900) lv = 2;                                    // G925 və s.
                else if (n == 610 || n == 615 || n == 620 || n == 625) lv = 1; // orta sinif (G610 MC4/MC6)
                else if (n >= 76 && n <= 78) lv = cores >= 10 ? 2 : 1;         // G76/G77/G78
                else if (n == 57) lv = cores > 0 && cores <= 2 ? 0 : 1;        // G57 MC2 (Helio G99, Dimensity 6xxx) zəifdir
                else if (n == 68) lv = 1;
                else lv = 0;                                                  // G52, G51, G31...
            }
            else if (g.Contains("xclipse")) lv = Regex.IsMatch(g, @"xclipse\s*5") ? 1 : 2;   // Exynos (AMD RDNA): 5xx orta sinif
            else if (g.Contains("dxt")) lv = 2;                               // PowerVR DXT (Tensor G5)
            else if (g.Contains("mali") || g.Contains("powervr") || g.Contains("ge8") || g.Contains("swiftshader")) lv = 0;
            // RAM məhdudiyyəti
            if (ram > 0 && ram < 3500) lv = 0;
            else if (ram > 0 && ram < 5500) lv = Mathf.Min(lv, 1);
            else if (ram > 0 && ram < 7500) lv = Mathf.Min(lv, 2);
            return lv;
        }

        /// <summary>Menyudan əl ilə seçim (-1 = avto).</summary>
        public static void Set(int level)
        {
            if (level < 0)
            {
                PlayerPrefs.SetInt(PrefMode, 0);
                PlayerPrefs.DeleteKey(PrefManual);
                level = PlayerPrefs.GetString(PrefAutoGpu, "") == (SystemInfo.graphicsDeviceName ?? "") && PlayerPrefs.HasKey(PrefAuto)
                    ? Mathf.Min(PlayerPrefs.GetInt(PrefAuto), DetectedLevel) : DetectedLevel;
            }
            else
            {
                PlayerPrefs.SetInt(PrefMode, 1);
                PlayerPrefs.SetInt(PrefManual, level);
            }
            PlayerPrefs.Save();
            SetLevel(level);
        }

        /// <summary>Avto rejimdə governor səviyyəni endirəndə çağırır (yadda saxlanılır).</summary>
        public static void AutoDowngrade(int level)
        {
            if (!IsAuto) return;
            PlayerPrefs.SetInt(PrefAuto, level);
            PlayerPrefs.SetString(PrefAutoGpu, SystemInfo.graphicsDeviceName ?? "");
            PlayerPrefs.Save();
            SetLevel(level);
        }

        /// <summary>PerfGovernor zəif telefonda sabit 30 qoyub: istilik pilləsi dəyişəndə itməsin (0 - hədd yoxdur).</summary>
        public static int FpsCap;

        static void SetLevel(int level)
        {
            FpsCap = 0;
            level = Mathf.Clamp(level, 0, QualitySettings.names.Length - 1);
            QualitySettings.SetQualityLevel(level, true);
            Apply();
            if (Camera.main != null) ApplyCamera(Camera.main);
            OnTierChanged?.Invoke();
        }

        /// <summary>Səviyyənin qlobal parametrləri: kadr tezliyi, render miqyası, yumşaq hissəciklər.</summary>
        public static void Apply()
        {
            var t = PerfTiers.Current;
            Application.targetFrameRate = FpsCap > 0 ? Mathf.Min(FpsCap, HeatGuard.Fps(t.Fps)) : HeatGuard.Fps(t.Fps);
            int h = Mathf.Min(Screen.width, Screen.height);                  // landşaft: hündürlük qısa tərəfdir
            BaseScale = h > 0 ? Mathf.Clamp(t.TargetHeight * HeatGuard.Scale / h, 0.4f, 1f) : 1f;
            SetRenderScale(BaseScale);
            Shader.SetGlobalFloat("_BQSoftParticles", t.SoftParticles ? 1f : 0f);
#if !UNITY_EDITOR
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset a)
            {
                if (!_shadow.TryGetValue(a, out float d)) _shadow[a] = d = a.shadowDistance;      // asset-in öz qiyməti (yaddaşda dəyişir, diskdə yox)
                a.shadowDistance = d * HeatGuard.ShadowScale;
            }
#endif
        }
#if !UNITY_EDITOR
        static readonly System.Collections.Generic.Dictionary<UniversalRenderPipelineAsset, float> _shadow = new System.Collections.Generic.Dictionary<UniversalRenderPipelineAsset, float>();
#endif

        /// <summary>Telefonun istiliyi dəyişəndə: səviyyə qalır, yük HeatGuard pilləsinə görə qurulur.</summary>
        public static void HeatChanged() { Apply(); OnTierChanged?.Invoke(); }

        public static void SetRenderScale(float s)
        {
#if UNITY_EDITOR
            return;                                         // redaktorda URP asset-i diskdə dəyişməsin (play rejimində də)
#else
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset a)
                a.renderScale = Mathf.Clamp(s, 0.3f, 1f);
#endif
        }

        public static float RenderScale => GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset a ? a.renderScale : 1f;

        /// <summary>Səviyyəyə görə kamera: qatların kəsilmə məsafəsi, uzaq müstəvi, kənar hamarlama.</summary>
        public static void ApplyCamera(Camera cam)
        {
            if (cam == null) return;
            var t = PerfTiers.Current;
            var d = new float[32];
            d[Layers.Decor] = t.DecorCull;
            d[Layers.Props] = t.PropsCull;
            d[Layers.Foliage] = t.FoliageCull;
            cam.layerCullDistances = d;
            cam.farClipPlane = t.FarClip;
            var acd = cam.GetUniversalAdditionalCameraData();
            if (acd != null)
            {
                acd.antialiasing = t.Fxaa ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
                acd.antialiasingQuality = AntialiasingQuality.Low;
                acd.requiresDepthTexture = t.SoftParticles;
            }
        }
    }
}
