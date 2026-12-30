"""Karantin Azərbaycan - "Town" üslublu şəhər dəsti (bpy). 1 vahid = 1 m, Z yuxarı.
Köhnə generatorda divar düz səth + bir tekstura idi ("kağız" kimi görünürdü). Burada:
  - divarın qalınlığı var; pəncərə/qapı dərindir, kənarı daş haşiyəli, altlığı çıxıntılıdır;
  - küncdə növbəli daşlar (quoin), aşağıda kürsü, yuxarıda karniz; dağılmış yerdə kənar pillə-pillə sınır, içindən çınqıl görünür;
  - hər nöqtənin rəngi: R suvaq payı, G çirk/his, B sonradan AO, A yanıq. Şeyder (BQ/TownWall) suvaqla daşı bununla qarışdırır.
"""
import math, random
import bpy
from mathutils import Vector, noise

V = Vector


def fbm(x, y, z=0.0, o=4):
    return noise.fractal(V((x, y, z)), 0.9, 2.1, o) * 0.6


def clamp(x, a=0.0, b=1.0): return a if x < a else b if x > b else x
def sstep(a, b, x): t = clamp((x - a) / (b - a)); return t * t * (3 - 2 * t)


class Buf:
    """Material üzrə poliqon toplayıcısı -> bir obyekt."""
    def __init__(self, name): self.name = name; self.v = []; self.f = []; self.uv = []; self.c = []; self.m = []; self.mats = []

    def mi(self, m):
        if m not in self.mats: self.mats.append(m)
        return self.mats.index(m)

    def poly(self, pts, mat, col=(0, 0, 1, 0), uv=None, shift=(0, 0)):
        """pts saat əqrəbinin əksinə (xaricdən baxanda). col: bir rəng və ya hər nöqtə üçün siyahı."""
        pts = [V(p) for p in pts]; b = len(self.v); self.v += pts; self.f.append(list(range(b, b + len(pts)))); self.m.append(self.mi(mat))
        if uv is None:
            n = V((0, 0, 0))
            for i in range(len(pts)): n += (pts[i] - pts[0]).cross(pts[(i + 1) % len(pts)] - pts[0])
            n = n.normalized() if n.length > 1e-9 else V((0, 0, 1))
            if abs(n.z) > 0.75: uv = [(p.x + shift[0], p.y + shift[1]) for p in pts]
            else:
                t = V((-n.y, n.x, 0)).normalized(); uv = [(p.dot(t) + shift[0], p.z + shift[1]) for p in pts]
        self.uv += [tuple(q) for q in uv]
        self.c += list(col) if isinstance(col[0], (tuple, list)) else [tuple(col)] * len(pts)

    def build(self, smooth=35, merge=True):
        me = bpy.data.meshes.new(self.name); me.from_pydata([tuple(p) for p in self.v], [], self.f)
        for m in self.mats: me.materials.append(bpy.data.materials.get(m) or bpy.data.materials.new(m))
        me.polygons.foreach_set("material_index", self.m)
        ul = me.uv_layers.new(name="UVMap"); ul.data.foreach_set("uv", [x for q in self.uv for x in q])
        ca = me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER'); ca.data.foreach_set("color", [clamp(x) for q in self.c for x in (q if len(q) == 4 else (*q, 0))])
        ob = bpy.data.objects.new(self.name, me); bpy.context.scene.collection.objects.link(ob)
        if merge:
            import bmesh
            bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0008)
            bmesh.ops.dissolve_degenerate(bm, dist=0.0005, edges=bm.edges); bm.to_mesh(me); bm.free()
        for p in me.polygons: p.use_smooth = True
        me.set_sharp_from_angle(angle=math.radians(smooth)); me.update()
        return ob


def backs(b, n0):
    """n0-cı üzdən sonrakıların arxa üzünü də əlavə edir: hər iki tərəfindən baxılan pəncərə üçün (çayxana, dağılmış ev)."""
    k = 0; S = []
    for q in b.f: S.append(k); k += len(q)
    for i in range(n0, len(b.f)):
        if "Glass" in b.mats[b.m[i]]: continue
        q, s = b.f[i], S[i]; b.f.append(q[::-1]); b.m.append(b.m[i]); b.uv += b.uv[s:s + len(q)][::-1]; b.c += b.c[s:s + len(q)][::-1]


# ================================================================ daş blok
def block(b, c, size, rot=0.0, mat="M_TownTrim", ch=0.02, jit=0.012, rnd=random, col=(0, 0.25, 1, 0), tilt=(0, 0), skip=()):
    """Küncləri yonulmuş, bir az əyri daş. c = mərkəz, size = (x, y, z). skip: '-x','+x','-y','+y','-z','+z' (görünməyən üz)."""
    hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2; ch = min(ch, hx * 0.45, hy * 0.45, hz * 0.45)
    ca, sa = math.cos(rot), math.sin(rot); tx, ty = tilt
    J = {(sx, sy, sz): V((rnd.uniform(-jit, jit), rnd.uniform(-jit, jit), rnd.uniform(-jit, jit) * 0.6)) for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)}

    def P(sx, sy, sz, ax):
        x, y, z = sx * hx, sy * hy, sz * hz
        if ax != 0: x -= sx * ch
        if ax != 1: y -= sy * ch
        if ax != 2: z -= sz * ch
        p = V((x, y, z)) + J[(sx, sy, sz)]
        y2 = p.y * math.cos(tx) - p.z * math.sin(tx); z2 = p.y * math.sin(tx) + p.z * math.cos(tx); p = V((p.x, y2, z2))
        x2 = p.x * math.cos(ty) + p.z * math.sin(ty); z2 = -p.x * math.sin(ty) + p.z * math.cos(ty); p = V((x2, p.y, z2))
        return V((p.x * ca - p.y * sa + c[0], p.x * sa + p.y * ca + c[1], p.z + c[2]))
    sh = (rnd.uniform(0, 3), rnd.uniform(0, 3)); k = rnd.uniform(-0.12, 0.12); co = (col[0], clamp(col[1] + k), col[2], col[3] if len(col) > 3 else 0)
    edge = (co[0], clamp(co[1] - 0.12), 1, co[3])
    for ax, nm in ((0, 'x'), (1, 'y'), (2, 'z')):
        for s in (-1, 1):
            if ('-' if s < 0 else '+') + nm in skip: continue
            o = [a for a in (0, 1, 2) if a != ax]; q = []
            for (p, r) in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                k3 = [0, 0, 0]; k3[ax] = s; k3[o[0]] = p; k3[o[1]] = r; q.append(P(*k3, ax))
            if (s > 0) == (ax == 1): q.reverse()
            b.poly(q, mat, co, shift=sh)
    for ax in (0, 1, 2):                                                  # haşiyələr
        o = [a for a in (0, 1, 2) if a != ax]
        for p in (-1, 1):
            for r in (-1, 1):
                nm = ('-' if p < 0 else '+') + 'xyz'[o[0]], ('-' if r < 0 else '+') + 'xyz'[o[1]]
                if nm[0] in skip or nm[1] in skip: continue
                def K(t, a):
                    k3 = [0, 0, 0]; k3[ax] = t; k3[o[0]] = p; k3[o[1]] = r; return P(*k3, a)
                q = [K(-1, o[0]), K(1, o[0]), K(1, o[1]), K(-1, o[1])]
                if (p * r > 0) == (ax != 1): q.reverse()
                b.poly(q, mat, edge, shift=sh)
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                if any(n in skip for n in (('-' if sx < 0 else '+') + 'x', ('-' if sy < 0 else '+') + 'y', ('-' if sz < 0 else '+') + 'z')): continue
                q = [P(sx, sy, sz, 0), P(sx, sy, sz, 1), P(sx, sy, sz, 2)]
                if sx * sy * sz < 0: q.reverse()
                b.poly(q, mat, edge, shift=sh)


