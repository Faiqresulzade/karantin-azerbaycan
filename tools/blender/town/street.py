"""Əsas küçə (təsdiqlənmiş nümunə küçədən): İçərişəhər xəritəsinin 2-ci zonası. icheri.py tərəfindən çağırılır.
   Nümunədən fərqi: yer düzdür, zombi pəncərələri, avtomat yerləri, kolliziya və dağılmış evin içindən keçid var."""
import math, random, bpy
from mathutils import Vector as V
from kit import *
from play import *


def left_1():
    """Sol, 1: iki mərtəbəli daş ev, küçəyə çıxan şüşəbənd, dəmir jalüzlü dükan."""
    b = Buf("House_L1"); x = -3.0; H = 7.4; f = Frame((x, -8), (x, 6.6)); r = random.Random(1)
    O = [dict(u=1.2, w=1.3, v=.3, h=1.6), dict(u=4.3, w=1.15, v=1.05, h=1.5), dict(u=6.4, w=1.3, v=0.05, h=2.55, arch=0.65), dict(u=9.3, w=3.1, v=0.05, h=2.6),
         dict(u=1.4, w=1.0, v=4.3, h=1.7, arch=0.5), dict(u=4.2, w=1.0, v=4.3, h=1.7, arch=0.5), dict(u=8.6, w=1.4, v=3.6, h=2.4), dict(u=11.4, w=1.4, v=3.6, h=2.4)]
    wall(b, f, H, O, plaster=0.35, seed=3); g = Frame((x, 6.6), (x - 9, 6.6)); wall(b, g, H, [dict(u=2.2, w=1.0, v=4.2, h=1.6)], plaster=0.15, seed=4)
    for o in O[:3] + O[4:6]: surround(b, f, o, rnd=r, sill=o['v'] > 0.5)
    window(b, f, O[1], rnd=r, kind="boards"); window(b, f, O[4], rnd=r, kind="shutters", lit=False); window(b, f, O[5], rnd=r, kind="shutters", broken=0.9)
    surround(b, f, O[3], rnd=r, w=0.26, sill=False)
    for o in O: dark_box(b, f, o)
    sweep(b, f, 0, PLINTH, rnd=r, u0=0, u1=6.1); sweep(b, f, 0, PLINTH, rnd=r, u0=8.0, u1=9.0); sweep(b, f, 0, PLINTH, rnd=r, u0=12.7); sweep(b, f, 3.12, BELT, rnd=r); sweep(b, f, H - 0.36, CORNICE, rnd=r); sweep(b, g, H - 0.36, CORNICE, rnd=r)
    quoins(b, x, 6.6, H - 0.36, math.pi / 1, r); sushebend(b, f, 7.9, 3.55, 5.5, 2.55, 1.35, r, lit=False)
    b.poly([(x + .3, -8, H), (x + .3, 6.9, H), (x - 9, 6.9, H + .1), (x - 9, -8, H + .1)][::1], "M_TownTar", (0, .4, 1, 0)); block(b, (x - 1.6, 3.6, H + 0.7), (0.8, 0.6, 1.5), 0, "M_TownCore", 0.03, 0.02, r)
    awning(b, f, 9.0, 3.02, 3.7, 1.35, r)
    b.build(); zwin(f, 1.85, 2); fcol(f, H); fcol(g, H); put('I_Wall_simsek', f, 3.35); put('I_Perk_03', f, 13.55); pool(2, f, 8.35, 8.9)
    prop("rollershutter_door", (x - 0.2, 2.15, 0.02), math.pi / 2, 1.0, keep="graffiti"); prop("rollershutter_door", (x - 0.2, 3.35, 0.02), math.pi / 2, 1.0, drop=("graffiti",)); prop("street_lamp_02", (x + 0.42, -0.95, 3.3), math.pi / 2, 1.0, tris=2500); lamp((x + 0.62, -0.95, 4.35), 90)
    prop("exterior_aircon_unit", (x + 0.24, -4.6, 3.45), math.pi / 2, keep="rusted", tris=1800)


