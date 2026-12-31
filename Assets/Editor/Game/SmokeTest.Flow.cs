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
        class FlowCase { public string Name; public int Round; public ulong Doors; public Vector3 At; public bool Contest; }

        const float FlowFirst = 40f, FlowGap = 45f, FlowLimit = 330f, FlowScale = 5f;       // oyun saniyəsi
        static bool _flow, _fSeen; static List<FlowCase> _fc; static int _fi, _fHit; static float _fT0, _fFirst, _fLast, _fGap;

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
            _fc.Add(new FlowCase { Name = "başlanğıc, generatora hücum", Round = 6, Doors = 0, At = spawn, Contest = true });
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
            Check(bad.Count == 0, $"Axın: {what} - {n} doğulma yerinin hamısından yol var" + (bad.Count > 0 ? $"; yolsuz {bad.Count}: " + string.Join("; ", bad) : ""));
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
                    Time.timeScale = 1f; gs.Spawner.ServerClear(); gs.State.Value = GameState.RoundBreak; gs.StateEnd.Value = gs.NetworkManager.ServerTime.Time + 600;
                    ws.DoorMask.Value = _fc[_fi].Doors; ws.ContestedGen.Value = -1;
                    for (int i = 0; i < ws.GenState.Count; i++) ws.GenState[i] = (byte)GenPhase.Off;
                    for (int i = 0; i < BarricadeWindow.All.Count; i++) while (ws.BoardsAt(i) < GameConfig.BoardsPerWindow && ws.ServerRepairBoard(i, null)) { }
                    _step = 2; _mark = T; break;
                case 2 when T - _mark > 1.5:                                                  // qapıların NavMesh kəsikləri yeniləndi
                {
                    var c = _fc[_fi];
                    if (c.Doors == ulong.MaxValue && _fc[_fi - 1].Doors != ulong.MaxValue) FlowReach(ws, "qapılar açıq");
                    var at = c.At; if (NavMesh.SamplePosition(at, out var h, 2f, NavMesh.AllAreas)) at = h.position;
                    c.At = at; TeleportLocal(ph, at + Vector3.up * 0.1f); Physics.SyncTransforms();
                    if (c.Contest && ws.GenState.Count > 0)
                    {
                        // ən uzaq generator yanır və hücum olur: zombilərin yalnız bir hissəsi ora getməlidir
                        int g = Enumerable.Range(0, Mathf.Min(ws.GenState.Count, GeneratorPoint.All.Count)).OrderByDescending(i => (GeneratorPoint.All[i].transform.position - at).sqrMagnitude).First();
                        ws.GenState[g] = (byte)GenPhase.On; ws.GenProgress[g] = 1f;
                    }
                    gs.Round.Value = c.Round - 1; gs.StateEnd.Value = 0; _fT0 = -1f; _step = 3; _mark = T; break;
                }
                case 3 when gs.State.Value == GameState.RoundActive:
                {
                    var c = _fc[_fi];
                    if (c.Contest) { for (int k = 0; k < 200 && ws.ContestedGen.Value < 0; k++) ws.ServerMaybeStartContest(c.Round); Debug.Log($"[BQ-TEST] Axın: hücum {ws.ContestedGen.Value}, hədəf {gs.Spawner.FocusTarget}"); }
                    Time.timeScale = c.Contest ? 1f : FlowScale;                              // hücumun vaxtı şəbəkə saatı ilə gedir (sürətlənmir)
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
                        Combat.DamageZombie(z, 1e7f, ph.OwnerClientId, HitZone.Torso, DamageKind.Bullet);
                    }
                    if (!_fSeen && _fFirst < 0f && t > FlowFirst + 5f)
                    {
                        _fSeen = true;
                        Debug.Log($"[BQ-TEST] Axın: {t:0} s-dir heç kim gəlməyib, sırada {gs.Spawner.ToSpawn}, sağ {gs.Spawner.Alive}, hədəf {gs.Spawner.FocusTarget}, oyunçu {ph.transform.position} IsTargetable {ph.IsTargetable}");
                        foreach (var z in ZombieAI.Active) if (z != null && !z.IsDead) Debug.Log("[BQ-TEST]    " + FlowZombie(z, ph));
                    }
                    bool done = gs.State.Value != GameState.RoundActive;
                    if (!done && t < FlowLimit) break;
                    string s = $"Axın: raund {c.Round}, {c.Name}: birinci {(_fFirst < 0 ? "GƏLMƏDİ" : _fFirst.ToString("0") + " s")}, ən uzun boşluq {_fGap:0} s, gələn {_fHit}, {(done ? "bitdi" : "BİTMƏDİ")} {t:0} s";
                    Check(done && _fFirst >= 0f && _fFirst <= FlowFirst && _fGap <= FlowGap, s);
                    if (!done) foreach (var z in ZombieAI.Active) if (z != null && !z.IsDead) Debug.Log("[BQ-TEST]    qaldı: " + FlowZombie(z, ph));
                    _step = 1; break;
                }
            }
        }
    }
}
