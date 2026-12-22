// Karantin Azərbaycan - daimi üstünlüklər (BO2 persistent upgrades): oyunda müəyyən işi görəndə açılır, növbəti oyunlarda
// da qalır, bəziləri müəyyən hadisə ilə itir və yenidən qazanılır. Hesabı server aparır (PlayerStats.Profile.cs).
using BakuQuarantine.Core;

namespace BakuQuarantine.Core
{
    public static class PermaPerks
    {
        public const int Reviver = 0, Armor = 1, Marksman = 2, Carpenter = 3, Avenger = 4, Lander = 5, CashBack = 6, Keeper = 7,
                         Lucky = 8, Rookie = 9, HalfOff = 10, Sniper = 11, Pistolero = 12, Builder = 13;
        public const int Count = 14;
        static readonly int[] Goals = { 17, 3, 100, 74, 2, 5, 15, 3, 10, 10, 2, 40, 80, 6 };

        public static int Goal(int i) => Goals[i];
        public static bool Has(int mask, int i) => (mask & (1 << i)) != 0;
        public static string Name(int i) => Loc.Get("pp" + i);
        public static string How(int i) => Loc.Format("pp" + i + "_how", Goals[i]);
        public static string Effect(int i) => Loc.Get("pp" + i + "_fx");
    }
}