def beam(b, p, q, w=0.1, h=0.12, mat="M_TownWood", col=(0, 0.3, 1, 0), rnd=random):
    """İki nöqtə arasında tir."""
    p, q = V(p), V(q); d = q - p; L = d.length; d.normalize()
    s = d.cross(V((0, 0, 1))); s = s.normalized() if s.length > 0.05 else V((1, 0, 0)); u = s.cross(d); sh = rnd.uniform(0, 5)
    R = [p + s * a * w / 2 + u * c * h / 2 for a, c in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; Q = [r + d * L for r in R]
    per = [0, w, w + h, 2 * w + h, 2 * w + 2 * h]
    for i in range(4):
        j = (i + 1) % 4
        b.poly([R[i], Q[i], Q[j], R[j]], mat, col, uv=[(per[i] + sh, sh), (per[i] + sh, sh + L), (per[i + 1] + sh, sh + L), (per[i + 1] + sh, sh)])
    b.poly(R, mat, col); b.poly(Q[::-1], mat, col)


def tube(b, pts, r=0.02, mat="M_TownIron", n=5, col=(0, 0.2, 1, 0)):
    pts = [V(p) for p in pts]; rings = []; o = None
    for i, p in enumerate(pts):                                              # kəsik əvvəlki halqadan daşınır: dirsəkdə boru burulub sıxılmır
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized(); s = o - d * o.dot(d) if o else d.cross(V((0, 0, 1))); s = s.normalized() if s.length > 0.05 else d.orthogonal().normalized(); o = s; u = s.cross(d)
        rings.append([p + (s * math.cos(a) + u * math.sin(a)) * r for a in (2 * math.pi * k / n for k in range(n))])
    for i in range(len(rings) - 1):
        for k in range(n): b.poly([rings[i][k], rings[i + 1][k], rings[i + 1][(k + 1) % n], rings[i][(k + 1) % n]], mat, col)


# ================================================================ divar
class Frame:
    """Divarın yerli koordinatı: u boyu, v yuxarı, n xaricə. p0 -> p1 istiqamətində gedəndə xaric sağ tərəfdədir."""
    def __init__(self, p0, p1, z0=0.0):
        self.o = V((p0[0], p0[1], z0)); d = V((p1[0] - p0[0], p1[1] - p0[1], 0)); self.L = d.length; self.d = d.normalized(); self.n = V((self.d.y, -self.d.x, 0)); self.rot = math.atan2(self.d.y, self.d.x)
    def at(self, u, v, out=0.0): return self.o + self.d * u + self.n * out + V((0, 0, v))


def lines(a, b, must, step, rnd):
    xs = sorted({round(x, 4) for x in [a, b, *must] if a - 1e-6 <= x <= b + 1e-6}); out = [xs[0]]
    for x in xs[1:]:
        g = x - out[-1]
        if g < 1e-3: continue
        k = max(1, round(g / step)); s = out[-1]
        out += [s + g * i / k + (rnd.uniform(-0.12, 0.12) * g / k if i < k else 0) for i in range(1, k + 1)]
    return out


def wall(b, fr, H, ops=(), t=0.5, mat="M_TownWall", back="M_TownPlasterIn", top=None, holes=(), plaster=0.4, dirt=0.35, soot=(), seed=0, step=0.7, core="M_TownCore", bulge=0.02, uvs=None):
    """ops: dict(u, w, v, h, arch=0). top(u) -> hündürlük (dağılmış). holes: (u, v, ru, rv). soot: (u, v, r) - üstündən his qalxan ocaq."""
    rnd = random.Random(seed); sh = uvs or (rnd.uniform(0, 9), rnd.uniform(0, 9)); ruined = top is not None or holes
    if mat == "M_TownAblaq": sh = (sh[0], 0.0)                          # zolaqlar bütün binada eyni hündürlükdə
    st = 0.36 if ruined else step
    U = lines(0, fr.L, [x for o in ops for x in (o['u'], o['u'] + o['w'])], st, rnd); W = lines(0, H, [x for o in ops for x in (o['v'], o['v'] + o['h'])], st * 0.8 if ruined else st, rnd)
    nu, nv = len(U) - 1, len(W) - 1
    gone = [[False] * nv for _ in range(nu)]; solid = [[True] * nv for _ in range(nu)]
    for i in range(nu):
        for j in range(nv):
            u, v = (U[i] + U[i + 1]) / 2, (W[j] + W[j + 1]) / 2
            if any(o['u'] < u < o['u'] + o['w'] and o['v'] < v < o['v'] + o['h'] for o in ops): solid[i][j] = False
            if top is not None and v > top(u) + fbm(u * 1.3, v * 1.3, seed + 5) * 0.5: solid[i][j] = False; gone[i][j] = True
            for (hu, hv, ru, rv) in holes:
                if ((u - hu) / ru) ** 2 + ((v - hv) / rv) ** 2 < 1 + fbm(u * 1.7, v * 1.7, seed + 9) * 0.9: solid[i][j] = False; gone[i][j] = True
    cell = lambda i, j: 0 <= i < nu and 0 <= j < nv and solid[i][j]
    lost = lambda i, j: 0 <= i < nu and 0 <= j < nv and gone[i][j]
    F, B, C = {}, {}, {}
    for i, u in enumerate(U):
        for j, v in enumerate(W):
            near = lost(i, j) or lost(i - 1, j) or lost(i, j - 1) or lost(i - 1, j - 1); ju = jv = jo = 0.0
            if near:
                ju = rnd.uniform(-0.13, 0.13) if 0 < i < nu else 0; jv = rnd.uniform(-0.1, 0.1) if j > 0 else 0; jo = rnd.uniform(-0.07, 0.03)
            bl = fbm(u * 0.35, v * 0.35, seed) * bulge
            F[i, j] = fr.at(u + ju, v + jv, bl + jo); B[i, j] = fr.at(u + ju + (rnd.uniform(-0.08, 0.08) if near and 0 < i < nu else 0), v + jv, -t - (rnd.uniform(-0.05, 0.05) if near else 0))
            p = plaster + fbm(u * 0.33, v * 0.33, seed + 20) * 1.5 + fbm(u * 1.1, v * 1.1, seed + 21) * 0.55 - 0.75 * sstep(1.3, 0.0, v) - (0.6 if near else 0)
            for o in ops:
                du = max(o['u'] - u, 0, u - o['u'] - o['w']); dv = max(o['v'] - v, 0, v - o['v'] - o['h']); p -= 0.25 * sstep(0.6, 0, math.hypot(du, dv))
            g = dirt * 0.6 + 0.55 * sstep(1.4, 0.0, v) + 0.3 * sstep(H - 1.0, H, v) + fbm(u * 0.8, v * 0.25, seed + 30) * 0.45
            for o in ops:                                                  # altlıqdan aşağı axan ləkə
                if o['u'] - 0.1 < u < o['u'] + o['w'] + 0.1 and v < o['v']: g += 0.3 * sstep(1.8, 0, o['v'] - v)
            a = 0.0
            for (su, sv, sr) in soot:
                if v > sv - 0.4: a = max(a, sstep(sr, 0.15 * sr, abs(u - su) * (1.2 - 0.25 * min(1.5, max(0, v - sv)))) * sstep(sr * 3.0, sr * 0.4, v - sv) + fbm(u, v, seed + 3) * 0.2)
                else: a = max(a, 0.35 * sstep(sr, 0, math.hypot(u - su, v - sv)))
            C[i, j] = (clamp(p), clamp(g), 1.0, clamp(a))
    for i in range(nu):
        for j in range(nv):
            if not solid[i][j]: continue
            k = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; uv = [(U[a] + sh[0], W[c] + sh[1]) for a, c in k]
            b.poly([F[q] for q in k], mat, [C[q] for q in k], uv=uv)
            if back: b.poly([B[q] for q in reversed(k)], back, [(clamp(0.9 - (0.7 if lost(i + 1, j) or lost(i, j + 1) or lost(i - 1, j) else 0)), C[q][1], 1, C[q][3]) for q in reversed(k)], uv=list(reversed(uv)))
            for (di, dj, e) in ((-1, 0, (0, 3)), (1, 0, (2, 1)), (0, -1, (1, 0)), (0, 1, (3, 2))):
                a, c = i + di, j + dj
                if cell(a, c) or c < 0: continue
                if (a < 0 or a >= nu) and not ruined and t < 0.05: continue
                p, q = k[e[0]], k[e[1]]; g = lost(a, c) or (c >= nv and ruined)
                m = core if g else mat; o0, o1 = (0, sh[1]), (0, sh[1])
                b.poly([F[p], F[q], B[q], B[p]], m, [(0.15 if g else C[z][0], C[z][1], 1, C[z][3]) for z in (p, q, q, p)])
    for o in ops:
        if o.get('arch'): arch_fill(b, fr, o, t, mat, back, sh, plaster, dirt)
    # dağılmış kənardakı tək-tək daşlar
    if ruined:
        for i in range(nu):
            for j in range(nv):
                if solid[i][j] and (lost(i, j + 1) or (lost(i + 1, j) and rnd.random() < 0.5)) and rnd.random() < 0.75:
                    u = (U[i] + U[i + 1]) / 2 + rnd.uniform(-0.1, 0.1); v = W[j + 1] + rnd.uniform(0.0, 0.1) if lost(i, j + 1) else (W[j] + W[j + 1]) / 2
                    c = fr.at(u, v, -t / 2 + rnd.uniform(-0.1, 0.1)); block(b, c, (rnd.uniform(0.28, 0.5), rnd.uniform(0.28, t), rnd.uniform(0.18, 0.28)), fr.rot + rnd.uniform(-0.3, 0.3), core, 0.03, 0.03, rnd, (0, 0.4, 1, 0.1), (rnd.uniform(-0.2, 0.2), rnd.uniform(-0.2, 0.2)))
    return F


def arch_z(o, x):
    r = o['arch']; c = o['w'] / 2; k = clamp(abs(x - c) / c)
    if o.get('point'):                                                    # sivri tağ (qala qapısı)
        return o['v'] + o['h'] - r + r * (1 - k ** 1.7)
    return o['v'] + o['h'] - r + r * math.sqrt(max(0, 1 - k * k))


def arch_fill(b, fr, o, t, mat, back, sh, plaster, dirt, n=12):
    top = o['v'] + o['h']; col = (clamp(plaster - 0.2), dirt, 1, 0)
    for i in range(n):
        a, c = o['w'] * i / n, o['w'] * (i + 1) / n; za, zc = arch_z(o, a), arch_z(o, c); ua, uc = o['u'] + a, o['u'] + c
        f = [fr.at(ua, za), fr.at(uc, zc), fr.at(uc, top), fr.at(ua, top)]; g = [fr.at(ua, za, -t), fr.at(uc, zc, -t), fr.at(uc, top, -t), fr.at(ua, top, -t)]
        uv = [(ua + sh[0], za + sh[1]), (uc + sh[0], zc + sh[1]), (uc + sh[0], top + sh[1]), (ua + sh[0], top + sh[1])]
        b.poly(f, mat, col, uv=uv)
        if back: b.poly(g[::-1], back, (0.8, 0.4, 1, 0), uv=uv[::-1])
        b.poly([f[0], g[0], g[1], f[1]], mat, (0.1, dirt + 0.2, 1, 0))


# ================================================================ daş detallar
def bar(b, f, u0, v0, u1, v1, y0, y1, mat="M_TownPaint", col=(0, 0.4, 1, 0), sides="lrbt"):
    """Divara paralel tir: ön üz və yalnız görünən yanlar (l, r, b, t; k - arxa). y0 arxa, y1 ön dərinlik. Lif uzununa gedir."""
    s = (u0 * 3.1 + v0 * 1.7 + f.o.x) % 5; w, h, D = u1 - u0, v1 - v0, y1 - y0; A = f.at; up = h >= w; E = (col[0], clamp(col[1] + 0.12), col[2], col[3])
    b.poly([A(u0, v0, y1), A(u1, v0, y1), A(u1, v1, y1), A(u0, v1, y1)], mat, col, uv=[(s, s), (s + w, s), (s + w, s + h), (s, s + h)] if up else [(s, s), (s, s + w), (s + h, s + w), (s + h, s)])
    V4, H4 = [(s, s), (s + D, s), (s + D, s + h), (s, s + h)], [(s, s), (s, s + w), (s + D, s + w), (s + D, s)]
    if "l" in sides: b.poly([A(u0, v0, y0), A(u0, v0, y1), A(u0, v1, y1), A(u0, v1, y0)], mat, E, uv=V4)
    if "r" in sides: b.poly([A(u1, v0, y1), A(u1, v0, y0), A(u1, v1, y0), A(u1, v1, y1)], mat, E, uv=V4)
    if "b" in sides: b.poly([A(u0, v0, y0), A(u1, v0, y0), A(u1, v0, y1), A(u0, v0, y1)], mat, E, uv=H4)
    if "t" in sides: b.poly([A(u0, v1, y1), A(u1, v1, y1), A(u1, v1, y0), A(u0, v1, y0)], mat, col, uv=H4)
    if "k" in sides: b.poly([A(u1, v0, y0), A(u0, v0, y0), A(u0, v1, y0), A(u1, v1, y0)], mat, col)


def fstone(b, f, P, y0, y1, ch=0.016, mat="M_TownTrim", col=(0, 0.3, 1, 0), rnd=random, sides=None):
    """Divara yapışıq yonulmuş daş (ixtiyari dördbucaq, u-v nöqtələri saat əqrəbinin əksinə): ön üz, dörd haşiyə, yanlar. Tam `block`-dan 2-3 dəfə yüngüldür - yuxarı mərtəbələr üçün."""
    sh = (rnd.uniform(0, 3), rnd.uniform(0, 3)); k = rnd.uniform(-0.12, 0.12); co = (col[0], clamp(col[1] + k), col[2], col[3]); e = (co[0], clamp(co[1] - 0.12), 1, co[3]); n = len(P); y1 += rnd.uniform(-0.006, 0.006)
    cx, cy = sum(p[0] for p in P) / n, sum(p[1] for p in P) / n; I = []
    for u, v in P: l = math.hypot(cx - u, cy - v) or 1; I.append((u + (cx - u) / l * ch * 1.3, v + (cy - v) / l * ch * 1.3))
    A = [f.at(u, v, y1 - ch) for u, v in P]; C = [f.at(u, v, y1) for u, v in I]; uv = lambda q: [(u + sh[0], v + sh[1]) for u, v in q]; b.poly(C, mat, co, uv=uv(I))
    for i in range(n):
        j = (i + 1) % n; b.poly([A[i], A[j], C[j], C[i]], mat, e, uv=uv([P[i], P[j], I[j], I[i]]))
        if sides is None or i in sides: l = math.hypot(P[j][0] - P[i][0], P[j][1] - P[i][1]); b.poly([f.at(*P[i], y0), f.at(*P[j], y0), A[j], A[i]], mat, co, uv=[(sh[0], sh[1]), (sh[0] + l, sh[1]), (sh[0] + l, sh[1] + y1 - y0), (sh[0], sh[1] + y1 - y0)])


def rstone(b, f, u0, v0, u1, v1, y0, y1, **k): fstone(b, f, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)], y0, y1, **k)


