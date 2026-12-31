// Karantin Azərbaycan - "zombi axını" testi: raundlar həqiqi qaydada oynanır, oyunçu bir yerdə dayanır və yalnız yanına gələn zombini öldürür.
// Yoxlanır: birinci zombi vaxtında gəlir, raund bitir, heç bir zombi yolda ilişib qalmır (2026-12-31: 6-cı raundda zombi gəlmədi).
// CI: ci/unity.trigger-də town=1 flow=1 (townmap=may28 - ikinci xəritə)   -executeMethod BakuQuarantine.EditorGame.SmokeTest.RunFlow
using System.Collections.Generic;
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using BakuQuarantine.World;
using BakuQuarantine.Zombies;
using UnityEngine;
using UnityEngine.AI;

namespace BakuQuarantine.EditorGame
{
    public static partial class SmokeTest
    {
        class FlowCase { public string Name; public int Round; public ulong Doors; public Vector3 At; public int Gen = -1; public bool Capture, Resume, High, Prof; }

        const float FlowFirst = 40f, FlowGap = 45f, FlowLimit = 330f, FlowScale = 5f;       // oyun saniyəsi
        static bool _flow, _fSeen; static List<FlowCase> _fc; static int _fi, _fHit; static float _fT0, _fFirst, _fLast, _fGap; static GameStateManager _fOld;

        public static void RunFlow() { _batch = true; _quick = false; _flow = true; _fc = null; Begin(System.Environment.GetEnvironmentVariable("BQ_TOWNMAP") == "may28" ? May28Scene : IcheriScene); }

        static string FlowZombie(ZombieAI z, PlayerHealth ph)
        {
            var a = z.GetComponent<NavMeshAgent>(); var p = z.transform.position;
            float len = WalkLen(p, ph.transform.position);
            return $"{z.name} {p} zona {MapMarkers.ZoneOf(p)}, {z.Phase.Value}/{z.Gait.Value}/{z.Act.Value}, düz {Vector3.Distance(p, ph.transform.position):0} m, yol {(len < 0 ? "YOXDUR" : len.ToString("0") + " m")}, " +
                   $"agent {(a.enabled ? (a.isOnNavMesh ? a.pathStatus + (a.isStopped ? " dayanıb" : "") + $" v {a.velocity.magnitude:0.0} hədəf {a.destination}" : "NavMesh-də DEYİL") : "sönük")}, pəncərə {(z.Window != null ? z.Window.Index + " taxta " + WorldState.Instance.BoardsAt(z.Window.Index) : "-")}, id {z.GetInstanceID()}";
        }

