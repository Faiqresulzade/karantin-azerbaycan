// Baku Quarantine - toxunma idarəetməsi, Böyük Qayıdış düzülüşü və görünüşü ilə:
//  - sol: həmişə görünən joystik (toxunanda barmağın altına keçir), yuxarı itələyib kilidə buraxanda avtomatik qaçış;
//  - sağ: iri ATƏŞ (qoşa halqa), NİŞAN, TULLAN, ÇÖMƏL, UZAN, DOLDUR, QUMBARA (saxla = bişir), BIÇAQ, SİRENA, İSTİFADƏ;
//  - solda ikinci ATƏŞ; aşağı ortada silah yuvaları (silah silueti + patron; toxun = keç, aktivə toxun = doldur) və can zolağı;
//  - yuxarı solda FASİLƏ. ATƏŞ/NİŞAN saxlanarkən sürüşdürmək baxışı da döndərir.
// Bütün ölçülər "u" vahidindədir (ekran hündürlüyü / 400, BQ-dəki --u kimi). Düzülüş redaktoru: sürüklə, ölçü, görünmə.
using System;
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BakuQuarantine.UI
{
    public class TouchControlsUI : MonoBehaviour
    {
        // side: 0 = sol kənardan, 1 = sağ kənardan; x - kənardan mərkəzə, y - aşağıdan mərkəzə (u)
        [Serializable] class Spec { public string id; public int side; public float x, y, size, scale = 1f, alpha = 1f; }
        [Serializable] class Layout { public int v = 2; public float stickScale = 1f, stickAlpha = 1f; public List<Spec> buttons = new List<Spec>(); }

        static Layout DefaultLayout() => new Layout
        {
            buttons = new List<Spec>
            {
                new Spec { id = "fire", side = 1, x = 169, y = 131, size = 94 },
                new Spec { id = "ads", side = 1, x = 55, y = 181, size = 58 },
                new Spec { id = "jump", side = 1, x = 58, y = 108, size = 56 },
                new Spec { id = "prone", side = 1, x = 58, y = 38, size = 56 },
                new Spec { id = "crouch", side = 1, x = 140, y = 38, size = 56 },
                new Spec { id = "reload", side = 1, x = 263, y = 43, size = 46 },
                new Spec { id = "grenade", side = 1, x = 269, y = 117, size = 50 },
                new Spec { id = "knife", side = 1, x = 259, y = 189, size = 42 },
                new Spec { id = "tactical", side = 1, x = 200, y = 224, size = 44 },
                new Spec { id = "mine", side = 1, x = 140, y = 236, size = 44 },
                new Spec { id = "gadget", side = 1, x = 80, y = 246, size = 44 },
                new Spec { id = "axe", side = 1, x = 254, y = 242, size = 46 },
                new Spec { id = "interact", side = 1, x = 338, y = 164, size = 62 },
                new Spec { id = "fire2", side = 0, x = 54, y = 266, size = 68 },
                new Spec { id = "ping", side = 0, x = 122, y = 282, size = 42 },
                new Spec { id = "say", side = 0, x = 172, y = 282, size = 42 },
            }
        };

        const float RefH = 400f;
        static bool Editing;

        Canvas _canvas;
        RectTransform _root;
        float _sl, _sr;               // təhlükəsiz zona (u)
        Layout _layout, _backup;
        readonly Dictionary<string, TouchButton> _buttons = new Dictionary<string, TouchButton>();
        TouchButton _selected;
        GameObject _editPanel;
        Text _editTitle;
        bool _adsToggled;
        Joystick _stick;
        Slot[] _slots;
        RectTransform _hpRoot; Image _hpFill;
        Text _autorun;

        // ================================================================ joystik
        class Joystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IInitializePotentialDragHandler
        {
            // EventSystem-in 10 px sürükləmə həddi barmağın ilk hərəkətini udurdu (çubuq gec cavab verirdi)
            public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
            public RectTransform Base, Knob, Lock; public Image BaseImg, KnobImg, LockImg;
            public TouchControlsUI Owner;
            public float Radius = 62f;
            public Vector2 Rest;
            Vector2 _origin; int _pointer = -99; bool _hot;
            RectTransform _rt;
            void Awake() { _rt = (RectTransform)transform; }

            public void Place(Vector2 p)
            {
                Base.anchoredPosition = p; Knob.anchoredPosition = p;
                Lock.anchoredPosition = p + new Vector2(0, Radius * 2.1f);
            }

            public void OnPointerDown(PointerEventData e)
            {
                if (Editing) { Owner.SelectStick(); return; }
                if (_pointer != -99) return;
                _pointer = e.pointerId;
                GameInput.AutoRun = false;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_rt, e.position, e.pressEventCamera, out _origin);
                Place(_origin);
                BaseImg.color = new Color(1, 1, 1, 0.42f);
            }

            public void OnDrag(PointerEventData e)
            {
                if (Editing || e.pointerId != _pointer) return;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_rt, e.position, e.pressEventCamera, out var p);
                var d = p - _origin;
                Knob.anchoredPosition = _origin + Vector2.ClampMagnitude(d, Radius);
                GameInput.TouchMove = Vector2.ClampMagnitude(d / Radius, 1.15f);   // kənara itələmək (>0.96) = qaçış
                bool up = d.y > Radius * 1.15f && Mathf.Abs(d.x) < Radius;
                Lock.gameObject.SetActive(up || _hot);
                _hot = (p - Lock.anchoredPosition).magnitude < Radius * 0.75f;
                LockImg.color = _hot ? Brass(0.9f) : new Color(0, 0, 0, 0.3f);
            }

            public void OnPointerUp(PointerEventData e)
            {
                if (e.pointerId != _pointer) return;
                _pointer = -99; GameInput.TouchMove = Vector2.zero;
                if (_hot) GameInput.AutoRun = true;
                _hot = false; Lock.gameObject.SetActive(false);
                Place(Rest);
                BaseImg.color = new Color(1, 1, 1, 0.28f);
            }

            void OnDisable() { if (_pointer != -99) { _pointer = -99; GameInput.TouchMove = Vector2.zero; } }
        }

        static Color Brass(float a) => new Color(UiKit.Brass.r, UiKit.Brass.g, UiKit.Brass.b, a);

        // ================================================================ baxış sahəsi
        class LookArea : MonoBehaviour, IDragHandler, IInitializePotentialDragHandler
        {
            // həddsiz: incə nişan alma (kiçik sürüşdürmə) itmir
            public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
            public void OnDrag(PointerEventData e) { if (!Editing) GameInput.AddLook(e.delta); }
        }

        // ================================================================ dairəvi düymə
        class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
        {
            public void OnInitializePotentialDrag(PointerEventData e) { if (LookWhileHeld || Editing) e.useDragThreshold = false; }
            public string Id;
            public Action<bool> OnHold; public Action OnTap; public bool LookWhileHeld;
            public Image Bg, Ring, Icon, Fill; public Text Badge; public GameObject BadgeGo;
            public int BadgeN = int.MinValue;
            public CanvasGroup Group;
            public TouchControlsUI Owner;
            public bool On, Off;
            bool _held; Vector2 _grab;
            RectTransform _rt;
            void Awake() { _rt = (RectTransform)transform; }

            public void OnPointerDown(PointerEventData e)
            {
                if (Editing)
                {
                    Owner.Select(this);
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(Owner._root, e.position, e.pressEventCamera, out var p);
                    _grab = Owner.Center(this) - p;
                    return;
                }
                _held = true;
                OnHold?.Invoke(true); OnTap?.Invoke();
                Paint();
            }

            public void OnPointerUp(PointerEventData e)
            {
                if (Editing) return;
                Release();
            }

            void Release()
            {
                if (!_held) return;
                _held = false; OnHold?.Invoke(false); Paint();
            }

            // gizlədilərkən barmaq hələ basılı idisə: "buraxıldı" (əks halda giriş ilişib qalırdı: istifadə/qumbara)
            void OnDisable() => Release();

            public void OnDrag(PointerEventData e)
            {
                if (Editing)
                {
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(Owner._root, e.position, e.pressEventCamera, out var p);
                    Owner.MoveTo(this, p + _grab);
                    return;
                }
                if (LookWhileHeld) GameInput.AddLook(e.delta);
            }

            public void Paint()
            {
                if (Bg == null) return;
                if (Editing && Owner._selected == this) { Bg.color = Brass(0.55f); Ring.color = UiKit.Brass; Icon.color = Color.white; return; }
                if (_held) { Bg.color = new Color(1, 1, 1, 0.32f); Ring.color = Color.white; Icon.color = Color.white; }
                else if (On) { Bg.color = Brass(0.88f); Ring.color = UiKit.Brass; Icon.color = UiKit.Ink; }
                else { Bg.color = new Color(0, 0, 0, 0.42f); Ring.color = new Color(1, 1, 1, Id == "fire" || Id == "fire2" ? 0.7f : 0.55f); Icon.color = Color.white; }
            }
        }

        // ================================================================ silah yuvası
        class Slot : MonoBehaviour, IPointerDownHandler
        {
            public int Index; public Image Bg, Frame, Sil; public Text Ammo; public TouchControlsUI Owner;
            public int LastId = int.MinValue, LastClip, LastRes, LastFlags;   // dəyişməyibsə mətn yenidən qurulmur
            public void OnPointerDown(PointerEventData e)
            {
                if (Editing) return;
                var ws = PlayerHealth.Local ? PlayerHealth.Local.GetComponent<WeaponSystem>() : null;
                if (ws != null) ws.TouchSlot(Index);
            }
        }

        // ================================================================ önizləmə (CI kadrı: ShotCapture)
        /// <summary>Redaktorda (play rejimi olmadan) düzülüşü kameraya çəkmək üçün: nümunə silahlar, can, qumbara.</summary>
        public static bool Preview;

        public static GameObject BuildPreview(Camera cam)
        {
            Preview = true;
            var go = new GameObject("TouchPreview");
            var t = go.AddComponent<TouchControlsUI>();
            t.Build();
            t._canvas.renderMode = RenderMode.ScreenSpaceCamera;
            t._canvas.worldCamera = cam;
            t._canvas.planeDistance = 0.5f;
            var sc = t._canvas.GetComponent<CanvasScaler>();
            sc.enabled = false; sc.enabled = true;
            Canvas.ForceUpdateCanvases();
            t.Update();
            Canvas.ForceUpdateCanvases();
            t.Update();
            return t._canvas.gameObject;
        }

        // ================================================================ qurma
        void Start()
        {
            if (!GameInput.UsingTouch) { enabled = false; return; }     // redaktorda/PC-də klaviatura/siçan
            Build();
        }

        Layout LoadLayout()
        {
            var def = DefaultLayout();
            var json = GameSettings.ButtonLayout;
            if (string.IsNullOrEmpty(json)) return def;
            try
            {
                var saved = JsonUtility.FromJson<Layout>(json);
                if (saved == null || saved.v != 2) return def;                  // köhnə format (kəsr koordinatlar) - yeni düzülüş
                def.stickScale = Mathf.Clamp(saved.stickScale, 0.6f, 1.6f);
                def.stickAlpha = Mathf.Clamp(saved.stickAlpha, 0.2f, 1f);
                foreach (var d in def.buttons)
                {
                    var s = saved.buttons.Find(b => b.id == d.id);
                    if (s == null) continue;
                    d.side = s.side; d.x = s.x; d.y = s.y;
                    d.scale = Mathf.Clamp(s.scale, 0.6f, 1.6f); d.alpha = Mathf.Clamp(s.alpha, 0.2f, 1f);
                }
            }
            catch (Exception) { }
            return def;
        }

        void Build()
        {
            _layout = LoadLayout();
            _canvas = UiKit.Canvas("TouchControls", 5);
            var scaler = _canvas.GetComponent<CanvasScaler>();
            scaler.referenceResolution = new Vector2(RefH * 16f / 9f, RefH);
            scaler.matchWidthOrHeight = 1f;                                  // 1 vahid = ekran hündürlüyü / 400 (BQ --u)
            _root = (RectTransform)_canvas.transform;
            float k = RefH / Mathf.Max(1f, Screen.height);
            var sa = Screen.safeArea;
            _sl = sa.xMin * k; _sr = (Screen.width - sa.xMax) * k;

            // sol: hərəkət sahəsi + joystik (istirahətdə görünür)
            var left = UiKit.Rect(_root, "MoveArea", Vector2.zero, new Vector2(0.45f, 0.82f), Vector2.zero, Vector2.zero, Vector2.zero);
            UiKit.Image(left, new Color(0, 0, 0, 0), null, true);
            _stick = left.gameObject.AddComponent<Joystick>();
            _stick.Owner = this;
            // çubuğun şəkilləri öz Canvas-ında: barmaq tərpəndikcə bütün düymələr yenidən yığılmır (toxunuşu MoveArea özü alır)
            var fx = UiKit.Stretch(left, "Stick"); fx.gameObject.AddComponent<Canvas>();
            _stick.Base = UiKit.Rect(fx, "Base", Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(124, 124));
            _stick.BaseImg = UiKit.Image(_stick.Base, new Color(1, 1, 1, 0.28f), UiKit.RingThin);
            UiKit.Image(UiKit.Stretch(_stick.Base, "Fill"), new Color(0, 0, 0, 0.18f), UiKit.Circle);
            _stick.Knob = UiKit.Rect(fx, "Knob", Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52, 52));
            _stick.KnobImg = UiKit.Image(_stick.Knob, new Color(1, 1, 1, 0.42f), UiKit.Circle);
            UiKit.Image(UiKit.Stretch(_stick.Knob, "Ring"), new Color(1, 1, 1, 0.6f), UiKit.RingThin);
            _stick.Lock = UiKit.Rect(fx, "SprintLock", Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46, 46));
            _stick.LockImg = UiKit.Image(_stick.Lock, new Color(0, 0, 0, 0.3f), UiKit.Circle);
            UiKit.Image(UiKit.Stretch(_stick.Lock, "Ring"), new Color(1, 1, 1, 0.45f), UiKit.RingThin);
            var li = UiKit.Rect(_stick.Lock, "Icon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(25, 25));
            UiKit.Image(li, Color.white, UiKit.Icon("lock"));
            _stick.Lock.gameObject.SetActive(false);
            _autorun = UiKit.Label(fx, "AutoRun", Vector2.zero, Vector2.zero, new Vector2(200, 16), "", 11, UiKit.Brass, TextAnchor.MiddleCenter, false, UiKit.Mono);
            ApplyStick();

            // sağ: baxış sahəsi (düymələrin altında)
            var right = UiKit.Rect(_root, "LookArea", new Vector2(0.45f, 0f), Vector2.one, Vector2.zero, Vector2.zero, Vector2.zero);
            UiKit.Image(right, new Color(0, 0, 0, 0), null, true);
            right.gameObject.AddComponent<LookArea>();
            var top = UiKit.Rect(_root, "LookAreaTop", new Vector2(0f, 0.82f), new Vector2(0.45f, 1f), Vector2.zero, Vector2.zero, Vector2.zero);
            UiKit.Image(top, new Color(0, 0, 0, 0), null, true);
            top.gameObject.AddComponent<LookArea>();

            BuildSlots();

            Add("fire", "fire", hold: v => GameInput.TouchFire = v, look: true);
            Add("fire2", "fire", hold: v => GameInput.TouchFire = v, look: true);
            Add("ads", "ads", hold: v => { if (!GameSettings.AdsToggle) GameInput.TouchAds = v; },
                tap: () => { if (GameSettings.AdsToggle) { _adsToggled = !_adsToggled; GameInput.TouchAds = _adsToggled; } }, look: true);
            Add("jump", "jump", tap: GameInput.PressJump);
            Add("crouch", "crouch", hold: v => GameInput.TouchCrouch = v);
            Add("prone", "prone", tap: GameInput.PressProne);
            Add("reload", "reload", tap: GameInput.PressReload);
            Add("knife", "knife", tap: GameInput.PressKnife);
            Add("grenade", "frag", hold: v => GameInput.TouchGrenade = v, badge: true);
            Add("tactical", "siren", tap: GameInput.PressTactical, badge: true);
            Add("mine", "frag", tap: GameInput.PressMine, badge: true);
            Add("gadget", "shield", hold: v => GameInput.TouchGadget = v, tap: GameInput.PressGadget, badge: true);
            Add("axe", "axe", hold: v => GameInput.TouchAxe = v, look: true);
            Add("interact", "hand", hold: v => GameInput.TouchInteract = v);
            Add("ping", "ping", tap: GameInput.PressPing);
            Add("say", "say", tap: () => ShowPhrases(_phrases == null || !_phrases.gameObject.activeSelf));

            // fasilə (yuxarı sol, BQ #tb-pause: kvadrat)
            var pause = UiKit.Rect(_root, "Pause", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(_sl + 6, -6), new Vector2(30, 30));
            UiKit.Image(pause, new Color(0, 0, 0, 0.42f), null, true);
            var pf = UiKit.Image(UiKit.Stretch(pause, "Frame"), new Color(1, 1, 1, 0.55f), UiKit.Frame); pf.type = Image.Type.Sliced; pf.fillCenter = false;
            UiKit.Image(UiKit.Rect(pause, "Icon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18, 18)), Color.white, UiKit.Icon("pause"));
            var pb = pause.gameObject.AddComponent<Button>();
            pb.onClick.AddListener(() => { GameInput.ResetTouch(); FindFirstObjectByType<HUDManager>()?.TogglePause(); });
        }

        // ---- hazır ifadələr (birlikdə oyun): 2 sütun, toxununca göndərir və bağlanır
        RectTransform _phrases; float _phrasesUntil;

        void ShowPhrases(bool on)
        {
            if (_phrases == null)
            {
                if (!on) return;
                _phrases = UiKit.Rect(_root, "Phrases", new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(_sl + 30, 150), new Vector2(330, 116));
                UiKit.Image(_phrases, new Color(0.04f, 0.05f, 0.04f, 0.7f), null, true);
                for (int i = 0; i < PlayerStats.Phrases; i++)
                {
                    int k = i;
                    var rt = UiKit.Rect(_phrases, "P" + i, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(4 + i % 2 * 163, -4 - i / 2 * 27), new Vector2(159, 25));
                    UiKit.Image(rt, new Color(1, 1, 1, 0.08f), null, true);
                    UiKit.Text(UiKit.Stretch(rt, "T"), Loc.Get("say" + i), 14, UiKit.Paper, TextAnchor.MiddleCenter, true);
                    rt.gameObject.AddComponent<Button>().onClick.AddListener(() => { PlayerStats.Local?.Say(k); ShowPhrases(false); });
                }
            }
            _phrases.gameObject.SetActive(on);
            _phrasesUntil = Time.unscaledTime + 6f;
        }

        void BuildSlots()
        {
            _slots = new Slot[3];
            var row = UiKit.Rect(_root, "Slots", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-65 + (_sl - _sr) / 2f, 26), new Vector2(300, 42));
            for (int i = 0; i < 3; i++)
            {
                var rt = UiKit.Rect(row, "Slot" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92, 42));
                var s = rt.gameObject.AddComponent<Slot>();
                s.Index = i; s.Owner = this;
                s.Bg = UiKit.Image(rt, new Color(0.04f, 0.05f, 0.04f, 0.45f), null, true);
                s.Frame = UiKit.Image(UiKit.Stretch(rt, "Frame"), new Color(1, 1, 1, 0.25f), UiKit.Frame);
                s.Frame.type = Image.Type.Sliced; s.Frame.fillCenter = false;
                var sil = UiKit.Rect(rt, "Sil", new Vector2(0.08f, 0.38f), new Vector2(0.92f, 0.96f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                s.Sil = UiKit.Image(sil, Color.white);
                s.Sil.preserveAspect = true;
                s.Ammo = UiKit.Text(UiKit.Rect(rt, "Ammo", new Vector2(0, 0), new Vector2(1, 0.4f), new Vector2(0.5f, 0), new Vector2(0, 1), Vector2.zero),
                    "", 13, Color.white, TextAnchor.MiddleCenter, false, UiKit.Display);
                s.Ammo.supportRichText = true;
                _slots[i] = s;
            }
            // can zolağı - yuvaların altında (BQ toxunma düzülüşü)
            _hpRoot = UiKit.Rect(_root, "Health", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-65 + (_sl - _sr) / 2f, 8), new Vector2(240, 6));
            UiKit.Image(_hpRoot, new Color(0.95f, 0.94f, 0.9f, 0.14f));
            var f = UiKit.Stretch(_hpRoot, "Fill");
            _hpFill = UiKit.Image(f, UiKit.Paper, UiKit.Square);
            _hpFill.type = Image.Type.Filled; _hpFill.fillMethod = Image.FillMethod.Horizontal;
        }

        void Add(string id, string icon, Action<bool> hold = null, Action tap = null, bool look = false, bool badge = false)
        {
            var spec = _layout.buttons.Find(b => b.id == id);
            if (spec == null) return;
            var rt = UiKit.Rect(_root, "Btn_" + id, new Vector2(spec.side, 0), new Vector2(spec.side, 0), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * spec.size);
            var b = rt.gameObject.AddComponent<TouchButton>();
            b.Id = id; b.OnHold = hold; b.OnTap = tap; b.LookWhileHeld = look; b.Owner = this;
            b.Group = rt.gameObject.AddComponent<CanvasGroup>();
            b.Bg = UiKit.Image(rt, new Color(0, 0, 0, 0.42f), UiKit.Disc, true);
            b.Ring = UiKit.Image(UiKit.Stretch(rt, "Ring"), Color.white, UiKit.RingThin);
            if (id == "fire" || id == "fire2")
            {
                // BQ: iri atəş düyməsi - qoşa halqa
                var inner = UiKit.Rect(rt, "Inner", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * spec.size * 0.84f);
                UiKit.Image(inner, new Color(1, 1, 1, 0.25f), UiKit.RingThin);
            }
            float icoK = id == "fire" || id == "fire2" ? 0.4f : 0.48f;
            var ic = UiKit.Rect(rt, "Icon", new Vector2(0.5f - icoK / 2, 0.5f - icoK / 2), new Vector2(0.5f + icoK / 2, 0.5f + icoK / 2), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            b.Icon = UiKit.Image(ic, Color.white, UiKit.Icon(icon));
            b.Icon.preserveAspect = true;
            if (badge)
            {
                var br = UiKit.Rect(rt, "Badge", new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(2, -2), new Vector2(18, 18));
                UiKit.Image(br, new Color(0, 0, 0, 0.7f), UiKit.Circle);
                UiKit.Image(UiKit.Stretch(br, "Ring"), new Color(1, 1, 1, 0.35f), UiKit.RingThin);
                b.Badge = UiKit.Text(UiKit.Stretch(br, "N"), "", 12, Color.white, TextAnchor.MiddleCenter, false, UiKit.Display);
                b.BadgeGo = br.gameObject;
            }
            _buttons[id] = b;
            ApplySpec(b, spec);
            b.Paint();
        }

        void ApplySpec(TouchButton b, Spec spec)
        {
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(spec.side, 0);
            float edge = spec.side == 1 ? -(spec.x + _sr) : spec.x + _sl;
            rt.anchoredPosition = new Vector2(edge, spec.y);
            rt.localScale = Vector3.one * spec.scale;
            if (b.Group) b.Group.alpha = spec.alpha * (b.Off ? 0.35f : 1f);
        }

        void ApplyStick()
        {
            float s = _layout.stickScale;
            _stick.Radius = 62f * s;
            _stick.Base.sizeDelta = Vector2.one * 124f * s; _stick.Knob.sizeDelta = Vector2.one * 52f * s;
            _stick.Rest = new Vector2(_sl + 100f, 100f);
            _stick.Place(_stick.Rest);
            var fx = _stick.Base.parent.gameObject;
            var g = fx.GetComponent<CanvasGroup>();
            if (g == null) g = fx.AddComponent<CanvasGroup>();
            g.alpha = _layout.stickAlpha;
            ((RectTransform)_autorun.transform).anchoredPosition = _stick.Rest + new Vector2(0, 80f * s);
        }

        Vector2 Center(TouchButton b)
        {
            var rt = (RectTransform)b.transform;
            var size = _root.rect.size;
            return new Vector2(rt.anchorMin.x * size.x - size.x / 2f + rt.anchoredPosition.x, -size.y / 2f + rt.anchoredPosition.y);
        }

        void MoveTo(TouchButton b, Vector2 local)
        {
            var spec = _layout.buttons.Find(x => x.id == b.Id);
            if (spec == null) return;
            var size = _root.rect.size;
            float px = local.x + size.x / 2f, py = Mathf.Clamp(local.y + size.y / 2f, 10f, size.y - 10f);
            spec.side = px > size.x / 2f ? 1 : 0;
            spec.x = Mathf.Max(10f, spec.side == 1 ? size.x - px - _sr : px - _sl);
            spec.y = py;
            ApplySpec(b, spec);
        }

        // ================================================================ hər kadr
        PlayerHealth _boundH; MobileFPSController _bCtrl; WeaponSystem _bWs; PlayerMotor _bMotor; PlayerGadget _bGad; Gadget _gadIcon = Gadget.Shield;
        bool _lastAutorun; string _autorunText;
        int _tacIcon = 0; float _axeFillShown = -1f;
        float _lastSlotW = -1f; int _lastShown = -1; float _lastHpW = -1f;

        void Update()
        {
            if (_canvas == null) return;
            var h = PlayerHealth.Local;
            if (h != _boundH)
            {
                _boundH = h;
                _bCtrl = h ? h.GetComponent<MobileFPSController>() : null;
                _bWs = h ? h.GetComponent<WeaponSystem>() : null;
                _bMotor = h ? h.GetComponent<PlayerMotor>() : null;
                _bGad = h ? h.GetComponent<PlayerGadget>() : null;
            }
            var ctrl = _bCtrl; var ws = _bWs; var motor = _bMotor;

            SetVisible("interact", Editing || (ctrl != null && !string.IsNullOrEmpty(ctrl.Prompt)));
            bool coop = PlayerStats.All.Count > 1;
            SetVisible("ping", Editing || coop); SetVisible("say", Editing || coop);
            if (_phrases != null && _phrases.gameObject.activeSelf && (!coop || Time.unscaledTime > _phrasesUntil)) ShowPhrases(false);
            if (ws != null)
            {
                SetCount("grenade", ws.Lethal.Value);
                SetCount("tactical", ws.Tactical.Value);
                SetVisible("tactical", Editing || ws.Tactical.Value > 0);
                // taktiki yuvanın nişanı növünə görə: sirena, EMP, Zaman Bombası (qoyulubsa yanır)
                if (_tacIcon != ws.TacticalKind.Value && _buttons.TryGetValue("tactical", out var tb))
                {
                    _tacIcon = ws.TacticalKind.Value;
                    var sp = UiKit.Icon(_tacIcon == 2 ? "clock" : _tacIcon == 1 ? "emp" : "siren");
                    if (sp) tb.Icon.sprite = sp;
                }
                var gsm = BakuQuarantine.Networking.GameStateManager.Instance;
                SetOn("tactical", _tacIcon == 2 && gsm != null && gsm.BombPlaced && h != null && gsm.BombOwner.Value == h.OwnerClientId);
                SetVisible("axe", Editing || ws.HasAxe.Value);
                if (ws.HasAxe.Value) SetFill("axe", ws.AxeFill, ws.AxeCharging);
                SetCount("mine", ws.Mines.Value);
                SetVisible("mine", Editing || ws.Mines.Value > 0);
            }
            if (_bGad != null)
            {
                // əldəkini qoy / yaxındakı öz avadanlığını götür; nişan faizi qalan ömürdür
                var g = _bGad.HeldKind; float ch = _bGad.Charge.Value;
                if (g == Gadget.None && _bGad.NearOwn != null) { g = _bGad.NearOwn.Kind.Value; ch = _bGad.NearOwn.Charge.Value; }
                SetVisible("gadget", Editing || g != Gadget.None);
                if (g != Gadget.None)
                {
                    SetCount("gadget", Mathf.Max(1, Mathf.CeilToInt(ch * 99f)));
                    SetOn("gadget", _bGad.ShieldUp);
                    if (_gadIcon != g && _buttons.TryGetValue("gadget", out var gb)) { _gadIcon = g; var sp = UiKit.Icon(Gadgets.Icon(g)); if (sp) gb.Icon.sprite = sp; }
                }
            }
            SetOn("ads", GameInput.TouchAds || (ws != null && ws.IsAds && GameSettings.AdsToggle));
            SetOn("crouch", motor != null && motor.Stance == Stance.Crouch);
            SetOn("prone", motor != null && motor.Stance == Stance.Prone);
            SetOn("reload", ws != null && ws.IsReloading);
            if (GameInput.AutoRun != _lastAutorun)
            {
                _lastAutorun = GameInput.AutoRun;
                _autorunText ??= UiKit.Up(Loc.Get("autorun"));
                _autorun.text = _lastAutorun ? _autorunText : "";
            }

            PulseTick();
            UpdateSlots(h, ws);
        }

        void UpdateSlots(PlayerHealth h, WeaponSystem ws)
        {
            if (Preview && ws == null) { PreviewSlots(); return; }
            int n = ws != null ? ws.SlotCount : 1;
            int shown = 0;
            for (int i = 0; i < 3; i++)
            {
                var s = _slots[i];
                int id = ws != null && i < n ? ws.SlotWeapon(i) : -1;
                bool vis = id >= 0 || Editing && i < 2;
                if (s.gameObject.activeSelf != vis) s.gameObject.SetActive(vis);
                if (!vis) continue;
                shown++;
                if (id < 0) { if (s.LastId != -1) { s.LastId = -1; s.Sil.enabled = false; s.Ammo.text = ""; } continue; }
                var d = Weapons.Get(id);
                bool upg = ws.IsUpgraded(id);
                bool sel = ws.SlotWeapon(ws.Active.Value) == id && !ws.LastStand || ws.LastStand && ws.CurrentWeaponId == id;
                int clip = ws.ClipOf(id), res = ws.ReserveOf(id), mag = Weapons.MagFor(d, upg);
                bool low = clip <= Mathf.Max(1, mag / 4);
                // açar: silah, patron, ehtiyat, seçim, gücləndirmə - dəyişməyibsə heç nə yazılmır (əvvəl hər kadr 3 sətir yaradılırdı)
                int flags = (sel ? 4 : 0) | (upg ? 2 : 0) | (low ? 1 : 0);
                if (id == s.LastId && clip == s.LastClip && res == s.LastRes && flags == s.LastFlags) continue;
                s.LastId = id; s.LastClip = clip; s.LastRes = res; s.LastFlags = flags;
                var icon = UiKit.WeaponIcon(d.Class);
                if (s.Sil.sprite != icon) s.Sil.sprite = icon;
                s.Sil.enabled = icon != null;
                s.Sil.color = upg ? UiKit.Brass : Color.white;
                string c = low ? "#ff6a58" : "#ffffff";
                s.Ammo.text = $"<color={c}>{clip}</color> <size=10><color=#ffffffb3>{res}</color></size>";
                s.Frame.color = sel ? new Color(1, 1, 1, 0.85f) : new Color(1, 1, 1, 0.25f);
                s.Bg.color = sel ? new Color(1, 1, 1, 0.16f) : new Color(0.04f, 0.05f, 0.04f, 0.45f);
            }
            // yuvaları ortala, enini ekran enindən asılı et (BQ: min(92u, (100vw - 460u)/3))
            float rw = _root.rect.width;
            float w = Mathf.Min(92f, (rw - 460f) / 3f);
            w = Mathf.Max(60f, w);
            if (w != _lastSlotW || shown != _lastShown || Editing)
            {
                _lastSlotW = w; _lastShown = shown;
                float total = shown * w + (shown - 1) * 6f;
                int k = 0;
                for (int i = 0; i < 3; i++)
                {
                    if (!_slots[i].gameObject.activeSelf) continue;
                    var rt = (RectTransform)_slots[i].transform;
                    rt.sizeDelta = new Vector2(w, 42);
                    rt.anchoredPosition = new Vector2(-total / 2f + w / 2f + k * (w + 6f), 0);
                    k++;
                }
            }
            if (h != null)
            {
                float frac = h.MaxHp.Value > 0 ? Mathf.Clamp01(h.Hp.Value / h.MaxHp.Value) : 1f;
                _hpFill.fillAmount = frac;
                _hpFill.color = frac < 0.35f ? UiKit.Danger : UiKit.Paper;
                float hw = Mathf.Clamp(rw - 460f, 120f, 240f);
                if (hw != _lastHpW) { _lastHpW = hw; _hpRoot.sizeDelta = new Vector2(hw, 6); }
            }
        }

        void PreviewSlots()
        {
            int[] ids = { Weapons.Ko9, Weapons.Xezer };
            int[] clip = { 6, 35 }, res = { 72, 280 };
            float w = Mathf.Max(60f, Mathf.Min(92f, (_root.rect.width - 460f) / 3f));
            for (int i = 0; i < 3; i++)
            {
                var s = _slots[i];
                s.gameObject.SetActive(i < 2);
                if (i >= 2) continue;
                var d = Weapons.Get(ids[i]);
                s.Sil.sprite = UiKit.WeaponIcon(d.Class); s.Sil.enabled = s.Sil.sprite != null;
                s.Ammo.text = $"<color=#ffffff>{clip[i]}</color> <size=10><color=#ffffffb3>{res[i]}</color></size>";
                bool sel = i == 1;
                s.Frame.color = sel ? new Color(1, 1, 1, 0.85f) : new Color(1, 1, 1, 0.25f);
                s.Bg.color = sel ? new Color(1, 1, 1, 0.16f) : new Color(0.04f, 0.05f, 0.04f, 0.45f);
                var rt = (RectTransform)s.transform;
                rt.sizeDelta = new Vector2(w, 42);
                rt.anchoredPosition = new Vector2(-(2 * w + 6f) / 2f + w / 2f + i * (w + 6f), 0);
            }
            _hpFill.fillAmount = 0.7f;
            _hpRoot.sizeDelta = new Vector2(Mathf.Clamp(_root.rect.width - 460f, 120f, 240f), 6);
            SetCount("grenade", 2);
            SetVisible("interact", true);
            SetVisible("tactical", true); SetCount("tactical", 1);
            SetVisible("mine", true); SetCount("mine", 2);
        }

        void SetVisible(string id, bool on)
        {
            if (_buttons.TryGetValue(id, out var b) && b.gameObject.activeSelf != on) b.gameObject.SetActive(on);
        }

        void SetOn(string id, bool on)
        {
            if (Editing || !_buttons.TryGetValue(id, out var b) || b.On == on) return;
            b.On = on; b.Paint();
        }

        string _pulse;
        /// <summary>Məsləhət: düymə mis rəngdə döyünür (null - dayandır).</summary>
        public void Pulse(string id)
        {
            if (_pulse != null && _pulse != id && _buttons.TryGetValue(_pulse, out var old)) { old.Ring.rectTransform.localScale = Vector3.one; old.Paint(); }
            _pulse = id;
        }

        void PulseTick()
        {
            if (_pulse == null || !_buttons.TryGetValue(_pulse, out var b)) return;
            float k = Mathf.Repeat(Time.unscaledTime * 1.4f, 1f);
            b.Ring.rectTransform.localScale = Vector3.one * (1f + 0.35f * k);
            b.Ring.color = Brass(1f - k);
        }

        /// <summary>Düymənin içində dairəvi doluluq: doldurulanda artır, soyuyanda dolub itir (Təbərzin).</summary>
        void SetFill(string id, float v, bool charging)
        {
            if (!_buttons.TryGetValue(id, out var b)) return;
            if (b.Fill == null)
            {
                b.Fill = UiKit.Image(UiKit.Stretch(b.transform, "Fill"), Brass(0.6f), UiKit.Disc);
                b.Fill.type = Image.Type.Filled; b.Fill.fillMethod = Image.FillMethod.Radial360; b.Fill.fillOrigin = (int)Image.Origin360.Top;
                b.Fill.transform.SetSiblingIndex(0);
            }
            float show = charging ? v : v >= 1f ? 0f : v;
            if (Mathf.Abs(show - _axeFillShown) > 0.01f || show == 0f && _axeFillShown != 0f)
            {
                _axeFillShown = show; b.Fill.fillAmount = show;
                b.Fill.color = charging ? (v >= 1f ? new Color(0.45f, 0.75f, 1f, 0.8f) : Brass(0.7f)) : new Color(1f, 1f, 1f, 0.16f);
            }
        }

        void SetCount(string id, int n)
        {
            if (!_buttons.TryGetValue(id, out var b)) return;
            if (b.Badge && b.BadgeN != n) { b.BadgeN = n; b.Badge.text = n.ToString(); }
            bool off = n <= 0 && !Editing;
            if (b.Off != off)
            {
                b.Off = off;
                var spec = _layout.buttons.Find(x => x.id == id);
                if (spec != null) ApplySpec(b, spec);
            }
        }

        // ================================================================ düzülüş redaktoru (BQ #ledit)
        public void BeginEdit()
        {
            if (_canvas == null || Editing) return;
            Editing = true;
            GameInput.ResetTouch();
            _backup = JsonUtility.FromJson<Layout>(JsonUtility.ToJson(_layout));
            _editPanel = UiKit.Stretch(_root, "EditPanel").gameObject;
            var p = (RectTransform)_editPanel.transform;
            UiKit.Image(p, new Color(0.03f, 0.04f, 0.03f, 0.55f));
            _editPanel.transform.SetAsFirstSibling();
            var bar = UiKit.Rect(_root, "EditBar", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(430, 74));
            bar.SetParent(p, true);
            UiKit.Image(bar, UiKit.Panel, null, true);
            var bf = UiKit.Image(UiKit.Stretch(bar, "Frame"), UiKit.Line, UiKit.Frame); bf.type = Image.Type.Sliced; bf.fillCenter = false;
            _editTitle = UiKit.Label(bar, "Title", new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(420, 20), UiKit.Up(Loc.Get("layout_pick")), 16, UiKit.Brass, TextAnchor.MiddleCenter, false, UiKit.Display);
            float y = -34;
            UiKit.Label(bar, "SizeL", new Vector2(0, 1), new Vector2(46, y), new Vector2(70, 18), Loc.Get("layout_size"), 12, UiKit.Paper);
            UiKit.Button(bar, "Smaller", new Vector2(0, 1), new Vector2(98, y), new Vector2(30, 20), "–", () => Scale(-0.05f), 16);
            UiKit.Button(bar, "Bigger", new Vector2(0, 1), new Vector2(132, y), new Vector2(30, 20), "+", () => Scale(0.05f), 16);
            UiKit.Label(bar, "OpL", new Vector2(0, 1), new Vector2(206, y), new Vector2(80, 18), Loc.Get("layout_opacity"), 12, UiKit.Paper);
            UiKit.Button(bar, "Fainter", new Vector2(0, 1), new Vector2(262, y), new Vector2(30, 20), "–", () => Fade(-0.1f), 16);
            UiKit.Button(bar, "Stronger", new Vector2(0, 1), new Vector2(296, y), new Vector2(30, 20), "+", () => Fade(0.1f), 16);
            y = -58;
            UiKit.Button(bar, "Default", new Vector2(0.5f, 1), new Vector2(-130, y), new Vector2(110, 20), Loc.Get("layout_reset"), ResetLayout, 13);
            UiKit.Button(bar, "Cancel", new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(110, 20), Loc.Get("cancel"), CancelEdit, 13);
            var save = UiKit.Button(bar, "Save", new Vector2(0.5f, 1), new Vector2(130, y), new Vector2(110, 20), Loc.Get("save"), EndEdit, 13);
            save.GetComponent<Image>().color = Brass(0.85f);
            save.transform.Find("Label").GetComponent<Text>().color = UiKit.Ink;
            foreach (var b in _buttons.Values) { b.gameObject.SetActive(true); b.Off = false; b.On = false; }
            foreach (var b in _buttons.Values) { ApplySpec(b, _layout.buttons.Find(x => x.id == b.Id)); b.Paint(); }
        }

        void Select(TouchButton b)
        {
            _selected = b;
            if (_editTitle) _editTitle.text = UiKit.Up(Loc.Get("btn_" + b.Id));
            foreach (var x in _buttons.Values) x.Paint();
        }

        void SelectStick()
        {
            _selected = null;
            if (_editTitle) _editTitle.text = UiKit.Up(Loc.Get("btn_stick"));
            foreach (var x in _buttons.Values) x.Paint();
        }

        void Scale(float d)
        {
            if (_selected == null) { _layout.stickScale = Mathf.Clamp(_layout.stickScale + d, 0.6f, 1.6f); ApplyStick(); return; }
            var spec = _layout.buttons.Find(x => x.id == _selected.Id);
            if (spec == null) return;
            spec.scale = Mathf.Clamp(spec.scale + d, 0.6f, 1.6f);
            ApplySpec(_selected, spec);
        }

        void Fade(float d)
        {
            if (_selected == null) { _layout.stickAlpha = Mathf.Clamp(_layout.stickAlpha + d, 0.2f, 1f); ApplyStick(); return; }
            var spec = _layout.buttons.Find(x => x.id == _selected.Id);
            if (spec == null) return;
            spec.alpha = Mathf.Clamp(spec.alpha + d, 0.2f, 1f);
            ApplySpec(_selected, spec);
        }

        void ResetLayout()
        {
            _layout = DefaultLayout();
            foreach (var b in _buttons.Values) ApplySpec(b, _layout.buttons.Find(x => x.id == b.Id));
            ApplyStick();
        }

        void CancelEdit()
        {
            _layout = _backup ?? LoadLayout();
            Finish();
        }

        void EndEdit()
        {
            GameSettings.ButtonLayout = JsonUtility.ToJson(_layout);
            Finish();
        }

        void Finish()
        {
            Editing = false;
            _selected = null;
            if (_editPanel) Destroy(_editPanel);
            foreach (var b in _buttons.Values) { ApplySpec(b, _layout.buttons.Find(x => x.id == b.Id)); b.Paint(); }
            ApplyStick();
        }

        void OnDestroy()
        {
            Editing = false;
            GameInput.ResetTouch();
            if (_canvas) Destroy(_canvas.gameObject);
        }
    }
}