def surround(b, fr, o, t=0.5, rnd=random, out=0.05, w=0.2, mat="M_TownTrim", sill=True, col=(0, 0.3, 1, 0), light=None):
    """Pəncərə / qapı haşiyəsi: növbəli yan daşlar, düz tir və ya tağ daşları, açar daşı, çıxıntılı altlıq. light: yuxarı mərtəbədə yüngül daşlar (None: hündürlüyə görə)."""
    u0, u1, v0, v1 = o['u'], o['u'] + o['w'], o['v'], o['v'] + o['h']; sp = v1 - o.get('arch', 0); d = 0.24; light = v0 > 3.3 if light is None else light
    v = v0; k = 0
    while v < sp - 0.05:
        h = min(rnd.uniform(0.26, 0.34), sp - v); h = sp - v if sp - v - h < 0.12 else h; ww = w * (1.55 if k % 2 else 1.0)
        for s, u in ((-1, u0), (1, u1)):
            if light: a, c = (u - ww, u + 0.03) if s < 0 else (u - 0.03, u + ww); rstone(b, fr, a, v + 0.004, c, v + h - 0.004, out - 0.12, out, mat=mat, col=col, rnd=rnd, sides=(1, 3)); continue
            c = fr.at(u + s * (ww / 2 - 0.03), v + h / 2, out - d / 2); block(b, c, (ww + 0.03, d, h - 0.008), fr.rot, mat, 0.014, 0.006, rnd, col, skip=('+y',))
        v += h; k += 1
    if o.get('arch') and light:
        n = max(7, int(o['w'] * 5) | 1); c, r = o['w'] / 2, o['arch']; um = u0 + c; E = lambda a, q: (um - (c + q) * math.cos(a), sp + (r + q) * math.sin(a))
        for i in range(n): key = i == n // 2; a0, a1 = math.pi * (i + 0.02) / n, math.pi * (i + 0.98) / n; q = w * (1.6 if key else 1.2); fstone(b, fr, [E(a1, -0.03), E(a0, -0.03), E(a0, q), E(a1, q)][::-1], out - 0.12, out + (0.035 if key else 0), mat=mat, col=col, rnd=rnd)
    elif o.get('arch'):
        n = max(7, int(o['w'] * 5) | 1)
        for i in range(n):
            a = (i + 0.5) / n; x = o['w'] * a; z = arch_z(o, x); e = 0.01
            tx, tz = 2 * e, arch_z(o, min(o['w'], x + e)) - arch_z(o, max(0, x - e)); an = math.atan2(tz, tx); ln = 1.12 * math.pi * 0.5 * (o['w'] / 2 + o['arch']) / n
            key = i == n // 2; hh = w * (1.7 if key else 1.25); nx, nz = -math.sin(an), math.cos(an)
            c = fr.at(u0 + x + nx * (hh / 2 - 0.03), z + nz * (hh / 2 - 0.03), out + (0.03 if key else 0) - d / 2); block(b, c, (ln, d, hh), fr.rot, mat, 0.014, 0.006, rnd, col, (0, -an))
    else:
        n = max(3, int((o['w'] + 0.4) / 0.42) | 1); ww = (o['w'] + 2 * w) / n
        for i in range(n):
            key = i == n // 2; hh = 0.34 if key else 0.28
            if light: a = u0 - w + ww * i; rstone(b, fr, a + 0.003, v1 - 0.02, a + ww - 0.003, v1 + hh - 0.02, out - 0.12, out + (0.03 if key else 0), mat=mat, col=col, rnd=rnd); continue
            block(b, fr.at(u0 - w + ww * (i + 0.5), v1 + hh / 2 - 0.02, out + (0.03 if key else 0) - d / 2), (ww - 0.006, d, hh), fr.rot, mat, 0.014, 0.006, rnd, col, skip=('+y',))
    if sill and light: rstone(b, fr, u0 - w - 0.06, v0 - 0.125, u1 + w + 0.06, v0 + 0.005, -0.3, 0.115, ch=0.025, mat=mat, col=(0, 0.45, 1, 0), rnd=rnd)
    elif sill: block(b, fr.at((u0 + u1) / 2, v0 - 0.06, 0.09 - 0.2), (o['w'] + 2 * w + 0.12, 0.42, 0.13), fr.rot, mat, 0.025, 0.01, rnd, (0, 0.45, 1, 0))


