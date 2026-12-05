"""
Oyun obyektlərinin detallı modelləri: perk avtomatı, sirli sandıq, təkmilləşdirmə stansiyası.
Ön tərəf Blender -Y (Unity-də +Z). Mənşə: gövdənin alt mərkəzi.
Material slotları Unity-də GameSetup tərəfindən əvəz olunur:
  M_PerkBody / M_PerkGlow (hər perkin rəngi), M_BoxGlow, M_UpgradeBody, M_UpgradeGlow, M_Iron, M_WoodOld.

İstifadə: python3 build_interactables.py [--no-render]
"""
import math, os, sys
import bpy, bmesh
from mathutils import Matrix, Vector
sys.path.insert(0, os.path.dirname(__file__))
from bq_lib import *
from icheri_kit import add_box_m, add_cyl_m

PROPS_DIR = os.path.join(ROOT, "Assets", "Models", "Props")


def B(bm, size, c, mat, rx=0.0, ry=0.0, rz=0.0):
    M = Matrix.Translation(Vector(c)) @ Matrix.Rotation(rz, 4, 'Z') @ Matrix.Rotation(ry, 4, 'Y') @ Matrix.Rotation(rx, 4, 'X')
    add_box_m(bm, size, M, mat)


def C(bm, r, h, c, mat, seg=12, axis='Z', r2=None):
    R = {'Z': Matrix.Identity(4), 'X': Matrix.Rotation(math.pi / 2, 4, 'Y'), 'Y': Matrix.Rotation(math.pi / 2, 4, 'X')}[axis]
    add_cyl_m(bm, r, h, Matrix.Translation(Vector(c)) @ R, seg, mat, r2)


# ------------------------------------------------------------------ Perk avtomatı (köhnə soda avtomatı)
def build_perk_machine():
    BODY, GLOW, IRON, DARK = 0, 1, 2, 3
    bm = bmesh.new()
    W, D, H = 0.92, 0.78, 1.78
    B(bm, (W + 0.08, D + 0.06, 0.1), (0, 0, 0.05), IRON)                                   # oturacaq
    for sx in (-1, 1):
        for sy in (-1, 1):
            C(bm, 0.05, 0.08, (sx * (W / 2 - 0.05), sy * (D / 2 - 0.05), -0.02), IRON, 8)  # ayaqlar
    B(bm, (W - 0.1, D, H - 0.1), (0, 0, 0.1 + (H - 0.1) / 2), BODY)                       # gövdə
    B(bm, (W, D - 0.1, H - 0.1), (0, 0, 0.1 + (H - 0.1) / 2), BODY)
    for sx in (-1, 1):                                                                      # yuvarlaq künclər
        for sy in (-1, 1):
            C(bm, 0.05, H - 0.1, (sx * (W / 2 - 0.05), sy * (D / 2 - 0.05), 0.1), BODY, 10)
    # ön panel: işıqlı vitrin + metal çərçivə
    fy = -D / 2
    B(bm, (0.68, 0.04, 0.92), (0.0 - 0.06, fy - 0.01, 1.28), IRON)
    B(bm, (0.6, 0.03, 0.84), (-0.06, fy - 0.025, 1.28), GLOW)
    for k in range(4):                                                                      # vitrin şəbəkəsi
        B(bm, (0.6, 0.02, 0.018), (-0.06, fy - 0.045, 0.95 + k * 0.22), IRON)
    B(bm, (0.02, 0.02, 0.84), (-0.06, fy - 0.045, 1.28), IRON)
    # sağ tərəf: pul yeri + düymələr
    B(bm, (0.17, 0.04, 0.6), (0.34, fy - 0.01, 1.3), IRON)
    B(bm, (0.06, 0.02, 0.012), (0.34, fy - 0.035, 1.5), DARK)                               # sikkə yarığı
    for k in range(4):
        C(bm, 0.022, 0.025, (0.34, fy - 0.03, 1.38 - k * 0.07), GLOW, 10, axis='Y')
    # aşağı: içki çıxan yer
    B(bm, (0.56, 0.06, 0.26), (-0.04, fy - 0.01, 0.42), IRON)
    B(bm, (0.48, 0.05, 0.18), (-0.04, fy - 0.02, 0.42), DARK)
    B(bm, (0.48, 0.02, 0.12), (-0.04, fy - 0.05, 0.4), IRON, rx=math.radians(-25))         # qapaq
    # yan ventilyasiya barmaqlıqları
    for sx in (-1, 1):
        for k in range(7):
            B(bm, (0.02, 0.4, 0.025), (sx * W / 2, 0.08, 0.35 + k * 0.06), IRON)
    # yuxarı işıqlı lövhə (perk loqosu)
    B(bm, (W + 0.1, D * 0.62, 0.06), (0, 0.04, H + 0.03), IRON)
    B(bm, (W + 0.02, 0.32, 0.36), (0, -0.1, H + 0.24), BODY)
    B(bm, (W - 0.12, 0.02, 0.26), (0, -0.27, H + 0.24), GLOW)
    B(bm, (W + 0.08, 0.36, 0.05), (0, -0.1, H + 0.445), IRON)
    C(bm, 0.03, 0.06, (0, -0.1, H + 0.47), IRON, 8)
    for sx in (-1, 1):
        B(bm, (0.04, 0.34, 0.4), (sx * (W / 2 + 0.03), -0.1, H + 0.24), IRON)
    # arxa: kabel + qutu
    B(bm, (0.3, 0.06, 0.25), (0.2, D / 2 + 0.03, 0.4), IRON)
    C(bm, 0.02, 0.4, (0.2, D / 2 + 0.06, 0.0), DARK, 6)
    # zədə: əzik paslı panel parçası
    B(bm, (0.25, 0.015, 0.3), (-W / 2 - 0.005, -0.15, 0.7), IRON, rz=math.pi / 2 - 0.05)
    ob = new_obj("SM_PerkMachine", bm, ["M_PerkBody", "M_PerkGlow", "M_Iron", "M_Rubber"])
    return finalize(ob)


