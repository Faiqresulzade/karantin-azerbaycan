// Baku Quarantine - boss kilidləri (Qala Keşikçisi). Boss oyunçular uzaqda olanda içki maşınını, sandığı və ya
// gücləndiricini kilidləyir; kilidli obyekt alovlanır və "Kilidi aç [2000]" təklifi çıxır.
// Kilidlər Interactable ID-ləri ilə NetworkList-də saxlanılır; görünüş hər peer-də siyahı dəyişəndə yenilənir.
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace BakuQuarantine.World
{
    public partial class WorldState
    {
        public NetworkList<int> Locked;

        readonly Dictionary<int, GameObject> _lockFx = new Dictionary<int, GameObject>();

        public bool IsLocked(int id)
        {
            if (id < 0 || Locked == null) return false;
            for (int i = 0; i < Locked.Count; i++) if (Locked[i] == id) return true;
            return false;
        }

        public bool ServerLock(Interactable it)
        {
            if (!IsServer || it == null || !it.Lockable || IsLocked(it.Id)) return false;
            Locked.Add(it.Id);
            GameStateManager.Instance?.AnnounceAll("boss_lock", it.Id);
            return true;
        }

        public bool ServerUnlock(Interactable it, PlayerStats st)
        {
            if (!IsServer || it == null || !IsLocked(it.Id)) return false;
            if (st == null || !st.TrySpend(GameConfig.BossUnlockCost)) return false;
            Locked.Remove(it.Id);
            return true;
        }

        readonly List<Interactable> _lockPool = new List<Interactable>();
        NavMeshPath _lockPath;

        /// <summary>Boss üçün ən yaxın kilidlənə bilən obyekt (işləyən, hələ kilidli olmayan, yolu açıq). Bağlı qapının arxasındakı
        /// maşın düz xətlə yaxın olsa da seçilmir: boss qapıya dirənib qalırdı. skip: bu dəfə çatmadığı obyekt.</summary>
        public Interactable NearestLockTarget(Vector3 from, float maxDistance, int skip = -1)
        {
            _lockPool.Clear();
            foreach (var it in Interactable.All)
            {
                if (it == null || !it.isActiveAndEnabled || !it.Lockable || it.Id == skip || IsLocked(it.Id) || !it.BossTargetable(this)) continue;
                if ((it.transform.position - from).sqrMagnitude < maxDistance * maxDistance) _lockPool.Add(it);
            }
            _lockPool.Sort((a, b) => (a.transform.position - from).sqrMagnitude.CompareTo((b.transform.position - from).sqrMagnitude));
            foreach (var it in _lockPool) if (LockReachable(from, it)) return it;
            return null;
        }

        bool LockReachable(Vector3 from, Interactable it)
        {
            var to = it.transform.position;
            if (Flat(to - from) <= GameConfig.BossLockReach) return true;
            if (!NavMesh.SamplePosition(to, out var hit, GameConfig.BossLockReach + 1f, NavMesh.AllAreas)) return false;
            if (_lockPath == null) _lockPath = new NavMeshPath();
            if (!NavMesh.CalculatePath(from, hit.position, NavMesh.AllAreas, _lockPath) || _lockPath.status == NavMeshPathStatus.PathInvalid) return false;
            var c = _lockPath.corners;
            return c.Length > 0 && Flat(to - c[c.Length - 1]) <= GameConfig.BossLockReach;
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        // ---------------------------------------------------------------- görünüş (hər peer)
        void OnLockedChanged(NetworkListEvent<int> e) => RefreshLockVisuals();

        void RefreshLockVisuals()
        {
            foreach (var it in Interactable.All)
            {
                if (it == null || !it.Lockable) continue;
                bool on = IsLocked(it.Id);
                _lockFx.TryGetValue(it.Id, out var fx);
                if (on && fx == null) { fx = MakeLockFx(it.transform); _lockFx[it.Id] = fx; }
                if (fx != null) fx.SetActive(on);
            }
        }

        static GameObject MakeLockFx(Transform parent)
        {
            var prefab = ArtLibrary.Load<GameObject>("FX/Lock");
            if (prefab != null)
            {
                var p = Object.Instantiate(prefab, parent, false);
                p.name = "LockFx";
                return p;
            }
            var go = new GameObject("LockFx");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.range = 4.5f; l.intensity = 3.5f; l.color = new Color(1f, 0.35f, 0.08f); l.shadows = LightShadows.None;
            var fl = go.AddComponent<LightFlicker>(); fl.Kind = LightFlicker.Mode.Fire; fl.BaseIntensity = 3.5f;
            var mat = Resources.Load<Material>("FX/M_Emissive");
            Material m = null;
            if (mat) { m = new Material(mat); m.SetColor("_BaseColor", new Color(1f, 0.3f, 0.05f)); m.SetColor("_EmissionColor", new Color(1f, 0.3f, 0.05f) * 3f); }
            // çarpaz zəncir (iki zolaq) - import olunmuş FX/Lock olmayanda
            for (int i = 0; i < 2; i++)
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(bar.GetComponent<Collider>());
                bar.name = "Chain" + i;
                bar.transform.SetParent(go.transform, false);
                bar.transform.localPosition = new Vector3(0f, 0f, 0.55f);
                bar.transform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 35f : -35f);
                bar.transform.localScale = new Vector3(1.5f, 0.09f, 0.09f);
                if (m) bar.GetComponent<Renderer>().sharedMaterial = m;
            }
            return go;
        }
    }
}
