// Baku Quarantine - hər xəritə üçün ən yaxşı nəticə (telefonda saxlanır): ən yüksək raund və həmin oyundakı xal.
// Raund bərabərdirsə daha çox xal rekord sayılır. Oyun sonu ekranı Submit edir, menyu Get ilə göstərir.
using UnityEngine;

namespace BakuQuarantine.Core
{
    public static class Records
    {
        public struct Best { public int Round, Points; public bool Any => Round > 0; }

        static string K(string map, string f) => $"bq_best_{f}_{map}";

        public static Best Get(string mapKey) => new Best
        {
            Round = PlayerPrefs.GetInt(K(mapKey, "round"), 0),
            Points = PlayerPrefs.GetInt(K(mapKey, "points"), 0),
        };

        /// <summary>Yeni rekorddursa yadda saxlayır və true qaytarır (diskə MatchJournal.Commit-i çağıran yazır).</summary>
        public static bool Submit(string mapKey, int round, int points)
        {
            if (round <= 0) return false;
            var b = Get(mapKey);
            bool better = round > b.Round || (round == b.Round && points > b.Points);
            if (!better) return false;
            PlayerPrefs.SetInt(K(mapKey, "round"), round);
            PlayerPrefs.SetInt(K(mapKey, "points"), points);
            return true;
        }
    }
}
