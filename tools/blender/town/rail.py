"""Dəmiryol və metro: sərnişin vaqonu, elektrovoz, metro vaqonu, relslər, perron dirəkləri, kontakt şəbəkəsi, pilləkən dəhlizi."""
import math, random
from mathutils import Vector as V
from kit import *
from baku import lathe, text


def shell(b, fr, L, W, z0, z1, arc, mat, step=1.4, col=(0, .35, 1, 0), n=8):
    """Əyri dam: iki yan divarın üstündən keçən qövs (fr ön yan üz, arxaya W)."""
    P = [(-W / 2 + W / 2 * math.cos(math.pi * i / n), z1 + arc * math.sin(math.pi * i / n)) for i in range(n + 1)]; m = max(1, round(L / step))
    for k in range(m):
        a, c = L * k / m, L * (k + 1) / m
        for i in range(n):
            (o0, h0), (o1, h1) = P[i], P[i + 1]; b.poly([fr.at(a, h0, o0), fr.at(c, h0, o0), fr.at(c, h1, o1), fr.at(a, h1, o1)], mat, (col[0], clamp(col[1] + .25 * math.sin(k * 2.3 + i)), 1, col[3]), uv=[(a, i * .4), (c, i * .4), (c, i * .4 + .4), (a, i * .4 + .4)])
    for u, s in ((0, -1), (L, 1)):
        q = [fr.at(u, z0, 0), fr.at(u, z0, -W)] + [fr.at(u, h, o) for o, h in P[::-1]]; b.poly(q if s > 0 else q[::-1], mat, col)


def bogie(b, fr, u, W, z, r=.46):
    """Araba: iki oxlu çərçivə, təkərlər, yaylar."""
    for s in (-.18, -W + .18):
        beam(b, fr.at(u - 1.75, z + r + .08, s), fr.at(u + 1.75, z + r + .08, s), .16, .26, "M_TownBlack", (0, .5, 1, 0)); block(b, fr.at(u, z + r + .1, s + (.06 if s > -1 else -.06)), (.7, .24, .5), fr.rot, "M_TownBlack", .04, 0, random, (0, .6, 1, 0))
        for du in (-1.2, 1.2):
            c = fr.at(u + du, z + r, s - .1 if s > -1 else s + .1); n = 14
            for t0, t1, rr in ((-.06, .06, r),):
                A = [c + fr.d * math.cos(2 * math.pi * i / n) * rr + V((0, 0, math.sin(2 * math.pi * i / n) * rr)) + fr.n * t0 for i in range(n)]; B = [p + fr.n * (t1 - t0) for p in A]
                b.poly(B[::1], "M_TownRail", (0, .6, 1, 0)); b.poly(A[::-1], "M_TownRail", (0, .6, 1, 0))
                for i in range(n): j = (i + 1) % n; b.poly([A[i], A[j], B[j], B[i]], "M_TownRail", (0, .4, 1, 0))
            block(b, fr.at(u + du, z + r, s + (.1 if s > -1 else -.1)), (.34, .2, .34), fr.rot, "M_TownBlack", .05, 0, random, (0, .5, 1, 0))


def buffers(b, fr, u, s, W, z):
    for o in (-.55, -W + .55):
        p = fr.at(u, z, o); q = p + fr.d * s * .45; tube(b, [p, q], .09, "M_TownBlack", 8); tube(b, [q, q + fr.d * s * .05], .24, "M_TownRail", 10); e = q + fr.d * s * .05; n = 10; c = [e + fr.n * math.cos(2 * math.pi * i / n) * .24 + V((0, 0, .24 * math.sin(2 * math.pi * i / n))) for i in range(n)]; b.poly(c, "M_TownRail"); b.poly(c[::-1], "M_TownRail")
    block(b, fr.at(u, z, -W / 2) + fr.d * s * .3, (.6, .22, .22), fr.rot, "M_TownBlack", .03, 0)


