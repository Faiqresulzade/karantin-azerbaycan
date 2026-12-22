// Baku Quarantine - oyundaxili fasilə menyusu (Böyük Qayıdış üslubu): Davam et, Ayarlar, Nəzarət (bələdçi + düymələri
// düzəlt), Menyuya qayıt (təsdiqlə). Android "geri" / Esc açır-bağlayır. Kətan hündürlüyə görə 1080 vahid.
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using UnityEngine;
using UnityEngine.UI;

namespace BakuQuarantine.UI
{
    public class PauseMenu : MonoBehaviour
    {
        public static PauseMenu Instance { get; private set; }
        public bool IsOpen => _open;

        Canvas _c;
        CanvasGroup _cg;
        RectTransform _safe, _main, _settings, _controls;
        Text _eyebrow, _code;
        MenuEntry _room, _leave;
        bool _open;
        int _tw;

        static readonly Vector2 TL = new Vector2(0, 1), TR = new Vector2(1, 1);

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; if (GamePause.Paused) GamePause.ForceResume(); }
        void Start() => Build();

        void Build()
        {
            _c = UiKit.Canvas("PauseCanvas", 40);
            _c.GetComponent<CanvasScaler>().matchWidthOrHeight = 1f;
            var root = (RectTransform)_c.transform;
            _cg = _c.gameObject.AddComponent<CanvasGroup>();
            UiKit.Image(UiKit.Stretch(root, "Dim"), new Color(0.02f, 0.025f, 0.02f, 0.8f), null, true);
            UiKit.Image(UiKit.Stretch(root, "Shade"), UiKit.Ink, MenuKit.GradLeft);
            _safe = UiKit.Stretch(root, "Safe");
            _safe.gameObject.AddComponent<SafeAreaFit>();

            // ---- əsas
            _main = UiKit.Stretch(_safe, "Main");
            _eyebrow = MenuKit.Eyebrow(_main, "Eyebrow", TL, new Vector2(110, -52), 1200, "");
            MenuKit.Tri(_main, TL, new Vector2(110, -92));
            UiKit.Label(_main, "Title", TL, new Vector2(110, -104), new Vector2(1200, 130), UiKit.Up(Loc.Get("m_paused")), 118, UiKit.Paper, TextAnchor.UpperLeft, false, UiKit.Display);
            var size = new Vector2(620, 84);
            MenuKit.Primary(_main, "Resume", TL, new Vector2(110, -300), new Vector2(520, 100), Loc.Get("m_resume"), Close, 44);
            MenuKit.Item(_main, "Settings", TL, new Vector2(110, -432), size, Loc.Get("settings"), Loc.Get("m_settings_sub"), () => Show(_settings));
            MenuKit.Item(_main, "Controls", TL, new Vector2(110, -524), size, Loc.Get("m_controls"), Loc.Get("m_controls_sub"), () => Show(_controls));
            _room = MenuKit.Item(_main, "Room", TL, new Vector2(110, -616), size, Loc.Get("m_to_room"), Loc.Get("m_to_room_sub"), AskRoom, 34);
            _leave = MenuKit.Item(_main, "Leave", TL, new Vector2(110, -616), size, Loc.Get("m_to_menu"), null, AskLeave, 34);
            _code = UiKit.Label(_main, "Code", TR, new Vector2(-90, -60), new Vector2(700, 60), "", 34, UiKit.Brass, TextAnchor.UpperRight, false, UiKit.Mono);

            // ---- ayarlar
            _settings = UiKit.Stretch(_safe, "Settings");
            SettingsPanel.Build(_settings, () => Show(_main), true);

            // ---- nəzarət
            _controls = UiKit.Stretch(_safe, "Controls");
            MenuKit.Eyebrow(_controls, "Eyebrow", TL, new Vector2(110, -52), 1200, Loc.Get("m_controls_title"));
            MenuKit.Tri(_controls, TL, new Vector2(110, -92));
            UiKit.Label(_controls, "Title", TL, new Vector2(110, -104), new Vector2(1200, 130), UiKit.Up(Loc.Get("m_controls")), 118, UiKit.Paper, TextAnchor.UpperLeft, false, UiKit.Display);
            MenuKit.Small(_controls, "Back", TR, new Vector2(-90, -48), new Vector2(250, 70), Loc.Get("m_back"), () => Show(_main), 28);
            bool touch = GameInput.UsingTouch;
            if (touch)
                MenuKit.Primary(_controls, "Layout", TR, new Vector2(-90, -140), new Vector2(460, 84), Loc.Get("layout"), () =>
                {
                    Close();
                    var tc = FindFirstObjectByType<TouchControlsUI>();
                    if (tc != null) tc.BeginEdit();
                }, 32);
            var card = MenuKit.Card(_controls, "Card", TL, Vector2.zero, Vector2.zero);
            card.anchorMin = new Vector2(0, 0); card.anchorMax = new Vector2(0, 1); card.pivot = new Vector2(0, 1);
            card.offsetMin = new Vector2(110, 60); card.offsetMax = new Vector2(110 + 1200, -280);
            MenuKit.ScrollText(card, "Text", Vector2.zero, Vector2.one, new Vector2(36, 28), new Vector2(-24, -30),
                touch ? Loc.Get("m_controls_touch") : Loc.Get("m_controls_pc"), 28);

            _c.enabled = false;
        }