def quoins(b, x, y, H, rot=0.0, rnd=random, mat="M_TownTrim", z0=0.0, big=0.62, small=0.36, out=0.035, top=None):
    """Bina küncü (x, y): növbəli iri daşlar. rot - binanın dönməsi, sx/sy künc istiqaməti rot ilə seçilir (daşlar mərkəzdən içəri)."""
    z = z0; k = 0; ca, sa = math.cos(rot), math.sin(rot)
    while z < H - 0.08:
        h = min(rnd.uniform(0.3, 0.38), H - z)
        if top and z + h > top: break
        a, c = (big, small) if k % 2 else (small, big); a *= rnd.uniform(0.9, 1.1); c *= rnd.uniform(0.9, 1.1)
        lx, ly = a / 2 - out, c / 2 - out; block(b, (x + lx * ca - ly * sa, y + lx * sa + ly * ca, z + h / 2), (a, c, h - 0.01), rot, mat, 0.022, 0.01, rnd, (0, 0.55 if z < 0.7 else 0.3, 1, 0)); z += h; k += 1


def sweep(b, fr, v, prof, u0=0.0, u1=None, mat="M_TownTrim", step=1.1, rnd=random, miss=0.0, top=None, col=(0, 0.35, 1, 0)):
    """Profil (xaricə, yuxarı) divar boyu: karniz, kürsü. miss: sınıb düşən hissələrin payı."""
    u1 = fr.L if u1 is None else u1; n = max(1, round((u1 - u0) / step)); w = (u1 - u0) / n
    for i in range(n):
        a, c = u0 + w * i, u0 + w * (i + 1)
        if rnd.random() < miss or (top and min(top(a), top(c)) < v + prof[-1][1]): continue
        jo, jz = rnd.uniform(-0.012, 0.012), rnd.uniform(-0.008, 0.008); sh = rnd.uniform(0, 4); g = 0.006
        A = [fr.at(a + g, v + z + jz, o + (jo if o > 0 else 0)) for o, z in prof]; C = [fr.at(c - g, v + z + jz, o + (jo if o > 0 else 0)) for o, z in prof]; s = 0
        for k in range(len(prof) - 1):
            l = math.hypot(prof[k + 1][0] - prof[k][0], prof[k + 1][1] - prof[k][1]); b.poly([A[k], C[k], C[k + 1], A[k + 1]], mat, col, uv=[(a + sh, s), (c + sh, s), (c + sh, s + l), (a + sh, s + l)]); s += l
        b.poly(A, mat, col); b.poly(C[::-1], mat, col)


