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
        static List<(List<Vector3> pts, List<int> zone)> _loops;
        static List<(int zone, Vector2 min, Vector2 max)> _boxes;

        static void EnsureFresh()
        {
            var h = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (h == _sceneHandle) return;
            _sceneHandle = h; _byPrefix.Clear(); _route = null; _splits = null; _loops = null; _boxes = null;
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

        /// <summary>Dairəvi yollar (Loop_i_nnn_Zz markerləri): marşrutdan ayrılıb qayıdan küçələr, hər parçası öz zonası ilə.</summary>
        public static List<(List<Vector3> pts, List<int> zone)> Loops
        {
            get
            {
                EnsureFresh();
                if (_loops != null) return _loops;
                _loops = new List<(List<Vector3>, List<int>)>();
                foreach (var t in Find("Loop_"))
                {
                    var a = t.name.Split('_');
                    if (a.Length < 4 || !int.TryParse(a[1], out int k) || a[3].Length < 2 || !int.TryParse(a[3].Substring(1, 1), out int z)) continue;
                    while (_loops.Count <= k) _loops.Add((new List<Vector3>(), new List<int>()));
                    _loops[k].pts.Add(t.position); _loops[k].zone.Add(z);
                }
                return _loops;
            }
        }

        const float LoopHalf = 11f;                  // dairəvi yolun oynanan yarımeni (build_map.py LOOP_R + ehtiyat)

        static float SegDist(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a; ab.y = 0; var ap = p - a; ap.y = 0;
            float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            return (ap - ab * t).magnitude;
        }

        /// <summary>1, 2, 3 və ya 4 (arxa küçə) - nöqtə hansı zonadadır: ən yaxın yol parçasına görə.</summary>
        public static int ZoneOf(Vector3 p)
        {
            // yeni xəritələr (Blender: tools/blender/town): zonalar düz qutularla verilir - ZoneBox_<sıra>_<zona>_A / _B (iki künc)
            EnsureFresh();
            if (_boxes == null)
            {
                _boxes = new List<(int, Vector2, Vector2)>(); var l = Find("ZoneBox_");
                for (int i = 0; i + 1 < l.Count; i += 2)
                {
                    var n = l[i].name.Split('_'); if (n.Length < 4 || !int.TryParse(n[2], out int z)) continue;      // ZoneBox_<sıra>_<zona>_A
                    Vector3 a = l[i].position, b = l[i + 1].position;
                    _boxes.Add((z, new Vector2(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z)), new Vector2(Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z))));
                }
            }
            if (_boxes.Count > 0)
            {
                float best2 = float.MaxValue; int near = 1;
                for (int i = 0; i < _boxes.Count; i++)
                {
                    var (z, mn, mx) = _boxes[i]; float dx = Mathf.Max(0f, Mathf.Max(mn.x - p.x, p.x - mx.x)), dz = Mathf.Max(0f, Mathf.Max(mn.y - p.z, p.z - mx.y)), d2 = dx * dx + dz * dz;
                    if (d2 <= 0f) return z;
                    if (d2 < best2) { best2 = d2; near = z; }
                }
                return near;
            }
            var loops = Loops;
            if (loops.Count > 0)
            {
                float best = LoopHalf; int bz = 0;
                foreach (var (pts, zone) in loops)
                    for (int i = 1; i < pts.Count; i++) { float d = SegDist(p, pts[i - 1], pts[i]); if (d < best) { best = d; bz = zone[i - 1]; } }
                if (bz != 0)
                {
                    var r = Route; float rd = float.MaxValue;
                    for (int i = 1; i < r.Count; i++) rd = Mathf.Min(rd, SegDist(p, r[i - 1], r[i]));
                    if (best < rd) return bz;
                }
            }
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

        /// <summary>Yol nöqtəsi: 0..1 - əsas marşrut, 10..11 - 1-ci dairəvi yol, 20..21 - 2-ci (GameSetup düzülüşü üçün).</summary>
        public static Vector3 PathPoint(float f)
        {
            int k = Mathf.FloorToInt(f / 10f);
            if (k <= 0) return RoutePoint(f);
            return k - 1 < Loops.Count ? PointOn(Loops[k - 1].pts, f - k * 10f) : RoutePoint(0.5f);
        }

        public static Vector3 RoutePoint(float f) => PointOn(Route, f);

        static Vector3 PointOn(List<Vector3> r, float f)
        {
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
