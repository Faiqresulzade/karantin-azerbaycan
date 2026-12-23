# Karantin Azərbaycan - silah modellərindən hərəkət edən hissələri ayırır ki, reload BO2-dəki kimi olsun: daraq çıxır, baraban açılır,
# qoşalülə sınır, zatvor/sürgü geri gedir. Mesh-in ayrı (bir-birinə bitişik olmayan) parçaları qutu ilə seçilir.
#   python3.13 tools/blender/split_weapons.py <Assets/Models/Weapons qovluğu> [Ad ...] [--preview qovluq]
# Koordinatlar: t - uzunluq boyu (0 = lülənin ucu, 1 = arxa), h - hündürlük (0 = alt, 1 = üst). FBX yerində yenilənir (.meta dəyişmir):
# kök + Muzzle + SM_W_<Ad>_LOD0/LOD1 qalır, yanına Mag / Cyl / Barrels / Slide / Bolt / Pump / Rocket / Shell əlavə olunur.
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bq_lib import export_fbx  # noqa: E402

# hissə: qutu (t0, t1, h0, h1), parça tam içində olmalıdır; low - parçanın altı bundan aşağı, top - üstü bundan yuxarı, front - önü bundan arxada
# origin: fırlanma nöqtəsi (t, h), yoxdursa hissənin yuxarı mərkəzi (Mag) və ya mərkəzi
P = {
    "RifleAK74M": {"drop": dict(box=(.515, .59, .705, .77)), "Mag": dict(box=(.44, .587, -.01, .80), low=.76)},
    "SmgMP5": {"Mag": dict(box=(.26, .42, -.01, .92), low=.2)},
    "Pistol1911": {"Mag": dict(box=(.6, .94, -.01, .85), low=.012, front=.6), "Slide": dict(box=(.003, .90, .69, 1.01), top=.9)},
    "PistolB93": {"Mag": dict(box=(.70, .995, -.01, .87), low=.01), "Slide": dict(box=(.15, .94, .755, 1.01), top=.965)},
    "RifleM14": {"Mag": dict(box=(.55, .64, -.01, .70), low=.1), "Bolt": dict(box=(.55, .73, .70, .80), low=.72)},
    "RifleM16": {"Mag": dict(box=(.455, .54, -.01, .45), low=.1)},
    "SmgAKS74U": {"Mag": dict(box=(.39, .695, -.01, .78), low=.45), "Bolt": dict(box=(.48, .695, .78, .91), top=.9)},
    "LmgRPD": {"Mag": dict(box=(.488, .58, .32, .80), low=.75)},
    "PdwP90": {"Mag": dict(ghost=(.05, .16, .03), at=(.82, .70))},
    "ShotgunSaiga": {"Mag": dict(box=(.35, .53, -.01, .62), low=.1), "Bolt": dict(box=(.40, .54, .72, .88), low=.74, top=.87)},
    "RifleFamas": {"Mag": dict(box=(.70, .80, -.01, .55), low=.1)},
    "LmgM249": {"Mag": dict(add=(.52, .62, .43, .60, .20))},
    "SniperM82": {"Mag": dict(box=(.60, .708, .18, .62), low=.6), "Bolt": dict(box=(.59, .745, .58, .74), top=.735)},
    "SniperSVD": {"Mag": dict(box=(.625, .702, -.01, .70), low=.63)},
    "WonderPistol1": {"Mag": dict(box=(.64, 1.01, -.01, .10))},
    "WonderPistol2": {"Mag": dict(box=(.45, .63, .24, .46))},
    "WonderFlamer": {"Mag": dict(box=(.35, .435, .10, .62), low=.55)},
    "WonderLightgun": {"Mag": dict(box=(.77, .91, .52, .69))},
    "RevolverPython": {"roll": 18.1, "Cyl": dict(box=(.505, .655, .60, .92), low=.7)},
    "RevolverBFR": {"Cyl": dict(box=(.515, .72, .60, .90), low=.65), "drop": dict(box=(.455, .545, .48, .71))},
    "LauncherMGL": {"Cyl": dict(box=(.38, .549, .30, .72))},
    "ShotgunOU": {"Barrels": dict(box=(-.01, .54, .55, 1.01), low=.99, front=-1, tmid=.47, origin=(.46, .63))},
    "ShotgunR870": {"Pump": dict(box=(.155, .37, .60, .875)), "Shell": dict(box=(.477, .528, .51, .62), park=(.55, .80))},
    "LauncherRPG7": {"Rocket": dict(box=(-.01, .262, .47, .81))},
}