        static void FlowCases(WorldState ws)
        {
            _fc = new List<FlowCase>();
            var spawn = MapMarkers.First("PlayerSpawn_1").position;
            for (int r = 1; r <= 7; r++) _fc.Add(new FlowCase { Name = "başlanğıc, qapılar bağlı", Round = r, Doors = 0, At = spawn });
            // zombilərin yarısı generatora gedir, qalanı oyunçuya: heç bir generator axını kəsməməlidir
            for (int g = 0; g < GeneratorPoint.All.Count; g++) _fc.Add(new FlowCase { Name = $"generatora hücum {g}", Round = 11, Doors = ulong.MaxValue, At = spawn, Gen = g });
            for (int g = 0; g < GeneratorPoint.All.Count; g++) _fc.Add(new FlowCase { Name = $"yarımçıq generator {g}", Round = 6, Doors = ulong.MaxValue, At = spawn, Gen = g, Capture = true });
            var spots = Interactable.All.Where(i => !(i is BarricadeWindow) && !(i is DoorBuy) && i.isActiveAndEnabled)
                .Select(i => (i.name, at: i.transform.position + i.transform.forward * 1.2f)).Where(s => NavMesh.SamplePosition(s.at, out _, 1.2f, NavMesh.AllAreas)).ToList();
            // qapılar sıra ilə açılır, oyunçu təzə açılan zonadadır
            ulong mask = 0; int reach = WorldState.ZoneBit(1);
            foreach (var d in DoorBuy.All.OrderBy(d => d.Index))
            {
                mask |= 1UL << d.Index; int z = (reach & WorldState.ZoneBit(d.ZoneB)) == 0 ? d.ZoneB : d.ZoneA; reach |= WorldState.ZoneBit(d.ZoneA) | WorldState.ZoneBit(d.ZoneB);
                var s = spots.Where(x => MapMarkers.ZoneOf(x.at) == z).OrderByDescending(x => (x.at - d.transform.position).sqrMagnitude).FirstOrDefault();
                if (s.name != null) _fc.Add(new FlowCase { Name = $"qapı 0-{d.Index} açıq, zona {z}, {s.name}", Round = 6, Doors = mask, At = s.at });
            }
            // hamısı açıq: hər zonada bir-birindən uzaq üç yer
            foreach (var g in spots.GroupBy(s => MapMarkers.ZoneOf(s.at)).OrderBy(g => g.Key))
            {
                var pick = new List<(string name, Vector3 at)> { g.First() };
                while (pick.Count < 3 && pick.Count < g.Count()) pick.Add(g.OrderByDescending(s => pick.Min(p => (p.at - s.at).sqrMagnitude)).First());
                foreach (var s in pick) _fc.Add(new FlowCase { Name = $"hamısı açıq, zona {g.Key}, {s.name}", Round = 6, Doors = ulong.MaxValue, At = s.at });
            }
            // oyunçu NavMesh-dən kənarda, 6 m hündürdə durub: zombi yenə doğulmalıdır (gəlib altında dayanır)
            _fc.Add(new FlowCase { Name = "oyunçu çatılmaz yerdə", Round = 6, Doors = ulong.MaxValue, At = spawn, High = true });
            _fc.Add(new FlowCase { Name = "prosessorun yükü", Round = 10, Doors = ulong.MaxValue, At = spawn, High = true, Prof = true });
            // saxlanmış oyundan davam: xəritə yenidən yüklənir, hovuz və axın işləməlidir
            for (int r = 6; r <= 8; r++) _fc.Add(new FlowCase { Name = "davam", Round = r, Doors = ulong.MaxValue, At = spawn, Resume = true });
        }

        /// <summary>Hər doğulma yerindən oyunçuya tam yol varmı (açıq qapılarla).</summary>
        static void FlowReach(WorldState ws, string what)
        {
            var sp = MapMarkers.First("PlayerSpawn_1").position; int reach = ws.ReachMask(), n = 0; var bad = new List<string>();
            foreach (var t in MapMarkers.Find("ZombieSpawn_"))
            {
                int z = MapMarkers.ZoneOf(t.position); if ((reach & WorldState.ZoneBit(z)) == 0) continue;
                n++; if (!NavMesh.SamplePosition(t.position, out var h, 4f, NavMesh.AllAreas) || WalkLen(h.position, sp) < 0f) bad.Add($"{t.name} zona {z} {t.position}");
            }
            foreach (var w in BarricadeWindow.All)
            {
                if ((reach & WorldState.ZoneBit(w.Zone)) == 0 || w.Outside == null) continue;
                n++; if (w.Inside == null || WalkLen(w.Inside.position, sp) < 0f) bad.Add($"pəncərə {w.Index} zona {w.Zone} {(w.Inside != null ? w.Inside.position : w.transform.position)}");
            }
            Check(bad.Count <= n / 20, $"Axın: {what} - {n} doğulma yeri, yolsuz {bad.Count} (belə yer seçilmir)" + (bad.Count > 0 ? ": " + string.Join("; ", bad) : ""));
        }