def side(b, fr, L, z0, zm, z1, ops, lo, hi, rnd, dirt=.45, soot=(), glass="M_TownGlass", lit=0.0, ribs=4):
    """Vaqonun yan üzü: aşağısı bir rəng, yuxarısı başqa rəng, pəncərələr, uzununa qabırğalar."""
    f = Frame(fr.at(0, 0)[:2], fr.at(L, 0)[:2], fr.o.z + z0); O = [dict(u=u, w=w, v=v - z0, h=h) for u, w, v, h, k in ops]
    wl = [o for o in O if o['v'] < zm - z0 - .02]; wall(b, f, zm - z0, [dict(o, h=min(o['h'], zm - z0 - o['v'])) for o in wl], t=.07, mat=lo, back=None, plaster=0, dirt=dirt, seed=rnd.randint(0, 99), step=1.6, bulge=.004, soot=[(u, v - z0, r) for u, v, r in soot])
    g = Frame(fr.at(0, 0)[:2], fr.at(L, 0)[:2], fr.o.z + zm); wh = [o for o in O if o['v'] + o['h'] > zm - z0 + .02]
    wall(b, g, z1 - zm, [dict(u=o['u'], w=o['w'], v=max(0, o['v'] - zm + z0), h=o['v'] + o['h'] - max(zm - z0, o['v'])) for o in wh], t=.07, mat=hi, back=None, plaster=0, dirt=dirt * .7, seed=rnd.randint(0, 99), step=1.6, bulge=.004, soot=[(u, v - zm, r) for u, v, r in soot])
    for i in range(ribs): z = z0 + .18 + (min((o[2] for o in ops if o[4] == 'w'), default=zm) - z0 - .36) * i / max(1, ribs - 1); beam(b, fr.at(.1, z, .012), fr.at(L - .1, z, .012), .03, .05, lo if z < zm else hi, (0, dirt, 1, 0), rnd)
    beam(b, fr.at(0, z1 - .04, .02), fr.at(L, z1 - .04, .02), .07, .09, lo, (0, .5, 1, 0), rnd)
    for u, w, v, h, k in ops:
        if k == 'w':
            on = rnd.random() < lit; y = -.05; q = [fr.at(u, v, y), fr.at(u + w, v, y), fr.at(u + w, v + h, y), fr.at(u, v + h, y)]
            if rnd.random() > .22 or on: b.poly(q, "M_TownGlassLit" if on else glass, (0, .3, 1, 0), uv=[(0, 0), (1, 0), (1, 1), (0, 1)])
            else: q = [p - fr.n * .5 for p in q]; b.poly(q, "M_TownDark", (0, 0, 1, 0))
            for a, c in (((u, v), (u + w, v)), ((u, v + h), (u + w, v + h)), ((u, v), (u, v + h)), ((u + w, v), (u + w, v + h))): beam(b, fr.at(*a, .01), fr.at(*c, .01), .045, .045, "M_TownBlack", (0, .3, 1, 0), rnd)
            beam(b, fr.at(u, v + h * .7, -.03), fr.at(u + w, v + h * .7, -.03), .03, .035, "M_TownBlack", (0, .3, 1, 0), rnd)
        elif k == 'd':
            q = [fr.at(u, v, -.06), fr.at(u + w, v, -.06), fr.at(u + w, v + h, -.06), fr.at(u, v + h, -.06)]; b.poly(q, hi, (0, .6, 1, 0)); gq = [fr.at(u + .15, v + h * .5, -.05), fr.at(u + w - .15, v + h * .5, -.05), fr.at(u + w - .15, v + h * .88, -.05), fr.at(u + .15, v + h * .88, -.05)]; b.poly(gq, glass, (0, .3, 1, 0))
            beam(b, fr.at(u + w / 2, v, -.04), fr.at(u + w / 2, v + h, -.04), .02, .05, "M_TownBlack") if w > 1.1 else None
            for s in (-.03, w + .03): tube(b, [fr.at(u + s, v + .5, .07), fr.at(u + s, v + 1.6, .07)], .014, "M_TownRail")
        else:                                                              # ventilyasiya barmaqlığı
            b.poly([fr.at(u, v, -.06), fr.at(u + w, v, -.06), fr.at(u + w, v + h, -.06), fr.at(u, v + h, -.06)], "M_TownDark"); n = int(h / .09)
            for i in range(n): z = v + h * (i + .5) / n; b.poly([fr.at(u, z - .035, .02), fr.at(u + w, z - .035, .02), fr.at(u + w, z + .04, -.04), fr.at(u, z + .04, -.04)], "M_TownBlack", (0, .5, 1, 0))
            for x in (u, u + w / 2, u + w): beam(b, fr.at(x, v, .02), fr.at(x, v + h, .02), .05, .04, hi, (0, .4, 1, 0), rnd)


