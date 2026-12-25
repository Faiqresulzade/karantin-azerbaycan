// Baku Quarantine - menyu və yükləmə ekranının fonu: xəritənin CI-da ən yüksək keyfiyyətdə çəkilmiş kadrı
// (Resources/UI/KeyArt/<xəritə>_<menu|load>.jpg, ShotCapture.CaptureKeyArt) üstündə canlı effektlər:
//  - yavaş kamera hərəkəti (Ken Burns: yaxınlaşma + sürüşmə)
//  - kadrdakı lampaların üstündə halo (xarab lampalar LightFlicker.Pattern ilə yanıb-sönür) - mövqelər <ad>.json-dan
//  - iki qat sürünən duman, havada uçuşan toz
//  - BQ kölgələri: soldan və aşağıdan qaralma (mətn oxunsun), vinyet
// Kadr yoxdursa tünd fon + qırmızı çalar (köhnə görünüş). Xəritə dəyişəndə yumşaq keçid.
using System;
using System.Collections.Generic;
using BakuQuarantine.Core;
using UnityEngine;
using UnityEngine.UI;

namespace BakuQuarantine.UI
{
    public class MenuBackdrop : MonoBehaviour
    {
        /// <summary>Kadr yükləyicisi (redaktor kadrlarında fayldan oxumaq üçün dəyişdirilir).</summary>
        public static Func<string, Texture2D> TexLoader = k => Resources.Load<Texture2D>("UI/KeyArt/" + k);
        public static Func<string, string> JsonLoader = k => { var t = Resources.Load<TextAsset>("UI/KeyArt/" + k); return t != null ? t.text : null; };

        [Serializable] class LampInfo { public float x, y, r, seed; }
        [Serializable] class ArtInfo { public LampInfo[] lamps = new LampInfo[0]; }

        class Layer
        {
            public RawImage Img; public Texture2D Tex; public float Alpha; public ArtInfo Info;
            public readonly List<(RectTransform rt, Image glow, Image dark, LampInfo l)> Glows = new List<(RectTransform, Image, Image, LampInfo)>();
            public RectTransform GlowRoot;
        }

        RectTransform _root;
        Layer _cur, _next;
        RawImage _fog1, _fog2;
        Image _fallback;
        readonly List<(RectTransform rt, Image img, Vector2 v, float phase, float a)> _motes = new List<(RectTransform, Image, Vector2, float, float)>();
        string _key;
        float _seed;
        static Texture2D _fogTex;
        int _fadeTw;

        public static MenuBackdrop Create(RectTransform parent)
        {
            var root = UiKit.Stretch(parent, "Backdrop");
            var bd = root.gameObject.AddComponent<MenuBackdrop>();
            bd.Build(root);
            return bd;
        }

        void Build(RectTransform root)
        {
            _root = root;
            _seed = UnityEngine.Random.value * 100f;
            UiKit.Image(root, UiKit.Ink);
            _fallback = UiKit.Image(UiKit.Stretch(root, "Fallback"), new Color(0.6f, 0.05f, 0.03f, 0.18f), UiKit.Radial);
            _cur = MakeLayer("ArtA");
            _next = MakeLayer("ArtB");
            // duman (iki qat, fərqli sürət)
            _fog1 = MakeFog("Fog1", 0.16f);
            _fog2 = MakeFog("Fog2", 0.11f);
            // toz
            var dust = UiKit.Stretch(root, "Dust");
            for (int i = 0; i < 26; i++)
            {
                var rt = UiKit.At(dust, "M" + i, new Vector2(UnityEngine.Random.value, UnityEngine.Random.value), Vector2.zero, Vector2.one * UnityEngine.Random.Range(3f, 7f));
                var img = UiKit.Image(rt, new Color(1f, 0.93f, 0.82f, 0f), MenuKit.Soft);
                _motes.Add((rt, img, new Vector2(UnityEngine.Random.Range(-0.006f, -0.002f), UnityEngine.Random.Range(0.002f, 0.007f)), UnityEngine.Random.value * 10f, UnityEngine.Random.Range(0.18f, 0.5f)));
            }
            // BQ kölgələri
            UiKit.Image(UiKit.Stretch(root, "ShadeL"), UiKit.Ink, MenuKit.GradLeft);
            UiKit.Image(UiKit.Stretch(root, "ShadeB"), UiKit.Ink, MenuKit.GradBottom);
            UiKit.Image(UiKit.Stretch(root, "Vignette"), new Color(0, 0, 0, 0.55f), UiKit.Radial);
        }

        Layer MakeLayer(string name)
        {
            var rt = UiKit.Stretch(_root, name);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.raycastTarget = false; img.color = new Color(1, 1, 1, 0);
            var gr = UiKit.Stretch(_root, name + "Glows");
            return new Layer { Img = img, GlowRoot = gr };
        }

