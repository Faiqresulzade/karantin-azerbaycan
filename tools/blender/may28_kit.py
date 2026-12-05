"""
28 May (Bakı) modul kit-i (Blender bpy) - vağzal ətrafı, metro, dəmiryol.

  build_station_hall   dəmiryol vağzalı: mavritaniya üslublu daş fasad, iki mərtəbə sivri tağlı pəncərələr,
                       mərtəbə kəməri, dişli parapet, künc qüllələri + kiçik günbəzlər
  build_glass_tower    şüşə ofis qülləsi (pərdə divar: şüşə + aralıq zolaqlar + şaquli profillər), 3 LOD
  build_metro_entrance metro giriş pavilyonu: polad dirəklər, şüşə yan panellər, beton dam, qırmızı "M" lövhəsi,
                       bağlı (paslı) jalüz - karantin zamanı möhürlənib
  build_platform       perron: hündür beton döşəmə, sarı kənar xətti, dirəklər üstündə örtük
  rail_segment         rels xətti: ballast, şpallar, iki rels (bmesh-ə əlavə edir)
  build_wagon          sərnişin vaqonu (gövdə, pəncərə zolağı, qapılar, dam, arabacıqlar, təkərlər)
  build_locomotive     elektrovoz (kabin pəncərələri, pantoqraf)
  build_bus            şəhər avtobusu
  build_kiosk          küçə köşkü (bağlı jalüz)
  build_catenary_pole  kontakt şəbəkəsi dirəyi
Orijinal modellərdir (heç bir real brendin loqosu yoxdur).
"""
import math, random
import bmesh
from mathutils import Vector, Matrix
from mathutils.geometry import tessellate_polygon
from bq_lib import add_box, add_cyl, new_obj, finalize
import icheri_kit as K

# ------------------------------------------------------------------ vağzal
ST_MATS = ["M_Ashlar", "M_TrimStone", "M_GlassOld", "M_GlassBroken", "M_Iron", "M_RoofTar", "M_PlasterOld"]
S_ASHLAR, S_TRIM, S_GLASS, S_GLASS_BR, S_IRON, S_ROOF, S_PLASTER = range(7)


def _ccw(pts):
    area = 0.5 * sum(pts[i - 1].x * pts[i].y - pts[i].x * pts[i - 1].y for i in range(len(pts)))
    return pts if area > 0 else pts[::-1]


def _cap(bm, pts, z, mat, up=True):
    """Çoxbucaqlı dam (qabarıq olmaya bilər)."""
    tris = tessellate_polygon([[Vector((p.x, p.y, 0)) for p in pts]])
    vs = [bm.verts.new((p.x, p.y, z)) for p in pts]
    for t in tris:
        try:
            f = bm.faces.new([vs[i] for i in t])
        except ValueError:
            continue
        f.normal_update()
        if (f.normal.z < 0) == up:
            f.normal_flip()
        f.material_index = mat