def wagon(b, fr, L=23.0, W=2.9, z=0.0, rnd=random, burnt=False, lit=.35, both=True):
    """Sovet sərnişin vaqonu: yaşıl aşağı, krem pəncərə zolağı. fr: üzü bizə baxan yan (u boyu L), z = relsin üstü."""
    z0, zm, z1 = z + 1.0, z + 2.05, z + 3.45; so = [(L * .3, z + 1.6, 2.6), (L * .62, z + 1.7, 3.2)] if burnt else []; g = (0, .45, 1, .75 if burnt else 0)
    O = [(1.0 if i == 0 else L - 1.75, .75, z0 + .15, 2.05, 'd') for i in (0, 1)] + [(2.75 + 1.95 * i, 1.15, z + 1.95, .95, 'w') for i in range(int((L - 5) / 1.95))]
    side(b, fr, L, z0, zm, z1, O, "M_TownTrainG", "M_TownTrainC", rnd, .5, so, lit=0 if burnt else lit)
    k = Frame(fr.at(L, 0, -W)[:2], fr.at(0, 0, -W)[:2], fr.o.z)
    if both: side(b, k, L, z0, zm, z1, O, "M_TownTrainG", "M_TownTrainC", rnd, .5, [(L - u, v, r) for u, v, r in so], lit=0 if burnt else lit)
    shell(b, fr, L, W, z0, z1, .62, "M_TownTin" if burnt else "M_TownTrainG", col=g); b.poly([fr.at(0, z0, 0), fr.at(0, z0, -W), fr.at(L, z0, -W), fr.at(L, z0, 0)], "M_TownBlack", (0, .6, 1, 0))
    for u in (3.3, L - 3.3): bogie(b, fr, u, W, z)
    for u, w in ((L * .4, 1.7), (L * .55, 1.1), (L * .66, 1.4)): block(b, fr.at(u, z + .72, -W / 2), (w, W - .5, .55), fr.rot, "M_TownBlack", .05, 0, rnd, (0, .6, 1, 0))
    for u, s in ((0, -1), (L, 1)): buffers(b, fr, u, s, W, z + 1.05); block(b, fr.at(u, z + 2.3, -W / 2) + fr.d * s * .12, (.24, 1.25, 2.35), fr.rot, "M_TownBlack", .05, .01, rnd, (0, .5, 1, 0))
    for i in range(6): block(b, fr.at(3 + (L - 6) * i / 5, z + 4.12, -W / 2), (.5, .34, .2), fr.rot, "M_TownTin", .04, 0, rnd, (0, .5, 1, 0))


