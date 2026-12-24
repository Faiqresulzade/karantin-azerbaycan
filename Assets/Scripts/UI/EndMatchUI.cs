// Baku Quarantine - matç sonu: qırmızı "OYUN BİTDİ", "N raund sağ qaldınız" (və ya Easter egg qələbəsi),
// rekord (hər xəritə üçün telefonda saxlanır, yeni rekord vurğulanır), oyunçu cədvəli (xal, öldürmə, baş, diriltmə,
// yıxılma), Yenidən (host) / Menyu. Böyük Qayıdış üslubu: stensil başlıq, mono sütun başlıqları, kart.
using System.Collections.Generic;
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace BakuQuarantine.UI
{
    public class EndMatchUI : MonoBehaviour
    {
        Canvas _c;
        CanvasGroup _cg;
        Text _title, _sub, _record;
        RectTransform _safe, _card;
        MenuEntry _restart;
        bool _shown;
        readonly List<GameObject> _rows = new List<GameObject>();

        static readonly float[] ColX = { 40, 560, 730, 900, 1070, 1220 };        // oyunçu, xal, öldürmə, baş, diriltmə, yıxılma
        const float CardW = 1360f, RowH = 66f;

        void Start()
        {
            _c = UiKit.Canvas("EndMatch", 20);
            _c.GetComponent<CanvasScaler>().matchWidthOrHeight = 1f;
            var root = (RectTransform)_c.transform;
            _cg = _c.gameObject.AddComponent<CanvasGroup>();
            UiKit.Image(UiKit.Stretch(root, "Dim"), new Color(0.02f, 0.02f, 0.02f, 0.88f), null, true);
            UiKit.Image(UiKit.Stretch(root, "Vignette"), new Color(0.35f, 0f, 0f, 0.5f), UiKit.Radial);
            _safe = UiKit.Stretch(root, "Safe");
            _safe.gameObject.AddComponent<SafeAreaFit>();
            var top = new Vector2(0.5f, 1);
            _title = UiKit.Label(_safe, "Title", top, new Vector2(0, -60), new Vector2(1600, 190), "", 176, UiKit.Danger, TextAnchor.UpperCenter, false, UiKit.Display);
            _sub = UiKit.Label(_safe, "Sub", top, new Vector2(0, -252), new Vector2(1400, 56), "", 44, UiKit.Paper, TextAnchor.UpperCenter, true);
            _record = UiKit.Label(_safe, "Record", top, new Vector2(0, -318), new Vector2(1400, 40), "", 26, UiKit.Brass, TextAnchor.UpperCenter, false, UiKit.Mono);
            _card = MenuKit.Card(_safe, "Table", top, new Vector2(0, -378), new Vector2(CardW, 120));
            string[] heads = { Loc.Get("m_player"), Loc.Get("points"), Loc.Get("kills"), Loc.Get("headshots"), Loc.Get("revives"), Loc.Get("downs") };
            for (int i = 0; i < heads.Length; i++)
                MenuKit.Eyebrow(_card, "H" + i, new Vector2(0, 1), new Vector2(ColX[i], -26), i == 0 ? 400 : 160, heads[i], 18, i == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleLeft);
            _restart = MenuKit.Primary(_safe, "Restart", new Vector2(0.5f, 0), new Vector2(-200, 60), new Vector2(380, 100), Loc.Get("restart"), () =>
            {
                LoadingScreen.Show(Maps.Current);
                LoadingScreen.Watch();
                GameStateManager.Instance?.HostRestart();
            }, 42);
            _menu = MenuKit.Small(_safe, "Menu", new Vector2(0.5f, 0), new Vector2(210, 60), new Vector2(380, 100), Loc.Get("to_lobby"), () => RelayManager.Instance?.ReturnToMenu(), 36);
            _room = MenuKit.Small(_safe, "Room", new Vector2(0.5f, 0), new Vector2(210, 60), new Vector2(380, 100), Loc.Get("m_to_room"), () => RelayManager.Instance?.ReturnToRoom(), 32);
            // könüllü video: tək oyunda bir dəfə son raundun əvvəlindən davam (Services; reklam olmayan build-də görünmür)
            _second = MenuKit.Primary(_safe, "Second", new Vector2(0.5f, 0), new Vector2(0, 226), new Vector2(980, 100), "", WatchForSecond, 38);
            _secondNote = UiKit.Label(_safe, "SecondNote", new Vector2(0.5f, 0), new Vector2(0, 184), new Vector2(1200, 34), "", 24, UiKit.Mute, TextAnchor.MiddleCenter);
            _second.gameObject.SetActive(false); _secondNote.gameObject.SetActive(false);
            // könüllü video: bu matçın öldürmələri rütbəyə iki dəfə yazılır. Yalnız tək oyunda: video açıq olanda oyun dayanır, otaqda isə bu, bağlantını kəsərdi
            _double = MenuKit.Small(_safe, "Double", new Vector2(0.5f, 0), new Vector2(0, 346), new Vector2(980, 84), "", WatchForDouble, 32);
            _double.gameObject.SetActive(false);
            _c.enabled = false;
        }

        /// <summary>CI kadrı (ShotCapture): ekranın görünüşü, video düyməsi ilə.</summary>
        public static GameObject[] BuildPreview(Camera cam)
        {
            var go = new GameObject("EndPreview"); var e = go.AddComponent<EndMatchUI>();
            e.Start();
            e._c.enabled = true; e._c.renderMode = RenderMode.ScreenSpaceCamera; e._c.worldCamera = cam; e._c.planeDistance = 1f;
            e._title.text = UiKit.Up(Loc.Get("defeat")); e._sub.text = Loc.Format("survived", 14); e._record.text = Loc.Format("m_best_fmt", 17, 23480) + "   ·   " + Loc.Get("m_rank") + ": " + Profile.RankName(1);
            e._card.sizeDelta = new Vector2(CardW, 74 + RowH);
            UiKit.Label(e._card, "N", new Vector2(0, 1), new Vector2(ColX[0], -70), new Vector2(480, 50), "Kamran  ★", 34, UiKit.Paper, TextAnchor.MiddleLeft, true);
            int[] vals = { 18650, 243, 96, 0, 2 };
            for (int k = 0; k < vals.Length; k++) UiKit.Label(e._card, "V" + k, new Vector2(0, 1), new Vector2(ColX[k + 1], -70), new Vector2(160, 50), vals[k].ToString(), 34, k == 0 ? UiKit.Brass : UiKit.Paper, TextAnchor.MiddleLeft, false, UiKit.Mono);
            e._room.gameObject.SetActive(false);
            e._second.SetTitle(Loc.Format("ad_continue", 14)); e._secondNote.text = Loc.Format("ad_continue_note", 3, GameConfig.ContinuesPerMatch) + " · " + Loc.Get("ad_continue_board");
            e._second.gameObject.SetActive(true); e._secondNote.gameObject.SetActive(true);
            e._double.SetTitle(Loc.Format("ad_double", 243)); e._double.gameObject.SetActive(true);
            return new[] { go, e._c.gameObject };
        }

        MenuEntry _second, _double; int _doubleShown = -1; Text _secondNote; bool _watching; float _secondAt;

        /// <summary>Video ekran açıq ikən də hazır ola bilər - düymə onda çıxır.</summary>
        void TickSecond()
        {
            if (Time.unscaledTime < _secondAt) return;
            _secondAt = Time.unscaledTime + 0.4f;
            TickDouble();
            var s = GameStateManager.SecondChance;
            bool can = s != null && !_watching && Services.AdReady;
            if (can == _second.gameObject.activeSelf) return;
            if (can)
            {
                _second.SetTitle(Loc.Format("ad_continue", s.Round));
                _secondNote.text = Loc.Format("ad_continue_note", GameConfig.ContinuesPerMatch - s.Continues, GameConfig.ContinuesPerMatch) + (Services.HasBoards ? " · " + Loc.Get("ad_continue_board") : "");
            }
            _second.gameObject.SetActive(can); _secondNote.gameObject.SetActive(can);
        }

        void TickDouble()
        {
            bool solo = RelayManager.Instance == null || RelayManager.Instance.IsSolo;
            int n = solo && !_watching && Services.AdReady ? MatchJournal.DoubleLeft : 0;
            // davam təklifi olmayanda (qələbə, hüquq bitib) aşağı düşür
            ((RectTransform)_double.transform).anchoredPosition = new Vector2(0, GameStateManager.SecondChance != null ? 346 : 206);
            if (n == _doubleShown) return;
            _doubleShown = n;
            if (n > 0) _double.SetTitle(Loc.Format("ad_double", n));
            _double.gameObject.SetActive(n > 0);
        }

        void WatchForDouble()
        {
            if (_watching || MatchJournal.DoubleLeft <= 0) return;
            _watching = true;
            Services.ShowAd("double", ok =>
            {
                if (this == null) return;
                _watching = false;
                int before = Profile.Rank;
                _record.text = ok ? Loc.Format("ad_double_ok", MatchJournal.TakeDouble()) : Loc.Get("ad_failed");
                if (ok) { _record.text += "   ·   " + Loc.Get("m_rank") + ": " + Profile.RankName(Profile.Rank) + (Profile.Rank > before ? "  ▲" : ""); UiSound.Start(); }
                _record.color = ok ? UiKit.Brass : UiKit.Mute;
            });
        }

        void WatchForSecond()
        {
            if (_watching || GameStateManager.SecondChance == null) return;
            _watching = true;
            Services.ShowAd("continue", ok =>
            {
                if (this == null) return;
                _watching = false;
                if (!ok) { _record.text = Loc.Get("ad_failed"); _record.color = UiKit.Mute; return; }
                LoadingScreen.Show(Maps.Current);
                LoadingScreen.Watch();
                GameStateManager.Instance?.UseSecondChance();
            });
        }

        void Update()
        {
            var gs = GameStateManager.Instance;
            bool show = gs != null && gs.State.Value == GameState.MatchEnded;
            if (_shown && show) TickSecond();
            if (show == _shown) return;
            _shown = show;
            _c.enabled = show;
            if (!show) return;
            if (Cursor.lockState == CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            PauseMenu.Instance?.Close();
            Fill(gs);
        }

        MenuEntry _menu, _room;
        static void Place(MenuEntry e, float x) { if (e != null) ((RectTransform)e.transform).anchoredPosition = new Vector2(x, 60); }

        void Fill(GameStateManager gs)
        {
            bool win = gs.Result.Value == MatchResult.Victory;
            int round = gs.Round.Value;
            _title.text = UiKit.Up(Loc.Get(win ? "victory" : "defeat"));
            _title.color = win ? UiKit.Brass : UiKit.Danger;
            _sub.text = Loc.Format("survived", round);

            // rekord (yerli oyunçunun xalı ilə)
            var map = Maps.Current;
            var me = PlayerStats.Local;
            bool ranked = gs.Rules.IsDefault;
            if (me != null) MatchJournal.Commit(round, me.Points.Value, me.Kills.Value, me.Headshots.Value, me.Downs.Value, me.Revives.Value);
            MatchJournal.Finish(win);
            Services.StartAds();                                     // ilk matçdan sonra video yüklənməyə başlayır
            bool fresh = ranked && MatchJournal.NewRecord;
            var best = Records.Get(map.Key);
            _record.text = !ranked ? Loc.Get("m_not_ranked") : fresh ? MenuKit.Spaced(Loc.Get("m_new_record")) : Loc.Format("m_best_fmt", best.Round, best.Points);
            _record.color = fresh ? UiKit.Brass : UiKit.Mute;

            // ümumi statistika və rütbə (telefonda)
            if (ranked && me != null)
            {
                _record.text += "   ·   " + Loc.Get("m_rank") + ": " + Profile.RankName(Profile.Rank) + (Profile.Rank > MatchJournal.RankBefore ? "  ▲" : "");
            }

            // cədvəl (xala görə)
            foreach (var r in _rows) if (r) Destroy(r);
            _rows.Clear();
            int i = 0;
            foreach (var s in PlayerStats.All.OrderByDescending(s => s.Points.Value))
            {
                var ph = PlayerHealth.ForClient(s.OwnerClientId);
                var ch = ph != null ? ph.Character : null;
                var row = UiKit.At(_card, "Row" + i, new Vector2(0, 1), new Vector2(0, -62 - i * RowH), new Vector2(CardW, RowH - 6));
                if (s.IsOwner) UiKit.Image(row, new Color(UiKit.Brass.r, UiKit.Brass.g, UiKit.Brass.b, 0.1f));
                UiKit.Image(UiKit.Rect(row, "Bar", new Vector2(0, 0.1f), new Vector2(0, 0.9f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(6, 0)), ch != null ? ch.Color : UiKit.Paper);
                string name = s.DisplayName + (s.IsOwner ? "  ★" : "");
                UiKit.Label(row, "N", new Vector2(0, 0.5f), new Vector2(ColX[0], 0), new Vector2(480, 50), name, 34, UiKit.Paper, TextAnchor.MiddleLeft, true);
                int[] vals = { s.Points.Value, s.Kills.Value, s.Headshots.Value, s.Revives.Value, s.Downs.Value };
                for (int k = 0; k < vals.Length; k++)
                    UiKit.Label(row, "V" + k, new Vector2(0, 0.5f), new Vector2(ColX[k + 1], 0), new Vector2(160, 50), vals[k].ToString(), 34, k == 0 ? UiKit.Brass : UiKit.Paper, TextAnchor.MiddleLeft, false, UiKit.Mono);
                _rows.Add(row.gameObject);
                var cg = row.gameObject.AddComponent<CanvasGroup>(); cg.alpha = 0f;
                var rr = row; var basePos = rr.anchoredPosition;
                UiTween.Run(rr, 0.3f, p => { cg.alpha = p; rr.anchoredPosition = basePos + new Vector2(0, -12f * (1f - p)); }, null, 0.45f + i * 0.08f);
                i++;
            }
            _card.sizeDelta = new Vector2(CardW, 74 + Mathf.Max(1, i) * RowH);

            var nm = NetworkManager.Singleton;
            bool host = nm != null && nm.IsServer, coop = RelayManager.Instance != null && !RelayManager.Instance.IsSolo;
            if (_restart != null) _restart.gameObject.SetActive(host);
            // birlikdə oyun: host üç düymə görür (yenidən / otağa / menyu), qalanlar hostu gözləyir və ya çıxır
            _room.gameObject.SetActive(host && coop);
            if (_restart != null) Place(_restart, host && coop ? -410 : -200);
            Place(_room, 0); Place(_menu, host ? (coop ? 410 : 210) : 0);
            if (!host) _record.text += "   ·   " + Loc.Get("m_wait_host");

            // giriş animasiyası: başlıq "zərbə" ilə, qalanı sönükdən
            _cg.alpha = 0f;
            UiTween.Run(this, 0.35f, p => { if (_cg) _cg.alpha = p; });
            var tr = _title.rectTransform;
            UiTween.Run(tr, 0.5f, p => tr.localScale = Vector3.one * Mathf.Lerp(1.35f, 1f, p));
            if (fresh) UiSound.Start();
        }
    }
}
