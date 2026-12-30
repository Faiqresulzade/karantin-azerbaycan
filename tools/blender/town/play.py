"""Xəritənin oyun məlumatı: props, alov/lampa siyahıları, sadə kolliziya, avtomat/silah/pəncərə yerləri, zonalar."""
import os, math, random, json, bpy
from mathutils import Vector as V
from kit import *

R = random.Random(7)
MOD = os.environ.get("TOWN_MOD", "/home/claude/town/mod")
LIB = os.environ.get("TOWN_LIB", "")                                        # proplib.blend: Poly Haven faylları yoxdursa hazır xəritənin öz props-ları (proplib.py)
FIRES, LAMPS, FLICK, PLACES, POOL, MARK, ZONES, RUBS, PROPS = [], [], [], {}, {1: [], 2: [], 3: [], 4: []}, [], [], [], {}
COLP = Buf("COL_Props"); COL = Buf("COL_World"); W = [0]                                             # W: zombi pəncərəsinin nömrəsi


def cx(y): return 4.2 * sstep(13, 25, y)                                    # əsas küçənin oxu
GZ = [None]                                                                 # başqa xəritənin öz yer hündürlüyü (may28.py)
def gz(x, y):
    if GZ[0]: return GZ[0](x, y)
    s = x - cx(y); return .05 * min(1, abs(s) / 2.6) ** 2 - .02 + fbm(x * .35, y * .35, 1) * .06


def fire(p, s=1.0, light=True): FIRES.append((V(p), s, light))
COOL = set()                                                                # soyuq (lüminessent) lampalar: LAMPS indeksi
HALO = {}                                                                   # lampanın halosu işığın nöqtəsindən neçə metr yuxarıdadır (LAMPS indeksi); yoxdursa Unity 0.18 götürür
def lamp(p, power=60, halo=0):
    if halo: HALO[len(LAMPS)] = halo
    LAMPS.append((V(p), power))
def clamp_(p, power=60, halo=0): COOL.add(len(LAMPS)); lamp(p, power, halo)


# ---------------------------------------------------------------- kolliziya
def cbox(fr, u0, u1, v0, v1, out=.0, t=.5, buf=None):
    """fr boyu düz qutu (yalnız kolliziya)."""
    A = [fr.at(u, v, n) for n in (out, -t) for u, v in ((u0, v0), (u1, v0), (u1, v1), (u0, v1))]
    for q in ((0, 1, 2, 3), (5, 4, 7, 6), (4, 0, 3, 7), (1, 5, 6, 2), (3, 2, 6, 7), (4, 5, 1, 0)): (buf or COL).poly([A[i] for i in q], "M_Col")


def fcol(fr, H, passes=(), t=.5, u0=0, u1=None):
    """Fasadın kolliziyası; passes: keçilə bilən açıqlıqlar (u, en, hündürlük)."""
    u1 = fr.L if u1 is None else u1; a = u0
    for (u, w, h) in sorted(passes):
        if u > a: cbox(fr, a, u, -.3, H, 0, t)
        if h < H: cbox(fr, u, u + w, h, H, 0, t)
        a = u + w
    if a < u1: cbox(fr, a, u1, -.3, H, 0, t)


