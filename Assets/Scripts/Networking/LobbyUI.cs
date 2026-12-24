// Baku Quarantine - menyu səhnəsinin girişi: menyunu qurur (klassik axını, Böyük Qayıdış üslubu - UI/Menu/*) və
// menyu hərəkətlərini şəbəkəyə bağlayır: tək oyun, otaq yarat/qoşul, hazıram, host başladır, otaqdan çıx.
// Oyun başlayanda yükləmə ekranı (UI/LoadingScreen) xəritə açılıb şeyderlər isinənə qədər qalır.
using BakuQuarantine.Core;
using BakuQuarantine.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace BakuQuarantine.Networking
{
    public class LobbyUI : MonoBehaviour
    {
        public GameObject LobbyStatePrefab;

        public static LobbyUI Instance { get; private set; }
        public static MainMenuScreen Main;
        public static SoloScreen Solo;
        public static OnlineScreen Online;
        public static LobbyScreen Lobby;
        public static RulesScreen Rules;
        public static ProfileScreen Record;
        public static SettingsScreen Settings;
        public static ControlsScreen Controls;
        public static TextScreen Credits, Privacy;

        RelayManager _rm;
        MenuRouter _router;
        bool _busy;

        void Awake() { Instance = this; }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_rm != null) _rm.OnStatus -= OnStatus;
        }

        void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            _rm = RelayManager.Ensure();
            if (_rm != null) _rm.OnStatus += OnStatus;
            _router = BuildMenu(null);
            // matçdan otağa qayıdanda bağlantı açıqdır: lobbi yenidən göstərilir (host başqa xəritə seçə bilər)
            if (_rm != null && _rm.InRoom) { _router.Push(Online); OpenRoom(); }
            LoadingScreen.HideImmediate();                 // matçdan qayıdanda qalmasın
            Services.StartAds(); Services.SendBoards();
            if (Services.AskStats)
                MenuKit.Confirm(_router.Safe, Loc.Get("m_stats"), Loc.Get("stats_q"), Loc.Get("stats_yes"), () => Services.Stats = true, () => Services.Stats = false, Loc.Get("stats_no"));
            var menuMusic = ArtLibrary.RandomSound("Music/Menu");   // menyu səhnəsi bağlananda özü silinir
            if (menuMusic != null)
            {
                _music = gameObject.AddComponent<AudioSource>();
                _music.clip = menuMusic; _music.loop = true; _music.spatialBlend = 0f;
                _music.volume = GameSettings.MusicVolume * 0.7f; _music.Play();
            }
        }

        AudioSource _music;

        void LateUpdate() { if (_music) _music.volume = GameSettings.MusicVolume * 0.7f; }

        void OnStatus(string s) { if (_router != null && !string.IsNullOrEmpty(s)) _router.Toast(s); }

        bool _inRoom;
        void Update()
        {
            LoadingScreen.Watch();                         // client: host xəritəni yükləyəndə yükləmə ekranı açılır
            // host otağı bağladı və ya əlaqə kəsildi: boş lobbidə qalma (səbəb toast-da yazılır)
            bool now = _rm != null && _rm.InRoom;
            if (_inRoom && !now && _router != null) _router.Close(Lobby);
            _inRoom = now;
        }

        /// <summary>Menyunu qurur. previewCam verilərsə kətan kameraya çəkilir (CI kadrları, redaktor).</summary>
        public static MenuRouter BuildMenu(Camera previewCam)
        {
            var c = UiKit.Canvas("MenuCanvas", 0);
            c.GetComponent<CanvasScaler>().matchWidthOrHeight = 1f;          // hündürlük həmişə 1080 vahid
            if (previewCam != null) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = previewCam; c.planeDistance = 1f; }
            var root = (RectTransform)c.transform;
            var bd = MenuBackdrop.Create(root);
            var safe = UiKit.Stretch(root, "Safe");
            if (previewCam == null) safe.gameObject.AddComponent<SafeAreaFit>();
            var r = c.gameObject.AddComponent<MenuRouter>();
            r.Backdrop = bd; r.Safe = safe;
            Main = Make(new MainMenuScreen(), r, safe, "Main");
            Solo = Make(new SoloScreen(), r, safe, "Solo");
            Online = Make(new OnlineScreen(), r, safe, "Online");
            Lobby = Make(new LobbyScreen(), r, safe, "Lobby");
            Rules = Make(new RulesScreen(), r, safe, "Rules");
            Record = Make(new ProfileScreen(), r, safe, "Record");
            Settings = Make(new SettingsScreen(), r, safe, "Settings");
            Controls = Make(new ControlsScreen(), r, safe, "Controls");
            Credits = Make(new TextScreen(Loc.Get("m_credits_sub"), Loc.Get("credits"), CreditsText), r, safe, "Credits");
            Privacy = Make(new TextScreen("Karantin Azərbaycan", Loc.Get("m_privacy"), Services.PrivacyText), r, safe, "Privacy");
            r.RootBack = () => { Main.AskQuit(); return true; };
            r.ResetTo(Main);
            return r;
        }

        static T Make<T>(T s, MenuRouter r, RectTransform parent, string name) where T : MenuScreen { s.Create(r, parent, name); return s; }

        // Kreditlər + xarici 3D modellərin müəllifləri (Resources/credits_assets.txt, credits_weapons.txt - Blender import skriptləri yaradır)
        static string CreditsText()
        {
            var t = Loc.Get("credits_text");
            foreach (var file in new[] { "credits_assets", "credits_weapons" })
            {
                var extra = Resources.Load<TextAsset>(file);
                if (extra != null && !string.IsNullOrWhiteSpace(extra.text)) t += "\n\n" + extra.text.Trim();
            }
            return t;
        }

        // ================================================================ hərəkətlər
        public void StartSolo()
        {
            if (_busy || _rm == null) return;
            var map = Maps.Get(RelayManager.SelectedMap);
            if (!map.Available) return;
            _busy = true;
            LoadingScreen.Show(map);
            if (_rm.StartSolo())
            {
                LoadingScreen.Watch();
                _rm.LoadMap();
            }
            else
            {
                _busy = false;
                LoadingScreen.Hide();                      // səbəb RelayManager statusunda (toast)
            }
        }

        public async void CreateRoom()
        {
            if (_busy || _rm == null) return;
            _busy = true; _router.Toast(Loc.Get("loading"));
            bool ok = await _rm.CreateOnline();
            _busy = false;
            if (ok && this != null) OpenRoom();
        }

        /// <summary>Eyni Wi-Fi-da otaq (internet və hesab lazım deyil).</summary>
        public void CreateWifiRoom()
        {
            if (_busy || _rm == null) return;
            if (_rm.CreateLan()) OpenRoom();
        }

        void OpenRoom()
        {
            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsServer && LobbyState.Instance == null && LobbyStatePrefab != null)
                Instantiate(LobbyStatePrefab).GetComponent<NetworkObject>().Spawn(true);
            _router.Push(Lobby);
        }

        public async void JoinRoom(string code)
        {
            if (_busy || _rm == null) return;
            code = (code ?? "").Trim();
            if (code.Length < 4) { _router.Toast(Loc.Get("code_hint")); return; }
            _busy = true; _router.Toast(Loc.Get("loading"));
            var lan = RelayManager.LanAddress(code);
            bool ok = lan != null ? await _rm.JoinLan(lan) : await _rm.JoinOnline(code);
            _busy = false;
            if (ok && this != null) _router.Push(Lobby);
        }

        public void LeaveRoom()
        {
            _rm?.ReturnToMenu();
            if (_router != null && _router.Current == Lobby) _router.Back();
        }

        public void ToggleReady()
        {
            var ls = LobbyState.Instance; var nm = NetworkManager.Singleton;
            if (ls == null || nm == null) return;
            ls.SetReadyRpc(!ls.IsReady(nm.LocalClientId));
        }

        public void HostStart()
        {
            var ls = LobbyState.Instance; var nm = NetworkManager.Singleton;
            if (ls == null || nm == null || !nm.IsServer || !ls.AllReady()) return;
            LoadingScreen.Show(Maps.Get(RelayManager.SelectedMap));
            LoadingScreen.Watch();
            _rm.LoadMap();
        }
    }
}
