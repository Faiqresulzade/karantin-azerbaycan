// Baku Quarantine - menyu elementləri (Böyük Qayıdış üslubu): menyu bəndi (.mbtn), əsas düymə (.pbtn, kəsik künc),
// seçici (‹ dəyər ›), açar, sürüşgəc, tablar, kart (.card), sürüşən mətn, mono "eyebrow", üç rəngli zolaq (.tri).
// Hamısı kodla qurulur (prefab yoxdur), klaviatura/geympad naviqasiyası Selectable ilə işləyir.
using System;
using BakuQuarantine.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BakuQuarantine.UI
{
    public static class MenuKit
    {
        public static readonly Color Ink2 = new Color32(23, 27, 21, 255);
        public static readonly Color PanelBg = new Color(0.04f, 0.047f, 0.035f, 0.62f);
        public static readonly Color Ok = new Color32(143, 209, 106, 255);
        public static readonly Color AzBlue = new Color32(0, 181, 226, 255), AzRed = new Color32(239, 51, 64, 255), AzGreen = new Color32(80, 158, 47, 255);

        static Sprite _cut, _gradL, _gradB, _soft;

        /// <summary>Mono, mis rəngli, hərflər arası açıq (BQ .eyebrow: letter-spacing .22em).</summary>
        public static Text Eyebrow(Transform parent, string name, Vector2 anchor, Vector2 pos, float width, string s, int size = 22, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = UiKit.Label(parent, name, anchor, pos, new Vector2(width, size + 12), Spaced(UiKit.Up(s)), size, UiKit.Brass, align, false, UiKit.Mono);
            return t;
        }

        /// <summary>Hərflər arasına nazik boşluq (U+2009).</summary>
        public static string Spaced(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new System.Text.StringBuilder(s.Length * 2);
            for (int i = 0; i < s.Length; i++) { sb.Append(s[i]); if (i < s.Length - 1 && s[i] != ' ' && s[i + 1] != ' ') sb.Append(' '); }
            return sb.ToString();
        }

        /// <summary>Azərbaycan bayrağı rəngində üç zolaq (BQ .tri).</summary>
        public static RectTransform Tri(Transform parent, Vector2 anchor, Vector2 pos, float width = 72f, float height = 4f)
        {
            var rt = UiKit.At(parent, "Tri", anchor, pos, new Vector2(width, height));
            var cols = new[] { AzBlue, AzRed, AzGreen };
            for (int i = 0; i < 3; i++)
            {
                var p = UiKit.Rect(rt, "T" + i, new Vector2(i / 3f, 0), new Vector2((i + 1) / 3f, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                UiKit.Image(p, cols[i]);
            }
            return rt;
        }

        /// <summary>BQ .card: tünd panel, yuxarıda 3 px mis xətt.</summary>
        public static RectTransform Card(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var rt = UiKit.At(parent, name, anchor, pos, size);
            UiKit.Image(rt, new Color(Ink2.r, Ink2.g, Ink2.b, 0.94f), null, true);
            var top = UiKit.Rect(rt, "Top", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 4));
            UiKit.Image(top, UiKit.Brass);
            return rt;
        }

        /// <summary>Soldan sağa şəffaflaşan qaranlıq (menyu mətni fonda oxunsun).</summary>
        public static Sprite GradLeft => _gradL ? _gradL : (_gradL = Grad(256, 1, x => x < 0.4f ? Mathf.Lerp(0.9f, 0.64f, x / 0.4f) : x < 0.7f ? Mathf.Lerp(0.64f, 0.14f, (x - 0.4f) / 0.3f) : Mathf.Lerp(0.14f, 0f, (x - 0.7f) / 0.3f), true));
        /// <summary>Aşağıdan yuxarı şəffaflaşan qaranlıq.</summary>
        public static Sprite GradBottom => _gradB ? _gradB : (_gradB = Grad(1, 256, y => Mathf.Clamp01(1f - y / 0.45f) * 0.85f, false));
        /// <summary>Yumşaq dairəvi ləkə (halo, toz, qaranlıq ləkə).</summary>
        public static Sprite Soft => _soft ? _soft : (_soft = SoftSprite(64));

        static Sprite Grad(int w, int h, Func<float, float> f, bool horizontal)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float t = horizontal ? (x + 0.5f) / w : (y + 0.5f) / h;
                px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(f(t)) * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite SoftSprite(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>BQ .pbtn: sağ-aşağı küncü kəsik düzbucaq (9-slice).</summary>
        public static Sprite CutCorner
        {
            get
            {
                if (_cut) return _cut;
                const int w = 64, h = 40, c = 14;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    // sağ-aşağı küncdə (c x c kvadrat) diaqonaldan kənar şəffaf (yumşaq kənarla)
                    float a = 1f;
                    float u = (x + 0.5f) - (w - c), v = c - (y + 0.5f);
                    if (u > 0f && v > 0f) a = Mathf.Clamp01(c - (u + v) + 0.5f);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
                tex.SetPixels32(px); tex.Apply();
                return _cut = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(4, c + 2, c + 2, 4));
            }
        }

        // ================================================================== menyu bəndi
        public static MenuEntry Item(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, string title, string sub, Action onClick, int titleSize = 38)
        {
            var rt = UiKit.At(parent, name, anchor, pos, size);
            var it = rt.gameObject.AddComponent<MenuEntry>();
            it.Build(title, sub, titleSize);
            it.OnClick = onClick;
            return it;
        }

        /// <summary>Əsas (mis) düymə - BQ .pbtn.</summary>
        public static MenuEntry Primary(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, string title, Action onClick, int titleSize = 40)
        {
            var rt = UiKit.At(parent, name, anchor, pos, size);
            var it = rt.gameObject.AddComponent<MenuEntry>();
            it.Primary = true;
            it.Build(title, null, titleSize);
            it.OnClick = onClick;
            return it;
        }

        /// <summary>Kiçik çərçivəli düymə (BQ .gbtn): "← Menyu", "Kopyala".</summary>
        public static MenuEntry Small(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, string title, Action onClick, int titleSize = 26)
            => SmallOn(UiKit.At(parent, name, anchor, pos, size), title, onClick, titleSize);

        public static MenuEntry SmallOn(RectTransform rt, string title, Action onClick, int titleSize = 26)
        {
            var it = rt.gameObject.AddComponent<MenuEntry>();
            it.Compact = true;
            it.Build(title, null, titleSize);
            it.OnClick = onClick;
            return it;
        }

        // ================================================================== seçici: LABEL   ‹ dəyər ›
        public static Selector Selector(Transform parent, string name, Vector2 anchor, Vector2 pos, float width, string label, Func<string> value, Action<int> change)
        {
            var rt = UiKit.At(parent, name, anchor, pos, new Vector2(width, 84));
            var s = rt.gameObject.AddComponent<Selector>();
            s.Build(label, value, change);
            return s;
        }

        public static Selector Toggle(Transform parent, string name, Vector2 anchor, Vector2 pos, float width, string label, Func<bool> get, Action<bool> set)
            => Selector(parent, name, anchor, pos, width, label, () => get() ? Loc.Get("on") : Loc.Get("off"), d => set(!get()));

        public static SliderRow Slider(Transform parent, string name, Vector2 anchor, Vector2 pos, float width, string label, float min, float max, Func<float> get, Action<float> set, Func<float, string> fmt)
        {
            var rt = UiKit.At(parent, name, anchor, pos, new Vector2(width, 84));
            var s = rt.gameObject.AddComponent<SliderRow>();
            s.Build(label, min, max, get, set, fmt);
            return s;
        }

        // ================================================================== sürüşən mətn (kreditlər, məxfilik, nəzarət)
        public static Text ScrollText(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, string text, int size = 26)
        {
            var view = UiKit.Rect(parent, name, aMin, aMax, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            view.offsetMin = offMin; view.offsetMax = offMax;
            UiKit.Image(view, new Color(0, 0, 0, 0.001f), null, true);   // sürüşdürmə üçün toxunma sahəsi
            view.gameObject.AddComponent<RectMask2D>();
            var sr = view.gameObject.AddComponent<ScrollRect>();
            var content = UiKit.Rect(view, "Content", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(-24, 0));
            var t = UiKit.Text(content, text, size, UiKit.Paper, TextAnchor.UpperLeft);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true; t.lineSpacing = 1.12f;
            var fit = content.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = content; sr.horizontal = false; sr.vertical = true; sr.viewport = view;
            sr.movementType = ScrollRect.MovementType.Elastic; sr.scrollSensitivity = 30f; sr.inertia = true;
            return t;
        }

        // ================================================================== mətn sahəsi (otaq kodu)
        /// <param name="code">otaq kodu: yalnız hərf-rəqəm, böyük hərflə; əks halda sərbəst mətn (ləqəb)</param>
        public static InputField Input(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, string placeholder, int limit, bool code = true)
        {
            var rt = UiKit.At(parent, name, anchor, pos, size);
            UiKit.Image(rt, PanelBg, null, true);
            var b = UiKit.Stretch(rt, "Border");
            var bi = UiKit.Image(b, UiKit.Line, UiKit.Frame); bi.type = Image.Type.Sliced; bi.fillCenter = false;
            var f = rt.gameObject.AddComponent<InputField>();
            var tr = UiKit.Stretch(rt, "Text"); tr.offsetMin = new Vector2(24, 0); tr.offsetMax = new Vector2(-24, 0);
            var txt = UiKit.Text(tr, "", 44, UiKit.Paper, TextAnchor.MiddleLeft, false, UiKit.Mono); txt.supportRichText = false;
            var pr = UiKit.Stretch(rt, "Placeholder"); pr.offsetMin = new Vector2(24, 0); pr.offsetMax = new Vector2(-24, 0);
            var ph = UiKit.Text(pr, placeholder, 30, new Color(1, 1, 1, 0.35f), TextAnchor.MiddleLeft);
            f.textComponent = txt; f.placeholder = ph; f.characterLimit = limit;
            if (!code) return f;
            f.contentType = InputField.ContentType.Alphanumeric;
            f.characterValidation = InputField.CharacterValidation.Alphanumeric;
            f.onValueChanged.AddListener(v => { var up = v.ToUpperInvariant(); if (up != v) f.SetTextWithoutNotify(up); });
            return f;
        }

        // ================================================================== təsdiq pəncərəsi
        public static GameObject Confirm(Transform parent, string title, string text, string yes, Action onYes, Action onNo = null, string no = null)
        {
            var root = UiKit.Stretch(parent, "Confirm");
            UiKit.Image(root, new Color(0, 0, 0, 0.72f), null, true);
            var card = Card(root, "Card", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860, 380));
            Eyebrow(card, "Eyebrow", new Vector2(0, 1), new Vector2(40, -34), 780, title);
            var t = UiKit.Label(card, "Text", new Vector2(0.5f, 1), new Vector2(0, -100), new Vector2(780, 150), text, 32, UiKit.Paper, TextAnchor.UpperLeft);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            var go = root.gameObject;
            Primary(card, "Yes", new Vector2(0, 0), new Vector2(40, 40), new Vector2(380, 84), yes, () => { UiSound.Select(); UnityEngine.Object.Destroy(go); onYes?.Invoke(); }, 32);
            Small(card, "No", new Vector2(1, 0), new Vector2(-40, 40), new Vector2(300, 84), no ?? Loc.Get("cancel"), () => { UiSound.Back(); UnityEngine.Object.Destroy(go); onNo?.Invoke(); }, 30);
            var cg = go.AddComponent<CanvasGroup>(); cg.alpha = 0f;
            UiTween.Run(go, 0.16f, p => { if (cg) cg.alpha = p; });
            return go;
        }
    }

    // ====================================================================== menyu bəndi (.mbtn / .pbtn / .gbtn)
    public class MenuEntry : Selectable, IPointerClickHandler, ISubmitHandler
    {
        public Action OnClick;
        public bool Primary, Compact;
        bool _active;                         // tab kimi seçilmiş vəziyyət (mis çərçivə və mətn)
        public Text Title, Sub;
        Image _bg, _bar, _border;
        RectTransform _content;
        float _hover;
        int _tw;

        public void Build(string title, string sub, int titleSize)
        {
            var rt = (RectTransform)transform;
            if (Primary)
            {
                _bg = UiKit.Image(UiKit.Stretch(rt, "Bg"), UiKit.Brass, MenuKit.CutCorner, true);
                _bg.type = Image.Type.Sliced; _bg.pixelsPerUnitMultiplier = 0.6f;   // kəsik künc ~hündürlüyün 30%-i (BQ)
            }
            else
            {
                _bg = UiKit.Image(UiKit.Stretch(rt, "Bg"), MenuKit.PanelBg, null, true);
                _border = UiKit.Image(UiKit.Stretch(rt, "Border"), UiKit.Line, UiKit.Frame);
                _border.type = Image.Type.Sliced; _border.fillCenter = false;
                if (!Compact)
                {
                    var bar = UiKit.Rect(rt, "Bar", new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(5, 0));
                    _bar = UiKit.Image(bar, new Color(UiKit.Brass.r, UiKit.Brass.g, UiKit.Brass.b, 0f));
                }
            }
            targetGraphic = _bg;
            _content = UiKit.Stretch(rt, "Content");
            bool center = Primary || Compact;
            float pad = center ? 0f : 28f;
            bool hasSub = !string.IsNullOrEmpty(sub);
            var tr = UiKit.Rect(_content, "Title", new Vector2(0, hasSub ? 0.42f : 0f), new Vector2(1, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            tr.offsetMin = new Vector2(pad, tr.offsetMin.y); tr.offsetMax = new Vector2(-pad * 0.5f, hasSub ? -4 : 0);
            Title = UiKit.Text(tr, UiKit.Up(title), titleSize, Primary ? UiKit.Ink : UiKit.Paper, center ? TextAnchor.MiddleCenter : (hasSub ? TextAnchor.LowerLeft : TextAnchor.MiddleLeft), true);
            if (Primary) { var sh = Title.GetComponent<Shadow>(); if (sh) sh.enabled = false; }
            if (hasSub)
            {
                var sr = UiKit.Rect(_content, "Sub", new Vector2(0, 0), new Vector2(1, 0.42f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                sr.offsetMin = new Vector2(pad, 6); sr.offsetMax = new Vector2(-pad * 0.5f, 0);
                Sub = UiKit.Text(sr, sub, Mathf.RoundToInt(titleSize * 0.52f), UiKit.Mute, TextAnchor.UpperLeft);
            }
            transition = Transition.None;
            var nav = navigation; nav.mode = Navigation.Mode.Automatic; navigation = nav;
            Paint(true);
        }

        public void SetTitle(string s) { if (Title) Title.text = UiKit.Up(s); }
        public void SetSub(string s) { if (Sub) Sub.text = s; }

        public void SetEnabled(bool on)
        {
            interactable = on;
            Paint(true);
        }

        /// <summary>Tab/seçim kimi daimi vurğu.</summary>
        public void SetActiveLook(bool on) { _active = on; Paint(true); }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            base.DoStateTransition(state, instant);
            Paint(instant);
        }

        void Paint(bool instant)
        {
            // targetGraphic təyin olunanda (Build ortasında) Selectable bunu çağırır - Title hələ yaradılmayıb
            if (_bg == null || Title == null) return;
            var st = currentSelectionState;
            bool on = interactable && (_active || st == SelectionState.Highlighted || st == SelectionState.Selected || st == SelectionState.Pressed);
            bool pressed = interactable && st == SelectionState.Pressed;
            float target = on ? 1f : 0f;
            if (Primary)
            {
                _bg.color = !interactable ? (Color)new Color32(74, 76, 69, 255) : pressed ? new Color(1f, 0.93f, 0.7f) : on ? new Color(1f, 0.88f, 0.55f) : UiKit.Brass;
                Title.color = interactable ? UiKit.Ink : (Color)new Color32(143, 145, 134, 255);
                return;
            }
            _bg.color = pressed ? new Color(UiKit.Brass.r, UiKit.Brass.g, UiKit.Brass.b, 0.22f) : MenuKit.PanelBg;
            if (_border) _border.color = on ? UiKit.Brass : (Color)UiKit.Line;
            Title.color = !interactable ? new Color(UiKit.Paper.r, UiKit.Paper.g, UiKit.Paper.b, 0.38f) : _active ? (Color)UiKit.Brass : UiKit.Paper;
            if (Sub) Sub.color = interactable ? UiKit.Mute : new Color(UiKit.Mute.r, UiKit.Mute.g, UiKit.Mute.b, 0.4f);
            if (_bar == null) return;
            if (instant || !Application.isPlaying) { _hover = target; Apply(); return; }
            UiTween.Kill(_tw);
            float from = _hover;
            _tw = UiTween.Run(this, 0.15f, p => { _hover = Mathf.Lerp(from, target, p); Apply(); });
        }

        void Apply()
        {
            if (_bar) _bar.color = new Color(UiKit.Brass.r, UiKit.Brass.g, UiKit.Brass.b, _hover);
            if (_content) _content.anchoredPosition = new Vector2(14f * _hover, 0);
        }

        public override void OnPointerEnter(PointerEventData e)
        {
            base.OnPointerEnter(e);
            if (interactable && e.pointerId < 0) UiSound.Move();         // yalnız siçan (toxunuşda hər basışda səs olmasın)
        }

        public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Press(); }
        public void OnSubmit(BaseEventData e) => Press();

        public override void OnSelect(BaseEventData e)
        {
            base.OnSelect(e);
            if (e is AxisEventData) UiSound.Move();                           // klaviatura/geympad ilə gəzəndə
        }

        void Press()
        {
            if (!IsActive()) return;
            if (!interactable) { UiSound.Error(); return; }
            if (Primary) UiSound.Start(); else UiSound.Select();
            OnClick?.Invoke();
        }
    }

    // ====================================================================== seçici
    public class Selector : MonoBehaviour
    {
        Text _label, _value;
        Func<string> _get;
        Action<int> _change;
        MenuEntry _left, _right;
        public bool Locked;

        public void Build(string label, Func<string> value, Action<int> change)
        {
            _get = value; _change = change;
            var rt = (RectTransform)transform;
            UiKit.Image(rt, MenuKit.PanelBg, null, false);
            var b = UiKit.Image(UiKit.Stretch(rt, "Border"), UiKit.Line, UiKit.Frame); b.type = Image.Type.Sliced; b.fillCenter = false;
            var lr = UiKit.Rect(rt, "Label", new Vector2(0, 0), new Vector2(0.42f, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
            lr.offsetMin = new Vector2(26, 0);
            _label = UiKit.Text(lr, MenuKit.Spaced(UiKit.Up(label)), 22, UiKit.Brass, TextAnchor.MiddleLeft, false, UiKit.Mono);
            var vr = UiKit.Rect(rt, "Value", new Vector2(0.42f, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            vr.offsetMin = new Vector2(70, 0); vr.offsetMax = new Vector2(-70, 0);
            _value = UiKit.Text(vr, "", 34, UiKit.Paper, TextAnchor.MiddleCenter, true);
            // oxlar
            _left = MenuKit.SmallOn(UiKit.Rect(rt, "Left", new Vector2(0.42f, 0.5f), new Vector2(0.42f, 0.5f), new Vector2(0, 0.5f), new Vector2(6, 0), new Vector2(60, 64)), "‹", () => Step(-1), 40);
            _right = MenuKit.SmallOn(UiKit.Rect(rt, "Right", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1, 0.5f), new Vector2(-10, 0), new Vector2(60, 64)), "›", () => Step(1), 40);
            // dəyərə toxunmaq da növbətiyə keçir (bir obyektdə iki Graphic ola bilməz - ayrıca uşaq)
            var hitRt = UiKit.Stretch(vr, "Hit");
            UiKit.Image(hitRt, new Color(0, 0, 0, 0.001f), null, true);
            var btn = hitRt.gameObject.AddComponent<Button>(); btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => { UiSound.Select(); Step(1); });
            Refresh();
        }

        void Step(int d)
        {
            if (Locked) { UiSound.Error(); return; }
            _change?.Invoke(d);
            Refresh();
        }

        public void SetLocked(bool locked)
        {
            Locked = locked;
            if (_left) _left.gameObject.SetActive(!locked);
            if (_right) _right.gameObject.SetActive(!locked);
        }

        public void Refresh() { if (_value) _value.text = UiKit.Up(_get?.Invoke() ?? ""); }
    }

    // ====================================================================== sürüşgəc
    public class SliderRow : MonoBehaviour
    {
        Text _value;
        Slider _slider;
        Func<float> _get; Action<float> _set; Func<float, string> _fmt;

        public void Build(string label, float min, float max, Func<float> get, Action<float> set, Func<float, string> fmt)
        {
            _get = get; _set = set; _fmt = fmt;
            var rt = (RectTransform)transform;
            UiKit.Image(rt, MenuKit.PanelBg, null, false);
            var b = UiKit.Image(UiKit.Stretch(rt, "Border"), UiKit.Line, UiKit.Frame); b.type = Image.Type.Sliced; b.fillCenter = false;
            var lr = UiKit.Rect(rt, "Label", new Vector2(0, 0), new Vector2(0.42f, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
            lr.offsetMin = new Vector2(26, 0);
            UiKit.Text(lr, MenuKit.Spaced(UiKit.Up(label)), 22, UiKit.Brass, TextAnchor.MiddleLeft, false, UiKit.Mono);
            var vr = UiKit.Rect(rt, "Val", new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-22, 0), new Vector2(110, 0));
            _value = UiKit.Text(vr, "", 30, UiKit.Paper, TextAnchor.MiddleRight, false, UiKit.Mono);
            // sürüşgəc: nazik xətt + mis doldurma + dəyirmi tutacaq
            var sr = UiKit.Rect(rt, "Slider", new Vector2(0.42f, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 44));
            sr.offsetMin = new Vector2(30, sr.offsetMin.y); sr.offsetMax = new Vector2(-150, sr.offsetMax.y);
            var track = UiKit.Rect(sr, "Track", new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 4));
            UiKit.Image(track, new Color(1, 1, 1, 0.18f), null, true);
            var fillArea = UiKit.Rect(sr, "FillArea", new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 4));
            var fill = UiKit.Rect(fillArea, "Fill", Vector2.zero, new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
            UiKit.Image(fill, UiKit.Brass);
            var handleArea = UiKit.Rect(sr, "HandleArea", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var handle = UiKit.Rect(handleArea, "Handle", new Vector2(0, 0), new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34, -10));
            var hi = UiKit.Image(handle, UiKit.Paper, UiKit.Circle, true);
            _slider = sr.gameObject.AddComponent<Slider>();
            _slider.fillRect = fill; _slider.handleRect = handle; _slider.targetGraphic = hi;
            _slider.direction = Slider.Direction.LeftToRight;
            _slider.minValue = min; _slider.maxValue = max;
            _slider.SetValueWithoutNotify(Mathf.Clamp(get(), min, max));
            _slider.onValueChanged.AddListener(v => { _set?.Invoke(v); _value.text = _fmt != null ? _fmt(v) : v.ToString("0.00"); });
            _value.text = _fmt != null ? _fmt(_slider.value) : _slider.value.ToString("0.00");
        }
    }

    // ====================================================================== UI səsləri
    public static class UiSound
    {
        public static void Move() => ProcAudio.PlayUi(ProcAudio.UiMove(), 0.35f);
        public static void Select() => ProcAudio.PlayUi(ProcAudio.UiSelect(), 0.6f);
        public static void Back() => ProcAudio.PlayUi(ProcAudio.UiBack(), 0.55f);
        public static void Start() => ProcAudio.PlayUi(ProcAudio.UiStart(), 0.8f);
        public static void Error() => ProcAudio.PlayUi(ProcAudio.Denied(), 0.5f);
    }
}
