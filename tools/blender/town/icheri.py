"""İçərişəhər - yığcam xəritə (Bakı, gecə, yanğın, dağıntı).
   Zona 1: Qoşa Qala meydanı (y < -8).  Zona 2: əsas küçə + dağılmış ev + çayxana.  Zona 3: Qız Qalası meydanı (y > 41).
   Zona 4: hamam həyəti və arxa dalan (qərb). Dairə: küçə -> dağılmış ev -> həyət -> dalan -> meydan -> qala qapısı -> küçə.
   python3 icheri.py out.blend [--render qovluq] [--fast] [--only v1,v2]"""
import sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector as V
from kit import *
import play, preview, bina, street
from play import *
from baku import *

ITEM_W = dict(zw=1.3, w=1.05, wa=1.05, d=1.2, D=2.0, shop=2.7, open=0)
PLACE_W = {"I_Perk": 1.0, "I_Wall": 1.5, "I_Box": 1.75, "I_Pap": 1.4, "I_Bench": 1.7, "I_Chest": 1.1, "I_Seal": 1.1, "I_Reward": 1.4, "I_Fizz": 1.0, "I_AxeStand": 1.2, "I_Locker": 1.1, "LionHead": 1.15, "Torch": .7, "TrapPanel": .6, "I_Ritual_B": 1.5}
CLOSED = []


def facade(nm, fr, H, items, zone, mat="M_TownWall", plaster=.35, dirt=.35, seed=0, up=None, lev=4.3, uph=1.7, belts=(3.4,), quo=(0, 0), top=None, holes=(), soot=(), cor=True, roof=0, lit=.12, door="M_TownPaint", plinth=True, arch2=.5, extra=(), dbox=1.6,
           rl=None, orn=None, pil=(), srv=None, yellow=None, rn=None, up2=()):
    """Fasad: yerdə `items` (u mərkəzdən), yuxarıda pəncərələr. items: ('zw',u) zombi pəncərəsi, ('w'|'wa',u,növ), ('d',u) qapı, ('D',u) böyük darvaza,
       ('shop',u,qurucu) dükan, ('open',u,en,h,tağ) keçid, ('p',u,ad) avtomat yeri.
       rl: dam xətti (parapet | tiles | balustrade | "" yox), orn: yuxarı pəncərə bəzəyi ("h" arxivolt/sandrik, "a" altlıq lövhəsi, "d" dişcik), pil: pilyastrların u-su, srv: novdan / kabel / qaz (bina.finish)."""
    r = random.Random(seed * 7 + 1); b = Buf(nm); d = Buf("Det_" + nm); ops, occ, passes, todo = [], [], [], []
    for it in items:
        k, u = it[0], it[1]
        if k == 'p':
            w = next((q for p, q in PLACE_W.items() if it[2].startswith(p)), 1.0); put(it[2], fr, u); occ.append((u - w / 2, u + w / 2, it[2])); continue
        w = it[2] if k == 'open' else ITEM_W[k]; o = dict(u=u - w / 2, w=w)
        if k == 'zw': o.update(v=.3, h=1.6)
        elif k == 'w': o.update(v=1.0, h=1.5)
        elif k == 'wa': o.update(v=1.0, h=1.7, arch=.5)
        elif k == 'd': o.update(v=0.0, h=2.6, arch=.55)
        elif k == 'D': o.update(v=0.0, h=2.95, arch=.75)
        elif k == 'shop': o.update(v=.75, h=1.9)
        else:
            o.update(v=0.0, h=it[3], arch=it[4])
            if len(it) > 5: o['point'] = 1
            passes.append((o['u'], w, it[3] - it[4] * .35))
        ops.append(o); todo.append((it, o)); occ.append((o['u'] - .12, o['u'] + w + .12, k))
    occ.sort()
    for a, c in zip(occ, occ[1:]): assert a[1] <= c[0] + .14, (nm, a, c)
    assert occ and occ[0][0] > -.15 and occ[-1][1] < fr.L + .15, (nm, fr.L, occ[0], occ[-1])
    U = up if up is not None else [(fr.L * (i + .5) / max(2, round(fr.L / 3.3)),) for i in range(max(2, round(fr.L / 3.3)))]; ups = []
    if H > lev + uph:
        for q in U: o = dict(u=q[0] - .52, w=1.05, v=lev, h=uph, arch=arch2); ops.append(o); ups.append((q, o))
    rows = [dict(u=q[0] - .5, w=1.0, v=q[2] if len(q) > 2 else 7.75, h=1.5) for q in up2]; ops += rows
    ops += list(extra)                                                      # bəzəyi ayrıca çəkilən açıqlıqlar (may28.py: nalşəkilli pəncərə)
    wall(b, fr, H, ops, mat=mat, plaster=plaster, dirt=dirt, seed=seed, top=top, holes=holes, soot=soot)
    fcol(fr, max(H, 6.0), passes); orn = ("hd", "had", "ad", "hd")[seed % 4] if orn is None else orn; rl = ("parapet", "tiles", "parapet")[seed % 3] if rl is None else rl
    for it, o in todo:
        k = it[0]
        if k == 'zw': surround(b, fr, o, rnd=r); dark_box(b, fr, o, dbox); zwin(fr, it[1], zone)
        elif k in ('w', 'wa'): surround(b, fr, o, rnd=r); dark_box(b, fr, o, dbox) if len(it) < 4 else None; kd = it[2] if len(it) > 2 else r.choice(("boards", "grille", "shutters")); shebeke(d, fr, o, r) if kd == "shebeke" else window(d, fr, o, rnd=r, kind=kd)
        elif k == 'd': surround(b, fr, o, rnd=r, sill=False); bina.step_stone(b, fr, o, r); plank_door(d, fr, o, r, mat=door) if (seed + int(it[1])) % 3 == 0 else bina.door(d, fr, o, r, mat=door)
        elif k == 'D': surround(b, fr, o, rnd=r, sill=False, w=.3); p = fr.at(it[1], 0, -.3); prop("large_castle_door", (p.x, p.y, .02), fr.rot, .97, tris=3500, col=False); dark_box(b, fr, o, .6)
        elif k == 'shop': surround(b, fr, o, rnd=r, w=.24); dark_box(b, fr, o, 1.5, mat="M_TownPlasterIn"); it[2](b, d, fr, o, r)
        else: surround(b, fr, o, rnd=r, sill=False, w=.3); bina.hood(d, fr, o, r, w=.3) if o.get('point') and nm != "Hamam" else None
    for q, o in ups:
        if top and top(q[0]) < lev + uph + .2: continue
        surround(b, fr, o, rnd=r); dark_box(b, fr, o); kd = q[1] if len(q) > 1 else r.choice(("shutters", "shutters", "frame", "frame", "boards", "grille", "hole"))
        shebeke(d, fr, o, r) if kd == "shebeke" else window(d, fr, o, rnd=r, kind=kd, lit=kd == "frame" and r.random() < lit * 3)
        if "h" in orn: bina.hood(d, fr, o, r)
        if "a" in orn and lev - .6 > max(belts, default=0) + .15: bina.apron(d, fr, o, r)
    for q, o in zip(up2, rows): surround(b, fr, o, rnd=r); dark_box(b, fr, o); window(d, fr, o, rnd=r, kind=q[1], lit=q[1] == "frame" and r.random() < lit * 2); bina.hood(d, fr, o, r) if "h" in orn and top is None else None
    z0 = max((z for z in belts if z < lev), default=0) + .2
    for u in pil: bina.pilaster(d, fr, u, z0, H - (.52 if cor and "d" in orn else .38), r)
    if plinth:
        a = 0.0
        for x, y, k in occ + [(fr.L, fr.L, 'end')]:
            if k in ('d', 'D', 'open', 'end') or k.startswith(("I_", "Bank", "Lion", "Torch", "Trap")):
                if x - a > .35: sweep(b, fr, 0, PLINTH, u0=a, u1=x, rnd=r)
                a = y
    for z in belts: sweep(b, fr, z, BELT, rnd=r, top=top)
    if cor: sweep(b, fr, H - .36, CORNICE, rnd=r, top=(lambda u: 99 if top(u) > H - .2 else 0) if top else None, miss=.05)
    if cor and "d" in orn: bina.dentils(d, fr, H - .49, rnd=r, top=top)
    if cor and rl: bina.roofline(b, d, fr, H, r, rl, rn, top, mat)
    ca, sa = fr.d.x, fr.d.y
    if quo[0]: p = fr.at(0, 0); quoins(b, p.x, p.y, H - .36, fr.rot, r)
    if quo[1]: p = fr.at(fr.L, 0); quoins(b, p.x, p.y, H - .36, fr.rot + math.pi / 2, r)
    if roof: b.poly([fr.at(-.1, H, .1), fr.at(fr.L + .1, H, .1), fr.at(fr.L + .1, H + .15, -roof), fr.at(-.1, H + .15, -roof)], "M_TownTar", (0, .4, 1, 0))
    b.build(); HT = dict(zw=2.2, w=2.8, wa=3.0, d=2.95, D=3.4, shop=3.5, open=3.7); fr.info = dict(occ=[(x, y, HT.get(k, 2.3)) for x, y, k in occ], ups=[(o['u'], o['u'] + o['w']) for o in [e[1] for e in ups] + rows])
    if cor if srv is None else srv: bina.reg(nm, fr, H, d, fr.info['occ'], fr.info['ups'], max((z for z in belts if z < lev), default=3.4), seed, yellow=yellow)
    elif d.f: d.build()
    a = 0.0
    for x, y, k in occ + [(fr.L, fr.L, 'end')]:
        if x - a > .7: pool(zone, fr, a + .1, x - .1)
        a = max(a, y)
    return fr


