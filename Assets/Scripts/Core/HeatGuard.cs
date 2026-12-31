// Karantin Azərbaycan - telefonun istiliyi. Android-in özündən hər 10 saniyədən bir soruşulur:
//   getThermalHeadroom (API 30+): 1.0 = sistem prosessoru güclü yavaşladacaq hədd; 0.7-dən aşağı rahatdır
//   batareyanın temperaturu: başlıq verilmirsə (bəzi telefonlarda NaN) ona görə qərar verilir
// Telefon isinəndə oyun yükü PİLLƏ-PİLLƏ azaldır - gözə az dəyəndən başlayaraq, kadr sürətinə toxunmadan; soyuyanda pillə-pillə qaytarır.
//   1: uzaqdan görünməyən yaxın plan şeyderi sadələşir     2: 3D çözünürlük 85%, küçə işığı 3
//   3: çözünürlük 75%, işıq 2, kölgə yaxında               4: sistem özü yavaşladacaq qədər istidir - 40 FPS (60-lıq ekranda 30)
// Səviyyə (Low..Ultra) dəyişmir və yadda qalmır: soyuq telefonda oyun yenə tam görünür.
using UnityEngine;

namespace BakuQuarantine.Core
{
    public static class HeatGuard
    {
        public const int MaxStep = 4;
        static readonly float[] Up = { 0.72f, 0.80f, 0.88f, 0.97f };                    // bu istilikdə növbəti pilləyə keçir
        const float Down = 0.12f;                                                       // pillədən bu qədər aşağı düşəndə qayıdır (yellənmə olmasın)

        /// <summary>Hazırkı pillə, 0 - tam görünüş.</summary>
        public static int Step { get; private set; }
        /// <summary>İstilik: 1.0 = güclü yavaşlama həddi; -1 = ölçülmür.</summary>
        public static float Heat { get; private set; } = -1f;
        /// <summary>Batareyanın temperaturu, °C (0 - bilinmir).</summary>
        public static float Battery { get; private set; }

        public static bool FineSurface => Step < 1;
        public static float Scale => Step >= 3 ? 0.75f : Step >= 2 ? 0.85f : 1f;
        public static int MaxLights => Step >= 3 ? 2 : Step >= 2 ? 3 : 99;
        public static float ShadowScale => Step >= 3 ? 0.6f : 1f;
        /// <summary>Səviyyənin kadr sürəti istiliyə görə: yalnız axırıncı pillədə azalır (ekranın tezliyi tam bölünsün: 120 Hz - 40, 60 Hz - 30).</summary>
        public static int Fps(int tier)
        {
            if (Step < MaxStep) return tier;
            double hz = Screen.currentResolution.refreshRateRatio.value; int f = Mathf.RoundToInt((float)hz) % 40 == 0 ? 40 : 30;
            return Mathf.Min(tier, f);
        }

        static int _cool;

        /// <summary>Bir ölçmədən sonra yeni pillə (saf hesab - testdə yoxlanır). Qalxma dərhal, enmə üç ardıcıl sərin ölçmədən sonra.</summary>
        public static int Next(int step, float heat, ref int cool)
        {
            if (heat < 0f) { cool = 0; return step; }
            if (step < MaxStep && heat >= Up[step]) { cool = 0; return step + 1; }
            if (step > 0 && heat < Up[step - 1] - Down) { if (++cool >= 3) { cool = 0; return step - 1; } }
            else cool = 0;
            return step;
        }

        /// <summary>Batareya temperaturu başlıq miqyasında: 37 °C - 0.72, 43 °C - 0.98 (telefonun səthi batareyadan 1-2 dərəcə sərindir).</summary>
        public static float FromBattery(float c) => c <= 0f ? -1f : 0.72f + (c - 37f) * 0.0433f;

        /// <summary>Ölçmə: pillə dəyişibsə true.</summary>
        public static bool Sample()
        {
            Read(out float head, out float bat); Battery = bat;
            Heat = head >= 0f ? Mathf.Max(head, FromBattery(bat) - 0.06f) : FromBattery(bat);          // başlıq varsa ona inanırıq, batareya yalnız çox istidirsə əlavə edir
            return Set(Next(Step, Heat, ref _cool));
        }

        /// <summary>Test və ölçmə üçün də: pilləni qoyur.</summary>
        public static bool Set(int step)
        {
            step = Mathf.Clamp(step, 0, MaxStep); if (step == Step) return false;
            Step = step; return true;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject _pm, _act; static int _sdk = -1; static bool _off, _noBat;

        static void Read(out float head, out float bat)
        {
            head = -1f; bat = 0f; if (_off) return;
            try
            {
                if (_act == null)
                {
                    using (var v = new AndroidJavaClass("android.os.Build$VERSION")) _sdk = v.GetStatic<int>("SDK_INT");
                    using (var p = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) _act = p.GetStatic<AndroidJavaObject>("currentActivity");
                    _pm = _act.Call<AndroidJavaObject>("getSystemService", "power");
                }
                if (_sdk >= 30 && _pm != null) { float h = _pm.Call<float>("getThermalHeadroom", 10); if (!float.IsNaN(h) && h > 0f) head = h; }
                if (_sdk >= 29 && _pm != null)
                {
                    int s = _pm.Call<int>("getCurrentThermalStatus");                    // 0 yox, 1 yüngül, 2 orta, 3 güclü...
                    if (s >= 1) head = Mathf.Max(head, s == 1 ? 0.81f : s == 2 ? 0.89f : 1f);
                }
            }
            catch (System.Exception e) { _off = true; Debug.LogWarning("[BQ] İstilik ölçülmür: " + e.Message); return; }
            if (_noBat) return;
            try
            {
                using (var f = new AndroidJavaObject("android.content.IntentFilter", "android.intent.action.BATTERY_CHANGED"))
                using (var i = _act.Call<AndroidJavaObject>("registerReceiver", new object[] { null, f }))        // qəbuledici yoxdur: sistem son vəziyyəti dərhal qaytarır
                    if (i != null) bat = i.Call<int>("getIntExtra", "temperature", 0) / 10f;
            }
            catch (System.Exception e) { _noBat = true; Debug.LogWarning("[BQ] Batareya temperaturu oxunmur: " + e.Message); }
        }
#else
        static void Read(out float head, out float bat) { head = -1f; bat = 0f; }
#endif
    }
}