def parts_of(me, tol=1e-5):
    """Hər üzün hansı bitişik parçaya aid olduğu (tikişlərdə ayrılmış təpələr yerinə görə birləşdirilir)."""
    V = np.array([v.co for v in me.vertices])
    _, w = np.unique(np.round(V / tol).astype(np.int64), axis=0, return_inverse=True)
    w = w.ravel()
    p = np.arange(w.max() + 1)

    def find(a):
        while p[a] != a:
            p[a] = p[p[a]]
            a = p[a]
        return a
    F = [[int(w[i]) for i in f.vertices] for f in me.polygons]
    for f in F:
        r = find(f[0])
        for i in f[1:]:
            p[find(i)] = r
    return V, np.array([find(f[0]) for f in F])


def choose(me, lo, S, spec):
    V, C = parts_of(me)
    t0, t1, h0, h1 = spec["box"]
    out = np.zeros(len(C), bool)
    order = np.argsort(C, kind="stable")
    for grp in np.split(order, np.flatnonzero(np.diff(C[order])) + 1):
        q = (V[np.unique([i for f in grp for i in me.polygons[f].vertices])] - lo) / S
        a, b = q.min(0), q.max(0)
        if a[1] < t0 or b[1] > t1 or a[2] < h0 or b[2] > h1:
            continue
        if a[2] > spec.get("low", 9) or b[2] < spec.get("top", -9) or a[1] < spec.get("front", -9):
            continue
        if (a[1] + b[1]) / 2 > spec.get("tmid", 9):
            continue
        out[grp] = True
    return out


def subset(src, keep, name):
    """Meshin seçilmiş üzlərindən yeni obyekt (UV, normal və materiallar saxlanır)."""
    import bmesh
    o = src.copy()
    o.data = src.data.copy()
    o.name = o.data.name = name
    bpy.context.scene.collection.objects.link(o)
    nrm = [Vector(n.vector) for n in src.data.corner_normals]
    loops = [l for f in src.data.polygons if keep[f.index] for l in f.loop_indices]
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not keep[f.index]], context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    bm.to_mesh(o.data)
    bm.free()
    if len(loops) == len(o.data.loops):
        o.data.normals_split_custom_set([nrm[l] for l in loops])
    return o


def set_origin(o, p):
    o.data.transform(Matrix.Translation(-Vector(p)))
    o.location = p


def box_mesh(name, size, like, dark_uv):
    x, y, z = (s / 2 for s in size)
    b = min(size) * .12
    import bmesh
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts:
        v.co = Vector((v.co.x * x * 2, v.co.y * y * 2, v.co.z * z * 2))
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=b, segments=2, profile=.6, affect='EDGES')
    me = bpy.data.meshes.new(name)
    uv = bm.loops.layers.uv.new(like.data.uv_layers.active.name)
    for f in bm.faces:
        for l in f.loops:
            l[uv].uv = Vector(dark_uv) + Vector((l.vert.co.y, l.vert.co.z)) * .05
    bm.to_mesh(me)
    bm.free()
    for m in like.data.materials:
        me.materials.append(m)
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


