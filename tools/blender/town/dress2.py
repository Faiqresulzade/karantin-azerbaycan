"""Küçə əşyaları 2: hər iki xəritəyə ikinci qat əşya - köşk, piştaxta, qaz borusu, elan, çadır, karantin qalıqları, zibil, yarpaq.
   Xəritənin öz quruluşu dəyişmir: icheri.py / may28.py build() sonunda `import dress2; dress2.icheri()` / `dress2.may28(asset)` çağırır (COLP.build-dən əvvəl).
   Qaydalar (Rules) markerlərdən hesablanır: yol zolağı, pəncərə qabağı, avtomat qabağı, doğulma nöqtəsi - kolliziyalı əşya ora düşsə yığım dayanır (check()).
   Obyekt adları: Dress2_* (iri), Det_D2* (xırda, uzaqda kəsilir), Prop_* (skan edilmiş), Asset_* markeri (LOD-lu hazır model).
   python3 dress2.py --check yeni.blend köhnə.blend Icheri|May28   yoxlama: markerlər eynidir, qaydalar, pəncərə qabağı, çatılan yerlər (yanlarında _play.json olmalıdır)
   python3 dress2.py --palette <Assets>                              TP_d2pal teksturaları və Models/Town/props.json yazısı (export.py-dən sonra bir dəfə)
   DRESS2=soft (qayda pozuntusunda dayanma), -v (obyekt siyahısı), preview (İçərişəhər hazır modellərinin önizləməsi)"""
import os, math, random, json
import bpy
from mathutils import Vector as V, Matrix
from mathutils.bvhtree import BVHTree
from kit import *
import play
from play import COL, COLP, PLACES, MARK, cbox, cpost, lamp, prop, mark

LIFE = os.environ.get("TOWN_CARS", "") + "/Models/Town/Life_%s.json"


# ================================================================ qaydalar: hara əşya qoymaq olmaz
class Rules:
    """why(x, y) -> qaydanın adı və ya None."""
    HALF = dict(I_Box=1.15, I_Pap=1.1, I_Bench=1.0, I_Perk=.85, I_Reward=.95, I_Ritual=1.0, I_Part=.6, I_Nar=.6, Torch=.6, TrapPanel=.6)

    def __init__(self, marks, places, bars, key):
        self.seg, self.rect, self.circ = [], [], []; line = {}
        for n, x, y, z, fx, fy in marks:
            if n.startswith(("Route_", "Loop_")): line.setdefault(n[:6], []).append((n, x, y))
            elif n.startswith("ZombieSpawn"): self.circ.append((x, y, 2.05, "canlı doğulma"))
            elif n.startswith("PlayerSpawn"): self.circ.append((x, y, 2.3, "canlı doğulma"))
            elif n.startswith("BossSpawn"): self.circ.append((x, y, 2.8, "canlı doğulma"))
            elif n.startswith("Generator"): self.circ.append((x, y, 1.9, "yer " + n)); self.rect.append((x, y, fx, fy, 1.3, 0, 3.3, "yer " + n))
            elif n.startswith(("ExtractionZone", "Helicopter")): self.circ.append((x, y, 4.2, "çıxış"))
            elif n.startswith("FireBarrel"): self.circ.append((x, y, .7, "əşya çəllək"))
        for k, l in line.items():
            l.sort(); self.seg += [(a[1], a[2], b[1], b[2]) for a, b in zip(l, l[1:])]
        for n, p in places.items():
            if n.startswith("Trap_"): h = p[5]; s = (p[4], -p[3]); self.rect.append((p[0] - p[3] * 1.4, p[1] - p[4] * 1.4, p[3], p[4], h, 0, 2.8, "tələ")); continue
            if n.startswith("I_Win"): self.rect.append((p[0], p[1], p[3], p[4], 1.0, -.6, 2.65, "pəncərə " + n)); continue
            h = next((v for q, v in self.HALF.items() if n.startswith(q)), .8); self.rect.append((p[0], p[1], p[3], p[4], h, -.1, 2.25, "yer " + n))
        for t, x, y, w, h, fx, fy in bars: self.rect.append((x - fx * 2.05, y - fy * 2.05, fx, fy, w / 2 + .3, 0, 4.1, "maneə " + t))
        f = LIFE % {"Icheri": "icherisheher", "May28": "may28"}[key]
        if os.path.exists(f):
            L = json.load(open(f))
            for q in L.get("props", []) + L.get("radios", []): self.circ.append((q["x"], q["z"], .42, "əşya canlı küçə"))

    def passage(self, x, y, nx, ny, w, d0=-1.2, d1=2.2): self.rect.append((x, y, nx, ny, w / 2 + .15, d0, d1, "keçid"))

    def why(self, x, y, m=0.0):
        for ax, ay, bx, by in self.seg:
            dx, dy = bx - ax, by - ay; t = clamp(((x - ax) * dx + (y - ay) * dy) / max(1e-6, dx * dx + dy * dy))
            if math.hypot(x - ax - dx * t, y - ay - dy * t) < 1.25 + m: return "yol"
        for px, py, nx, ny, h, d0, d1, t in self.rect:
            d = (x - px) * nx + (y - py) * ny; s = (x - px) * ny - (y - py) * nx
            if d0 - m < d < d1 + m and abs(s) < h + m: return t
        for px, py, r, t in self.circ:
            if math.hypot(x - px, y - py) < r + m: return t
        return None


# ================================================================ sadə hissələr (modelin öz koordinatı: x sağ, ön üz -y, yer z = 0)
W0, I0 = (0, .3, 1, 0), (0, .25, 1, 0)
WOOD, IRON, PAINT, WHITE, CLOTH, SACK, BOARD, TIN, TRIM, BLACK = "M_TownWood", "M_TownIron", "M_TownPaint", "M_TownWhite", "M_TownCloth", "M_TownSack", "M_TownBoard", "M_TownTin", "M_TownTrim", "M_TownBlack"
NAR, BREAD, PLATE, YEL, COP, CARPET, CONC, GREEN, ORANGE, GLASS, DARK, SHUT, RAILM = "M_TownNar", "M_TownBread", "M_TownPlate", "M_TownYellow", "M_TownCopper", "M_TownCarpet", "M_TownConc", "M_TownTrainG", "M_TownOrange", "M_TownGlass", "M_TownDark", "M_TownShutter", "M_TownRail"


class K(Buf):
    """Model: iri hissə (Dress2_*), xırda hissə s.d (Det_*), kolliziya qutuları s.box."""
    def __init__(s): super().__init__("k"); s.d = Buf("d"); s.box = []
    def solid(s, x0, y0, x1, y1, z1, z0=-.1): s.box.append((x0, y0, x1, y1, z0, z1)); return s


def box(b, c, s, mat, col=W0, rot=0.0, tx=0.0, ty=0.0, bottom=False):
    """Yonulmamış qutu (10-12 üçbucaq): tx - x oxu, ty - y oxu ətrafında əyilmə, sonra rot."""
    hx, hy, hz = s[0] / 2, s[1] / 2, s[2] / 2; M = Matrix.Rotation(rot, 3, 'Z') @ Matrix.Rotation(ty, 3, 'Y') @ Matrix.Rotation(tx, 3, 'X'); c = V(c)
    P = lambda i, j, k: c + M @ V((i * hx, j * hy, k * hz))
    F = [((-1, -1, -1), (1, -1, -1), (1, -1, 1), (-1, -1, 1)), ((1, 1, -1), (-1, 1, -1), (-1, 1, 1), (1, 1, 1)), ((-1, 1, -1), (-1, -1, -1), (-1, -1, 1), (-1, 1, 1)), ((1, -1, -1), (1, 1, -1), (1, 1, 1), (1, -1, 1)), ((-1, -1, 1), (1, -1, 1), (1, 1, 1), (-1, 1, 1))]
    if bottom: F.append(((-1, 1, -1), (1, 1, -1), (1, -1, -1), (-1, -1, -1)))
    for i, f in enumerate(F): b.poly([P(*q) for q in f], mat, (col[0], clamp(col[1] - (.1 if i == 4 else 0)), col[2], col[3] if len(col) > 3 else 0))


def turn(b, o, ax, prof, mat, n=10, col=I0, cap0=False, cap1=False, sweep_=1.0):
    """Ox ətrafında fırlanma: prof = [(radius, oxboyu məsafə)]."""
    o, ax = V(o), V(ax).normalized(); s = ax.cross(V((0, 0, 1))); s = s.normalized() if s.length > .05 else V((1, 0, 0)); u = ax.cross(s); full = sweep_ >= .999; m = n if full else n + 1
    L = [[o + ax * h + (s * math.cos(2 * math.pi * sweep_ * i / n) + u * math.sin(2 * math.pi * sweep_ * i / n)) * r for i in range(m)] for r, h in prof]
    d = 0.0
    for a, (A, B) in enumerate(zip(L, L[1:])):
        e = math.hypot(prof[a + 1][0] - prof[a][0], prof[a + 1][1] - prof[a][1]); k = 2 * math.pi * sweep_ * max(prof[a][0], prof[a + 1][0]) / n
        for i in range(n): j = (i + 1) % m; b.poly([A[i], A[j], B[j], B[i]], mat, col, uv=[(k * i, d), (k * (i + 1), d), (k * (i + 1), d + e), (k * i, d + e)])
        d += e
    if cap0: b.poly(L[0][::-1], mat, col)
    if cap1: b.poly(L[-1], mat, col)
    return L


def rod(b, p, q, r, mat=IRON, n=6, col=I0, caps=False): d = V(q) - V(p); turn(b, p, d, [(r, 0), (r, d.length)], mat, n, col, caps, caps)
def lat(b, x, y, z, prof, mat, n=10, col=W0, cap1=False): turn(b, (x, y, z), (0, 0, 1), prof, mat, n, col, False, cap1)
def two(b, q, mat, col=W0, uv=None):
    """İki üzlü nazik parça. Arxa üz 4 mm aralıdır: eyni nöqtələrdəki iki üzü Buf.build birləşdirəndə biri itir."""
    q = [V(p) for p in q]; n = V((0, 0, 0))
    for i in range(1, len(q) - 1): n += (q[i] - q[0]).cross(q[i + 1] - q[0])
    n = n.normalized() * .004 if n.length > 1e-9 else n; b.poly(q, mat, col, uv=uv); h = [q[0]] + q[:0:-1]; b.poly([p - n for p in h], mat, (col[0], clamp(col[1] + .15), .7, col[3] if len(col) > 3 else 0), uv=[uv[0]] + list(uv)[:0:-1] if uv else None)


def sheet(b, P, nu, nv, mat, col=W0, w=1.0, h=1.0, back=True, uv=None):
    """Parça / kağız: P(s, t) -> nöqtə, s, t = 0..1. Qalınlığı yoxdur, iki üzlüdür."""
    G = [[V(P(i / nu, j / nv)) for j in range(nv + 1)] for i in range(nu + 1)]; T = uv or (lambda s, t: (s * w, t * h)); N = {}; c2 = (col[0], clamp(col[1] + .15), .7, col[3] if len(col) > 3 else 0)
    if back:                                                                 # arxa üz 4 mm geridə (hamar normallarla)
        for i in range(nu + 1):
            for j in range(nv + 1): n = (G[min(i + 1, nu)][j] - G[max(i - 1, 0)][j]).cross(G[i][min(j + 1, nv)] - G[i][max(j - 1, 0)]); N[i, j] = G[i][j] - (n.normalized() * .004 if n.length > 1e-9 else n)
    for i in range(nu):
        for j in range(nv):
            q = [G[i][j], G[i + 1][j], G[i + 1][j + 1], G[i][j + 1]]; t = [T(a / nu, c / nv) for a, c in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))]
            b.poly(q, mat, col, uv=t)
            if back: b.poly([N[a] for a in ((i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j))], mat, c2, uv=[t[0], t[3], t[2], t[1]])      # eyni küncdən başlayır: diaqonal üst-üstə düşsün


_T = {}
def txt(b, body, f, u, v, out, size, mat=WHITE, res=1, col=(0, .2, 1, 0), bend=0.0):
    """Yazı: ayrıca obyekt yaratmadan b-yə yazılır. f: Frame (yazı f.n tərəfə baxır), (u, v) mərkəz. bend: silindrin radiusu (yazı üfüqi çənin yanına əyilir)."""
    key = (body, res)
    if key not in _T:
        c = bpy.data.curves.new("T", 'FONT'); c.body = body; c.size = 1; c.resolution_u = res; c.align_x = 'CENTER'; c.align_y = 'CENTER'; o = bpy.data.objects.new("T", c); me = o.to_mesh(); me.calc_loop_triangles()
        import bmesh; bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4); bmesh.ops.join_triangles(bm, faces=bm.faces, angle_face_threshold=3.1, angle_shape_threshold=3.1)
        _T[key] = [[(v.co.x, v.co.y) for v in p.verts] for p in bm.faces]; bm.free(); o.to_mesh_clear(); bpy.data.objects.remove(o); bpy.data.curves.remove(c)
    for p in _T[key]:
        q = [f.at(u + x * size, v + y * size, out) if not bend else f.at(u + x * size, v + bend * math.sin(y * size / bend), out - bend * (1 - math.cos(y * size / bend))) for x, y in p]; n = (q[1] - q[0]).cross(q[2] - q[0])
        b.poly(q if n.dot(f.n) >= 0 else q[::-1], mat, col)


def front(w, y=0.0): return Frame((-w / 2, y), (w / 2, y))                    # -y-ə baxan üz
def back_(w, y=0.0): return Frame((w / 2, y), (-w / 2, y))                    # +y-ə baxan üz


def panel(b, f, u0, u1, v0, v1, out, mat, col=W0): b.poly([f.at(u0, v0, out), f.at(u1, v0, out), f.at(u1, v1, out), f.at(u0, v1, out)], mat, col)


def wheel(b, c, ax, R, tyre=BLACK, rim=RAILM, w=.05, n=14, spokes=8, solid=False):
    c, ax = V(c), V(ax).normalized(); turn(b, c - ax * w / 2, ax, [(R - w * 1.1, 0), (R, w * .15), (R, w * .85), (R - w * 1.1, w), (R - w * 1.1, 0)], tyre, n)
    if solid: [turn(b, c + ax * w * .3 * s, ax * s, [(R - w * 1.05, 0), (R * .3, .015), (R * .18, .05)], rim, n, I0, False, True) for s in (-1, 1)]; return
    s = ax.cross(V((0, 0, 1))); s = s.normalized() if s.length > .05 else V((1, 0, 0)); u = ax.cross(s); turn(b, c - ax * w * .8, ax, [(R * .12, 0), (R * .12, w * 1.6)], rim, 6, I0, True, True)
    for i in range(spokes): a = 2 * math.pi * i / spokes; d = s * math.cos(a) + u * math.sin(a); beam(b, c + d * R * .1, c + d * (R - w), .012 if w < .06 else w * .45, .012 if w < .06 else w * .45, rim)


def fruits(b, x0, y0, x1, y1, z, r, mat, rnd, layers=2, n=5, slope=0.0):
    """Meyvə təpəsi: üst yarımkürələr (hərəsi 13 üçbucaq)."""
    for L in range(layers):
        y = y0 + r * (1 + L)
        while y < y1 - r * (.6 + L):
            x = x0 + r * (1 + L)
            while x < x1 - r * (.6 + L):
                if rnd.random() > .06 + .5 * L: turn(b, (x + rnd.uniform(-.2, .2) * r, y + rnd.uniform(-.2, .2) * r, z + L * r * 1.35 + slope * (y - y0) + rnd.uniform(-.15, .1) * r), (rnd.uniform(-.2, .2), rnd.uniform(-.2, .2), 1), [(r, 0), (r * .78, r * .62), (r * .2, r * .95)], mat, n, (0, rnd.uniform(0, .5), 1, 0), False, True)
                x += r * 2.05
            y += r * 1.9


def slat_crate(b, x, y, z, w=.55, d=.38, h=.24, rot=0.0, rnd=random, fill=None, slope=0.0):
    """Taxta yeşik: aralı taxtalar; fill: içindəki malın materialı."""
    M = Matrix.Translation((x, y, z)) @ Matrix.Rotation(rot, 4, 'Z') @ Matrix.Rotation(slope, 4, 'X'); q = Buf("q"); g = (0, rnd.uniform(.2, .55), 1, 0)
    for sy in (-1, 1):
        for k in (0, 1): box(q, (0, sy * d / 2, h * (.26 + .48 * k)), (w, .014, h * .4), WOOD, g)
    for sx in (-1, 1):
        for k in (0, 1): box(q, (sx * w / 2, 0, h * (.26 + .48 * k)), (.014, d, h * .4), WOOD, g)
        for sy in (-1, 1): box(q, (sx * (w / 2 - .02), sy * (d / 2 - .02), h / 2 + .01), (.03, .03, h + .02), WOOD, g)
    q.poly([(-w / 2, -d / 2, h * (.55 if fill else .06)), (w / 2, -d / 2, h * (.55 if fill else .06)), (w / 2, d / 2, h * (.55 if fill else .06)), (-w / 2, d / 2, h * (.55 if fill else .06))], fill or WOOD, (0, .9, .6, 0))
    if fill: fruits(q, -w / 2 + .01, -d / 2 + .01, w / 2 - .01, d / 2 - .01, h * .72, .054, fill, rnd, 2)
    copy(b, q, M)


def copy(dst, src, M, shade=None):
    """Buf-u matrislə köçürür (UV saxlanır)."""
    N = M.to_3x3()
    for f, m in zip(src.f, src.m):
        p = [M @ src.v[i] for i in f]; c = [src.c[i] for i in f]
        if shade: c = [shade(src.v[i], q) for i, q in zip(f, c)]
        dst.poly(p, src.mats[m], c, [src.uv[i] for i in f])


def cwire(b, p, q, R=.28, r=.007, turns=None):
    """Spiral tikanlı məftil."""
    p, q = V(p), V(q); d = q - p; n = max(6, int((turns or d.length / .22) * 7)); s = V((-d.y, d.x, 0)).normalized(); tube(b, [p + d * i / n + (s * math.cos(i * .898) + V((0, 0, 1)) * math.sin(i * .898)) * R for i in range(n + 1)], r, RAILM, 3)
    for i in range(3, n, 5): c = p + d * i / n + (s * math.cos(i * .898) + V((0, 0, 1)) * math.sin(i * .898)) * R; box(b, c, (.05, .004, .012), RAILM, I0, i * .7, .6)


# ================================================================ modellər: bazar və məhəllə
def m_stall(r, wares="nar", w=2.5, stripe=(CLOTH, SACK), sign=None):
    """Bazar piştaxtası: maili vitrində yeşiklər, zolaqlı parusin dam, tərəzi, qiymət kağızları."""
    k = K(); b, d = k, k.d; h0, h1 = 2.22, 2.66; D = 1.15
    for x in (-w / 2, w / 2): box(b, (x, -D / 2, h0 / 2 - .03), (.075, .075, h0 + .06), WOOD, W0); box(b, (x, D / 2, h1 / 2 - .03), (.075, .075, h1 + .06), WOOD, W0); beam(b, (x, -D / 2 - .22, h0 - .07), (x, D / 2, h1), .06, .06); beam(b, (x, -D / 2, .32), (x, D / 2, .32), .05, .07)
    for y, z in ((-D / 2, h0), (D / 2, h1)): beam(b, (-w / 2 - .08, y, z), (w / 2 + .08, y, z), .06, .08)
    for i in range(5): y = -D / 2 + .1 + .235 * i; z = .74 + .045 * i; box(b, (0, y, z), (w - .06, .215, .03), WOOD, (0, r.uniform(.2, .5), 1, 0), 0, .19)
    for i in range(int(w / .17)): x = -w / 2 + .1 + .17 * i; box(b, (x, -D / 2 - .02, .37), (.155, .022, r.uniform(.6, .68)), PAINT, (0, r.uniform(.3, .7), 1, 0), 0, 0, r.uniform(-.02, .02))
    n = 10                                                                      # zolaqlı dam, sallanan saçaq
    for i in range(n):
        x0, x1 = -w / 2 - .12 + (w + .24) * i / n, -w / 2 - .12 + (w + .24) * (i + 1) / n; m = stripe[i % 2]; sg = lambda x: .05 * math.sin((x + w / 2) / w * math.pi * 2.6) ** 2
        z = lambda x, t: h0 - .02 + (h1 - h0) * t - .06 * math.sin(math.pi * t) - sg(x) * math.sin(math.pi * t); Y = lambda t: -D / 2 - .3 + (D + .36) * t
        sheet(b, lambda s, t: (x0 + (x1 - x0) * s, Y(t), z(x0 + (x1 - x0) * s, t)), 1, 3, m, (0, .35 + .1 * (i % 3), 1, 0), .27, 1.6); two(b, [V((x0, Y(0), z(x0, 0) - .1)), V(((x0 + x1) / 2, Y(0) - .01, z(x0, 0) - .17)), V((x1, Y(0), z(x1, 0) - .1)), V((x1, Y(0), z(x1, 0))), V((x0, Y(0), z(x0, 0)))], m, (0, .45, 1, 0))
    if wares == "nar":
        F = [NAR, BREAD, NAR, ORANGE, "LEAF1", NAR]; c = int((w - .1) / .6)
        for i in range(c):
            for j in range(2): slat_crate(d, -w / 2 + .35 + .6 * i, -D / 2 + .22 + .44 * j, .765 + .085 * j, .56, .4, .15, r.uniform(-.04, .04), r, F[(i * 2 + j) % 6] if r.random() > .12 else None, .19)
        for i in range(c): x = -w / 2 + .35 + .6 * i + .1; box(d, (x, -D / 2 - .02, .97), (.13, .008, .09), WHITE, W0, r.uniform(-.2, .2), -.3)
        lat(d, w / 2 - .3, .36, .93, [(.1, 0), (.1, .03), (.03, .06), (.03, .22), (.0, .22)], RAILM, 8); lat(d, w / 2 - .3, .36, 1.15, [(.02, 0), (.15, .03), (.16, .045), (.15, .042), (.002, .012)], COP, 10)                   # tərəzi
        for i in range(5): x = -w / 2 + .3 + i * .42 + r.uniform(-.1, .1); L = r.uniform(.25, .4); [turn(d, (x + r.uniform(-.03, .03), D / 2 - .1, h1 - .16 - L * j / 5), (0, 0, 1), [(.022, -.03), (.035, 0), (.012, .035)], NAR if i % 2 else BREAD, 5) for j in range(6)]      # ipə düzülmüş bibər, sarımsaq
    elif wares == "copper":
        S = ([(.07, 0), (.12, .05), (.13, .13), (.06, .2), (.035, .29), (.06, .33)], [(.06, 0), (.17, .05), (.18, .07), (.168, .065), (.05, .012), (.002, .012)], [(.05, 0), (.1, .08), (.08, .18), (.03, .22), (.028, .32), (.05, .36)], [(.09, 0), (.13, .04), (.13, .15), (.12, .16), (.115, .06), (.002, .02)])
        for i in range(9): lat(d, -w / 2 + .24 + .25 * i, r.uniform(-.38, -.2), .81, S[i % 4], COP, 9); lat(d, -w / 2 + .2 + .26 * i, r.uniform(.1, .3), .9, S[(i * 3 + 1) % 4], COP, 9)
        for i in range(4): p = V((-w / 2 + .4 + .58 * i, D / 2 - .06, 1.72)); turn(d, p, (0, -1, .1), [(.002, -.012), (.19, -.01), (.205, .015), (.195, .016), (.14, .0), (.002, .004)], COP, 12); beam(d, p, p + V((0, 0, .5)), .006, .006, BLACK)
    elif wares == "books":
        for i in range(26): x = -w / 2 + .14 + (i % 13) * .185; j = i // 13; t = r.uniform(.03, .09); box(d, (x, -D / 2 + .22 + .42 * j, .79 + .08 * j + t / 2), (.15, .21, t), (NAR, PLATE, WHITE, BOARD, "CREAM", "MINT", "OLIVE")[r.randrange(7)], W0, r.uniform(-.15, .15), .19)
    if sign: beam(b, (-w * .38, -D / 2 - .1, h0 + .2), (w * .38, -D / 2 - .1, h0 + .2), .03, .3, BOARD); txt(d, sign, front(w, -D / 2 - .12), w / 2, h0 + .2, .004, .19, "M_TownText")
    return k.solid(-w / 2, -D / 2 - .03, w / 2, D / 2 + .03, 1.05)