def left_gap():
    """İki evin arasında tağ: altından dəmir darvazalı dalan (zombi girişi)."""
    b = Buf("Arch_L"); r = random.Random(2); f = Frame((-3.35, 6.6), (-3.35, 10.2)); o = dict(u=0.55, w=2.5, v=0.0, h=3.3, arch=1.25)
    wall(b, f, 5.0, [o], t=0.8, plaster=0.1, seed=11, top=lambda u: 4.9 - 0.5 * math.sin(u * 2)); surround(b, f, o, rnd=r, w=0.28, sill=False)
    k = Frame((-9.9, 10.2), (-3.6, 10.2)); wall(b, k, 5.6, [dict(u=2.6, w=1, v=1.2, h=1.4)], plaster=0.0, seed=12)
    b.build(); fcol(f, 5, [(.55, 2.5, 2.9)], .8); fcol(k, 5.6); pool(4, k, .6, 2.1); pool(4, k, 4.2, 5.7); prop("large_iron_gate", (-4.95, 7.2, 0.0), .12, 0.98, tris=3000, drop=("bolt",)); prop("trashbag", (-4.9, 7.6), 0.4); prop("trashbag", (-5.3, 8.1), 2.1, 0.9); prop("metal_trash_can", (-5.2, 9.5), 0.6, keep="metal_trash_can", tris=1600)
    fire((-9.2, 7.4, 0.1), .9)


def left_ruin():
    """Sol, 2: mərmi dəymiş ev - fasadın yarısı uçub, mərtəbələr, taxta tirlər, içəridə yanğın."""
    b = Buf("Ruin_L2"); r = random.Random(3); x = -2.9; f = Frame((x, 10.2), (x, 20.4)); H = 8.6
    top = lambda u: 8.6 - 5.4 * sstep(1.9, 3.6, u) * sstep(9.7, 7.4, u) - 1.6 * sstep(4.0, 5.2, u) * sstep(7.6, 6.0, u)
    O = [dict(u=0.75, w=1.0, v=4.4, h=1.7, arch=0.5), dict(u=0.7, w=1.05, v=1.0, h=1.6), dict(u=8.6, w=1.0, v=1.0, h=1.6), dict(u=8.7, w=0.95, v=4.4, h=1.7, arch=0.5)]
    wall(b, f, H, O, top=top, holes=[(5.3, 1.2, 1.75, 2.3)], plaster=0.55, seed=21, soot=[(1.3, 6.0, 1.2), (9.1, 6.0, 1.2)]); 
    for o in O: surround(b, f, o, rnd=r)
    window(b, f, O[1], rnd=r, kind="grille"); window(b, f, O[0], rnd=r, broken=1.0); window(b, f, O[3], rnd=r, broken=1.0); window(b, f, O[2], rnd=r, kind="boards")
    sweep(b, f, 0, PLINTH, rnd=r, u1=3.0); sweep(b, f, 0, PLINTH, rnd=r, u0=7.6); sweep(b, f, 3.35, BELT, rnd=r, top=top); sweep(b, f, H - 0.36, CORNICE, rnd=r, top=lambda u: 99 if top(u) > 8.3 else 0, miss=0.1)
    s = Frame((x - 7, 10.2), (x, 10.2)); wall(b, s, H, t=0.45, top=lambda u: 5 + 3.4 * sstep(3, 6.5, u), plaster=0.1, seed=22, mat="M_TownWall"); e = Frame((x, 20.4), (x - 7, 20.4)); wall(b, e, H, top=lambda u: 8.4 - 3.5 * sstep(1, 5, u), plaster=0.2, seed=23)
    w = Frame((x - 6.6, 10.4), (x - 6.6, 20.2)); wall(b, w, H, [dict(u=2.2, w=1.6, v=0, h=2.5), dict(u=6, w=1.1, v=4.3, h=1.6), dict(u=2.2, w=1.1, v=4.3, h=1.6)], mat="M_TownPlasterIn", back="M_TownWall", top=lambda u: 7.4 - 3 * sstep(4, 8, u), plaster=0.9, seed=24, soot=[(6.5, 4.6, 2.5)])
    qz = 3.3                                                                # ikinci mərtəbənin döşəməsi: kənarı sınıq
    for i in range(24):
        y = 10.5 + i * 0.41; edge = x - 0.55 - 3.9 * sstep(12.2, 13.7, y) * sstep(19.8, 17.8, y) + r.uniform(-0.35, 0.35)
        beam(b, (x - 6.6, y, qz + 0.02), (edge, y, qz + 0.02 - 0.12 * r.random()), 0.39, 0.05, "M_TownWood", (0, 0.5, 1, 0.35 * r.random()), r)
        if i % 2 == 0: beam(b, (x - 6.6, y, qz - 0.16), (edge + r.uniform(-0.2, 0.7), y, qz - 0.16 - 0.35 * r.random() * sstep(13, 15, y)), 0.14, 0.2, "M_TownWood", (0, 0.6, 1, 0.5 * r.random()), r)
    for i in range(7):                                                      # dam tirləri (yanıb)
        y = 10.9 + i * 1.5; k = sstep(12, 14, y) * sstep(20.5, 18, y); beam(b, (x - 6.7, y, 7.5), (x + 0.1 - 3.6 * k * r.uniform(0.6, 1.2), y + r.uniform(-0.2, 0.2), 8.0 - 1.6 * k * r.random()), 0.16, 0.2, "M_TownWood", (0, 0.6, 1, 0.85), r)
    beam(b, (x - 5.0, 17.6, 5.6), (x + 1.4, 18.3, 0.5), 0.18, 0.22, "M_TownWood", (0, 0.5, 1, 0.9), r); beam(b, (x - 3.5, 19.2, 3.4), (x + 0.7, 18.6, 0.7), 0.16, 0.2, "M_TownWood", (0, 0.5, 1, 0.8), r)
    quoins(b, x, 10.2, 8.1, math.pi / 2, r); quoins(b, x, 20.4, 8.1, math.pi, r); b.build(); fcol(f, H, [(3.4, 3.8, 9)]); fcol(s, H); fcol(e, H); fcol(w, H, [(2.2, 1.6, 2.5)]); pool(2, w, .5, 1.8); pool(2, w, 4.6, 7.2)
    d = Buf("Rubble_L2"); hr = rubble(d, x - 0.9, 15.4, 3.4, 3.1, 1.75, r, gz, 95, 5, peak=(-0.25, 0), burn=0.7)
    d.poly([(x - 6.6, 10.4, 0.03), (x, 10.4, 0.03), (x, 20.2, 0.03), (x - 6.6, 20.2, 0.03)], "M_TownRubble", (0, 0.5, 1, 0.3)); d.build(); RUBS.append((hr, x - 0.9, 15.4, 3.4, 3.1))
    prop("old_bed_frame", (x - 4.6, 11.7, qz + 0.06), 0.1, tris=3500); prop("wooden_bookshelf_worn", (x - 6.1, 18.9, qz + 0.06), math.pi / 2, tris=1500)
    fire((x - 5.2, 18.6, 0.4), 1.9); fire((x - 5.6, 14.2, qz + 0.1), 1.5); fire((x + 0.3, 18.6, 0.5), 0.7)