def loco(b, fr, L=16.4, W=3.0, z=0.0, rnd=random):
    """VL8 tipli elektrovoz: krem-yaşıl gövdə, narıncı zolaq, barmaqlıqlar, damda pantoqraf. Kabina u = L tərəfdə."""
    z0, zm, z1 = z + 1.1, z + 2.0, z + 3.55; O = [(L - 2.9, .75, z0 + .1, 2.1, 'd'), (L - 1.75, .85, z + 2.45, .75, 'w'), (3.4, 2.6, z + 2.2, 1.15, 'g'), (7.2, 2.6, z + 2.2, 1.15, 'g'), (1.4, 1.0, z + 2.5, .6, 'w'), (10.8, 1.1, z + 2.5, .6, 'w')]
    side(b, fr, L, z0, zm, z1, O, "M_TownTrainG", "M_TownTrainC", rnd, .55); k = Frame(fr.at(L, 0, -W)[:2], fr.at(0, 0, -W)[:2], fr.o.z); side(b, k, L, z0, zm, z1, [(L - u - w, w, v, h, q) for u, w, v, h, q in O], "M_TownTrainG", "M_TownTrainC", rnd, .55)
    shell(b, fr, L, W, z0, z1, .45, "M_TownTin", n=6); b.poly([fr.at(0, z0, 0), fr.at(0, z0, -W), fr.at(L, z0, -W), fr.at(L, z0, 0)], "M_TownBlack", (0, .6, 1, 0))
    for h in (fr, k): beam(b, h.at(0, z1 - .2, .02), h.at(L, z1 - .2, .02), .05, .2, "M_TownOrange", (0, .4, 1, 0), rnd)
    e = Frame(fr.at(L, 0, 0)[:2], fr.at(L, 0, -W)[:2], fr.o.z)               # ön üz: iki şüşə, ortada dirək, faralar
    f2 = Frame(e.at(0, 0, .34)[:2], e.at(W, 0, .34)[:2], fr.o.z); b.poly([f2.at(.12, z0, 0), f2.at(W - .12, z0, 0), f2.at(W - .12, zm + .25, 0), f2.at(.12, zm + .25, 0)], "M_TownTrainG", (0, .45, 1, 0)); b.poly([f2.at(.12, zm + .25, 0), f2.at(W - .12, zm + .25, 0), f2.at(W - .2, z1 + .05, -.18), f2.at(.2, z1 + .05, -.18)], "M_TownOrange", (0, .4, 1, 0))
    for s, u in ((-1, 0), (1, W)): q = [e.at(u, z0, 0), f2.at(clamp(u, .12, W - .12), z0, 0), f2.at(clamp(u, .12, W - .12), zm + .25, 0), f2.at(clamp(u, .2, W - .2), z1 + .05, -.18), e.at(u, z1, 0)]; b.poly(q if s < 0 else q[::-1], "M_TownTrainG", (0, .45, 1, 0))
    b.poly([f2.at(.2, z1 + .05, -.18), f2.at(W - .2, z1 + .05, -.18), e.at(W - .2, z1 + .3, 0), e.at(.2, z1 + .3, 0)], "M_TownTin", (0, .5, 1, 0))
    for u in (.35, W / 2 + .08):
        a = [(u, zm + .55), (u + W / 2 - .43, zm + .55), (u + W / 2 - .43, z1 - .2), (u, z1 - .2)]; P = lambda q, o: f2.at(q[0], q[1], o - .18 * (q[1] - zm - .25) / (z1 - zm - .2)); b.poly([P(q, .015) for q in a], "M_TownGlass", (0, .3, 1, 0)); [beam(b, P(p, .02), P(q, .02), .05, .05, "M_TownBlack") for p, q in zip(a, a[1:] + a[:1])]
    for u in (.55, W - .55): lathe_x(b, f2, u, z0 + .5, .16, "M_TownBulb")
    lathe_x(b, f2, W / 2, z1 + .02, .2, "M_TownBulb", -.2); [beam(b, f2.at(.12, z0 + .1 + .16 * i, .02), f2.at(W - .12, z0 + .1 + .16 * i, .02), .03, .05, "M_TownRail") for i in range(2)]
    for u in (3.2, L - 3.4): bogie(b, fr, u, W, z, .56)
    for u, s in ((0, -1), (L + .34, 1)): buffers(b, fr, u, s, W, z + 1.05)
    for o in (-.5, -W + .5): beam(b, fr.at(1.2, z1 + .55, o), fr.at(L - 1.6, z1 + .55, o), .06, .05, "M_TownOrange"); [tube(b, [fr.at(1.6 + 2.2 * i, z1 + .3, o), fr.at(1.6 + 2.2 * i, z1 + .55, o)], .05, "M_TownWhite", 6) for i in range(7)]
    pantograph(b, fr, 4.2, z1 + .55, -W / 2); pantograph(b, fr, L - 5.0, z1 + .55, -W / 2, .35)


