// Baku Quarantine - menyu ekranları (klassik axını: ZOMBİLƏR -> Tək oyunçu / Onlayn -> xəritə və rejim -> başla),
// görünüş Böyük Qayıdışdan (stensil başlıq, mis rəng, tünd panellər, soldan qaralan fon).
// Kətan hündürlüyə görə miqyaslanır: hündürlük həmişə 1080 vahid, en ekran nisbətinə görə (1440..2400).
// Ekranlar arasında yumşaq keçid, bəndlər ardıcıl çıxır; Android "geri" düyməsi = bir addım geri.
using System;
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using UnityEngine;
using UnityEngine.UI;

namespace BakuQuarantine.UI
{
    // ====================================================================== baza
    public abstract class MenuScreen
    {
        public RectTransform Root;
        protected CanvasGroup Group;
        protected MenuRouter R;
        readonly List<(RectTransform rt, Vector2 basePos, CanvasGroup cg)> _items = new List<(RectTransform, Vector2, CanvasGroup)>();

        protected static readonly Vector2 TL = new Vector2(0, 1), TR = new Vector2(1, 1), BL = new Vector2(0, 0), BR = new Vector2(1, 0);
        protected const float X = 110f;

        /// <summary>Bu ekranda fonda göstəriləcək kadr (null - dəyişmə).</summary>
        public virtual string Backdrop => null;

        public void Create(MenuRouter r, RectTransform parent, string name)
        {
            R = r;
            Root = UiKit.Stretch(parent, name);
            Group = Root.gameObject.AddComponent<CanvasGroup>();
            Build();
            Root.gameObject.SetActive(false);
        }

        protected abstract void Build();
        public virtual void OnShow() { }
        public virtual void Tick() { }
        /// <summary>true - geri hadisəsini ekran özü emal etdi.</summary>
        public virtual bool HandleBack() => false;

        /// <summary>Ardıcıl görünən element (bəndlər, sətirlər).</summary>
        protected T Stagger<T>(T c) where T : Component
        {
            var rt = (RectTransform)c.transform;
            var cg = rt.GetComponent<CanvasGroup>();
            if (cg == null) cg = rt.gameObject.AddComponent<CanvasGroup>();
            _items.Add((rt, rt.anchoredPosition, cg));
            return c;
        }

        public void Enter(float delay)
        {
            Root.gameObject.SetActive(true);
            OnShow();
            Group.alpha = 0f;
            UiTween.Run(Root, 0.22f, p => { Group.alpha = p; Root.anchoredPosition = new Vector2(26f * (1f - p), 0); }, null, delay);
            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                if (it.rt == null) continue;
                it.cg.alpha = 0f;
                UiTween.Run(it.rt, 0.24f, p => { it.cg.alpha = p; it.rt.anchoredPosition = it.basePos + new Vector2(30f * (1f - p), 0); }, null, delay + 0.04f + i * 0.035f);
            }
        }

        public void Exit()
        {
            Group.blocksRaycasts = false;
            UiTween.Run(Root, 0.12f, p => { Group.alpha = 1f - p; Root.anchoredPosition = new Vector2(-20f * p, 0); },
                () => { Root.gameObject.SetActive(false); Group.blocksRaycasts = true; Root.anchoredPosition = Vector2.zero; Group.alpha = 1f; });
        }

        // ---- ortaq başlıq: eyebrow, üç rəngli zolaq, stensil başlıq, alt yazı
        protected (Text eyebrow, Text title, Text sub) Header(string eyebrow, string title, string sub, int titleSize = 118)
        {
            var e = MenuKit.Eyebrow(Root, "Eyebrow", TL, new Vector2(X, -52), 1200, eyebrow);
            MenuKit.Tri(Root, TL, new Vector2(X, -92));
            var t = UiKit.Label(Root, "Title", TL, new Vector2(X, -104), new Vector2(1500, titleSize + 10), UiKit.Up(title), titleSize, UiKit.Paper, TextAnchor.UpperLeft, false, UiKit.Display);
            var s = UiKit.Label(Root, "Sub", TL, new Vector2(X, -112 - titleSize), new Vector2(1300, 40), sub ?? "", 30, new Color(UiKit.Paper.r, UiKit.Paper.g, UiKit.Paper.b, 0.86f), TextAnchor.UpperLeft);
            return (e, t, s);
        }

        protected MenuEntry BackButton(string label = null, Action onClick = null)
            => MenuKit.Small(Root, "Back", TR, new Vector2(-90, -48), new Vector2(250, 70), label ?? Loc.Get("m_back"), onClick ?? (() => R.Back()), 28);

        /// <summary>Məlumat sətri: mono etiket + dəyər.</summary>
        protected Text Info(float y, string label, string value)
        {
            Stagger(MenuKit.Eyebrow(Root, "L_" + label, TL, new Vector2(X, y), 300, label, 20));
            return Stagger(UiKit.Label(Root, "V_" + label, TL, new Vector2(X + 260, y + 4), new Vector2(900, 40), value, 30, UiKit.Paper, TextAnchor.UpperLeft));
        }

