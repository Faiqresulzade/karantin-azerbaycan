// Karantin Azərbaycan - cari matçın nəticəsini telefona hissə-hissə yazır: hər raund, tətbiq arxa fona keçəndə, oyundan çıxanda
// və hostla əlaqə kəsiləndə. Əvvəl nəticə yalnız oyun sonu ekranında yazılırdı - tətbiq bağlansa bütün oyun itirdi.
// Dəyərlər matçın əvvəlindən cəmdir; bura yalnız əvvəl yazılandan fərqi əlavə edir.
using UnityEngine;

namespace BakuQuarantine.Core
{
    public static class MatchJournal
    {
        static bool _open, _ranked, _counted, _late, _board, _reported;
        static string _map;
        static int _round, _kills, _heads, _downs, _revives, _players;
        static float _began;
        static int _doubled;                // bu matçda artıq ikiqat yazılmış öldürmələr
        static bool _continuing;
        static Records.Best _bestBefore;

        /// <summary>Bu matçda xəritənin rekordu təzələnib.</summary>
        public static bool NewRecord { get; private set; }
        /// <summary>Matçdan əvvəlki rütbə (oyun sonunda artımı göstərmək üçün).</summary>
        public static int RankBefore { get; private set; }
        public static Records.Best BestBefore => _bestBefore;

        /// <summary>Matç sonu videosu: rütbəyə ikinci dəfə yazıla bilən öldürmələr (bu matçda, hələ ikiqat olmayanlar).</summary>
        public static int DoubleLeft => _ranked ? Mathf.Max(0, _kills - _doubled) : 0;
        public static int TakeDouble()
        {
            int n = DoubleLeft;
            Profile.AddRankBonus(n); _doubled = _kills;
            return n;
        }
        /// <summary>Eyni matç video ilə davam edir: ikiqat yazılanlar bir də sayılmasın.</summary>
        public static void KeepDoubled() => _continuing = true;

        /// <summary>Matç başladı (yerli oyunçu yarandı). lateRound - oyun gedərkən qoşulanda həmin anın raundu (0 = əvvəldən);
        /// board - nəticə liderlər cədvəlinə düşə bilər (video ilə davam etdirilən matç düşmür).</summary>
        public static void Begin(string map, bool ranked, int lateRound = 0, bool board = true, int players = 1)
        {
            _open = true; _ranked = ranked; _counted = false; _map = map; _late = lateRound > 0; _board = board; _reported = false; _players = players;
            _round = lateRound; _kills = _heads = _downs = _revives = 0; _began = Time.realtimeSinceStartup;
            if (!_continuing) _doubled = 0;
            _continuing = false;
            NewRecord = false; RankBefore = Profile.Rank; _bestBefore = Records.Get(map);
            PerfGovernor.ResetAverage();
            Services.Event("match_start", "map", map, "players", players.ToString(), "ranked", ranked ? "1" : "0", "late", lateRound.ToString());
        }

        /// <summary>Saxlanmış oyunun davamı (və ya hostun dəyişməsi): bu dəyərlər artıq yazılıb, təkrar sayılmasın.</summary>
        public static void Resume(int round, int kills, int heads, int downs, int revives)
        {
            _counted = true; _round = round; _kills = kills; _heads = heads; _downs = downs; _revives = revives;
            _doubled = Mathf.Min(_doubled, kills);
        }

        /// <summary>Fərqi yaddaşa əlavə edir. Diskə yazmır: PlayerPrefs.Save zəif telefonda kadr dondurur, ona görə çağıran hadisədə bir dəfə
        /// yazır - yeni raund, arxa fon, çıxış (PlayerStats) və matçın sonu (Finish).</summary>
        public static void Commit(int round, int points, int kills, int heads, int downs, int revives)
        {
            if (!_open || round <= 0) return;
            round = Mathf.Max(round, _round);              // Zaman Bombası raundu geri qaytarır: çatılmış raund silinmir
            if (round == _round && kills == _kills && heads == _heads && downs == _downs && revives == _revives) return;
            if (_ranked)
                Profile.AddProgress(!_counted, _late ? 0 : round, Mathf.Max(0, round - _round), Mathf.Max(0, kills - _kills), Mathf.Max(0, heads - _heads),
                    Mathf.Max(0, downs - _downs), Mathf.Max(0, revives - _revives), Profile.Today);
            _counted = true; _round = round; _kills = kills; _heads = heads; _downs = downs; _revives = revives;
            if (!_ranked || _late) return;
            if (Records.Submit(_map, round, points)) NewRecord = true;
            if (_board) Services.Board(_map, round);
        }

        /// <summary>Oyun sona çatdı (nəticə artıq Commit ilə yazılıb).</summary>
        public static void Finish(bool win) { Report(win ? "win" : "dead"); Profile.Save(); }

        public static void Close() { Report("left"); _open = false; }

        // anonim statistika: matçın yekunu və orta kadr sürəti
        static void Report(string result)
        {
            if (!_open || _reported) return;
            _reported = true;
            Services.Event("match_end", "map", _map, "result", result, "round", _round.ToString(), "minutes", Mathf.RoundToInt((Time.realtimeSinceStartup - _began) / 60f).ToString(),
                "players", _players.ToString(), "kills", _kills.ToString(), "downs", _downs.ToString(), "fps", Mathf.RoundToInt(PerfGovernor.Average).ToString(),
                "tier", QualitySettings.names[QualitySettings.GetQualityLevel()], "lang", Loc.Lang.ToString());
        }
    }
}