        static void TickFlow(PlayerHealth ph, GameStateManager gs, WorldState ws)
        {
            if (T > 1560) { Time.timeScale = 1f; Finish("axın testi: vaxt bitdi, " + _fi + "/" + (_fc?.Count ?? 0)); return; }
            if (ph == null || gs == null || ws == null || T < 8) return;
            if (ph.IsAlive) ph.Hp.Value = ph.MaxHp.Value;
            if (_fc == null)
            {
                ZombieAI.Quirks = true; ZombieAI.RiseScale = 1f; FlowCases(ws); _fi = -1; _step = 1;
                Debug.Log($"[BQ-TEST] Axın: {_fc.Count} hal, qapı {string.Join(", ", DoorBuy.All.Select(d => $"{d.Index}:{d.ZoneA}-{d.ZoneB}"))}, doğulma nöqtəsi {string.Join(",", MapMarkers.Find("ZombieSpawn_").Select(t => MapMarkers.ZoneOf(t.position)))}, pəncərə {string.Join(",", BarricadeWindow.All.Select(w => w.Zone))}");
                FlowReach(ws, "qapılar bağlı");
            }
            switch (_step)
            {
                case 1:                                                                       // növbəti hal
                    if (++_fi >= _fc.Count) { Time.timeScale = 1f; Finish("axın testi tamamlandı"); return; }
                    Time.timeScale = 1f;
                    if (_fc[_fi].Resume)
                    {
                        if (!_fc[_fi - 1].Resume) { gs.Spawner.ServerClear(); gs.Round.Value = _fc[_fi].Round - 1; gs.State.Value = GameState.RoundBreak; gs.StateEnd.Value = 0; _step = 5; } else { _fc[_fi].At = ph.transform.position; _step = 3; }
                        _mark = T; break;
                    }
                    gs.Spawner.ServerClear(); gs.State.Value = GameState.RoundBreak; gs.StateEnd.Value = gs.NetworkManager.ServerTime.Time + 600;
                    ws.DoorMask.Value = _fc[_fi].Doors; ws.ContestedGen.Value = -1;
                    for (int i = 0; i < ws.GenState.Count; i++) ws.GenState[i] = (byte)GenPhase.Off;
                    for (int i = 0; i < BarricadeWindow.All.Count; i++) while (ws.BoardsAt(i) < GameConfig.BoardsPerWindow && ws.ServerRepairBoard(i, null)) { }
                    _step = 2; _mark = T; break;
                case 2 when T - _mark > 1.5:                                                  // qapıların NavMesh kəsikləri yeniləndi
                {
                    var c = _fc[_fi];
                    if (c.Doors == ulong.MaxValue && _fc[_fi - 1].Doors != ulong.MaxValue && c.Gen == 0) FlowReach(ws, "qapılar açıq");
                    var at = c.At; if (NavMesh.SamplePosition(at, out var h, 2f, NavMesh.AllAreas)) at = h.position;
                    c.At = at; TeleportLocal(ph, at + Vector3.up * 0.1f); Physics.SyncTransforms();
                    if (c.Gen >= 0 && !c.Capture) { ws.GenState[c.Gen] = (byte)GenPhase.On; ws.GenProgress[c.Gen] = 1f; }
                    gs.Round.Value = c.Round - 1; gs.StateEnd.Value = 0; _fT0 = -1f; _step = 3; _mark = T; break;
                }
                case 3 when gs.State.Value == GameState.RoundActive:
                {
                    var c = _fc[_fi];
                    if (c.Capture) { ws.GenState[c.Gen] = (byte)GenPhase.Capturing; ws.GenProgress[c.Gen] = 0.3f; gs.Spawner.FocusTarget = GeneratorPoint.All[c.Gen].transform; }      // oyunçu işə salıb gedib
                    else if (c.Gen >= 0) for (int k = 0; k < 200 && ws.ContestedGen.Value < 0; k++) ws.ServerMaybeStartContest(c.Round);
                    Time.timeScale = c.Gen >= 0 ? 2f : FlowScale;                             // hücumun vaxtı şəbəkə saatı ilə gedir
                    _fT0 = _fLast = Time.time; _fFirst = -1f; _fGap = 0f; _fHit = 0; _fSeen = false; _step = 4; break;
                }
                case 3 when T - _mark > 20: Check(false, $"Axın: raund {_fc[_fi].Round} başlamadı ({gs.State.Value})"); _step = 1; break;
                case 4:
                {
                    var c = _fc[_fi]; float t = Time.time - _fT0;
                    if ((ph.transform.position - c.At).sqrMagnitude > 4f) TeleportLocal(ph, c.At + Vector3.up * 0.1f);
                    foreach (var z in ZombieAI.Active.ToArray())
                    {
                        if (z == null || z.IsDead || z.Phase.Value != ZombiePhase.Chasing || Vector3.Distance(z.transform.position, ph.transform.position) > 2f) continue;
                        if (_fFirst < 0f) _fFirst = t; else _fGap = Mathf.Max(_fGap, Time.time - _fLast);
                        _fLast = Time.time; _fHit++;
                        if (_fHit % 3 == 1) z.ServerExplosionDeath(z.transform.position + Vector3.right, 2f);
                        Combat.DamageZombie(z, 1e7f, ph.OwnerClientId, HitZone.Torso, _fHit % 3 == 1 ? DamageKind.Explosive : _fHit % 3 == 2 ? DamageKind.Melee : DamageKind.Bullet);
                    }
                    if (c.High)
                    {
                        TeleportLocal(ph, c.At + Vector3.up * 6f);
                        if (t < 45f) break;
                        if (c.Prof) { if (CpuProfile(gs)) _step = 1; break; }
                        int near = ZombieAI.Active.Count(z => z != null && !z.IsDead && Vector3.Distance(Vector3.Scale(z.transform.position, new Vector3(1, 0, 1)), Vector3.Scale(c.At, new Vector3(1, 0, 1))) < 12f);
                        Check(gs.Spawner.Alive >= 8 && near >= 2, $"Axın: oyunçu çatılmaz yerdə - {t:0} s-də {gs.Spawner.Alive} zombi doğuldu, {near} yaxınlaşıb");
                        _step = 1; break;
                    }
                    if (!_fSeen && _fFirst < 0f && t > FlowFirst + 5f)
                    {
                        _fSeen = true;
                        Debug.Log($"[BQ-TEST] Axın: {t:0} s-dir heç kim gəlməyib, sırada {gs.Spawner.ToSpawn}, sağ {gs.Spawner.Alive}, hədəf {gs.Spawner.FocusTarget}, oyunçu {ph.transform.position} IsTargetable {ph.IsTargetable}");
                        foreach (var z in ZombieAI.Active) if (z != null && !z.IsDead) Debug.Log("[BQ-TEST]    " + FlowZombie(z, ph));
                    }
                    bool done = gs.State.Value != GameState.RoundActive;
                    if (!done && t < FlowLimit) break;
                    string s = $"Axın: raund {c.Round}, {c.Name}: birinci {(_fFirst < 0 ? "GƏLMƏDİ" : _fFirst.ToString("0") + " s")}, ən uzun boşluq {_fGap:0} s, gələn {_fHit}, {(done ? "bitdi" : "BİTMƏDİ")} {t:0} s, hovuz {gs.GetComponent<ZombiePool>().FreeCount}+{ZombieAI.Active.Count}";
                    Check(done && _fFirst >= 0f && _fFirst <= FlowFirst + (c.Gen >= 0 ? 15f : 0f) && _fGap <= FlowGap && gs.GetComponent<ZombiePool>().FreeCount + ZombieAI.Active.Count >= GameConfig.PoolSize, s);
                    if (!done) foreach (var z in ZombieAI.Active) if (z != null && !z.IsDead) Debug.Log("[BQ-TEST]    qaldı: " + FlowZombie(z, ph));
                    _step = 1; break;
                }
                case 5 when gs.State.Value == GameState.RoundActive && gs.Round.Value == _fc[_fi].Round:       // raundun ortasında yaddaşa yaz, xəritəni yenidən yüklə
                {
                    var snap = gs.Capture();
                    if (snap == null) { Check(false, "Axın: oyun saxlanmadı"); _fi = _fc.Count; _step = 1; break; }
                    GameStateManager.PendingResume = BakuQuarantine.Core.MatchSnapshot.From(snap.ToBytes()); GameStateManager.ExpectedPlayers = 1;
                    RelayManager.SelectedMap = Maps.ByKey(snap.Map).Id;                        // UseSecondChance kimi
                    _fOld = gs; gs.HostRestart(); _step = 6; _mark = T; break;
                }
                case 5 when T - _mark > 20: Check(false, "Axın: davam üçün raund başlamadı"); _fi = _fc.Count; _step = 1; break;
                case 6 when gs != _fOld && gs.IsSpawned && ph.IsAlive:
                    Check(gs.Round.Value >= _fc[_fi].Round - 1, $"Axın: saxlanmış oyun açıldı (raund {gs.Round.Value + 1})"); _fc[_fi].At = ph.transform.position; _step = 3; _mark = T; break;
                case 6 when T - _mark > 90: Check(false, "Axın: saxlanmış oyun açılmadı"); _fi = _fc.Count; _step = 1; break;
            }
        }