CORNICE = [(0, 0), (0.06, 0.0), (0.08, 0.06), (0.16, 0.1), (0.18, 0.16), (0.3, 0.2), (0.31, 0.3), (0, 0.36)]
BELT = [(0, 0), (0.06, 0.02), (0.08, 0.08), (0.08, 0.13), (0, 0.18)]
PLINTH = [(0.09, -0.1), (0.09, 0.42), (0.05, 0.5), (0, 0.52)]


# ================================================================ taxta, şüşə, dəmir
def strip(b, f, p, q, w, y, mat, col=(0, 0.3, 1, 0)):
    """Divara paralel nazik lent (yapışqan lent, naxış): bir üz."""
    d = V((q[0] - p[0], q[1] - p[1], 0)).normalized() * w / 2; b.poly([f.at(p[0] + d.y, p[1] - d.x, y), f.at(q[0] + d.y, q[1] - d.x, y), f.at(q[0] - d.y, q[1] + d.x, y), f.at(p[0] - d.y, p[1] + d.x, y)], mat, col)


def drape(b, f, u0, u1, v0, v1, y, rnd=random, mat="M_TownSack", n=4, tie=0.0, col=(0, 0.35, 1, 0)):
    """Pərdə: qırışıqlı parça; tie: aşağısının yana yığılması."""
    ph = rnd.uniform(0, 6); P = lambda i, s: f.at(u0 + (u1 - u0) * (i / n) * (1 - tie * s) if tie >= 0 else u1 - (u1 - u0) * (1 - i / n) * (1 + tie * s), v1 + (v0 - v1) * s, y + 0.035 * (1 if i % 2 else -1) * (0.4 + 0.6 * s) + 0.01 * math.sin(ph + i))
    for i in range(n):
        g = (0, clamp(col[1] + (0.25 if i % 2 else 0)), 1, 0); b.poly([P(i, 1), P(i + 1, 1), P(i + 1, 0), P(i, 0)], mat, g)


def shards(b, fr, pu, pv, pw, ph, y, rnd):
    """Sınıq şüşə: çərçivədə qalan qəlpələr."""
    for _ in range(3):
        e = rnd.choice("lrbt"); q = rnd.uniform(0.15, 0.8); s = rnd.uniform(0.15, 0.4)
        P = {'l': ((0, q - s / 2), (s * .6, q), (0, q + s / 2)), 'r': ((1, q + s / 2), (1 - s * .6, q), (1, q - s / 2)), 'b': ((q + s / 2, 0), (q, s * .7), (q - s / 2, 0)), 't': ((q - s / 2, 1), (q, 1 - s * .7), (q + s / 2, 1))}[e]
        b.poly([fr.at(pu + pw * clamp(x), pv + ph * clamp(z), y) for x, z in P], "M_TownGlass", (0, 0.3, 1, 0))