def right_1():
    """Sağ, 1: üçmərtəbəli suvaqlı ev, çayxana (işıqlı), daş balkon."""
    b = Buf("House_R1"); r = random.Random(4); x = 3.0; H = 10.2; f = Frame((x, 8.4), (x, -8)); m = "M_TownWallB"
    O = [dict(u=1.3, w=2.3, v=0.35, h=2.45, arch=0.75), dict(u=4.4, w=1.25, v=0.05, h=2.85, arch=0.62), dict(u=6.5, w=2.3, v=0.35, h=2.45, arch=0.75), dict(u=11.35, w=1.3, v=.3, h=1.6), dict(u=14.2, w=1.1, v=1.0, h=1.5),
         dict(u=1.5, w=1.1, v=4.5, h=1.9, arch=0.55), dict(u=4.35, w=1.3, v=3.92, h=2.6, arch=0.6), dict(u=7.4, w=1.1, v=4.5, h=1.9, arch=0.55), dict(u=11.3, w=1.1, v=4.5, h=1.9, arch=0.55), dict(u=14.1, w=1.1, v=4.5, h=1.9, arch=0.55),
         dict(u=1.55, w=1.0, v=7.6, h=1.5), dict(u=4.5, w=1.0, v=7.6, h=1.5), dict(u=7.45, w=1.0, v=7.6, h=1.5), dict(u=11.35, w=1.0, v=7.6, h=1.5)]
    wall(b, f, H, O, mat=m, plaster=0.68, seed=31, soot=[(7.95, 9.0, 1.1)], holes=[(9.9, 8.9, 0.75, 0.6)]); g = Frame((x + 9, 8.4), (x, 8.4)); wall(b, g, H, [dict(u=5.6, w=1, v=4.5, h=1.7), dict(u=2.5, w=1, v=7.4, h=1.5)], mat=m, plaster=0.5, seed=32)
    K = ["frame", None, "frame", None, "grille", "shutters", "shutters", "shutters", "shutters", "frame", "frame", "boards", "hole", "frame"]
    for i, (o, k) in enumerate(zip(O, K)):
        surround(b, f, o, rnd=r, sill=o['v'] > 0.2 and i != 6, w=0.22)
        if k: window(b, f, o, rnd=r, kind=k, broken=0.75 if i in (0, 2) else 0.5, lit=i == 9)
        if i not in (0, 1, 2): dark_box(b, f, o)
    sweep(b, f, 0, PLINTH, rnd=r, u0=5.9, u1=16.4); sweep(b, f, 0, PLINTH, rnd=r, u0=0, u1=4.1); sweep(b, f, 3.5, BELT, rnd=r); sweep(b, f, 7.0, BELT, rnd=r); sweep(b, f, H - 0.36, CORNICE, rnd=r, miss=0.06); sweep(b, g, H - 0.36, CORNICE, rnd=r)
    quoins(b, x, 8.4, H - 0.36, -math.pi / 2, r); balcony(b, f, 3.3, 3.85, 3.4, 1.15, r)
    # çayxananın içi
    I = "M_TownPlasterIn"; X0, X1, Y0, Y1 = x + 0.5, x + 5.2, -1.2, 8.0
    b.poly([(X0, Y0, 0.12), (X1, Y0, 0.12), (X1, Y1, 0.12), (X0, Y1, 0.12)], "M_TownWood", (0, 0.5, 1, 0)); b.poly([(X0, Y1, 3.3), (X1, Y1, 3.3), (X1, Y0, 3.3), (X0, Y0, 3.3)], I, (1, 0.5, 1, 0))
    wall(b, Frame((X1, Y1), (X1, Y0)), 3.2, mat=I, back=None, plaster=0.9, seed=33, t=0.05); wall(b, Frame((X0, Y1), (X1, Y1)), 3.2, mat=I, back=None, plaster=.9, seed=34, t=0.05); wall(b, Frame((X1, Y0), (X0, Y0)), 3.2, mat=I, back=None, plaster=.9, seed=35, t=.05)
    b.poly([(x - .3, 8.7, H), (x - .3, -8, H), (x + 9, -8, H + .1), (x + 9, 8.7, H + .1)][::-1], "M_TownTar", (0, .4, 1, 0)); b.build(); sign(f, 7.95, 2.98); teahouse_play(f, X0, X1, Y0, Y1)
    for (px, py, a) in ((x + 1.7, 6.0, 0.3), (x + 2.1, 1.0, 1.2)): prop("WoodenTable_01", (px, py, 0.13), a, 0.85); prop("tea_set_01", (px, py, 0.62), a, 1.0, tris=2500)
    for (px, py, a) in ((x + 1.6, 7.0, 3.3), (x + 2.6, 5.4, 1.2), (x + 1.4, 2.0, 0.2)): prop("plastic_monobloc_chair_01", (px, py, 0.13), a, tris=900)
    prop("wooden_bookshelf_worn", (X1 - 0.35, 3.4, 0.13), -math.pi / 2, tris=1500); prop("television_02", (X1 - 0.35, 5.2, 0.9), -math.pi / 2); lamp((x + 2.6, 3.4, 2.75), 260); lamp((x + 0.9, 5.9, 2.5), 60); lamp((x - 0.45, 0.5, 3.75), 70)
    prop("exterior_aircon_unit", (x - 0.24, -4.9, 6.7), -math.pi / 2, keep="rusted", tris=1800)


