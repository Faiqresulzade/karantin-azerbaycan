import math
"""
Baku Quarantine - Qız Qalası və karantin propları.
İstifadə: python3 build_props.py
Nəticə: Assets/Models/Props/*.fbx və Props_Library.blend
"""
import sys, os, math
sys.path.insert(0, os.path.dirname(__file__))
import bpy, bmesh
from mathutils import Vector, Matrix
from bq_lib import *

PROPS_DIR = os.path.join(ROOT, "Assets", "Models", "Props")
PREVIEW = os.path.join(ROOT, "preview")


def bevel_all(bm, verts, offset):
    edges = list({e for v in verts for e in v.link_edges})
    bmesh.ops.bevel(bm, geom=edges, offset=offset, segments=1, affect='EDGES', profile=0.5)


# ---------------------------------------------------------------- Qız Qalası
def build_maiden_tower():
    bm = bmesh.new()
    H = 29.5
    add_cyl(bm, 8.25, 8.1, H - 0.8, seg=32, mat=0)                 # əsas gövdə (üst halqa ilə üst-üstə düşməsin)
    add_box(bm, (8.0, 9.0, H - 0.6), loc=(10.0, 0, 0), mat=0)       # şərq çıxıntısı (buttress)
    add_cyl(bm, 8.45, 8.45, 1.2, loc=(0, 0, H - 1.2), seg=32, mat=0)  # yuxarı kənar
    add_cyl(bm, 8.5, 8.4, 1.5, loc=(0, 0, 0), seg=32, mat=0)        # bünövrə
    # dar pəncərə yarıqları (ensiz, tünd)
    for i, (ang, z) in enumerate([(200, 8), (250, 13), (160, 18), (290, 22), (120, 25)]):
        a = math.radians(ang)
        add_box(bm, (0.12, 0.5, 1.6), loc=(math.cos(a) * 8.15, math.sin(a) * 8.15, z), rot_z=a, mat=1)
    # cənub qapısı
    add_box(bm, (0.3, 2.0, 3.2), loc=(0, -8.3, 0), rot_z=math.radians(90), mat=1)
    ob = new_obj("SM_MaidenTower", bm, ["M_Limestone", "M_Window"])
    return finalize(ob)