def window(b, fr, o, t=0.5, rnd=random, kind="frame", mat="M_TownPaint", inset=0.26, glass=True, broken=0.5, lit=False, look=None):
    """kind: frame (çərçivə + şüşə), boards (taxtalanmış), shutters (taxta qapaqlı), grille (dəmir barmaqlıq), hole (çərçivəsiz).
       Qurbağı çərçivə, ayrıca laylar, tağın altında yelpik şüşə. look: curtain (pərdə), tape (şüşəyə çarpaz lent), paper (qəzetlə örtülüb), man (arxada kölgə), "" (boş); None - özü seçir."""
    u0, w, v0, ar = o['u'], o['w'], o['v'], o.get('arch', 0); h = o['h'] - ar; y = -inset; f = 0.065; C = (0, 0.45, 1, 0); u1, v1 = u0 + w, v0 + h; n = 2 if w < 1.5 else 3
    look = rnd.choice(("curtain", "curtain", "tape", "paper", "", "")) if look is None else look; look = "curtain" if lit and look in ("", "paper") else look
    if kind == "hole":                                                    # yanmış pəncərədən qalan: bir yan taxta və sallanan parça
        bar(b, fr, u0, v0, u0 + f, v0 + h * rnd.uniform(0.5, 1), y - 0.04, y + 0.03, mat, (0, 0.5, 1, 0.8), "rt"); beam(b, fr.at(u0, v1 - 0.03, y), fr.at(u1 - rnd.uniform(0, 0.3), v1 - rnd.uniform(0.03, 0.3), y), 0.05, 0.06, mat, (0, 0.5, 1, 0.8), rnd)
    else:
        for a, c, q in ((u0, u0 + f, "r"), (u1 - f, u1, "l")): bar(b, fr, a, v0, c, v1, y - 0.05, y + 0.035, mat, C, q)
        bar(b, fr, u0 + f, v0, u1 - f, v0 + f, y - 0.05, y + 0.05, mat, C, "t"); bar(b, fr, u0 + f, v1 - f, u1 - f, v1, y - 0.05, y + 0.045, mat, C, "bt" if ar else "b")
        tr = v0 + h * 0.7 if not ar and h > 1.2 else None; top = tr if tr else v1 - f; panes = []
        if tr: bar(b, fr, u0 + f, tr - 0.03, u1 - f, tr + 0.03, y - 0.05, y + 0.045, mat, C, "bt")
        a0, W = u0 + f, (w - 2 * f) / n
        for i in range(n):                                                # laylar: öz çərçivəsi, ortada nazik tir
            a, c, z0, z1 = a0 + W * i, a0 + W * (i + 1), v0 + f, top - (0.03 if tr else 0); s = 0.045
            if rnd.random() < 0.07 and not lit: continue                  # lay qopub düşüb
            bar(b, fr, a, z0, a + s, z1, y - 0.03, y + 0.02, mat, C, "r"); bar(b, fr, c - s, z0, c, z1, y - 0.03, y + 0.02, mat, C, "l"); bar(b, fr, a + s, z0, c - s, z0 + s * 1.3, y - 0.03, y + 0.02, mat, C, "t"); bar(b, fr, a + s, z1 - s, c - s, z1, y - 0.03, y + 0.02, mat, C, "b"); m = (z0 + z1) / 2
            if z1 - z0 > 0.85: bar(b, fr, a + s, m - 0.014, c - s, m + 0.014, y - 0.02, y + 0.01, mat, C, "bt"); panes += [(a + s, z0 + s, c - s, m), (a + s, m, c - s, z1 - s)]
            else: panes.append((a + s, z0 + s, c - s, z1 - s))
            if tr:
                if i: bar(b, fr, a - 0.02, tr, a + 0.02, v1 - f, y - 0.03, y + 0.02, mat, C, "lr")
                panes.append((a, tr + 0.03, c, v1 - f))
        if ar:                                                            # tağ: əyri çərçivə və yelpik tirləri
            m = 8; c = w / 2; E = lambda i, q: (u0 + c - (c - q) * math.cos(math.pi * i / m), v1 + (ar - q) * math.sin(math.pi * i / m))
            for i in range(m):
                p, q, g, e = E(i, 0), E(i + 1, 0), E(i + 1, f), E(i, f); b.poly([fr.at(*x, y + 0.035) for x in (e, g, q, p)], mat, C); b.poly([fr.at(*g, y + 0.035), fr.at(*e, y + 0.035), fr.at(*e, y - 0.05), fr.at(*g, y - 0.05)], mat, C)
            for i in (2, 4, 6) if w > 0.95 else (4,): beam(b, fr.at(u0 + c, v1, y - 0.005), fr.at(*E(i, f * 0.5), y - 0.005), 0.03, 0.035, mat, C, rnd)
            if glass and not lit:
                if rnd.random() < broken * 0.7: shards(b, fr, u0 + w * 0.2, v1, w * 0.6, ar * 0.8, y, rnd)
                else: b.poly([fr.at(*E(i, 0.02), y) for i in range(m + 1)][::-1], "M_TownGlass", (0, 0.3, 1, 0))
        if lit:                                                           # işıqlı otaq: arxada közərən divar, qabağında pərdə - baxış dəyişəndə dərinlik hiss olunur
            z = y - 0.34; b.poly([fr.at(u0 - 0.3, v0 - 0.02, z), fr.at(u1 + 0.3, v0 - 0.02, z), fr.at(u1 + 0.3, v1 + ar, z), fr.at(u0 - 0.3, v1 + ar, z)], "M_TownGlassLit", (0, 0.3, 1, 0), uv=[(0, 0), (1, 0), (1, 1), (0, 1)])
        elif glass:
            for a, z0, c, z1 in panes:
                if rnd.random() < broken: shards(b, fr, a, z0, c - a, z1 - z0, y, rnd)
                else: b.poly([fr.at(a, z0, y), fr.at(c, z0, y), fr.at(c, z1, y), fr.at(a, z1, y)], "M_TownGlass", (0, 0.3, 1, 0), uv=[(0, 0), (1, 0), (1, 1), (0, 1)])
        if kind != "boards":
            if look == "curtain": z = y - 0.12; k = rnd.uniform(0.26, 0.42); drape(b, fr, u0, u0 + w * k, v0, v1 + ar * 0.7, z, rnd, tie=0.35 if rnd.random() < 0.5 else 0); drape(b, fr, u1 - w * rnd.uniform(0.24, 0.42), u1, v0, v1 + ar * 0.7, z, rnd, tie=-0.35 if rnd.random() < 0.5 else 0)
            if look == "tape":
                for a, z0, c, z1 in panes:
                    if z1 - z0 > 0.25: strip(b, fr, (a, z0), (c, z1), 0.035, y + 0.006, "M_TownSack"); strip(b, fr, (a, z1), (c, z0), 0.035, y + 0.007, "M_TownSack")
            if look == "paper":
                for a, z0, c, z1 in panes:
                    if rnd.random() < 0.7: k = rnd.uniform(-0.03, 0.03); j = rnd.uniform(0.0, 0.25) * (z1 - z0); b.poly([fr.at(a - 0.02, z0 + j + k, y - 0.012), fr.at(c + 0.02, z0 + j - k, y - 0.012), fr.at(c + 0.02, z1 - k, y - 0.012), fr.at(a - 0.02, z1 + k, y - 0.012)], "M_TownSack", (0, rnd.uniform(0.3, 0.8), 1, 0))
            if look == "man":                                             # pəncərədə kimsə dayanıb: baş və çiyin silueti
                c = u0 + w * 0.56; z = y - 0.2; S = [(-.3, 0), (.3, 0), (.29, .38), (.2, .5), (.07, .56), (.07, .62), (.115, .7), (.1, .83), (0, .89), (-.1, .84), (-.12, .72), (-.07, .62), (-.07, .56), (-.22, .49), (-.31, .36)]; b.poly([fr.at(c + a, v0 + e * 1.25, z) for a, e in S], "M_TownIron", (0, 1, 0.2, 1))
    if kind == "boards":
        hh = h + ar * 0.8; k = max(3, int(hh / 0.32))
        for i in range(k):
            if rnd.random() < 0.15: continue
            z = v0 + hh * (i + 0.5) / k; a = rnd.uniform(-0.09, 0.09); beam(b, fr.at(u0 - 0.12, z - a, 0.075), fr.at(u1 + rnd.uniform(0.02, 0.16), z + a, 0.075), 0.03, rnd.uniform(0.14, 0.2), "M_TownWood", (0, 0.35, 1, 0), rnd)
        if rnd.random() < 0.6: beam(b, fr.at(u0 + w * 0.3, v0 - 0.05, 0.1), fr.at(u0 + w * rnd.uniform(0.5, 0.8), v0 + hh, 0.1), 0.03, 0.15, "M_TownWood", (0, 0.45, 1, 0), rnd)
    if kind == "grille":
        z = -0.08; I = "M_TownIron"; k = (0, 0.3, 1, 0)
        if rnd.random() < 0.5:                                            # şüalı barmaqlıq (günəş): Bakı həyətlərinin adi naxışı
            c = (u0 + w / 2, v0 + 0.02)
            for i in range(9):
                an = math.pi * (i + 0.5) / 9; dx, dz = math.cos(an), math.sin(an); l = min((w / 2) / max(1e-3, abs(dx)), h / max(1e-3, dz)); tube(b, [fr.at(c[0] + dx * 0.2, c[1] + dz * 0.2, z), fr.at(c[0] + dx * l, c[1] + dz * l, z)], 0.01, n=3)
            for q in (0.2, 0.42): tube(b, [fr.at(c[0] + q * math.cos(math.pi * i / 7), c[1] + q * math.sin(math.pi * i / 7), z) for i in range(8)], 0.01, n=3)
            for a, e in (((u0, v0 + 0.02), (u1, v0 + 0.02)), ((u0, v1), (u1, v1)), ((u0 + 0.02, v0), (u0 + 0.02, v1)), ((u1 - 0.02, v0), (u1 - 0.02, v1))): beam(b, fr.at(*a, z), fr.at(*e, z), 0.014, 0.035, I, k, rnd)
        else:
            m = max(4, int(w / 0.14))
            for i in range(m + 1): tube(b, [fr.at(u0 + w * i / m, v0 + 0.02, z), fr.at(u0 + w * i / m, v0 + h, z)], 0.011, n=4)
            for q in (0.12, 0.5, 0.88): beam(b, fr.at(u0, v0 + h * q, z), fr.at(u1, v0 + h * q, z), 0.012, 0.035, I, k, rnd)
    if kind == "shutters":
        for s in (-1, 1):
            op = rnd.uniform(0.15, 0.6) if rnd.random() < 0.7 else 1.5; drop = rnd.uniform(-0.06, 0.06) if rnd.random() < 0.4 else 0
            shutter(b, fr, (u0 if s < 0 else u1), v0 + 0.02, w / 2, h - 0.04, s, op, drop, rnd, mat)


