// Karantin Azərbaycan - EMP qumbarasının mühitə təsiri (BO2): radiusdakı içki maşınları müddətli sönür, həmin içkilərin
// effekti hər kəsdə dayanır (tək oyunda Dirilmə İçkisi istisna), fırlanan sandıq və işləyən gücləndirici dayanır,
// yerdəki bonuslar və sirenalar yox olur, radiusdakı oyunçunun HUD-u qısa müddət sönür.
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Player;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.World
{
    public partial class WorldState
    {
        /// <summary>EMP ilə söndürülmüş içki maşınları (içki bitmask-ı).</summary>
        public readonly NetworkVariable<int> EmpPerks = new NetworkVariable<int>(0);
        readonly double[] _empUntil = new double[Perks.Count];

        public bool PerkEmped(int perk) => IsSpawned && perk >= 0 && (EmpPerks.Value & (1 << perk)) != 0;

        public void ServerEmp(Vector3 pos)
        {
            if (!IsServer) return;
            float r2 = GameConfig.EmpPerkRadius * GameConfig.EmpPerkRadius;
            bool solo = PlayerHealth.All.Count <= 1;
            foreach (var it in Interactable.All)
            {
                if (it == null || (it.transform.position - pos).sqrMagnitude > r2) continue;
                if (it is PerkMachine pm)
                {
                    if (pm.Perk < 0 || pm.Perk >= Perks.Count || (solo && pm.Perk == Perks.Revive)) continue;
                    _empUntil[pm.Perk] = Now + GameConfig.EmpPerkOffTime;
                    EmpPerks.Value |= 1 << pm.Perk;
                    foreach (var p in PlayerHealth.All) p.ServerSuspendPerk(pm.Perk, true);
                }
                else if (it is MysteryBoxSpot box && BoxSpot.Value == box.Location && (Box.Value == BoxPhase.Spinning || Box.Value == BoxPhase.Result))
                {
                    Box.Value = BoxPhase.Idle; BoxSpot.Value = -1; BoxWeapon.Value = -1; BoxUser.Value = ulong.MaxValue; _pendingTeddy = false;
                }
                else if (it is PackAPunch && Pap.Value == PapPhase.Working)
                {
                    // silah itmir: gücləndirilməmiş halda sahibinə qayıdır
                    var owner = PlayerHealth.ForClient(PapUser.Value);
                    var ows = owner != null ? owner.GetComponent<WeaponSystem>() : null;
                    if (ows != null) { if (PapAttach.Value != 0) ows.GrantRepackRpc(PapWeapon.Value, _papOldAttach); else ows.GrantWeaponRpc(PapWeapon.Value, false); }
                    Pap.Value = PapPhase.Idle; PapWeapon.Value = -1; PapUser.Value = ulong.MaxValue;
                }
            }
            foreach (var p in Pickup.All.ToArray())
                if (p != null && p.IsSpawned && p.Type.Value == PickupType.PowerUp && (p.transform.position - pos).sqrMagnitude < r2) p.NetworkObject.Despawn(true);
            foreach (var g in PlacedGadget.Active.ToArray())
                if (g != null && g.Kind.Value != Gadget.Shield && (g.transform.position - pos).sqrMagnitude < r2) g.ServerBreak();
            foreach (var d in Throwable.ActiveDecoys.ToArray())
                if (d != null && d.IsSpawned && (d.transform.position - pos).sqrMagnitude < r2) d.NetworkObject.Despawn(true);
            foreach (var p in PlayerHealth.All)
                if (p.IsAlive && Vector3.Distance(p.transform.position + Vector3.up, pos) < GameConfig.EmpRadius * 0.6f) p.EmpHudRpc(GameConfig.EmpHudTime);
        }

        void TickEmp()
        {
            if (EmpPerks.Value == 0) return;
            for (int k = 0; k < _empUntil.Length; k++)
            {
                if ((EmpPerks.Value & (1 << k)) == 0 || Now < _empUntil[k]) continue;
                EmpPerks.Value &= ~(1 << k);
                foreach (var p in PlayerHealth.All) p.ServerSuspendPerk(k, false);
            }
        }

        void ShiftEmp(double at, double secs)
        {
            for (int k = 0; k < _empUntil.Length; k++) _empUntil[k] = GamePause.Shift(_empUntil[k], at, secs);
        }

        /// <summary>Test: EMP müddətini dərhal bitir (server).</summary>
        public void ServerEndEmp() { if (IsServer) { for (int k = 0; k < _empUntil.Length; k++) _empUntil[k] = 0; TickEmp(); } }
    }
}
