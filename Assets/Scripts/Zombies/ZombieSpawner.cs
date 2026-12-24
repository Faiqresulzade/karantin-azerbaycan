// Baku Quarantine - raund spawner-i (server, BO2): zombi sayı/canı/sürəti düsturla, eyni anda maksimum 24 (zəif cihazda 18),
// spawn yalnız aktiv zonalarda (oyunçuların olduğu zona + açıq qapı ilə qonşu zonalar): pəncərələr və yerdən qalxma nöqtələri.
using System.Collections.Generic;
using System.Linq;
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
            if (Alive >= MaxActive || _pool.FreeCount == 0) { _nextSpawn = Time.time + 0.4f; return; }
            _nextSpawn = Time.time + (_special ? 0.45f : GameConfig.SpawnDelay(_round));
            if (SpawnOne()) _toSpawn--;
        }

        float _lastCheck;
        void LastRunner()
        {
            if (_round < GameConfig.LastRunnerFromRound || Time.time < _lastCheck) return;
            _lastCheck = Time.time + 0.5f;
            if (Alive != 1) return;
            foreach (var z in ZombieAI.Active) if (z != null && !z.IsDead && !z.OutsideRound) { z.ServerLastRunner(); return; }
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
            if (!PickLocation(out var pos, out _)) return null;
            if (!NavMesh.SamplePosition(pos, out var hit, 6f, NavMesh.AllAreas)) return null;       // pəncərədən yox, yerdən
            var z = _pool.SpawnAt(hit.position, Quaternion.LookRotation(Flat(NearestPlayerPos(hit.position) - hit.position)));
            if (z == null) return null;
            z.ServerInit(this, Mathf.Max(1, _round), ZombieGait.Run, null);
            z.ServerMakeSpecial(kind);
            Networking.GameStateManager.Instance?.AnnounceAll(kind == ZombieAI.SpecialHooker ? "guest_hook" : kind == ZombieAI.SpecialGhost ? "guest_ghost" : "guest_volt", 0);
            return z;
        }

        // ================================================================ zonalar
        HashSet<int> ActiveZones()
        {
            var ws = WorldState.Instance;
            var zones = new HashSet<int>();
            foreach (var p in PlayerHealth.All) if (p.IsAlive) zones.Add(MapMarkers.ZoneOf(p.transform.position));
            if (zones.Count == 0) zones.Add(1);
            var near = new HashSet<int>(zones);
            foreach (var d in DoorBuy.All)
            {
                if (ws == null || !ws.DoorOpen(d.Index)) continue;
                if (zones.Contains(d.ZoneA)) near.Add(d.ZoneB);
                if (zones.Contains(d.ZoneB)) near.Add(d.ZoneA);
            }
            if (ws != null) near.RemoveWhere(z => !ws.ZoneReachable(z));
            if (near.Count == 0) near.Add(1);
            return near;
        }

        bool PickLocation(out Vector3 pos, out BarricadeWindow window)
        {
            pos = default; window = null;
            var alive = PlayerHealth.All.Where(p => p.IsAlive).Select(p => p.transform.position).ToList();
            if (alive.Count == 0) return false;
            var zones = ActiveZones();
            float MinDist(Vector3 p) => alive.Min(a => Vector3.Distance(a, p));

            var windows = BarricadeWindow.All.Where(w => w.Outside != null && zones.Contains(w.Zone) && MinDist(w.transform.position) < 70f).ToList();
            var risers = _risers.Where(r => zones.Contains(r.zone)).Select(r => r.t.position).Where(p => { float d = MinDist(p); return d >= 10f && d <= 65f; }).ToList();
            if (risers.Count == 0) risers = _risers.Where(r => zones.Contains(r.zone)).Select(r => r.t.position).Where(p => MinDist(p) >= 7f).ToList();

            if (windows.Count > 0 && (risers.Count == 0 || Random.value < 0.6f))
            {
                window = windows[Random.Range(0, windows.Count)];
                pos = window.Outside.position;
                return true;
            }
            if (risers.Count == 0) return false;
            var c = risers[Random.Range(0, risers.Count)] + new Vector3(Random.Range(-1.5f, 1.5f), 0, Random.Range(-1.5f, 1.5f));
            if (!NavMesh.SamplePosition(c, out var hit, 4f, NavMesh.AllAreas)) return false;
            pos = hit.position;
            return true;
        }

        bool SpawnOne()
        {
            if (!PickLocation(out var pos, out var window)) return false;
            var look = Quaternion.LookRotation(Flat(NearestPlayerPos(pos) - pos));
            var z = _pool.SpawnAt(pos, look);
            if (z == null) return false;
            bool easy = Networking.GameStateManager.Instance != null && Networking.GameStateManager.Instance.Rules.Easy;
            z.ServerInit(this, _round, _special ? ZombieGait.Sprint : GameConfig.RollGait(_round, easy), window);
            if (_special) z.ServerScaleHealth(0.55f);       // sürü: tez gəlir, tez ölür
            else if (GameSettings.SpecialEnemies && _round >= 4)
            {
                // xüsusi düşmənlər (ana menyuda açılıb): raund 4-dən, şans raundla artır (maks 18%)
                float chance = Mathf.Min(0.18f, 0.05f + 0.01f * (_round - 4));
                if (Random.value < chance)
                {
                    float r = Random.value;
                    byte kind = r < 0.4f ? ZombieAI.SpecialExploder : r < 0.75f ? ZombieAI.SpecialJumper : ZombieAI.SpecialBurner;
                    z.ServerMakeSpecial(kind);
                }
            }
            return true;
        }

        /// <summary>Uzaqda qalmış zombini oyunçulara yaxın yerə köçürür (sayı dəyişmir).</summary>
        public void Relocate(ZombieAI z)
        {
            if (z == null || z.IsDead || !PickLocation(out var pos, out var window)) return;
            z.ServerRelocate(pos, window);
        }

        public ZombieAI SpawnBoss(int round)
        {
            if (BossPrefab == null) { Debug.LogWarning("[BQ] BossPrefab yoxdur"); return null; }
            Vector3 pos;
            var t = MapMarkers.First("BossSpawn");
            if (!PickLocation(out pos, out _)) pos = t != null ? t.position : MapMarkers.RoutePoint(0.95f);
            if (NavMesh.SamplePosition(pos, out var hit, 6f, NavMesh.AllAreas)) pos = hit.position;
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
