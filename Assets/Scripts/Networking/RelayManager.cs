// Baku Quarantine - şəbəkə sessiyasının idarəsi.
// Solo: lokal Netcode host (internet lazım deyil). Oyun hər zaman host/client arxitekturası ilə işləyir,
// ona görə onlayn rejim yalnız bağlantı qatının dəyişməsidir.
// Onlayn (Unity Relay, 6 simvollu kod): ci/online.id faylına Unity Cloud layihəsinin ID-si yazılanda CI özü açır (BQ_ONLINE).
// Eyni Wi-Fi: internet və hesab lazım deyil - host-un lokal ünvanı qısa koda çevrilir (5 və ya 8 simvol).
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
            if (!nm.IsServer && clientId == nm.LocalClientId && !_joining)
            {
                Status(Core.Loc.Get("net_lost"));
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

        // ============================================================ Eyni Wi-Fi (lokal şəbəkə)
        public const ushort LanPort = 7777;
        const string Abc = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";      // qarışdırılan hərflər (I, L, O, U) yoxdur

        /// <summary>Lokal IPv4 -> kod: 192.168.x.y üçün "W" + 4 simvol, digər ünvanlar üçün "X" + 7.</summary>
        public static string LanCode(string ip)
        {
            var p = (ip ?? "").Split('.');
            if (p.Length != 4) return "";
            uint v = 0;
            foreach (var s in p) { if (!byte.TryParse(s, out var b)) return ""; v = (v << 8) | b; }
            bool home = p[0] == "192" && p[1] == "168";
            uint n = home ? v & 0xFFFF : v; int len = home ? 4 : 7;
            var c = new char[len];
            for (int i = len - 1; i >= 0; i--) { c[i] = Abc[(int)(n & 31)]; n >>= 5; }
            return (home ? "W" : "X") + new string(c);
        }

        /// <summary>Wi-Fi kodu -> ünvan; Wi-Fi kodu deyilsə null.</summary>
        public static string LanAddress(string code)
        {
            code = (code ?? "").Trim().ToUpperInvariant();
            bool home = code.Length == 5 && code[0] == 'W', full = code.Length == 8 && code[0] == 'X';
            if (!home && !full) return null;
            ulong n = 0;
            for (int i = 1; i < code.Length; i++)
            {
                char ch = code[i] == 'O' ? '0' : code[i] == 'I' || code[i] == 'L' ? '1' : code[i];
                int k = Abc.IndexOf(ch); if (k < 0) return null;
                n = (n << 5) | (uint)k;
            }
            if (home) return n > 0xFFFF ? null : $"192.168.{(n >> 8) & 255}.{n & 255}";
            return n > uint.MaxValue ? null : $"{(n >> 24) & 255}.{(n >> 16) & 255}.{(n >> 8) & 255}.{n & 255}";
        }

        /// <summary>Telefonun lokal şəbəkədəki ünvanı (Wi-Fi və ya özünün yaratdığı hotspot).</summary>
        public static string LocalAddress()
        {
            string best = null;
            try
            {
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Down) continue;
                    foreach (var a in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (a.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                        var s = a.Address.ToString();
                        if (s.StartsWith("192.168.")) return s;
                        if (s.StartsWith("10.") || s.StartsWith("172.")) best ??= s;
                    }
                }
            }
            catch (Exception) { }
            if (best != null) return best;
            try
            {
                using var u = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork, System.Net.Sockets.SocketType.Dgram, 0);
                u.Connect("192.168.1.1", 65530);                       // paket göndərilmir, yalnız çıxış ünvanı seçilir
                return ((System.Net.IPEndPoint)u.LocalEndPoint).Address.ToString();
            }
            catch (Exception) { return null; }
        }

        public bool CreateLan()
        {
            var ip = LocalAddress();
            if (string.IsNullOrEmpty(ip) || ip == "127.0.0.1") { Status(Core.Loc.Get("lan_no_wifi")); return false; }
            var nm = NetworkManager.Singleton;
            if (nm.IsListening) return false;
            IsSolo = false;
            nm.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", LanPort, "0.0.0.0");
            bool ok = nm.StartHost();
            JoinCode = ok ? LanCode(ip) : "";
            Status(ok ? Core.Loc.Get("lan_created") : Core.Loc.Get("lan_fail"));
            return ok;
        }

        /// <summary>Wi-Fi otağına qoşulur; 8 saniyəyə bağlanmasa false.</summary>
        public async Task<bool> JoinLan(string address)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.IsListening) return false;
            IsSolo = false; _joining = true;
            nm.GetComponent<UnityTransport>().SetConnectionData(address, LanPort);
            bool ok = nm.StartClient();
            float until = Time.realtimeSinceStartup + 8f;
            while (ok && this != null && !nm.IsConnectedClient && nm.IsListening && Time.realtimeSinceStartup < until) await Task.Yield();
            ok = ok && this != null && nm.IsConnectedClient;
            _joining = false;
            if (ok) JoinCode = LanCode(address);
            else { if (nm != null && nm.IsListening) nm.Shutdown(); Status(Core.Loc.Get("lan_not_found")); }
            return ok;
        }
        bool _joining;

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
                Status(Core.Loc.Get("lan_created"));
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
                Status(Core.Loc.Get("net_joined"));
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
