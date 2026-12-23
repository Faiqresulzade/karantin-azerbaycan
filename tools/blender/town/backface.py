"""Tərs üzləri tapır: arxadan görünən hər üz qırmızı çıxır (Unity onları çəkmir və ya qara göstərir). python3 backface.py s.blend out/"""
import sys, os, bpy
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import json, preview
VIEWS = json.load(open(os.path.splitext(sys.argv[1])[0] + "_play.json"))["views"]                 # xəritə skriptinin yazdığı baxışlar
bpy.ops.wm.open_mainfile(filepath=sys.argv[1]); os.makedirs(sys.argv[2], exist_ok=True)
[setattr(o, 'hide_render', True) for o in bpy.data.objects if o.name.startswith('COL_')]
for o in list(bpy.data.objects):
    if o.name.startswith(('Preview', 'Prop_')): o.hide_render = True
m = bpy.data.materials.new("Back"); m.use_nodes = True; nt = m.node_tree; N, L = nt.nodes, nt.links; N.clear()
g = N.new("ShaderNodeNewGeometry"); mx = N.new("ShaderNodeMix"); mx.data_type = 'RGBA'; e = N.new("ShaderNodeEmission"); o = N.new("ShaderNodeOutputMaterial"); lw = N.new("ShaderNodeLayerWeight"); lw.inputs[0].default_value = .5
rp = N.new("ShaderNodeMix"); rp.data_type = 'RGBA'; rp.inputs[6].default_value = (.5, .5, .5, 1); rp.inputs[7].default_value = (.05, .05, .06, 1); L.new(lw.outputs["Facing"], rp.inputs[0])
L.new(g.outputs["Backfacing"], mx.inputs[0]); L.new(rp.outputs[2], mx.inputs[6]); mx.inputs[7].default_value = (1, 0, 0, 1); L.new(mx.outputs[2], e.inputs[0]); L.new(e.outputs[0], o.inputs[0])
bpy.context.view_layer.material_override = m
for v, (c, l) in VIEWS.items(): preview.render(f"{sys.argv[2]}/{v}.jpg", c, l, 78 if v != "v19_top" else 60, 640, 360, 4, 0)
