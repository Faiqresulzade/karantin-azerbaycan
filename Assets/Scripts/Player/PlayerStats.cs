// Baku Quarantine - oyunçu xalı və statistikası (server yazır). Qoşa Xal power-up-ı burada tətbiq olunur.
using System.Collections.Generic;
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public class PlayerStats : NetworkBehaviour
    {
        public static readonly List<PlayerStats> All = new List<PlayerStats>();
        public static PlayerStats Local { get; private set; }

        public readonly NetworkVariable<int> Points = new NetworkVariable<int>(GameConfig.StartPoints);
        public readonly NetworkVariable<int> Earned = new NetworkVariable<int>(0);     // ümumi qazanılan (power-up həddi)
        public readonly NetworkVariable<int> Kills = new NetworkVariable<int>(0);
        public readonly NetworkVariable<int> Headshots = new NetworkVariable<int>(0);
        public readonly NetworkVariable<int> Revives = new NetworkVariable<int>(0);
        public readonly NetworkVariable<int> Downs = new NetworkVariable<int>(0);
        public readonly NetworkVariable<int> DoorsBought = new NetworkVariable<int>(0);
        public readonly NetworkVariable<int> BoardsRepaired = new NetworkVariable<int>(0);

        /// <summary>Bu raundda barrikada bərpasından qazanılan xal (BO2 limiti).</summary>
        public int RebuildPointsThisRound { get; set; }

        public event System.Action<bool> OnPurchase;
        public event System.Action OnHitmarker;

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            if (IsOwner)
            {
                Local = this;
                Points.OnValueChanged += (o, n) => { if (n > o) GameEvents.LocalPoints(n - o); };
            }
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            if (Local == this) Local = null;
        }

        public static PlayerStats ForClient(ulong id) => All.FirstOrDefault(s => s.OwnerClientId == id);
        public static int TeamEarned => All.Sum(s => s.Earned.Value);

        /// <summary>Server: xal əlavə et (Qoşa Xal aktivdirsə 2×). Nəticə 10-a yuvarlaqlaşdırılır.</summary>
        public void AddPoints(int p, bool allowMultiplier = true)
        {
            if (!IsServer || p <= 0) return;
            var gs = GameStateManager.Instance;
            if (allowMultiplier && gs != null && gs.DoublePointsActive) p *= 2;
            Points.Value += p;
            Earned.Value += p;
        }

        public bool TrySpend(int cost)
        {
            if (!IsServer || cost < 0 || Points.Value < cost) return false;
            Points.Value -= cost;
            return true;
        }

        /// <summary>Yıxılma/ölüm cəzası (faiz, 10-a yuvarlaqlaşdırılır).</summary>
        public void LosePoints(float frac)
        {
            if (!IsServer) return;
            int loss = Mathf.RoundToInt(Points.Value * frac / 10f) * 10;
            Points.Value = Mathf.Max(0, Points.Value - loss);
        }

        [Rpc(SendTo.Owner)]
        public void InteractResultRpc(bool ok)
        {
            ProcAudio.PlayUi(ok ? ProcAudio.Purchase() : ProcAudio.Denied(), 0.8f);
            OnPurchase?.Invoke(ok);
            GameEvents.LocalPurchase(ok);
        }

        [Rpc(SendTo.Owner)]
        public void HitConfirmRpc(bool lethal)
        {
            ProcAudio.PlayUi(ProcAudio.Hitmarker(), lethal ? 0.8f : 0.6f);
            OnHitmarker?.Invoke();
            GameEvents.LocalHitmarker(lethal);
        }
    }
}
