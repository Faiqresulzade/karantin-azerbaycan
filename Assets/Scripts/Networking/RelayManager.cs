// Baku Quarantine - şəbəkə sessiyasının idarəsi.
// Solo: lokal Netcode host (internet lazım deyil). Oyun hər zaman host/client arxitekturası ilə işləyir,
// ona görə onlayn rejim yalnız bağlantı qatının dəyişməsidir.
// Onlayn (Unity Relay, 6 simvollu kod): Player Settings > Scripting Define Symbols-a BQ_ONLINE əlavə et
// və Unity Cloud layihəsini bağla (Project Settings > Services).
using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
#if BQ_ONLINE
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
#endif

namespace BakuQuarantine.Networking
{
    public class RelayManager : MonoBehaviour
    {
        public const string MenuScene = "01_MainMenu";
        public const string MapScene = "02_Map_Icherisheher";
        public const int MaxPlayers = 4;

        /// <summary>Menyuda seçilmiş xəritə (Maps.All indeksi).</summary>
        public static int SelectedMap { get; set; }

        public static RelayManager Instance { get; private set; }
        public static bool OnlineAvailable
        {
#if BQ_ONLINE
            get => true;
#else
            get => false;
#endif
        }

        public string JoinCode { get; private set; } = "";
        public bool IsSolo { get; private set; }
        public event Action<string> OnStatus;

#if BQ_ONLINE
        ISession _session;
#endif

        /// <summary>NetworkManager-i (Resources/NetworkManager.prefab) tapır və ya yaradır.</summary>
        public static RelayManager Ensure()
        {
            if (Instance != null) return Instance;
            if (NetworkManager.Singleton == null)
            {
                var prefab = Resources.Load<GameObject>("NetworkManager");
                if (prefab == null) { Debug.LogError("[BQ] Resources/NetworkManager.prefab yoxdur"); return null; }
                var go = Instantiate(prefab);
                go.name = "NetworkManager";
            }
            var rm = NetworkManager.Singleton.GetComponent<RelayManager>();
            if (rm == null) rm = NetworkManager.Singleton.gameObject.AddComponent<RelayManager>();
            Instance = rm;
            return rm;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) return;
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void Start()
        {
            var nm = NetworkManager.Singleton;
            nm.OnClientDisconnectCallback += OnDisconnect;
            var t = nm.GetComponent<UnityTransport>();
            if (t != null)
            {
                t.DisconnectTimeoutMS = 15000;   // mobil zəng/bildiriş zamanı qopmasın (GDD)
                t.HeartbeatTimeoutMS = 1000;
            }
        }

        void OnDisconnect(ulong clientId)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return;
            // Client tərəfi: hostla əlaqə kəsildi -> menyuya qayıt
            if (!nm.IsServer && clientId == nm.LocalClientId)
            {
                Status("Əlaqə kəsildi");
                ReturnToMenu();
            }
        }

        void Status(string s) { Debug.Log("[BQ-Net] " + s); OnStatus?.Invoke(s); }

        // ============================================================ Solo
        public bool StartSolo()
        {
            IsSolo = true; JoinCode = "";
            var nm = NetworkManager.Singleton;
            var t = nm.GetComponent<UnityTransport>();
            t.SetConnectionData("127.0.0.1", 7777, "127.0.0.1");
            bool ok = nm.StartHost();
            Status(ok ? "Solo host başladı" : "Solo host başlamadı");
            return ok;
        }

        // ============================================================ Onlayn (Relay)
        public async Task<bool> CreateOnline()
        {
#if BQ_ONLINE
            try
            {
                IsSolo = false;
                await SignIn();
                var opt = new SessionOptions { MaxPlayers = MaxPlayers, IsPrivate = true }.WithRelayNetwork();
                _session = await MultiplayerService.Instance.CreateSessionAsync(opt);
                JoinCode = _session.Code;
                Status("Otaq yaradıldı: " + JoinCode);
                return true;
            }
            catch (Exception e) { Status("Xəta: " + e.Message); return false; }
#else
            await Task.Yield();
            Status("Onlayn rejim aktiv deyil (BQ_ONLINE)");
            return false;
#endif
        }

        public async Task<bool> JoinOnline(string code)
        {
#if BQ_ONLINE
            try
            {
                IsSolo = false;
                await SignIn();
                _session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant());
                JoinCode = _session.Code;
                Status("Qoşuldu: " + JoinCode);
                return true;
            }
            catch (Exception e) { Status("Xəta: " + e.Message); return false; }
#else
            await Task.Yield();
            Status("Onlayn rejim aktiv deyil (BQ_ONLINE)");
            return false;
#endif
        }

#if BQ_ONLINE
        static async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }
#endif

        // ============================================================ Ümumi
        /// <summary>Host: hamını xəritəyə keçirir (Netcode səhnə idarəsi ilə).</summary>
        public void LoadMap()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;
            var map = BakuQuarantine.Core.Maps.Get(SelectedMap);
            nm.SceneManager.LoadScene(map.Available ? map.Scene : MapScene, LoadSceneMode.Single);
        }

        public async void ReturnToMenu()
        {
#if BQ_ONLINE
            try { if (_session != null) await _session.LeaveAsync(); } catch { }
            _session = null;
#else
            await Task.Yield();
#endif
            var nm = NetworkManager.Singleton;
            if (nm != null && (nm.IsServer || nm.IsClient)) nm.Shutdown();
            JoinCode = "";
            if (SceneManager.GetActiveScene().name != MenuScene)
                SceneManager.LoadScene(MenuScene);
        }
    }
}
