// Baku Quarantine - adaptiv performans: oyun zamanı kadr tezliyini izləyir.
//  1) Dinamik çözünürlük: hədəf FPS tutulmursa 3D render miqyası addım-addım enir (səviyyənin MinScale həddinə qədər),
//     ehtiyat yaranarsa yavaş-yavaş qalxır (BaseScale-ə qədər).
//  2) Avto rejimdə: miqyas ən aşağıdadır və FPS yenə də hədəfin 80%-dən azdırsa - səviyyə bir pillə enir (yadda qalır).
//  3) Low səviyyədə belə 60-a çatmırsa hədəf 30 FPS olur (sabit 30 dəyişkən 40-dan rahatdır).
// Menyuda (kamera yoxdursa) və fasilədə işləmir. Göstəricilər PerfStats-da (FPS paneli üçün).
using Unity.Profiling;
using UnityEngine;

namespace BakuQuarantine.Core
{
    public class PerfGovernor : MonoBehaviour
    {
        static PerfGovernor _inst;
        public static float Fps { get; private set; }
        public static float CpuMs { get; private set; }
        public static float GpuMs { get; private set; }
        public static float WorstMs { get; private set; }
        public static string LastAction { get; private set; } = "";
        /// <summary>Matç ərzində orta kadr sürəti (yüklənmə və fasilə sayılmır).</summary>
        public static float Average => _avgN > 0 ? _avgSum / _avgN : 0f;
        public static void ResetAverage() { _avgSum = 0f; _avgN = 0; }
        static float _avgSum; static int _avgN;

        // yaddaş (release build-də də işləyən sayğaclar): zəif telefonda çökmənin əsas səbəbi yaddaşdır, FPS panelində görünsün
        static ProfilerRecorder _sys, _used, _gc;
        static int Mb(ProfilerRecorder r) => r.Valid ? (int)(r.LastValue / (1024 * 1024)) : 0;
        /// <summary>Tətbiqin tutduğu yaddaş, MB (0 - ölçülmür).</summary>
        public static int MemoryMb => Mb(_sys) > 0 ? Mb(_sys) : Mb(_used);
        public static string MemoryReport => $"sistem {Mb(_sys)} MB, Unity {Mb(_used)} MB, C# {Mb(_gc)} MB";

        float _acc, _worst; int _frames;
        int _badSecs, _goodSecs, _warmup = 4;
        float _noUpUntil;                       // miqyas endikdən sonra bir müddət qaldırma yoxdur (yellənmə = hər dəfə RT yenidən ayrılır)
        readonly FrameTiming[] _ft = new FrameTiming[1];

        public static void Ensure()
        {
            if (_inst != null) return;
            var go = new GameObject("PerfGovernor");
            DontDestroyOnLoad(go);
            _inst = go.AddComponent<PerfGovernor>();
        }

        void OnEnable()
        {
            QualityAutoSelector.OnTierChanged += ResetCounters;
            Application.lowMemory += OnLowMemory;
            _sys = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            _used = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            _gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
        }

        void OnDisable() { QualityAutoSelector.OnTierChanged -= ResetCounters; Application.lowMemory -= OnLowMemory; _sys.Dispose(); _used.Dispose(); _gc.Dispose(); }

