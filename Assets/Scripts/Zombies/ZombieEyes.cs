// Karantin Azərbaycan - zombilərin yanan gözləri (BO2-nin əsas əlaməti): qaranlıqda uzaqdan yalnız sarı-narıncı gözlər görünür, öləndə sönür.
// Bütün gözlər bir mesh-dədir (bir çəkiliş): hər kadrda, animasiyadan sonra, ZombieAI.Active üzrə yenidən qurulur; ayrıca obyekt və işıq yoxdur.
using BakuQuarantine.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace BakuQuarantine.Zombies
{
    [DefaultExecutionOrder(200)]                 // animasiyadan və ZombieVisual-dan sonra
    public sealed class ZombieEyes : MonoBehaviour
    {
        const int Max = 128;                    // kvadrat sayı (zombi başına 4)
        Mesh _mesh; MeshRenderer _r;
        readonly Vector3[] _v = new Vector3[Max * 4]; readonly Color[] _c = new Color[Max * 4]; int _last;
        static readonly Color Core = new Color(1f, 0.66f, 0.24f), Halo = new Color(1f, 0.30f, 0.02f), CoreCold = new Color(0.75f, 0.92f, 1f), HaloCold = new Color(0.12f, 0.42f, 1f);

        void Start()
        {
            var src = Resources.Load<Material>("FX/M_FireAdd"); if (src == null) { enabled = false; return; }
            var go = new GameObject("ZombieEyes"); go.transform.SetParent(transform, false); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var uv = new Vector2[Max * 4]; var tri = new int[Max * 6];
            for (int i = 0; i < Max; i++)
            {
                int a = i * 4, t = i * 6; uv[a] = new Vector2(0, 0); uv[a + 1] = new Vector2(1, 0); uv[a + 2] = new Vector2(1, 1); uv[a + 3] = new Vector2(0, 1);
                tri[t] = a; tri[t + 1] = a + 2; tri[t + 2] = a + 1; tri[t + 3] = a; tri[t + 4] = a + 3; tri[t + 5] = a + 2;
            }
            _mesh = new Mesh { name = "ZombieEyes" }; _mesh.MarkDynamic(); _mesh.vertices = _v; _mesh.colors = _c; _mesh.uv = uv; _mesh.triangles = tri; _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _r = go.AddComponent<MeshRenderer>(); _r.shadowCastingMode = ShadowCastingMode.Off; _r.receiveShadows = false; _r.lightProbeUsage = LightProbeUsage.Off; _r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var mat = new Material(src) { name = "ZombieEyes" }; mat.SetTexture("_BaseMap", HitFx.GlowTex); mat.SetColor("_BaseColor", new Color(2.6f, 2.6f, 2.6f, 1f)); _r.sharedMaterial = mat;
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (_mesh == null || cam == null) return;
            var ct = cam.transform; var cp = ct.position; Vector3 right = ct.right, up = ct.up; int n = 0;
            foreach (var z in ZombieAI.Active)
            {
                if (z == null || z.IsDead || n > Max - 4) continue;
                var v = z.Visual; if (v == null || !v.TryEyes(out var a, out var b, out var fwd)) continue;
                var to = cp - a; float d = to.magnitude; if (d > 70f || d < 0.05f) continue;
                float face = Mathf.Clamp01((Vector3.Dot(fwd, to / d) + 0.10f) * 2.2f); if (face <= 0f) continue;      // arxadan baxanda parıltı başın kənarından görünməsin
                float core = Mathf.Clamp(d * 0.0026f, 0.024f, 0.10f);
                float near = Mathf.Clamp01((d - 1f) / 6f), halo = core * Mathf.Lerp(2.4f, 4.4f, near), ha = Mathf.Lerp(0.32f, 0.60f, near);      // yaxında parıltı "eynək" kimi görünməsin
                bool cold = z.Special.Value == ZombieAI.SpecialGhost || z.Special.Value == ZombieAI.SpecialVolt;
                Color hc = cold ? HaloCold : Halo, cc = cold ? CoreCold : Core; var push = to / d * 0.014f;
                Put(ref n, a + push, right, up, halo, hc, face * ha); Put(ref n, b + push, right, up, halo, hc, face * ha);
                Put(ref n, a + push, right, up, core, cc, face); Put(ref n, b + push, right, up, core, cc, face);
            }
            for (int i = n * 4; i < _last * 4; i++) _v[i] = Vector3.zero;                                              // artıq qalanlar: sıfır ölçülü
            if (n == 0 && _last == 0) return;
            _last = n; _mesh.vertices = _v; _mesh.colors = _c;
        }

        void Put(ref int n, Vector3 p, Vector3 right, Vector3 up, float size, Color c, float a)
        {
            int i = n++ * 4; float h = size * 0.5f; c = c.linear; c.a = a; right *= h; up *= h;
            _v[i] = p - right - up; _v[i + 1] = p + right - up; _v[i + 2] = p + right + up; _v[i + 3] = p - right + up;
            _c[i] = _c[i + 1] = _c[i + 2] = _c[i + 3] = c;
        }

        void OnDestroy() { if (_mesh != null) Destroy(_mesh); }
    }
}