# ------------------------------------------------------------------ Sirli sandıq (köhnə hərbi taxta sandıq)
def build_mystery_box():
    WOOD, IRON, GLOW, DARK = 0, 1, 2, 3
    bm = bmesh.new()
    L, D, H = 1.62, 0.72, 0.62
    B(bm, (L, D, H), (0, 0, H / 2 + 0.06), WOOD)
    for k in range(5):                                                                     # taxta lövhə xətləri
        B(bm, (L + 0.01, D + 0.01, 0.012), (0, 0, 0.1 + k * 0.12), DARK)
    for x in (-L / 2 + 0.06, -0.25, 0.25, L / 2 - 0.06):                                   # dəmir bəndlər
        B(bm, (0.07, D + 0.03, H + 0.02), (x, 0, H / 2 + 0.06), IRON)
    for sx in (-1, 1):                                                                     # künc qoruyucuları
        for sy in (-1, 1):
            B(bm, (0.1, 0.1, H + 0.04), (sx * (L / 2 - 0.03), sy * (D / 2 - 0.03), H / 2 + 0.06), IRON)
    for sx in (-1, 1):                                                                     # yan dəstəklər
        B(bm, (0.03, 0.22, 0.05), (sx * (L / 2 + 0.03), 0, H * 0.7), IRON)
        for sy in (-1, 1):
            B(bm, (0.03, 0.03, 0.08), (sx * (L / 2 + 0.02), sy * 0.1, H * 0.7 - 0.04), IRON)
    B(bm, (L + 0.06, D + 0.06, 0.06), (0, 0, 0.03), WOOD)                                  # alt kiriş
    # qapaq bir az aralı: arasından işıq süzülür
    lz = H + 0.06
    B(bm, (L - 0.04, D - 0.04, 0.03), (0, 0, lz + 0.01), GLOW)
    B(bm, (L + 0.04, D + 0.04, 0.14), (0, 0.02, lz + 0.1), WOOD, rx=math.radians(-4))
    for x in (-L / 2 + 0.06, -0.25, 0.25, L / 2 - 0.06):
        B(bm, (0.07, D + 0.07, 0.16), (x, 0.02, lz + 0.1), IRON, rx=math.radians(-4))
    # ön: kilid + "?" lövhəsi (stencil)
    B(bm, (0.12, 0.04, 0.14), (0, -D / 2 - 0.02, lz - 0.04), IRON)
    C(bm, 0.025, 0.05, (0, -D / 2 - 0.04, lz - 0.12), DARK, 8, axis='Y')
    for x in (-0.55, 0.55):
        B(bm, (0.24, 0.012, 0.3), (x, -D / 2 - 0.007, 0.36), GLOW)
    ob = new_obj("SM_MysteryBox", bm, ["M_WoodOld", "M_Iron", "M_BoxGlow", "M_Rubber"])
    return finalize(ob)