# ---------------------------------------------------------------- Beton blok (Jersey)
def build_concrete_barrier():
    bm = bmesh.new()
    prof = [(-0.3, 0), (0.3, 0), (0.3, 0.08), (0.12, 0.3), (0.1, 0.81), (-0.1, 0.81), (-0.12, 0.3), (-0.3, 0.08)]
    vs = [bm.verts.new((-1.5, y, z)) for y, z in prof]
    f = bm.faces.new(vs)
    ext = bmesh.ops.extrude_face_region(bm, geom=[f])
    nv = [g for g in ext["geom"] if isinstance(g, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, vec=(3.0, 0, 0), verts=nv)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    ob = new_obj("SM_ConcreteBarrier", bm, ["M_Concrete"])
    return finalize(ob)


# ---------------------------------------------------------------- Qum torbası divarı
def build_sandbag_wall():
    bm = bmesh.new()
    L, bw, bd, bh = 2.4, 0.6, 0.38, 0.16
    for row in range(5):
        off = (bw / 2) if row % 2 else 0
        n = 4 if row % 2 == 0 else 3
        for i in range(n):
            x = -L / 2 + bw / 2 + i * bw + off
            vs = add_box(bm, (bw * 0.98, bd, bh), loc=(x, 0, row * bh * 0.92), mat=0)
            bevel_all(bm, vs, 0.05)
    ob = new_obj("SM_SandbagWall", bm, ["M_Sandbag"])
    return finalize(ob)


# ---------------------------------------------------------------- Karantin barrikadası
def build_quarantine_barricade():
    bm = bmesh.new()
    for x in (-0.9, 0.9):
        for s in (-1, 1):
            add_box(bm, (0.06, 0.06, 1.2), loc=(x, s * 0.12, 0), mat=1)
        add_box(bm, (0.06, 0.6, 0.06), loc=(x, 0, 0.0), mat=1)
    add_box(bm, (2.0, 0.04, 0.3), loc=(0, 0.15, 0.85), mat=0)
    add_box(bm, (2.0, 0.04, 0.3), loc=(0, 0.15, 0.35), mat=0)
    ob = new_obj("SM_QuarantineBarricade", bm, ["M_HazardStripes", "M_MetalRust"])
    return finalize(ob)


# ---------------------------------------------------------------- Karantin/tikinti hasarı (sərhəd)
def build_hoarding():
    """2.5 m enli, 2.4 m hündür profilli (büzməli) metal təbəqə + taxta dirəklər - oynanan sahənin sərhədi."""
    bm = bmesh.new()
    W, H, n = 2.5, 2.4, 12
    for i in range(n):
        x = -W / 2 + (i + 0.5) * W / n
        add_box(bm, (W / n * 1.04, 0.025, H - 0.12), loc=(x, 0.018 if i % 2 else -0.018, 0.08), mat=0)
    for x in (-W / 2, W / 2):
        add_box(bm, (0.1, 0.1, H + 0.12), loc=(x, 0.09, 0), mat=1)
    for z in (0.45, H - 0.45):
        add_box(bm, (W, 0.06, 0.09), loc=(0, 0.08, z), mat=1)
    ob = new_obj("SM_Hoarding", bm, ["M_MetalRust", "M_WoodOld"])
    return finalize(ob)


# ---------------------------------------------------------------- Generator (tapşırıq obyekti)
def build_generator():
    bm = bmesh.new()
    add_box(bm, (1.9, 1.0, 0.12), loc=(0, 0, 0), mat=0)              # kizak
    vs = add_box(bm, (1.6, 0.85, 0.95), loc=(0, 0, 0.12), mat=0)     # gövdə
    bevel_all(bm, vs, 0.03)
    add_box(bm, (0.5, 0.06, 0.4), loc=(-0.4, -0.45, 0.45), mat=1)    # idarə paneli
    add_cyl(bm, 0.06, 0.06, 0.6, loc=(0.55, 0.25, 1.07), seg=8, mat=0)  # egzoz
    add_cyl(bm, 0.25, 0.25, 0.25, loc=(0.4, 0, 1.07), seg=12, mat=0)    # yanacaq qapağı
    ob = new_obj("SM_Generator", bm, ["M_MetalRust", "M_Window"])
    finalize(ob)
    # Unity üçün qarmaq nöqtələri
    for nm, loc in (("Interact", (0, -0.9, 1.0)), ("LightAnchor", (0, 0, 2.2))):
        e = bpy.data.objects.new(f"{ob.name}_{nm}", None)
        e.empty_display_type = 'ARROWS'; e.location = loc; e.parent = ob
        bpy.context.scene.collection.objects.link(e)
    return ob


# ---------------------------------------------------------------- Hərbi blokpost
def build_checkpoint():
    bm = bmesh.new()
    add_box(bm, (2.2, 2.2, 1.0), loc=(0, 0, 0), mat=0)              # beton alt
    add_box(bm, (2.2, 2.2, 0.9), loc=(0, 0, 1.0), mat=2)            # pəncərə zolağı
    add_box(bm, (2.6, 2.6, 0.25), loc=(0, 0, 1.9), mat=1)           # dam
    add_box(bm, (0.2, 0.2, 1.1), loc=(1.5, 0, 0), mat=1)            # şlaqbaum dirəyi
    add_box(bm, (4.5, 0.1, 0.1), loc=(3.85, 0, 1.0), mat=3)         # şlaqbaum
    ob = new_obj("SM_Checkpoint", bm, ["M_Concrete", "M_MetalRust", "M_Window", "M_HazardStripes"])
    return finalize(ob)


# ---------------------------------------------------------------- Tərk edilmiş maşın (ümumi sedan)
def build_car():
    bm = bmesh.new()
    vs = add_box(bm, (4.4, 1.8, 0.7), loc=(0, 0, 0.3), mat=0)
    bevel_all(bm, vs, 0.08)
    cab = add_box(bm, (2.4, 1.6, 0.6), loc=(-0.2, 0, 1.0), mat=1)
    for v in cab:                                                    # kabinin yuxarısını daralt
        if v.co.z > 1.3:
            v.co.x *= 0.7; v.co.y *= 0.88
    rot = Matrix.Rotation(math.radians(90), 4, 'X')
    for x in (-1.4, 1.4):
        for y in (-0.85, 0.85):
            r = bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=0.34, radius2=0.34, depth=0.25)
            bmesh.ops.transform(bm, matrix=Matrix.Translation((x, y, 0.34)) @ rot, verts=r["verts"])
            for f in {f for v in r["verts"] for f in v.link_faces}:
                f.material_index = 2
    ob = new_obj("SM_AbandonedCar", bm, ["M_CarPaint", "M_Window", "M_Rubber"])
    return finalize(ob)