        RawImage MakeFog(string name, float alpha)
        {
            var rt = UiKit.Rect(_root, name, new Vector2(0, 0), new Vector2(1, 0.62f), new Vector2(0.5f, 0), Vector2.zero, Vector2.zero);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = FogTex; img.raycastTarget = false;
            img.color = new Color(0.62f, 0.67f, 0.76f, alpha);
            return img;
        }

        /// <summary>Kadrı göstərir (məs. "icherisheher_menu"). Yoxdursa "_menu" variantına, sonra tünd fona düşür.</summary>
        public void Show(string key, bool instant = false)
        {
            if (key == _key) return;
            _key = key;
            var tex = key != null ? TexLoader(key) : null;
            if (tex == null && key != null && key.EndsWith("_load")) tex = TexLoader(key.Substring(0, key.Length - 5) + "_menu");
            var info = new ArtInfo();
            try { var js = key != null ? JsonLoader(key) : null; if (!string.IsNullOrEmpty(js)) info = JsonUtility.FromJson<ArtInfo>(js) ?? new ArtInfo(); }
            catch { info = new ArtInfo(); }

            // yeni qat üstə
            var n = _next; _next = _cur; _cur = n;
            _cur.Img.transform.SetAsLastSibling();
            _cur.GlowRoot.SetAsLastSibling();
            // duman/toz/kölgələr həmişə üstdə qalsın
            // (əvvəl siyahı götürülür: dövrdə yerini dəyişmək hər ikincini buraxırdı, sol kölgə şəklin altında qalır, yazılar işıqlı pəncərədə itirdi)
            var top = new System.Collections.Generic.List<Transform>(); foreach (Transform c in _root) if (c.name.StartsWith("Fog") || c.name == "Dust" || c.name.StartsWith("Shade") || c.name == "Vignette") top.Add(c);
            foreach (var c in top) c.SetAsLastSibling();
            _cur.Tex = tex; _cur.Info = info;
            _cur.Img.texture = tex;
            BuildGlows(_cur);
            _fallback.enabled = tex == null;
            UiTween.Kill(_fadeTw);
            var a = _cur; var b = _next;
            if (instant || !Application.isPlaying)
            {
                a.Alpha = tex != null ? 1f : 0f; b.Alpha = 0f; Apply(0f); return;
            }
            float bFrom = b.Alpha;
            _fadeTw = UiTween.Run(this, 0.6f, p => { a.Alpha = tex != null ? p : 0f; b.Alpha = bFrom * (1f - p); });
            Apply(Time.unscaledTime);
        }

        void BuildGlows(Layer l)
        {
            foreach (var g in l.Glows) if (g.rt) { if (Application.isPlaying) Destroy(g.rt.gameObject); else DestroyImmediate(g.rt.gameObject); }
            l.Glows.Clear();
            if (l.Info?.lamps == null) return;
            int n = 0;
            foreach (var lamp in l.Info.lamps)
            {
                if (n++ >= 40) break;
                var rt = UiKit.At(l.GlowRoot, "G", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * 10f);
                var dark = UiKit.Image(UiKit.Stretch(rt, "D"), new Color(0, 0, 0, 0), MenuKit.Soft);
                var glow = UiKit.Image(UiKit.Stretch(rt, "L"), new Color(1f, 0.74f, 0.44f, 0f), MenuKit.Soft);
                l.Glows.Add((rt, glow, dark, lamp));
            }
        }

        void Update() => Apply(Time.unscaledTime);

        /// <summary>Redaktorda (Update işləmir) bir dəfə yerləşdir.</summary>
        public void Refresh() => Apply(Application.isPlaying ? Time.unscaledTime : 0f);

        void Apply(float t)
        {
            if (_root == null) return;
            var size = _root.rect.size;
            if (size.x < 1f || size.y < 1f) return;
            float screenAspect = size.x / size.y;
            // Ken Burns: 40 s-lik yavaş dövr, yaxınlaşma 1.04..1.10, kiçik sürüşmə
            float k = Mathf.Sin((t + _seed) * (Mathf.PI * 2f / 40f));
            float zoom = 1.07f + 0.03f * k;
            var pan = new Vector2(Mathf.Sin((t + _seed) * 0.11f) * 0.012f, Mathf.Cos((t + _seed) * 0.083f) * 0.008f);
            Paint(_cur, screenAspect, zoom, pan, t, size);
            Paint(_next, screenAspect, zoom, pan, t, size);
            // duman sürünür
            if (_fog1) _fog1.uvRect = new Rect(t * 0.0045f, 0f, 1.6f * screenAspect / 1.78f, 1f);
            if (_fog2) _fog2.uvRect = new Rect(-t * 0.0075f + 0.37f, 0f, 2.6f * screenAspect / 1.78f, 1f);
            // toz
            for (int i = 0; i < _motes.Count; i++)
            {
                var m = _motes[i];
                if (m.rt == null) continue;
                var a = m.rt.anchorMin;
                a += m.v * (Application.isPlaying ? Time.unscaledDeltaTime : 0f);
                a.x += Mathf.Sin(t * 0.7f + m.phase) * 0.0004f;
                if (a.y > 1.02f) a.y = -0.02f;
                if (a.x < -0.02f) a.x = 1.02f;
                m.rt.anchorMin = m.rt.anchorMax = a;
                float al = m.a * (0.6f + 0.4f * Mathf.Sin(t * 1.3f + m.phase)) * Mathf.Clamp01(a.y * 3f);
                m.img.color = new Color(1f, 0.93f, 0.82f, al);
            }
        }

