// Baku Quarantine - şəbəkə sessiyasının idarəsi.
// Solo: lokal Netcode host (internet lazım deyil). Oyun hər zaman host/client arxitekturası ilə işləyir,
// ona görə onlayn rejim yalnız bağlantı qatının dəyişməsidir.
// Onlayn (Unity Relay, 6 simvollu kod): ci/online.id faylına Unity Cloud layihəsinin ID-si yazılanda CI özü açır (BQ_ONLINE).
// Eyni Wi-Fi: internet və hesab lazım deyil - host-un lokal ünvanı qısa koda çevrilir (5 və ya 8 simvol).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BakuQuarantine.Core;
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
        /// <summary>Şəbəkə dilinin versiyası: fərqli versiyalı oyunlar bir otağa düşməsin (RPC/dəyişən dəyişəndə artır).</summary>
        public const int Protocol = 5;

        // ============================================================ otaqdakı oyunçular (yalnız hostda)
        public sealed class Peer { public ulong Client; public string Id = "", Name = ""; }
        static readonly Dictionary<ulong, Peer> Peers = new Dictionary<ulong, Peer>();
        public static Peer PeerOf(ulong id) => Peers.TryGetValue(id, out var p) ? p : null;

        /// <summary>Oyunçunun ünvanı (host dəyişəndə qalanlar ona qoşulur); Relay-də boş.</summary>
        public static string AddressOf(ulong id)
        {
            var t = NetworkManager.Singleton != null ? NetworkManager.Singleton.GetComponent<UnityTransport>() : null;
            if (t == null || t.Protocol == UnityTransport.ProtocolType.RelayUnityTransport) return "";
            string s = t.GetEndpoint(id).ToString();
            int k = s.LastIndexOf(':');
            return k > 0 ? s.Substring(0, k) : s;
        }

        /// <summary>Hər başlanğıcdan əvvəl: qoşulma yoxlaması və bu oyunçunun kimliyi.</summary>
        void PrepareNet(bool host)
        {
            var nm = NetworkManager.Singleton;
            _leaving = false;
            if (host) Peers.Clear();
            nm.NetworkConfig.ConnectionApproval = true;
            // Zəif telefonda xəritə 10 saniyədən gec açıla bilər: standart hədd (10 s) o vaxta qədər gələn vəziyyəti atırdı və oyunçu
            // başlamış matçı heç vaxt görmürdü.
            nm.NetworkConfig.SpawnTimeout = 120f;
            nm.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes($"{Protocol}|{PlayerIdentity.Id}|{PlayerIdentity.Name}");
            nm.ConnectionApprovalCallback = Approve;
        }

        static void Approve(NetworkManager.ConnectionApprovalRequest q, NetworkManager.ConnectionApprovalResponse r)
        {
            var nm = NetworkManager.Singleton;
            r.CreatePlayerObject = false; r.Pending = false;
            var p = q.Payload != null && q.Payload.Length > 0 && q.Payload.Length < 256 ? Encoding.UTF8.GetString(q.Payload).Split('|') : Array.Empty<string>();
            if (q.ClientNetworkId != NetworkManager.ServerClientId)
            {
                foreach (var id in Peers.Keys.Where(k => k != NetworkManager.ServerClientId && !nm.ConnectedClientsIds.Contains(k)).ToList()) Peers.Remove(id);
                if (p.Length < 3 || p[0] != Protocol.ToString()) { r.Approved = false; r.Reason = "net_version"; return; }
                if (Peers.Count >= MaxPlayers) { r.Approved = false; r.Reason = "net_full"; return; }
            }
            string pid = p.Length > 1 && p[1].Length > 0 ? p[1] : "p" + q.ClientNetworkId;
            // telefonu arxa fonda qalan oyunçu qayıdanda köhnə bağlantısı hələ açıq ola bilər: köhnəni bağla ki, yerinə özü otursun
            var stale = Peers.Values.FirstOrDefault(x => x.Id == pid && x.Client != NetworkManager.ServerClientId && x.Client != q.ClientNetworkId);
            if (stale != null) { Peers.Remove(stale.Client); nm.DisconnectClient(stale.Client); }
            while (Peers.Values.Any(x => x.Id == pid)) pid += "+";
            Peers[q.ClientNetworkId] = new Peer { Client = q.ClientNetworkId, Id = pid, Name = p.Length > 2 ? PlayerIdentity.Clean(p[2]) : "" };
            r.Approved = true;
        }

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

        // ---- internet otağında host dəyişməsi. Otağın özü (Lobby) yeni host seçir və Unity-nin session kodu Relay bağlantısını yenidən
        // qurur; bizim işimiz matçı surətdən bərpa etməkdir. Sürətin bir nüsxəsi də otağa yazılır (hər 20 saniyədən bir).
        sealed class Handover : IMigrationDataHandler
        {
            public byte[] Generate() => GameStateManager.Instance != null && GameStateManager.Instance.LastSnapshot != null ? GameStateManager.Instance.LastSnapshot.ToBytes() : new byte[1];
            public void Apply(byte[] data) => HostMigration.Offer(data);
        }
        static T Migrating<T>(T o) where T : BaseSessionOptions => o.WithHostMigration(new Handover(), TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(4));

        void Watch(ISession s)
        {
            _session = s;
            s.SessionHostChanged += id => { if (_session == s && !_leaving && IsMapScene && s.CurrentPlayer != null && id == s.CurrentPlayer.Id) PrepareTakeOver(s); };
            s.Network.MigrationFailed += e => { if (_session == s && HostMigration.Running) { Debug.LogWarning("[BQ-Net] Host dəyişmədi: " + e); GiveUp(); } };
            s.RemovedFromSession += () => { if (_session == s && !_leaving) GiveUp(); };
        }

        /// <summary>Otaq bu telefonu yeni host seçdi: Netcode host kimi başlayan kimi matç surətdən davam edir.</summary>
        void PrepareTakeOver(ISession s)
        {
            var nm = NetworkManager.Singleton;
            PrepareNet(true);
            void Started()
            {
                nm.OnServerStarted -= Started;
                var snap = HostMigration.Taken;
                if (snap == null) { GiveUp(); return; }
                ResumeHere(snap, s.PlayerCount);
            }
            nm.OnServerStarted += Started;
        }