# ================================================================ dükan vitrinləri
def shop_carpets(b, d, f, o, r):
    c = o['u'] + o['w'] / 2
    for i, x in enumerate((-.85, 0, .85)): carpet(d, f, c + x, o['v'] + 1.8, .78, 1.35, (i + 1) % 4, -1.5, r)
    for i in range(3): p = f.at(c - .8 + .8 * i, o['v'] + .12, -.75); carpet_roll(d, p - f.n * .5, p + f.n * .4, .12, i)
    p = f.at(c, 2.3, -.9); lamp(p, 70)


def shop_bread(b, d, f, o, r):
    c = o['u'] + o['w'] / 2
    for z in (.35, .85): beam(b, f.at(o['u'], o['v'] + z, -1.2), f.at(o['u'] + o['w'], o['v'] + z, -1.2), .5, .04, "M_TownWood", (0, .4, 1, 0), r)
    for i in range(16): bread(d, Frame(f.at(0, 0, -1.25)[:2], f.at(1, 0, -1.25)[:2]), o['u'] + .18 + .155 * i, o['v'] + (.58 if i % 2 else 1.08), r)
    fruit(d, *f.at(c - .6, o['v'] + .02, -.35), .9, .35, f.rot, r, "M_TownBread", 9, .08); lamp(f.at(c, 2.35, -.8), 80)


def shop_copper(b, d, f, o, r):
    c = o['u'] + o['w'] / 2; g = Frame(f.at(0, 0, -1.55)[:2], f.at(1, 0, -1.55)[:2])
    for z in (.4, .95, 1.45): copper_shelf(d, g, c, o['v'] + z, o['w'] - .2, r)
    p = f.at(c - .7, o['v'], -.35); samovar(d, p.x, p.y, p.z, 1.0, f.rot - 1.4); p = f.at(c + .5, o['v'], -.4); samovar(d, p.x, p.y, p.z, .8, f.rot - 1.8); lamp(f.at(c, 2.3, -.8), 80)


def crate(b, x, y, rot, rnd, mat="M_TownNar", z=None, w=.62):
    """Meyvə yeşiyi: taxta qutu, içində nar."""
    z = gz(x, y) if z is None else z; c, s = math.cos(rot), math.sin(rot); D = .4; f = Frame((x - c * w / 2, y - s * w / 2), (x + c * w / 2, y + s * w / 2))
    for n in (-D / 2, D / 2):
        for k in range(3): beam(b, f.at(0, z + .05 + .095 * k, n), f.at(w, z + .05 + .095 * k, n), .015, .075, "M_TownWood", (0, .3, 1, 0), rnd)
    for u in (0, w):
        for k in range(3): beam(b, f.at(u, z + .05 + .095 * k, -D / 2), f.at(u, z + .05 + .095 * k, D / 2), .015, .075, "M_TownWood", (0, .3, 1, 0), rnd)
    b.poly([f.at(0, z + .2, D / 2), f.at(w, z + .2, D / 2), f.at(w, z + .2, -D / 2), f.at(0, z + .2, -D / 2)], mat, (0, .8, 1, .5)); fruit(b, x, y, z + .23, w - .1, D - .08, rot, rnd, mat, 14)


def stall(b, x, y, rot, rnd, k=0, wares="nar"):
    """Bazar piştaxtası: dörd dirək, bez dam, üstündə mal."""
    c, s = math.cos(rot), math.sin(rot); f = Frame((x - c * 1.2, y - s * 1.2), (x + c * 1.2, y + s * 1.2)); z = gz(x, y)
    for u in (.08, 2.32):
        for n, h in ((-.5, 2.35), (.5, 2.05)): beam(b, f.at(u, z, n), f.at(u, z + h, n), .07, .07, "M_TownWood", (0, .4, 1, 0), rnd)
    beam(b, f.at(0, z + .82, 0), f.at(2.4, z + .82, 0), 1.0, .05, "M_TownWood", (0, .3, 1, 0), rnd); beam(b, f.at(0, z + .45, .48), f.at(2.4, z + .45, .48), .03, .7, "M_TownWood", (0, .5, 1, 0), rnd)
    q = [f.at(-.15, z + 2.02, .75), f.at(2.55, z + 2.02, .75), f.at(2.55, z + 2.42, -.65), f.at(-.15, z + 2.42, -.65)]; b.poly(q, "M_TownCloth", (0, .4, 1, 0), uv=[(0, 0), (2.7, 0), (2.7, 1.5), (0, 1.5)]); b.poly([p - V((0, 0, .02)) for p in q][::-1], "M_TownCloth", (0, .6, 1, 0))
    if wares == "nar":
        for i, m in enumerate(("M_TownNar", "M_TownBread", "M_TownNar")): p = f.at(.45 + .75 * i, 0, .1); crate(b, p.x, p.y, rot, rnd, m, z + .85)
    elif wares == "copper":
        for i in range(5): p = f.at(.3 + .45 * i, 0, rnd.uniform(-.2, .25)); lathe(b, p.x, p.y, z + .85, rnd.choice(([(.06, 0), (.1, .04), (.11, .12), (.05, .2), (.03, .28), (.05, .32)], [(.06, 0), (.15, .06), (.16, .14)])), "M_TownCopper", 8)
        p = f.at(1.9, 0, -.2); samovar(b, p.x, p.y, z + .85, .9, rot - 1.5)
    else:
        for i in range(3): p = f.at(.5 + .7 * i, z + .97, 0); carpet_roll(b, p - f.n * .45, p + f.n * .4, .12, i + k)
        carpet(b, Frame(f.at(0, 0, .55)[:2], f.at(2.4, 0, .55)[:2]), .7, z + .82, .95, .8, k % 4, .0, rnd); carpet(b, Frame(f.at(0, 0, .55)[:2], f.at(2.4, 0, .55)[:2]), 1.75, z + .82, .95, .8, (k + 1) % 4, .0, rnd)
    cbox(f, 0, 2.4, -.2, z + 1.0, .5, 1.0, COLP)


def sandbags(b, pts, h, rnd):
    """Qum kisələri: iki nöqtə arasında sıralar."""
    for (p, q) in zip(pts, pts[1:]):
        p, q = V(p), V(q); L = (q - p).length; a = math.atan2(q.y - p.y, q.x - p.x); n = max(1, round(L / .52)); m = round(h / .17)
        for k in range(m):
            for i in range(n):
                t = (i + .5 + (.25 if k % 2 else -.05)) / n; c = p.lerp(q, min(t, .97)); block(b, (c.x, c.y, gz(c.x, c.y) + .09 + .165 * k), (.56, .3, .19), a + rnd.uniform(-.07, .07), "M_TownSack", .07, .015, rnd, (0, rnd.uniform(.2, .6), 1, 0))
        f = Frame(p[:2], q[:2]); cbox(f, 0, L, -.2, h, .17, .34, COLP)


