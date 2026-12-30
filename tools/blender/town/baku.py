"""Bakı detalları: lövhə, xalça, şəbəkə pəncərə, baştağ, günbəz, taxta qapı, mis qab, nar yeşiyi, təndir, samovar, Qız Qalası."""
import math, random, bpy
from mathutils import Vector as V
from kit import *


def text(body, pos, rot, size, mat="M_TownText", ext=0.0, res=2):
    """Lövhə yazısı (mesh). rot: lövhənin divar bucağı (Frame.rot)."""
    c = bpy.data.curves.new("SignText", 'FONT'); c.body = body; c.size = size; c.extrude = ext; c.resolution_u = res; c.align_x = 'CENTER'; c.align_y = 'CENTER'; o = bpy.data.objects.new("SignText", c); bpy.context.scene.collection.objects.link(o)
    o.location = pos; o.rotation_euler = (math.pi / 2, 0, rot); o.data.materials.append(bpy.data.materials.get(mat) or bpy.data.materials.new(mat))
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.convert(target='MESH'); return o


def shop_sign(b, f, body, u, v, w, size=.4, mat="M_TownText", board="M_TownBoard", rnd=random):
    """Dükan lövhəsi: taxta lövhə, haşiyə, qabarıq hərflər."""
    beam(b, f.at(u - w / 2, v, .09), f.at(u + w / 2, v, .09), .06, size * 1.55, board, (0, .4, 1, 0), rnd)
    for z in (-1, 1): beam(b, f.at(u - w / 2, v + z * size * .78, .11), f.at(u + w / 2, v + z * size * .78, .11), .05, .04, "M_TownWood", (0, .3, 1, 0), rnd)
    text(body, f.at(u, v, .135), f.rot, size, mat, .012)


def plate(b, f, body, u, v):
    """Göy minalı küçə lövhəsi."""
    w = max(.7, .085 * len(body)); beam(b, f.at(u - w / 2, v, .03), f.at(u + w / 2, v, .03), .025, .24, "M_TownPlate", (0, .2, 1, 0)); text(body, f.at(u, v, .046), f.rot, .115, "M_TownText", 0, 1)