def sign(f, u, v):
    """ÇAYXANA lövhəsi: dəmir çərçivə, işıqlı hərflər."""
    b = Buf("Sign"); beam(b, f.at(u - 1.3, v + 0.3, 0.1), f.at(u + 1.3, v + 0.3, 0.1), 0.06, 0.56, "M_TownIron", (0, 0.5, 1, 0), R); b.build()
    c = bpy.data.curves.new("SignText", 'FONT'); c.body = "ÇAYXANA"; c.size = 0.43; c.extrude = 0.02; c.align_x = 'CENTER'; c.align_y = 'CENTER'; o = bpy.data.objects.new("SignText", c); bpy.context.scene.collection.objects.link(o)
    p = f.at(u, v + 0.3, 0.15); o.location = p; o.rotation_euler = (math.pi / 2, 0, f.rot + math.pi * 0); o.data.materials.append(bpy.data.materials.get("M_TownSign") or bpy.data.materials.new("M_TownSign"))
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.convert(target='MESH')


def right_yard():
    """Sağ, 2: həyət divarı, köhnə taxta darvaza, arxada qurumuş ağac."""
    b = Buf("Yard_R2"); r = random.Random(5); f = Frame((3.35, 13.6), (3.0, 8.4)); o = dict(u=1.6, w=2.0, v=0.0, h=2.95, arch=0.75)
    wall(b, f, 4.0, [o], t=0.55, plaster=0.25, seed=41, top=lambda u: 3.9 - 0.9 * sstep(3.6, 5.0, u) + 0.2 * math.sin(u * 3), mat="M_TownWallC"); surround(b, f, o, rnd=r, w=0.3, sill=False); sweep(b, f, 0, PLINTH, u1=1.2, rnd=r); sweep(b, f, 0, PLINTH, u0=4.0, rnd=r)
    b.build(); fcol(f, 4, t=.55); pool(2, f, .3, 1.2); p = f.at(2.6, 0.0, -0.3); prop("large_castle_door", (p.x, p.y, 0.02), f.rot, 0.97, tris=3500); prop("dead_quiver_trunk", (5.4, 11.4, 0), 0.3, 2.6, tris=2500); prop("wooden_crate_01", (2.35, 8.95), 1.3, 1.1, tris=1200); prop("cardboard_box_01", (2.4, 8.95, 0.42), 0.3, 1.0, tris=700)


