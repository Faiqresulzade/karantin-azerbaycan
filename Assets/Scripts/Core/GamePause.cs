// Baku Quarantine - solo oyunda fasilə: vaxt (timeScale), səs və girişi dayandırır.
// Şəbəkə vaxtı (NetworkManager.ServerTime) fasilədə də axır, ona görə ona bağlı son tarixlər (raund fasiləsi,
// qanaxma, sandıq, gücləndirmə, bonuslar, ritual) davam edəndə fasilə müddəti qədər irəli çəkilir - Resumed hadisəsi.
// Onlayn oyunda fasilə yoxdur (BO2 kimi): menyu açılır, oyun davam edir.
using System;
using UnityEngine;

namespace BakuQuarantine.Core
{
    public static class GamePause
    {
        public static bool Paused { get; private set; }

        /// <summary>(fasilənin başladığı server vaxtı, fasilə müddəti saniyə) - yalnız serverdə son tarixləri sürüşdürmək üçün.</summary>
        public static event Action<double, double> Resumed;

        static double _pausedAtServer;
        static float _pausedAtReal;

        public static void Set(bool on, double serverNow)
        {
            if (on == Paused) return;
            Paused = on;
            Time.timeScale = on ? 0f : 1f;
            AudioListener.pause = on;
            if (on) { _pausedAtServer = serverNow; _pausedAtReal = Time.unscaledTime; return; }
            double secs = Math.Max(0.0, Time.unscaledTime - _pausedAtReal);
            if (secs > 0.01) Resumed?.Invoke(_pausedAtServer, secs);
        }

        /// <summary>Səhnə dəyişəndə/oyundan çıxanda: vaxtı bərpa et, sürüşdürmə olmadan.</summary>
        public static void ForceResume()
        {
            Paused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        /// <summary>Fasilədən əvvəl gələcəkdə olan son tarixi fasilə müddəti qədər irəli çəkir.</summary>
        public static double Shift(double deadline, double pausedAt, double secs) => deadline > pausedAt ? deadline + secs : deadline;
    }
}
