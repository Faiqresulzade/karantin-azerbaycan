"""Oyun əşyaları (TI_*): qazlı su avtomatı, sirli sandıq, gücləndirici, dəzgah, şkaf, bankomat, sandıqlar, möhür, məşəl, ocaq, generator, tələ.
   Oxlar: x sağ, z yuxarı, ön üz +y (Unity-də +z). Hamısı eyni FBX-də, başlanğıcda; GameSetup adı ilə götürür.
   python3 interact.py out.blend [--sheet out.jpg]"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector as V
from kit import *
import preview, baku, play
from baku import text, lathe

G = Frame((6, 0), (-6, 0)); at = lambda x, y, z: V((x, y, z)); R = random.Random(5)
STONE, IRON, WOOD, COP = "M_TownTrim", "M_TownIron", "M_TownWood", "M_TownCopper"


def bx(b, x, y, z, sx, sy, sz, mat=IRON, ch=.012, d=.3, tilt=(0, 0), rot=0, jit=0.0): block(b, (x, y, z), (sx, sy, sz), rot, mat, ch, jit, R, (0, d, 1, 0), tilt)
def bar(b, p, q, w=.03, h=.03, mat=IRON, d=.3): beam(b, p, q, w, h, mat, (0, d, 1, 0), R)
def quad(b, x0, x1, z0, z1, y, mat, col=(0, .1, 1, 0)): b.poly([(x1, y, z0), (x0, y, z0), (x0, y, z1), (x1, y, z1)], mat, col, uv=[(0, 0), (x1 - x0, 0), (x1 - x0, z1 - z0), (0, z1 - z0)])
def rivets(b, pts, y, r=.016, mat=IRON): [block(b, (x, y, z), (r * 2, .02, r * 2), 0, mat, r * .6, 0, R) for x, z in pts]


def cyl(b, p, q, r, mat=IRON, n=12, d=.3, caps=True):
    p, q = V(p), V(q); a = (q - p).normalized(); s = a.cross(V((0, 0, 1))); s = s.normalized() if s.length > .05 else V((1, 0, 0)); u = s.cross(a); L = [[c + (s * math.cos(2 * math.pi * i / n) + u * math.sin(2 * math.pi * i / n)) * r for i in range(n)] for c in (p, q)]; ln = (q - p).length
    for i in range(n): j = (i + 1) % n; k = 2 * math.pi * r / n; b.poly([L[0][i], L[1][i], L[1][j], L[0][j]], mat, (0, d, 1, 0), uv=[(k * i, 0), (k * i, ln), (k * (i + 1), ln), (k * (i + 1), 0)])
    if caps: b.poly(L[0], mat, (0, d, 1, 0)); b.poly(L[1][::-1], mat, (0, d, 1, 0))


def ring(b, c, r, w, ax, mat=IRON, n=20):
    c, ax = V(c), V(ax).normalized(); s = ax.cross(V((0, 0, 1))); s = s.normalized() if s.length > .05 else V((1, 0, 0)); u = s.cross(ax); tube(b, [c + (s * math.cos(2 * math.pi * i / n) + u * math.sin(2 * math.pi * i / n)) * r for i in range(n + 1)], w, mat, 6, (0, .3, 1, 0))


def join(b, name, *txt):
    o = b.build(); T = [t for t in txt if t]
    if T:
        bpy.ops.object.select_all(action='DESELECT')
        for t in T: t.select_set(True)
        o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.join()
    o.name = name; return o


def perk():
    """Qazlı su avtomatı (sovet dövrü): işıqlı üst lövhə, stəkan taxçası, düymələr, qəpik yeri."""
    b = Buf("TI_Perk"); W, D, H = .9, .72, 1.98; y0, y1 = .04, .04 + D; ym = (y0 + y1) / 2; P = "M_PerkBody"
    bx(b, 0, ym, .07, W * .94, D * .94, .14, IRON, .02, .7); bx(b, 0, ym, .82, W, D, 1.36, P, .035, .3); bx(b, 0, ym, 1.72, W + .05, D + .05, .46, P, .06, .25); bx(b, 0, ym, 1.965, W * .8, D * .8, .06, IRON, .02, .5)
    quad(b, -.4, .4, 1.55, 1.89, y1 + .032, "M_PerkGlow"); f = y1 + .035
    for z in (1.535, 1.905): bar(b, (-.43, f, z), (.43, f, z), .03, .03, COP)
    for x in (-.42, .42): bar(b, (x, f, 1.535), (x, f, 1.905), .03, .03, COP)
    bar(b, (-W / 2 - .005, ym, 1.485), (W / 2 + .005, ym, 1.485), D + .02, .035, COP)
    # taxça: qara dərinlik, çərçivə, ucluq, stəkan
    quad(b, -.34, .1, .86, 1.36, y1 + .003, "M_TownDark"); e = y1 + .012
    for z in (.85, 1.37): bar(b, (-.36, e, z), (.12, e, z), .05, .03, COP)
    for x in (-.355, .115): bar(b, (x, e, .85), (x, e, 1.37), .05, .03, COP)
    cyl(b, (-.12, y1 + .05, 1.33), (-.12, y1 + .05, 1.22), .025, COP, 8); bx(b, -.12, y1 + .055, .875, .3, .13, .025, COP, .006); lathe(b, -.12, y1 + .06, .89, [(.028, 0), (.036, .11), (.033, .11), (.026, .01)], "M_TownGlass", 8)
    # sağ panel: düymələr, qəpik yeri
    quad(b, .17, .37, .86, 1.36, y1 + .004, IRON, (0, .5, 1, 0))
    for i in range(3): cyl(b, (.27, y1, 1.29 - .1 * i), (.27, y1 + .03, 1.29 - .1 * i), .028, "M_PerkGlow" if i == 0 else COP, 10)
    bx(b, .27, y1 + .012, .97, .11, .03, .13, COP, .01); bx(b, .27, y1 + .03, .985, .012, .012, .06, "M_TownDark", .001)
    quad(b, -.36, .36, .3, .74, y1 + .004, "M_PerkGlow", (0, .3, 1, 0)); g = y1 + .012
    for z in (.29, .75): bar(b, (-.38, g, z), (.38, g, z), .025, .025, IRON)
    for x in (-.375, .375): bar(b, (x, g, .29), (x, g, .75), .025, .025, IRON)
    for z in (.42, .54, .64): bar(b, (-.36, y1 + .008, z), (.36, y1 + .008, z), .008, .012, IRON)
    rivets(b, [(x, z) for x in (-.41, .41) for z in (.2, .8, 1.42)], y1 + .004, .012, COP); tube(b, [(.49, .3, .1), (.5, .3, .9), (.5, .25, 1.6), (.46, .2, 1.7)], .018, COP, 6)
    return join(b, "TI_Perk", text("QAZLI SU", (0, f + .012, 1.72), math.pi, .165, "M_TownDark", .004), text("3 QƏPİK", (0, y1 + .012, .355), math.pi, .07, "M_TownDark", .002, 1))


def chestbox(b, W, D, z0, z1, y0, planks=6, mat=WOOD):
    n = planks; h = (z1 - z0) / 3
    for i in range(3):
        for y, s in ((y0, 0), (y0 + D, 1)): bar(b, (-W / 2, y, z0 + h * (i + .5)), (W / 2, y, z0 + h * (i + .5)), .04, h - .006, mat, .25 + .1 * (i % 2))
        for x in (-W / 2, W / 2): bar(b, (x, y0, z0 + h * (i + .5)), (x, y0 + D, z0 + h * (i + .5)), .04, h - .006, mat, .3)


def box():
    """Sirli sandıq: naxışlı köhnə cehiz sandığı, mis bəndlər, içindən işıq."""
    b = Buf("TI_Box"); W, D = 1.66, .76; y0 = .12; bx(b, 0, y0 + D / 2, .05, W + .08, D + .08, .1, WOOD, .015, .6); chestbox(b, W, D, .1, .8, y0); y1 = y0 + D + .024
    b.poly([(-W / 2, y0, .7), (W / 2, y0, .7), (W / 2, y0 + D, .7), (-W / 2, y0 + D, .7)], "M_BoxGlow", (0, 0, 1, 0))
    for x in (-.8, -.4, .4, .8): bar(b, (x, y1, .1), (x, y1, .8), .075, .012, COP); rivets(b, [(x, z) for z in (.17, .32, .47, .62, .75)], y1 + .01, .013, COP)
    for z in (.13, .78): bar(b, (-W / 2, y1, z), (W / 2, y1, z), .012, .05, COP)
    for s in (-1, 1):
        for z in (.13, .78): bar(b, (s * (W / 2 + .022), y0, z), (s * (W / 2 + .022), y0 + D, z), .012, .05, COP)
        ring(b, (s * (W / 2 + .05), y0 + D / 2, .5), .07, .012, (1, 0, 0), COP, 12)
    for x in (-.6, .6):                                                     # səkkizguşə ulduz içində işıqlı sual
        for a in (0, math.pi / 4): bx(b, x, y1 + .004, .45, .27, .012, .27, COP, .004, .2, (0, a))
        quad(b, x - .095, x + .095, .355, .545, y1 + .012, "M_TownDark")
    bx(b, 0, y1 + .01, .6, .2, .03, .26, COP, .02); bx(b, 0, y1 + .028, .58, .03, .01, .08, "M_TownDark", .004)
    join(b, "TI_Box", *[text("?", (x, y1 + .018, .45), math.pi, .22, "M_BoxGlow", .004) for x in (-.6, .6)])
    l = Buf("TI_BoxLid"); n = 7; r = .2                                     # qapaq: pivot arxa kənarda (0, 0.1, 0.82) -> yerli oxda
    P = [(D * i / n, .02 + r * math.sin(math.pi * i / n) * .75) for i in range(n + 1)]
    for (a, c), (e, g) in zip(P, P[1:]): l.poly([(W / 2 + .03, a, c), (W / 2 + .03, e, g), (-W / 2 - .03, e, g), (-W / 2 - .03, a, c)], WOOD, (0, .3, 1, 0), uv=[(0, a), (0, e), (W, e), (W, a)])
    for s in (-1, 1): q = [(s * (W / 2 + .03), a, c) for a, c in P]; l.poly(q if s < 0 else q[::-1], WOOD, (0, .4, 1, 0))
    l.poly([(-W / 2, 0, .02), (W / 2, 0, .02), (W / 2, D, .02), (-W / 2, D, .02)][::-1], WOOD, (0, .8, 1, 0))
    for x in (-.8, -.4, .4, .8): tube(l, [(x, a, c + .004) for a, c in P], .028, COP, 4)
    bar(l, (-W / 2 - .03, D + .012, .04), (W / 2 + .03, D + .012, .04), .02, .06, COP); bx(l, 0, D + .03, .02, .14, .03, .12, COP, .01); join(l, "TI_BoxLid")


def pap():
    """Gücləndirici: mis qazanlı köhnə pres, çarxlar, bənövşəyi işıq."""
    b = Buf("TI_Pap"); Y = .55; bx(b, 0, Y, .12, 1.5, 1.0, .24, IRON, .03, .7); bx(b, 0, Y, .56, 1.3, .86, .66, IRON, .03, .4); bx(b, 0, Y, .93, 1.42, .96, .08, COP, .015)
    quad(b, -.46, .46, .62, .78, Y + .433, "M_UpgradeGlow"); y1 = Y + .435
    for z in (.6, .8): bar(b, (-.5, y1 + .01, z), (.5, y1 + .01, z), .03, .035, COP)
    for x in (-.49, .49): bar(b, (x, y1 + .01, .6), (x, y1 + .01, .8), .035, .03, COP)
    for i in range(9): bx(b, -.4 + .1 * i, y1 + .006, .4, .05, .012, .2, "M_TownDark", .003)
    for s in (-1, 1): bx(b, s * .58, Y, 1.35, .13, .3, .8, IRON, .02); cyl(b, (s * .58, Y - .3, 1.35), (s * .58, Y - .3, 1.75), .03, COP, 8)
    bx(b, 0, Y, 1.78, 1.34, .36, .14, IRON, .03); cyl(b, (0, Y, 1.72), (0, Y, 1.42), .13, COP, 14); cyl(b, (0, Y, 1.42), (0, Y, 1.36), .2, IRON, 14); cyl(b, (0, Y, .97), (0, Y, 1.02), .27, IRON, 16); cyl(b, (0, Y, 1.02), (0, Y, 1.03), .23, "M_UpgradeGlow", 16)
    lathe(b, 0, Y, 1.85, [(.12, 0), (.3, .06), (.34, .2), (.3, .36), (.16, .46), (.05, .5), (.05, .6), (.09, .62), (.001, .66)], COP, 14)
    for s in (-1, 1):
        ring(b, (s * .74, Y + .1, 1.2), .3, .025, (1, 0, 0), COP, 24)
        for k in range(6): a = math.pi * k / 3; bar(b, (s * .74, Y + .1, 1.2), (s * .74, Y + .1 + .3 * math.cos(a), 1.2 + .3 * math.sin(a)), .025, .025, IRON)
        cyl(b, (s * .64, Y + .1, 1.2), (s * .8, Y + .1, 1.2), .05, IRON, 10); cyl(b, (s * .3, y1 - .01, 1.1), (s * .3, y1 + .03, 1.1), .075, COP, 14) if False else None
    tube(b, [(.25, Y - .1, 2.1), (.5, Y - .2, 2.15), (.62, Y - .3, 1.95), (.62, Y - .34, .9)], .03, COP, 6); cyl(b, (-.42, y1 - .02, .98), (-.42, y1 + .03, .98), .07, COP, 14) if False else None; join(b, "TI_Pap", text("USTAXANA", (0, Y + .19, 1.78), math.pi, .11, "M_UpgradeGlow", .004))


def bench():
    b = Buf("TI_Bench"); W, D, Y = 1.7, .74, .42
    for i in range(4): bar(b, (-W / 2, Y - D / 2 + D * (i + .5) / 4, .87), (W / 2, Y - D / 2 + D * (i + .5) / 4, .87), D / 4 - .006, .055, WOOD, .25 + .12 * (i % 3))
    for x in (-.74, .74):
        for y in (Y - .28, Y + .28): bar(b, (x, y, 0), (x, y, .85), .085, .085, WOOD, .5)
        bar(b, (x, Y - .28, .22), (x, Y + .28, .22), .05, .07, WOOD, .5)
    for i in range(3): bar(b, (-.74, Y - .2 + .2 * i, .27), (.74, Y - .2 + .2 * i, .27), .19, .03, WOOD, .6)
    bar(b, (-.74, Y + .3, .74), (.74, Y + .3, .74), .035, .13, WOOD, .4); bx(b, -.4, Y, .4, .42, .34, .24, WOOD, .012, .5); bx(b, .25, Y + .02, .37, .3, .28, .18, IRON, .012, .6); cyl(b, (.56, Y, .29), (.56, Y, .5), .1, COP, 12)
    for i in range(6): bar(b, (-.8, .035, 1.08 + .155 * i), (.8, .035, 1.08 + .155 * i), .03, .148, WOOD, .3 + .08 * (i % 3))
    y = .075                                                               # alətlər: çəkic, açar, mişar, kəlbətin
    bar(b, (-.6, y, 1.2), (-.6, y, 1.55), .03, .03, WOOD, .2); bx(b, -.6, y, 1.6, .17, .05, .06, IRON, .008); bar(b, (-.36, y, 1.22), (-.36, y, 1.6), .035, .015, COP); ring(b, (-.36, y, 1.65), .04, .013, (0, 1, 0), COP, 10); ring(b, (-.36, y, 1.18), .035, .012, (0, 1, 0), COP, 10)
    b.poly([(.22, y, 1.36), (-.18, y, 1.3), (-.18, y, 1.36), (.22, y, 1.52)], IRON, (0, .1, 1, 0)); bx(b, .27, y, 1.44, .12, .035, .15, WOOD, .02)
    for s in (-1, 1): bar(b, (.5 + s * .015, y, 1.55), (.5 + s * .06, y, 1.22), .025, .02, IRON); bar(b, (.5 - s * .015, y, 1.55), (.5 + s * .02, y, 1.66), .025, .02, IRON)
    bx(b, .66, Y + .14, .95, .17, .22, .1, IRON, .015); bx(b, .66, Y + .24, 1.04, .15, .05, .1, IRON, .012); bx(b, .66, Y + .33, 1.04, .15, .05, .1, IRON, .012); cyl(b, (.66, Y + .2, .99), (.66, Y + .44, .99), .016, COP, 6); bar(b, (.59, Y + .43, .99), (.73, Y + .43, .99), .012, .012, COP); join(b, "TI_Bench")


def locker():
    b = Buf("TI_Locker"); W, D, H = 1.06, .5, 2.05; y0 = .04; bx(b, 0, .02 + y0, H / 2 + .05, W, .03, H, IRON, .005, .6)
    for s in (-1, 1): bx(b, s * W / 2, y0 + D / 2, H / 2 + .05, .035, D, H, "M_LockerPaint", .006, .4)
    for z in (.08, H + .05): bx(b, 0, y0 + D / 2, z, W + .03, D, .05, "M_LockerPaint", .008, .4)
    bx(b, 0, y0 + D / 2, 1.55, W - .06, D - .04, .025, IRON, .004); quad(b, -W / 2 + .03, W / 2 - .03, .1, H, y0 + .04, "M_TownDark"); [bx(b, x, y0 + D / 2, .03, .1, .1, .06, IRON, .01) for x in (-.44, .44)]
    for i in range(4): bar(b, (-.35 + .23 * i, .25, .12), (-.35 + .23 * i, .12, 1.3), .05, .035, WOOD, .3); bar(b, (-.35 + .23 * i, .2, .75), (-.35 + .23 * i, .14, 1.42), .025, .025, IRON)
    join(b, "TI_Locker"); d = Buf("TI_LockerDoor"); H2 = 1.92                # pivot: sol kənar, orta hündürlük
    bx(d, .5, 0, 0, .98, .03, H2, "M_LockerPaint", .006, .35)
    for z in (.62, -.62):
        for k in range(5): bar(d, (.28, .02, z + .05 * k), (.72, .02, z + .05 * k), .012, .02, "M_TownDark")
    bx(d, .5, .018, .15, .74, .012, .5, "M_LockerPaint", .004, .6); bx(d, .88, .03, 0, .05, .03, .24, IRON, .01); bar(d, (.88, .055, -.08), (.88, .055, .08), .02, .02, COP); join(d, "TI_LockerDoor", text("SİLAH", (.5, .027, .15), math.pi, .16, "M_TownText", .002, 1))


def bank():
    b = Buf("TI_Bank"); W, D, H = 1.9, .6, 1.95; Y = .04 + D / 2; bx(b, 0, Y, .06, W, D, .12, STONE, .02, .6); bx(b, 0, Y, H / 2 + .06, W - .06, D - .06, H - .1, "M_LockerPaint", .02, .4); bx(b, 0, Y, H + .02, W + .06, D + .06, .1, IRON, .02); y1 = .04 + D - .028
    quad(b, -.8, .8, 1.66, 1.92, y1 + .004, "M_TownBoard"); [bar(b, (-.82, y1 + .012, z), (.82, y1 + .012, z), .02, .025, COP) for z in (1.65, 1.93)]; bar(b, (0, y1 + .01, .15), (0, y1 + .01, 1.6), .03, .02, IRON)
    for s in (-1, 1):
        x = s * .47; bx(b, x, y1 + .012, 1.32, .72, .04, .54, IRON, .015, .3); quad(b, x - .28, x + .28, 1.12, 1.52, y1 + .036, "M_BoxGlow"); bx(b, x, y1 + .05, .96, .7, .14, .05, IRON, .012, .3, (.35, 0))
        for i in range(3):
            for j in range(4): bx(b, x - .12 + .08 * i, y1 + .035 + .028 * j, .995 - .011 * j, .05, .02, .016, COP, .004)
        bx(b, x, y1 + .012, .72, .5, .03, .1, COP, .01); quad(b, x - .2, x + .2, .705, .735, y1 + .03, "M_TownDark"); rivets(b, [(x + a, z) for a in (-.36, .36) for z in (.2, .55)], y1 + .004, .014)
    join(b, "TI_Bank", text("BANKOMAT", (0, y1 + .012, 1.79), math.pi, .19, "M_TownText", .004), text("YATIR", (-.47, y1 + .012, .5), math.pi, .11, "M_TownText", .002, 1), text("ÇIXAR", (.47, y1 + .012, .5), math.pi, .11, "M_TownText", .002, 1))


def star(b, x, y, z, r, mat, th=.02, d=.3):
    for a in (0, math.pi / 4): bx(b, x, y, z, r * 1.42, th, r * 1.42, mat, .006, d, (0, a))


def stonechest(name, W, D, H, y0, glow=False, copper=False):
    b = Buf(name); Y = y0 + D / 2; bx(b, 0, Y, .05, W + .1, D + .1, .1, STONE, .02, .7, jit=.004)
    for y in (y0 + .05, y0 + D - .05): bx(b, 0, y, H / 2 + .04, W, .1, H - .06, STONE, .012, .45, jit=.003)
    for s in (-1, 1): bx(b, s * (W / 2 - .05), Y, H / 2 + .04, .1, D - .2, H - .06, STONE, .012, .45); bx(b, s * (W / 2 - .02), y0 + D, H / 2 + .02, .1, .05, H - .05, STONE, .012, .3)
    b.poly([(-W / 2 + .1, y0 + .1, .16), (W / 2 - .1, y0 + .1, .16), (W / 2 - .1, y0 + D - .1, .16), (-W / 2 + .1, y0 + D - .1, .16)], "M_TownDark")
    star(b, 0, y0 + D + .005, H / 2 + .02, .13, COP if copper else STONE, .035, .2)
    for s in (-1, 1): bx(b, s * W * .3, y0 + D + .002, H / 2 + .02, W * .2, .025, H * .42, STONE, .01, .6)
    return b


def chests():
    b = stonechest("TI_Chest", 1.1, .7, .62, .15)
    for x in (-.36, .36):
        bar(b, (x, .86, .06), (x, .86, .62), .1, .015, IRON, .5); rivets(b, [(x, z) for z in (.14, .34, .54)], .87, .016)
    join(b, "TI_Chest"); b = stonechest("TI_Reward", 1.3, .76, .8, .08, copper=True); join(b, "TI_Reward")
    l = Buf("TI_RewardLid"); bx(l, 0, .37, .045, 1.38, .82, .1, STONE, .025, .3); bx(l, 0, .37, .11, 1.14, .6, .06, STONE, .025, .3); star(l, 0, .37, .15, .1, COP, .02) if False else None; bar(l, (-.69, .785, .045), (.69, .785, .045), .015, .05, COP); join(l, "TI_RewardLid")
    b = Buf("TI_RewardBoard"); bx(b, 0, .035, 1.55, 1.36, .05, .46, WOOD, .01, .4); [bar(b, (-.68, .065, z), (.68, .065, z), .02, .035, COP) for z in (1.33, 1.77)]; join(b, "TI_RewardBoard")


def seal():
    b = Buf("TI_Seal"); Y = .45; bx(b, 0, Y, .07, 1.12, .5, .14, STONE, .025, .7); bx(b, 0, Y, .19, .98, .36, .1, STONE, .02, .6); n = 14; W, H0, Z = .9, .62, .24; pr = [(-W / 2, Z), (-W / 2, Z + H0)] + [(W / 2 * math.cos(math.pi - math.pi * i / n), Z + H0 + .34 * math.sin(math.pi * i / n)) for i in range(1, n)] + [(W / 2, Z + H0), (W / 2, Z)]
    b.poly([(x, Y + .11, z) for x, z in pr], STONE, (0, .35, 1, 0)); b.poly([(x, Y - .11, z) for x, z in pr][::-1], STONE, (0, .5, 1, 0))
    for (x, z), (u, w) in zip(pr, pr[1:]): b.poly([(x, Y - .11, z), (u, Y - .11, w), (u, Y + .11, w), (x, Y + .11, z)], STONE, (0, .4, 1, 0))
    f = Y + .115; ring(b, (0, f, .74), .3, .03, (0, 1, 0), STONE, 24); star(b, 0, f + .004, .74, .17, "M_SealGlow", .014, 0); star(b, 0, f + .012, .74, .1, STONE, .02)
    for a in range(12): t = 2 * math.pi * a / 12; bx(b, .375 * math.cos(t), f, .74 + .375 * math.sin(t), .05, .02, .05, "M_SealGlow" if a % 3 == 0 else STONE, .008, .2, (0, t))
    join(b, "TI_Seal")


def small():
    b = Buf("TI_Torch"); bx(b, 0, .025, 2.02, .12, .05, .3, IRON, .015, .5); tube(b, [(0, .04, 1.95), (0, .16, 1.93), (0, .25, 2.02)], .018, IRON, 6); ring(b, (0, .27, 2.1), .055, .014, (0, .2, 1), IRON, 10); cyl(b, (0, .2, 1.84), (0, .31, 2.34), .028, WOOD, 8, .5); lathe(b, 0, .315, 2.32, [(.04, 0), (.1, .06), (.115, .14), (.1, .15), (.06, .1)], IRON, 10); join(b, "TI_Torch")
    b = Buf("TI_TorchPlaque"); bx(b, 0, .025, 1.62, .62, .04, .24, COP, .012, .5); rivets(b, [(x, z) for x in (-.28, .28) for z in (1.54, 1.7)], .05, .012, IRON); join(b, "TI_TorchPlaque")
    b = Buf("TI_Hearth"); lathe(b, 0, .75, 0, [(.78, 0), (.78, .12), (.7, .16), (.62, .2), (.56, .42), (.7, .56), (.72, .66), (.6, .68), (.55, .6), (.5, .52), (.001, .52)], STONE, 12, (0, .5, 1, .15))
    for i in range(16): a = R.uniform(0, 6.3); r = R.uniform(0, .42); bx(b, r * math.cos(a), .75 + r * math.sin(a), .57, .14, .1, .09, "M_TownRubble", .02, .8, (R.uniform(-.5, .5), R.uniform(-.5, .5)), a)
    for i in range(4): a = i * .8 + .3; bar(b, (.4 * math.cos(a), .75 + .4 * math.sin(a), .56), (-.38 * math.cos(a), .75 - .38 * math.sin(a), .66), .075, .075, WOOD, .9)
    join(b, "TI_Hearth")
    b = Buf("TI_AxeStand"); bx(b, 0, .24, .2, 1.24, .46, .4, STONE, .025, .6); bx(b, 0, .24, .6, 1.12, .4, .4, STONE, .025, .4); bx(b, 0, .25, .81, 1.26, .5, .07, STONE, .02, .3); bx(b, 0, .03, 1.5, 1.2, .06, 1.34, STONE, .015, .4)
    for s in (-1, 1): bx(b, s * .56, .08, 1.45, .12, .12, 1.2, STONE, .02, .3); bar(b, (s * .57, .08, 2.05), (0, .08, 2.4), .12, .12, STONE, .3)
    star(b, 0, .465, .58, .12, COP, .03)
    for s in (-1, 1): bx(b, s * .1, .16, 1.15, .035, .16, .035, IRON, .006); bx(b, s * .1, .16, 1.62, .035, .16, .035, IRON, .006)
    join(b, "TI_AxeStand")
    b = Buf("TI_Fizz"); Y = .45; lathe(b, 0, Y, 0, [(.5, 0), (.5, .1), (.4, .14), (.36, .3), (.36, .95), (.42, 1.02), (.42, 1.1), (.3, 1.2), (.24, 1.45), (.34, 1.5), (.34, 1.56), (.001, 1.56)], COP, 16, (0, .4, 1, 0))
    for k in range(8): a = math.pi * k / 4; bar(b, (.375 * math.cos(a), Y + .375 * math.sin(a), .16), (.375 * math.cos(a), Y + .375 * math.sin(a), 1.0), .035, .03, IRON)
    quad(b, -.13, .13, .52, .82, Y + .385, "M_BoxGlow"); [bar(b, (-.16, Y + .39, z), (.16, Y + .39, z), .02, .03, IRON) for z in (.51, .83)]; [bar(b, (x, Y + .39, .51), (x, Y + .39, .83), .03, .02, IRON) for x in (-.15, .15)]
    for k in range(3): a = math.pi / 2 + k * 2 * math.pi / 3; c, s = math.cos(a), math.sin(a); tube(b, [(.26 * c, Y + .26 * s, 1.55), (.44 * c, Y + .44 * s, 1.75), (.46 * c, Y + .46 * s, 2.05), (.3 * c, Y + .3 * s, 2.32), (.08 * c, Y + .08 * s, 2.42)], .025, IRON, 6)
    cyl(b, (0, Y, 2.4), (0, Y, 3.0), .02, COP, 6); lathe(b, 0, Y, 2.98, [(.001, 0), (.05, .04), (.05, .08), (.001, .12)], COP, 8); [lathe(b, 0, Y, 2.5 + .12 * i, [(.03, 0), (.11 - .02 * i, .02), (.03, .05)], STONE, 10) for i in range(3)]; join(b, "TI_Fizz")
    b = Buf("TI_TrapPanel"); bx(b, 0, .05, 1.35, .5, .1, .68, "M_LockerPaint", .015, .5); quad(b, -.2, .2, 1.1, 1.52, .103, IRON); [bx(b, x, .115, 1.42, .05, .03, .07, COP, .006) for x in (.03, .17)]; [bx(b, x, .115, 1.2, .05, .03, .07, COP, .006) for x in (.03, .17)]; tube(b, [(.1, .06, .02), (.1, .06, 1.02)], .025, IRON, 6); tube(b, [(-.12, .05, 1.68), (-.12, .05, 3.4)], .015, IRON, 5); rivets(b, [(x, z) for x in (-.21, .21) for z in (1.05, 1.65)], .1, .012); join(b, "TI_TrapPanel", text("380 V", (0, .105, 1.6), math.pi, .1, "M_TownText", .002, 1))
    b = Buf("TI_TrapLever"); [bar(b, (x, 0, -.1), (x, .02, .12), .018, .025, COP) for x in (-.07, .07)]; bar(b, (-.09, .02, .12), (.09, .02, .12), .03, .03, "M_TownBoard"); cyl(b, (0, .02, .12), (0, .02, .22), .018, "M_TownBoard", 8); join(b, "TI_TrapLever")
    b = Buf("TI_TrapPost"); bx(b, 0, 0, .06, .34, .34, .12, STONE, .02, .7); cyl(b, (0, 0, .1), (0, 0, 2.0), .05, IRON, 10, .5); [lathe(b, 0, 0, 1.05 + .13 * i, [(.05, 0), (.13, .03), (.13, .05), (.05, .08)], STONE, 12) for i in range(5)]
    for i in range(3): ring(b, (0, 0, 1.85 + .07 * i), .15, .02, (0, 0, 1), COP, 16)
    lathe(b, 0, 0, 2.05, [(.05, 0), (.13, .06), (.17, .16), (.13, .27), (.001, .32)], COP, 12); join(b, "TI_TrapPost")


def lion():
    """Daş şir (Poly Haven lion_head, CC0) + haşiyə: baş ayrıca (hərəkət edir)."""
    b = Buf("TI_LionRim"); lathe_y = []
    n = 24
    for r0, y0, r1, y1 in ((.58, .0, .58, .07), (.58, .07, .5, .1), (.5, .1, .46, .05), (.46, .05, 0.001, .05)):
        for i in range(n): a, c = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n; P = lambda t, r, y: (r * math.cos(t), y, 1.75 + r * math.sin(t)); b.poly([P(c, r0, y0), P(a, r0, y0), P(a, r1, y1), P(c, r1, y1)], STONE, (0, .4, 1, 0))
    for i in range(12): a = 2 * math.pi * i / 12; bx(b, .54 * math.cos(a), .095, 1.75 + .54 * math.sin(a), .05, .03, .05, COP, .01, .2, (0, a))
    join(b, "TI_LionRim"); o = play.prop("lion_head", (0, 0, 0), 0, 1, tris=3500, col=False); e = list(o["ext"]); import bmesh
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < .073], context='VERTS'); bm.to_mesh(o.data); bm.free(); z = [v.co.z for v in o.data.vertices]; c = (min(z) + max(z)) / 2      # altlığı kəsirik
    for v in o.data.vertices: v.co.z -= c
    s = .9 / (max(z) - min(z)); o.name = "TI_LionHead"; e[2] = 0; from mathutils.bvhtree import BVHTree; t = BVHTree.FromObject(o, bpy.context.evaluated_depsgraph_get())
    for x in (-.033, .033): h = t.ray_cast(V((x, -1, .31 - c)), V((0, 1, 0))); print("göz", [round(q * s, 3) for q in (h[0] if h[0] else (0, 0, 0))])
    return e, s


def generator():
    b = Buf("TI_Generator"); Y = 0; P = "M_GenPaint"                       # mərkəzi yerdə, 1.9 x 0.9 m
    for y in (-.38, .38): bar(b, (-.98, y, .08), (.98, y, .08), .09, .12, IRON, .6)
    for x in (-.8, 0, .8): bar(b, (x, -.4, .1), (x, .4, .1), .08, .08, IRON, .6)
    bx(b, -.12, 0, .56, 1.0, .7, .74, P, .03, .45); bx(b, -.12, 0, .98, 1.06, .76, .1, P, .03, .4); bx(b, .68, 0, .5, .5, .6, .62, IRON, .03, .5); cyl(b, (.4, 0, .5), (.98, 0, .5), .27, P, 16, .5); bx(b, -.76, 0, .6, .16, .74, .8, IRON, .02, .5)
    for i in range(9): bar(b, (-.85, -.32, .27 + .08 * i), (-.85, .32, .27 + .08 * i), .012, .03, "M_TownDark")
    for s in (-1, 1):
        for i in range(6): bar(b, (-.5 + .1 * i, s * .356, .35), (-.5 + .1 * i, s * .356, .75), .05, .012, "M_TownDark")
        rivets(b, [], s)
    tube(b, [(-.3, .2, 1.0), (-.3, .2, 1.3), (-.34, .2, 1.5), (-.46, .2, 1.56)], .045, IRON, 8); cyl(b, (-.3, .2, 1.06), (-.3, .2, 1.28), .08, IRON, 10, .7); cyl(b, (.1, -.15, 1.12), (.1, .3, 1.12), .11, "M_LockerPaint", 12, .5); cyl(b, (.1, .1, 1.22), (.1, .1, 1.26), .035, COP, 8)
    bx(b, .68, .33, .86, .42, .12, .42, "M_LockerPaint", .015, .4); f = .393; [cyl(b, (x, f - .01, .98), (x, f + .012, .98), .05, "M_TownGlassLit" if x < .68 else COP, 12) for x in (.58, .76)]; [cyl(b, (x, f - .01, .8), (x, f + .02, .8), .022, "M_TownNar" if x < .6 else COP, 8) for x in (.56, .68, .8)]
    tube(b, [(.9, .3, .7), (1.05, .35, .3), (1.1, .5, .03), (1.3, .7, .03)], .025, "M_TownDark", 6); ring(b, (-.1, 0, 1.04), .05, .012, (1, 0, 0), IRON, 10); join(b, "TI_Generator", text("DİZEL 60 kW", (-.12, .358, .84), math.pi, .1, "M_TownText", .003, 1))


def altar():
    b = Buf("TI_Altar"); lathe(b, 0, 0, 0, [(.62, 0), (.62, .1), (.5, .14), (.42, .2), (.4, .7), (.52, .8), (.56, .84), (.56, .92), (.4, .92), (.38, .86), (.001, .86)], STONE, 8, (0, .45, 1, 0)); block(b, (0, 0, .875), (.36, .36, .03), 0, "M_SealGlow", .004, 0, R); block(b, (0, 0, .876), (.36, .36, .03), math.pi / 4, "M_SealGlow", .004, 0, R)
    for i in range(8): a = math.pi * (i + .5) / 4; bx(b, .385 * math.cos(a), .385 * math.sin(a), .45, .16, .03, .34, STONE, .01, .6, rot=a + math.pi / 2)
    join(b, "TI_Altar")


def console():
    """28 May: dispetçer pultu - maili panel, düymələr, rıçaqlar, relslərin işıqlı sxemi. Mərkəzi yerdə, üzü +y."""
    b = Buf("TI_Console"); P = "M_LockerPaint"; bx(b, 0, 0, .06, 2.3, .8, .12, IRON, .02, .7); bx(b, 0, 0, .46, 2.2, .7, .7, P, .02, .5); [bx(b, x, .36, .45, .66, .02, .5, P, .01, .35) for x in (-.72, 0, .72)]; [bx(b, x + .24, .375, .45, .03, .02, .12, COP, .008) for x in (-.72, 0, .72)]
    b.poly([(1.1, .42, .84), (-1.1, .42, .84), (-1.1, -.12, 1.04), (1.1, -.12, 1.04)], IRON, (0, .3, 1, 0)); b.poly([(1.1, .42, .78), (-1.1, .42, .78), (-1.1, .42, .84), (1.1, .42, .84)], IRON, (0, .5, 1, 0)); [b.poly(q if s > 0 else q[::-1], IRON, (0, .5, 1, 0)) for s, q in ((1, [(1.1, .42, .78), (1.1, .42, .84), (1.1, -.12, 1.04), (1.1, -.12, .78)][::-1]), (-1, [(-1.1, .42, .78), (-1.1, .42, .84), (-1.1, -.12, 1.04), (-1.1, -.12, .78)][::-1]))]
    S = lambda y: .84 + (.42 - y) * .2 / .54
    for i in range(12):
        for j in range(3): x, y = -.98 + .11 * i, .34 - .09 * j; bx(b, x, y, S(y) + .012, .05, .05, .03, R.choice(("M_TownNar", "M_TownWhite", "M_TownYellow", "M_TownGreenLit", COP)), .01, 0)
    for i in range(4): x = .48 + .17 * i; bar(b, (x, .2, S(.2)), (x + R.uniform(-.03, .03), .12, S(.2) + .22), .018, .018, COP); block(b, (x, .115, S(.2) + .24), (.05, .05, .06), 0, "M_TownNar", .02, 0, R)
    bx(b, 0, -.24, 1.42, 2.2, .2, .82, P, .02, .45); quad(b, -1.0, 1.0, 1.1, 1.74, -.135, "M_TownBlack")
    for z, m in ((1.26, "M_TownGreenLit"), (1.42, "M_TownAmber"), (1.58, "M_SealGlow")): bar(b, (-.92, -.13, z), (.92, -.13, z), .008, .022, m); [bar(b, (x, -.13, z), (x + .14, -.13, z + .16), .008, .018, m) for x in (-.6, .1) if z < 1.5]; [bx(b, x, -.125, z, .04, .012, .04, "M_TownWhite", .01, 0) for x in (-.8, -.3, .3, .75)]
    bx(b, 0, -.24, 1.88, .5, .16, .1, IRON, .015); join(b, "TI_Console", text("DİSPETÇER", (0, -.13, 1.68), math.pi, .09, "M_TownText", 0))


def battery():
    """28 May: akkumulyator şkafı - üç banka, mis şinlər, ölçü cihazı. Arxası divarda, üzü +y."""
    b = Buf("TI_Battery"); Y = .4; bx(b, 0, Y, .06, 1.12, .66, .12, IRON, .02, .7); [bx(b, s * .52, Y, .72, .05, .6, 1.25, "M_GenPaint", .012, .5) for s in (-1, 1)]; bx(b, 0, .12, .72, 1.04, .04, 1.25, "M_GenPaint", .01, .5); bx(b, 0, Y, 1.37, 1.14, .68, .07, "M_GenPaint", .015, .4)
    for k, z in enumerate((.14, .62)):
        bx(b, 0, Y, z, 1.0, .56, .03, IRON, .005, .5)
        for i in range(3): x = -.32 + .32 * i; bx(b, x, Y + .04, z + .19, .27, .4, .33, "M_TownBlack", .02, .4); bx(b, x, Y + .25, z + .17, .2, .012, .12, "M_TownOrange" if (i + k) % 2 else "M_TownWhite", .004, .4); [cyl(b, (x + s * .07, Y + .1, z + .35), (x + s * .07, Y + .1, z + .4), .025, COP, 8) for s in (-1, 1)]
        bar(b, (-.38, Y + .1, z + .4), (.38, Y + .1, z + .4), .03, .015, COP)
    bx(b, 0, .66, 1.2, 1.0, .04, .24, IRON, .012, .4); quad(b, -.14, .14, 1.12, 1.29, .69, "M_SealGlow"); [cyl(b, (x, .68, 1.2), (x, .7, 1.2), .055, "M_TownWhite", 12) for x in (-.33, .33)]; [bar(b, (x, .705, 1.2), (x + .03, .705, 1.24), .004, .008, "M_TownNar") for x in (-.33, .33)]
    for s in (-1, 1): tube(b, [(s * .3, .5, 1.02), (s * .45, .74, .7), (s * .5, .82, .2), (s * .62, 1.0, .03), (s * .9, 1.15, .03)], .024, "M_TownDark", 6)
    join(b, "TI_Battery")


def train():
    """Son Qatar: elektrovoz (18 m) və vaqon (23 m). Mərkəzi (0, 0), relsin üstü z = 0, üzü +x."""
    import rail; b = Buf("TI_Loco"); rail.loco(b, Frame((-8.4, -1.5), (8.0, -1.5)), rnd=random.Random(5)); b.build(); b = Buf("TI_Wagon"); rail.wagon(b, Frame((-11.5, -1.45), (11.5, -1.45)), rnd=random.Random(6), lit=.8); b.build()


def electric():
    """28 May: paylayıcı lövhə (ikinci yolun obyekti), divar izolyatoru, qaz klapanı."""
    b = Buf("TI_Switchboard"); Y = .4; P = "M_LockerPaint"; f = .7; bx(b, 0, Y, .06, 1.7, .62, .12, IRON, .02, .7); bx(b, 0, Y, 1.0, 1.64, .56, 1.76, P, .02, .5); bx(b, 0, Y, 1.9, 1.74, .64, .07, IRON, .015, .5)
    bx(b, 0, f - .01, 1.02, 1.5, .03, 1.5, IRON, .01, .6); bx(b, 0, f + .01, 1.16, 1.36, .02, .74, "M_TownTrim", .01, .35)                # mərmər lövhə
    for x in (-.45, 0, .45):
        for z in (.94, 1.36): bx(b, x, f + .04, z, .2, .05, .06, COP, .01, .3); [bx(b, x + s * .06, f + .075, z, .025, .05, .09, COP, .006, .3) for s in (-1, 1)]
        a = .13 if x else -.02; [bar(b, (x + s * .06, f + .06, .95), (x + s * .06, f + .06 + a, 1.38), .014, .05, COP) for s in (-1, 1)]; cyl(b, (x - .09, f + .06 + a, 1.4), (x + .09, f + .06 + a, 1.4), .014, COP, 8); cyl(b, (x, f + .06 + a, 1.4), (x, f + .1 + a * 1.25, 1.54), .022, "M_TownBoard", 10)
        cyl(b, (x, f, 1.68), (x, f + .035, 1.68), .1, IRON, 18); cyl(b, (x, f + .035, 1.68), (x, f + .04, 1.68), .085, "M_TownWhite", 18); bar(b, (x, f + .045, 1.65), (x + .035, f + .045, 1.735), .004, .008, "M_TownNar")
        lathe(b, x, Y, 1.93, [(.05, 0), (.09, .01), (.09, .03), (.05, .04), (.08, .06), (.08, .08), (.04, .09), (.03, .12)], "M_TownWhite", 10)
    for i in range(6): bx(b, -.55 + .22 * i, f + .02, .56, .1, .05, .2, "M_TownBlack", .012, .3); bx(b, -.55 + .22 * i, f + .05, .6 if i % 3 else .53, .03, .03, .06, "M_TownNar" if i % 2 else "M_TownWhite", .006, .1)
    for x in (-.7, .7): bx(b, x, f + .015, 1.0, .03, .03, 1.4, COP, .005, .4)
    rivets(b, [(x, z) for x in (-.72, .72) for z in (.32, .8, 1.3, 1.72)], f + .015, .014); join(b, "TI_Switchboard", text("TƏHLÜKƏ! 10 000 V", (0, f + .012, .37), math.pi, .11, "M_TownYellow", .002))
    b = Buf("TI_Insulator"); bx(b, 0, .025, 2.12, .16, .05, .34, IRON, .015, .5); bar(b, (0, .04, 2.12), (0, .34, 2.12), .05, .05, IRON); bar(b, (0, .04, 1.98), (0, .28, 2.11), .03, .03, IRON); lathe(b, 0, .3, 2.13, [(.03, 0), (.05, .02), (.13, .05), (.13, .07), (.06, .09), (.115, .13), (.115, .15), (.055, .17), (.1, .21), (.1, .23), (.05, .25), (.08, .29), (.08, .31), (.035, .33), (.03, .37)], "M_TownWhite", 14); cyl(b, (0, .3, 2.49), (0, .3, 2.53), .045, COP, 10); tube(b, [(0, .3, 2.5), (.1, .2, 2.55), (.28, .06, 2.5), (.5, .03, 2.52)], .012, COP, 5); join(b, "TI_Insulator")
    b = Buf("TI_GasValve"); bx(b, 0, .03, 1.38, .46, .05, .62, "M_TownIron", .015, .5); bx(b, 0, .058, 1.6, .38, .012, .1, "M_TownYellow", .005, .3); rivets(b, [(x, z) for x in (-.19, .19) for z in (1.12, 1.64)], .06, .014, COP); cyl(b, (.05, .1, 0), (.05, .1, 1.2), .035, "M_TownBoard", 10, .5); [cyl(b, (.05, .1, z), (.05, .1, z + .07), .055, IRON, 10) for z in (.12, .62, 1.1)]; block(b, (.05, .1, 1.28), (.15, .13, .16), 0, COP, .03, 0, R); cyl(b, (.05, .12, 1.3), (.05, .24, 1.3), .016, COP, 8)
    ring(b, (.05, .23, 1.3), .13, .016, (0, 1, 0), "M_TownNar", 18); [bar(b, (.05, .23, 1.3), (.05 + .13 * math.cos(a), .23, 1.3 + .13 * math.sin(a)), .016, .016, "M_TownNar") for a in (.5, 2.07, 3.64, 5.21)]; join(b, "TI_GasValve", text("QAZ", (0, .066, 1.6), math.pi, .075, "M_TownDark", 0))


def build(): console(); battery(); train(); electric(); altar(); perk(); box(); pap(); bench(); locker(); bank(); chests(); seal(); small(); r = lion(); generator(); return r


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True); a = sys.argv[1:]; e, s = build(); print("lion", e, s); bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(a[0])); n = 0
    for o in bpy.data.objects:
        if o.type == 'MESH': o.data.calc_loop_triangles(); print(f"  {o.name}: {len(o.data.loop_triangles)}")
    if "--export" in a:
        for m in list(bpy.data.materials):
            if m.users and not m.name.startswith(("M_", "TP_")): m.name = "TP_" + m.name.replace(".", "_")
        h = bpy.data.objects["TI_LionHead"]; h.scale = (s, s, s); h.rotation_euler = (0, 0, math.pi); h.location = (0, 0, 0); bpy.ops.object.select_all(action='DESELECT'); h.select_set(True); bpy.context.view_layer.objects.active = h; bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        bpy.ops.object.select_all(action='SELECT'); bpy.ops.export_scene.fbx(filepath=a[a.index("--export") + 1], use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', bake_space_transform=True, object_types={'MESH'}, mesh_smooth_type='OFF', colors_type='LINEAR', path_mode='STRIP', embed_textures=False, add_leaf_bones=False, use_tspace=False)
        print("materiallar:", sorted({m.name for o in bpy.data.objects for m in o.data.materials}))
    if "--sheet" in a:                                                      # vərəq: hamısı yan-yana
        X = {"TI_Console": (-2.6, 0), "TI_Battery": (-2.6, 2.4), "TI_Switchboard": (-4.8, 1.0), "TI_Insulator": (-1.4, 5), "TI_GasValve": (-.4, 5), "TI_Loco": (0, 60), "TI_Wagon": (0, 70), "TI_Perk": (0, 0), "TI_Box": (1.9, 0), "TI_BoxLid": (1.9, 0, 0, .1, .82), "TI_Pap": (4.0, 0), "TI_Bench": (6.1, 0), "TI_Locker": (7.9, 0), "TI_LockerDoor": (7.4, 0, .0, .58, 1.05), "TI_Bank": (9.7, 0), "TI_Chest": (0, 3), "TI_Reward": (1.6, 3), "TI_RewardLid": (1.6, 3, 0, .1, .82), "TI_RewardBoard": (1.6, 3), "TI_Seal": (3.2, 3), "TI_Torch": (4.3, 3), "TI_TorchPlaque": (4.3, 3), "TI_Hearth": (5.5, 3), "TI_AxeStand": (7.2, 3), "TI_Fizz": (8.6, 3), "TI_TrapPanel": (9.6, 3), "TI_TrapPost": (10.3, 3), "TI_LionRim": (3.0, 6), "TI_LionHead": (3.0, 6), "TI_Generator": (5.6, 6)}
        for k, v in X.items(): o = bpy.data.objects[k]; o.location = (-v[0], -v[1] * 1.0 + (v[3] if len(v) > 3 else 0), v[4] if len(v) > 4 else 0)
        h = bpy.data.objects["TI_LionHead"]; h.scale = (s, s, s); h.location = (-3.0, -6 + .1, 1.75); h.rotation_euler = (0, 0, math.pi)
        g = Buf("Floor"); g.poly([(4, 6, 0), (-14, 6, 0), (-14, -9, 0), (4, -9, 0)][::-1], "M_TownGround", (0, .4, 1, 0)); g.build(); [bpy.data.materials.get(q) or bpy.data.materials.new(q) for q in ("M_PerkGlow",)]
        for n, c, em in (("M_PerkBody", (.35, .03, .03), 0), ("M_PerkGlow", (1, .35, .2), 2.2), ("M_BoxGlow", (.3, .6, 1), 3), ("M_UpgradeGlow", (.55, .2, 1), 4), ("M_SealGlow", (.25, .55, 1), 3), ("M_LockerPaint", (.12, .17, .14), 0), ("M_GenPaint", (.42, .26, .05), 0)):
            m = bpy.data.materials.get(n) or bpy.data.materials.new(n); m.use_nodes = True; p = m.node_tree.nodes["Principled BSDF"]; p.inputs["Base Color"].default_value = (*c, 1); p.inputs["Emission Color"].default_value = (*c, 1); p.inputs["Emission Strength"].default_value = em; p.inputs["Roughness"].default_value = .45
        preview.setup(); w = bpy.data.worlds.new("W"); bpy.context.scene.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.25, .28, .34, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .7
        l = bpy.data.lights.new("S", 'SUN'); l.energy = 2.6; l.color = (1, .9, .75); q = bpy.data.objects.new("S", l); q.rotation_euler = (-.75, .35, 0); bpy.context.scene.collection.objects.link(q)
        preview.render(a[a.index("--sheet") + 1], (-3.4, 8.8, 4.2), (-3.4, -2.2, .7), 78, 1600, 900, 40, 0)
