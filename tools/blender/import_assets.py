"""
Xarici modelləri (cache/assets/<Name>/, tools/assets/fetch_assets.py) Unity üçün hazırlayır:
  - glTF/GLB import, bütün meshlər bir obyektə, real ölçü (Sketchfab: assets.json "size"), uzunluq X oxu boyunca, mərkəz altda
  - LOD0 (maxTris həddinə qədər yüksək poliqon), LOD1 (30%), LOD2 (8%) - Decimate
  - PBR teksturalar URP formatında: Albedo(/AlbedoCut), Normal (OpenGL), MetallicSmoothness (R=metal, A=hamarlıq), AO, Emission
  - Assets/Models/Assets/SM_A_<Name>.fbx, Assets/Art/Textures/Assets/<Name>/T_A_<Name>_<k>_*.png
  - Assets/Art/asset_materials.json (Unity material yaradır), Assets/Resources/asset_catalog.json (xəritə markerləri -> prefab),
    Assets/Resources/credits_assets.txt (CC-BY müəllif qeydləri), preview/assets/<Name>.png
İstifadə: python -c "import bpy" ... və ya CI: python tools/blender/import_assets.py
"""
import json, math, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
from mathutils import Matrix
from bq_lib import reset_scene, export_fbx, render_preview
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
CACHE = os.path.join(ROOT, "cache", "assets")
CAT = os.path.join(ROOT, "tools", "assets", "assets.json")
FBX_DIR = os.path.join(ROOT, "Assets", "Models", "Assets")
TEX_ROOT = os.path.join(ROOT, "Assets", "Art", "Textures", "Assets")
MAT_JSON = os.path.join(ROOT, "Assets", "Art", "asset_materials.json")
CATALOG = os.path.join(ROOT, "Assets", "Resources", "asset_catalog.json")
CREDITS = os.path.join(ROOT, "Assets", "Resources", "credits_assets.txt")
PREV = os.path.join(ROOT, "preview", "assets")
MAX_TEX = 2048
LOD_RATIOS = (1.0, 0.3, 0.08)
VEHICLES = {"car", "car_burnt", "car_covered", "bus", "bus_burnt", "military"}


def rel(p):
    return os.path.relpath(p, ROOT).replace("\\", "/")


# ---------------------------------------------------------------------------------------------- teksturalar
def img_array(img):
    """Blender şəkli -> float32 RGBA (H, W, 4), yuxarıdan aşağı."""
    if img is None:
        return None
    try:
        if not img.has_data:
            img.reload()
        w, h = img.size
        if w == 0 or h == 0:
            return None
        a = np.empty(w * h * 4, np.float32)
        img.pixels.foreach_get(a)
        return a.reshape(h, w, 4)[::-1]
    except Exception as e:
        print("   şəkil oxunmadı:", img.name, e)
        return None