def lathe_x(b, f, u, v, r, mat, out=0.0):
    """Üzü xaricə baxan dəyirmi fara / saat siferblatı."""
    n = 14; c = f.at(u, v, out); C = lambda q, o: [c + f.d * math.cos(2 * math.pi * i / n) * q + V((0, 0, math.sin(2 * math.pi * i / n) * q)) + f.n * o for i in range(n)]; A, B, D = C(r * 1.2, 0), C(r * 1.2, .09), C(r, .06)
    for i in range(n): j = (i + 1) % n; b.poly([A[i], A[j], B[j], B[i]], "M_TownBlack"); b.poly([B[i], B[j], D[j], D[i]], "M_TownRail")
    b.poly(D, mat, (0, 0, 1, 0))


def pantograph(b, fr, u, z, o, h=1.25):
    P = lambda a, v, w: fr.at(u + a, z + v, o + w)
    for w in (-.55, .55):
        beam(b, P(-1.0, .05, w), P(1.0, .05, w), .06, .08, "M_TownBlack")
        for s in (-1, 1): tube(b, [P(s * .9, .1, w), P(s * 1.25 if h > .6 else s * .3, h * .5, w * .8), P(0, h, w * .55)], .022, "M_TownOrange", 5)
    for v, w in ((h * .5, .44),): [tube(b, [P(s * (1.25 if h > .6 else .3), v, -w), P(s * (1.25 if h > .6 else .3), v, w)], .02, "M_TownOrange") for s in (-1, 1)]
    for a in (-.12, .12): tube(b, [P(a, h - .1, -.95), P(a, h + .02, -.6), P(a, h + .02, .6), P(a, h - .1, .95)], .025, "M_TownRail")


def metro_car(b, fr, L=18.6, W=2.7, z=0.0, rnd=random, lit=.75):
    """Bakı metrosunun bənövşəyi vaqonu: dörd qapı, geniş pəncərələr."""
    z0, zm, z1 = z + .95, z + 1.9, z + 3.2; D = [2.0 + 4.55 * i for i in range(4)]; O = [(u, 1.3, z0 + .12, 1.95, 'd') for u in D] + [(u + 1.75, 2.35, z + 2.0, .85, 'w') for u in D[:-1]] + [(.55, .95, z + 2.0, .85, 'w'), (L - 1.4, .85, z + 2.0, .85, 'w')]
    side(b, fr, L, z0, zm, z1, O, "M_TownTrainV", "M_TownWhite", rnd, .4, lit=lit, ribs=2); shell(b, fr, L, W, z0, z1, .42, "M_TownTrainC"); beam(b, fr.at(0, zm + .02, .015), fr.at(L, zm + .02, .015), .03, .09, "M_TownYellow")
    for u in (2.8, L - 2.8): bogie(b, fr, u, W, z)
    block(b, fr.at(L / 2, z + .65, -W / 2), (6, W - .5, .55), fr.rot, "M_TownBlack", .05, 0, rnd, (0, .6, 1, 0)); e = Frame(fr.at(L, 0, 0)[:2], fr.at(L, 0, -W)[:2], fr.o.z)
    for h in (e, Frame(fr.at(0, 0, -W)[:2], fr.at(0, 0, 0)[:2], fr.o.z)):
        b.poly([h.at(.25, z + 1.95, .02), h.at(W - .25, z + 1.95, .02), h.at(W - .3, z + 3.05, .02), h.at(.3, z + 3.05, .02)], "M_TownGlass"); b.poly([h.at(0, z0, .012), h.at(W, z0, .012), h.at(W, z + 1.9, .012), h.at(0, z + 1.9, .012)], "M_TownTrainV", (0, .4, 1, 0)); [lathe_x(b, h, u, z + 1.45, .13, "M_TownBulb") for u in (.45, W - .45)]