def cpost(x, y, r, z1, z0=-.3, n=10, buf=None):
    COL = buf or globals()['COL']
    P = [(x + r * math.cos(2 * math.pi * i / n), y + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    for a, c in zip(P, P[1:] + P[:1]): COL.poly([V((*a, z0)), V((*c, z0)), V((*c, z1)), V((*a, z1))], "M_Col")
    COL.poly([V((*a, z1)) for a in P], "M_Col")


# ---------------------------------------------------------------- oyun nöqtələri
def put(name, fr, u, out=.02, y=None):
    p = fr.at(u, 0, out); assert name not in PLACES, name; PLACES[name] = (p.x, p.y, gz(p.x, p.y) if y is None else y, fr.n.x, fr.n.y)


def putxy(name, x, y, fx, fy, z=None): assert name not in PLACES, name; PLACES[name] = (x, y, gz(x, y) if z is None else z, fx, fy)
def zwin(fr, u, zone): put(f"I_Win_{W[0]:02d}", fr, u); PLACES[f"I_Win_{W[0]:02d}"] += (zone,); W[0] += 1
def mark(name, x, y, z=0.0, fx=0.0, fy=1.0): MARK.append((name, x, y, z, fx, fy))


def pool(zone, fr, u0, u1):
    """Boş divar parçası: avadanlıq hissələri və narlar buradan yer götürür."""
    n = max(1, int((u1 - u0) / .75))
    for i in range(n): p = fr.at(u0 + (u1 - u0) * (i + .5) / n, 0, .02); POOL[zone].append((p.x, p.y, gz(p.x, p.y), fr.n.x, fr.n.y))


# ---------------------------------------------------------------- props
def prop(name, loc, rot=0.0, scale=1.0, keep=None, tris=1500, tilt=(0, 0), drop=(), col=None):
    """Poly Haven modeli (CC0) + üçbucaq azaltma; eyni model bir dəfə yüklənir. col: None = özü seçir (yerdədirsə və hündürdürsə qutu)."""
    key = f"{name}|{keep}|{tris}|{drop}"; src = PROPS.get(key)
    if src is None and LIB and not os.path.exists(f"{MOD}/{name}/{name}.gltf"):
        nm = "Prop_" + name + (("_" + keep) if keep else "")
        with bpy.data.libraries.load(LIB, link=False) as (a, b): b.objects = [nm] if nm in a.objects else []
        assert b.objects and b.objects[0], f"prop kitabxanada yoxdur: {nm}"
        o = src = b.objects[0]; bpy.context.scene.collection.objects.link(o); PROPS[key] = src
        for i, sl in enumerate(o.data.materials):                           # eyni material hər modeldə yenidən yüklənməsin
            q = bpy.data.materials.get(sl.name.split(".")[0])
            if q and q != sl: o.data.materials[i] = q
    elif src is None:
        before = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=f"{MOD}/{name}/{name}.gltf"); new = [o for o in bpy.data.objects if o not in before]
        ms = [o for o in new if o.type == 'MESH' and (keep is None or keep in o.name) and not any(d in o.name for d in drop)]
        for o in new:
            if o not in ms: bpy.data.objects.remove(o)
        bpy.ops.object.select_all(action='DESELECT')
        for o in ms: o.select_set(True)
        bpy.context.view_layer.objects.active = ms[0]; bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
        if len(ms) > 1: bpy.ops.object.join()
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True); src = bpy.context.view_layer.objects.active; src.shape_key_clear() if src.data.shape_keys else None; me = src.data; me.calc_loop_triangles(); n = len(me.loop_triangles)
        lo = [min(v.co[i] for v in me.vertices) for i in range(3)]; hi = [max(v.co[i] for v in me.vertices) for i in range(3)]; c = V(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]))
        for v in me.vertices: v.co -= c
        if n > tris: d = src.modifiers.new("D", 'DECIMATE'); d.ratio = tris / n; bpy.ops.object.modifier_apply(modifier="D")
        src.name = "Prop_" + name + (("_" + keep) if keep else ""); src["ext"] = [(hi[i] - lo[i]) for i in range(3)]; PROPS[key] = src; o = src
    else: o = bpy.data.objects.new(src.name, src.data); o["ext"] = list(src["ext"]); bpy.context.scene.collection.objects.link(o)
    z = gz(loc[0], loc[1]) if len(loc) == 2 else loc[2]
    o.location = (loc[0], loc[1], z); o.rotation_euler = (tilt[0], tilt[1], rot); o.scale = (scale,) * 3; e = [q * scale for q in o["ext"]]
    if col is None: col = z < .7 and e[2] > .33 and max(e) > .4
    if col:
        ca, sa = math.cos(rot), math.sin(rot)
        if abs(tilt[0]) > 1: e = [e[0], e[2], e[1]]
        a, c = V((loc[0] - ca * e[0] / 2, loc[1] - sa * e[0] / 2)), V((loc[0] + ca * e[0] / 2, loc[1] + sa * e[0] / 2)); f = Frame(a, c); cbox(f, 0, f.L, z - .1, z + e[2], e[1] / 2, e[1] / 2, COLP)
    return o


def dark_box(b, fr, o, d=1.6, t=0.5, mat=None):
    """Pəncərənin arxasında otaq. mat verilməyəndə: suvaqlı divarlar içəri getdikcə qaralır (tam qara dəlik deyil, dərinlik görünür)."""
    P = lambda u, v, n: fr.at(u, v, -t - n); u0, u1, v0, v1 = o['u'] - 0.4, o['u'] + o['w'] + 0.4, o['v'] - 0.6, o['v'] + o['h'] + 0.4; m = mat or "M_TownPlasterIn"; c, e = ((.9, .4, 1, 0),) * 2 if mat else ((.9, .6, .55, .45), (.9, .7, .3, .88)); s = (o['u'] * 1.7 + fr.o.y) % 3
    def q(p, k, uv): b.poly(p, m, k, uv=[(a + s, g) for a, g in uv])
    w, h = u1 - u0, v1 - v0; q([P(u0, v0, d), P(u1, v0, d), P(u1, v1, d), P(u0, v1, d)], [e] * 4, [(0, 0), (w, 0), (w, h), (0, h)]); q([P(u0, v0, 0), P(u1, v0, 0), P(u1, v0, d), P(u0, v0, d)], [c, c, e, e], [(0, 0), (w, 0), (w, d), (0, d)]); q([P(u0, v1, d), P(u1, v1, d), P(u1, v1, 0), P(u0, v1, 0)], [e, e, c, c], [(0, d), (w, d), (w, 0), (0, 0)])
    q([P(u0, v0, 0), P(u0, v0, d), P(u0, v1, d), P(u0, v1, 0)], [c, e, e, c], [(0, 0), (d, 0), (d, h), (0, h)]); q([P(u1, v0, d), P(u1, v0, 0), P(u1, v1, 0), P(u1, v1, d)], [e, c, c, e], [(0, 0), (d, 0), (d, h), (0, h)])


