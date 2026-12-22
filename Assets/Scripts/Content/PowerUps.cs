// Baku Quarantine - power-up-lar (BO2 mexanikası, yerli adlar). Düşmə qaydası BO2 kimidir:
// komandanın ümumi xalı hədd keçəndə növbəti öldürmədə düşür (hədd 2000, hər dəfə ×1.14), üstəlik 2% təsadüfi şans,
// raundda maksimum 4. Növlər qarışdırılmış dövrə ilə gəlir.
using System.Collections.Generic;
using UnityEngine;

namespace BakuQuarantine.Core
{
    public enum PowerUpKind : byte { MaxAmmo, InstaKill, DoublePoints, Nuke, Carpenter, FireSale, ZombieBlood, BonusPoints }

    public static class PowerUps
    {
        public const int Count = 8;
        public static readonly string[] Keys = { "maxammo", "instakill", "doublepoints", "nuke", "carpenter", "firesale", "zombieblood", "bonuspoints" };
        public static readonly string[] NameAz = { "Tam Patron", "Ani Ölüm", "Qoşa Xal", "Bomba", "Dülgər", "Ucuz Bazar", "Zombi Qanı", "Xal Kisəsi" };
        public static readonly string[] NameEn = { "Full Ammo", "One Shot", "Double Score", "Blast", "Carpenter", "Clearance Sale", "Zombie Blood", "Point Stash" };
        public static readonly Color[] Colors =
        {
            new Color(0.95f, 0.85f, 0.3f), new Color(0.9f, 0.9f, 0.95f), new Color(0.3f, 0.9f, 0.4f),
            new Color(1f, 0.45f, 0.15f), new Color(0.75f, 0.55f, 0.3f), new Color(1f, 0.3f, 0.3f),
            new Color(0.7f, 0.05f, 0.05f), new Color(0.95f, 0.75f, 0.2f),
        };

        public static string Name(PowerUpKind k) => Loc.IsEnglish ? NameEn[(int)k] : NameAz[(int)k];
        public static bool IsTimed(PowerUpKind k) => k == PowerUpKind.InstaKill || k == PowerUpKind.DoublePoints || k == PowerUpKind.FireSale || k == PowerUpKind.ZombieBlood;

        /// <summary>BO2: power-up dövrəsi - bütün növlər qarışdırılır, biri bitəndə yenisi qarışdırılır.</summary>
        public class Cycle
        {
            readonly List<PowerUpKind> _bag = new List<PowerUpKind>();
            int _i;

            public PowerUpKind Next(System.Func<PowerUpKind, bool> allowed)
            {
                for (int guard = 0; guard < Count * 3; guard++)
                {
                    if (_i >= _bag.Count) Refill();
                    var k = _bag[_i++];
                    if (allowed == null || allowed(k)) return k;
                }
                return PowerUpKind.DoublePoints;
            }

            void Refill()
            {
                _bag.Clear(); _i = 0;
                for (int k = 0; k < Count; k++) _bag.Add((PowerUpKind)k);
                for (int k = _bag.Count - 1; k > 0; k--) { int j = Random.Range(0, k + 1); (_bag[k], _bag[j]) = (_bag[j], _bag[k]); }
            }
        }
    }

    /// <summary>Atılan avadanlıq: öldürücü (qumbara) və taktiki (sirena - zombiləri cəlb edib partlayır).</summary>
    public enum ThrowableKind : byte { Frag, Decoy, Semtex, Emp, Claymore, Axe, TimeBomb }

    public static class Equipment
    {
        public static string Name(ThrowableKind k) => k switch
        {
            ThrowableKind.Frag => Loc.Get("frag"), ThrowableKind.Semtex => Loc.Get("semtex"), ThrowableKind.Emp => Loc.Get("emp"),
            ThrowableKind.Claymore => Loc.Get("claymore"), ThrowableKind.Axe => Loc.Get("axe"), ThrowableKind.TimeBomb => Loc.Get("timebomb"), _ => Loc.Get("decoy"),
        };
    }
}