def carpet(b, f, u, v, w, h, k, out=.07, rnd=random):
    """Divardan / ipdən asılan xalça: dalğalı, saçaqlı. (u, v) yuxarı orta nöqtə."""
    n, m = 6, 5; ph = rnd.uniform(0, 6); cx, cy = (k % 2) * .5 + .006, (1 - k // 2) * .5 + .006; P = {}
    for i in range(n + 1):
        for j in range(m + 1): s = j / m; P[i, j] = f.at(u + w * (i / n - .5) * (1 - .02 * s), v - h * s - .03 * math.sin(math.pi * i / n) * (1 - s), out + .035 * math.sin(i * 1.7 + ph) * s)
    for i in range(n):
        for j in range(m):
            q = [P[i, j + 1], P[i + 1, j + 1], P[i + 1, j], P[i, j]]; uv = [(cx + .488 * a / n, cy + .488 * (1 - c / m)) for a, c in ((i, j + 1), (i + 1, j + 1), (i + 1, j), (i, j))]; g = (0, .15 + .3 * j / m, 1, 0)
            b.poly(q, "M_TownCarpet", g, uv=uv); b.poly([p - f.n * .02 for p in q][::-1], "M_TownCarpet", (0, .7, .6, 0), uv=uv[::-1])


def carpet_floor(b, x, y, z, w, h, rot, k):
    c, s = math.cos(rot), math.sin(rot); cx, cy = (k % 2) * .5 + .006, (1 - k // 2) * .5 + .006; P = lambda a, d, zz: V((x + a * c - d * s, y + a * s + d * c, z + zz))
    q = [P(-w / 2, -h / 2, .02), P(w / 2, -h / 2, .02), P(w / 2, h / 2, .02), P(-w / 2, h / 2, .02)]; b.poly(q, "M_TownCarpet", (0, .3, 1, 0), uv=[(cx, cy), (cx + .488, cy), (cx + .488, cy + .488), (cx, cy + .488)])
    for i in range(4): a, d = q[i], q[(i + 1) % 4]; b.poly([a - V((0, 0, .03)), d - V((0, 0, .03)), d, a], "M_TownCarpet", (0, .6, 1, 0), uv=[(cx, cy)] * 4)


def carpet_roll(b, p, q, r, k):
    """Bürülmüş xalça (dükanın qabağında)."""
    p, q = V(p), V(q); d = (q - p).normalized(); s = d.cross(V((0, 0, 1))); s = s.normalized() if s.length > .05 else V((1, 0, 0)); u = s.cross(d); n = 8; cx, cy = (k % 2) * .5 + .01, (1 - k // 2) * .5 + .01
    R = [[c + (s * math.cos(2 * math.pi * i / n) + u * math.sin(2 * math.pi * i / n)) * r for i in range(n)] for c in (p, q)]
    for i in range(n): j = (i + 1) % n; b.poly([R[0][i], R[1][i], R[1][j], R[0][j]], "M_TownCarpet", (0, .35, 1, 0), uv=[(cx + .06 * i, cy), (cx + .06 * i, cy + .48), (cx + .06 * (i + 1), cy + .48), (cx + .06 * (i + 1), cy)])
    b.poly(R[0], "M_TownCarpet", (0, .5, 1, 0), uv=[(cx, cy)] * n); b.poly(R[1][::-1], "M_TownCarpet", (0, .5, 1, 0), uv=[(cx, cy)] * n)


def shebeke(b, f, o, rnd=random, lit=True, inset=.16):
    """Şəbəkə: rəngli şüşə parçaları, taxta tor. Hər gözdə ortada romb, künclərdə başqa rəng - qonşu gözlər birləşib ulduz naxışı verir; tağın altı yelpikdir."""
    ar = o.get('arch', 0); u0, w, v0, h = o['u'], o['w'], o['v'], o['h'] - ar; n = max(2, round(w / .34)); m = max(3, round(h / .34)); a, c = w / n, h / m; g = ("M_TownShR", "M_TownShB", "M_TownShY") if lit else ("M_TownGlass",) * 3; W = (0, .35, 1, 0); y = -inset; bad = lambda k: "M_TownDark" if rnd.random() < .07 else g[k % 3]
    for i in range(n):
        for j in range(m):
            x, z = u0 + a * i, v0 + c * j; mx, mz = x + a / 2, z + c / 2; Q = [(mx, z), (x + a, mz), (mx, z + c), (x, mz)]; b.poly([f.at(*q, y) for q in Q], bad((i + j) % 2 * 2), W)
            for t in (((x, z), (mx, z), (x, mz)), ((x + a, z), (x + a, mz), (mx, z)), ((x + a, z + c), (mx, z + c), (x + a, mz)), ((x, z + c), (x, mz), (mx, z + c))): b.poly([f.at(*q, y) for q in t], g[1], W)
            for p, q in zip(Q, Q[1:] + Q[:1]): beam(b, f.at(*p, y + .02), f.at(*q, y + .02), .022, .022, "M_TownWood", W, rnd)
    for i in range(n + 1): beam(b, f.at(u0 + a * i, v0, y + .02), f.at(u0 + a * i, v0 + h, y + .02), .035, .035, "M_TownWood", W, rnd)
    for j in range(m + 1): beam(b, f.at(u0, v0 + c * j, y + .02), f.at(u0 + w, v0 + c * j, y + .02), .035, .035, "M_TownWood", W, rnd)
    if ar:
        k = 6; E = lambda i, q: f.at(u0 + w / 2 - w / 2 * q * math.cos(math.pi * i / k), v0 + h + ar * q * math.sin(math.pi * i / k), y)
        for i in range(k): b.poly([E(i, .45), E(i + 1, .45), E(i + 1, 1), E(i, 1)], bad(i), W); b.poly([E(i, 0), E(i + 1, .45), E(i, .45)], bad(i + 1), W); beam(b, E(i, .45) + f.n * .02, E(i + 1, .45) + f.n * .02, .022, .022, "M_TownWood", W, rnd)
        for i in range(1, k): beam(b, E(i, 0) + f.n * .02, E(i, 1) + f.n * .02, .022, .022, "M_TownWood", W, rnd)


def plank_door(b, f, o, rnd=random, inset=.3, mat="M_TownPaint", leaf=2):
    """Taxta qapı: şaquli taxtalar, köndələn dəmir zolaq, mismar başları, halqa."""
    u0, w, v0, h = o['u'], o['w'], o['v'], o['h']; n = max(4, round(w / .2)); y = -inset; W = (0, .4, 1, 0)
    for i in range(n): x = u0 + w * (i + .5) / n; beam(b, f.at(x, v0, y + rnd.uniform(-.008, .008)), f.at(x, v0 + h, y), w / n - .012, .05, mat, (0, rnd.uniform(.25, .6), 1, 0), rnd)
    for z in (.18, .5, .8): beam(b, f.at(u0, v0 + h * z, y + .035), f.at(u0 + w, v0 + h * z, y + .035), .02, .09, "M_TownIron", W, rnd)
    b.poly([f.at(u0, v0, y - .03), f.at(u0 + w, v0, y - .03), f.at(u0 + w, v0 + h, y - .03), f.at(u0, v0 + h, y - .03)], "M_TownDark", W); tube(b, [f.at(u0 + w / 2 + .1 + .06 * math.cos(t), v0 + 1.1 + .06 * math.sin(t), y + .07) for t in (0, 1.57, 3.14, 4.71, 6.28)], .01, n=4)


def bastag(b, f, u, w, h, rnd=random, depth=.35, aw=None, ah=None):
    """Baştağ (portal): divardan çıxan hündür düzbucaq, içində sivri tağlı taxça; yanlarda sütuncuq, üstdə oyma zolaq. Taxçanın op-unu qaytarır."""
    aw = aw or w * .58; ah = ah or h * .74; g = Frame((f.at(u - w / 2, 0, depth)[:2]), (f.at(u + w / 2, 0, depth)[:2])); o = dict(u=(w - aw) / 2, w=aw, v=0.0, h=ah, arch=aw * .62, point=1); T = (0, .3, 1, 0)
    wall(b, g, h, [o], t=depth + .3, mat="M_TownTrim", back=None, plaster=-.3, dirt=.3, seed=rnd.randint(0, 999), step=.6, bulge=.005)
    for s in (0, 1): x = s * w; p = [f.at(u - w / 2 + x, z, depth * (1 - k) - .1 * k) for z, k in ((0, 0), (0, 1), (h, 1), (h, 0))]; b.poly(p if s == 1 else p[::-1], "M_TownTrim", T)
    b.poly([f.at(u - w / 2, h, depth), f.at(u + w / 2, h, depth), f.at(u + w / 2, h, -.1), f.at(u - w / 2, h, -.1)], "M_TownTrim", T); sweep(b, g, h - .3, CORNICE, rnd=rnd)
    for x in (.12, w - .12): beam(b, g.at(x, 0, .05), g.at(x, h - .3, .05), .1, .1, "M_TownTrim", (0, .45, 1, 0), rnd)
    n = max(6, int(w / .32))
    for i in range(n): x = w * (i + .5) / n; block(b, g.at(x, ah + (h - ah) * .45, .02), (w / n * .62, .05, w / n * .62), f.rot, "M_TownTrim", .012, 0, rnd, (0, .5, 1, 0), (0, math.pi / 4))
    return g, o


def dome(b, x, y, z, r, h=None, mat="M_TownRubble", n=16, m=6, drum=.6, finial=True):
    """Günbəz: alçaq barabandan qalxan daş yarımkürə, təpəsində işıq deşiyi papağı."""
    h = h or r * .85; col = (0, .35, 1, 0); ring = lambda rr, zz: [V((x + rr * math.cos(2 * math.pi * i / n), y + rr * math.sin(2 * math.pi * i / n), zz)) for i in range(n)]; L = [ring(r * 1.04, z), ring(r * 1.04, z + drum), ring(r, z + drum)] + [ring(r * math.cos(k * math.pi / 2 / m * .97), z + drum + h * math.sin(k * math.pi / 2 / m)) for k in range(1, m + 1)]
    for a, (A, B) in enumerate(zip(L, L[1:])):
        for i in range(n): j = (i + 1) % n; s = 2 * math.pi * r / n; b.poly([A[i], A[j], B[j], B[i]], mat if a > 1 else "M_TownTrim", col, uv=[(s * i, a * .5), (s * (i + 1), a * .5), (s * (i + 1), a * .5 + .5), (s * i, a * .5 + .5)])
    b.poly(L[-1], mat, col)
    if finial: block(b, (x, y, z + drum + h + .15), (.5, .5, .4), .3, "M_TownTrim", .08, .02); block(b, (x, y, z + drum + h + .42), (.25, .25, .25), .8, "M_TownTrim", .08, .01)


def lathe(b, x, y, z, prof, mat, n=10, col=(0, .3, 1, 0)):
    L = [[V((x + r * math.cos(2 * math.pi * i / n), y + r * math.sin(2 * math.pi * i / n), z + h)) for i in range(n)] for r, h in prof]
    for A, B in zip(L, L[1:]):
        for i in range(n): j = (i + 1) % n; b.poly([A[i], A[j], B[j], B[i]], mat, col)


def samovar(b, x, y, z, s=1.0, rot=0.0):
    P = [(.11, 0), (.12, .03), (.07, .06), (.07, .1), (.15, .16), (.17, .3), (.16, .42), (.12, .46), (.13, .49), (.06, .52), (.05, .6), (.08, .62), (.05, .66), (.001, .67)]; lathe(b, x, y, z, [(r * s, h * s) for r, h in P], "M_TownCopper", 12)
    d = V((math.cos(rot), math.sin(rot), 0)); e = V((-d.y, d.x, 0)); c = V((x, y, z)); tube(b, [c + d * .16 * s + V((0, 0, .2 * s)), c + d * .26 * s + V((0, 0, .2 * s)), c + d * .27 * s + V((0, 0, .16 * s))], .014 * s, "M_TownCopper", 5)
    for k in (-1, 1): tube(b, [c + e * k * .16 * s + V((0, 0, .33 * s)), c + e * k * .24 * s + V((0, 0, .36 * s)), c + e * k * .23 * s + V((0, 0, .43 * s)), c + e * k * .15 * s + V((0, 0, .41 * s))], .011 * s, "M_TownCopper", 4)


def copper_shelf(b, f, u, v, w, rnd):
    """Mis qablar düzülmüş taxta rəf."""
    beam(b, f.at(u - w / 2, v, .16), f.at(u + w / 2, v, .16), .3, .035, "M_TownWood", (0, .4, 1, 0), rnd)
    for s in (-1, 1): beam(b, f.at(u + s * w * .42, v - .25, .02), f.at(u + s * w * .42, v - .02, .24), .04, .04, "M_TownWood", (0, .4, 1, 0), rnd)
    x = u - w / 2 + .16
    while x < u + w / 2 - .1:
        p = f.at(x, v + .02, .16); q = rnd.choice(([(.06, 0), (.09, .04), (.1, .1), (.05, .17), (.035, .24), (.05, .27)], [(.05, 0), (.12, .05), (.13, .12), (.12, .13)], [(.05, 0), (.08, .08), (.07, .16), (.03, .2), (.028, .3), (.045, .33)])); lathe(b, p.x, p.y, p.z, q, "M_TownCopper", 8); x += rnd.uniform(.24, .32)


def fruit(b, x, y, z, w, d, rot, rnd, mat="M_TownNar", n=16, r=.045):
    """Yeşiyin üstünə yığılmış nar / çörək."""
    c, s = math.cos(rot), math.sin(rot)
    for i in range(n): a, e = rnd.uniform(-w / 2, w / 2), rnd.uniform(-d / 2, d / 2); block(b, (x + a * c - e * s, y + a * s + e * c, z + rnd.uniform(0, r)), (r * 2, r * 2, r * 1.8), rnd.uniform(0, 6), mat, r * .55, .004, rnd, (0, rnd.uniform(0, .4), 1, 0))


def bread(b, f, u, v, rnd):
    """Divara söykənmiş təndir çörəyi (yastı oval)."""
    n = 10; L = [[f.at(u + math.cos(2 * math.pi * i / n) * r * .13, v + math.sin(2 * math.pi * i / n) * r * .2, o) for i in range(n)] for r, o in ((1, .02), (.95, .05), (.6, .04))]
    for A, B in zip(L, L[1:]):
        for i in range(n): j = (i + 1) % n; b.poly([A[i], A[j], B[j], B[i]], "M_TownBread", (0, rnd.uniform(.1, .5), 1, 0))
    b.poly(L[-1], "M_TownBread", (0, .2, 1, 0))


def tandir(b, x, y, z=0.0):
    """Təndir: palçıq küp ocaq, ağzında köz."""
    P = [(.62, 0), (.66, .25), (.6, .6), (.42, .86), (.36, .9), (.32, .86), (.34, .6)]; L = [[V((x + r * math.cos(2 * math.pi * i / 14), y + r * math.sin(2 * math.pi * i / 14), z + h)) for i in range(14)] for r, h in P]
    for A, B in zip(L, L[1:]):
        for i in range(14): j = (i + 1) % 14; b.poly([A[i], A[j], B[j], B[i]], "M_TownRubble", (0, .5, 1, .3))
    b.poly(L[-1], "M_TownFire", (0, 0, 1, 0))


def maiden_tower(b, x, y, H=28.0, r=8.2):
    """Qız Qalası: aşağı üçdə iki qabırğalı daş halqa, yuxarısı hamar, şərqdə uzun çıxıntı (dayaq), dar pəncərələr."""
    n = 56; rows = []; z = 0
    while z < H: h = .62 if z < H * .62 else 1.1; rows.append((z, min(H, z + h))); z += h
    for k, (z0, z1) in enumerate(rows):
        rib = z0 < H * .62; q = r - .3 * z0 / H + (.17 if rib and k % 2 == 0 else 0)
        for i in range(n):
            a, c = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n; P = lambda t, rr, zz: V((x + rr * math.cos(t), y + rr * math.sin(t), zz)); g = .25 + .5 * sstep(2.5, 0, z0) + .2 * fbm(i * .5, k * .5, 7); so = .5 * sstep(2.2, 0, abs((a - 4.6) * r)) * sstep(6, 0, abs(z0 - 5)) if False else 0
            b.poly([P(a, q, z0), P(c, q, z0), P(c, q, z1), P(a, q, z1)], "M_TownWall", (0, clamp(g), 1, so), uv=[(a * r, z0), (c * r, z0), (c * r, z1), (a * r, z1)])
            if rib and k % 2 == 0:
                p2 = q - .17
                for zz, s in ((z1, 1), (z0, -1)): e = [P(a, q, zz), P(c, q, zz), P(c, p2, zz), P(a, p2, zz)]; b.poly(e if s > 0 else e[::-1], "M_TownWall", (0, .6, 1, 0))
    b.poly([V((x + (r - .3) * math.cos(2 * math.pi * i / n), y + (r - .3) * math.sin(2 * math.pi * i / n), H)) for i in range(n)], "M_TownTar", (0, .4, 1, 0))
    d = 6.6; w = 2.3; S = [V((x + r - 1.2, y - w)), V((x + r + d - w, y - w))] + [V((x + r + d - w + w * math.cos(t), y + w * math.sin(t))) for t in [math.pi * (-.5 + k / 8) for k in range(9)]] + [V((x + r + d - w, y + w)), V((x + r - 1.2, y + w))]; s = 0
    for p, q in zip(S, S[1:]):                                              # çıxıntı
        L = (q - p).length
        if L < .01: continue
        for k in range(12): z0, z1 = (H + 1) * k / 12, (H + 1) * (k + 1) / 12; b.poly([V((p.x, p.y, z0)), V((q.x, q.y, z0)), V((q.x, q.y, z1)), V((p.x, p.y, z1))], "M_TownWall", (0, .3 + .4 * (k == 0), 1, 0), uv=[(s, z0), (s + L, z0), (s + L, z1), (s, z1)])
        s += L
    b.poly([V((p.x, p.y, H + 1)) for p in S], "M_TownTar", (0, .4, 1, 0))
    for (t, z) in ((-1.9, 7), (-1.3, 11), (-1.75, 15.5), (-1.45, 20), (-2.3, 12), (-.9, 17)):
        c = V((x + (r + .12) * math.cos(t), y + (r + .12) * math.sin(t), z)); e = V((-math.sin(t), math.cos(t), 0)); b.poly([c - e * .16, c + e * .16, c + e * .16 + V((0, 0, 1.1)), c - e * .16 + V((0, 0, 1.1))], "M_TownDark", (0, 0, 1, 0)); block(b, c + V((0, 0, 1.25)), (.7, .2, .22), t + math.pi / 2, "M_TownTrim", .02, .01)
