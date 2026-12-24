// Karantin Azərbaycan - mağaza üçün qurulmuş səhnələr (BQ_STORE=2): ci/store_scenes.json-dakı personajlar oyunun öz modelləri,
// klipləri, silahları və effektləri ilə xəritəyə düzülür, bir neçə kameradan çəkilir (Shots/store/sc_<ad>_<kamera>.jpg).
// Siyahı tools/store/scenes.py-dan yaranır (Blender önizləməsi: scenes_preview.py). fp=1: oyunçunun öz kamerası, əsl silah və əsl atəş.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using BakuQuarantine.World;
using BakuQuarantine.Zombies;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace BakuQuarantine.EditorGame
{
    public static partial class SmokeTest
    {
        [Serializable] class ScActor { public string k, clip, gun; public float t, x, y, z, yaw, pitch, roll, s = 1f; public int upg, fire, burn; }
        [Serializable] class ScLight { public float x, y, z, r, g, b, i, range; }
        [Serializable] class ScCam { public string n; public float x, y, z, lx, ly, lz, fov, focus; }
        [Serializable] class ScFx { public string k; public float x, y, z, s, dt; }
        [Serializable] class ScScene { public string name, map, weapon; public float route, pitch; public int fp, hud, upg; public ScActor[] actors; public ScLight[] lights; public ScCam[] cams; public ScFx[] fx; }
        [Serializable] class ScFile { public ScScene[] scenes; }

        static ScScene[] _sc; static int _sci, _scam, _svar, _sframe; static GameObject _scRoot; static bool _sfx; static float _sg;
        static Vector3 _so, _sf, _ss; static Volume _dof; static MysteryBoxSpot _scBox;
        static readonly List<(Transform l, Transform r, Transform face)> _scEyes = new List<(Transform, Transform, Transform)>();
        static readonly List<(HeldWeapon w, bool heavy)> _scGuns = new List<(HeldWeapon, bool)>(); static readonly List<Transform> _scZ = new List<Transform>();
        static readonly List<Light> _scLights = new List<Light>(); static readonly List<GameObject> _scFlash = new List<GameObject>(); static Mesh _scEyeMesh;

        static Vector3 ScAt(float x, float y, float z) => _so + _ss * x + _sf * z + Vector3.up * y;

        static void TickScenes(PlayerHealth ph, PlayerStats st, WeaponSystem weap, GameStateManager gs, WorldState ws, Camera cam)
        {
            var ctl = ph.GetComponent<MobileFPSController>(); double dt = T - _mark;
            switch (_step)
            {
                case 40:
                    _sc = JsonUtility.FromJson<ScFile>(File.ReadAllText("ci/store_scenes.json")).scenes.Where(s => s.map == (System.Environment.GetEnvironmentVariable("BQ_STORE_MAP") == "may28" ? "may28" : "icherisheher")).ToArray();
                    var only = File.Exists("ci/unity.trigger") ? File.ReadAllLines("ci/unity.trigger").FirstOrDefault(l => l.StartsWith("store_only=")) : null;      // store_only=ad1,ad2: yalnız bu səhnələr
                    if (!string.IsNullOrEmpty(only) && only.Length > 11) { var names = only.Substring(11).Split(','); _sc = _sc.Where(s => names.Contains(s.name)).ToArray(); }
                    Debug.Log($"[BQ-SHOT] qurulmuş səhnə: {_sc.Length}"); _sci = 0; gs.Spawner.StopAll(true);
                    if (UniversalRenderPipeline.asset != null) UniversalRenderPipeline.asset.maxAdditionalLightsCount = 8;
                    Next(41); break;
                case 41 when dt > 6: gs.Spawner.ServerClear(); Next(42); break;          // meyitlər də yox olsun
                case 42:
                {
                    ScClear(ph, ctl); if (_sci >= _sc.Length) { Time.captureDeltaTime = 0f; Finish("səhnələr hazırdır: " + _sc.Length); return; }
                    var s = _sc[_sci]; Time.captureDeltaTime = 0f; GameInput.TouchFire = false; gs.Round.Value = 11 + _sci * 2; st.Points.Value = 8650;
                    foreach (var z in ZombieAI.Active.ToArray()) if (z != null) { gs.Spawner.ServerClear(); break; }
                    _scBox = null;
                    if (s.route < 0f)
                    {
                        _scBox = MysteryBoxSpot.All.FirstOrDefault(b => b.Location == ws.BoxLocation.Value) ?? MysteryBoxSpot.All[0]; var bt = _scBox.transform;
                        TeleportLocal(ph, bt.position + bt.forward * 1.9f + Vector3.up * 0.1f); FaceDir(ph, -bt.forward); Physics.SyncTransforms();
                        _so = bt.position; _sf = bt.forward; _sf.y = 0f; _sf.Normalize(); gs.HandleInteract(ph.OwnerClientId, _scBox.Id);
                    }
                    else { _sf = StandOnRoute(ph, s.route); _so = ph.transform.position; }
                    if (Physics.Raycast(_so + Vector3.up, Vector3.down, out var gh, 4f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) _so.y = gh.point.y;
                    _ss = new Vector3(_sf.z, 0f, -_sf.x);
                    weap.ResetLoadoutRpc(Weapons.StartPistol, true);
                    if (s.fp == 1) { weap.GrantWeaponRpc(ScWeapon(s.weapon), s.upg == 1); weap.RefillAllRpc(); typeof(MobileFPSController).GetField("_pitch", Priv)?.SetValue(ctl, s.pitch); }
                    _scam = 0; _svar = 0; _sfx = false; Next(43); break;
                }
                case 43 when dt > (_scBox != null ? 5.2 : 1.2):
                    try { ScBuild(_sc[_sci]); } catch (Exception e) { Debug.Log("[BQ-SHOT] səhnə qurulmadı: " + e); }
                    if (_scBox != null) foreach (var tm in Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None)) tm.gameObject.SetActive(false);
                    Next(44); break;
                case 44:
                {
                    var s = _sc[_sci]; Time.captureDeltaTime = 1f / 30f;
                    if (s.fp == 1)
                    {
                        typeof(MobileFPSController).GetField("_pitch", Priv)?.SetValue(ctl, s.pitch);
                        GameInput.TouchFire = dt > 1.0 && _sframe++ % 6 < 3;                       // yarımavtomat üçün tətik buraxılıb yenidən basılır
                        // lülə alovunun yandığı kadr tutulur. Qan əvvəlcədən sıçrayır; ildırım və alov isə atəşlə eyni anda başlayır
                        bool flash = typeof(WeaponSystem).GetField("_flashMesh", Priv)?.GetValue(weap) is Transform fm && fm != null && fm.gameObject.activeInHierarchy;
                        bool beam = s.fx != null && s.fx.Any(f => f.k == "chain" || f.k == "flame"); float need = s.fx != null && s.fx.Length > 0 ? s.fx[0].dt : 0.1f;
                        if (dt > 1.4 && !_sfx && (!beam || flash || dt > 5)) { _sfx = true; _sg = Time.time; ScFxGo(s); ScBlood(s); break; }
                        if (!_sfx) break;
                        float gt = Time.time - _sg; if (gt < need || !beam && !flash && gt < 2.5f) break;
                        ScGrab(cam, $"sc_{s.name}_{_svar}", s.hud == 1, null); _sfx = false; _mark = T - 1.2; if (++_svar < 4) break;
                        GameInput.TouchFire = false; _sci++; Next(42); break;
                    }
                    if (ctl.enabled) { ctl.enabled = false; var v = ph.GetComponent<PlayerVisual>(); if (v) v.enabled = false; ph.transform.Find("Body")?.gameObject.SetActive(false); }
                    var c = s.cams[_scam]; cam.transform.position = ScAt(c.x, c.y, c.z); cam.transform.rotation = Quaternion.LookRotation(ScAt(c.lx, c.ly, c.lz) - cam.transform.position); cam.fieldOfView = c.fov;
                    if (dt < (_svar == 0 ? 1.1 : 0.5)) break;                             // işıq büdcəsi yeni kameraya uyğunlaşsın
                    if (!_sfx) { _sfx = true; _sg = Time.time; if (Physics.CheckSphere(cam.transform.position, 0.12f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) Debug.Log($"[BQ-SHOT] {s.name}_{c.n}: kamera divardadır"); ScFxGo(s); ScBlood(s); }
                    if (Time.time - _sg < (s.fx != null && s.fx.Length > 0 ? s.fx[0].dt : 0.06f)) break;
                    foreach (var l in _scLights) l.intensity = Mathf.Abs(l.range) > 0f ? _scBase[l] * (_svar == 0 ? 1f : 0.5f) : l.intensity;
                    ScGrab(cam, $"sc_{s.name}_{c.n}{(_svar == 0 ? "" : "_dim")}", false, _svar == 0 && c.focus > 0f ? c : null);
                    _sfx = false; _mark = T; if (++_svar < 2) break;
                    _svar = 0; if (++_scam < s.cams.Length) break;
                    _sci++; Next(42); break;
                }
            }
        }
        static readonly Dictionary<Light, float> _scBase = new Dictionary<Light, float>();

        static int ScWeapon(string n)
        {
            var f = typeof(Weapons).GetField(n, BindingFlags.Public | BindingFlags.Static | BindingFlags.IgnoreCase); if (f != null && f.GetValue(null) is int i) return i;
            Debug.Log("[BQ-SHOT] silah tapılmadı: " + n); return Weapons.Xezer;
        }
        static int ScWeaponKey(string key) { for (int i = 0; i < 64; i++) { WeaponDef d = null; try { d = Weapons.Get(i); } catch { } if (d != null && d.Key == key) return d.Id; } Debug.Log("[BQ-SHOT] silah açarı tapılmadı: " + key); return Weapons.Xezer; }

        static AnimationClip ScClip(string name)
        {
            foreach (var d in new[] { "Zombie", "Boss", "Player" })
            {
                var c = AssetDatabase.LoadAllAssetsAtPath($"Assets/Imported/Mixamo/Anims/{d}/{name}.fbx").OfType<AnimationClip>().FirstOrDefault(a => !a.name.StartsWith("__preview__"));
                if (c != null) return c;
            }
            return null;
        }

        static void ScBuild(ScScene s)
        {
            _scRoot = new GameObject("BQ_Scene"); _scEyes.Clear(); _scGuns.Clear(); _scLights.Clear(); _scFlash.Clear(); _scZ.Clear(); _scBase.Clear();
            var eyeAt = typeof(ZombieVisual).GetField("EyeAt", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as Dictionary<string, (Vector3 l, Vector3 r)>;
            int made = 0;
            foreach (var a in s.actors)
            {
                GameObject src; bool zombie = a.k.Length == 2 && a.k[0] == 'z';
                if (zombie) { var set = ArtLibrary.ZombieModels(); src = set.FirstOrDefault(p => p.name == "zombie_" + a.k[1]) ?? set[a.k[1] - '0']; }
                else src = ArtLibrary.BossModel(a.k) ?? ArtLibrary.Load<GameObject>("Characters/Players/" + a.k);
                if (src == null) { Debug.Log("[BQ-SHOT] model yoxdur: " + a.k); continue; }
                var root = new GameObject(a.k).transform; root.SetParent(_scRoot.transform, false);
                var go = Object.Instantiate(src, root, false); go.transform.localScale *= a.s <= 0f ? 1f : a.s;
                foreach (var h in go.GetComponentsInChildren<HitBox>(true)) Object.DestroyImmediate(h);
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>()) r.updateWhenOffscreen = true;
                var an = go.GetComponentInChildren<Animator>(); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var head = an.GetBoneTransform(HumanBodyBones.Head);
                if (zombie && head != null && eyeAt != null && eyeAt.TryGetValue(src.name, out var e))
                {
                    float sc = Mathf.Abs(an.transform.lossyScale.y);
                    Transform Eye(Vector3 o) { var t = new GameObject("Eye").transform; t.SetPositionAndRotation(head.position + an.transform.rotation * (o * sc), an.transform.rotation); t.SetParent(head, true); return t; }
                    _scEyes.Add((Eye(e.l), Eye(e.r), head));
                }
                var clip = ScClip(a.clip); var hips = an.GetBoneTransform(HumanBodyBones.Hips); var hand = an.GetBoneTransform(HumanBodyBones.LeftHand);
                float before = hand != null ? Vector3.Distance(hand.position, hips.position) : 0f;
                if (clip != null)
                {
                    an.runtimeAnimatorController = null;
                    var g = PlayableGraph.Create("BQ_Pose"); g.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    var p = AnimationClipPlayable.Create(g, clip); p.SetApplyFootIK(false); AnimationPlayableOutput.Create(g, "o", an).SetSourcePlayable(p);
                    p.SetTime(clip.length * a.t); g.Play(); g.Evaluate(0f); p.SetTime(clip.length * a.t); g.Evaluate(0f);
                    var pose = go.GetComponentsInChildren<Transform>(true).Select(t => (t, t.localPosition, t.localRotation)).ToArray();
                    g.Destroy(); an.enabled = false;                                       // poza dondurulur
                    foreach (var (t, lp, lr) in pose) { t.localPosition = lp; t.localRotation = lr; }
                }
                else Debug.Log("[BQ-SHOT] klip yoxdur: " + a.clip);
                float after = hand != null ? Vector3.Distance(hand.position, hips.position) : 0f; if (Mathf.Abs(after - before) < 1e-3f) Debug.Log($"[BQ-SHOT] {s.name}/{a.k}: poza dəyişmədi ({a.clip})");

                // yer: ombanın düz altı (x, z) nöqtəsinə düşür, hündür əşyanın üstünə çıxmır, divara girmir
                float x = a.x; var pos = Vector3.zero; bool free = false;
                for (int i = 0; i < 6 && !free; i++, x *= 0.75f)
                {
                    pos = ScAt(x, 0f, a.z); if (a.y > 0.05f) { pos.y = _so.y + a.y; free = true; break; }
                    if (!Physics.Raycast(pos + Vector3.up * 1.7f, Vector3.down, out var h, 5f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) continue;
                    pos.y = h.point.y; free = Mathf.Abs(h.point.y - _so.y) < 0.45f && !Physics.CheckCapsule(pos + Vector3.up * 0.65f, pos + Vector3.up * 1.4f, 0.22f, Layers.EnvMask, QueryTriggerInteraction.Ignore);
                }
                if (!free) { Debug.Log($"[BQ-SHOT] {s.name}/{a.k}: yer yoxdur ({a.x:0.0},{a.z:0.0})"); if (zombie) { _scEyes.RemoveAll(q => q.face == head); Object.DestroyImmediate(root.gameObject); continue; } }
                float yaw = a.yaw;
                if (!string.IsNullOrEmpty(a.gun))
                {
                    var hw = new HeldWeapon(an, go.transform); var d = Weapons.Get(ScWeaponKey(a.gun)); hw.Set(d, a.upg == 1); hw.Tick();
                    if (hw.Gun != null) { var gf = hw.Gun.forward; gf.y = 0f; yaw -= Vector3.SignedAngle(root.forward, gf, Vector3.up); if (a.fire == 1) _scGuns.Add((hw, d.Class == WeaponClass.Shotgun || d.Class == WeaponClass.Lmg)); }
                }
                root.rotation = Quaternion.LookRotation(_sf) * Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(a.pitch, 0f, a.roll);
                root.position = pos; var off = hips.position - pos; off.y = 0f; root.position = pos - off;
                // ayaq yerdən qalxmasın və yerə girməsin
                if (a.y <= 0.05f && !a.clip.Contains("JumpAttack"))
                {
                    float low = float.MaxValue; foreach (var b in new[] { HumanBodyBones.LeftToes, HumanBodyBones.RightToes, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftHand, HumanBodyBones.RightHand }) { var t = an.GetBoneTransform(b); if (t != null) low = Mathf.Min(low, t.position.y); }
                    if (low < float.MaxValue && Mathf.Abs(low - pos.y - 0.03f) < 0.5f) root.position += Vector3.up * (pos.y + 0.03f - low);
                }
                if (zombie) _scZ.Add(an.GetBoneTransform(HumanBodyBones.Chest) ?? hips);
                if (a.burn == 1) Vfx.Attach("Burn", root, Vector3.up * 1.0f, 1f);
                made++;
            }
            foreach (var l in s.lights)
            {
                var g = new GameObject("BQ_Key").AddComponent<Light>(); g.transform.SetParent(_scRoot.transform, false); g.transform.position = ScAt(l.x, l.y, l.z);
                g.type = LightType.Point; g.color = new Color(l.r, l.g, l.b); g.intensity = l.i; g.range = l.range; g.renderMode = LightRenderMode.ForcePixel; g.shadows = _scLights.Count == 0 ? LightShadows.Soft : LightShadows.None;
                _scLights.Add(g); _scBase[g] = l.i;
            }
            Debug.Log($"[BQ-SHOT] səhnə {s.name}: {made}/{s.actors.Length} personaj, göz {_scEyes.Count}, silah {_scGuns.Count}");
        }

        static void ScFxGo(ScScene s)
        {
            if (s.fx == null) return;
            foreach (var f in s.fx)
            {
                var p = ScAt(f.x, f.y, f.z);
                if (f.k == "explosion") { Fx.Explosion(p, f.s, DamageKind.Explosive); Fx.Explosion(p + Vector3.up * 0.8f, f.s * 0.6f, DamageKind.Fire); }
                else if (f.k == "flame") { var c = Camera.main.transform; for (int i = 0; i < 4; i++) HitFx.Flame(c.position + c.forward * (0.9f + i * 0.7f) + c.right * 0.12f - c.up * 0.12f, c.forward); }
                else if (f.k == "chain")
                {
                    var c = Camera.main.transform; var pts = new List<Vector3> { c.position + c.forward * 0.95f + c.right * 0.2f - c.up * 0.13f }; pts.AddRange(_scZ.OrderBy(z => (z.position - c.position).sqrMagnitude).Take((int)f.s).Select(z => z.position));
                    for (int i = 0; i < 3; i++) Fx.Chain(pts.ToArray());
                }
            }
        }

        static void ScBlood(ScScene s)
        {
            if (s.fx != null) foreach (var f in s.fx) if (f.k == "blood") { HitFx.Blood(ScAt(f.x, f.y, f.z), _sf, f.s); HitFx.Blood(ScAt(f.x, f.y, f.z), -_sf + Vector3.up * 0.4f, f.s); }
            foreach (var (w, heavy) in _scGuns) if (w.Muzzle != null) HitFx.Muzzle(w.Muzzle.position, w.Gun.forward, heavy, false);
        }

        /// <summary>Lülə alovu: kameraya baxan ulduz + işıq (oyundakı kimi).</summary>
        static void ScFlash(Camera cam)
        {
            foreach (var g in _scFlash) Object.DestroyImmediate(g); _scFlash.Clear();
            foreach (var (w, heavy) in _scGuns)
            {
                if (w.Muzzle == null) continue;
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>()); var m = HitFx.MuzzleMat(Color.white); if (m != null) q.GetComponent<Renderer>().sharedMaterial = m;
                q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; float k = heavy ? 0.62f : 0.46f;
                q.transform.SetPositionAndRotation(w.Muzzle.position + w.Gun.forward * 0.06f, cam.transform.rotation * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f))); q.transform.localScale = Vector3.one * k; _scFlash.Add(q);
                var l = new GameObject("BQ_Flash").AddComponent<Light>(); l.transform.position = w.Muzzle.position + w.Gun.forward * 0.15f; l.type = LightType.Point; l.range = 5f; l.intensity = 3f; l.color = new Color(1f, 0.75f, 0.4f); l.shadows = LightShadows.None; _scFlash.Add(l.gameObject);
            }
        }

        /// <summary>Yanan gözlər: ZombieEyes ilə eyni ölçü və rənglər, bu kameraya baxan kvadratlar.</summary>
        static void ScEyes(Camera cam)
        {
            var old = _scRoot.transform.Find("BQ_Eyes"); if (old) Object.DestroyImmediate(old.gameObject);
            if (_scEyes.Count == 0) return;
            var src = Resources.Load<Material>("FX/M_FireAdd"); if (src == null) return;
            Color core = new Color(1f, 0.66f, 0.24f), halo = new Color(1f, 0.30f, 0.02f); var ct = cam.transform; var cp = ct.position;
            var v = new List<Vector3>(); var cl = new List<Color>(); var uv = new List<Vector2>(); var tr = new List<int>();
            void Put(Vector3 p, float size, Color c, float a)
            {
                int i = v.Count; float h = size * 0.5f; c = c.linear; c.a = a; Vector3 r = ct.right * h, u = ct.up * h;
                v.Add(p - r - u); v.Add(p + r - u); v.Add(p + r + u); v.Add(p - r + u); uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                for (int k = 0; k < 4; k++) cl.Add(c); tr.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            foreach (var (l, r, _) in _scEyes)
            {
                if (l == null) continue; var to = cp - l.position; float d = to.magnitude; float face = Mathf.Clamp01((Vector3.Dot(l.forward, to / d) + 0.10f) * 2.2f); if (face <= 0f) continue;
                float c = Mathf.Clamp(d * 0.0026f, 0.024f, 0.10f), near = Mathf.Clamp01((d - 1f) / 6f), hs = c * Mathf.Lerp(2.4f, 4.4f, near), ha = Mathf.Lerp(0.32f, 0.60f, near); var push = to / d * 0.014f;
                foreach (var e in new[] { l, r }) { Put(e.position + push, hs, halo, face * ha); Put(e.position + push, c, core, face); }
            }
            if (v.Count == 0) return;
            if (_scEyeMesh == null) _scEyeMesh = new Mesh { name = "BQ_Eyes" }; _scEyeMesh.Clear(); _scEyeMesh.SetVertices(v); _scEyeMesh.SetColors(cl); _scEyeMesh.SetUVs(0, uv); _scEyeMesh.SetTriangles(tr, 0); _scEyeMesh.RecalculateBounds();
            var go = new GameObject("BQ_Eyes"); go.transform.SetParent(_scRoot.transform, true); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); go.AddComponent<MeshFilter>().sharedMesh = _scEyeMesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false; var mat = new Material(src); mat.SetTexture("_BaseMap", HitFx.GlowTex); mat.SetColor("_BaseColor", new Color(2.6f, 2.6f, 2.6f, 1f)); mr.sharedMaterial = mat;
        }

        static void ScGrab(Camera cam, string name, bool hud, ScCam focus)
        {
            var hidden = new List<Renderer>();
            if (_scRoot == null) return;
            if (_sc[_sci].fp == 0) foreach (var r in cam.GetComponentsInChildren<Renderer>()) if (r.enabled && !(r is ParticleSystemRenderer)) { r.enabled = false; hidden.Add(r); }
            ScEyes(cam); ScFlash(cam);
            if (hud) foreach (var c in _hud) if (c) foreach (var rt in c.GetComponentsInChildren<RectTransform>(true)) if (rt.name == "SubtitlePanel") rt.gameObject.SetActive(false);
            if (_dof == null)
            {
                _dof = new GameObject("BQ_Dof").AddComponent<Volume>(); _dof.isGlobal = true; _dof.priority = 900f; var pr = ScriptableObject.CreateInstance<VolumeProfile>(); var d = pr.Add<DepthOfField>(true);
                d.mode.Override(DepthOfFieldMode.Bokeh); d.aperture.Override(3.2f); d.focalLength.Override(42f); d.focusDistance.Override(1.4f); _dof.sharedProfile = pr;
            }
            _dof.weight = focus != null ? 1f : 0f; if (focus != null && _dof.sharedProfile.TryGet<DepthOfField>(out var dd)) dd.focusDistance.Override(focus.focus);
            string path = $"Shots/store/{name}.jpg";
            try { StoreGrab(cam, path, hud); Debug.Log($"[BQ-SHOT] {path} t={T:0}"); } catch (Exception e) { Debug.Log("[BQ-SHOT] çəkilmədi: " + e.Message); }
            _dof.weight = 0f; foreach (var r in hidden) if (r) r.enabled = true;
            foreach (var g in _scFlash) if (g) Object.DestroyImmediate(g); _scFlash.Clear();
        }

        static void ScClear(PlayerHealth ph, MobileFPSController ctl)
        {
            foreach (var g in _scFlash) if (g) Object.DestroyImmediate(g); _scFlash.Clear();
            if (_scRoot) Object.DestroyImmediate(_scRoot); _scRoot = null; _scEyes.Clear(); _scGuns.Clear(); _scLights.Clear(); _scZ.Clear(); _scBase.Clear();
            if (ctl && !ctl.enabled) { ctl.enabled = true; var v = ph.GetComponent<PlayerVisual>(); if (v) v.enabled = true; ph.transform.Find("Body")?.gameObject.SetActive(true); if (ctl.Cam) { ctl.Cam.transform.SetParent(ph.transform, false); ctl.Cam.transform.localRotation = Quaternion.identity; } }
        }
    }
}