def track(b, fr, L, z, gauge=1.52, bed=2.3, sleepers=True, rnd=random, slab=False):
    """Yol: çınqıl təpəciyi, şpallar, iki rels. fr boyu, mərkəz n = 0; z = relsin üstü."""
    n = max(1, round(L / 2.4))
    for i in range(n):
        a, c = L * i / n, L * (i + 1) / n; R = [(-bed, -.42), (-1.55, -.2), (0, -.22), (1.55, -.2), (bed, -.42)]
        for (o0, h0), (o1, h1) in zip(R, R[1:]): b.poly([fr.at(a, z + h0, -o0), fr.at(a, z + h1, -o1), fr.at(c, z + h1, -o1), fr.at(c, z + h0, -o0)][::-1], "M_TownConc" if slab else "M_TownBallast", (0, .4 + .2 * fbm(a, o0), 1, .25 * max(0, fbm(a * .3, o0, 5))))
    if sleepers:
        k = int(L / .62)
        for i in range(k): block(b, fr.at(.3 + .62 * i, z - .2, rnd.uniform(-.03, .03)), (.25, 2.55, .16), fr.rot + rnd.uniform(-.02, .02), "M_TownWood" if not slab else "M_TownConc", .02, .005, rnd, (0, .6, 1, .2), skip=('-z',))
    for s in (-gauge / 2, gauge / 2):
        beam(b, fr.at(0, z - .02, s), fr.at(L, z - .02, s), .07, .045, "M_TownRail", (0, .1, 1, 0), rnd); beam(b, fr.at(0, z - .08, s), fr.at(L, z - .08, s), .025, .1, "M_TownIron", (0, .4, 1, 0), rnd); beam(b, fr.at(0, z - .125, s), fr.at(L, z - .125, s), .14, .02, "M_TownIron", (0, .4, 1, 0), rnd)


def column(b, x, y, z0, z1, r=.42, mat="M_TownMarble", n=8, cap=True, rot=None, trim="M_TownTrim"):
    """Səkkizguşə mərmər sütun: kürsü, gövdə, yuxarıda genişlənən papaq."""
    P = [(r * 1.28, 0), (r * 1.28, .22), (r * 1.1, .3), (r, .36), (r, z1 - z0 - (.7 if cap else 0))]; C = [(r, z1 - z0 - .7), (r * 1.12, z1 - z0 - .62), (r * 1.12, z1 - z0 - .55), (r * 1.7, z1 - z0 - .12), (r * 1.7, z1 - z0)]
    a0 = math.pi / n if rot is None else rot; ring = lambda rr, h: [V((x + rr * math.cos(a0 + 2 * math.pi * i / n), y + rr * math.sin(a0 + 2 * math.pi * i / n), z0 + h)) for i in range(n)]; w = 2 * math.pi * r / n
    for prof, m in ((P, mat),) + (((C, trim),) if cap else ()):
        L = [ring(*p) for p in prof]
        for (A, B), (p, q) in zip(zip(L, L[1:]), zip(prof, prof[1:])):
            for i in range(n): j = (i + 1) % n; b.poly([A[i], A[j], B[j], B[i]], m, (0, .55 if q[1] < .4 else .25, 1, 0), uv=[(w * i, p[1]), (w * (i + 1), p[1]), (w * (i + 1), q[1]), (w * i, q[1])])


