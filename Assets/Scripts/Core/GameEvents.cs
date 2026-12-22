// Baku Quarantine - yerli (hər peer-də) oyun hadisələri. Sistemlər (HUD, səs, personaj danışığı, statistika)
// bir-birindən asılı olmadan buradan xəbər alır. Server hadisələri RPC ilə hər peer-ə çatdırılır və burada qaldırılır.
// Abunə olan obyekt OnDestroy-da abunəlikdən çıxmalıdır.
using System;
using UnityEngine;

namespace BakuQuarantine.Core
{
    public static class GameEvents
    {
        public static event Action<int> OnRoundStarted;                 // raund
        public static event Action<int> OnRoundEnded;                   // raund
        public static event Action<string, int> OnAnnounce;             // Loc açarı + rəqəm
        public static event Action<PowerUpKind, Vector3> OnPowerUpSpawned;
        public static event Action<PowerUpKind, ulong> OnPowerUpGrabbed; // növ, götürən
        public static event Action<int> OnLocalPerk;                    // yerli oyunçunun aldığı içki
        public static event Action<int, bool> OnLocalWeapon;            // silah id, gücləndirilmiş
        public static event Action<bool> OnLocalPurchase;               // alış uğurlu?
        public static event Action<int> OnLocalPoints;                  // +xal (popup)
        public static event Action<bool> OnLocalHitmarker;              // true = öldürücü
        public static event Action<ulong> OnPlayerDowned;
        public static event Action<ulong> OnPlayerRevived;
        public static event Action<ulong> OnPlayerDied;
        public static event Action<int> OnDoorOpened;
        public static event Action<int> OnBoxMoved;                     // yeni yer indeksi
        public static event Action<Vector3, float> OnExplosion;         // mövqe, radius
        public static event Action<string, ulong> OnVoiceLine;          // danışıq hadisəsi açarı, kim üçün
        public static event Action<MatchResult> OnMatchEnded;
        public static event Action<string, Color, string> OnSubtitle;       // danışan, rəng, mətn
        public static event Action<string> OnNotice;                        // hazır mətn (qoşuldu/çıxdı və s.)

        public static event Action OnSecretMusic;                          // gizli narların üçü də tapıldı
        public static event Action<int> OnTimeTravel;                      // Zaman Bombası: qayıdılan raund

        public static void RoundStarted(int r) => OnRoundStarted?.Invoke(r);
        public static void RoundEnded(int r) => OnRoundEnded?.Invoke(r);
        public static void Announce(string key, int arg) => OnAnnounce?.Invoke(key, arg);
        public static void PowerUpSpawned(PowerUpKind k, Vector3 p) => OnPowerUpSpawned?.Invoke(k, p);
        public static void PowerUpGrabbed(PowerUpKind k, ulong by) => OnPowerUpGrabbed?.Invoke(k, by);
        public static void LocalPerk(int perk) => OnLocalPerk?.Invoke(perk);
        public static void LocalWeapon(int id, bool upg) => OnLocalWeapon?.Invoke(id, upg);
        public static void LocalPurchase(bool ok) => OnLocalPurchase?.Invoke(ok);
        public static void LocalPoints(int p) => OnLocalPoints?.Invoke(p);
        public static void LocalHitmarker(bool lethal) => OnLocalHitmarker?.Invoke(lethal);
        public static void PlayerDowned(ulong id) => OnPlayerDowned?.Invoke(id);
        public static void PlayerRevived(ulong id) => OnPlayerRevived?.Invoke(id);
        public static void PlayerDied(ulong id) => OnPlayerDied?.Invoke(id);
        public static void DoorOpened(int i) => OnDoorOpened?.Invoke(i);
        public static void BoxMoved(int i) => OnBoxMoved?.Invoke(i);
        public static void Explosion(Vector3 p, float r) => OnExplosion?.Invoke(p, r);
        public static void VoiceLine(string key, ulong who) => OnVoiceLine?.Invoke(key, who);
        public static void MatchEnded(MatchResult r) => OnMatchEnded?.Invoke(r);
        public static void Subtitle(string who, Color c, string text) => OnSubtitle?.Invoke(who, c, text);
        public static void Notice(string text) => OnNotice?.Invoke(text);
        public static void SecretMusic() => OnSecretMusic?.Invoke();
        public static void TimeTravel(int round) => OnTimeTravel?.Invoke(round);
    }
}