        // ---- prosessorun yükü: sürü ayaq üstə, 8 saniyə normal sürətlə. Hansı skript və sistem nə qədər vaxt aparır (telefonu qızdıran ikinci hissə).
        static List<UnityEngine.Profiling.Recorder> _rec; static List<string> _recName; static double[] _recSum; static int _recN; static float _recAt; static double _recDt; static Unity.Profiling.ProfilerRecorder _recGc; static double _recGcSum;
        static bool CpuProfile(GameStateManager gs)
        {
            if (_rec == null)
            {
                Time.timeScale = 1f; _rec = new List<UnityEngine.Profiling.Recorder>(); _recName = new List<string>(); var names = new List<string>(); UnityEngine.Profiling.Sampler.GetNames(names);
                foreach (var n in names.Distinct())
                {
                    if (!(n.EndsWith("Update()") || n.Contains("Update() [Invoke]") || n.StartsWith("Physics.") || n.StartsWith("Animators.") || n.StartsWith("Animator.") || n.StartsWith("NavMesh") || n.StartsWith("Canvas.") || n.StartsWith("UGUI.") || n.StartsWith("UIEvents.") || n.StartsWith("ParticleSystem.") || n == "PlayerLoop" || n == "BehaviourUpdate" || n == "LateBehaviourUpdate" || n == "FixedBehaviourUpdate" || n.StartsWith("GC.") || n.StartsWith("MeshSkinning"))) continue;
                    var rr = UnityEngine.Profiling.Recorder.Get(n); if (!rr.isValid) continue; rr.enabled = true; _rec.Add(rr); _recName.Add(n);
                }
                _recSum = new double[_rec.Count]; _recN = 0; _recDt = 0; _recGcSum = 0; _recAt = Time.realtimeSinceStartup; _recGc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame"); return false;
            }
            _recN++; _recDt += Time.unscaledDeltaTime; _recGcSum += _recGc.LastValue; for (int i = 0; i < _rec.Count; i++) _recSum[i] += _rec[i].elapsedNanoseconds / 1e6;
            if (Time.realtimeSinceStartup - _recAt < 8f) return false;
            Debug.Log($"[BQ-TEST] Prosessor: {gs.Spawner.Alive} zombi, {_recN} kadr, orta kadr {_recDt / _recN * 1000:0.00} ms, kadrda yaddaş {_recGcSum / _recN:0} bayt; ən çox vaxt aparanlar (ms/kadr):");
            foreach (var k in Enumerable.Range(0, _rec.Count).OrderByDescending(k => _recSum[k]).Take(28)) Debug.Log($"[BQ-TEST]    {_recSum[k] / _recN:0.000}  {_recName[k]}");
            foreach (var x in _rec) x.enabled = false; _recGc.Dispose(); return true;
        }