def split(path, name, prev=None):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    src = {o.name: o for o in bpy.data.objects}
    if any(k in src for k in ("Mag", "Cyl", "Barrels", "Slide", "Rocket", "Pump")):
        print(name, "artıq ayrılıb")
        return
    lods = [src[f"SM_W_{name}_LOD{i}"] for i in (0, 1)]
    muz = src["Muzzle"].matrix_world.translation.copy()
    for o in lods:                                             # dünya koordinatlarına bişir
        n = [Vector(c.vector) for c in o.data.corner_normals]
        M = o.matrix_world.copy()
        R = M.to_3x3().inverted().transposed()
        o.parent = None
        o.data.transform(M)
        o.matrix_world = Matrix.Identity(4)
        o.data.normals_split_custom_set([(R @ v).normalized() for v in n])
    for o in list(bpy.data.objects):
        if o not in lods:
            bpy.data.objects.remove(o)
    V = np.array([v.co for v in lods[0].data.vertices])
    lo, S = V.min(0), V.max(0) - V.min(0)

    def at(t, h):
        return Vector((float(lo[0] + S[0] / 2), float(lo[1] + S[1] * t), float(lo[2] + S[2] * h)))
    moved = []
    rep = []
    for part, spec in P[name].items():
        if part == "roll":
            continue
        if "ghost" in spec or "add" in spec:
            uvs = lods[0].data.uv_layers.active.data
            f = lods[0].data.polygons[int(np.argmin([p.center.z for p in lods[0].data.polygons]))]
            uv = uvs[f.loop_indices[0]].uv
            if "ghost" in spec:                                # yalnız əldə görünən daraq (modeldə ayrıca yoxdur)
                w, l, h = spec["ghost"]
                o = box_mesh("MagHand", (w, l, h), lods[0], uv)
                o.location = at(*spec["at"])
            else:
                t0, t1, h0, h1, w = spec["add"]
                o = box_mesh("Mag", (S[0] * w if S[0] * w > .05 else .07, S[1] * (t1 - t0), S[2] * (h1 - h0)), lods[0], uv)
                set_origin(o, (0, 0, S[2] * (h1 - h0) / 2))
                o.location = at((t0 + t1) / 2, h1)
            moved.append(o)
            rep.append(f"{o.name} +qutu")
            continue
        cut = [choose(o.data, lo, S, spec) for o in lods]
        if not cut[0].any():
            raise SystemExit(f"{name}: {part} tapılmadı")
        if part != "drop":
            o = subset(lods[0], cut[0], part)
            q = np.array([v.co for v in o.data.vertices])
            a, b = q.min(0), q.max(0)
            if "origin" in spec:
                org = at(*spec["origin"])
            elif part == "Mag":
                org = Vector(((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, b[2]))
            else:
                org = Vector((a + b) / 2)
            set_origin(o, org)
            if "park" in spec:                                 # əldə görünən hissə (patron): gövdənin içində gizlənir
                o.location = at(*spec["park"])
            moved.append(o)
            qq = (np.stack([a, b]) - lo) / S
            rep.append(f"{part} {int(cut[0].sum())} üz t {qq[0][1]:.2f}-{qq[1][1]:.2f} h {qq[0][2]:.2f}-{qq[1][2]:.2f}")
        for i, o in enumerate(lods):
            if cut[i].any():
                n = o.name
                r = subset(o, ~cut[i], "tmp")
                bpy.data.objects.remove(o)
                r.name = r.data.name = n
                lods[i] = r
    root = bpy.data.objects.new(f"SM_W_{name}", None)
    mz = bpy.data.objects.new("Muzzle", None)
    for o in (root, mz):
        bpy.context.scene.collection.objects.link(o)
    mz.location = muz
    objs = lods + moved + [mz]
    if "roll" in P[name]:                                      # mənbə modeldə silah yana əyilib: lülə oxu ətrafında düzəldilir
        R = Matrix.Rotation(math.radians(P[name]["roll"]), 4, 'Y')
        for o in objs:
            if o.type == 'MESH':
                n = [Vector(c.vector) for c in o.data.corner_normals]
                o.data.transform(R)
                o.data.normals_split_custom_set([(R.to_3x3() @ v).normalized() for v in n])
            o.location = R @ o.location
    for o in objs:
        o.parent = root
    print(name, "|", "; ".join(rep), "| gövdə", len(lods[0].data.polygons), len(lods[1].data.polygons), flush=True)
    export_fbx(path, [root] + objs)


if __name__ == "__main__":
    a = sys.argv[1:]
    d = a[0]
    for n in a[1:] or P:
        split(os.path.join(d, f"SM_W_{n}.fbx"), n)