# ---------------------------------------------------------------- Küçə lampası (yanıb-sönən)
def build_street_lamp():
    """İçərişəhər üslubunda çuqun fənər dirəyi: pilləli oturacaq, şırımlı gövdə, şəbəkəli fənər."""
    bm = bmesh.new()
    add_cyl(bm, 0.24, 0.22, 0.18, seg=10, mat=0)                       # oturacaq
    add_cyl(bm, 0.19, 0.15, 0.55, loc=(0, 0, 0.18), seg=10, mat=0)     # alt gövdə (konus)
    add_cyl(bm, 0.17, 0.17, 0.06, loc=(0, 0, 0.73), seg=10, mat=0)     # halqa
    add_cyl(bm, 0.075, 0.06, 2.45, loc=(0, 0, 0.79), seg=10, mat=0)    # gövdə
    for z in (1.6, 2.6, 3.18):
        add_cyl(bm, 0.1, 0.1, 0.05, loc=(0, 0, z), seg=10, mat=0)      # dekor halqaları
    add_cyl(bm, 0.07, 0.16, 0.12, loc=(0, 0, 3.24), seg=8, mat=0)      # fənər altlığı
    # fənər: altıbucaqlı, yuxarı genişlənən şüşə + çuqun çərçivə + qapaq
    add_cyl(bm, 0.15, 0.21, 0.5, loc=(0, 0, 3.36), seg=6, mat=1)       # şüşə (emissive)
    for k in range(6):
        a = k / 6 * math.tau + math.pi / 6
        add_box(bm, (0.03, 0.03, 0.52), loc=(math.cos(a) * 0.18, math.sin(a) * 0.18, 3.35), rot_z=a, mat=0)
    add_cyl(bm, 0.25, 0.25, 0.04, loc=(0, 0, 3.86), seg=6, mat=0)
    add_cyl(bm, 0.24, 0.05, 0.22, loc=(0, 0, 3.9), seg=6, mat=0)       # qapaq
    add_cyl(bm, 0.03, 0.0, 0.14, loc=(0, 0, 4.12), seg=6, mat=0)       # şiş
    ob = new_obj("SM_StreetLamp", bm, ["M_Iron", "M_LampEmissive"])
    finalize(ob)
    e = bpy.data.objects.new(f"{ob.name}_LightAnchor", None)
    e.location = (0, 0, 3.6); e.parent = ob
    bpy.context.scene.collection.objects.link(e)
    return ob


# ---------------------------------------------------------------- Çəllək
def build_barrel():
    bm = bmesh.new()
    add_cyl(bm, 0.3, 0.3, 0.9, seg=12, mat=0)
    ob = new_obj("SM_Barrel", bm, ["M_MetalRust"])
    return finalize(ob)


BUILDERS = [build_maiden_tower, build_concrete_barrier, build_sandbag_wall, build_quarantine_barricade,
            build_generator, build_checkpoint, build_car, build_street_lamp, build_barrel]

if __name__ == "__main__":
    reset_scene()
    objs = [b() for b in BUILDERS]
    report = []
    for ob in objs:
        kids = [c for c in ob.children]
        export_fbx(os.path.join(PROPS_DIR, f"{ob.name}.fbx"), [ob] + kids)
        report.append((ob.name, tri_count([ob])))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "tools", "blender", "Props_Library.blend"))
    for n, t in report:
        print(f"{n:28s} {t:6d} tri")

    # Önizləmə: propları sıraya düz, Qız Qalasını arxaya qoy
    x = -12
    for ob in objs[1:]:
        ob.location = (x, -14, 0); x += 3.6
    objs[0].location = (0, 6, 0)
    ground = bmesh.new(); add_box(ground, (60, 60, 0.1), loc=(0, 0, -0.1), mat=0)
    g = new_obj("Ground", ground, ["M_Cobblestone"]); finalize(g)
    render_preview(os.path.join(PREVIEW, "props.png"), (2, -38, 10), (0, 0, 5), lens=30)
