// Karantin Azərbaycan - telefonun titrəməsi. Handheld.Vibrate() yalnız uzun (~0.4 s) titrədir, ona görə qısa impulslar Android-in
// Vibrator xidməti ilə verilir (API 26+ gücü də tənzimlənir). Ayarlarda söndürülür; vibratoru olmayan cihazda susur.
using UnityEngine;

namespace BakuQuarantine.Core
{
    public static class Haptics
    {
        static float _next;

        public static void Hit() => Pulse(14, 70, 0.08f);                 // öldürücü zərbə
        public static void Shot() => Pulse(18, 110, 0.05f);               // ağır tək atış (snayper, ov tüfəngi, möcüzə silah)
        public static void Hurt() => Pulse(55, 190, 0.1f);
        public static void Buy() => Pulse(22, 90, 0.1f);
        public static void Blast(float near) => Pulse(Mathf.RoundToInt(Mathf.Lerp(25, 90, near)), Mathf.RoundToInt(Mathf.Lerp(80, 255, near)), 0.1f);

        /// <summary>Yıxılma: uzun titrəmə (Handheld.Vibrate - APK-ya VIBRATE icazəsini də bu çağırış əlavə etdirir).</summary>
        public static void Down()
        {
            if (!GameSettings.Vibration) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
            _next = Time.unscaledTime + 0.5f;
        }

        public static void Pulse(int ms, int amplitude, float gap)
        {
            if (!GameSettings.Vibration || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + ms * 0.001f + gap;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (!_init) Init();
                if (_vib == null) return;
                if (_effects == null) { _vib.Call("vibrate", (long)ms); return; }
                int key = ms * 1000 + amplitude;
                if (!_cache.TryGetValue(key, out var fx))
                    _cache[key] = fx = _effects.CallStatic<AndroidJavaObject>("createOneShot", (long)ms, _amplitude ? Mathf.Clamp(amplitude, 1, 255) : -1);
                _vib.Call("vibrate", fx);
            }
            catch (System.Exception e) { Debug.LogWarning("[BQ] Titrəmə işləmədi: " + e.Message); _vib = null; }
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static bool _init, _amplitude;
        static AndroidJavaObject _vib; static AndroidJavaClass _effects;
        static readonly System.Collections.Generic.Dictionary<int, AndroidJavaObject> _cache = new System.Collections.Generic.Dictionary<int, AndroidJavaObject>();

        static void Init()
        {
            _init = true;
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var act = player.GetStatic<AndroidJavaObject>("currentActivity");
            _vib = act.Call<AndroidJavaObject>("getSystemService", "vibrator");
            if (_vib == null || !_vib.Call<bool>("hasVibrator")) { _vib = null; return; }
            using var ver = new AndroidJavaClass("android.os.Build$VERSION");
            if (ver.GetStatic<int>("SDK_INT") < 26) return;
            _effects = new AndroidJavaClass("android.os.VibrationEffect");
            _amplitude = _vib.Call<bool>("hasAmplitudeControl");
        }
#endif
    }
}
