"""
Seqmentli zombi modeli (sərt hissələr - Unity-dəki prosedural animasiya pivotlarına uyğun).
Hissələr: Z_Torso (bel pivotu), Z_Head (boyun), Z_ArmL/R (çiyin), Z_LegL/R (omba). Hər hissənin mənşəyi öz pivotudur.
Ön tərəf Blender -Y (Unity +Z). Materiallar Unity-də GameSetup tərəfindən əvəz olunur.

İstifadə: python3 build_zombie.py [--no-render]
"""
import math, os, sys
import bpy, bmesh
from mathutils import Matrix, Vector
sys.path.insert(0, os.path.dirname(__file__))
from bq_lib import *
from icheri_kit import add_box_m, add_cyl_m

OUT = os.path.join(ROOT, "Assets", "Models", "Characters", "SM_Zombie.fbx")
MATS = ["M_ZSkin", "M_ZShirt", "M_ZPants", "M_ZEyes", "M_ZBlood", "M_ZShoe", "M_ZHair"]
SKIN, SHIRT, PANTS, EYES, BLOOD, SHOE, HAIR = range(7)


def T(x, f, u):
    return Matrix.Translation((x, -f, u))


def Box(bm, size, pos, mat, pitch=0.0, roll=0.0, yaw=0.0):
    M = T(*pos) @ Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Rotation(math.radians(pitch), 4, 'X') @ Matrix.Rotation(math.radians(roll), 4, 'Y')
    add_box_m(bm, size, M, mat)


def Ell(bm, rx, ry, h, pos, mat, seg=10, taper=1.0, pitch=0.0, roll=0.0, axis='U'):
    """Elliptik silindr (şaquli, mərkəz pos). taper: üst radius / alt radius."""
    R = Matrix.Rotation(math.radians(pitch), 4, 'X') @ Matrix.Rotation(math.radians(roll), 4, 'Y')
    if axis == 'X': R = R @ Matrix.Rotation(math.pi / 2, 4, 'Y')
    res = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=1.0, radius2=taper, depth=h)
    bmesh.ops.transform(bm, matrix=T(*pos) @ R @ Matrix.Diagonal((rx, ry, 1, 1)), verts=res["verts"])
    for f in {f for v in res["verts"] for f in v.link_faces}: f.material_index = mat


def Sph(bm, r, pos, mat, scale=(1, 1, 1), seg=12, rings=8):
    res = bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1.0)
    bmesh.ops.transform(bm, matrix=T(*pos) @ Matrix.Diagonal((r * scale[0], r * scale[1], r * scale[2], 1)), verts=res["verts"])
    for f in {f for v in res["verts"] for f in v.link_faces}: f.material_index = mat


def Loft(bm, secs, mat, seg=12, x=0.0, cap=True):
    """Kəsiklər üzrə orqanik forma: secs = [(u, rx, ry, f), ...] aşağıdan yuxarı."""
    rings = []
    for (u, rx, ry, f) in secs:
        ring = []
        for k in range(seg):
            a = k / seg * math.tau
            ring.append(bm.verts.new((x + math.cos(a) * rx, -(f + math.sin(a) * ry), u)))
        rings.append(ring)
    for r0, r1 in zip(rings[:-1], rings[1:]):
        for k in range(seg):
            fc = bm.faces.new((r0[k], r0[(k + 1) % seg], r1[(k + 1) % seg], r1[k])); fc.material_index = mat
    if cap:
        for ring, rev in ((rings[0], True), (rings[-1], False)):
            fc = bm.faces.new(list(reversed(ring)) if rev else ring); fc.material_index = mat
    bmesh.ops.recalc_face_normals(bm, faces=[f for f in bm.faces if f.material_index == mat])


def part(name, fn, origin):
    bm = bmesh.new(); fn(bm)
    ob = new_obj(name, bm, MATS); finalize(ob, uv=False)
    for p in ob.data.polygons: p.use_smooth = True
    ob.location = origin
    return ob