def m_teatable(r, stools=3, nerd=True):
    """Çay süfrəsi: dəyirmi masa, samovar, armudu stəkanlar, qənd qabı, nərd taxtası, kətillər."""
    k = K(); b, d = k, k.d; H = .72; lat(b, 0, 0, H - .04, [(.02, 0), (.46, 0), (.48, .02), (.46, .04)], WOOD, 14, (0, .3, 1, 0), True)
    for a in (0, 1.571, 3.142, 4.712): beam(b, (.36 * math.cos(a + .785), .36 * math.sin(a + .785), -.03), (.22 * math.cos(a + .785), .22 * math.sin(a + .785), H - .03), .045, .045)
    import baku; baku.samovar(d, .02, .2, H, .8, -1.2)
    for a in (3.6, 4.9, 5.9, .2)[:stools + 1]:
        x, y = .32 * math.cos(a), .32 * math.sin(a); lat(d, x, y, H, [(.03, 0), (.062, .014), (.055, .01), (.002, .005)], WHITE, 9); lat(d, x, y, H + .006, [(.018, 0), (.03, .025), (.02, .055), (.03, .09)], GLASS, 7); lat(d, x, y, H + .008, [(.016, 0), (.026, .024), (.018, .05), (.02, .06)], NAR, 6, W0, True)
    lat(d, -.12, -.12, H, [(.03, 0), (.07, .04), (.075, .05), (.066, .046), (.002, .02)], COP, 9); [box(d, (-.12 + r.uniform(-.03, .03), -.12 + r.uniform(-.03, .03), H + .045), (.018, .018, .018), WHITE, W0, r.uniform(0, 3)) for _ in range(5)]
    if nerd:
        x, y, a = .1, -.16, .4; c, s = math.cos(a), math.sin(a); box(d, (x, y, H + .012), (.36, .3, .024), BOARD, W0, a); P = lambda u, v: (x + u * c - v * s, y + u * s + v * c, H + .0255)
        for i in range(12): u = -.155 + .0245 * i + (.03 if i > 5 else 0); m = WHITE if i % 2 else BREAD; d.poly([P(u - .011, -.135), P(u + .011, -.135), P(u, -.03)], m); d.poly([P(u + .011, .135), P(u - .011, .135), P(u, .03)], m)
        for i in range(11): lat(d, *P(r.choice((-1, 1)) * r.uniform(.03, .15), r.choice((-1, 1)) * r.uniform(.05, .12))[:2], H + .025, [(.011, 0), (.011, .007)], WHITE if i % 2 else BLACK, 6, W0, True)
    for i in range(stools):
        a = 3.5 + i * 2.0 + r.uniform(-.2, .2); x, y = .78 * math.cos(a), .78 * math.sin(a); t = i == 1 and r.random() < .6; q = Buf("q"); box(q, (0, 0, .43), (.32, .32, .035), WOOD, W0, 0, 0, 0, True); [beam(q, (sx * .15, sy * .15, 0), (sx * .12, sy * .12, .42), .035, .035) for sx in (-1, 1) for sy in (-1, 1)]; [beam(q, (sx * .135, -.135, .2), (sx * .135, .135, .2), .02, .03) for sx in (-1, 1)]
        copy(b, q, Matrix.Translation((x, y, .16 if t else 0)) @ Matrix.Rotation(r.uniform(0, 3), 4, 'Z') @ Matrix.Rotation(1.571 if t else 0, 4, 'X')); k.solid(x - .17, y - .17, x + .17, y + .17, .45)
    return k.solid(-.42, -.42, .42, .42, .8)


def m_jars(r, n=3):
    """Saxsı küplər (biri yıxılmış, biri qırıq)."""
    k = K(); P = [(.001, 0), (.15, 0), (.2, .06), (.3, .28), (.32, .45), (.27, .64), (.16, .78), (.13, .84), (.18, .9), (.185, .93), (.15, .92), (.1, .8), (.02, .62)]
    for i in range(n):
        s = (1.0, .78, .62)[i % 3] * r.uniform(.94, 1.06); x, y = ((0, 0), (.52, .12), (-.42, .2), (.2, -.45))[i]; m = BREAD; q = Buf("q"); lat(q, 0, 0, 0, [(a * s, c * s) for a, c in P], m, 14, (0, .3, 1, 0)); lat(q, 0, 0, .5 * s, [(.317 * s, 0), (.332 * s, .015), (.315 * s, .03)], BOARD, 14, (0, .5, 1, 0))
        for sd in (-1, 1): tube(q, [(sd * .15 * s, 0, .8 * s), (sd * .25 * s, 0, .82 * s), (sd * .3 * s, 0, .7 * s), (sd * .27 * s, 0, .6 * s)], .022 * s, m, 5)
        lay = i == 1 and n > 2; copy(k, q, Matrix.Translation((x, y, .3 * s if lay else 0)) @ Matrix.Rotation(r.uniform(0, 6), 4, 'Z') @ Matrix.Rotation(1.48 if lay else 0, 4, 'X') @ Matrix.Translation((0, 0, -.42 * s if lay else 0))); e = .45 if lay else .27; k.solid(x - e * s, y - e * s, x + e * s, y + e * s, .9 * s if not lay else .6)
    return k