        /// <summary>Sistem yaddaşın bitdiyini xəbər verdi: istifadə olunmayan hər şey buraxılsın ki, oyun bağlanmasın.</summary>
        static void OnLowMemory()
        {
            if (Time.unscaledTime < _lowAt) return;
            _lowAt = Time.unscaledTime + 30f;
            Debug.LogWarning("[BQ] Yaddaş azdır: " + MemoryReport);
            ArtLibrary.ClearCache();                                    // yoxsa siyahıdakı heç nə "istifadəsiz" sayılmır
            Resources.UnloadUnusedAssets();
            System.GC.Collect();
            LastAction = "yaddaş";
        }
        static float _lowAt;
        void ResetCounters() { _badSecs = 0; _goodSecs = 0; _warmup = 3; }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _acc += dt; _frames++;
            if (dt > _worst) _worst = dt;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, _ft) > 0)
            {
                CpuMs = Mathf.Lerp(CpuMs, (float)_ft[0].cpuFrameTime, 0.1f);
                if (_ft[0].gpuFrameTime > 0) GpuMs = Mathf.Lerp(GpuMs, (float)_ft[0].gpuFrameTime, 0.1f);
            }
            if (Time.unscaledTime >= _heatAt)
            {
                _heatAt = Time.unscaledTime + 10f;                       // sistem başlığı 10 saniyədən tez-tez soruşmağa icazə vermir
                if (HeatGuard.Sample()) { QualityAutoSelector.HeatChanged(); LastAction = "istilik " + HeatGuard.Step; Debug.Log($"[BQ] İstilik {HeatGuard.Heat:0.00}, batareya {HeatGuard.Battery:0.0} °C: pillə {HeatGuard.Step}"); }
            }
            Idle();
            if (_acc < 1f) return;
            Fps = _frames / _acc;
            WorstMs = _worst * 1000f;
            _acc = 0f; _frames = 0; _worst = 0f;
            Evaluate();
        }

        // Menyu, fasilə, nəticə ekranı: səhnə saniyədə 30 dəfə çəkilir (toxunma və oyun məntiqi 60-da qalır). Barmaq ekrandadırsa tam sürət - sürüşmə axıcı olsun.
        float _heatAt = 4f, _touchAt; bool _idle; float _idleAt;
        void Idle()
        {
            if (Input.touchCount > 0) _touchAt = Time.unscaledTime;
            if (Time.unscaledTime >= _idleAt) { _idleAt = Time.unscaledTime + 0.25f; var c = Camera.main; _idle = c == null || Time.timeScale < 0.01f || !c.name.StartsWith("PlayerCamera"); }
            int n = _idle && Application.targetFrameRate > 30 && Time.unscaledTime - _touchAt > 0.6f ? 2 : 1;
            if (UnityEngine.Rendering.OnDemandRendering.renderFrameInterval != n) UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = n;
        }

        void Evaluate()
        {
            // yalnız oyun gedərkən (oyunçu kamerası var, fasilə/yüklənmə deyil)
            var cam = Camera.main;
            if (cam == null || Time.timeScale < 0.01f || !cam.name.StartsWith("PlayerCamera")) { _badSecs = 0; return; }
            if (BakuQuarantine.World.ShaderWarmup.Busy) { _warmup = 2; return; }
            if (_warmup > 0) { _warmup--; return; }
            _avgSum += Fps; _avgN++;
            var t = PerfTiers.Current;
            int target = Application.targetFrameRate > 0 ? Application.targetFrameRate : t.Fps;
            float scale = QualityAutoSelector.RenderScale;
            float minScale = QualityAutoSelector.BaseScale * t.MinScale;
            bool bad = Fps < target * 0.86f;
            bool good = Fps >= target * 0.97f;

            if (bad)
            {
                _goodSecs = 0; _badSecs++;
                if (scale > minScale + 0.01f)
                {
                    QualityAutoSelector.SetRenderScale(Mathf.Max(minScale, scale - (Fps < target * 0.6f ? 0.1f : 0.05f)));
                    LastAction = "miqyas↓";
                    _noUpUntil = Time.unscaledTime + 15f;
                }
                else if (_badSecs >= 6 && Fps < target * 0.8f)
                {
                    _badSecs = 0;
                    int lv = PerfTiers.Level;
                    if (QualityAutoSelector.IsAuto && lv > 0)
                    {
                        QualityAutoSelector.AutoDowngrade(lv - 1);
                        LastAction = "səviyyə↓ " + QualitySettings.names[lv - 1];
                    }
                    else if (target > 30)
                    {
                        QualityAutoSelector.FpsCap = Application.targetFrameRate = 30;            // sabit 30 FPS
                        LastAction = "30 FPS";
                    }
                }
            }
            else
            {
                _badSecs = 0;
                if (good && ++_goodSecs >= 4 && scale < QualityAutoSelector.BaseScale - 0.01f && Time.unscaledTime >= _noUpUntil)
                {
                    // yalnız GPU-nun aydın ehtiyatı varsa qalx (GPU vaxtı ölçülmürsə qalxmırıq - sabitlik daha vacibdir)
                    float budget = 1000f / target;
                    if (GpuMs > 0f && GpuMs < budget * 0.7f)
                    {
                        QualityAutoSelector.SetRenderScale(Mathf.Min(QualityAutoSelector.BaseScale, scale + 0.05f));
                        LastAction = "miqyas↑";
                        _noUpUntil = Time.unscaledTime + 6f;
                    }
                    _goodSecs = 0;
                }
            }
        }
    }
}
