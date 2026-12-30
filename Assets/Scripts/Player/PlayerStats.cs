// Baku Quarantine - oyunçu xalı və statistikası (server yazır). Qoşa Xal power-up-ı burada tətbiq olunur.
using System.Collections.Generic;
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public partial class PlayerStats : NetworkBehaviour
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
        // tapşırıqlar (Challenges): xərclənən xal, tutulan generatorlar (bitmask), götürülən mükafatlar (bitmask)
        public readonly NetworkVariable<int> Spent = new NetworkVariable<int>(0);
        public readonly NetworkVariable<int> GenMask = new NetworkVariable<int>(0);
        public readonly NetworkVariable<byte> Claimed = new NetworkVariable<byte>(0);
        /// <summary>Oyunçunun ləqəbi (boş ola bilər - onda personajın adı göstərilir).</summary>
        public readonly NetworkVariable<Unity.Collections.FixedString32Bytes> Nick = new NetworkVariable<Unity.Collections.FixedString32Bytes>("");
        /// <summary>Server: oyunçunun gizli kodu (PlayerIdentity) - qayıdanda yerini tapmaq üçün.</summary>
        public string Pid { get; set; } = "";
        string _nick;
        /// <summary>Ekranda görünən ad: ləqəb, yoxdursa personaj.</summary>
        public string DisplayName
        {
            get
            {
                if (_nick == null) _nick = PlayerIdentity.Clean(Nick.Value.ToString());
                if (_nick.Length > 0) return _nick;
                var ph = GetComponent<PlayerHealth>();
                return ph != null && ph.Character != null ? ph.Character.Name : "P" + (OwnerClientId + 1);
            }
        }
        /// <summary>Server: oyunçuya bildirilmiş tamamlanmış tapşırıqlar.</summary>
        public int NotifiedChallenges { get; set; }

        /// <summary>Bu raundda barrikada bərpasından qazanılan xal.</summary>
        public int RebuildPointsThisRound { get; set; }

        public event System.Action<bool> OnPurchase;
        public event System.Action OnHitmarker;

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            Nick.OnValueChanged += (o, n) => _nick = null;
            if (IsOwner)
            {
                Local = this;
                Points.OnValueChanged += (o, n) => { if (n > o) GameEvents.LocalPoints(n - o); };
                InitProfile();
            }
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            if (IsServer && !IsOwner) GameStateManager.Instance?.RememberLeaver(this);
            if (IsOwner) { CommitJournal(); MatchJournal.Close(); Profile.Save(); }      // menyuya qayıtma və ya hostun itməsi
            if (Local == this) Local = null;
        }

        void OnApplicationPause(bool paused) { if (paused && IsSpawned && IsOwner) { CommitJournal(); Profile.Save(); } }

        public static PlayerStats ForClient(ulong id)
        {
            for (int i = 0; i < All.Count; i++) if (All[i].OwnerClientId == id) return All[i];
            return null;
        }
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
            cost = CostNow(cost);
            if (!IsServer || cost < 0 || Points.Value < cost) return false;
            Points.Value -= cost;
            Spent.Value += cost;
            return true;
        }

        /// <summary>Baş tutmayan alışın xalı qaytarılır (qazanılmış xal və xərc sayılmır).</summary>
        public void Refund(int cost)
        {
            if (!IsServer || cost <= 0) return;
            cost = CostNow(cost);
            Points.Value += cost;
            Spent.Value = Mathf.Max(0, Spent.Value - cost);
        }

        [Rpc(SendTo.Owner)]
        public void NoticeRpc(string key, int arg) => GameEvents.Announce(key, arg);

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