def right_corner():
    """Dönmədəki bina: küçənin ilk hissəsində düz qarşıda görünür (fokus). İkinci mərtəbədə yanğın."""
    b = Buf("House_R3"); r = random.Random(6); m = "M_TownWallC"; H = 9.4
    A, B, C = (0.9, 24.4), (0.9, 24.4), None
    f = Frame((-2.9, 25.2), (1.6, 27.2)); k = Frame((1.6, 27.2), (1.6, 40))                   # sol tərəf (döngənin xarici divarı)
    O = [dict(u=1.8, w=1.2, v=0.0, h=2.7, arch=0.6), dict(u=0.7, w=1.0, v=4.3, h=1.7, arch=0.5), dict(u=3.0, w=1.0, v=4.3, h=1.7, arch=0.5)]
    wall(b, f, H, O, mat=m, plaster=0.55, seed=51, soot=[(1.2, 6.0, 1.3), (3.5, 6.0, 1.3)]); P = [dict(u=1.2, w=1.3, v=.3, h=1.6), dict(u=4.8, w=1.2, v=0.0, h=2.6, arch=0.6), dict(u=8, w=1.1, v=1, h=1.5), dict(u=1.6, w=1.1, v=4.3, h=1.7, arch=.5), dict(u=8, w=1.1, v=4.3, h=1.7, arch=.5)]
    wall(b, k, H, P, mat=m, plaster=0.45, seed=52)
    for i, o in enumerate(O): surround(b, f, o, rnd=r, sill=i > 0)
    for i, o in enumerate(P): surround(b, k, o, rnd=r, sill=i != 1); dark_box(b, k, o)
    window(b, f, O[1], rnd=r, broken=1); window(b, f, O[2], rnd=r, broken=1); window(b, k, P[2], rnd=r, kind="boards"); window(b, k, P[3], rnd=r, kind="shutters"); window(b, k, P[4], rnd=r, kind="shutters"); dark_box(b, f, O[0])
    q = f.at(2.4, 0, -0.35); quoins(b, 1.6, 27.2, H - .36, math.pi / 2 + .2, r)
    for g in (f, k): sweep(b, g, 3.3, BELT, rnd=r); sweep(b, g, H - 0.36, CORNICE, rnd=r, miss=.08)
    sweep(b, f, 0, PLINTH, u1=1.4, rnd=r); sweep(b, f, 0, PLINTH, u0=3.4, rnd=r); sweep(b, k, 0, PLINTH, u1=4.4, rnd=r); sushebend(b, k, 4.0, 3.6, 3.0, 2.5, 1.2, r)
    # sol evlə arası bağlayan divar
    wall(b, Frame((-2.9, 20.4), (-2.9, 25.2)), 6.2, [dict(u=1.2, w=1.2, v=1.1, h=1.5)], mat="M_TownWall", plaster=0.2, seed=53, top=lambda u: 6 - 0.8 * sstep(2, 4, u)); b.build()
    c = Frame((-2.9, 20.4), (-2.9, 25.2)); fcol(c, 6); fcol(f, H); fcol(k, H); zwin(k, 1.85, 2); put('I_Wall_bowie', c, 3.7); put('I_Chest_1', f, 3.95); put('BankTerminal', k, 3.72); put('I_Bench_2', k, 7.05); put('I_Perk_05', k, 9.85); put('I_Wall_abseron12', k, 11.6); pool(2, f, .3, 1.5)
    fire((f.at(1.2, 4.6, -0.9)), 1.2); fire((f.at(3.5, 4.6, -0.9)), 1.2)


