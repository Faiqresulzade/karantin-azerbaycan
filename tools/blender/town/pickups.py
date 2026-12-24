"""Zombidən düşən əşyalar (TK_*): 8 bonus, Kərkəs patronu və xalı, məzar daşı. Mərkəz (0, 0, 0), ~0.45 m; ön üz +y.
   python3 pickups.py out.blend [--sheet out.jpg] [--export Pickups.fbx]"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, numpy as np
from mathutils import Vector as V, Matrix
from kit import *
import preview
from baku import text, lathe
from interact import bx, bar, cyl, ring, join, rivets, quad

R = random.Random(11); OLIVE, BRASS, LEAD, BONE, GOLD, STEEL, RED, WOOD, IRON, DARK = "M_PkOlive", "M_PkBrass", "M_PkLead", "M_PkBone", "M_PkGold", "M_PkSteel", "M_PkRed", "M_TownWood", "M_TownIron", "M_TownDark"
C0 = (0, .1, 1, 0)


def turn(o, rx=0, ry=0, rz=0, loc=(0, 0, 0)):
    """Maili qoyub sıfırda bişirir."""
    m = Matrix.Translation(loc) @ Matrix.Rotation(rz, 4, 'Z') @ Matrix.Rotation(ry, 4, 'Y') @ Matrix.Rotation(rx, 4, 'X'); o.data.transform(m); o.data.update(); return o


def bullet(b, x, y, z, s=1.0, n=10):
    lathe(b, x, y, z, [(.001, 0), (.0135 * s, 0), (.0135 * s, .006 * s), (.0115 * s, .009 * s), (.0135 * s, .013 * s), (.013 * s, .075 * s), (.0095 * s, .09 * s), (.0095 * s, .1 * s)], BRASS, n, C0)
    lathe(b, x, y, z, [(.0092 * s, .1 * s), (.0088 * s, .115 * s), (.0055 * s, .134 * s), (.0005, .143 * s)], LEAD, n, C0)


def maxammo():
    """Patron yeşiyi: açıq qapaqlı dəmir yeşik, içində dik düzülmüş patronlar."""
    b = Buf("TK_maxammo"); W, D, H = .46, .27, .2; z0 = -.17; t = .012
    bx(b, 0, 0, z0 + .008, W, D, .016, OLIVE, .004, .3)
    for s in (-1, 1): bx(b, 0, s * (D / 2 - t / 2), z0 + H / 2, W, t, H, OLIVE, .003, .25); bx(b, s * (W / 2 - t / 2), 0, z0 + H / 2, t, D - 2 * t, H, OLIVE, .003, .3)
    for s in (-1, 1):
        bar(b, (-W / 2, s * D / 2, z0 + H - .006), (W / 2, s * D / 2, z0 + H - .006), .016, .016, OLIVE, .1); bar(b, (s * W / 2, -D / 2, z0 + H - .006), (s * W / 2, D / 2, z0 + H - .006), .016, .016, OLIVE, .1)
        for x in (-.13, .13): bx(b, x, s * (D / 2 + .003), z0 + H / 2, .02, .008, H * .96, IRON, .003, .3)
        tube(b, [(s * (W / 2 + .004), -.05, z0 + .13), (s * (W / 2 + .028), -.045, z0 + .1), (s * (W / 2 + .028), .045, z0 + .1), (s * (W / 2 + .004), .05, z0 + .13)], .006, IRON, 6)
    # qapaq arxaya açılıb
    a = 1.95; hy, hz = -D / 2 - .006, z0 + H; dy, dz = math.cos(a), math.sin(a)
    for k in range(3):
        u0, u1 = D * k / 3, D * (k + 1) / 3; bar(b, (-W / 2, hy + dy * (u0 + u1) / 2, hz + dz * (u0 + u1) / 2), (W / 2, hy + dy * (u0 + u1) / 2, hz + dz * (u0 + u1) / 2), .012 if 0 else D / 3 * abs(dy) + .012, D / 3 * abs(dz) + .004, OLIVE, .25)
    b.poly([(-W / 2 + .01, -D / 2 + .01, z0 + .1), (W / 2 - .01, -D / 2 + .01, z0 + .1), (W / 2 - .01, D / 2 - .01, z0 + .1), (-W / 2 + .01, D / 2 - .01, z0 + .1)], DARK, C0)
    for i in range(10):
        for j in range(5): bullet(b, -W / 2 + .042 + i * (W - .084) / 9, -D / 2 + .042 + j * (D - .084) / 4, z0 + .1 + R.uniform(-.004, .006), 1.0, 7)
    return join(b, "TK_maxammo", text("PATRON", (0, D / 2 + .009, z0 + .095), math.pi, .062, "M_PkStencil", .0005, 3))


def sdf_mesh(name, f, lo, hi, n, mat, tris):
    from skimage import measure
    ax = [np.linspace(lo[i], hi[i], n[i]) for i in range(3)]; X, Y, Z = np.meshgrid(*ax, indexing='ij'); d = f(X, Y, Z)
    v, fa, _, _ = measure.marching_cubes(d, 0, spacing=[(hi[i] - lo[i]) / (n[i] - 1) for i in range(3)]); v += np.array(lo)
    me = bpy.data.meshes.new(name); me.from_pydata(v.tolist(), [], fa[:, ::-1].tolist()); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    me.materials.append(bpy.data.materials.get(mat) or bpy.data.materials.new(mat)); o.select_set(True); bpy.context.view_layer.objects.active = o
    m = o.modifiers.new("d", 'DECIMATE'); m.ratio = min(1, tris / len(fa)); bpy.ops.object.modifier_apply(modifier="d")
    me = o.data; ul = me.uv_layers.new(name="UVMap"); ca = me.color_attributes.new("Col", 'BYTE_COLOR', 'CORNER')
    for l in me.loops: p = me.vertices[l.vertex_index].co; ul.data[l.index].uv = (p.x * 3 + p.y * 1.5, p.z * 3); g = clamp(.5 - p.z * 1.2); ca.data[l.index].color = (0, g, 1, 0)
    for p in me.polygons: p.use_smooth = True
    me.set_sharp_from_angle(angle=math.radians(50)); return o


def instakill():
    """Kəllə (SDF -> tor): alın, göz və burun yuvaları, almacıq, çənə, dişlər."""
    L = lambda a, b, c: np.sqrt(a * a + b * b + c * c)
    def ell(x, y, z, c, r): p = (x - c[0]) / r[0], (y - c[1]) / r[1], (z - c[2]) / r[2]; k = L(*p); return (k - 1) * min(r)
    def su(a, b, k): h = np.clip(.5 + .5 * (b - a) / k, 0, 1); return b * (1 - h) + a * h - k * h * (1 - h)
    def ss(a, b, k): h = np.clip(.5 - .5 * (a + b) / k, 0, 1); return a * (1 - h) - b * h + k * h * (1 - h)          # a - b
    def box(x, y, z, c, r, e): q = np.abs(x - c[0]) - r[0] + e, np.abs(y - c[1]) - r[1] + e, np.abs(z - c[2]) - r[2] + e; return L(*[np.maximum(i, 0) for i in q]) + np.minimum(np.maximum(np.maximum(q[0], q[1]), q[2]), 0) - e
    def f(x, y, z):
        ax = np.abs(x); d = ell(x, y, z, (0, -.035, .075), (.142, .175, .14)); d = su(d, ell(x, y, z, (0, .06, .0), (.105, .09, .1)), .05)
        d = su(d, ell(ax, y, z, (.098, .062, -.028), (.034, .05, .026)), .025)                                            # almacıq
        d = su(d, box(x, y, z, (0, .088, -.085), (.06, .048, .042), .02), .035)                                            # üst çənə
        d = su(d, ell(ax, y, z, (.055, .125, .062), (.055, .025, .018)), .02)                                              # qaş sümüyü
        d = ss(d, ell(ax, y, z, (.056, .15, .018), (.041, .075, .036)), .012); d = ss(d, ell(ax, y, z, (.128, .07, .02), (.024, .05, .04)), .02)
        nose = np.maximum(ax * 1.0 - .022 + np.maximum(z + .045, 0) * .42, np.maximum(-(z + .062), z + .012)); d = ss(d, np.maximum(nose, .06 - y), .006)
        wx = .078 - np.clip((y - .02) / .12, 0, 1) ** 1.5 * .034; j = np.maximum(ell(x, y, z, (0, .06, -.152), (.082, .088, .036)), -(z + .19)); j = su(j, ell(x, y, z, (0, .125, -.168), (.032, .024, .02)), .02); arm = box(ax, y, z, (.079, .004, -.098), (.01, .026, .062), .01); jaw = su(j, arm, .035); jaw = ss(jaw, ell(x, y, z, (0, .025, -.14), (.06, .082, .05)), .012); d = np.minimum(d, jaw)
        for k in range(-3, 4):
            for zz, h in ((-.121, .013), (-.139, .011)): d = np.minimum(d, box(x, y, z, (k * .0165, .134 - abs(k) * .0045 - (.004 if h < .012 else 0), zz), (.0076, .008, h), .003))
        return d
    o = sdf_mesh("TK_instakill", f, (-.17, -.23, -.2), (.17, .17, .235), (120, 140, 150), BONE, 5200); b = Buf("eyes")
    for s in (-1, 1): [b.poly(q, "M_PkEye", C0) for q in ball((s * .054, .098, .02), .0125)]
    e = b.build(); e.name = "eyes"; bpy.ops.object.select_all(action='DESELECT'); e.select_set(True); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.join(); o.name = "TK_instakill"; return o


def ball(c, r, n=10, m=6):
    P = lambda i, j: V((c[0] + r * math.sin(math.pi * j / m) * math.cos(2 * math.pi * i / n), c[1] + r * math.sin(math.pi * j / m) * math.sin(2 * math.pi * i / n), c[2] - r * math.cos(math.pi * j / m)))
    return [([P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1)] if 0 < j < m - 1 else [P(i, j), P(i + 1, j + 1), P(i, j + 1)] if j == 0 else [P(i, j), P(i + 1, j), P(i, j + 1)]) for i in range(n) for j in range(m)]


def coin(b, c, r, t, mat, n=40, rim=.12):
    """Dik sikkə (üzü y): halqa, dişli kənar."""
    x, y, z = c; P = lambda a, q, yy: V((x + q * math.cos(a), y + yy, z + q * math.sin(a))); A = [2 * math.pi * i / n for i in range(n)]
    prof = [(0, -t * .32), (r * (1 - rim), -t * .32), (r * (1 - rim * .8), -t / 2), (r * .985, -t / 2), (r, -t * .4), (r, t * .4), (r * .985, t / 2), (r * (1 - rim * .8), t / 2), (r * (1 - rim), t * .32), (0, t * .32)]
    for (q0, y0), (q1, y1) in zip(prof, prof[1:]):
        for i in range(n):
            a, d = A[i], A[(i + 1) % n]; g = (.988 if i % 2 else 1) if q0 == q1 == r else 1; p = [P(a, q0 * g, y0), P(d, q0 * g, y0), P(d, q1 * g, y1), P(a, q1 * g, y1)]
            if q0 == 0: p = p[1:]
            if q1 == 0: p = p[:3]
            b.poly(p[::-1] if 0 else p, mat, C0)


def doublepoints():
    b = Buf("TK_doublepoints"); coin(b, (0, 0, 0), .215, .05, GOLD)
    T = [text("2X", (0, .014, -.004), math.pi, .235, "M_PkDarkGold", .012, 3), text("2X", (0, -.014, -.004), 0, .235, "M_PkDarkGold", .012, 3)]; return join(b, "TK_doublepoints", *T)


def nuke():
    """Köhnə aviabomba: zolaqlı gövdə, dörd qanad, halqalı stabilizator."""
    b = Buf("TK_nuke"); r = .095
    lathe(b, 0, 0, -.26, [(.001, 0), (.012, .004), (.022, .02), (.03, .022), (.06, .045), (.082, .08), (r, .13)], OLIVE, 20, C0); lathe(b, 0, 0, -.26, [(r, .13), (r * 1.003, .132), (r * 1.003, .165), (r, .167)], "M_TownYellow", 20, C0)
    lathe(b, 0, 0, -.26, [(r, .167), (r, .27), (.088, .31), (.06, .39), (.036, .45), (.03, .455), (.001, .455)], OLIVE, 20, C0); lathe(b, 0, 0, -.282, [(.001, 0), (.012, .002), (.012, .024), (.016, .026)], BRASS, 10, C0)
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2; d = V((math.cos(a), math.sin(a), 0)); n = V((-d.y, d.x, 0)) * .003; P = [V((0, 0, .05)) + d * .07, V((0, 0, .13)) + d * .112, V((0, 0, .235)) + d * .112, V((0, 0, .235)) + d * .02, V((0, 0, .06)) + d * .05]
        b.poly([p + n for p in P], OLIVE, C0); b.poly([p - n for p in P][::-1], OLIVE, C0)
        for i in range(5): b.poly([P[i] - n, P[(i + 1) % 5] - n, P[(i + 1) % 5] + n, P[i] + n], OLIVE, C0)
    lathe(b, 0, 0, .165, [(.112, 0), (.116, 0), (.116, .07), (.112, .07), (.112, 0)], OLIVE, 24, C0); bx(b, 0, .1, -.02, .03, .03, .012, IRON, .003); ring(b, (0, .112, -.0), .016, .004, (1, 0, 0), IRON, 12)
    return turn(b.build(), .25, .75, 0)


def carpenter():
    """Çəkic və iki mıx."""
    b = Buf("TK_carpenter"); lathe(b, 0, 0, -.25, [(.001, 0), (.016, 0), (.021, .02), (.021, .1), (.016, .16), (.0135, .3), (.014, .42), (.001, .42)], WOOD, 10, (0, .1, 1, 0))
    block(b, (0, 0, .165), (.05, .046, .05), 0, STEEL, .008, 0, R, C0); cyl(b, (.02, 0, .165), (.075, 0, .165), .019, STEEL, 14); lathe_x(b, .075, .165)
    for s in (-1, 1):                                                       # mıxçıxaran: iki əyri dil
        P = [(-.02, .02), (-.06, .02), (-.1, .006), (-.13, -.025)]; tube(b, [(x, s * (.008 + .006 * i), .165 + z) for i, (x, z) in enumerate(P)], .0125, STEEL, 6)
        tube(b, [(-.13, s * .026, .14), (-.137, s * .027, .128)], .006, STEEL, 5)
    for x, a in ((.09, .5), (.135, .2)): c, s = math.cos(a), math.sin(a); p = V((x, .02, -.18)); q = p + V((s * .13, 0, c * .13)); tube(b, [p, q], .005, STEEL, 6); cyl(b, q, q + V((s * .006, 0, c * .006)), .013, STEEL, 10); 
    return turn(b.build(), 0, -.5, 0)


def lathe_x(b, x, z): cyl(b, (x, 0, z), (x + .008, 0, z), .024, STEEL, 16); cyl(b, (x + .008, 0, z), (x + .03, 0, z), .026, STEEL, 16)


def firesale():
    """Qiymət etiketi: kəsik künclü karton, ip, faiz işarəsi."""
    b = Buf("TK_firesale"); W, H, t = .3, .42, .014; z0 = -.23; c = .075; o = [(-W / 2, z0), (W / 2, z0), (W / 2, z0 + H - c), (W / 2 - c, z0 + H), (-W / 2 + c, z0 + H), (-W / 2, z0 + H - c)]
    F = [V((x, t / 2, z)) for x, z in o]; B = [V((x, -t / 2, z)) for x, z in o]; b.poly(F[::-1], RED, C0); b.poly(B, RED, C0)
    for i in range(6): j = (i + 1) % 6; b.poly([B[j], B[i], F[i], F[j]][::-1], "M_PkCard", C0)
    k = .9; I = [V((x * k, t / 2 + .0012, (z - z0 - H / 2) * .93 + z0 + H / 2)) for x, z in o]
    for i in range(6): j = (i + 1) % 6; u = I[i].lerp(V((0, I[i].y, z0 + H / 2)), .035); v = I[j].lerp(V((0, I[j].y, z0 + H / 2)), .035); [b.poly(q, "M_PkCard", C0) for q in ([I[i], I[j], v, u][::-1], [V((p.x, -p.y, p.z)) for p in (I[i], I[j], v, u)])]
    hz = z0 + H - .05
    for s in (-1, 1): ring(b, (0, s * (t / 2 + .002), hz), .02, .006, (0, 1, 0), BRASS, 14); cyl(b, (0, s * (t / 2 + .0005), hz), (0, s * (t / 2 + .002), hz), .016, DARK, 14)
    tube(b, [(0, .012, hz), (.012, .02, hz + .06), (.045, .012, hz + .1), (.03, 0, hz + .135), (-.02, -.006, hz + .11), (-.012, -.018, hz + .05), (0, -.012, hz)], .0045, "M_PkRope", 6)
    T = [text("%", (0, s * (t / 2 + .001), z0 + .155), math.pi if s > 0 else 0, .27, "M_PkCard", .004, 3) for s in (1, -1)]; return turn(join(b, "TK_firesale", *T), 0, .22, 0)


def zombieblood():
    """Tibb şüşəsi: içində işıq verən qan, mis qapaq, bağlanmış etiket."""
    b = Buf("TK_zombieblood"); z = -.21
    lathe(b, 0, 0, z, [(.001, .012), (.083, .012), (.088, .02), (.088, .2), (.07, .235), (.001, .235)], "M_PkBlood", 18, C0); g = "M_PkGlass"
    lathe(b, 0, 0, z, [(.001, 0), (.09, 0), (.098, .012), (.098, .23), (.085, .27), (.045, .3), (.038, .31), (.038, .345)], g, 18, C0); lathe(b, 0, 0, z, [(.044, .335), (.05, .338), (.05, .352), (.044, .356)], g, 18, C0)
    lathe(b, 0, 0, z, [(.034, .33), (.034, .37), (.03, .39), (.001, .39)], "M_PkCork", 12, C0); lathe(b, 0, 0, z, [(.1, .055), (.1012, .055), (.1012, .15), (.1, .15)], "M_PkCard", 18, C0); tube(b, [(.042 * math.cos(a), .042 * math.sin(a), z + .318) for a in np.linspace(0, 6.4, 16)], .005, "M_PkRope", 5)
    D = [(0, .034), (.009, .014), (.0165, -.004), (.0155, -.018), (.008, -.027), (0, -.029), (-.008, -.027), (-.0155, -.018), (-.0165, -.004), (-.009, .014)]; b.poly([V((x * 1.25, .1035 - x * x * 1.2, z + .1 + h * 1.15)) for x, h in D][::-1], RED, C0)      # damcı nişanı
    return turn(b.build(), 0, .18, 0)


def manat(b, x, y, z, s, side, mat, w=.02):
    """Manat işarəsi: aşağısı açıq qövs və şaquli xətt."""
    n = 16; A = [math.radians(200 - 220 * i / n) for i in range(n + 1)]; tube(b, [(x + s * math.cos(a), y, z + s * math.sin(a) * 1.05 - s * .15) for a in A], w * .5, mat, 6); tube(b, [(x, y, z - s * .55), (x, y, z + s * 1.25)], w * .5, mat, 6)


def bonuspoints():
    """Pul kisəsi: ipli boğaz, manat işarəsi, dibində sikkələr."""
    b = Buf("TK_bonuspoints"); z = -.2; n = 48; P = [(.001, 0), (.1, .003), (.15, .035), (.172, .09), (.168, .15), (.14, .21), (.09, .262), (.052, .288), (.046, .3), (.062, .325), (.088, .355), (.08, .358), (.04, .33)]
    L = []
    for k, (r, h) in enumerate(P):
        q = []
        for i in range(n):
            a = 2 * math.pi * i / n; f = 1 + (.085 * math.sin(a * 8 + k * .25) if h > .2 else .05 * math.sin(a * 8 + k * .25) * (h / .2) ** 1.5 + .02 * math.sin(a * 3 + k * 1.3)) + (.03 * math.sin(a * 11) if h > .3 else 0); q.append(V((r * f * math.cos(a), r * f * math.sin(a) * .88, z + h + (.012 * math.sin(a * 7) if h > .34 else 0))))
        L.append(q)
    for A, B in zip(L, L[1:]):
        for i in range(n): j = (i + 1) % n; b.poly([A[i], A[j], B[j], B[i]], "M_PkSack", (0, .15, 1, 0))
    for h in (.291, .301): tube(b, [(.053 * math.cos(a), .047 * math.sin(a), z + h) for a in np.linspace(0, 6.3, 18)], .0065, "M_PkRope", 6)
    tube(b, [(.03, .045, z + .295), (.05, .075, z + .26), (.045, .11, z + .215)], .005, "M_PkRope", 5); tube(b, [(.02, .047, z + .295), (.0, .08, z + .255), (-.012, .115, z + .2)], .005, "M_PkRope", 5)
    y = .151; manat(b, 0, y, z + .11, .055, 1, "M_PkDarkGold", .017); manat(b, 0, -y, z + .11, .055, -1, "M_PkDarkGold", .017); o = b.build()
    for (x, yy, a, t) in ((.15, .11, .2, 1.45), (-.16, .1, -.6, 1.5), (.05, .19, 1.0, 1.3), (-.06, .17, .3, 1.55)):
        c = Buf("c"); coin(c, (0, 0, 0), .036, .009, GOLD, 18); e = turn(c.build(), t, 0, a, (x, yy, z + .012)); bpy.ops.object.select_all(action='DESELECT'); e.select_set(True); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.join()
    o.name = "TK_bonuspoints"; return o


def kerkes():
    b = Buf("TK_KerkesAmmo")
    for i, (x, y) in enumerate(((-.03, 0), (0, .012), (.03, -.004), (-.015, -.026), (.017, -.03))): bullet(b, x, y, -.07 + R.uniform(-.004, .004), 1.0, 9)
    lathe(b, 0, -.008, -.03, [(.052, 0), (.054, 0), (.054, .018), (.052, .018)], "M_PkRope", 14, C0); b.build(); b = Buf("TK_KerkesPoints"); coin(b, (0, 0, 0), .075, .018, GOLD, 26); manat(b, 0, .007, 0, .03, 1, "M_PkDarkGold", .009); manat(b, 0, -.007, 0, .03, -1, "M_PkDarkGold", .009); b.build()


def tombstone():
    """Köhnə məzar daşı: tağ başlı lövhə, oyma haşiyə, çat, kürsü."""
    b = Buf("TK_Tombstone"); W, D, H = .5, .13, .82; z0 = -.4; n = 14; S = "M_TownTrim"; o = [(-W / 2, z0), (W / 2, z0)] + [(W / 2 * math.cos(math.pi * i / n), z0 + H - W / 2 + W / 2 * math.sin(math.pi * i / n) * 1.05) for i in range(n + 1)]
    F = [V((x, D / 2, z)) for x, z in o]; B = [V((x, -D / 2, z)) for x, z in o]; b.poly(F[::-1], S, (0, .5, 1, 0)); b.poly(B, S, (0, .5, 1, 0)); m = len(o)
    for i in range(m): j = (i + 1) % m; b.poly([B[i], B[j], F[j], F[i]], S, (0, .4, 1, 0))
    k = [(x * .82, (z - z0) * .9 + z0 + .04) for x, z in o]
    for i in range(1, m): j = (i + 1) % m; bar(b, (k[i][0], D / 2 + .004, k[i][1]), (k[j][0], D / 2 + .004, k[j][1]), .012, .02, S, .2)
    block(b, (0, 0, z0 - .02), (W + .16, D + .14, .13), 0, S, .02, .008, R, (0, .6, 1, 0)); tube(b, [(-.12, D / 2 + .002, .33), (-.06, D / 2 + .002, .2), (-.09, D / 2 + .002, .1), (.0, D / 2 + .002, -.04)], .005, DARK, 4)
    ring(b, (0, D / 2 + .004, .2), .07, .012, (0, 1, 0), S, 18); [bar(b, (0, D / 2 + .004, .2), (.07 * math.cos(a), D / 2 + .004, .2 + .07 * math.sin(a)), .01, .012, S, .2) for a in (.52, 1.57, 2.62, 3.67, 4.71, 5.76)]
    return b.build()


PK = {"M_PkOlive": ((.10, .125, .055), .5, 0, None), "M_PkBrass": ((.78, .50, .16), .28, .9, None), "M_PkLead": ((.42, .20, .12), .35, .9, None), "M_PkBone": ((.70, .62, .47), .6, 0, None), "M_PkGold": ((.95, .62, .16), .26, .95, None), "M_PkDarkGold": ((.42, .20, .035), .35, .9, None),
      "M_PkSteel": ((.42, .43, .45), .32, .9, None), "M_PkRed": ((.55, .03, .025), .5, 0, None), "M_PkCard": ((.80, .72, .55), .75, 0, None), "M_PkRope": ((.45, .32, .17), .85, 0, None), "M_PkSack": ((.27, .17, .085), .9, 0, None), "M_PkCork": ((.42, .27, .14), .8, 0, None),
      "M_PkStencil": ((.78, .72, .5), .7, 0, None), "M_PkEye": ((1, .25, .08), .4, 0, (1.0, .16, .03, 2.2)), "M_PkBlood": ((.30, .004, .006), .25, 0, (1.0, .012, .01, .28)), "M_PkGlass": ((.35, .42, .4), .08, 0, None)}


def build(): maxammo(); instakill(); doublepoints(); nuke(); carpenter(); firesale(); zombieblood(); bonuspoints(); kerkes(); tombstone()


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True); a = sys.argv[1:]; build(); bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(a[0]))
    for o in bpy.data.objects:
        if o.type == 'MESH': o.data.calc_loop_triangles(); d = o.dimensions; print(f"  {o.name}: {len(o.data.loop_triangles)} üçbucaq, {d.x:.2f} x {d.y:.2f} x {d.z:.2f}")
    if "--export" in a:
        bpy.ops.object.select_all(action='SELECT'); bpy.ops.export_scene.fbx(filepath=a[a.index("--export") + 1], use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', bake_space_transform=True, object_types={'MESH'}, mesh_smooth_type='OFF', colors_type='LINEAR', path_mode='STRIP', embed_textures=False, add_leaf_bones=False, use_tspace=False)
    if "--sheet" in a:
        O = ["maxammo", "instakill", "doublepoints", "nuke", "carpenter", "firesale", "zombieblood", "bonuspoints"]
        for i, k in enumerate(O): o = bpy.data.objects["TK_" + k]; o.location = (-(i % 4) * .62, -(i // 4) * 0, .3 + (1 - i // 4) * .62); o.rotation_euler = (0, 0, .35)
        bpy.data.objects["TK_KerkesAmmo"].location = (-2.35, 0, .9); bpy.data.objects["TK_KerkesPoints"].location = (-2.35, 0, .65); bpy.data.objects["TK_Tombstone"].location = (-2.55, -.4, .45)
        g = Buf("Floor"); g.poly([(3, 3, 0), (-6, 3, 0), (-6, -1.2, 0), (3, -1.2, 0)][::-1], "M_TownGround", (0, .4, 1, 0)); g.poly([(3, -1.2, 0), (-6, -1.2, 0), (-6, -1.2, 3), (3, -1.2, 3)][::-1], "M_TownWallB", (.3, .4, 1, 0)); g.build(); preview.setup()
        for n, (c, ro, me, em) in PK.items():
            m = bpy.data.materials.get(n)
            if not m: continue
            m.use_nodes = True; p = m.node_tree.nodes["Principled BSDF"]; p.inputs["Base Color"].default_value = (*c, 1); p.inputs["Roughness"].default_value = ro; p.inputs["Metallic"].default_value = me
            if em: p.inputs["Emission Color"].default_value = (*em[:3], 1); p.inputs["Emission Strength"].default_value = em[3]
            if n == "M_PkGlass": p.inputs["Alpha"].default_value = .28
        w = bpy.data.worlds.new("W"); bpy.context.scene.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.12, .15, .22, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .6
        for (p, e, c) in (((.8, 2.2, 2.4), 70, (1, .8, .55)), ((-3.6, 1.6, 1.6), 40, (.55, .7, 1))): l = bpy.data.lights.new("A", 'AREA'); l.energy = e; l.size = 1.0; l.color = c; q = bpy.data.objects.new("A", l); q.location = p; q.rotation_euler = (V((-1, 0, .6)) - V(p)).to_track_quat('-Z', 'Y').to_euler(); bpy.context.scene.collection.objects.link(q)
        preview.render(a[a.index("--sheet") + 1], (-1.05, 3.4, .85), (-1.05, 0, .62), 46, *((960, 540, 20) if "--fast" in a else (1600, 900, 48)), 0)