def save_png(arr, path, mode):
    """arr: float 0..1 (H, W, C). mode: RGB / RGBA / L."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    a = np.clip(arr * 255.0 + 0.5, 0, 255).astype(np.uint8)
    im = Image.fromarray(a, mode)
    if max(im.size) > MAX_TEX:
        k = MAX_TEX / max(im.size)
        im = im.resize((max(1, int(im.size[0] * k)), max(1, int(im.size[1] * k))), Image.LANCZOS)
    im.save(path, optimize=True)
    return rel(path)


def linked_image(sock, depth=0):
    """Sokete (bəlkə Mix/Math/Separate vasitəsilə) bağlı Image Texture node-u və çıxış adı."""
    if sock is None or not sock.is_linked or depth > 6:
        return None, None
    lk = sock.links[0]
    n, out = lk.from_node, lk.from_socket.name
    if n.type == 'TEX_IMAGE':
        return n, out
    if n.type in ('SEPARATE_COLOR', 'SEPRGB', 'SEPARATE_RGB'):
        img, _ = linked_image(n.inputs[0], depth + 1)
        return img, out
    if n.type == 'NORMAL_MAP':
        return linked_image(n.inputs.get("Color"), depth + 1)
    for inp in n.inputs:                        # Mix, Math, Gamma və s. - ilk bağlı şəkil
        if inp.is_linked:
            r = linked_image(inp, depth + 1)
            if r[0] is not None:
                return r[0], out if r[1] is None else r[1]
    return None, None


CH = {"Red": 0, "R": 0, "Green": 1, "G": 1, "Blue": 2, "B": 2, "Alpha": 3, "A": 3, "Color": None}


def export_material(mat, name, k, tex_dir, foliage=False):
    """Principled BSDF (glTF importer) -> URP üçün tekstura faylları və parametrlər."""
    e = {"name": f"M_A_{name}_{k}", "color": [1, 1, 1, 1], "metallic": 0.0, "smoothness": 0.5, "alpha": "opaque",
         "cutoff": 0.5, "doubleSided": False}
    if mat is None or not mat.use_nodes:
        return e
    nt = mat.node_tree
    bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if bsdf is None:
        return e
    e["doubleSided"] = not getattr(mat, "use_backface_culling", True)
    bc = bsdf.inputs["Base Color"]
    if not bc.is_linked:
        e["color"] = [float(v) for v in bc.default_value]
    img_node, _ = linked_image(bc)
    alpha_sock = bsdf.inputs["Alpha"]
    if alpha_sock.is_linked:
        n = alpha_sock.links[0].from_node
        e["alpha"] = "clip" if (n.type == 'MATH' or foliage) else "blend"
        if n.type == 'MATH':
            e["cutoff"] = float(n.inputs[1].default_value) if not n.inputs[1].is_linked else 0.5
    elif alpha_sock.default_value < 0.99:
        e["alpha"] = "blend"; e["color"][3] = float(alpha_sock.default_value)
    pre = f"T_A_{name}_{k}"
    if img_node is not None:
        a = img_array(img_node.image)
        if a is not None:
            if e["alpha"] == "opaque":
                e["albedo"] = save_png(a[..., :3], os.path.join(tex_dir, pre + "_Albedo.png"), "RGB")
            else:
                e["albedo"] = save_png(a, os.path.join(tex_dir, pre + "_AlbedoCut.png"), "RGBA")
    # metallic / roughness (glTF: G = pürüzlülük, B = metal)
    mr = None
    met_node, met_ch = linked_image(bsdf.inputs["Metallic"])
    rou_node, rou_ch = linked_image(bsdf.inputs["Roughness"])
    if not bsdf.inputs["Metallic"].is_linked:
        e["metallic"] = float(bsdf.inputs["Metallic"].default_value)
    if not bsdf.inputs["Roughness"].is_linked:
        e["smoothness"] = 1.0 - float(bsdf.inputs["Roughness"].default_value)
    src = met_node or rou_node
    if src is not None:
        mr = img_array(src.image)
    if mr is not None:
        h, w = mr.shape[:2]
        ms = np.zeros((h, w, 4), np.float32)
        mc = CH.get(met_ch or "Blue", 2); rc = CH.get(rou_ch or "Green", 1)
        if met_node is not None and mc is not None:
            ms[..., 0] = mr[..., mc]
        else:
            ms[..., 0] = e["metallic"]
        if rou_node is not None and rc is not None:
            ms[..., 3] = 1.0 - mr[..., rc]
        else:
            ms[..., 3] = e["smoothness"]
        e["ms"] = save_png(ms, os.path.join(tex_dir, pre + "_MetallicSmoothness.png"), "RGBA")
        e["metallic"], e["smoothness"] = 1.0, 1.0           # tekstura birbaşa istifadə olunur
    nrm_node, _ = linked_image(bsdf.inputs["Normal"])
    if nrm_node is not None:
        a = img_array(nrm_node.image)
        if a is not None:
            e["normal"] = save_png(a[..., :3], os.path.join(tex_dir, pre + "_Normal.png"), "RGB")
    # occlusion: glTF importer "glTF Material Output"/"glTF Settings" qrupuna bağlayır
    for n in nt.nodes:
        if n.type == 'GROUP' and "Occlusion" in n.inputs and n.inputs["Occlusion"].is_linked:
            on, och = linked_image(n.inputs["Occlusion"])
            a = img_array(on.image) if on is not None else None
            if a is not None:
                c = CH.get(och or "Red", 0)
                e["ao"] = save_png(a[..., c if c is not None else 0], os.path.join(tex_dir, pre + "_AO.png"), "L")
            break
    em = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
    st = bsdf.inputs.get("Emission Strength")
    if em is not None:
        en, _ = linked_image(em)
        if en is not None and (st is None or st.default_value > 0):
            a = img_array(en.image)
            if a is not None:
                e["emission"] = save_png(a[..., :3], os.path.join(tex_dir, pre + "_Emission.png"), "RGB")
                e["emissionStrength"] = float(st.default_value) if st is not None else 1.0
        elif not em.is_linked and st is not None and st.default_value > 0 and max(em.default_value[:3]) > 0.01:
            e["emissionColor"] = [float(v) for v in em.default_value[:3]]
            e["emissionStrength"] = float(st.default_value)
    return e


# ---------------------------------------------------------------------------------------------- həndəsə
def tri_count(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def decimated_copy(ob, ratio, name):
    me = ob.data.copy()
    new = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(new)
    if ratio < 0.999:
        mod = new.modifiers.new("dec", 'DECIMATE')
        mod.ratio = max(0.002, ratio); mod.use_collapse_triangulate = True
        dg = bpy.context.evaluated_depsgraph_get()
        me2 = bpy.data.meshes.new_from_object(new.evaluated_get(dg))
        new.modifiers.clear()
        old = new.data; new.data = me2; bpy.data.meshes.remove(old)
    return new


def import_one(a, meta, mats_out):
    reset_scene()
    path = os.path.join(CACHE, a["name"], meta["file"])
    bpy.ops.import_scene.gltf(filepath=path)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    if not meshes:
        raise RuntimeError("mesh yoxdur")
    for o in list(bpy.data.objects):                      # skelet modifikatorlarını tətbiq et (poza saxlanılır)
        if o.type == 'MESH':
            for m in list(o.modifiers):
                if m.type == 'ARMATURE':
                    o.modifiers.remove(m)
    # dünya koordinatına tətbiq edib birləşdir
    dg = bpy.context.evaluated_depsgraph_get()
    bm = bmesh.new()
    gmats = []
    for o in meshes:
        me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
        me.transform(o.matrix_world)
        remap = []
        for slot in (me.materials if len(me.materials) else [None]):
            if slot not in gmats:
                gmats.append(slot)
            remap.append(gmats.index(slot))
        for p in me.polygons:
            p.material_index = remap[p.material_index] if p.material_index < len(remap) else 0
        while len(me.uv_layers) > 1:                     # yalnız birinci UV (Unity UV0)
            me.uv_layers.remove(me.uv_layers[-1])
        if len(me.uv_layers):
            me.uv_layers[0].name = "UVMap"
        if me.color_attributes:
            for ca in list(me.color_attributes):
                me.color_attributes.remove(ca)
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
    me_all = bpy.data.meshes.new(a["name"])
    bm.to_mesh(me_all); bm.free()
    for m in gmats:
        me_all.materials.append(m)
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    ob = bpy.data.objects.new(a["name"], me_all)
    bpy.context.scene.collection.objects.link(ob)
    # ölçü, istiqamət, mərkəz
    co = np.array([v.co for v in me_all.vertices], np.float64)
    lo, hi = co.min(0), co.max(0)
    ex, ey = hi[0] - lo[0], hi[1] - lo[1]
    if a["kind"] in VEHICLES and (hi[2] - lo[2]) > max(ex, ey) * 1.05:
        me_all.transform(Matrix.Rotation(math.radians(-90), 4, 'Y'))
        co = np.array([v.co for v in me_all.vertices], np.float64)
        lo, hi = co.min(0), co.max(0)
        ex, ey = hi[0] - lo[0], hi[1] - lo[1]
    M = Matrix.Identity(4)
    if ey > ex and not a["kind"].startswith("tree") and a["kind"] != "bush":    # uzun tərəf X oxu boyunca (xəritə yerləşdirməsi belə gözləyir)
        M = Matrix.Rotation(math.radians(90), 4, 'Z') @ M
        ex, ey = ey, ex
    s = 1.0
    if a.get("size"):
        ax, val = a["size"]
        dim = {"length": ex, "width": ey, "height": hi[2] - lo[2]}[ax]
        if dim > 1e-6:
            s = val / dim
    me_all.transform(M)
    co = np.array([v.co for v in me_all.vertices], np.float64)
    lo, hi = co.min(0), co.max(0)
    me_all.transform(Matrix.Scale(s, 4) @ Matrix.Translation((-(lo[0] + hi[0]) / 2, -(lo[1] + hi[1]) / 2, -lo[2])))
    co = np.array([v.co for v in me_all.vertices], np.float64)
    bounds = (co.max(0) - co.min(0)).round(3).tolist()
    # LOD-lar
    t0 = tri_count(ob)
    r0 = min(1.0, a.get("maxTris", 80000) / max(1, t0))
    lods = []
    for i, r in enumerate(LOD_RATIOS):
        lods.append(decimated_copy(ob, r0 * r if i else r0, f"SM_A_{a['name']}_LOD{i}"))
    bpy.data.objects.remove(ob, do_unlink=True)
    tris = [tri_count(o) for o in lods]
    # önizləmə (yalnız LOD0)
    for o in lods[1:]:
        o.hide_render = True
    L = max(bounds)
    try:
        render_preview(os.path.join(PREV, a["name"] + ".png"), (L * 1.3, -L * 1.6, bounds[2] * 0.9 + L * 0.25),
                       (0, 0, bounds[2] * 0.45), lens=45, res=(640, 400), samples=16)
    except Exception as ex_:
        print("   önizləmə alınmadı:", ex_)
    for o in lods[1:]:
        o.hide_render = False
    # materiallar
    tex_dir = os.path.join(TEX_ROOT, a["name"])
    for k, m in enumerate(gmats):
        e = export_material(m, a["name"], k, tex_dir, foliage=a["kind"].startswith("tree") or a["kind"] == "bush")
        mats_out[e["name"]] = e
        newm = bpy.data.materials.new(e["name"])
        for o in lods:
            for si, sm in enumerate(o.data.materials):
                if sm is m:
                    o.data.materials[si] = newm
    root = bpy.data.objects.new(f"SM_A_{a['name']}", None)
    bpy.context.scene.collection.objects.link(root)
    for o in lods:
        o.parent = root
    out = os.path.join(FBX_DIR, f"SM_A_{a['name']}.fbx")
    export_fbx(out, [root] + lods)
    return {"name": a["name"], "kind": a["kind"], "fbx": rel(out), "tris": tris, "bounds": bounds, "mount": a.get("mount", "ground"), "sink": a.get("sink", 0.0),
            "title": a.get("title", a["name"]), "author": a.get("author", ""), "license": a.get("license", ""),
            "url": (f"https://sketchfab.com/3d-models/{a['uid']}" if a["source"] == "sketchfab" else f"https://polyhaven.com/a/{a.get('id')}")}


def main():
    cat = json.load(open(CAT, encoding="utf-8"))
    old = json.load(open(CATALOG, encoding="utf-8")) if os.path.exists(CATALOG) else {"assets": []}
    entries = {e["name"]: e for e in old.get("assets", [])}
    mats = {m["name"]: m for m in json.load(open(MAT_JSON, encoding="utf-8")).get("materials", [])} if os.path.exists(MAT_JSON) else {}
    done = fail = 0
    for a in cat["assets"]:
        mp = os.path.join(CACHE, a["name"], "meta.json")
        if not os.path.exists(mp):
            continue
        fbx = os.path.join(FBX_DIR, f"SM_A_{a['name']}.fbx")
        if os.path.exists(fbx) and a["name"] in entries and "--force" not in sys.argv:
            continue
        try:
            mats = {k: v for k, v in mats.items() if not k.startswith(f"M_A_{a['name']}_")}
            e = import_one(a, json.load(open(mp, encoding="utf-8")), mats)
            entries[a["name"]] = e
            print(f"OK  {a['name']:14s} tris {e['tris']} ölçü {e['bounds']}")
            done += 1
        except Exception as ex:
            import traceback; traceback.print_exc()
            print(f"!!! {a['name']}: {ex}")
            fail += 1
    valid = {a["name"] for a in cat["assets"]}
    entries = {k: v for k, v in entries.items() if k in valid and os.path.exists(os.path.join(ROOT, v["fbx"]))}
    os.makedirs(os.path.dirname(CATALOG), exist_ok=True)
    json.dump({"kinds": cat.get("kinds", {}), "assets": sorted(entries.values(), key=lambda e: (e["kind"], e["name"]))},
              open(CATALOG, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    used = {f"M_A_{n}_" for n in entries}
    mats = [m for k, m in sorted(mats.items()) if any(k.startswith(u) for u in used)]
    json.dump({"materials": mats}, open(MAT_JSON, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    lines = [f"{e['title']} - {e['author']} ({e['license']}) {e['url']}" for e in sorted(entries.values(), key=lambda e: e["title"])
             if e["license"] != "CC0"]
    open(CREDITS, "w", encoding="utf-8").write("\n".join(lines) + "\n")
    print(f"Asset-lər: yeni {done}, xəta {fail}, kataloqda {len(entries)}")


if __name__ == "__main__":       # import_weapons.py funksiyaları buradan götürür
    main()
    sys.stdout.flush()
    os._exit(0)                 # bpy çıxışda bəzən seqfault verir (kod 139) - iş bitib
