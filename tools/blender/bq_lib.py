"""
Baku Quarantine - Blender (bpy) ümumi köməkçi funksiyalar.
Bütün ölçülər metrdir (1 Blender vahidi = 1 m = 1 Unity vahidi).
"""
import os, math
import bpy, bmesh
from mathutils import Vector, Matrix

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
TEX_DIR = os.path.join(ROOT, "Assets", "Art", "Textures")

# Material adı -> (tekstura adı, 1 tile neçə metrdir)
MATERIALS = {
    "M_Limestone":     ("Limestone", 2.0),
    "M_Plaster":       ("Plaster", 5.0),
    "M_Cobblestone":   ("Cobblestone", 3.0),
    "M_Asphalt":       ("Asphalt", 4.0),
    "M_Concrete":      ("Concrete", 2.0),
    "M_Sandbag":       ("Sandbag", 1.5),
    "M_MetalRust":     ("MetalRust", 2.0),
    "M_Wood":          ("Wood", 1.5),
    "M_HazardStripes": ("HazardStripes", 1.0),
    "M_Window":        ("Window", 1.0),
    "M_RoofTar":       ("RoofTar", 4.0),
    "M_PlasterRuined":  ("PlasterRuined", 5.0),
    "M_LimestoneRuined":("LimestoneRuined", 2.0),
    "M_Rubble":        ("Rubble", 2.0),
    "M_Burnt":         ("Burnt", 2.0),
    "M_WindowBroken":  ("WindowBroken", 1.0),
    "M_Weeds":         ("Weeds", 1.0),
    # İçərişəhər kit-i (Poly Haven gələnə qədər prosedural teksturalar)
    "M_Ashlar":        ("Limestone", 1.8),
    "M_RubbleStone":   ("LimestoneRuined", 2.0),
    "M_PlasterOld":    ("PlasterRuined", 4.0),
    "M_TrimStone":     ("Limestone", 1.2),
    "M_FortStone":     ("FortStone", 2.2),
    "M_GlassOld":      ("Window", 1.0),
    "M_GlassBroken":   ("WindowBroken", 1.0),
    "M_WoodPainted":   ("Wood", 1.5),
    "M_WoodOld":       ("Wood", 1.5),
    "M_Iron":          ("Iron", 1.0),
    # 28 May kit-i
    "M_Ballast":       ("Rubble", 1.5),
    "M_PlatformConcrete": ("Concrete", 2.5),
    "M_SovietPlaster": ("Plaster", 6.0),
    # fasad rəng variantları (eyni tekstura, fərqli ton) - binalar bir-birinə bənzəməsin
    "M_LimestoneWarm": ("Limestone", 2.0, (1.0, 0.92, 0.78)),
    "M_LimestoneGrey": ("Limestone", 2.0, (0.86, 0.85, 0.82)),
    "M_PlasterCream":  ("Plaster", 5.0, (1.0, 0.94, 0.8)),
    "M_PlasterOchre":  ("Plaster", 5.0, (0.96, 0.8, 0.58)),
    "M_PlasterGrey":   ("Plaster", 5.0, (0.8, 0.8, 0.79)),
    "M_PlasterWhite":  ("Plaster", 5.0, (1.15, 1.13, 1.08)),    # müasir ağ fasad (vağzal podiumu, qüllə)
    # bitki örtüyü (parklar, Xan bağı)
    "M_Bark":          ("Wood", 1.0, (0.55, 0.47, 0.4)),
    "M_Leaves":        ("Leaves", 2.5),
    "M_Grass":         ("Grass", 3.0),
    "M_StoneBanded":   ("Ablaq", 2.4),          # 28 May tarixi vağzalı: zolaqlı (ablaq) daş hörgü
}
PER_FACE_UV = {"M_Window", "M_WindowBroken", "M_Weeds", "M_GlassOld", "M_GlassBroken", "M_Leaves"}
ALPHA_CUT = {"M_Weeds", "M_Leaves"}


def write_material_map(path=None):
    """Unity üçün material -> tekstura xəritəsi (ProjectSetup oxuyur)."""
    import json
    path = path or os.path.join(ROOT, "Assets", "Art", "material_map.json")
    items = []
    for k, v in MATERIALS.items():
        it = {"material": k, "texture": v[0], "tileMeters": tile_of(k)}
        if len(v) > 2:
            it["tint"] = list(v[2])
        items.append(it)
    with open(path, "w", encoding="utf-8") as f:
        json.dump({"items": items}, f, ensure_ascii=False, indent=1)


