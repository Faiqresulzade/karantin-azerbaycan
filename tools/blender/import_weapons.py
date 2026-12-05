"""
Silah modelləri (tools/assets/weapons.json -> cache/assets/<Name>/, Sketchfab CC-BY) -> Unity:
  - glTF import, bütün meshlər bir obyektə (qollar: skelet saxlanılır, ayrıca yol)
  - istiqamət: lülə Unity +Z (Blender -Y), yuxarı Unity +Y (Blender +Z), uzunluq = "len" metr, mərkəz = sərhəd qutusunun mərkəzi
      avtomatik: ən uzun ox = lülə oxu; iki ucdan ensizi = lülə ucu (stok/dəstək tərəfi qalın olur);
      qalan iki oxdan böyüyü = hündürlük; lülə ucu hündürlüyün yuxarı yarısındadırsa yuxarı düzgündür
      əl ilə: "flip" (ön/arxa), "upside" (alt/üst), "rot" [x,y,z] dərəcə (avtomatikdən əvvəl), "round" (qumbara: istiqamət yoxdur)
      "cluster": vitrin modelləri (yanında güllə, ikinci bıçaq) - yalnız ən böyük bitişik hissə saxlanılır
  - "Muzzle" boş obyekti lülə ucunun mərkəzində (WeaponSystem.View atəş alovunu buraya qoyur)
  - LOD0 (maxTris), LOD1 (30%, dünya modeli/digər oyunçular üçün)
  - Assets/Models/Weapons/SM_W_<Name>.fbx, Assets/Art/Textures/Weapons/<Name>/T_A_<Name>_<k>_*.png,
    Assets/Art/weapon_materials.json (ProjectSetup materialları yaradır), Assets/Resources/weapon_catalog.json,
    Assets/Resources/credits_weapons.txt, preview/weapons/<Name>.png və preview/weapons/_sheet.png (hamısı sağa baxır, nişangah yuxarı)
İstifadə (CI): python tools/blender/import_weapons.py [--force] [--only Ad1,Ad2]
"""
import json, math, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
from mathutils import Matrix
from bq_lib import reset_scene, export_fbx, render_preview
from import_assets import export_material, tri_count, decimated_copy, rel
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
CACHE = os.path.join(ROOT, "cache", "assets")
CAT = os.path.join(ROOT, "tools", "assets", "weapons.json")
FBX_DIR = os.path.join(ROOT, "Assets", "Models", "Weapons")
TEX_ROOT = os.path.join(ROOT, "Assets", "Art", "Textures", "Weapons")
MAT_JSON = os.path.join(ROOT, "Assets", "Art", "weapon_materials.json")
CATALOG = os.path.join(ROOT, "Assets", "Resources", "weapon_catalog.json")
CREDITS = os.path.join(ROOT, "Assets", "Resources", "credits_weapons.txt")
PREV = os.path.join(ROOT, "preview", "weapons")
END = 0.12          # lülə/stok ucunun kəsiyini ölçmək üçün uzunluğun payı
TIP = 0.03          # lülə ucu (Muzzle) üçün


# ---------------------------------------------------------------------------------------------- həndəsə
def bbox_world(o):
    pts = np.array([o.matrix_world @ v.co for v in o.data.vertices]) if len(o.data.vertices) else np.zeros((1, 3))
    return pts.min(0), pts.max(0)


