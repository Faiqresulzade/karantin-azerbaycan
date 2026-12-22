// Baku Quarantine - xəritə səhnəsinin girişi. Host GameState obyektini spawn edir (o da oyunçuları yaradır).
// Səhnə birbaşa açılıbsa (redaktorda Play), avtomatik solo host başladır.
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Networking
{
    public class MapBootstrap : MonoBehaviour
    {
        public GameObject GameStatePrefab;

        void Start()
        {
            var rm = RelayManager.Ensure();
            var nm = NetworkManager.Singleton;
            if (nm == null) { Debug.LogError("[BQ] NetworkManager yoxdur"); return; }
            if (!nm.IsListening)
            {
                if (rm == null || !rm.StartSolo()) return;
            }
            if (nm.IsServer) SpawnState();
        }

        /// <summary>Host: oyunun vəziyyət obyekti (oyunçuları o yaradır). Host dəyişəndə xəritə yenidən yüklənmədən çağırılır.</summary>
        public void SpawnState()
        {
            if (GameStateManager.Instance != null || GameStatePrefab == null) return;
            var go = Instantiate(GameStatePrefab);
            go.GetComponent<NetworkObject>().Spawn(true);
        }
    }
}