def barricade(tag, fr, w, H, rnd, mats=("M_TownWood",)):
    """Pullu keçid: taxta, yeşik və məftil yığını (alınanda yox olur). Ayrı obyekt: Bar_<teq>."""
    b = Buf("Bar_" + tag); z = min(gz(*fr.at(0, 0)[:2]), gz(*fr.at(w, 0)[:2])); n = int(w / .55)
    for i in range(n + 1): u = w * i / n; beam(b, fr.at(clamp(u + rnd.uniform(-.1, .1), 0, w), z, rnd.uniform(-.1, .1)), fr.at(clamp(u + rnd.uniform(-.35, .35), 0, w), z + H * rnd.uniform(.75, 1.02), rnd.uniform(-.2, .05)), .11, rnd.uniform(.1, .2), "M_TownWood", (0, .5, 1, 0), rnd)
    for k in range(int(H / .36)): h = z + .25 + .36 * k; beam(b, fr.at(0, h + rnd.uniform(-.1, .1), .1), fr.at(w, h + rnd.uniform(-.12, .12), .12), .045, rnd.uniform(.16, .24), "M_TownWood", (0, .35, 1, 0), rnd)
    for s in (1, -1): beam(b, fr.at(.1 if s > 0 else w - .1, z + .2, .17), fr.at(w - .1 if s > 0 else .1, z + H * .85, .17), .045, .2, "M_TownWood", (0, .5, 1, 0), rnd)
    for i in range(max(2, int(w / 1.1))): x = w * (i + .5) / max(2, int(w / 1.1)); block(b, fr.at(x + rnd.uniform(-.1, .1), z + .3, -.42), (.85, .6, .62), fr.rot + rnd.uniform(-.2, .2), "M_TownWood", .02, .01, rnd, (0, .45, 1, 0))
    tube(b, [fr.at(w * i / 46, z + H * .98 + .16 * math.sin(i * 1.05), .16 * math.cos(i * 1.05)) for i in range(47)], .008, n=3); ob = b.build(); c = fr.at(w / 2, 0); ob.data.transform(__import__('mathutils').Matrix.Translation(-c)); ob.location = c; mark("ZoneBarricade_" + tag, c.x, c.y, gz(c.x, c.y), fr.n.x, fr.n.y)
    play.BARS.append((tag, c.x, c.y, w, H, fr.n.x, fr.n.y))


play.BARS = []


# ================================================================ yer
def in_rects(x, y, rs, m=0.0): return any(a - m <= x <= c + m and b - m <= y <= d + m for a, b, c, d in rs)


WALK = [(-13, -25, 13, -8), (-3.6, -9, 8, 41), (-26, 3, -9.4, 24), (-12, 6.6, -3, 10.2), (-15, 23, -8, 42), (-14, 40, 18, 72), (-9.6, 10.2, -2.9, 20.4), (2.5, -26, 12, -20), (-12, -26, -2, -20), (17, 42, 22, 71)]