def merge_meshes(name, drop_enclosing=False):
    """Bütün meshləri dünya koordinatında bir obyektə birləşdirir (Sketchfab ierarxiyası, skelet pozası tətbiq olunur).
    drop_enclosing: qalan hamısını içinə alan obyekti (vitrin kürəsi/fon) atır."""
    meshes = [o for o in bpy.data.objects if o.type == 'MESH' and not o.hide_render]
    if not meshes:
        meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    if not meshes:
        raise RuntimeError("mesh yoxdur")
    if drop_enclosing and len(meshes) > 1:
        boxes = {o.name: bbox_world(o) for o in meshes}
        for o in list(meshes):
            others = [boxes[m.name] for m in meshes if m is not o]
            lo = np.min([b[0] for b in others], 0); hi = np.max([b[1] for b in others], 0)
            blo, bhi = boxes[o.name]
            if np.all(blo <= lo) and np.all(bhi >= hi) and np.prod(bhi - blo) > 3 * np.prod(hi - lo):
                print("   atıldı (hamısını əhatə edir):", o.name)
                meshes.remove(o)
    print("   obyektlər:", ", ".join(f"{o.name}({len(o.data.vertices)})" for o in meshes)[:600])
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
        while len(me.uv_layers) > 1:
            me.uv_layers.remove(me.uv_layers[-1])
        if len(me.uv_layers):
            me.uv_layers[0].name = "UVMap"
        for ca in list(me.color_attributes):
            me.color_attributes.remove(ca)
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
    me_all = bpy.data.meshes.new(name)
    bm.to_mesh(me_all); bm.free()
    for m in gmats:
        me_all.materials.append(m)
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    ob = bpy.data.objects.new(name, me_all)
    bpy.context.scene.collection.objects.link(ob)
    return ob, gmats


def keep_main_cluster(ob):
    """Bitişik hissələri qruplaşdırır (sərhəd qutuları kəsişən hissələr bir qrupdur), ən çox təpəli qrup saxlanılır."""
    me = ob.data
    n = len(me.vertices)
    if n == 0:
        return
    parent = np.arange(n)

    def find(i):
        r = i
        while parent[r] != r:
            r = parent[r]
        while parent[i] != r:
            parent[i], i = r, parent[i]
        return r
    ed = np.empty(len(me.edges) * 2, np.int64); me.edges.foreach_get("vertices", ed); ed = ed.reshape(-1, 2)
    for a, b in ed:
        ra, rb = find(a), find(b)
        if ra != rb:
            parent[ra] = rb
    roots = np.array([find(i) for i in range(n)])
    co = np.empty(n * 3, np.float64); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    comps, inv = np.unique(roots, return_inverse=True)
    k = len(comps)
    lo = np.full((k, 3), np.inf); hi = np.full((k, 3), -np.inf); cnt = np.bincount(inv, minlength=k)
    np.minimum.at(lo, inv, co); np.maximum.at(hi, inv, co)
    margin = 0.01 * float((co.max(0) - co.min(0)).max())
    cp = np.arange(k)

    def cf(i):
        while cp[i] != i:
            cp[i] = cp[cp[i]]; i = cp[i]
        return i
    for i in range(k):                              # sərhəd qutuları kəsişən hissələri birləşdir (vint, nişangah, lülə)
        ov = np.all((lo[i] - margin <= hi) & (hi[i] + margin >= lo), axis=1)
        for j in np.nonzero(ov)[0]:
            ri, rj = cf(i), cf(int(j))
            if ri != rj:
                cp[ri] = rj
    groups = np.array([cf(i) for i in range(k)])
    gsum = {}
    for i, g in enumerate(groups):
        gsum[g] = gsum.get(g, 0) + int(cnt[i])
    best = max(gsum, key=gsum.get)
    keep_comp = groups == best
    keep_v = keep_comp[inv]
    drop = int((~keep_v).sum())
    print(f"   cluster: {len(gsum)} qrup, saxlanılan {gsum[best]}/{n} təpə")
    if drop == 0:
        return
    bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.nonzero(~keep_v)[0]], context='VERTS')
    bm.to_mesh(me); bm.free()


def coords(me):
    co = np.empty(len(me.vertices) * 3, np.float64); me.vertices.foreach_get("co", co)
    return co.reshape(-1, 3)