# ------------------------------------------------------------------ hissələr
def torso(bm):
    Loft(bm, [(-0.04, 0.15, 0.1, 0), (0.06, 0.17, 0.115, 0), (0.13, 0.155, 0.105, 0.005)], PANTS, 14)   # çanaq
    Box(bm, (0.32, 0.23, 0.035), (0, 0.005, 0.12), SHOE)                         # kəmər
    Loft(bm, [(0.11, 0.15, 0.1, 0.005), (0.22, 0.145, 0.1, 0.01), (0.36, 0.17, 0.115, 0.012),
              (0.48, 0.19, 0.12, 0.006), (0.56, 0.2, 0.105, -0.005), (0.62, 0.13, 0.08, -0.01), (0.65, 0.06, 0.05, 0)], SHIRT, 14)  # gövdə
    for sx in (-1, 1): Sph(bm, 0.07, (sx * 0.2, -0.01, 0.56), SHIRT, scale=(1, 1, 0.9), seg=10, rings=6)    # çiyin
    Loft(bm, [(0.62, 0.05, 0.045, 0.005), (0.7, 0.048, 0.045, 0.01), (0.74, 0.05, 0.048, 0.015)], SKIN, 10)  # boyun
    Box(bm, (0.16, 0.13, 0.03), (0, 0.0, 0.62), SHIRT, pitch=8)                 # yaxalıq
    # cırılmış köynək: sol tərəfdə qabırğalar görünür + qan
    Box(bm, (0.12, 0.02, 0.17), (-0.08, 0.112, 0.36), SKIN)
    for k in range(4): Box(bm, (0.1, 0.012, 0.014), (-0.08, 0.124, 0.3 + k * 0.035), BLOOD)
    Box(bm, (0.14, 0.012, 0.09), (0.06, 0.118, 0.2), BLOOD, roll=12)
    Box(bm, (0.08, 0.015, 0.06), (0.1, -0.1, 0.48), BLOOD)                      # kürəkdə yara
    for k in range(3):                                                           # köynəyin cırıq ətəyi
        Box(bm, (0.07, 0.015, 0.06), (-0.1 + k * 0.1, 0.105, 0.12 - (k % 2) * 0.02), SHIRT, roll=(k - 1) * 18)


def head(bm):
    Loft(bm, [(0.06, 0.06, 0.06, 0.03), (0.1, 0.09, 0.1, 0.02), (0.15, 0.105, 0.115, 0.01), (0.2, 0.105, 0.115, 0.0),
              (0.25, 0.09, 0.1, -0.005), (0.28, 0.06, 0.07, -0.005), (0.295, 0.02, 0.03, 0)], SKIN, 14)   # kəllə
    Box(bm, (0.13, 0.09, 0.05), (0, 0.06, 0.03), SKIN, pitch=-18)               # açıq çənə
    Box(bm, (0.1, 0.02, 0.035), (0, 0.105, 0.06), BLOOD)                         # ağız içi
    for k in range(5): Box(bm, (0.012, 0.012, 0.014), (-0.032 + k * 0.016, 0.112, 0.079), EYES)   # dişlər (sarı)
    Box(bm, (0.14, 0.03, 0.025), (0, 0.105, 0.175), SKIN)                        # qaş sümüyü
    for s in (-1, 1):
        Sph(bm, 0.03, (s * 0.042, 0.095, 0.15), BLOOD, scale=(1, 0.6, 0.8), seg=8, rings=6)    # göz çuxuru
        Sph(bm, 0.019, (s * 0.042, 0.108, 0.15), EYES, seg=8, rings=6)                         # parlaq göz
        Box(bm, (0.02, 0.04, 0.06), (s * 0.112, 0.0, 0.13), SKIN)                              # qulaq
    Box(bm, (0.028, 0.035, 0.05), (0, 0.125, 0.12), SKIN, pitch=-15)             # burun
    Sph(bm, 0.128, (0.0, -0.01, 0.17), HAIR, scale=(0.86, 0.95, 0.75), seg=12, rings=6)    # seyrək saç
    Box(bm, (0.05, 0.01, 0.05), (0.06, 0.1, 0.23), BLOOD, roll=20)               # alında yara