        void Paint(Layer l, float screenAspect, float zoom, Vector2 pan, float t, Vector2 size)
        {
            if (l.Img == null) return;
            l.Img.color = new Color(1, 1, 1, l.Alpha);
            if (l.Tex == null) { foreach (var g in l.Glows) if (g.rt) g.rt.gameObject.SetActive(false); return; }
            // "cover": ekranı tam doldur, artığı kəs
            float texAspect = l.Tex.width / (float)l.Tex.height;
            Vector2 uvSize = texAspect > screenAspect ? new Vector2(screenAspect / texAspect, 1f) : new Vector2(1f, texAspect / screenAspect);
            uvSize /= zoom;
            var center = new Vector2(0.5f, 0.5f) + pan;
            center.x = Mathf.Clamp(center.x, uvSize.x * 0.5f, 1f - uvSize.x * 0.5f);
            center.y = Mathf.Clamp(center.y, uvSize.y * 0.5f, 1f - uvSize.y * 0.5f);
            var uv = new Rect(center - uvSize * 0.5f, uvSize);
            l.Img.uvRect = uv;
            // lampaların halosu: şəkil koordinatından ekrana
            foreach (var g in l.Glows)
            {
                if (g.rt == null) continue;
                float sx = (g.l.x - uv.x) / uv.width, sy = (g.l.y - uv.y) / uv.height;
                bool vis = sx > -0.05f && sx < 1.05f && sy > -0.05f && sy < 1.05f && l.Alpha > 0.01f;
                if (g.rt.gameObject.activeSelf != vis) g.rt.gameObject.SetActive(vis);
                if (!vis) continue;
                g.rt.anchorMin = g.rt.anchorMax = new Vector2(sx, sy);
                float px = Mathf.Max(18f, g.l.r / uv.height * size.y * 2.2f);
                g.rt.sizeDelta = new Vector2(px, px);
                float on = 1f;
                if (g.l.seed > 0f) on = LightFlicker.Pattern(t, g.l.seed);
                float breathe = 0.9f + 0.1f * Mathf.Sin(t * 1.7f + g.l.x * 31f);
                g.glow.color = new Color(1f, 0.74f, 0.44f, 0.26f * on * breathe * l.Alpha);
                g.dark.color = new Color(0f, 0f, 0f, (on < 0.5f ? 0.5f : 0f) * l.Alpha);
                g.dark.rectTransform.localScale = Vector3.one * 1.7f;
            }
        }

        /// <summary>Kəsintisiz təkrarlanan duman teksturası (dövri dəyər-küy, 3 oktava).</summary>
        static Texture2D FogTex
        {
            get
            {
                if (_fogTex != null) return _fogTex;
                const int W = 256, H = 128;
                _fogTex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "MenuFog" };
                var rnd = new System.Random(7);
                float[][] lat = new float[3][];
                int[] per = { 4, 8, 16 };
                for (int o = 0; o < 3; o++) { lat[o] = new float[per[o] * (per[o] / 2)]; for (int i = 0; i < lat[o].Length; i++) lat[o][i] = (float)rnd.NextDouble(); }
                var px = new Color32[W * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float v = 0f, amp = 0.55f, sum = 0f;
                        for (int o = 0; o < 3; o++)
                        {
                            int gx = per[o], gy = per[o] / 2;
                            float fx = x / (float)W * gx, fy = y / (float)H * gy;
                            int x0 = (int)fx, y0 = (int)fy;
                            float tx = Smooth(fx - x0), ty = Smooth(fy - y0);
                            float a = lat[o][(y0 % gy) * gx + x0 % gx], b = lat[o][(y0 % gy) * gx + (x0 + 1) % gx];
                            float c = lat[o][((y0 + 1) % gy) * gx + x0 % gx], d = lat[o][((y0 + 1) % gy) * gx + (x0 + 1) % gx];
                            v += amp * Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
                            sum += amp; amp *= 0.5f;
                        }
                        v /= sum;
                        float al = Mathf.Clamp01((v - 0.38f) * 2.2f);
                        // aşağı hissə daha sıx, yuxarı kənar tam şəffaf (xətt görünməsin)
                        al *= 1f - Smooth(y / (float)H);
                        px[y * W + x] = new Color32(255, 255, 255, (byte)(al * 255));
                    }
                _fogTex.SetPixels32(px); _fogTex.Apply(false, true);
                return _fogTex;
            }
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}
