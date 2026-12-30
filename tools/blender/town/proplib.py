"""Poly Haven mənbələri olmadan işləmək: hazır xəritə FBX-lərindəki props-lardan kitabxana (proplib.blend) və Assets/Art/Town teksturalarından
   önizləmə teksturaları yığır. Sonra: TOWN_LIB=<out>/proplib.blend TOWN_TEX=<out>/tex python3 icheri.py ...
   python3 proplib.py <Assets qovluğu> <out qovluğu>"""
import sys, os, math
import bpy, numpy as np
from mathutils import Matrix
from PIL import Image
A, out = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2]); T = f"{A}/Art/Town"; os.makedirs(f"{out}/tex", exist_ok=True)
for f in sorted(os.listdir(T)):
    if not (f.startswith("T_") and f.endswith("_AH.png")): continue
    n = f[2:-7]; d = f"{out}/tex/{n}"; os.makedirs(d, exist_ok=True); im = np.asarray(Image.open(f"{T}/{f}").convert("RGBA"))
    Image.fromarray(im[..., :3]).save(f"{d}/Diffuse.png"); Image.fromarray(im[..., 3]).save(f"{d}/Displacement.png")
    if os.path.exists(f"{T}/T_{n}_N.png"): Image.open(f"{T}/T_{n}_N.png").convert("RGB").save(f"{d}/nor_gl.png")
    else: Image.new("RGB", (8, 8), (128, 128, 255)).save(f"{d}/nor_gl.png")
    Image.new("L", (8, 8), 205).save(f"{d}/Rough.png")
bpy.ops.wm.read_factory_settings(use_empty=True); have = {}
for m in ("Icheri", "May28"):
    before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=f"{A}/Models/Town/{m}.fbx")
    for o in [o for o in bpy.data.objects if o not in before]:
        k = o.name.split(".")[0] if o.name.startswith("Prop_") else None
        if not k or k in have: bpy.data.objects.remove(o); continue
        o.data.transform(Matrix.Rotation(math.pi / 2, 4, 'X')); o.matrix_world = Matrix.Identity(4); o.name = k; o.data.name = k; have[k] = o
        v = [p.co for p in o.data.vertices]; o["ext"] = [max(p[i] for p in v) - min(p[i] for p in v) for i in range(3)]
for m in list(bpy.data.materials):
    b = m.name.split(".")[0]
    if b != m.name and b in bpy.data.materials: m.user_remap(bpy.data.materials[b]); continue
    if not b.startswith("TP_"): continue
    m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); L = nt.links; o_ = nt.nodes.new("ShaderNodeOutputMaterial"); bs = nt.nodes.new("ShaderNodeBsdfPrincipled"); L.new(bs.outputs[0], o_.inputs[0]); bs.inputs["Roughness"].default_value = .7
    p = f"{T}/{b}_A.png"
    if os.path.exists(p):
        i = nt.nodes.new("ShaderNodeTexImage"); i.image = bpy.data.images.load(p, check_existing=True); L.new(i.outputs[0], bs.inputs["Base Color"])
        if Image.open(p).mode == "RGBA": L.new(i.outputs[1], bs.inputs["Alpha"])
    p = f"{T}/{b}_N.png"
    if os.path.exists(p):
        i = nt.nodes.new("ShaderNodeTexImage"); i.image = bpy.data.images.load(p, check_existing=True); i.image.colorspace_settings.name = "Non-Color"; n = nt.nodes.new("ShaderNodeNormalMap"); L.new(i.outputs[0], n.inputs[1]); L.new(n.outputs[0], bs.inputs["Normal"])
bpy.ops.wm.save_as_mainfile(filepath=f"{out}/proplib.blend"); print(len(have), "prop:", " ".join(sorted(have)))
