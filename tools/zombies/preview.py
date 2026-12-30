"""Karantin Azərbaycan - zombilərin yoxlama şəkli (Blender, Cycles): gecə lampası altında bütöv bədən + üz.

  python3 preview.py <priv Assets> <npz> <make_zombies çıxışı (Assets)> <şəkil.jpg> [açar ...] [--clip Zombie@Walking] [--f 0.3] [--flat] [--face]
"orig:<model adı>" - layihədəki modelin özü (müqayisə üçün). Mesh oyundakı kimi ~13 min üçbucağa endirilir, kirpiklər atılır.
"""
import argparse, math, os, sys
import bpy, numpy as np
from mathutils import Vector
from PIL import Image, ImageDraw, ImageFilter
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import face as fc
from skins import SKINS

ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("npz"); ap.add_argument("tex"); ap.add_argument("out"); ap.add_argument("keys", nargs="*")
ap.add_argument("--clip", default=""); ap.add_argument("--f", type=float, default=0.3); ap.add_argument("--flat", action="store_true"); ap.add_argument("--face", action="store_true"); ap.add_argument("--back", action="store_true")
ap.add_argument("--samples", type=int, default=14); ap.add_argument("--h", type=int, default=560); ap.add_argument("--cols", type=int, default=2); ap.add_argument("--tris", type=int, default=13000); ap.add_argument("--yaw", type=float, default=16); ap.add_argument("--noglow", action="store_true"); ap.add_argument("--body", default="", help="oyundakı bədən dili: L/R sallanan qol, U uzanan qollar, + baş kameraya")
a = ap.parse_args(); MX = a.src + "/Imported/Mixamo/"

def scene():
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = a.samples; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 2
    sc.render.threads_mode = "FIXED"; sc.render.threads = 2; w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; b = w.node_tree.nodes["Background"].inputs
    b[0].default_value = (0.40, 0.45, 0.55, 1) if a.flat else (0.16, 0.20, 0.34, 1); b[1].default_value = 0.7 if a.flat else 0.30
    sc.view_settings.view_transform = "Standard" if a.flat else "AgX"; sc.render.image_settings.file_format = "PNG"; return sc

def material(m, diff, nrm, hair):
    m.use_nodes = True; t = m.node_tree; t.nodes.clear(); o = t.nodes.new("ShaderNodeOutputMaterial"); s = t.nodes.new("ShaderNodeBsdfPrincipled"); t.links.new(s.outputs[0], o.inputs[0]); s.inputs["Metallic"].default_value = 0
    i = t.nodes.new("ShaderNodeTexImage"); i.image = bpy.data.images.load(diff); src = i.outputs[0]; i.image.alpha_mode = "CHANNEL_PACKED"
    if hair:
        mul = t.nodes.new("ShaderNodeMix"); mul.data_type = "RGBA"; mul.blend_type = "MULTIPLY"; mul.inputs[0].default_value = 1; mul.inputs[7].default_value = (*hair, 1); t.links.new(src, mul.inputs[6]); src = mul.outputs[2]
        g = t.nodes.new("ShaderNodeMath"); g.operation = "GREATER_THAN"; g.inputs[1].default_value = 0.4; t.links.new(i.outputs[1], g.inputs[0]); t.links.new(g.outputs[0], s.inputs["Alpha"]); s.inputs["Roughness"].default_value = 0.55
    else:
        r = t.nodes.new("ShaderNodeMath"); r.operation = "SUBTRACT"; r.inputs[0].default_value = 1; t.links.new(i.outputs[1], r.inputs[1]); t.links.new(r.outputs[0], s.inputs["Roughness"])
    t.links.new(src, s.inputs["Base Color"])
    if nrm:
        n = t.nodes.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(nrm); n.image.colorspace_settings.name = "Non-Color"; nm = t.nodes.new("ShaderNodeNormalMap"); t.links.new(n.outputs[0], nm.inputs[1]); t.links.new(nm.outputs[0], s.inputs["Normal"])

