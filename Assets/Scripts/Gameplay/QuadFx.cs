// Karantin Azərbaycan - istiqamətli effekt kvadratları: lülə alovu, güllə izi, parıltı, zərbə halqası (Fire atlası) və qan sıçrantısı (Blood atlası).
// Hissəcik sistemi kvadratı istədiyimiz oxa yönəldə, bir atəşdə bir neçə hissəni eyni kadrda qura və lüləyə bağlaya bilmir. Burada hər qatın
// bütün kvadratları bir dinamik meshdir: bir çəkiliş, sabit massivlər, heç bir ayrılma. Boş olanda heç nə çəkilmir və hesablanmır.
using BakuQuarantine.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace BakuQuarantine.Gameplay
{
    [DefaultExecutionOrder(9500)]                        // silah və kamera öz yerini tutandan sonra
    public sealed class QuadFx : MonoBehaviour
    {
        // ---- Fire atlasının xanaları (T_FxMuzzle, 4x4)
        public const int Star = 0, Tongue = 4, Blast = 8, Arc = 10, Glow = 12, Ring = 13, Rays = 14, Hot = 15;

        enum Kind : byte { Face, Axis, Flat, Tracer }

        struct Quad
        {
            public Kind K; public bool Tied, Hold; public Transform Tr;
            public Vector3 P, V, A;                      // yer, sürət, ox (Axis/Tracer) və ya normal (Flat); Tied olanda lüləyə nisbətən
            public float S0, S1, W, T, Life, Roll, Dist;
            public Color C; public int Cell, Frames;
        }

        static QuadFx _fire, _blood;
        public static QuadFx Fire { get { if (_fire == null) _fire = Create("QuadFire", 72, 4, HitFx.FireAtlas(out bool s), s); return _fire; } }
        public static QuadFx Blood { get { if (_blood == null) _blood = Create("QuadBlood", 30, 8, HitFx.BloodAtlas(out bool s), s); return _blood; } }

        Quad[] _q; int _n, _next, _drawn, _grid;
        Mesh _mesh; MeshRenderer _r; Vector3[] _v; Color[] _c; Vector2[] _uv;

        /// <param name="sheet">atlas faylı var; yoxdursa bütün xanalar eyni tək şəkildir</param>
        static QuadFx Create(string name, int cap, int grid, Material mat, bool sheet)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); if (Application.isPlaying) DontDestroyOnLoad(go);
            var f = go.AddComponent<QuadFx>(); f._grid = sheet ? grid : 1; f._q = new Quad[cap];
            f._v = new Vector3[cap * 4]; f._c = new Color[cap * 4]; f._uv = new Vector2[cap * 4]; var idx = new int[cap * 6];
            for (int i = 0; i < cap; i++) { int a = i * 4, b = i * 6; idx[b] = a; idx[b + 1] = a + 1; idx[b + 2] = a + 2; idx[b + 3] = a; idx[b + 4] = a + 2; idx[b + 5] = a + 3; }
            f._mesh = new Mesh { name = name }; f._mesh.MarkDynamic(); f._mesh.vertices = f._v; f._mesh.colors = f._c; f._mesh.uv = f._uv; f._mesh.triangles = idx; f._mesh.bounds = Big;
            go.GetComponent<MeshFilter>().sharedMesh = f._mesh; f._r = go.GetComponent<MeshRenderer>(); f._r.sharedMaterial = mat;
            f._r.shadowCastingMode = ShadowCastingMode.Off; f._r.receiveShadows = false; f._r.lightProbeUsage = LightProbeUsage.Off; f._r.reflectionProbeUsage = ReflectionProbeUsage.Off; f._r.enabled = false;
            return f;
        }
        static readonly Bounds Big = new Bounds(Vector3.zero, Vector3.one * 4000f);

        void OnDestroy() { if (_mesh != null) Destroy(_mesh); if (_fire == this) _fire = null; if (_blood == this) _blood = null; }

        ref Quad Slot()
        {
            int i; if (_n < _q.Length) i = _n++; else { i = _next; _next = (_next + 1) % _q.Length; }
            _q[i] = default; return ref _q[i];
        }

        static Color Lin(Color c, float a) { c = c.linear; c.a = a; return c; }                 // mesh rəngi xətti fəzadadır; 1-dən böyük ola bilər (bloom)

        /// <summary>Kameraya baxan kvadrat. s0 -> s1: ölçü (m), roll: ekranda bucaq (dərəcə).</summary>
        public void Face(int cell, Vector3 p, Vector3 v, float s0, float s1, float life, Color c, float a, float roll, Transform tie = null)
        {
            ref var q = ref Slot(); q.K = Kind.Face; q.Cell = cell; q.S0 = s0; q.S1 = s1; q.Life = life; q.C = Lin(c, a); q.Roll = roll * Mathf.Deg2Rad; Place(ref q, p, v, Vector3.forward, tie);
        }

        /// <summary>Ox boyu uzanan, öz oxu ətrafında kameraya dönən kvadrat (alov dili): p - dibi, dir - istiqamət, w - enin uzunluğa nisbəti.</summary>
        public void Along(int cell, Vector3 p, Vector3 dir, float s0, float s1, float w, float life, Color c, float a, Transform tie = null)
        {
            ref var q = ref Slot(); q.K = Kind.Axis; q.Cell = cell; q.S0 = s0; q.S1 = s1; q.W = w; q.Life = life; q.C = Lin(c, a); Place(ref q, p, Vector3.zero, dir, tie);
        }

        /// <summary>Səthin üstündə yatan kvadrat (zərbə halqası, işıq ləkəsi).</summary>
        public void Flat(int cell, Vector3 p, Vector3 n, float s0, float s1, float life, Color c, float a)
        {
            ref var q = ref Slot(); q.K = Kind.Flat; q.Cell = cell; q.S0 = s0; q.S1 = s1; q.Life = life; q.C = Lin(c, a); q.Roll = Random.value * 6.28f; Place(ref q, p, Vector3.zero, n, null);
        }

        /// <summary>Qan sıçrantısı: atlasın bir sətri 8 kadr oynayır. side - ox boyu (soldan sağa), yoxsa kameraya baxan.</summary>
        public void Splash(bool side, Vector3 p, Vector3 dir, Vector3 v, float s0, float s1, float life, Color c, float a)
        {
            ref var q = ref Slot(); q.K = side ? Kind.Axis : Kind.Face; q.Cell = (side ? 4 + Random.Range(0, 4) : Random.Range(0, 4)) * 8; q.Frames = 8; q.Hold = true;
            q.S0 = s0; q.S1 = s1; q.W = 1f; q.Life = life; q.C = Lin(c, a); q.Roll = Random.Range(-0.4f, 0.4f); Place(ref q, p, v, dir, null);      // ağırlıq kadrların içindədir: az fırladılır
        }

        /// <summary>Uçan iz: a-dan b-yə speed m/s sürətlə gedən, len uzunluqda parlaq zolaq.</summary>
        public void Trace(Vector3 a, Vector3 b, float width, float len, float speed, Color c, float alpha)
        {
            var d = b - a; float dist = d.magnitude; if (dist < 0.3f) return;
            ref var q = ref Slot(); q.K = Kind.Tracer; q.Cell = Glow; q.S0 = width; q.S1 = len; q.Roll = speed; q.Dist = dist; q.Life = Mathf.Max(0.034f, (dist + len * 0.5f) / speed); q.C = Lin(c, alpha); q.P = a; q.A = d / dist;
        }

        static void Place(ref Quad q, Vector3 p, Vector3 v, Vector3 axis, Transform tie)
        {
            q.V = v; q.A = axis; q.P = p; if (tie == null) return;
            var inv = Quaternion.Inverse(tie.rotation); q.Tied = true; q.Tr = tie; q.P = inv * (p - tie.position); q.A = inv * axis;
        }

        void LateUpdate()
        {
            if (_n == 0) { if (_r.enabled) { Clear(0); Upload(); _r.enabled = false; } return; }
            var cam = HitFx.Cam; if (cam == null) return;
            Vector3 cp = cam.position, cr = cam.right, cu = cam.up; int k = 0; float dt = Time.deltaTime;
            for (int i = 0; i < _n; i++)
            {
                ref var q = ref _q[i];
                if (q.T >= q.Life || q.Tied && q.Tr == null) { _q[i] = _q[--_n]; i--; continue; }
                float t = q.T / q.Life, a = q.Hold ? 1f - Mathf.Clamp01((t - 0.6f) * 2.5f) : 1f - t * t, e = 1f - (1f - t) * (1f - t), s = Mathf.Lerp(q.S0, q.S1, e);
                var p = q.Tied ? q.Tr.position + q.Tr.rotation * q.P : q.P + q.V * q.T; var ax = q.Tied ? q.Tr.rotation * q.A : q.A;
                Vector3 o, x, y;                             // sol alt künc, en və hündürlük vektorları
                switch (q.K)
                {
                    case Kind.Face: { float c = Mathf.Cos(q.Roll), n = Mathf.Sin(q.Roll); x = (cr * c + cu * n) * s; y = (cu * c - cr * n) * s; o = p - (x + y) * 0.5f; break; }
                    case Kind.Axis: { y = Side(ax, cp - p, cr) * (s * q.W); if (q.Frames > 1 && y.y < 0f) y = -y; x = ax * s; o = p - x * 0.05f - y * 0.5f; break; }      // atlasda dilin dibi 5% içəridədir
                    case Kind.Flat: { var u = Vector3.Cross(ax, Mathf.Abs(ax.y) > 0.8f ? Vector3.right : Vector3.up).normalized; var w = Vector3.Cross(ax, u); float c = Mathf.Cos(q.Roll), n = Mathf.Sin(q.Roll); x = (u * c + w * n) * s; y = (w * c - u * n) * s; o = p - (x + y) * 0.5f; break; }
                    default:
                    {
                        float head = Mathf.Min(q.Dist, q.T * q.Roll + q.S1 * 0.6f), tail = Mathf.Max(0f, head - q.S1); var h = q.P + q.A * tail; float far = Vector3.Distance(cp, h);
                        x = q.A * Mathf.Max(0.05f, head - tail); y = Side(q.A, cp - h, cr) * Mathf.Max(q.S0, far * 0.0045f); o = h - y * 0.5f; a = 1f; break;      // uzaqda da görünsün
                    }
                }
                int v = k * 4, cell = q.Cell + (q.Frames > 1 ? Mathf.Min(q.Frames - 1, (int)(t * q.Frames)) : 0); k++;
                _v[v] = o; _v[v + 1] = o + y; _v[v + 2] = o + x + y; _v[v + 3] = o + x;
                if (_grid == 1) cell = 0; float g = 1f / _grid, u0 = cell % _grid * g, v0 = 1f - (cell / _grid + 1) * g;
                _uv[v] = new Vector2(u0, v0); _uv[v + 1] = new Vector2(u0, v0 + g); _uv[v + 2] = new Vector2(u0 + g, v0 + g); _uv[v + 3] = new Vector2(u0 + g, v0);
                var col = q.C; col.a *= a; _c[v] = _c[v + 1] = _c[v + 2] = _c[v + 3] = col;
                q.T += dt;                                   // yaş çəkiləndən sonra artır: ilk kadr həmişə tam parlaqdır
            }
            Clear(k); Upload(); if (!_r.enabled) _r.enabled = true;
        }

        static Vector3 Side(Vector3 axis, Vector3 toCam, Vector3 fallback) { var s = Vector3.Cross(axis, toCam); float m = s.magnitude; return m > 1e-3f * toCam.magnitude ? s / m : fallback; }

        void Clear(int from) { for (int i = from * 4; i < _drawn * 4; i++) _v[i] = Vector3.zero; _drawn = from; }
        void Upload() { _mesh.SetVertices(_v); _mesh.SetColors(_c); _mesh.SetUVs(0, _uv); _mesh.bounds = Big; }
    }
}