        /// <summary>Qapılar açıqdır: keçidin ortasından heç bir görünən divar keçməməlidir (2026-12-31: arxa fon evinin divarı metronun girişini örtürdü, kolliziyası yox idi).</summary>
        static readonly System.Reflection.MethodInfo _rayMesh = typeof(UnityEditor.HandleUtility).GetMethod("IntersectRayMesh", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);      // MeshCollider yazı meshlərində PhysX xətası verirdi

        static void OpenPassages()
        {
            Check(_rayMesh != null, "Keçid yoxlaması: IntersectRayMesh var"); if (_rayMesh == null) return;
            var all = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.gameObject.activeInHierarchy && r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly).ToList();
            var bad = new List<string>();
            foreach (var d in DoorBuy.All)
            {
                var t = d.Blocker != null ? d.Blocker.transform : d.transform; var bc = d.Blocker != null ? d.Blocker.GetComponent<BoxCollider>() : null; float w = bc != null ? bc.size.x : 3f;
                var a = t.position + Vector3.up * 1.2f; var f = t.forward; var side = t.right; var box = new Bounds(a, new Vector3(3f, 1.6f, 3f));
                foreach (var r in all)
                {
                    if (!r.bounds.Intersects(box) || !r.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null || d.Blocker != null && r.transform.IsChildOf(d.Blocker.transform)) continue;
                    int n = 0; bool Hit(Ray ray) { var arg = new object[] { ray, mf.sharedMesh, r.transform.localToWorldMatrix, null }; return (bool)_rayMesh.Invoke(null, arg) && ((RaycastHit)arg[3]).distance < 3f; }
                    for (int k = -2; k <= 2; k++) for (int h = 0; h < 2; h++)
                    {
                        var o = a + side * (k * w * 0.16f) + Vector3.up * (h * 0.5f - 0.2f);
                        if (Hit(new Ray(o - f * 1.5f, f)) || Hit(new Ray(o + f * 1.5f, -f))) n++;
                    }
                    if (n >= 5) bad.Add($"qapı {d.Index}: {r.name} ({n}/10 şüa)");
                }
            }
            Check(bad.Count == 0, $"Açıq {DoorBuy.All.Count} keçidi heç nə örtmür" + (bad.Count > 0 ? ": " + string.Join(", ", bad) : ""));
        }

