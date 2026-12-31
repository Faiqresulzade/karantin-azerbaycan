// Baku Quarantine - raund spawner-i (server): zombi sayı/canı/sürəti düsturla, eyni anda maksimum 24 (zəif cihazda 18),
// spawn yalnız aktiv zonalarda (oyunçuların olduğu zona + açıq qapı ilə qonşu zonalar): pəncərələr və yerdən qalxma nöqtələri.
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Player;
using BakuQuarantine.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace BakuQuarantine.Zombies
{
    [RequireComponent(typeof(ZombiePool))]
    public class ZombieSpawner : MonoBehaviour
    {
        public GameObject BossPrefab;

        /// <summary>Generator tutulanda/hücum olanda zombilərin bir hissəsi buraya gedir.</summary>
        public Transform FocusTarget { get; set; }

        ZombiePool _pool;
        int _round, _toSpawn;
        bool _running;
        float _nextSpawn;
        readonly List<(Transform t, int zone)> _risers = new List<(Transform, int)>();

        public int Alive
        {
            get
            {
                // hər kadr çağırılır (GameStateManager) - LINQ əvəzinə sadə dövr
                int n = 0; var a = ZombieAI.Active;
                for (int i = 0; i < a.Count; i++) { var z = a[i]; if (z != null && !z.IsDead && !z.OutsideRound) n++; }
                return n;
            }
        }
        public int Remaining => _toSpawn + Alive;
        public bool RoundCleared => _running && _toSpawn == 0 && Alive == 0;
        public int ToSpawn => _toSpawn;
        public static int MaxActive => QualitySettings.GetQualityLevel() == 0 ? GameConfig.MaxActiveZombiesLow : GameConfig.MaxActiveZombies;

        void Awake() { _pool = GetComponent<ZombiePool>(); }

        void CachePoints()
        {
            if (_risers.Count > 0) return;
            foreach (var t in MapMarkers.Find("ZombieSpawn_")) _risers.Add((t, MapMarkers.ZoneOf(t.position)));
        }

        bool _special;

        public void StartRound(int round, int count, bool special = false)
        {
            CachePoints();
            _round = round; _toSpawn = count; _running = true; _special = special;
            _nextSpawn = Time.time + 1.0f;
        }

        public void StopAll(bool killAll)
        {
            _running = false; _toSpawn = 0; _guests.Clear();
            if (killAll)
                foreach (var z in ZombieAI.Active.ToArray())
                    if (z != null && !z.IsDead) z.ServerDamage(1e9f, ulong.MaxValue, HitZone.Torso, DamageKind.Nuke);
        }

        /// <summary>Zaman Bombası: bütün zombilər izsiz yox olur (öldürmə, ruh və bonus sayılmır).</summary>
        public void ServerClear()
        {
            _running = false; _toSpawn = 0; _guests.Clear(); FocusTarget = null;
            foreach (var z in ZombieAI.Active.ToArray())
                if (z != null && z.IsSpawned) z.NetworkObject.Despawn(true);
        }

        void Update()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || !_running) return;
            TickGuests();
            if (_toSpawn <= 0) { LastRunner(); return; }
            if (Time.time < _nextSpawn) return;
            if (_pool.FreeCount == 0) _pool.Reclaim();
            if (Alive >= (_special ? MaxActive : Mathf.Min(MaxActive, GameConfig.AliveCap(_round, PlayerHealth.All.Count))) || _pool.FreeCount == 0) { _nextSpawn = Time.time + 0.4f; return; }
            _nextSpawn = Time.time + (_special ? 0.45f : GameConfig.SpawnDelay(_round));
            if (SpawnOne()) _toSpawn--;
        }

        float _lastCheck;
        void LastRunner()
        {
            if (Time.time < _lastCheck || !GameConfig.LastRunner(_round, out var gait)) return;
            _lastCheck = Time.time + 0.5f;
            if (Alive != 1) return;
            foreach (var z in ZombieAI.Active) if (z != null && !z.IsDead && !z.OutsideRound) { z.ServerLastRunner(gait); return; }
        }

        // ================================================================ qonaq düşmənlər (raund sayından kənar)
        readonly List<(byte kind, float at)> _guests = new List<(byte, float)>();

        /// <summary>Raundun içində, bir az gecikmə ilə qonaq düşmən çağırır.</summary>
        public void QueueGuest(byte kind, float delay) => _guests.Add((kind, Time.time + delay));

        void TickGuests()
        {
            for (int i = 0; i < _guests.Count; i++)
            {
                if (Time.time < _guests[i].at) continue;
                if (_pool.FreeCount == 0) return;                         // hovuzda yer açılanda
                var z = SpawnGuest(_guests[i].kind);
                if (z == null) return;
                _guests.RemoveAt(i);
                return;
            }
        }

        public ZombieAI SpawnGuest(byte kind)
        {
            if (!PickLocation(out _, out _, 40f)) return null;
            var at = _ground;                                             // pəncərədən yox, yerdən
            var z = _pool.SpawnAt(at, Quaternion.LookRotation(Flat(NearestPlayerPos(at) - at)));
            if (z == null) return null;
            z.ServerInit(this, Mathf.Max(1, _round), ZombieGait.Run, null);
            z.ServerMakeSpecial(kind);
            Networking.GameStateManager.Instance?.AnnounceAll(kind == ZombieAI.SpecialHooker ? "guest_hook" : kind == ZombieAI.SpecialGhost ? "guest_ghost" : "guest_volt", 0);
            return z;
        }

        // ================================================================ zonalar
        // hər doğulmada işləyir: zonalar bit maskasıdır (bit n = zona n), siyahılar təkrar işlənir
        static readonly List<Vector3> _alivePos = new List<Vector3>(), _riserPos = new List<Vector3>();
        static readonly List<BarricadeWindow> _windows = new List<BarricadeWindow>();

        static int ActiveZones()
        {
            var ws = WorldState.Instance;
            int zones = 0;
            foreach (var p in PlayerHealth.All) if (p.IsAlive) zones |= WorldState.ZoneBit(MapMarkers.ZoneOf(p.transform.position));
            if (zones == 0) zones = WorldState.ZoneBit(1);
            int near = zones;
            if (ws != null)
            {
                foreach (var d in DoorBuy.All)
                {
                    if (!ws.DoorOpen(d.Index)) continue;
                    int a = WorldState.ZoneBit(d.ZoneA), b = WorldState.ZoneBit(d.ZoneB);
                    if ((zones & a) != 0) near |= b;
                    if ((zones & b) != 0) near |= a;
                }
                near &= ws.ReachMask();
            }
            return near != 0 ? near : WorldState.ZoneBit(1);
        }

        /// <summary>Ən yaxın canlı oyunçuya məsafə (_alivePos boş olmamalıdır).</summary>
        static float MinDist(Vector3 p)
        {
            float m = float.MaxValue;
            for (int i = 0; i < _alivePos.Count; i++) m = Mathf.Min(m, Vector3.Distance(_alivePos[i], p));
            return m;
        }

        void CollectRisers(int zones, float min, float max)
        {
            _riserPos.Clear();
            for (int i = 0; i < _risers.Count; i++)
            {
                if ((zones & WorldState.ZoneBit(_risers[i].zone)) == 0) continue;
                var p = _risers[i].t.position; float d = MinDist(p);
                if (d >= min && d <= max) _riserPos.Add(p);
            }
        }

        // ---- yol yoxlaması: zombi yalnız oyunçuya gedə bildiyi yerdə doğulur. 2026-12-31: 28 May-da təsadüfi nöqtə NavMesh-in kəsik parçasına
        // (3.9 m hündürdə çıxıntı, metroda ayrı platforma) düşürdü, zombi orada qalırdı və raund bitmirdi.
        NavMeshPath _path; static readonly Vector3[] _corners = new Vector3[96];
        /// <summary>Son seçilmiş yerdən içəri düşəcəyi NavMesh nöqtəsi (pəncərədə - küçə tərəfi).</summary>
        Vector3 _ground;

        /// <summary>Ən yaxın çata bildiyi oyunçuya qədər yolun uzunluğu; heç birinə tam yol yoxdursa -1.</summary>
        float PathToPlayer(Vector3 from)
        {
            _path ??= new NavMeshPath();
            float best = -1f;
            for (int i = 0; i < _alivePos.Count; i++)
            {
                if (!NavMesh.SamplePosition(_alivePos[i], out var h, 2.5f, NavMesh.AllAreas)) continue;
                if (!NavMesh.CalculatePath(from, h.position, NavMesh.AllAreas, _path) || _path.status != NavMeshPathStatus.PathComplete) continue;
                int n = _path.GetCornersNonAlloc(_corners); float len = 0f;
                for (int k = 1; k < n; k++) len += Vector3.Distance(_corners[k - 1], _corners[k]);
                if (best < 0f || len < best) best = len;
            }
            return best;
        }

        /// <summary>Nöqtənin NavMesh-dəki yeri: eyni mərtəbədə qalmalıdır (yuxarıdakı çıxıntıya tullanmasın).</summary>
        static bool Snap(Vector3 c, float r, out Vector3 at)
        {
            at = c; if (!NavMesh.SamplePosition(c, out var hit, r, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - c.y) > 1.6f) return false;
            at = hit.position; return true;
        }

        /// <summary>Doğulma yeri: aktiv zonanın pəncərəsi və ya yer nöqtəsi, oyunçuya tam yolu olan. Bir neçə təsadüfi yerdən yolu near-dən qısa olan birinci,
        /// yoxdursa ən qısası götürülür (yeriyən zombi 0.75 m/s gedir: 60 m uzaqdan 80 saniyəyə gəlirdi).</summary>
        /// <param name="strict">yalnız oyunçuya tam yolu olan yer (köçürmə); əks halda oyunçu özü çatılmaz yerdə dursa da zombi doğulur və onun altına yığılır.</param>
        bool PickLocation(out Vector3 pos, out BarricadeWindow window, float near, bool strict = false)
        {
            pos = default; window = null;
            _alivePos.Clear();
            foreach (var p in PlayerHealth.All) if (p.IsAlive) _alivePos.Add(p.transform.position);
            if (_alivePos.Count == 0) return false;
            int zones = ActiveZones();

            var windows = _windows; windows.Clear();
            foreach (var w in BarricadeWindow.All)
                if (w.Outside != null && w.Inside != null && (zones & WorldState.ZoneBit(w.Zone)) != 0 && MinDist(w.transform.position) < 70f) windows.Add(w);
            var risers = _riserPos;
            CollectRisers(zones, 10f, 65f);
            if (risers.Count == 0) CollectRisers(zones, 7f, float.MaxValue);

            float best = float.MaxValue; int spare = 0; Vector3 sparePos = default, spareAt = default; BarricadeWindow spareW = null;
            for (int k = 0; k < 9 && windows.Count + risers.Count > 0; k++)
            {
                BarricadeWindow w = null; Vector3 at, start;
                if (windows.Count > 0 && (risers.Count == 0 || Random.value < 0.6f))
                {
                    w = windows[Random.Range(0, windows.Count)]; start = w.Outside.position;
                    if (!Snap(w.Inside.position, 4f, out at)) continue;
                }
                else
                {
                    var c = risers[Random.Range(0, risers.Count)];
                    if (!Snap(c + new Vector3(Random.Range(-1.5f, 1.5f), 0, Random.Range(-1.5f, 1.5f)), 2.5f, out at) && !Snap(c, 2.5f, out at)) continue;
                    start = at;
                }
                float len = PathToPlayer(at);
                if (len < 0f && best == float.MaxValue && !strict && spare < 2)
                {
                    int rank = OnMainGround(at) ? 2 : 1;                   // 2: küçə ilə bağlıdır (oyunçu özü kənardadır), 1: heç nə yoxdursa
                    if (rank > spare) { spare = rank; sparePos = start; spareAt = at; spareW = w; }
                }
                if (len < 0f || len >= best) continue;
                best = len; pos = start; window = w; _ground = at;
                if (len <= near) break;
            }
            if (best < float.MaxValue) return true;
            if (NearbyPoint(out pos)) return true;
            if (spare == 0) return false;
            pos = sparePos; window = spareW; _ground = spareAt;
            return true;
        }

        /// <summary>Nöqtə xəritənin əsas yeri ilə (oyunçu başlanğıcı) bağlıdır.</summary>
        bool OnMainGround(Vector3 at)
        {
            var sp = MapMarkers.First("PlayerSpawn_1");
            return sp != null && NavMesh.SamplePosition(sp.position, out var h, 3f, NavMesh.AllAreas) && NavMesh.CalculatePath(at, h.position, NavMesh.AllAreas, _path) && _path.status == NavMeshPathStatus.PathComplete;
        }

        /// <summary>Ehtiyat: markerlərin heç birindən yol yoxdursa oyunçunun ətrafında, yolu olan yer (12-24 m).</summary>
        bool NearbyPoint(out Vector3 pos)
        {
            pos = default;
            for (int k = 0; k < 24; k++)
            {
                var o = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(12f - k * 0.3f, 24f);
                if (!Snap(_alivePos[Random.Range(0, _alivePos.Count)] + o, 3f, out var at)) continue;
                float len = PathToPlayer(at);
                if (len < 5f || len > 60f) continue;
                pos = _ground = at; return true;
            }
            return false;
        }

        /// <summary>Yolun arzu olunan uzunluğu: yeriyən raundlarda yaxın yer (təxminən 30 saniyəyə gəlsin), sonra əvvəlki kimi geniş.</summary>
        float NearFor() => _special ? 45f : _round <= GameConfig.EasyRounds ? 24f : 40f;

        bool SpawnOne()
        {
            if (!PickLocation(out var pos, out var window, NearFor())) return false;
            var look = Quaternion.LookRotation(Flat(NearestPlayerPos(pos) - pos));
            var z = _pool.SpawnAt(pos, look);
            if (z == null) return false;
            bool easy = Networking.GameStateManager.Instance != null && Networking.GameStateManager.Instance.Rules.Easy;
            z.ServerInit(this, _round, _special ? ZombieGait.Sprint : GameConfig.RollGait(_round, easy), window);
            if (_special) z.ServerScaleHealth(0.55f);       // sürü: tez gəlir, tez ölür
            else if (GameSettings.SpecialEnemies && _round > GameConfig.EasyRounds)
            {
                // xüsusi düşmənlər (ana menyuda açılıb): raund 11-dən, şans raundla artır (maks 18%)
                float chance = Mathf.Min(0.18f, 0.05f + 0.01f * (_round - GameConfig.EasyRounds));
                if (Random.value < chance)
                {
                    float r = Random.value;
                    byte kind = r < 0.4f ? ZombieAI.SpecialExploder : r < 0.75f ? ZombieAI.SpecialJumper : ZombieAI.SpecialBurner;
                    z.ServerMakeSpecial(kind);
                }
            }
            return true;
        }

        /// <summary>Uzaqda və ya yolsuz yerdə qalmış zombini oyunçulara yaxın yerə köçürür (sayı dəyişmir). Heç yerdən yol yoxdursa (oyunçu özü
        /// NavMesh-dən kənardadır) yerində qalır.</summary>
        public bool Relocate(ZombieAI z)
        {
            if (z == null || z.IsDead || !PickLocation(out var pos, out var window, NearFor(), true)) return false;
            z.ServerRelocate(pos, window);
            return true;
        }

        public ZombieAI SpawnBoss(int round)
        {
            if (BossPrefab == null) { Debug.LogWarning("[BQ] BossPrefab yoxdur"); return null; }
            Vector3 pos;
            var t = MapMarkers.First("BossSpawn");
            if (PickLocation(out _, out _, 40f)) pos = _ground;
            else { pos = t != null ? t.position : MapMarkers.RoutePoint(0.95f); if (NavMesh.SamplePosition(pos, out var hit, 6f, NavMesh.AllAreas)) pos = hit.position; }
            var go = Instantiate(BossPrefab, pos, Quaternion.identity);
            go.GetComponent<NetworkObject>().Spawn(true);
            var z = go.GetComponent<ZombieAI>();
            z.ServerInit(this, Mathf.Max(1, round), ZombieGait.Run, null);
            return z;
        }

        static Vector3 NearestPlayerPos(Vector3 from)
        {
            Vector3 best = from + Vector3.forward; float bd = float.MaxValue;
            foreach (var p in PlayerHealth.All)
            {
                float d = (p.transform.position - from).sqrMagnitude;
                if (d < bd) { bd = d; best = p.transform.position; }
            }
            return best;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v.sqrMagnitude < 1e-4f ? Vector3.forward : v.normalized; }
    }
}
