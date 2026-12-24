// Karantin Azərbaycan - küçə canlıdır: ipdə yellənən paltar və lampalar, sınan küp / yeşik / şüşə, köhnə radio, maşın siqnalı,
// qarğalar, siçovullar və uçan qəzetlər (StreetLife.Critters.cs). Yerlər: tools/blender/town/life_place.py -> Resources/Life/<xəritə>.json,
// modellər: Resources/Life/<ad>.prefab (GameSetup.Life.cs). Heç biri zombilərin yolunu və oyunçunun hərəkətini kəsmir: kolliziya yoxdur,
// güllə siyahıdakı qutularla yoxlanır (Bullet). Sınanlar və siqnal şəbəkədədir (WorldState.Props.cs), qalanı hər telefonda özü işləyir.
using System;
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace BakuQuarantine.World
{
    [Serializable]
    public class LifeData
    {
        [Serializable] public class Item { public string kind; public float t; }
        [Serializable] public class Line { public string kind; public float ax, ay, az, bx, by, bz; public Item[] items; public Vector3 A => new Vector3(ax, ay, az); public Vector3 B => new Vector3(bx, by, bz); }
        [Serializable] public class Spot { public string kind; public float x, y, z, yaw, drop, sx, sy, sz; public Vector3 P => new Vector3(x, y, z); }
        [Serializable] public class Path { public Vector3[] pts; }
        public Line[] lines = new Line[0]; public Spot[] lamps = new Spot[0], perch = new Spot[0], peck = new Spot[0], props = new Spot[0], radios = new Spot[0], cars = new Spot[0]; public Path[] rats = new Path[0];
    }

    public partial class StreetLife : MonoBehaviour
    {
        public static StreetLife Instance { get; private set; }
        /// <summary>Küləyin hazırkı gücü (0..1,3) və istiqaməti: paltar, lampa, qəzet və qığılcımlar bundan yellənir.</summary>
        public static float Gust { get; private set; }
        public static readonly Vector3 WindDir = new Vector3(0.92f, 0f, 0.39f);
        static readonly int WindId = Shader.PropertyToID("_BQWind");

        class Prop { public string Kind; public Vector3 Pos; public Bounds Box; public GameObject Go; public bool Broken; }
        class Pendulum { public Transform T; public Quaternion Rest; public float Phase, Amp, Kick; }
        class Piece { public Transform T; public Vector3 V, Spin; public float Floor, Die; public bool Rest; }

        LifeData _data = new LifeData();
        readonly List<Prop> _props = new List<Prop>(); readonly List<Pendulum> _swings = new List<Pendulum>(); readonly List<Piece> _pieces = new List<Piece>();
        readonly List<AudioSource> _radio = new List<AudioSource>(); readonly List<float> _radioAt = new List<float>();
        AudioSource _alarm; Light _alarmLight; int _alarmCar = -1;
        float _phase, _syncAt, _spawnedAt; Transform _cam; int _breaks;

        public int PropCount => _props.Count;
        public int CarCount => _data.cars.Length;
        public Vector3 PropPos(int i) => _props[i].Pos;
        public bool PropBroken(int i) => i >= 0 && i < _props.Count && _props[i].Broken;
        public Vector3 CarPos(int i) => _data.cars[i].P;
        public string PropKind(int i) => _props[i].Kind;
        /// <summary>Əşyanın açıq tərəfi (kadr çəkən və test üçün): ən uzaq divara baxan üfüqi istiqamət.</summary>
        public Vector3 PropFront(int i)
        {
            var o = _props[i].Box.center + Vector3.up * 0.5f; var best = Vector3.forward; float far = 0f;
            for (int k = 0; k < 12; k++) { var d = Quaternion.Euler(0f, k * 30f, 0f) * Vector3.forward; float r = Physics.Raycast(o, d, out var h, 6f, Layers.EnvMask, QueryTriggerInteraction.Ignore) ? h.distance : 6f; if (r > far + 0.05f) { far = r; best = d; } }
            return best;
        }
        public int LineCount => _data.lines.Length;
        public (Vector3 a, Vector3 b) Line(int i) => (_data.lines[i].A, _data.lines[i].B);

        void Awake()
        {
            Instance = this; _spawnedAt = Time.time;
            string key = Maps.ByScene(gameObject.scene.name).Key; var txt = Resources.Load<TextAsset>("Life/" + key);
            if (txt == null) { Debug.Log("[BQ] StreetLife: Resources/Life/" + key + " yoxdur"); enabled = false; return; }
            _data = JsonUtility.FromJson<LifeData>(txt.text) ?? new LifeData();
            foreach (var l in _data.lines) BuildLine(l);
            foreach (var l in _data.lamps) { if (l.drop > 0.04f) Rope(new[] { l.P, l.P + Vector3.down * l.drop }); HangLamp(l.P + Vector3.down * l.drop, 0.6f); }
            foreach (var p in _data.props) AddProp(p.kind, p.P, p.yaw);
            foreach (var r in _data.radios) AddRadio(r);
            BuildCritters();
            GameEvents.OnExplosion += OnBlast;
        }

        void OnDestroy() { GameEvents.OnExplosion -= OnBlast; if (Instance == this) Instance = null; }

        // ================================================================ qurulma
        GameObject Spawn(string name, Vector3 pos, Quaternion rot, float scale = 1f)
        {
            var src = ArtLibrary.Load<GameObject>("Life/" + name); if (src == null) return null;
            var go = Instantiate(src, pos, rot, transform); go.name = name; if (scale != 1f) go.transform.localScale = Vector3.one * scale;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layers.Decor;
            return go;
        }

        static Material _rope;
        void Rope(Vector3[] pts)
        {
            if (_rope == null) { var b = ArtLibrary.Load<Material>("FX/M_Base"); if (b == null) return; _rope = new Material(b) { name = "LifeRope" }; _rope.SetColor("_BaseColor", new Color(0.05f, 0.045f, 0.04f)); }
            var go = new GameObject("Rope"); go.transform.SetParent(transform, false); go.layer = Layers.Decor; var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = _rope; lr.useWorldSpace = true; lr.widthMultiplier = 0.016f; lr.positionCount = pts.Length; lr.SetPositions(pts); lr.shadowCastingMode = ShadowCastingMode.Off; lr.receiveShadows = false; lr.numCapVertices = 0;
        }

        void BuildLine(LifeData.Line l)
        {
            Vector3 a = l.A, b = l.B, d = b - a; const float sag = 0.22f; Vector3 At(float t) => Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t));
            var pts = new Vector3[13]; for (int i = 0; i < pts.Length; i++) pts[i] = At(i / 12f); Rope(pts);
            float yaw = -Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg;
            if (l.kind == "lamp") HangLamp(At(0.5f), 1f);
            if (l.items != null) foreach (var it in l.items)
            {
                var go = Spawn("Cloth" + it.kind, At(it.t), Quaternion.Euler(0f, yaw + (Random.value < 0.5f ? 180f : 0f), 0f)); if (go == null) continue;
                var pal = it.kind == "Shirt" ? ShirtColors : it.kind == "Sheet" ? SheetColors : it.kind == "Trousers" ? TrouserColors : null; if (pal == null) continue;
                var mpb = new MaterialPropertyBlock(); mpb.SetColor("_BaseColor", pal[_dye++ % pal.Length]); foreach (var r in go.GetComponentsInChildren<Renderer>()) if (r.sharedMaterial != null && r.sharedMaterial.HasProperty("_Sway")) r.SetPropertyBlock(mpb);
            }
        }

        // solğun, yuyulmuş rənglər
        int _dye; static readonly Color[] ShirtColors = { new Color(0.40f, 0.17f, 0.14f), new Color(0.47f, 0.46f, 0.42f), new Color(0.19f, 0.25f, 0.33f), new Color(0.27f, 0.30f, 0.20f), new Color(0.45f, 0.35f, 0.19f) },
                                  SheetColors = { new Color(0.50f, 0.48f, 0.43f), new Color(0.36f, 0.41f, 0.46f), new Color(0.47f, 0.43f, 0.34f) }, TrouserColors = { new Color(0.17f, 0.21f, 0.29f), new Color(0.24f, 0.21f, 0.17f), new Color(0.14f, 0.15f, 0.15f) };

        void HangLamp(Vector3 p, float amp)
        {
            var go = Spawn("Lamp", p, Quaternion.identity); if (go == null) return;
            var l = new GameObject("LampLight_Swing" + _swings.Count).AddComponent<Light>(); l.transform.SetParent(go.transform, false); l.transform.localPosition = new Vector3(0f, -0.66f, 0f);      // LightBudget adına görə idarə edir
            l.type = LightType.Point; l.color = new Color(1f, 0.72f, 0.42f); l.intensity = 3.2f; l.range = 9f; l.shadows = LightShadows.None;
            _swings.Add(new Pendulum { T = go.transform, Rest = go.transform.rotation, Phase = Random.value * 6f, Amp = amp });
        }

        void AddProp(string kind, Vector3 pos, float yaw)
        {
            if (_props.Count >= 32) return;                                  // WorldState.BrokenProps 32 bitdir
            var go = Spawn(kind, pos, Quaternion.Euler(0f, yaw, 0f)); var box = new Bounds(pos + Vector3.up * 0.25f, Vector3.one * 0.5f);
            if (go != null) { var rs = go.GetComponentsInChildren<Renderer>(); if (rs.Length > 0) { box = rs[0].bounds; foreach (var r in rs) box.Encapsulate(r.bounds); } }
            _props.Add(new Prop { Kind = kind, Pos = pos, Go = go, Box = box });
        }

        void AddRadio(LifeData.Spot r)
        {
            Spawn("Stool", r.P, Quaternion.Euler(0f, r.yaw, 0f)); int n = _props.Count; AddProp("Radio", r.P + Vector3.up * 0.46f, r.yaw); if (_props.Count == n) return;
            var a = new GameObject("RadioAudio").AddComponent<AudioSource>(); a.transform.SetParent(transform, false); a.transform.position = r.P + Vector3.up * 0.7f;
            var clip = ArtLibrary.RandomSound("World/RadioStatic"); a.clip = clip != null ? clip : ProcAudio.RadioStatic(); a.loop = true; a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 1f; a.maxDistance = 13f; a.dopplerLevel = 0f;
            a.volume = 0.3f * GameSettings.SfxVolume; a.Play(); _radio.Add(a); _radioAt.Add(Time.time + Random.Range(12f, 25f)); _props[n].Pos = a.transform.position;
        }

        // ================================================================ sınma
        /// <summary>Güllənin yolu (yerli oyunçu): qutuya dəyən əşya sınır, güllə keçib gedir.</summary>
        public static void Bullet(Vector3 from, Vector3 dir, float max)
        {
            var s = Instance; if (s == null) return; var ray = new UnityEngine.Ray(from, dir);
            for (int i = 0; i < s._props.Count; i++) if (!s._props[i].Broken && s._props[i].Box.IntersectRay(ray, out float d) && d < max) s.Hit(i, dir);
        }

        /// <summary>Bıçaq boşa getdi: qarşıdakı küp və ya yeşik sınır.</summary>
        public static void Swing(Vector3 from, Vector3 dir)
        {
            var s = Instance; if (s == null) return;
            for (int i = 0; i < s._props.Count; i++) { var to = s._props[i].Box.center - from; if (!s._props[i].Broken && to.magnitude < 2.2f && Vector3.Angle(dir, to) < 45f) { s.Hit(i, dir); return; } }
        }

        /// <summary>Güllə bura dəydi: maşındırsa siqnalı işə düşə bilər.</summary>
        public static void Impact(Vector3 p)
        {
            var s = Instance; var ws = WorldState.Instance; if (s == null || ws == null || !ws.IsSpawned) return;
            for (int i = 0; i < s._data.cars.Length; i++) if (s.CarBox(i, 0.25f).Contains(p)) { ws.HitCar(i, false); return; }
        }

        Bounds CarBox(int i, float grow) { var c = _data.cars[i]; return new Bounds(c.P, new Vector3(c.sx, c.sy, c.sz) + Vector3.one * grow); }

        void OnBlast(Vector3 p, float r)
        {
            Noise(p, 38f);
            for (int i = 0; i < _props.Count; i++) if (!_props[i].Broken && (_props[i].Box.center - p).sqrMagnitude < r * r) Hit(i, (_props[i].Box.center - p).normalized);
            var ws = WorldState.Instance; if (ws != null && ws.IsServer) for (int i = 0; i < _data.cars.Length; i++) if (CarBox(i, 5f).Contains(p)) ws.HitCar(i, true);
        }

        void Hit(int i, Vector3 dir)
        {
            Break(i, dir, true); var ws = WorldState.Instance; if (ws != null && ws.IsSpawned) ws.BreakProp(i);
        }

        void Break(int i, Vector3 dir, bool fx)
        {
            var p = _props[i]; if (p.Broken) return; p.Broken = true; _breaks++;
            if (p.Go != null) p.Go.SetActive(false);
            float yaw = p.Go != null ? p.Go.transform.eulerAngles.y : 0f; var c = p.Box.center; float floor = p.Box.min.y;
            if (p.Kind == "Jar") Spawn("JarStub", p.Pos, Quaternion.Euler(0f, yaw, 0f));
            if (p.Kind == "Radio")
            {
                int k = 0; for (int j = 0; j < i; j++) if (_props[j].Kind == "Radio") k++;
                if (k < _radio.Count && _radio[k] != null) { _radio[k].Stop(); _radioAt[k] = float.MaxValue; }
            }
            if (!fx) return;
            dir.y = 0f; string bit = p.Kind == "Crate" || p.Kind == "Radio" ? "Plank" : p.Kind == "Jar" ? "Shard" : "Glass"; int n = PerfTiers.Level == 0 ? 4 : p.Kind == "Crate" ? 7 : 9;
            for (int k = 0; k < n; k++) Fling(bit, c + Vector3.Scale(Random.insideUnitSphere, p.Box.extents * 0.7f), dir * Random.Range(0.4f, 1.8f) + new Vector3(Random.Range(-1.3f, 1.3f), Random.Range(1.2f, 3f), Random.Range(-1.3f, 1.3f)), floor, p.Kind == "Radio" ? 0.45f : p.Kind == "Crate" ? Random.Range(0.7f, 1f) : Random.Range(0.6f, 1.15f));
            string snd = p.Kind == "Crate" ? "World/WoodBreak" : p.Kind == "Jar" ? "World/JarBreak" : p.Kind == "Radio" ? "FX/Electric" : "World/GlassBreak"; var clip = ArtLibrary.RandomSound(snd);
            ProcAudio.PlayAt(clip != null ? clip : p.Kind == "Crate" ? ProcAudio.WoodCrack() : ProcAudio.Smash(p.Kind == "Jar" ? 0.35f : 1f), c, 0.85f, 28f);
            if (p.Kind == "Crate" || p.Kind == "Radio") HitFx.Splinters(c, Vector3.up); else HitFx.Dust(c, Vector3.up, p.Kind == "Jar" ? 0.6f : 0.25f);
            if (p.Kind == "Radio") HitFx.Impact(c, Vector3.up);
            Noise(c, 9f);
        }

        void Fling(string name, Vector3 pos, Vector3 vel, float floor, float scale)
        {
            Piece q = null;
            if (_pieces.Count >= 48) { q = _pieces[0]; foreach (var o in _pieces) if (o.Die < q.Die) q = o; Destroy(q.T.gameObject); _pieces.Remove(q); }
            var go = Spawn(name, pos, Random.rotation, scale); if (go == null) return;
            _pieces.Add(new Piece { T = go.transform, V = vel, Spin = Random.insideUnitSphere * 720f, Floor = floor + 0.015f, Die = Time.time + Random.Range(14f, 22f) });
        }

        void Pieces(float dt)
        {
            for (int i = _pieces.Count - 1; i >= 0; i--)
            {
                var p = _pieces[i]; float left = p.Die - Time.time;
                if (left <= 0f) { Destroy(p.T.gameObject); _pieces.RemoveAt(i); continue; }
                if (left < 0.6f) p.T.localScale *= Mathf.Pow(0.02f, dt / 0.6f);
                if (p.Rest) continue;
                p.V.y -= 11f * dt; var at = p.T.position + p.V * dt;
                if (at.y < p.Floor && p.V.y < 0f)
                {
                    at.y = p.Floor; p.V = new Vector3(p.V.x * 0.5f, -p.V.y * 0.28f, p.V.z * 0.5f); p.Spin *= 0.45f;
                    if (p.V.sqrMagnitude < 0.12f) { p.Rest = true; p.T.rotation = Quaternion.Euler(Random.Range(-8f, 8f), p.T.eulerAngles.y, Random.Range(-8f, 8f)); }
                }
                p.T.position = at; if (!p.Rest) p.T.Rotate(p.Spin * dt, Space.World);
            }
        }

        /// <summary>Səs-küy (atəş, partlayış, sınma): yaxındakı qarğalar qalxır, asma lampalar silkələnir.</summary>
        public static void Noise(Vector3 p, float r)
        {
            var s = Instance; if (s == null) return; s.Scare(p, r);
            foreach (var w in s._swings) { float d = (w.T.position - p).magnitude; if (d < r * 0.6f) w.Kick = Mathf.Min(1.5f, w.Kick + (r > 30f ? 1.2f : 0.05f)); }
        }

        // ================================================================ hər kadr
        void Update()
        {
            float t = Time.time, dt = Time.deltaTime;
            // külək: yavaş dəyişən əsas + arabir qəfil əsinti
            float g = 0.18f + 0.35f * Mathf.PerlinNoise(t * 0.11f, 3.7f) + 0.9f * Mathf.Pow(Mathf.PerlinNoise(t * 0.19f, 9.1f), 3f); if (SkyFx.Storm > 0f) g += 0.35f * SkyFx.Storm;
            Gust = Mathf.Lerp(Gust, g, 1f - Mathf.Exp(-dt * 1.6f)); _phase = Mathf.Repeat(_phase + dt * (1.4f + 2.4f * Gust), 6.2831853f * 100f);
            Shader.SetGlobalVector(WindId, new Vector4(WindDir.x * Gust, 0f, WindDir.z * Gust, _phase));
            foreach (var s in _swings)
            {
                s.Kick = Mathf.MoveTowards(s.Kick, 0f, dt * 0.35f); float a = (Gust * 9f + s.Kick * 16f) * s.Amp, w = Mathf.Sin(t * 3.7f + s.Phase) * a + Gust * 4f * s.Amp;
                s.T.rotation = Quaternion.AngleAxis(w, new Vector3(WindDir.z, 0f, -WindDir.x)) * Quaternion.AngleAxis(Mathf.Sin(t * 3.1f + s.Phase * 2f) * a * 0.35f, WindDir) * s.Rest;
            }
            if (_pieces.Count > 0) Pieces(dt);
            if (_cam == null) { var c = Camera.main; if (c != null) _cam = c.transform; }
            if (_cam != null) Critters(t, dt, _cam.position);
            if (t < _syncAt) return; _syncAt = t + 0.2f;
            Sync(t); Radios(t);
        }

        /// <summary>Server nəyi sınmış sayırsa, burada da sınır; siqnal çalan maşın.</summary>
        void Sync(float t)
        {
            var ws = WorldState.Instance; if (ws == null || !ws.IsSpawned) { Alarm(-1); return; }
            uint m = ws.BrokenProps.Value;
            for (int i = 0; i < _props.Count; i++)
                if ((m & (1u << i)) != 0 && !_props[i].Broken) Break(i, Vector3.zero, t - _spawnedAt > 4f && _cam != null && (_cam.position - _props[i].Pos).sqrMagnitude < 45f * 45f);
            Alarm(ws.AlarmCar);
            if (_alarmLight != null && _alarmCar >= 0) _alarmLight.enabled = PerfTiers.Level > 0 && Mathf.Repeat(t, 0.8f) < 0.4f;
        }

        void Alarm(int car)
        {
            if (car == _alarmCar) return; _alarmCar = car;
            if (_alarm == null)
            {
                if (car < 0) return; _alarm = new GameObject("CarAlarm").AddComponent<AudioSource>(); _alarm.transform.SetParent(transform, false); var c = ArtLibrary.RandomSound("World/CarAlarm"); _alarm.clip = c != null ? c : ProcAudio.CarAlarm();
                _alarm.loop = true; _alarm.spatialBlend = 1f; _alarm.rolloffMode = AudioRolloffMode.Linear; _alarm.minDistance = 3f; _alarm.maxDistance = 55f; _alarm.dopplerLevel = 0f;
                _alarmLight = _alarm.gameObject.AddComponent<Light>(); _alarmLight.type = LightType.Point; _alarmLight.color = new Color(1f, 0.45f, 0.08f); _alarmLight.intensity = 5f; _alarmLight.range = 7f; _alarmLight.shadows = LightShadows.None;
            }
            if (car < 0 || car >= _data.cars.Length) { _alarm.Stop(); _alarmLight.enabled = false; return; }
            _alarm.transform.position = _data.cars[car].P + Vector3.up * (_data.cars[car].sy * 0.5f + 0.25f); _alarm.volume = 0.6f * GameSettings.SfxVolume; _alarm.Play();
        }

        // ================================================================ radio
        void Radios(float t)
        {
            if (_cam == null) return;
            for (int i = 0; i < _radio.Count; i++)
            {
                if (_radio[i] == null || t < _radioAt[i]) continue;
                float d = (_cam.position - _radio[i].transform.position).magnitude; if (d > 11f) { _radioAt[i] = t + 3f; continue; }
                int n = RadioNews.Next(); _radioAt[i] = t + Random.Range(26f, 44f);
                var clip = ArtLibrary.Sound("World/Radio/news" + n); if (clip != null) _radio[i].PlayOneShot(clip, 2.6f);
                GameEvents.Subtitle(Loc.Get("radio"), new Color(0.95f, 0.78f, 0.45f), Loc.Get("radio_news" + n));
            }
        }
    }

    /// <summary>Radionun xəbərləri (Loc: radio_news0...): ardıcıl, eyni matçda təkrarsız.</summary>
    public static class RadioNews
    {
        public const int Count = 10;
        static int _at = -1;
        public static int Next() { _at = _at < 0 ? Random.Range(0, Count) : (_at + 1) % Count; return _at; }
    }
}