_SCALES = None


def tile_of(name):
    """Teksturanın real ölçüsü (foto-skan teksturalar üçün scales.json) - yoxdursa MATERIALS-dakı dəyər."""
    global _SCALES
    if _SCALES is None:
        import json
        pth = os.path.join(TEX_DIR, "scales.json")
        _SCALES = json.load(open(pth)) if os.path.exists(pth) else {}
    v = MATERIALS[name]
    return float(_SCALES.get(v[0], v[1]))


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.unit_settings.system = 'METRIC'
    s.unit_settings.scale_length = 1.0


def get_mat(name):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    if name in MATERIALS:
        tex = MATERIALS[name][0]
        a = nt.nodes.new("ShaderNodeTexImage")
        a.image = bpy.data.images.load(os.path.join(TEX_DIR, f"T_{tex}_Albedo.png"), check_existing=True)
        if len(MATERIALS[name]) > 2:                                   # ton (tint)
            mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'
            mix.inputs["Factor"].default_value = 1.0
            mix.inputs[7].default_value = (*MATERIALS[name][2], 1.0)
            nt.links.new(a.outputs["Color"], mix.inputs[6])
            nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
        else:
            nt.links.new(a.outputs["Color"], bsdf.inputs["Base Color"])
        if name in ALPHA_CUT:
            nt.links.new(a.outputs["Alpha"], bsdf.inputs["Alpha"])
        nimg = nt.nodes.new("ShaderNodeTexImage")
        nimg.image = bpy.data.images.load(os.path.join(TEX_DIR, f"T_{tex}_Normal.png"), check_existing=True)
        nimg.image.colorspace_settings.name = "Non-Color"
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(nimg.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
        ms = nt.nodes.new("ShaderNodeTexImage")
        ms.image = bpy.data.images.load(os.path.join(TEX_DIR, f"T_{tex}_MetallicSmoothness.png"), check_existing=True)
        ms.image.colorspace_settings.name = "Non-Color"; ms.image.alpha_mode = "CHANNEL_PACKED"
        inv = nt.nodes.new("ShaderNodeInvert")
        nt.links.new(ms.outputs["Alpha"], inv.inputs["Color"])
        nt.links.new(inv.outputs["Color"], bsdf.inputs["Roughness"])
        sep = nt.nodes.new("ShaderNodeSeparateColor")
        nt.links.new(ms.outputs["Color"], sep.inputs["Color"])
        nt.links.new(sep.outputs["Red"], bsdf.inputs["Metallic"])
    elif name == "M_LampEmissive":
        bsdf.inputs["Base Color"].default_value = (1.0, 0.75, 0.4, 1)
        bsdf.inputs["Emission Color"].default_value = (1.0, 0.7, 0.35, 1)
        bsdf.inputs["Emission Strength"].default_value = 8.0
    elif name == "M_CarPaint":
        bsdf.inputs["Base Color"].default_value = (0.25, 0.27, 0.3, 1)
        bsdf.inputs["Roughness"].default_value = 0.5
    elif name == "M_Rubber":
        bsdf.inputs["Base Color"].default_value = (0.03, 0.03, 0.03, 1)
    elif name in FLAT:
        col, rough, metal, emis = FLAT[name]
        bsdf.inputs["Base Color"].default_value = (*col, 1)
        bsdf.inputs["Roughness"].default_value = rough
        bsdf.inputs["Metallic"].default_value = metal
        if emis > 0:
            bsdf.inputs["Emission Color"].default_value = (*col, 1)
            bsdf.inputs["Emission Strength"].default_value = emis
    return m


# teksturasız materiallar: rəng, kələkötürlük, metallik, emissiya (Unity ProjectSetup eyni dəyərləri yaradır)
FLAT = {
    "M_GlassModern": ((0.22, 0.29, 0.34), 0.08, 0.4, 0.0),
    "M_Steel":       ((0.45, 0.46, 0.48), 0.4, 0.9, 0.0),
    "M_TrainPaint":  ((0.13, 0.27, 0.31), 0.55, 0.3, 0.0),
    "M_TrainStripe": ((0.75, 0.62, 0.2), 0.5, 0.2, 0.0),
    "M_MetroRed":    ((0.72, 0.04, 0.04), 0.4, 0.0, 1.5),
    "M_SignWhite":   ((0.95, 0.95, 0.92), 0.4, 0.0, 2.5),
    "M_RoadPaint":   ((0.82, 0.82, 0.78), 0.65, 0.0, 0.0),
}


def box_uv(obj, tile_m=None):
    """Dünya koordinatına görə qutu proyeksiyası: hər yerdə eyni texel sıxlığı, tikiş olmadan tile."""
    me = obj.data
    bm = bmesh.new(); bm.from_mesh(me)
    uv = bm.loops.layers.uv.verify()
    mw = obj.matrix_world
    for f in bm.faces:
        mat_name = obj.material_slots[f.material_index].material.name if obj.material_slots else ""
        t = tile_m or (tile_of(mat_name) if mat_name in MATERIALS else 2.0)
        n = (mw.to_3x3() @ f.normal)
        ax = max(range(3), key=lambda i: abs(n[i]))
        for l in f.loops:
            p = mw @ l.vert.co
            if ax == 0:   u, v = p.y * (1 if n.x > 0 else -1), p.z
            elif ax == 1: u, v = p.x * (-1 if n.y > 0 else 1), p.z
            else:         u, v = p.x, p.y
            l[uv].uv = (u / t, v / t)
        if mat_name in PER_FACE_UV:   # pəncərə/qapı/ot: hər üz tam 0..1 (təkrarlanmasın)
            us = [l[uv].uv.x for l in f.loops]; vs = [l[uv].uv.y for l in f.loops]
            du = (max(us) - min(us)) or 1; dv = (max(vs) - min(vs)) or 1
            mu, mv = min(us), min(vs)
            for l in f.loops:
                l[uv].uv = ((l[uv].uv.x - mu) / du, (l[uv].uv.y - mv) / dv)
    bm.to_mesh(me); bm.free()


def fix_inside_out(bm):
    """Qapalı hissələrdə (hər kənarı 2 üzlü: qutu, silindr, karniz...) üzlər içəri baxırsa çevirir. Açıq səthlərə (yer, otaq içi,
    pəncərə dərinliyi) toxunmur. Qaytarır: çevrilən hissə sayı."""
    bm.faces.ensure_lookup_table()
    seen, fixed = set(), 0
    for f0 in bm.faces:
        if f0 in seen: continue
        part, stack, closed, vol = [], [f0], True, 0.0
        seen.add(f0); o = f0.verts[0].co.copy()
        while stack:
            f = stack.pop(); part.append(f)
            vs = [v.co - o for v in f.verts]
            for i in range(1, len(vs) - 1): vol += vs[0].dot(vs[i].cross(vs[i + 1]))
            for e in f.edges:
                if len(e.link_faces) != 2: closed = False
                for g in e.link_faces:
                    if g not in seen: seen.add(g); stack.append(g)
        if closed and vol < -1e-7:
            bmesh.ops.reverse_faces(bm, faces=part); fixed += 1
    return fixed


def new_obj(name, bm, mat_names, collection=None):
    n = fix_inside_out(bm)
    if n: print(f"  {name}: {n} hissənin üzü çölə çevrildi")
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me)
    (collection or bpy.context.scene.collection).objects.link(ob)
    for mn in mat_names:
        ob.data.materials.append(get_mat(mn))
    return ob


