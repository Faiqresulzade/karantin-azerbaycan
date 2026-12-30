// Karantin Azərbaycan - göy və xüsusi raundların havası: uzaq şimşək və gurultu, projektorlu patrul helikopteri, "işıqlar söndü" və
// "qatı duman" raundları (GameStateManager.Mood serverdən gəlir). Ay, duman, göy və ekspozisiya yalnız buradan dəyişdirilir ki, biri o birini pozmasın.
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BakuQuarantine.World
{
    /// <summary>Raundun havası (server seçir).</summary>
    public enum RoundMood : byte { None, Dark, Fog }

    public class SkyFx : MonoBehaviour
    {
        /// <summary>0..1: şimşəkdən sonra bir neçə saniyə külək güclənir.</summary>
        public static float Storm { get; private set; }
        /// <summary>Küçə lampalarının gücü (LightBudget oxuyur): işıqlar sönən raundda 0.</summary>
        public static float Power { get; private set; } = 1f;
        /// <summary>Yoxlama və kadr çəkən üçün: növbəti şimşəyi / helikopteri indi başlat, raund havasını məcburi ver.</summary>
        public static RoundMood? Force;
        public static SkyFx Instance { get; private set; }

        Light _moon; float _moon0, _fog0, _sky0, _post0; Color _fogCol; Material _sky; ColorAdjustments _ca;
        float _flash, _boltAt, _dark, _thick; readonly List<float> _hits = new List<float>(); readonly List<(float at, float vol, int clip)> _rumble = new List<(float, float, int)>();
        RoundMood _mood; bool _started; Material _haze; Transform _dome; float _powerWas = 1f; readonly List<Renderer> _halos = new List<Renderer>(); readonly List<(Material m, Color e)> _bulbs = new List<(Material, Color)>(); MaterialPropertyBlock _mpb;
        static readonly HashSet<string> Electric = new HashSet<string> { "M_TownBulb", "M_TownAmber", "M_TownFluo", "M_TownNeon", "M_TownGreenLit", "M_TownGlassLit", "M_TownSign" };
        /// <summary>Kadr çəkən üçün: parıltını sabit saxla (-1 = adi).</summary>
        public static float HoldFlash = -1f; AudioSource _air; RainFx _rain;

        void Start()
        {
            Instance = this; Power = 1f; Storm = 0f; _moon = RenderSettings.sun; _moon0 = _moon != null ? _moon.intensity : 0f; _fog0 = RenderSettings.fogDensity; _fogCol = RenderSettings.fogColor;
            if (RenderSettings.skybox != null) { _sky = new Material(RenderSettings.skybox); RenderSettings.skybox = _sky; _sky0 = _sky.HasProperty("_Exposure") ? _sky.GetFloat("_Exposure") : 1f; }
            foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None)) if (v.isGlobal && v.sharedProfile != null && v.profile.TryGet(out ColorAdjustments c)) { _ca = c; _post0 = c.postExposure.value; }
            var atmo = GameObject.Find("/Atmosphere"); _mpb = new MaterialPropertyBlock();
            if (atmo != null) foreach (var r in atmo.GetComponentsInChildren<MeshRenderer>(true)) if (r.sharedMaterial != null && r.sharedMaterial.HasProperty("_Intensity") && (r.name.StartsWith("Glow_") || r.name.StartsWith("Cone_"))) { _halos.Add(r); }
            var seen = new HashSet<Material>(); foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) foreach (var m in r.sharedMaterials) if (m != null && seen.Add(m) && Electric.Contains(m.name.Replace(" (Instance)", "")) && m.HasProperty("_EmissionColor")) _bulbs.Add((m, m.GetColor("_EmissionColor")));
            _dome = BuildDome(); _rain = FindFirstObjectByType<RainFx>(); _boltAt = Time.time + Random.Range(18f, 40f); _heliAt = Time.time + Random.Range(70f, 130f);
            _air = gameObject.AddComponent<AudioSource>(); _air.spatialBlend = 0f; _air.playOnAwake = false; _started = true;
        }

        void OnDestroy() { if (Instance == this) { Instance = null; Power = 1f; Storm = 0f; Force = null; HoldFlash = -1f; } Lamps(1f); if (_sky != null) Destroy(_sky); if (_haze != null) Destroy(_haze); }

        /// <summary>Uçan patrul helikopteri; yoxdursa null.</summary>
        public Transform Helicopter => _heli != null && _heli.gameObject.activeSelf ? _heli : null;
        public void BoltNow() => _boltAt = 0f;
        public void HeliNow() => _heliAt = 0f;

        void Update()
        {
            if (!_started) return; float t = Time.time, dt = Time.deltaTime; var gs = GameStateManager.Instance;
            var mood = Force ?? (gs != null && gs.IsSpawned ? (RoundMood)gs.Mood.Value : RoundMood.None);
            if (mood != _mood) { if (mood == RoundMood.Dark) Play(ProcAudio.PowerDown(), 0.55f); _mood = mood; }
            _dark = Mathf.MoveTowards(_dark, mood == RoundMood.Dark ? 1f : 0f, dt / (mood == RoundMood.Dark ? 1.1f : 3.5f)); _thick = Mathf.MoveTowards(_thick, mood == RoundMood.Fog ? 1f : 0f, dt / 7f);
            // lampalar sönməzdən əvvəl iki dəfə titrəyir
            Power = _dark <= 0f ? 1f : _dark >= 1f ? 0f : Mathf.Clamp01(1f - _dark) * (Mathf.PerlinNoise(t * 21f, 0.5f) > 0.45f ? 1f : 0.15f);
            if (Mathf.Abs(Power - _powerWas) > 0.02f || Power != _powerWas && (Power == 0f || Power == 1f)) Lamps(Power);
            Lightning(t, dt); Heli(t, dt, gs);
            // hamısı bir yerdə: əsas qiymət * raund havası * şimşək
            bool under = _cam != null && Under(_cam.position); float fl = HoldFlash >= 0f ? HoldFlash : under ? _flash * 0.15f : _flash;
            if (_moon != null) _moon.intensity = _moon0 * Mathf.Lerp(1f, 0.6f, _dark) * Mathf.Lerp(1f, 0.55f, _thick) * (1f + fl * 3.2f);
            RenderSettings.fogDensity = _fog0 * Mathf.Lerp(1f, 2.5f, _thick) * Mathf.Lerp(1f, 1.15f, _dark);
            var fog = Color.Lerp(Color.Lerp(_fogCol, new Color(0.315f, 0.305f, 0.30f), _thick * 0.92f) * Mathf.Lerp(1f, 0.45f, _dark), new Color(0.50f, 0.56f, 0.70f), fl * 0.25f); RenderSettings.fogColor = fog;
            // göy də dumanın içində itsin: kameranı əhatə edən yarımşəffaf kürə
            if (_dome != null) { bool on = _thick > 0.01f && _cam != null; if (_dome.gameObject.activeSelf != on) _dome.gameObject.SetActive(on); if (on) { _dome.position = _cam.position; fog.a = _thick * 0.93f; _haze.SetColor("_BaseColor", fog); } }
            if (_sky != null && _sky.HasProperty("_Exposure")) _sky.SetFloat("_Exposure", _sky0 * Mathf.Lerp(1f, 0.5f, _dark) * (1f + fl * 1.1f));
            if (_ca != null) _ca.postExposure.Override(_post0 - 0.5f * _dark);
        }

        /// <summary>Küçə elektriki (halo, konus, lampa və lit pəncərə materialları): k 0 sönük, 1 adi. İşıq mənbələrini LightBudget söndürür.</summary>
        void Lamps(float k)
        {
            _powerWas = k;
            foreach (var r in _halos) { if (r == null) continue; if (k >= 1f) { r.SetPropertyBlock(null); continue; } _mpb.Clear(); _mpb.SetFloat("_Intensity", r.sharedMaterial.GetFloat("_Intensity") * k); r.SetPropertyBlock(_mpb); }
            foreach (var (m, e) in _bulbs) if (m != null) m.SetColor("_EmissionColor", e * Mathf.Lerp(0.03f, 1f, k));
        }

        Transform BuildDome()
        {
            var src = ArtLibrary.Load<Material>("FX/M_Smoke"); if (src == null) return null; var go = GameObject.CreatePrimitive(PrimitiveType.Sphere); go.name = "HazeDome"; Destroy(go.GetComponent<Collider>()); go.transform.SetParent(transform, false); go.transform.localScale = Vector3.one * 170f;
            _haze = new Material(src) { name = "HazeDome", renderQueue = 2900 }; _haze.SetTexture("_BaseMap", Texture2D.whiteTexture); _haze.SetFloat("_Cull", 0f);
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = _haze; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; go.SetActive(false); return go.transform;
        }

        void Play(AudioClip c, float vol) { if (c != null) _air.PlayOneShot(c, vol * GameSettings.SfxVolume); }
        bool Under(Vector3 p) { if (p.y < -0.8f) return true; if (_rain != null) foreach (var r in _rain.Dry) if (r.Contains(new Vector2(p.x, p.z))) return true; return false; }

        // ================================================================ şimşək
        void Lightning(float t, float dt)
        {
            if (_cam == null) { var c = Camera.main; if (c != null) _cam = c.transform; }
            if (t >= _boltAt)
            {
                _boltAt = t + Random.Range(28f, 75f); float far = Random.value;                     // 0 yaxın, 1 uzaq: uzaqda zəif parıltı, gec gurultu
                int n = Random.Range(2, 5); float at = t; for (int i = 0; i < n; i++) { _hits.Add(at); at += Random.Range(0.05f, 0.19f); }
                _power = Mathf.Lerp(1f, 0.6f, far); Storm = 1f; _rumble.Add((t + Mathf.Lerp(0.7f, 4.2f, far), Mathf.Lerp(0.85f, 0.35f, far), Random.Range(0, 2)));
            }
            _flash = Mathf.MoveTowards(_flash, 0f, dt * (_flash > 0.4f ? 7f : 2.6f)); Storm = Mathf.MoveTowards(Storm, 0f, dt / 9f);
            for (int i = _hits.Count - 1; i >= 0; i--) if (t >= _hits[i]) { _flash = Mathf.Max(_flash, _power * Random.Range(0.75f, 1f)); _hits.RemoveAt(i); }
            for (int i = _rumble.Count - 1; i >= 0; i--)
                if (t >= _rumble[i].at) { var clip = ArtLibrary.RandomSound("World/Thunder"); Play(clip != null ? clip : ProcAudio.Thunder(_rumble[i].clip), _rumble[i].vol * (_cam != null && Under(_cam.position) ? 0.45f : 1f)); _rumble.RemoveAt(i); }
        }
        float _power = 1f; Transform _cam;

        // ================================================================ helikopter
        float _heliAt, _heliS; Transform _heli, _rotor, _tail; Light _spot, _beacon; AudioSource _blades; Transform _beam; Vector3 _a, _b; Vector3 _aim;
        const float HeliSpeed = 17f, HeliSpan = 150f;

        void Heli(float t, float dt, GameStateManager gs)
        {
            if (_heli == null || !_heli.gameObject.activeSelf)
            {
                if (t < _heliAt || _cam == null) return; _heliAt = t + Random.Range(150f, 280f);
                if (gs != null && gs.IsSpawned && gs.State.Value == GameState.Extraction) return;                     // evakuasiya helikopteri ilə qarışmasın
                if (_heli == null && !BuildHeli()) { _heliAt = float.MaxValue; return; }
                float a = Random.value * Mathf.PI * 2f; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); var side = new Vector3(-d.z, 0f, d.x) * Random.Range(-14f, 14f); var mid = new Vector3(_cam.position.x, 0f, _cam.position.z) + side; float h = Random.Range(37f, 43f);
                _a = mid - d * HeliSpan * 0.5f + Vector3.up * h; _b = mid + d * HeliSpan * 0.5f + Vector3.up * h; _heliS = 0f; _aim = mid; _heli.gameObject.SetActive(true); _blades.volume = 0.8f * GameSettings.SfxVolume; _blades.Play();
            }
            _heliS += dt * HeliSpeed; if (_heliS >= HeliSpan) { _heli.gameObject.SetActive(false); return; }
            var p = Vector3.Lerp(_a, _b, _heliS / HeliSpan) + Vector3.up * Mathf.Sin(t * 0.7f) * 0.8f; var f = (_b - _a).normalized;
            _heli.SetPositionAndRotation(p, Quaternion.LookRotation(f) * Quaternion.Euler(7f + Mathf.Sin(t * 0.9f) * 1.5f, 0f, Mathf.Sin(t * 0.6f) * 3f)); _rotor.localRotation = Quaternion.Euler(0f, t * 1500f % 360f, 0f); _tail.localRotation = Quaternion.Euler(t * 2300f % 360f, 0f, 0f);
            // projektor küçəni axtarır: qabaqda, soldan-sağa
            var want = p + f * 9f + Vector3.Cross(Vector3.up, f) * (Mathf.Sin(t * 0.8f) * 15f); want.y = 0f; _aim = Vector3.Lerp(_aim, want, 1f - Mathf.Exp(-dt * 1.6f)); var dir = _aim - _beam.position; _beam.rotation = Quaternion.LookRotation(dir); _beam.localScale = new Vector3(1f, 1f, dir.magnitude);
            _beacon.enabled = Mathf.Repeat(t, 1.1f) < 0.12f; _spot.enabled = PerfTiers.Level >= 2;
        }

        bool BuildHeli()
        {
            GameObject Make(string n, Transform to, Vector3 at) { var s = ArtLibrary.Load<GameObject>("Life/" + n); if (s == null) return null; var g = Instantiate(s, to, false); g.transform.localPosition = at; foreach (var r in g.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off; return g; }
            _heli = new GameObject("PatrolHeli").transform; _heli.SetParent(transform, false); _heli.gameObject.SetActive(false);
            if (Make("Heli", _heli, Vector3.zero) == null) { Destroy(_heli.gameObject); _heli = null; return false; }
            _rotor = new GameObject("Rotor").transform; _rotor.SetParent(_heli, false); _rotor.localPosition = new Vector3(0f, 2.8f, 0.2f); Make("HeliRotor", _rotor, Vector3.zero); _tail = new GameObject("Tail").transform; _tail.SetParent(_heli, false); _tail.localPosition = new Vector3(0.35f, 2.9f, -10.2f); Make("HeliTail", _tail, Vector3.zero);
            // işıq dəstəsi: additiv konus (SoftFx), yerdə parıltı ləkəsi - yalnız orta və yuxarı səviyyədə
            _beam = new GameObject("Beam").transform; _beam.SetParent(_heli, false); _beam.localPosition = new Vector3(0f, -1.7f, 3.6f); var mat = ArtLibrary.Load<Material>("FX/M_FireAdd");
            if (mat != null && PerfTiers.Level >= 1)
            {
                var m = new Material(mat) { name = "HeliBeam" }; m.SetTexture("_BaseMap", Texture2D.whiteTexture); m.SetColor("_BaseColor", new Color(0.62f, 0.72f, 0.9f, 1f));
                var go = new GameObject("Cone"); go.transform.SetParent(_beam, false); go.AddComponent<MeshFilter>().sharedMesh = Cone(); var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off;
            }
            _spot = new GameObject("HeliSpot").AddComponent<Light>(); _spot.transform.SetParent(_beam, false); _spot.type = LightType.Spot; _spot.range = 62f; _spot.spotAngle = 15f; _spot.innerSpotAngle = 8f; _spot.intensity = 900f; _spot.color = new Color(0.82f, 0.9f, 1f); _spot.shadows = LightShadows.None;
            _beacon = new GameObject("HeliBeacon").AddComponent<Light>(); _beacon.transform.SetParent(_heli, false); _beacon.transform.localPosition = new Vector3(0f, -1.6f, -1f); _beacon.type = LightType.Point; _beacon.range = 9f; _beacon.intensity = 12f; _beacon.color = new Color(1f, 0.1f, 0.06f); _beacon.shadows = LightShadows.None;
            _blades = _heli.gameObject.AddComponent<AudioSource>(); var c = ArtLibrary.RandomSound("World/Heli"); _blades.clip = c != null ? c : ProcAudio.Heli(); _blades.loop = true; _blades.spatialBlend = 1f; _blades.rolloffMode = AudioRolloffMode.Linear; _blades.minDistance = 12f; _blades.maxDistance = 105f; _blades.dopplerLevel = 0.4f; _blades.playOnAwake = false;
            return true;
        }

        /// <summary>Vahid uzunluqlu konus (+z): təpədə parlaq, sonda itir; rəng nöqtələrdədir.</summary>
        static Mesh Cone()
        {
            const int n = 22; var v = new List<Vector3>(); var col = new List<Color>(); var uv = new List<Vector2>(); var tri = new List<int>(); float[] z = { 0f, 0.35f, 0.75f, 1f }, al = { 0.16f, 0.075f, 0.03f, 0f };
            // iç-içə 5 qat: ortası parlaq, kənarı zəif - bir qatlı konusun kəskin kənarı havada üçbucaq kimi görünürdü
            float[] sh = { 1f, 0.82f, 0.64f, 0.46f, 0.28f }, sw = { 0.09f, 0.15f, 0.21f, 0.26f, 0.29f };
            for (int s = 0; s < sh.Length; s++)
            {
                int b = v.Count;
                for (int k = 0; k < z.Length; k++) for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2f / n, r = (0.25f + z[k] * 4.6f) * sh[s]; v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z[k])); col.Add(new Color(1f, 1f, 1f, al[k] * sw[s])); uv.Add(new Vector2(0.5f, 0.5f)); }
                for (int k = 0; k + 1 < z.Length; k++) for (int i = 0; i < n; i++) { int q = b + k * (n + 1) + i; tri.AddRange(new[] { q, q + n + 1, q + 1, q + 1, q + n + 1, q + n + 2 }); }
            }
            var m = new Mesh { name = "HeliCone" }; m.SetVertices(v); m.SetColors(col); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateBounds(); return m;
        }
    }
}