def right_2():
    """Sağ, 3: döngənin içəri tərəfi - iki mərtəbəli daş ev, künc balkonu."""
    b = Buf("House_R4"); r = random.Random(8); H = 7.8; p = (3.35, 13.6), (6.9, 21.6), (6.9, 40)
    q = Frame(p[0], (9.5, 13.6)); f = Frame(p[1], p[0]); k = Frame((6.9, 28.6), p[1]); wall(b, q, H, plaster=.3, seed=60)
    O = [dict(u=1.0, w=1.3, v=.3, h=1.6), dict(u=3.6, w=1.7, v=0.0, h=2.7, arch=0.8), dict(u=6.7, w=1.05, v=1.0, h=1.5), dict(u=1.2, w=1.0, v=4.2, h=1.7, arch=.5), dict(u=3.9, w=1.2, v=3.75, h=2.3, arch=.55), dict(u=6.7, w=1.0, v=4.2, h=1.7, arch=.5)]
    wall(b, f, H, O, plaster=0.12, seed=61); K = [dict(u=1.3 + 3.2 * i, w=1.05, v=v, h=1.6) for i in range(2) for v in (1.0, 4.3)]; wall(b, k, H, K, plaster=0.4, seed=62)
    T = [None, None, "grille", "shutters", "shutters", "frame"]
    for o, t in zip(O, T):
        surround(b, f, o, rnd=r, sill=o['v'] > .5 and o['w'] < 1.1); dark_box(b, f, o)
        if t: window(b, f, o, rnd=r, kind=t)
    for i, o in enumerate(K): surround(b, k, o, rnd=r); dark_box(b, k, o); window(b, k, o, rnd=r, kind=r.choice(["shutters", "frame", "boards", "grille"]))
    balcony(b, f, 3.0, 3.7, 3.0, 1.05, r); quoins(b, *p[0], H - .36, math.pi / 2 - .0 - math.pi / 2, r)
    for g in (f, k, q): sweep(b, g, H - .36, CORNICE, rnd=r, miss=.05); sweep(b, g, 3.25, BELT, rnd=r)
    sweep(b, f, 0, PLINTH, u1=3.2, rnd=r); sweep(b, f, 0, PLINTH, u0=5.7, rnd=r); sweep(b, k, 0, PLINTH, rnd=r); b.build(); fcol(q, H); fcol(f, H); fcol(k, H); zwin(f, 1.65, 2); put('I_Perk_06', f, 2.95); put('LionHead_1', f, 6.0); put('I_Box_1', k, 3.42); put('I_Wall_claymore', k, 6.25)
    house_5(); c = f.at(4.45, 0, -0.25); prop("large_castle_door", (c.x, c.y, .02), f.rot, 0.86, tris=3500); l = f.at(2.6, 2.2, 0.35); prop("street_lamp_02", tuple(l), f.rot, 1.0, tris=2500); lamp(f.at(2.6, 3.25, 0.62), 90)