def add_box(bm, size, loc=(0, 0, 0), rot_z=0.0, mat=0):
    """bm-ə qutu əlavə edir. size=(x,y,z), loc = alt mərkəz."""
    sx, sy, sz = size
    r = bmesh.ops.create_cube(bm, size=1.0)
    vs = r["verts"]
    M = Matrix.Translation(Vector(loc) + Vector((0, 0, sz / 2))) @ Matrix.Rotation(rot_z, 4, 'Z') @ Matrix.Diagonal((sx, sy, sz, 1))
    bmesh.ops.transform(bm, matrix=M, verts=vs)
    for f in {f for v in vs for f in v.link_faces}:
        f.material_index = mat
    return vs


def clip_poly(pts, x0, y0, x1, y1):
    """Çoxbucağı düzbucaqlıya kəsir (Sutherland-Hodgman). OSM-də sahil parkı kimi poliqonlar kilometrlərlə uzanır."""
    def cut(ps, ax, lim, keep_less):
        out = []
        for i in range(len(ps)):
            a, b = ps[i - 1], ps[i]
            ia, ib = (a[ax] <= lim) == keep_less, (b[ax] <= lim) == keep_less
            if ia != ib:
                t = (lim - a[ax]) / (b[ax] - a[ax]); out.append(a + (b - a) * t)
            if ib: out.append(b)
        return out
    for ax, lim, less in ((0, x0, False), (0, x1, True), (1, y0, False), (1, y1, True)):
        if len(pts) < 3: return []
        pts = cut(pts, ax, lim, less)
    return pts