def curb(b, side, y0, y1, w=0.75, gaps=()):
    """Divar dibində daş səki."""
    y = y0
    while y < y1:
        L = R.uniform(0.7, 1.15)
        if not any(a < y + L / 2 < c for a, c in gaps) and R.random() > 0.04:
            x = side(y + L / 2); block(b, (x[0] + x[1] * w / 2, y + L / 2, gz(x[0] + x[1] * w, y) + 0.05), (w, L - 0.015, 0.24), 0, "M_TownTrim", 0.03, 0.015, R, (0, 0.6, 1, 0), (0, R.uniform(-0.02, 0.02)))
        y += L


R0 = random.Random(77)


def hang_lamp(p, q, k=.5, drop=.55, power=110):
    """Küçənin üstündən kabeldən asılan lampa: tənəkə papaq və közərən ampul."""
    b = Buf("HangLamp"); p, q = V(p), V(q); cable(b, p, q, .35, .012); c = p.lerp(q, k) - V((0, 0, .35 * 4 * k * (1 - k))); tube(b, [c, c - V((0, 0, drop))], .008); c = c - V((0, 0, drop)); n = 10
    L = [[c + V((math.cos(2 * math.pi * i / n) * r, math.sin(2 * math.pi * i / n) * r, z)) for i in range(n)] for r, z in ((.05, .02), (.09, -.03), (.24, -.13))]
    for A, C in zip(L, L[1:]):
        for i in range(n): f = [A[i], C[i], C[(i + 1) % n], A[(i + 1) % n]]; b.poly(f, "M_TownIron", (0, .5, 1, 0)); b.poly([x - V((0, 0, .006)) for x in f][::-1], "M_TownIron", (0, .2, 1, 0))
    block(b, c - V((0, 0, .12)), (.09, .09, .11), .4, "M_TownBulb", .03, 0, R0); b.build(); lamp(c - V((0, 0, .3)), power)


def teahouse_play(f, X0, X1, Y0, Y1):
    """Çayxana: iki girişi var (qapı və sınıq vitrin), içəridə avtomat və möhür."""
    fcol(f, 10.2, [(1.3, 2.3, 2.8), (4.15, 1.7, 2.9)]); cbox(f, 1.3, 3.6, -.3, .35); zwin(f, 12.0, 2); put('I_Wall_baki74', f, 10.15); pool(2, f, 12.85, 14.0)
    b = Frame((X1, Y1), (X1, Y0)); fcol(b, 3.3); n = Frame((X0, Y1), (X1, Y1)); fcol(n, 3.3); s = Frame((X1, Y0), (X0, Y0)); fcol(s, 3.3); cbox(Frame((X0, Y0), (X1, Y0)), 0, X1 - X0, -.3, .12, 0, Y1 - Y0)
    import baku; r = random.Random(21); d = Buf("Tea_Dress"); q = V((X0 + 1.2, 6.0, .12 + .66)); baku.samovar(d, X0 + 1.55, 6.25, .13 + .62, .85, .4); baku.copper_shelf(d, b, 5.6, 1.9, 1.5, r); baku.carpet(d, b, 1.2, 2.5, 1.25, 1.7, 0, .05, r); baku.carpet(d, s, 1.0, 2.5, 1.2, 1.6, 2, .05, r); baku.carpet_floor(d, X0 + 2.4, 3.2, .12, 1.7, 2.6, 1.6, 1); baku.copper_shelf(d, b, 5.6, 2.4, 1.5, r); d.build()
    put('I_Seal_1', b, 7.6, y=.12); put('I_AxeStand', n, 2.5, y=.12); put('Torch_1', s, 3.0, y=.12); lamp((X0 + 2.2, Y0 + 1.6, 2.8), 90)
