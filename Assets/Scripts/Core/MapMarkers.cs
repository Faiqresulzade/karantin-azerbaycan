// Baku Quarantine - Blender-dən gələn marker (Empty) obyektlərinə giriş.
// Xəritə FBX-də: PlayerSpawn_N, ZombieSpawn_N, Route_NNN, Generator_N, ZoneBarricade_*, BossSpawn, ExtractionZone, HelicopterLanding.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BakuQuarantine.Core
{
    public static class MapMarkers
    {
        static readonly Dictionary<string, List<Transform>> _byPrefix = new Dictionary<string, List<Transform>>();
        static List<Vector3> _route;
        static float[] _splits;
        static int _sceneHandle = -1;

        static void EnsureFresh()
        {
            var h = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (h == _sceneHandle) return;
            _sceneHandle = h; _byPrefix.Clear(); _route = null; _splits = null;
        }

        public static List<Transform> Find(string prefix)
        {
            EnsureFresh();
            if (_byPrefix.TryGetValue(prefix, out var list) && list.All(t => t != null)) return list;
            list = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name.StartsWith(prefix)).OrderBy(t => t.name, System.StringComparer.Ordinal).ToList();
            _byPrefix[prefix] = list;
            return list;
        }

        public static Transform First(string name) => Find(name).FirstOrDefault(t => t.name == name) ?? Find(name).FirstOrDefault();

        public static List<Vector3> Route
        {
            get
            {
                EnsureFresh();
                if (_route == null) _route = Find("Route_").Select(t => t.position).ToList();
                return _route;
            }
        }

        /// <summary>Nöqtənin marşrut üzrə yeri (0 = Qoşa Qala, 1 = Qız Qalası).</summary>
        public static float RouteFraction(Vector3 p)
        {
            var r = Route;
            if (r.Count < 2) return 0f;
            float total = 0f; var cum = new float[r.Count];
            for (int i = 1; i < r.Count; i++) { total += Vector3.Distance(r[i - 1], r[i]); cum[i] = total; }
            float best = float.MaxValue, bestS = 0f;
            for (int i = 1; i < r.Count; i++)
            {
                Vector3 a = r[i - 1], b = r[i], ab = b - a;
                float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                var q = a + ab * t;
                float d = (new Vector2(q.x - p.x, q.z - p.z)).sqrMagnitude;
                if (d < best) { best = d; bestS = cum[i - 1] + ab.magnitude * t; }
            }
            return total > 0 ? bestS / total : 0f;
        }

        /// <summary>1, 2 və ya 3 - nöqtə hansı zonadadır.</summary>
        public static int ZoneOf(Vector3 p)
        {
            float f = RouteFraction(p);
            return f < ZoneSplit(1) ? 1 : f < ZoneSplit(2) ? 2 : 3;
        }

        /// <summary>Zona sərhədi (1: 1→2, 2: 2→3) marşrut faizi kimi: xəritədəki ZoneBarricade markerlərindən,
        /// yoxdursa GameConfig dəyərləri. Hər xəritə öz sərhədlərini Blender-də təyin edir.</summary>
        public static float ZoneSplit(int i)
        {
            EnsureFresh();
            if (_splits == null)
            {
                _splits = new[] { GameConfig.ZoneSplit1, GameConfig.ZoneSplit2 };
                var b1 = First("ZoneBarricade_1to2"); var b2 = First("ZoneBarricade_2to3");
                if (b1 != null && b1.name == "ZoneBarricade_1to2") _splits[0] = RouteFraction(b1.position);
                if (b2 != null && b2.name == "ZoneBarricade_2to3") _splits[1] = RouteFraction(b2.position);
                if (_splits[1] <= _splits[0]) _splits = new[] { GameConfig.ZoneSplit1, GameConfig.ZoneSplit2 };
            }
            return _splits[Mathf.Clamp(i, 1, 2) - 1];
        }

        public static Vector3 RoutePoint(float f)
        {
            var r = Route;
            if (r.Count == 0) return Vector3.zero;
            if (r.Count == 1) return r[0];
            float total = 0f;
            for (int i = 1; i < r.Count; i++) total += Vector3.Distance(r[i - 1], r[i]);
            float s = Mathf.Clamp01(f) * total;
            for (int i = 1; i < r.Count; i++)
            {
                float L = Vector3.Distance(r[i - 1], r[i]);
                if (s <= L) return Vector3.Lerp(r[i - 1], r[i], L > 0 ? s / L : 0f);
                s -= L;
            }
            return r[r.Count - 1];
        }
    }
}