def m_handcart(r, load="sack"):
    """İki təkərli əl arabası (yan taxtaları, uzun dəstək) yüklə."""
    k = K(); b, d = k, k.d; L, W, z = 1.7, .95, .55
    for i in range(6): box(b, (0, -W / 2 + .08 + .16 * i, z), (L, .15, .03), WOOD, (0, r.uniform(.2, .6), 1, 0), 0, 0, 0, True)
    for y in (-W / 2 + .1, W / 2 - .1): beam(b, (-L / 2 - .05, y, z - .06), (L / 2 + .85, y * .75, z + .02), .06, .08); beam(b, (L / 2 - .15, y, z - .08), (L / 2 - .1, y, -.03), .05, .05)
    for y in (-W / 2, W / 2): [box(b, (0, y, z + .1 + .14 * j), (L, .025, .11), WOOD, (0, r.uniform(.3, .6), 1, 0)) for j in range(2)]; [box(b, (x, y * 1.02, z + .15), (.05, .03, .42), WOOD) for x in (-L / 2 + .05, 0, L / 2 - .05)]
    rod(b, (-.2, -W / 2 - .08, .44), (-.2, W / 2 + .08, .44), .025)
    for y in (-W / 2 - .06, W / 2 + .06): wheel(b, (-.2, y, .43), (0, 1, 0), .44, IRON, WOOD, .06, 16, 10)
    beam(b, (L / 2 + .8, -W * .37, z + .03), (L / 2 + .8, W * .37, z + .03), .04, .04)
    if load == "sack": [sack(d, -.55 + .5 * (i % 3) + r.uniform(-.05, .05), -.18 + .36 * (i // 3 % 2), z + .13 + (.2 if i > 5 else 0), r) for i in range(7)]
    elif load == "nar": [slat_crate(d, -.52 + .56 * (i % 3), -.21 + .42 * (i // 3), z + .02, .52, .38, .22, r.uniform(-.08, .08), r, (NAR, BREAD, None, NAR, NAR, ORANGE)[i]) for i in range(6)]
    else: fruits(d, -L / 2 + .05, -W / 2 + .05, L / 2 - .05, W / 2 - .05, z + .1, .13, "OLIVE", r, 2, 9)
    return k.solid(-L / 2 - .05, -W / 2 - .1, L / 2 + .05, W / 2 + .1, 1.0).solid(L / 2, -W / 2, L / 2 + .85, W / 2, .62)


def sack(b, x, y, z, r, s=1.0, mat=SACK, rot=None):
    """Dolu kisə: yastı, küncləri yumru, ağzı büzülmüş."""
    a = r.uniform(0, 6.3) if rot is None else rot; w, d, h = .56 * s, .36 * s, .2 * s; q = Buf("q"); n = 8; S = [(0, .5, .35), (.08, .85, .75), (.3, 1, 1), (.62, .97, 1.05), (.85, .8, .8), (.93, .32, .4), (1, .5, .45)]; f = lambda t: math.copysign(abs(t) ** .62, t); ph = r.uniform(0, 6)
    L = [[V((w * (t - .5), d / 2 * k * f(math.cos(2 * math.pi * (i + .5) / n)) * (1 + .06 * math.sin(ph + i * 2 + t * 5)), h / 2 * c * f(math.sin(2 * math.pi * (i + .5) / n)) * (1 + .1 * math.sin(ph + i + t * 7)))) for i in range(n)] for t, k, c in S]; g = (0, r.uniform(.2, .7), 1, 0)
    for A, B in zip(L, L[1:]): [q.poly([A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]], mat, g) for i in range(n)]
    q.poly(L[0][::-1], mat, g); q.poly(L[-1], mat, g); copy(b, q, Matrix.Translation((x, y, z)) @ Matrix.Rotation(a, 4, 'Z') @ Matrix.Rotation(r.uniform(-.1, .1), 4, 'X'))


def m_sacks(r, n=6, mat=SACK):
    """Un / qum kisələri qalağı."""
    k = K(); P = [(-.3, 0, 0), (.28, .04, 0), (0, .36, 0), (-.02, .1, .19), (.3, .3, .19), (.05, .15, .38), (-.5, .35, 0)]
    for x, y, z in P[:n]: sack(k, x + r.uniform(-.04, .04), y + r.uniform(-.04, .04), z + .08, r, 1.1, mat)
    return k.solid(-.5, -.18, .52, .5, .5)


def m_bicycle(r, col=PLATE):
    """Velosiped: boru çərçivə, iki təkər, sükan, zəncir, səbət."""
    k = K(); b = k; A, B = V((-.52, 0, .33)), V((.52, 0, .33)); S, C, H = V((-.18, 0, .82)), V((-.08, 0, .3)), V((.36, 0, .86))
    for p in (A, B): wheel(b, p, (0, 1, 0), .33, BLACK, RAILM, .035, 16, 8)
    for p, q in ((S, C), (C, H - V((0, 0, .12))), (S - V((0, 0, .06)), H), (A, C), (A, S)): rod(b, p, q, .014, col, 5)
    rod(b, H + V((-.03, 0, .16)), B, .014, col, 5); tube(b, [H + V((-.05, -.27, .2)), H + V((.05, -.2, .17)), H + V((-.02, 0, .16)), H + V((.05, .2, .17)), H + V((-.05, .27, .2))], .011, RAILM, 5); rod(b, S, S + V((-.02, 0, .12)), .012, RAILM, 5); box(b, S + V((-.03, 0, .14)), (.25, .13, .05), BLACK)
    turn(b, C + V((0, -.03, 0)), (0, 1, 0), [(.08, 0), (.08, .012)], RAILM, 10, I0, True, True); tube(b, [C + V((0, -.05, 0)), C + V((.1, -.05, -.12)), C + V((.1, -.13, -.12))], .01, RAILM, 4); tube(b, [C + V((0, .05, 0)), C + V((-.1, .05, .12)), C + V((-.1, .13, .12))], .01, RAILM, 4)
    for p in (A, B): tube(b, [p + V((math.cos(t) * .37, 0, math.sin(t) * .37)) for t in (.3, .8, 1.3, 1.8, 2.3, 2.8)], .016, col, 4)
    box(b, A + V((.02, 0, .42)), (.32, .13, .012), RAILM, I0, 0, 0, 0, True); return k.solid(-.88, -.2, .88, .2, 1.0)


def m_firewood(r, w=1.6, h=.8):
    """Odun qalağı."""
    k = K(); z = .06; row = 0
    while z < h:
        x = -w / 2 + .08 + .06 * (row % 2)
        while x < w / 2 - .06: s = r.uniform(.055, .085); L = r.uniform(.42, .52); o = r.uniform(-.05, .05); turn(k, (x, L / 2 + o, z + r.uniform(-.012, .012)), (0, -1, r.uniform(-.04, .04)), [(s, 0), (s * .95, L)], WOOD, 6, (0, r.uniform(.3, .9), 1, 0), False, True); x += s * 2.02
        z += .125; row += 1
    for x in (-w / 2 - .03, w / 2 + .03): box(k, (x, 0, h * .55), (.06, .06, h * 1.1), WOOD)
    return k.solid(-w / 2, -.28, w / 2, .28, h)


def m_carpetrack(r, ks=(0, 3)):
    """Xalça asılmış dəmir dirək (döymək üçün)."""
    k = K(); w = 2.5; H = 1.75
    for x in (-w / 2, w / 2): rod(k, (x, 0, -.05), (x, 0, H), .035, IRON, 7); [beam(k, (x, 0, .45), (x, s * .38, -.02), .035, .035, IRON) for s in (-1, 1)]
    rod(k, (-w / 2 - .06, 0, H), (w / 2 + .06, 0, H), .03, IRON, 7)
    for i, c in enumerate(ks):
        cx, cy = (c % 2) * .5 + .006, (1 - c // 2) * .5 + .006; x0 = -w / 2 + .12 + 1.18 * i; ph = r.uniform(0, 6)
        def P(s, t): a = t * 2.35 - 1.05; y = .035 if a > 0 else -.035; z = H + .035 - abs(a); y += (.05 * math.sin(s * 7 + ph) * abs(a)) * (1 if a > 0 else -1) + (0 if abs(a) > .1 else -y * (1 - abs(a) / .1)); return (x0 + 1.08 * s, y, z)
        sheet(k, P, 6, 9, CARPET, (0, .3, 1, 0), uv=lambda s, t: (cx + .488 * s, cy + .488 * t))
    return k.solid(-w / 2 - .1, -.12, w / 2 + .1, .12, 1.8)


def m_cage(r):
    """Quş qəfəsi (asılan)."""
    k = K(); d = k.d; R, H = .17, .3
    for i in range(10): a = 2 * math.pi * i / 10; c, s = math.cos(a), math.sin(a); tube(d, [(R * c, R * s, 0), (R * c, R * s, H), (R * .7 * c, R * .7 * s, H + .11), (0, 0, H + .17)], .004, COP, 3)
    for z in (0, H * .5, H): tube(d, [(R * math.cos(a), R * math.sin(a), z) for a in [2 * math.pi * i / 10 for i in range(11)]], .006, COP, 3)
    lat(d, 0, 0, -.02, [(.02, 0), (R + .01, 0), (R + .01, .03)], WOOD, 10, W0, True); rod(d, (-R, 0, .14), (R, 0, .14), .006, WOOD, 4); rod(d, (0, 0, H + .17), (0, 0, H + .75), .004, BLACK, 3); return k


def m_trellis(r, w=3.6, dp=2.4, h=2.35):
    """Üzüm talvarı: dirəklər, ip, yarpaqlar, salxımlar."""
    k = K(); d = k.d
    for x in (-w / 2, w / 2):
        for y in (-dp / 2, dp / 2): box(k, (x, y, h / 2 - .05), (.09, .09, h + .1), WOOD, (0, .4, 1, 0)); k.solid(x - .09, y - .09, x + .09, y + .09, 2.2)
        beam(k, (x, -dp / 2 - .15, h + .04), (x, dp / 2 + .15, h + .04), .08, .09)
    for i in range(6): y = -dp / 2 + dp * i / 5; beam(k, (-w / 2 - .15, y, h + .1), (w / 2 + .15, y, h + .1), .045, .05)
    tube(k, [(-w / 2 + .1, dp / 2 - .1, -.05), (-w / 2 + .16, dp / 2 - .14, .7), (-w / 2 + .05, dp / 2 - .1, 1.5), (-w / 2 + .2, dp / 2 - .3, h + .1), (0, .2, h + .2), (w / 2 - .3, -.4, h + .18)], .035, WOOD, 6, (0, .7, 1, 0))
    for i in range(460):
        x, y = r.uniform(-w / 2 - .2, w / 2 + .2), r.uniform(-dp / 2 - .2, dp / 2 + .2)
        if fbm(x * .9, y * .9, 5) < -.12: continue
        leaf(d, x, y, h + .16 + r.uniform(-.16, .12), r.uniform(.08, .14), r, ("LEAF1", "OLIVE", "LEAF1", "LEAF2", "LEAF3")[r.randrange(5)], 1.1)
    for i in range(7):
        x, y = r.uniform(-w / 2 + .2, w / 2 - .2), r.uniform(-dp / 2 + .2, dp / 2 - .2)
        for j in range(4): turn(d, (x, y, h - .02 - .06 * j), (r.uniform(-.2, .2), r.uniform(-.2, .2), 1), [(.012, -.035), (.055 - .011 * j, 0), (.012, .035)], BOARD, 6)
    return k


def leaf(b, x, y, z, s, r, mat, tilt=.35):
    """Yarpaq: qatlanmış iki üçbucaq."""
    a = r.uniform(0, 6.3); M = Matrix.Translation((x, y, z)) @ Matrix.Rotation(a, 4, 'Z') @ Matrix.Rotation(r.uniform(-tilt, tilt), 4, 'X') @ Matrix.Rotation(r.uniform(-tilt, tilt), 4, 'Y'); g = (0, r.uniform(0, .8), 1, 0); t = s * .18
    P = [M @ V(p) for p in ((0, -s, 0), (s * .62, -s * .1, t), (0, s, t * .5), (-s * .62, -s * .1, t))]; P = P[::-1] if tilt > 1 and r.random() < .5 else P; b.poly([P[0], P[1], P[2]], mat, g); b.poly([P[0], P[2], P[3]], mat, g)


def m_dumpster(r, open_=True, mat=GREEN):
    """Şəhər zibil konteyneri: qabırğalı yan, maili ağız, təkərlər, qapaq, daşan zibil."""
    k = K(); b = k; W, D, H = 1.5, 1.0, 1.15; q = lambda s: (0, s, 1, 0); z0 = .16; y0, y1 = -D / 2, D / 2; f = [(-W / 2, y0 + .1), (W / 2, y0 + .1), (W / 2, y1), (-W / 2, y1)]; g = [(-W / 2 - .06, y0), (W / 2 + .06, y0), (W / 2 + .06, y1 + .02), (-W / 2 - .06, y1 + .02)]; hz = (H * .86, H * .86, H, H)
    for i in range(4): j = (i + 1) % 4; b.poly([(*f[i], z0), (*f[j], z0), (*g[j], hz[j]), (*g[i], hz[i])], mat, [q(.8), q(.8), q(.3), q(.3)]); b.poly([(*g[i], hz[i]), (*g[j], hz[j]), (*f[j], z0 + .1), (*f[i], z0 + .1)], mat, (0, .9, .5, .5)); beam(b, (*g[i], hz[i]), (*g[j], hz[j]), .06, .06, mat, q(.4))
    for x in (-.5, 0, .5): beam(b, (x, y0 + .08, z0 + .04), (x, y0 - .02, hz[0] - .04), .07, .04, mat, q(.5)); beam(b, (x, y1, z0 + .04), (x, y1 + .04, H - .04), .07, .04, mat, q(.5))
    for s in (-1, 1): beam(b, (s * (W / 2 + .1), -.1, H * .7), (s * (W / 2 + .1), .25, H * .7), .05, .05, IRON); [wheel(b, (s * (W / 2 - .15), y, .08), (1, 0, 0), .08, BLACK, IRON, .05, 8, 0, True) for y in (-.3, .35)]
    a = 1.9 if open_ else .12; c, s = math.cos(a), math.sin(a); L = D + .02
    for x0, x1 in ((-W / 2 - .05, -.01), (.01, W / 2 + .05)): two(b, [(x0, y1, H + .03), (x1, y1, H + .03), (x1, y1 - L * c, H + .03 + L * s), (x0, y1 - L * c, H + .03 + L * s)][::-1], mat, q(.45)); a = .16 if not open_ else a - .25; c, s = math.cos(a), math.sin(a)
    for i in range(7): sack(k.d, r.uniform(-.5, .5), r.uniform(-.2, .25), H * .8 + r.uniform(-.08, .12), r, r.uniform(.9, 1.3), (BLACK, BLACK, SACK, WHITE)[r.randrange(4)])
    return k.solid(-W / 2 - .08, -D / 2 - .02, W / 2 + .08, D / 2 + .06, 1.3)


def m_watertank(r):
    """Dəmir ayaqlı su çəni: kran, boru, pas."""
    k = K(); H = 1.25
    for sx in (-1, 1):
        for sy in (-1, 1): beam(k, (sx * .52, sy * .42, -.03), (sx * .46, sy * .36, H), .06, .06, IRON)
        beam(k, (sx * .5, -.4, .4), (sx * .48, .38, 1.0), .03, .04, IRON); beam(k, (sx * .5, .4, .4), (sx * .48, -.38, 1.0), .03, .04, IRON); beam(k, (sx * .47, -.42, H), (sx * .47, .42, H), .07, .07, IRON)
    turn(k, (-.85, 0, H + .5), (1, 0, 0), [(.02, -.02), (.3, .0), (.46, .06), (.47, .3), (.475, .31), (.475, .34), (.47, .35), (.47, 1.3), (.475, 1.31), (.475, 1.34), (.47, 1.35), (.46, 1.64), (.3, 1.7), (.02, 1.72)], "M_TownTrainC", 16, (0, .6, 1, .1)); lat(k, 0, 0, H + .94, [(.16, 0), (.16, .07), (.18, .08), (.02, .1)], IRON, 10)
    tube(k, [(.6, -.1, H + .1), (.6, -.1, H - .1), (.6, -.3, H - .1), (.6, -.3, .75)], .02, IRON, 5); turn(k, (.6, -.3, .78), (0, -1, 0), [(.025, 0), (.025, .1)], COP, 6, I0, False, True); box(k, (.6, -.37, .84), (.09, .015, .015), COP); lat(k.d, .6, -.42, 0, [(.13, 0), (.17, .26), (.175, .27), (.16, .26), (.13, .1), (.002, .1)], TIN, 10); return k.solid(-.86, -.5, .88, .5, 2.2)


def m_bench(r, mat=PAINT):
    """Çuqun ayaqlı taxta skamya."""
    k = K(); L = 1.7
    for x in (-L / 2 + .12, L / 2 - .12): tube(k, [(x, -.26, -.02), (x, -.22, .4), (x, .16, .42), (x, .2, .45), (x, .3, .88)], .022, BLACK, 5); tube(k, [(x, .24, -.02), (x, .16, .42)], .022, BLACK, 5); tube(k, [(x, -.24, .4), (x, -.27, .6), (x, .1, .63), (x, .24, .66)], .018, BLACK, 5)
    for i in range(5): box(k, (r.uniform(-.01, .01), -.2 + .085 * i, .445), (L, .07, .03), mat, (0, r.uniform(.2, .8), 1, 0), 0, 0, 0, True)
    for i in range(3): box(k, (0, .235 + .035 * i, .58 + .12 * i), (L, .028, .085), mat, (0, r.uniform(.2, .8), 1, 0), 0, -.25) if r.random() > .1 else None
    return k.solid(-L / 2, -.27, L / 2, .32, .9)


def m_planter(r, kind="round", dead=True):
    """Beton gül qabı: içində qurumuş kol, siqaret kötükləri, yarpaq."""
    k = K()
    if kind == "round": lat(k, 0, 0, 0, [(.36, -.04), (.4, .02), (.36, .08), (.52, .4), (.56, .43), (.56, .5), (.48, .5), (.46, .42), (.02, .43)], CONC, 14, (0, .45, 1, 0)); k.solid(-.45, -.45, .45, .45, .55); R = .38
    else: [box(k, (x, 0, .26), (.08, .6, .56), CONC, (0, .5, 1, 0)) for x in (-.76, .76)]; [box(k, (0, y, .26), (1.46, .08, .56), CONC, (0, .5, 1, 0)) for y in (-.27, .27)]; k.poly([(-.74, -.25, .45), (.74, -.25, .45), (.74, .25, .45), (-.74, .25, .45)], "M_TownRubble", (0, .6, 1, 0)); k.solid(-.8, -.32, .8, .32, .55); R = .22
    n = 9 if kind == "round" else 14
    for i in range(n):
        a = r.uniform(0, 6.3); q = r.uniform(0, R * .6); p = V((q * math.cos(a) + (r.uniform(-.55, .55) if kind != "round" else 0), q * math.sin(a), .42)); t = V((math.cos(a) * r.uniform(.15, .4), math.sin(a) * r.uniform(.15, .4), r.uniform(.5, 1.05))); m = p + t * .55 + V((r.uniform(-.05, .05), r.uniform(-.05, .05), 0)); tube(k.d, [p, m, p + t], .009, WOOD, 3, (0, .8, 1, 0))
        for j in range(3): e = V((r.uniform(-.2, .2), r.uniform(-.2, .2), r.uniform(.08, .28))); s = p.lerp(m, r.uniform(.4, 1)); tube(k.d, [s, s + e], .005, WOOD, 3, (0, .8, 1, 0)); [leaf(k.d, *(s + e * r.uniform(.4, 1)), r.uniform(.03, .05), r, "LEAF2" if dead else "LEAF1", 1.2) for _ in range(2 if dead else 5)]
    [leaf(k.d, r.uniform(-R, R) * (1 if kind == "round" else 1.8), r.uniform(-R, R) * .8, .46, .04, r, "LEAF3") for _ in range(6)]; return k


# ================================================================ divar əşyaları (Frame üzərində, dünya koordinatı)
def dish(b, f, u, v, r, R=.42):
    """Peyk antenası: çanaq, dayaq, konvertor."""
    c = f.at(u, v, .5); ax = (f.n + f.d * r.uniform(-.5, .5) + V((0, 0, .55))).normalized(); turn(b, c, ax, [(.02, 0), (R * .5, R * .07), (R * .8, R * .18), (R, R * .3)], WHITE, 12, (0, .3, 1, 0)); turn(b, c + ax * (R * .3 + .004), -ax, [(R, .0), (R * .8, R * .12), (R * .5, R * .23), (.02, R * .3)], WHITE, 12)
    rod(b, f.at(u, v - .28, .0), f.at(u, v - .28, .34), .018); tube(b, [f.at(u, v - .28, .32), f.at(u, v - .1, .38), c], .018); e = c + ax * R * .95; rod(b, c - V((0, 0, R * .75)) + ax * .1, e, .008, IRON, 4); turn(b, e, -ax, [(.03, -.04), (.035, .05)], WHITE, 6, I0, True, True)


def aircon(b, f, u, v, r):
    """Kondisionerin xarici bloku: ızqara, pər, dayaq, damcı borusu."""
    W, H, D = .8, .55, .3; g = Frame(f.at(u - W / 2, 0, .06 + D)[:2], f.at(u + W / 2, 0, .06 + D)[:2]); q = Buf("q"); box(q, (0, 0, 0), (W, D, H), WHITE, (0, .5, 1, 0), 0, 0, 0, True); c = f.at(u, v, .06 + D / 2); copy(b, q, Matrix.Translation(c) @ Matrix.Rotation(f.rot, 4, 'Z'))
    n = 14; o = g.at(W * .36, v, .006); b.poly([o + f.d * math.cos(2 * math.pi * i / n) * .22 + V((0, 0, math.sin(2 * math.pi * i / n) * .22)) for i in range(n)], DARK)
    for i in range(5): z = -.18 + .09 * i; w = math.sqrt(max(0, .22 ** 2 - z * z)); beam(b, o + V((0, 0, z)) - f.d * w + f.n * .006, o + V((0, 0, z)) + f.d * w + f.n * .006, .006, .01, WHITE)
    for s in (-.3, .3): beam(b, f.at(u + s, v - H / 2 - .03, 0), f.at(u + s, v - H / 2 - .03, .4), .035, .04, IRON); beam(b, f.at(u + s, v - H / 2 - .33, .01), f.at(u + s, v - H / 2 - .05, .34), .02, .03, IRON)
    tube(b, [f.at(u + W / 2 - .05, v - .1, .06), f.at(u + W / 2 + .1, v - .2, .04), f.at(u + W / 2 + .12, v - .9, .03)], .014, WHITE, 4)


def gasline(b, f, pts, r, out=.09, meter=None):
    """Sarı qaz borusu: pts = [(u, v)...], dirsəklər, xamıtlar; meter: (u, v) sayğac qutusu."""
    P = [f.at(u, v, out) for u, v in pts]; tube(b, P, .026, YEL, 6)
    for p in P[1:-1]: turn(b, p - V((0, 0, .035)), (0, 0, 1), [(.036, 0), (.036, .07)], YEL, 6, I0, True, True)
    for (u0, v0), (u1, v1) in zip(pts, pts[1:]):
        L = math.hypot(u1 - u0, v1 - v0); n = max(1, round(L / 1.7))
        for i in range(n): t = (i + .5) / n; p = f.at(u0 + (u1 - u0) * t, v0 + (v1 - v0) * t, 0); beam(b, p, p + f.n * (out + .03), .03, .03, IRON); box(b, p + f.n * out, (.05, .07, .07), IRON, I0, f.rot)
    if meter:
        u, v = meter; q = Buf("q"); box(q, (0, 0, 0), (.3, .2, .36), WHITE, (0, .4, 1, 0), 0, 0, 0, True); g = front(.3, -.1); panel(q, g, .05, .25, .03, .12, .004, BLACK); [panel(q, g, .065 + .035 * i, .09 + .035 * i, .05, .1, .006, WHITE) for i in range(5)]; turn(q, (0, -.1, -.08), (0, -1, 0), [(.05, 0), (.05, .02)], RAILM, 8, I0, False, True)
        copy(b, q, Matrix.Translation(f.at(u, v, .12)) @ Matrix.Rotation(f.rot, 4, 'Z')); turn(b, f.at(u - .2, v + .24, out), f.n, [(.03, -.03), (.03, .05)], YEL, 6, I0, False, True); beam(b, f.at(u - .28, v + .24, out + .06), f.at(u - .12, v + .24, out + .06), .012, .025, NAR)


POSTER = {
    "karantin": (WHITE, .62, .86, [("DİQQƏT!", .115, .70, NAR), ("KARANTİN", .1, .56, BLACK)], 6, NAR), "qadagan": (YEL, .8, .5, [("GİRİŞ", .13, .36, BLACK), ("QADAĞANDIR", .1, .2, BLACK)], 0, BLACK),
    "itkin": (WHITE, .42, .58, [("İTKİN DÜŞÜB", .058, .515, BLACK)], 3, None), "konsert": (NAR, .6, .85, [("KONSERT", .11, .66, "M_TownText"), ("28 MAY", .1, .5, YEL), ("SAAT 19:00", .055, .4, "M_TownText")], 2, None),
    "tibb": (WHITE, .7, .5, [("TİBB", .12, .37, PLATE), ("MƏNTƏQƏSİ", .085, .24, PLATE)], 0, PLATE), "su": (PLATE, .55, .4, [("İÇMƏLİ SU", .075, .22, WHITE)], 0, WHITE), "qazi": (BREAD, .45, .6, [("ELAN", .1, .49, BLACK)], 5, None), "evde": (WHITE, .55, .75, [("EVDƏ", .12, .62, PLATE), ("QALIN!", .12, .48, PLATE)], 4, PLATE)}


def poster(b, f, u, v, kind, r, torn=True, off=.035):
    """Divar elanı: kağız, haşiyə, başlıq, sətirlər; küncü qopub sallanır. v - alt kənar."""
    pap, w, h, T, rows, edge = POSTER[kind]; o = off; a = r.uniform(-.035, .035); g = Frame(f.at(u - w / 2, 0)[:2], f.at(u + w / 2, 0)[:2]); P = lambda x, y, d=0.0: g.at(x - (y - h / 2) * a, v + y + (x - w / 2) * a, o + d); c = (0, r.uniform(0, .3), 1, 0); e = r.uniform(.1, .18) if torn else 0
    b.poly([P(0, 0), P(w - e, 0), P(w, e), P(w, h), P(0, h)], pap, c)
    if e: two(b, [P(w - e, 0), P(w - e * .3, e * .25, .05), P(w, e)], pap, c)
    if edge:
        for x0, y0, x1, y1 in ((0, h - .035, w, h), (0, 0, .03, h), (w - .03, e, w, h), (0, 0, w - e, .03)): b.poly([P(x0, y0, .002), P(x1, y0, .002), P(x1, y1, .002), P(x0, y1, .002)], edge)
    z = Frame(g.at(0, 0)[:2], g.at(w, 0)[:2])
    for body, s, y, m in T: txt(b, body, z, w / 2 - (y - h / 2) * a, v + y, o + .004, s, m)
    top = min(y for _, _, y, _ in T) - .09
    if kind == "itkin": q = (.09, .3, .33, .47); b.poly([P(q[0], q[1] - .06, .002), P(q[2], q[1] - .06, .002), P(q[2], q[3], .002), P(q[0], q[3], .002)], BLACK); n = 10; b.poly([P(.21 + .05 * math.cos(6.283 * i / n), .39 + .062 * math.sin(6.283 * i / n), .004) for i in range(n)], BREAD); b.poly([P(.12, .245, .004), P(.3, .245, .004), P(.27, .32, .004), P(.15, .32, .004)], BREAD); top = .2
    for i in range(rows): y = top - .055 * i; L = w * (.78 if i < rows - 1 else .5) * r.uniform(.85, 1); b.poly([P(.08, y, .003), P(.08 + L, y, .003), P(.08 + L, y + .016, .003), P(.08, y + .016, .003)], BLACK, (0, 0, 1, 0)) if y > .06 else None


def nameplate(b, f, body, u, v, size=.115, mat=PLATE, tm=WHITE):
    w = max(.34, .078 * len(body) * size / .115 + .14); q = Buf("q"); box(q, (0, 0, 0), (w, .024, size * 2.1), mat, W0); copy(b, q, Matrix.Translation(f.at(u, v, .03)) @ Matrix.Rotation(f.rot, 4, 'Z')); txt(b, body, f, u, v, .046, size, tm)


def cables(b, f, u0, u1, v, r, n=3):
    """Divar boyu sallanan məftil dəstəsi, paylayıcı qutu."""
    for k in range(n):
        m = max(2, round(abs(u1 - u0) / 1.3)); P = []
        for i in range(m + 1):
            P.append(f.at(u0 + (u1 - u0) * i / m, v + .035 * k + r.uniform(-.02, .02), .04 + .012 * k))
            if i < m: P.append(f.at(u0 + (u1 - u0) * (i + .5) / m, v + .035 * k - r.uniform(.05, .13), .05 + .012 * k))
        tube(b, P, .009, BLACK, 3)
    q = Buf("q"); box(q, (0, 0, 0), (.24, .12, .32), IRON, (0, .5, 1, 0), 0, 0, 0, True); copy(b, q, Matrix.Translation(f.at(u0, v, .07)) @ Matrix.Rotation(f.rot, 4, 'Z'))


# ================================================================ modellər: karantin, küçə, vağzal
def m_hedgehog(r):
    """Dəmir kirpi (tank əleyhinə üç tir)."""
    k = K(); L = 1.5; q = Buf("q")
    for ax in ((1, 0, 0), (0, 1, 0), (0, 0, 1)):
        a = V(ax); s = V((a.y, a.z, a.x)); t = a.cross(s); o = s * .07
        for d, w1, w2 in ((s * .07, s, t), (s * -.07, s, t)): c = o * .2 + d; q2 = [c - a * L / 2, c + a * L / 2]; beam(q, q2[0], q2[1], .16 if abs(ax[2]) < 1 else .16, .02, IRON, (0, .45, 1, .15))
        beam(q, -a * L / 2, a * L / 2, .02, .13, IRON, (0, .45, 1, .15))
    M = Matrix.Rotation(math.atan(math.sqrt(2)), 4, V((1, -1, 0)).normalized()); copy(k, q, Matrix.Translation((0, 0, .43)) @ Matrix.Rotation(r.uniform(0, 6), 4, 'Z') @ M); return k.solid(-.5, -.5, .5, .5, .9)


def m_barrier(r, label=None):
    """Seyrək barmaqlıqlı metal sədd (izdiham üçün)."""
    k = K(); L = 2.2; H = 1.08; tube(k, [(-L / 2, 0, .16), (-L / 2, 0, H - .08), (-L / 2 + .08, 0, H), (L / 2 - .08, 0, H), (L / 2, 0, H - .08), (L / 2, 0, .16), (-L / 2, 0, .16)], .02, RAILM, 6)
    for i in range(1, 15): x = -L / 2 + L * i / 15; rod(k, (x, 0, .16), (x, 0, H), .008, RAILM, 4)
    for x in (-L / 2 + .25, L / 2 - .25): tube(k, [(x, 0, .16), (x, -.12, .05), (x, -.3, 0)], .018, RAILM, 5); tube(k, [(x, 0, .16), (x, .12, .05), (x, .3, 0)], .018, RAILM, 5)
    if label: box(k.d, (0, -.03, .68), (1.0, .015, .34), WHITE, W0); box(k.d, (0, .03, .68), (1.0, .015, .34), WHITE, W0); [txt(k.d, label, f, .5, .68, .042, .17, NAR) for f in (front(1.0), back_(1.0))]
    return k.solid(-L / 2, -.12, L / 2, .12, 1.1)


def tape(b, p, q, r, sag=.16, w=.075):
    """Sarı-qara xəbərdarlıq lenti (burulmuş)."""
    p, q = V(p), V(q); n = max(6, int((q - p).length / .22)); s = (q - p).cross(V((0, 0, 1))).normalized(); ph = r.uniform(0, 6)
    E = []
    for i in range(n + 1): t = i / n; c = p.lerp(q, t) - V((0, 0, sag * 4 * t * (1 - t))); a = math.sin(t * 7 + ph) * .7; E.append((c - V((0, 0, math.cos(a))) * w / 2 - s * math.sin(a) * w / 2, c + V((0, 0, math.cos(a))) * w / 2 + s * math.sin(a) * w / 2))
    for i in range(n): two(b, [E[i][0], E[i + 1][0], E[i + 1][1], E[i][1]], BLACK if i % 3 == 0 else YEL)


def m_post(r, h=1.05): k = K(); lat(k, 0, 0, 0, [(.17, -.02), (.17, .03), (.04, .07), (.028, .1), (.028, h), (.04, h + .02), (.02, h + .05)], RAILM, 8); return k.solid(-.1, -.1, .1, .1, h)


def m_flood(r, n=2):
    """Ştativli projektor, yerdə kabel."""
    k = K(); H = 1.9
    for i in range(3): a = 2.094 * i + .5; rod(k, (.55 * math.cos(a), .55 * math.sin(a), -.01), (0, 0, .95), .017, YEL, 5); rod(k, (.3 * math.cos(a), .3 * math.sin(a), .42), (0, 0, .5), .01, YEL, 4)
    rod(k, (0, 0, .45), (0, 0, H), .022, RAILM, 6); beam(k, (-.42, 0, H), (.42, 0, H), .04, .04, YEL)
    for x in (-.28, .28)[:n]: q = Buf("q"); box(q, (0, .05, 0), (.34, .14, .26), YEL, (0, .4, 1, 0), 0, 0, 0, True); panel(q, front(.34, -.02), .025, .315, -.105, .105, .002, "M_TownFluo"); [beam(q, (-.17 + .068 * i, -.045, -.12), (-.17 + .068 * i, -.045, .12), .008, .008, BLACK) for i in range(1, 5)]; copy(k, q, Matrix.Translation((x, 0, H + .17)) @ Matrix.Rotation(.3, 4, 'X') @ Matrix.Rotation(r.uniform(-.2, .2), 4, 'Z'))
    tube(k.d, [(0, 0, .5), (.2, .3, .02), (.6, .7, .015), (.9, .5, .015), (1.3, .9, .015), (1.7, .8, .015)], .012, BLACK, 4); return k.solid(-.45, -.45, .45, .45, 1.9)


def m_genset(r):
    """Daşınan generator: boru çərçivə, bak, mühərrik."""
    k = K(); W, D, H = .85, .6, .72
    for y in (-D / 2, D / 2): tube(k, [(-W / 2, y, 0), (-W / 2, y, H), (W / 2, y, H), (W / 2, y, 0), (-W / 2, y, 0)], .022, BLACK, 5)
    for x in (-W / 2, W / 2): [rod(k, (x, -D / 2, z), (x, D / 2, z), .02, BLACK, 5) for z in (.06, H)]
    block(k, (0, 0, H - .1), (W * .86, D * .85, .24), 0, NAR, .06, 0, r); block(k, (-.14, 0, .32), (.42, D * .7, .36), 0, IRON, .03, 0, r); turn(k, (.08, 0, .3), (1, 0, 0), [(.16, 0), (.17, .02), (.17, .26), (.1, .3)], RAILM, 12, I0, False, True); box(k, (.28, -D * .43, .5), (.22, .03, .2), WHITE); [turn(k.d, (.23 + .1 * i, -D * .45, .5), (0, -1, 0), [(.03, 0), (.03, .02)], BLACK, 8, I0, False, True) for i in range(2)]; lat(k, 0, 0, H + .02, [(.05, 0), (.05, .03)], BLACK, 8, I0, True); tube(k, [(-.3, .2, .4), (-.42, .3, .45), (-.5, .3, .7)], .03, IRON, 6)
    return k.solid(-W / 2, -D / 2, W / 2, D / 2, .85)


def m_stretcher(r, body=True, legs=True):
    """Xərək: iki dirək, kətan, adyalın altında kimsə."""
    k = K(); z = .62 if legs else .12; L = 2.1; W = .56
    for y in (-W / 2, W / 2): rod(k, (-L / 2, y, z), (L / 2, y, z), .02, WOOD, 6)
    sheet(k, lambda s, t: (-L / 2 + .18 + (L - .36) * s, -W / 2 + W * t, z - .035 * math.sin(math.pi * t)), 4, 2, SACK, (0, .5, 1, 0), 1.7, .56)
    if legs: [tube(k, [(x - .16, y, 0), (x + .16, y, z)], .014, IRON, 4) or tube(k, [(x + .16, y, 0), (x - .16, y, z)], .014, IRON, 4) for x in (-.65, .65) for y in (-W / 2, W / 2)]
    if body: human(k, z, r)
    return k.solid(-L / 2, -W / 2 - .02, L / 2, W / 2 + .02, z + .3)


def human(k, z, r, mat=WHITE):
    """Ağ örtük altında uzanmış adam (yalnız siluet)."""
    prof = [(-.86, .04, .05), (-.8, .11, .17), (-.66, .12, .2), (-.56, .1, .13), (-.46, .22, .2), (-.2, .23, .23), (.1, .2, .19), (.45, .17, .15), (.72, .15, .12), (.84, .14, .2), (.92, .1, .06)]
    def P(s, t): i = min(len(prof) - 2, int(s * (len(prof) - 1))); f = s * (len(prof) - 1) - i; a, c = prof[i], prof[i + 1]; x = a[0] + (c[0] - a[0]) * f; w = a[1] + (c[1] - a[1]) * f; h = a[2] + (c[2] - a[2]) * f; q = (t - .5) * 2; return (x, q * w * 1.25, z + h * math.cos(q * 1.5) ** .7 + .008)
    sheet(k, P, 10, 6, mat, (0, .35, 1, 0), 1.8, .8, back=False)


def m_bodybag(r, n=3):
    """Qara torbalar (cərgə ilə)."""
    k = K()
    for i in range(n): q = K(); human(q, 0, r, BLACK); beam(q, (-.7, 0, .235), (.8, 0, .18), .012, .01, RAILM); copy(k, q, Matrix.Translation((r.uniform(-.06, .06), -.3 + .62 * (i - (n - 1) / 2) + .3, -.01)) @ Matrix.Rotation(r.uniform(-.06, .06), 4, 'Z') @ Matrix.Scale(1.12, 4, (0, 0, 1)))
    return k.solid(-.98, -.62 * n / 2, .98, .62 * n / 2, .3)


def m_medtent(r, w=4.0, dp=3.0):
    """Tibb çadırı: divarlı, qabağı açıq (pərdələr yığılıb), içində xərək, ləvazimat."""
    k = K(); b = k; H, T = 2.2, 2.95; X, Y = w / 2, dp / 2; m = SACK; g = lambda z: (0, .3 + .5 * sstep(.6, 0, z), 1, 0)
    for x in (-X, 0, X):
        for y in (-Y, Y): rod(b, (x, y, -.03), (x, y, H), .03, IRON, 6)
        for s in (-1, 1): rod(b, (x, s * Y, H - .08), (x, 0, T - .08), .025, IRON, 5)
    rod(b, (-X, 0, T - .06), (X, 0, T - .06), .025, IRON, 5); n = 8
    for s in (-1, 1): sheet(b, lambda a, t: (-X - .12 + (w + .24) * a, s * ((Y + .18) * (1 - t)), H - .06 + (T + .03 - H + .06) * t - .07 * math.sin(math.pi * t) * (.5 + .5 * abs(math.sin(a * math.pi * 2)))), n, 4, m, (0, .4, 1, 0), w, 1.8); [two(b, [(x0, s * (Y + .18), H - .06), (x1, s * (Y + .18), H - .06), (x1, s * (Y + .19), H - .26), ((x0 + x1) / 2, s * (Y + .19), H - .3), (x0, s * (Y + .19), H - .26)], m, (0, .55, 1, 0)) for x0, x1 in [(-X - .12 + (w + .24) * i / n, -X - .12 + (w + .24) * (i + 1) / n) for i in range(n)]]
    wv = lambda a: .03 * math.sin(a * 23) + .02 * math.sin(a * 51)
    sheet(b, lambda a, t: (-X + w * a, Y + wv(a) * (1 - t), H * t), 14, 2, m, (0, .45, 1, 0), w, H)
    for s in (-1, 1): sheet(b, lambda a, t: (s * (X + wv(a) * (1 - t)), -Y + dp * a, (H + (T - H) * (1 - abs(a * 2 - 1))) * t), 10, 2, m, (0, .45, 1, 0), dp, H)
    for s in (-1, 1): sheet(b, lambda a, t: (s * (X - .55 * a * (.35 + .65 * abs(t * 2 - 1.1))), -Y - .03 + wv(a * 2 + t) * .8, H * t), 5, 5, m, (0, .5, 1, 0), .6, H)       # yığılmış pərdə
    for x in (-X - .7, X + .7): rod(b, (x, -Y - .5, 0), (x - math.copysign(.6, x), -Y, H), .006, WHITE, 3); rod(b, (x, Y + .5, 0), (x - math.copysign(.6, x), Y, H), .006, WHITE, 3)
    q = m_stretcher(r, True); copy(b, q, Matrix.Translation((-.7, .55, 0))); box(b, (1.35, .75, .74), (.9, .6, .03), WHITE, W0, 0, 0, 0, True); [rod(b, (x, y, 0), (x, y, .73), .018, IRON, 4) for x in (.95, 1.75) for y in (.5, 1.0)]
    d = k.d; [lat(d, 1.05 + .13 * i, .7 + r.uniform(-.1, .15), .755, [(.028, 0), (.028, .09), (.012, .11), (.012, .14)], ("MINT", ORANGE, WHITE, BREAD)[i % 4], 7, W0, True) for i in range(6)]; box(d, (1.55, .85, .83), (.28, .2, .16), "OLIVE"); box(d, (1.2, .95, .78), (.2, .14, .05), WHITE)
    rod(b, (.42, 1.1, 0), (.42, 1.1, 1.7), .014, RAILM, 5); lat(b, .42, 1.1, 0, [(.2, .0), (.2, .02), (.02, .05)], RAILM, 5); box(d, (.42, 1.06, 1.5), (.12, .04, .2), "MINT"); tube(d, [(.42, 1.04, 1.4), (.35, .95, 1.1), (.1, .7, .8)], .005, WHITE, 3)
    beam(b, (-.95, -Y - .21, H - .04), (.95, -Y - .21, H - .04), .025, .32, WHITE); txt(d, "TİBB MƏNTƏQƏSİ", front(1.9, -Y - .21), .95, H - .04, .016, .19, PLATE)
    k.solid(-X - .05, Y - .06, X + .05, Y + .06, 2.0); [k.solid(min(s * X, s * (X - .5)), -Y - .12, max(s * X, s * (X - .5)), -Y + .1, 2.0) for s in (-1, 1)]; [k.solid(s * X - .06, -Y, s * X + .06, Y, 2.0) for s in (-1, 1)]; k.solid(-1.75, .25, .35, .85, .95); k.solid(.9, .4, 1.8, 1.05, .8); return k.solid(.3, .98, .54, 1.22, 1.7)


def m_boxes(r, n=5, label="YARDIM"):
    """Humanitar yardım qutuları + palet."""
    k = K(); [box(k, (0, -.44 + .22 * i, .12), (1.15, .13, .025), WOOD, (0, r.uniform(.2, .7), 1, 0)) for i in range(5)]; [box(k, (x, 0, .06), (.09, 1.0, .1), WOOD) for x in (-.5, 0, .5)]
    P = [(-.28, -.22, 0), (.3, -.2, 0), (-.27, .24, 0), (.29, .25, 0), (-.05, -.18, .36), (.05, .26, .36), (-.32, .06, .72)]
    for i, (x, y, z) in enumerate(P[:n]): a = r.uniform(-.09, .09); s = (.52, .4, .35); m = "OLIVE" if i % 3 == 1 else "M_TownBread"; q = Buf("q"); box(q, (0, 0, .175), s, m, (0, r.uniform(.2, .6), 1, 0)); box(q, (0, 0, .352), (.05, .4, .006), WHITE); panel(q, front(.52, -.2), .1, .42, .1, .26, .003, WHITE); txt(q, label, front(.52, -.2), .26, .18, .005, .062, NAR); copy(k, q, Matrix.Translation((x, y, z + .135)) @ Matrix.Rotation(a, 4, 'Z'))
    return k.solid(-.6, -.5, .6, .5, .55 if n < 5 else .9)


def m_busstop(r):
    """Avtobus dayanacağı: şüşə divarlar (biri çiliklənib), skamya, reklam lövhəsi, sxem."""
    k = K(); W, D, H = 3.6, 1.35, 2.35; b, d = k, k.d
    for x in (-W / 2, -W / 6, W / 6, W / 2): box(b, (x, D / 2, H / 2), (.07, .07, H), RAILM)
    for x in (-W / 2, W / 2): box(b, (x, -D / 2, H / 2), (.07, .07, H), RAILM); beam(b, (x, -D / 2, H * .97), (x, D / 2, H * .97), .06, .08, RAILM); beam(b, (x, -D / 2, .25), (x, D / 2, .25), .04, .04, RAILM)
    [beam(b, (-W / 2, D / 2, z), (W / 2, D / 2, z), .04, .05, RAILM) for z in (.25, H * .97)]; beam(b, (-W / 2, -D / 2, H * .97), (W / 2, -D / 2, H * .97), .05, .09, RAILM)
    q = lambda t: H + .06 + .16 * math.sin(math.pi * (.15 + .8 * t)); sheet(b, lambda s, t: (-W / 2 - .15 + (W + .3) * s, -D / 2 - .35 + (D + .5) * t, q(t)), 1, 5, TIN, (0, .5, 1, 0), 3.9, 1.8); beam(b, (-W / 2 - .15, -D / 2 - .35, q(0) + .02), (W / 2 + .15, -D / 2 - .35, q(0) + .02), .04, .2, PLATE); txt(d, "AVTOBUS DAYANACAĞI", front(W, -D / 2 - .37), W / 2, q(0) + .02, .004, .15, WHITE)
    for i in range(3):
        x0, x1 = -W / 2 + .05 + 1.2 * i, -W / 2 + 1.15 + 1.2 * i
        if i == 1: [two(b, [(x0 + a, D / 2, z0), (x0 + c, D / 2, z1), (x0 + e, D / 2, z2)], GLASS) for a, z0, c, z1, e, z2 in ((0, .28, .5, .28, 0, 1.1), (.6, .28, 1.1, .28, 1.1, .9), (0, 2.2, 0, 1.6, .4, 2.2), (1.1, 1.5, 1.1, 2.2, .7, 2.2))]
        else: two(b, [(x0, D / 2, .28), (x1, D / 2, .28), (x1, D / 2, H * .95), (x0, D / 2, H * .95)], GLASS)
    x = W / 2; box(b, (x, 0, 1.2), (.14, D - .16, 1.75), BLACK, W0); f = Frame((x - .072, D / 2), (x - .072, -D / 2)); g = Frame((x + .072, -D / 2), (x + .072, D / 2))
    for h, (m, a, c) in ((f, (NAR, "BAKI", "GECƏ KİMİ GÖZƏL")), (g, (PLATE, "SƏYAHƏT", "EVDƏN BAŞLAYIR"))): panel(b, h, .14, D - .14, .4, 2.0, .004, m); txt(d, a, h, D / 2, 1.72, .008, .2, WHITE); txt(d, c, h, D / 2, .58, .008, .085, WHITE); [d.poly([h.at(.25 + .1 * i, .75, .007), h.at(.33 + .1 * i, .75, .007), h.at(.33 + .1 * i, .85 + y, .007), h.at(.25 + .1 * i, .85 + y, .007)], BLACK) for i, y in enumerate((.3, .55, .2, .75, .42, .6, .25, .35, .1)[:int((D - .5) / .1)])]
    two(b, [(-W / 2, -D / 2 + .1, .28), (-W / 2, D / 2 - .05, .28), (-W / 2, D / 2 - .05, H * .95), (-W / 2, -D / 2 + .1, H * .95)], GLASS)
    for i in range(3): box(b, (-.35, D / 2 - .42 + .13 * i, .46), (2.4, .11, .035), WOOD, (0, r.uniform(.3, .8), 1, 0), 0, 0, 0, True)
    [beam(b, (x, D / 2 - .45, .43), (x, D / 2, .4), .05, .05, RAILM) for x in (-1.4, -.35, .7)]; panel(d, front(.6, D / 2 - .05), .0, .6, 1.15, 1.95, .0, WHITE, W0); [panel(d, front(.6, D / 2 - .05), .05, .55 * r.uniform(.6, 1), 1.22 + .07 * i, 1.24 + .07 * i, .003, BLACK) for i in range(8)]; txt(d, "CƏDVƏL", front(.6, D / 2 - .05), .3, 1.86, .004, .08, NAR)
    k.solid(-W / 2 - .05, D / 2 - .5, W / 2 + .05, D / 2 + .06, 2.2); return k.solid(W / 2 - .1, -D / 2, W / 2 + .1, D / 2, 2.2).solid(-W / 2 - .05, -D / 2, -W / 2 + .05, D / 2, 2.2)


def m_adcolumn(r):
    """Elan dirəyi (dəyirmi tumba): köhnə afişalar, dairəvi dam."""
    k = K(); R = .62; lat(k, 0, 0, 0, [(R + .1, -.04), (R + .1, .16), (R + .02, .22), (R, .26), (R, 2.55), (R + .12, 2.62), (R + .16, 2.7), (R + .02, 2.84), (.25, 3.05), (.1, 3.1), (.05, 3.35), (.01, 3.4)], CONC, 18, (0, .4, 1, 0)); lat(k, 0, 0, 2.62, [(R + .165, 0), (R + .175, .08)], PLATE, 18)
    for i in range(9):
        a = 2 * math.pi * i / 9 + r.uniform(-.1, .1); z = r.choice((.45, .55, 1.4)); w, h = r.uniform(.42, .62), r.uniform(.6, .95); m = (WHITE, NAR, BREAD, PLATE, WHITE, YEL)[i % 6]; dA = w / R / 2; tl = r.uniform(-.03, .03)
        n = 3; G = [[V(((R + .006) * math.cos(a + dA * (2 * u / n - 1)), (R + .006) * math.sin(a + dA * (2 * u / n - 1)), z + v * h + tl * (2 * u / n - 1))) for v in (0, 1)] for u in range(n + 1)]
        for u in range(n): k.d.poly([G[u][0], G[u + 1][0], G[u + 1][1], G[u][1]], m, (0, r.uniform(0, .4), 1, 0))
        c = V(((R + .012) * math.cos(a), (R + .012) * math.sin(a), 0)); f = Frame((c + V((math.sin(a), -math.cos(a), 0)) * .3)[:2], (c - V((math.sin(a), -math.cos(a), 0)) * .3)[:2]); t = ("KONSERT", "TEATR", "SİRK", "ELAN", "KİNO", "SƏRGİ")[i % 6]; txt(k.d, t, f, .3, z + h * .72, .004, min(.12, w / len(t) * 1.15), WHITE if m in (NAR, PLATE) else BLACK)
        for j in range(3): y = z + h * (.5 - .12 * j); k.d.poly([f.at(.3 - w * .28, y, .003), f.at(.3 + w * .28 * r.uniform(.5, 1), y, .003), f.at(.3 + w * .28, y + .02, .003), f.at(.3 - w * .28, y + .02, .003)], WHITE if m in (NAR, PLATE) else BLACK)
    return k.solid(-R - .05, -R - .05, R + .05, R + .05, 2.8)


def m_payphone(r, label="TAKSOFON"):
    """Telefon köşkü: metal çərçivə, sınıq şüşə, dəstəyi sallanan telefon."""
    k = K(); W = .95; H = 2.3; b, d = k, k.d
    for x in (-W / 2, W / 2):
        for y in (-W / 2, W / 2): box(b, (x, y, H / 2), (.07, .07, H), NAR)
    for z in (.1, 2.12): [beam(b, (x, -W / 2, z), (x, W / 2, z), .06, .16 if z > 1 else .1, NAR) for x in (-W / 2, W / 2)]; beam(b, (-W / 2, W / 2, z), (W / 2, W / 2, z), .06, .16 if z > 1 else .1, NAR)
    beam(b, (-W / 2, -W / 2, 2.12), (W / 2, -W / 2, 2.12), .06, .16, NAR); box(b, (0, 0, H + .02), (W + .16, W + .16, .09), NAR); box(b, (0, 0, H + .1), (W - .1, W - .1, .1), NAR); box(b, (0, 0, .01), (W, W, .05), CONC); [txt(d, label, f, W / 2, 2.12, .034, .12, WHITE) for f in (front(W, -W / 2), back_(W, W / 2))]
    for s in (-1, 1): [beam(b, (s * W / 2, -W / 2, z), (s * W / 2, W / 2, z), .03, .03, NAR) for z in (.85, 1.5)]; [two(b, [(s * W / 2, -W / 2 + .04, z0), (s * W / 2, W / 2 - .04, z0), (s * W / 2, W / 2 - .04, z1), (s * W / 2, -W / 2 + .04 + (.5 if z0 > 1.4 and s > 0 else 0), z1)], GLASS) for z0, z1 in ((.16, .84), (.87, 1.49), (1.52, 2.04))[0 if s < 0 else 1:]]
    two(b, [(-W / 2, W / 2, .16), (W / 2, W / 2, .16), (W / 2, W / 2, 2.04), (-W / 2, W / 2, 2.04)], GLASS); block(b, (0, W / 2 - .13, 1.32), (.32, .18, .5), 0, RAILM, .03, 0, r); box(d, (.03, W / 2 - .225, 1.42), (.16, .01, .16), BLACK); [box(d, (-.02 + .05 * (i % 3), W / 2 - .232, 1.47 - .045 * (i // 3)), (.03, .008, .03), WHITE) for i in range(9)]
    tube(d, [(-.12, W / 2 - .2, 1.25), (-.16, .2, 1.0), (-.13, .15, .75), (-.12, .15, .62)], .008, BLACK, 4); tube(d, [(-.15, .15, .66), (-.1, .15, .64), (-.09, .15, .5), (-.13, .15, .47)], .024, BLACK, 5); beam(b, (-W / 2 + .1, W / 2 - .2, .95), (W / 2 - .1, W / 2 - .2, .95), .25, .03, RAILM)
    return k.solid(-W / 2 - .05, -W / 2 - .05, W / 2 + .05, W / 2 + .05, 2.3)


def m_kvass(r, label="KVAS"):
    """Köhnə sarı kvas çəni: qoşqu, şırnaq, piştaxta, stəkanlar."""
    k = K(); b, d = k, k.d; z = 1.12; R = .62; turn(b, (-1.0, 0, z), (1, 0, 0), [(.02, -.12), (.35, -.09), (.56, -.02), (R, .1), (R, .55), (R + .02, .56), (R + .02, .62), (R, .63), (R, 1.37), (R + .02, 1.38), (R + .02, 1.44), (R, 1.45), (R, 1.9), (.56, 2.02), (.35, 2.09), (.02, 2.12)], YEL, 18, (0, .3, 1, 0)); lat(b, -.1, 0, z + R - .04, [(.2, 0), (.2, .1), (.23, .11), (.23, .14), (.02, .18)], YEL, 12)
    for s in (-1, 1): beam(b, (-1.1, s * .34, .52), (1.05, s * .34, .52), .07, .1, BLACK); wheel(b, (.05, s * .62, .31), (0, 1, 0), .31, BLACK, YEL, .17, 14, 0, True); sheet(b, lambda a, t: (.05 + .42 * math.cos(math.pi * (.08 + .84 * a)), s * (.52 + .22 * t), .33 + .42 * math.sin(math.pi * (.08 + .84 * a))), 6, 1, YEL)
    [beam(b, (1.0, s * .34, .52), (1.95, 0, .5), .06, .08, BLACK) for s in (-1, 1)]; rod(b, (1.85, 0, .5), (1.85, 0, 0), .03, IRON, 6); [beam(b, (x, s * .34, .5), (x, s * .45, z - .4), .06, .06, BLACK) for x in (-.75, .75) for s in (-1, 1)]
    for s, f in ((-1, front(2.2)), (1, back_(2.2))): txt(d, label, f, 1.1, z, R + .03, .46, NAR, bend=R); beam(b, (-1.0, s * (R * .87), z - .33), (1.0, s * (R * .87), z - .33), .01, .03, NAR); beam(b, (-1.0, s * (R * .87), z + .33), (1.0, s * (R * .87), z + .33), .01, .03, NAR)
    box(b, (-1.38, 0, .9), (.42, .9, .035), RAILM, W0, 0, 0, 0, True); [beam(b, (-1.52, s * .4, .88), (-1.15, s * .3, .56), .03, .03, IRON) for s in (-1, 1)]; [tube(d, [(-1.1, y, z - .1), (-1.25, y, z - .1), (-1.27, y, z - .17)], .015, COP, 5) for y in (-.15, .15)]; [lat(d, -1.4 + r.uniform(-.1, .1), -.35 + .14 * i, .918, [(.03, 0), (.038, .13), (.033, .13), (.026, .01)], GLASS, 7) for i in range(6) if i not in (2, 3)]
    return k.solid(-1.6, -.72, 1.1, .72, 1.75).solid(1.1, -.3, 1.95, .3, .6)


def m_signpost(r, signs):
    """İstiqamət oxları olan dirək: signs = [(yazı, bucaq)]."""
    k = K(); H = 3.25; lat(k, 0, 0, 0, [(.14, -.03), (.14, .06), (.05, .12), (.04, .2), (.035, H), (.06, H + .03), (.02, H + .12)], BLACK, 8)
    for i, (t, a) in enumerate(signs):
        w = .1 * len(t) + .35; q = Buf("q"); z = H - .2 - .29 * i
        for f, s in ((Frame((.05, 0), (w, 0)), 1), (Frame((w, 0), (.05, 0)), -1)): L = f.L; P = [(0, -.1), (L - .12, -.1), (L, 0), (L - .12, .1), (0, .1)] if s > 0 else [(L, -.1), (L, .1), (.12, .1), (0, 0), (.12, -.1)]; q.poly([f.at(u, z + v, .012) for u, v in P], PLATE); txt(q, t, f, L / 2 + (-.04 if s > 0 else .04), z, .016, .115, WHITE)
        beam(q, (.0, 0, z), (.12, 0, z), .03, .06, BLACK); copy(k.d, q, Matrix.Rotation(a, 4, 'Z'))
    return k.solid(-.08, -.08, .08, .08, 2.4)


def m_luggage(r, n=5):
    """Atılmış çamadanlar, çantalar, açılmış çamadandan tökülən paltar."""
    k = K(); C = [BOARD, PLATE, NAR, "CREAM", "OLIVE", "MINT"]; P = [(0, 0, 0, 0), (.62, .16, 0, .5), (-.55, .1, 0, -.3), (.08, .5, 0, .2), (.02, .08, .24, .35), (.9, -.3, 0, 1.2), (-.9, -.25, 0, 2.0)]
    for i, (x, y, z, a) in enumerate(P[:n]):
        lay = z > 0 or i % 3 == 0; s = r.uniform(.85, 1.15); w, dp, h = .68 * s, .46 * s, .22; q = Buf("q"); m = C[(i + r.randrange(2)) % 6]
        block(q, (0, 0, 0), (w, dp, h), 0, m, .035, .004, r); [beam(q, (sx * w * .28, -dp / 2 - .006, 0), (sx * w * .28, -dp / 2 - .006, .0001 + h / 2), .04, .012, "M_TownSeat") for sx in (-1, 1)]; [box(q, (sx * w * .28, 0, h / 2), (.035, dp + .01, .012), "M_TownSeat") for sx in (-1, 1)]; tube(q, [(-.09, -dp / 2, 0), (-.08, -dp / 2 - .05, 0), (.08, -dp / 2 - .05, 0), (.09, -dp / 2, 0)], .012, BLACK, 4); [box(q, (sx * w * .4, -dp / 2, .03), (.05, .02, .04), COP) for sx in (-1, 1)]
        copy(k, q, Matrix.Translation((x, y, z + (h / 2 if lay else dp / 2 + .05))) @ Matrix.Rotation(a + r.uniform(-.2, .2), 4, 'Z') @ Matrix.Rotation(0 if lay else -1.5708, 4, 'X'))
    return k.solid(-.9 if n < 7 else -1.2, -.25, 1.0 if n < 6 else 1.25, .72 if n > 3 else .4, .5)


def m_mattress(r, mat=CLOTH):
    """Yerdə yataq: döşək, büzülmüş adyal, yastıq."""
    k = K(); block(k, (0, 0, .09), (1.9, .82, .17), 0, WHITE, .04, .015, r, (0, .5, 1, 0)); block(k, (-.72, 0, .23), (.34, .55, .13), r.uniform(-.2, .2), WHITE, .05, .02, r)
    sheet(k, lambda s, t: (-.35 + 1.3 * s + .1 * math.sin(t * 4), -.55 + 1.05 * t, .25 + .03 * math.sin(s * 11 + t * 5) + .03 * math.sin(t * 9) - .2 * sstep(.14, 0, t)), 8, 7, mat, (0, .4, 1, 0), 1.3, 1.0, back=False); return k


def m_pup(r, mat=ORANGE):
    """Kiçik düşərgə çadırı (metroda gizlənənlər)."""
    k = K(); L, W, H = 2.1, 1.35, 1.15; wv = lambda s, t: .05 * math.sin(math.pi * s) * math.sin(math.pi * t)
    for sg in (-1, 1): sheet(k, lambda s, t: (-L / 2 + L * s, sg * W / 2 * (1 - t) - sg * wv(s, t), H * t - wv(s, t)), 5, 3, mat, (0, .4, 1, 0), L, 1.3)
    two(k, [(-L / 2, -W / 2, 0), (-L / 2, 0, H), (-L / 2, W / 2, 0)], mat); two(k, [(L / 2, W / 2, 0), (L / 2, 0, H), (L / 2, W * .08, 0)], mat); two(k, [(L / 2, -W / 2, 0), (L / 2 + .2, -W * .42, .1), (L / 2 + .12, -W * .2, .6), (L / 2, 0, H)], mat, (0, .6, 1, 0))
    rod(k, (L / 2, 0, 0), (L / 2, 0, H + .05), .012, RAILM, 4); rod(k, (L / 2, 0, H), (L / 2 + .7, 0, 0), .005, WHITE, 3); rod(k, (-L / 2, 0, H), (-L / 2 - .7, 0, 0), .005, WHITE, 3); return k.solid(-L / 2, -W / 2, L / 2, W / 2, 1.0)


def m_ticket(r, title="BİLET"):
    """Bilet avtomatı: ekran, düymələr, pul yeri, bilet çıxışı."""
    k = K(); W, D, H = .85, .55, 1.85; b, d = k, k.d; block(b, (0, 0, .06), (W, D, .12), 0, BLACK, .01, 0, r); block(b, (0, 0, H / 2 + .1), (W, D, H - .12), 0, "M_TownTrainV", .03, 0, r, (0, .4, 1, 0)); f = front(W, -D / 2)
    panel(b, f, .08, W - .08, 1.56, 1.84, .006, PLATE); txt(d, title, f, W / 2, 1.7, .01, .2, WHITE); panel(b, f, .1, .56, 1.08, 1.48, .008, BLACK); panel(d, f, .13, .53, 1.11, 1.45, .011, "M_TownGlassBlue"); [panel(d, f, .17, .17 + .3 * r.uniform(.5, 1), 1.18 + .07 * i, 1.21 + .07 * i, .013, WHITE) for i in range(3)]
    [panel(d, f, .62 + .055 * (i % 3), .66 + .055 * (i % 3), 1.18 + .06 * (i // 3), 1.22 + .06 * (i // 3), .01, RAILM) for i in range(12)]; panel(d, f, .62, .77, 1.0, 1.06, .01, BLACK); panel(b, f, .2, .65, .5, .72, .008, BLACK); beam(b, f.at(.18, .74, .02), f.at(.67, .74, .02), .05, .03, RAILM); box(b, (0, 0, H + .1), (W + .08, D + .08, .06), BLACK); return k.solid(-W / 2, -D / 2, W / 2, D / 2, 1.95)


def m_billboard(r, title="DİQQƏT! KARANTİN", sub="KEÇİD YALNIZ İCAZƏ İLƏ"):
    """Taxta ayaqlı karantin lövhəsi."""
    k = K(); W = 2.2
    for x in (-.8, .8): beam(k, (x, .03, -.03), (x, .03, 2.1), .08, .08); beam(k, (x, .65, -.02), (x, .05, 1.3), .06, .06)
    for i in range(5): box(k, (r.uniform(-.02, .02), -.03, 1.05 + .215 * i), (W, .03, .205), YEL, (0, r.uniform(.2, .7), 1, 0), 0, 0, r.uniform(-.006, .006))
    f = front(W, -.05); txt(k.d, title, f, W / 2, 1.66, .004, .21, BLACK); txt(k.d, sub, f, W / 2, 1.27, .004, .13, BLACK); beam(k.d, f.at(.1, 1.46, .003), f.at(W - .1, 1.46, .003), .004, .025, NAR)
    [box(k, (x, .03 + .3, -.0 + .06), (.3, .5, .12), SACK) for x in ()]; return k.solid(-W / 2, -.08, W / 2, .1, 2.0).solid(-.85, .1, .85, .65, .8)


def m_scooter(r, col=NAR):
    """Moped: gövdə, iki təkər, oturacaq, sükan, baqaj qutusu."""
    k = K(); b = k; A, B = V((-.58, 0, .24)), V((.62, 0, .24)); [wheel(b, p, (0, 1, 0), .24, BLACK, RAILM, .09, 12, 0, True) for p in (A, B)]
    S = [(-.8, .34, .62, .05), (-.62, .42, .74, .15), (-.3, .3, .72, .17), (-.02, .24, .5, .15), (.1, .2, .3, .16), (.38, .22, .31, .16), (.45, .3, .8, .2), (.52, .5, 1.0, .12)]
    R = [[V((x, -w, z0)), V((x, w, z0)), V((x, w * .8, z1)), V((x, -w * .8, z1))] for x, z0, z1, w in S]
    for P, Q in zip(R, R[1:]): [two(b, q, col) if P[0].x > .3 else b.poly(q, col, W0) for q in ([P[i], Q[i], Q[(i + 1) % 4], P[(i + 1) % 4]][::-1] for i in range(4))]
    b.poly(R[0][::-1], col); b.poly(R[-1], col); block(b, (-.42, 0, .79), (.66, .26, .12), 0, BLACK, .04, 0, r); sheet(b, lambda s, t: (.62 + .33 * math.cos(2.7 - 1.9 * s), -.08 + .16 * t, .24 + .33 * math.sin(2.7 - 1.9 * s)), 5, 1, col); rod(b, B, (.46, 0, 1.0), .03, RAILM, 6); tube(b, [(.36, -.32, 1.08), (.44, -.2, 1.05), (.46, 0, 1.03), (.44, .2, 1.05), (.36, .32, 1.08)], .016, BLACK, 5); turn(b, (.5, 0, .98), (1, 0, -.1), [(.09, 0), (.09, .05), (.07, .07)], RAILM, 10, I0, False, True); box(b, (-.82, 0, .98), (.36, .4, .34), PLATE, W0, 0, 0, 0, True); return k.solid(-1.0, -.26, .9, .26, 1.05)


# ================================================================ yer örtüyü: yarpaq, kağız, sınıq daş, lyuk
LV = ("LEAF2", "LEAF3", "LEAF2", "LEAF4", "LEAF1")
def leaves(b, x, y, rx, ry, n, r, mats=LV, z=None):
    for _ in range(n): a = r.uniform(0, 6.3); q = math.sqrt(r.random()); u, v = x + rx * q * math.cos(a), y + ry * q * math.sin(a); leaf(b, u, v, (floor(u, v) if z is None else z) + .012 + r.uniform(0, .02), r.uniform(.03, .065), r, r.choice(mats), .3)


def papers(b, x, y, rx, ry, n, r, z=None):
    """Küləyin səpələdiyi vərəq və qəzet."""
    for _ in range(n):
        u, v = x + r.uniform(-rx, rx), y + r.uniform(-ry, ry); w, h = r.choice(((.21, .3), (.21, .3), (.4, .29))); a = r.uniform(0, 6.3); c, s = math.cos(a), math.sin(a); zz = (floor(u, v) if z is None else z) + .012; cu = r.uniform(.005, .05); g = (0, r.uniform(.1, .7), 1, 0)
        P = lambda p, q, e: (u + p * c - q * s, v + p * s + q * c, zz + e); m = r.choice((WHITE, WHITE, SACK)); b.poly([P(-w / 2, -h / 2, 0), P(w / 2, -h / 2, 0), P(w / 2, 0, .004), P(-w / 2, 0, .004)], m, g); b.poly([P(-w / 2, 0, .004), P(w / 2, 0, .004), P(w / 2, h / 2, cu), P(-w / 2, h / 2, cu * .4)], m, g)
        if m == WHITE: [b.poly([P(-w * .38, h * (t - .02), .0062), P(w * .38 * r.uniform(.4, 1), h * (t - .02), .0062), P(w * .38, h * (t + .015), .0062), P(-w * .38, h * (t + .015), .0062)], BLACK) for t in (-.12, -.22, -.32)]


def tiles(b, x, y, rot, n, r, s=.3):
    """Sökülmüş döşəmə daşları: çuxur və qalxmış plitələr."""
    b.poly([(x + (s * n / 2 + .05) * math.cos(a + rot) * r.uniform(.8, 1.1), y + (s * n / 2 + .05) * math.sin(a + rot) * r.uniform(.8, 1.1), floor(x, y) + .018) for a in [2 * math.pi * i / 11 for i in range(11)]], "M_TownRubble", (0, .7, .8, 0)); c, q = math.cos(rot), math.sin(rot)
    for i in range(n):
        for j in range(n):
            if r.random() < .42: continue
            u, v = (i - (n - 1) / 2) * s, (j - (n - 1) / 2) * s; px, py = x + u * c - v * q, y + u * q + v * c; box(b, (px + r.uniform(-.05, .05), py + r.uniform(-.05, .05), floor(px, py) + .025 + r.uniform(0, .03)), (s * .94, s * .94, .05), TRIM, (0, r.uniform(.3, .8), 1, 0), rot + r.uniform(-.25, .25), r.uniform(-.14, .14), r.uniform(-.14, .14))


def grate(b, x, y, rot, w=.9, d=.42):
    """Yağış suyu quyusunun qapağı (skan): nazik mil barmaqlıq lightmap-də qapqara dördbucaq olurdu."""
    pr("water_manhole_cover", x, y, rot, .9, z=floor(x, y) - .035, solid_=False)


def bottles(b, x, y, n, r, z=None):
    for _ in range(n): u, v, a = x + r.uniform(-.5, .5), y + r.uniform(-.5, .5), r.uniform(0, 6.3); q = (floor(u, v) if z is None else z) + .036; turn(b, (u, v, q), (math.cos(a), math.sin(a), 0), [(.033, 0), (.034, .16), (.013, .22), (.013, .27)], "OLIVE" if r.random() < .5 else "MINT", 6, I0, True, True)


# ================================================================ yerləşdirmə
G, NEW, ERR, SCAN, OBJ, DECO = {}, [], [], {}, [], []                                   # qrup -> Buf; yeni kolliziyalar; xətalar; birləşən skan propslar; əlavə obyektlər
RU = [None]; VIS = [None]; WALLT = [None]


def grp(n): return G.setdefault(n, Buf(n))


def solid(c, name, z0, z1):
    """c: dörd künc (x, y) saat əqrəbinin əksinə; qaydaları yoxlayır və COLP-a əlavə edir."""
    c = [V((*p[:2], 0)) for p in c]; a, d = c[1] - c[0], c[3] - c[0]; m, n = max(1, round(a.length / .15)), max(1, round(d.length / .15)); bad = {}
    for i in range(m + 1):
        for j in range(n + 1):
            p = c[0] + a * i / m + d * j / n; w = RU[0].why(p.x, p.y)
            if w: bad[w] = bad.get(w, 0) + 1
    (ERR if any(not w.startswith("əşya canlı") for w in bad) else DECO).append((name, round((c[0].x + c[2].x) / 2, 2), round((c[0].y + c[2].y) / 2, 2), bad)) if bad else None      # sınan əşyaların yeri (Life_*.json) sonradan yenidən seçilə bilər: yalnız xəbərdarlıq
    NEW.append((name, [tuple(p[:2]) for p in c], z0, z1)); f = Frame(c[0][:2], c[1][:2]); cbox(f, 0, f.L, z0, z1, 0, d.length, COLP)


def shade(p, q): return (q[0], clamp(q[1] + .3 * sstep(.4, 0, p.z)), clamp(q[2] * (1 - .4 * sstep(.22, 0, p.z))), q[3])


def put(g, k, x, y, rot=0.0, z=None, s=1.0, name="", tx=0.0, col=True):
    """Modeli g qrupuna qoyur: Dress2_<g> və Det_D2_<g>."""
    z = floor(x, y) if z is None else z; M = Matrix.Translation((x, y, z)) @ Matrix.Rotation(rot, 4, 'Z') @ Matrix.Rotation(tx, 4, 'X') @ Matrix.Scale(s, 4)
    if k.f: copy(grp("Dress2_" + g), k, M, shade)
    if k.d.f: copy(grp("Det_D2_" + g), k.d, M, shade)
    if col:
        for x0, y0, x1, y1, z0, z1 in k.box: solid([M @ V(p) for p in ((x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0))], name or g, z + z0, z + z1 * s)
    return k


def gz_(x, y): return play.gz(x, y)


def floor(x, y):
    """Yer və ya alçaq səki (üstündə əşya durur)."""
    z = gz_(x, y); h = VIS[0].ray_cast(V((x, y, z + .5)), V((0, 0, -1)), .6); return h[0].z if h[0] is not None and h[1].z > .8 and 0 < h[0].z - z < .32 else z


def on(f, u, out): p = f.at(u, 0, out); return p.x, p.y, f.rot                   # divara söykənən model üçün: ön üz divardan baxır


def pr(name, x, y, rot=0.0, s=1.0, z=None, tilt=(0, 0), keep=None, tris=1500, solid_=True, g=None):
    """Skan edilmiş props. g verilsə eyni qrupdakılarla bir obyektə yığılır (Det_D2p_<g>), yoxsa ayrıca Prop_*."""
    zz = floor(x, y) if z is None else z; o = prop(name, (x, y, zz), rot, s, keep=keep, tris=tris, tilt=tilt, col=False); e = [q * s for q in o["ext"]]
    if abs(tilt[0]) > 1: e = [e[0], e[2], e[1]]
    if solid_ and e[2] > .25 and zz - gz_(x, y) < .6: c, q = math.cos(rot), math.sin(rot); solid([(x + a * c - d * q, y + a * q + d * c) for a, d in ((-e[0] / 2, -e[1] / 2), (e[0] / 2, -e[1] / 2), (e[0] / 2, e[1] / 2), (-e[0] / 2, e[1] / 2))], name, zz - .1, zz + e[2])
    (SCAN.setdefault("Det_D2p_" + g, []) if g else OBJ).append(o); return o


def flat(f, u0, u1, v0, v1, tol=.075, reach=1.1):
    """Divar bu düzbucaqda boşdurmu: qabağında əşya, içində pəncərə, yaxında avtomat / silah yoxdur."""
    for n, p in PLACES.items():
        if n.startswith("Trap_"): continue
        q = V((p[0], p[1], 0)) - V((f.o.x, f.o.y, 0)); d, u = q.dot(f.n), q.dot(f.d)
        if -.6 < d < .8 and p[2] - .5 < v0 + f.o.z + 2.4 and u0 - next((h for k, h in Rules.HALF.items() if n.startswith(k)), .75) - .06 < u < u1 + next((h for k, h in Rules.HALF.items() if n.startswith(k)), .75) + .06 and v0 < 2.5 and abs(p[2] - f.o.z) < 1.5: return False
    m, k = max(2, round((u1 - u0) / .2)), max(2, round((v1 - v0) / .2))
    for i in range(m + 1):
        for j in range(k + 1):
            h = VIS[0].ray_cast(f.at(u0 + (u1 - u0) * i / m, v0 + (v1 - v0) * j / k, reach), -f.n, reach + .5)
            if h[0] is None or abs(h[3] - reach) > tol: return False
    return True


def seek(f, w, h, v, r, u0=None, u1=None, step=.17, used=None):
    """Boş yer axtarır; tapmasa None."""
    a, c = (0.1 if u0 is None else u0) + w / 2, (f.L - .1 if u1 is None else u1) - w / 2; us = []
    while a < c: us.append(a); a += step
    r.shuffle(us)
    for u in us:
        if any(ff is f and abs(u - q) < (w + ww) / 2 + .12 and v < vv + hh and vv < v + h for ff, q, ww, vv, hh in (used or [])): continue
        if flat(f, u - w / 2, u + w / 2, v, v + h):
            if used is not None: used.append((f, u, w, v, h))
            return u
    return None


def proud(f, u0, u1, v0, v1):
    """Divarın bu yerdə ən çıxıq daşından 1 sm qabaq: elan daşın içinə girməsin."""
    best = .02
    for i in range(13):
        for j in range(13):
            h = VIS[0].ray_cast(f.at(u0 + (u1 - u0) * i / 12, v0 + (v1 - v0) * j / 12, .4), -f.n, .5)
            if h[0] is not None: best = max(best, .4 - h[3])
    return best + .012


def posters(g, frames, kinds, r, v=(1.15, 1.6)):
    used = []; n = 0
    for i, kd in enumerate(kinds):
        w, h = POSTER[kd][1:3]
        for t in range(len(frames)):
            f = frames[(i + t) % len(frames)]; z = r.uniform(*v); u = seek(f, w + .04, h + .04, z, r, used=used)
            if u is not None: poster(grp("Det_D2_" + g), f, u, z, kd, r, off=proud(f, u - w / 2, u + w / 2, z, z + h)); n += 1; break
    DECO.append(f'elan {g} {n}/{len(kinds)}'); return n


def start(key):
    """Mövcud həndəsədən şüa ağacları və qaydalar."""
    global KEY; KEY = key; RU[0] = Rules([(m[0], m[1], m[2], m[3], m[4], m[5]) for m in MARK], PLACES, play.BARS, key); vs, fs = [], []; bpy.context.view_layer.update()
    for o in bpy.data.objects:
        if o.type != 'MESH' or o.name.startswith(("COL_", "Bg_", "Ground_", "Preview")): continue
        k = len(vs); M = o.matrix_world; vs += [M @ v.co for v in o.data.vertices]; fs += [tuple(k + i for i in p.vertices) for p in o.data.polygons]
    VIS[0] = BVHTree.FromPolygons(vs, fs); WALLT[0] = BVHTree.FromPolygons(COL.v, COL.f)


PAL = "TP_d2pal"                                                             # bir material: bütün düz rənglər (çəkiliş sayı 170 -> 90); mənbə: python3 dress2.py --palette <Assets>
SW = {"M_TownWhite": ((.62, .60, .55), 0, .35), "M_TownBlack": ((.03, .03, .032), 0, .5), "M_TownYellow": ((.62, .42, .04), 0, .45), "M_TownNar": ((.42, .03, .03), 0, .5), "M_TownPlate": ((.03, .08, .2), 0, .6), "M_TownOrange": ((.62, .20, .05), 0, .4), "M_TownBread": ((.50, .27, .115), 0, .3), "M_TownBoard": ((.10, .045, .03), 0, .4),
      "M_TownSeat": ((.09, .05, .03), 0, .35), "M_TownRail": ((.20, .19, .18), .6, .6), "M_TownDark": ((.012, .011, .01), 0, .1), "M_TownText": ((.82, .74, .56), 0, .3), "M_TownCopper": ((.62, .27, .12), .85, .72), "M_TownTrainV": ((.13, .07, .24), 0, .5), "LEAF1": ((.10, .115, .03), 0, .3), "LEAF2": ((.16, .075, .03), 0, .25),
      "LEAF3": ((.34, .17, .045), 0, .25), "LEAF4": ((.24, .055, .02), 0, .25), "STEEL": ((.34, .35, .36), .7, .65), "MINT": ((.22, .38, .33), 0, .4), "SKY": ((.12, .26, .42), 0, .4), "CREAM": ((.66, .56, .38), 0, .4), "OLIVE": ((.09, .10, .055), 0, .35), "PINK": ((.45, .20, .19), 0, .3)}
PN, PW, PH = 8, 64, 128                                                      # sətirdə xana, xananın ölçüsü (px); yuxarı təmiz, aşağı çirkli


def palette(folder):
    """Palitra teksturası: hər rəngin xanasında ləkə və cızıq, aşağıya doğru çirk. TP_d2pal_A.png (rəng), TP_d2pal_M.png (metal, AO, hamarlıq)."""
    import numpy as np; from PIL import Image, ImageFilter
    g = np.random.default_rng(5); W, H = PN * PW, 4 * PH; A, M = np.zeros((H, W, 3), np.float32), np.zeros((H, W, 4), np.float32)
    def noise_(k): n = Image.fromarray((g.random((PH // k + 2, PW // k + 2)) * 255).astype(np.uint8)).resize((PW, PH), Image.BICUBIC); return np.asarray(n, np.float32) / 255
    for i, (n, (c, me, sm)) in enumerate(SW.items()):
        x, y = i % PN * PW, i // PN * PH; t = np.linspace(0, 1, PH)[:, None]; q = .55 * noise_(16) + .3 * noise_(6) + .15 * noise_(2); d = np.clip(t * 1.15 + (q - .5) * .9 - .08, 0, 1); grime = np.array((.045, .036, .028)); base = np.array(c)[None, None] * (.86 + .3 * q[..., None]); k = (d ** 1.4 * .82)[..., None]
        sc = (g.random((PH, PW)) > .994) & (t < .8); base = base * (1 + .5 * np.asarray(Image.fromarray((sc * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(.7)), np.float32)[..., None] / 255); A[y:y + PH, x:x + PW] = base * (1 - k) + (grime * .5 + np.array(c) * .22) * k; M[y:y + PH, x:x + PW] = np.dstack([me * (1 - d * .7), np.ones_like(d), d * 0, sm * (1 - .75 * d)])
    s = np.where(A <= .0031308, A * 12.92, 1.055 * np.power(np.maximum(A, 1e-5), 1 / 2.4) - .055); os.makedirs(folder, exist_ok=True); Image.fromarray((np.clip(s, 0, 1) * 255).astype(np.uint8)).save(folder + "/TP_d2pal_A.png"); Image.fromarray((np.clip(M, 0, 1) * 255).astype(np.uint8), "RGBA").save(folder + "/TP_d2pal_M.png")


def to_palette(b):
    """Düz rəngli üzləri palitraya keçirir: U - ləkə, V - nöqtənin çirki (G), kölgəsi (B) və hisi (A)."""
    K_ = list(SW); m = None
    for i, f in enumerate(b.f):
        n = b.mats[b.m[i]]
        if n not in SW: continue
        k = K_.index(n); x, y = k % PN, k // PN
        for j in f:
            c = b.c[j]; p = b.v[j]; u = p[0] * .37 + p[1] * .29 + p[2] * .61 + k * .37; u = abs(u % 2 - 1);      # ləkə yerə görədir: qonşu üzlərdə kəsilmir (yumru əşya yamaqlı görünmür)
            d = clamp(c[1] * .8 + (1 - c[2]) * .5 + (c[3] if len(c) > 3 else 0) * .8); b.uv[j] = ((x + .14 + .72 * u) / PN, 1 - (y + .06 + .88 * d) / 4)
        b.m[i] = b.mi(PAL)
    use = sorted(set(b.m)); b.m = [use.index(q) for q in b.m]; b.mats = [b.mats[q] for q in use]


def pal_material():
    """Blender önizləməsi üçün eyni material."""
    d = os.environ.get("TMPDIR", "/tmp") + "/d2pal"; palette(d); m = bpy.data.materials.get(PAL) or bpy.data.materials.new(PAL); m.use_nodes = True; nt = m.node_tree; bs = nt.nodes["Principled BSDF"]; t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(d + "/TP_d2pal_A.png"); nt.links.new(t.outputs[0], bs.inputs["Base Color"])
    q = nt.nodes.new("ShaderNodeTexImage"); q.image = bpy.data.images.load(d + "/TP_d2pal_M.png"); q.image.colorspace_settings.name = "Non-Color"; sp = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(q.outputs[0], sp.inputs[0]); nt.links.new(sp.outputs[0], bs.inputs["Metallic"]); v = nt.nodes.new("ShaderNodeMath"); v.operation = 'SUBTRACT'; v.inputs[0].default_value = 1; nt.links.new(q.outputs[1], v.inputs[1]); nt.links.new(v.outputs[0], bs.inputs["Roughness"])


def split(n, L=30.0):
    """30 m-dən uzun qrupu ortadan iki obyektə bölür: məsafə və görünmə kəsilməsi işləsin."""
    b = G[n]
    if not b.f: return
    lo, hi = [min(p[i] for p in b.v) for i in (0, 1)], [max(p[i] for p in b.v) for i in (0, 1)]; k = 0 if hi[0] - lo[0] > hi[1] - lo[1] else 1
    if hi[k] - lo[k] < L: return
    m = (lo[k] + hi[k]) / 2; A, B = Buf(n + "_1"), Buf(n + "_2")
    for f, q in zip(b.f, b.m): (A if sum(b.v[i][k] for i in f) / len(f) < m else B).poly([b.v[i] for i in f], b.mats[q], [b.c[i] for i in f], [b.uv[i] for i in f])
    del G[n]; G[A.name], G[B.name] = A, B


def finish():
    """Qrupları obyektə çevirir, skan propsları birləşdirir, yoxlayır."""
    T = 0; soft(); [split(n) for n in list(G)]; [to_palette(b) for b in G.values()]; pal_material(); obs = [b.build() for b in G.values() if b.f]
    for n, l in SCAN.items():
        for i, o in enumerate(l):
            o.data = o.data.copy(); o.data.transform(Matrix.LocRotScale(o.location, o.rotation_euler, o.scale)); o.matrix_world = Matrix.Identity(4)
            while len(o.data.uv_layers) > 1: o.data.uv_layers.remove(o.data.uv_layers[-1])
            o.data.uv_layers[0].name = "UVMap"
        bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in l]; bpy.context.view_layer.objects.active = l[0]; bpy.ops.object.join() if len(l) > 1 else None; l[0].name = n; obs.append(l[0])
    obs += OBJ; mt = 0
    for o in obs: o.data.calc_loop_triangles(); T += len(o.data.loop_triangles); mt += len(o.data.materials)
    print("DRESS2", KEY, "üçbucaq", T, "obyekt", len(obs), "çəkiliş", mt, "kolliziya", len(NEW)); [print("   ", o.name, len(o.data.loop_triangles), len(o.data.materials)) for o in obs if "-v" in os.environ.get("DRESS2", "")]
    print("  divar:", ", ".join(map(str, DECO)))
    for e in ERR: print("  QAYDA POZULUB:", e)
    assert not ERR or "soft" in os.environ.get("DRESS2", ""), ERR[:6]
    assert T < 90000 and len(obs) <= 45, (T, len(obs))


def soft():
    """Kolliziyasız qalın əşya: yerdən .25-2.0 m arasında, nə yeni qutuda, nə köhnə propsda, nə də divarın 27 sm-liyindədir."""
    B = []
    for n, c, z0, z1 in NEW: a = V((*c[0], 0)); e, d = V((*c[1], 0)) - a, V((*c[3], 0)) - a; B.append((a, e.normalized(), e.length, d.normalized(), d.length, z1))
    old = BVHTree.FromPolygons(COLP.v, COLP.f); bad = {}
    for nm, b in G.items():
        for p in b.v:
            h = p.z - gz_(p.x, p.y)
            if not .25 < h < 2.0 or KEY == "May28" and p.y < -27: continue                # maneənin arxası: ora gedilmir
            if any(-.13 < (q := V((p.x, p.y, 0)) - a).dot(e) < L + .13 and -.13 < q.dot(d) < D + .13 for a, e, L, d, D, z1 in B): continue
            w = WALLT[0].find_nearest(p, .28)
            if w[0] is not None: continue
            o = old.find_nearest(p, .16)
            if o[0] is not None: continue
            k = (nm, round(p.x), round(p.y)); bad[k] = bad.get(k, 0) + 1
    for k, n in sorted(bad.items(), key=lambda q: -q[1])[:25]:
        if n > 3: print("  kolliziyasız:", k, n)


def run(f, v, h=.16, tol=.075, lo=0.0, hi=None):
    """Divarda v hündürlüyündə ən uzun maneəsiz zolaq (boru, məftil üçün)."""
    hi = f.L if hi is None else hi; n = int((hi - lo) / .1); g = [all((q := VIS[0].ray_cast(f.at(lo + .1 * i, v + d, .6), -f.n, 1.1))[0] is not None and abs(q[3] - .6) < tol for d in (-h / 2, h / 2)) for i in range(n + 1)] + [False]; best = (0, 0); s = None
    for i, q in enumerate(g):
        if q and s is None: s = i
        if not q and s is not None: best = max(best, (i - 1 - s, s)); s = None
    return lo + .1 * best[1], lo + .1 * (best[1] + best[0])


def gas(g, f, v, r, used=None, lo=0.0, hi=None):
    """Sarı qaz xətti + sayğaca enən qol."""
    u0, u1 = run(f, v, lo=lo, hi=hi)
    DECO.append(f'qaz {g} {u1 - u0:.1f}m')
    if u1 - u0 < 1.6: return False
    b = grp("Det_D2_" + g); u0 += .1; u1 -= .1; u = seek(f, .5, v - .55, .4, r, u0, u1, used=used); gasline(b, f, [(u0, v + .001), (u1, v)], r); [turn(b, f.at(q, v, .09), -f.n, [(.026, 0), (.026, .1)], YEL, 6) for q in (u0, u1)]
    if u is not None: gasline(b, f, [(u, v), (u, 1.72)], r); gasline(b, f, [(u + .2, 1.36), (u + .2, .5), (u + .2, .12)], r); tube(b, [f.at(u, 1.72, .09), f.at(u, 1.6, .1)], .02, YEL, 5); gmeter(b, f, u + .1, 1.42)
    return True


def gmeter(b, f, u, v):
    q = Buf("q"); box(q, (0, 0, 0), (.3, .2, .36), WHITE, (0, .4, 1, 0), 0, 0, 0, True); h = front(.3, -.1); panel(q, h, .05, .25, .03, .12, .004, BLACK); [panel(q, h, .065 + .035 * i, .09 + .035 * i, .05, .1, .006, WHITE) for i in range(5)]; turn(q, (0, -.1, -.09), (0, -1, 0), [(.045, 0), (.045, .02)], RAILM, 8, I0, False, True); copy(b, q, Matrix.Translation(f.at(u, v, .13)) @ Matrix.Rotation(f.rot, 4, 'Z'))


def wires(g, f, v, r, lo=0.0, hi=None):
    u0, u1 = run(f, v, .3, .09, lo, hi)
    DECO.append(f'məftil {g} {u1 - u0:.1f}m')
    if u1 - u0 > 1.8: cables(grp("Det_D2_" + g), f, u0 + .15, u1 - .1, v, r)


def boxes_(g, f, n, r, v=(3.9, 6.4), kind="ac"):
    """Yuxarı mərtəbələrdə kondisioner / peyk antenası."""
    used = []; k = 0
    for _ in range(n):
        for _t in range(4):
            z = r.uniform(*v); u = seek(f, 1.05, .95, z - .55, r, used=used)
            if u is not None: aircon(grp("Det_D2_" + g), f, u, z, r) if kind == "ac" else dish(grp("Det_D2_" + g), f, u, z, r); k += 1; break
    DECO.append(f'{kind} {g} {k}/{n}'); return k


def m_crates(r, P=((0, 0, 0), (.02, .02, .25), (.6, .03, 0)), fill=(None, NAR, BREAD, NAR, ORANGE)):
    k = K(); [slat_crate(k, x, y, z + .005, .56, .4, .24, r.uniform(-.09, .09), r, fill[i % len(fill)] if not any(abs(x - q[0]) < .3 and abs(y - q[1]) < .25 and q[2] > z for q in P) else None) for i, (x, y, z) in enumerate(P)]
    return k.solid(min(p[0] for p in P) - .3, min(p[1] for p in P) - .22, max(p[0] for p in P) + .3, max(p[1] for p in P) + .22, max(p[2] for p in P) + .32)


def m_carpetpile(r, n=6):
    """Qatlanmış xalça qalağı."""
    k = K(); z = 0
    for i in range(n): h = r.uniform(.055, .085); box(k, (r.uniform(-.03, .03), r.uniform(-.03, .03), z + h / 2), (1.15 * r.uniform(.92, 1.03), .72 * r.uniform(.92, 1.03), h * .93), CARPET, (0, r.uniform(.1, .5), 1, 0), r.uniform(-.05, .05)); z += h
    return k.solid(-.6, -.38, .6, .38, z)


def m_treering(r, R=.75):
    k = K(); n = 9
    for i in range(n): a = 2 * math.pi * i / n; block(k, (R * math.cos(a), R * math.sin(a), .1), (.2, 2 * math.pi * R / n * .95, .26), a, TRIM, .03, .015, r, (0, .5, 1, 0))
    k.poly([(R * .95 * math.cos(2 * math.pi * i / 9), R * .95 * math.sin(2 * math.pi * i / 9), .15) for i in range(9)], "M_TownRubble", (0, .7, 1, 0)); return k.solid(-R * .8, -R * .8, R * .8, R * .8, .25)


def banner(g, p, q, body, r, w=3.4, h=.75, mat=WHITE, tm=NAR):
    """Küçənin üstündən asılan parça: iki divar arasında ip, hər iki üzündə yazı."""
    b = grp("Det_D2_" + g); p, q = V(p), V(q); c = (p + q) / 2; d = (q - p); d.z = 0; d.normalize(); f = Frame((c - d * w / 2)[:2], (c + d * w / 2)[:2]); z = min(p.z, q.z) - .28; tube(b, [p, f.at(-.05, z), f.at(w + .05, z), q], .008, BLACK, 3)
    W = lambda s, t: f.at(w * s, z - h * t - .03 * math.sin(s * 9), .07 * math.sin(s * 6 + t * 2) * t); sheet(b, W, 8, 3, mat, (0, .3, 1, 0), w, h)
    for F, sg in ((f, 1), (Frame(f.at(w, 0)[:2], f.at(0, 0)[:2]), -1)): txt(b, body, F, w / 2, z - h * .55, .1, min(.3, w / len(body) * 1.45), tm)
    for s in (0, .33, .66, 1): beam(b, f.at(w * s, z), f.at(w * s, z - .02), .03, .04, BLACK)


def hang_sign(b, f, u, v, body, r, mat=BOARD, tm="M_TownText"):
    """Küçəyə çıxan ikiüzlü dükan lövhəsi: dəmir qarmaq, zəncir, haşiyə."""
    w = max(.75, .105 * len(body) + .16); a = r.uniform(-.05, .05); o = .22; tube(b, [f.at(u, v + .34, 0), f.at(u, v + .36, o + w + .06)], .014, IRON, 5); tube(b, [f.at(u, v + .12, 0), f.at(u, v + .2, .1), f.at(u, v + .33, .3)], .011, IRON, 4); tube(b, [f.at(u, v + .36, o + w + .06), f.at(u, v + .42, o + w + .1), f.at(u, v + .39, o + w + .14)], .01, IRON, 4)
    p0, p1 = f.at(u, 0, o), f.at(u, 0, o + w); g = Frame(p0[:2], p1[:2]); q = Buf("q"); box(q, (0, 0, 0), (w, .035, .36), mat, (0, .35, 1, 0), 0, 0, 0, True); [box(q, (0, 0, z), (w + .03, .05, .025), WOOD, W0, 0, 0, 0, True) for z in (-.18, .18)]; [txt(q, body, F, w / 2, 0, .02, .15, tm) for F in (front(w), back_(w))]; copy(b, q, Matrix.Translation(g.at(w / 2, v, 0)) @ Matrix.Rotation(g.rot, 4, 'Z') @ Matrix.Rotation(a, 4, 'Y')); [beam(b, g.at(x, v + .17), g.at(x, v + .36), .008, .008, IRON) for x in (.1, w - .1)]


def m_screen(r, n=3):
    """Tibbi pərdə (qatlanan arakəsmə)."""
    k = K(); x = -.8 * n / 2; y = 0
    for i in range(n):
        a = .28 * (1 if i % 2 else -1); x1, y1 = x + .8 * math.cos(a), y + .8 * math.sin(a); rod(k, (x, y, 0), (x, y, 1.75), .014, RAILM, 5); rod(k, (x, y, 1.72), (x1, y1, 1.72), .012, RAILM, 4); rod(k, (x, y, .3), (x1, y1, .3), .012, RAILM, 4); sheet(k, lambda s, t, x=x, y=y, x1=x1, y1=y1: (x + (x1 - x) * s, y + (y1 - y) * s + .02 * math.sin(s * 19) * (1 - t), .34 + 1.36 * t), 6, 1, WHITE, (0, .35, 1, 0)); x, y = x1, y1
    rod(k, (x, y, 0), (x, y, 1.75), .014, RAILM, 5); return k.solid(-.8 * n / 2, -.25, .8 * n / 2 - .06 * n, .1, 1.75)


def m_drip(r):
    k = K(); lat(k, 0, 0, 0, [(.22, 0), (.2, .025), (.02, .05)], RAILM, 5); rod(k, (0, 0, .04), (0, 0, 1.8), .013, RAILM, 5); rod(k, (-.12, 0, 1.8), (.12, 0, 1.8), .008, RAILM, 4); box(k, (.1, 0, 1.64), (.11, .035, .2), "MINT"); tube(k, [(.1, 0, 1.54), (.14, .05, 1.2), (.3, .1, .85), (.45, .1, .72)], .005, WHITE, 3); return k.solid(-.1, -.1, .1, .1, 1.8)


def m_desk(r, title="SƏNƏD YOXLANIŞI"):
    """Yoxlama məntəqəsi masası: kağız, möhür, termos, qabağında yazı, yıxılmış kətil."""
    k = K(); b, d = k, k.d; box(b, (0, 0, .74), (1.5, .7, .03), "OLIVE", W0, 0, 0, 0, True); [tube(b, [(x, -.3, 0), (x, .3, .73)], .014, RAILM, 4) or tube(b, [(x, .3, 0), (x, -.3, .73)], .014, RAILM, 4) for x in (-.65, .65)]; f = front(1.5, -.36); panel(b, f, .05, 1.45, .36, .72, .0, WHITE); b.poly([f.at(1.45, .36, -.002), f.at(.05, .36, -.002), f.at(.05, .72, -.002), f.at(1.45, .72, -.002)], WHITE); txt(d, title, f, .75, .54, .004, .125, NAR)
    [box(d, (r.uniform(-.6, .4), r.uniform(-.22, .22), .757 + .002 * i), (.21, .3, .003), WHITE, (0, r.uniform(0, .5), 1, 0), r.uniform(0, 3)) for i in range(7)]; lat(d, .55, .12, .755, [(.045, 0), (.045, .2), (.03, .23), (.035, .25), (.035, .29), (.01, .3)], PLATE, 8); box(d, (.2, .15, .79), (.24, .17, .07), GREEN); box(d, (-.55, .2, .8), (.3, .1, .09), BLACK, W0, .3)
    q = Buf("q"); box(q, (0, 0, .43), (.36, .36, .03), WOOD, W0, 0, 0, 0, True); [beam(q, (sx * .16, sy * .16, 0), (sx * .14, sy * .14, .42), .03, .03) for sx in (-1, 1) for sy in (-1, 1)]; copy(b, q, Matrix.Translation((-.2, .72, .17)) @ Matrix.Rotation(.5, 4, 'Z') @ Matrix.Rotation(1.57, 4, 'X')); return k.solid(-.76, -.38, .76, .38, .8).solid(-.5, .4, .1, .95, .4)


def clothes(g, p, q, items, r, sag=.18):
    """Paltar ipi: köynək, şalvar, mələfə (nazik parça)."""
    b = grp("Det_D2_" + g); p, q = V(p), V(q); L = (q - p).length; d = (q - p) / L; n = 12; at = lambda t: p.lerp(q, t) - V((0, 0, sag * 4 * t * (1 - t))); tube(b, [at(i / n) for i in range(n + 1)], .006, WHITE, 3); s = V((-d.y, d.x, 0)); x = .5
    for kd, m in items:
        w = dict(kofta=.62, salvar=.42, melefe=1.3, desmal=.45)[kd]; h = dict(kofta=.68, salvar=.95, melefe=1.15, desmal=.7)[kd]; ph = r.uniform(0, 6)
        if x + w > L - .3: break
        def P(u, t, x0=x, w0=w, h0=h, sw=.05): c = at((x0 + w0 * u) / L); return c - V((0, 0, .01 + h0 * t)) + s * sw * math.sin(u * 8 + ph) * t
        if kd == "salvar": [sheet(b, lambda u, t, o=o: P(o + u * .44 + (.03 * t if o else -.03 * t), t), 2, 3, m, (0, .3, 1, 0)) for o in (0, .54)]; sheet(b, lambda u, t: P(u, t * .3) + s * .004, 3, 1, m, (0, .3, 1, 0))
        elif kd == "kofta": sheet(b, lambda u, t: P(.18 + .64 * u, t), 4, 3, m, (0, .3, 1, 0)); [sheet(b, lambda u, t, o=o: P(o + (u * .2 - .02 if o < .5 else u * .2 + .02), .02 + .5 * t + (.1 * (1 - u) if o < .5 else .1 * u)), 1, 2, m, (0, .4, 1, 0)) for o in (0, .8)]
        else: sheet(b, P, 6, 3, m, (0, .25, 1, 0))
        [beam(b, at((x + w * u) / L) - V((0, 0, .05)), at((x + w * u) / L) + V((0, 0, .02)), .012, .02, WOOD) for u in (.15, .85)]; x += w + r.uniform(.1, .3)


def kiosk_press(g, x, y, rot, r):
    """Köhnə mətbuat köşkünün pəncərələrinə yapışdırılmış qəzet və jurnallar."""
    b = grp("Det_D2_" + g); c, s = math.cos(rot), math.sin(rot); P = lambda a, q: (x + a * c - q * s, y + a * s + q * c); C = [P(-1.5, -1.1), P(1.5, -1.1), P(1.5, 1.1), P(-1.5, 1.1)]
    for i in (1, 2, 3):
        f = Frame(C[i], C[(i + 1) % 4]); n = 3 if f.L > 2.5 else 2
        for k in range(n):
            u0, u1 = f.L * k / n + .1, f.L * (k + 1) / n - .1; u = u0 + .13
            while u < u1 - .08:
                for v in (1.18, 1.55, 1.92):
                    if r.random() < .3: continue
                    w, h = r.uniform(.18, .24), r.uniform(.26, .32); a = r.uniform(-.06, .06); q = lambda p, t, o=0: f.at(u + p * w - t * h * a, v + t * h + p * w * a, .012 + o); m = r.choice((WHITE, WHITE, NAR, "SKY", "CREAM", YEL, "PINK")); b.poly([q(-.5, -.5), q(.5, -.5), q(.5, .5), q(-.5, .5)], m, (0, r.uniform(.1, .6), 1, 0)); ink = BLACK if m in (WHITE, "CREAM", YEL) else WHITE; b.poly([q(-.42, .28, .002), q(.42, .28, .002), q(.42, .42, .002), q(-.42, .42, .002)], NAR if m == WHITE else ink)
                    b.poly([q(-.42, -.1, .002), q(.0, -.1, .002), q(.0, .2, .002), q(-.42, .2, .002)], "M_TownSeat"); [b.poly([q(.06, .14 - .09 * j, .002), q(.42, .14 - .09 * j, .002), q(.42, .17 - .09 * j, .002), q(.06, .17 - .09 * j, .002)], ink) for j in range(5)]; b.poly([q(-.42, -.4, .002), q(.4, -.4, .002), q(.4, -.16, .002), q(-.42, -.16, .002)], "STEEL")
                u += .29


def drop_prop(nm, x, y):
    """Köhnə props-u kolliziyası ilə birlikdə silir."""
    for o in list(bpy.data.objects):
        if o.name.startswith("Prop_" + nm) and abs(o.location.x - x) < .15 and abs(o.location.y - y) < .15: bpy.data.objects.remove(o); assert move_colp(x, y, 0, 0, True), nm; print("silindi:", nm); return


def lantern(g, x, y, z, r, e=74):
    """Asılan fənər: dəmir papaq, şüşə, közərən ampul (işığı bake olunur)."""
    b = grp("Dress2_" + g); rod(b, (x, y, z), (x, y, z - .16), .006, BLACK, 3); lat(b, x, y, z - .22, [(.1, 0), (.03, .05), (.02, .07)], IRON, 8); lat(b, x, y, z - .44, [(.05, 0), (.07, .02), (.07, .03)], IRON, 8); [rod(b, (x + .065 * math.cos(a), y + .065 * math.sin(a), z - .42), (x + .085 * math.cos(a), y + .085 * math.sin(a), z - .21), .005, IRON, 3) for a in (0, 1.57, 3.14, 4.71)]; lat(b, x, y, z - .41, [(.03, 0), (.045, .06), (.03, .13)], "M_TownBulb", 7, W0, True); lamp((x, y, z - .5), e)


def signs(g, items, r, v=2.62):
    """items: (divar, u, yazı); u boş deyilsə ən yaxın boş yer götürülür."""
    n = 0
    for f, u, body, m in items:
        for k in range(24):
            q = u + (k + 1) // 2 * .15 * (1 if k % 2 else -1)
            if .2 < q < f.L - .2 and flat(f, q - .06, q + .06, v + .05, v + .45, .09) and all(VIS[0].ray_cast(f.at(q, v + z, .25), f.n, 1.5)[0] is None for z in (-.15, .2)): hang_sign(grp("Det_D2_" + g), f, q, v, body, r, *m); n += 1; break
    DECO.append(f"asma lövhə {g} {n}/{len(items)}")


def asset_(kind, k, x, y, rot, z=None):
    """İçərişəhər: hazır LOD-lu model markeri (28 May-da asset())."""
    PREV.append((kind, k, x, y, gz_(x, y) if z is None else z, rot)); mark(f"Asset_{kind}_{k}", x, y, gz_(x, y) if z is None else z, math.cos(rot), math.sin(rot))


PREV = []
def asset_check(x, y, rot, L, W, name): c, s = math.cos(rot), math.sin(rot); q = [(x + a * c - d * s, y + a * s + d * c) for a, d in ((-L / 2, -W / 2), (L / 2, -W / 2), (L / 2, W / 2), (-L / 2, W / 2))]; n = len(COLP.f), len(COLP.v); solid(q, name, 0, 1.4); NEW.pop(); ASSETS.append((name, q)); cut(COLP, *n)
ASSETS = []
def cut(b, nf, nv): del b.f[nf:], b.m[nf:], b.v[nv:], b.uv[nv:], b.c[nv:]


def move_colp(x, y, dx, dy, kill=False):
    """Köhnə props kolliziyasını sürüşdürür: ortası (x, y)-də olan qutu (cbox ardıcıl 6 üz yazır); kill - silir."""
    for i in range(len(COLP.f) - 5):
        q = [j for f in COLP.f[i:i + 6] for j in f]
        if len(q) != 24 or q[-1] - q[0] != 23: continue
        c = sum((COLP.v[j] for j in q), V((0, 0, 0))) / 24
        if math.hypot(c.x - x, c.y - y) > .06: continue
        if kill:                                                                # hər üzün öz nöqtələri var: v, uv, c eyni sıradadır
            a = q[0]; del COLP.f[i:i + 6], COLP.m[i:i + 6], COLP.v[a:a + 24], COLP.uv[a:a + 24], COLP.c[a:a + 24]; COLP.f[i:] = [[j - 24 for j in f] for f in COLP.f[i:]]; return 1
        for j in q: COLP.v[j] = COLP.v[j] + V((dx, dy, 0))
        return 1
    return 0


# ================================================================ İçərişəhər
def icheri():
    fix_window("Icheri"); start("Icheri"); r = random.Random(2801); u = RU[0]; F = Frame
    u.passage(-26, 13.5, 1, 0, 2.0, -1, 3); u.passage(3, 3.4, -1, 0, 1.8, -1, 2.4); [u.passage(18, 70.5 - 2.3 - 3.4 * i, -1, 0, 1.7, -1.3, 1.3) for i in range(8)]
    NL, NR, E1, W1, Q = F((-13, -8), (-3, -8)), F((3, -8), (13, -8)), F((13, -8), (13, -25)), F((-13, -25), (-13, -8)), F((13.5, -25), (-13.5, -25)); L1, L2, L3, R1, R3f, R3k = F((-3, -8), (-3, 6.6)), F((-2.9, 10.2), (-2.9, 20.4)), F((-2.9, 20.4), (-2.9, 25.2)), F((3, 8.4), (3, -8)), F((-2.9, 25.2), (1.6, 27.2)), F((1.6, 27.2), (1.6, 40)); R4f, R4k, R5 = F((6.9, 21.6), (3.35, 13.6)), F((6.9, 28.6), (6.9, 21.6)), F((6.35, 40.2), (6.35, 28.6))
    HW, S4, KN, L1W, LW, LE, RW = F((-26, 3), (-26, 24)), F((-12, 3), (-26, 3)), F((-26, 24), (-15, 24)), F((-12, 6.6), (-12, 3)), F((-15, 24), (-15, 41)), F((-8, 40.5), (-8, 20.4)), F((-9.5, 20.2), (-9.5, 10.4)); FG, AW, KE, KI, SA, SB = F((18.5, 42.1), (-15.5, 42.1)), F((-14, 42.1), (-14, 70.5)), F((18, 70.5), (18, 42.1)), F((21.4, 70.5), (21.4, 42.1)), F((-14, 70.4), (-6.4, 70.4)), F((6.6, 70.4), (18, 70.4))
    # ---- zona 1: karantin məntəqəsi (qapının yanı), xalçaçı, çörəkxana
    put("Z1", m_billboard(r), -2.9, -12.5, .12, name="lövhə"); put("Z1", m_handcart(r, "nar"), 5.0, -12.3, .25, name="araba"); put("Z1", m_carpetpile(r), *on(NL, 5.4, .5), name="xalça")
    put("Z1", m_jars(r), *on(NL, 8.72, .5), name="küp"); put("Z1", m_crates(r, ((0, 0, 0), (.02, .02, .25), (.6, .03, 0), (.58, 0, .25), (.28, .02, .5))), *on(NR, 2.5, .4), name="yeşik"); put("Z1", m_sacks(r, 6), *on(E1, 7.55, .32), name="un"); put("Z1", m_firewood(r, .85, .7), *on(E1, 9.15, .36), name="odun")
    put("Z1", m_dumpster(r), *on(W1, 7.25, .64), name="konteyner"); put("Z1", m_boxes(r, 7), -5.35, -24.3, math.pi - .1, name="yardım"); put("Z1", m_flood(r), -4.05, -24.25, math.pi + .35, name="projektor"); lamp((-3.8, -23.4, 2.1), 88); put("Z1", m_genset(r), 2.75, -24.45, math.pi + .1, name="generator")
    d = grp("Det_D2_Z1"); tube(d, [(2.3, -24.6, gz_(2.3, -24.6) + .015)] + [(x, -24.75 + .12 * math.sin(x * 2.3), gz_(x, -24.8) + .015) for x in (1.5, .7, -.1, -.9, -1.7, -2.5, -3.3)] + [(-4.0, -24.3, gz_(-4, -24.3) + .015)], .013, BLACK, 4); shop_out(d, NL, 2.9, r)
    pr("cardboard_box_01", *on(Q, 19.95, .8)[:2], .4, g="Z1")
    posters("Z1", [NL, NR, E1, W1, Q], ["karantin", "evde", "itkin", "konsert", "karantin", "itkin", "qazi", "itkin", "su"], r)
    for x, y, a, c, n in ((-11.6, -9.6, 1.2, 1.0, 46), (10.8, -23.9, 1.6, .7, 40), (11.6, -9.2, 1.0, .9, 34), (3.9, -14.5, 2.4, .5, 40), (-10.4, -23.8, 1.6, .8, 40), (0, -16, 9, 6, 70)): leaves(d, x, y, a, c, n, r)
    papers(d, 0, -16, 11, 7, 34, r); papers(d, -4.5, -22.8, 2.2, 1.2, 12, r); bottles(d, 9.6, -21.9, 4, r); tiles(d, 1.9, -13.2, .3, 4, r); tiles(d, -8.4, -14.2, .9, 3, r); grate(d, -2.0, -20.0, 0); grate(d, 8.8, -12.0, 1.3)
    gas("Z1", NR, 3.2, r); gas("Z1", W1, 3.15, r); wires("Z1", E1, 4.0, r); wires("Z1", NL, 3.62, r); boxes_("Z1", E1, 1, r, (4.6, 6.4)); boxes_("Z1", W1, 2, r, (4.6, 7.4), "dish"); boxes_("Z1", NR, 1, r, (4.4, 8.6), "dish"); nameplate(d, E1, "12", 7.6, 2.4); nameplate(d, W1, "7", 8.35, 2.75)
    # ---- zona 2: küçə (dar: iri əşya yalnız divar dibində)
    put("Z2", m_crates(r, ((0, 0, 0), (.01, .02, .25))), *on(L1, 4.6, .35), name="yeşik L1"); put("Z2", m_jars(r, 2), *on(L1, 6.95, .5), name="küp L1"); put("Z2", m_crates(r, ((0, 0, 0), (.6, .02, 0), (.3, .02, .25))), *on(R1, 13.35, .36), name="yeşik R1"); put("Z2", m_bicycle(r), R4f.at(7.75, 0, .3).x, R4f.at(7.75, 0, .3).y, R4f.rot, tx=-.1, name="velosiped"); put("Z2", m_jars(r, 2), *on(R3f, 2.15, .45), name="küp R3")
    put("Z2", m_planter(r), *on(R3k, 5.63, .5), s=.85, name="gül qabı"); put("Z2", m_planter(r), *on(R3k, 8.55, .52), s=.85, name="gül qabı"); put("Z2", m_sacks(r, 4), *on(L2, 9.35, .4), name="kisə")
    d = grp("Det_D2_Z2")
    for f, uu, out in ((R1, 2.75, .55), (R1, 6.25, .6), (L1, 12.9, .5)): c = f.at(uu, 2.22, out); beam(d, f.at(uu, 3.12, 0), f.at(uu, 3.12, out + .04), .03, .03, IRON); beam(d, f.at(uu, 2.8, .02), f.at(uu, 3.1, out * .8), .02, .02, IRON); k = m_cage(r); copy(d, k.d, Matrix.Translation(c) @ Matrix.Scale(1.0, 4))
    banner("Z2", (-2.95, -7.2, 6.0), (2.95, -6.9, 6.1), "KARANTİN ZONASI", r, 3.6, .7); posters("Z2", [L1, R1, L2, L3, R3f, R3k, R4f, R4k, R5], ["itkin", "karantin", "evde", "konsert", "qazi", "itkin", "karantin", "su", "itkin"], r)
    for x, y, a, c, n in ((-2.5, 9.0, .5, .9, 24), (2.5, -7.0, .5, .7, 20), (-2.3, 23.4, .6, 1.4, 36), (.2, 26.0, 1.5, .5, 26), (6.0, 27.6, .7, .9, 26), (2.2, 39.2, .6, .8, 24), (6.0, 34.8, .4, 1.6, 26), (0, 2, 2.6, 8, 46), (4.4, 32, 2.2, 7, 46)): leaves(d, x, y, a, c, n, r)
    papers(d, .2, 1.5, 2.3, 8, 22, r); papers(d, 4.2, 31, 2.2, 7, 22, r); bottles(d, -2.2, 4.9, 3, r); bottles(d, 5.7, 26.6, 3, r); tiles(d, -1.2, -1.2, .1, 3, r); tiles(d, 4.9, 33.2, .4, 4, r, .27); grate(d, 1.6, -4.4, 1.57); grate(d, 2.6, 35.3, 1.57)
    gas("Z2", L1, 3.3, r); gas("Z2", R3k, 3.0, r); gas("Z2", R4f, 2.95, r); wires("Z2", R1, 3.85, r); wires("Z2", R4k, 3.55, r); wires("Z2", L3, 3.4, r); boxes_("Z2", R4k, 1, r, (3.9, 6.2)); boxes_("Z2", R3k, 1, r, (4.3, 7.6)); boxes_("Z2", R1, 1, r, (6.2, 9), "dish"); boxes_("Z2", R4f, 1, r, (4.6, 6.6), "dish"); nameplate(d, R1, "3", 10.0, 2.5); nameplate(d, R3k, "ASƏF ZEYNALLI KÜÇƏSİ", 11.0, 2.75)
    BT = (BOARD, "M_TownText"); PT = (PLATE, WHITE); signs("Z2", [(L1, 3.5, "BƏRBƏR", PT), (R1, 12.9, "QƏHVƏ", BT), (L2, 1.9, "DƏRZİ", BT), (R4f, 5.6, "MİSGƏR", BT), (R3k, 7.0, "ZƏRGƏR", PT), (R5, 7.0, "DULUSÇU", BT)], r); signs("Z1", [(NR, 3.4, "MEHMANXANA", BT), (E1, 7.8, "BAQQAL", PT)], r); signs("Z4", [(KN, 4.4, "NALBƏND", BT)], r)
    import baku; [baku.carpet(d, f, u, v, w, h, k, .07, r) for f, u, v, w, h, k in ((L1, 13.2, 3.4, 1.0, 1.0, 1), (R5, 8.2, 3.3, .8, 1.1, 2), (R4k, 5.15, 3.25, .9, 1.0, 3)) if flat(f, u - w / 2, u + w / 2, v - h, v, .09)]
    # ---- zona 4: hamam həyəti
    put("Z4", m_trellis(r), -17.2, 7.35, .04, name="talvar"); put("Z4", m_teatable(r), -17.3, 7.4, .5, name="çay süfrəsi"); lantern("Z4", -17.0, 7.5, 2.42, r); k = m_treering(r, .95); k.solid(-.6, -.6, .6, .6, 2.2); put("Z4", k, -16.35, 18.4, .3, name="ağac dibi"); asset_("tree_broad", 0, -16.35, 18.4, 2.1, .15); put("Z4", m_watertank(r), *on(KN, 4.8, .62), name="su çəni"); put("Z4", m_firewood(r, 1.4, .9), *on(S4, 8.65, .38), name="odun")
    put("Z4", m_bench(r), *on(HW, 6.6, .45), name="skamya"); put("Z4", m_jars(r, 2), *on(HW, 13.95, .5), name="küp"); put("Z4", m_bench(r, WOOD), *on(RW, 4.5, .42), name="skamya"); put("Z4", m_bicycle(r, NAR), *on(RW, 8.95, .32), s=.94, tx=-.12, name="velosiped")
    put("Z4", m_carpetrack(r, (1, 2)), *on(KN, 7.55, .55), name="xalça dirəyi"); d = grp("Det_D2_Z4"); posters("Z4", [S4, KN, HW, RW], ["karantin", "itkin", "su", "itkin"], r); gas("Z4", S4, 3.15, r); wires("Z4", KN, 3.75, r, 3.5); boxes_("Z4", S4, 1, r, (4.4, 6.0)); boxes_("Z4", S4, 1, r, (4.6, 6.2), "dish")
    for x, y, a, c, n in ((-16.5, 18.4, 3.0, 2.6, 110), (-17.2, 7.4, 2.2, 1.6, 60), (-25.2, 22.8, .9, .9, 30), (-12.8, 4.2, .8, 1.0, 26), (-18, 13, 7, 8, 60)): leaves(d, x, y, a, c, n, r, ("LEAF1", "LEAF1", "LEAF2", "OLIVE") if x == -16.5 else LV)
    papers(d, -18, 13, 6, 8, 14, r); tiles(d, -20.6, 10.6, .2, 4, r, .33); grate(d, -18.6, 13.4, 1.57)
    # ---- dalan
    put("Z4L", m_dumpster(r, True, GREEN), *on(LE, 1.98, .62), s=.94, name="konteyner"); put("Z4L", m_firewood(r, 1.3, .8), *on(LE, 9.8, .38), name="odun"); put("Z4L", m_sacks(r, 5), *on(LE, 12.5, .35), name="kisə"); put("Z4L", m_jars(r, 2), *on(LE, 14.95, .5), name="küp"); put("Z4L", m_crates(r, ((0, 0, 0), (.02, .02, .25))), *on(LW, 10.6, .36), name="yeşik")
    clothes("Z4L", (-14.95, 37.0, 4.3), (-8.05, 36.4, 4.35), (("melefe", WHITE), ("kofta", "SKY"), ("salvar", BOARD), ("kofta", NAR), ("melefe", "CREAM"), ("desmal", "MINT")), r)
    d = grp("Det_D2_Z4L"); posters("Z4L", [LW, LE], ["karantin", "itkin", "evde", "qazi", "itkin"], r); gas("Z4L", LW, 3.1, r); wires("Z4L", LE, 3.7, r); wires("Z4L", LW, 3.95, r); boxes_("Z4L", LE, 2, r, (3.9, 6.6)); boxes_("Z4L", LW, 1, r, (4.6, 6.6), "dish")
    for x, y, a, c, n in ((-14.4, 24.9, .5, .7, 26), (-8.6, 39.0, .5, .9, 24), (-8.7, 24.6, .6, 1.4, 30), (-11.6, 32, 2.8, 7, 50)): leaves(d, x, y, a, c, n, r)
    papers(d, -11.6, 32, 2.8, 7, 20, r); bottles(d, -9.2, 36.4, 5, r); tiles(d, -12.9, 27.0, .2, 3, r); grate(d, -11.5, 29.0, 0)
    # ---- zona 3, qərb: bazar cərgəsi, kvas çəni, çay süfrəsi
    put("Z3a", m_stall(r, "copper", 2.4, (CLOTH, SACK), "SUVENİR"), *on(AW, 8.0, .95), name="suvenir"); put("Z3a", m_kvass(r), -9.1, 63.7, .28, name="kvas"); put("Z3a", m_teatable(r), -6.4, 56.7, 1.1, name="çay süfrəsi"); put("Z3a", m_scooter(r), *on(AW, 16.35, .42), name="moped"); put("Z3a", m_handcart(r, "sack"), -7.3, 66.6, -.5, name="araba"); put("Z3a", m_sacks(r, 7, SACK), -7.4, 43.3, .3, name="sement"); put("Z3a", m_signpost(r, [("QIZ QALASI", 1.65), ("KARVANSARA", .35), ("HAMAM", 3.3), ("QOŞA QALA", -1.5)]), 2.0, 44.9, 0, name="yol göstərən")
    asset_("tree_cypress", 0, -7.6, 69.0, 1.0); d = grp("Det_D2_Z3a"); posters("Z3a", [AW, FG], ["konsert", "karantin", "itkin", "evde", "itkin"], r); gas("Z3a", AW, 3.5, r); wires("Z3a", AW, 3.75, r, 13); boxes_("Z3a", AW, 1, r, (4.4, 6.4)); boxes_("Z3a", AW, 1, r, (4.6, 6.6), "dish")
    for x, y, a, c, n in ((-12.6, 69.2, 1.4, .9, 40), (-7.6, 68.6, 1.6, 1.2, 46), (-8.4, 43.2, 1.6, .8, 36), (-6, 56, 7, 9, 90)): leaves(d, x, y, a, c, n, r, ("LEAF1", "LEAF2", "OLIVE") if x == -7.6 else LV)
    papers(d, -5, 55, 7, 9, 30, r); tiles(d, -5.4, 48.0, .4, 4, r, .33); tiles(d, -11.4, 53.8, .1, 3, r); grate(d, -8.8, 46.0, 0)
    # ---- zona 3, şərq: tibb çadırı, Volqa, karvansara eyvanı
    put("Z3b", m_medtent(r), 10.1, 66.9, .05, name="tibb çadırı"); lamp((10.0, 66.6, 2.2), 78); put("Z3b", m_bodybag(r), 6.75, 66.2, 1.62, name="torbalar"); put("Z3b", m_boxes(r, 6), 7.1, 64.0 - .15, .2, name="yardım")
    asset_("car", 1, 14.65, 44.75, 1.52); asset_check(14.65, 44.75, 1.52, 4.74, 1.82, "Volqa"); asset_("tree_cypress", 1, 16.1, 69.2, 0.4)
    for y in (63.1, 49.45): put("Z3b", m_planter(r), 17.45, y, .4, name="gül qabı")
    put("Z3b", m_bench(r), *on(KI, 16.9, .42), name="skamya"); put("Z3b", m_handcart(r, "melon"), KI.at(23.9, 0, .72).x, KI.at(23.9, 0, .72).y, KI.rot, name="araba"); put("Z3b", m_firewood(r, 1.5, .85), *on(KI, 7.4, .36), name="odun"); put("Z3b", m_crates(r, ((0, 0, 0), (.6, .02, 0), (.3, .02, .25))), *on(KI, 9.0, .4), name="yeşik"); put("Z3b", m_carpetpile(r), *on(KI, 12.35, .5), name="xalça"); put("Z3b", m_jars(r), *on(KI, 27.3, .55), name="küp")
    d = grp("Det_D2_Z3b"); posters("Z3b", [KI, FG, SB], ["tibb", "karantin", "itkin", "su", "itkin"], r)
    for x, y, a, c, n in ((16.1, 68.8, 1.4, 1.0, 40), (16.9, 43.0, .8, .7, 24), (19.8, 45.4, 1.2, 2.6, 30), (11, 56, 6, 10, 80)): leaves(d, x, y, a, c, n, r)
    papers(d, 10.5, 56, 6, 9, 30, r); papers(d, 9.8, 64.4, 2.5, 1.2, 12, r); bottles(d, 19.8, 58.6, 5, r); tiles(d, 8.8, 49.6, .7, 4, r, .33); grate(d, 10.6, 60.9, 0)
    finish(); preview_assets()


def shop_out(b, f, u, r):
    """Dükanın divarına söykənmiş bürülü xalçalar (qalınlığı 20 sm)."""
    import baku
    for i, (x, h) in enumerate(((0, 1.7), (.27, 1.45))): baku.carpet_roll(b, f.at(u + x, .03, .24), f.at(u + x + .03, h, .11), .1, (i + 1) % 4)


OLDP = {"Icheri": (("potted_plant_01", -11.9, -14.6, -8.82, -8.58), ("barrel_03", 12.2, -22.4, 6.75, -13.0), ("wooden_barrels_01", -12.9, 55.6, -13.35, 52.5)), "May28": (("metal_trash_can", -3.5, 8.9, 4.4, -10.9), ("fire_hydrant", 18.8, 51.8, 22.2, 51.55))}
def fix_window(key):
    """Zombi pəncərəsinin qabağında (1.3 m-dən yaxın) qalmış köhnə props-ları yaxındakı boş yerə keçirir: zombi onların içindən dırmaşırdı."""
    for nm, x, y, nx, ny in OLDP[key]:
        for o in bpy.data.objects:
            if o.name.startswith("Prop_" + nm) and abs(o.location.x - x) < .15 and abs(o.location.y - y) < .15: n = move_colp(x, y, nx - x, ny - y); o.location = (nx, ny, play.gz(nx, ny)); assert n, nm; print("köçürüldü:", nm)


def preview_assets():
    """İçərişəhər markerlərinin Blender önizləməsi (yalnız --render ilə; ixracda atılır)."""
    import sys
    P = os.environ.get("TOWN_CARS", ""); c = P + "/Resources/asset_catalog.json"
    if ("--render" not in sys.argv and "preview" not in os.environ.get("DRESS2", "")) or not os.path.exists(c): return
    by = {}; [by.setdefault(a["kind"], []).append(a) for a in json.load(open(c))["assets"]]; mats = {m["name"]: m for m in json.load(open(P + "/Art/asset_materials.json"))["materials"]}
    for kind, k, x, y, z, rot in PREV:
        l = by[kind]; a = l[((k * 2654435761) % 2 ** 32) % len(l)]; print("önizləmə:", kind, k, a["name"]); old = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=P + "/" + a["fbx"].split("Assets/", 1)[1])
        for o in [o for o in bpy.data.objects if o not in old]:
            if not o.name.split(".")[0].endswith("_LOD1"): bpy.data.objects.remove(o); continue
            o.name = "Preview_Asset"; o.matrix_world = Matrix.Translation((x, y, z - a.get("sink", 0))) @ Matrix.Rotation(rot, 4, 'Z') @ o.matrix_world
            for m in o.data.materials:
                q = mats.get(m.name.split(".")[0]); m.use_nodes = True; bs = m.node_tree.nodes.get("Principled BSDF")
                if not q or not bs: continue
                bs.inputs["Base Color"].default_value = tuple(q["color"][:3]) + (1,); f = P + "/" + q.get("albedo", "x/y").split("/", 1)[1]; bs.inputs["Roughness"].default_value = .5
                if q.get("albedo") and os.path.exists(f):
                    t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(f, check_existing=True); m.node_tree.links.new(t.outputs[0], bs.inputs["Base Color"])
                    if kind.startswith("tree"): m.node_tree.links.new(t.outputs[1], bs.inputs["Alpha"])


# ================================================================ 28 May
UG = -5.4


def may28(asset):
    """asset: may28.asset - hazır model markeri (nömrəni cars_preview() verir)."""
    fix_window("May28"); drop_prop("flood_lights", 3.4, 22.6); start("May28"); r = random.Random(2805); u = RU[0]; F = Frame
    for uu, w in ((8.5, 1.8), (12.4, 3.2)): u.passage(5, 17 - uu, -1, 0, w, -2.2, 2.4)                         # dönərxana girişləri
    for x, w in ((1.5, 3.4), (-3.7, 2.2), (6.7, 2.2)): u.passage(x, 37, 0, -1, w, -3.2, 2.6); u.passage(x, 50.5, 0, 1, w, -2.4, 2.6)      # vağzal tağları
    MF, E1, NL, NR, S1 = F((-12, -27), (-12, -7)), F((13, -7), (13, -27)), F((-12, -7), (-3.5, -7)), F((4.5, -7), (13, -7)), F((13, -27), (2, -27)); WS, ES = F((-4, -7), (-4, 17)), F((5, 17), (5, -7)); B1, B2, MN, DE, ST = F((-4, 17), (-14, 17)), F((17, 17), (5, 17)), F((-14, 17), (-14, 37)), F((17, 37), (17, 17)), F((-14, 37), (17, 37))
    HS, HN, HE, PB, PW, PE = F((12, 38), (-9, 38)), F((-9, 50), (12, 50)), F((12, 50), (12, 38)), F((23, 51), (-20, 51)), F((-20, 51), (-20, 58.6)), F((23, 58.6), (23, 51)); ME, MS, MO = F((-26.5, 26), (-26.5, -18.5), UG), F((-26.5, -18.5), (-36, -18.5), UG), F((-36, 26), (-26.5, 26), UG)
    # ---- zona 1: 28 May meydanı - dayanacaq, elan dirəyi, telefon, əczanənin qabağı, bağlı cənub çıxışı
    put("Z1", m_busstop(r), 5.35, -11.95, .04, name="dayanacaq"); put("Z1", m_adcolumn(r), -4.45, -12.1, .4, name="elan dirəyi"); put("Z1", m_payphone(r), *on(S1, 3.75, .56), name="telefon"); put("Z1", m_boxes(r, 6, "DƏRMAN"), *on(E1, 4.95, .72), name="dərman"); put("Z1", m_stretcher(r, True), 10.95, -10.75, 1.45, name="xərək")
    put("Z1", m_crates(r, ((0, 0, 0), (.02, .02, .25), (.6, .03, 0)), (BREAD, None, BREAD)), *on(E1, 15.1, .4), name="çörək yeşiyi"); put("Z1", m_barrier(r, "KARANTİN"), -5.3, -25.75, .06, name="sədd"); put("Z1", m_barrier(r, "KARANTİN"), -3.05, -26.1, -.12, name="sədd"); put("Z1", m_flood(r), -8.35, -25.9, math.pi - .5, name="projektor"); lamp((-8.0, -25.2, 2.1), 85)
    put("Z1", m_planter(r), 2.75, -13.6, .2, name="gül qabı"); put("Z1", m_planter(r), 8.2, -12.0, .9, name="gül qabı") ; put("Z1", m_luggage(r, 5), 3.9, -20.35, .4, name="çamadan"); d = grp("Dress2_Z1"); cwire(d, (-11.7, -27.3, 1.05), (1.7, -27.3, 1.05), .26, .008, 44); [put("Z1", m_hedgehog(r), x, y, 0, z=0, col=False) for x, y in ((-10.6, -28.4), (.4, -28.2))]
    d = grp("Det_D2_Z1"); tape(d, (-4.2, -25.85, 1.0), (-4.12, -26.0, 1.0), r); tape(d, (10.0, -11.7, .85), (12.6, -12.3, 1.0), r) ; posters("Z1", [E1, S1, MF, NL, NR], ["karantin", "itkin", "evde", "konsert", "itkin", "karantin", "su", "qazi", "itkin"], r)
    for x, y, a, c, n in ((-11.0, -26.0, .9, .8, 30), (12.2, -26.2, .8, .7, 26), (5.4, -11.4, 1.7, .7, 44), (12.2, -18.0, .6, 1.4, 34), (-4.4, -12.2, 1.4, 1.3, 40), (4.6, -17.2, 2.4, 2.0, 40), (.5, -17, 11, 9, 80)): leaves(d, x, y, a, c, n, r)
    papers(d, .5, -17, 11, 9, 40, r); papers(d, 4.6, -18.9, 1.8, .8, 12, r); papers(d, -5, -25, 3, 1.2, 10, r); bottles(d, 6.4, -10.4, 4, r); bottles(d, -10.8, -23.6, 3, r); tiles(d, 8.6, -17.8, .2, 4, r); tiles(d, -9.2, -14.6, 0, 3, r); grate(d, -2.6, -18.0, 1.57); grate(d, 3.2, -15.6, 1.57); grate(d, 7.0, -21.0, 0); kiosk_press("Z1", 4.6, -17.2, .25, r)
    wires("Z1", E1, 4.5, r); wires("Z1", S1, 3.6, r); gas("Z1", S1, 3.75, r); gas("Z1", E1, 3.7, r); boxes_("Z1", E1, 2, r, (5.6, 9)); boxes_("Z1", S1, 1, r, (5.4, 9)); boxes_("Z1", NR, 1, r, (5.4, 7.4)); boxes_("Z1", E1, 1, r, (9, 13), "dish"); nameplate(d, E1, "14", 7.7, 2.7); nameplate(d, S1, "9", 5.4, 2.6)
    # ---- zona 2: Vağzal küçəsi (dar: yerdə yalnız nazik zibil)
    clothes("Z2", (-3.95, 7.4, 5.0), (4.95, 7.0, 5.1), (("kofta", "CREAM"), ("melefe", "SKY"), ("salvar", BLACK), ("kofta", WHITE), ("desmal", "PINK"), ("melefe", WHITE)), r)
    d = grp("Det_D2_Z2"); banner("Z2", (-3.95, 1.9, 5.6), (4.95, 2.2, 5.7), "KARANTİN ZONASI", r, 4.6, .8); banner("Z2", (-3.95, 12.9, 5.3), (4.95, 12.5, 5.4), "MASKASIZ KEÇİD QADAĞANDIR", r, 5.0, .75, YEL, BLACK); posters("Z2", [WS, ES], ["karantin", "itkin", "evde", "konsert", "itkin", "su", "qazi"], r)
    for x, y, a, c, n in ((-3.4, -6.2, .4, .6, 16), (-3.3, 6.6, .5, 1.2, 26), (4.4, -4.4, .5, 1.6, 30), (4.4, 11.0, .5, 1.4, 26), (1.6, 6.2, 1.9, 2.6, 50), (.5, 5, 4, 11, 80)): leaves(d, x, y, a, c, n, r)
    papers(d, .5, 5, 4, 11, 40, r); papers(d, -3.0, .4, .8, 1.4, 8, r); bottles(d, 4.0, 1.9, 4, r); bottles(d, -3.3, 12.8, 3, r); tiles(d, -3.0, 2.8, 0, 3, r, .27); tiles(d, 4.0, -5.0, .1, 3, r, .27); grate(d, -1.7, -5.0, 1.57); grate(d, 2.7, 8.8, 1.57); grate(d, -1.7, 11.4, 1.57)
    PT, RT, YT = (PLATE, WHITE), (NAR, WHITE), (YEL, BLACK); signs("Z2", [(WS, 13.9, "FOTO", RT), (WS, 19.8, "BƏRBƏR", PT), (ES, 4.0, "SAAT USTASI", (BOARD, "M_TownText")), (ES, 11.1, "TELEFON", YT), (ES, 17.6, "VALYUTA", (GREEN, WHITE))], r, 2.75); signs("Z1", [(E1, 5.9, "APTEK", (GREEN, WHITE)), (E1, 11.0, "OPTİKA", PT), (S1, 5.6, "ÇİLİNGƏR", (BOARD, "M_TownText"))], r, 2.75); signs("Z3", [(B2, 4.2, "MEHMANXANA", RT), (DE, 9.0, "ANBAR", YT), (B1, 7.8, "NOTARİUS", PT)], r, 2.75)
    wires("Z2", WS, 4.0, r); wires("Z2", ES, 3.75, r); gas("Z2", WS, 3.7, r); gas("Z2", ES, 4.05, r); boxes_("Z2", WS, 3, r, (5.2, 9)); boxes_("Z2", ES, 2, r, (5.2, 8)); boxes_("Z2", WS, 1, r, (9, 12.4), "dish"); nameplate(d, WS, "21", 5.7, 2.6); nameplate(d, ES, "18", 19.3, 2.6)
    # ---- zona 3: vağzal meydanı
    put("Z3", m_kvass(r), 8.1, 32.0, .3, name="kvas"); put("Z3", m_flood(r), 3.75, 22.9, -2.5, name="projektor"); put("Z3", m_flood(r, 1), 5.6, 23.55, 2.7, name="projektor"); put("Z3", m_genset(r), 4.75, 23.7, .2, name="generator"); put("Z3", m_desk(r), 3.35, 25.6, .08, name="masa"); put("Z3", m_signpost(r, [("VAĞZAL", 1.4), ("METRO", 3.0), ("28 MAY MEYDANI", -1.6)]), -2.55, 20.35, 0, name="yol göstərən"); put("Z3", m_bodybag(r), *on(B2, 5.7, 1.15), name="torbalar"); put("Z3", m_boxes(r, 7), *on(DE, 16.2, .8), name="yardım"); put("Z3", m_dumpster(r), *on(MN, 16.0, .66), name="konteyner"); put("Z3", m_luggage(r, 5), -3.95, 30.3, .5, name="çamadan")
    put("Z3", m_planter(r), *on(DE, 5.3, .6), name="gül qabı"); put("Z3", m_planter(r), *on(DE, 7.95, .6), name="gül qabı"); put("Z3", m_barrier(r, "KEÇİD YOXDUR"), -3.6, 33.6, .1, name="sədd"); put("Z3", m_barrier(r), 3.55, 31.55, 1.45, name="sədd"); put("Z3", m_bench(r), -9.4, 25.75, math.pi + .05, name="skamya"); put("Z3", m_treering(r, .62), -10.45, 26.85, .3, name="ağac dibi")
    asset("tree_pine", 0, -10.45, 26.85, .7, .12); asset("tree_cypress", 0, .15, -32.6, .3, 0); asset("tree_cypress", 1, -10.2, -33.4, 1.2, 0)
    d = grp("Det_D2_Z3"); posters("Z3", [B1, B2, MN, DE, ST], ["tibb", "karantin", "itkin", "evde", "itkin", "konsert", "qazi", "su", "itkin"], r); pr("cardboard_box_01", *on(DE, 15.3, .45)[:2], .4, g="Z3"); pr("cardboard_box_01", *on(DE, 15.15, .98)[:2], 1.9, g="Z3")
    for x, y, a, c, n in ((-6.6, 27.4, 3.4, 3.0, 110), (-13.2, 36.2, .8, .6, 26), (15.8, 30.6, 1.0, 2.2, 44), (12.0, 18.0, 1.8, .7, 30), (1.5, 27, 14, 9, 90)): leaves(d, x, y, a, c, n, r)
    papers(d, 1.5, 27, 14, 9, 44, r); papers(d, 12.6, 21.4, 2.2, 1.6, 12, r); bottles(d, 14.0, 29.6, 4, r); bottles(d, -12.6, 31.4, 3, r); tiles(d, -4.0, 25.4, .2, 4, r); tiles(d, 10.6, 30.0, .1, 4, r); grate(d, 3.8, 26.6, 0); grate(d, -11.0, 21.8, 0); tube(d, [(x, 22.9 + .15 * math.sin(x), gz_(x, 22.9) + .016) for x in (3.9, 5.0, 6.2, 7.4)] + [(8.6, 21.9, .016), (10.4, 20.9, .016), (11.8, 20.6, .016)], .013, BLACK, 4)
    wires("Z3", MN, 4.4, r); wires("Z3", DE, 3.95, r); gas("Z3", B2, 3.7, r); gas("Z3", DE, 3.6, r); boxes_("Z3", DE, 2, r, (6, 10)); boxes_("Z3", B2, 1, r, (5.4, 9)); boxes_("Z3", DE, 1, r, (9, 12.6), "dish"); nameplate(d, B2, "2", 7.6, 2.6)
    # ---- zal və perron
    [put("H", m_stretcher(r, i != 1), x, 43.95, 1.571 + .03 * i, name="çarpayı") for i, x in enumerate((-4.45, -3.5, -2.55))]; put("H", m_drip(r), -4.0, 45.25, 2.0, name="damcı"); put("H", m_drip(r), -3.05, 45.2, 1.2, name="damcı"); put("H", m_screen(r), -4.2, 42.35, .06, name="pərdə"); put("H", m_desk(r, "QEYDİYYAT"), -1.45, 40.75, .1, name="masa"); [pr("plastic_monobloc_chair_01", x, y, a, tris=900, tilt=t, g="H") for x, y, a, t in ((5.0, 47.9, 1.1, (0, 0)), (4.15, 48.75, 2.4, (1.45, 0)), (-7.9, 38.8, .4, (0, 0)))]; put("H", m_ticket(r), *on(HN, 7.05, .32), name="bilet avtomatı"); put("H", m_ticket(r, "KART"), *on(HN, 8.05, .32), name="bilet avtomatı"); [put("H", m_post(r), x, y, name="dirək") for x, y in ((-5.75, 38.75), (-5.5, 40.4))]; k = m_mattress(r); k.solid(-.95, -.42, .95, .42, .3); put("H", k, 10.85, 45.7, .05, name="döşək"); k = m_mattress(r, PLATE); k.solid(-.95, -.42, .95, .42, .3); put("H", k, 10.9, 44.45, math.pi - .06, name="döşək"); put("H", m_luggage(r, 3), 8.05, 45.4, 1.3, name="çamadan"); put("H", m_luggage(r, 5), -1.4, 47.4, .5, name="çamadan")
    d = grp("Det_D2_H"); tape(d, (-5.75, 38.75, .98), (-5.5, 40.4, .98), r, .12); posters("H", [HE, HN, HS, F((-9, 38), (-9, 50))], ["karantin", "itkin", "evde", "itkin", "itkin"], r); papers(d, 1.5, 44, 9, 5, 34, r, 0); papers(d, -6.6, 42, 1.0, 3, 12, r, 0); bottles(d, 9.8, 44.9, 4, r, 0); leaves(d, 1.5, 38.8, 3, .7, 30, r, LV, 0)
    put("P", m_stall(r, "books", 2.4, (PAINT, SACK), "QƏZET-JURNAL"), *on(PB, 12.75, .82), name="qəzet"); put("P", m_ticket(r), *on(PB, 18.62, .32), name="bilet avtomatı"); put("P", m_luggage(r, 5), -7.05, 57.6, 3.0, name="çamadan"); put("P", m_boxes(r, 7, "POÇT"), 13.5, 57.45, .1, name="poçt"); put("P", m_dumpster(r, False), *on(PE, 1.0, .66), name="konteyner"); put("P", m_bench(r), *on(PW, 6.35, .45), name="skamya"); put("P", m_stretcher(r, True), 4.6, 57.35, .08, name="xərək"); banner("P", (-12.4, 51.05, 4.25), (-12.4, 58.3, 4.1), "SON QATAR GETDİ", r, 3.6, .7); banner("P", (9.9, 51.05, 4.25), (9.9, 58.3, 4.1), "PERRON BAĞLIDIR", r, 3.6, .7, YEL, BLACK)
    d = grp("Det_D2_P"); posters("P", [PB, PW, PE], ["karantin", "itkin", "konsert", "evde", "itkin", "su"], r); papers(d, 1.5, 54.6, 20, 3.4, 44, r, 0); leaves(d, 1.5, 58.0, 20, .4, 60, r, LV, 0); leaves(d, -18.8, 57.6, .9, .7, 26, r, LV, 0); bottles(d, 10.2, 53.6, 4, r, 0)
    # ---- metro: gizlənənlərin düşərgəsi
    put("M", m_pup(r), -34.75, -4.15, 1.5, name="çadır"); put("M", m_pup(r, PLATE), -34.8, 4.85, 1.62, name="çadır"); put("M", m_boxes(r, 6, "SU"), -34.85, -.55, 1.5, name="su qutuları"); k = m_mattress(r); k.solid(-.95, -.42, .95, .42, .3); put("M", k, -34.95, 1.2, 1.52, name="döşək") ; k = m_mattress(r, PAINT); k.solid(-.95, -.42, .95, .42, .3); put("M", k, -35.3, -13.4, 1.6, name="döşək"); k = m_mattress(r, CLOTH); k.solid(-.95, -.42, .95, .42, .3); put("M", k, -34.3, -13.75, 1.5, name="döşək"); put("M", m_luggage(r, 5), -34.95, -7.6, 1.4, name="çamadan"); put("M", m_luggage(r, 3), -34.7, 18.9, 1.7, name="çamadan")
    clothes("M", (-34.0, -10.45, UG + 2.25), (-34.0, -6.85, UG + 2.25), (("kofta", "SKY"), ("salvar", "OLIVE"), ("desmal", WHITE), ("kofta", "PINK")), r); clothes("M", (-34.0, -1.45, UG + 2.3), (-34.0, 2.15, UG + 2.3), (("melefe", "CREAM"), ("kofta", NAR), ("salvar", PLATE)), r)
    d = grp("Det_D2_M"); [poster(d, F((-33.62, y - .5), (-33.62, y + .5), UG), .5, 1.25 + .1 * (i % 2), kd, r) for i, (y, kd) in enumerate(((-15.4, "karantin"), (-10.9, "itkin"), (-1.9, "su"), (2.6, "evde"), (11.6, "itkin"), (16.1, "karantin")))]; papers(d, -31.5, 3, 4, 20, 50, r, UG); bottles(d, -33.6, -5.6, 4, r, UG); bottles(d, -33.9, 1.0, 5, r, UG); bottles(d, -34.4, -14.2, 3, r, UG); lamp((-34.4, -2.3, UG + .6), 40); lat(d, -34.4, -2.3, UG, [(.07, 0), (.08, .02), (.04, .05), (.04, .07)], RAILM, 8, W0); lat(d, -34.4, -2.3, UG + .07, [(.05, 0), (.055, .1), (.03, .13)], "M_TownBulb", 8, W0, True); tube(d, [(-34.4 + .06 * math.cos(a), -2.3, UG + .2 + .06 * math.sin(a)) for a in (0, .8, 1.57, 2.3, 3.14)], .004, RAILM, 3)
    finish()



# ================================================================ yoxlama (xəritə qurulandan sonra)
def check(new, old, key):
    """python3 dress2.py --check yeni.blend köhnə.blend Icheri|May28 (yanlarında _play.json): marker və yerlər dəyişməyib; yeni kolliziya qaydalara düşmür;
       pəncərə qabağı açıqdır; doğulma nöqtəsindən bütün yol, avtomat və pəncərələrə çatmaq olur; yeni əşya dar cib yaratmır."""
    J, O = (json.load(open(f[:-6] + "_play.json")) for f in (new, old)); key_ = lambda l: [q for q in l if not str(q[0]).startswith("Asset_")]
    for k in ("zones", "bars", "places", "dry"): assert J[k] == O[k], k
    assert key_(J["marks"]) == key_(O["marks"]), "marks"; na, oa = ([tuple(q[:3]) for q in D["marks"] if q[0].startswith("Asset_")] for D in (J, O)); assert all(q in na for q in oa), "köhnə Asset_ itib"; assert len(na) - len(oa) <= 6
    def cols(f):
        bpy.ops.wm.open_mainfile(filepath=f); r = {}
        for n in ("COL_World", "COL_Props"): o = bpy.data.objects[n]; r[n] = ([v.co.copy() for v in o.data.vertices], [tuple(p.vertices) for p in o.data.polygons])
        g = [(o.name, len(o.data.polygons)) for o in bpy.data.objects if o.name.startswith("Ground_")]; return r, g
    A, ga = cols(old); B, gb = cols(new); cat = {}; import re
    for a in json.load(open(os.environ["TOWN_CARS"] + "/Resources/asset_catalog.json"))["assets"]: cat.setdefault(a["kind"], []).append(a)
    def assets(D):
        out = []
        for n, x, y, z, fx, fy in D["marks"]:
            m = re.match(r"Asset_(.+)_(\d+)$", n)
            if not m or m[1] == "bush": continue
            l = cat.get(m[1]) or cat[m[1].replace("_burnt", "")]; q = l[(int(m[2]) * 2654435761) % 2 ** 32 % len(l)]; L, W, H = (.7, .7, 3.2) if m[1].startswith("tree") else q["bounds"]; d = V((fx, fy, 0)).normalized(); t = V((-d.y, d.x, 0)); c = V((x, y, z)); out.append(([c + d * a * L / 2 + t * b * W / 2 + V((0, 0, h * H)) for h in (0, 1) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 6, 7)]))
        return out
    def tree(C, D):
        v, f = [], []
        for a, b in [C["COL_World"], C["COL_Props"]] + assets(D): k = len(v); v += a; f += [tuple(k + i for i in p) for p in b]
        return BVHTree.FromPolygons(v, f)
    TA, TB = tree(A, O), tree(B, J); play.GZ[0] = None
    if key == "May28": import may28 as m28; play.GZ[0] = m28.gz28
    RUL = Rules([tuple(m) for m in J["marks"]], J["places"], J["bars"], key); s0 = {tuple(round(c, 2) for c in A["COL_Props"][0][i]) for p in A["COL_Props"][1] for i in p}; bad = []
    for p in B["COL_Props"][1]:                                              # yalnız yeni üzlər
        q = [B["COL_Props"][0][i] for i in p]
        if all(tuple(round(c, 2) for c in v) in s0 for v in q): continue
        c = sum(q, V((0, 0, 0))) / len(q)
        for v in q + [c] + [(a + b) / 2 for a, b in zip(q, q[1:] + q[:1])]:
            w = RUL.why(v.x, v.y, -.02)
            if w and not w.startswith("əşya canlı"): bad.append((w, round(v.x, 2), round(v.y, 2)))
    assert not bad, sorted(set(bad))[:12]; win = []
    for n, p in J["places"].items():
        if not n.startswith("I_Win"): continue
        f = V((p[3], p[4], 0)); t = V((-f.y, f.x, 0)); b = V(p[:3])
        for s in (-.55, 0, .55):
            for h in (.4, .8, 1.3, 1.7):
                q = TB.ray_cast(b + t * s + f * .06 + V((0, 0, h)), f, 2.5)
                if q[0] is not None: win.append((n, round(q[3], 2), h, round(q[0].x, 2), round(q[0].y, 2)))
    st = .25; D = [V((math.cos(a), math.sin(a), 0)) for a in [i * math.pi / 6 for i in range(12)]]
    def flood(T, R):
        ok = {}
        def free(i, j):
            if (i, j) not in ok:
                x, y = i * st, j * st; z = play.gz(x, y); up = T.ray_cast(V((x, y, z + 1.3)), V((0, 0, -1)), 1.0); ok[i, j] = (up[0] is None or up[0].z - z < .34) and all(T.ray_cast(V((x, y, z + h)), d, R)[0] is None for h in (.42, 1.1) for d in D)
            return ok[i, j]
        s = next(m for m in J["marks"] if m[0] == "PlayerSpawn_1"); q = [(round(s[1] / st), round(s[2] / st))]; seen = set(q)
        while q:
            i, j = q.pop()
            for a, b in ((i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)):
                if (a, b) not in seen and abs(a * st) < 45 and -35 < b * st < 75 and free(a, b): seen.add((a, b)); q.append((a, b))
        return seen
    FA, FB = flood(TA, .4), flood(TB, .4); lost = [(i * st, j * st) for i, j in FA - FB]; tr = tree({"COL_World": ([], []), "COL_Props": B["COL_Props"]}, J); far = [p for p in lost if tr.find_nearest(V((p[0], p[1], play.gz(*p) + .4)), .62)[0] is None]
    near = lambda x, y, S, d=.5: any((round(x / st) + a, round(y / st) + b) in S for a in range(-2, 3) for b in range(-2, 3)); miss = [m[0] for m in J["marks"] if m[0].startswith(("Route", "Loop", "ZombieSpawn", "Extraction", "BossSpawn")) and "Train" not in m[0] and near(m[1], m[2], FA) and not near(m[1], m[2], FB)] + [n for n, p in J["places"].items() if near(p[0] + p[3] * .9, p[1] + p[4] * .9, FA) and not near(p[0] + p[3] * .9, p[1] + p[4] * .9, FB)]
    print("YOXLAMA", key, "| gəzilən sahə m2:", round(len(FA) * st * st), "->", round(len(FB) * st * st), "| əlçatmaz:", miss, "| ciblər m2:", round(len(far) * st * st, 1), {k: n for k, n in sorted(((k, sum(1 for p in far if (round(p[0] / 2) * 2, round(p[1] / 2) * 2) == k)) for k in {(round(p[0] / 2) * 2, round(p[1] / 2) * 2) for p in far}), key=lambda q: -q[1])[:12]}, "| pəncərə qabağı:", sorted({(w[0], w[1]) for w in win if w[1] < 2.45}), "| yeni Asset_:", sorted(set(q[0] for q in na) - set(q[0] for q in oa))); assert not miss


if __name__ == "__main__":
    # python3 dress2.py --palette <Assets>: palitra teksturaları + Models/Town/props.json-a yazı
    import sys
    if "--check" in sys.argv: check(*sys.argv[sys.argv.index("--check") + 1:][:3]); sys.exit(0)
    A = sys.argv[sys.argv.index("--palette") + 1]; palette(A + "/Art/Town"); f = A + "/Models/Town/props.json"; J = json.load(open(f)); J["props"] = [p for p in J["props"] if p["name"] != PAL] + [dict(name=PAL, a=PAL + "_A", n="", m=PAL + "_M", cut=False)]; json.dump(J, open(f, "w"), indent=1); print("palitra:", len(SW), "rəng, props.json", len(J["props"]))
