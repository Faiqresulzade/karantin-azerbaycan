// Baku Quarantine - kodla uGUI qurmaq üçün kiçik köməkçilər (prefab/asset tələb etmir).
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UGImage = UnityEngine.UI.Image;
using UGText = UnityEngine.UI.Text;
using UGButton = UnityEngine.UI.Button;
using UnityEngine.UI;

using BakuQuarantine.Core;

namespace BakuQuarantine.UI
{
    public static class UiKit
    {
        static Font _font, _display, _bold, _mono;
        static Sprite _circle, _ring, _square, _ringThin, _frame, _radial, _disc;
        static readonly System.Collections.Generic.Dictionary<string, Sprite> _icons = new System.Collections.Generic.Dictionary<string, Sprite>();

        static Font Builtin => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        static Font Load(string n) { var f = Resources.Load<Font>("UI/Fonts/" + n); return f ? f : Builtin; }
        /// <summary>Əsas UI şrifti: Barlow Condensed SemiBold (Böyük Qayıdış ilə eyni).</summary>
        public static Font Font => _font ? _font : (_font = Load("BarlowCondensed-SemiBold"));
        /// <summary>İri rəqəmlər/başlıqlar: Big Shoulders Stencil Display Black.</summary>
        public static Font Display => _display ? _display : (_display = Load("BigShouldersStencil-Black"));
        public static Font Bold => _bold ? _bold : (_bold = Load("BarlowCondensed-Bold"));
        public static Font Mono => _mono ? _mono : (_mono = Load("JetBrainsMono-Medium"));

        // Böyük Qayıdış palitrası
        public static readonly Color Brass = new Color32(232, 200, 114, 255);
        public static readonly Color Paper = new Color32(242, 239, 230, 255);
        public static readonly Color Danger = new Color32(255, 75, 62, 255);
        public static readonly Color Ink = new Color32(15, 18, 14, 255);
        public static readonly Color Mute = new Color32(164, 167, 149, 255);
        public static readonly Color Line = new Color32(232, 200, 114, 66);

        public static readonly Color Accent = Brass;
        public static readonly Color Panel = new Color32(15, 18, 14, 214);
        public static readonly Color TextMain = Paper;

        /// <summary>Resources/UI/Icons/ic_&lt;ad&gt; (tools/ui/icons.py).</summary>
        public static Sprite Icon(string name)
        {
            if (_icons.TryGetValue(name, out var s) && s) return s;
            s = Resources.Load<Sprite>("UI/Icons/ic_" + name);
            if (s == null) { var t = Resources.Load<Texture2D>("UI/Icons/ic_" + name); if (t) s = Sprite.Create(t, new UnityEngine.Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f); }
            _icons[name] = s;
            return s;
        }

        /// <summary>Silah siluetləri (Resources/UI/Weapons/w_&lt;sinif&gt;).</summary>
        public static Sprite WeaponIcon(BakuQuarantine.Core.WeaponClass c)
        {
            string n = c switch
            {
                BakuQuarantine.Core.WeaponClass.Pistol => "pistol", BakuQuarantine.Core.WeaponClass.Smg => "smg",
                BakuQuarantine.Core.WeaponClass.Shotgun => "shotgun", BakuQuarantine.Core.WeaponClass.Lmg => "lmg",
                BakuQuarantine.Core.WeaponClass.Sniper => "sniper", BakuQuarantine.Core.WeaponClass.Launcher => "launcher",
                BakuQuarantine.Core.WeaponClass.Wonder => "wonder", _ => "rifle"
            };
            string key = "w_" + n;
            if (_icons.TryGetValue(key, out var s) && s) return s;
            s = Resources.Load<Sprite>("UI/Weapons/" + key);
            if (s == null) { var t = Resources.Load<Texture2D>("UI/Weapons/" + key); if (t) s = Sprite.Create(t, new UnityEngine.Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f); }
            _icons[key] = s;
            return s;
        }

        /// <summary>Böyük hərf (Azərbaycan: i -> İ, ı -> I).</summary>
        public static string Up(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            if (!Loc.IsEnglish) s = s.Replace('i', 'İ').Replace('ı', 'I');
            return s.ToUpperInvariant();
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            if (Application.isPlaying) Object.DontDestroyOnLoad(go);
        }