def ground_plane(bm, near, far, mat=0):
    """Yer: oynanan hissə (near) bm-ə tək üst üz kimi, ətrafı ayrıca bmesh kimi qaytarılır. Altı görünməyən üzlər qurulmur:
    lightmap-in yarısını qutunun alt üzü tuturdu; uzaq halqa isə ayrı obyekt olduğu üçün lightmap-də ucuz tutulur."""
    fb = bmesh.new()
    xs = (far[0], near[0], near[2], far[2]); ys = (far[1], near[1], near[3], far[3])
    for i in range(3):
        for j in range(3):
            b = bm if (i == 1 and j == 1) else fb
            f = b.faces.new([b.verts.new((x, y, 0.0)) for x, y in ((xs[i], ys[j]), (xs[i + 1], ys[j]), (xs[i + 1], ys[j + 1]), (xs[i], ys[j + 1]))])
            f.material_index = mat
    return fb


def drop_undersides(bm, z=0.001):
    """Yerə söykənən üzləri (yol zolaqlarının altı) silir - heç vaxt görünmür."""
    bm.normal_update()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.normal.z < -0.99 and all(v.co.z <= z for v in f.verts)], context='FACES')


def add_cyl(bm, r1, r2, h, loc=(0, 0, 0), seg=16, mat=0, caps=True, rot=None):
    res = bmesh.ops.create_cone(bm, cap_ends=caps, cap_tris=False, segments=seg, radius1=r1, radius2=r2, depth=h)
    vs = res["verts"]
    M = Matrix.Translation(Vector(loc) + Vector((0, 0, h / 2)))
    if rot is not None:
        M = Matrix.Translation(Vector(loc)) @ rot @ Matrix.Translation((0, 0, 0))
    bmesh.ops.transform(bm, matrix=M, verts=vs)
    for f in {f for v in vs for f in v.link_faces}:
        f.material_index = mat
    return vs


def finalize(ob, uv=True, smooth_angle=None):
    if uv:
        box_uv(ob)
    for p in ob.data.polygons:
        p.use_smooth = False
    return ob


def tri_count(objs=None):
    objs = objs or [o for o in bpy.data.objects if o.type == 'MESH']
    dg = bpy.context.evaluated_depsgraph_get()
    t = 0
    for o in objs:
        me = o.evaluated_get(dg).to_mesh()
        me.calc_loop_triangles(); t += len(me.loop_triangles)
        o.evaluated_get(dg).to_mesh_clear()
    return t


def export_fbx(path, objects=None):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    objs = objects or [o for o in bpy.data.objects]
    for o in objs:
        o.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True,
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        object_types={'MESH', 'EMPTY'}, use_mesh_modifiers=True,
        mesh_smooth_type='FACE', path_mode='RELATIVE', embed_textures=False,
        add_leaf_bones=False)


def render_preview(path, cam_loc, target, lens=35, res=(1280, 720), night=False, samples=24):
    s = bpy.context.scene
    s.render.engine = 'CYCLES'
    s.cycles.device = 'CPU'; s.cycles.samples = samples; s.cycles.use_denoising = True
    s.render.resolution_x, s.render.resolution_y = res
    cam_d = bpy.data.cameras.new("PreviewCam"); cam_d.lens = lens; cam_d.clip_end = 2000
    cam = bpy.data.objects.new("PreviewCam", cam_d); s.collection.objects.link(cam)
    cam.location = cam_loc
    d = Vector(target) - Vector(cam_loc)
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    s.camera = cam
    if not s.world:
        s.world = bpy.data.worlds.new("World")
    s.world.use_nodes = True
    bg = s.world.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.05, 0.06, 0.09, 1) if night else (0.6, 0.7, 0.85, 1)
    bg.inputs[1].default_value = 0.4 if night else 1.0
    sun_d = bpy.data.lights.new("PreviewSun", 'SUN'); sun_d.energy = 0.6 if night else 3.5
    sun_d.color = (0.6, 0.7, 1.0) if night else (1, 0.95, 0.85)
    sun = bpy.data.objects.new("PreviewSun", sun_d); s.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(50), 0, math.radians(35))
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)
    for o in (cam, sun):
        bpy.data.objects.remove(o)
