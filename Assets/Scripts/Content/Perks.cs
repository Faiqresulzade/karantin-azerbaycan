// Baku Quarantine - içkilər (BO2 Perk-a-Cola mexanikası, yerli adlar). Oyunçuda bitmask (PerkMask) kimi saxlanılır,
// limit 4 (GameConfig.MaxPerks). Yıxılanda hamısı itir. İd-lər sabitdir, yeni içki SONA əlavə olunur.
using UnityEngine;

namespace BakuQuarantine.Core
{
    public static class Perks
    {
        public const int Armor = 0;      // BO2 Juggernog: 250 can
        public const int Revive = 1;     // Quick Revive: diriltmə 2×, solo özünü diriltmə (3 dəfə, 500)
        public const int Speed = 2;      // Speed Cola: doldurma 2×, barrikada bərpası sürətli
        public const int DoubleTap = 3;  // Double Tap II: atəş sürəti +33%, zərər 2×
        public const int Stamina = 4;    // Stamin-Up: daha sürətli, daha uzun qaçış
        public const int Mule = 5;       // Mule Kick: 3-cü silah
        public const int Deadshot = 6;   // Deadshot: dəqiqlik, nişanda başa kömək
        public const int Tombstone = 7;  // Tombstone: ölüm yerində silah/içki qalır (co-op)
        public const int WhosWho = 8;    // Who's Who: yıxılanda kölgə əkiz doğulur
        public const int Cherry = 9;     // Electric Cherry: doldurmada elektrik dalğası
        public const int Vulture = 10;   // Vulture Aid: zombilərdən patron/xal, divarlardan görmə
        public const int Flopper = 11;   // PhD Flopper: partlayış/düşmə zərəri yoxdur, dalışda partlayış
        public const int Count = 12;

        public static readonly string[] Keys = { "armor", "revive", "speed", "doubletap", "stamina", "mule", "deadshot", "tombstone", "whoswho", "cherry", "vulture", "flopper" };
        public static readonly string[] NameAz = { "Zireh İçkisi", "Dirilmə İçkisi", "Sürət İçkisi", "Qoşa Atəş", "Nəfəs Çayı", "Dəvə Yükü", "Qartal Gözü", "Məzar Daşı", "Kölgə Əkizi", "İldırım Albalısı", "Kərkəs Şərbəti", "Zərbə Dalğası" };
        public static readonly string[] NameEn = { "Armor Brew", "Revive Brew", "Speed Brew", "Twin Fire", "Breath Tea", "Camel Load", "Eagle Eye", "Grave Stone", "Shadow Twin", "Thunder Cherry", "Vulture Brew", "Shockwave" };
        public static readonly string[] DescAz =
        {
            "Daha çox can: 5 zərbəyə tab gətir", "Yoldaşları 2 dəfə sürətli dirilt; tək oyunda özünü dirilt",
            "Doldurma 2 dəfə sürətli", "Atəş sürəti +33%, zərər 2 dəfə", "Daha sürətli və uzun qaç", "Üçüncü silah daşı",
            "Daha dəqiq atəş, nişanda başa yönəl", "Ölsən, silah və içkilər məzar daşında qalır", "Yıxılanda kölgə əkizin doğulur",
            "Doldurarkən və yıxılanda ətrafa elektrik dalğası", "Patron və xal düşür, maşınlar divardan görünür, yaşıl qazda gizlənirsən", "Partlayış və düşmə zərəri yoxdur; dalış partlayışı",
        };
        public static readonly string[] DescEn =
        {
            "More health: survive 5 hits", "Revive allies 2x faster; self-revive in solo", "Reload 2x faster", "+33% fire rate, 2x damage",
            "Run faster and longer", "Carry a third weapon", "Better accuracy, aim snaps to heads", "Keep weapons and perks after death",
            "Spawn a shadow twin when downed", "Electric blast when reloading or going down", "Ammo and point drops, see machines through walls, hide in green gas", "No explosive or fall damage; dive blast",
        };
        public static readonly int[] Cost = { 2500, 1500, 3000, 2000, 2000, 4000, 1500, 2000, 2000, 2000, 3000, 2000 };
        public static readonly Color[] Colors =
        {
            new Color(0.85f, 0.12f, 0.10f), new Color(0.15f, 0.45f, 0.95f), new Color(0.20f, 0.85f, 0.30f), new Color(0.95f, 0.65f, 0.10f),
            new Color(1.00f, 0.85f, 0.25f), new Color(0.35f, 0.75f, 0.25f), new Color(0.45f, 0.45f, 0.50f), new Color(0.40f, 0.30f, 0.22f),
            new Color(0.70f, 0.25f, 0.75f), new Color(0.30f, 0.80f, 1.00f), new Color(0.55f, 0.70f, 0.20f), new Color(0.80f, 0.30f, 0.60f),
        };

        public static bool Has(int mask, int perk) => perk >= 0 && (mask & (1 << perk)) != 0;
        public static int CountOf(int mask)
        {
            int n = 0;
            for (int m = mask; m != 0; m &= m - 1) n++;
            return n;
        }
        public static string Name(int p) => p < 0 || p >= Count ? "" : Loc.IsEnglish ? NameEn[p] : NameAz[p];
        public static string Desc(int p) => p < 0 || p >= Count ? "" : Loc.IsEnglish ? DescEn[p] : DescAz[p];
        public static int CostFor(int perk, bool solo) => perk == Revive && solo ? GameConfig.SoloQuickReviveCost : Cost[perk];

        // ---- effektlər (bir yerdə ki, bütün sistemlər eyni rəqəmləri işlətsin)
        public static float ReloadMul(int mask) => Has(mask, Speed) ? 0.5f : 1f;
        public static float FireRateMul(int mask) => Has(mask, DoubleTap) ? 1.33f : 1f;
        public static float DamageMul(int mask) => Has(mask, DoubleTap) ? 2f : 1f;
        public static float MoveMul(int mask) => Has(mask, Stamina) ? GameConfig.StaminUpSpeedMul : 1f;
        public static float SprintDuration(int mask) => Has(mask, Stamina) ? GameConfig.SprintDurationStaminUp : GameConfig.SprintDuration;
        public static float SpreadMul(int mask) => Has(mask, Deadshot) ? 0.6f : 1f;
        public static int WeaponSlots(int mask) => Has(mask, Mule) ? 3 : 2;
        public static float ReviveTime(int reviverMask) => Has(reviverMask, Revive) ? GameConfig.ReviveTimeQuick : GameConfig.ReviveTime;
        public static float RepairMul(int mask) => Has(mask, Speed) ? 0.5f : 1f;
    }
}