def arm(bm):
    Loft(bm, [(-0.31, 0.05, 0.048, 0), (-0.2, 0.058, 0.056, 0), (-0.06, 0.062, 0.06, 0), (0.03, 0.055, 0.055, 0)], SHIRT, 10)  # qolluq
    Loft(bm, [(-0.6, 0.03, 0.026, 0.005), (-0.5, 0.036, 0.034, 0.003), (-0.38, 0.045, 0.042, 0), (-0.3, 0.042, 0.04, 0)], SKIN, 10)  # bilək
    Box(bm, (0.04, 0.022, 0.12), (0.0, 0.035, -0.43), BLOOD)
    Box(bm, (0.055, 0.03, 0.09), (0, 0.0, -0.62), SKIN)                          # əl
    for k in range(4):                                                            # barmaqlar (əyilmiş)
        Box(bm, (0.012, 0.014, 0.07), (-0.021 + k * 0.014, 0.012, -0.69), SKIN, pitch=25)
    Box(bm, (0.014, 0.014, 0.05), (0.03, 0.02, -0.6), SKIN, roll=-30)             # baş barmaq


def leg(bm):
    Loft(bm, [(-0.84, 0.055, 0.055, 0), (-0.72, 0.058, 0.06, -0.008), (-0.58, 0.068, 0.072, -0.012), (-0.44, 0.068, 0.07, 0.005),
              (-0.3, 0.08, 0.082, 0.008), (-0.12, 0.09, 0.09, 0.0), (0.03, 0.09, 0.085, 0)], PANTS, 12)    # bud + baldır
    Box(bm, (0.09, 0.015, 0.12), (0.0, 0.07, -0.42), BLOOD)                       # cırıq diz
    Ell(bm, 0.06, 0.06, 0.05, (0, 0, -0.82), PANTS, taper=1.15)                  # cırıq balaq
    Ell(bm, 0.042, 0.042, 0.06, (0, 0, -0.84), SKIN)
    Box(bm, (0.1, 0.25, 0.08), (0, 0.04, -0.86), SHOE)                           # ayaqqabı
    Box(bm, (0.105, 0.26, 0.02), (0, 0.04, -0.895), SHOE)                        # altlıq


def build():
    # Unity pivot-ları: omba ±0.12 @0.9, bel 0.9, boyun 1.6, çiyin ±0.29 @1.48 (Unity X = Blender -X)
    obs = [part("Z_Torso", torso, (0, 0, 0.9)), part("Z_Head", head, (0, 0, 1.6)),
           part("Z_ArmL", arm, (0.29, 0, 1.48)), part("Z_ArmR", arm, (-0.29, 0, 1.48)),
           part("Z_LegL", leg, (0.12, 0, 0.9)), part("Z_LegR", leg, (-0.12, 0, 0.9))]
    return obs


def _preview_mats():
    for n, c, e in (("M_ZSkin", (0.42, 0.48, 0.38), 0), ("M_ZShirt", (0.3, 0.24, 0.2), 0), ("M_ZPants", (0.16, 0.2, 0.28), 0),
                    ("M_ZEyes", (1, 0.85, 0.3), 5), ("M_ZBlood", (0.25, 0.02, 0.02), 0), ("M_ZShoe", (0.05, 0.05, 0.05), 0),
                    ("M_ZHair", (0.08, 0.07, 0.06), 0)):
        m = get_mat(n); b = m.node_tree.nodes.get("Principled BSDF")
        b.inputs["Base Color"].default_value = (*c, 1); b.inputs["Roughness"].default_value = 0.6
        if e: b.inputs["Emission Color"].default_value = (*c, 1); b.inputs["Emission Strength"].default_value = e


if __name__ == "__main__":
    reset_scene()
    obs = build()
    export_fbx(OUT, obs)
    print("SM_Zombie", tri_count(obs), "tri")
    if "--no-render" not in sys.argv:
        _preview_mats()
        # ikinci nüsxə: qollar irəli (yeriş pozası)
        for ob in obs:
            if ob.name.startswith("Z_Arm"):
                ob.rotation_euler = (math.radians(-75), 0, 0)
        render_preview(os.path.join(ROOT, "preview", "zombie.png"), (1.4, -3.0, 1.4), (0, 0, 0.95), lens=35, samples=24)