def one(key):
    sc = scene(); orig = key.startswith("orig:"); S = None if orig else SKINS[key]; model = key[5:] if orig else S["model"]
    bpy.ops.import_scene.fbx(filepath=f"{MX}Characters/{model}.fbx", use_anim=False)
    arm = [o for o in sc.objects if o.type == "ARMATURE"][0]; ms = [o for o in sc.objects if o.type == "MESH"]; eyes = []
    if not orig:
        for o in list(ms):
            if "yelash" in o.name or "yeleash" in o.name or any(x in o.name for x in S.get("drop", [])): ms.remove(o); bpy.data.objects.remove(o)
        d = np.load(f"{a.npz}/{model}.npz"); f = fc.Face(d); D = fc.deform(f, seed=S["seed"], **S.get("face", {})); o = [o for o in ms if o.name == f.part][0]
        M = np.array(o.matrix_world)[:3, :3]; raw = d[f.part + "|raw"] + D @ np.linalg.inv(M).T; o.data.vertices.foreach_set("co", raw.ravel()); o.data.update()
        import bmesh, struct
        by = open(f"{a.tex}/Imported/Mixamo/Zombies/{key}/Z_{key.capitalize()}_Face.bytes", "rb").read(); q = 4; n0 = struct.unpack_from("<i", by, q)[0]; q += 4 + n0 * 32; n1 = struct.unpack_from("<i", by, q)[0]; X = np.frombuffer(by, np.float32, n1 * 8, q + 4).reshape(-1, 8); q += 4 + n1 * 32; n2 = struct.unpack_from("<i", by, q)[0]; F = np.frombuffer(by, np.int32, n2 * 3, q + 4).reshape(-1, 3)
        bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); keep = set(f.lip.tolist()); bmesh.ops.delete(bm, geom=[bm.verts[i] for i in f.vb if i not in keep], context="VERTS"); bm.to_mesh(o.data); bm.free()
        g = bpy.data.meshes.new("mouth"); M4 = np.array(o.matrix_world); g.from_pydata(((X[:, 2:5] - M4[:3, 3]) @ np.linalg.inv(M).T).tolist(), [], F.tolist()); uvl = g.uv_layers.new(); [setattr(uvl.data[l.index], "uv", X[l.vertex_index, :2].tolist()) for l in g.loops]; mo = bpy.data.objects.new("mouth", g); sc.collection.objects.link(mo); mo.matrix_world = o.matrix_world; mo.parent = arm; mo.matrix_world = o.matrix_world
        g.materials.append([m for m in o.data.materials if m and "hair" not in m.name.lower()][0]); vg = mo.vertex_groups.new(name=[b.name for b in arm.data.bones if b.name.endswith(":Head")][0]); vg.add(list(range(n1)), 1.0, "REPLACE"); mo.modifiers.new("a", "ARMATURE").object = arm; ms.append(mo)
        nm = "Z_" + key.capitalize(); td = f"{a.tex}/Imported/Mixamo/Zombies/{key}/{nm}"; ht = S.get("hair_tex", (S["model"], S["tex"]))
        for m in {m for o in ms for m in o.data.materials if m}: 
            h = "hair" in m.name.lower(); material(m, f"{MX}Characters/Textures/{ht[0]}/{ht[1]}_1002_Diffuse.png" if h else td + "_Diffuse.png", None if h else td + "_Normal.png", S.get("hair", (0.5, 0.46, 0.4)) if h else None)
        for o in ms:
            if hasattr(o.data, "free_normals_split") : pass
            if o.data.has_custom_normals: bpy.context.view_layer.objects.active = o; bpy.ops.mesh.customdata_custom_splitnormals_clear()
            o.data.shade_smooth()
        tot = sum(len(o.data.loop_triangles) or (o.data.calc_loop_triangles() or len(o.data.loop_triangles)) for o in ms)
        if a.tris and tot > a.tris:
            for o in [o for o in ms if o.name != "mouth"]: x = o.modifiers.new("d", "DECIMATE"); x.ratio = max(a.tris / tot, min(1.0, 500 / max(1, len(o.data.loop_triangles)))); o.modifiers.move(len(o.modifiers) - 1, 0)
    else:
        for m in bpy.data.materials:
            for b in [x for x in (m.node_tree.nodes if m.node_tree else []) if x.type == "BSDF_PRINCIPLED"]:
                for i in ("Metallic", "Roughness"):
                    for l in list(b.inputs[i].links): m.node_tree.links.remove(l)
                b.inputs["Metallic"].default_value = 0; b.inputs["Roughness"].default_value = 0.75
    if a.clip:
        before = set(bpy.data.actions); bo = set(bpy.data.objects); cd = "Boss" if a.clip.startswith("Mutant") else "Player" if a.clip.split("@")[0] in ("Rifle", "Pistol", "Player") else "Zombie"
        bpy.ops.import_scene.fbx(filepath=f"{MX}Anims/{cd}/{a.clip}.fbx"); act = [x for x in bpy.data.actions if x not in before][0]
        for o in [o for o in bpy.data.objects if o not in bo]: bpy.data.objects.remove(o)
        pre = arm.pose.bones[0].name.split(":")[0]
        for c in act.layers[0].strips[0].channelbags[0].fcurves: c.data_path = c.data_path.replace("mixamorig:", pre + ":")
        arm.animation_data_create(); arm.animation_data.action = act; arm.animation_data.action_slot = act.slots[0]; r = act.frame_range; sc.frame_set(int(r[0] + (r[1] - r[0]) * a.f))
    if a.body:                                                                                 # ZombieVisual.Body.cs-in təxmini
        from mathutils import Quaternion as Qt
        act_ = arm.animation_data.action if arm.animation_data else None
        PB = lambda n: [b for b in arm.pose.bones if b.name.endswith(":" + n)][0]; W3 = arm.matrix_world; wp = lambda n: W3 @ PB(n).head
        pose = {b.name: b.matrix_basis.copy() for b in arm.pose.bones}; arm.animation_data_clear()
        for b in arm.pose.bones: b.matrix_basis = pose[b.name]
        bpy.context.view_layer.update()
        def turn(n, q): b = PB(n); w = W3 @ b.matrix; h = w.translation.copy(); r = q.to_matrix().to_4x4() @ w; r.translation = h; b.matrix = W3.inverted() @ r; bpy.context.view_layer.update()
        part = lambda c, w, k: Qt().slerp(c.rotation_difference(w), k); fw_ = Vector((0, -1, 0)); turn("Spine1", Qt(fw_, math.radians(5)))
        for sd, S_ in ((1, "Left"), (-1, "Right")):
            hang = S_[0] in a.body
            if hang or "U" in a.body:
                w = Vector((sd * 0.16, -0.08, -1)) if hang else Vector((sd * 0.16, -1, 0.05)); turn(S_ + "Arm", part(wp(S_ + "ForeArm") - wp(S_ + "Arm"), w, 0.78)); turn(S_ + "ForeArm", part(wp(S_ + "Hand") - wp(S_ + "ForeArm"), Vector((0, -0.18, -1)) if hang else w, 0.62))
        hb = PB("Head"); f_ = (W3.to_3x3() @ hb.matrix.to_3x3() @ (W3.to_3x3() @ hb.bone.matrix_local.to_3x3()).inverted()) @ fw_; f_.normalize(); q = f_.rotation_difference(Vector((0.25, -1, 0)).normalized())
        if q.angle > math.radians(58): q = Qt(q.axis, math.radians(58))
        turn("Neck", Qt().slerp(q, 0.4)); turn("Head", Qt().slerp(q, 0.6))
    bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get(); V = []
    for o in ms:
        e = o.evaluated_get(dg); me = e.to_mesh(); q = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get("co", q); W = np.array(e.matrix_world); V.append(q.reshape(-1, 3) @ W[:3, :3].T + W[:3, 3]); e.to_mesh_clear()
    V = np.concatenate(V); lo, hi = V.min(0), V.max(0); H = hi[2] - lo[2]; k = H / 1.78 if not a.clip else 1.0; cx, cy = (lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2
    hb = [b for b in arm.pose.bones if b.name.endswith(":Head")][0]; hp = arm.matrix_world @ hb.head; R = (arm.matrix_world.to_3x3() @ hb.matrix.to_3x3()); rest = arm.matrix_world.to_3x3() @ hb.bone.matrix_local.to_3x3(); Q = R @ rest.inverted(); Q.normalize()
    if not orig:
        for e in f.eyes: v = Vector(e + D[f.ve[np.argmin(np.linalg.norm(f.P[f.ve] - e, axis=1))]] + [0, -0.013, 0]) - Vector(d["bone_Head"]); eyes.append(hp + Q @ v)
    fwd = Q @ Vector((0, -1, 0)); fw = Vector((fwd.x, fwd.y, fwd.z * 0.5)).normalized()
    if a.back: fw = -fw
    def light(t, pos, col, e, size=0.4):
        l = bpy.data.lights.new("l", t); l.color = col; l.energy = e
        if t == "AREA": l.size = size
        o = bpy.data.objects.new("l", l); o.location = pos; sc.collection.objects.link(o); o.rotation_euler = (Vector((cx, cy, 1.2 * k)) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
    yaw = math.atan2(fw.y, fw.x); P = lambda ang, r, z: Vector((cx + math.cos(yaw + math.radians(ang)) * r * k, cy + math.sin(yaw + math.radians(ang)) * r * k, z * k))
    if a.flat: light("AREA", P(-40, 4, 3.5), (1, 1, 1), 260 * k * k, 2)
    else: light("AREA", P(-48, 2.8, 3.4), (1.0, 0.74, 0.42), 190 * k * k, 0.5); light("AREA", P(150, 3, 3.2), (0.42, 0.55, 1.0), 110 * k * k, 1.0); light("AREA", P(35, 3.5, 1.6), (0.55, 0.65, 1.0), 26 * k * k, 1.5)
    if not a.flat:
        g = bpy.data.meshes.new("g"); g.from_pydata([(-6, -6, 0), (6, -6, 0), (6, 6, 0), (-6, 6, 0)], [], [(0, 1, 2, 3)]); go = bpy.data.objects.new("g", g); sc.collection.objects.link(go); mt = bpy.data.materials.new("g"); mt.use_nodes = True; mt.node_tree.nodes["Principled BSDF"].inputs[0].default_value = (0.045, 0.04, 0.036, 1); g.materials.append(mt); go.location.z = lo[2]
    cam = bpy.data.objects.new("C", bpy.data.cameras.new("C")); sc.collection.objects.link(cam); sc.camera = cam; ims = []
    hc = hp + Q @ Vector((0, -0.03, 0.065)) * k; views = [(Vector((cx, cy, (lo[2] + hi[2]) / 2)), P(a.yaw, 5.2, 1.45 if not a.flat else 1.0), max(H, 1.0) * 1.08, 0.72), (hc, hc + (fw * math.cos(math.radians(a.yaw)) + fw.cross(Vector((0, 0, 1))) * math.sin(math.radians(a.yaw)) + Vector((0, 0, 0.02))) * 0.95 * k, 0.36 * k, 0.86)]
    if a.face: views = views[1:]
    for t, pos, hgt, asp in views:
        hgt = float(hgt)
        cam.location = pos; cam.rotation_euler = (t - pos).to_track_quat("-Z", "Y").to_euler(); cam.data.sensor_fit = "VERTICAL"; cam.data.sensor_height = 24; cam.data.lens = 24 * (t - pos).length / hgt; sc.render.resolution_y = a.h; sc.render.resolution_x = int(a.h * asp)
        sc.render.filepath = "/tmp/_z.png"; bpy.ops.render.render(write_still=True); im = Image.open("/tmp/_z.png").convert("RGB").copy()
        if eyes and not a.flat and not a.noglow and not a.back:
            from bpy_extras.object_utils import world_to_camera_view as wcv
            gl = Image.new("RGB", im.size); dr = ImageDraw.Draw(gl); px = im.size[1] / hgt
            for e in eyes:
                u = wcv(sc, cam, e); x, y = u.x * im.size[0], (1 - u.y) * im.size[1]
                for r, c in ((0.026, (70, 26, 2)), (0.015, (130, 62, 8)), (0.0075, (255, 205, 96))): r = max(r * px, 1.0); dr.ellipse((x - r, y - r, x + r, y + r), fill=c)
            gl = gl.filter(ImageFilter.GaussianBlur(float(max(0.6, 0.004 * px)))); im = Image.fromarray(np.clip(np.asarray(im, int) + np.asarray(gl, int), 0, 255).astype(np.uint8))
        ims.append(im)
    W = Image.new("RGB", (sum(i.width for i in ims), ims[0].height)); x = 0
    for i in ims: W.paste(i, (x, 0)); x += i.width
    ImageDraw.Draw(W).text((6, 6), key, fill="white"); return W

rows = [one(k) for k in a.keys or SKINS]; w, h = max(r.width for r in rows), rows[0].height; W = Image.new("RGB", (w * min(a.cols, len(rows)), h * ((len(rows) + a.cols - 1) // a.cols)))
for i, r in enumerate(rows): W.paste(r, (i % a.cols * w, i // a.cols * h))
W.save(a.out, quality=90); print("yazıldı", a.out, W.size)
