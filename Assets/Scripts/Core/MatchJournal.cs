// Karantin Azərbaycan - cari matçın nəticəsini telefona hissə-hissə yazır: hər raund, tətbiq arxa fona keçəndə, oyundan çıxanda
// və hostla əlaqə kəsiləndə. Əvvəl nəticə yalnız oyun sonu ekranında yazılırdı - tətbiq bağlansa bütün oyun itirdi.
// Dəyərlər matçın əvvəlindən cəmdir; bura yalnız əvvəl yazılandan fərqi əlavə edir.
using UnityEngine;

namespace BakuQuarantine.Core
{
    public static class MatchJournal
    {
        static bool _open, _ranked, _counted, _late;
        static string _map;
        static int _round, _kills, _heads, _downs, _revives;
        static Records.Best _bestBefore;

        /// <summary>Bu matçda xəritənin rekordu təzələnib.</summary>
        public static bool NewRecord { get; private set; }
        /// <summary>Matçdan əvvəlki rütbə (oyun sonunda artımı göstərmək üçün).</summary>
        public static int RankBefore { get; private set; }
        public static Records.Best BestBefore => _bestBefore;

        /// <summary>Matç başladı (yerli oyunçu yarandı). lateRound - oyun gedərkən qoşulanda həmin anın raundu (0 = əvvəldən).</summary>
        public static void Begin(string map, bool ranked, int lateRound = 0)
        {
            _open = true; _ranked = ranked; _counted = false; _map = map; _late = lateRound > 0;
            _round = lateRound; _kills = _heads = _downs = _revives = 0;
            NewRecord = false; RankBefore = Profile.Rank; _bestBefore = Records.Get(map);
        }

        /// <summary>Saxlanmış oyunun davamı (və ya hostun dəyişməsi): bu dəyərlər artıq yazılıb, təkrar sayılmasın.</summary>
        public static void Resume(int round, int kills, int heads, int downs, int revives)
        {
            _counted = true; _round = round; _kills = kills; _heads = heads; _downs = downs; _revives = revives;
        }

        public static void Commit(int round, int points, int kills, int heads, int downs, int revives)
        {
            if (!_open || !_ranked || round <= 0) return;
            round = Mathf.Max(round, _round);              // Zaman Bombası raundu geri qaytarır: çatılmış raund silinmir
            if (round == _round && kills == _kills && heads == _heads && downs == _downs && revives == _revives) return;
            Profile.AddProgress(!_counted, _late ? 0 : round, Mathf.Max(0, round - _round), Mathf.Max(0, kills - _kills), Mathf.Max(0, heads - _heads),
                Mathf.Max(0, downs - _downs), Mathf.Max(0, revives - _revives), Profile.Today);
            _counted = true; _round = round; _kills = kills; _heads = heads; _downs = downs; _revives = revives;
            if (!_late && Records.Submit(_map, round, points)) NewRecord = true;
        }

        public static void Close() => _open = false;
    }
}