#endif

        /// <summary>Test üçün: bir kompüterdəki iki proses internet otağında ayrı oyunçu sayılsın (oyunda boşdur).</summary>
        public static string AuthProfile;

        /// <summary>İnternet otağı (Relay): oyunçuların ünvanı yoxdur, host dəyişməsini otaq xidməti aparır.</summary>
        public bool ViaRelay
        {
#if BQ_ONLINE
            get => _session != null;
#else
            get => false;
#endif
        }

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
                t.MaxPacketQueueSize = 512;      // yükləmədən sonra yığılan paketlər (standart 128 dolub itirirdi)
            }
        }

        void OnDisconnect(ulong clientId)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return;
            // Client tərəfi: hostla əlaqə kəsildi -> matç gedirdisə başqa telefonda davam, yoxsa menyu
            if (nm.IsServer || clientId != nm.LocalClientId || _joining || _leaving || HostMigration.Running) return;
            if (IsMapScene && HostMigration.TryStart()) return;
            GiveUp();
        }

        static bool IsMapScene => SceneManager.GetActiveScene().name != MenuScene;
        bool _leaving;
        /// <summary>Qoşulduğumuz hostun ünvanı (Wi-Fi otağı): əlaqə bizim tərəfdən kəsilibsə, əvvəlcə ora qayıdılır.</summary>
        public string HostAddress { get; private set; } = "";

        // ============================================================ hostun telefonu arxa fonda qalıb (zəng, başqa tətbiq)
        DateTime _pausedAt;
        void OnApplicationPause(bool paused)
        {
            if (paused) { _pausedAt = DateTime.UtcNow; return; }
            if (_pausedAt != default) AfterPause((float)(DateTime.UtcNow - _pausedAt).TotalSeconds);
            _pausedAt = default;
        }

        /// <summary>Host 15 saniyədən çox yox olubsa, dostlar artıq başqa telefonda davam edir - qayıdan host onlara client kimi qoşulur.</summary>
        public async void AfterPause(float seconds)
        {
            var nm = NetworkManager.Singleton; var gs = GameStateManager.Instance;
            if (seconds < 8f || IsSolo || ViaRelay || nm == null || !nm.IsServer || !IsMapScene || gs == null || !gs.IsSpawned || HostMigration.Running) return;
            string seats = gs.LastPeers; var snap = gs.LastSnapshot;
            if (string.IsNullOrEmpty(seats) || snap == null || gs.State.Value == Core.GameState.MatchEnded) return;
            float until = Time.realtimeSinceStartup + 5f;                 // nəqliyyat qatı köhnə bağlantıların vaxtının keçdiyini görsün
            while (this != null && nm.IsServer && nm.ConnectedClientsIds.Count > 1 && Time.realtimeSinceStartup < until) await Task.Yield();
            if (this == null || !nm.IsServer || nm.ConnectedClientsIds.Count > 1 || _leaving || !IsMapScene) return;      // hamı yerindədir
            HostMigration.HostBack(this, snap, seats);
        }

        /// <summary>Bağlantı bərpa olunmadı: menyuya qayıt.</summary>
        public void GiveUp()
        {
            BakuQuarantine.UI.LoadingScreen.Hide();
            Status(Core.Loc.Get("net_lost"));
            ReturnToMenu();
        }

        // ============================================================ host dəyişməsi (HostMigration)
        /// <summary>Köhnə bağlantını tam söndürür.</summary>
        public async Task<bool> StopNet()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return false;
            if (nm.IsListening || nm.IsServer || nm.IsClient) nm.Shutdown();
            float until = Time.realtimeSinceStartup + 6f;
            await Task.Yield();
            while (this != null && (nm.ShutdownInProgress || nm.IsListening) && Time.realtimeSinceStartup < until) await Task.Yield();
            return this != null && !nm.IsListening;
        }

        /// <summary>Bu telefon yeni hostdur: xəritə onsuz da açıqdır, oyun obyekti surətdən yenidən yaranır.</summary>
        public bool HostResumed(Core.MatchSnapshot snap, int expected)
        {
            if (!CreateLan()) return false;
            ResumeHere(snap, expected);
            return true;
        }

        void ResumeHere(Core.MatchSnapshot snap, int expected)
        {
            GameStateManager.PendingResume = snap; GameStateManager.ExpectedPlayers = Mathf.Max(1, expected);
            var boot = FindFirstObjectByType<MapBootstrap>();
            if (boot != null && IsMapScene && Core.Maps.Current.Key == snap.Map) boot.SpawnState();
            else LoadMap();
        }

        public Task<bool> JoinSeat(string address, float timeout = 5f) => string.IsNullOrEmpty(address) ? Task.FromResult(false) : JoinLan(address, timeout, true);

        /// <summary>Host: hamı ilə birlikdə otağa (menyuya) qayıt - bağlantı və kod qalır, xəritəni dəyişmək olar.</summary>
        public void ReturnToRoom()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || IsSolo) return;
            nm.SceneManager.LoadScene(MenuScene, LoadSceneMode.Single);
        }

        /// <summary>Otaq açıqdır (birlikdə oyun, matçdan sonra menyuya qayıdanda lobbi yenidən göstərilir).</summary>
        public bool InRoom => !IsSolo && NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && !_leaving;

        void Status(string s) { Debug.Log("[BQ-Net] " + s); OnStatus?.Invoke(s); }

        // ============================================================ Solo
        public bool StartSolo()
        {
            IsSolo = true; JoinCode = "";
            var nm = NetworkManager.Singleton;
            var t = nm.GetComponent<UnityTransport>();
            t.SetConnectionData("127.0.0.1", 0, "127.0.0.1");            // port 0: sistem boş port seçir (7777-ni başqa oyun tuta bilər)
            PrepareNet(true);
            bool ok = nm.StartHost();
            Status(ok ? "Solo host başladı" : "Solo host başlamadı");
            return ok;
        }

        // ============================================================ Eyni Wi-Fi (lokal şəbəkə)
        public const ushort LanPort = 7777;
        /// <summary>Test üçün: bir kompüterdəki proseslər ayrı ünvanlarda (127.0.0.x) dinləsin.</summary>
        public static string ListenAddress = "0.0.0.0";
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
            nm.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", LanPort, ListenAddress);
            PrepareNet(true);
            bool ok = nm.StartHost();
            JoinCode = ok ? LanCode(ip) : "";
            Status(ok ? Core.Loc.Get("lan_created") : Core.Loc.Get("lan_fail"));
            return ok;
        }

        /// <summary>Wi-Fi otağına qoşulur; 8 saniyəyə bağlanmasa false.</summary>
        public async Task<bool> JoinLan(string address, float timeout = 8f, bool quiet = false)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.IsListening) return false;
            IsSolo = false; _joining = true;
            nm.GetComponent<UnityTransport>().SetConnectionData(address, LanPort);
            PrepareNet(false);
            bool ok = nm.StartClient();
            float until = Time.realtimeSinceStartup + timeout;
            // oyun gedən otağa qoşulanda IsConnectedClient yalnız xəritə yüklənəndən sonra doğru olur - host qəbul edib nömrə veribsə kifayətdir
            bool In() => nm.IsConnectedClient || (nm.IsListening && nm.LocalClientId != NetworkManager.ServerClientId);
            while (ok && this != null && !In() && nm.IsListening && Time.realtimeSinceStartup < until) await Task.Yield();
            ok = ok && this != null && In();
            if (ok) { JoinCode = LanCode(address); HostAddress = address; }
            else
            {
                string why = nm != null ? nm.DisconnectReason : "";
                await StopNet();
                if (!quiet) Status(Core.Loc.Get(why == "net_full" || why == "net_version" ? why : "lan_not_found"));
            }
            _joining = false;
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
                PrepareNet(true);
                var opt = Migrating(new SessionOptions { MaxPlayers = MaxPlayers, IsPrivate = true }.WithRelayNetwork());
                Watch(await MultiplayerService.Instance.CreateSessionAsync(opt));
                JoinCode = _session.Code;
                Status(Core.Loc.Get("lan_created"));
                return true;
            }
            catch (Exception e) { NetError("otaq açılmadı", e); return false; }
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
                PrepareNet(false);
                Watch(await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant(), Migrating(new JoinSessionOptions())));
                JoinCode = _session.Code;
                Status(Core.Loc.Get("net_joined"));
                return true;
            }
            catch (Exception e) { NetError("otağa girmədi", e); return false; }
