// Baku Quarantine - səhnədəki komponentlərin sabit sıralı siyahısı (hər peer-də eyni sıra; səhnə dəyişəndə yenilənir).
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BakuQuarantine.World
{
    public static class SceneRegistry
    {
        static readonly Dictionary<System.Type, (int handle, System.Collections.IList list, int checkedFrame)> _cache = new Dictionary<System.Type, (int, System.Collections.IList, int)>();

        public static List<T> Get<T>(System.Func<T, int> order) where T : Component
        {
            int h = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (_cache.TryGetValue(typeof(T), out var e) && e.handle == h)
            {
                var cached = (List<T>)e.list;
                // silinmiş obyekt yoxlaması saniyədə bir dəfə (əvvəl hər çağırışda LINQ + bütün siyahı)
                if (Time.frameCount - e.checkedFrame < 60) return cached;
                bool ok = true;
                for (int i = 0; i < cached.Count; i++) if (cached[i] == null) { ok = false; break; }
                if (ok) { _cache[typeof(T)] = (h, cached, Time.frameCount); return cached; }
            }
            var list = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .OrderBy(order).ThenBy(x => x.name, System.StringComparer.Ordinal).ToList();
            _cache[typeof(T)] = (h, list, Time.frameCount);
            return list;
        }

        public static void Clear() => _cache.Clear();
    }
}
