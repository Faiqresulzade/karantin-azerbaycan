// Baku Quarantine - zombi hovuzu (GDD 4.3): Instantiate/Destroy yoxdur, 15-18 obyektlik hovuz.
// Netcode prefab handler kimi qeydiyyatdan keçir: server Spawn/Despawn edəndə client-lər də hovuzdan götürür/qaytarır.
using System.Collections.Generic;
using BakuQuarantine.Core;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Zombies
{
    public class ZombiePool : MonoBehaviour
    {
        public GameObject ZombiePrefab;

        class Handler : INetworkPrefabInstanceHandler
        {
            readonly ZombiePool _p;
            public Handler(ZombiePool p) { _p = p; }
            public NetworkObject Instantiate(ulong ownerClientId, Vector3 position, Quaternion rotation) => _p.Take(position, rotation);
            public void Destroy(NetworkObject no) => _p.Return(no);
        }

        readonly Queue<NetworkObject> _free = new Queue<NetworkObject>();
        readonly List<NetworkObject> _all = new List<NetworkObject>();
        Handler _handler;
        bool _registered;

        void Awake()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || ZombiePrefab == null) return;
            _handler = new Handler(this);
            _registered = nm.PrefabHandler.AddHandler(ZombiePrefab, _handler);
            Warm(GameConfig.PoolSize);
        }

        void OnDestroy()
        {
            var nm = NetworkManager.Singleton;
            if (_registered && nm != null && nm.PrefabHandler != null) nm.PrefabHandler.RemoveHandler(ZombiePrefab);
            foreach (var no in _all) if (no != null) Object.Destroy(no.gameObject);
        }

        void Warm(int n)
        {
            for (int i = 0; i < n; i++)
            {
                var go = Object.Instantiate(ZombiePrefab);
                go.name = "Zombie_" + _all.Count;
                // hər bədənin öz modeli yükləmə ekranında qurulur: doğulanda Instantiate/Destroy yoxdur
                var ai = go.GetComponent<ZombieAI>();
                if (ai != null) { ai.Skin = (byte)_all.Count; if (ai.Visual != null) ai.Visual.Prebuild(ai); }
                go.SetActive(false);
                var no = go.GetComponent<NetworkObject>();
                _all.Add(no); _free.Enqueue(no);
            }
        }

        public int FreeCount => _free.Count;

        NetworkObject Take(Vector3 pos, Quaternion rot)
        {
            if (_free.Count == 0) Warm(2);       // ehtiyat - normalda baş vermir (aktiv limit hovuzdan kiçikdir)
            var no = _free.Dequeue();
            no.transform.SetPositionAndRotation(pos, rot);
            no.gameObject.SetActive(true);
            return no;
        }

        void Return(NetworkObject no)
        {
            if (no == null) return;
            no.gameObject.SetActive(false);
            if (!_free.Contains(no)) _free.Enqueue(no);
        }

        /// <summary>Növbə boşdursa: heç yerdə işlənməyən bədənlər qaytarılır, silinmişlərin yerinə yenisi qurulur (raund bədənsiz qalmasın).</summary>
        public void Reclaim()
        {
            int gone = _all.RemoveAll(n => n == null);
            foreach (var no in _all) if (!no.IsSpawned && !_free.Contains(no)) { no.gameObject.SetActive(false); _free.Enqueue(no); }
            if (gone > 0) Warm(Mathf.Min(gone, GameConfig.PoolSize - _all.Count));
            if (gone > 0) Debug.LogWarning($"[BQ] Zombi hovuzu: {gone} bədən itmişdi, yenisi quruldu");
        }

        /// <summary>Server: hovuzdan zombi götür və şəbəkədə spawn et.</summary>
        public ZombieAI SpawnAt(Vector3 pos, Quaternion rot)
        {
            if (_free.Count == 0) return null;
            var no = Take(pos, rot);
            no.Spawn(true);
            return no.GetComponent<ZombieAI>();
        }
    }
}
