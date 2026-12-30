#!/usr/bin/env python3
"""Avtomobil modelində düz rəngli materialları bir palitra teksturasında birləşdirir: GAZ-24 24 material -> 2, VAZ-2107 35 -> 13 (hər material ayrıca çəkilişdir).
Səthin UV-si palitranın öz xanasının ortasına yığılır, həndəsə dəyişmir. asset_materials.json-da ilk material palitranı götürür, artıqlar silinir.
İstifadə: merge_car.py <private Assets> <çıxış Assets> [GAZ24 VAZ2107]   (rənglər çıxışdakı Art/asset_materials.json-dan, əvvəl fix_cars.py)"""
import json, math, os, sys
import bpy
import numpy as np
from PIL import Image

SRC, OUT = sys.argv[1], sys.argv[2]; JP = f"{OUT}/Art/asset_materials.json"; J = json.load(open(JP)); C = 32
srgb = lambda x: 12.92 * x if x <= .0031308 else 1.055 * x ** (1 / 2.4) - .055
for car in sys.argv[3:] or ("GAZ24", "VAZ2107"):
    M = {m["name"]: m for m in J["materials"] if m["name"].startswith(f"M_A_{car}_")}
    flat = [n for n, m in M.items() if not m.get("albedo") and not m.get("ms") and not m.get("emission") and m["alpha"] == "opaque"]; glass = [n for n, m in M.items() if not m.get("albedo") and m["alpha"] == "blend"]
    cells, at = [], {}
    for n in flat:
        k = tuple(round(x, 3) for x in (*M[n]["color"][:3], M[n]["metallic"], M[n]["smoothness"]))
        if k not in cells: cells.append(k)
        at[n] = cells.index(k)
    g = 4 if len(cells) <= 16 else 8; A = np.zeros((g * C, g * C, 3), np.uint8); S = np.zeros((g * C, g * C, 4), np.uint8); S[..., 3] = 60
    for i, (r, gg, b, me, sm) in enumerate(cells): y, x = (i // g) * C, (i % g) * C; A[y:y + C, x:x + C] = [round(255 * srgb(v)) for v in (r, gg, b)]; S[y:y + C, x:x + C] = [round(255 * me)] * 3 + [round(255 * sm)]
    td = f"Art/Textures/Assets/{car}"; os.makedirs(f"{OUT}/{td}", exist_ok=True); Image.fromarray(A).save(f"{OUT}/{td}/T_A_{car}_pal_Albedo.png"); Image.fromarray(S).save(f"{OUT}/{td}/T_A_{car}_pal_MetallicSmoothness.png")
    head, gl = flat[0], (glass or [None])[0]; keep = [n for n in M if n not in flat and n not in glass]
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f"{SRC}/Models/Assets/SM_A_{car}.fbx"); obs = [o for o in bpy.data.objects if o.type == 'MESH']; n0 = {}
    for o in obs:
        me = o.data; slot = [s.material.name.split(".")[0] for s in o.material_slots]; uv = me.uv_layers.active or me.uv_layers.new(name="UVMap"); n0[o.name] = (len(me.polygons), len(set(p.material_index for p in me.polygons)))
        want = [head] + ([gl] if gl else []) + keep; used = [n for n in want if n in (head, gl) or n in slot]; new = {n: i for i, n in enumerate(used)}; idx = []
        for p in me.polygons:
            n = slot[p.material_index]
            if n in at:
                c = at[n]; q = (((c % g) + .5) / g, 1 - ((c // g) + .5) / g)
                for li in p.loop_indices: uv.data[li].uv = q
            idx.append(new[head if n in at else gl if n in glass else n])
        mats = {n: bpy.data.materials.get(n) for n in used}; me.materials.clear(); [me.materials.append(mats[n] or bpy.data.materials.new(n)) for n in used]; me.polygons.foreach_set("material_index", idx); me.update()
    M[head].update(color=[1, 1, 1, 1], metallic=1.0, smoothness=1.0, albedo=f"Assets/{td}/T_A_{car}_pal_Albedo.png", ms=f"Assets/{td}/T_A_{car}_pal_MetallicSmoothness.png")
    J["materials"] = [m for m in J["materials"] if m["name"] not in M or m["name"] in (head, gl) or m["name"] in keep]
    # idxal kök boş obyektə ox çevrilməsini yazır (90° X); ixrac onu ikinci dəfə tətbiq etməsin deyə həndəsəyə köçürülür - Unity-də kök əvvəlki kimi qalır
    bpy.context.view_layer.update()
    for o in obs: o.data.transform(o.matrix_world)
    for o in bpy.data.objects: o.matrix_basis.identity(); o.matrix_parent_inverse.identity()
    os.makedirs(f"{OUT}/Models/Assets", exist_ok=True); bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in bpy.data.objects]
    bpy.ops.export_scene.fbx(filepath=f"{OUT}/Models/Assets/SM_A_{car}.fbx", use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', bake_space_transform=True, object_types={'MESH', 'EMPTY'}, use_mesh_modifiers=True, mesh_smooth_type='FACE', path_mode='STRIP', embed_textures=False, add_leaf_bones=False)
    print("BİRLƏŞDİ", car, {o.name: (n0[o.name], (len(o.data.polygons), len(set(p.material_index for p in o.data.polygons)))) for o in obs}, "rəng", len(cells))
json.dump(J, open(JP, "w"), indent=1, ensure_ascii=False)