def orient(ob, a):
    """Lülə -> Blender -Y, yuxarı -> +Z, uzunluq -> a['len'], mərkəz -> başlanğıc. Qaytarır: (muzzle, info)."""
    me = ob.data
    if a.get("rot"):
        rx, ry, rz = (math.radians(v) for v in a["rot"])
        me.transform(Matrix.Rotation(rz, 4, 'Z') @ Matrix.Rotation(ry, 4, 'Y') @ Matrix.Rotation(rx, 4, 'X'))
    co = coords(me)
    lo, hi = co.min(0), co.max(0)
    ext = hi - lo
    info = {}
    if a.get("round"):
        R = Matrix.Identity(4)
    else:
        L = int(np.argmax(ext))
        rest = [i for i in range(3) if i != L]
        H, W = (rest[0], rest[1]) if ext[rest[0]] >= ext[rest[1]] else (rest[1], rest[0])
        t = (co[:, L] - lo[L]) / max(ext[L], 1e-9)

        def area(mask):
            if mask.sum() < 3:
                return 0.0
            c = co[mask]
            return float((c[:, H].max() - c[:, H].min()) * (c[:, W].max() - c[:, W].min()))
        a_min, a_max = area(t < END), area(t > 1 - END)
        front_min = a_min <= a_max                      # ensiz uc = lülə
        if a.get("flip"):
            front_min = not front_min
        tip = co[(t < TIP) if front_min else (t > 1 - TIP)]
        hc = (float(tip[:, H].mean()) - lo[H]) / max(ext[H], 1e-9) if len(tip) else 0.5
        up_pos = hc >= 0.5                              # lülə ucu yuxarı yarıda
        if a.get("upside"):
            up_pos = not up_pos
        f = np.zeros(3); f[L] = -1.0 if front_min else 1.0
        u = np.zeros(3); u[H] = 1.0 if up_pos else -1.0
        sy = -f                                         # mənbədə Blender +Y-yə gedən istiqamət (lülə -Y-yə)
        sz = u
        sx = np.cross(sy, sz)
        R = Matrix(((sx[0], sx[1], sx[2], 0), (sy[0], sy[1], sy[2], 0), (sz[0], sz[1], sz[2], 0), (0, 0, 0, 1)))
        info = {"axis": "XYZ"[L], "endArea": [round(a_min, 5), round(a_max, 5)], "tipHeight": round(hc, 2)}
    me.transform(R)
    co = coords(me)
    lo, hi = co.min(0), co.max(0)
    ext = hi - lo
    s = 1.0
    if a.get("len"):
        dim = ext[1] if not a.get("round") else float(ext.max())
        if dim > 1e-6:
            s = a["len"] / dim
    me.transform(Matrix.Scale(s, 4) @ Matrix.Translation(tuple(-(lo + hi) / 2)))
    co = coords(me)
    lo, hi = co.min(0), co.max(0)
    tip = co[co[:, 1] < lo[1] + (hi[1] - lo[1]) * TIP]
    mz = (float(tip[:, 0].mean()), float(lo[1]), float(tip[:, 2].mean())) if len(tip) else (0.0, float(lo[1]), 0.0)
    info["scale"] = round(s, 4)
    return mz, info


# ---------------------------------------------------------------------------------------------- bir silah
def materials_out(gmats, name, objs, mats_out):
    tex_dir = os.path.join(TEX_ROOT, name)
    for k, m in enumerate(gmats):
        e = export_material(m, name, k, tex_dir)
        e["name"] = e["name"].replace("M_A_", "M_W_", 1)
        mats_out[e["name"]] = e
        newm = bpy.data.materials.new(e["name"])
        for o in objs:
            if o.type != 'MESH':
                continue
            for si, sm in enumerate(o.data.materials):
                if sm is m:
                    o.data.materials[si] = newm


def preview(path, L, mz=None):
    mark = None
    if mz is not None:                                  # lülə ucunu qırmızı nöqtə ilə göstər (yalnız önizləmədə)
        bpy.ops.mesh.primitive_uv_sphere_add(radius=max(0.004, L * 0.012), location=mz)
        mark = bpy.context.active_object
        m = bpy.data.materials.new("PreviewMark"); m.use_nodes = True
        b = m.node_tree.nodes.get("Principled BSDF")
        b.inputs["Base Color"].default_value = (1, 0, 0, 1)
        em = b.inputs.get("Emission Color") or b.inputs.get("Emission")
        em.default_value = (1, 0, 0, 1); b.inputs["Emission Strength"].default_value = 5.0
        mark.data.materials.append(m)
    try:                                                # sağ tərəfdən (Unity +X = Blender -X): lülə şəkildə sağa baxır
        render_preview(path, (-L * 1.7, 0, L * 0.14), (0, 0, 0), lens=50, res=(560, 320), samples=12)
    except Exception as ex:
        print("   önizləmə alınmadı:", ex)
    if mark is not None:
        bpy.data.objects.remove(mark, do_unlink=True)