# ------------------------------------------------------------------ Təkmilləşdirmə stansiyası (köhnə sənaye maşını)
def build_upgrade_station():
    BODY, GLOW, IRON, DARK = 0, 1, 2, 3
    bm = bmesh.new()
    W, D = 1.36, 0.96
    B(bm, (W + 0.1, D + 0.1, 0.12), (0, 0, 0.06), IRON)
    B(bm, (W, D, 0.95), (0, 0, 0.12 + 0.475), BODY)
    for sx in (-1, 1):                                                                       # yan pərçimli lövhələr
        for k in range(3):
            for j in range(4):
                C(bm, 0.018, 0.02, (sx * (W / 2 + 0.005), -0.33 + j * 0.22, 0.3 + k * 0.28), IRON, 6, axis='X')
    # ön: silah qoyulan yarıq (işıqlı) + çənə
    B(bm, (0.9, 0.08, 0.2), (0, -D / 2 - 0.02, 0.86), IRON)
    B(bm, (0.78, 0.04, 0.1), (0, -D / 2 - 0.06, 0.86), GLOW)
    B(bm, (0.95, 0.24, 0.05), (0, -D / 2 - 0.1, 0.74), IRON, rx=math.radians(8))
    # manometrlər
    for x in (-0.42, 0.42):
        C(bm, 0.09, 0.05, (x, -D / 2 - 0.02, 0.45), IRON, 14, axis='Y')
        C(bm, 0.075, 0.02, (x, -D / 2 - 0.045, 0.45), GLOW, 14, axis='Y')
    # üst: silindrik nüvə + halqalar + borular
    C(bm, 0.34, 0.6, (0, 0.08, 1.37), BODY, 20)
    for z in (1.17, 1.37, 1.57):
        C(bm, 0.37, 0.045, (0, 0.08, z), IRON, 20)
    C(bm, 0.24, 0.06, (0, 0.08, 1.69), GLOW, 20)
    C(bm, 0.12, 0.05, (0, 0.08, 1.73), IRON, 20)
    for sx in (-1, 1):
        C(bm, 0.06, 0.65, (sx * 0.52, 0.3, 1.395), IRON, 10)
        C(bm, 0.06, 0.4, (sx * 0.52, 0.3, 1.72), IRON, 10, axis='X')
        C(bm, 0.075, 0.06, (sx * 0.52, 0.3, 1.66), IRON, 10)
        C(bm, 0.05, 0.5, (sx * 0.28, 0.3, 1.72), IRON, 10, axis='X')
    # arxa: kabellər
    for k in range(3):
        C(bm, 0.03, 0.9, (-0.3 + k * 0.3, D / 2 + 0.05, 0.0), DARK, 6)
    ob = new_obj("SM_UpgradeStation", bm, ["M_UpgradeBody", "M_UpgradeGlow", "M_Iron", "M_Rubber"])
    return finalize(ob)


def _preview_mats():
    cols = {"M_PerkBody": ((0.55, 0.06, 0.05, 1), None), "M_PerkGlow": ((1, 0.4, 0.3, 1), 6.0),
            "M_BoxGlow": ((0.4, 0.7, 1, 1), 8.0), "M_UpgradeBody": ((0.18, 0.16, 0.2, 1), None),
            "M_UpgradeGlow": ((0.75, 0.4, 1, 1), 8.0)}
    for n, (c, e) in cols.items():
        m = get_mat(n); b = m.node_tree.nodes.get("Principled BSDF")
        b.inputs["Base Color"].default_value = c; b.inputs["Roughness"].default_value = 0.45
        if e:
            b.inputs["Emission Color"].default_value = c; b.inputs["Emission Strength"].default_value = e


if __name__ == "__main__":
    reset_scene()
    objs = [build_perk_machine(), build_mystery_box(), build_upgrade_station()]
    for ob in objs:
        export_fbx(os.path.join(PROPS_DIR, f"{ob.name}.fbx"), [ob])
        print(f"{ob.name:24s} {tri_count([ob]):6d} tri")
    if "--no-render" not in sys.argv:
        _preview_mats()
        for ob, x in zip(objs, (-2.2, 0.0, 2.3)):
            ob.location = (x, 0, 0)
        g = bmesh.new(); add_box(g, (20, 20, 0.1), loc=(0, 0, -0.1), mat=0)
        go = new_obj("Ground", g, ["M_Cobblestone"]); finalize(go)
        bk = bmesh.new(); add_box(bk, (20, 0.4, 5), loc=(0, 1.3, 0), mat=0)
        bo = new_obj("Wall", bk, ["M_Ashlar"]); finalize(bo)
        render_preview(os.path.join(ROOT, "preview", "interactables.png"), (0.3, -5.2, 1.9), (0, 0, 0.95), lens=30, samples=32)