        /// <summary>İstilik nəzarəti: isinəndə pillə-pillə artır, soyuyanda qayıdır, səviyyə dəyişmir.</summary>
        static void HeatRules()
        {
            int s = 0, cool = 0; var up = new List<int>();
            foreach (var h in new[] { 0.5f, 0.73f, 0.78f, 0.82f, 0.9f, 0.9f, 0.98f, 0.98f }) up.Add(s = HeatGuard.Next(s, h, ref cool));
            var down = new List<int>(); for (int i = 0; i < 13; i++) down.Add(s = HeatGuard.Next(s, 0.5f, ref cool));
            Check(string.Join("", up) == "01123344" && s == 0 && down[1] == 4 && down[2] == 3, $"İstilik pillələri: isinəndə {string.Join(" ", up)}, soyuyanda {string.Join(" ", down)}, ölçülməyəndə {HeatGuard.Next(2, -1f, ref cool)}");
            int lv = QualitySettings.GetQualityLevel(); float full = QualityAutoSelector.BaseScale; int fps = Application.targetFrameRate;
            HeatGuard.Set(2); QualityAutoSelector.HeatChanged(); float two = QualityAutoSelector.BaseScale; bool hq = Shader.IsKeywordEnabled("_BQ_SURF_HQ"); int fps2 = Application.targetFrameRate;
            HeatGuard.Set(4); QualityAutoSelector.HeatChanged(); int fps4 = Application.targetFrameRate;
            HeatGuard.Set(0); QualityAutoSelector.HeatChanged();
            Check(two <= full && !hq && fps2 == fps && fps4 < Mathf.Max(fps, 41) && QualitySettings.GetQualityLevel() == lv && Mathf.Approximately(QualityAutoSelector.BaseScale, full) && Application.targetFrameRate == fps,
                $"İstilik pilləsi 2: miqyas {full:0.00} -> {two:0.00}, yaxın plan {hq}, kadr sürəti {fps} -> {fps2}, 4-də {fps4}; soyuyanda hamısı qayıtdı");
        }
    }
}
