"""Karantin Azərbaycan - insan modelinin həndəsəsini numpy faylına çıxarır (make_zombies.py bununla işləyir, Blender açmır).

  python3 mesh.py <priv Assets qovluğu> <çıxış qovluğu> [Player_Tural_Pete ...]

Hər model üçün <ad>.npz: hər hissənin (Ch17_Body, Ch17_Pants ...) təpələri (m, Blender oxları: X modelin solu, -Y ön, Z yuxarı),
normalları, üçbucaqları, künc UV-ləri, material nömrəsi və sümük qruplarının çəkiləri; baş/göz/bilək sümüklərinin yerləri.
"""
import bpy, os, sys
import numpy as np

GROUPS = ("Head", "Neck", "Hand", "ForeArm", "Arm", "Spine", "UpLeg", "Leg", "Foot")
def group(n):
    s = n.split(":")[-1]
    s = s.replace("Left", "").replace("Right", "")
    if s.startswith("Hand"): return "Hand"
    if s.startswith("Head") or s.endswith("Eye"): return "Head"
    if s.startswith("Toe") or s.startswith("Foot"): return "Foot"
    if s in ("Hips", "Spine", "Spine1", "Spine2", "Shoulder"): return "Spine"
    return s if s in GROUPS else "Spine"

def run(assets, out, name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f"{assets}/Imported/Mixamo/Characters/{name}.fbx", use_anim=False)
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    d = {}; parts = []
    for b in arm.data.bones: d["bone_" + b.name.split(":")[-1]] = np.array((arm.matrix_world @ b.head_local)[:])
    for o in sorted((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: o.name):
        me = o.data; me.calc_loop_triangles(); n = len(me.vertices); parts.append(o.name)
        raw = np.zeros(n * 3); me.vertices.foreach_get("co", raw); raw = raw.reshape(-1, 3)
        M = np.array(o.matrix_world); P = raw @ M[:3, :3].T + M[:3, 3]
        N = np.array([v.normal[:] for v in me.vertices]) @ M[:3, :3].T; N /= np.maximum(1e-9, np.linalg.norm(N, axis=1))[:, None]
        nt = len(me.loop_triangles)
        tl = np.zeros(nt * 3, int); me.loop_triangles.foreach_get("loops", tl)
        tv = np.zeros(nt * 3, int); me.loop_triangles.foreach_get("vertices", tv)
        tm = np.zeros(nt, int); me.loop_triangles.foreach_get("material_index", tm)
        uv = np.zeros(len(me.loops) * 2); me.uv_layers[0].data.foreach_get("uv", uv); uv = uv.reshape(-1, 2)
        W = np.zeros((n, len(GROUPS)), np.float32); gi = [GROUPS.index(group(g.name)) for g in o.vertex_groups]
        for v in me.vertices:
            for g in v.groups: W[v.index, gi[g.group]] += g.weight
        W /= np.maximum(1e-6, W.sum(1))[:, None]
        hair = np.array([("hair" in m.name.lower()) if m else False for m in me.materials])
        k = o.name + "|"
        d.update({k + "raw": raw, k + "P": P, k + "N": N, k + "tv": tv.reshape(-1, 3), k + "tuv": uv[tl].reshape(-1, 3, 2), k + "W": W, k + "hair": hair[tm]})
    d["parts"] = np.array(parts)
    os.makedirs(out, exist_ok=True); np.savez_compressed(f"{out}/{name}.npz", **d); print("OK", name, parts)

if __name__ == "__main__":
    ALL = ["Player_Tural_Pete", "Player_Nigar_Martha", "Player_Elchin_Joe", "Player_Leyla_Suzie", "Player_Aysel_Jody", "Player_Sevda_Louise"]
    for n in sys.argv[3:] or ALL: run(sys.argv[1], sys.argv[2], n)
