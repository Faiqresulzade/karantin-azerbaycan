// Baku Quarantine - import olunan hissəcik effektləri (Resources/FX/<ad>, Asset Store: Vefects URP). Prefab yoxdursa null - çağıran öz
// sadə effektinə qayıdır. "Loop" prefablar bir dəfə oynayır, vaxtı bitəndə silinir. Tezlik limiti mobil üçün (eyni ad, qısa interval).
using System.Collections.Generic;
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.Gameplay
{
    public static class Vfx
    {
        static readonly Dictionary<string, float> _next = new Dictionary<string, float>();

        public static bool Has(string key) => ArtLibrary.Load<GameObject>("FX/" + key) != null;

        /// <param name="minInterval">eyni effekt üçün minimum fasilə (s); 0 = limitsiz</param>
        public static GameObject Spawn(string key, Vector3 pos, Quaternion rot, float life = 3f, float scale = 1f, float minInterval = 0f)
        {
            if (minInterval > 0f)
            {
                if (_next.TryGetValue(key, out var t) && Time.time < t) return null;
                _next[key] = Time.time + minInterval;
            }
            var p = ArtLibrary.Load<GameObject>("FX/" + key);
            if (p == null) return null;
            var go = Object.Instantiate(p, pos, rot);
            if (!Mathf.Approximately(scale, 1f)) go.transform.localScale *= scale;
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>())
            {
                var m = ps.main; m.loop = false; m.stopAction = ParticleSystemStopAction.None;
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.Destroy(go, life);
            return go;
        }

        /// <summary>Davamlı (dövrlü) effekt obyektə bağlanır: bonus parıltısı, sandıq. Səs mənbələri susdurulur.</summary>
        public static GameObject Attach(string key, Transform parent, Vector3 localPos, float scale = 1f)
        {
            var p = ArtLibrary.Load<GameObject>("FX/" + key);
            if (p == null || parent == null) return null;
            var go = Object.Instantiate(p, parent, false);
            go.transform.localPosition = localPos;
            if (!Mathf.Approximately(scale, 1f)) go.transform.localScale *= scale;
            foreach (var a in go.GetComponentsInChildren<AudioSource>()) a.enabled = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
