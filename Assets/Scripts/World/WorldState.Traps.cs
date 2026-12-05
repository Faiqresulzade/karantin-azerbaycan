// Karantin Azərbaycan - tələlərin şəbəkə vəziyyəti (ElectricTrap): aktivlik və soyuma son tarixləri (server vaxtı).
using Unity.Netcode;

namespace BakuQuarantine.World
{
    public partial class WorldState
    {
        public NetworkList<double> TrapEnd, TrapReadyAt;

        public bool TrapActive(int i) => IsSpawned && TrapEnd != null && i >= 0 && i < TrapEnd.Count && TrapEnd[i] > Now;
        public bool TrapReady(int i) => !IsSpawned || TrapReadyAt == null || i < 0 || i >= TrapReadyAt.Count || TrapReadyAt[i] <= Now;

        public void ServerActivateTrap(int i, float active, float cooldown)
        {
            if (!IsServer || i < 0 || i >= TrapEnd.Count) return;
            TrapEnd[i] = Now + active;
            TrapReadyAt[i] = Now + active + cooldown;
        }

        void InitTraps()
        {
            TrapEnd.Clear(); TrapReadyAt.Clear();
            foreach (var t in ElectricTrap.All) { TrapEnd.Add(0); TrapReadyAt.Add(0); }
        }

        void ShiftTraps(double at, double secs)
        {
            for (int i = 0; i < TrapEnd.Count; i++)
            {
                TrapEnd[i] = Core.GamePause.Shift(TrapEnd[i], at, secs);
                TrapReadyAt[i] = Core.GamePause.Shift(TrapReadyAt[i], at, secs);
            }
        }
    }
}