        void Show(RectTransform panel)
        {
            _main.gameObject.SetActive(panel == _main);
            _settings.gameObject.SetActive(panel == _settings);
            _controls.gameObject.SetActive(panel == _controls);
        }

        public void Open()
        {
            var gs = GameStateManager.Instance;
            if (gs != null && gs.State.Value == GameState.MatchEnded) return;
            if (_c == null) Build();
            _open = true;
            _c.enabled = true;
            GameInput.ResetTouch();
            // solo: oyun tam dayanır (zombilər, taymerlər, səs); onlayn: yalnız menyu (BO2 kimi)
            if (RelayManager.Instance != null && RelayManager.Instance.IsSolo)
                GamePause.Set(true, Unity.Netcode.NetworkManager.Singleton != null ? Unity.Netcode.NetworkManager.Singleton.ServerTime.Time : 0);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            var map = Maps.Current;
            _eyebrow.text = MenuKit.Spaced(UiKit.Up(map.Name + (gs != null && gs.Round.Value > 0 ? " · " + Loc.Get("round_lbl") + " " + gs.Round.Value : "")));
            // birlikdə oyun: otaq kodu (dost oyun gedərkən də qoşula bilər), host hamını otağa qaytarıb xəritəni dəyişə bilər
            var rm = RelayManager.Instance; var nm = Unity.Netcode.NetworkManager.Singleton;
            bool coop = rm != null && !rm.IsSolo, host = coop && nm != null && nm.IsServer;
            _code.text = coop && !string.IsNullOrEmpty(rm.JoinCode) ? Loc.Get("m_room_code") + "  " + rm.JoinCode : "";
            _room.gameObject.SetActive(host);
            ((RectTransform)_leave.transform).anchoredPosition = new Vector2(110, host ? -708 : -616);
            Show(_main);
            UiTween.Kill(_tw);
            _cg.alpha = 0f;
            _tw = UiTween.Run(this, 0.18f, p => { if (_cg) _cg.alpha = p; });
            UiSound.Select();
        }

        public void Close()
        {
            if (!_open) return;
            _open = false;
            GamePause.Set(false, 0);
            UiTween.Kill(_tw);
            _tw = UiTween.Run(this, 0.14f, p => { if (_cg) _cg.alpha = 1f - p; }, () => { if (!_open && _c) _c.enabled = false; });
            UiSound.Back();
        }

        public void Toggle() { if (_open) Close(); else Open(); }

        // zəng gələndə və ya başqa tətbiqə keçəndə tək oyun özü fasiləyə keçir (birlikdə oyunda fasilə yoxdur, BO2 kimi)
        void OnApplicationPause(bool paused) { if (paused) AutoPause(); }
        void OnApplicationFocus(bool focus) { if (!focus) AutoPause(); }

        void AutoPause()
        {
            if (!Application.isMobilePlatform || _open || RelayManager.Instance == null || !RelayManager.Instance.IsSolo) return;
            var gs = GameStateManager.Instance;
            if (gs == null || !gs.IsSpawned || PlayerStats.Local == null) return;
            Open();
        }

        void AskRoom()
        {
            MenuKit.Confirm(_safe, Loc.Get("m_to_room"), Loc.Get("m_to_room_q"), Loc.Get("m_to_room"), () => { Close(); RelayManager.Instance?.ReturnToRoom(); });
        }

        void AskLeave()
        {
            bool solo = RelayManager.Instance == null || RelayManager.Instance.IsSolo;
            var gsv = GameStateManager.Instance;
            if (solo && gsv != null) gsv.Checkpoint(true);                // tək oyun: sonra davam etmək üçün saxla
            var save = solo ? SaveSlot.Peek() : null;
            string q = save != null ? Loc.Format("m_leave_save_q", save.Round) : Loc.Get("m_leave_q");
            MenuKit.Confirm(_safe, Loc.Get("m_to_menu"), q, Loc.Get("m_to_menu"), () =>
            {
                _open = false;
                GamePause.ForceResume();
                RelayManager.Instance?.ReturnToMenu();
            });
        }

        void Update()
        {
            if (!Input.GetKeyDown(KeyCode.Escape)) return;
            if (!_open) { Open(); return; }
            if (_settings.gameObject.activeSelf || _controls.gameObject.activeSelf) { UiSound.Back(); Show(_main); }
            else Close();
        }
    }
}
