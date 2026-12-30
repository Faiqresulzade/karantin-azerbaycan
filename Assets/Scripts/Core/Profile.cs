// Karantin Azərbaycan - oyunçunun telefonda saxlanan inkişafı: bank, silah şkafı, daimi üstünlüklər, ümumi statistika, rütbə.
// Matçda hesablama server tərəfdədir (PlayerStats.Profile.cs); telefon yalnız saxlayır və matçın əvvəlində göndərir.
using UnityEngine;

namespace BakuQuarantine.Core
{
    public static class Profile
    {
        static int Get(string k) => PlayerPrefs.GetInt("bq_pf_" + k, 0);
        static void Set(string k, int v) => PlayerPrefs.SetInt("bq_pf_" + k, v);

        public static int Bank { get => Mathf.Clamp(Get("bank"), 0, GameConfig.BankCap); set => Set("bank", Mathf.Clamp(value, 0, GameConfig.BankCap)); }

        // ---- silah şkafı: 0 = boş, əks halda (id+1) | gücləndirilmiş<<8 | əlavə<<16
        public static int Locker { get => Get("locker"); set => Set("locker", value); }
        public static int LockerClip { get => Get("locker_clip"); set => Set("locker_clip", value); }
        public static int LockerReserve { get => Get("locker_res"); set => Set("locker_res", value); }
        public static int PackLocker(int id, bool upgraded, int attach) => (id + 1) | (upgraded ? 1 << 8 : 0) | ((attach & 0xFF) << 16);
        public static int LockerId(int packed) => (packed & 0xFF) - 1;
        public static bool LockerUpgraded(int packed) => (packed & (1 << 8)) != 0;
        public static byte LockerAttach(int packed) => (byte)((packed >> 16) & 0xFF);
        /// <summary>Köhnə və ya pozulmuş qeyd oyunu sındırmasın.</summary>
        public static bool LockerValid(int packed) => packed > 0 && LockerId(packed) >= 0 && LockerId(packed) < Weapons.All.Length;

        // ---- daimi üstünlüklər
        public static int Perma { get => Get("perma"); set => Set("perma", value); }
        public static int PermaProgress(int i) => Get("perma_p" + i);
        public static void SetPermaProgress(int i, int v) => Set("perma_p" + i, v);

        // ---- ümumi statistika
        public static int Kills => Get("kills");
        public static int Headshots => Get("heads");
        public static int Downs => Get("downs");
        public static int Revives => Get("revives");
        public static int Matches => Get("matches");
        public static int Rounds => Get("rounds");
        public static int BestRound => Get("best");
        /// <summary>Matç sonu videosu ilə rütbəyə əlavə yazılan öldürmələr (ümumi statistikaya qarışmır).</summary>
        public static int RankBonus => Get("rank_bonus");
        public static void AddRankBonus(int kills) { if (kills <= 0) return; Set("rank_bonus", RankBonus + kills); Save(); }
        /// <summary>Ardıcıl neçə gün oynanıb (rütbənin yanındakı cızıqlar, ən çox 5).</summary>
        public static int DayStreak => Mathf.Clamp(Get("streak"), 0, 5);

        /// <summary>Cari matçın növbəti hissəsi (MatchJournal): newMatch - matçın ilk yazısı, round - çatılan raund, qalanı fərqlər.
        /// Diskə yazmır - yazan çağırandır (bax MatchJournal.Commit).</summary>
        public static void AddProgress(bool newMatch, int round, int rounds, int kills, int headshots, int downs, int revives, int today)
        {
            if (newMatch) Set("matches", Matches + 1);
            Set("rounds", Rounds + rounds);
            Set("kills", Kills + kills); Set("heads", Headshots + headshots); Set("downs", Downs + downs); Set("revives", Revives + revives);
            if (round > BestRound) Set("best", round);
            int last = Get("day");
            if (today != last) { Set("streak", today == last + 1 ? Mathf.Min(5, Get("streak") + 1) : 1); Set("day", today); }
        }

        public static int Today => (int)(System.DateTime.Now.Date - new System.DateTime(2024, 1, 1)).TotalDays;
        public static void Save() => PlayerPrefs.Save();

        // ---- rütbə (sümük -> kəllə -> qırmalar). Həm ümumi öldürmə, həm ən yaxşı raund lazımdır.
        static readonly int[] RankKills = { 0, 500, 2500, 10000, 25000 }, RankRound = { 0, 10, 15, 20, 30 };
        public static int RankOf(int kills, int best)
        {
            int r = 0;
            for (int i = 1; i < RankKills.Length; i++) if (kills >= RankKills[i] && best >= RankRound[i]) r = i;
            return r;
        }
        public static int Rank => RankOf(Kills + RankBonus, BestRound);
        public static string RankName(int r) => Loc.Get("rank" + r);
        /// <summary>Növbəti rütbənin şərti (sonuncudursa boş).</summary>
        public static string NextRank
        {
            get { int n = Rank + 1; return n >= RankKills.Length ? "" : Loc.Format("rank_next", RankName(n), RankKills[n], RankRound[n]); }
        }
    }
}
