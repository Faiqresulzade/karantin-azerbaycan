// Baku Quarantine - yükləmə ekranı: xəritənin kadrı (canlı fon - MenuBackdrop), xəritənin adı, məsləhət, irəliləmə.
// Menyudan "Oyuna başla" basılanda açılır, xəritə yüklənir, oyunçu kamerası yaranır, şeyderlər isinir (ShaderWarmup) -
// yalnız bundan sonra yumşaq sönür (oyunçu ilk saniyələrdə donma görmür). Səhnələr arasında yaşayır (DontDestroyOnLoad).
// Client-lər: host xəritəni yükləyəndə Netcode səhnə hadisəsi ilə açılır (Watch).
using BakuQuarantine.Core;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace BakuQuarantine.UI
{
    public class LoadingScreen : MonoBehaviour
    {
        static LoadingScreen _inst;
        static NetworkSceneManager _watched;
        public static bool Visible => _inst != null && _inst._visible;

        Canvas _c;
        CanvasGroup _cg;
        MenuBackdrop _bd;
        Text _eyebrow, _map, _sub, _tip, _pct;
        Image _bar;
        float _target, _shown, _since, _loadedAt;
        bool _visible, _sceneLoaded;
        AsyncOperation _op;
        string _scene;
        int _fadeTw;

        static LoadingScreen Ensure()
        {
            if (_inst != null) return _inst;
            var go = new GameObject("LoadingScreen");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            _inst = go.AddComponent<LoadingScreen>();
            _inst.Build(null);
            return _inst;
        }

        /// <summary>Redaktor kadrı üçün (CI): kameraya çəkilən nüsxə.</summary>
        public static GameObject BuildPreview(Camera cam, MapDef map, float progress)
        {
            var go = new GameObject("LoadingPreview");
            var ls = go.AddComponent<LoadingScreen>();
            ls.Build(cam);
            ls.Fill(map, 3);
            ls._shown = ls._target = progress;
            ls.Paint();
            ls._cg.alpha = 1f;
            ls._c.enabled = true;
            Canvas.ForceUpdateCanvases();
            ls._bd.Refresh();
            return ls._c.gameObject;
        }

        void Build(Camera cam)
        {
            _c = UiKit.Canvas("LoadingCanvas", 30000);
            _c.GetComponent<CanvasScaler>().matchWidthOrHeight = 1f;
            if (cam != null) { _c.renderMode = RenderMode.ScreenSpaceCamera; _c.worldCamera = cam; _c.planeDistance = 1f; }
            if (Application.isPlaying) DontDestroyOnLoad(_c.gameObject);
            var root = (RectTransform)_c.transform;
            _cg = _c.gameObject.AddComponent<CanvasGroup>();
            UiKit.Image(UiKit.Stretch(root, "Blocker"), Color.black, null, true);
            _bd = MenuBackdrop.Create(root);
            var safe = UiKit.Stretch(root, "Safe");
            if (cam == null) safe.gameObject.AddComponent<SafeAreaFit>();

            // aşağı sol: eyebrow, xəritə adı, alt yazı
            _eyebrow = MenuKit.Eyebrow(safe, "Eyebrow", new Vector2(0, 0), new Vector2(110, 372), 900, Loc.Get("loading"));
            MenuKit.Tri(safe, new Vector2(0, 0), new Vector2(110, 352));
            _map = UiKit.Label(safe, "Map", new Vector2(0, 0), new Vector2(110, 210), new Vector2(1500, 130), "", 120, UiKit.Paper, TextAnchor.LowerLeft, false, UiKit.Display);
            _sub = UiKit.Label(safe, "Sub", new Vector2(0, 0), new Vector2(110, 160), new Vector2(1300, 40), "", 30, new Color(1, 1, 1, 0.86f), TextAnchor.UpperLeft);
            // sağda məsləhət kartı
            var card = MenuKit.Card(safe, "Tip", new Vector2(1, 0), new Vector2(-90, 150), new Vector2(700, 210));
            MenuKit.Eyebrow(card, "E", new Vector2(0, 1), new Vector2(32, -26), 600, Loc.Get("m_tip"), 20);
            _tip = UiKit.Label(card, "T", new Vector2(0, 1), new Vector2(32, -66), new Vector2(636, 130), "", 27, UiKit.Paper, TextAnchor.UpperLeft);
            _tip.horizontalOverflow = HorizontalWrapMode.Wrap;
            // irəliləmə: nazik mis xətt + faiz
            var track = UiKit.Rect(safe, "Track", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 86), new Vector2(-220, 4));
            UiKit.Image(track, new Color(1, 1, 1, 0.14f));
            var fill = UiKit.Stretch(track, "Fill");
            _bar = UiKit.Image(fill, UiKit.Brass, UiKit.Square);
            _bar.type = Image.Type.Filled; _bar.fillMethod = Image.FillMethod.Horizontal; _bar.fillAmount = 0f;
            _pct = UiKit.Label(safe, "Pct", new Vector2(1, 0), new Vector2(-110, 100), new Vector2(200, 36), "0%", 24, UiKit.Brass, TextAnchor.LowerRight, false, UiKit.Mono);
            _c.enabled = false;
        }

        void Fill(MapDef map, int tip)
        {
            _map.text = UiKit.Up(map.Name);
            _sub.text = map.Sub;
            _tip.text = Loc.Get("tip_" + tip);
            _bd.Show(map.Key + "_load", true);
        }

        // ================================================================ API
        public static void Show(MapDef map) => Show(map, null);

        /// <param name="title">yükləmə əvəzinə başqa yazı (məs. host dəyişir)</param>
        public static void Show(MapDef map, string title)
        {
            var l = Ensure();
            l._eyebrow.text = MenuKit.Spaced(UiKit.Up(title ?? Loc.Get("loading")));
            l.Fill(map, Random.Range(0, Loc.Tips));
            l._scene = map.Scene;
            l._visible = true; l._sceneLoaded = false; l._op = null;
            l._target = 0.05f; l._shown = 0f; l._since = Time.unscaledTime; l._loadedAt = 0f;
            l._c.enabled = true;
            UiTween.Kill(l._fadeTw);
            l._cg.alpha = 0f;
            l._fadeTw = UiTween.Run(l, 0.25f, p => { if (l._cg) l._cg.alpha = p; });
            l.Paint();
        }

        public static void SetProgress(float p)
        {
            if (_inst == null || !_inst._visible) return;
            _inst._target = Mathf.Max(_inst._target, Mathf.Clamp01(p));
        }

        public static void Hide()
        {
            var l = _inst;
            if (l == null || !l._visible) return;
            l._visible = false; l._target = 1f;
            UiTween.Kill(l._fadeTw);
            l._fadeTw = UiTween.Run(l, 0.45f, p => { if (l._cg) l._cg.alpha = 1f - p; }, () => { if (l._c && !l._visible) l._c.enabled = false; }, 0.15f);
        }

        public static void HideImmediate()
        {
            if (_inst == null) return;
            _inst._visible = false;
            UiTween.Kill(_inst._fadeTw);
            if (_inst._c) _inst._c.enabled = false;
        }

        /// <summary>Netcode səhnə hadisələrinə qoşulur (hər yeni sessiyada bir dəfə).</summary>
        public static void Watch()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.SceneManager == null) return;
            if (_watched == nm.SceneManager) return;
            _watched = nm.SceneManager;
            nm.SceneManager.OnSceneEvent += OnSceneEvent;
        }

        static void OnSceneEvent(SceneEvent e)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || e.ClientId != nm.LocalClientId) return;
            switch (e.SceneEventType)
            {
                case SceneEventType.Load:
                    var map = Maps.ByScene(e.SceneName);
                    if (map.Scene != e.SceneName) return;                       // menyu və s.
                    if (!Visible) Show(map);
                    _inst._op = e.AsyncOperation;
                    break;
                case SceneEventType.LoadComplete:
                    if (_inst != null && _inst._visible) { _inst._sceneLoaded = true; _inst._loadedAt = Time.unscaledTime; SetProgress(0.8f); }
                    break;
            }
        }

        void Update()
        {
            if (!_visible && _cg != null && _cg.alpha <= 0.001f) return;
            if (_visible)
            {
                if (_op != null && !_sceneLoaded) SetProgress(0.08f + 0.72f * Mathf.Clamp01(_op.progress / 0.9f));
                // ehtiyat: xəritə açılıb, amma isinmə (ShaderWarmup) heç başlamadısa - 20 s sonra açılsın
                if (_sceneLoaded && Time.unscaledTime - _loadedAt > 20f) Hide();
                // xəritə hələ yüklənirsə (çox zəif telefon), menyu geri açılmasın; 5 dəqiqə son hədddir
                bool loading = _op != null && !_op.isDone;
                if (Time.unscaledTime - _since > (loading ? 300f : 90f)) Hide();
            }
            Paint();
        }

        void Paint()
        {
            _shown = Mathf.MoveTowards(_shown, _target, (Application.isPlaying ? Time.unscaledDeltaTime : 1f) * 0.9f);
            if (_bar) _bar.fillAmount = _shown;
            if (_pct) _pct.text = Mathf.RoundToInt(_shown * 100f) + "%";
        }
    }
}