def shutter(b, fr, u, v, w, h, side, open_, drop, rnd, mat):
    """Jalüzlü taxta qapaq: open_ 0 divara yapışıq açıq, pi/2 küçəyə çıxıb."""
    dx, dy = side * math.cos(open_), math.sin(open_)
    P = lambda a, z, o=0.0: fr.at(u + dx * a - dy * o * side, v + z + drop * a / w, 0.05 + dy * a + abs(dx) * o); col = (0, 0.45, 1, 0)
    for (a, z, c, e) in ((0.03, 0, 0.03, h), (w - 0.03, 0, w - 0.03, h)): beam(b, P(a, z), P(c, e), 0.06, 0.035, mat, col, rnd)
    for z in (0.04, h * 0.5, h - 0.04): beam(b, P(0, z), P(w, z), 0.035, 0.08, mat, col, rnd)
    n = int(h / 0.09)
    for i in range(1, n):
        z = h * i / n
        if abs(z - h * 0.5) < 0.05 or rnd.random() < 0.08: continue
        b.poly([P(0.05, z - 0.035, 0.02), P(w - 0.05, z - 0.035, 0.02), P(w - 0.05, z + 0.03, -0.015), P(0.05, z + 0.03, -0.015)], mat, col); b.poly([P(0.05, z - 0.035, 0.02), P(w - 0.05, z - 0.035, 0.02), P(w - 0.05, z + 0.03, -0.015), P(0.05, z + 0.03, -0.015)][::-1], mat, col)


def sushebend(b, fr, u, v, w, h, depth, rnd, mat="M_TownPaint", broken=0.35, lit=False, struts=True):
    """Şüşəbənd: İçərişəhərin taxta örtülü balkonu - dəstək tirləri, taxta panel, şüşəli çərçivə, tənəkə dam."""
    col = (0, 0.4, 1, 0); n = max(3, round(w / 0.85)); D = depth
    for i in range(n + 1) if struts else ():                              # çıxan tirlər və çəpəki dayaqlar (daş plitə üstündəki qapalı balkonda yoxdur)
        x = u + w * i / n; beam(b, fr.at(x, v - 0.1, -0.1), fr.at(x, v - 0.1, D + 0.06), 0.12, 0.16, "M_TownWood", col, rnd)
        if i % 2 == 0: beam(b, fr.at(x, v - 0.95, 0.02), fr.at(x, v - 0.16, D * 0.82), 0.09, 0.1, "M_TownWood", col, rnd)
    b.poly([fr.at(u, v - 0.02, 0), fr.at(u, v - 0.02, D), fr.at(u + w, v - 0.02, D), fr.at(u + w, v - 0.02, 0)][::-1], "M_TownWood", col); b.poly([fr.at(u, v, 0), fr.at(u + w, v, 0), fr.at(u + w, v, D), fr.at(u, v, D)][::-1], "M_TownWood", col)
    sides = [(lambda a, z, o=0.0: fr.at(u + a, v + z, D + o), w, n), (lambda a, z, o=0.0: fr.at(u - o, v + z, a), D, max(1, round(D / 0.7))), (lambda a, z, o=0.0: fr.at(u + w + o, v + z, D - a), D, max(1, round(D / 0.7)))]
    pan = 0.85; head = h - 0.32
    for P, L, k in sides:
        for z, hh in ((0.05, 0.12), (pan, 0.1), (head, 0.09), (h - 0.05, 0.12)): beam(b, P(0, z), P(L, z), 0.09, hh, mat, col, rnd)
        for i in range(k + 1): beam(b, P(L * i / k, 0), P(L * i / k, h), 0.09, 0.09, mat, col, rnd)
        for i in range(k):
            a, c = L * i / k, L * (i + 1) / k
            m = max(2, int((c - a) / 0.16))                                # panel taxtaları
            for q in range(m):
                x0, x1 = a + (c - a) * q / m, a + (c - a) * (q + 1) / m - 0.008; o = rnd.uniform(-0.03, -0.018); uo = rnd.uniform(0, 3)
                if rnd.random() < 0.05: continue
                Q = [P(x0, 0.08, o), P(x1, 0.08, o), P(x1, pan - 0.03, o), P(x0, pan - 0.03, o)]; b.poly(Q, mat, col, uv=[(uo, 0), (uo + x1 - x0, 0), (uo + x1 - x0, pan), (uo, pan)]); b.poly(Q[::-1], mat, col)
            for (z0, z1, nn) in ((pan + 0.05, head - 0.04, 2), (head + 0.04, h - 0.1, 2)):
                for q in range(nn):
                    x0, x1 = a + (c - a) * q / nn, a + (c - a) * (q + 1) / nn; zs = [z0, (z0 + z1) / 2, z1] if z1 - z0 > 0.6 else [z0, z1]
                    if q: beam(b, P(x0, z0), P(x0, z1), 0.035, 0.035, mat, col, rnd)
                    for zi in range(len(zs) - 1):
                        if zi: beam(b, P(x0, zs[zi]), P(x1, zs[zi]), 0.035, 0.035, mat, col, rnd)
                        if rnd.random() > broken: b.poly([P(x0, zs[zi]), P(x1, zs[zi]), P(x1, zs[zi + 1]), P(x0, zs[zi + 1])], "M_TownGlassLit" if lit else "M_TownGlass", (0, 0.3, 1, 0), uv=[(0, 0), (1, 0), (1, 1), (0, 1)])
                        elif rnd.random() < 0.7:
                            s = rnd.uniform(0.3, 0.7); b.poly([P(x0, zs[zi]), P(x0 + (x1 - x0) * s, zs[zi]), P(x0, zs[zi] + (zs[zi + 1] - zs[zi]) * rnd.uniform(0.3, 0.8))], "M_TownGlass", (0, 0.3, 1, 0))
    e = 0.22; z = v + h                                                      # dam: maili tənəkə
    R = [fr.at(u - e, z + 0.02, D + e), fr.at(u + w + e, z + 0.02, D + e), fr.at(u + w + e, z + 0.38, -0.02), fr.at(u - e, z + 0.38, -0.02)]
    b.poly(R, "M_TownTin", (0, 0.4, 1, 0), uv=[(0, 0), (w + 2 * e, 0), (w + 2 * e, D + e), (0, D + e)]); b.poly([p - V((0, 0, 0.04)) for p in R][::-1], "M_TownWood", col)
    beam(b, R[0] - V((0, 0, 0.05)), R[1] - V((0, 0, 0.05)), 0.03, 0.14, mat, col, rnd)
    for s in (0, 1): b.poly([[fr.at(u, z, 0), fr.at(u, z, D), fr.at(u, z + 0.34, 0)], [fr.at(u + w, z, D), fr.at(u + w, z, 0), fr.at(u + w, z + 0.34, 0)]][s][::-1 if s == 0 else 1], mat, col)