        protected static string Art(int map, string kind) => Maps.Get(map).Key + "_" + kind;
    }

    // ====================================================================== yönləndirici
    public class MenuRouter : MonoBehaviour
    {
        public MenuBackdrop Backdrop;
        public RectTransform Safe;
        readonly List<MenuScreen> _stack = new List<MenuScreen>();
        Text _toast; CanvasGroup _toastCg; int _toastTw;
        public MenuScreen Current => _stack.Count > 0 ? _stack[_stack.Count - 1] : null;
        public Func<bool> RootBack;       // əsas ekranda "geri" (çıxış soruşulur)

        public void ResetTo(MenuScreen s)
        {
            foreach (var x in _stack) if (x != s && x.Root.gameObject.activeSelf) x.Exit();
            _stack.Clear();
            _stack.Add(s);
            Show(s, 0.05f);
        }

        public void Push(MenuScreen s)
        {
            Current?.Exit();
            _stack.Add(s);
            Show(s, 0.06f);
        }

        public void Back()
        {
            if (_stack.Count <= 1) { RootBack?.Invoke(); return; }
            UiSound.Back();
            var top = Current;
            _stack.RemoveAt(_stack.Count - 1);
            top.Exit();
            Show(Current, 0.06f);
        }

        /// <summary>Ekran açıqdırsa, onu və üstündəkiləri bağlayır (otaq bağlananda: lobbi və qaydalar).</summary>
        public void Close(MenuScreen s)
        {
            int i = _stack.IndexOf(s);
            if (i <= 0) return;
            var top = Current;
            _stack.RemoveRange(i, _stack.Count - i);
            top.Exit();
            Show(Current, 0.06f);
        }

        void Show(MenuScreen s, float delay)
        {
            var art = s.Backdrop;
            if (art != null && Backdrop != null) Backdrop.Show(art);
            s.Enter(delay);
        }

        public void Toast(string text)
        {
            if (_toast == null)
            {
                var rt = UiKit.At(Safe, "Toast", new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(1100, 64));
                UiKit.Image(rt, new Color(0.04f, 0.05f, 0.04f, 0.9f));
                var bar = UiKit.Rect(rt, "Bar", new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(5, 0));
                UiKit.Image(bar, UiKit.Brass);
                _toast = UiKit.Text(UiKit.Stretch(rt, "T"), "", 28, UiKit.Paper);
                _toastCg = rt.gameObject.AddComponent<CanvasGroup>();
                _toastCg.blocksRaycasts = false;
            }
            _toast.text = text;
            _toast.transform.parent.SetAsLastSibling();
            UiTween.Kill(_toastTw);
            _toastCg.alpha = 1f;
            _toastTw = UiTween.Run(_toast, 0.4f, p => { if (_toastCg) _toastCg.alpha = 1f - p; }, null, 2.6f);
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                var c = Current;
                if (c != null && !c.HandleBack()) Back();
            }
            Current?.Tick();
        }
    }

    // ====================================================================== ZOMBİLƏR (əsas)
    public class MainMenuScreen : MenuScreen
    {
        Text _sub; MenuEntry _solo;
        public override string Backdrop => Art(RelayManager.SelectedMap, "menu");

        protected override void Build()
        {
            var map = Maps.Get(RelayManager.SelectedMap);
            var h = Header(Loc.Get("m_zombies") + " · " + Loc.Get("players"), Loc.Get("title"), map.Name + " · " + map.Sub);
            _sub = h.sub;
            var size = new Vector2(680, 84);
            float y = -330, step = 92;
            _solo = Stagger(MenuKit.Item(Root, "Solo", TL, new Vector2(X, y), size, Loc.Get("m_solo"), Loc.Get("m_solo_sub"), () => R.Push(LobbyUI.Solo)));
            y -= step;
            Stagger(MenuKit.Item(Root, "Online", TL, new Vector2(X, y), size, Loc.Get("m_online"),
                Loc.Get("m_online_sub"), () => R.Push(LobbyUI.Online)));
            y -= step;
            Stagger(MenuKit.Item(Root, "Record", TL, new Vector2(X, y), size, Loc.Get("m_profile"), Loc.Get("m_profile_sub"), () => R.Push(LobbyUI.Record)));
            y -= step;
            Stagger(MenuKit.Item(Root, "Settings", TL, new Vector2(X, y), size, Loc.Get("settings"), Loc.Get("m_settings_sub"), () => R.Push(LobbyUI.Settings)));
            y -= step;
            Stagger(MenuKit.Item(Root, "Controls", TL, new Vector2(X, y), size, Loc.Get("m_controls"), Loc.Get("m_controls_sub"), () => R.Push(LobbyUI.Controls)));
            y -= step;
            Stagger(MenuKit.Item(Root, "Credits", TL, new Vector2(X, y), size, Loc.Get("credits"), Loc.Get("m_credits_sub"), () => R.Push(LobbyUI.Credits)));
            y -= step;
            Stagger(MenuKit.Item(Root, "Quit", TL, new Vector2(X, y), new Vector2(340, 70), Loc.Get("m_quit"), null, AskQuit, 30));

            // alt: versiya, məxfilik, qeyd
            UiKit.Label(Root, "Ver", BL, new Vector2(X, 34), new Vector2(200, 34), "v" + Application.version, 22, UiKit.Mute, TextAnchor.MiddleLeft, false, UiKit.Mono);
            MenuKit.Small(Root, "Privacy", BL, new Vector2(X + 180, 28), new Vector2(300, 48), Loc.Get("m_privacy"), () => R.Push(LobbyUI.Privacy), 22);
            UiKit.Label(Root, "Foot", BR, new Vector2(-90, 34), new Vector2(900, 34), Loc.Get("m_foot"), 22, UiKit.Mute, TextAnchor.MiddleRight, false, UiKit.Mono);
        }

        public override void OnShow()
        {
            var map = Maps.Get(RelayManager.SelectedMap);
            if (_sub) _sub.text = map.Name + " · " + map.Sub;
            var save = SaveSlot.Peek();
            if (_solo) _solo.SetSub(save != null ? Loc.Format("m_saved_sub", Maps.ByKey(save.Map).Name, save.Round) : Loc.Get("m_solo_sub"));
        }

        public void AskQuit()
        {
            MenuKit.Confirm(R.Safe, Loc.Get("m_quit"), Loc.Get("m_quit_q"), Loc.Get("m_quit"), () =>
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            });
        }
    }

    /// <summary>Matçdan əvvəl könüllü video: növbəti yeni oyun artıq xalla başlayır. Otağa girməzdən əvvəl baxılır - video açıq olanda oyun
    /// dayanır və açıq otağın bağlantısı kəsilərdi. Reklam olmayan build-də və ilk matçdan əvvəl görünmür.</summary>
    public sealed class StartBonusButton
    {
        readonly MenuEntry _b; readonly MenuRouter _r; readonly Func<bool> _allowed; float _at; string _text; bool _watching;

        public StartBonusButton(MenuRouter r, Transform root, Vector2 anchor, Vector2 pos, Vector2 size, Func<bool> allowed)
        {
            _r = r; _allowed = allowed;
            _b = MenuKit.Small(root, "StartBonus", anchor, pos, size, "", Watch, 24);
            Refresh();
        }

        public void Tick()
        {
            if (Time.unscaledTime < _at) return;
            _at = Time.unscaledTime + 0.4f;
            Refresh();
        }

        public void Refresh()
        {
            bool show = (Services.HasAds && Profile.Matches > 0 || Services.StartBonus) && _allowed();
            if (_b.gameObject.activeSelf != show) _b.gameObject.SetActive(show);
            if (!show) return;
            bool can = !Services.StartBonus && Services.AdReady && !_watching;
            string t = Services.StartBonus ? Loc.Format("ad_start_on", GameConfig.AdStartPoints) : can ? Loc.Format("ad_start", GameConfig.AdStartPoints) : Loc.Get("ad_bank_wait");
            if (t != _text) { _text = t; _b.SetTitle(t); }
            if (_b.interactable != can) _b.SetEnabled(can);
        }

        void Watch()
        {
            if (_watching || Services.StartBonus) return;
            _watching = true;
            Services.ShowAd("start", ok =>
            {
                _watching = false;
                if (ok) { Services.StartBonus = true; UiSound.Start(); }
                if (_b == null) return;
                if (!ok) _r.Toast(Loc.Get("ad_failed"));
                Refresh();
            });
        }
    }

    // ====================================================================== TƏK OYUNÇU (fərdi oyun - xəritə, rejim, başla)
    public class SoloScreen : MenuScreen
    {
        Text _title, _sub, _char, _crew, _record, _rules;
        Selector _map;
        MenuEntry _start, _cont;
        public override string Backdrop => Art(RelayManager.SelectedMap, "menu");

        protected override void Build()
        {
            var h = Header(Loc.Get("m_custom"), "", "");
            _title = h.title; _sub = h.sub;
            BackButton();
            _map = Stagger(MenuKit.Selector(Root, "Map", TL, new Vector2(X, -330), 780, Loc.Get("m_map"), () => Maps.Get(RelayManager.SelectedMap).Name, ChangeMap));
            Stagger(MenuKit.Item(Root, "Rules", TL, new Vector2(X, -426), new Vector2(780, 84), Loc.Get("m_rules"), null, () => R.Push(LobbyUI.Rules), 34));
            _rules = Stagger(UiKit.Label(Root, "RulesSum", TL, new Vector2(X + 380, -452), new Vector2(376, 34), "", 24, UiKit.Mute, TextAnchor.MiddleRight));
            Stagger(MenuKit.Selector(Root, "Special", TL, new Vector2(X, -522), 780, Loc.Get("m_special"),
                () => Loc.Get(GameSettings.SpecialEnemies ? "on" : "off"), d => GameSettings.SpecialEnemies = !GameSettings.SpecialEnemies));
            _char = Info(-630, Loc.Get("m_character"), "");
            _crew = Info(-680, Loc.Get("m_crew"), "");
            _record = Info(-730, Loc.Get("m_record"), "");
            _start = MenuKit.Primary(Root, "Start", TL, new Vector2(X, -815), new Vector2(560, 104), Loc.Get("m_start"), Begin, 46);
            // saxlanmış oyun (SaveSlot): hər raundun əvvəlində yazılır, oyun bitəndə silinir
            _cont = MenuKit.Primary(Root, "Continue", TL, new Vector2(X, -815), new Vector2(640, 104), "", Continue, 42);
            _bonus = new StartBonusButton(R, Root, TL, new Vector2(X, -940), new Vector2(640, 72), () => MatchRules.FromSettings().IsDefault);
        }

        StartBonusButton _bonus;
        public override void Tick() => _bonus.Tick();

        void ChangeMap(int d)
        {
            int n = Maps.All.Length;
            RelayManager.SelectedMap = ((RelayManager.SelectedMap + d) % n + n) % n;
            Refresh();
            if (R.Backdrop) R.Backdrop.Show(Art(RelayManager.SelectedMap, "menu"));
        }

        public override void OnShow() => Refresh();

        void Refresh()
        {
            _bonus.Refresh();
            var save = SaveSlot.Peek();
            _cont.gameObject.SetActive(save != null);
            if (save != null) _cont.SetTitle(Loc.Format("m_continue", save.Round) + " · " + Maps.ByKey(save.Map).Name);
            ((RectTransform)_start.transform).anchoredPosition = new Vector2(save != null ? X + 670 : X, -815);
            _start.SetTitle(Loc.Get(save != null ? "m_new_game" : "m_start"));
            var map = Maps.Get(RelayManager.SelectedMap);
            _title.text = UiKit.Up(map.Name) + (map.Available ? "" : "  ·  " + Loc.Get("coming_soon"));
            _sub.text = map.Sub;
            var ch = Characters.ForSlot(map, 0);
            _char.text = ch != null ? $"{ch.Name} · {ch.Role}" : "";
            var crew = map.Crew;
            var names = new string[crew.Length];
            for (int i = 0; i < crew.Length; i++) names[i] = crew[i].Name;
            _crew.text = string.Join(" · ", names);
            var best = Records.Get(map.Key);
            _record.text = best.Any ? Loc.Format("m_record_fmt", best.Round, best.Points) : Loc.Get("m_record_none");
            _map?.Refresh();
            if (_rules) _rules.text = MatchRules.FromSettings().Summary();
        }

        void Begin()
        {
            var map = Maps.Get(RelayManager.SelectedMap);
            if (!map.Available) { R.Toast(Loc.Get("coming_soon")); return; }
            var save = SaveSlot.Peek();
            if (save != null)
            {
                MenuKit.Confirm(R.Safe, Loc.Get("m_new_game"), Loc.Format("m_new_game_q", save.Round), Loc.Get("m_new_game"), () => { SaveSlot.Clear(); LobbyUI.Instance?.StartSolo(); });
                return;
            }
            LobbyUI.Instance?.StartSolo();
        }

        void Continue()
        {
            var save = SaveSlot.Peek();
            if (save == null) { Refresh(); return; }
            RelayManager.SelectedMap = Maps.ByKey(save.Map).Id;
            GameStateManager.PendingResume = save; GameStateManager.ExpectedPlayers = 1;
            LobbyUI.Instance?.StartSolo();
        }
    }

    // ====================================================================== OYUN AYARLARI: tək oyunçu və host üçün eyni ekran
    public class RulesScreen : MenuScreen
    {
        protected override void Build()
        {
            Header(Loc.Get("m_custom"), Loc.Get("m_rules"), Loc.Get("m_rules_note"));
            BackButton();
            Stagger(MenuKit.Selector(Root, "Round", TL, new Vector2(X, -330), 780, Loc.Get("r_start_round"), () => GameSettings.StartRound.ToString(), d =>
            {
                var a = MatchRules.StartRounds;
                int i = System.Array.IndexOf(a, GameSettings.StartRound); if (i < 0) i = 0;
                GameSettings.StartRound = a[((i + d) % a.Length + a.Length) % a.Length];
            }));
            Stagger(MenuKit.Toggle(Root, "Easy", TL, new Vector2(X, -426), 780, Loc.Get("r_easy_long"), () => GameSettings.EasyMode, v => GameSettings.EasyMode = v));
            Stagger(MenuKit.Toggle(Root, "Head", TL, new Vector2(X, -522), 780, Loc.Get("r_headshots"), () => GameSettings.HeadshotsOnly, v => GameSettings.HeadshotsOnly = v));
            Stagger(MenuKit.Toggle(Root, "Magic", TL, new Vector2(X, -618), 780, Loc.Get("r_magic"), () => GameSettings.Magic, v => GameSettings.Magic = v));
        }
    }

    // ====================================================================== DÖYÜŞ QEYDİ (rütbə, statistika, bank, şkaf, daimi üstünlüklər)
    public class ProfileScreen : MenuScreen
    {
        Text _rank, _next, _stats, _perma;

        protected override void Build()
        {
            var h = Header(Loc.Get("m_rank"), "", "");
            _rank = h.title; _next = h.sub;
            BackButton();
            var left = MenuKit.Card(Root, "Stats", TL, new Vector2(X, -330), new Vector2(620, 600));
            _stats = MenuKit.ScrollText(left, "Text", Vector2.zero, Vector2.one, new Vector2(34, 26), new Vector2(-20, -28), "", 30);
            var right = MenuKit.Card(Root, "Perma", TL, new Vector2(X + 650, -330), new Vector2(980, 600));
            MenuKit.Eyebrow(right, "E", TL, new Vector2(34, -30), 700, Loc.Get("m_perma"));
            _perma = MenuKit.ScrollText(right, "Text", Vector2.zero, Vector2.one, new Vector2(34, 26), new Vector2(-20, -74), "", 26);
            // xidmətlər olan build-də: banka könüllü video ilə bonus və liderlər cədvəli
            _bankAd = MenuKit.Small(Root, "BankAd", TL, new Vector2(X, -952), new Vector2(620, 76), "", WatchForBank, 26);
            _boards = MenuKit.Small(Root, "Boards", TL, new Vector2(X + 650, -952), new Vector2(460, 76), Loc.Get("m_boards"), Services.ShowBoards, 26);
        }

        MenuEntry _bankAd, _boards; bool _watching; float _adAt; string _adText;

        public override void Tick()
        {
            if (Time.unscaledTime < _adAt) return;
            _adAt = Time.unscaledTime + 0.4f;
            RefreshAd();
        }

        void RefreshAd()
        {
            bool room = Profile.Bank < GameConfig.BankCap;
            if (_bankAd.gameObject.activeSelf != (Services.HasAds && room)) _bankAd.gameObject.SetActive(Services.HasAds && room);
            if (_boards.gameObject.activeSelf != Services.HasBoards) _boards.gameObject.SetActive(Services.HasBoards);
            if (!Services.HasAds || !room) return;
            int left = Services.BankAdsLeft;
            bool can = left > 0 && Services.AdReady && !_watching;
            string t = left <= 0 ? Loc.Get("ad_bank_done") : can ? Loc.Format("ad_bank", GameConfig.AdBankPoints, left, GameConfig.AdBankPerDay) : Loc.Get("ad_bank_wait");
            if (t != _adText) { _adText = t; _bankAd.SetTitle(t); }
            if (_bankAd.interactable != can) _bankAd.SetEnabled(can);
        }

        void WatchForBank()
        {
            if (_watching || Services.BankAdsLeft <= 0) return;
            _watching = true;
            Services.ShowAd("bank", ok =>
            {
                _watching = false;
                if (_bankAd == null) return;
                if (ok) { Services.TakeBankBonus(); UiSound.Start(); OnShow(); }
                R.Toast(ok ? Loc.Format("ad_bank_ok", GameConfig.AdBankPoints) : Loc.Get("ad_failed"));
            });
        }

        static string Row(string a, string b) => $"<color=#9A9A90>{a}</color>   <b>{b}</b>\n";

        public override void OnShow()
        {
            _adAt = 0f; _adText = null; RefreshAd();
            int r = Profile.Rank, days = Profile.DayStreak;
            _rank.text = UiKit.Up(Profile.RankName(r)) + (days > 0 ? "  " + new string('I', days) : "");
            _next.text = Profile.NextRank;
            int l = Profile.LockerValid(Profile.Locker) ? Profile.Locker : 0;
            _stats.text = Row(Loc.Get("m_best_round"), Profile.BestRound.ToString())
                + Row(Loc.Get("m_total_kills"), Profile.Kills.ToString()) + (Profile.RankBonus > 0 ? Row(Loc.Get("m_rank_bonus"), "+" + Profile.RankBonus) : "") + Row(Loc.Get("m_total_heads"), Profile.Headshots.ToString())
                + Row(Loc.Get("m_kpd"), (Profile.Kills / (float)Mathf.Max(1, Profile.Downs)).ToString("0.0"))
                + Row(Loc.Get("revives"), Profile.Revives.ToString())
                + Row(Loc.Get("m_total_match"), Profile.Matches + " / " + Profile.Rounds) + Row(Loc.Get("m_streak"), days.ToString()) + "\n"
                + Row(Loc.Get("m_bank"), Profile.Bank + " / " + GameConfig.BankCap)
                + Row(Loc.Get("m_locker"), l == 0 ? Loc.Get("m_none") : Weapons.DisplayName(Profile.LockerId(l), Profile.LockerUpgraded(l)));
            var sb = new System.Text.StringBuilder();
            int mask = Profile.Perma;
            for (int i = 0; i < PermaPerks.Count; i++)
            {
                bool on = PermaPerks.Has(mask, i);
                sb.Append(on ? "<color=#E0B45A><b>" : "<b>").Append(PermaPerks.Name(i)).Append(on ? "</b></color>" : "</b>");
                sb.Append("   ").Append(on ? Loc.Get("m_perma_have") : Profile.PermaProgress(i) + " / " + PermaPerks.Goal(i));
                sb.Append("\n<color=#9A9A90>").Append(PermaPerks.How(i)).Append("\n").Append(PermaPerks.Effect(i)).Append("</color>\n\n");
            }
            _perma.text = sb.ToString();
        }
    }

    // ====================================================================== ONLAYN
    public class OnlineScreen : MenuScreen
    {
        InputField _code;
        MenuEntry _create, _join;
        Text _note;

        protected override void Build()
        {
            Header(Loc.Get("players"), Loc.Get("m_online"), Loc.Get("m_online_sub"));
            BackButton();
            _create = Stagger(MenuKit.Item(Root, "Create", TL, new Vector2(X, -330), new Vector2(780, 84), Loc.Get("create"), Loc.Get("m_create_sub"),
                () => LobbyUI.Instance?.CreateRoom()));
            Stagger(MenuKit.Item(Root, "Wifi", TL, new Vector2(X, -426), new Vector2(780, 84), Loc.Get("lan_create"), Loc.Get("lan_create_sub"),
                () => LobbyUI.Instance?.CreateWifiRoom()));
            _code = Stagger(MenuKit.Input(Root, "Code", TL, new Vector2(X, -522), new Vector2(460, 84), Loc.Get("code_hint"), 8));
            _join = Stagger(MenuKit.Item(Root, "Join", TL, new Vector2(X + 480, -522), new Vector2(300, 84), Loc.Get("m_join_btn"), null,
                () => LobbyUI.Instance?.JoinRoom(_code.text), 34));
            _note = Stagger(UiKit.Label(Root, "Note", TL, new Vector2(X, -636), new Vector2(900, 40), "", 26, UiKit.Mute, TextAnchor.UpperLeft));
            // ləqəb: yoldaşlar səni bu adla görür (boşdursa personajın adı)
            var card = Stagger(MenuKit.Card(Root, "NameCard", TR, new Vector2(-90, -330), new Vector2(540, 190)));
            MenuKit.Eyebrow(card, "E", TL, new Vector2(34, -30), 480, Loc.Get("m_nick"));
            var nick = MenuKit.Input(card, "Nick", TL, new Vector2(34, -76), new Vector2(472, 84), Loc.Get("m_nick_hint"), PlayerIdentity.MaxName, false);
            nick.text = PlayerIdentity.Name;
            nick.onEndEdit.AddListener(v => { PlayerIdentity.Name = v; if (nick.text != PlayerIdentity.Name) nick.text = PlayerIdentity.Name; });
            if (!RelayManager.OnlineAvailable)
            {
                _create.SetEnabled(false);
                _note.text = Loc.Get("m_online_off");
            }
            _bonus = new StartBonusButton(R, Root, TL, new Vector2(X, -720), new Vector2(640, 72), () => true);
        }

        StartBonusButton _bonus;
        public override void OnShow() => _bonus.Refresh();
        public override void Tick() => _bonus.Tick();
    }

    // ====================================================================== OTAQ (onlayn lobbi)
    public class LobbyScreen : MenuScreen
    {
        Text _title, _sub, _code, _status;
        Selector _map, _special;
        MenuEntry _rulesBtn; Text _rules;
        MenuEntry _ready, _start;
        readonly (RectTransform rt, Image bar, Text name, Text role, Text state)[] _slots = new (RectTransform, Image, Text, Text, Text)[RelayManager.MaxPlayers];
        int _shownMap = -1;
        public override string Backdrop => Art(CurrentMap, "menu");

        static int CurrentMap => LobbyState.Instance != null ? LobbyState.Instance.MapIndex.Value : RelayManager.SelectedMap;
        static bool IsHost => Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsServer;
        static bool SpecialOn => LobbyState.Instance != null ? LobbyState.Instance.SpecialEnemies.Value : GameSettings.SpecialEnemies;

        protected override void Build()
        {
            var h = Header(Loc.Get("m_room"), "", "");
            _title = h.title; _sub = h.sub;
            BackButton(Loc.Get("leave"), () => LobbyUI.Instance?.LeaveRoom());
            _map = Stagger(MenuKit.Selector(Root, "Map", TL, new Vector2(X, -330), 780, Loc.Get("m_map"), () => Maps.Get(CurrentMap).Name, d =>
            {
                if (!IsHost) return;
                int n = Maps.All.Length;
                int m = ((CurrentMap + d) % n + n) % n;
                RelayManager.SelectedMap = m;
                LobbyState.Instance?.SetMapRpc(m);
            }));
            _rulesBtn = Stagger(MenuKit.Item(Root, "Rules", TL, new Vector2(X, -426), new Vector2(780, 84), Loc.Get("m_rules"), null, () => { if (IsHost) R.Push(LobbyUI.Rules); }, 34));
            _rules = Stagger(UiKit.Label(Root, "RulesSum", TL, new Vector2(X + 380, -452), new Vector2(376, 34), "", 24, UiKit.Mute, TextAnchor.MiddleRight));
            // xüsusi düşmənlər: host seçir (server doğurur); sağda, otaq kodunun altında
            _special = Stagger(MenuKit.Selector(Root, "Special", TR, new Vector2(-90, -430), 540, Loc.Get("m_special"),
                () => Loc.Get(SpecialOn ? "on" : "off"), d =>
                {
                    if (!IsHost) return;
                    GameSettings.SpecialEnemies = !GameSettings.SpecialEnemies;
                    if (LobbyState.Instance != null) LobbyState.Instance.SpecialEnemies.Value = GameSettings.SpecialEnemies;
                }));
            for (int i = 0; i < _slots.Length; i++)
            {
                var rt = UiKit.At(Root, "Slot" + i, TL, new Vector2(X, -530 - i * 86), new Vector2(780, 76));
                UiKit.Image(rt, MenuKit.PanelBg);
                var bar = UiKit.Image(UiKit.Rect(rt, "Bar", new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(6, 0)), UiKit.Line);
                var name = UiKit.Label(rt, "Name", new Vector2(0, 0.5f), new Vector2(28, 10), new Vector2(460, 40), "", 32, UiKit.Paper, TextAnchor.MiddleLeft, true);
                var role = UiKit.Label(rt, "Role", new Vector2(0, 0.5f), new Vector2(28, -20), new Vector2(460, 28), "", 22, UiKit.Mute, TextAnchor.MiddleLeft);
                var state = UiKit.Label(rt, "State", new Vector2(1, 0.5f), new Vector2(-24, 0), new Vector2(260, 40), "", 22, UiKit.Mute, TextAnchor.MiddleRight, false, UiKit.Mono);
                _slots[i] = (rt, bar, name, role, state);
                Stagger(rt);
            }
            // sağda otaq kodu
            var card = MenuKit.Card(Root, "CodeCard", TR, new Vector2(-90, -150), new Vector2(540, 250));
            MenuKit.Eyebrow(card, "E", TL, new Vector2(34, -30), 480, Loc.Get("m_room_code"));
            _code = UiKit.Label(card, "Code", TL, new Vector2(34, -76), new Vector2(480, 90), "------", 76, UiKit.Paper, TextAnchor.UpperLeft, false, UiKit.Mono);
            MenuKit.Small(card, "Copy", BL, new Vector2(34, 26), new Vector2(240, 60), Loc.Get("m_copy"), () =>
            {
                var c = RelayManager.Instance != null ? RelayManager.Instance.JoinCode : "";
                if (!string.IsNullOrEmpty(c)) { GUIUtility.systemCopyBuffer = c; R.Toast(Loc.Get("m_copied")); }
            }, 24);
            _status = UiKit.Label(Root, "Status", BL, new Vector2(X, 176), new Vector2(900, 34), "", 24, UiKit.Mute, TextAnchor.MiddleLeft);
            _ready = MenuKit.Primary(Root, "Ready", BL, new Vector2(X, 60), new Vector2(380, 98), Loc.Get("ready"), () => LobbyUI.Instance?.ToggleReady(), 40);
            _start = MenuKit.Primary(Root, "Start", BL, new Vector2(X + 400, 60), new Vector2(380, 98), Loc.Get("start"), () => LobbyUI.Instance?.HostStart(), 40);
        }

        public override bool HandleBack() { LobbyUI.Instance?.LeaveRoom(); return true; }

        float _nextTick;
        public override void OnShow() { _shownMap = -1; _nextTick = 0f; Tick(); }

        public override void Tick()
        {
            if (Application.isPlaying && Time.unscaledTime < _nextTick) return;     // saniyədə 5 dəfə kifayətdir
            _nextTick = Time.unscaledTime + 0.2f;
            var nm = Unity.Netcode.NetworkManager.Singleton; var ls = LobbyState.Instance;
            int map = CurrentMap;
            if (map != _shownMap)
            {
                _shownMap = map;
                var md = Maps.Get(map);
                _title.text = UiKit.Up(md.Name);
                _sub.text = md.Sub;
                _map.Refresh();
                if (R.Backdrop) R.Backdrop.Show(Art(map, "menu"));
            }
            _map.SetLocked(!IsHost);
            _rulesBtn.SetEnabled(IsHost);
            if (ls != null && ls.IsServer && ls.Rules.Value != MatchRules.FromSettings().Pack()) ls.Rules.Value = MatchRules.FromSettings().Pack();
            string rs = (ls != null ? MatchRules.Unpack(ls.Rules.Value) : MatchRules.FromSettings()).Summary();
            if (_rules.text != rs) _rules.text = rs;
            _special.SetLocked(!IsHost);
            _special.Refresh();
            _code.text = RelayManager.Instance != null && !string.IsNullOrEmpty(RelayManager.Instance.JoinCode) ? RelayManager.Instance.JoinCode : "------";
            var mdef = Maps.Get(map);
            for (int i = 0; i < _slots.Length; i++)
            {
                var s = _slots[i];
                bool has = ls != null && i < ls.Players.Count;
                if (!has)
                {
                    s.name.text = Loc.Get("m_slot_empty"); s.name.color = UiKit.Mute; s.role.text = ""; s.state.text = ""; s.bar.color = UiKit.Line;
                    continue;
                }
                var p = ls.Players[i];
                var ch = Characters.ForSlot(mdef, i);
                bool me = nm != null && p.ClientId == nm.LocalClientId;
                string nick = PlayerIdentity.Clean(p.Name.ToString());
                s.name.text = (nick.Length > 0 ? nick : $"P{i + 1}") + " · " + ch.Name + (me ? $"  ({Loc.Get("m_you")})" : "");
                s.name.color = UiKit.Paper;
                s.role.text = ch.Role + (p.ClientId == 0 ? "  ·  " + Loc.Get("m_host") : "");
                s.state.text = MenuKit.Spaced(p.Ready ? Loc.Get("m_is_ready") : Loc.Get("m_waiting"));
                s.state.color = p.Ready ? MenuKit.Ok : UiKit.Mute;
                s.bar.color = ch.Color;
            }
            bool ready = ls != null && nm != null && ls.IsReady(nm.LocalClientId);
            _ready.SetTitle(ready ? Loc.Get("notready") : Loc.Get("ready"));
            _start.gameObject.SetActive(IsHost);
            bool canStart = ls != null && ls.AllReady();
            if (_start.interactable != canStart) _start.SetEnabled(canStart);
            _status.text = IsHost ? "" : Loc.Get("m_host_starts");
        }
    }

    // ====================================================================== AYARLAR
    public class SettingsScreen : MenuScreen
    {
        protected override void Build() => SettingsPanel.Build(Root, () => R.Back(), false);
    }

    // ====================================================================== NƏZARƏT (bələdçi)
    public class ControlsScreen : MenuScreen
    {
        protected override void Build()
        {
            Header(Loc.Get("m_controls_title"), Loc.Get("m_controls"), "");
            BackButton();
            string text = GameInput.UsingTouch ? Loc.Get("m_controls_touch") : Loc.Get("m_controls_pc") + "\n\n" + Loc.Get("m_controls_touch");
            var card = MenuKit.Card(Root, "Card", TL, new Vector2(X, -280), new Vector2(1280, 720));
            card.anchorMin = new Vector2(0, 0); card.anchorMax = new Vector2(0, 1); card.pivot = new Vector2(0, 1);
            card.offsetMin = new Vector2(X, 60); card.offsetMax = new Vector2(X + 1280, -280);
            MenuKit.ScrollText(card, "Text", Vector2.zero, Vector2.one, new Vector2(36, 28), new Vector2(-24, -30), text, 28);
        }
    }

    // ====================================================================== mətn ekranı (kreditlər, məxfilik)
    public class TextScreen : MenuScreen
    {
        readonly string _eyebrow, _title; readonly Func<string> _text;
        public TextScreen(string eyebrow, string title, Func<string> text) { _eyebrow = eyebrow; _title = title; _text = text; }

        protected override void Build()
        {
            Header(_eyebrow, _title, "");
            BackButton();
            var card = MenuKit.Card(Root, "Card", TL, new Vector2(X, -280), new Vector2(1280, 720));
            card.anchorMin = new Vector2(0, 0); card.anchorMax = new Vector2(0, 1); card.pivot = new Vector2(0, 1);
            card.offsetMin = new Vector2(X, 60); card.offsetMax = new Vector2(X + 1280, -280);
            MenuKit.ScrollText(card, "Text", Vector2.zero, Vector2.one, new Vector2(36, 28), new Vector2(-24, -30), _text(), 26);
        }
    }

    /// <summary>Ekranın təhlükəsiz sahəsi (kəsik/çıxıntı olan telefonlarda düymələr onun altına düşməsin).</summary>
    public class SafeAreaFit : MonoBehaviour
    {
        Rect _last;
        void OnEnable() => Fit();
        void Update() { if (Screen.safeArea != _last) Fit(); }

        void Fit()
        {
            var sa = Screen.safeArea; _last = sa;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            rt.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
