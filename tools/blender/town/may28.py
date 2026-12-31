"""28 May - yığcam xəritə (Bakı vağzalı, gecə, yanğın, dağıntı).
   Zona 1: 28 May meydanı və metro girişi (y < -7).  Zona 2: Vağzal küçəsi + dönərxana + yeraltı keçid.
   Zona 3: vağzal meydanı, tarixi vağzalın kassa zalı və perron (y > 17).  Zona 4: metro stansiyası (z = -5.4).
   Dairə: meydan -> metro -> vağzal meydanı -> küçə -> meydan; küçədən metroya yeraltı keçid də var.
   python3 may28.py out.blend [--render qovluq] [--fast] [--only v1,v2]"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector as V
from kit import *
import play, preview, bina
from play import *
from baku import *
import icheri
from icheri import facade, barricade, sandbags, crate, stall, lampw, barrel_fire, shop_bread, pool
from rail import *

UG, RUN0, RUN1 = -5.4, -16.5, -26.55                                         # metronun döşəməsi; pilləkənlərin yuxarı və aşağı başı (x)
HX0, HX1, HY0, HY1, HH = -36.0, -26.5, -18.5, 26.0, 4.8                      # metro zalı
SY, UY, NY = (-18.3, -13.7), (2.95, 6.55), (21.2, 25.8)                      # cənub pilləkəni, yeraltı keçid, şimal pilləkəni (y)
UR0, UR1 = -7.0, -18.6                                                       # yeraltı keçidin pandusu (x)
CARS = []


def gz28(x, y):
    n = fbm(x * .35, y * .35, 1) * .05
    if x < -11.9 and y < 0: return UG * clamp((RUN0 - x) / (RUN0 - RUN1))
    if x < -4.0 and UY[0] - .3 < y < UY[1] + .3: return UG * clamp((UR0 - x) / (UR0 - UR1))
    if x < -13.9 and 0 <= y < 30: return UG * clamp((RUN0 - x) / (RUN0 - RUN1)) if x > HX1 and y > 18 else UG
    if y > 37 or (x > 5 and 2 < y < 10): return 0.0
    if -4.2 < x < 5.2 and -7 < y < 17: return n + .11 * (sstep(2.35, 2.5, abs(x - .5)))      # səki
    return n


play.GZ[0] = gz28


def asset(kind, var, x, y, rot, z=None):
    """Hazır pulsuz model (avtomobil, BTR, avtobus): Unity-də LOD ilə qoyulur, burada sadə önizləmə."""
    CARS.append((kind, var, x, y, gz(x, y) if z is None else z, rot))


def slab(b, x0, y0, x1, y1, z, mat, up=True, step=2.0, col=None, t=0.0):
    """Üfüqi döşəmə / tavan: rəng dəyişsin deyə bölünür."""
    nx, ny = max(1, round((x1 - x0) / step)), max(1, round((y1 - y0) / step)); c = col or (lambda x, y: (clamp(.3 * fbm(x * .3, y * .3, 31)), clamp(.3 + .45 * fbm(x * .5, y * .5, 32)), 1, clamp(.8 * fbm(x * .2, y * .2, 33) - .3)))
    for i in range(nx):
        for j in range(ny):
            q = [(x0 + (x1 - x0) * (i + a) / nx, y0 + (y1 - y0) * (j + d) / ny, z) for a, d in ((0, 0), (1, 0), (1, 1), (0, 1))]; q = q if up else q[::-1]; b.poly(q, mat, [c(p[0], p[1]) for p in q])


def cslab(x0, y0, x1, y1, z, t=.3): cbox(Frame((x0, y0), (x1, y0)), 0, x1 - x0, z - t, z, 0, y1 - y0)


def iwall(nm, p0, p1, z0, H, mat, ops=(), t=.3, plaster=.15, dirt=.45, seed=0, passes=(), back=None, soot=(), ct=.5):
    """Daxili divar (kolliziya ilə)."""
    b = Buf(nm); f = Frame(p0, p1, z0); wall(b, f, H, list(ops), t=t, mat=mat, back=back, plaster=plaster, dirt=dirt, seed=seed, step=1.1, soot=soot); b.build(); fcol(f, H, passes, ct); return f


def upper(nm, fr, z0, H, cols, seed, mat="M_TownAshlar", kinds=("frame", "frame", "shutters", "boards", "hole"), lit=.12, rows=None, w=1.2, h=1.9, plaster=.1, fh=3.7, bal=(), top=None, soot=(), burn=(), rl=None, ac=.3, yellow=None):
    """Stalin dövrü evinin yuxarı mərtəbələri: uca pəncərələr (əsas mərtəbədə alınlıqlı), konsollu iri karniz, künc daşları, açıq və şüşələnmiş balkonlar, damda sürahi / kirəmit,
       kondisioner, novdan, kabel. rl: dam xətti (balustrade | tiles | parapet)."""
    r = random.Random(seed); b = Buf(nm); d = Buf("Det_" + nm); f = Frame(fr.at(0, 0)[:2], fr.at(fr.L, 0)[:2], z0); n = rows or int((H - .7) / fh); ops = []; rl = ("balustrade", "tiles", "parapet")[seed % 3] if rl is None else rl; T = "M_TownTrim"; shut = {(i, j) for k, (i, j, ww) in enumerate(bal) if (seed + k) % 2 and (i, j) not in burn}; full = {(i, j) for i, j, ww in bal}
    for j in range(n):
        for i in range(cols): ops.append(dict(u=fr.L * (i + .5) / cols - w / 2, w=w, v=.75 + fh * j, h=h, arch=.6 if j == n - 1 else 0, k=(i, j)))
    wall(b, f, H, ops, mat=mat, plaster=plaster, dirt=.45, seed=seed, step=1.0, top=top, soot=soot); q = Frame(f.at(0, 0)[:2], f.at(f.L, 0)[:2], z0)
    for o in ops:
        if top and top(o['u']) < o['v'] + h + .3: continue
        u0, v0, (i, j) = o['u'], o['v'], o['k']; g = (0, .35, 1, 0); dark_box(b, f, o); hh = h - (.6 if j == n - 1 else 0)
        for s in (-.2, w): bar(b, f, u0 + s, v0, u0 + s + .2, v0 + hh, -.05, .07, T, g, "lr")
        if j < n - 1: bar(b, f, u0 - .2, v0 + h, u0 + w + .2, v0 + h + .3, -.05, .07, T, g, "lrb")
        rstone(b, f, u0 - .27, v0 - .14, u0 + w + .27, v0, -.2, .2, rnd=r, col=(0, .5, 1, 0))
        if (i, j) not in shut and not (top and top(u0) < v0 + h + 1.2):
            bina.hood(d, f, o, r, ("pediment" if (i + seed) % 2 else "segment") if j == 0 and n > 1 and H - v0 > 4 else "cornice")
        if (i, j) not in full: bina.apron(d, f, o, r, h=.36)
        fire_ = o['k'] in burn; on = not fire_ and r.random() < lit; kd = "hole" if fire_ else "frame" if on or (i, j) in full else r.choice(kinds); window(d, f, o, rnd=r, kind=kd, lit=on, broken=.35, look="man" if on and r.random() < .25 else None)
        if fire_: p = f.at(u0 + w / 2, v0 + .2, -.45); fire(p, 1.1)
        if r.random() < ac and not fire_ and (i, j) not in full and (i + 1, j) not in full and not (top and top(u0 + w + 1) < v0 + 1.5): bina.aircon(d, f, u0 + w + .82, v0 + r.uniform(-.1, .5), r)
        elif r.random() < .12 and not fire_ and not top: bina.dish(d, f.at(u0 - .5, v0 + .8, .28), f.rot - math.pi / 2 + r.uniform(-.7, .7), r, .36)
    for i, j, ww in bal:
        u = f.L * (i + .5) / cols - ww / 2; v = .62 + fh * j; balcony(b, f, u, v, ww, 1.05, r, rail=(i, j) not in shut)
        if (i, j) in shut: sushebend(d, f, u + .04, v, ww - .08, 2.4, .96, r, broken=.2, struts=False, lit=r.random() < .3)
        elif r.random() < .7: bina.pots(d, f, u + .1, u + ww - .1, v, .85, r)
    for s, x in ((0, 0), (1, f.L)):                                         # künc daşları
        z = .1; k = 0
        while z < H - .95:
            e = min(r.uniform(.4, .5), H - .9 - z); q = .62 if k % 2 else .38
            if not (top and top(x) < z + e + .3): rstone(b, f, x if not s else x - q, z, x + q if not s else x, z + e - .012, -.05, .05, rnd=r, ch=.025)
            z += e; k += 1
    sweep(b, f, -.1, BELT, rnd=r); sweep(b, f, H - .5, [(o * 1.6, z * 1.4) for o, z in CORNICE], rnd=r, top=(lambda u: 99 if top(u) > H - .2 else 0) if top else None, miss=.03); bina.modillions(d, f, H - .5, rnd=r, top=top)
    if top: bina.roofline(b, d, f, H, r, "parapet" if rl == "tiles" else rl, None, top, mat)
    else: b.poly([f.at(-.1, H, .1), f.at(fr.L + .1, H, .1), f.at(fr.L + .1, H, -8), f.at(-.1, H, -8)], "M_TownTar", (0, .4, 1, 0)); bina.roofline(b, d, f, H, r, rl, None, None, mat)
    b.build(); bina.reg(nm, fr, z0 + (H if not top else min(H, top(0))), d, getattr(fr, "info", {}).get('occ', ()), [(o['u'], o['u'] + w) for o in ops[:cols]] + [(f.L * (i + .5) / cols - ww / 2, f.L * (i + .5) / cols + ww / 2) for i, j, ww in bal], z0 - .9, seed, pipes=0 if top else 1, yellow=yellow); return f


def rust(fr, v1, seed, v0=.55):
    """Birinci mərtəbədə iri yonulmuş daş zolaqları: yalnız boş divar parçalarında (oyun nöqtələri və açıqlıqlar toxunulmazdır)."""
    d = Buf("Det_Rust"); bina.rustic(d, fr, v0, v1, [(a - .12, c + .12, 0, 9 if h < 2.35 or h > 3.4 else h + .3) for a, c, h in fr.info['occ']], random.Random(seed)); d.build() if d.f else None


def fins(b, f, spans, v0, v1, step=.62):
    """Metro binasının modernist üzlüyü: haşiyəli panel içində şaquli daş qabırğalar."""
    for a, c in spans:
        for u0, z0, u1, z1 in ((a - .1, v0 - .14, c + .1, v0), (a - .1, v1, c + .1, v1 + .14), (a - .1, v0, a, v1), (c, v0, c + .1, v1)): bar(b, f, u0, z0, u1, z1, -.02, .16, "M_TownTrim", (0, .4, 1, 0))
        b.poly([f.at(a, v0, .015), f.at(c, v0, .015), f.at(c, v1, .015), f.at(a, v1, .015)], "M_TownConc", (0, .8, .6, .1)); n = max(2, round((c - a) / step))
        for i in range(n): u = a + (c - a) * (i + .5) / n; bar(b, f, u - .07, v0, u + .07, v1, 0, .14, "M_TownTrim", (0, .35, 1, 0), "lr")


def corridor(nm, x0, x1, ys, h, steps=None, face=None, wmat="M_TownMarble", fmat="M_TownGranite", seed=0, cz=None):
    """x boyu enən dəhliz (x0 yuxarı, x1 aşağı uc): yan divarlar, tavan, döşəmə / pillələr, kolliziya. cz(x): tavan hündürlüyü."""
    r = random.Random(seed); b = Buf(nm); ya, yb = ys; n = max(1, round(abs(x1 - x0) / 1.15)); X = sorted({round(x0 + (x1 - x0) * i / n, 3) for i in range(n + 1)} | {q for q in (RUN0, UR0, UR1) if x1 < q < x0}, reverse=True); ym = (ya + yb) / 2; cz = cz or (lambda x: gz(x, ym) + h)
    for i, (a, c) in enumerate(zip(X, X[1:])):
        za, zc, ta, tc = gz(a, ym), gz(c, ym), cz(a), cz(c); g = lambda x, z: (clamp(.2 + .6 * fbm(x * .5, z * .6, seed)), clamp(.35 + .5 * fbm(x * .4, z * .9, seed + 3)), 1, 0)
        for y, s in ((ya, 1), (yb, -1)):                                    # yan divarlar (içəri baxır)
            for k in range(2):
                q = [V((a, y, za + (ta - za) * k / 2)), V((c, y, zc + (tc - zc) * k / 2)), V((c, y, zc + (tc - zc) * (k + 1) / 2)), V((a, y, za + (ta - za) * (k + 1) / 2))]; q = q[::-1] if s < 0 else q
                b.poly(q, wmat, [g(p.x, p.z) for p in q], uv=[(p.x * (1 if s > 0 else -1), p.z) for p in q])
        b.poly([(a, ya, ta), (a, yb, ta), (c, yb, tc), (c, ya, tc)][::-1], "M_TownPlasterIn", (.8, .45, 1, 0)); f = [(a, ya, za), (c, ya, zc), (c, yb, zc), (a, yb, za)][::-1]
        b.poly(f, "M_TownConc" if steps and zc < za else fmat, (0, .5, 1, 0)) if not (steps and abs(zc - za) > .01) else None; COL.poly(f, "M_Col")
        for y, s in ((ya, -1), (yb, 1)): q = [(a, y, za - 1), (c, y, zc - 1), (c, y, tc + 1), (a, y, ta + 1)]; COL.poly(q[::-1] if s < 0 else q, "M_Col")
        COL.poly([(a, ya, ta), (a, yb, ta), (c, yb, tc), (c, ya, tc)][::-1], "M_Col")
        b.poly([(a, ya - .3, ta + .4), (c, ya - .3, tc + .4), (c, yb + .3, tc + .4), (a, yb + .3, ta + .4)][::-1], "M_TownTar")          # üst örtük: ay işığı sızmasın
        if i % 3 == 1: beam(b, (a, ya + .02, ta - .12), (a, yb - .02, ta - .12), .28, .26, "M_TownTrim", (0, .4, 1, 0), r)
    if face is not None: q = [(x0, ya, 0), (face, ya, 0), (face, yb, 0), (x0, yb, 0)]; b.poly(q, fmat, (0, .5, 1, 0)); COL.poly(q, "M_Col")              # divarın qalınlığı içində kandar
    if steps:
        s0, s1 = steps; m = round(abs(s1 - s0) / .32); dx = (s1 - s0) / m
        for i in range(m):
            a, c = s0 + dx * i, s0 + dx * (i + 1); z0, z1 = gz(a, ym), gz(c, ym); w = (clamp(.5 * fbm(a, i, 5)), .35 + .2 * (i % 3 == 0), 1, 0); b.poly([(a, ya, z0), (c, ya, z0), (c, yb, z0), (a, yb, z0)][::-1], fmat, w); b.poly([(c, ya, z1), (c, yb, z1), (c, yb, z0), (c, ya, z0)][::-1], "M_TownTrim", (0, .5, 1, 0))
            b.poly([(c + .05, ya, z0 + .003), (c, ya, z0 + .003), (c, yb, z0 + .003), (c + .05, yb, z0 + .003)], "M_TownYellow", (0, .5, 1, 0)) if i % 4 == 0 else None
    b.build(); return r


# ================================================================ dükanlar
def shelf_shop(kind):
    def go(b, d, f, o, r):
        c = o['u'] + o['w'] / 2; lamp(f.at(c, 2.4, -.8), 80)
        for z in (.35, .8, 1.25, 1.7):
            beam(b, f.at(o['u'], o['v'] + z, -1.3), f.at(o['u'] + o['w'], o['v'] + z, -1.3), .4, .035, "M_TownWhite" if kind == "aptek" else "M_TownWood", (0, .4, 1, 0), r); x = o['u'] + .1
            while x < o['u'] + o['w'] - .15:
                w = r.uniform(.07, .17); h = r.uniform(.1, .28); x += w
                if r.random() < .28: continue
                block(d, f.at(x, o['v'] + z + h / 2 + .02, -1.22 + r.uniform(-.05, .05)), (w * .85, .12, h), f.rot + r.uniform(-.15, .15), r.choice(("M_TownWhite", "M_TownWhite", "M_TownGreenLit", "M_TownPlate", "M_TownOrange") if kind == "aptek" else ("M_TownNar", "M_TownPlate", "M_TownBread", "M_TownWhite", "M_TownBoard")), .005, 0, r)
    return go


def shop_flowers(b, d, f, o, r):
    c = o['u'] + o['w'] / 2; lamp(f.at(c, 2.4, -.7), 80)
    for i in range(6): p = f.at(o['u'] + .25 + .44 * i, o['v'], -.35 - .35 * (i % 2)); lathe(d, p.x, p.y, p.z, [(.09, 0), (.14, .3), (.15, .32)], "M_TownTin", 9); [tube(d, [p + V((0, 0, .25)), p + V((r.uniform(-.16, .16), r.uniform(-.16, .16), r.uniform(.45, .75)))], .008, "M_TownGreenLit" if False else "M_TownPaint", 3) for _ in range(6)]; [block(d, p + V((r.uniform(-.16, .16), r.uniform(-.16, .16), r.uniform(.45, .75))), (.07, .07, .06), r.uniform(0, 6), r.choice(("M_TownNar", "M_TownWhite", "M_TownYellow", "M_TownOrange")), .025, .006, r) for _ in range(8)]


def neon(f, body, u, v, size, mat="M_TownNeon", out=.12, board=True, rnd=random, b=None):
    if board and b: beam(b, f.at(u - size * len(body) * .4, v, .06), f.at(u + size * len(body) * .4, v, .06), .08, size * 1.5, "M_TownBlack", (0, .4, 1, 0), rnd)
    text(body, f.at(u, v, out), f.rot, size, mat, .02)


# ================================================================ zona 1: 28 May meydanı
def plaza():
    r = random.Random(201); d = Buf("Dress_Z1")
    # metro girişi: mərmər üzlük, geniş ağız, beton çardaq, qırmızı M
    w = facade("Metro_Front", Frame((-12, -27), (-12, -7)), 7.6, [('p', 1.2, 'I_Perk_00'), ('zw', 2.9), ('p', 4.7, 'I_Chest_0'), ('p', 6.3, 'Torch_0'), ('open', 11.0, 4.6, 3.5, 0), ('p', 14.9, 'I_Fizz_0'), ('zw', 16.7), ('p', 18.6, 'I_Box_0')], 1, "M_TownMarble", .12, .45, seed=601, up=[], belts=(), plinth=True, orn="", rl="parapet", rn=2, yellow=False)
    b = Buf("Metro_Canopy"); fins(b, w, ((.8, 5.9), (16.1, 19.2)), 3.9, 6.7); block(b, w.at(11, 4.15, 1.5), (9.0, 3.4, .5), w.rot, "M_TownConc", .04, .01, r, (0, .45, 1, 0)); block(b, w.at(11, 4.45, 1.5), (9.3, 3.7, .12), w.rot, "M_TownTrim", .03, .01, r)
    for i in range(12): block(b, w.at(6.9 + .75 * i, 3.86, 1.5), (.12, 3.2, .1), w.rot, "M_TownTrim", .01, 0, r)
    for u in (7.2, 14.8): column(b, *w.at(u, 0, 2.75)[:2], 0, 3.9, .3, n=8, cap=False); cpost(*w.at(u, 0, 2.75)[:2], .4, 4, buf=COLP)
    for i in range(9): u = 7.2 + .95 * i; block(b, w.at(u, 6.0, .1), (.14, .3, 2.3), w.rot, "M_TownTrim", .02, .005, r, (0, .4, 1, 0))      # yuxarıda daş barmaqlıq
    b.build(); neon(w, "METRO", 11, 4.95, .78, "M_TownNeon", 2.2, False); text("28 MAY", w.at(11, 4.15, 3.22), w.rot, .36, "M_TownText", .02); [clamp_(w.at(u, 3.6, 1.6), 95) for u in (9.0, 13.0)]; [prop("mounted_fluorescent_lights", tuple(w.at(u, 3.8, 1.6)), w.rot, 1, tris=600, col=False) for u in (9.0, 13.0)]
    p = V((-8.4, -11.2, 0)); tube(d, [p, p + V((0, 0, 4.6))], .07, "M_TownIron", 8); mf = Frame((-8.75, -11.75), (-8.05, -10.65)); beam(d, (-8.9, -11.98, 4.9), (-7.9, -10.42, 4.9), .16, 1.5, "M_TownBlack"); [text("M", p + V((0, 0, 4.9)) + n * .1, a, 1.35, "M_TownNeon", .015) for n, a in ((V((.842, -.54, 0)), math.atan2(.842, .54)), (V((-.842, .54, 0)), math.atan2(.842, .54) + math.pi))]; cpost(-8.4, -11.2, .1, 4, buf=COLP); lamp(p + V((.9, -.6, 4.4)), 60)
    # şərq: Stalin evi
    e = facade("House_E", Frame((13, -7), (13, -27)), 4.6, [('p', 1.3, 'I_Perk_01'), ('shop', 3.9, shelf_shop("aptek")), ('zw', 6.7), ('p', 8.5, 'I_Wall_qala14'), ('p', 13.2, 'I_Bench_1'), ('shop', 15.8, shop_bread), ('zw', 18.0), ('p', 19.3, 'Bank_') if False else ('w', 19.2, 'grille')][:-1], 1, "M_TownAshlar", .1, .5, seed=602, up=[], belts=(4.15,), cor=False, quo=(1, 1))
    shop_sign(d, e, "APTEK", 3.9, 3.1, 2.5, .42, "M_TownGreenLit", "M_TownPlate", r); shop_sign(d, e, "ÇÖRƏK", 15.8, 3.1, 2.5, .42, rnd=r); awning(d, e, 14.2, 3.55, 3.2, 1.3, r); upper("Up_E", e, 4.6, 12.2, 6, 611, bal=((1, 0, 2.4), (4, 1, 2.4), (2, 1, 2.2)), burn=((3, 1),), soot=((11.7, 6.5, 1.5),))
    # şimal: iki ev, ortada küçə
    nl = facade("House_NL", Frame((-12, -7), (-3.5, -7)), 4.4, [('p', 1.0, 'I_Perk_02'), ('zw', 2.6), ('p', 4.35, 'I_Reward'), ('p', 7.45, 'LionHead_0')], 1, "M_TownAshlar", .25, .5, seed=603, up=[], belts=(4.0,), cor=False, quo=(0, 1)); upper("Up_NL", nl, 4.4, 8.2, 3, 612, bal=((1, 0, 2.3),))
    nr = facade("House_NR", Frame((4.5, -7), (13, -7)), 4.4, [('p', 1.0, 'I_Wall_olimp'), ('zw', 2.75), ('p', 6.3, 'I_Seal_0'), ('zw', 7.75)], 1, "M_TownAshlar", .15, .5, seed=604, up=[], belts=(4.0,), cor=False, quo=(1, 0)); upper("Up_NR", nr, 4.4, 9.4, 3, 613, bal=((0, 1, 2.3),), top=lambda u: 9.4 - 4.2 * sstep(3.2, 6.4, u))
    plate(d, nl, "VAĞZAL KÜÇƏSİ", 7.6, 3.2); plate(d, nr, "28 MAY MEYDANI", 1.3, 3.2)
    # cənub: bir ev və avtobusla bağlanmış küçə
    s = facade("House_S", Frame((13, -27), (2, -27)), 4.6, [('zw', 1.4), ('d', 3.6), ('zw', 7.4)], 1, "M_TownAshlar", .2, .5, seed=605, up=[], belts=(4.15,), cor=False, quo=(0, 1)); upper("Up_S", s, 4.6, 8.4, 4, 614, bal=((1, 0, 2.3),), burn=((2, 0),))
    sw = Frame((2, -27), (2, -44)); b = Buf("House_SW"); wall(b, sw, 12, [dict(u=2 + 3.4 * i, w=1.2, v=1.2 + 3.7 * j, h=1.8) for i in range(4) for j in range(3)], mat="M_TownAshlar", plaster=.2, seed=606, step=1.4); wd = Buf("Det_House_SW"); [(dark_box(b, sw, o), window(wd, sw, o, rnd=r, kind=r.choice(("frame", "frame", "shutters", "hole")), lit=r.random() < .16), bina.hood(wd, sw, o, r, brackets=False)) for o in [dict(u=2 + 3.4 * i, w=1.2, v=1.2 + 3.7 * j, h=1.8) for i in range(4) for j in range(3)]]; bina.roofline(b, wd, sw, 12, r, "balustrade", 3); sweep(b, sw, 11.5, CORNICE, rnd=r)
    ww = Frame((-12, -44), (-12, -27)); wall(b, ww, 9, [dict(u=2 + 3.4 * i, w=1.2, v=1.2 + 3.7 * j, h=1.8) for i in range(4) for j in range(2)], mat="M_TownAshlar", plaster=.3, seed=607, step=1.4); [(dark_box(b, ww, o), window(wd, ww, o, rnd=r, kind=r.choice(("frame", "frame", "shutters", "hole")), lit=r.random() < .16), bina.hood(wd, ww, o, r, brackets=False)) for o in [dict(u=2 + 3.4 * i, w=1.2, v=1.2 + 3.7 * j, h=1.8) for i in range(4) for j in range(2)]]; bina.roofline(b, wd, ww, 9, r, "parapet", 3); wd.build(); sweep(b, ww, 8.6, CORNICE, rnd=r); b.build()
    cbox(Frame((-12, -27.0), (2, -27.0)), 0, 14, -.3, 7, 0, .4); asset("bus_burnt", 0, -5.0, -29.4, .06); fire((-1.8, -28.6, .2), 1.5); fire((-9.6, -30.2, .3), 1.8); fire((-4.0, -36, .2), 2.2)
    for i, (x, a) in enumerate(((-10.6, .1), (-8.3, -.12), (-5.9, .05), (-3.4, .14), (-1.0, -.06), (1.1, .1))): prop("concrete_road_barrier", (x, -27.25), a, tris=1200, col=False)
    text("KARANTİN ZONASI", (-5, -27.62, .62), math.pi, .3) if False else None
    # meydanın ortası: köşk, saat, skamyalar, maşınlar
    kiosk(d, 4.6, -17.2, .25, r); clock_post(d, -2.2, -13.6, r); asset("car", 3, 8.4, -23.4, 2.75); asset("car_burnt", 1, -7.2, -22.2, .55); sandbags(d, [(-4.2, -20.2), (-1.8, -20.9)], .85, r); sandbags(d, [(8.6, -12.6), (10.6, -11.8)], .85, r)
    prop("painted_wooden_bench", (9.9, -16.6), -math.pi / 2); prop("painted_wooden_bench", (-3.8, -8.3), 0) if False else None; prop("fire_hydrant", (11.9, -21.4), .4, tris=1500); prop("metal_trash_can", (12.2, -9.0), .3, keep="metal_trash_can", tris=1600); prop("trashbag", (12.3, -9.9), 1.2); prop("trashbag", (-11.4, -21.6), .3); prop("concrete_road_barrier", (1.8, -10.2), .25, tris=1400); prop("vintage_suitcase", (-6.0, -14.8), .6, tris=1400, col=False); prop("vintage_suitcase", (-5.4, -15.4), 2.0, tris=1400, col=False); prop("barrel_03", (-11.3, -9.1), .3); prop("water_manhole_cover", (1.2, -21.0, .03), .3, tris=700, col=False); prop("planter_box_02", (9.2, -19.4), .2, 1.3, tris=1500)
    scatter(d, [(r.uniform(-11, 12), r.uniform(-26, -8)) for _ in range(90)], r, gz, .03, .13)
    for a, c in (((-12, -13, 7.0), (13, -11.5, 8.2)), ((-12, -21, 6.8), (13, -22.5, 8.8)), ((-3.5, -7, 6.4), (13, -15, 8.4))): cable(d, a, c, 1.3, .013)
    d.build(); [rust(q, 3.95, 740 + i) for i, q in enumerate((e, nl, nr, s))]; lampw(e, 6.0 - .55, 3.0); lampw(nl, 5.2, 2.9); lampw(e, 12.4, 3.0, True); lampw(s, 6.4, 2.9); barrel_fire(-9.2, -24.8); barrel_fire(6.4, -9.4); hang_lamp((-12, -16.5, 7.3), (13, -17.5, 7.6), .36, 1.1, 140); hang_lamp((-12, -23.4, 7.3), (13, -24.0, 8.0), .62, 1.0, 130)


def kiosk(b, x, y, rot, r):
    """Qəzet köşkü: metal çərçivə, şüşə, jalüz, uçuq dam."""
    c, s = math.cos(rot), math.sin(rot); P = lambda a, q: (x + a * c - q * s, y + a * s + q * c); W, D, H = 1.5, 1.1, 2.55; C = [P(-W, -D), P(W, -D), P(W, D), P(-W, D)]
    for i in range(4):
        f = Frame(C[i], C[(i + 1) % 4]); beam(b, f.at(0, 0, 0), f.at(0, H, 0), .1, .1, "M_TownPaint"); b.poly([f.at(0, 0), f.at(f.L, 0), f.at(f.L, .95), f.at(0, .95)], "M_TownPaint", (0, .5, 1, 0)); beam(b, f.at(0, .98, .06), f.at(f.L, .98, .06), .2, .05, "M_TownPaint")
        n = 3 if f.L > 2.5 else 2
        for k in range(n):
            u0, u1 = f.L * k / n + .04, f.L * (k + 1) / n - .04; q = [f.at(u0, 1.02), f.at(u1, 1.02), f.at(u1, 2.2), f.at(u0, 2.2)]
            if i == 0: b.poly(q, "M_TownDark"); b.poly([f.at(u0, 1.75, .02), f.at(u1, 1.75, .02), f.at(u1, 2.2, .02), f.at(u0, 2.2, .02)], "M_TownShutter", (0, .4, 1, 0))
            else: b.poly(q, "M_TownGlass" if (i + k) % 3 else "M_TownGlassLit", uv=[(0, 0), (1, 0), (1, 1), (0, 1)])
            beam(b, f.at(u1 + .04, .95), f.at(u1 + .04, 2.25), .05, .06, "M_TownPaint")
        beam(b, f.at(-.15, 2.4, .12), f.at(f.L + .15, 2.4, .12), .1, .4, "M_TownBoard"); text("MƏTBUAT", f.at(f.L / 2, 2.32, .185), f.rot, .19, "M_TownText", 0, 1) if i in (0, 2) else None; cbox(f, 0, f.L, -.2, 2.6, 0, .3, COLP)
    z = 2.68; e = [V((*P(a * 1.16, q * 1.2), z)) for a, q in ((-W, -D), (W, -D), (W, D), (-W, D))]; b.poly(e, "M_TownTin", (0, .5, 1, 0)); b.poly([p - V((0, 0, .13)) for p in e][::-1], "M_TownBlack"); [b.poly([e[i] - V((0, 0, .13)), e[(i + 1) % 4] - V((0, 0, .13)), e[(i + 1) % 4], e[i]], "M_TownPaint", (0, .4, 1, 0)) for i in range(4)]
    f = Frame(C[0], C[1])
    for i in range(14): block(b, f.at(.25 + .19 * i, 1.06, .1), (.15, .2, .02), rot + r.uniform(-.2, .2), r.choice(("M_TownWhite", "M_TownNar", "M_TownPlate")), .003, 0, r)
    lamp(f.at(1.5, 2.15, -.6), 60)


def clock_post(b, x, y, r):
    lathe(b, x, y, 0, [(.34, 0), (.34, .35), (.2, .45), (.14, .6), (.1, 1.4), (.13, 1.45), (.08, 1.55), (.07, 3.3), (.14, 3.4), (.14, 3.5)], "M_TownBlack", 10, (0, .35, 1, 0)); block(b, (x, y, 3.95), (.95, .34, .95), .3, "M_TownBlack", .06, 0, r); cpost(x, y, .34, 3, buf=COLP)
    for s in (1, -1): f = Frame((x - .5 * s * math.cos(.3), y - .5 * s * math.sin(.3)), (x + .5 * s * math.cos(.3), y + .5 * s * math.sin(.3))); clock(b, f, .5, 3.95, .34, .16)
    lamp((x + .2, y - .9, 3.9), 40)


# ================================================================ zona 2: Vağzal küçəsi
def street():
    r = random.Random(202); d = Buf("Dress_Z2")
    w = facade("Street_W", Frame((-4, -7), (-4, 17)), 4.4, [('p', 1.1, 'I_Perk_03'), ('zw', 2.9), ('p', 4.6, 'I_Wall_simsek'), ('shop', 7.3, shelf_shop("kitab")), ('open', 11.75, 3.6, 2.75, 0), ('p', 14.9, 'BankTerminal'), ('zw', 16.7), ('p', 18.4, 'I_Perk_04'), ('p', 21.9, 'I_Locker'), ('p', 23.3, 'Torch_1')], 2, "M_TownAshlar", .2, .5, seed=621, up=[], belts=(4.0,), cor=False, quo=(1, 1))
    upper("Up_W", w, 4.4, 9.2, 7, 631, bal=((1, 0, 2.3), (4, 1, 2.4), (5, 0, 2.3)), burn=((2, 0),), soot=((8.6, 2.6, 1.4),)); shop_sign(d, w, "KİTAB", 7.3, 3.1, 2.4, .42, rnd=r); neon(w, "YERALTI KEÇİD", 11.75, 3.2, .3, "M_TownAmber", .16, True, r, d); lamp(w.at(11.75, 2.9, .9), 95)
    e = facade("Street_E", Frame((5, 17), (5, -7)), 4.4, [('p', 1.2, 'I_Wall_baki74'), ('zw', 3.0), ('p', 5.0, 'I_Bench_2'), ('open', 8.5, 1.8, 2.8, 0), ('open', 12.4, 3.2, 2.8, 0), ('p', 16.6, 'I_Wall_bowie'), ('zw', 18.5), ('p', 20.2, 'I_Perk_05')], 2, "M_TownAshlar", .3, .5, seed=622, up=[], belts=(4.0,), cor=False, quo=(1, 1))
    upper("Up_EE", e, 4.4, 10.6, 7, 632, bal=((1, 1, 2.3), (3, 0, 2.4), (5, 0, 2.3)), top=lambda u: 10.6 - 5.6 * sstep(8.5, 11, u) * sstep(18.4, 15.5, u), soot=((13, 1.0, 2.2),), burn=((3, 0),)); neon(e, "DÖNƏR", 12.4, 3.35, .55, "M_TownNeon", .2, True, r, d); cbox(e, 10.8, 14.0, -.3, .3)
    doner(r)
    # yeraltı keçid: ağız, düz hissə, pandus
    corridor("Underpass", -4.45, HX1 - .05, UY, 2.65, face=-3.98, wmat="M_TownWTile", fmat="M_TownGranite", seed=7); b = Buf("Under_Dress"); fa = Frame((-4.5, UY[0]), (HX1, UY[0])); [handrail(b, [(x, y, gz(x, 4.7)) for x in (-6.6, -12.8, -18.6)], h=.9) for y in (UY[0] + .1, UY[1] - .1)]
    for x in (-9.5, -15.0, -22.0): prop("mounted_fluorescent_lights", (x, 4.75, gz(x, 4.75) + 2.5), 0, 1, tris=600, col=False); clamp_((x, 4.75, gz(x, 4.75) + 2.4), 94)
    scatter(b, [(r.uniform(-26, -6), r.uniform(3.2, 6.3)) for _ in range(34)], r, gz, .02, .09); b.build()
    # küçə əşyaları
    asset("car_burnt", 2, 1.6, 6.2, 1.2); asset("car", 3, -1.3, -2.6, 1.72); fire((2.2, 7.2, .5), 1.1); prop("concrete_road_barrier", (2.7, 12.4), .35, tris=1400); prop("metal_trash_can", (-3.5, 8.9), .3, keep="metal_trash_can", tris=1600); prop("trashbag", (4.4, 1.0), .4); prop("trashbag", (4.3, .2), 1.9, .9); prop("old_tyre", (3.3, -2.6, gz(3.3, -2.6) + .08), 0, tilt=(math.pi / 2, 0)); prop("exterior_aircon_unit", tuple(w.at(5.9, 4.9, .3)), w.rot, keep="rusted", tris=1800, col=False); prop("exterior_aircon_unit", tuple(e.at(6.6, 4.9, .3)), e.rot, keep="rusted", tris=1800, col=False)
    curb_line(d, -1.95 + .0, r); curb_line(d, 2.95, r)
    scatter(d, [(r.uniform(-3.6, 4.6), r.uniform(-6.6, 16.6)) for _ in range(90)], r, gz, .03, .14); rubble(d, 4.0, 4.3, 1.5, 1.9, .55, r, gz, 26, 52, peak=(.5, 0), burn=.4)
    for i, y in enumerate((-5.6, -1.2, 4.0, 9.0, 13.8)): cable(d, (-4, y, 6.4 + .3 * (i % 2)), (5, y + (.8 if i % 2 else -.7), 6.7), .5, .012)
    [cable(d, (x, -7, 5.9), (x + .2, 17, 5.9), .25, .012) for x in (.1, .8)]                               # trolleybus naqilləri
    d.build(); rust(w, 3.85, 750); rust(e, 3.85, 751); lampw(w, 6.0 - .55, 2.9); lampw(e, 15.1, 2.9, True); lampw(w, 19.3, 2.9); hang_lamp((-4, .5, 6.3), (5, .2, 6.4), .5, .6, 130); hang_lamp((-4, 14.6, 6.3), (5, 14.2, 6.4), .5, .6, 130); mark("Generator_1", -3.2, 13.1 - 4.2, 0, 1, 0)


def curb_line(b, x, r):
    y = -7.0
    while y < 17: L = r.uniform(.9, 1.3); block(b, (x, y + L / 2, .05), (.16, L - .012, .2), 0, "M_TownTrim", .02, .008, r, (0, .55, 1, 0)); y += L


def doner_spit(b, x, y, z, r):
    """Dönər şişi: üst-üstə yığılmış ət dilimləri (hər dilimin kənarı qabarıq və bir az başqa rəngdə), bir yanı düz kəsilib; altda sini, üstdə bibər və şişin ucu."""
    n, m, H = 18, 17, .86; prof = lambda t: .1 + .155 * math.sin(math.pi * min(1, .16 + t * .62)) ** 1.2 - (.09 * max(0, t - .86) / .14)
    ph = [r.uniform(0, 6.3) for _ in range(4)]
    def ring(t, k, out):
        L = []
        for i in range(n):
            a = 2 * math.pi * i / n; q = prof(t) * (1 + .02 * math.sin(3 * a + ph[0] + k * .5) + .016 * math.sin(5 * a + ph[1] - k * 1.7)) + out
            c = math.cos(a + 1.9); q = min(q, (prof(t) - .035) / c) if c > .55 else q                    # bıçaq dəyən yan düzdür
            L.append(V((x + q * math.cos(a), y + q * math.sin(a), z + .06 + H * t + .006 * math.sin(2 * a + ph[2] + k))))
        return L
    P = None
    for k in range(m):
        g = (0, r.choice((.15, .3, .5, .62)), 1, r.choice((.0, .1, .3, .45))); mat = "M_TownBread" if r.random() < .72 else "M_TownMeat"
        A, B, C = ring(k / m, k, -.003), ring((k + .5) / m, k, .0045), ring((k + .97) / m, k, -.003)
        for u, w in ((A, B), (B, C)) if P is None else ((P, A), (A, B), (B, C)):
            for i in range(n): j = (i + 1) % n; b.poly([u[i], u[j], w[j], w[i]], mat, g)
        P = C
    b.poly(P, "M_TownBread", (0, .5, 1, .3)); lathe(b, x, y, z, [(.3, .0), (.31, .035), (.295, .035), (.28, .012), (.02, .012)], "M_TownRail", 20)
    lathe(b, x, y, z + H + .05, [(.05, 0), (.062, .03), (.045, .07), (.012, .09), (.01, .22), (.002, .235)], "M_TownNar", 10); lathe(b, x, y, z - .03, [(.012, .0), (.012, .1)], "M_TownRail", 6)


def doner(r):
    """Dönərxana: küçədən iki girişi olan zal."""
    X0, X1, Y0, Y1, H = 5.5, 12.4, 1.6, 10.2, 3.5; I = "M_TownPlasterIn"; b = Buf("Doner_In"); slab(b, X0 - .5, Y0, X1, Y1, .02, "M_TownChecker"); slab(b, X0, Y0, X1, Y1, H, I, False); slab(b, X0, Y0, X1, Y1, H + .4, "M_TownTar"); b.build(); cslab(X0 - .5, Y0, X1, Y1, .02); cslab(X0, Y0, X1, Y1, H + .4)
    back = Frame((X1, Y1), (X1, Y0)); wall(b := Buf("Doner_E"), back, H, [dict(u=4.05, w=1.3, v=.3, h=1.6)], t=.4, mat=I, back=None, plaster=.85, seed=640); o = dict(u=4.05, w=1.3, v=.3, h=1.6); surround(b, back, o, rnd=r); dark_box(b, back, o); fcol(back, H); zwin(back, 4.7, 2)
    n = Frame((X0, Y1), (X1, Y1)); wall(b, n, H, t=.3, mat=I, back=None, plaster=.8, seed=641); fcol(n, H); s = Frame((X1, Y0), (X0, Y0)); wall(b, s, H, t=.3, mat=I, back=None, plaster=.75, seed=642); fcol(s, H); fi = Frame((X0, Y0), (X0, Y1)); O = [dict(u=11.0 - Y0 - 3.2 + .0, w=3.2, v=0, h=2.8)]
    # küçə divarının iç üzü (e: u = 17 - y; keçidlər y 7.6-9.4 və 3.0-6.2)
    O = [dict(u=3.0 - Y0, w=3.2, v=0, h=2.8), dict(u=7.6 - Y0, w=1.8, v=0, h=2.8)]; wall(b, fi, H, O, t=.05, mat=I, back=None, plaster=.8, seed=643)
    for f in (back, n, s): b.poly([f.at(0, 0, .012), f.at(f.L, 0, .012), f.at(f.L, 1.35, .012), f.at(0, 1.35, .012)], "M_TownWTile", (0, .45, 1, 0)) if f is not back else [b.poly([f.at(a, 0, .012), f.at(c, 0, .012), f.at(c, 1.35, .012), f.at(a, 1.35, .012)], "M_TownWTile", (0, .45, 1, 0)) for a, c in ((0, 3.8), (5.6, f.L))]
    b.build(); put('I_Box_1', back, 1.9, y=.02); put('I_Chest_1', back, 7.2, y=.02); put('I_AxeStand', n, 2.0, y=.02); put('LionHead_1', n, 4.7, y=.02); put('I_Wall_claymore', s, 4.6, y=.02); pool(2, s, .4, 3.0); pool(2, n, 5.7, 6.7)
    d = Buf("Doner_Dress"); f = Frame((8.0, 6.9), (11.2, 6.9)); beam(d, f.at(0, .5, 0), f.at(3.2, .5, 0), .75, .96, "M_TownBoard"); beam(d, f.at(-.05, 1.0, 0), f.at(3.25, 1.0, 0), .85, .05, "M_TownTrim"); cbox(f, 0, 3.2, 0, 1.05, .38, .76, COLP)
    x, y = 8.5, 6.9; doner_spit(d, x, y, 1.03, r); block(d, (x, y + .3, 1.5), (.5, .08, .95), 0, "M_TownRail", .02, 0, r); lamp((x + .1, y - .2, 1.6), 25)      # dönər şişi
    for px, py in ((7.0, 3.4), (9.6, 3.3)):
        block(d, (px, py, .76), (.9, .9, .04), .1, "M_TownWhite", .01, 0, r); tube(d, [(px, py, 0), (px, py, .75)], .04, "M_TownBlack", 6); cpost(px, py, .42, .8, buf=COLP)
        for k in range(3): a = k * 2.1 + px; prop("plastic_monobloc_chair_01", (px + .75 * math.cos(a), py + .75 * math.sin(a), .02), a - 1.6, 1, tris=700, col=False, tilt=(0, 0) if k else (1.45, 0))
    d.build(); prop("television_02", (11.9, 9.6, 2.1), -2.3, 1.2, tris=1400, col=False); prop("ceiling_fan", (9, 5.8, 3.0), .4, 1, tris=1500, col=False); lamp((8.8, 5.0, 2.9), 110)


# ================================================================ zona 3: vağzal meydanı, zal, perron
CX = 1.5                                                                    # vağzalın oxu


def crenels(b, f, H, r, step=1.15, w=.62, h=.85, miss=.08):
    n = int(f.L / step)
    for i in range(n):
        if r.random() < miss: continue
        u = f.L * (i + .5) / n; block(b, f.at(u, H + h / 2, -.25), (w, .5, h), f.rot, "M_TownTrim", .03, .015, r, (0, .45, 1, 0)); block(b, f.at(u, H + h + .1, -.25), (w * .55, .4, .28), f.rot, "M_TownTrim", .04, .015, r, (0, .45, 1, 0))


def square():
    r = random.Random(203); d = Buf("Dress_Z3")
    sw = facade("Back_SW", Frame((-4, 17), (-14, 17)), 4.6, [('p', 1.2, 'I_Perk_08'), ('zw', 3.0), ('p', 4.9, 'I_Seal_2'), ('d', 6.7), ('w', 8.6, 'boards')], 3, "M_TownAshlar", .3, .5, seed=651, up=[], belts=(4.2,), cor=False, quo=(1, 0)); upper("Up_SW", sw, 4.6, 8.8, 3, 661, bal=((1, 1, 2.3),))
    se = facade("Back_SE", Frame((17, 17), (5, 17)), 4.6, [('zw', 1.5), ('p', 3.3, 'Torch_2'), ('D', 5.6), ('zw', 8.2), ('p', 10.2, 'I_Perk_09')], 3, "M_TownAshlar", .2, .5, seed=652, up=[], belts=(4.2,), cor=False, quo=(0, 1)); upper("Up_SE", se, 4.6, 10.2, 4, 662, bal=((0, 0, 2.3), (2, 1, 2.3)), burn=((1, 1),))
    w = facade("Metro_N", Frame((-14, 17), (-14, 37)), 6.6, [('zw', 1.7), ('open', 6.5, 4.6, 3.3, 0), ('p', 10.2, 'I_Fizz_2'), ('zw', 12.2), ('p', 14.2, 'I_Wall_sahdag'), ('d', 16.3), ('w', 18.4, 'grille')], 3, "M_TownMarble", .12, .5, seed=653, up=[], belts=(), plinth=True, orn="", rl="parapet", rn=3, yellow=False)
    b = Buf("Metro_Canopy_N"); fins(b, w, ((.6, 3.0), (10.4, 14.6), (15.6, 19.4)), 3.6, 5.8); block(b, w.at(6.5, 3.85, 1.0), (6.6, 2.4, .4), w.rot, "M_TownConc", .04, .01, r, (0, .45, 1, 0)); b.build(); neon(w, "METRO", 6.5, 4.55, .6, "M_TownNeon", 1.9, False); [lamp(w.at(u, 3.4, .9), 95) for u in (6.5,)]
    e = facade("Depot_E", Frame((17, 37), (17, 17)), 5.0, [('p', 1.5, 'I_Chest_3'), ('zw', 3.6), ('shop', 6.6, shop_flowers), ('d', 9.4), ('zw', 11.6), ('p', 13.7, 'I_Box_2'), ('w', 16.0, 'boards'), ('zw', 18.2)], 3, "M_TownAshlar", .35, .5, seed=654, up=[], belts=(4.4,), cor=False); upper("Up_DE", e, 5.0, 8.6, 6, 663, bal=((3, 0, 2.4),)); shop_sign(d, e, "GÜL", 6.6, 3.05, 2.2, .42, rnd=r)
    station(r)
    # yükləmə, karantin məntəqəsi
    asset("military", 0, 8.8, 25.4, 2.5); prop("covered_car", (-9.4, 31.4), .35, tris=5000); asset("car_burnt", 4, 12.6, 32.4, 1.9); sandbags(d, [(3.6, 28.6), (5.8, 29.8), (8.0, 29.4)], .9, r); sandbags(d, [(-5.2, 21.0), (-7.4, 22.0)], .9, r)
    tent(d, 13.2, 21.4, .06, r); [prop("concrete_road_barrier", (x, y), a, tris=1400) for x, y, a in ((-3.8, 26.4, .2), (-1.6, 32.6, -.3), (5.6, 33.4, .15))]; prop("flood_lights", (3.4, 22.6), 2.4, 1, tris=2600); lamp((3.0, 23.2, 2.2), 130); prop("vintage_suitcase", (-2.4, 34.6), .7, tris=1400, col=False); prop("vintage_suitcase", (-3.0, 35.2), 1.9, 1.1, tris=1400, col=False); prop("wheelchair_01", (4.4, 35.0), 2.2, 1, tris=2600, col=False); prop("hand_truck", (15.6, 30.2), .4, 1, tris=1500, col=False); prop("old_military_crate", (11.2, 23.6), .3, tris=1400); prop("old_military_crate", (12.3, 24.4), 1.1, tris=1400); prop("medical_box", (12.4, 20.4, .82), .5, 1, tris=700, col=False)
    lathe(d, -6.6, 27.2, 0, [(2.0, -.1), (2.0, .45), (2.08, .48), (2.08, .6), (1.75, .6), (1.75, .42), (.01, .5)], "M_TownTrim", 14, (0, .5, 1, 0)); cpost(-6.6, 27.2, 2.08, .62, n=14, buf=COLP); asset("tree_broad", 0, -6.6, 27.2, .4, .3)
    scatter(d, [(r.uniform(-13, 16), r.uniform(18, 36)) for _ in range(110)], r, gz, .03, .14); rubble(d, 15.2, 35.2, 1.9, 1.8, 1.0, r, gz, 36, 53, peak=(.3, .3)); cable(d, (-14, 24, 6.2), (17, 27, 7.2), 1.6, .013); cable(d, (-4, 17, 7.4), (17, 33, 7.4), 1.4, .013); d.build()
    [rust(q, 4.05, 760 + i) for i, q in enumerate((sw, se, e))]; lampw(w, 11.3, 2.9); lampw(se, 6.9, 2.9); lampw(e, 8.3, 2.9); barrel_fire(-12.2, 34.6); barrel_fire(1.0, 19.6); hang_lamp((-14, 22.0, 6.3), (17, 23.0, 7.4), .42, 1.0, 150); hang_lamp((-14, 31.4, 6.3), (17, 30.4, 7.4), .62, 1.0, 150)


def tent(b, x, y, rot, r):
    """Hərbi tibb çadırı: dörd dirək, maili bez, yan divar, xaç."""
    c, s = math.cos(rot), math.sin(rot); P = lambda a, q, z: V((x + a * c - q * s, y + a * s + q * c, z)); W, D = 1.9, 1.5
    for a in (-W, W):
        for q in (-D, D): tube(b, [P(a, q, 0), P(a, q, 2.0)], .035, "M_TownIron", 6)
    for q0, q1, z0, z1 in ((-D, 0, 2.0, 2.75), (0, D, 2.75, 2.0)):
        q = [P(-W, q0, z0), P(W, q0, z0), P(W, q1, z1), P(-W, q1, z1)]; b.poly(q, "M_TownSack", (0, .45, 1, 0), uv=[(0, 0), (3.8, 0), (3.8, 1.6), (0, 1.6)]); b.poly([p - V((0, 0, .02)) for p in q][::-1], "M_TownSack", (0, .7, 1, 0))
    q = [P(W, -D, .1), P(W, D, .1), P(W, D, 2.0), P(W, 0, 2.75), P(W, -D, 2.0)]; b.poly(q, "M_TownSack", (0, .5, 1, 0)); b.poly(q[::-1], "M_TownSack", (0, .6, 1, 0)); f = Frame(P(-W, -D, 0)[:2], P(W, -D, 0)[:2]); beam(b, P(-1.0, .2, .78), P(1.2, .2, .78), .8, .05, "M_TownWood"); [tube(b, [P(a, q, 0), P(a, q, .76)], .025, "M_TownIron") for a in (-.9, 1.1) for q in (-.1, .5)]; cbox(Frame(P(-1.0, -.2, 0)[:2], P(1.2, -.2, 0)[:2]), 0, 2.2, 0, .8, 0, .8, COLP); cbox(Frame(P(W, -D, 0)[:2], P(W, D, 0)[:2]), 0, 2 * D, 0, 2.2, .05, .1, COLP); lamp(P(0, 0, 2.2), 70)


def horseshoe(b, f, u, v, w, h, r, lit=True):
    """Nalşəkilli tağlı hündür pəncərə (tarixi vağzalın əsas naxışı): firuzəyi vitraj, ulduz tor."""
    o = dict(u=u - w / 2, w=w, v=v, h=h, arch=w * .5); surround(b, f, o, rnd=r, w=.2); y = -.2; m = "M_TownGlassBlue" if lit else "M_TownGlass"; vv = v + h - w * .5; n = 14
    c = f.at(u, vv, y); A = [c + f.d * math.cos(math.pi * i / n) * w / 2 + V((0, 0, math.sin(math.pi * i / n) * w / 2)) for i in range(n + 1)]; b.poly([f.at(u - w / 2, v, y), f.at(u + w / 2, v, y)] + A, m, (0, .2, 1, 0))
    for i in range(1, 3): x = u - w / 2 + w * i / 3; beam(b, f.at(x, v, y + .02), f.at(x, vv, y + .02), .05, .05, "M_TownBoard")
    for z in (.02, .5, .98): beam(b, f.at(u - w / 2, v + (vv - v) * z, y + .02), f.at(u + w / 2, v + (vv - v) * z, y + .02), .05, .06, "M_TownBoard")
    for i in range(3):                                                      # çarpaz tor
        for z0, z1 in ((.02, .5), (.5, .98)): x0, x1 = u - w / 2 + w * i / 3, u - w / 2 + w * (i + 1) / 3; z0, z1 = v + (vv - v) * z0, v + (vv - v) * z1; strip(b, f, (x0, z0), (x1, z1), .025, y + .02, "M_TownBoard"); strip(b, f, (x0, z1), (x1, z0), .025, y + .021, "M_TownBoard")
    for k in range(4): a = math.pi * (k + .5) / 4; beam(b, c + f.n * .02, c + f.n * .02 + f.d * math.cos(a) * w * .5 + V((0, 0, math.sin(a) * w * .5)), .03, .03, "M_TownBoard")
    return o


def station(r):
    """Tarixi vağzal: zolaqlı daş, dişli bürclər, üç tağlı giriş; içəridə kassa zalı; arxada perron."""
    f = Frame((-14, 37), (17, 37)); c = CX + 14; H = 9.4; P1 = 2.4; b = Buf("Station_Front"); d = Buf("Det_Station")
    items = [('zw', 1.9), ('p', 3.8, 'I_Wall_semtex'), ('zw', 5.8), ('open', c - 5.2, 2.2, 3.7, 1.1), ('open', c, 3.4, 5.4, 1.7), ('open', c + 5.2, 2.2, 3.7, 1.1), ('p', c + 8.1, 'TrapPanel_0b') if False else ('w', c + 7.9, 'grille'), ('zw', c + 10.2), ('p', c + 12.4, 'I_Perk_11')]
    facade("Station", f, H, items, 3, "M_TownAblaq", -.15, .4, seed=671, dbox=.42, orn="", rl="", srv=False, up=[], belts=(4.3 if False else 6.0,), quo=(0, 0), plinth=True, extra=[dict(u=u - .675, w=1.35, v=6.5, h=2.3, arch=.675) for u in (1.9, 5.0, c + 9.4, c + 12.6)])
    for u in (1.9, 5.0, c + 9.4, c + 12.6): horseshoe(b, f, u, 6.5, 1.35, 2.3, r)
    # mərkəz: qabağa çıxan hündür blok
    g = Frame(f.at(c - 7.4, 0, .35)[:2], f.at(c + 7.4, 0, .35)[:2]); GH = 13.6; OP = [dict(u=7.4 - 5.2 - 1.1, w=2.2, v=0, h=3.7, arch=1.1), dict(u=7.4 - 1.7, w=3.4, v=0, h=5.4, arch=1.7), dict(u=7.4 + 5.2 - 1.1, w=2.2, v=0, h=3.7, arch=1.1)]
    HS = ((2.2, 5.0, 1.5, 3.3), (12.6, 5.0, 1.5, 3.3), (5.6, 8.0, 1.05, 2.0), (7.4, 8.0, 1.05, 2.0), (9.2, 8.0, 1.05, 2.0))
    wall(b, g, GH, OP + [dict(u=u - w / 2, w=w, v=v, h=h, arch=w / 2) for u, v, w, h in HS], t=.36, mat="M_TownAblaq", back=None, plaster=-.15, dirt=.4, seed=672, step=1.0); [surround(b, g, o, rnd=r, sill=False, w=.34) for o in OP]
    for u, v, w, h in HS: horseshoe(b, g, u, v, w, h, r)
    for s, u in ((0, 0), (1, g.L)): q = [g.at(u, 0, 0), g.at(u, 0, -.4), g.at(u, GH, -.4), g.at(u, GH, 0)]; b.poly(q if s else q[::-1], "M_TownAblaq", (0, .4, 1, 0))
    for u in (0, g.L): q = Frame(g.at(u, 0, -.35)[:2], g.at(u, 0, -5)[:2]) if u else Frame(g.at(0, 0, -5)[:2], g.at(0, 0, -.35)[:2]); b.poly([q.at(0, H), q.at(q.L, H), q.at(q.L, GH), q.at(0, GH)], "M_TownAblaq", (0, .4, 1, 0))
    for v, pr in ((5.95, BELT), (11.0, BELT), (GH - .4, CORNICE)): sweep(b, g, v, pr, rnd=r)
    for q, l in ((g, HS), (f, [(u, 6.5, 1.35, 2.3) for u in (1.9, 5.0, c + 9.4, c + 12.6)])):      # oyma: arxivolt, düzbucaqlı çərçivə, stalaktit sırası, ulduzlar, kor tağçalar
        for u, v, w, h in l: bina.hood(d, q, dict(u=u - w / 2, w=w, v=v, h=h, arch=w / 2), r, w=.2); bina.alfiz(d, q, u, v, w, h, r, .4 if w > 1.2 else .3)
    for o in OP: bina.hood(d, g, o, r, w=.34)
    bina.modillions(d, g, GH - .4, .52, .28, .55, .26, r); bina.dentils(d, g, 10.86, step=.34, w=.16, h=.13, d=.09, rnd=r); [bina.star(d, g, u, v, s, r) for u, v, s in ((4.55, 4.75, .42), (10.25, 4.75, .42), (4.0, 11.95, .5), (10.8, 11.95, .5), (.95, 9.2, .4), (13.85, 9.2, .4), (4.0, 9.2, .34), (10.8, 9.2, .34))]
    for u in (1.9, 5.0, c + 9.4, c + 12.6): bina.niche(d, f, u, 3.15, 1.05, 2.0, r, .52)
    for u in (.35, 3.45, 6.6, c + 7.95, c + 11.0, f.L - .4): bina.pilaster(d, f, u, 2.95, 5.95, r, .3); bina.pilaster(d, f, u, 6.2, H - .5, r, .3)
    for a, e in ((0, c - 7.4), (c + 7.4, f.L)): q = Frame(f.at(a, 0)[:2], f.at(e, 0)[:2]); bina.modillions(d, q, H - .36, .5, .24, .42, .22, r)
    d.build(); crenels(b, g, GH, r, 1.05); L = Frame(f.at(0, 0)[:2], f.at(c - 7.4, 0)[:2]); Rr = Frame(f.at(c + 7.4, 0)[:2], f.at(f.L, 0)[:2]); crenels(b, L, H, r); crenels(b, Rr, H, r)
    for u in (0, g.L):                                                     # künc bürcləri
        p = g.at(u, 0, -.3); lathe(b, p.x, p.y, 0, [(.95, 0), (.95, .5), (.78, .6), (.78, GH - .6), (1.0, GH), (1.0, GH + .5), (.86, GH + .55), (.86, GH + 1.6), (1.02, GH + 1.75), (.9, GH + 2.0), (.55, GH + 2.6), (.15, GH + 3.0), (.05, GH + 3.6), (.01, GH + 3.7)], "M_TownTrim", 10, (0, .4, 1, 0)); cpost(p.x, p.y, .95, 6)
    dome(b, CX, 44.0, GH - .6, 4.2, 2.9, "M_TownTin", 16, 5); [b.poly(q, "M_TownTar", (0, .4, 1, 0)) for q in ([(-14, 37, H), (17, 37, H), (17, 50.5, H), (-14, 50.5, H)], [(CX - 7.4, 36.7, GH - .1), (CX + 7.4, 36.7, GH - .1), (CX + 7.4, 41.5, GH - .1), (CX - 7.4, 41.5, GH - .1)])]
    text("BAKI", g.at(4.6, 6.95, .06), g.rot, .8, "M_TownAmber", .03); text("VAĞZALI", g.at(9.0, 6.95, .06), g.rot, .8, "M_TownAmber", .03); clock(b, g, 7.4, 11.9, .72, .02); b.build()
    lamp(g.at(7.4, 6.2, 1.2), 130); [lamp(g.at(u, 4.6, 1.0), 95) for u in (2.2, 12.6)]
    hall(r); platform(r)


def hall(r):
    X0, X1, Y0, Y1, H = -9.0, 12.0, 38.0, 50.0, 8.2; I = "M_TownPlasterIn"; b = Buf("Hall_Shell"); slab(b, X0, 37.0, X1, 51.0, .0, "M_TownChecker"); slab(b, X0, Y0, X1, Y1, H, I, False); cslab(-10, 36.9, 13, 51.1, 0.0); cslab(X0, Y0, X1, Y1, H + .3)
    for i in range(1, 6): x = X0 + 3.5 * i; beam(b, (x, Y0, H - .25), (x, Y1, H - .25), .45, .5, "M_TownTrim", (0, .35, 1, 0), r)
    for y in (42, 46): beam(b, (X0, y, H - .2), (X1, y, H - .2), .4, .4, "M_TownTrim", (0, .35, 1, 0), r)
    b.build(); T = [(10.5, 3.4, 5.0, 1.7), (15.7, 2.2, 3.7, 1.1), (5.3, 2.2, 3.7, 1.1)]; ps = [(u - w / 2, w, h - a * .35) for u, w, h, a in T]; O = [dict(u=u - w / 2, w=w, v=0, h=h, arch=a) for u, w, h, a in T]
    s = iwall("Hall_S", (X1, Y0), (X0, Y0), 0, H, "M_TownMarble", O, .5, .05, seed=681, passes=ps); n = iwall("Hall_N", (X0, Y1), (X1, Y1), 0, H, "M_TownMarble", O, .5, .05, seed=682, passes=ps)
    w = iwall("Hall_W", (X0, Y0), (X0, Y1), 0, H, "M_TownMarble", [dict(u=9.45, w=1.3, v=.3, h=1.6)] + [dict(u=1.2 + 2.1 * i, w=1.5, v=1.15, h=1.3) for i in range(3)], .5, .05, seed=683); e = iwall("Hall_E", (X1, Y1), (X1, Y0), 0, H, "M_TownMarble", [dict(u=1.45, w=1.3, v=.3, h=1.6), dict(u=5.4, w=1.2, v=0, h=2.6, arch=.55)], .5, .05, seed=684)
    b = Buf("Hall_Dress"); zwin(w, 10.1, 3); zwin(e, 2.1, 3)
    for f in (s, n): [surround(b, f, o, rnd=r, sill=False, w=.3) for o in O]
    for f, u in ((w, 9.45), (e, 1.45)): o = dict(u=u, w=1.3, v=.3, h=1.6); surround(b, f, o, rnd=r); dark_box(b, f, o)
    o = dict(u=5.4, w=1.2, v=0, h=2.6, arch=.55); surround(b, e, o, rnd=r, sill=False); plank_door(b, e, o, r); put('I_Wall_abseron12', e, 8.6, y=0); put('I_Perk_Hall', e, 10.8, y=0) if False else None; pool(3, e, 7.0 - .2, 7.6); pool(3, e, 9.6, 11.6); pool(3, s, .6, 3.4); pool(3, n, .4, 3.6); pool(3, n, 17.2, 20.4)
    for i in range(3):                                                      # kassalar
        u = 1.2 + 2.1 * i; o = dict(u=u, w=1.5, v=1.15, h=1.3); surround(b, w, o, rnd=r, w=.14); dark_box(b, w, o, 1.2, .3); [tube(b, [w.at(u + .15 * k, 1.15, -.1), w.at(u + .15 * k, 2.45, -.1)], .012, "M_TownRail", 4) for k in range(1, 10)]; text("KASSA %d" % (i + 1), w.at(u + .75, 2.95, .08), w.rot, .3, "M_TownAmber", .01); lamp(w.at(u + .75, 2.2, -.5), 45) if i != 1 else None
    beam(b, w.at(.8, .55, .3), w.at(7.2, .55, .3), .6, 1.1, "M_TownBoard"); beam(b, w.at(.7, 1.12, .32), w.at(7.3, 1.12, .32), .72, .06, "M_TownTrim"); cbox(w, .7, 7.3, 0, 1.2, .65, .7, COLP)
    # qatar tablosu
    beam(b, n.at(7.6, 6.5, .22), n.at(13.4, 6.5, .22), .2, 1.7, "M_TownBlack"); [text(t, n.at(10.5, 7.05 - .27 * i, .335), n.rot, .2, "M_TownAmber", 0, 1) for i, t in enumerate(("QATAR     İSTİQAMƏT        YOL    VAXT", "001   BAKI - TBİLİSİ     1   LƏĞV", "037   BAKI - GƏNCƏ     2   LƏĞV", "602   BAKI - BALAKƏN   1   LƏĞV", "SON QATAR                  1   --:--"))]; clock(b, s, 10.5, 6.6, .55, .05)
    for x in (-3.6, 6.6):
        for y in (41.4, 46.6): column(b, x, y, 0, H, .5, "M_TownMarble", 8); cpost(x, y, .62, 4)
    for x, y, a in ((-6.4, 44.0, math.pi / 2), (9.4, 42.2, math.pi / 2), (1.5, 45.6, 0)): waiting_bench(b, x, y, a, r)
    scatter(b, [(r.uniform(-8, 11), r.uniform(39, 49)) for _ in range(60)], r, lambda a, c: 0, .02, .09); rubble(b, 9.6, 47.4, 1.9, 1.7, .9, r, lambda a, c: 0, 34, 54, peak=(.3, .2), burn=.4); b.build(); fire((9.9, 47.9, .7), 1.0)
    for x, y in ((CX, 44.0), (-5.6, 44.0), (8.8, 43.6)): chandelier(x, y, H, r); lamp((x, y, 5.0), 176)
    for f, u, on in ((s, 2.6, 1), (s, 18.4, 1), (n, 2.6, 1), (n, 18.4, 0)): p = f.at(u, 3.1, .3); prop("industrial_caged_sconce", tuple(f.at(u, 3.0, .02)), f.rot, 1.4, tris=900, col=False); (LAMPS if on else FLICK).append((V(p) + f.n * .3, 90 if on else 96))
    prop("vintage_suitcase", (-7.2, 41.6), .5, 1.1, tris=1400, col=False); prop("vintage_suitcase", (2.8, 46.6), 1.4, 1, tris=1400, col=False); prop("metal_detector", (CX - 2.6, 39.2), 0, 1, tris=1500, col=False) if False else None; prop("WetFloorSign_01", (4.2, 41.2), .5, 1, tris=700, col=False); prop("potted_plant_01", (-8.3, 49.2), 0, 1.5, tris=1500); prop("security_camera_01", tuple(s.at(1.0, 4.6, .1)), s.rot, 1, tris=700, col=False)


def chandelier(x, y, H, r):
    b = Buf("Chandelier"); z = 5.7; tube(b, [(x, y, H), (x, y, z)], .02, "M_TownCopper"); lathe(b, x, y, z - .1, [(.02, -.08), (.14, .05), (.05, .2), (.1, .35), (.03, .5)], "M_TownCopper", 8); n = 8
    for R, h in ((.75, 0),): tube(b, [(x + R * math.cos(2 * math.pi * i / 16), y + R * math.sin(2 * math.pi * i / 16), z + h) for i in range(17)], .022, "M_TownCopper", 5)
    for i in range(n): a = 2 * math.pi * i / n; p = V((x + .75 * math.cos(a), y + .75 * math.sin(a), z)); tube(b, [(x, y, z + .3), p], .012, "M_TownCopper", 4); lathe(b, p.x, p.y, p.z, [(.03, 0), (.05, .05), (.02, .06)], "M_TownCopper", 6); block(b, p + V((0, 0, .13)), (.07, .07, .14), a, "M_TownBulb" if i % 3 else "M_TownWhite", .02, 0, r)
    b.build()


def waiting_bench(b, x, y, rot, r):
    c, s = math.cos(rot), math.sin(rot); P = lambda a, q, z: V((x + a * c - q * s, y + a * s + q * c, z)); L = 1.5
    for sd in (-1, 1):
        for k in range(4): beam(b, P(-L, sd * (.12 + .12 * k), .45 - .01 * k), P(L, sd * (.12 + .12 * k), .45 - .01 * k), .1, .035, "M_TownWood", (0, .35, 1, 0), r)
        for k in range(4): beam(b, P(-L, sd * (.06 + .025 * (3 - k)), .58 + .12 * k), P(L, sd * (.06 + .025 * (3 - k)), .58 + .12 * k), .03, .1, "M_TownWood", (0, .35, 1, 0), r)
    for a in (-L + .08, 0, L - .08): beam(b, P(a, -.52, .2), P(a, .52, .2), .07, .42, "M_TownBlack"); beam(b, P(a, 0, .4), P(a, 0, 1.05), .05, .1, "M_TownBlack")
    cbox(Frame(P(-L, -.55, 0)[:2], P(L, -.55, 0)[:2]), 0, 2 * L, 0, .95, 0, 1.1, COLP)


PX0, PX1, PE, RZ = -20.0, 23.0, 58.6, -1.05                                 # perronun ucları, kənarı, relsin üstü


def platform(r):
    f = Frame((PX1, 51), (PX0, 51)); U = lambda x: PX1 - x; H = 6.6
    facade("Station_Back", f, H, [('p', 1.6, 'I_Perk_10B') if False else ('w', 1.4, 'boards'), ('zw', 3.4), ('d', 5.6), ('w', 8.0, 'grille'), ('zw', 10.4), ('p', 12.4, 'I_Seal_P') if False else ('w', 12.6, 'boards'), ('open', U(CX + 5.2), 2.2, 3.7, 1.1), ('open', U(CX), 3.4, 5.0, 1.7), ('open', U(CX - 5.2), 2.2, 3.7, 1.1), ('zw', U(-8.0)), ('p', U(-10.0), 'I_Perk_PLT') if False else ('w', U(-10.2), 'boards'), ('d', U(-12.8)), ('zw', U(-15.4)), ('w', U(-17.8), 'grille')], 3, "M_TownAblaq", -.1, .45, seed=691, dbox=.42, orn="", rl="", srv=False, up=[], belts=(), plinth=True)
    b = Buf("Platform"); slab(b, PX0, 51, PX1, PE - .9, 0, "M_TownPlat"); slab(b, PX0, PE - .9, PX1, PE, .01, "M_TownTrim", step=1.4, col=lambda x, y: (0, .5, 1, 0)); n = int((PX1 - PX0) / .8)
    for i in range(n): x = PX0 + (PX1 - PX0) * (i + .5) / n; b.poly([(x - .32, PE - .78, .02), (x + .32, PE - .78, .02), (x + .32, PE - .5, .02), (x - .32, PE - .5, .02)], "M_TownYellow", (0, r.uniform(.2, .9), 1, 0)) if r.random() > .06 else None
    ed = Frame((PX1, PE), (PX0, PE)); b.poly([ed.at(0, -1.4), ed.at(ed.L, -1.4), ed.at(ed.L, 0), ed.at(0, 0)], "M_TownConc", (0, .7, 1, .1)); b.build(); cslab(PX0 - .5, 50.9, PX1 + .5, PE, 0.0); cbox(ed, 0, ed.L, -.3, 6, .25, .25)
    we = facade("Plat_W", Frame((PX0, 51), (PX0, PE)), 5.4, [('zw', 1.3), ('p', 4.0, 'I_Pap'), ('w', 6.4, 'grille')], 3, "M_TownAblaq", -.1, .45, seed=692, orn="", rl="", srv=False, up=[], belts=(), plinth=True); ee = facade("Plat_E", Frame((PX1, PE), (PX1, 51)), 5.4, [('w', 1.3, 'boards'), ('zw', 3.4), ('d', 5.6)], 3, "M_TownAblaq", -.1, .45, seed=693, orn="", rl="", srv=False, up=[], belts=(), plinth=True)
    # çardaq
    b = Buf("Canopy"); n = 9; hz = lambda y: 4.75 - .06 * (y - 51)
    for i in range(n): x = PX0 + 2 + (PX1 - PX0 - 4) * i / (n - 1); iron_column(b, x, 56.6, hz(56.6) - .05, r, ((0, -1, 2.2), (0, 1, 1.7), (1, 0, 1.3), (-1, 0, 1.3))); cpost(x, 56.6, .22, 4); beam(b, (x, 51, hz(51) - .05), (x, PE - .1, hz(PE) - .05), .1, .14, "M_TownBlack")
    for y in (51.4, 53.2, 55, 56.6, 58.3): beam(b, (PX0, y, hz(y) + .05), (PX1, y, hz(y) + .05), .09, .1, "M_TownWood", (0, .5, 1, 0), r)
    m = 14
    for i in range(m):
        a, c = PX0 + (PX1 - PX0) * i / m, PX0 + (PX1 - PX0) * (i + 1) / m
        if i in (4, 11): continue
        q = [(a, 51, hz(51) + .12), (c, 51, hz(51) + .12), (c, PE + .3, hz(PE) + .1), (a, PE + .3, hz(PE) + .1)]; b.poly(q, "M_TownTin", (0, .4, 1, 0)); b.poly([V(p) - V((0, 0, .02)) for p in q][::-1], "M_TownTin", (0, .65, 1, 0))
    for i in range(int((PX1 - PX0) / .3)): x = PX0 + .3 * i + .15; b.poly([(x + .13, PE + .3, hz(PE) + .1), (x - .13, PE + .3, hz(PE) + .1), (x - .13, PE + .3, hz(PE) - .22), (x, PE + .3, hz(PE) - .36), (x + .13, PE + .3, hz(PE) - .22)], "M_TownPaint", (0, .5, 1, 0))
    b.build(); d = Buf("Plat_Dress"); [waiting_bench(d, x, 53.0, 0, r) for x in (-14.4, 12.6)]
    for x in (-6.0, 9.0): q = Frame((x + .5, 55.0), (x - .5, 55.0)); [tube(d, [(x + s, 55, hz(55)), (x + s, 55, 3.75)], .014) for s in (-.4, .4)]; block(d, (x, 55, 3.45), (1.7, .16, .6), 0, "M_TownPlate", .02, 0, r); [text("YOL 1", (x, 55 - s * .09, 3.45), 0 if s > 0 else math.pi, .34, "M_TownWhite", 0, 1) for s in (1, -1)]
    c = V((CX, 55, 3.5)); tube(d, [c + V((0, 0, 1.0)), c + V((0, 0, .5))], .02); block(d, c, (1.0, .26, 1.0), 0, "M_TownBlack", .06, 0, r); [clock(d, Frame((CX - .5 * s, 55), (CX + .5 * s, 55)), .5, 3.5, .38, .13) for s in (1, -1)]
    luggage_cart(d, -11.2, 56.0, .2, r); sandbags(d, [(15.4, 55.4), (17.8, 56.6)], .85, r); scatter(d, [(r.uniform(-19, 22), r.uniform(51.5, 58.3)) for _ in range(80)], r, lambda a, c: 0, .02, .1); rubble(d, 20.6, 53.0, 2.0, 1.8, 1.0, r, lambda a, c: 0, 34, 55, peak=(.3, -.2)); d.build()
    prop("vintage_suitcase", (-3.2, 53.0), .3, 1, tris=1400, col=False); prop("vintage_suitcase", (4.2, 57.2), 1.2, 1.1, tris=1400, col=False); prop("metal_trash_can", (-17.2, 51.9), .3, keep="metal_trash_can", tris=1600); prop("fire_hydrant", (18.8, 51.8), .4, tris=1500); prop("korean_fire_extinguisher_01", (6.4 - .4, 51.5), .2, 1, tris=700, col=False) if False else None
    for i, x in enumerate((-15, -5, CX, 7, 16)): (clamp_ if i in (0, 3) else lamp)((x, 54.6, 3.75), 170); prop("caged_hanging_light", (x, 54.6, 4.15), 0, 1.3, tris=1000, col=False)
    FLICK.append((V((21, 54.6, 3.9)), 96)); prop("caged_hanging_light", (21, 54.6, 4.15), 0, 1.3, tris=1000, col=False)
    # yollar, dayanmış qatarlar, kontakt şəbəkəsi, arxa plan
    b = Buf("Tracks"); T1, T2 = 60.9, 65.4; [track(b, Frame((-52, y), (62, y)), 114, RZ, rnd=r) for y in (T1, T2)]; b.poly([(-52, 58.6, RZ - .42), (62, 58.6, RZ - .42), (62, 72, RZ - .42), (-52, 72, RZ - .42)], "M_TownBallast", (0, .6, 1, .1)); b.build()
    b = Buf("Wagon_A"); wagon(b, Frame((-28, T2 - 1.45), (-5, T2 - 1.45)), 23, z=RZ, rnd=r, burnt=True); b.build(); b = Buf("Wagon_B"); wagon(b, Frame((-4, T2 - 1.45), (19, T2 - 1.45)), 23, z=RZ, rnd=r, lit=.3); b.build(); fire((-19.5, T2 - .8, 1.0), 1.9); fire((-14, T2 - .8, 1.0), 1.4)
    b = Buf("Catenary")
    for x in (-24, 2, 28): q = catenary(b, x, 69.0, 8.2, (0, -1, 3.6), r, RZ - .4); q2 = catenary(b, x + .01, 69.4, 8.6, (0, -1, 8.4), r, RZ - .4)
    for y, z in ((T2, 5.9), (T1, 6.1)): [cable(b, (x, y, z), (x + 26, y, z), .0 if k else .35, .012) for x in (-50, -24, 2, 28) for k in (0, 1)]
    fe = Frame((-52, 72), (62, 72)); wall(b, fe, 3.2, mat="M_TownConc", t=.2, plaster=0, dirt=.6, seed=694, step=2.4); [beam(b, fe.at(2.4 * i, 0, .06), fe.at(2.4 * i, 3.3, .06), .2, .22, "M_TownConc") for i in range(48)]; b.build(); fire((30, 66, -.6), 2.0)


def luggage_cart(b, x, y, rot, r):
    c, s = math.cos(rot), math.sin(rot); P = lambda a, q, z: V((x + a * c - q * s, y + a * s + q * c, z)); beam(b, P(-1.1, 0, .55), P(1.1, 0, .55), .95, .08, "M_TownWood", (0, .5, 1, 0), r); tube(b, [P(-1.1, -.45, .6), P(-1.1, -.45, 1.3), P(-1.1, .45, 1.3), P(-1.1, .45, .6)], .025, "M_TownIron")
    for a in (-.75, .75):
        for q in (-.42, .42): p = P(a, q, .24); f = Frame((p.x - c * .3, p.y - s * .3), (p.x + c * .3, p.y + s * .3)); lathe_x(b, f, .3, .24, .19, "M_TownBlack")
    for a, q, w, h, z, m in ((-.6, 0, .75, .5, .6, "M_TownBoard"), (.25, .1, .7, .42, .6, "M_TownPlate"), (-.3, 0, .6, .3, 1.1, "M_TownNar"), (.75, -.1, .35, .6, .6, "M_TownSeat")): block(b, P(a, q, z + h / 2), (w, .32, h), rot + r.uniform(-.2, .2), m, .04, .01, r); beam(b, P(a - w * .3, q - .17, z + h * .5), P(a + w * .3, q - .17, z + h * .5), .02, .04, "M_TownCopper")
    cbox(Frame(P(-1.15, -.5, 0)[:2], P(1.15, -.5, 0)[:2]), 0, 2.3, 0, 1.3, 0, 1.0, COLP)


# ================================================================ zona 4: metro
def metro():
    r = random.Random(204); I = "M_TownPlasterIn"
    # cənub və şimal pilləkənləri (vestibül + eniş)
    for nm, ys, seed, x0 in (("Stairs_S", SY, 11, -12.45), ("Stairs_N", NY, 12, -14.45)):
        ym = (ys[0] + ys[1]) / 2; cz = lambda x: 3.5 if x > RUN0 - .5 else max(3.5 + (gz(x, ym)) * .97, UG + 3.55); cz = (lambda x, ym=ym: (3.5 if x0 < -13 else 3.6) if x > RUN0 - .3 else gz(x + 1.0, ym) + 3.55)
        corridor(nm, x0, HX1 - .05, ys, 3.5, (RUN0, HX1 - .05), x0 + .47, seed=seed, cz=cz)
        d = Buf(nm + "_Rail"); esc(d, ys[0] + .12, r); esc(d, ys[1] - .12, r); mid = ym
        for k in range(5):                                                  # eskalator lampaları
            x = RUN0 - 1.4 - 2.1 * k
            if x < HX1: break
            for y in (ys[0] + .14, ys[1] - .14): z = gz(x, ym) + .95; lathe(d, x, y, z, [(.055, 0), (.05, .03), (.022, .06), (.02, .66), (.035, .69), (.07, .72), (.085, .76), (.08, .775)], "M_TownCopper", 10); lathe(d, x, y, z + .865, [(.115 * math.sin(math.pi * q / 8), -.115 * math.cos(math.pi * q / 8)) for q in range(1, 8)] + [(.002, .115)], "M_TownOpal" if (k + (y > ym)) % 3 else "M_TownWhite", 12)
            if k in (0, 2, 4): (clamp_ if k == 2 else lamp)((x, ym, gz(x, ym) + 3.0), 94)                # < 95: halo yoxdur (oyunçu içindən keçir)
        scatter(d, [(r.uniform(-26, x0 - .3), r.uniform(ys[0] + .4, ys[1] - .4)) for _ in range(40)], r, gz, .02, .1); d.build()
    d = Buf("Turnstiles")                                                   # turniketlər: yalnız divar kənarında
    for x, ys in ((-14.6, SY),):
        for y in (ys[0] + .35, ys[1] - .35): block(d, (x, y, .5), (1.3, .3, 1.0), 0, "M_TownTrim", .04, 0, r); block(d, (x + .5, y, 1.02), (.2, .22, .06), 0, "M_TownGreenLit", .02, 0, r); cbox(Frame((x - .65, y - .15), (x + .65, y - .15)), 0, 1.3, 0, 1.05, 0, .3, COLP)
    d.build(); clamp_((-14.3, -16, 3.2), 94); clamp_((-15.6, 23.5, 3.0), 60)
    # zal
    b = Buf("Metro_Floor"); slab(b, HX0, HY0, HX1 + .5, HY1, UG, "M_TownGranite"); slab(b, HX0 - .02, HY0, HX0 + .8, HY1, UG + .008, "M_TownTrim", step=1.3, col=lambda x, y: (0, .5, 1, 0)); n = int((HY1 - HY0) / .7)
    for i in range(n): y = HY0 + .7 * i + .35; b.poly([(HX0 + .62, y - .29, UG + .015), (HX0 + .86, y - .29, UG + .015), (HX0 + .86, y + .29, UG + .015), (HX0 + .62, y + .29, UG + .015)], "M_TownYellow", (0, r.uniform(.2, .8), 1, 0))
    ed = Frame((HX0, HY1), (HX0, HY0)); b.poly([ed.at(0, UG - 1.4), ed.at(ed.L, UG - 1.4), ed.at(ed.L, UG), ed.at(0, UG)], "M_TownConc", (0, .7, 1, 0)); b.build(); cslab(HX0 - .3, HY0 - .3, HX1 + .6, HY1 + .3, UG); cbox(ed, 0, ed.L, UG - .3, UG + 6, .1, .25)
    e = facade("Metro_E", Frame((HX1, HY1), (HX1, HY0), UG), HH, [('open', 2.5, 4.6, 3.55, 0), ('p', 6.1, 'I_Perk_06'), ('zw', 7.9), ('p', 9.7, 'I_Seal_1'), ('p', 13.9, 'I_Box_3'), ('zw', 16.0), ('p', 17.9, 'Torch_3'), ('open', 21.25, 3.6, 2.65, 0), ('p', 24.4, 'I_Perk_07'), ('zw', 26.2), ('p', 28.2, 'I_Ritual_B'), ('p', 32.3, 'I_Wall_galva'), ('zw', 34.3), ('p', 36.1, 'I_Fizz_1'), ('p', 37.7, 'LionHead_2'), ('open', 42.0, 4.6, 3.55, 0)], 4, "M_TownMarble", .1, .45, seed=701, up=[], belts=(), cor=False, plinth=True)
    mb = Buf("Metro_Mosaic")
    for u, w in ((7.0, 2.6), (15.0, 2.6), (27.2, 2.6), (35.2, 2.6)):
        z0, z1 = 2.55, 4.25; mb.poly([e.at(u - w / 2, z0, .03), e.at(u + w / 2, z0, .03), e.at(u + w / 2, z1, .03), e.at(u - w / 2, z1, .03)], "M_TownTile", (0, .3, 1, 0)); [beam(mb, e.at(*a, .04), e.at(*c, .04), .1, .1, "M_TownCopper", (0, .4, 1, 0), r) for a, c in (((u - w / 2, z0), (u + w / 2, z0)), ((u - w / 2, z1), (u + w / 2, z1)), ((u - w / 2, z0), (u - w / 2, z1)), ((u + w / 2, z0), (u + w / 2, z1)))]
    for u, m, t in ((11.8, "M_TownPlate", "28 MAY"), (30.3, "M_TownNar", "ÇIXIŞ")):
        beam(mb, e.at(u - .75, 1.75, .07), e.at(u + .75, 1.75, .07), .12, 1.9, "M_TownBlack"); mb.poly([e.at(u - .66, .9, .135), e.at(u + .66, .9, .135), e.at(u + .66, 2.6, .135), e.at(u - .66, 2.6, .135)], "M_TownGlassLit", uv=[(0, 0), (1, 0), (1, 1), (0, 1)]); mb.poly([e.at(u - .66, 1.9, .14), e.at(u + .66, 1.9, .14), e.at(u + .66, 2.6, .14), e.at(u - .66, 2.6, .14)], m); text(t, e.at(u, 2.25, .15), e.rot, .32, "M_TownWhite", 0, 1); text("28 MAY MEYDANI" if t == "ÇIXIŞ" else "STANSİYASI", e.at(u, 1.55, .15), e.rot, .13, "M_TownBlack", 0, 1); text("<<<" if t == "ÇIXIŞ" else "QIRMIZI XƏTT", e.at(u, 1.25, .15), e.rot, .12, "M_TownNar", 0, 1); clamp_(e.at(u, 1.8, .9), 30)
    mb.build()
    s = facade("Metro_S", Frame((HX1, HY0), (HX0, HY0), UG), HH, [('p', 1.4, 'I_Perk_10'), ('zw', 3.4), ('p', 5.5, 'I_Bench_3')], 4, "M_TownMarble", .1, .45, seed=702, up=[], belts=(), cor=False); nn = facade("Metro_No", Frame((HX0, HY1), (HX1, HY1), UG), HH, [('w', 1.4, 'grille'), ('p', 3.5, 'I_Bench_4'), ('zw', 5.7), ('p', 7.6, 'I_Chest_2')], 4, "M_TownMarble", .1, .45, seed=703, up=[], belts=(), cor=False)
    b = Buf("Metro_Ceiling"); CZ = UG + HH; slab(b, -41.0, HY0 - .3, HX1 + .3, HY1 + .3, CZ, I, False); X = (-34.0, -29.6)
    for i in range(10): y = -15.4 + 4.5 * i; beam(b, (-41, y, CZ - .22), (HX1, y, CZ - .22), .5, .44, "M_TownTrim", (0, .35, 1, 0), r)
    for x in X: beam(b, (x, HY0, CZ - .18), (x, HY1, CZ - .18), .6, .36, "M_TownTrim", (0, .35, 1, 0), r)
    for i in range(10):
        y = -15.4 + 4.5 * i
        for x in X:
            if x > -30 and (y < -12 or y > 20 or abs(y - 4.75) < 2.4): continue                    # çıxışların qabağı boş qalır
            column(b, x, y, UG, CZ - .36, .4, "M_TownMarble", 8); cpost(x, y, .5, UG + 4, UG - .2)
    # asma tavan lampaları
    for i in range(9):
        y = -13.1 + 4.5 * i; x = -31.8; lathe(b, x, y, CZ - .75, [(.39, -.05), (.43, -.045), (.435, -.01), (.40, .07), (.31, .16), (.19, .225), (.08, .26), (.035, .3), (.02, .33), (.02, .75)], "M_TownCopper", 18); on = i not in (2, 6); lathe(b, x, y, CZ - .8, [(.01, -.205), (.13, -.195), (.24, -.16), (.325, -.1), (.375, -.03), (.385, .03)], "M_TownOpal" if on else "M_TownWhite", 18); lathe(b, x, y, CZ - .8, [(.39, -.012), (.398, .0), (.39, .02)], "M_TownCopper", 18)
        if on: (clamp_ if i % 2 else lamp)((x, y, CZ - 1.25), 120, .36)      # işıq şüşənin altında (öz kölgəsi düşməsin), halo şüşənin üstündə
        else: FLICK.append((V((x, y, CZ - .93)), 100))
    b.build()
    # tunel yolu, qatar
    b = Buf("Metro_Track"); f = Frame((-38.4, -34), (-38.4, 42)); track(b, f, 76, UG - 1.0, bed=2.3, slab=True, rnd=r); tw = Frame((-40.9, -34), (-40.9, 42)); wall(b, Frame((-40.9, -34), (-40.9, 42), UG - 1.5), HH + 1.5, mat="M_TownWTile", t=.1, back=None, plaster=.2, dirt=.5, seed=704, step=1.6)
    for y in (-8.0, 10.0, 22.0): beam(b, (-40.82, y - 2.2, UG + 2.3), (-40.82, y + 2.2, UG + 2.3), .06, .95, "M_TownPlate"); text("28 MAY", (-40.76, y, UG + 2.3), math.pi / 2, .62, "M_TownWhite", .01)
    for a, c in ((HY0 - 15.5, HY0), (HY1, HY1 + 16)):                                              # tunel ağızları
        q = Frame((HX0 + .2, c), (HX0 + .2, a), UG - 1.5); wall(b, q, HH + 1.5, mat="M_TownConc", t=.1, back=None, plaster=0, dirt=.7, seed=705, step=2.0); b.poly([(-41, a, CZ - .4), (HX0 + .3, a, CZ - .4), (HX0 + .3, c, CZ - .4), (-41, c, CZ - .4)][::-1], "M_TownConc", (0, .7, 1, .3)); b.poly([(-41, a if a < 0 else c, UG - 1.5), (HX0 + .3, a if a < 0 else c, UG - 1.5), (HX0 + .3, a if a < 0 else c, CZ), (-41, a if a < 0 else c, CZ)][::1 if a > 0 else -1], "M_TownDark")
    b.build(); b = Buf("Metro_Train"); metro_car(b, Frame((-37.05, 8.4), (-37.05, -10.2))[0] if False else Frame((-37.05, -10.4), (-37.05, 8.2)), 18.6, z=UG - 1.0, rnd=r); b.build(); b = Buf("Metro_Train2"); metro_car(b, Frame((-37.05, -29.6), (-37.05, -11.0)), 18.6, z=UG - 1.0, rnd=r, lit=.2); b.build(); clamp_((-38.4, -5, UG + 1.6), 60); clamp_((-38.4, 4, UG + 1.6), 60); fire((-38.6, 14.6, UG - .8), 1.3); fire((-38.6, 34, UG - .8), 1.8)
    # zalın əşyaları
    d = Buf("Metro_Dress"); hr = None; info_stand(d, -31.8, -4.2, math.pi / 2, r); [waiting_bench_at(d, x, y, a, r) for x, y, a in ((-31.8, 11.9, math.pi / 2), (-31.8, -8.7, math.pi / 2))]; rubble(d, -34.4, 17.4, 1.5, 2.3, 1.1, r, gz, 46, 56, peak=(-.3, 0), burn=.3); scatter(d, [(r.uniform(-35.5, -27), r.uniform(-18, 25.5)) for _ in range(110)], r, gz, .02, .11); sandbags(d, [(-30.4, 19.0), (-28.4, 19.6)], .85, r)
    d.build(); prop("vintage_suitcase", (-33.0, 1.2), .4, 1, tris=1400, col=False); prop("vintage_suitcase", (-28.0, -9.6), 1.4, 1.1, tris=1400, col=False); prop("trashbag", (-35.2, -17.8), .4); prop("trashbag", (-34.6, -17.9), 1.6, .9); prop("metal_trash_can", (-27.1, 1.4), .3, keep="metal_trash_can", tris=1600); prop("wooden_crate_01", (-35.3, 25.2), .2, 1.1, tris=1200); prop("barrel_03", (-27.2, 13.1), .3); prop("steel_frame_shelves_01", (-35.0, 25.3), 0, 1, tris=1200) if False else None
    mark("Generator_2", -32.0, 6.9, UG, 1, 0)
    # üst örtük: ay işığı yeraltına sızmasın
    b = Buf("Lid"); b.poly([(-42, -35, -.25), (HX1 + .4, -35, -.25), (HX1 + .4, 43, -.25), (-42, 43, -.25)], "M_TownTar"); [b.poly([(-30, y0, 4.3), (x, y0, 4.3), (x, y1, 4.3), (-30, y1, 4.3)], "M_TownTar") for y0, y1, x in ((-19, -13, -12.6), (20.5, 26.5, -14.6), (2, 7.5, -4.6))]; b.build()


def esc(b, y, r):
    """Pilləkən kənarında dəmir-mis məhəccər."""
    ym = y; X = (RUN0 + .2, RUN1 + 1.4); P = [(x, y, gz(x, -16 if y < 0 else 23.5)) for x in (RUN0 + 1.0, RUN0, HX1 - .1)]; handrail(b, P, r, .92, .035, "M_TownCopper")


def info_stand(b, x, y, rot, r):
    """Metro xəritəsi lövhəsi (iki üzlü) və SOS dirəyi."""
    f = Frame((x - math.cos(rot) * .9, y - math.sin(rot) * .9), (x + math.cos(rot) * .9, y + math.sin(rot) * .9), UG)
    for u in (0, 1.8): tube(b, [f.at(u, 0), f.at(u, 2.3)], .04, "M_TownRail", 6)
    for k in (f, Frame(f.at(1.8, 0)[:2], f.at(0, 0)[:2], UG)):
        b.poly([k.at(.05, .8, .03), k.at(1.75, .8, .03), k.at(1.75, 2.2, .03), k.at(.05, 2.2, .03)], "M_TownWhite", (0, .3, 1, 0)); S = {"M_TownNar": [(.2, 1.1), (.6, 1.5), (1.1, 1.5), (1.6, 1.95)], "M_TownGreenLit": [(.3, 2.05), (.85, 1.5), (1.4, 1.0)], "M_TownPlate": [(.6, .95), (1.1, 1.5), (1.2, 2.1)]}
        for m, p in S.items(): [beam(b, k.at(*a, .04), k.at(*c, .04), .012, .035, m) for a, c in zip(p, p[1:])]; [block(b, k.at(u, v, .045), (.06, .02, .06), k.rot, "M_TownBlack", .02, 0, r) for u, v in p]
    cbox(f, 0, 1.8, 0, 2.3, .06, .12, COLP)


def waiting_bench_at(b, x, y, rot, r):
    q = Buf("tmp"); waiting_bench(q, x, y, rot, r); n = len(b.v); [b.poly([q.v[i] + V((0, 0, UG)) for i in f], q.mats[m], [q.c[i] for i in f], [q.uv[i] for i in f]) for f, m in zip(q.f, q.m)]
    c, s = math.cos(rot), math.sin(rot); cbox(Frame((x - 1.5 * c + .55 * s, y - 1.5 * s - .55 * c), (x + 1.5 * c + .55 * s, y + 1.5 * s - .55 * c), UG), 0, 3.0, 0, .95, 0, 1.1, COLP)


# ================================================================ yer
def ground():
    st = 1.0; bufs = {}; R = [(-12, -46, 13, -7), (-4, -7, 5, 17), (-14, 17, 17, 37)]
    for x0, y0, x1, y1 in R:
        for i in range(int(x1 - x0)):
            for j in range(int(y1 - y0)):
                x, y = x0 + i, y0 + j; k = (int((x + 60) // 14), int((y + 60) // 14)); b = bufs.setdefault(k, Buf("Ground_%d_%d" % k)); q = [V((a, c, gz(clamp(a, x0 + .01, x1 - .01), clamp(c, y0 + .01, y1 - .01)))) for a, c in ((x, y), (x + 1, y), (x + 1, y + 1), (x, y + 1))]
                road = (-4 < x + .5 < 5 and abs(x + .5 - .5) < 2.5) or (y0 == -46 and (-3.5 < x < 5) and y > -13) or (y0 == -46 and y < -25) or (y0 == 17 and abs(x + .5 - .5) < 5 and y < 25) or (y0 == 17 and 19.9 < y < 27)
                def col(p):
                    d = .12 + .55 * fbm(p.x * .28, p.y * .28, 40) - .1; a = 0.0
                    for q_, s2, _ in FIRES: a = max(a, .85 * sstep(1.9 * s2 + .7, .3, math.hypot(p.x - q_.x, p.y - q_.y)) if -1 < q_.z < 1.5 else 0)
                    return (clamp(d), clamp(.35 + .6 * fbm(p.x * .5, p.y * .5, 41)), 1, clamp(a))
                b.poly(q, "M_TownAsphalt" if road else "M_TownPave", [col(p) for p in q])
    d = Buf("Road_Marks"); r = random.Random(9)
    for i in range(6): x = -1.6 + .75 * i; [d.poly([(x, -8.6 + a, .045), (x + .4, -8.6 + a, .045), (x + .4, -8.6 + a + .75, .045), (x, -8.6 + a + .75, .045)], "M_TownWhite", (0, r.uniform(.3, 1), 1, 0)) for a in (0, .8, 1.6)]
    for i in range(9): y = -5.6 + 2.5 * i; d.poly([(.44, y, .05), (.56, y, .05), (.56, y + 1.2, .05), (.44, y + 1.2, .05)], "M_TownWhite", (0, r.uniform(.3, 1), 1, 0))
    d.build()
    for b in bufs.values(): b.build(60)


# ================================================================ qapılar, markerlər
def gameplay():
    r = random.Random(205); barricade("1to2", Frame((-3.5, -7.4), (4.5, -7.4)), 8.0, 2.0, r); barricade("2to3", Frame((-4.0, 16.7), (5.0, 16.7)), 9.0, 2.1, r); barricade("Z14", Frame((-12.7, -13.7), (-12.7, -18.3)), 4.6, 2.1, r); barricade("Z24", Frame((-4.7, 6.55), (-4.7, 2.95)), 3.6, 2.0, r); barricade("Z43", Frame((-14.7, 25.8), (-14.7, 21.2)), 4.6, 2.1, r)
    ZONES.extend([(4, -60, -60, -12.6, 16.9), (4, -60, 2.4, -4.6, 7.1), (4, -60, 16.9, -14.6, 45), (1, -12.6, -60, 60, -7.3), (2, -4.6, -7.3, 60, 16.8), (3, -14.6, 16.8, 60, 120), (3, -60, 45, 60, 120)])
    for i, (x, y) in enumerate(((-.6, -23.6), (1.0, -24.2), (2.6, -23.6), (1.0, -22.4))): mark("PlayerSpawn_%d" % (i + 1), x, y, gz(x, y) + .1, 0, 1)
    RT = [(1.0, -23.4), (.6, -19.0), (.8, -14.0), (.4, -10.5), (.4, -7.4), (.6, -4.6), (1.6, -1.0), (-.6, 3.4), (-.9, 7.4), (.2, 10.6), (.2, 14), (.4, 16.7), (.6, 20), (-.6, 24.4), (.6, 29.6), (1.5, 34), (1.5, 37.5), (1.5, 42), (3.6, 45.4), (1.5, 48.6), (1.5, 51.4), (.4, 54.4), (-6, 54.4), (-13, 55), (-17.6, 55)]
    for i, (x, y) in enumerate(RT): mark("Route_%03d" % i, x, y, gz(x, y) + .1)
    m = -16.0; L0 = [(-3, -15.6, 1), (-9.6, m, 1), (-12.7, m, 4), (-16.4, m, 4), (-22, m, 4), (-28.0, m, 4), (-31.8, -12, 4), (-30.6, -6.5, 4), (-30.6, 0, 4), (-28.6, 4.7, 4), (-30.6, 9, 4), (-30.4, 15, 4), (-31.4, 21, 4), (-28.0, 23.5, 4), (-22, 23.5, 4), (-16.4, 23.5, 4), (-14.7, 23.5, 3), (-10.6, 23.6, 3), (-3.6, 24.6, 3)]; L1 = [(-28.6, 4.7, 4), (-22, 4.75, 4), (-16, 4.75, 4), (-10, 4.75, 4), (-4.7, 4.75, 2), (-1.4, 4.75, 2)]
    for k, l in enumerate((L0, L1)):
        for i, (x, y, z) in enumerate(l): mark("Loop_%d_%03d_Z%d" % (k, i, z), x, y, gz(x, y) + .1)
    mark("ExtractionZone", -1.4, 55.2, 0); mark("ExtractionTrainStart", 95, 60.9, RZ, -1, 0); mark("ExtractionTrainStop", -8.5, 60.9, RZ, -1, 0); mark("BossSpawn", 11.4, 28.0, 0); mark("Landmark_HistoricStation", CX, 44, 0); mark("Landmark_MetroEntrance", -12, -16, 0); mark("Interior_0", 9.0, 6.0, 1.6)
    ZS = ((-9.4, -19.4), (9.6, -14.6), (6.2, -24.6), (-6.0, -9.0), (-3.0, -4.6), (3.6, 1.0), (-2.4, 14.6), (10.6, 4.4), (-33.6, -10.6), (-28.6, -11.2), (-30.8, 7.6), (-34.4, 11.0), (-28.4, 17.0), (-33.0, 22.6), (-11.4, 20.0), (14.8, 26.6), (-10.4, 35.0), (6.6, 20.4), (-7.0, 47.4), (9.6, 40.6), (-15.6, 53.4), (17.0, 53.4), (8.4, 56.0))
    for i, (x, y) in enumerate(ZS): mark("ZombieSpawn_%d" % i, x, y, gz(x, y))
    for i, (x, y) in enumerate(((1.8, -21.6), (-7.4, -16.8), (6.8, -11.0), (.4, .6), (-1.4, 11.0), (8.6, 5.0), (-31.0, -14.6), (-30.4, 1.6), (-32.4, 13.4), (-4.6, 30.2), (10.8, 21.8), (1.6, 40.4), (-5.4, 48.0), (3.0, 53.6), (-12.4, 54.6))): mark("Blood_%d" % i, x, y, gz(x, y) + .025)
    mark("SmokeColumn_0", -30, -30, 9.0); mark("SmokeColumn_1", 30, 6, 11.0); mark("SmokeColumn_2", 34, 62, 6.0)
    PLACES["Trap_0"] = (.4, -2.8 + 3.6, gz(.4, .8), 0, 1, 4.2); PLACES["Trap_1"] = (-22.6, 4.75, UG, 1, 0, 1.75); PLACES["Trap_2"] = (-6.4, -18.6, gz(-6.4, -18.6), 0, 1, 4.6)
    putxy("TrapPanel_0", -3.98, 1.95, 1, 0); putxy("TrapPanel_1", -24.9, UY[0] + .02, 0, 1, UG); putxy("TrapPanel_2", -11.98, -19.55, 1, 0)
    rr = random.Random(12); used = [(p[0], p[1]) for n, p in PLACES.items() if not n.startswith("Trap_")]
    print("boş divar:", {z: len(q) for z, q in POOL.items()})
    def pick(zone, dist=.85):
        c = [q for q in POOL[zone] if all(math.hypot(q[0] - a, q[1] - b) > dist for a, b in used)]; assert c, ("boş yer yoxdur", zone); q = max(rr.sample(c, min(len(c), 6)), key=lambda q: min(math.hypot(q[0] - a, q[1] - b) for a, b in used)); used.append(q[:2]); return q
    plan = {1: [(1, 1)] * 3, 2: [(2, 2), (2, 2), (2, 4)], 3: [(4, 4), (4, 4), (2, 4)], 4: [(4, 4), (4, 4), (3, 3)]}
    for g, zs in plan.items():
        for k, (za, zb) in enumerate(zs):
            for s, z in (("A", za), ("B", zb)):
                n = "I_Part_%d_%d_%s" % (g, k, s)
                if n not in PLACES: PLACES[n] = pick(z)
    for i, z in enumerate((1, 2, 4)): PLACES["I_Nar_%d" % i] = pick(z, .8)
    print("yerlər:", len(PLACES), "pəncərə:", W[0], "boş:", {z: len(q) for z, q in POOL.items()})


def backdrop():
    """Qonşu məhəllə, vağzalın arxasındakı hündürmərtəbələr, uzaqda Alov qüllələri və küçənin oxunda teleqüllə."""
    bina.finish(); bina.look(); M = ("M_TownAshlar", "M_TownWallB", "M_TownAshlar")
    for i, (x, y, w, d, h, k, lo) in enumerate(((-34, -27, 21, 18, 13.4, "step", 7.6), (-34, -8.5, 21.5, 25, 12.5, "flat", 6.4), (13.4, -6.5, 14, 23, 13.5, "hip", 9.2), (-14, -60, 12, 12, 13, "hip", 3.4), (0, -58, 14, 12, 15, "step", 3.4), (2.6, -44, 14, 16.5, 14, "hip", 3.4), (-34, 27.5, 19.5, 9, 11, "hip", 6.6), (-40, 38, 25.5, 12, 9.0, "flat", 6.8), (18, 38, 16, 12.5, 8.4, "flat", 5.6), (-30, -46, 17.5, 18, 12, "flat", 6.0))): bina.bg_house(x, y, w, d, h, 800 + i, k, .16, M, lo, 4.6 if i == 0 else 0.0)            # 0: metronun girişi və eskalator bu evin altından keçir
    r = random.Random(92)
    for x, y, w, d, H, l in ((-46, 78, 24, 13, 50, .08), (26, 84, 16, 16, 40, .09), (52, 76, 16, 14, 30, .09), (-12, 88, 30, 12, 21, .1), (-24, -72, 16, 12, 34, .08)): b = Buf("Bg_Tower"); bina.grid_tower(b, x, y, w, d, H, r, l); b.build()
    b = Buf("Bg_Far_W"); [bina.flame_tower(b, x, y, H, W, a, r, l, k) for x, y, H, W, a, l, k in ((-74, 0, 58, 8.6, 1.1, 1, False), (-80, -18, 53, 8.4, 2.5, .5, True), (-66, -28, 52, 8.0, 4.0, .9, False))]; b.build(); b = Buf("Bg_Far_S"); bina.tv_tower(b, 5, -88, 66, r); b.build()


VIEWS = {"v01_spawn": ((1.2, -25.4, 1.7), (-3.2, -10, 3.2)), "v02_metro": ((3.6, -12.4, 1.7), (-12, -16.4, 2.8)), "v03_plaza_e": ((-8.6, -14.4, 1.7), (13, -17, 3.6)), "v04_south": ((-.4, -9.6, 1.7), (-3.4, -28, 2.4)), "v05_street": ((.2, -5.8, 1.7), (.9, 16, 3.4)), "v06_doner": ((-2.2, 1.2, 1.7), (7.4, 7.4, 1.9)), "v07_doner_in": ((11.4, 2.6, 1.7), (5.2, 9.0, 1.4)), "v08_street_back": ((2.0, 15.2, 1.7), (-1.6, -4, 3.0)), "v09_square": ((-1.0, 18.6, 1.7), (2.4, 37, 6.2)), "v10_square_w": ((9.4, 33.9, 1.7), (-14, 23, 2.6)), "v11_station": ((-9.8, 20.4, 1.7), (3.4, 37, 5.0)), "v12_hall": ((9.0, 39.4, 1.7), (-9, 45.0, 2.6)), "v13_hall_n": ((-7.6, 39.6, 1.7), (6, 50, 4.0)), "v14_platform": ((13.6, 53.4, 1.7), (-20, 57.6, 2.2)), "v15_platform_e": ((-15.4, 52.8, 1.7), (20, 60, 2.0)), "v16_stairs": ((-13.2, -16.0, 1.7), (-28, -16, -3.6)), "v17_metro_hall": ((-28.2, -16.2, UG + 1.7), (-33.6, 6, UG + 1.7)), "v18_metro_mid": ((-28.0, 14.6, UG + 1.7), (-36.6, -5, UG + 1.4)), "v19_metro_n": ((-33.4, 8.2, UG + 1.7), (-27.4, 26, UG + 1.9)), "v20_under": ((-25.6, 4.7, UG + 1.7), (-8, 4.8, -1.2)), "v21_top": ((-52, -46, 58), (-4, 18, 0))}


# damaltı yerlər (x0, y0, x1, y1): burada yağış yoxdur
DRY = [(-41, -19, -26, 27), (-27, -18.6, -12.4, -13.4), (-27, 2.8, -4.4, 6.7), (-27, 21, -14.4, 26), (5.5, 1.6, 12.4, 10.2), (-9, 37.4, 12, 50.6), (-20, 51, 23, 58.6)]
# əks zondları: mərkəz (x, y, z), ölçü (x, y, z)
PROBES = [(1, -16, 2.4, 27, 21, 14), (.4, 5, 2.4, 10, 25, 13), (8.8, 5.9, 1.8, 7.2, 9, 3.8), (2, 26, 2.6, 32, 21, 15), (1.5, 43, 3.0, 21.5, 12.6, 8.6), (1.5, 54.8, 2.2, 44, 8.4, 7), (-20, -16, -1.0, 16, 5, 10), (-31.6, -6, UG + 2.0, 11, 25, 5.2), (-31.6, 15.5, UG + 2.0, 11, 21, 5.2), (-15.5, 4.75, -1.4, 23, 4, 9), (-20, 23.5, -1.0, 13, 5, 10)]


def indoor():
    """Yeraltı və daxili səthlər: göyün ətraf işığı düşməsin deyə AO kanalı azaldılır (TownWall şeyderi)."""
    B = [(-60, -40, -12.5, 45, -9, 3.9), (-27, 2.4, -4.5, 7.2, -9, 3), (-9.1, 37.4, 12.1, 50.6, -.2, 8.3), (5.45, 1.5, 12.5, 10.3, -.1, 3.55)]
    for o in bpy.data.objects:
        if o.type != 'MESH' or o.name.startswith(("COL_", "Bg_", "Prop_")) or "Col" not in o.data.color_attributes: continue
        me = o.data; a = me.color_attributes["Col"]; n = len(me.loops); c = [0.0] * (n * 4); a.data.foreach_get("color", c); ch = False
        for p in me.polygons:
            q = o.matrix_world @ p.center + p.normal * .1
            if any(x0 < q.x < x1 and y0 < q.y < y1 and z0 < q.z < z1 for x0, y0, x1, y1, z0, z1 in B):
                ch = True
                for l in p.loop_indices: c[l * 4 + 2] = .6
        if ch: a.data.foreach_set("color", c)


def cars_preview():
    """Avtomobillərin önizləməsi (yalnız Blender-də): private repodakı FBX, LOD2."""
    P = os.environ.get("TOWN_CARS", "/tmp/pw/Assets"); cat = json.load(open(P + "/Resources/asset_catalog.json")) if os.path.exists(P + "/Resources/asset_catalog.json") else None; out = []
    if not cat: return out
    by = {}; [by.setdefault(a["kind"], []).append(a) for a in cat["assets"]]; mats = {m["name"]: m for m in json.load(open(P + "/Art/asset_materials.json"))["materials"]}; used = set()
    for kind, var, x, y, z, rot in CARS:
        l = by[kind if kind in by else kind.replace("_burnt", "")]; k = 0; v = var % len(l)
        while k in used or ((k * 2654435761) % 2 ** 32) % len(l) != v: k += 1
        used.add(k); out.append((f"Asset_{kind}_{k}", x, y, z, rot)); a = l[v]; fb = P + "/" + a["fbx"].split("Assets/", 1)[1]
        if not os.path.exists(fb) or os.path.getsize(fb) < 2000: print("önizləmə yoxdur:", a["fbx"]); continue
        old = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=fb); new = [o for o in bpy.data.objects if o not in old]
        for o in new:
            if not o.name.split(".")[0].endswith("_LOD1"): bpy.data.objects.remove(o); continue
            o.name = "Preview_Car"; o.matrix_world = __import__('mathutils').Matrix.Translation((x, y, z - a.get("sink", 0))) @ __import__('mathutils').Matrix.Rotation(rot, 4, 'Z') @ o.matrix_world
            for m in o.data.materials:
                q = mats.get(m.name.split(".")[0]); m.use_nodes = True; bs = m.node_tree.nodes.get("Principled BSDF")
                if not q or not bs: continue
                bs.inputs["Base Color"].default_value = tuple(q["color"][:3]) + (1,); f = P + "/" + q.get("albedo", "x/y").split("/", 1)[1]; bs.inputs["Roughness"].default_value = .5
                if "burnt" in kind and kind not in by: bs.inputs["Base Color"].default_value = (.03, .025, .022, 1); continue
                if q.get("albedo") and os.path.exists(f): t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(f, check_existing=True); m.node_tree.links.new(t.outputs[0], bs.inputs["Base Color"])
    return out


def build():
    plaza(); street(); square(); metro(); gameplay(); ground(); backdrop(); import dress2; dress2.may28(asset); COL.build(merge=False); COLP.build(merge=False)


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True); a = sys.argv[1:]; build(); indoor(); n = 0; T = []
    for o in bpy.data.objects:
        if o.type == 'MESH' and not o.name.startswith("COL_"): o.data.calc_loop_triangles(); k = len(o.data.loop_triangles); n += k; T.append((k, o.name))
    print("üçbucaq", n, "obyekt", len(T), "|", ", ".join(f"{x}:{k}" for k, x in sorted(T, reverse=True)[:18])); AS = cars_preview()
    import sample; sample.FIRES[:] = FIRES; sample.LAMPS[:] = LAMPS + FLICK; sample.flames(); [setattr(bpy.data.lights[f'Lamp{i}'], 'color', (.72, .95, .88)) for i in play.COOL]; sample.sky(); preview.setup()
    for q in ("COL_World", "COL_Props"): c = bpy.data.objects[q]; c.hide_render = True; c.hide_viewport = True
    json.dump(dict(marks=MARK + [(nm, x, y, z, math.cos(rot), math.sin(rot)) for nm, x, y, z, rot in AS], places=PLACES, zones=ZONES, bars=play.BARS, probes=PROBES, dry=DRY, fires=[(*p, s) for p, s, _ in FIRES], lamps=[(*p, e, play.HALO.get(i, 0)) for i, (p, e) in enumerate(LAMPS) if i not in COOL], cool=[(*p, e, play.HALO.get(i, 0)) for i, (p, e) in enumerate(LAMPS) if i in COOL], flick=[(*p, e) for p, e in FLICK], views=VIEWS), open(os.path.splitext(a[0])[0] + "_play.json", "w"))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(a[0]))
    if "--render" in a:
        out = a[a.index("--render") + 1]; os.makedirs(out, exist_ok=True); fast = "--fast" in a
        for v in (a[a.index("--only") + 1].split(",") if "--only" in a else VIEWS): c, l = VIEWS[v]; preview.render(f"{out}/{v}.jpg", c, l, 78 if v != "v21_top" else 58, 640 if fast else 1280, 360 if fast else 720, 20 if fast else 64, .9)
