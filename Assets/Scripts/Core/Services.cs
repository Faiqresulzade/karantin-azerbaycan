// Karantin Azərbaycan - xarici xidmətlərin qapısı: mükafatlı video reklam (AdMob), liderlər cədvəli (Play Games), anonim statistika və
// çökmə hesabatı (Firebase). Java tərəfi (tools/android/*.java) APK-ya yalnız açarları olanda qatılır (ci/services.id,
// google-services.json; bax Assets/Editor/Setup/AndroidServices.cs). Açar yoxdursa sinif də yoxdur və bura susur: qalan kod yoxlamır.
// Reklam yalnız oyunçu özü düyməni basanda açılır, oyunu heç vaxt kəsmir.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BakuQuarantine.Core
{
    public sealed class Services : MonoBehaviour
    {
        static Services _i;
        /// <summary>Bu build-də reklam / anonim statistika / liderlər cədvəli var.</summary>
        public static bool HasAds { get; private set; }
        public static bool HasStats { get; private set; }
        public static bool HasBoards { get; private set; }

        static bool _adsStarted, _adReady, _statsOn, _simulated;
        static Action<bool> _adDone; static string _adPlace = "";
        static readonly List<(string name, string[] kv)> _waiting = new List<(string, string[])>();
        static int _errors; static string _lastError = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (_i != null) return;
            var go = new GameObject("BqServices");                    // ad Java tərəfində yazılıb (UnitySendMessage)
            DontDestroyOnLoad(go);
            _i = go.AddComponent<Services>();
#if UNITY_ANDROID && !UNITY_EDITOR
            HasAds = Load("BqAds", out _ads); HasStats = Load("BqFirebase", out _fb); HasBoards = Load("BqGames", out _games);
            if (HasBoards) Try("Play Games", () => _games.CallStatic("init", Act));
            if (HasStats) { ApplyStats(); Application.logMessageReceived += OnLog; }
            if (HasAds || HasStats || HasBoards) Debug.Log($"[BQ] Xidmətlər: reklam {HasAds}, statistika {HasStats}, cədvəl {HasBoards}");
#endif
            GameEvents.OnAnnounce += OnAnnounce;
        }

        // ================================================================ reklam
        /// <summary>Video hazırdır - düymə göstərilə bilər.</summary>
        public static bool AdReady => HasAds && _adReady && _adDone == null;

        /// <summary>Reklamı yükləməyə başlayır. İlk matçı bitirməmiş oyunçuya reklam və razılıq pəncərəsi göstərilmir.</summary>
        public static void StartAds()
        {
            if (!HasAds || _adsStarted || Profile.Matches < 1) return;
            _adsStarted = true;
#if UNITY_ANDROID && !UNITY_EDITOR
            Try("Reklam", () => _ads.CallStatic("init", Act, ConsentLand));
#endif
        }

        /// <summary>Videonu göstərir. done(true) - sona qədər baxıldı, mükafat verilsin.</summary>
        public static void ShowAd(string place, Action<bool> done)
        {
            if (!AdReady) { done?.Invoke(false); return; }
            _adDone = done; _adPlace = place; _adReady = false;
            if (_simulated) { _i.Invoke(nameof(SimulateReward), 0.2f); return; }
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Try("Reklam", () => _ads.CallStatic("show", Act))) Finish(false);
#endif
        }

        void SimulateReward() { OnAd("reward"); OnAd("ready"); }

        /// <summary>Java-dan gələn xəbər: ready, gone (vaxtı keçdi), reward, closed (yarımçıq bağlandı), failed.</summary>
        public void OnAd(string what)
        {
            switch (what)
            {
                case "ready": _adReady = true; break;
                case "gone": _adReady = false; break;
                default: _adReady = false; Finish(what == "reward"); break;
            }
        }

        static void Finish(bool ok)
        {
            var d = _adDone; _adDone = null;
            Event("ad_reward", "place", _adPlace, "done", ok ? "1" : "0");
            d?.Invoke(ok);
        }

        /// <summary>Razılıq tələb edən ölkədə oyunçu reklam seçimini sonra da dəyişə bilməlidir (Ayarlar).</summary>
        public static bool AdPrivacyRow => HasAds && ConsentLand;

        public static void AdPrivacy()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (HasAds) Try("Razılıq", () => _ads.CallStatic("privacy", Act));