def ground():
    st = 1.0; X = [-28 + st * i for i in range(52)]; Y = [-28 + st * i for i in range(102)]; bufs = {}
    def col(p):
        s = abs(p.x - cx(p.y)) if -8 < p.y < 40 and -3.2 < p.x < 8 else 3.0 * abs(fbm(p.x * .12, p.y * .12, 77)) + 1.2; d = .95 - .35 * sstep(1.6, 3.4, s) - 1.1 * max(0, fbm(p.x * .45, p.y * .45, 40) + .12); d -= 1.6 * sstep(2.6, .7, math.hypot(p.x - 3.4, p.y - 17.3)); a = .95 * sstep(3.6, 1.0, math.hypot(p.x - 3.4, p.y - 17.3)) + .6 * sstep(3.0, 1, math.hypot(p.x + 3, p.y - 15))
        for q, s2, _ in FIRES: a = max(a, .75 * sstep(1.7 * s2 + .6, .3, math.hypot(p.x - q.x, p.y - q.y)) if q.z < 1.5 else 0)
        if in_rects(p.x, p.y, [(-9.6, 10.2, -2.9, 20.4)]): d = .1
        return (clamp(1 - d), clamp(.3 + .45 * sstep(1.8, 3.2, s) + fbm(p.x * .7, p.y * .7, 41) * .6), 1, clamp(a))
    for x in X:
        for y in Y:
            if not in_rects(x + .5, y + .5, WALK, .9): continue
            k = (int((x + 28) // 14), int((y + 28) // 14)); b = bufs.setdefault(k, Buf("Ground_%d_%d" % k)); q = [V((a, c, gz(a, c))) for a, c in ((x, y), (x + 1, y), (x + 1, y + 1), (x, y + 1))]; b.poly(q, "M_TownGround", [col(p) for p in q])
    for b in bufs.values(): b.build(60)


# ================================================================ zona 1: Qoşa Qala meydanı
def plaza():
    r = random.Random(101); d = Buf("Dress_Z1")
    nl = facade("House_NL", Frame((-13, -8), (-3, -8)), 7.4, [('zw', .95), ('p', 2.45, 'I_Perk_01'), ('shop', 4.75, shop_carpets), ('p', 7.2, 'I_Wall_qala14'), ('d', 8.95)], 1, "M_TownWall", .45, seed=201, quo=(0, 1), up=[(1.4, "shutters"), (8.6, "frame")], rl="tiles", yellow=False)
    shop_sign(d, nl, "XALÇA", 4.75, 3.05, 2.6, .42, rnd=r); street_carp = [(3.6, 6.3, 1.25, 1.9, 0), (5.15, 6.2, 1.2, 1.9, 1), (6.6, 6.35, 1.2, 1.95, 3)]
    beam(d, nl.at(2.7, 6.45, .1), nl.at(7.4, 6.45, .1), .05, .05, "M_TownWood")
    for u, v, w, h, k in street_carp: carpet(d, nl, u, v, w, h, k, .1, r)
    carpet_roll(d, nl.at(3.55, .14, .35), nl.at(3.6, 1.6, .16), .13, 2); plate(d, nl, "QOŞA QALA MEYDANI", 1.0, 3.0)
    nr = facade("House_NR", Frame((3, -8), (13, -8)), 10.2, [('p', 1.2, 'I_Wall_olimp'), ('w', 2.75, 'boards'), ('zw', 4.6), ('p', 6.3, 'I_Perk_02'), ('d', 7.9), ('w', 9.3, 'grille')], 1, "M_TownWallB", .68, seed=202, quo=(1, 0), belts=(3.5, 7.0), lev=4.5, up=[(1.7, "shutters"), (4.2, "frame")], up2=[(1.7, "frame"), (4.4, "boards"), (7.4, "shutters")], orn="had", yellow=False)
    sushebend(Bz := Buf("Sush_NR"), nr, 5.7, 3.7, 3.6, 2.5, 1.2, r); Bz.build(); plate(d, nr, "KİÇİK QALA KÜÇƏSİ", 1.1, 3.05)
    e = facade("House_E", Frame((13, -8), (13, -25)), 7.8, [('p', 1.35, 'I_Box_0'), ('zw', 3.4), ('p', 5.0, 'I_Perk_00'), ('d', 6.6), ('shop', 9.0, shop_bread), ('p', 11.6, 'I_Bench_1'), ('zw', 13.6), ('p', 15.4, 'I_Seal_0')], 1, "M_TownWallC", .5, seed=203, up=[(2, "shutters"), (5.4, "frame"), (12.6, "shutters"), (15.6, "boards")], pil=(3.7, 9.0, 14.1), yellow=False)
    shop_sign(d, e, "ÇÖRƏK", 9.0, 3.0, 2.5, .42, rnd=r); tandir(d, 11.6, -14.6); cpost(11.6, -14.6, .62, 1.0, buf=COLP); lamp((11.6, -14.6, 1.3), 40); FIRES.append((V((11.6, -14.6, .62)), .35, True)); awning(d, e, 7.3, 3.55, 3.5, 1.3, r) if False else None
    w = facade("House_W", Frame((-13, -25), (-13, -8)), 8.6, [('p', 1.2, 'I_Chest_0'), ('zw', 3.0), ('p', 4.75, 'I_Reward'), ('D', 7.0), ('p', 9.0, 'I_Fizz_0'), ('zw', 10.8), ('p', 12.55, 'LionHead_0'), ('p', 13.7, 'Torch_0'), ('w', 15.2, 'shebeke')], 1, "M_TownWallB", .55, seed=204, up=[(1.6, "boards"), (4.2, "shutters"), (9.8, "frame"), (12.6, "shebeke"), (15.4, "shutters")], soot=[(9.8, 6.1, 1.1)], pil=(2.9, 11.2, 14.0), yellow=True)
    balcony(Bb := Buf("Balc_W"), w, 5.4, 4.0, 3.2, 1.1, r); o = dict(u=6.4, w=1.2, v=4.0, h=2.3); window(Bb, w, dict(u=6.45, w=1.1, v=4.05, h=2.2), rnd=r, inset=-.05, broken=.2, lit=True); Bb.build()
    # Qoşa Qala: iki yanaşı sivri tağ, dişli divar, yarımdairə bürclər; darvazalar bağlıdır
    f = Frame((13.5, -25), (-13.5, -25)); H = 8.8; b = Buf("QoshaQala"); A = [dict(u=u, w=3.3, v=0.0, h=4.8, arch=2.0, point=1) for u in (8.4, 15.3)]
    wall(b, f, H, A, t=1.8, plaster=-.3, dirt=.5, seed=205, step=.9, bulge=.06); fcol(f, 9)
    for o in A:
        surround(b, f, o, rnd=r, w=.42, sill=False); plank_door(b, f, dict(u=o['u'], w=o['w'], v=0, h=4.8), r, .9, "M_TownWood"); dark_box(b, f, dict(u=o['u'], w=o['w'], v=0, h=4.8), .4, 1.3)
        for k in range(4): beam(b, f.at(o['u'] - .1, .7 + .75 * k, -.7), f.at(o['u'] + 3.4, .7 + .75 * k + r.uniform(-.25, .25), -.66), .07, .24, "M_TownWood", (0, .4, 1, 0), r)
    for i in range(19): block(b, f.at(.7 + 1.4 * i, H + .5, -.5), (.85, .75, 1.05), 0, "M_TownTrim", .05, .03, r, (0, .45, 1, 0)) if r.random() > .1 else None
    for u in (5.4, 13.5, 21.6):
        c = f.at(u, 0, -.3); n = 12; P = [(c.x + 1.7 * math.cos(math.pi * i / n), c.y + 1.7 * math.sin(math.pi * i / n)) for i in range(n + 1)][::-1]
        if u == 13.5: continue
        for i, (a, q) in enumerate(zip(P, P[1:])): wall(b, Frame(q, a), H + 1.3, t=.3, back=None, plaster=-.3, dirt=.5, seed=206, uvs=(i * .45, 0))
        for a in P[1::2]: block(b, (a[0], a[1] - .1, H + 1.75), (.6, .6, .9), 0, "M_TownTrim", .05, .03, r, (0, .45, 1, 0))
        cpost(c.x, c.y, 1.7, 9)
    b.build(); d2 = Buf("Det_QoshaQala"); [bina.hood(d2, f, o, r, w=.42) for o in A]; bina.modillions(d2, f, H - .12, 1.0, .3, .55, .24, r); sweep(d2, f, H - .14, BELT, rnd=r, step=2.2); [bina.star(d2, f, u, 6.3, .55, r) for u in (10.05, 16.95)]; d2.build(); lh = f.at(13.5, 5.9, .02); prop("lion_head", (lh.x, lh.y, 5.6), f.rot, 1.6, tris=2500, col=False)
    pool(1, f, .5, 3.4); pool(1, f, 12.0, 15.0); pool(1, f, 23.6, 26.6); text("KARANTİN ZONASI", f.at(10.05, 2.35, -.6), f.rot, .3, "M_TownText", 0, 1); text("GİRİŞ QADAĞANDIR", f.at(16.95, 2.35, -.6), f.rot, .3, "M_TownText", 0, 1)
    # quru fəvvarə (dairə vurmaq üçün mərkəz)
    x, y = 3.9, -17.0; lathe(d, x, y, 0, [(2.25, -.1), (2.25, .5), (2.35, .54), (2.35, .66), (1.9, .66), (1.9, .2), (.5, .16), (.42, .9), (.95, 1.05), (1.0, 1.2), (.3, 1.12), (.2, 1.75), (.5, 1.85), (.5, 1.93), (.05, 1.95)], "M_TownTrim", 16, (0, .5, 1, 0)); cpost(x, y, 2.35, .66, n=16, buf=COLP); cpost(x, y, 1.0, 1.9, buf=COLP)
    scatter(d, [(x + r.uniform(-1.4, 1.4), y + r.uniform(-1.4, 1.4)) for _ in range(14)], r, lambda a, c: .2, .08, .24)
    sandbags(d, [(3.4, -22.0), (5.8, -23.0)], .85, r); sandbags(d, [(-3.4, -22.4), (-6.4, -21.4)], .85, r); stall(d, -7.2, -10.6, 0.0, r, 1, "carpet"); stall(d, 7.9, -20.9, math.pi * .93, r, 0, "nar")
    for (a, c, q) in ((9.6, -9.5, .3), (10.4, -9.6, -.2)): crate(d, a, c, q, r)
    for y0, s in ((-12, 1), (-19.5, -1)):
        for sx in (-1, 1): scatter(d, [(sx * r.uniform(3, 12), y0 + r.uniform(-4, 4)) for _ in range(22)], r, gz, .03, .12)
    cable(d, (-13, -13, 7.2), (13, -11, 6.9), 1.2, .013); cable(d, (-13, -13.2, 7.3), (3, -8, 8.4), .8, .013); cable(d, (13, -19, 7), (-13, -21, 7.6), 1.4, .013); d.build()
    prop("concrete_road_barrier", (-1.2, -10.7), .15, tris=1800); prop("covered_car", (-8.6, -21.9), 1.25, tris=5000); prop("Barrel_01", (11.9, -10.0), .5); prop("barrel_03", (11.9, -23.2), .2); prop("barrel_03", (12.2, -22.4), 1.7); prop("old_military_crate", (4.2, -23.6), .5, tris=1500); prop("old_tyre", (12.3, -16.4, gz(12.3, -16.4) + .3), 1.57, tilt=(-1.3, 0)); prop("wooden_crate_01", (12.2, -18.0), .2, 1.2, tris=1200); prop("potted_plant_01", (-11.9, -14.6), 0, 1.3, tris=1500); prop("small_lpg_tank", (12.4, -12.6), 0, 1, tris=1200)
    lampw(w, 8.2, 3.2); lampw(e, 10.4, 3.4); barrel_fire(-10.8, -11.4); barrel_fire(9.7, -23.2); hang_lamp((-13, -16, 6.6), (0, -25, 7.6), .45, .6, 120); hang_lamp((13, -15.5, 6.8), (0, -25, 7.7), .42, .6, 120)
    fire((-2.6, -24.2, .1), .9)


def lampw(f, u, z, flick=False):
    """Divar fənəri."""
    l = f.at(u, z, .35); prop("street_lamp_02", tuple(l), f.rot, 1.0, tris=2500, col=False); p = f.at(u, z + 1.05, .62); (FLICK if flick else LAMPS).append((p, 100))


def barrel_fire(x, y):
    prop("barrel_03", (x, y), x * 3.1); mark("FireBarrel", x, y, gz(x, y) + .85)


# ================================================================ zona 4: hamam həyəti, dalan
def court():
    r = random.Random(102); d = Buf("Dress_Z4")
    w = facade("Hamam", Frame((-26, 3), (-26, 24)), 6.4, [('zw', 1.4), ('p', 3.1, 'I_Perk_10'), ('p', 4.8, 'I_Chest_2'), ('w', 6.6, 'shebeke', 1), ('open', 10.5, 1.9, 2.9, 1.1, 1), ('w', 14.2, 'shebeke', 1), ('p', 16.0, 'I_Box_3'), ('zw', 18.2), ('p', 19.7, 'Torch_3')], 4, "M_TownWallB", .4, seed=301, up=[], belts=(3.9,), lev=9, rl="parapet", rn=0, orn="d", yellow=False)
    nb = Buf("Det_Hamam_N"); [bina.niche(nb, w, u, 4.42, .95, 1.35, r, .45) for u in (1.6, 4.0, 6.4, 14.6, 17.0, 19.4)]; nb.build()
    hg, _ = bastag(b := Buf("Hamam_Portal"), w, 10.5, 4.4, 5.9, r, .4, 1.9, 2.9); shop_sign(b, hg, "HAMAM", 2.2, 3.55, 2.5, .46, board="M_TownPlate", rnd=r); b.build()
    cbox(w, 8.3, 9.5, -.3, 6, .4, .5); cbox(w, 11.5, 12.7, -.3, 6, .4, .5)
    # hamamın içi: səkkiz sütunlu yox, kiçik kvadrat zal, ortada hovuz, günbəz
    X0, X1, Y0, Y1 = -34.5, -26.5, 9.0, 18.0; b = Buf("Hamam_In"); I = "M_TownPlasterIn"
    b.poly([(X0, Y0, .02), (X1, Y0, .02), (X1, Y1, .02), (X0, Y1, .02)], "M_TownTile", (0, .4, 1, 0)); b.poly([(X0, Y1, 5.2), (X1, Y1, 5.2), (X1, Y0, 5.2), (X0, Y0, 5.2)], I, (1, .5, 1, 0)); cbox(Frame((X0, Y0), (X1, Y0)), 0, X1 - X0, -.4, .02, 0, Y1 - Y0)
    F = [Frame((X0, Y0), (X0, Y1)), Frame((X0, Y1), (X1, Y1)), Frame((X1, Y0), (X0, Y0))]
    for i, f in enumerate(F):
        wall(b, f, 5.2, mat=I, back=None, plaster=.8, seed=310 + i, t=.05); fcol(f, 5.2); b.poly([f.at(0, 0, .02), f.at(f.L, 0, .02), f.at(f.L, 1.5, .02), f.at(0, 1.5, .02)], "M_TownTile", (0, .3, 1, 0)); beam(b, f.at(0, 1.53, .04), f.at(f.L, 1.53, .04), .08, .08, "M_TownTrim", (0, .3, 1, 0), r)
    b.poly([V((X1 - .02, Y1, 0)), V((X1 - .02, Y0, 0)), V((X1 - .02, Y0, 1)), V((X1 - .02, Y1, 1))], "M_TownTile", (0, .3, 1, 0)) if False else None
    put('I_Ritual_B', F[0], 4.5, y=.02); put('I_Perk_09', F[1], 2.0, y=.02); put('I_Wall_galva', F[2], 5.6, y=.02); lathe(b, -30.2, 13.5, .02, [(1.5, 0), (1.5, .45), (1.58, .5), (1.58, .58), (1.25, .58), (1.25, .15), (.01, .15)], "M_TownTrim", 8, (0, .3, 1, 0)); cpost(-30.2, 13.5, 1.58, .58, n=8, buf=COLP)
    for f, u in ((F[1], 5.0), (F[2], 2.0)): shebeke(b, f, dict(u=u, w=1.0, v=2.4, h=1.4), r, True, -.05)
    b.build(); lamp((-30.2, 13.5, 4.2), 150); lamp((-28.2, 16.8, 2.4), 50); prop("caged_hanging_light", (-30.2, 13.5, 4.35), 0, 1.4, tris=1200, col=False)
    pool(4, F[2], 1.0, 4.5)
    b = Buf("Hamam_Domes"); dome(b, -30.5, 13.5, 6.4, 4.0); dome(b, -29.3, 6.2, 6.3, 2.2, drum=.4); dome(b, -29.3, 20.8, 6.3, 2.2, drum=.4); b.poly([(-38, 3, 6.42), (-26, 3, 6.42), (-26, 24, 6.42), (-38, 24, 6.42)], "M_TownTar", (0, .4, 1, 0)); b.build()
    s = facade("House_S4", Frame((-12, 3), (-26, 3)), 7.2, [('p', 1.3, 'I_Bench_3'), ('zw', 3.2), ('d', 5.2), ('p', 7.0, 'I_Fizz_1'), ('w', 8.7, 'boards'), ('p', 10.3, 'LionHead_2'), ('w', 11.9, 'grille')], 4, "M_TownWallC", .5, seed=302)
    e = Frame((-12, 6.6), (-12, 3)); wall(b := Buf("House_L1_W"), e, 7.4, [dict(u=1.2, w=1.05, v=4.3, h=1.6)], plaster=.3, seed=303); surround(b, e, dict(u=1.2, w=1.05, v=4.3, h=1.6), rnd=r); dark_box(b, e, dict(u=1.2, w=1.05, v=4.3, h=1.6)); quoins(b, -12, 6.6, 7.0, -math.pi / 2 - math.pi / 2, r) if False else None; b.build(); fcol(e, 7.4); pool(4, e, .6, 2.9)
    n = facade("Karvansara_N", Frame((-26, 24), (-15, 24)), 6.8, [('p', 1.1, 'I_Perk_07'), ('zw', 2.9), ('D', 5.6), ('w', 8.0, 'shebeke'), ('p', 9.7, 'I_Wall_semtex')], 4, "M_TownWall", .15, seed=304, quo=(0, 1))
    shop_sign(d, n, "KARVANSARA", 5.6, 3.9, 3.4, .4, rnd=r)
    lw = facade("Lane_W", Frame((-15, 24), (-15, 41)), 7.6, [('w', 1.6, 'grille'), ('p', 3.4, 'I_Bench_4'), ('zw', 5.5), ('d', 7.6), ('w', 9.8, 'shutters'), ('zw', 12.2), ('w', 14.8, 'boards')], 4, "M_TownWallB", .6, seed=305, up=[(1.6, "shutters"), (4.9, "frame"), (14.0, "shutters")], rl="tiles", yellow=False)
    sushebend(b := Buf("Sush_LW"), lw, 8.2, 3.7, 3.6, 2.5, 1.2, r); b.build()
    le = facade("Lane_E", Frame((-8, 40.5), (-8, 20.4)), 7.8, [('w', 1.8, 'boards'), ('d', 4.2), ('w', 6.6, 'grille'), ('w', 9.4, 'shutters'), ('d', 12.4), ('w', 15.2, 'boards'), ('w', 18.2, 'grille')], 4, "M_TownWallC", .4, seed=306, pil=(6.7, 13.4), yellow=True)
    j = Frame((-8, 20.4), (-9.6, 20.4)); wall(b := Buf("Lane_J"), j, 7.8, plaster=.3, seed=307); b.build(); fcol(j, 7.8)
    for (u, v, h, k) in ((3.0, 5.2, 1.7, 2), (5.2, 5.25, 1.8, 0), (10.9, 5.2, 1.7, 1)): carpet(d, le, u, v, 1.15, h, k, .12, r)
    rope = [(-15, 28.4, 5.4), (-8, 29.0, 5.3)]; cable(d, *rope, .25, .01)
    for i, k in ((1, 3), (2, 1), (3, 0)): p = V(rope[0]).lerp(V(rope[1]), i / 4); f = Frame((p.x - .6, p.y), (p.x + .6, p.y + .1)); carpet(d, f, .6, 5.12, 1.05, 1.55, k, 0, r)
    stall(d, -18.8, 21.6, math.pi, r, 0, "copper"); rubble(d, -11.6, 21.6, 1.6, 1.3, .6, r, gz, 26, 14, peak=(.4, .2)); rubble(d, -24.6, 4.6, 1.3, 1.2, .7, r, gz, 20, 15, peak=(-.4, -.3))
    # quyu
    lathe(d, -17.0, 13.4, 0, [(1.0, -.1), (1.0, .75), (1.08, .8), (1.08, .92), (.78, .92), (.78, -.2)], "M_TownTrim", 12, (0, .5, 1, 0)); cpost(-17, 13.4, 1.08, 1.0, n=12, buf=COLP)
    for s1 in (-1, 1): beam(d, (-17 + s1 * .95, 13.4, .3), (-17 + s1 * .95, 13.4, 2.4), .12, .12, "M_TownWood", (0, .4, 1, 0), r)
    beam(d, (-18.1, 13.4, 2.4), (-15.9, 13.4, 2.4), .14, .14, "M_TownWood", (0, .4, 1, 0), r); tube(d, [(-17, 13.4, 2.4), (-17, 13.4, .5)], .02)
    scatter(d, [(r.uniform(-25, -10.5), r.uniform(4, 23)) for _ in range(70)] + [(r.uniform(-14.5, -8.5), r.uniform(24, 40)) for _ in range(40)], r, gz, .03, .13); d.build()
    prop("wooden_ladder", (-14.6, 31.0, .05), math.pi / 2, 1.0, tris=900, tilt=(0, .0), col=False) if False else None; prop("metal_trash_can", (-8.9, 33.6), .3, keep="metal_trash_can", tris=1600); prop("trashbag", (-9.0, 34.5), 1.0); prop("wooden_crate_01", (-14.2, 37.6), .3, 1.2, tris=1200); prop("wooden_crate_01", (-14.3, 38.8), 1.2, 1.1, tris=1200); prop("ceramic_pot", (-25.2, 11.0), 0, 1.4, tris=900); prop("planter_pot_clay", (-25.2, 16.2), 0, 1.6, tris=700); prop("rusted_wheel_rim_01", (-13.4, 4.2, .25), .4, tris=700, tilt=(1.2, 0)); prop("metal_jerrycan", (-20.6, 22.9), .5, tris=900); prop("old_military_crate", (-22.6, 22.6), .1, tris=1500)
    mark("Generator_2", -20.6, 17.2, gz(-20.6, 17.2), 1, 0); lampw(w, 7.6, 3.2); lampw(n, 7.0, 3.2); lampw(le, 8.0, 3.2, True); barrel_fire(-23.4, 9.2); hang_lamp((-15, 35.2, 5.6), (-8, 34.6, 5.5)); hang_lamp((-26, 12, 6.2), (-9.6, 15, 6.6), .55, .7, 130); fire((-24.8, 4.6, .4), .9); plate(d2 := Buf("Plate4"), lw, "HAMAM DALANI", .9, 3.0); d2.build()


# ================================================================ zona 3: Qız Qalası meydanı
TX, TY = 0.5, 74.0


def square():
    r = random.Random(103); d = Buf("Dress_Z3")
    # qala divarı: iki qapı - küçəyə (böyük) və dalana (kiçik). Hər iki üzü görünür.
    f = Frame((-15.5, 40.5), (18.5, 40.5)); H = 8.4; O = [dict(u=18.1, w=3.4, v=0.0, h=5.0, arch=2.0, point=1), dict(u=2.4, w=2.6, v=0.0, h=3.8, arch=1.5, point=1)]; b = Buf("FortGate")
    wall(b, f, H, O, t=1.6, back="M_TownWall", plaster=-.3, dirt=.5, seed=71, step=.9, bulge=.06); fcol(f, 9, [(18.1, 3.4, 4.2), (2.4, 2.6, 3.2)], 1.6)
    g = Frame((18.5, 42.1), (-15.5, 42.1))
    for o in O: surround(b, f, o, rnd=r, w=.4, sill=False); surround(b, g, dict(o, u=34 - o['u'] - o['w']), rnd=r, w=.4, sill=False)
    for i in range(24): block(b, f.at(.7 + 1.4 * i, H + .5, -.4), (.85, .7, 1.05), 0, "M_TownTrim", .05, .03, r, (0, .45, 1, 0)) if r.random() > .14 else None
    for s in (15.4, 24.2):
        for side in (-1, 1):
            c = f.at(s, 0, .2 if side < 0 else -1.8); n = 12; rr = 1.9; a0 = math.pi if side < 0 else 0; P = [(c.x + rr * math.cos(a0 + math.pi * i / n), c.y + rr * math.sin(a0 + math.pi * i / n)) for i in range(n + 1)]
            for i, (a, q) in enumerate(zip(P, P[1:])): wall(b, Frame(a, q), H + 1.2, t=.3, back=None, plaster=-.3, dirt=.5, seed=72, uvs=(i * .45, 0), step=.9)
            cpost(c.x, c.y, rr, 9)
        for k in range(10): a = 2 * math.pi * k / 10; c = f.at(s, 0, -.8); block(b, (c.x + 1.75 * math.cos(a), c.y + 2.4 * math.sin(a), H + 1.65), (.6, .6, .9), a, "M_TownTrim", .05, .03, r, (0, .45, 1, 0))
    b.build(); d2 = Buf("Det_FortGate"); [bina.hood(d2, q, dict(o, u=o['u'] if q is f else 34 - o['u'] - o['w']), r, w=.4) for q in (f, g) for o in O]; [bina.modillions(d2, q, H - .12, 1.0, .3, .55, .24, r) or sweep(d2, q, H - .14, BELT, rnd=r, step=2.2) for q in (f, g)]; d2.build(); lampw(g, 8.6, 3.0); lampw(g, 21.0, 3.0); sc = Buf("Scaffold")
    for u, v, k in ((4.6, 5.6, 1), (17.6, 5.7, 3), (26.2, 5.6, 0)): carpet(sc, g, u, v, 1.9, 3.0, k, .12, r)
    for i in range(4):                                                      # təmir iskelesi (qala divarı)
        x = 19.4 + 1.7 * i
        for n in (.35, 1.5): tube(sc, [g.at(x, 0, n), g.at(x, 5.4, n)], .03, n=6)
        for z in (2.3, 4.4): tube(sc, [g.at(x, z, .2), g.at(x, z, 1.65)], .025, n=5)
    for z in (2.3, 4.4):
        for n in (.35, 1.5): tube(sc, [g.at(19.2, z - .03, n), g.at(24.7, z - .03, n)], .025, n=5)
        for q in range(4): beam(sc, g.at(19.3, z + .03, .45 + .3 * q), g.at(24.6 - r.uniform(0, .9), z + .03, .45 + .3 * q), .27, .045, "M_TownWood", (0, .5, 1, 0), r)
    tube(sc, [g.at(19.4, .1, 1.5), g.at(21.1, 2.3, 1.5)], .02, n=5); tube(sc, [g.at(22.8, 2.3, 1.5), g.at(24.5, 4.4, 1.5)], .02, n=5); sc.build(); [cpost(*g.at(19.4 + 1.7 * i, 0, 1.5)[:2], .06, 2.2, n=5) for i in range(4)]
    pool(3, g, 1.0, 5.5); pool(3, g, 22.5, 26.5)
    b = Buf("MaidenTower"); maiden_tower(b, TX, TY)
    pf = Frame((TX - 2.2, TY - 8.35), (TX + 2.2, TY - 8.35)); gg, oo = bastag(b, pf, 2.2, 3.4, 4.6, r, .75, 1.9, 3.1); dark_box(b, gg, oo, .06, .42); b.build(); cpost(TX, TY, 8.3, 14, n=28); cbox(pf, .5, 3.9, -.3, 5, .75, .9); cbox(Frame((TX + 7, TY - 2.3), (TX + 14.6, TY - 2.3)), 0, 7.6, -.3, 12, 0, 4.6)
    putxy('I_Pap', TX, TY - 9.13, 0, -1); plate(d, Frame((TX - 2.2, TY - 8.02), (TX + 2.2, TY - 8.02)), "QIZ QALASI", 2.2, 4.95) if False else None
    w = facade("Antik_W", Frame((-14, 42.1), (-14, 70.5)), 8.0, [('p', 1.6, 'I_Perk_08'), ('zw', 3.4), ('p', 5.0, 'I_Seal_2'), ('d', 6.8), ('shop', 9.6, shop_copper), ('p', 12.2, 'I_Box_2'), ('zw', 14.3), ('wa', 16.4, 'shebeke'), ('p', 18.0, 'Torch_2'), ('D', 20.2), ('p', 22.3, 'I_Perk_11'), ('zw', 24.2), ('w', 26.4, 'boards')], 3, "M_TownWallB", .55, seed=401, lit=.2, up=[(1.6, "shutters"), (6.2, "frame"), (9.4, "frame"), (11.6, "shutters"), (20.2, "frame"), (23.4, "shutters"), (26.6, "boards")], pil=(3.3, 8.2, 18.6, 21.8, 25.0), yellow=False)
    shop_sign(d, w, "ANTİK", 9.6, 3.05, 2.4, .42, rnd=r); sushebend(b := Buf("Sush_AW"), w, 13.2, 3.75, 4.6, 2.6, 1.3, r, lit=True, broken=.2); b.build(); balcony(b := Buf("Balc_AW"), w, 4.6, 3.95, 3.2, 1.05, r); b.build()
    # karvansara: açıq sivri tağlar, arxasında eyvan
    L = 28.4; e = Frame((18, 70.5), (18, 42.1)); AR = [('open', 2.3 + 3.4 * i, 2.3, 3.5, 1.5, 1) for i in range(8)]; e = facade("Karvansara_E", e, 7.4, AR, 3, "M_TownWall", .1, seed=402, up=[(2.3 + 3.4 * i, "shebeke" if i % 3 == 1 else "shutters" if i % 2 else "hole") for i in range(8)], belts=(4.0,), lev=4.9, uph=1.6, plinth=False, pil=[.45] + [4.0 + 3.4 * i for i in range(7)] + [27.9], yellow=False, rl="parapet"); POOL[3][:] = [q for q in POOL[3] if q[0] < 17.5 or q[0] > 18.5]
    bk = facade("Karvansara_In", Frame((21.4, 70.5), (21.4, 42.1)), 4.3, [('p', 2.2, 'I_Fizz_2'), ('zw', 5.4), ('d', 8.4), ('p', 10.8, 'I_Chest_3'), ('zw', 14.0), ('w', 16.6, 'shebeke'), ('zw', 19.6), ('d', 22.6), ('w', 25.4, 'boards')], 3, "M_TownPlasterIn", .8, seed=403, belts=(), cor=False, lev=9)
    b = Buf("Karvansara_Roof"); b.poly([(18, 42.1, 4.3), (21.4, 42.1, 4.3), (21.4, 70.5, 4.3), (18, 70.5, 4.3)][::-1], "M_TownPlasterIn", (.8, .5, 1, 0)); b.poly([(17.9, 42.1, 7.4), (30, 42.1, 7.5), (30, 70.5, 7.5), (17.9, 70.5, 7.4)], "M_TownTar", (0, .4, 1, 0))
    for y, s in ((42.1, 1), (70.5, -1)): h = Frame((21.4, y), (18, y)) if s > 0 else Frame((18, y), (21.4, y)); wall(b, h, 4.3, mat="M_TownPlasterIn", back=None, plaster=.7, seed=404, t=.1); fcol(h, 4.3)
    b.build()
    for (a, c, k) in ((-14, -6.4, 1), (6.6, 18, 2)): h = Frame((a, 70.4), (c, 70.4)); wall(b := Buf("SeaWall%d" % k), h, 4.2, plaster=.0, seed=405 + k, top=lambda u: 3.6 + .5 * math.sin(u * .9)); sweep(b, h, 0, PLINTH, rnd=r); b.build(); fcol(h, 8); pool(3, h, .6, 2.4)
    # meydan əşyaları
    stall(d, -8.6, 52.2, .15, r, 2, "carpet"); stall(d, 12.6, 47.2, math.pi + .1, r, 0, "copper"); stall(d, 12.4, 62.6, -.2, r, 0, "nar"); carpet_floor(d, -8.8, 50.4, .02, 1.3, 2.0, .3, 1); sandbags(d, [(8.6, 53.2), (10.4, 55.0), (10.2, 57.2)], .85, r); sandbags(d, [(-6.0, 59.6), (-8.4, 60.8)], .85, r)
    rubble(d, -11.8, 66.8, 2.0, 2.2, 1.1, r, gz, 44, 21, peak=(-.4, .2)); scatter(d, [(r.uniform(-13, 17), r.uniform(43, 65)) for _ in range(110)], r, gz, .03, .14)
    cable(d, (-14, 47, 7.4), (18, 50, 6.8), 1.5, .013); cable(d, (-14, 60, 7.2), (18, 58, 6.9), 1.6, .013)
    text("KARANTİN", (4.3, 44.0, .55), 0, .3, "M_TownText") if False else None; d.build()
    prop("covered_car", (5.6, 60.4), 2.2, tris=5000) ; prop("concrete_road_barrier", (1.2, 46.8), .5, tris=1800); prop("concrete_road_barrier", (7.4, 47.4), -.5, tris=1800); prop("wooden_barrels_01", (-12.9, 55.6), .3, 1, keep="barrel01", tris=1800); prop("wooden_barrels_01", (17.1, 58.9), .3, 1, keep="barrel01", tris=1800); prop("old_military_crate", (9.4, 58.6), .9, tris=1500); prop("potted_plant_01", (-13.0, 48.0), 0, 1.4, tris=1500); prop("painted_wooden_bench", (-12.9, 61.0), math.pi / 2); prop("barrel_03", (17.1, 46.6), 0); prop("old_tyre", (-5.0, 45.6, gz(-5, 45.6) + .08), 0, tilt=(math.pi / 2, 0))
    lampw(w, 8.0, 3.2); lampw(w, 17.2, 2.9) if False else None; lampw(e, 7.4, 3.0) if False else None; barrel_fire(-3.6, 55.2); barrel_fire(14.4, 53.4); hang_lamp((-14, 53, 6.6), (18, 52, 6.4), .3, .8, 150); hang_lamp((-14, 53.2, 6.62), (18, 52.2, 6.42), .68, .8, 150); fire((-11.6, 66.6, .6), 1.4); fire((13.4, 68.4, .1), 1.2); lamp((TX, TY - 10.2, 3.6), 90)
    for i in (1, 4, 6): lamp((19.8, 70.5 - 2.3 - 3.4 * i, 3.6), 80)


# ================================================================ qapılar, markerlər
def gameplay():
    r = random.Random(104); f = Frame((-3.0, -8.6), (3.0, -8.6)); barricade("1to2", f, 6.0, 2.0, r); barricade("2to3", Frame((2.6, 41.2), (6.0, 41.2)), 3.4, 2.1, r); barricade("Z24A", Frame((-9.9, 14.2), (-9.9, 12.6)), 1.6, 2.0, r); barricade("Z24B", Frame((-3.9, 7.15), (-3.9, 9.65)), 2.5, 2.0, r); barricade("Z43", Frame((-13.1, 41.2), (-10.5, 41.2)), 2.6, 2.0, r)
    ZONES.extend([(1, -40, -60, 40, -7.95), (4, -60, 3, -9.9, 41.2), (4, -12.2, 6.4, -3.9, 10.25), (4, -60, 20.4, -7.9, 41.2), (3, -60, 41.2, 60, 120), (2, -9.9, -8.6, 40, 41.2)])
    for i, (x, y) in enumerate(((-1.6, -21.8), (.0, -22.4), (1.6, -21.8), (0, -20.8))): mark("PlayerSpawn_%d" % (i + 1), x, y, gz(x, y) + .1, 0, 1)
    RT = [(0, -21.5), (-.4, -17.0), (0, -12.6), (0, -8.6), (0, -3), (0, 3), (0, 9), (.4, 13), (cx(17) - 1.6, 17), (cx(20) - .6, 20.6), (5.6, 23.6), (4.4, 28), (4.2, 33), (4.3, 38), (4.3, 41.2), (4.3, 45), (3.4, 50), (2.0, 55), (1.0, 60), (.6, 63.6)]
    for i, (x, y) in enumerate(RT): mark("Route_%03d" % i, x, y, gz(x, y) + .1)
    L0 = [(0, 15.0, 2), (-3.4, 15.4, 2), (-7.2, 14.0, 2), (-9.9, 13.4, 4), (-13.6, 14.2, 4), (-14.0, 20.5, 4), (-11.6, 25.5, 4), (-11.6, 33, 4), (-11.8, 41.2, 3), (-10.6, 47, 3), (-3, 51, 3), (3.0, 52, 3)]; L1 = [(-14.6, 10.2, 4), (-10, 8.5, 4), (-3.9, 8.4, 2), (0, 8.4, 2)]
    for k, l in enumerate((L0, L1)):
        for i, (x, y, z) in enumerate(l): mark("Loop_%d_%03d_Z%d" % (k, i, z), x, y, gz(x, y) + .1)
    mark("Generator_1", -4.6, 11.4, gz(-4.6, 11.4), 1, 0); mark("ExtractionZone", 3.2, 54.6, gz(3.2, 54.6)); mark("HelicopterLanding", 3.2, 55.6, 0); mark("BossSpawn", 11.6, 50.6, gz(11.6, 50.6)); mark("Landmark_MaidenTower", TX, TY, 0); mark("Landmark_QoshaQala", 0, -25, 0); mark("Landmark_Hamam", -26, 13.5, 0); mark("Landmark_Teahouse", 3, 1, 0); mark("Interior_0", 4.4, 6.4, 1.6)
    for i, (x, y) in enumerate(((-9.5, -17.5), (9.2, -15.6), (5.5, -23.2), (-6.0, -14.0), (0, -5.5), (1.4, 5.2), (-6.0, 12.0), (5.6, 21.6), (3.2, 30.5), (5.2, 36.2), (-21.5, 6.6), (-23.6, 20.8), (-12.0, 17.8), (-11.4, 27.5), (-12.6, 36.4), (-29, 11), (-6.5, 47.6), (-10.6, 57.8), (13.8, 58.0), (15.4, 66.0), (9.4, 44.6), (-4.6, 63.2))): mark("ZombieSpawn_%d" % i, x, y, gz(x, y))
    for i, (x, y) in enumerate(((2.2, -20.6), (-5.4, -12.4), (8.4, -12.4), (.8, 1.2), (4.8, 26.4), (3.6, 35.4), (-6.9, 15.9), (-16.2, 9.0), (-12.6, 30.4), (-28.6, 12.2), (7.4, 50.6), (-6.4, 56.4), (2.4, 62.2))): mark("Blood_%d" % i, x, y, gz(x, y) + .02)
    mark("SmokeColumn_0", -30, -14, 9.0); mark("SmokeColumn_1", 26, 24, 10.0); mark("SmokeColumn_2", -30, 52, 8.0)
    # tələlər: mərkəz, istiqamət (küçə boyu), yarımen; açar ayrıca divarda
    PLACES["Trap_0"] = (0.0, 2.0, gz(0, 2.0), 0, 1, 2.85); PLACES["Trap_1"] = (-11.5, 32.8, gz(-11.5, 32.8), 0, 1, 3.3); PLACES["Trap_2"] = (-6.4, -17.2, gz(-6.4, -17.2), 0, 1, 4.2)
    putxy("TrapPanel_0", -2.98, -2.1, 1, 0); putxy("TrapPanel_1", -8.02, 29.35, -1, 0); putxy("TrapPanel_2", -12.98, -19.27, 1, 0)
    # hissələr və narlar: boş divar parçalarından, bir-birindən uzaq
    rr = random.Random(11); used = [(p[0], p[1]) for n, p in PLACES.items() if not n.startswith("Trap_")]
    def pick(zone, dist=1.0):
        c = [q for q in POOL[zone] if all(math.hypot(q[0] - a, q[1] - b) > dist for a, b in used)]; assert c, ("boş yer yoxdur", zone); q = max(rr.sample(c, min(len(c), 6)), key=lambda q: min(math.hypot(q[0] - a, q[1] - b) for a, b in used)); used.append(q[:2]); return q
    pool(2, Frame((-3.3, 10.68), (-9.3, 10.68)), 2.7, 5.4)                  # dağılmış evin içi
    plan = {1: [(1, 1)] * 3, 2: [(2, 2), (2, 2), (2, 4)], 3: [(4, 4), (4, 4), (2, 4)], 4: [(4, 4), (4, 4), (3, 3)]}
    for g, zs in plan.items():
        for k, (za, zb) in enumerate(zs):
            for s, z in (("A", za), ("B", zb)):
                n = "I_Part_%d_%d_%s" % (g, k, s)
                if n not in PLACES: PLACES[n] = pick(z)
    for i, z in enumerate((1, 2, 4)): PLACES["I_Nar_%d" % i] = pick(z, .8)
    print("yerlər:", len(PLACES), "pəncərə:", W[0], "boş:", {z: len(q) for z, q in POOL.items()})


def rub_col():
    """Uçqun təpələrinin üstündən keçmək olur: kobud hündürlük şəbəkəsi."""
    for hh, cx0, cy0, rx, ry in RUBS:
        n = 12; G = {(i, j): V((cx0 + rx * (2 * i / n - 1), cy0 + ry * (2 * j / n - 1), 0)) for i in range(n + 1) for j in range(n + 1)}
        for p in G.values(): p.z = gz(p.x, p.y) + hh(p.x, p.y) + (.04 if hh(p.x, p.y) > .05 else -.12)
        for i in range(n):
            for j in range(n): COL.poly([G[i, j], G[i + 1, j], G[i + 1, j + 1], G[i, j + 1]], "M_Col")


def backdrop():
    """Damların üstündən görünən hər şey: qonşu evlər, minarə, uzaqda Alov qüllələri, teleqüllə, liman."""
    bina.finish(); bina.look()
    for i, (x, y, w, d, h, k, lo) in enumerate(((-30, -22, 15, 11, 12.6, "step", 9.3), (15.5, -24, 12, 14, 12, "flat", 8.6), (13, -7, 12, 14, 13.4, "hip", 8.4), (16, 10, 12, 13, 11, "flat", 5.6), (9.5, 24, 12, 10, 12, "hip", 3.6), (20, 26, 10, 12, 14, "step", 9.0), (-40, 25, 22, 14, 10.5, "hip", 4.4), (-31, 44, 15, 12, 10.2, "flat", 8.4), (-29, 58, 13, 14, 11.5, "hip", 5.2), (24, 44, 10, 22, 12.4, "step", 9.2), (-24, -7, 10.5, 9, 9.8, "hip", 8.0), (-42, -4, 14, 13, 9.4, "flat", 7.6))): bina.bg_house(x, y, w, d, h, 500 + i, k, lo=lo)
    r = random.Random(91); b = Buf("Bg_Minaret"); bina.minaret(b, -44, 20.5, 30, r, 1.5); b.build()
    b = Buf("Bg_Far_W"); [bina.flame_tower(b, x, y, H, W, a, r, l, k) for x, y, H, W, a, l, k in ((-75, 20, 56, 8.6, .5, 1, False), (-82, 1, 52, 8.4, 1.9, .5, True), (-67, -7, 50, 8.0, 3.6, .9, False))]; bina.tv_tower(b, -66, -62, 66, r); b.build()
    b = Buf("Bg_Far_Sea"); [bina.slab_tower(b, *q, r, .07, c) for *q, c in ((-66, 104, 14, 11, 30, .2), (-46, 116, 11, 11, 38, .25), (34, 112, 15, 11, 34, .22), (56, 100, 12, 12, 26, 0), (-26, 124, 22, 9, 19, 0))]; bina.crane(b, 22, 108, 21, 2.6, r); bina.crane(b, -13, 116, 24, .4, r); b.build()


# damaltı yerlər (x0, y0, x1, y1): çayxana, hamam, karvansara eyvanı - burada yağış yoxdur
DRY = [(3.4, -1.6, 8.6, 7.8), (-34.5, 9, -26.4, 18), (18.2, 42.1, 21.4, 70.5)]
VIEWS = {"v01_spawn": ((-.4, -23.4, 1.7), (1.5, -8, 3.0)), "v02_plaza_w": ((8.6, -11.4, 1.7), (-9, -19, 2.4)), "v03_qosha": ((-1.0, -9.8, 1.7), (.6, -25, 3.8)), "v04_carpets": ((-4.6, -15.2, 1.7), (-9.2, -8, 2.9)), "v05_street": ((-.6, -5.6, 1.7), (.6, 12, 2.6)), "v06_teahouse": ((-1.6, 1, 1.65), (3.2, 5.2, 2.2)), "v07_tea_in": ((4.2, -.6, 1.75), (6.8, 8, 1.4)), "v08_ruin": ((.2, 10.4, 1.7), (-7.4, 15.4, 2.2)), "v09_bend": ((-.3, 14.2, 1.75), (3.6, 26, 3.0)), "v10_gate": ((4.0, 28.6, 1.8), (4.4, 42, 4.6)), "v11_tower": ((4.4, 44.6, 1.7), (1.2, 74, 11.0)), "v12_square_e": ((-9.6, 60.6, 1.7), (18, 54, 3.0)), "v13_square_w": ((13.6, 58.6, 1.7), (-14, 52, 3.0)), "v14_court": ((-11.2, 16.4, 1.7), (-26, 13.2, 3.4)), "v15_hamam": ((-28.0, 12.0, 1.7), (-33.4, 14.6, 1.7)), "v16_court_n": ((-22.6, 5.6, 1.7), (-17, 24, 3.2)), "v17_lane": ((-12.8, 23.0, 1.7), (-11.4, 40, 2.6)), "v18_back": ((2.6, 63.0, 1.7), (3.6, 42, 3.6)), "v19_top": ((-34, 4, 46), (-1, 24, 0))}


def build():
    street.left_1(); street.left_gap(); street.left_ruin(); street.right_1(); street.right_yard(); street.right_corner(); street.right_2(); street.dressing(); plaza(); court(); square(); gameplay(); ground(); backdrop()
    street.hang_lamp((-3, 8.9, 5.6), (3, 7.6, 5.9)); street.hang_lamp((1.6, 33.5, 5.4), (6.35, 34, 5.2), .5, .5); rub_col(); import dress2; dress2.icheri(); COL.build(merge=False); COLP.build(merge=False)


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True); a = sys.argv[1:]; build(); n = 0; T = []
    for o in bpy.data.objects:
        if o.type == 'MESH' and not o.name.startswith("COL_"): o.data.calc_loop_triangles(); k = len(o.data.loop_triangles); n += k; T.append((k, o.name))
    print("üçbucaq", n, "obyekt", len(T), "|", ", ".join(f"{x}:{k}" for k, x in sorted(T, reverse=True)[:14]))
    from sample import flames as _f, sky
    import sample; sample.FIRES[:] = FIRES; sample.LAMPS[:] = LAMPS + FLICK; sample.flames(); sky(); preview.setup(); 
    for q in ("COL_World", "COL_Props"): c = bpy.data.objects[q]; c.hide_render = True; c.hide_viewport = True
    json.dump(dict(marks=MARK, places=PLACES, zones=ZONES, bars=play.BARS, dry=DRY, fires=[(*p, s) for p, s, _ in FIRES], lamps=[(*p, e) for p, e in LAMPS], flick=[(*p, e) for p, e in FLICK], views=VIEWS), open(os.path.splitext(a[0])[0] + "_play.json", "w"))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(a[0]))
    if "--render" in a:
        out = a[a.index("--render") + 1]; os.makedirs(out, exist_ok=True); fast = "--fast" in a
        for v in (a[a.index("--only") + 1].split(",") if "--only" in a else VIEWS): c, l = VIEWS[v]; preview.render(f"{out}/{v}.jpg", c, l, 78 if v != "v19_top" else 62, 640 if fast else 1280, 360 if fast else 720, 20 if fast else 64, .9)