def iron_column(b, x, y, H, rnd=random, arms=(), z0=0.0):
    """Perron çardağının çuqun dirəyi və naxışlı qolları."""
    lathe(b, x, y, z0, [(.24, 0), (.24, .3), (.17, .4), (.13, .55), (.11, 1.4), (.15, 1.45), (.15, 1.55), (.095, 1.62), (.085, H - .5), (.14, H - .42), (.17, H - .3), (.17, H - .2)], "M_TownBlack", 10, (0, .35, 1, 0))
    for dx, dy, l in arms:
        p = V((x, y, z0 + H - .08)); q = p + V((dx * l, dy * l, 0)); beam(b, p, q, .09, .12, "M_TownBlack"); tube(b, [p - V((0, 0, .95))] + [p + V((dx * l * .8 * t, dy * l * .8 * t, -.95 * (1 - t) ** 1.8)) for t in (.15, .35, .6, 1)], .028, "M_TownBlack", 5)
        c = p + V((dx * .34, dy * .34, -.32)); tube(b, [c + V((dx * .14 * math.cos(a), dy * .14 * math.cos(a), .14 * math.sin(a))) for a in [2 * math.pi * i / 10 for i in range(11)]], .014, "M_TownBlack", 4)


def catenary(b, x, y, H, arm, rnd=random, z0=0.0):
    """Kontakt şəbəkəsi dirəyi: barmaqlıqlı dirək, konsol, izolyatorlar. arm: (dx, dy, uzunluq)."""
    w = .22
    for sx in (-1, 1):
        for sy in (-1, 1): beam(b, (x + sx * w, y + sy * w, z0), (x + sx * w * .6, y + sy * w * .6, z0 + H), .06, .06, "M_TownIron")
    for i in range(int(H / .6)):
        a, c = z0 + .6 * i, z0 + .6 * (i + 1); q = w * (1 - .4 * i * .6 / H); s = 1 if i % 2 else -1
        for sy in (-1, 1): beam(b, (x - s * q, y + sy * q, a), (x + s * q, y + sy * q, c), .03, .03, "M_TownIron"); beam(b, (x + sy * q, y - s * q, a), (x + sy * q, y + s * q, c), .03, .03, "M_TownIron")
    dx, dy, l = arm; p = V((x, y, z0 + H - .9)); q = p + V((dx * l, dy * l, .15)); tube(b, [p, q], .035, "M_TownIron", 6); tube(b, [p + V((0, 0, .85)), q], .02, "M_TownIron"); r = q + V((0, 0, -.55)); tube(b, [q, r], .02)
    for i in range(3): lathe(b, q.x, q.y, q.z - .12 - .12 * i, [(.03, -.05), (.09, -.02), (.09, .01), (.03, .04)], "M_TownWhite", 8)
    return r


def clock(b, f, u, v, r=.42, out=.12):
    lathe_x(b, f, u, v, r, "M_TownWhite", out); c = f.at(u, v, out + .075)
    for a, l, w in ((2.2, .55, .05), (.6, .8, .035)): beam(b, c, c + f.d * math.sin(a) * r * l + V((0, 0, math.cos(a) * r * l)), .012, w, "M_TownBlack")
    for i in range(12): a = 2 * math.pi * i / 12; d = f.d * math.sin(a) + V((0, 0, math.cos(a))); beam(b, c + d * r * .82, c + d * r * .95, .01, .03, "M_TownBlack")


def handrail(b, pts, rnd=random, h=.95, r=.028, mat="M_TownRail", posts=True):
    P = [V(p) + V((0, 0, h)) for p in pts]; tube(b, P, r, mat, 6)
    if posts:
        for p, q in zip(pts, pts[1:]):
            p, q = V(p), V(q); n = max(1, round((q - p).length / 1.3))
            for i in range(n + 1): c = p.lerp(q, i / n); tube(b, [c, c + V((0, 0, h))], r * .7, mat, 5)
