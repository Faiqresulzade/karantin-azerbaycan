"""s.blend -> Unity: FBX (vertex rəngli), teksturalar (hündürlük alfada), props materialları və işıqların siyahısı.
   python3 export.py s.blend <Assets qovluğu>"""
import sys, os, json, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, numpy as np
from PIL import Image
import preview
src, A = sys.argv[1], sys.argv[2]; MD, TD = f"{A}/Models/Town", f"{A}/Art/Town"; os.makedirs(MD, exist_ok=True); os.makedirs(TD, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=os.path.abspath(src)); T = preview.TEX

# ---- quruluş teksturaları: Albedo (RGB) + hündürlük (A), normal
def load(d, k, size):
    for e in ("jpg", "png"):
        p = f"{T}/{d}/{k}.{e}"
        if os.path.exists(p): return Image.open(p).resize((size, size), Image.LANCZOS)
big = {"white_sandstone_blocks_02", "medieval_blocks_05", "rough_plaster_broken", "rock_tile_floor"}; used = set()
for n, m in preview.M.items(): used.add(m[0]); used |= {m[3]} if len(m) > 3 else set()
for d in sorted(used):
    if os.path.exists(f"{TD}/T_{d}_AH.png"): continue                      # artıq var (mənbəni dəyişəndə köhnə faylı sil)
    s = 1024 if d in big or d in ("worn_mossy_plasterwall", "white_rough_plaster", "rocky_trail", "carpet") else 512
    a = load(d, "Diffuse", s).convert("RGB"); h = load(d, "Displacement", s)
    if h is None: hh = np.full((s, s), 128, np.uint8)
    else: hh = np.asarray(h.convert("F") if h.mode.startswith("I") else h.convert("L"), np.float32); lo, hi = np.percentile(hh, (1, 99)); hh = (np.clip((hh - lo) / max(1e-3, hi - lo), 0, 1) * 255).astype(np.uint8)
    Image.fromarray(np.dstack([np.asarray(a), hh]), "RGBA").save(f"{TD}/T_{d}_AH.png"); load(d, "nor_gl", s).convert("RGB").save(f"{TD}/T_{d}_N.png")
json.dump({"materials": [dict(name=n, a=m[0], sa=m[1], ca=list(m[2]), b=m[3] if len(m) > 3 else "", sb=m[4] if len(m) > 3 else 1, cb=list(m[5]) if len(m) > 3 else [1, 1, 1]) for n, m in preview.M.items()],
           "plain": [dict(name=n, c=list(v[0]), smooth=1 - v[1], e=list(v[2][:3]) if v[2] else [0, 0, 0], ei=v[2][3] if v[2] else 0) for n, v in preview.PLAIN.items()]}, open(f"{MD}/materials.json", "w"), indent=1)

# ---- props: gltf materialından əsas, normal, ARM
props = []
for m in list(bpy.data.materials):
    if not m.use_nodes or m.name in preview.M or m.name in preview.PLAIN or m.name in ("Fog", "M_Col") or m.name.startswith(("M_A_", "TP_")) or not m.users: continue
    bs = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if not bs: continue
    def find(sock, depth=6):
        if not sock.is_linked or depth == 0: return None
        n = sock.links[0].from_node
        if n.type == 'TEX_IMAGE': return n.image
        for i in n.inputs:
            r = find(i, depth - 1)
            if r: return r
    nm = "TP_" + m.name.replace(".", "_"); d, n, r = find(bs.inputs["Base Color"]), find(bs.inputs["Normal"]), find(bs.inputs["Roughness"]); al = find(bs.inputs["Alpha"]); e = dict(name=nm, a="", n="", m="", cut=al is not None)
    if al is not None and not d: continue
    s = 512
    def px(i): return Image.open(bpy.path.abspath(i.filepath))
    if d: px(d).convert("RGBA" if al else "RGB").resize((s, s), Image.LANCZOS).save(f"{TD}/{nm}_A.png"); e["a"] = f"{nm}_A"
    if n: px(n).convert("RGB").resize((s, s), Image.LANCZOS).save(f"{TD}/{nm}_N.png"); e["n"] = f"{nm}_N"
    if r: q = np.asarray(px(r).convert("RGB").resize((s, s), Image.LANCZOS)); Image.fromarray(np.dstack([q[..., 2], q[..., 0], q[..., 2] * 0, 255 - q[..., 1]]), "RGBA").save(f"{TD}/{nm}_M.png"); e["m"] = f"{nm}_M"
    m.name = nm; e["name"] = m.name; props.append(e)
