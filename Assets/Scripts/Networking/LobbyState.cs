// Baku Quarantine - otaq (lobby) vəziyyəti: qoşulan oyunçular və "hazıram" bayraqları.
// Host spawn edir (menyu səhnəsində); hamı hazır olanda host xəritəni yükləyir.
using System;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Networking
{
    public struct LobbyPlayer : INetworkSerializable, IEquatable<LobbyPlayer>
    {
        public ulong ClientId;
        public bool Ready;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref ClientId);
            s.SerializeValue(ref Ready);
        }

        public bool Equals(LobbyPlayer o) => ClientId == o.ClientId && Ready == o.Ready;
    }

    public class LobbyState : NetworkBehaviour
    {
        public static LobbyState Instance { get; private set; }
        public NetworkList<LobbyPlayer> Players;
        /// <summary>Host-un seçdiyi xəritə (Maps.All indeksi) - otaqdakı hamı görür.</summary>
        public readonly NetworkVariable<int> MapIndex = new NetworkVariable<int>(0);
        /// <summary>Host-un "Xüsusi düşmənlər" seçimi - otaqdakı hamı görür; oyunda server öz ayarını oxuyur.</summary>
        public readonly NetworkVariable<bool> SpecialEnemies = new NetworkVariable<bool>(true);

        /// <summary>Host-un oyun ayarları (MatchRules.Pack).</summary>
        public readonly NetworkVariable<int> Rules = new NetworkVariable<int>(BakuQuarantine.Core.MatchRules.Default.Pack());

        void Awake() { Players = new NetworkList<LobbyPlayer>(); }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer)
            {
                MapIndex.Value = RelayManager.SelectedMap;
                SpecialEnemies.Value = BakuQuarantine.Core.GameSettings.SpecialEnemies;
                NetworkManager.OnClientConnectedCallback += OnConnected;
                NetworkManager.OnClientDisconnectCallback += OnDisconnected;
                foreach (var id in NetworkManager.ConnectedClientsIds) OnConnected(id);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= OnConnected;
                NetworkManager.OnClientDisconnectCallback -= OnDisconnected;
            }
        }

        void OnConnected(ulong id)
        {
            for (int i = 0; i < Players.Count; i++) if (Players[i].ClientId == id) return;
            if (Players.Count >= RelayManager.MaxPlayers) { NetworkManager.DisconnectClient(id); return; }
            Players.Add(new LobbyPlayer { ClientId = id, Ready = false });
        }

        void OnDisconnected(ulong id)
        {
            for (int i = Players.Count - 1; i >= 0; i--) if (Players[i].ClientId == id) Players.RemoveAt(i);
        }

        [Rpc(SendTo.Server)]
        public void SetMapRpc(int map, RpcParams p = default)
        {
            if (p.Receive.SenderClientId != NetworkManager.ServerClientId) return;      // yalnız host dəyişir
            MapIndex.Value = Mathf.Clamp(map, 0, BakuQuarantine.Core.Maps.All.Length - 1);
            RelayManager.SelectedMap = MapIndex.Value;
        }

        [Rpc(SendTo.Server)]
        public void SetReadyRpc(bool ready, RpcParams p = default)
        {
            ulong id = p.Receive.SenderClientId;
            for (int i = 0; i < Players.Count; i++)
                if (Players[i].ClientId == id) { var e = Players[i]; e.Ready = ready; Players[i] = e; }
        }

        public bool AllReady()
        {
            if (Players.Count == 0) return false;
            for (int i = 0; i < Players.Count; i++) if (!Players[i].Ready) return false;
            return true;
        }

        public bool IsReady(ulong id)
        {
            for (int i = 0; i < Players.Count; i++) if (Players[i].ClientId == id) return Players[i].Ready;
            return false;
        }
    }
}
