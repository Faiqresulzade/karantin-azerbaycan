// Baku Quarantine - oyun HUD-u (klassik üslubu): raund (1-5 təbaşir xətləri, sonra qırmızı rəqəm), xal siyahısı və +xal,
// içki ikonları, power-up ikonları və taymerləri, silah/patron/qumbara, nişangah + hitmarker (öldürücü - qırmızı),
// təklif + saxlama zolağı, bildirişlər, can vinyeti, yıxılma/qan itirmə, generator irəliləyişi, Kölgə Əkizi, FPS, fasilə.
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using BakuQuarantine.World;
using UnityEngine;
using UnityEngine.UI;

namespace BakuQuarantine.UI
{
    public class HUDManager : MonoBehaviour
    {
        static readonly Color Red = new Color(0.78f, 0.06f, 0.05f);

        Canvas _c;
        Text _round, _points, _team, _weapon, _ammo, _equip, _timer, _prompt, _announce, _downed, _fps, _reload, _whos, _subtitle, _egg;
        float _subtitleUntil;
        Image _vignette, _hurtFlash, _holdBar, _reviveBar, _bleedBar;
        readonly Image[] _hit = new Image[4];
        RectTransform _promptPanel, _reloadPanel, _subPanel;
        Text _mag, _pointsLbl;
        bool _touch;
        readonly RawImage[] _tally = new RawImage[5]; readonly RawImage[] _digit = new RawImage[3]; ScopeOverlay _scope;
        RectTransform[] _cross = new RectTransform[4];
        readonly List<Image> _perkIcons = new List<Image>();
        readonly List<Text> _perkLetters = new List<Text>();
        readonly Image[] _powerIcons = new Image[PowerUps.Count];
        readonly Text[] _powerTimers = new Text[PowerUps.Count];
        readonly List<Image> _genBars = new List<Image>();
        // "+xal": hazır yazılar öz Canvas-ında - hər xal bütün HUD-u yenidən yığmır, obyekt yaratmır
        const int PopN = 8; const float PopLife = 1.2f, PopMerge = 0.12f;
        Transform _popupRoot; Canvas _popCanvas;
        readonly Text[] _pop = new Text[PopN]; readonly float[] _popLeft = new float[PopN];
        int _popLast = -1, _popSum; float _popBorn = -9f;
        float _announceUntil, _hitUntil, _fpsAcc; int _fpsFrames;
        bool _hitLethal;
        int _roundShown = -1; float _roundPulse;
        PlayerHealth _boundHealth;
        Image _stealth; Text _stealthLbl; bool _stealthOn;
        RectTransform _bomb; Text _bombNum; int _bombShown; Image _bombRing;               // Zaman Bombası: qaytarılacaq raund (janrdaki dairə)
        Image _warp; float _warpAt = -9f;                                                   // zaman qayıdanda ağ-yaşıl parıltı
        RectTransform _breathRt; Image _breathBar; bool _breathOn;
        RectTransform _reticle; Image _reticleRing; bool _reticleOn; Text _attachLbl; float _attachUntil; Attachment _lastAttach;

        void Start()
        {
            gameObject.AddComponent<TouchControlsUI>();
            if (GetComponent<PauseMenu>() == null) gameObject.AddComponent<PauseMenu>();
            Build();
            GameEvents.OnAnnounce += Announce;
            GameEvents.OnLocalHitmarker += OnHit;
            GameEvents.OnLocalPoints += OnPoints;
            GameEvents.OnRoundStarted += OnRound;
            GameEvents.OnSubtitle += OnSubtitle;
            GameEvents.OnNotice += OnNotice;
            GameEvents.OnTimeTravel += OnTimeTravel;
            if (GetComponent<TeamOverlay>() == null) gameObject.AddComponent<TeamOverlay>();
            if (GetComponent<Coach>() == null) gameObject.AddComponent<Coach>().Init((RectTransform)_c.transform);
            if (GetComponent<BakuQuarantine.Audio.AudioDirector>() == null) gameObject.AddComponent<BakuQuarantine.Audio.AudioDirector>();
        }

        void OnDestroy()
        {
            GameEvents.OnAnnounce -= Announce;
            GameEvents.OnLocalHitmarker -= OnHit;
            GameEvents.OnLocalPoints -= OnPoints;
            GameEvents.OnRoundStarted -= OnRound;
            GameEvents.OnSubtitle -= OnSubtitle;
            GameEvents.OnNotice -= OnNotice;
            GameEvents.OnTimeTravel -= OnTimeTravel;
        }

        void OnTimeTravel(int round) => _warpAt = Time.unscaledTime;

        void OnNotice(string text)
        {
            if (_announce == null) return;
            _announce.text = text; _announce.color = UiKit.Brass; _announceUntil = Time.time + 3f;
        }

        void OnSubtitle(string who, Color c, string text)
        {
            if (_subtitle == null) return;
            _subtitle.text = $"<color=#{ColorUtility.ToHtmlStringRGB(c)}>{who}:</color> {text}";
            _subtitleUntil = Time.time + Mathf.Clamp(text.Length * 0.075f, 3.5f, 8f);
        }

