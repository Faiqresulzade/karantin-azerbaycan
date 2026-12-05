"""
Silah viewmodel-ləri (birinci şəxs). Unity-də Resources/Weapons/WM_<Class>.fbx kimi yüklənir.
Koordinat: Unity +Z irəli (Blender -Y), Y yuxarı. Lülə ucu z≈len, mənşə tutacağın üstü.
Materiallar (Unity-də runtime əvəz olunur): M_GunMetal (silahın rəngi), M_GunDark, M_GunWood, M_GunGlow.

İstifadə: python3 build_weapons.py [--no-render]
"""
import math, os, sys
import bpy, bmesh
from mathutils import Matrix, Vector
sys.path.insert(0, os.path.dirname(__file__))
from bq_lib import *
from icheri_kit import add_box_m, add_cyl_m

OUT = os.path.join(ROOT, "Assets", "Resources", "Weapons")
MATS = ["M_GunMetal", "M_GunDark", "M_GunWood", "M_GunGlow"]
MET, DARK, WOOD, GLOW = range(4)


def Wb(bm, size, pos, mat, pitch=0.0):
    """size=(en, uzunluq(irəli), hündürlük); pos=(x, irəli, yuxarı); pitch: irəli-yuxarı fırlanma (dərəcə)."""
    sx, sf, su = size; x, f, u = pos
    M = Matrix.Translation((x, -f, u)) @ Matrix.Rotation(math.radians(pitch), 4, 'X')
    add_box_m(bm, (sx, sf, su), M, mat)


def Wc(bm, r, length, pos, mat, seg=12, r2=None, axis='F'):
    """axis F: irəli boyunca silindr (pos = mərkəz); U: şaquli."""
    x, f, u = pos
    R = Matrix.Rotation(math.pi / 2, 4, 'X') if axis == 'F' else Matrix.Identity(4)
    add_cyl_m(bm, r, length, Matrix.Translation((x, -f, u)) @ R, seg, mat, r2)


def ribs(bm, f0, f1, n, w, h, u, mat):
    for k in range(n):
        Wb(bm, (w, 0.006, h), (0, f0 + (f1 - f0) * k / max(1, n - 1), u), mat)


# ------------------------------------------------------------------ tapança
def pistol(bm):
    Wb(bm, (0.03, 0.2, 0.032), (0, 0.09, 0.022), MET)                    # sürgü
    for k in range(6): Wb(bm, (0.032, 0.004, 0.022), (0, 0.0 + k * 0.009, 0.024), DARK)   # tutma şırımları
    Wb(bm, (0.028, 0.16, 0.022), (0, 0.08, -0.004), DARK)                # çərçivə
    Wb(bm, (0.029, 0.052, 0.11), (0, 0.005, -0.065), DARK, pitch=-14)    # dəstək
    for k in range(5): Wb(bm, (0.031, 0.04, 0.004), (0, 0.0 + 0.004 * k, -0.04 - k * 0.016), MET, pitch=-14)
    Wb(bm, (0.006, 0.05, 0.006), (0, 0.06, -0.034), DARK)                # tətik qoruyucusu
    Wb(bm, (0.006, 0.006, 0.026), (0, 0.083, -0.024), DARK)
    Wb(bm, (0.004, 0.006, 0.016), (0, 0.055, -0.022), MET)               # tətik
    Wc(bm, 0.008, 0.03, (0, 0.2, 0.02), DARK, 10)                        # lülə ucu
    Wb(bm, (0.006, 0.008, 0.008), (0, 0.18, 0.042), DARK)                # nişangah
    Wb(bm, (0.016, 0.008, 0.008), (0, 0.0, 0.042), DARK)
    return 0.2