def balcony(b, fr, u, v, w, depth, rnd, rail=True):
    """Daş plitə, daş dayaqlar, dəmir məhəccər."""
    block(b, fr.at(u + w / 2, v - 0.09, depth / 2 - 0.05), (w, depth + 0.1, 0.18), fr.rot, "M_TownTrim", 0.03, 0.01, rnd, (0, 0.45, 1, 0))
    for x in (0.3, w / 2, w - 0.3):
        for k in range(3): block(b, fr.at(u + x, v - 0.29 - 0.17 * k, (depth * (0.8 - 0.25 * k)) / 2), (0.2, depth * (0.8 - 0.25 * k), 0.19), fr.rot, "M_TownTrim", 0.03, 0.01, rnd, (0, 0.4, 1, 0))
    if not rail: return
    d = depth - 0.05; path = [(u + 0.05, 0), (u + 0.05, d), (u + w - 0.05, d), (u + w - 0.05, 0)]
    for (a, c) in zip(path, path[1:]):
        L = math.hypot(c[0] - a[0], c[1] - a[1]); n = max(2, int(L / 0.13)); at = lambda s, z: fr.at(a[0] + (c[0] - a[0]) * s, v + z, a[1] + (c[1] - a[1]) * s)
        beam(b, at(0, 0.98), at(1, 0.98), 0.05, 0.035, "M_TownIron", (0, 0.3, 1, 0), rnd); beam(b, at(0, 0.1), at(1, 0.1), 0.02, 0.03, "M_TownIron", (0, 0.3, 1, 0), rnd)
        for i in range(n + 1):
            if rnd.random() < 0.07: continue
            be = rnd.uniform(-0.05, 0.05) if rnd.random() < 0.12 else 0; ou = (fr.d * (-(c[1] - a[1]) / L) + fr.n * ((c[0] - a[0]) / L)) * 0.07; tube(b, [at(i / n, 0.02), at(clamp(i / n + be), 0.3) + ou, at(i / n, 0.62) + ou * 0.3, at(i / n, 0.98)], 0.009, n=3)      # qarınlı məhəccər


def awning(b, fr, u, v, w, depth, rnd, mat="M_TownCloth"):
    n, m = max(6, int(w / 0.25)), 6; P = {}
    for i in range(n + 1):
        for j in range(m + 1):
            s = j / m; sag = 0.1 * math.sin(math.pi * s) * (0.6 + 0.4 * math.sin(i * 1.7)) + 0.05 * abs(math.sin(math.pi * i / n * 3)) * s; P[i, j] = fr.at(u + w * i / n, v - 0.62 * s - sag, 0.03 + depth * s)
    for i in range(n):
        for j in range(m):
            if j >= m - 2 and rnd.random() < 0.2: continue
            q = [P[i, j + 1], P[i + 1, j + 1], P[i + 1, j], P[i, j]]; uv = [(w * i / n, 1 - (j + 1) / m), (w * (i + 1) / n, 1 - (j + 1) / m), (w * (i + 1) / n, 1 - j / m), (w * i / n, 1 - j / m)]
            b.poly(q, mat, (0, 0.4, 1, 0), uv=uv); b.poly(q[::-1], mat, (0, 0.6, 1, 0), uv=uv[::-1])
        if rnd.random() > 0.2:
            a, c = P[i, m], P[i + 1, m]; z = V((0, 0, rnd.uniform(0.14, 0.22))); b.poly([a - z, c - z, c, a], mat, (0, 0.5, 1, 0)); b.poly([a - z, c - z, c, a][::-1], mat, (0, 0.5, 1, 0))
    for x in (0, w): tube(b, [fr.at(u + x, v - 0.75, 0.02), fr.at(u + x, v - 0.64, depth)], 0.014); tube(b, [fr.at(u + x, v, 0.02), fr.at(u + x, v - 0.64, depth)], 0.014)
    tube(b, [fr.at(u, v - 0.64, depth), fr.at(u + w, v - 0.64, depth)], 0.014)


def cable(b, p, q, sag=0.6, r=0.012, n=14, mat="M_TownIron"):
    p, q = V(p), V(q); tube(b, [p.lerp(q, i / n) - V((0, 0, sag * 4 * (i / n) * (1 - i / n))) for i in range(n + 1)], r, mat, 4)


# ================================================================ xarabalıq
def rubble(b, cx, cy, rx, ry, h, rnd, z=lambda x, y: 0.0, n=60, seed=0, peak=(0, 0), mats=("M_TownCore", "M_TownTrim"), burn=0.0):
    """Uçqun təpəsi: çınqıl örtüyü + səpələnmiş daş, tir. peak: təpənin mərkəzdən sürüşməsi (divara söykənir)."""
    N = 22; G = {}
    def hh(x, y):
        dx, dy = (x - cx) / rx, (y - cy) / ry; r = math.hypot(dx, dy); r2 = math.hypot(dx - peak[0], dy - peak[1])
        return max(0.0, (1 - sstep(0.0, 1.05, r2)) * h * (1 + fbm(x * 0.8, y * 0.8, seed) * 0.8) * sstep(1.0, 0.75, r) + fbm(x * 2.2, y * 2.2, seed + 1) * 0.12 * sstep(1.0, 0.8, r))
    for i in range(N + 1):
        for j in range(N + 1):
            x, y = cx + rx * (2 * i / N - 1), cy + ry * (2 * j / N - 1); G[i, j] = V((x, y, z(x, y) + hh(x, y) - 0.03))
    for i in range(N):
        for j in range(N):
            q = [G[i, j], G[i + 1, j], G[i + 1, j + 1], G[i, j + 1]]
            if max(p.z - z(p.x, p.y) for p in q) < 0.0: continue
            b.poly(q, "M_TownRubble", [(0, 0.3 + fbm(p.x, p.y, 3) * 0.4, 1, burn * sstep(0.3, -0.2, fbm(p.x * 0.7, p.y * 0.7, 9))) for p in q])
    for _ in range(n):
        a, r = rnd.uniform(0, 2 * math.pi), math.sqrt(rnd.random()) * 1.12; x, y = cx + math.cos(a) * r * rx, cy + math.sin(a) * r * ry; s = rnd.choice((0.12, 0.16, 0.22, 0.3, 0.4)) * rnd.uniform(0.8, 1.25)
        block(b, (x, y, z(x, y) + hh(x, y) + s * 0.12), (s * rnd.uniform(1, 1.7), s * rnd.uniform(0.8, 1.2), s * rnd.uniform(0.6, 0.9)), rnd.uniform(0, 6.3), rnd.choice(mats), s * 0.12, s * 0.09, rnd, (0, rnd.uniform(0.2, 0.6), 1, burn * rnd.random()), (rnd.uniform(-0.5, 0.5), rnd.uniform(-0.5, 0.5)))
    for _ in range(max(1, n // 14)):
        a = rnd.uniform(0, 6.3); x, y = cx + math.cos(a) * rx * 0.45, cy + math.sin(a) * ry * 0.45; d = rnd.uniform(0, 6.3); l = rnd.uniform(1.2, 2.6)
        beam(b, (x, y, z(x, y) + hh(x, y) + rnd.uniform(0, 0.15)), (x + math.cos(d) * l, y + math.sin(d) * l, z(x, y) + hh(x + math.cos(d) * l, y + math.sin(d) * l) + rnd.uniform(0.1, 0.9)), 0.13, 0.16, "M_TownWood", (0, 0.5, 1, 0.6), rnd)
    return hh


def scatter(b, pts, rnd, z, smin=0.04, smax=0.16, mats=("M_TownCore", "M_TownTrim")):
    for x, y in pts:
        s = rnd.uniform(smin, smax); block(b, (x, y, z(x, y) + s * 0.2), (s * rnd.uniform(1, 1.6), s, s * 0.7), rnd.uniform(0, 6.3), rnd.choice(mats), s * 0.15, s * 0.1, rnd, (0, rnd.uniform(0.2, 0.7), 1, 0), (rnd.uniform(-0.4, 0.4), rnd.uniform(-0.4, 0.4)))