        void Build()
        {
            _c = UiKit.Canvas("HUD", 1);
            var r = _c.transform;
            _touch = GameInput.UsingTouch;
            float lx = _touch ? 110f : 0f;          // toxunmada yuxarı solda FASİLƏ düyməsi var

            // can vinyeti (BQ: kənarlarda qırmızı radial), zərbə parıltısı
            _vignette = UiKit.Image(UiKit.Stretch(r, "DamageVignette"), new Color(0.6f, 0, 0, 0), UiKit.Radial);
            _hurtFlash = UiKit.Image(UiKit.Stretch(r, "HurtFlash"), new Color(1f, 0, 0, 0), UiKit.Radial);
            // zombilərdən gizlənmə (Kərkəs qazı): yaşıl kənar + qısa yazı
            _stealth = UiKit.Image(UiKit.Stretch(r, "Stealth"), new Color(0.35f, 0.8f, 0.15f, 0.55f), UiKit.Radial);
            _stealthLbl = UiKit.Label(r, "StealthLbl", new Vector2(0.5f, 0), new Vector2(0, _touch ? 400 : 260), new Vector2(900, 40), Loc.Get("stealth"), 28, new Color(0.7f, 1f, 0.45f), TextAnchor.MiddleCenter, true);
            _stealth.gameObject.SetActive(false); _stealthLbl.gameObject.SetActive(false);
            gameObject.AddComponent<KerkesVision>().Init((RectTransform)r);

            // yuxarı sol: raund (1-5 təbaşir xətləri, sonra qırmızı rəqəm - stensil şrift)
            _round = UiKit.Label(r, "Round", new Vector2(0, 1), new Vector2(130 + lx, -95), new Vector2(260, 150), "", 130, Red, TextAnchor.MiddleLeft, false, UiKit.Display);
            for (int i = 0; i < 5; i++)
            {
                // qanla çəkilmiş işarələr (tools/ui/round_marks.py)
                var t = UiKit.At(r, "Tally" + i, new Vector2(0, 1), i < 4 ? new Vector2(58 + lx + i * 34, -98) : new Vector2(109 + lx, -98), i < 4 ? new Vector2(38, 134) : new Vector2(176, 140));
                _tally[i] = Mark(t, "t" + i);
            }
            for (int i = 0; i < 3; i++) _digit[i] = Mark(UiKit.At(r, "Digit" + i, new Vector2(0, 1), new Vector2(82 + lx + i * 84, -98), new Vector2(100, 146)), "d0");
            _scope = gameObject.AddComponent<ScopeOverlay>(); _scope.Init((RectTransform)r);
            // yuxarı orta: taymer, generatorlar, power-up-lar
            _timer = UiKit.Label(r, "Timer", new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(800, 50), "", 36, new Color(1f, 0.85f, 0.4f), TextAnchor.MiddleCenter, true);
            for (int i = 0; i < PowerUps.Count; i++)
            {
                var rt = UiKit.At(r, "PU" + i, new Vector2(0.5f, 1), new Vector2((i - (PowerUps.Count - 1) * 0.5f) * 100, -130), new Vector2(76, 76));
                var icon = ArtLibrary.PowerUpIcon((PowerUpKind)i);
                _powerIcons[i] = UiKit.Image(rt, icon != null ? Color.white : PowerUps.Colors[i], icon != null ? icon : UiKit.Circle);
                if (icon == null) UiKit.Text(UiKit.Stretch(rt, "L"), PowerUps.Name((PowerUpKind)i).Substring(0, 1), 34, Color.black, TextAnchor.MiddleCenter, true);
                _powerTimers[i] = UiKit.Label(rt, "T", new Vector2(0.5f, 0), new Vector2(0, -18), new Vector2(90, 30), "", 22, UiKit.TextMain);
                rt.gameObject.SetActive(false);
            }
            // yuxarı sağ: xal + komanda + içkilər
            _pointsLbl = UiKit.Label(r, "PointsLbl", new Vector2(1, 1), new Vector2(-180, -28), new Vector2(320, 26), UiKit.Up(Loc.Get("points_lbl")), 20, UiKit.Brass, TextAnchor.MiddleRight, false, UiKit.Mono);
            _points = UiKit.Label(r, "Points", new Vector2(1, 1), new Vector2(-180, -72), new Vector2(320, 70), "", 64, UiKit.Paper, TextAnchor.MiddleRight, false, UiKit.Display);
            _popupRoot = UiKit.At(r, "Popups", new Vector2(1, 1), new Vector2(-380, -60), new Vector2(10, 10));
            _popCanvas = _popupRoot.gameObject.AddComponent<Canvas>();
            for (int i = 0; i < PopN; i++)
            {
                _pop[i] = UiKit.Label(_popupRoot, "Pop", Vector2.zero, Vector2.zero, new Vector2(160, 40), "", 40, UiKit.Brass, TextAnchor.MiddleRight, false, UiKit.Display);
                _pop[i].enabled = false;
            }
            _team = UiKit.Label(r, "Team", new Vector2(1, 1), new Vector2(-180, -160), new Vector2(360, 140), "", 28, UiKit.TextMain, TextAnchor.UpperRight);
            _fps = UiKit.Label(r, "Fps", new Vector2(1, 1), new Vector2(-690, -25), new Vector2(560, 30), "", 20, new Color(1, 1, 1, 0.55f), TextAnchor.MiddleRight);
            // Easter egg: götürülmüş möhürlər/akkumulyatorlar
            _egg = UiKit.Label(r, "EggParts", new Vector2(1, 1), new Vector2(-480, -60), new Vector2(320, 32), "", 22, new Color(0.55f, 0.8f, 1f, 0.9f), TextAnchor.MiddleRight);
            if (!_touch) UiKit.Button(r, "Pause", new Vector2(1, 1), new Vector2(-560, -60), new Vector2(90, 70), "II", TogglePause, 34);
            // aşağı sağ (PC; toxunmada silah yuvaları göstərir): BQ #ammo - mis rəngli ad, iri daraq rəqəmi, ehtiyat
            _weapon = UiKit.Label(r, "Weapon", new Vector2(1, 0), new Vector2(-260, 190), new Vector2(480, 44), "", 40, UiKit.Brass, TextAnchor.MiddleRight, true);
            _mag = UiKit.Label(r, "Mag", new Vector2(1, 0), new Vector2(-200, 110), new Vector2(360, 140), "", 150, UiKit.Paper, TextAnchor.LowerRight, false, UiKit.Display);
            _ammo = UiKit.Label(r, "Ammo", new Vector2(1, 0), new Vector2(-60, 92), new Vector2(160, 70), "", 66, new Color(1, 1, 1, 0.6f), TextAnchor.LowerLeft, false, UiKit.Display);
            _equip = UiKit.Label(r, "Equip", new Vector2(1, 0), new Vector2(-260, 36), new Vector2(480, 36), "", 28, new Color(1, 1, 1, 0.75f), TextAnchor.MiddleRight);
            foreach (var t in new[] { _weapon, _mag, _ammo, _equip }) t.gameObject.SetActive(!_touch);
            // doldurma xəbərdarlığı (BQ #hint: panel + mis alt xətt)
            _reloadPanel = UiKit.At(r, "ReloadHint", new Vector2(0.5f, 0.5f), new Vector2(0, -120), new Vector2(420, 60));
            UiKit.Image(_reloadPanel, UiKit.Panel);
            UiKit.Image(UiKit.Rect(_reloadPanel, "Line", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 5)), UiKit.Brass);
            _reload = UiKit.Text(UiKit.Stretch(_reloadPanel, "T"), "", 40, UiKit.Paper, TextAnchor.MiddleCenter, true);
            _reloadPanel.gameObject.SetActive(false);
            // mərkəz: nişangah, hitmarker, təklif
            // nişangah (BQ: nazik xətlər, kölgəli)
            for (int i = 0; i < 4; i++)
            {
                _cross[i] = UiKit.At(r, "Cross" + i, new Vector2(0.5f, 0.5f), Vector2.zero, i < 2 ? new Vector2(5, 24) : new Vector2(24, 5));
                UiKit.Image(_cross[i], new Color(0.95f, 0.94f, 0.9f, 0.9f));
                var sh = _cross[i].gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.6f); sh.effectDistance = new Vector2(1, -1);
            }
            _reticle = UiKit.At(r, "Reticle", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 120));
            _reticleRing = UiKit.Image(UiKit.Stretch(_reticle, "Ring"), new Color(1f, 0.12f, 0.08f, 0.55f), UiKit.RingThin);
            UiKit.Image(UiKit.At(_reticle, "Dot", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(9, 9)), new Color(1f, 0.12f, 0.08f, 0.95f), UiKit.Circle);
            _reticle.gameObject.SetActive(false);
            _attachLbl = UiKit.Label(r, "Attach", new Vector2(0.5f, 0.5f), new Vector2(0, -260), new Vector2(900, 40), "", 30, new Color(0.8f, 0.6f, 1f), TextAnchor.MiddleCenter, true);
            _attachLbl.gameObject.SetActive(false);
            // hitmarker (BQ: mərkəzdə boşluqlu X; öldürücü - qırmızı və qalın)
            var hm = UiKit.At(r, "Hitmarker", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(70, 70));
            hm.localRotation = Quaternion.Euler(0, 0, 45f);
            for (int i = 0; i < 4; i++)
            {
                var bar = UiKit.At(hm, "H" + i, new Vector2(0.5f, 0.5f), i == 0 ? new Vector2(0, 22) : i == 1 ? new Vector2(0, -22) : i == 2 ? new Vector2(22, 0) : new Vector2(-22, 0), i < 2 ? new Vector2(5, 26) : new Vector2(26, 5));
                _hit[i] = UiKit.Image(bar, new Color(1, 1, 1, 0));
            }
            // təklif (BQ #prompt: panel, altında mis irəliləyiş xətti)
            _promptPanel = UiKit.At(r, "PromptPanel", new Vector2(0.5f, 0.5f), new Vector2(0, -190), new Vector2(800, 70));
            UiKit.Image(_promptPanel, UiKit.Panel);
            _prompt = UiKit.Text(UiKit.Rect(_promptPanel, "T", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0, 3), Vector2.zero), "", 44, UiKit.Paper, TextAnchor.MiddleCenter, true);
            _holdBar = UiKit.Bar(_promptPanel, "HoldBar", new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(740, 7), new Color(0.95f, 0.94f, 0.9f, 0.15f), UiKit.Brass);
            _announce = UiKit.Label(r, "Announce", new Vector2(0.5f, 0.5f), new Vector2(0, 250), new Vector2(1700, 130), "", 104, Red, TextAnchor.MiddleCenter, false, UiKit.Display);
            _downed = UiKit.Label(r, "Downed", new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(1400, 80), "", 64, new Color(1f, 0.4f, 0.35f), TextAnchor.MiddleCenter, false, UiKit.Display);
            _bleedBar = UiKit.Bar(r, "BleedBar", new Vector2(0.5f, 0.5f), new Vector2(0, 110), new Vector2(420, 12), new Color(0, 0, 0, 0.6f), new Color(0.85f, 0.15f, 0.1f));
            _reviveBar = UiKit.Bar(r, "ReviveBar", new Vector2(0.5f, 0.5f), new Vector2(0, 85), new Vector2(420, 18), new Color(0, 0, 0, 0.6f), new Color(0.3f, 0.8f, 1f));
            _subPanel = UiKit.At(r, "SubtitlePanel", new Vector2(0.5f, _touch ? 1 : 0), new Vector2(0, _touch ? -350 : 190), new Vector2(1200, 56));      // telefonda yuxarıda: aşağıda uzun cümlə düymələrin altına düşürdü
            UiKit.Image(_subPanel, new Color(0.06f, 0.07f, 0.05f, 0.66f));
            _subtitle = UiKit.Text(UiKit.Stretch(_subPanel, "T"), "", 34, UiKit.TextMain, TextAnchor.MiddleCenter);
            _subtitle.supportRichText = true; _subtitle.horizontalOverflow = HorizontalWrapMode.Wrap; _subtitle.verticalOverflow = VerticalWrapMode.Overflow;
            // Zaman Bombası: raund göstəricisinin altında dairə, içində qayıdılacaq raund
            _bomb = UiKit.At(r, "TimeBomb", new Vector2(0, 1), new Vector2(64 + lx, -205), new Vector2(76, 76));
            UiKit.Image(_bomb, new Color(0f, 0f, 0f, 0.45f), UiKit.Disc);
            _bombRing = UiKit.Image(UiKit.Stretch(_bomb, "Ring"), new Color(0.45f, 1f, 0.6f, 0.95f), UiKit.Ring);
            _bombNum = UiKit.Text(UiKit.Stretch(_bomb, "N"), "", 38, new Color(0.7f, 1f, 0.8f), TextAnchor.MiddleCenter, false, UiKit.Display);
            _bomb.gameObject.SetActive(false);
            // snayper nəfəsi: nişangahın altında nazik xətt
            _breathBar = UiKit.Bar(r, "Breath", new Vector2(0.5f, 0.5f), new Vector2(0, -96), new Vector2(170, 5), new Color(0, 0, 0, 0.45f), new Color(0.75f, 0.9f, 1f, 0.85f));
            _breathRt = (RectTransform)_breathBar.transform.parent; _breathRt.gameObject.SetActive(false);
            _warp = UiKit.Image(UiKit.Stretch(r, "Warp"), new Color(0.75f, 1f, 0.85f, 0f), UiKit.Square);
            _warp.gameObject.SetActive(false);
            _whos = UiKit.Label(r, "WhosWho", new Vector2(0.5f, 1), new Vector2(0, -210), new Vector2(1200, 44), "", 30, new Color(0.85f, 0.55f, 1f), TextAnchor.MiddleCenter, true);

        }

        /// <summary>Fasilə menyusu (PauseMenu): PC-də "II" düyməsi, toxunmada yuxarı solda, Android "geri" / Esc.</summary>
        public void TogglePause() => PauseMenu.Instance?.Toggle();

        // ================================================================ hadisələr
        void Announce(string key, int arg)
        {
            string s = Loc.Get(key);
            if (key == "perma_on" || key == "perma_off") s = string.Format(s, PermaPerks.Name(arg));
            else if (key == "gd_built" || key == "gd_broken") s = string.Format(s, Gadgets.Name((Gadget)arg));
            else if (s.Contains("{0}")) s = string.Format(s, arg);
            else if (key == "gen_on" || key == "gen_done" || key == "gen_lost" || key == "gen_attack" || key == "gen_defended") s += $" ({arg})";
            _announce.text = s;
            bool good = key.StartsWith("powerup_") || key == "perma_on" || key == "gd_built" || key == "gd_ready" || key == "heads_done" || key == "axe_got" || key == "torch_done"
                        || key == "torch_lit" || key == "head_full" || key == "defend_done" || key.StartsWith("bomb_");
            _announce.color = good ? new Color(0.5f, 1f, 0.5f) : Red;
            _announceUntil = Time.time + 3.2f;
        }

        void OnRound(int r) => _roundPulse = 3f;                       // diskə yazma: PlayerStats.JournalTick (raundda bir dəfə)

        void OnHit(bool lethal) { _hitUntil = Time.time + (lethal ? 0.25f : 0.15f); _hitLethal = lethal; }

        void OnPoints(int p)
        {
            if (_popupRoot == null) return;
            // eyni anda gələnlər (qırma, partlayış) bir yazıda toplanır
            if (_popLast >= 0 && Time.time - _popBorn < PopMerge) _popSum += p;
            else
            {
                _popLast = (_popLast + 1) % PopN; _popSum = p; _popBorn = Time.time; _popLeft[_popLast] = PopLife;
                _pop[_popLast].rectTransform.anchoredPosition = new Vector2(Random.Range(-20f, 20f), Random.Range(-10f, 10f));
                _pop[_popLast].canvasRenderer.SetAlpha(1f);
                _pop[_popLast].enabled = true;
            }
            _pop[_popLast].text = "+" + _popSum;
        }

        /// <summary>Yazılar yuxarı üzür və sönür.</summary>
        void TickPops()
        {
            if (_popCanvas.enabled != _c.enabled) _popCanvas.enabled = _c.enabled;
            for (int i = 0; i < PopN; i++)
            {
                if (_popLeft[i] <= 0f) continue;
                _popLeft[i] -= Time.deltaTime;
                if (_popLeft[i] <= 0f) { _pop[i].enabled = false; continue; }
                _pop[i].rectTransform.anchoredPosition += new Vector2(-30f, 60f) * Time.deltaTime;
                _pop[i].canvasRenderer.SetAlpha(Mathf.Clamp01(_popLeft[i]));
            }
        }

        // ================================================================ hər kadr
        // Bütün mətnlər yalnız dəyər dəyişəndə yazılır: əvvəl hər kadr yeni sətirlər yaradılırdı (xal, patron, silah adı,
        // taymerlər, komanda siyahısı) - bu, bir neçə saniyədən bir GC ilişməsi verirdi. Ölçü hesablamaları (preferredWidth)
        // da yalnız mətn dəyişəndə edilir.
        int _lastPoints = int.MinValue, _lastClip = -1, _lastReserve = -1, _lastWeaponId = int.MinValue, _lastLethal = -1, _lastTactical = -1;
        int _lastSuspended = -1, _lastPerkMask = -1, _lastWhos = -1, _lastTimer = -1;
        bool _lastUpg, _lastCross = true, _lastHitOn, _lastHitLethal;
        float _lastSpread = -1f, _lastVignette = -1f, _teamAt, _heartAt;
        Color _lastCrossCol;
        string _lastReload = null, _lastPrompt = null, _lastSubtitle = null;
        readonly int[] _lastPowerSec = new int[PowerUps.Count];
        Image[] _crossImg;
        WeaponSystem _ws; MobileFPSController _ctrl;
        readonly StringBuilder _sb = new StringBuilder(256);
        readonly List<PlayerStats> _teamTmp = new List<PlayerStats>();
        static readonly string[] Nums = BuildNums();
        static string[] BuildNums() { var a = new string[1000]; for (int i = 0; i < a.Length; i++) a[i] = i.ToString(); return a; }
        static string Num(int v) => v >= 0 && v < Nums.Length ? Nums[v] : v.ToString();

        // ---- co-op: yıxılmış yoldaşın üstündə diriltmə işarəsi (divardan görünür; ekrandan kənardadırsa kənarda istiqamət)
        sealed class ReviveMarker { public RectTransform Rt; public Image Ring, Fill, Icon; public Text Dist; }
        readonly List<ReviveMarker> _revive = new List<ReviveMarker>();

        ReviveMarker NewReviveMarker()
        {
            var rt = UiKit.At(_c.transform, "ReviveMarker", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84, 84));
            var m = new ReviveMarker { Rt = rt };
            m.Fill = UiKit.Image(UiKit.Stretch(rt, "Fill"), new Color(0.85f, 0.1f, 0.08f, 0.55f), UiKit.Circle);
            m.Fill.type = Image.Type.Filled; m.Fill.fillMethod = Image.FillMethod.Radial360; m.Fill.fillOrigin = (int)Image.Origin360.Top;
            m.Ring = UiKit.Image(UiKit.Stretch(rt, "Ring"), Color.white, UiKit.Ring);
            var ic = UiKit.Icon("heart");
            m.Icon = UiKit.Image(UiKit.At(rt, "Icon", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44, 44)), Color.white, ic != null ? ic : UiKit.Circle);
            m.Dist = UiKit.Label(rt, "Dist", new Vector2(0.5f, 0f), new Vector2(0, -22), new Vector2(200, 34), "", 26, Color.white, TextAnchor.MiddleCenter, true, UiKit.Mono);
            _revive.Add(m);
            return m;
        }

        void UpdateReviveMarkers()
        {
            var cam = Camera.main;
            var me = PlayerHealth.Local;
            var canvas = (RectTransform)_c.transform;
            int n = 0;
            if (cam != null)
            {
                foreach (var p in PlayerHealth.All)
                {
                    if (p == null || p == me || !p.IsDowned) continue;
                    var m = n < _revive.Count ? _revive[n] : NewReviveMarker();
                    n++;
                    var wp = p.transform.position + Vector3.up * 1.1f;
                    var sp = cam.WorldToScreenPoint(wp);
                    bool behind = sp.z < 0f;
                    if (behind) { sp.x = Screen.width - sp.x; sp.y = Screen.height - sp.y; }
                    float mg = Screen.height * 0.07f;
                    bool off = behind || sp.x < mg || sp.x > Screen.width - mg || sp.y < mg || sp.y > Screen.height - mg;
                    if (off)
                    {
                        // ekranın kənarına sıx (mərkəzdən istiqamət)
                        var c = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                        var d = new Vector2(sp.x, sp.y) - c; if (behind && d.sqrMagnitude < 1f) d = Vector2.down;
                        float kx = (Screen.width * 0.5f - mg) / Mathf.Max(1e-3f, Mathf.Abs(d.x)), ky = (Screen.height * 0.5f - mg) / Mathf.Max(1e-3f, Mathf.Abs(d.y));
                        var e = c + d * Mathf.Min(kx, ky);
                        sp.x = e.x; sp.y = e.y;
                    }
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, new Vector2(sp.x, sp.y), null, out var lp);
                    m.Rt.anchoredPosition = lp;
                    m.Rt.localScale = Vector3.one * (off ? 0.8f : 1f);
                    float bleed = Mathf.Clamp01(p.BleedLeft / Mathf.Max(1f, GameConfig.BleedOutTime));
                    m.Fill.fillAmount = bleed;
                    bool flash = Mathf.Repeat(Time.time * (bleed < 0.3f ? 3f : 1.6f), 1f) < 0.5f;
                    m.Ring.color = flash ? Color.white : new Color(1f, 0.35f, 0.3f);
                    m.Icon.color = flash ? new Color(1f, 0.3f, 0.25f) : Color.white;
                    float dist = me != null ? Vector3.Distance(me.transform.position, p.transform.position) : 0f;
                    m.Dist.text = $"{dist:0} m";
                    if (!m.Rt.gameObject.activeSelf) m.Rt.gameObject.SetActive(true);
                }
            }
            for (int i = n; i < _revive.Count; i++) if (_revive[i].Rt.gameObject.activeSelf) _revive[i].Rt.gameObject.SetActive(false);
        }

        void Update()
        {
            if (_c == null) return;
            UpdateReviveMarkers();
            _fpsAcc += Time.unscaledDeltaTime; _fpsFrames++;
            if (_fpsAcc >= 0.5f)
            {
                _fps.text = GameSettings.ShowFps ? PerfText(_fpsFrames / _fpsAcc) : "";
                _fpsAcc = 0; _fpsFrames = 0;
            }

            var gs = GameStateManager.Instance; var h = PlayerHealth.Local; var st = PlayerStats.Local;
            if (h != _boundHealth)
            {
                _boundHealth = h;
                _ws = h ? h.GetComponent<WeaponSystem>() : null; _ctrl = h ? h.GetComponent<MobileFPSController>() : null;
                if (h) h.OnHurt += () => { if (_hurtFlash) _hurtFlash.color = new Color(1f, 0, 0, 0.35f); };
            }
            var ws = _ws; var ctrl = _ctrl;
            bool ready = gs != null && h != null;
            bool show = ready && gs.State.Value != GameState.MatchEnded && Time.time >= PlayerHealth.HudOffUntil;   // EMP: HUD sönür
            if (_c.enabled != show) _c.enabled = show;
            TickPops();
            if (!ready) return;

            UpdateRound(gs);
            if (gs.State.Value == GameState.Extraction)
            {
                int left = Mathf.RoundToInt(gs.TimeLeft);
                if (left != _lastTimer) { _lastTimer = left; _timer.text = Loc.Get("extraction") + "  " + Num(left); }
            }
            else if (_lastTimer != -1) { _lastTimer = -1; _timer.text = ""; }

            // power-up-lar
            for (int i = 0; i < PowerUps.Count; i++)
            {
                float left = gs.PowerUpLeft((PowerUpKind)i);
                bool on = left > 0f;
                var go = _powerIcons[i].transform.gameObject;
                if (go.activeSelf != on) go.SetActive(on);
                if (on)
                {
                    int sec = Mathf.RoundToInt(left);
                    if (sec != _lastPowerSec[i]) { _lastPowerSec[i] = sec; _powerTimers[i].text = Num(sec); }
                    var c = _powerIcons[i].color; c.a = left < 5f && Mathf.Repeat(Time.time * 4f, 1f) < 0.5f ? 0.3f : 1f; _powerIcons[i].color = c;
                }
                else _lastPowerSec[i] = -1;
            }
            UpdateGenerators();
            UpdateQuestHud(gs, ws);

            // xal + komanda (komanda siyahısı saniyədə 4 dəfə)
            if (st && st.Points.Value != _lastPoints) { _lastPoints = st.Points.Value; _points.text = Num(_lastPoints); }
            if (Time.unscaledTime >= _teamAt)
            {
                _teamAt = Time.unscaledTime + 0.25f;
                UpdateTeam(st);
            }

            // silah
            if (ws)
            {
                int id = ws.CurrentWeaponId; bool upg = ws.CurrentUpgraded;
                var att = ws.CurrentAttach;
                if (id != _lastWeaponId || upg != _lastUpg || att != _lastAttach)
                {
                    if (att != Attachment.None && att != _lastAttach) { _attachLbl.text = Attachments.Name(att) + " - " + Attachments.Desc(att); _attachUntil = Time.time + 4f; _attachLbl.gameObject.SetActive(true); }
                    _lastWeaponId = id; _lastUpg = upg; _lastAttach = att;
                    _weapon.text = UiKit.Up(Weapons.DisplayName(id, upg)) + (att != Attachment.None ? " + " + UiKit.Up(Attachments.Name(att)) : "");
                    _weapon.color = upg ? new Color(0.8f, 0.55f, 1f) : UiKit.Brass;
                }
                int clip = ws.Clip, reserve = ws.Reserve;
                if (clip != _lastClip) { _lastClip = clip; _mag.text = Num(clip); }
                if (reserve != _lastReserve) { _lastReserve = reserve; _ammo.text = Num(reserve); }
                var d = ws.CurrentDef;
                int quarter = Mathf.Max(1, Weapons.MagFor(d, upg) / 4);
                _mag.color = clip <= quarter ? UiKit.Danger : UiKit.Paper;
                int lethal = ws.Lethal.Value, tact = ws.Tactical.Value;
                if (lethal != _lastLethal || tact != _lastTactical)
                {
                    _lastLethal = lethal; _lastTactical = tact;
                    _equip.text = $"{Loc.Get("frag")} ×{lethal}" + (tact > 0 ? $"   {Loc.Get(ws.TacticalKind.Value == 2 ? "timebomb" : ws.TacticalKind.Value == 1 ? "emp" : "decoy")} ×{tact}" : "");
                }
                bool lowMag = clip <= quarter && reserve > 0;
                string rl = ws.IsReloading ? "" : clip == 0 && reserve == 0 ? Loc.Get("no_ammo") : lowMag ? Loc.Get("reload_hint") : "";
                if (!ReferenceEquals(rl, _lastReload) && rl != _lastReload)
                {
                    _lastReload = rl;
                    _reload.text = rl;
                    bool vis = rl.Length > 0;
                    _reloadPanel.gameObject.SetActive(vis);
                    if (vis) _reloadPanel.sizeDelta = new Vector2(_reload.preferredWidth + 70, 66);
                }
                float spread = ws.IsAds ? 6f : 18f + (ws.IsFiring ? 10f : 0f);
                var col = ws.AimOnTarget ? new Color(1f, 0.25f, 0.2f, 0.9f) : new Color(1, 1, 1, 0.85f);
                bool showCross = h.Life.Value != LifeState.Dead && ws.AdsBlend < 0.6f;
                // kollimator / optik: nişanda mərkəzdə qırmızı nöqtə (optikdə əlavə halqa)
                bool dot = ws.AdsBlend > 0.85f && !ws.ScopeView && (att == Attachment.Reflex || att == Attachment.Optic || ws.SightDot);
                _scope.Tick(ws);
                if (dot != _reticleOn) { _reticleOn = dot; _reticle.gameObject.SetActive(dot); }
                if (dot && _reticleRing.enabled != (att == Attachment.Optic)) _reticleRing.enabled = att == Attachment.Optic;
                if (_attachUntil > 0f && Time.time > _attachUntil) { _attachUntil = 0f; _attachLbl.gameObject.SetActive(false); }
                if (spread != _lastSpread)
                {
                    _lastSpread = spread;
                    _cross[0].anchoredPosition = new Vector2(0, spread); _cross[1].anchoredPosition = new Vector2(0, -spread);
                    _cross[2].anchoredPosition = new Vector2(spread, 0); _cross[3].anchoredPosition = new Vector2(-spread, 0);
                }
                if (_crossImg == null) { _crossImg = new Image[4]; for (int i = 0; i < 4; i++) _crossImg[i] = _cross[i].GetComponent<Image>(); }
                if (showCross != _lastCross || col != _lastCrossCol)
                {
                    _lastCross = showCross; _lastCrossCol = col;
                    for (int i = 0; i < 4; i++) { _cross[i].gameObject.SetActive(showCross); _crossImg[i].color = col; }
                }
            }
            bool hitOn = Time.time < _hitUntil;
            if (hitOn != _lastHitOn || _hitLethal != _lastHitLethal)
            {
                _lastHitOn = hitOn; _lastHitLethal = _hitLethal;
                var hc = hitOn ? (_hitLethal ? UiKit.Danger : new Color(1, 1, 1, 0.95f)) : new Color(1, 1, 1, 0f);
                for (int i = 0; i < 4; i++) { _hit[i].color = hc; _hit[i].rectTransform.sizeDelta = i < 2 ? new Vector2(_hitLethal ? 7 : 5, 26) : new Vector2(26, _hitLethal ? 7 : 5); }
            }

            int perkMask = h.OwnedPerks, susp = h.SuspendedPerks.Value;
            if (perkMask != _lastPerkMask || susp != _lastSuspended) { _lastPerkMask = perkMask; _lastSuspended = susp; UpdatePerks(perkMask, susp); }
            bool hidden = h.IsAlive && h.IsStealthed;
            if (hidden != _stealthOn) { _stealthOn = hidden; _stealth.gameObject.SetActive(hidden); _stealthLbl.gameObject.SetActive(hidden); }

            // can
            float hpFrac = h.MaxHp.Value > 0 ? h.Hp.Value / h.MaxHp.Value : 1f;
            float vig = h.IsAlive ? Mathf.Clamp01((0.75f - hpFrac) * 1.6f) : 0.8f;
            if (Mathf.Abs(vig - _lastVignette) > 0.004f) { _lastVignette = vig; _vignette.color = new Color(0.6f, 0, 0, vig); }
            // ürək döyüntüsü: can azaldıqca sürətlənir və gurlaşır; yıxılanda yavaş və ağır
            if ((h.IsAlive && hpFrac < 0.45f) || h.IsDowned)
            {
                if (Time.time >= _heartAt)
                {
                    float k = h.IsDowned ? 1f : Mathf.InverseLerp(0.45f, 0.12f, hpFrac);
                    _heartAt = Time.time + Mathf.Lerp(1.05f, 0.6f, k) * (h.IsDowned ? 1.35f : 1f);
                    ProcAudio.PlayUi(ProcAudio.Heartbeat(), Mathf.Lerp(0.3f, 0.85f, k));
                }
            }
            else _heartAt = 0f;
            if (_hurtFlash.color.a > 0f) _hurtFlash.color = new Color(1f, 0, 0, Mathf.MoveTowards(_hurtFlash.color.a, 0f, Time.deltaTime * 1.2f));

            // təklif / saxlama
            string prompt = ctrl ? ctrl.Prompt : "";
            if (prompt != _lastPrompt)
            {
                _lastPrompt = prompt;
                _prompt.text = prompt;
                bool hasPrompt = prompt.Length > 0;
                if (_promptPanel.gameObject.activeSelf != hasPrompt) _promptPanel.gameObject.SetActive(hasPrompt);
                if (hasPrompt)
                {
                    float pw = _prompt.preferredWidth + 70f;
                    _promptPanel.sizeDelta = new Vector2(pw, 78);
                    ((RectTransform)_holdBar.transform.parent).sizeDelta = new Vector2(pw - 40f, 7);
                }
            }
            float hold = ctrl ? ctrl.HoldProgress : 0f;
            bool holdVis = hold > 0.001f;
            var holdGo = _holdBar.transform.parent.gameObject;
            if (holdGo.activeSelf != holdVis) holdGo.SetActive(holdVis);
            if (holdVis) _holdBar.fillAmount = hold;

            // yıxılma / ölüm / kölgə əkiz
            string downed = h.IsDowned ? (h.SelfReviving.Value ? Loc.Get("self_reviving") : Loc.Get("downed")) : h.IsDead ? Loc.Get("dead") : "";
            if (_downed.text != downed) _downed.text = downed;
            bool bleedVis = h.IsDowned && !h.SelfReviving.Value;
            var bleedGo = _bleedBar.transform.parent.gameObject;
            if (bleedGo.activeSelf != bleedVis) bleedGo.SetActive(bleedVis);
            if (bleedVis) _bleedBar.fillAmount = h.BleedLeft / GameConfig.BleedOutTime;
            bool rev = h.IsDowned && h.ReviveProgress.Value > 0f;
            var revGo = _reviveBar.transform.parent.gameObject;
            if (revGo.activeSelf != rev) revGo.SetActive(rev);
            if (rev) _reviveBar.fillAmount = h.ReviveProgress.Value;
            int whos = h.WhosWhoActive.Value ? Mathf.RoundToInt(h.BleedLeft) : -1;
            if (whos != _lastWhos) { _lastWhos = whos; _whos.text = whos >= 0 ? Loc.Get("whoswho") + "  " + Num(whos) : ""; }
            var wsEgg = WorldState.Instance;
            if (_egg != null && wsEgg != null && wsEgg.SealState.Count > 0 && Time.frameCount % 15 == 0)
            {
                int taken = wsEgg.SealsTaken, total = wsEgg.SealState.Count;
                string egg = taken == 0 || wsEgg.RitualStarted ? (wsEgg.RitualRunning ? Num(Mathf.RoundToInt(wsEgg.RitualLeft)) : "") : Loc.Format("ritual_need", taken, total);
                if (_egg.text != egg) _egg.text = egg;
            }

            float a = Mathf.Clamp01(_announceUntil - Time.time);
            var ac = _announce.color; if (ac.a != a) { ac.a = a; _announce.color = ac; }
            if (_subtitle && Time.time > _subtitleUntil && _subtitle.text.Length > 0) _subtitle.text = "";
            string subText = _subtitle ? _subtitle.text : "";
            if (subText != _lastSubtitle)
            {
                _lastSubtitle = subText;
                bool sub = subText.Length > 0;
                if (_subPanel.gameObject.activeSelf != sub) _subPanel.gameObject.SetActive(sub);
                if (sub) { float max = _touch ? 940f : 1500f, w = _subtitle.preferredWidth; int lines = Mathf.CeilToInt(w * 1.04f / (max - 60f)); _subPanel.sizeDelta = new Vector2(Mathf.Min(max, w + 64f), 56f + 40f * (lines - 1)); }
            }
        }

        void UpdateQuestHud(GameStateManager gs, WeaponSystem ws)
        {
            int br = gs.BombRound.Value;
            if (br != _bombShown)
            {
                _bombShown = br;
                _bomb.gameObject.SetActive(br > 0);
                if (br > 0) _bombNum.text = Num(br);
            }
            if (br > 0) { var c = _bombRing.color; c.a = 0.55f + 0.4f * Mathf.Abs(Mathf.Sin(Time.time * Mathf.PI)); _bombRing.color = c; }
            float w = Time.unscaledTime - _warpAt;
            bool warp = w < 1.6f;
            if (_warp.gameObject.activeSelf != warp) _warp.gameObject.SetActive(warp);
            if (warp) _warp.color = new Color(0.75f, 1f, 0.85f, w < 0.15f ? w / 0.15f : Mathf.Clamp01(1f - (w - 0.15f) / 1.45f));
            float b = ws ? ws.Breath : -1f;
            bool on = b >= 0f && b < 0.999f;
            if (on != _breathOn) { _breathOn = on; _breathRt.gameObject.SetActive(on); }
            if (on) { _breathBar.fillAmount = b; _breathBar.color = b < 0.3f ? new Color(1f, 0.45f, 0.35f, 0.9f) : new Color(0.75f, 0.9f, 1f, 0.85f); }
        }

        void UpdateTeam(PlayerStats st)
        {
            if (PlayerStats.All.Count <= 1) { if (_team.text.Length > 0) _team.text = ""; return; }
            _teamTmp.Clear();
            foreach (var s in PlayerStats.All) if (s != st) _teamTmp.Add(s);
            _teamTmp.Sort((x, y) => x.OwnerClientId.CompareTo(y.OwnerClientId));
            _sb.Clear();
            foreach (var s in _teamTmp)
            {
                var ph = PlayerHealth.ForClient(s.OwnerClientId);
                var ch = ph != null ? ph.Character : null;
                string col = ch != null ? ColorUtility.ToHtmlStringRGB(ch.Color) : "FFFFFF";
                string state = ph != null && ph.IsDowned ? " ✚" : ph != null && ph.IsDead ? " ✖" : "";
                _sb.Append("<color=#").Append(col).Append('>').Append(s.DisplayName).Append("</color>  ")
                   .Append(s.Points.Value).Append(state).Append('\n');
            }
            string t = _sb.ToString();
            if (_team.text != t) { _team.supportRichText = true; _team.text = t; }
        }

        /// <summary>FPS paneli: kadr tezliyi, CPU/GPU vaxtı (ms), səviyyə və render miqyası.</summary>
        static string PerfText(float fps)
        {
            var sb = new StringBuilder(64);
            sb.Append(Mathf.RoundToInt(fps)).Append(" FPS");
            if (PerfGovernor.CpuMs > 0f) sb.Append("  CPU ").Append(PerfGovernor.CpuMs.ToString("0.0"));
            if (PerfGovernor.GpuMs > 0f) sb.Append("  GPU ").Append(PerfGovernor.GpuMs.ToString("0.0"));
            if (PerfGovernor.CpuMs > 0f || PerfGovernor.GpuMs > 0f) sb.Append(" ms");
            sb.Append("  ").Append(QualitySettings.names[PerfTiers.Level]).Append(QualityAutoSelector.IsAuto ? "*" : "")
              .Append(' ').Append(Mathf.RoundToInt(QualityAutoSelector.RenderScale * Mathf.Min(Screen.width, Screen.height))).Append('p');
            if (PerfGovernor.MemoryMb > 0) sb.Append("  RAM ").Append(PerfGovernor.MemoryMb);
            if (HeatGuard.Battery > 0f) sb.Append("  ").Append(HeatGuard.Battery.ToString("0")).Append("°C");
            if (HeatGuard.Heat >= 0f) sb.Append(" isti ").Append(HeatGuard.Heat.ToString("0.00")).Append('/').Append(HeatGuard.Step);
            if (LightBudget.Count > 0) sb.Append("  işıq ").Append(LightBudget.Lit).Append('/').Append(LightBudget.Count);
            return sb.ToString();
        }

        static RawImage Mark(RectTransform rt, string key)
        {
            var img = rt.gameObject.AddComponent<RawImage>(); img.texture = Resources.Load<Texture2D>("UI/Round/" + key); img.color = Red; img.raycastTarget = false;
            rt.gameObject.SetActive(false);
            return img;
        }

        void UpdateRound(GameStateManager gs)
        {
            int r = gs.Round.Value;
            bool tally = r >= 1 && r <= 5;
            if (r != _roundShown)
            {
                _roundShown = r;
                string num = tally || r <= 0 ? "" : r.ToString();
                bool art = _digit[0].texture != null; _round.text = art ? "" : num;
                for (int i = 0; i < 3; i++)
                {
                    bool on = art && i < num.Length; _digit[i].gameObject.SetActive(on);
                    if (on) _digit[i].texture = Resources.Load<Texture2D>("UI/Round/d" + num[i]);
                }
                for (int i = 0; i < 5; i++) _tally[i].gameObject.SetActive(tally && i < r);
            }
            // raund dəyişəndə rəqəm ağdan qırmızıya keçərək yanıb-sönür
            _roundPulse = Mathf.Max(0f, _roundPulse - Time.deltaTime);
            var c = _roundPulse > 0f ? Color.Lerp(Red, Color.white, Mathf.PingPong(Time.time * 2f, 1f)) : Red;
            _round.color = c;
            foreach (var t in _tally) t.color = c;
            foreach (var t in _digit) t.color = c;
        }

        void UpdatePerks(int mask, int suspended)
        {
            int n = 0;
            for (int p = 0; p < Perks.Count; p++)
            {
                if (!Perks.Has(mask, p)) continue;
                if (n >= _perkIcons.Count)
                {
                    var rt = UiKit.At(_c.transform, "Perk" + n, new Vector2(1, 1), new Vector2(-60 - n * 66, -250), new Vector2(58, 58));
                    _perkIcons.Add(UiKit.Image(rt, Color.white, UiKit.Circle));
                    _perkLetters.Add(UiKit.Text(UiKit.Stretch(rt, "L"), "", 28, Color.white, TextAnchor.MiddleCenter, true));
                }
                var icon = ArtLibrary.PerkIcon(p);
                _perkIcons[n].sprite = icon != null ? icon : UiKit.Circle;
                var pc = icon != null ? Color.white : Perks.Colors[p];
                if (Perks.Has(suspended, p)) pc = new Color(pc.r * 0.35f, pc.g * 0.35f, pc.b * 0.35f, 0.6f);      // EMP: söndürülüb
                _perkIcons[n].color = pc;
                _perkLetters[n].text = icon != null ? "" : Perks.Name(p).Substring(0, 1);
                _perkIcons[n].gameObject.SetActive(true);
                n++;
            }
            for (int i = n; i < _perkIcons.Count; i++) _perkIcons[i].gameObject.SetActive(false);
        }

        void UpdateGenerators()
        {
            var w = WorldState.Instance;
            int count = w != null ? w.GenState.Count : 0;
            while (_genBars.Count < count)
            {
                int i = _genBars.Count;
                _genBars.Add(UiKit.Bar(_c.transform, "Gen" + i, new Vector2(0.5f, 1), new Vector2(-170 + i * 340, -90), new Vector2(300, 14), new Color(0, 0, 0, 0.6f), new Color(1f, 0.8f, 0.2f)));
            }
            for (int i = 0; i < _genBars.Count; i++)
            {
                var ph = w != null && i < count ? w.Gen(i) : GenPhase.Off;
                bool vis = ph == GenPhase.Capturing || ph == GenPhase.Contested;
                _genBars[i].transform.parent.gameObject.SetActive(vis);
                if (!vis) continue;
                _genBars[i].fillAmount = w.GenProgressOf(i);
                _genBars[i].color = ph == GenPhase.Contested ? new Color(1f, 0.3f, 0.2f) : new Color(1f, 0.8f, 0.2f);
            }
        }
    }
}