# ------------------------------------------------------------------ avtomat (AK tipli)
def rifle(bm):
    Wb(bm, (0.042, 0.3, 0.05), (0, 0.16, 0.0), MET)                       # qəbuledici
    Wb(bm, (0.04, 0.29, 0.018), (0, 0.16, 0.033), MET)                    # toz qapağı
    Wc(bm, 0.021, 0.29, (0, 0.16, 0.026), MET, 10)
    Wb(bm, (0.048, 0.2, 0.05), (0, 0.42, 0.0), WOOD)                      # ön tutacaq (taxta)
    Wb(bm, (0.036, 0.18, 0.026), (0, 0.41, 0.044), WOOD)                  # qaz borusu örtüyü
    Wc(bm, 0.011, 0.22, (0, 0.62, 0.006), DARK, 10)                       # lülə
    Wc(bm, 0.016, 0.05, (0, 0.735, 0.006), DARK, 10)                      # alov söndürən
    Wb(bm, (0.012, 0.012, 0.04), (0, 0.66, 0.03), DARK)                   # ön nişangah
    Wb(bm, (0.02, 0.03, 0.016), (0, 0.32, 0.05), DARK)                    # arxa nişangah
    for k, p in enumerate((8, 20, 32)):                                   # əyri daraq
        Wb(bm, (0.026, 0.058, 0.066), (0, 0.18 + k * 0.016, -0.045 - k * 0.046), DARK, pitch=p)
    Wb(bm, (0.03, 0.045, 0.1), (0, 0.02, -0.06), DARK, pitch=-18)         # dəstək
    Wb(bm, (0.006, 0.06, 0.006), (0, 0.075, -0.04), DARK)                 # tətik qoruyucusu
    Wb(bm, (0.04, 0.26, 0.05), (0, -0.14, -0.022), WOOD, pitch=6)        # qundaq
    Wb(bm, (0.042, 0.02, 0.07), (0, -0.27, -0.036), DARK, pitch=6)
    Wb(bm, (0.006, 0.08, 0.012), (0.024, 0.2, 0.0), MET)                  # açar
    return 0.65


# ------------------------------------------------------------------ pistolet-pulemyot
def smg(bm):
    Wb(bm, (0.04, 0.26, 0.055), (0, 0.12, 0.0), MET)
    Wc(bm, 0.022, 0.16, (0, 0.32, 0.01), DARK, 12)                        # lülə gövdəsi
    for k in range(5):                                                    # soyutma deşikləri
        Wb(bm, (0.046, 0.012, 0.01), (0, 0.27 + k * 0.025, 0.01), MET)
    Wc(bm, 0.008, 0.04, (0, 0.415, 0.01), DARK, 8)
    Wb(bm, (0.026, 0.035, 0.16), (0, 0.15, -0.1), DARK, pitch=4)           # düz uzun daraq
    Wb(bm, (0.03, 0.045, 0.095), (0, 0.0, -0.055), DARK, pitch=-12)       # dəstək
    Wb(bm, (0.006, 0.05, 0.006), (0, 0.055, -0.04), DARK)
    for s in (-1, 1):                                                     # məftil qundaq
        Wb(bm, (0.006, 0.22, 0.008), (s * 0.018, -0.13, 0.01), MET)
    Wb(bm, (0.042, 0.008, 0.05), (0, -0.24, -0.005), MET)
    Wb(bm, (0.012, 0.05, 0.02), (0, 0.06, 0.04), DARK)                    # nişangah
    return 0.38


# ------------------------------------------------------------------ ov tüfəngi (pump)
def shotgun(bm):
    Wb(bm, (0.044, 0.2, 0.06), (0, 0.1, 0.0), MET)
    Wc(bm, 0.013, 0.5, (0, 0.45, 0.018), DARK, 12)                        # lülə
    Wc(bm, 0.012, 0.42, (0, 0.41, -0.012), DARK, 12)                      # maqazin borusu
    Wc(bm, 0.024, 0.16, (0, 0.38, -0.008), WOOD, 12)                      # pump
    for k in range(6): Wc(bm, 0.026, 0.006, (0, 0.31 + k * 0.025, -0.008), WOOD, 12)
    Wb(bm, (0.01, 0.01, 0.012), (0, 0.69, 0.034), MET)                    # muncuq
    Wb(bm, (0.03, 0.045, 0.09), (0, 0.0, -0.06), WOOD, pitch=-20)
    Wb(bm, (0.006, 0.055, 0.006), (0, 0.05, -0.042), DARK)
    Wb(bm, (0.04, 0.26, 0.055), (0, -0.15, -0.03), WOOD, pitch=8)       # qundaq
    Wb(bm, (0.042, 0.02, 0.075), (0, -0.28, -0.05), DARK, pitch=8)
    Wb(bm, (0.046, 0.06, 0.012), (0, 0.12, -0.034), MET)                  # patron pəncərəsi
    return 0.7


