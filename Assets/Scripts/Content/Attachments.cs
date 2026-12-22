// Karantin Azərbaycan - silah əlavələri (BO2: gücləndirilmiş silahı təkrar gücləndirəndə 2000 xala təsadüfi əlavə çıxır,
// hər dəfə başqası ilə əvəzlənir). Silah yuvasında bir bayt kimi saxlanılır; yeni əlavə SONA yazılır.
using System.Collections.Generic;
using UnityEngine;

namespace BakuQuarantine.Core
{
    public enum Attachment : byte { None, Reflex, Optic, Grip, Laser, FastMag, Stock, Fmj }

    public static class Attachments
    {
        static readonly string[] NameAz = { "", "Kollimator", "Optik nişangah", "Ön tutacaq", "Lazer", "Sürətli daraq", "Tənzimlənən qundaq", "Deşici güllə" };
        static readonly string[] NameEn = { "", "Reflex Sight", "Optic Sight", "Foregrip", "Laser Sight", "Fast Mag", "Adjustable Stock", "FMJ" };
        static readonly string[] DescAz = { "", "dəqiq və sürətli nişan", "böyüdücü nişan", "geri təpmə az", "nişansız dəqiq atəş", "tez doldurma", "nişanda sürətli yeriş", "daha çox zombini deşir" };
        static readonly string[] DescEn = { "", "fast, precise aim", "magnified aim", "less recoil", "accurate from the hip", "faster reload", "move fast while aiming", "pierces more zombies" };
        public static string Name(Attachment a) => Loc.IsEnglish ? NameEn[(int)a] : NameAz[(int)a];
        public static string Desc(Attachment a) => Loc.IsEnglish ? DescEn[(int)a] : DescAz[(int)a];

        static readonly Attachment[] Full = { Attachment.Reflex, Attachment.Optic, Attachment.Grip, Attachment.Laser, Attachment.FastMag, Attachment.Stock, Attachment.Fmj };
        static readonly Attachment[] Shotgun = { Attachment.Reflex, Attachment.Laser, Attachment.FastMag, Attachment.Stock };
        static readonly Attachment[] Sniper = { Attachment.FastMag, Attachment.Stock, Attachment.Fmj, Attachment.Laser };
        static readonly Attachment[] Pistol = { Attachment.Reflex, Attachment.Laser, Attachment.FastMag, Attachment.Fmj };
        static readonly Attachment[] Dual = { Attachment.Laser, Attachment.FastMag, Attachment.Fmj };
        static readonly Attachment[] No = new Attachment[0];

        /// <summary>Silaha uyğun əlavələr. Möcüzə silahlar, qumbaraatanlar və atılan bıçaq əlavə almır (BO2 kimi).</summary>
        public static Attachment[] For(WeaponDef d)
        {
            if (d == null || d.IsWonder || d.Ballistic || d.Class == WeaponClass.Launcher) return No;
            if (d.DualWieldUpg) return Dual;
            switch (d.Class)
            {
                case WeaponClass.Shotgun: return Shotgun;
                case WeaponClass.Sniper: return Sniper;
                case WeaponClass.Pistol: return d.Pellets > 1 ? Dual : Pistol;
                default: return Full;
            }
        }

        public static bool Any(WeaponDef d) => For(d).Length > 0;

        /// <summary>Hazırkından fərqli təsadüfi əlavə.</summary>
        public static Attachment Pick(WeaponDef d, Attachment current)
        {
            var set = For(d);
            if (set.Length == 0) return Attachment.None;
            int i = Random.Range(0, set.Length);
            if (set[i] == current) i = (i + 1) % set.Length;
            return set[i];
        }

        // ---- effektlər
        public static float HipSpread(Attachment a) => a == Attachment.Laser ? 0.45f : 1f;
        public static float AdsSpread(Attachment a) => a == Attachment.Reflex ? 0.6f : a == Attachment.Optic ? 0.4f : 1f;
        public static float AdsFov(Attachment a) => a == Attachment.Optic ? 0.62f : a == Attachment.Reflex ? 0.92f : 1f;
        public static float AdsRate(Attachment a) => a == Attachment.Reflex ? 1.4f : a == Attachment.Optic ? 0.85f : 1f;
        public static float Recoil(Attachment a) => a == Attachment.Grip ? 0.5f : 1f;
        public static float Reload(Attachment a) => a == Attachment.FastMag ? 0.7f : 1f;
        public static int Pierce(Attachment a) => a == Attachment.Fmj ? 2 : 0;
        /// <summary>Nişan alanda yeriş sürəti əmsalı.</summary>
        public static float AdsMove(Attachment a) => a == Attachment.Stock ? 0.95f : GameConfig.AdsSpeedMul;
    }
}
