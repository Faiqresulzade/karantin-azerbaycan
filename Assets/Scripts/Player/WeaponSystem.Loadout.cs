// Karantin Azərbaycan - oyunçunun bütün silah və avadanlığının surəti (int massivi) və bərpası: MatchSnapshot üçün.
// Patron yalnız sahibin telefonunda sayılır, ona görə client onu vaxtaşırı hosta bildirir.
using BakuQuarantine.Core;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public partial class WeaponSystem
    {
        // 0-2 yuvalar, 3 aktiv, 4 gücləndirmə maskası, 5 əlavələr, 6-11 (daraq, ehtiyat) × 3, 12 bayraqlar, 13-17 qumbara/taktiki/mina
        const int LoadoutSize = 24;
        const int FlagBowie = 1, FlagKastet = 2, FlagClaymore = 4, FlagTactical = 8, FlagAxe = 16;

        int[] _reported;            // server: clientin son bildirdiyi patron (6) + bayraq
        int[] _sent; float _reportAt;

        /// <summary>Server: indiki dəst. Uzaq oyunçunun patronu son bildirişdəndir.</summary>
        public int[] CaptureLoadout()
        {
            var a = new int[LoadoutSize];
            a[0] = Slot0.Value; a[1] = Slot1.Value; a[2] = Slot2.Value; a[3] = Active.Value; a[4] = UpgradeMask.Value; a[5] = AttachPacked.Value;
            var am = IsOwner ? AmmoReport() : _reported;
            for (int i = 0; i < 6; i++) a[6 + i] = am != null ? am[i] : -1;
            a[12] = (HasBowie.Value ? FlagBowie : 0) | (HasKastet.Value ? FlagKastet : 0) | (HasClaymore.Value ? FlagClaymore : 0) | (HasAxe.Value ? FlagAxe : 0) | (am != null ? am[6] : 0);
            a[13] = Lethal.Value; a[14] = LethalKind.Value; a[15] = Tactical.Value; a[16] = TacticalKind.Value; a[17] = Mines.Value;
            return a;
        }

        int[] AmmoReport()
        {
            var r = new int[7];
            for (int i = 0; i < 3; i++)
            {
                int w = SlotWeapon(i);
                r[i * 2] = w >= 0 ? Ammo(w).clip : 0; r[i * 2 + 1] = w >= 0 ? Ammo(w).reserve : 0;
            }
            r[6] = _ownsTactical ? FlagTactical : 0;
            return r;
        }

        void TickAmmoReport()
        {
            if (IsServer || Time.time < _reportAt) return;
            _reportAt = Time.time + 4f;
            var r = AmmoReport();
            if (_sent != null) { bool same = true; for (int i = 0; i < r.Length; i++) if (r[i] != _sent[i]) { same = false; break; } if (same) return; }
            _sent = r;
            AmmoReportRpc(r);
        }

        [Rpc(SendTo.Server)]
        void AmmoReportRpc(int[] r) { if (r != null && r.Length == 7) _reported = r; }

        [Rpc(SendTo.Owner)]
        public void RestoreFullRpc(int[] a)
        {
            if (a == null || a.Length < 18) return;
            Slot0.Value = a[0] >= 0 ? a[0] : Weapons.StartPistol; Slot1.Value = a[1]; Slot2.Value = a[2];
            UpgradeMask.Value = a[4]; AttachPacked.Value = a[5]; Active.Value = SlotWeapon(a[3]) >= 0 ? a[3] : 0;
            _ammo.Clear(); _lastStandUpgraded = false; _stashId = -1;
            for (int i = 0; i < 3; i++)
            {
                int w = SlotWeapon(i);
                if (w < 0) continue;
                Refill(w, false);
                if (a[6 + i * 2] < 0) continue;                                    // patron bilinmir: dolu
                var m = Ammo(w); m.clip = Mathf.Clamp(a[6 + i * 2], 0, m.clip); m.reserve = Mathf.Clamp(a[7 + i * 2], 0, m.reserve);
            }
            HasBowie.Value = (a[12] & FlagBowie) != 0; HasKastet.Value = (a[12] & FlagKastet) != 0; HasClaymore.Value = (a[12] & FlagClaymore) != 0; _ownsTactical = (a[12] & FlagTactical) != 0;
            HasAxe.Value = (a[12] & FlagAxe) != 0; _axeOut = false; _axeCharging = false;
            Lethal.Value = a[13]; LethalKind.Value = (byte)a[14]; Tactical.Value = a[15]; TacticalKind.Value = (byte)a[16]; Mines.Value = a[17];
            _reloadEnd = 0; _cooking = false; _switchUntil = Time.time + 0.45f;
        }

        /// <summary>Surətdəki boş yuvaya silah əlavə edir (gücləndiricidə qalmış silah), patronu dolu sayılır.</summary>
        public static void AddToLoadout(int[] a, int weapon, bool upgraded, int attach)
        {
            if (a == null || a.Length < 18) return;
            for (int i = 0; i < 3; i++)
            {
                if (a[i] >= 0) continue;
                a[i] = weapon; a[6 + i * 2] = -1;
                if (upgraded) a[4] |= 1 << weapon;
                a[5] = WithAttach(a[5], i, (Attachment)attach);
                return;
            }
        }
    }
}
