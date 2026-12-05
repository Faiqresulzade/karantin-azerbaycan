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
            if (nm.IsServer && GameStateManager.Instance == null && GameStatePrefab != null)
            {
                var go = Instantiate(GameStatePrefab);
                go.GetComponent<NetworkObject>().Spawn(true);
            }
        }
    }
}
