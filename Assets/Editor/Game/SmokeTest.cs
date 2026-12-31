// Baku Quarantine - CI tüstü testi: xəritəni Play rejimində açır və klassik axınını avtomatik yoxlayır:
// solo host, raund 1, divardan silah, pullu keçid, generator, içki, sirli sandıq, gücləndirici, barrikada bərpası,
// power-up-lar, zombi öldürmə və xal, raund keçidi, solo Dirilmə İçkisi ilə özünü diriltmə, oyunun bitməsi.
// CI: -executeMethod BakuQuarantine.EditorGame.SmokeTest.RunBatch   (-quit OLMADAN)
using System.Collections.Generic;
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using BakuQuarantine.World;
using BakuQuarantine.Zombies;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BakuQuarantine.EditorGame
{
    public static partial class SmokeTest
    {
        static double _t0, _mark;
        static int _step, _killsBefore, _pointsBefore;
        static ZombieAI _boss, _target; static float _bossAt; static ZombieAI[] _specials;
        static Vector3[] _zpos;
        static double _ik0;
        static float _hp0;
        static readonly List<string> Errors = new List<string>();
        static readonly List<string> Fails = new List<string>();
        static bool _batch, _quick;
        const string IcheriScene = "Assets/Scenes/02_Map_Icherisheher.unity";
        const string May28Scene = "Assets/Scenes/03_Map_28May.unity";

        [MenuItem("Baku Quarantine/6. Tüstü testi (Play rejimində avtomatik yoxlama)", priority = 6)]
        public static void Run() { _batch = false; _quick = false; Begin(IcheriScene); }

        public static void RunBatch() { _batch = true; _quick = false; Begin(IcheriScene); }

        /// <summary>28 May: tam test (boss, Easter egg, evakuasiya, bütün mexanikalar). BQ_QUICK=1 - yalnız qısa yoxlama.</summary>
        public static void RunBatchMay28() { _batch = true; _quick = System.Environment.GetEnvironmentVariable("BQ_QUICK") == "1"; Begin(May28Scene); }

        static void Begin(string scene)
        {
            EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            Errors.Clear(); Fails.Clear(); _step = 0;
            SoundFiles();
            // redaktorda shader variantları ilk istifadədə asinxron tərtib olunur və o vaxt bənövşəyi/boş görünür
            // (cihazda variantlar build-də hazırdır). Videoda yalançı bənövşəyi kvadratlar olmasın: sinxron tərtib.
            if (Video) ShaderUtil.allowAsyncCompilation = false;
            var vfxSeen = new HashSet<string>();
            Vfx.SpawnHook = (k, go) =>
            {
                string sh = "";
                if (vfxSeen.Add(k))
                    sh = " | " + string.Join(", ", go.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
                        .Where(m => m != null && m.shader != null).Select(m => $"{m.name}:{m.shader.name}{(m.shader.isSupported ? "" : "(DƏSTƏKSİZ)")}").Distinct());
                Debug.Log($"[BQ-VFX] kadr {_frame} {k} @{go.transform.position}{sh}");
            };
            Application.SetStackTraceLogType(LogType.Exception, StackTraceLogType.Full);
            Application.SetStackTraceLogType(LogType.Error, StackTraceLogType.Full);
            Application.logMessageReceived += OnLog;
            _t0 = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
            Debug.Log("[BQ-TEST] Başladı");
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
            {
                if (msg.Contains("[BQ-TEST]")) return;
                // Unity redaktorunun öz daxili xətaları (QuickSearch indeksi və s.) oyun koduna aid deyil
                if (stack != null && (stack.Contains("UnityEditor.Search.") || stack.Contains("UnityEditor.Search+"))) return;
                // CI-da səs cihazı yoxdur
                if (msg.Contains("FMOD") || msg.Contains("audio device")) return;
                // CI logunda yalnız [BQ-TEST] sətirləri görünür, ona görə mesaj və stack bir sətirdə yazılır
                string flatMsg = (msg ?? "").Replace("\r", " ").Replace("\n", " ¦ ");
                string flatStack = string.Join(" <- ", (stack ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Take(10));
                Errors.Add($"[t={T:0.0}s, addım {_step}] {type}: {flatMsg} | {flatStack}");
            }
        }

        static void Check(bool ok, string what)
        {
            Debug.Log($"[BQ-TEST] {(ok ? "OK  " : "FAIL")} {what}");
            if (!ok) Fails.Add(what);
        }

        /// <summary>Hər səs faylı klip kimi açılmalıdır. 2026-12-30-a qədər 11 fayl (partlayış, pulemyot, raketatan, güllə dəyməsi...) import olunmurdu, oyun səssizcə
        /// ehtiyat səsə keçirdi və heç bir test bunu görmürdü.</summary>
        static void SoundFiles()
        {
            var bad = new List<string>(); int n = 0;
            foreach (var f in System.IO.Directory.GetFiles("Assets/Resources/Audio", "*.*", System.IO.SearchOption.AllDirectories))
            {
                if (!f.EndsWith(".ogg") && !f.EndsWith(".wav") && !f.EndsWith(".mp3")) continue;
                n++; var c = AssetDatabase.LoadAssetAtPath<AudioClip>(f.Replace('\\', '/'));
                if (c == null || c.length < 0.02f) bad.Add(System.IO.Path.GetFileName(f));
            }
            Check(n > 100 && bad.Count == 0, $"Bütün səs faylları açılır ({n - bad.Count}/{n}){(bad.Count > 0 ? ": " + string.Join(", ", bad) : "")}");
        }

        static double T => EditorApplication.timeSinceStartup - _t0;

        static void Use(PlayerHealth ph, Interactable it)
        {
            if (it == null) return;
            TeleportLocal(ph, it.transform.position + it.transform.forward * 1.2f);
            GameStateManager.Instance.HandleInteract(ph.OwnerClientId, it.Id);
        }

        static void KillAll(ulong attacker, HitZone zone)
        {
            foreach (var z in ZombieAI.Active.ToArray())
                if (z != null && !z.IsDead && !z.IsBoss) Combat.DamageZombie(z, 1e7f, attacker, zone, DamageKind.Bullet);
        }

        // ---- video (BQ_VIDEO=1, xvfb + OpenGL): oyunçu kamerası + kənardan zombi kamerası, kadrlar Shots/video/<fp|tp>/
        // -nographics keçidində Camera.Render çökür: video yalnız qrafik cihazı olan (xvfb) keçiddə
        static readonly bool Video = System.Environment.GetEnvironmentVariable("BQ_VIDEO") == "1"
                                     && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
        static double _nextFrame; static int _frame; static Camera _tpCam; static RenderTexture _rt;
        const int VideoMaxFrames = 2400;

        static void CaptureVideo(PlayerHealth ph)
        {
            if (!Video || ph == null || _frame >= VideoMaxFrames || T < _nextFrame) return;
            _nextFrame = T + 0.25;
            var cam = ph.GetComponent<MobileFPSController>()?.Cam;
            if (cam == null) return;
            try
            {
                if (_rt == null) _rt = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGB32);
                Grab(cam, $"Shots/video/fp/f_{_frame:00000}.jpg");
                // kənar kamera: ən yaxın canlı zombiyə 3.5 m yandan-arxadan (animasiyanı görmək üçün)
                var z = ZombieAI.Active.Where(a => a != null && !a.IsDead).OrderBy(a => (a.transform.position - ph.transform.position).sqrMagnitude).FirstOrDefault();
                if (_tpCam == null)
                {
                    _tpCam = new GameObject("BQ_VideoCam").AddComponent<Camera>();
                    _tpCam.fieldOfView = 55f; _tpCam.nearClipPlane = 0.1f; _tpCam.farClipPlane = 300f; _tpCam.enabled = false;
                }
                Vector3 focus = z != null ? z.transform.position + Vector3.up * 1.0f : ph.transform.position + Vector3.up * 1.2f;
                Vector3 fwd = z != null ? z.transform.forward : ph.transform.forward; fwd.y = 0f; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                var side = Vector3.Cross(Vector3.up, fwd.normalized);
                // divara girməsin: bir neçə istiqamətdən ən açığını seç, maneə varsa kamera onun önünə çəkilir
                Vector3 bestPos = focus + Vector3.up * 2f; float bestD = -1f;
                foreach (var o in new[] { side * 2.8f + fwd.normalized * 2.2f, -side * 2.8f + fwd.normalized * 2.2f, fwd.normalized * 3.4f, side * 3f - fwd.normalized * 1.5f, -side * 3f - fwd.normalized * 1.5f })
                {
                    var off = o + Vector3.up * 0.6f;
                    float dmax = off.magnitude, dd = dmax;
                    if (Physics.SphereCast(focus, 0.25f, off.normalized, out var ch, dmax, Layers.EnvMask, QueryTriggerInteraction.Ignore)) dd = ch.distance - 0.1f;
                    if (dd > bestD) { bestD = dd; bestPos = focus + off.normalized * Mathf.Max(0.8f, dd); }
                    if (dd >= dmax - 0.01f) break;
                }
                _tpCam.transform.position = bestPos;
                _tpCam.transform.LookAt(focus);
                Grab(_tpCam, $"Shots/video/tp/f_{_frame:00000}.jpg");
                _frame++;
            }
            catch (System.Exception e) { Debug.Log("[BQ-TEST] video kadrı alınmadı: " + e.Message); _frame = VideoMaxFrames; }
        }

        /// <summary>Hər FX prefabını göydə kameranın önündə oynadıb bənövşəyi (xətalı shader) piksel payını yazır.</summary>
        static void VfxMagentaCheck()
        {
            if (_rt == null) _rt = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGB32);
            var cam = new GameObject("BQ_VfxCam").AddComponent<Camera>();
            cam.enabled = false; cam.fieldOfView = 60f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 100f;
            var at = new Vector3(0f, 220f, 0f);
            cam.transform.position = at + new Vector3(0f, 2.2f, -3.2f); cam.transform.LookAt(at + Vector3.up * 0.6f);
            var tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
            foreach (var p in Resources.LoadAll<GameObject>("FX").OrderBy(g => g.name))
            {
                var go = Vfx.Spawn(p.name, at, Quaternion.identity, 10f);
                if (go == null) continue;
                int worst = 0; string worstAt = "";
                foreach (float t in new[] { 0.15f, 0.5f, 1.2f })
                {
                    foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.Simulate(t, false, true, true);
                    cam.targetTexture = _rt; cam.Render(); cam.targetTexture = null;
                    var prev = RenderTexture.active; RenderTexture.active = _rt;
                    tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); tex.Apply();
                    RenderTexture.active = prev;
                    int n = 0;
                    foreach (var c in tex.GetPixels32()) if (c.r > 200 && c.b > 200 && c.g < 80) n++;
                    if (n > worst) { worst = n; worstAt = t.ToString("0.00"); }
                }
                var bad = go.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).SelectMany(r => r.sharedMaterials)
                    .Where(m => m != null && m.shader != null).Select(m => m.shader.name).Distinct();
                Debug.Log($"[BQ-VFXCHK] {p.name}: bənövşəyi {worst * 100f / (tex.width * tex.height):0.00}% (t={worstAt}) | {string.Join(", ", bad)}");
                Object.DestroyImmediate(go);
            }
            Object.DestroyImmediate(tex); Object.DestroyImmediate(cam.gameObject);
        }

        static void Grab(Camera cam, string path)
        {
            var dir = System.IO.Path.GetDirectoryName(path);
            if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
            var prevT = cam.targetTexture;
            cam.targetTexture = _rt; cam.Render(); cam.targetTexture = prevT;
            var prev = RenderTexture.active; RenderTexture.active = _rt;
            var tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            System.IO.File.WriteAllBytes(path, tex.EncodeToJPG(80));
            Object.DestroyImmediate(tex);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { if (T > 20 && _step != 99) Finish("Play rejimi dayandı"); return; }
            var gs = GameStateManager.Instance;
            var ws = WorldState.Instance;
            var ph = PlayerHealth.Local;
            var st = PlayerStats.Local;
            CaptureVideo(ph);
            var nm = NetworkManager.Singleton;
            var weap = ph != null ? ph.GetComponent<WeaponSystem>() : null;

            if (_flow) { TickFlow(ph, gs, ws); return; }
            if (_store) { TickStore(ph, st, weap, gs, ws); return; }
            // yığcam xəritədə zombi 10 saniyəyə çatır: yıxılma testlərinə (30, 10-15) qədər oyunçu ölməsin
            if (ph != null && ph.IsServer && ph.IsAlive && (_step <= 9 || _step >= 20 && _step <= 25 || _step >= 40 && _step <= 50)) ph.Hp.Value = ph.MaxHp.Value;
            if (_step >= 60 && _step < 99 || _step >= 200) { TickRules(ph, st, weap, gs, ws, nm); return; }
            switch (_step)
            {
                case 0 when T > 6:
                    Check(nm != null && nm.IsListening && nm.IsHost, "Solo host işləyir");
                    Check(gs != null && ws != null, "GameStateManager + WorldState spawn olundu");
                    Check(ph != null && st != null && weap != null, "Yerli oyunçu spawn olundu");
                    Check(ph != null && ph.GetComponent<PlayerMotor>() != null, "PlayerMotor var");
                    Check(MapMarkers.Find("ZombieSpawn_").Count > 0, "Zombi spawn markerləri");
                    Check(Interactable.All.Count >= 20, $"İnteraktivlər ({Interactable.All.Count})");
                    Check(BarricadeWindow.All.Count >= 4, $"Pəncərələr ({BarricadeWindow.All.Count})");
                    Check(Object.FindObjectsByType<PerkMachine>(FindObjectsSortMode.None).Length == Perks.Count, "12 içki maşını");
                    Check(MysteryBoxSpot.All.Count >= 2, $"Sandıq yerləri ({MysteryBoxSpot.All.Count})");
                    Check(ws != null && ws.Boards.Count == BarricadeWindow.All.Count, "Barrikada vəziyyəti sinxron");
                    _step = 1;
                    if (gs == null || ph == null || ws == null) { Finish("əsas obyektlər yoxdur"); return; }
                    break;

                case 1 when gs.State.Value == GameState.RoundActive:
                    Check(gs.Round.Value == 1, "Raund 1 başladı");
                    _step = 2; _mark = T;
                    break;
                case 1 when T > 45:
                    Check(false, $"Raund başlamadı (state={gs.State.Value})"); _step = 2; _mark = T;
                    break;

                case 2 when T - _mark > 7:
                {
                    int active = ZombieAI.Active.Count(z => !z.IsDead);
                    Check(active > 0, $"Zombilər spawn oldu ({active})");
                    // tək oyunun yaddaşı: raundun əvvəlində yazılır, fayldan eyni oxunur
                    var sv = SaveSlot.Peek(); var back = sv != null ? MatchSnapshot.From(sv.ToBytes()) : null;
                    Check(sv != null && sv.Round == gs.Round.Value && sv.Players.Count == 1 && back != null && back.Players[0].Points == sv.Players[0].Points && back.Extra.Length == sv.Extra.Length, $"Oyun saxlanıldı (raund {(sv != null ? sv.Round : 0)}, {(sv != null ? sv.ToBytes().Length : 0)} bayt)");
                    // tərcümə: hər açarın türkcəsi var
                    var noTr = Loc.Keys.Where(k => !LocTr.Texts.ContainsKey(k)).ToArray();
                    Check(noTr.Length == 0, $"Türkcə mətnlər ({LocTr.Texts.Count})" + (noTr.Length > 0 ? " - çatmır: " + string.Join(", ", noTr.Take(12)) : ""));
                    var z0 = ZombieAI.Active.FirstOrDefault(z => !z.IsDead);
                    if (z0 != null)
                    {
                        Debug.Log($"[BQ-TEST] Zombi: faza {z0.Phase.Value}, sürət {z0.Gait.Value}, oyunçuya {Vector3.Distance(z0.transform.position, ph.transform.position):0.0} m");
                        var an = z0.GetComponentInChildren<Animator>();
                        var vis = z0.transform.Find("Visual");
                        if (an != null && an.runtimeAnimatorController != null)
                        {
                            var ci = an.GetCurrentAnimatorClipInfo(0);
                            Debug.Log($"[BQ-TEST] Zombi animator: {an.runtimeAnimatorController.name}, klip {(ci.Length > 0 && ci[0].clip ? ci[0].clip.name : "-")}, " +
                                      $"AnimSpeed {an.GetFloat("AnimSpeed"):0.00}, NomWalk {an.GetFloat("NomWalk"):0.00}, humanScale {an.humanScale:0.00}, model y {(vis ? vis.localPosition.y : 0f):0.00}");
                        }
                        else Debug.Log("[BQ-TEST] Zombi animator: YOXDUR (primitiv model)");
                        // görünüş: 8 növ, hər biri bir renderer, yüngül mesh, gözlərin yeri məlum, altısı şəhər sakini
                        var models = ArtLibrary.ZombieModels(); var eyeAt = typeof(ZombieVisual).GetField("EyeAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetValue(null) as System.Collections.IDictionary;
                        string bad = string.Join("; ", models.Select(m =>
                        {
                            var sk = m.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMesh != null).ToArray(); long tri = sk.Sum(r => Enumerable.Range(0, r.sharedMesh.subMeshCount).Sum(s => (long)r.sharedMesh.GetIndexCount(s))) / 3;
                            return sk.Length == 1 && tri > 3000 && tri < 16500 && eyeAt != null && eyeAt.Contains(m.name) && sk[0].sharedMaterials.All(x => x != null && x.GetTexture("_BaseMap") != null) ? "" : $"{m.name}: {sk.Length} renderer, {tri} üçbucaq";
                        }).Where(t => t != ""));
                        int townsfolk = models.Count(m => m.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => r.sharedMaterials.Any(x => x != null && x.name.StartsWith("Z_") && x.GetTexture("_BaseMap") != null && x.GetTexture("_BaseMap").name.StartsWith("Z_"))));
                        Check(models.Length == 8 && townsfolk == 6 && bad == "", $"Zombi növləri {models.Length}, sakin {townsfolk} {bad}");
                        var pool = Object.FindObjectsByType<ZombieAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(z => !z.IsBoss).ToArray();
                        Check(pool.Select(z => (z.StyleSeed >> 1) % 3).Distinct().Count() == 3 && pool.Any(z => z.Mirrored) && pool.Any(z => !z.Mirrored), $"Yeriş növləri: {string.Join("/", Enumerable.Range(0, 3).Select(k => pool.Count(z => (z.StyleSeed >> 1) % 3 == k)))}, çevrilmiş {pool.Count(z => z.Mirrored)}/{pool.Length}");
                        // zombilər ağ/solğun görünür: bütün zombi modellərinin materiallarını yaz (diaqnoz)
                        foreach (var zm in ArtLibrary.ZombieModels())
                            foreach (var r in zm.GetComponentsInChildren<Renderer>(true))
                                foreach (var m in r.sharedMaterials)
                                    if (m != null)
                                        Debug.Log($"[BQ-TEST] Zombi materialı {zm.name}/{m.name}: shader {m.shader.name}, " +
                                                  $"baza {(m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") ? m.GetTexture("_BaseMap").name : "YOX")}, " +
                                                  $"rəng {(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "-")}, " +
                                                  $"emissiya {(m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor").ToString() : "yox")}, " +
                                                  $"hamarlıq {(m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : -1f):0.00}, metal {(m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : -1f):0.00}, " +
                                                  $"səth {(m.HasProperty("_Surface") ? m.GetFloat("_Surface") : -1f):0}");
                    }
                    st.Points.Value = 60000;
                    _pointsBefore = st.Points.Value;
                    Use(ph, Interactable.All.OfType<WallBuy>().FirstOrDefault(w => w.WeaponId == Weapons.Simsek));
                    Use(ph, DoorBuy.All.FirstOrDefault());
                    Use(ph, Interactable.All.OfType<PerkMachine>().FirstOrDefault(p => p.Perk == Perks.Revive));
                    Use(ph, GeneratorPoint.All.FirstOrDefault());
                    Use(ph, MysteryBoxSpot.All.FirstOrDefault(b => b.Location == ws.BoxLocation.Value));
                    _step = 3; _mark = T;
                    break;
                }

                case 3 when T - _mark > 2:
                {
                    Check(weap.HasWeapon(Weapons.Simsek), "Divardan silah alındı (Şimşək SMG)");
                    Check(DoorBuy.All.Count == 0 || ws.DoorOpen(DoorBuy.All[0].Index), "Pullu keçid açıldı");
                    Check(Perks.Has(ph.PerkMask.Value, Perks.Revive), "Dirilmə İçkisi alındı (solo 500)");
                    Check(GeneratorPoint.All.Count == 0 || ws.Gen(0) == GenPhase.Capturing, $"Generator işə düşdü ({(GeneratorPoint.All.Count > 0 ? ws.Gen(0).ToString() : "-")})");
                    Check(ws.Box.Value != BoxPhase.Idle, $"Sirli sandıq fırlanır ({ws.Box.Value})");
                    Check(st.Points.Value < _pointsBefore, $"Xal xərcləndi ({_pointsBefore} -> {st.Points.Value})");
                    // ---- xəritənin möcüzə silahı (28 May: Pantoqraf) - zəncirvari ildırım bir neçə zombiyə keçir
                    var wdef = Weapons.Get(Maps.Current.WonderWeapon);
                    if (wdef.Chain > 0)
                    {
                        var alive = ZombieAI.Active.Where(z => z != null && !z.IsDead && !z.IsBoss).Take(4).ToList();
                        Check(wdef.ChainRange > 0f, $"{wdef.Name}: zəncir {wdef.Chain}, məsafə {wdef.ChainRange} m");
                        if (alive.Count >= 2)
                        {
                            var basePos = MapMarkers.RoutePoint(0.05f);                       // başlanğıc meydanın ortası: açıq yer (dükan divarının arxasına düşməsin)
                            for (int i = 0; i < alive.Count; i++) alive[i].ServerRelocate(basePos + Vector3.right * (i - 1.5f) * 1.3f, null);
                            int dead0 = alive.Count(z => z.IsDead);
                            Combat.ServerChain(alive[0], wdef.Chain, wdef.ChainRange, 1e9f, ph.OwnerClientId);
                            int chained = alive.Count(z => z.IsDead) - dead0;
                            Check(chained >= 1, $"{wdef.Name} ildırımı zəncirlə keçdi ({chained} zombi)");
                        }
                    }
                    _killsBefore = st.Kills.Value;
                    int before = st.Points.Value;
                    KillAll(ph.OwnerClientId, HitZone.Head);
                    Check(st.Kills.Value > _killsBefore, $"Öldürmələr sayıldı ({st.Kills.Value})");
                    Check(st.Headshots.Value > 0, "Baş zərbələri sayıldı");
                    Check(st.Points.Value - before >= GameConfig.KillHead, $"Baş öldürmə xalı ({st.Points.Value - before})");
                    // bütün generatorları yandır -> içki və gücləndirici
                    for (int i = 0; i < ws.GenState.Count; i++) { ws.GenState[i] = (byte)GenPhase.On; ws.GenProgress[i] = 1f; }
                    _step = _quick ? 8 : 4; _mark = T;
                    break;
                }

                case 4 when T - _mark > 1:
                    Check(ws.AllGeneratorsOn, "Güc bərpa olundu");
                    Use(ph, Interactable.All.OfType<PerkMachine>().FirstOrDefault(p => p.Perk == Perks.Armor));
                    Use(ph, Object.FindFirstObjectByType<UpgradeForge>());          // əldəki silah: Şimşək
                    if (ws.Boards.Count > 0) ws.ServerTearBoard(0);
                    _step = 5; _mark = T;
                    break;

                case 5 when T - _mark > 1.5:
                    Check(Perks.Has(ph.PerkMask.Value, Perks.Armor) && ph.MaxHp.Value > 200, "Zireh İçkisi alındı (generatorla)");
                    Check(ws.Pap.Value != PapPhase.Idle, $"Gücləndirici işləyir ({ws.Pap.Value})");
                    if (BarricadeWindow.All.Count > 0)
                    {
                        int b0 = ws.BoardsAt(0);
                        Use(ph, BarricadeWindow.All[0]);
                        Check(ws.BoardsAt(0) > b0, $"Barrikada bərpa olundu ({b0} -> {ws.BoardsAt(0)})");
                    }
                    gs.SpawnPickup(PickupType.PowerUp, PowerUpKind.InstaKill, ph.transform.position, ulong.MaxValue);
                    _step = 6; _mark = T;
                    break;

                case 6 when T - _mark > 4:
                    Check(ws.Pap.Value == PapPhase.Ready, $"Gücləndirmə hazırdır ({ws.Pap.Value})");
                    Use(ph, Object.FindFirstObjectByType<UpgradeForge>());
                    Check(gs.InstaKillActive, "Ani Ölüm power-up-ı götürüldü");
                    _step = 7; _mark = T;
                    break;

                case 7 when T - _mark > 1.5:
                    Check(weap.IsUpgraded(Weapons.Simsek), "Silah gücləndirildi");
                    // ---- Easter egg: möhürlər
                    Check(EggSeal.All.Count == GameConfig.SealCount && EggRitual.Instance != null, $"Möhürlər ({EggSeal.All.Count}) və ritual nöqtəsi");
                    if (EggSeal.All.Count > 0) Use(ph, EggSeal.All[0]);
                    _step = 20; _mark = T;
                    break;

                case 20 when T - _mark > 0.5:
                {
                    if (EggSeal.All.Count == 0) { _step = 23; break; }
                    Check(ws.Seal(0) == SealPhase.Collecting, $"Möhür oyandı ({ws.Seal(0)})");
                    for (int i = 0; i < GameConfig.SealSoulsNeeded; i++) ws.ServerZombieDied(EggSeal.All[0].transform.position + Vector3.right);
                    Check(ws.Seal(0) == SealPhase.Full, $"Möhür ruhla doldu ({ws.SoulsOf(0)})");
                    Use(ph, EggSeal.All[0]);
                    _step = 21; _mark = T;
                    break;
                }

                case 21 when T - _mark > 0.5:
                    Check(ws.Seal(0) == SealPhase.Taken, $"Möhür götürüldü ({ws.Seal(0)})");
                    for (int i = 1; i < ws.SealState.Count; i++) ws.SealState[i] = (byte)SealPhase.Taken;
                    Use(ph, EggRitual.Instance);
                    _step = 22; _mark = T;
                    break;

                case 22 when T - _mark > 0.5:
                    Check(ws.RitualStarted && gs.EggStage.Value == 3, $"Ritual başladı (mərhələ {gs.EggStage.Value})");
                    ws.ServerSetRitualEnd(nm.ServerTime.Time + 600);          // raund 2-də bitiriləcək
                    _step = 23; _mark = T;
                    break;

                case 23:
                {
                    // ---- boss: kilidləmə, kilidi açma, kaska
                    _boss = gs.Spawner.SpawnBoss(gs.Round.Value);
                    Check(_boss != null && _boss.IsBoss && _boss.Helmet.Value, "Boss (Qala Keşikçisi) doğuldu");
                    var machine = Interactable.All.OfType<PerkMachine>().FirstOrDefault(p => p.Perk == Perks.Speed);
                    if (_boss != null && machine != null)
                    {
                        TeleportLocal(ph, MapMarkers.RoutePoint(0.01f) + Vector3.up * 0.2f);
                        _boss.ServerRelocate(machine.transform.position + machine.transform.forward * 2f, null);
                        _boss.ServerForceLockRun(); _bossAt = Time.time;
                    }
                    _step = 24; _mark = T;
                    break;
                }

                case 24 when ws.Locked.Count > 0 || T - _mark > 25 && (Time.time - _bossAt > 20f || T - _mark > 60):
                {
                    Check(ws.Locked.Count > 0, $"Boss obyekt kilidlədi ({ws.Locked.Count})" + (ws.Locked.Count > 0 || _boss == null ? "" : $" mövqe {_boss.transform.position}, mərhələ {_boss.Phase.Value}, hədəf {_boss.LockTargetName}, oyunçuya {Vector3.Distance(_boss.transform.position, ph.transform.position):0.0} m, oyun vaxtı {Time.time - _bossAt:0.0} s"));
                    if (ws.Locked.Count > 0)
                    {
                        var it = Interactable.ById(ws.Locked[0]);
                        int before = st.Points.Value;
                        Use(ph, it);
                        Check(it != null && !it.IsLocked && before - st.Points.Value == GameConfig.BossUnlockCost, $"Kilid açıldı ({before} -> {st.Points.Value})");
                    }
                    if (_boss != null && !_boss.IsDead)
                    {
                        Combat.DamageZombie(_boss, 10f, ph.OwnerClientId, HitZone.Head, DamageKind.Bullet);
                        Check(_boss.Health > _boss.MaxHealth - 10f + 0.01f, "Kaska baş zərbəsini udur");
                        Combat.DamageZombie(_boss, 1e9f, ph.OwnerClientId, HitZone.Head, DamageKind.Bullet);
                    }
                    _step = 25; _mark = T;
                    break;
                }

                case 24:
                    KillAll(ph.OwnerClientId, HitZone.Torso);       // gözləyərkən adi zombilər oyunçunu yıxmasın
                    break;

                case 25 when T - _mark > 1:
                    Check(_boss != null && _boss.IsDead && !gs.BossActive.Value, "Boss öldürüldü");
                    _step = 8; _mark = T;
                    break;

                case 8:
                    KillAll(ph.OwnerClientId, HitZone.Torso);
                    if (gs.State.Value == GameState.RoundBreak && gs.Round.Value >= 1)
                    {
                        Check(true, "Raund təmizləndi -> raund arası");
                        _step = 9; _mark = T;
                    }
                    else if (T - _mark > 70) { Check(false, $"Raund bitmədi (state={gs.State.Value}, qalan={gs.ZombiesLeft.Value})"); _step = 9; _mark = T; }
                    break;

                case 9 when gs.State.Value == GameState.RoundActive && gs.Round.Value >= 2:       // ritual zamanı raund 1 bitmiş ola bilər: onda bu, 3-cüdür
                    Check(true, $"Növbəti raund başladı ({gs.Round.Value})");
                    Check(weap.Lethal.Value >= GameConfig.StartGrenades, $"Qumbaralar ({weap.Lethal.Value})");
                    if (_quick) { Finish("tamamlandı (qısa)"); break; }
                    _step = 40; _mark = T;
                    break;

                // ---- fasilə (solo): vaxt dayanır, zombilər yerində qalır, şəbəkə son tarixləri sürüşür
                case 40 when T - _mark > 2:
                {
                    var zs = ZombieAI.Active.Where(z => z != null && !z.IsDead).ToArray();
                    _zpos = zs.Select(z => z.transform.position).ToArray();
                    gs.InstaKillUntil.Value = nm.ServerTime.Time + 30.0; _ik0 = gs.InstaKillUntil.Value;
                    var pm = Object.FindFirstObjectByType<BakuQuarantine.UI.PauseMenu>();
                    if (pm != null) pm.Open();
                    Debug.Log($"[BQ-TEST] Fasilə menyusu: {(pm != null ? "var" : "yox")}, solo={RelayManager.Instance != null && RelayManager.Instance.IsSolo}, zombi {zs.Length}");
                    if (!GamePause.Paused) GamePause.Set(true, nm.ServerTime.Time);
                    _step = 41; _mark = T;
                    break;
                }
                case 41 when T - _mark > 1.5:
                {
                    Check(GamePause.Paused && Time.timeScale == 0f, $"Fasilə: vaxt dayandı (timeScale {Time.timeScale})");
                    var zs = ZombieAI.Active.Where(z => z != null && !z.IsDead).ToArray();
                    float moved = 0f;
                    for (int i = 0; i < Mathf.Min(zs.Length, _zpos.Length); i++) moved = Mathf.Max(moved, Vector3.Distance(zs[i].transform.position, _zpos[i]));
                    Check(zs.Length == 0 || moved < 0.05f, $"Fasilədə zombilər yerində ({moved:0.000} m)");
                    var pm = Object.FindFirstObjectByType<BakuQuarantine.UI.PauseMenu>();
                    if (pm != null) pm.Close();
                    if (GamePause.Paused) GamePause.Set(false, 0);
                    Check(gs.InstaKillUntil.Value - _ik0 > 1.2, $"Fasilə müddəti son tarixə əlavə olundu (+{gs.InstaKillUntil.Value - _ik0:0.0} s)");
                    _step = 42; _mark = T;
                    break;
                }
                case 42 when T - _mark > 0.5:
                    Check(!GamePause.Paused && Time.timeScale == 1f, "Fasilə bitdi, vaxt bərpa olundu");
                    gs.InstaKillUntil.Value = 0;
                    weap.GrantWeaponRpc(Weapons.Xezer, false);
                    _step = 43; _mark = T;
                    break;

                // ---- Xəzər AR (Asset Store AKM): görünüş modeli teksturalı, atəş zombiyə dəyir; qumbara modeli
                case 43 when T - _mark > 1.5:
                {
                    Check(weap.HasWeapon(Weapons.Xezer), "Xəzər AR verildi");
                    var ctrl = ph.GetComponent<MobileFPSController>();
                    var cam = ctrl != null ? ctrl.Cam : null;
                    var vm = cam != null ? cam.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Viewmodel_xezer") : null;
                    var tex = vm != null ? vm.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null && m.HasProperty("_BaseMap"))
                                            .Select(m => m.GetTexture("_BaseMap")).FirstOrDefault(t => t != null) : null;
                    Check(vm != null, "Xəzər AR görünüş modeli var");
                    Check(tex != null, $"AKM teksturası: {(tex != null ? tex.name : "yox")}");
                    if (vm != null)
                    {
                        // ölçü görünüş modelinin öz oxlarında (kamera əyiləndə dünya AABB-si yanlış nəticə verirdi)
                        bool anyB = false; var bl = new Bounds();
                        foreach (var mf in vm.GetComponentsInChildren<MeshFilter>())
                        {
                            if (mf.sharedMesh == null) continue;
                            var mb = mf.sharedMesh.bounds;
                            for (int c = 0; c < 8; c++)
                            {
                                var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                                var lp = vm.InverseTransformPoint(mf.transform.TransformPoint(corner));
                                if (!anyB) { bl = new Bounds(lp, Vector3.zero); anyB = true; } else bl.Encapsulate(lp);
                            }
                        }
                        var lb = bl.size;
                        Debug.Log($"[BQ-TEST] AKM görünüş ölçüsü (kamera oxlarında): {Mathf.Abs(lb.x):0.00} x {Mathf.Abs(lb.y):0.00} x {Mathf.Abs(lb.z):0.00} m");
                        Check(Mathf.Abs(lb.z) > 0.5f && Mathf.Abs(lb.z) > Mathf.Abs(lb.x) * 2f, "AKM lüləsi irəli baxır");
                    }
                    _target = ZombieAI.Active.FirstOrDefault(z => z != null && !z.IsDead && !z.IsBoss);
                    if (_target != null && cam != null)
                    {
                        var f = cam.transform.forward; f.y = 0; f.Normalize();
                        for (int a = 0; a < 12 && Physics.SphereCast(cam.transform.position, 0.5f, f, out _, 6f, Layers.EnvMask, QueryTriggerInteraction.Ignore); a++) f = Quaternion.Euler(0, 30f, 0) * f;      // divar və əşya arada qalmasın
                        var p = ph.transform.position + f * 5f;
                        _target.ServerRelocate(p, null);
                        _target.transform.rotation = Quaternion.LookRotation(-f);
                        cam.transform.rotation = Quaternion.LookRotation((p + Vector3.up * 1.3f) - cam.transform.position);
                        _hp0 = _target.Health;
                    }
                    _step = 44; _mark = T;
                    break;
                }
                case 44 when T - _mark > 1.8:          // zombi yerdən tam çıxsın (qalxarkən vuruş zonaları yerin altındadır)
                {
                    var shoot = typeof(WeaponSystem).GetMethod("Shoot", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    var d = Weapons.Get(Weapons.Xezer);
                    var cam2 = ph.GetComponent<MobileFPSController>()?.Cam;
                    if (_target != null && cam2 != null)            // nişan: zombinin sinəsinə (kontroller kameranı hər kadr yeniləyir)
                        cam2.transform.rotation = Quaternion.LookRotation((_target.transform.position + Vector3.up * 1.3f) - cam2.transform.position);
                    if (_target != null && shoot != null)
                        for (int i = 0; i < 6 && !_target.IsDead; i++) shoot.Invoke(weap, new object[] { d, false, 0 });
                    var thr = typeof(WeaponSystem).GetMethod("Throw", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    if (thr != null) thr.Invoke(weap, new object[] { ThrowableKind.Frag, 2.5f, false });
                    _step = 45; _mark = T;
                    break;
                }
                case 45 when T - _mark > 0.6:
                {
                    Check(_target == null || _target.IsDead || _target.Health < _hp0, $"Xəzər AR güllələri zombiyə dəydi ({_hp0:0} -> {(_target != null ? _target.Health : 0):0})");
                    var th = Object.FindObjectsByType<Throwable>(FindObjectsSortMode.None).FirstOrDefault();
                    Check(th != null, "Qumbara atıldı");
                    if (th != null)
                    {
                        int rends = th.GetComponentsInChildren<Renderer>().Count(r => r.enabled);
                        Debug.Log($"[BQ-TEST] Qumbara: görünən hissə {rends}, uşaqlar: {string.Join(",", th.GetComponentsInChildren<Transform>().Take(6).Select(t => t.name))}");
                        Check(rends >= 1, "Qumbaranın modeli görünür");
                    }
                    _step = 46; _mark = T;
                    break;
                }
                case 46 when T - _mark > 3.5:          // qumbara partlayandan sonra: havaya atılma və parçalanma
                {
                    int pushed = ZombieAI.Active.Count(z => z != null && z.IsDead && z.DeathPush.Value != Vector3.zero);
                    int gibbed = ZombieAI.Active.Count(z => z != null && z.Lost.Value != 0);
                    Debug.Log($"[BQ-TEST] Partlayış: atılan cəsəd {pushed}, aktiv ragdoll {RagdollKit.Active}, parçalanmış zombi {gibbed}");
                    weap.GrantClaymoreRpc(); weap.GrantSemtexRpc(); weap.GrantTacticalKindRpc(1, 1);
                    _step = 47; _mark = T;
                    break;
                }
                case 47 when T - _mark > 1:            // avadanlıq: Claymore, Semtex, EMP
                {
                    Check(weap.HasClaymore.Value && weap.Mines.Value == GameConfig.MaxMines, $"Claymore alındı (mina {weap.Mines.Value})");
                    Check(weap.LethalKind.Value == 1, "Semtex alındı");
                    Check(weap.TacticalKind.Value == 1 && weap.Tactical.Value > 0, "EMP verildi");
                    var bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                    typeof(WeaponSystem).GetMethod("PlaceMine", bf)?.Invoke(weap, null);
                    typeof(WeaponSystem).GetMethod("Throw", bf)?.Invoke(weap, new object[] { ThrowableKind.Semtex, GameConfig.SemtexFuse, false });
                    typeof(WeaponSystem).GetMethod("Throw", bf)?.Invoke(weap, new object[] { ThrowableKind.Emp, GameConfig.EmpFuse, false });
                    _step = 48; _mark = T;
                    break;
                }
                case 48 when T - _mark > 0.8:
                {
                    Check(Throwable.ActiveMines.Count > 0, $"Mina yerə qoyuldu ({Throwable.ActiveMines.Count})");
                    // xüsusi düşmənlər: hər növü bir zombiyə tətbiq et, server davranışı xətasız işləsin
                    var zs = ZombieAI.Active.Where(z => z != null && !z.IsDead && !z.IsBoss).Take(3).ToArray();
                    for (int i = 0; i < zs.Length; i++) zs[i].ServerMakeSpecial((byte)(i + 1));
                    Debug.Log($"[BQ-TEST] Xüsusi düşmənlər tətbiq olundu: {zs.Length} (menyu ayarı: {GameSettings.SpecialEnemies})");
                    var kinds = Object.FindObjectsByType<Throwable>(FindObjectsSortMode.None).Select(t => t.Kind.Value.ToString()).ToArray();
                    Debug.Log($"[BQ-TEST] Atılan avadanlıq: {string.Join(", ", kinds)}");
                    // elektrik tələsi: adi zombini zonaya köçür, tələni qısa müddətə işə sal
                    Check(ElectricTrap.All.Count > 0, $"Elektrik tələləri xəritədə ({ElectricTrap.All.Count})");
                    _target = null;
                    if (ElectricTrap.All.Count > 0)
                    {
                        var trap = ElectricTrap.All[0];
                        _target = ZombieAI.Active.FirstOrDefault(z => z != null && !z.IsDead && !z.IsBoss && z.Special.Value == 0);
                        if (_target != null && UnityEngine.AI.NavMesh.SamplePosition(trap.ZoneCenter, out var nh, 3f, UnityEngine.AI.NavMesh.AllAreas))
                            _target.ServerRelocate(nh.position, null);
                        else _target = null;
                        ws.ServerActivateTrap(trap.Index, 3f, 1f);
                    }
                    _specials = zs;
                    _step = 49; _mark = T;
                    break;
                }
                case 49 when T - _mark > 1.2:
                {
                    if (ElectricTrap.All.Count > 0)
                    {
                        Check(ws.TrapActive(ElectricTrap.All[0].Index), "Elektrik tələsi aktivdir");
                        if (_target != null) Check(_target.IsDead, "Tələ zonadakı zombini öldürdü");
                    }
                    // xüsusi düşmənləri öldür: partlayan partlamalıdır (yaxındakı zombilərə də zərər)
                    int alive0 = ZombieAI.Active.Count(z => z != null && !z.IsDead);
                    if (_specials != null) foreach (var z in _specials) if (z != null && !z.IsDead) z.ServerDamage(1e7f, ulong.MaxValue, HitZone.Torso, DamageKind.Bullet);
                    Debug.Log($"[BQ-TEST] Xüsusi düşmənlər öldürüldü: canlı {alive0} -> {ZombieAI.Active.Count(z => z != null && !z.IsDead)}");
                    // silah çeşidi: yeni silahların modelləri, qoşa tapança (gücləndirilmiş Ko-9), elektrik kasteti
                    foreach (var wid in new[] { Weapons.Qobustan, Weapons.Sirvan, Weapons.Lenkeran, Weapons.Susa, Weapons.Xinaliq, Weapons.Hakim, Weapons.Goygol, Weapons.UcanBicaq })
                    {
                        var wd = Weapons.Get(wid);
                        Debug.Log($"[BQ-TEST] Silah {wd.Key}: model {(ArtLibrary.HasImportedView(wd) ? "var" : "YOX")}, sandıqda {(Maps.Current.InBox(wd) ? "bəli" : "xeyr")}");
                    }
                    weap.HasKastet.Value = true;
                    weap.GrantWeaponRpc(Weapons.Ko9, true);
                    _step = 50; _mark = T;
                    break;
                }
                case 50 when T - _mark > 1.0:
                {
                    var cam5 = ph.GetComponent<MobileFPSController>()?.Cam;
                    var leftGun = cam5 != null ? cam5.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "ViewmodelL_ko9") : null;
                    Check(weap.CurrentWeaponId == Weapons.Ko9 && weap.CurrentUpgraded, "Gücləndirilmiş Ko-9 əldə");
                    Check(leftGun != null, "Qoşa tapança: sol əldə ikinci Ko-9");
                    // elektrik kasteti: qarşıya köçürülən zombiyə zərbə (kamera həmin kadrda ona yönəldilir)
                    var zg = ZombieAI.Active.FirstOrDefault(z => z != null && !z.IsDead && !z.IsBoss);
                    if (zg != null && cam5 != null)
                    {
                        var fw = cam5.transform.forward; fw.y = 0; fw.Normalize();
                        zg.ServerRelocate(ph.transform.position + fw * 1.4f, null);
                        cam5.transform.rotation = Quaternion.LookRotation(zg.AimPoint - cam5.transform.position);
                        var knife = typeof(WeaponSystem).GetMethod("TryKnife", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        knife?.Invoke(weap, null);
                        Debug.Log($"[BQ-TEST] Elektrik kasteti zərbəsi: zombi {(zg.IsDead ? "öldü" : "sağ (can " + zg.Health.ToString("0") + ")")}");
                    }
                    _step = 60; _mark = T;                 // oyun mexanikaları: SmokeTest.Rules.cs, sonra 30-a qayıdır
                    break;
                }
                case 9 when T - _mark > 20:
                    Check(false, $"Növbəti raund başlamadı (state={gs.State.Value}, raund {gs.Round.Value})");
                    if (_quick) { Finish("raund 2 yoxdur"); break; }
                    ws.ServerSetRitualEnd(nm.ServerTime.Time + 0.5);
                    _step = 30; _mark = T;
                    break;

                case 30 when T - _mark > 2:
                    Check(gs.State.Value == GameState.Extraction && gs.EggStage.Value == 4, $"Ritual bitdi -> evakuasiya ({gs.State.Value}, mərhələ {gs.EggStage.Value})");
                    ph.ServerDamage(1e6f);
                    _step = 10; _mark = T;
                    break;

                case 10 when T - _mark > 1:
                    Check(ph.IsDowned && ph.SelfReviving.Value, $"Yıxıldı, solo Dirilmə İçkisi işləyir ({ph.Life.Value})");
                    _step = 11; _mark = T;
                    break;

                case 11 when ph.IsAlive || T - _mark > GameConfig.SoloQuickReviveTime + 4:
                    Check(ph.IsAlive, "Özünü diriltdi");
                    Check(ph.PerkMask.Value == 0, "Yıxılanda içkilər itdi");
                    ph.ServerDamage(1e6f);
                    _step = 12; _mark = T;
                    break;

                case 12 when T - _mark > 2:
                    Check(gs.State.Value == GameState.MatchEnded && gs.Result.Value == MatchResult.Defeat, $"Oyun bitdi ({gs.State.Value}/{gs.Result.Value})");
                    Services.Simulate(true);                       // xidmətlər varmış kimi: könüllü video ilə ikinci şans
                    _step = 13; _mark = T;
                    break;

                case 13 when T - _mark > 1.2:
                {
                    var sc = GameStateManager.SecondChance;
                    var btn = Object.FindObjectsByType<BakuQuarantine.UI.MenuEntry>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(b => b.name == "Second");
                    Check(sc != null && btn != null && btn.gameObject.activeSelf, $"İkinci şans təklif olunur ({(sc != null ? "raund " + sc.Round : "surət yoxdur")}, düymə {btn != null && btn.gameObject.activeSelf})");
                    if (sc == null || btn == null) { Finish("tamamlandı (ikinci şans yoxdur)"); break; }
                    _roundWas = sc.Round; _pts = sc.Players[0].Points;
                    btn.OnClick?.Invoke();
                    _step = 14; _mark = T;
                    break;
                }

                // xəritə yenidən yüklənir, matç son raundun əvvəlindən davam edir
                case 14 when T - _mark > 3 && gs != null && ph != null && gs.State.Value == GameState.RoundActive || T - _mark > 60:
                    Check(gs != null && gs.UsedSecondChance && gs.Round.Value == _roundWas, $"Videodan sonra oyun davam edir (raund {(gs != null ? gs.Round.Value : -1)}, gözlənən {_roundWas})");
                    if (gs == null || ph == null || st == null) { Finish("ikinci şans: obyektlər yoxdur"); break; }
                    Check(st.Points.Value == _pts, $"Xal qayıtdı ({st.Points.Value}, gözlənən {_pts})");
                    ph.PerkMask.Value = 0; st.Kills.Value += 12;      // matç sonu videosu üçün öldürmə
                    ph.ServerDamage(1e6f);
                    _step = 15; _mark = T;
                    break;

                case 15 when T - _mark > 3:
                {
                    var again = GameStateManager.SecondChance;
                    if (gs != null && gs.ContinuesUsed < GameConfig.ContinuesPerMatch)
                    {
                        Check(gs.State.Value == GameState.MatchEnded && again != null && again.Continues == gs.ContinuesUsed, $"Video yenə təklif olunur (işlənib {gs.ContinuesUsed}/{GameConfig.ContinuesPerMatch})");
                        if (again == null) { Finish("davam təklif olunmadı"); break; }
                        again.Continues = GameConfig.ContinuesPerMatch - 1;     // sonuncu hüququ yoxla
                        _step = 13; _mark = T;
                        break;
                    }
                    Check(gs != null && gs.State.Value == GameState.MatchEnded && again == null, $"{GameConfig.ContinuesPerMatch} davamdan sonra video təklif olunmur ({(gs != null ? gs.State.Value.ToString() : "yox")})");
                    int bank = Profile.Bank, left = Services.BankAdsLeft;
                    Services.TakeBankBonus();
                    Check(Profile.Bank == Mathf.Min(GameConfig.BankCap, bank + GameConfig.AdBankPoints) && Services.BankAdsLeft == left - 1, $"Bank bonusu ({bank} -> {Profile.Bank}, qalan {Services.BankAdsLeft})");
                    var ev = string.Join(" | ", Services.SimEvents);
                    Check(ev.Contains("match_end") && ev.Contains("match_start") && ev.Contains("ad_reward place continue done 1"), "Statistika hadisələri yazılır");
                    Debug.Log("[BQ-TEST] Hadisələr: " + ev);
                    // matç sonu videosu: öldürmələr rütbəyə ikinci dəfə yazılır
                    var dbl = Object.FindObjectsByType<BakuQuarantine.UI.MenuEntry>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(b => b.name == "Double");
                    _pts = MatchJournal.DoubleLeft; _bonusWas = Profile.RankBonus;
                    Check(_pts > 0 && dbl != null && dbl.gameObject.activeSelf, $"Rütbəyə 2 qat təklif olunur (+{_pts})");
                    if (dbl != null) dbl.OnClick?.Invoke();
                    _step = 16; _mark = T;
                    break;
                }

                case 16 when T - _mark > 1.2:
                    Check(Profile.RankBonus == _bonusWas + _pts && MatchJournal.DoubleLeft == 0, $"Öldürmələr rütbəyə 2 qat yazıldı ({_bonusWas} -> {Profile.RankBonus})");
                    // matçdan əvvəl baxılmış video: yeni oyun +1000 xalla başlayır, bonus bir dəfəlikdir
                    Services.StartBonus = true;
                    if (gs == null) { Finish("oyun obyekti yoxdur"); break; }
                    gs.HostRestart(); _step = 17; _mark = T;
                    break;

                case 17 when T - _mark > 4 && gs != null && st != null && gs.State.Value == GameState.RoundActive || T - _mark > 60:
                {
                    Check(st != null && gs != null && gs.Round.Value == 1 && st.Points.Value == GameConfig.StartPoints + GameConfig.AdStartPoints && !Services.StartBonus,
                        $"Başlanğıc bonusu verildi (xal {(st != null ? st.Points.Value : -1)}, qalıb {Services.StartBonus})");
                    Check(Services.PrivacyText().Contains("AdMob"), "Məxfilik mətni reklamı göstərir");
                    Services.Simulate(false);
                    Check(!Services.PrivacyText().Contains("AdMob") && Services.PrivacyText().Length > 200, "Xidmətsiz məxfilik mətni");
                    Finish("tamamlandı");
                    break;
                }
            }
            if (T > 1080 && _step < 99) Finish("vaxt bitdi");
        }

        static void TeleportLocal(PlayerHealth ph, Vector3 pos)
        {
            var cc = ph.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            ph.transform.position = pos;
            if (cc) cc.enabled = true;
        }

        static void Finish(string why)
        {
            _step = 99;
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            Debug.Log($"[BQ-TEST] Son: {why}. Uğursuz yoxlama: {Fails.Count}, xəta/istisna: {Errors.Count}");
            if (Video) Debug.Log($"[BQ-TEST] Video kadrları: {_frame}");
            if (Video) { try { VfxMagentaCheck(); } catch (System.Exception e) { Debug.Log("[BQ-VFXCHK] alınmadı: " + e.Message); } }
            foreach (var e in Errors.Distinct().Take(25)) Debug.Log("[BQ-TEST] XƏTA " + e);
            foreach (var f in Fails) Debug.Log("[BQ-TEST] UĞURSUZ " + f);
            EditorApplication.isPlaying = false;
            if (_batch)
            {
                int code = (Fails.Count == 0 && Errors.Count == 0) ? 0 : 1;
                EditorApplication.delayCall += () => EditorApplication.Exit(code);
            }
        }
    }
}
