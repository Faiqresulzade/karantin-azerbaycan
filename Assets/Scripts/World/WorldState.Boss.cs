// Baku Quarantine - boss kilidləri (Qala Keşikçisi). Boss oyunçular uzaqda olanda içki maşınını, sandığı və ya
// gücləndiricini kilidləyir; kilidli obyekt alovlanır və "Kilidi aç [2000]" təklifi çıxır (BO2 Mob of the Dead kimi).
// Kilidlər Interactable ID-ləri ilə NetworkList-də saxlanılır; görünüş hər peer-də siyahı dəyişəndə yenilənir.
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using Unity.Netcode;
using UnityEngine;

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

        /// <summary>Boss üçün ən yaxın kilidlənə bilən obyekt (işləyən, hələ kilidli olmayan).</summary>
        public Interactable NearestLockTarget(Vector3 from, float maxDistance)
        {
            Interactable best = null;
            float bd = maxDistance * maxDistance;
            foreach (var it in Interactable.All)
            {
                if (it == null || !it.isActiveAndEnabled || !it.Lockable || IsLocked(it.Id) || !it.BossTargetable(this)) continue;
                float d = (it.transform.position - from).sqrMagnitude;
                if (d < bd) { bd = d; best = it; }
            }
            return best;
        }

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
