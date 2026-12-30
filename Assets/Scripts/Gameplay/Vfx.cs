// Baku Quarantine - import olunan hissəcik effektləri (Resources/FX/<ad>, Asset Store: Vefects URP). Prefab yoxdursa null - çağıran öz
// sadə effektinə qayıdır. "Loop" prefablar bir dəfə oynayır, vaxtı bitəndə hovuza qayıdır (skriptli/animasiyalı prefab silinir).
// Tezlik limiti mobil üçün (eyni ad, qısa interval).
using System.Collections.Generic;
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.Gameplay
{
    public static class Vfx
    {
        static readonly Dictionary<string, float> _next = new Dictionary<string, float>();

        /// <summary>Test/diaqnostika: hər Spawn/Attach-da çağırılır (açar, obyekt).</summary>
        public static System.Action<string, GameObject> SpawnHook;

        public static bool Has(string key) => ArtLibrary.Load<GameObject>("FX/" + key) != null;

        /// <param name="minInterval">eyni effekt üçün minimum fasilə (s); 0 = limitsiz</param>
        public static GameObject Spawn(string key, Vector3 pos, Quaternion rot, float life = 3f, float scale = 1f, float minInterval = 0f)
        {
            if (minInterval > 0f)
            {
                if (_next.TryGetValue(key, out var t) && Time.time < t) return null;
                _next[key] = Time.time + minInterval;
            }
            var p = ArtLibrary.Load<GameObject>("FX/" + key);
            if (p == null) return null;
            bool pool = Application.isPlaying && CanPool(p);
            Pooled e = null;
            if (pool && _free.TryGetValue(key, out var st))
                while (e == null && st.Count > 0) { e = st.Pop(); if (e.go == null) e = null; }      // səhnə ilə silinənlər ötürülür
            GameObject go;
            if (e == null)
            {
                go = Object.Instantiate(p, pos, rot);
                var baseScale = go.transform.localScale;
                if (!Mathf.Approximately(scale, 1f)) go.transform.localScale *= scale;
                foreach (var ps in go.GetComponentsInChildren<ParticleSystem>())
                {
                    var m = ps.main; m.loop = false; m.stopAction = ParticleSystemStopAction.None;
                }
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                SafeMaterials(go);
                if (pool) e = new Pooled { go = go, key = key, scale = baseScale, ps = go.GetComponentsInChildren<ParticleSystem>(true), trails = go.GetComponentsInChildren<TrailRenderer>(true) };
            }
            else
            {
                go = e.go;
                go.transform.SetPositionAndRotation(pos, rot); go.transform.localScale = e.scale * scale;
                go.SetActive(true);                                       // playOnAwake sistemlər özü yenidən başlayır
                Restart(e.ps, e.trails);
            }
            SpawnHook?.Invoke(key, go);
            if (pool)
            {
                e.until = Time.time + life; _live.Add(e);
                if (_ticker == null) { _ticker = new GameObject("VfxPool").AddComponent<Ticker>(); Object.DontDestroyOnLoad(_ticker.gameObject); }
            }
            else Object.Destroy(go, life);
            return go;
        }

        // ---- hovuz: hər açar üçün boş nüsxələr; vaxtı bir ticker sayır
        const int KeepFree = 12;
        sealed class Pooled { public GameObject go; public string key; public Vector3 scale; public ParticleSystem[] ps; public TrailRenderer[] trails; public float until; }
        static readonly Dictionary<string, Stack<Pooled>> _free = new Dictionary<string, Stack<Pooled>>();
        static readonly List<Pooled> _live = new List<Pooled>();
        static readonly Dictionary<GameObject, bool> _canPool = new Dictionary<GameObject, bool>();
        static Ticker _ticker;

        sealed class Ticker : MonoBehaviour
        {
            void Update()
            {
                for (int i = _live.Count - 1; i >= 0; i--)
                {
                    var e = _live[i];
                    if (e.go != null && Time.time < e.until) continue;
                    _live.RemoveAt(i);
                    if (e.go == null) continue;
                    if (!_free.TryGetValue(e.key, out var st)) _free[e.key] = st = new Stack<Pooled>();
                    if (st.Count >= KeepFree) { Destroy(e.go); continue; }
                    Silence(e.ps);
                    e.go.SetActive(false); st.Push(e);
                }
            }
        }

        /// <summary>Prefab təkrar işlənə bilərmi: öz skripti və ya animasiyası varsa vəziyyəti bərpa etmək olmur, yox.</summary>
        internal static bool CanPool(GameObject prefab)
        {
            if (_canPool.TryGetValue(prefab, out var ok)) return ok;
            ok = prefab.GetComponentInChildren<Animator>(true) == null && prefab.GetComponentInChildren<Animation>(true) == null;
            foreach (var mb in prefab.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null && mb.GetType().Name != "UniversalAdditionalLightData") ok = false;      // URP işığın yanına özü qoyur
            return _canPool[prefab] = ok;
        }

        internal static void Silence(ParticleSystem[] all)
        {
            foreach (var ps in all) if (ps != null) ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        internal static void Restart(ParticleSystem[] all, TrailRenderer[] trails)
        {
            foreach (var t in trails) if (t != null) t.Clear();
            if (all.Length > 0 && all[0] != null && all[0].main.playOnAwake && !all[0].isPlaying) all[0].Play(true);
        }

        // ---- cihaz shader-i dəstəkləmirsə (bənövşəyi kvadrat) sadə URP partikl materialına keç
        static readonly Dictionary<Material, Material> _fallback = new Dictionary<Material, Material>();
        static readonly HashSet<string> _warned = new HashSet<string>();
        static void SafeMaterials(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || m.shader == null) continue;
                    // ekran təhrifi (_CameraOpaqueTexture) mobil URP-də söndürülüb - belə shaderlər boz/bənövşəyi çıxır
                    bool needsOpaque = m.shader.name.Contains("Distortion") || m.shader.name.Contains("Heat_Haze");
                    if (needsOpaque) { mats[i] = null; changed = true; r.enabled = false; continue; }
                    var safe = SafeReplacement(m);
                    if (safe != null) { mats[i] = safe; changed = true; continue; }
                    if (m.shader.isSupported && m.shader.name != "Hidden/InternalErrorShader") continue;
                    if (!_fallback.TryGetValue(m, out var fb))
                    {
                        var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                        if (sh == null) continue;
                        fb = new Material(sh) { name = m.name + "_fallback" };
                        Texture tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                        if (tex != null) fb.SetTexture("_BaseMap", tex);
                        var col = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                        fb.SetColor("_BaseColor", col);
                        // şəffaf, əlavə qarışdırma (parıltı effektləri)
                        fb.SetFloat("_Surface", 1f); fb.SetFloat("_Blend", 2f);
                        fb.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); fb.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                        fb.SetInt("_ZWrite", 0); fb.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        fb.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                        _fallback[m] = fb;
                        if (_warned.Add(m.shader.name)) Debug.LogWarning($"[BQ] VFX shader dəstəklənmir, sadə materiala keçildi: {m.shader.name} ({m.name})");
                    }
                    mats[i] = fb; changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        // ---- Vefects Flipbook/Erosion şeyderləri GL cihazlarında (Android build yalnız GLES3) tərtib olunmur və
        //      "FallbackError" (bənövşəyi) ilə çəkilir: eyni xüsusiyyət adlı sadə əvəzlərə keçirik.
        static readonly Dictionary<Material, Material> _safe = new Dictionary<Material, Material>();
        static Material SafeReplacement(Material m)
        {
            string n = m.shader.name;
            bool combat = n.Contains("Combat_Flipbook"), blood = n.Contains("Free_Blood"), flip = combat || blood || n.Contains("Flipbook_URP"), ero = n.Contains("Particles_Erosion");
            if (!flip && !ero) return null;
            var api = SystemInfo.graphicsDeviceType;
            bool gl = api == UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 || api == UnityEngine.Rendering.GraphicsDeviceType.OpenGLCore;
            if (!gl && HasUrpPass(m.shader)) return null;
            if (_safe.TryGetValue(m, out var s)) return s;
            var sh = Shader.Find(ero ? "BakuQuarantine/VfxSafeErosion" : "BakuQuarantine/VfxSafeFlipbook");
            if (sh == null) { _safe[m] = null; return null; }
            s = new Material(sh) { name = m.name + "_safe", renderQueue = m.renderQueue };
            s.CopyPropertiesFromMaterial(m);
            if (flip) s.SetFloat("_Mode", blood ? 2f : combat ? 1f : 0f);
            _safe[m] = s;
            return s;
        }

        static bool HasUrpPass(Shader sh)
        {
            var tag = new UnityEngine.Rendering.ShaderTagId("LightMode");
            for (int i = 0; i < sh.passCount; i++)
            {
                var v = sh.FindPassTagValue(i, tag).name;
                if (v == "UniversalForward" || v == "UniversalForwardOnly" || v == "SRPDefaultUnlit") return true;
            }
            return false;
        }

        /// <summary>Effekti zəiflədir: hissəciklərin şəffaflığı k dəfə azalır.</summary>
        public static GameObject Dim(GameObject go, float k)
        {
            if (go == null || k >= 1f) return go;
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>())
            {
                var m = ps.main; var c = m.startColor;
                Color F(Color x) { x.a *= k; return x; }
                if (c.mode == ParticleSystemGradientMode.TwoColors) m.startColor = new ParticleSystem.MinMaxGradient(F(c.colorMin), F(c.colorMax));
                else if (c.mode == ParticleSystemGradientMode.Color) m.startColor = F(c.color);
                else { var e = ps.emission; e.rateOverTimeMultiplier *= k; }
            }
            return go;
        }

        /// <summary>Davamlı (dövrlü) effekt obyektə bağlanır: bonus parıltısı, sandıq. Səs mənbələri susdurulur.</summary>
        public static GameObject Attach(string key, Transform parent, Vector3 localPos, float scale = 1f)
        {
            var p = ArtLibrary.Load<GameObject>("FX/" + key);
            if (p == null || parent == null) return null;
            var go = Object.Instantiate(p, parent, false);
            go.transform.localPosition = localPos;
            if (!Mathf.Approximately(scale, 1f)) go.transform.localScale *= scale;
            foreach (var a in go.GetComponentsInChildren<AudioSource>()) a.enabled = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            SafeMaterials(go);
            SpawnHook?.Invoke(key, go);
            return go;
        }
    }
}