# ------------------------------------------------------------------ pulemyot
def lmg(bm):
    Wb(bm, (0.056, 0.34, 0.075), (0, 0.14, 0.0), MET)
    Wb(bm, (0.058, 0.2, 0.02), (0, 0.12, 0.047), DARK)                    # üst qapaq
    Wc(bm, 0.03, 0.3, (0, 0.47, 0.008), DARK, 14)                         # deşikli gödəkcə
    for k in range(7):
        for a in range(4):
            ang = a * math.pi / 2 + 0.3
            Wb(bm, (0.012, 0.016, 0.012), (math.cos(ang) * 0.029, 0.35 + k * 0.035, 0.008 + math.sin(ang) * 0.029), MET)
    Wc(bm, 0.012, 0.15, (0, 0.69, 0.008), DARK, 10)
    Wc(bm, 0.02, 0.05, (0, 0.765, 0.008), DARK, 10)
    for s in (-1, 1):                                                     # yığılmış ikiayaq
        Wb(bm, (0.008, 0.22, 0.008), (s * 0.02, 0.5, -0.04), MET, pitch=3)
    Wb(bm, (0.09, 0.1, 0.11), (-0.03, 0.12, -0.085), DARK)                 # qutu daraq
    Wb(bm, (0.095, 0.104, 0.01), (-0.03, 0.12, -0.03), MET)
    Wb(bm, (0.014, 0.12, 0.01), (0, 0.18, 0.09), MET)                     # daşıma tutacağı
    for f in (0.13, 0.23): Wb(bm, (0.012, 0.01, 0.04), (0, f, 0.07), MET)
    Wb(bm, (0.034, 0.05, 0.1), (0, -0.01, -0.065), DARK, pitch=-15)
    Wb(bm, (0.05, 0.24, 0.07), (0, -0.15, -0.015), DARK, pitch=4)         # qundaq
    return 0.75


# ------------------------------------------------------------------ möcüzə silah (şüa tapançası)
def wonder(bm):
    Wc(bm, 0.035, 0.16, (0, 0.1, 0.02), MET, 16, r2=0.045)                # gövdə
    Wc(bm, 0.046, 0.05, (0, 0.2, 0.02), DARK, 16)
    for k in range(3):                                                    # halqalar (işıqlı)
        Wc(bm, 0.05, 0.01, (0, 0.04 + k * 0.05, 0.02), GLOW, 16)
    Wc(bm, 0.02, 0.1, (0, 0.27, 0.02), MET, 12, r2=0.012)                 # burun
    Wc(bm, 0.03, 0.012, (0, 0.33, 0.02), GLOW, 12)
    Wc(bm, 0.014, 0.12, (0, 0.12, 0.07), GLOW, 10)                        # üst enerji borusu
    for s in (-1, 1):                                                     # qanadlar
        Wb(bm, (0.04, 0.06, 0.006), (s * 0.055, 0.03, 0.02), DARK, pitch=0)
    Wb(bm, (0.03, 0.045, 0.1), (0, 0.0, -0.06), DARK, pitch=-14)
    Wb(bm, (0.006, 0.05, 0.006), (0, 0.05, -0.035), DARK)
    return 0.3


BUILDERS = {"Pistol": pistol, "Rifle": rifle, "Smg": smg, "Shotgun": shotgun, "Lmg": lmg, "Wonder": wonder}


def _preview_mats():
    for n, c, e in (("M_GunMetal", (0.22, 0.23, 0.25, 1), 0), ("M_GunDark", (0.05, 0.05, 0.055, 1), 0),
                    ("M_GunWood", (0.32, 0.17, 0.08, 1), 0), ("M_GunGlow", (0.2, 1.0, 0.45, 1), 6)):
        m = get_mat(n); b = m.node_tree.nodes.get("Principled BSDF")
        b.inputs["Base Color"].default_value = c; b.inputs["Roughness"].default_value = 0.4
        b.inputs["Metallic"].default_value = 0.6 if n != "M_GunWood" else 0.0
        if e: b.inputs["Emission Color"].default_value = c; b.inputs["Emission Strength"].default_value = e


if __name__ == "__main__":
    reset_scene()
    objs = []
    for name, fn in BUILDERS.items():
        bm = bmesh.new(); fn(bm)
        ob = new_obj(f"WM_{name}", bm, MATS); finalize(ob, uv=False)
        export_fbx(os.path.join(OUT, f"WM_{name}.fbx"), [ob])
        print(f"WM_{name:10s} {tri_count([ob]):5d} tri")
        objs.append(ob)
    if "--no-render" not in sys.argv:
        _preview_mats()
        for i, ob in enumerate(objs):
            ob.location = ((i % 3) * 0.0, -0.0, 0.0)
            ob.location = (((i % 2) * 1.0) - 0.5, 0, 0.45 - (i // 2) * 0.3)
            ob.rotation_euler = (0, 0, math.radians(90))
        render_preview(os.path.join(ROOT, "preview", "weapons.png"), (0.0, -2.6, 0.2), (0.0, 0, 0.15), lens=40, samples=24)