def house_5():
    """Sağ, 4: suvaqlı alçaq dükan + üstdə açıq eyvan; küçəyə 0.5 m çıxır (düz divar xətti qırılır)."""
    b = Buf("House_R5"); r = random.Random(15); m = "M_TownWallB"; x = 6.35; H = 5.6; f = Frame((x, 40.2), (x, 28.6)); g = Frame((x, 28.6), (x + 8, 28.6))
    O = [dict(u=2.1, w=1.3, v=.3, h=1.6), dict(u=4.9, w=2.6, v=.05, h=2.6), dict(u=8.9, w=1.3, v=.05, h=2.6, arch=.62)]; wall(b, f, 3.7, O, mat=m, plaster=.8, seed=81, soot=[(6.2, 2.7, 1.5)]); wall(b, g, 3.7, mat=m, plaster=.6, seed=82)
    for i, o in enumerate(O): surround(b, f, o, rnd=r, sill=i == 0); dark_box(b, f, o, 2.4)
    window(b, f, O[1], rnd=r, kind="boards"); quoins(b, x, 28.6, 3.5, 0, r); sweep(b, f, 0, PLINTH, u1=4.6, rnd=r); sweep(b, f, 0, PLINTH, u0=10.5, rnd=r); sweep(b, f, 3.5, BELT, rnd=r); sweep(b, g, 3.5, BELT, rnd=r); awning(b, f, 4.5, 3.25, 3.4, 1.3, r)
    for i in range(8):                                                      # eyvan: taxta sütunlar, maili kirəmit dam
        u = .3 + 11 * i / 7; beam(b, f.at(u, 3.7, -.2), f.at(u, 6.1, -.2), .16, .16, "M_TownWood", (0, .4, 1, 0), r); beam(b, f.at(u, 5.6, -.2), f.at(u + .5, 6.05, -.2), .08, .1, "M_TownWood", (0, .4, 1, 0), r)
    beam(b, f.at(0, 6.15, -.2), f.at(11.6, 6.15, -.2), .18, .2, "M_TownWood", (0, .4, 1, 0), r); beam(b, f.at(0, 4.6, -.2), f.at(11.6, 4.6, -.2), .07, .08, "M_TownPaint", (0, .4, 1, 0), r)
    for i in range(46):
        u = .1 + 11.4 * i / 45
        if r.random() > .12: beam(b, f.at(u, 3.75, -.2), f.at(u, 4.6, -.2), .035, .045, "M_TownPaint", (0, .4, 1, 0), r)
    q = [f.at(-.3, 6.1, .45), f.at(11.9, 6.1, .45), f.at(11.9, 7.7, -3.2), f.at(-.3, 7.7, -3.2)]; b.poly(q, "M_TownRoof", (0, .4, 1, 0), uv=[(0, 0), (12.2, 0), (12.2, 4), (0, 4)]); b.poly([p - V((0, 0, .07)) for p in q][::-1], "M_TownWood", (0, .6, 1, 0)); beam(b, q[0], q[1], .06, .12, "M_TownWood", (0, .5, 1, 0), r)
    e = Frame((x + 2.9, 40.2), (x + 2.9, 28.6)); wall(b, Frame(e.at(0, 0)[:2], e.at(11.6, 0)[:2], 3.7), 4.2, [dict(u=3, w=1, v=.05, h=2.1), dict(u=7, w=1.1, v=.9, h=1.2)], mat=m, back=None, plaster=.7, seed=83, t=.3); b.build(); fcol(f, 8); fcol(g, 8); zwin(f, 2.75, 2); put('I_Wall_sahdag', f, 1.05); put('I_Perk_04', f, 4.15); put('I_Locker', f, 10.95); pool(2, f, 7.6, 8.8)