pj = f"{MD}/props.json"; new = {p["name"] for p in props}; props += [p for p in (json.load(open(pj))["props"] if os.path.exists(pj) else []) if p["name"] not in new]      # iki xəritə bir siyahıdan istifadə edir
json.dump({"props": props}, open(pj, "w"), indent=1)

# ---- işıqlar və oyun məlumatı (Unity oxu: x, z, y)
NAME = sys.argv[3] if len(sys.argv) > 3 else "TownSample"
if NAME == "TownSample":
    L = []
    for o in bpy.data.objects:
        if o.type == 'LIGHT' and o.data.type == 'POINT': L.append(dict(kind="fire" if o.name.startswith("Fire") else "lamp", x=o.location.x, y=o.location.z, z=o.location.y, e=o.data.energy, s=math.sqrt(o.data.energy / 190) if o.name.startswith("Fire") else 1))
    import sample; views = sample.VIEWS; D = {"lights": L}
else:                                                                       # xəritə: icheri.py-nin yazdığı <ad>_play.json
    J = json.load(open(os.path.splitext(src)[0] + "_play.json")); views = J["views"]
    D = {"lights": [dict(kind="fire", x=x, y=z + .7 * s, z=y, e=190 * s * s, s=s) for x, y, z, s in J["fires"]] + [dict(kind=k, x=x, y=z, z=y, e=e, s=1, h=h[0] if h else 0) for k, l in (("lamp", J["lamps"]), ("cool", J.get("cool", [])), ("flick", J["flick"])) for x, y, z, e, *h in l],
         "marks": [dict(name=n, x=x, y=z, z=y, fx=fx, fz=fy) for n, x, y, z, fx, fy in J["marks"]],
         "places": [dict(name=n, x=p[0], y=p[2], z=p[1], fx=p[3], fz=p[4], ext=p[5] if len(p) > 5 else 0) for n, p in J["places"].items()],
         "zones": [dict(zone=z, x0=a, z0=b, x1=c, z1=d) for z, a, b, c, d in J["zones"]], "dry": [dict(zone=0, x0=a, z0=b, x1=c, z1=d) for a, b, c, d in J.get("dry", [])], "probes": [dict(x=x, y=z, z=y, sx=sx, sy=sz, sz=sy) for x, y, z, sx, sy, sz in J.get("probes", [])], "bars": [dict(tag=t, x=x, z=y, w=w, h=h, fx=fx, fz=fy) for t, x, y, w, h, fx, fy in J["bars"]]}
D["views"] = [dict(name=k, px=v[0][0], py=v[0][2], pz=v[0][1], lx=v[1][0], ly=v[1][2], lz=v[1][1]) for k, v in views.items()]
json.dump(D, open(f"{MD}/{'lights' if NAME == 'TownSample' else NAME}.json", "w"), indent=1)

for o in list(bpy.data.objects):
    if o.type != 'MESH' or o.name.startswith("Preview"): bpy.data.objects.remove(o)
    else: o.hide_viewport = False; o.hide_set(False)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=f"{MD}/{NAME}.fbx", use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', bake_space_transform=True, object_types={'MESH'}, mesh_smooth_type='OFF', colors_type='LINEAR', path_mode='STRIP', embed_textures=False, add_leaf_bones=False, use_tspace=False)
print("ixrac:", len(bpy.data.objects), "obyekt,", len(props), "prop materialı")