def build_station_hall(pts, h=12.5, name="SM_RailwayStation", rnd=None):
    rnd = rnd or random.Random(28)
    pts = _ccw([Vector((p.x, p.y)) for p in pts])
    bm = bmesh.new()
    fb = h * 0.5                       # mərtəbə kəməri
    n = len(pts)
    for i in range(n):
        a, b = pts[i], pts[(i + 1) % n]
        if (b - a).length < 0.4:
            continue
        W = K.Wall(a, b)
        L = W.L
        if L < 5.0:
            W.rect(bm, 0, L, 0, h, S_ASHLAR)
        else:
            bays = max(1, int(L // 4.2)); bw = L / bays
            for k in range(bays):
                s0, s1 = k * bw, (k + 1) * bw
                c = (s0 + s1) / 2; ww = min(2.0, bw * 0.5)
                o0, o1 = c - ww / 2, c + ww / 2
                W.rect(bm, s0, o0, 0, h, S_ASHLAR); W.rect(bm, o1, s1, 0, h, S_ASHLAR)
                # 1-ci mərtəbə: hündür sivri tağlı pəncərə (orta bay - portal)
                portal = (k == bays // 2) and L > 12
                z0 = 0.0 if portal else 0.7
                zs = 3.6 if portal else 3.4
                infill = S_IRON if portal else (S_GLASS_BR if rnd.random() < 0.35 else S_GLASS)
                if z0 > 0:
                    W.rect(bm, o0, o1, 0, z0, S_ASHLAR)
                W.opening(bm, o0, o1, z0, zs, "pointed", fb, S_ASHLAR, infill, S_TRIM, 0.45, 0)
                # 2-ci mərtəbə
                z0b, zsb = fb + 0.9, fb + 3.3
                W.rect(bm, o0, o1, fb, z0b, S_ASHLAR)
                W.opening(bm, o0, o1, z0b, zsb, "pointed", h, S_ASHLAR,
                          S_GLASS_BR if rnd.random() < 0.4 else S_GLASS, S_TRIM, 0.35, 0)
        # plintus, mərtəbə kəməri, karniz
        W.box(bm, L / 2, 0.12, 0, (L + 0.3, 0.3, 0.6), S_TRIM)
        W.box(bm, L / 2, 0.1, fb - 0.2, (L + 0.2, 0.22, 0.32), S_TRIM)
        W.box(bm, L / 2, 0.14, h - 0.45, (L + 0.35, 0.38, 0.45), S_TRIM)
        # dişli parapet (mavritaniya üslubu)
        m = 0.0
        while m < L - 0.6:
            W.box(bm, m + 0.35, -0.12, h, (0.55, 0.32, 0.75), S_ASHLAR)
            W.box(bm, m + 0.35, -0.12, h + 0.75, (0.3, 0.3, 0.25), S_TRIM)
            m += 1.1
    _cap(bm, pts, h - 0.02, S_ROOF)
    # künc qüllələri + günbəzlər (qabarıq künclərdə, qonşu divarlar uzun olanda)
    for i in range(n):
        a, b, c = pts[i - 1], pts[i], pts[(i + 1) % n]
        if (b - a).length < 7 or (c - b).length < 7:
            continue
        e1 = (b - a).normalized(); e2 = (c - b).normalized()
        if e1.x * e2.y - e1.y * e2.x <= 0.2:          # yalnız qabarıq künc
            continue
        q = b - e1 * 1.4 + e2 * 1.4                    # qüllə içəridə, küncə söykənir
        th = h + 4.2
        add_box(bm, (3.0, 3.0, th), loc=(q.x, q.y, 0), rot_z=math.atan2(e1.y, e1.x), mat=S_ASHLAR)
        add_box(bm, (3.4, 3.4, 0.4), loc=(q.x, q.y, th - 0.4), rot_z=math.atan2(e1.y, e1.x), mat=S_TRIM)
        for side in range(4):                            # qüllə pəncərələri (yalançı, şüşə panel)
            ang = math.atan2(e1.y, e1.x) + side * math.pi / 2
            dv = Vector((math.cos(ang - math.pi / 2), math.sin(ang - math.pi / 2)))
            p = q + dv * 1.52
            add_box(bm, (0.9, 0.06, 1.6), loc=(p.x, p.y, th - 2.6), rot_z=ang, mat=S_GLASS)
        add_cyl(bm, 1.5, 1.5, 0.6, loc=(q.x, q.y, th), seg=16, mat=S_TRIM)
        K.add_dome(bm, Vector((q.x, q.y, th + 0.6)), 1.45, 1.25, 16, 6, S_ROOF)
        add_cyl(bm, 0.06, 0.02, 1.2, loc=(q.x, q.y, th + 0.6 + 1.45 * 1.25), seg=6, mat=S_IRON)
    ob = new_obj(name, bm, ST_MATS); finalize(ob)
    return ob


# ------------------------------------------------------------------ şüşə qüllə (ofis)
GT_MATS = ["M_GlassModern", "M_Concrete", "M_Steel", "M_GlassBroken", "M_RoofTar"]
G_GLASS, G_CONC, G_STEEL, G_BROKEN, G_ROOF = range(5)


def build_glass_tower(pts, h, idx, rnd=None, damage=0):
    rnd = rnd or random.Random(idx)
    pts = _ccw([Vector((p.x, p.y)) for p in pts])
    FH = 3.6
    floors = max(2, int(h // FH)); h = floors * FH
    objs = []
    for lod in (0, 1, 2):
        R = random.Random(idx * 7919)
        bm = bmesh.new()
        n = len(pts)
        for i in range(n):
            a, b = pts[i], pts[(i + 1) % n]
            if (b - a).length < 0.4:
                continue
            W = K.Wall(a, b); L = W.L
            if lod == 2:
                W.rect(bm, 0, L, 0, h, G_GLASS)
                continue
            # şüşə zolaqlar mərtəbə-mərtəbə (qırıq şüşə zədə ilə)
            for f in range(floors):
                z0 = f * FH
                broken = damage > 0 and R.random() < (0.25 if damage == 1 else 0.5)
                W.rect(bm, 0, L, z0 + 0.5, z0 + FH, G_BROKEN if broken else G_GLASS, d=-0.05)
                W.rect(bm, 0, L, z0, z0 + 0.5, G_CONC)                       # aralıq zolaq
                if lod == 0:
                    W.box(bm, L / 2, 0.06, z0, (L + 0.12, 0.12, 0.5), G_CONC)
            if lod == 0:
                m = 0.0
                while m <= L + 1e-3:                                         # şaquli profillər
                    W.box(bm, min(m, L), 0.05, 0, (0.08, 0.14, h), G_STEEL)
                    m += 1.5
        _cap(bm, pts, h, G_ROOF)
        if lod == 0:                                                         # dam üstü texniki qutu
            c = sum(pts, Vector((0.0, 0.0))) / len(pts)
            add_box(bm, (4.0, 3.0, 2.4), loc=(c.x, c.y, h), mat=G_CONC)
        ob = new_obj(f"Bld_{idx}_LOD{lod}", bm, GT_MATS); finalize(ob)
        objs.append(ob)
    return objs, h


# ------------------------------------------------------------------ metro girişi
ME_MATS = ["M_Steel", "M_GlassModern", "M_Concrete", "M_MetroRed", "M_SignWhite", "M_MetalRust", "M_Ashlar"]
E_STEEL, E_GLASS, E_CONC, E_RED, E_WHITE, E_RUST, E_STONE = range(7)


def build_metro_entrance(name="SM_MetroEntrance"):
    """Lokal: +Y ön (giriş), mərkəz (0,0). 6 x 4.2 m, 3.3 m."""
    bm = bmesh.new()
    w, d, hh = 6.0, 4.2, 3.3
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_box(bm, (0.18, 0.18, hh), loc=(sx * (w / 2 - 0.1), sy * (d / 2 - 0.1), 0), mat=E_STEEL)
    for sx in (-1, 1):                                             # yan şüşə panellər + aşağı daş hörgü
        add_box(bm, (0.06, d - 0.3, hh - 1.1), loc=(sx * (w / 2 - 0.1), 0, 0.9), mat=E_GLASS)
        add_box(bm, (0.3, d - 0.2, 0.9), loc=(sx * (w / 2 - 0.1), 0, 0), mat=E_STONE)
    add_box(bm, (w - 0.3, 0.12, hh - 0.2), loc=(0, -d / 2 + 0.1, 0), mat=E_RUST)    # arxa: bağlı jalüz
    for k in range(9):
        add_box(bm, (w - 0.32, 0.14, 0.05), loc=(0, -d / 2 + 0.08, 0.2 + k * 0.33), mat=E_STEEL)
    add_box(bm, (w + 0.6, d + 0.8, 0.35), loc=(0, 0.2, hh), mat=E_CONC)            # dam
    add_box(bm, (w + 0.7, 0.1, 0.5), loc=(0, d / 2 + 0.62, hh - 0.08), mat=E_STEEL)
    # qırmızı lövhə + ağ "M" (sadə həndəsə)
    add_box(bm, (1.6, 0.25, 1.3), loc=(0, d / 2 - 0.2, hh + 0.35), mat=E_RED)
    yz = d / 2 - 0.05
    for x in (-0.45, 0.45):
        add_box(bm, (0.16, 0.06, 0.9), loc=(x, yz, hh + 0.55), mat=E_WHITE)
    for sgn in (-1, 1):
        M = Matrix.Translation((sgn * 0.2, yz, hh + 1.0)) @ Matrix.Rotation(sgn * math.radians(-35), 4, 'Y') @ Matrix.Diagonal((0.14, 0.06, 0.62, 1))
        r = bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.transform(bm, matrix=M, verts=r["verts"])
        for f in {f for v in r["verts"] for f in v.link_faces}:
            f.material_index = E_WHITE
    # pilləkənin başlanğıcı (aşağı enən qaranlıq boşluq üstündə məhəccər)
    for sx in (-1, 1):
        add_box(bm, (0.06, d - 0.6, 0.06), loc=(sx * 1.3, 0, 0.95), mat=E_STEEL)
        for k in range(4):
            add_box(bm, (0.05, 0.05, 0.95), loc=(sx * 1.3, -d / 2 + 0.6 + k * 1.0, 0), mat=E_STEEL)
    ob = new_obj(name, bm, ME_MATS); finalize(ob)
    return ob


# ------------------------------------------------------------------ perron + örtük
PL_MATS = ["M_PlatformConcrete", "M_HazardStripes", "M_Steel", "M_RoofTar", "M_Concrete"]
P_CONC, P_STRIPE, P_STEEL, P_ROOF, P_CONC2 = range(5)


def build_platform(a, b, width=7.0, height=1.1, canopy=True, name="SM_Platform"):
    """a -> b mərkəz xətti boyunca perron (dünya koordinatı)."""
    bm = bmesh.new()
    d = b - a; L = d.length
    if L < 2:
        bm.free(); return None
    ang = math.atan2(d.y, d.x); t = d.normalized(); nrm = Vector((-t.y, t.x))
    m = (a + b) / 2
    add_box(bm, (L, width, height), loc=(m.x, m.y, 0), rot_z=ang, mat=P_CONC)
    for end, dirv in ((a, -t), (b, t)):                                       # uclarda pandus (NavMesh üçün)
        _wedge(bm, end, dirv, width * 0.6, height, 6.0, P_CONC2)
    for sgn in (-1, 1):                                                       # sarı təhlükəsizlik xətti
        q = m + nrm * sgn * (width / 2 - 0.35)
        add_box(bm, (L, 0.4, 0.02), loc=(q.x, q.y, height), rot_z=ang, mat=P_STRIPE)
    if canopy and L > 10:
        k = 4.0
        while k < L - 2:
            q = a + t * k
            add_box(bm, (0.3, 0.3, 4.2), loc=(q.x, q.y, height), rot_z=ang, mat=P_STEEL)
            add_box(bm, (0.2, width * 0.8, 0.25), loc=(q.x, q.y, height + 4.0), rot_z=ang, mat=P_STEEL)
            k += 9.0
        add_box(bm, (L - 4, width * 0.85, 0.18), loc=(m.x, m.y, height + 4.25), rot_z=ang, mat=P_ROOF)
    ob = new_obj(name, bm, PL_MATS); finalize(ob)
    return ob


def _wedge(bm, top_c, dirv, width, height, length, mat):
    """top_c-dən dirv istiqamətində enən pandus (üçbucaq prizma)."""
    side = Vector((-dirv.y, dirv.x)) * (width / 2)
    far = top_c + dirv * length
    v = [bm.verts.new((q.x, q.y, z)) for q, z in (
        (top_c - side, height), (top_c + side, height), (far + side, 0.0), (far - side, 0.0),
        (top_c - side, 0.0), (top_c + side, 0.0))]
    for idx in ((0, 1, 2, 3), (4, 5, 1, 0), (0, 3, 4), (1, 5, 2), (3, 2, 5, 4)):
        try:
            f = bm.faces.new([v[i] for i in idx]); f.material_index = mat
        except ValueError:
            pass
    bmesh.ops.recalc_face_normals(bm, faces=[f for f in bm.faces if all(x in v for x in f.verts)])


# ------------------------------------------------------------------ rels xətti
RAIL_MATS = ["M_Ballast", "M_Steel", "M_Concrete"]


def rail_segment(bm, a, b, sleepers=True):
    d = b - a; L = d.length
    if L < 0.2:
        return
    ang = math.atan2(d.y, d.x); t = d.normalized(); nrm = Vector((-t.y, t.x))
    m = (a + b) / 2
    add_box(bm, (L + 0.3, 3.4, 0.18), loc=(m.x, m.y, -0.02), rot_z=ang, mat=0)
    for sgn in (-1, 1):
        q = m + nrm * sgn * 0.76
        add_box(bm, (L + 0.05, 0.08, 0.14), loc=(q.x, q.y, 0.3), rot_z=ang, mat=1)
    if sleepers:
        k = 0.3
        while k < L:
            q = a + t * k
            add_box(bm, (0.24, 2.5, 0.14), loc=(q.x, q.y, 0.16), rot_z=ang, mat=2)
            k += 0.65


# ------------------------------------------------------------------ vaqon, lokomotiv
TR_MATS = ["M_TrainPaint", "M_GlassOld", "M_Iron", "M_Rubber", "M_RoofTar", "M_TrainStripe"]
T_PAINT, T_GLASS, T_IRON, T_RUBBER, T_ROOF, T_STRIPE = range(6)


def _bogie(bm, x):
    add_box(bm, (2.6, 2.2, 0.5), loc=(x, 0, 0.35), mat=T_IRON)
    for dx in (-0.9, 0.9):
        for sy in (-1, 1):
            rot = Matrix.Translation((x + dx, sy * 0.76, 0.46)) @ Matrix.Rotation(math.pi / 2, 4, 'X')
            add_cyl(bm, 0.46, 0.46, 0.14, loc=(0, 0, 0), seg=14, mat=T_IRON, rot=rot)


def build_wagon(name="SM_Wagon", length=23.0):
    """Lokal: X uzunluq, mərkəz (0,0), z=0 rels üstü."""
    bm = bmesh.new()
    L, W, z0, H = length, 3.0, 1.15, 3.15
    add_box(bm, (L, W, H), loc=(0, 0, z0), mat=T_PAINT)
    add_box(bm, (L - 0.4, W - 0.3, 0.35), loc=(0, 0, z0 + H), mat=T_ROOF)        # dam
    add_box(bm, (L - 1.2, W - 0.9, 0.2), loc=(0, 0, z0 + H + 0.35), mat=T_ROOF)
    for sy in (-1, 1):
        add_box(bm, (L - 0.2, 0.04, 0.22), loc=(0, sy * (W / 2 + 0.01), z0 + 0.55), mat=T_STRIPE)
        x = -L / 2 + 3.2
        while x < L / 2 - 3.0:                                                     # pəncərələr
            add_box(bm, (1.25, 0.05, 0.95), loc=(x, sy * (W / 2 + 0.01), z0 + 1.35), mat=T_GLASS)
            x += 1.75
        for ex in (-L / 2 + 1.3, L / 2 - 1.3):                                     # qapılar
            add_box(bm, (0.95, 0.05, 2.1), loc=(ex, sy * (W / 2 + 0.015), z0 + 0.25), mat=T_IRON)
            add_box(bm, (0.35, 0.06, 0.6), loc=(ex, sy * (W / 2 + 0.02), z0 + 1.45), mat=T_GLASS)
    for ex in (-1, 1):                                                             # keçid körükləri
        add_box(bm, (0.5, 1.6, 2.3), loc=(ex * (L / 2 + 0.2), 0, z0 + 0.4), mat=T_RUBBER)
    _bogie(bm, -L / 2 + 3.4); _bogie(bm, L / 2 - 3.4)
    add_box(bm, (L - 8.5, 2.0, 0.6), loc=(0, 0, 0.55), mat=T_IRON)                # alt avadanlıq
    ob = new_obj(name, bm, TR_MATS); finalize(ob)
    return ob


def build_locomotive(name="SM_Locomotive"):
    bm = bmesh.new()
    L, W, z0, H = 18.5, 3.1, 1.2, 3.2
    add_box(bm, (L - 2.0, W, H), loc=(-1.0, 0, z0), mat=T_PAINT)
    nose = Vector((L / 2 - 2.0, 0, 0))
    M = Matrix.Translation((nose.x + 0.9, 0, z0 + H / 2 - 0.25)) @ Matrix.Rotation(math.radians(12), 4, 'Y') @ Matrix.Diagonal((2.0, W, H - 0.5, 1))
    r = bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.transform(bm, matrix=M, verts=r["verts"])
    for f in {f for v in r["verts"] for f in v.link_faces}:
        f.material_index = T_PAINT
    add_box(bm, (0.06, W - 0.5, 1.0), loc=(L / 2 - 0.25, 0, z0 + 1.6), mat=T_GLASS)    # kabin şüşəsi
    for sy in (-1, 1):
        add_box(bm, (1.2, 0.05, 0.9), loc=(L / 2 - 2.6, sy * (W / 2 + 0.01), z0 + 1.6), mat=T_GLASS)
        add_box(bm, (L - 2.2, 0.04, 0.3), loc=(-1.0, sy * (W / 2 + 0.01), z0 + 0.6), mat=T_STRIPE)
        x = -L / 2 + 2.0
        while x < L / 2 - 4.5:                                                       # havalandırma barmaqlıqları
            add_box(bm, (1.4, 0.05, 0.8), loc=(x, sy * (W / 2 + 0.01), z0 + 1.7), mat=T_IRON)
            x += 2.0
    add_box(bm, (L - 3, W - 0.5, 0.3), loc=(-1.0, 0, z0 + H), mat=T_ROOF)
    for px in (-4.0, 3.0):                                                          # pantoqraflar
        add_box(bm, (1.6, 0.08, 0.08), loc=(px, 0, z0 + H + 0.9), mat=T_IRON)
        for sgn in (-1, 1):
            M = Matrix.Translation((px + sgn * 0.4, 0, z0 + H + 0.5)) @ Matrix.Rotation(sgn * math.radians(40), 4, 'Y') @ Matrix.Diagonal((0.06, 0.06, 1.0, 1))
            r = bmesh.ops.create_cube(bm, size=1.0)
            bmesh.ops.transform(bm, matrix=M, verts=r["verts"])
            for f in {f for v in r["verts"] for f in v.link_faces}:
                f.material_index = T_IRON
    _bogie(bm, -L / 2 + 3.6); _bogie(bm, L / 2 - 4.6)
    ob = new_obj(name, bm, TR_MATS); finalize(ob)
    return ob


# ------------------------------------------------------------------ avtobus, köşk, dirək
BUS_MATS = ["M_CarPaint", "M_GlassOld", "M_Rubber", "M_Iron", "M_TrainStripe"]


def build_bus(name="SM_Bus"):
    bm = bmesh.new()
    L, W, H = 11.8, 2.55, 2.9
    add_box(bm, (L, W, H - 0.35), loc=(0, 0, 0.4), mat=0)
    for sy in (-1, 1):
        add_box(bm, (L - 1.6, 0.04, 1.05), loc=(-0.3, sy * (W / 2 + 0.01), 1.45), mat=1)
        add_box(bm, (L - 0.4, 0.04, 0.18), loc=(0, sy * (W / 2 + 0.01), 0.95), mat=4)
        for x in (-L / 2 + 2.3, L / 2 - 2.6):
            rot = Matrix.Translation((x, sy * (W / 2 - 0.15), 0.5)) @ Matrix.Rotation(math.pi / 2, 4, 'X')
            add_cyl(bm, 0.5, 0.5, 0.3, seg=14, mat=2, rot=rot)
    add_box(bm, (0.04, W - 0.3, 1.4), loc=(L / 2 + 0.01, 0, 1.2), mat=1)            # ön şüşə
    add_box(bm, (2.4, 1.6, 0.35), loc=(-2.0, 0, H + 0.05), mat=3)                   # dam avadanlığı
    ob = new_obj(name, bm, BUS_MATS); finalize(ob)
    return ob


KIOSK_MATS = ["M_PlasterOld", "M_MetalRust", "M_Steel", "M_RoofTar"]


def build_kiosk(name="SM_Kiosk"):
    bm = bmesh.new()
    add_box(bm, (2.6, 2.0, 2.5), mat=0)
    add_box(bm, (2.2, 0.06, 1.5), loc=(0, 1.01, 0.8), mat=1)                         # jalüz
    add_box(bm, (3.0, 2.5, 0.15), loc=(0, 0.15, 2.5), mat=3)
    add_box(bm, (2.6, 0.1, 0.45), loc=(0, 1.3, 2.25), mat=2)
    ob = new_obj(name, bm, KIOSK_MATS); finalize(ob)
    return ob


def build_catenary_pole(name="SM_CatenaryPole", arm=3.2):
    bm = bmesh.new()
    add_box(bm, (0.35, 0.35, 7.5), mat=0)
    add_box(bm, (arm, 0.12, 0.12), loc=(arm / 2, 0, 6.6), mat=0)
    add_box(bm, (0.08, 0.08, 0.6), loc=(arm - 0.2, 0, 6.0), mat=0)
    ob = new_obj(name, bm, ["M_Steel"]); finalize(ob)
    return ob
