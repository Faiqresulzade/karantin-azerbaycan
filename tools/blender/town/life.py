"""Küçəni canlandıran modellər (TL_*): qarğa, siçovul, küp, yeşik, şüşə qablar, radio, asma lampa, paltar, helikopter, qəzet.
   Ön üz +y. python3 life.py out.blend [--export Life.fbx] [--sheet out.jpg [--fast]]"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, numpy as np
from mathutils import Vector as V, Matrix
from kit import *
import preview
from baku import text, lathe
from interact import bx, bar, cyl, ring, join, rivets, quad
from pickups import sdf_mesh, ball, turn

R = random.Random(4); WOOD, IRON, DARK, COP = "M_TownWood", "M_TownIron", "M_TownDark", "M_TownCopper"; C0 = (0, .1, 1, 0); CROW, BEAK = "M_LfCrow", "M_LfBeak"
L = lambda *a: np.sqrt(sum(i * i for i in a))
def ell(x, y, z, c, r): return (L((x - c[0]) / r[0], (y - c[1]) / r[1], (z - c[2]) / r[2]) - 1) * min(r)
def su(a, b, k): h = np.clip(.5 + .5 * (b - a) / k, 0, 1); return b * (1 - h) + a * h - k * h * (1 - h)


def add(o, b):
    e = b.build() if isinstance(b, Buf) else b; bpy.ops.object.select_all(action='DESELECT'); e.select_set(True); o.select_set(True); bpy.context.view_layer.objects.active = o; n = o.name; bpy.ops.object.join(); o.name = n; return o


def two(b, pts, mat, col=C0): b.poly(pts, mat, col); b.poly(pts[::-1], mat, col)


def crow():
    """Qarğa: oturan (yığılmış qanad), uçan gövdə, bir qanad (sağ; pivot çiyində), sol üçün güzgü."""
    def body(name, fly):
        def f(x, y, z):
            if fly: d = ell(x, y, z, (0, 0, 0), (.055, .13, .052)); d = su(d, ell(x, y, z, (0, .125, .02), (.034, .045, .034)), .03)
            else: d = ell(x, y * .86 + z * .5, z * .86 - y * .5, (0, .03, .13), (.06, .125, .062)); d = su(d, ell(x, y, z, (0, .085, .245), (.036, .046, .037)), .035)
            return d
        o = sdf_mesh(name, f, (-.1, -.2, -.09), (.1, .2, .32), (44, 80, 80), CROW, 520); b = Buf("p"); hy, hz = (.16, .018) if fly else (.12, .243)
        for s in (-1, 1): two(b, [(0, hy + .062, hz - .01), (s * .011, hy, hz + .004), (0, hy, hz + .014)], BEAK); two(b, [(0, hy + .056, hz - .012), (s * .01, hy, hz - .004), (0, hy, hz - .012)], BEAK)
        for s in (-1, 1): [b.poly(q, "M_LfEye", C0) for q in ball((s * .03, hy - .015, hz + .012), .006, 6, 4)]
        ty, tz = (-.11, .0) if fly else (-.105, .075); dz = -.02 if fly else -.075
        for i in range(-2, 3): a = i * .17; q = V((math.sin(a) * .13, -math.cos(a) * .13, dz)); p = V((i * .008, ty, tz)); w = V((.013, 0, 0)); two(b, [p - w, p + w, p + q + w * 1.1, p + q - w * 1.1], CROW)
        if not fly:
            for s in (-1, 1):
                P = [V((s * .052, .07, .19)), V((s * .066, .0, .165)), V((s * .05, -.1, .085)), V((s * .02, -.185, .03)), V((s * .04, -.09, .06)), V((s * .058, .01, .1))]; two(b, P, CROW, (0, .3, 1, 0))
                tube(b, [(s * .025, .01, .09), (s * .028, .015, .0)], .005, BEAK, 5); [tube(b, [(s * .028, .015, .004), (s * .028 + t * .02, .015 + (.04 if t is not None and abs(t) < 2 else 0), .003)], .0035, BEAK, 4) for t in (-1, 0, 1)]
        return add(o, b)
    body("TL_CrowSit", False); body("TL_CrowFly", True); b = Buf("TL_CrowWing"); n = 8
    for i in range(3): x0, x1 = .1 * i, .1 * (i + 1); c = lambda x: .075 - .03 * (x / .3); two(b, [(x0, c(x0), .004), (x1, c(x1) + .012 * math.sin(x1 * 9), .004), (x1, -.05, 0), (x0, -.055, 0)], CROW)
    for i in range(n): t = i / (n - 1); a = -1.45 + t * 1.55; p = V((.05 + .25 * min(1, t * 1.35), -.045 + .05 * max(0, t - .7), 0)); d = V((math.cos(a), math.sin(a), 0)) * (.1 + .09 * t); w = V((-d.y, d.x, 0)).normalized() * .016; two(b, [p - w, p + d - w * .5, p + d * 1.04, p + d + w * .6, p + w], CROW, (0, .25, 1, 0))
    b.build()


def rat():
    def f(x, y, z):
        d = ell(x, y, z, (0, -.02, .045), (.036, .085, .04)); d = su(d, ell(x, y, z, (0, .065, .04), (.024, .045, .025)), .03); d = su(d, ell(x, y, z, (0, .108, .034), (.011, .02, .011)), .015)
        for s in (-1, 1): d = su(d, ell(x, y, z, (s * .03, -.06, .02), (.014, .03, .02)), .012)
        return d
    o = sdf_mesh("TL_Rat", f, (-.06, -.13, 0.0), (.06, .14, .1), (40, 84, 34), "M_LfRat", 700); b = Buf("p")
    tube(b, [(0, -.1, .035), (.012, -.15, .02), (-.008, -.2, .012), (.014, -.25, .012), (.0, -.3, .01)], .0045, "M_LfSkin", 5)
    for s in (-1, 1):
        [b.poly(q, "M_LfEye", C0) for q in ball((s * .015, .085, .05), .0038, 6, 4)]; ring(b, (s * .02, .058, .068), .009, .003, (s * .4, 1, .2), "M_LfSkin", 8); two(b, [(s * (.02 + .009 * math.cos(a)), .058, .068 + .009 * math.sin(a)) for a in np.linspace(0, 5.5, 7)], "M_LfSkin")
        tube(b, [(s * .02, .04, .02), (s * .022, .055, .003)], .004, "M_LfSkin", 4)
    [b.poly(q, "M_LfSkin", C0) for q in ball((0, .128, .035), .0045, 6, 4)]; return add(o, b)


def pots():
    b = Buf("TL_Jar"); K = "M_LfClay"
    P = [(.001, 0), (.1, 0), (.12, .03), (.17, .14), (.195, .25), (.185, .34), (.14, .41), (.095, .445), (.09, .47), (.115, .5), (.12, .515), (.105, .52), (.08, .48), (.07, .4)]; lathe(b, 0, 0, 0, P, K, 18, (0, .3, 1, 0)); lathe(b, 0, 0, .28, [(.194, 0), (.2, .01), (.194, .02)], "M_LfClayD", 18, C0); lathe(b, 0, 0, .2, [(.185, 0), (.192, .008), (.19, .016)], "M_LfClayD", 18, C0)
    for s in (-1, 1): tube(b, [(s * .1, 0, .47), (s * .16, 0, .475), (s * .2, 0, .42), (s * .19, 0, .33)], .014, K, 7)
    b.build(); b = Buf("TL_JarStub"); n = 18                              # qırılandan sonra qalan dib
    for i in range(n):
        a, c = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n; h = lambda k: .07 + .07 * abs(math.sin(k * 2.3)) + .03 * math.sin(k * 5); P2 = lambda t, r, z: (r * math.cos(t), r * math.sin(t), z); r0 = lambda z: .12 + (z - .03) * .46
        two(b, [P2(a, .1, 0), P2(c, .1, 0), P2(c, .12, .03), P2(a, .12, .03)], K); two(b, [P2(a, .12, .03), P2(c, .12, .03), P2(c, r0(h(c)), h(c)), P2(a, r0(h(a)), h(a))], K)
    b.poly([(.1 * math.cos(2 * math.pi * i / n), .1 * math.sin(2 * math.pi * i / n), .01) for i in range(n)], "M_LfClayD", C0); b.build()
    b = Buf("TL_Shard"); G = [[V((.09 * u, .015 - .03 * u * u, .07 * v + .01 * math.sin(u * 5))) for u in (-1 + .3 * abs(v), 0, 1 - .4 * abs(v))] for v in (-1, 0, 1)]
    for i in range(2):
        for j in range(2): q = [G[i][j], G[i][j + 1], G[i + 1][j + 1], G[i + 1][j]]; b.poly(q, K, C0); b.poly([p - V((0, .012, 0)) for p in q][::-1], "M_LfClayD", C0)
    b.build()


def crate():
    b = Buf("TL_Crate"); S = .5
    for z in range(4):
        zz = .065 + z * .123
        for s in (-1, 1): bar(b, (-S / 2, s * (S / 2 - .01), zz), (S / 2, s * (S / 2 - .01), zz), .018, .112, WOOD, .2 + .1 * (z % 2)); bar(b, (s * (S / 2 - .01), -S / 2 + .02, zz), (s * (S / 2 - .01), S / 2 - .02, zz), .018, .112, WOOD, .25)
    for sx in (-1, 1):
        for sy in (-1, 1): bx(b, sx * (S / 2 + .004), sy * (S / 2 + .004), .25, .05, .05, .5, WOOD, .006, .35)
    for i in range(4): x = -S / 2 + .065 + i * .123; bar(b, (x, -S / 2, .5), (x, S / 2, .5), .112, .018, WOOD, .15 + .1 * (i % 2))
    for s in (-1, 1): bar(b, (-S / 2, s * (S / 2 + .012), .06), (S / 2, s * (S / 2 + .012), .44), .02, .07, WOOD, .4)
    rivets(b, [(x, z) for x in (-.2, .2) for z in (.07, .43)], S / 2 + .026, .006); join(b, "TL_Crate", text("MEYVƏ", (0, S / 2 + .0015, .25), math.pi, .1, "M_TownDark", 0, 1))
    b = Buf("TL_Plank"); bar(b, (-.2, 0, 0), (.2, 0, 0), .1, .018, WOOD, .3); b.build()


def bottles():
    b = Buf("TL_Bottles"); W, D, H = .42, .3, .17
    for s in (-1, 1): [bar(b, (-W / 2, s * D / 2, z), (W / 2, s * D / 2, z), .014, .045, "M_LfCratePl", .2) for z in (.03, .14)]; [bar(b, (s * W / 2, -D / 2, z), (s * W / 2, D / 2, z), .014, .045, "M_LfCratePl", .2) for z in (.03, .14)]
    for sx in (-1, 1):
        for sy in (-1, 1): bx(b, sx * W / 2, sy * D / 2, H / 2, .03, .03, H, "M_LfCratePl", .005, .2)
    bx(b, 0, 0, .01, W, D, .012, "M_LfCratePl", .003, .4)
    for i in range(4):
        for j in range(3):
            if (i, j) in ((3, 0), (1, 2)): continue
            x, y = -W / 2 + .06 + i * .1, -D / 2 + .055 + j * .095; lathe(b, x, y, .016, [(.001, 0), (.034, 0), (.036, .01), (.036, .15), (.026, .19), (.014, .215), (.013, .27), (.016, .272), (.016, .285), (.001, .285)], "M_LfBottle", 9, C0); lathe(b, x, y, .016, [(.0365, .06), (.0365, .115)], "M_LfLabel", 9, C0)
    b.build()


def radio():
    b = Buf("TL_Radio"); W, D, H = .46, .2, .28; z = H / 2 + .012; bx(b, 0, 0, z, W, D, H, "M_LfRadio", .028, .2); f = D / 2 + .001
    quad(b, -.205, .045, .05, .245, f, "M_LfCloth"); [bar(b, (-.205 + i * .0277, f + .002, .05), (-.205 + i * .0277, f + .002, .245), .004, .005, COP, .2) for i in range(10)]
    quad(b, .07, .205, .165, .245, f, "M_LfDial"); [bar(b, a, c, .005, .006, COP, .2) for a, c in (((.065, f + .002, .16), (.21, f + .002, .16)), ((.065, f + .002, .25), (.21, f + .002, .25)), ((.065, f + .002, .16), (.065, f + .002, .25)), ((.21, f + .002, .16), (.21, f + .002, .25)))]
    bar(b, (.12, f + .003, .168), (.12, f + .003, .242), .002, .003, "M_PkRed")
    for x in (.1, .175): cyl(b, (x, D / 2, .1), (x, D / 2 + .022, .1), .027, "M_TownBoard", 16); cyl(b, (x, D / 2 + .022, .1), (x, D / 2 + .025, .1), .02, COP, 16)
    for sx in (-1, 1): [bx(b, sx * .19, sy * .07, .006, .03, .03, .012, DARK, .003) for sy in (-1, 1)]
    tube(b, [(.17, -.06, .29), (.27, -.08, .62)], .0025, "M_PkSteel", 5); [b.poly(q, "M_PkSteel", C0) for q in ball((.27, -.08, .62), .006, 6, 4)]; join(b, "TL_Radio", text("XƏZƏR", (.137, f + .001, .062), math.pi, .032, COP, 0, 1))
    b = Buf("TL_Stool"); bx(b, 0, 0, .44, .5, .3, .035, WOOD, .01, .3); [bar(b, (sx * .2, sy * .11, .43), (sx * .23, sy * .13, 0), .04, .04, WOOD, .4) for sx in (-1, 1) for sy in (-1, 1)]; [bar(b, (-.215, sy * .12, .2), (.215, sy * .12, .2), .025, .03, WOOD, .35) for sy in (-1, 1)]; b.build()


def lamp():
    """Asma lampa: pivot yuxarıda (0, 0, 0), aşağı sallanır."""
    b = Buf("TL_Lamp"); tube(b, [(0, 0, 0), (0, 0, -.5)], .006, IRON, 5); lathe(b, 0, 0, -.62, [(.2, 0), (.205, .004), (.19, .03), (.12, .07), (.045, .1), (.035, .16), (.001, .17)], "M_LfEnamel", 18, (0, .3, 1, 0)); lathe(b, 0, 0, -.62, [(.035, .1), (.12, .066), (.188, .027), (.2, 0)], "M_LfEnamelIn", 18, C0)
    [b.poly(q, "M_TownBulb", C0) for q in ball((0, 0, -.6), .036, 10, 7)]; b.build()


def laundry():
    """Paltar: pivot yuxarı kənarın ortası; rəngin R kanalı yellənmə payıdır (0 ipdə, 1 aşağıda)."""
    def sheet(name, W, H, mat, nx=8, nz=7, cut=None):
        b = Buf(name)
        for i in range(nx):
            for k in range(nz):
                u0, u1, v0, v1 = i / nx, (i + 1) / nx, k / nz, (k + 1) / nz
                if cut and not cut((u0 + u1) / 2, (v0 + v1) / 2): continue
                P = lambda u, v: V(((u - .5) * W, .02 * math.sin(u * 9 + v * 3) * v, -v * H - .03 * math.sin(math.pi * u) * (1 - v))); q = [P(u0, v1), P(u1, v1), P(u1, v0), P(u0, v0)]; c = [(v1, .2, 1, 0), (v1, .2, 1, 0), (v0, .2, 1, 0), (v0, .2, 1, 0)]; uv = [(u0, 1 - v1), (u1, 1 - v1), (u1, 1 - v0), (u0, 1 - v0)]; b.poly(q, mat, c, uv=uv)
        for x in (-W * .4, W * .4): block(b, (x, 0, .01), (.012, .02, .06), 0, WOOD, .003, 0, R, (0, .2, 1, 0))
        return b.build(merge=True)
    sheet("TL_ClothSheet", 1.25, 1.15, "M_LfSheet"); sheet("TL_ClothCarpet", .8, 1.2, "M_TownCarpet")
    def grid(b, f, nx, nz, mat):
        """f(u, v) -> (x, aşağı məsafə); yellənmə payı ipdən olan məsafədir."""
        for i in range(nx):
            for k in range(nz):
                q = [(i, k + 1), (i + 1, k + 1), (i + 1, k), (i, k)]; P = []; c = []; uv = []
                for a, d in q: x, y = f(a / nx, d / nz); P.append(V((x, .012 * math.sin(x * 23) * min(1, y * 3), -y))); c.append((min(1, y / .95), .2, 1, 0)); uv.append((x + .5, 1 - y))
                b.poly(P, mat, c, uv=uv)
    def pegs(b, xs): [block(b, (x, 0, .01), (.012, .02, .06), 0, WOOD, .003, 0, R, (0, .2, 1, 0)) for x in xs]
    # köynək çiyinlərindən asılıb: yaxa oyuğu, düz ətək, aşağı sallanan qollar
    b = Buf("TL_ClothShirt"); neck = lambda u: .075 * math.exp(-((u - .5) / .13) ** 2)
    def body(u, v): w = .245 - .03 * math.sin(math.pi * min(1, v * 1.3)) + .02 * v; top = neck(u) + .035 * (2 * abs(u - .5)) ** 2; return (2 * u - 1) * w, top + (.70 - top + .02 * math.sin(math.pi * u)) * v
    grid(b, body, 12, 8, "M_LfShirt")
    for s in (-1, 1):
        def sleeve(u, v, s=s): # u eninə, v uzunluğuna
            ax, ay = .215 + .13 * v ** .8, .04 + .50 * v; w = .092 - .028 * v; return s * (ax + (u - .25) * 2 * w * (.95 - .15 * v)), ay + (u - .5) * .10 * (1 - v) - .02 * u
        grid(b, (lambda u, v, f=sleeve: f(u, v)) if s > 0 else (lambda u, v, f=sleeve: f(1 - u, v)), 4, 7, "M_LfShirt")
    pegs(b, (-.2, .2)); b.build(merge=True)
    # şalvar kəmərindən: iki balaq
    b = Buf("TL_ClothTrousers"); grid(b, lambda u, v: ((2 * u - 1) * (.205 + .012 * v), .26 * v + .012 * math.sin(math.pi * u) * (1 - v)), 8, 3, "M_LfDenim")
    for s in (-1, 1):
        def leg(u, v, s=s): x0, x1 = .004 + .035 * v, .217 - .012 * v; return s * (x0 + (x1 - x0) * u), .26 + .70 * v + .01 * math.sin(math.pi * u) * v
        grid(b, (lambda u, v, f=leg: f(u, v)) if s > 0 else (lambda u, v, f=leg: f(1 - u, v)), 4, 7, "M_LfDenim")
    pegs(b, (-.17, .17)); b.build(merge=True)


def heli():
    """Patrul helikopteri (siluet üçün, uzaqdan): gövdə, quyruq, mühərrik; pərlər ayrıca. Burnu +y."""
    H = "M_LfHeli"
    def f(x, y, z):
        d = ell(x, y, z, (0, 1.2, 0), (1.25, 4.4, 1.35)); d = np.maximum(d, -(z + 1.1)); d = su(d, ell(x, y, z, (0, .2, 1.5), (.8, 2.6, .7)), .5)
        t = L(x, (z - .75 - np.clip(-y - 3, 0, 9) * .06)) - (.75 - np.clip(-y - 2, 0, 8) * .062); d = su(d, np.maximum(np.maximum(t, y - 0), -(y + 9.6)), .6); return d
    o = sdf_mesh("TL_Heli", f, (-1.9, -10, -1.6), (1.9, 6, 2.6), (40, 150, 46), H, 2600); b = Buf("p")
    two(b, [(0, -8.4, 1.4), (0, -9.9, 1.3), (0, -10.9, 3.3), (0, -9.9, 3.3)], H); two(b, [(-1.4, -8.6, 1.15), (1.4, -8.6, 1.15), (1.4, -9.3, 1.15), (-1.4, -9.3, 1.15)], H)
    for s in (-1, 1): cyl(b, (s * 1.35, -1.6, -.75), (s * 1.35, 1.4, -.75), .36, H, 12); tube(b, [(s * 1.0, -.4, -1.0), (s * 1.8, -.6, -1.75)], .07, H, 6); cyl(b, (s * 1.7, -.6, -1.75), (s * 1.95, -.6, -1.75), .38, "M_TownBlack", 12); quad(b, s * .55 - .42, s * .55 + .42, .05, .85, 5.02 if 0 else 4.75, "M_LfHeliGlass")
    cyl(b, (0, 3.6, -1.1), (0, 3.6, -1.75), .1, H, 8); cyl(b, (-.16, 4.2, -1.25), (.16, 4.2, -1.25), .16, "M_TownBlack", 10); cyl(b, (0, .2, 2.0), (0, .2, 2.75), .16, "M_TownBlack", 10)
    for i in range(4): bx(b, 1.262, 2.8 - i * 1.2, .35, .03, .45, .45, "M_LfHeliGlass", .02); bx(b, -1.262, 2.8 - i * 1.2, .35, .03, .45, .45, "M_LfHeliGlass", .02)
    add(o, b); b = Buf("TL_HeliRotor"); cyl(b, (0, 0, -.12), (0, 0, .12), .35, "M_TownBlack", 10)
    for i in range(5): a = 2 * math.pi * i / 5; d = V((math.cos(a), math.sin(a), 0)); n = V((-d.y, d.x, 0)) * .24; two(b, [d * .3 - n, d * 9.6 - n + V((0, 0, .25)), d * 9.6 + n + V((0, 0, .25)), d * .3 + n], "M_TownBlack")
    b.build(); b = Buf("TL_HeliTail")
    for i in range(3): a = 2 * math.pi * i / 3; d = V((0, math.cos(a), math.sin(a))); n = V((0, -d.z, d.y)) * .12; two(b, [-n, d * 1.7 - n, d * 1.7 + n, n], "M_TownBlack")
    b.build()


def paper():
    b = Buf("TL_Paper"); W, H, n = .3, .42, 4
    for i in range(n):
        for k in range(n): P = lambda u, v: V(((u - .5) * W, (v - .5) * H, .018 * math.sin(u * 4) * math.cos(v * 5) + .02 * (u - .5) ** 2 * 4)); u0, u1, v0, v1 = i / n, (i + 1) / n, k / n, (k + 1) / n; q = [P(u0, v0), P(u1, v0), P(u1, v1), P(u0, v1)]; uv = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]; b.poly(q, "M_LfPaper", C0, uv=uv); b.poly([p - V((0, 0, .001)) for p in q][::-1], "M_LfPaper", C0, uv=uv[::-1])
    b.build(merge=False)


LF = {"M_LfCrow": ((.012, .012, .016), .38, 0, None), "M_LfBeak": ((.05, .045, .04), .5, 0, None), "M_LfEye": ((.01, .008, .005), .1, 0, None), "M_LfRat": ((.11, .085, .065), .85, 0, None), "M_LfSkin": ((.42, .23, .19), .6, 0, None), "M_LfClay": ((.42, .19, .10), .75, 0, None), "M_LfClayD": ((.22, .09, .05), .8, 0, None),
      "M_LfBottle": ((.05, .17, .09), .08, 0, None), "M_LfLabel": ((.7, .62, .45), .7, 0, None), "M_LfCratePl": ((.36, .07, .05), .5, 0, None), "M_LfRadio": ((.17, .07, .035), .3, 0, None), "M_LfCloth": ((.36, .28, .17), .9, 0, None), "M_LfDial": ((.9, .6, .25), .4, 0, (1, .55, .18, 1.6)), "M_LfEnamel": ((.05, .16, .13), .3, 0, None), "M_LfEnamelIn": ((.8, .76, .66), .4, 0, None),
      "M_LfSheet": ((.66, .62, .54), .9, 0, None), "M_LfShirt": ((.5, .16, .12), .9, 0, None), "M_LfDenim": ((.1, .15, .25), .9, 0, None), "M_LfHeli": ((.05, .06, .05), .5, .2, None), "M_LfHeliGlass": ((.02, .03, .04), .1, 0, None), "M_LfPaper": ((.6, .56, .46), .9, 0, None), "M_PkRed": ((.55, .03, .025), .5, 0, None), "M_PkSteel": ((.42, .43, .45), .32, .9, None)}


def build(): crow(); rat(); pots(); crate(); bottles(); radio(); lamp(); laundry(); heli(); paper()


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True); a = sys.argv[1:]; build(); bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(a[0]))
    for o in bpy.data.objects:
        if o.type == 'MESH': o.data.calc_loop_triangles(); d = o.dimensions; print(f"  {o.name}: {len(o.data.loop_triangles)} üçbucaq, {d.x:.2f} x {d.y:.2f} x {d.z:.2f}")
    if "--export" in a:
        bpy.ops.object.select_all(action='SELECT'); bpy.ops.export_scene.fbx(filepath=a[a.index("--export") + 1], use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', bake_space_transform=True, object_types={'MESH'}, mesh_smooth_type='OFF', colors_type='LINEAR', path_mode='STRIP', embed_textures=False, add_leaf_bones=False, use_tspace=False)
    if "--sheet" in a:
        X = dict(TL_CrowSit=(1.5, .9, .9, 2.2), TL_CrowFly=(.9, .9, 1.35, 2.2), TL_CrowWing=(.9 - .11, .9, 1.38, 2.2), TL_Rat=(1.45, 1.0, .62, 2.4), TL_Jar=(.85, .4, 0, 1), TL_JarStub=(.4, .9, 0, 1), TL_Shard=(.15, 1.0, .06, 1), TL_Crate=(-.05, .1, 0, 1), TL_Plank=(-.1, .9, .02, 1), TL_Bottles=(-.7, .3, 0, 1), TL_Stool=(-1.4, .1, 0, 1), TL_Radio=(-1.4, .1, .46, 1), TL_Lamp=(-.6, .2, 1.9, 1), TL_ClothSheet=(-1.7, -.6, 2.15, .8), TL_ClothShirt=(-.75, -.7, 2.15, .8), TL_ClothTrousers=(.1, -.7, 2.15, .8), TL_ClothCarpet=(.75, -.8, 2.15, .8), TL_Heli=(1.9, -.9, 1.95, .055), TL_HeliRotor=(1.9, -.9 + .011, 2.1, .055), TL_HeliTail=(1.87, -1.4, 2.05, .055), TL_Paper=(.75, 1.15, .02, 1))
        for k, (x, y, z, s) in X.items(): o = bpy.data.objects[k]; o.location = (-x * -1 if 0 else x, y, z); o.scale = (s,) * 3; o.rotation_euler = (0, 0, .5 if "Cloth" not in k and "Wing" not in k else 0)
        bpy.data.objects["TL_Rat"].rotation_euler = (0, 0, 1.2); bpy.data.objects["TL_Heli"].rotation_euler = (0, 0, 1.3); g = Buf("Floor"); g.poly([(4, 3, 0), (-4, 3, 0), (-4, -1.3, 0), (4, -1.3, 0)][::-1], "M_TownGround", (0, .4, 1, 0)); g.poly([(4, -1.3, 0), (-4, -1.3, 0), (-4, -1.3, 3), (4, -1.3, 3)][::-1], "M_TownWallB", (.3, .4, 1, 0)); g.build(); preview.setup()
        for n, (c, ro, me, em) in LF.items():
            m = bpy.data.materials.get(n)
            if not m: continue
            m.use_nodes = True; p = m.node_tree.nodes["Principled BSDF"]; p.inputs["Base Color"].default_value = (*c, 1); p.inputs["Roughness"].default_value = ro; p.inputs["Metallic"].default_value = me
            if em: p.inputs["Emission Color"].default_value = (*em[:3], 1); p.inputs["Emission Strength"].default_value = em[3]
        w = bpy.data.worlds.new("W"); bpy.context.scene.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.2, .24, .32, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .8
        for (p, e, c) in (((2.2, 3.0, 2.8), 120, (1, .85, .6)), ((-2.6, 2.4, 1.8), 60, (.6, .75, 1))): l = bpy.data.lights.new("A", 'AREA'); l.energy = e; l.size = 1.2; l.color = c; q = bpy.data.objects.new("A", l); q.location = p; q.rotation_euler = (V((0, 0, .8)) - V(p)).to_track_quat('-Z', 'Y').to_euler(); bpy.context.scene.collection.objects.link(q)
        preview.render(a[a.index("--sheet") + 1], (0, 4.4, 1.25), (0, 0, 1.02), 56, *((960, 540, 20) if "--fast" in a else (1600, 900, 48)), 0)