def import_weapon(a, meta, mats_out):
    reset_scene()
    path = os.path.join(CACHE, a["name"], meta["file"])
    bpy.ops.import_scene.gltf(filepath=path)
    name = a["name"]
    ob, gmats = merge_meshes(name, a.get("dropEnclosing", False))
    if a.get("cluster"):
        keep_main_cluster(ob)
    mz, info = orient(ob, a)
    co = coords(ob.data)
    bounds = (co.max(0) - co.min(0)).round(4).tolist()
    t0 = tri_count(ob)
    r0 = min(1.0, a.get("maxTris", 40000) / max(1, t0))
    lods = [decimated_copy(ob, r0, f"SM_W_{name}_LOD0"), decimated_copy(ob, r0 * 0.3, f"SM_W_{name}_LOD1")]
    bpy.data.objects.remove(ob, do_unlink=True)
    tris = [tri_count(o) for o in lods]
    lods[1].hide_render = True
    preview(os.path.join(PREV, name + ".png"), max(bounds), mz)
    lods[1].hide_render = False
    materials_out(gmats, name, lods, mats_out)
    root = bpy.data.objects.new(f"SM_W_{name}", None)
    bpy.context.scene.collection.objects.link(root)
    muzzle = bpy.data.objects.new("Muzzle", None)
    bpy.context.scene.collection.objects.link(muzzle)
    muzzle.location = mz
    for o in lods + [muzzle]:
        o.parent = root
    out = os.path.join(FBX_DIR, f"SM_W_{name}.fbx")
    export_fbx(out, [root, muzzle] + lods)
    return {"name": name, "key": a["key"], "fbx": rel(out), "tris": tris, "bounds": bounds, "muzzle": [round(v, 4) for v in mz],
            "orient": info, "title": a.get("title", name), "author": a.get("author", ""), "license": a.get("license", ""),
            "url": f"https://sketchfab.com/3d-models/{a['uid']}"}


def import_rigged(a, meta, mats_out):
    """Birinci şəxs qollar: skelet saxlanılır (mesh birləşdirilmir), ölçü olduğu kimi."""
    reset_scene()
    bpy.ops.import_scene.gltf(filepath=os.path.join(CACHE, a["name"], meta["file"]))
    name = a["name"]
    arm = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    if not arm:
        return import_weapon(a, meta, mats_out)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    print("   skelet:", arm[0].name, "sümük", len(arm[0].data.bones), "mesh", len(meshes))
    gmats = []
    for o in meshes:
        for s in o.data.materials:
            if s not in gmats:
                gmats.append(s)
    materials_out(gmats, name, meshes, mats_out)
    for o in bpy.data.objects:                          # animasiyaları at (Mixamo/öz animasiyalarımız istifadə olunacaq)
        if o.animation_data:
            o.animation_data_clear()
    pts = np.concatenate([np.array([o.matrix_world @ v.co for v in o.data.vertices]) for o in meshes])
    bounds = (pts.max(0) - pts.min(0)).round(4).tolist()
    L = max(bounds)
    c = (pts.max(0) + pts.min(0)) / 2
    try:
        render_preview(os.path.join(PREV, name + ".png"), (c[0] - L * 0.9, c[1] - L * 1.2, c[2] + L * 0.6), tuple(c), lens=45, res=(560, 320), samples=12)
    except Exception as ex:
        print("   önizləmə alınmadı:", ex)
    out = os.path.join(FBX_DIR, f"SM_W_{name}.fbx")
    os.makedirs(FBX_DIR, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    for o in bpy.data.objects:
        if o.type in ('ARMATURE', 'MESH', 'EMPTY'):
            o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=False, object_types={'ARMATURE', 'MESH', 'EMPTY'},
                             use_mesh_modifiers=False, mesh_smooth_type='FACE', path_mode='RELATIVE', embed_textures=False,
                             add_leaf_bones=False, bake_anim=False, primary_bone_axis='Y', secondary_bone_axis='X')
    return {"name": name, "key": a["key"], "fbx": rel(out), "tris": [sum(tri_count(o) for o in meshes)], "bounds": bounds,
            "bones": len(arm[0].data.bones), "title": a.get("title", name), "author": a.get("author", ""),
            "license": a.get("license", ""), "url": f"https://sketchfab.com/3d-models/{a['uid']}"}