#endif
        }

        // ---- banka bonus: gündə bir neçə dəfə
        public static int BankAdsLeft => PlayerPrefs.GetInt("bq_ad_day", 0) == Profile.Today ? Mathf.Max(0, GameConfig.AdBankPerDay - PlayerPrefs.GetInt("bq_ad_n", 0)) : GameConfig.AdBankPerDay;

        public static void TakeBankBonus()
        {
            if (BankAdsLeft <= 0) return;
            int used = GameConfig.AdBankPerDay - BankAdsLeft;
            PlayerPrefs.SetInt("bq_ad_day", Profile.Today); PlayerPrefs.SetInt("bq_ad_n", used + 1);
            Profile.Bank += GameConfig.AdBankPoints;
            Profile.Save();
        }

        // ---- başlanğıc bonusu: video matçdan əvvəl baxılır, növbəti yeni matçın əvvəlində server xalı verir (PlayerStats.Profile)
        public static bool StartBonus
        {
            get => PlayerPrefs.GetInt("bq_ad_start", 0) == 1;
            set { PlayerPrefs.SetInt("bq_ad_start", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        // ================================================================ liderlər cədvəli
        static string BoardKey(string map) => "bq_board_" + map;

        /// <summary>Adi ayarlı oyunda çatılan raund (video ilə davam etdirilən matç sayılmır). Cədvəl olmasa da yadda qalır.</summary>
        public static void Board(string map, int round)
        {
            if (round <= PlayerPrefs.GetInt(BoardKey(map), 0)) return;
            PlayerPrefs.SetInt(BoardKey(map), round);
            SendBoards();
        }

        /// <summary>Ən yaxşı raundları cədvələ göndərir (menyu açılanda və yeni nəticədə; Play Games yalnız yaxşısını saxlayır).</summary>
        public static void SendBoards()
        {
            if (!HasBoards) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            foreach (var m in Maps.All)
            {
                int r = PlayerPrefs.GetInt(BoardKey(m.Key), 0);
                if (r > 0) Try("Cədvəl", () => _games.CallStatic("submit", Act, m.Key, (long)r));
            }
#endif
        }

        /// <summary>Java: Play Games girişi hazırdır.</summary>
        public void OnBoards(string _) => SendBoards();

        public static void ShowBoards()
        {
            if (!HasBoards) return;
            SendBoards();
#if UNITY_ANDROID && !UNITY_EDITOR
            Try("Cədvəl", () => _games.CallStatic("show", Act));
#endif
        }

        // ================================================================ anonim statistika
        const string StatsKey = "bq_stats";                            // 1 - bəli, 0 - yox, yoxdursa hələ soruşulmayıb

        /// <summary>Razılıq tələb edən ölkədə statistika yalnız "bəli" deyəndən sonra işləyir; başqa yerdə ayarlardan söndürülür.</summary>
        public static bool Stats
        {
            get => PlayerPrefs.GetInt(StatsKey, ConsentLand || Turkey ? 0 : 1) == 1;
            set { PlayerPrefs.SetInt(StatsKey, value ? 1 : 0); PlayerPrefs.Save(); ApplyStats(); }
        }

        /// <summary>İlk matçdan sonra bir dəfə soruşulmalıdır.</summary>
        public static bool AskStats => HasStats && !PlayerPrefs.HasKey(StatsKey) && (ConsentLand || Turkey) && Profile.Matches > 0;

        static void ApplyStats()
        {
            _statsOn = HasStats && Stats;
#if UNITY_ANDROID && !UNITY_EDITOR
            Try("Statistika", () => { if (!_fbInit) _statsOn &= _fbInit = _fb.CallStatic<bool>("init", Act, _statsOn); else _fb.CallStatic("collect", _statsOn); });
#endif
            if (_statsOn) { var w = _waiting.ToArray(); _waiting.Clear(); foreach (var e in w) Event(e.name, e.kv); }
            else if (PlayerPrefs.HasKey(StatsKey)) _waiting.Clear();
        }

        /// <summary>Hadisə və "ad, dəyər" cütləri. Ad, telefon və ya yer məlumatı heç vaxt göndərilmir.</summary>
        public static void Event(string name, params string[] kv)
        {
            if (_simulated) SimEvents.Add(name + " " + string.Join(" ", kv));
            if (!HasStats) return;
            if (!_statsOn) { if (!PlayerPrefs.HasKey(StatsKey) && _waiting.Count < 40) _waiting.Add((name, kv)); return; }
#if UNITY_ANDROID && !UNITY_EDITOR
            var rows = new string[kv.Length / 2];
            for (int i = 0; i < rows.Length; i++) rows[i] = kv[i * 2] + "=" + kv[i * 2 + 1];
            Try("Statistika", () => _fb.CallStatic("event", name, rows));
#endif
        }

        static readonly HashSet<string> QuestKeys = new HashSet<string> { "power_on", "gen_done", "seal_full", "axe_got", "torch_done", "defend_done", "gd_built", "extraction", "boss_dead" };
        static void OnAnnounce(string key, int arg) { if (QuestKeys.Contains(key)) Event("quest", "step", key, "map", Maps.Current.Key); }

        // C# istisnaları: hər fərqli səhv bir dəfə, bir açılışda ən çox 12
        static void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Exception || !_statsOn || _errors >= 12 || message == _lastError) return;
            _errors++; _lastError = message;
#if UNITY_ANDROID && !UNITY_EDITOR
            Try("Hesabat", () => _fb.CallStatic("exception", message, stack ?? ""));
#endif
        }

        // ================================================================ məxfilik mətni
        /// <summary>Oyundakı məxfilik ekranı: yalnız bu build-də həqiqətən olan xidmətlər yazılır.</summary>
        public static string PrivacyText()
        {
            var sb = new System.Text.StringBuilder(Loc.Get("pv_head")).Append("\n\n").Append(Loc.Get("pv_local")).Append('\n').Append(Loc.Get("pv_wifi")).Append('\n');
            if (Networking.RelayManager.OnlineAvailable) sb.Append(Loc.Get("pv_online")).Append('\n');
            if (HasBoards) sb.Append(Loc.Get("pv_boards")).Append('\n');
            if (HasStats) sb.Append(Loc.Get("pv_stats")).Append('\n');
            if (HasAds) sb.Append(Loc.Get("pv_ads")).Append('\n');
            sb.Append(Loc.Get(HasAds && HasStats ? "pv_buy" : HasAds ? "pv_none_stats" : HasStats ? "pv_none_ads" : "pv_none"));
            return sb.Append("\n\n").Append(Loc.Get("pv_foot")).ToString();
        }

        // ================================================================ sınaq (redaktor, CI): xidmətlər varmış kimi
        public static readonly List<string> SimEvents = new List<string>();
        public static void Simulate(bool on)
        {
            _simulated = on; HasAds = on; HasBoards = on; HasStats = on; _adReady = on; _statsOn = on; _adDone = null; SimEvents.Clear();
            if (_i == null && Application.isPlaying) Boot();
        }

        // ================================================================ ölkə
        // reklam və statistika üçün əvvəlcədən razılıq tələb edən ölkələr: AİƏ, Böyük Britaniya, İsveçrə
        const string Lands = " at be bg hr cy cz dk ee fi fr de gr hu is ie it li lv lt lu mt nl no pl pt ro sk si es se gb uk ch ";
        static string _land;
        static bool ConsentLand { get { var c = Land; return c.Length == 0 || Lands.Contains(" " + c + " "); } }
        static bool Turkey => Land == "tr";

        /// <summary>İki hərfli ölkə kodu: SIM/şəbəkə, yoxdursa telefonun ayarı; bilinmirsə boş.</summary>
        static string Land
        {
            get
            {
                if (_land != null) return _land;
                _land = "az";
#if UNITY_ANDROID && !UNITY_EDITOR
                _land = "";
                Try("Ölkə", () =>
                {
                    using (var tm = Act.Call<AndroidJavaObject>("getSystemService", "phone")) if (tm != null) _land = tm.Call<string>("getNetworkCountryIso") ?? "";
                    if (_land.Length > 0) return;
                    using var lc = new AndroidJavaClass("java.util.Locale"); using var d = lc.CallStatic<AndroidJavaObject>("getDefault");
                    _land = d.Call<string>("getCountry") ?? "";
                });
                _land = _land.ToLowerInvariant();
#endif
                return _land;
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaClass _ads, _fb, _games; static AndroidJavaObject _act; static bool _fbInit;

        static AndroidJavaObject Act
        {
            get
            {
                if (_act == null) using (var p = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) _act = p.GetStatic<AndroidJavaObject>("currentActivity");
                return _act;
            }
        }

        static bool Load(string cls, out AndroidJavaClass c)
        {
            c = null;
            try { c = new AndroidJavaClass("com.bakuquarantine.services." + cls); return true; }
            catch (Exception) { return false; }                        // bu build-də xidmət yoxdur
        }

        static bool Try(string what, Action a)
        {
            try { a(); return true; }
            catch (Exception e) { Debug.LogWarning("[BQ] " + what + ": " + e.Message); return false; }
        }
#endif
    }
}