def dressing():
    b = Buf("Dressing"); r = random.Random(12)
    curb(b, lambda y: (-3.0, 1), -8, 9.9, gaps=[(1.0, 4.2), (6.4, 9.9)]); curb(b, lambda y: (3.0, -1), -8, 8.6, gaps=[(3.0, 4.3)])
    # yanan çat: yer altından qaz alovu (Bakı - od yurdu)
    pts = [(2.2, 15.4), (2.9, 16.2), (3.1, 17.1), (3.9, 17.7), (4.3, 18.8), (5.2, 19.4)]
    for (a, c) in zip(pts, pts[1:]):
        n = 5
        for i in range(n):
            t0, t1 = i / n, (i + 1) / n; x0, y0, x1, y1 = a[0] + (c[0] - a[0]) * t0, a[1] + (c[1] - a[1]) * t0, a[0] + (c[0] - a[0]) * t1, a[1] + (c[1] - a[1]) * t1; w0, w1 = .1 + .13 * abs(math.sin(x0 * 5)), .1 + .13 * abs(math.sin(x1 * 5)); z = lambda x, y: gz(x, y) + .012
            b.poly([(x0 + w0, y0 - w0 * .7, z(x0, y0)), (x1 + w1, y1 - w1 * .7, z(x1, y1)), (x1 - w1, y1 + w1 * .7, z(x1, y1)), (x0 - w0, y0 + w0 * .7, z(x0, y0))], "M_TownFire")
            for s in (-1, 1): block(b, (x0 + s * (w0 + .17), y0 - s * (w0 + .17) * .7, gz(x0, y0) + .05), (r.uniform(.25, .5), r.uniform(.2, .35), .16), r.uniform(0, 6), "M_TownTrim", .03, .03, r, (0, .5, 1, .8), (r.uniform(-.35, .35), r.uniform(-.35, .35)))
    fire((3.0, 16.6, gz(3, 16.6)), 1.0); fire((4.5, 18.9, gz(4.5, 18.9)), .8)
    P = [(cx(y) + s * r.uniform(1.6, 2.9), y) for y in [r.uniform(-6, 38) for _ in range(150)] for s in (r.choice((-1, 1)),)]; scatter(b, P, r, gz, .03, .13)
    rubble(b, 5.7, 30.5, 1.5, 2.0, .7, r, gz, 34, 8, peak=(.5, 0)); rubble(b, -2.0, 21.8, 1.1, 1.4, .55, r, gz, 22, 9, peak=(-.4, 0))
    for (p, q, s) in (((-2.95, 1.5, 7.0), (2.95, 4.0, 7.9), .7), ((-2.95, -2.0, 6.7), (2.95, -1.0, 6.9), .55), ((-2.95, 5.9, 6.4), (2.95, 8.0, 7.5), .8), ((-2.9, 11.0, 7.6), (3.5, 14.2, 7.2), .9), ((-2.9, 20.0, 7.4), (6.0, 20.0, 7.2), 1.0), ((1.7, 29, 7.4), (6.8, 27, 7.0), .7), ((-2.95, -2.0, 6.66), (2.95, 4.0, 7.86), .9)): cable(b, p, q, s, .013)
    b.build()
    prop("covered_car", (1.55, 11.3), 0.42, tris=5000); prop("Barrel_01", (-2.25, 5.75), 0.5); prop("barrel_03", (-1.75, 6.25), 1.0); prop("barrel_03", (-2.35, 4.9, .32), 0, tilt=(math.pi / 2, 0)); prop("concrete_road_barrier", (0.2, 22.3), 0.35, tris=1800); prop("concrete_road_barrier", (3.4, 24.0), -.1, tris=1800); prop("concrete_road_barrier_02", (1.75, 23.3), .2, tris=1500, tilt=(.0, .06))
    prop("old_tyre", (0.0, 9.0, gz(0, 9) + .08), 0, tilt=(math.pi / 2, 0)); prop("old_tyre", (-.35, 9.5), .7, tilt=(-.25, 0)); prop("wooden_crate_01", (-2.3, -2.2), 1.5, 1.25, tris=1200); prop("plastic_crate_01", (-2.3, -2.95), .2, 1.2, tris=1500); prop("plastic_crate_01", (-2.32, -2.9, .5), .5, 1.2, tris=1500)
    prop("wooden_barrels_01", (2.35, -.6), .3, 1, keep="barrel01", tris=1800); prop("painted_wooden_bench", (2.4, 5.0, .2), -math.pi / 2); prop("planter_pot_clay", (2.4, 5.9, .2), 0, 1.5, tris=700); prop("water_manhole_cover", (-.6, 2.6, gz(-.6, 2.6) - .02), .4, 1.2, tris=1200); prop("metal_trash_can", (5.6, 25.5), .6, keep="metal_trash_can", tris=1600); prop("trashbag", (5.9, 24.8), 1.4); prop("trashbag", (5.5, 24.6), 2.9, .85)
    prop("can_rusted", (-1.2, .9), .3, 1, tris=400); prop("vintage_suitcase", (.9, 7.2, gz(.9, 7.2) + .1), .5, 1, tris=1500, tilt=(-1.45, 0)); prop("cement_bag", (-2.2, 8.9), .8); prop("small_lpg_tank", (2.35, 6.9, .2), 0, 1, tris=1200); prop("rock_moss_set_01", (-2.0, 13.0), .6, .28, keep="rock03", tris=500)


R0 = random.Random(77)