        public static UnityEngine.Canvas Canvas(string name, int order)
        {
            EnsureEventSystem();
            var go = new GameObject(name, typeof(UnityEngine.Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c = go.GetComponent<UnityEngine.Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
            var s = go.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            return c;
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Bir nöqtəyə bağlı element (anchor = pivot).</summary>
        public static RectTransform At(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
            => Rect(parent, name, anchor, anchor, anchor, pos, size);

        public static RectTransform Stretch(Transform parent, string name)
            => Rect(parent, name, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        public static UGImage Image(RectTransform rt, Color c, Sprite sprite = null, bool raycast = false)
        {
            var img = rt.gameObject.AddComponent<UGImage>();
            img.color = c; img.sprite = sprite; img.raycastTarget = raycast;
            return img;
        }

        public static UGText Text(RectTransform rt, string s, int size, Color c, TextAnchor align = TextAnchor.MiddleCenter, bool bold = false, Font font = null)
        {
            var t = rt.gameObject.AddComponent<UGText>();
            // xüsusi şrift varsa "bold" ayrıca qalın şrift deməkdir (süni qalınlaşdırma yox)
            bool custom = Font != Builtin;
            t.font = font != null ? font : bold && custom ? Bold : Font;
            t.text = s; t.fontSize = size; t.color = c; t.alignment = align;
            t.fontStyle = bold && !custom ? FontStyle.Bold : FontStyle.Normal;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.8f); sh.effectDistance = new Vector2(2, -2);
            return t;
        }

        public static UGText Label(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, string s, int fontSize, Color c, TextAnchor align = TextAnchor.MiddleCenter, bool bold = false, Font font = null)
            => Text(At(parent, name, anchor, pos, size), s, fontSize, c, align, bold, font);

        public static UGButton Button(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, string label, System.Action onClick, int fontSize = 40)
        {
            // Böyük Qayıdış ".gbtn": tünd şəffaf fon, nazik mis çərçivə, böyük hərflər; basanda mis rəng
            var rt = At(parent, name, anchor, pos, size);
            var img = Image(rt, new Color(0.04f, 0.05f, 0.04f, 0.72f), null, true);
            var b = rt.gameObject.AddComponent<UGButton>();
            var border = Stretch(rt, "Border");
            var bi = Image(border, Brass, Frame);
            bi.type = UGImage.Type.Sliced; bi.fillCenter = false;
            b.targetGraphic = bi;                 // rəng keçidi çərçivəyə: adi - zəif mis, basılı - tam mis
            var cb = b.colors; cb.normalColor = new Color(1, 1, 1, 0.4f); cb.highlightedColor = new Color(1, 1, 1, 0.75f); cb.pressedColor = Color.white;
            cb.selectedColor = new Color(1, 1, 1, 0.4f); cb.disabledColor = new Color(1, 1, 1, 0.15f); cb.colorMultiplier = 1f; cb.fadeDuration = 0.06f; b.colors = cb;
            var lab = Text(Stretch(rt, "Label"), Up(label), fontSize, Paper, TextAnchor.MiddleCenter, true);
            lab.GetComponent<Shadow>().effectDistance = new Vector2(1, -1);
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        public static void SetLabel(UGButton b, string s)
        {
            var t = b.transform.Find("Label")?.GetComponent<UGText>();
            if (t) t.text = Up(s);
        }

        public static Sprite Circle => _circle ? _circle : (_circle = MakeCircle(128, 0f));
        public static Sprite Ring => _ring ? _ring : (_ring = MakeCircle(128, 0.82f));
        /// <summary>Nazik halqa (toxunma düymələrinin haşiyəsi).</summary>
        public static Sprite RingThin => _ringThin ? _ringThin : (_ringThin = MakeCircle(256, 0.955f));
        /// <summary>Düymə fonu: mərkəzdə tünd, kənara doğru şəffaflaşan disk (BQ radial-gradient).</summary>
        public static Sprite Disc => _disc ? _disc : (_disc = MakeRadial(128, 0.58f, 1f, 0.57f, true));
        /// <summary>Ekran kənarlarına doğru tündləşən vinyet (can azalanda qırmızı).</summary>
        public static Sprite Radial => _radial ? _radial : (_radial = MakeRadial(256, 0.45f, 1f, 1f, false));
        /// <summary>9-slice çərçivə (2 px haşiyə).</summary>
        public static Sprite Frame
        {
            get
            {
                if (_frame) return _frame;
                const int n = 16;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    bool edge = x < 2 || y < 2 || x >= n - 2 || y >= n - 2;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(edge ? 255 : 0));
                }
                tex.SetPixels32(px); tex.Apply();
                return _frame = Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(4, 4, 4, 4));
            }
        }

        /// <summary>Radial gradient: r0-dan r1-ə alfa dəyişir. disc=true - mərkəz dolu (a0), kənar a1*0.57; false - mərkəz şəffaf.</summary>
        static Sprite MakeRadial(int n, float r0, float r1, float a, bool disc)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float r = n * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f - r) / r, dy = (y + 0.5f - r) / r;
                    float d = disc ? Mathf.Sqrt(dx * dx + dy * dy) : Mathf.Sqrt(dx * dx * 0.55f + dy * dy * 0.55f) * 1.05f;
                    float t = Mathf.Clamp01((d - r0) / Mathf.Max(0.001f, r1 - r0));
                    float al = disc ? (d > 1f ? 0f : Mathf.Lerp(1f, a, t) * Mathf.Clamp01((1f - d) * r * 0.5f)) : t * t;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(al) * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
        public static Sprite Square
        {
            get
            {
                if (_square) return _square;
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var px = new Color32[16]; for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(px); tex.Apply();
                return _square = Sprite.Create(tex, new UnityEngine.Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        static Sprite MakeCircle(int n, float inner)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float r = n * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r)) / r;
                    float a = Mathf.Clamp01((1f - d) * r * 0.5f);
                    if (inner > 0) a *= Mathf.Clamp01((d - inner) * r * 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Doldurulan zolaq (progress bar).</summary>
        public static UGImage Bar(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color bg, Color fill)
        {
            var rt = At(parent, name, anchor, pos, size);
            Image(rt, bg);
            var f = Stretch(rt, "Fill");
            var img = Image(f, fill);
            img.type = UGImage.Type.Filled;
            img.fillMethod = UGImage.FillMethod.Horizontal;
            img.sprite = Square;   // Filled növü üçün sprite lazımdır
            img.fillAmount = 0f;
            return img;
        }
    }
}