#else
            await Task.Yield();
            Status("Onlayn rejim aktiv deyil (BQ_ONLINE)");
            return false;
#endif
        }

        /// <summary>Oyunçuya öz dilində qısa səbəb, jurnala isə xidmətin tam cavabı.</summary>
        void NetError(string what, Exception e)
        {
            Debug.LogWarning($"[BQ-Net] {what}: {e.GetType().Name}: {e.Message}"); string m = (e.Message ?? "").ToLowerInvariant();
            Status(Core.Loc.Get(Application.internetReachability == NetworkReachability.NotReachable ? "net_offline" : m.Contains("not found") || m.Contains("invalid") && m.Contains("code") ? "net_no_room" : m.Contains("full") ? "net_full" : "net_failed"));
        }

#if BQ_ONLINE
        static async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                var opt = new InitializationOptions();
                if (!string.IsNullOrEmpty(AuthProfile)) opt.SetProfile(AuthProfile);
                await UnityServices.InitializeAsync(opt);
            }
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }
#endif

        // ============================================================ Ümumi
        /// <summary>Host: xəritə bütün telefonlarda açılıb (birinci raund bunu gözləyir ki, gec yükləyən oyunçu zombilərin arasına düşməsin).</summary>
        public static bool EveryoneLoaded { get; private set; } = true;
        public static float LoadStarted { get; private set; }
        static void OnMapLoaded(string scene, LoadSceneMode mode, List<ulong> done, List<ulong> late)
        {
            var nm = NetworkManager.Singleton;
            if (nm != null && nm.SceneManager != null) nm.SceneManager.OnLoadEventCompleted -= OnMapLoaded;
            EveryoneLoaded = true;
            if (late.Count > 0) Debug.LogWarning($"[BQ-Net] {late.Count} oyunçuda xəritə vaxtında açılmadı");
        }

        /// <summary>Host: hamını xəritəyə keçirir (Netcode səhnə idarəsi ilə).</summary>
        public void LoadMap()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;
            EveryoneLoaded = nm.ConnectedClientsIds.Count <= 1;
            LoadStarted = Time.realtimeSinceStartup;
            if (!EveryoneLoaded)
            {
                nm.SceneManager.OnLoadEventCompleted -= OnMapLoaded;
                nm.SceneManager.OnLoadEventCompleted += OnMapLoaded;
            }
            var map = BakuQuarantine.Core.Maps.Get(SelectedMap);
            nm.SceneManager.LoadScene(map.Available ? map.Scene : MapScene, LoadSceneMode.Single);
        }

        public async void ReturnToMenu()
        {
            _leaving = true; HostAddress = ""; HostMigration.Abort();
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