# ---------------------------------------------------------------------------------------------- hamısı
def contact_sheet(entries):
    tiles = []
    for e in entries:
        p = os.path.join(PREV, e["name"] + ".png")
        if os.path.exists(p):
            try:
                tiles.append((e, Image.open(p).convert("RGB")))
            except Exception as ex:                       # LFS göstəricisi və ya pozuq fayl: vərəqdə keçilir
                print(f"   önizləmə oxunmadı ({e['name']}): {ex}")
    if not tiles:
        return
    tw, th, cols = 560, 320, 4
    rows = (len(tiles) + cols - 1) // cols
    sheet = Image.new("RGB", (tw * cols, (th + 22) * rows), (24, 24, 26))
    d = ImageDraw.Draw(sheet)
    for i, (e, im) in enumerate(tiles):
        x, y = (i % cols) * tw, (i // cols) * (th + 22)
        sheet.paste(im.resize((tw, th)), (x, y))
        o = e.get("orient", {})
        d.text((x + 6, y + th + 4), f"{e['key']} {e['name']}  {e['tris'][0]} tris  {e['bounds']}  {o.get('axis', '')} {o.get('tipHeight', '')}", fill=(230, 230, 230))
    sheet.save(os.path.join(PREV, "_sheet.png"), optimize=True)


def main():
    cat = json.load(open(CAT, encoding="utf-8"))
    items = cat.get("items") or cat.get("assets") or []
    only = set(sys.argv[sys.argv.index("--only") + 1].split(",")) if "--only" in sys.argv else None
    old = json.load(open(CATALOG, encoding="utf-8")) if os.path.exists(CATALOG) else {"weapons": []}
    entries = {e["name"]: e for e in old.get("weapons", [])}
    mats = {m["name"]: m for m in json.load(open(MAT_JSON, encoding="utf-8")).get("materials", [])} if os.path.exists(MAT_JSON) else {}
    os.makedirs(PREV, exist_ok=True)
    done = fail = 0
    for a in items:
        if only and a["name"] not in only:
            continue
        mp = os.path.join(CACHE, a["name"], "meta.json")
        if not os.path.exists(mp):
            print(f"--- {a['name']}: keşdə yoxdur (Sketchfab yüklənmədi?)")
            continue
        fbx = os.path.join(FBX_DIR, f"SM_W_{a['name']}.fbx")
        if os.path.exists(fbx) and a["name"] in entries and "--force" not in sys.argv and not only:
            continue
        try:
            mats = {k: v for k, v in mats.items() if not k.startswith(f"M_W_{a['name']}_")}
            meta = json.load(open(mp, encoding="utf-8"))
            e = import_rigged(a, meta, mats) if a["key"] == "arms" else import_weapon(a, meta, mats)
            entries[a["name"]] = e
            print(f"OK  {a['key']:10s} {a['name']:15s} tris {e['tris']} ölçü {e['bounds']} {e.get('orient', '')}")
            done += 1
        except Exception as ex:
            import traceback; traceback.print_exc()
            print(f"!!! {a['name']}: {ex}")
            fail += 1
    valid = {a["name"] for a in items}
    entries = {k: v for k, v in entries.items() if k in valid and os.path.exists(os.path.join(ROOT, v["fbx"]))}
    order = {a["name"]: i for i, a in enumerate(items)}
    ordered = sorted(entries.values(), key=lambda e: order.get(e["name"], 999))
    os.makedirs(os.path.dirname(CATALOG), exist_ok=True)
    json.dump({"weapons": ordered}, open(CATALOG, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    used = {f"M_W_{n}_" for n in entries}
    json.dump({"materials": [m for k, m in sorted(mats.items()) if any(k.startswith(u) for u in used)]},
              open(MAT_JSON, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    lines = [f"{e['title']} - {e['author']} ({e['license']}) {e['url']}" for e in sorted(ordered, key=lambda e: e["title"]) if e["license"] != "CC0"]
    open(CREDITS, "w", encoding="utf-8").write("\n".join(lines) + "\n")
    contact_sheet(ordered)
    print(f"Silahlar: yeni {done}, xəta {fail}, kataloqda {len(entries)}")


main()
sys.stdout.flush()
os._exit(0)
