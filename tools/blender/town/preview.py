"""Önizləmə materialları və işıq (Cycles). Unity-dəki BQ/TownWall şeyderinin Low/Medium düsturu; High/Ultra-nın yaxın planı üçün tools/textures/surface_preview.py."""
import os, bpy
TEX = os.environ.get("TOWN_TEX", "/home/claude/town/tex")
#  ad: (əsas tekstura, ölçü m, rəng, suvaq teksturası, ölçü, suvaq rəngi)
M = {
    "M_TownWall":      ("white_sandstone_blocks_02", 2.0, (0.92, 0.84, 0.70), "rough_plaster_broken", 2.6, (0.95, 0.86, 0.74)),
    "M_TownWallB":     ("medieval_blocks_05", 2.2, (0.86, 0.80, 0.72), "white_rough_plaster", 3.0, (0.86, 0.82, 0.74)),
    "M_TownWallC":     ("white_sandstone_blocks_02", 2.0, (0.72, 0.66, 0.58), "worn_mossy_plasterwall", 2.6, (0.95, 0.78, 0.62)),
    "M_TownPlasterIn": ("white_rough_plaster", 3.0, (0.62, 0.70, 0.66)),
    "M_TownCore":      ("medieval_blocks_05", 1.6, (0.82, 0.76, 0.68)),
    "M_TownTrim":      ("grey_plaster_02", 1.6, (1.45, 1.30, 1.08)),
    "M_TownRubble":    ("rocky_trail", 2.0, (0.95, 0.9, 0.85)),
    "M_TownGround":    ("rock_tile_floor", 2.6, (0.72, 0.68, 0.62), "rocky_trail", 2.4, (0.6, 0.55, 0.5)),
    "M_TownWood":      ("weathered_planks", 1.6, (0.62, 0.5, 0.4)),
    "M_TownPaint":     ("weathered_planks", 1.3, (0.42, 0.62, 0.62)),
    "M_TownRoof":      ("roof_09", 1.8, (0.8, 0.72, 0.66)),
    "M_TownTin":       ("worn_corrugated_iron", 1.6, (0.62, 0.55, 0.5)),
    "M_TownIron":      ("rusty_metal_04", 1.0, (0.35, 0.32, 0.3)),
    "M_TownCloth":     ("rough_plaster_broken", 3.0, (0.55, 0.14, 0.1)),
    "M_TownTar":       ("bitumen", 3.0, (0.7, 0.7, 0.7)),
    "M_TownSack":      ("grey_plaster_02", 0.7, (1.25, 1.02, 0.68)),
    "M_TownCarpet":    ("carpet", 1.0, (0.92, 0.88, 0.84)),
    "M_TownTile":      ("hamam_tile", 1.1, (0.85, 0.85, 0.85)),
    # 28 May
    "M_TownAsphalt":   ("asphalt_02", 3.0, (0.85, 0.85, 0.88), "rocky_trail", 2.4, (0.55, 0.5, 0.45)),
    "M_TownPave":      ("pavement_03", 1.7, (0.8, 0.78, 0.76), "rocky_trail", 2.4, (0.6, 0.55, 0.5)),
    "M_TownAshlar":    ("stone_tile_wall", 2.6, (1.0, 0.88, 0.70), "white_rough_plaster", 3.0, (0.80, 0.72, 0.60)),
    "M_TownAblaq":     ("ablaq", 2.0, (1.0, 0.95, 0.88), "rough_plaster_broken", 2.6, (0.80, 0.74, 0.64)),
    "M_TownMarble":    ("marble_01", 2.0, (0.74, 0.74, 0.74), "concrete_wall_006", 2.2, (0.85, 0.82, 0.8)),
    "M_TownGranite":   ("granite_tile_03", 1.8, (0.80, 0.78, 0.80), "rocky_trail", 2.4, (0.5, 0.46, 0.42)),
    "M_TownWTile":     ("long_white_tiles", 1.3, (0.74, 0.76, 0.70), "concrete_wall_006", 2.2, (0.85, 0.82, 0.8)),
    "M_TownChecker":   ("floor_tiles_06", 2.2, (0.85, 0.82, 0.80), "rocky_trail", 2.4, (0.5, 0.46, 0.42)),
    "M_TownConc":      ("concrete_wall_006", 2.6, (1.0, 0.98, 0.95)),
    "M_TownPlat":      ("concrete_floor_worn_001", 2.6, (0.72, 0.70, 0.68), "damaged_concrete_floor", 2.6, (2.2, 2.0, 1.8)),
    "M_TownBallast":   ("gravel_stones", 1.5, (1.1, 1.0, 0.92)),
    "M_TownShutter":   ("painted_metal_shutter", 1.3, (0.55, 0.60, 0.58)),
    "M_TownTrainG":    ("green_metal_rust", 1.6, (0.75, 0.95, 0.85)),
    "M_TownTrainC":    ("concrete_floor_worn_001", 2.2, (2.3, 2.0, 1.4)),
    "M_TownTrainV":    ("concrete_floor_worn_001", 2.2, (0.52, 0.30, 0.86)),
}
PLAIN = {"M_TownGlass": ((0.05, 0.06, 0.065), 0.08, None), "M_TownGlassLit": ((0.9, 0.5, 0.2), 0.3, (1.0, 0.42, 0.12, 1.1)), "M_TownDark": ((0.012, 0.011, 0.01), 0.9, None),
         "M_TownFire": ((1, 0.3, 0.05), 1, (1.0, 0.24, 0.03, 5.0)), "M_TownBulb": ((1, 0.7, 0.4), 1, (1.0, 0.62, 0.28, 16.0)), "M_TownSign": ((0.9, 0.3, 0.1), .5, (1.0, 0.16, 0.05, 6.0)),
         "M_TownText": ((0.82, 0.74, 0.56), .7, None), "M_TownBoard": ((0.10, 0.045, 0.03), .55, None), "M_TownPlate": ((0.03, 0.08, 0.2), .35, None), "M_TownCopper": ((0.62, 0.27, 0.12), .32, None),
         "M_TownYellow": ((0.62, 0.42, 0.04), .6, None), "M_TownWhite": ((0.62, 0.60, 0.55), .6, None), "M_TownRail": ((0.17, 0.15, 0.14), .32, None), "M_TownBlack": ((0.03, 0.03, 0.032), .45, None),
         "M_TownOrange": ((0.62, 0.20, 0.05), .5, None), "M_TownFluo": ((0.9, 1, 0.95), .5, (0.72, 0.95, 0.85, 7.0)), "M_TownNeon": ((0.4, 0.02, 0.015), .4, (1.0, 0.035, 0.015, 2.4)), "M_TownAmber": ((0.5, 0.2, 0.03), .5, (1.0, 0.38, 0.05, 1.7)),
         "M_TownGreenLit": ((0.1, 0.8, 0.3), .5, (0.04, 1.0, 0.25, 1.8)), "M_TownGlassBlue": ((0.05, 0.25, 0.35), .2, (0.10, 0.45, 0.62, 0.9)), "M_TownSeat": ((0.09, 0.05, 0.03), .6, None),
         "M_TownBread": ((0.55, 0.32, 0.13), .8, None), "M_TownMeat": ((0.30, 0.125, 0.055), .5, None), "M_TownOpal": ((0.92, 0.88, 0.8), .35, (1.0, 0.84, 0.62, 2.4)), "M_TownNar": ((0.42, 0.03, 0.03), .45, None),
         "M_TownShR": ((0.5, 0.03, 0.02), .3, (1.0, 0.07, 0.03, 1.5)), "M_TownShB": ((0.03, 0.09, 0.4), .3, (0.08, 0.25, 1.0, 1.5)), "M_TownShY": ((0.6, 0.35, 0.05), .3, (1.0, 0.55, 0.1, 1.5))}


def img(d, k):
    for e in ("jpg", "png"):
        p = f"{TEX}/{d}/{k}.{e}"
        if os.path.exists(p):
            i = bpy.data.images.load(p, check_existing=True); i.colorspace_settings.name = "sRGB" if k == "Diffuse" else "Non-Color"; return i


def setup():
    for m in bpy.data.materials:
        if m.name in M: build(m, *M[m.name])
        elif m.name in PLAIN:
            c, r, e = PLAIN[m.name]; m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (*c, 1); b.inputs["Roughness"].default_value = r
            if e: b.inputs["Emission Color"].default_value = (*e[:3], 1); b.inputs["Emission Strength"].default_value = e[3]


def build(m, t0, s0, c0, t1=None, s1=1, c1=None):
    m.use_nodes = True; nt = m.node_tree; N, L = nt.nodes, nt.links; bs = N["Principled BSDF"]
    def nd(t, **k):
        n = N.new(t)
        for a, v in k.items(): setattr(n, a, v)
        return n
    def math_(op, a, b=None, c=None, cl=False):
        n = nd("ShaderNodeMath", operation=op, use_clamp=cl)
        for i, x in enumerate((a, b, c)):
            if x is None: continue
            if isinstance(x, (int, float)): n.inputs[i].default_value = x
            else: L.new(x, n.inputs[i])
        return n.outputs[0]
    uv = nd("ShaderNodeUVMap", uv_map="UVMap"); col = nd("ShaderNodeVertexColor", layer_name="Col"); sep = nd("ShaderNodeSeparateColor"); L.new(col.outputs[0], sep.inputs[0])
    def layer(t, s, c):
        mp = nd("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (1 / s, 1 / s, 1); L.new(uv.outputs[0], mp.inputs[0]); o = {}
        for k in ("Diffuse", "nor_gl", "Rough", "Displacement"):
            i = img(t, k)
            if i: x = nd("ShaderNodeTexImage", image=i); L.new(mp.outputs[0], x.inputs[0]); o[k] = x.outputs[0]
        mul = nd("ShaderNodeMix", data_type='RGBA', blend_type='MULTIPLY'); mul.inputs[0].default_value = 1; L.new(o["Diffuse"], mul.inputs[6]); mul.inputs[7].default_value = (*c, 1); o["Diffuse"] = mul.outputs[2]
        return o
    A = layer(t0, s0, c0); d, n, r, hh = A["Diffuse"], A["nor_gl"], A["Rough"], A["Displacement"]
    def mix(f, a, b, t='RGBA'):
        x = nd("ShaderNodeMix", data_type=t); L.new(f, x.inputs[0]); ia, ib = (6, 7) if t == 'RGBA' else (2, 3)
        for i, q in ((ia, a), (ib, b)):
            if isinstance(q, tuple): x.inputs[i].default_value = q
            else: L.new(q, x.inputs[i])
        return x.outputs[2 if t == 'RGBA' else 0]
    if t1:
        B = layer(t1, s1, c1)                                             # suvaq daşın çıxıntısından əvvəl qopur
        f = math_('SUBTRACT', sep.outputs[0], math_('MULTIPLY', math_('SUBTRACT', A["Displacement"], 0.5), 0.55)); f = math_('ADD', f, math_('MULTIPLY', math_('SUBTRACT', B["Displacement"], 0.5), 0.4))
        k = math_('MULTIPLY', math_('SUBTRACT', f, 0.47), 18.0, cl=True); ed = math_('MULTIPLY', math_('SUBTRACT', 1.0, math_('ABSOLUTE', math_('SUBTRACT', math_('MULTIPLY', k, 2.0), 1.0))), 0.55)
        hh = mix(k, A["Displacement"], B["Displacement"]); d = mix(ed, mix(k, d, B["Diffuse"]), (0.03, 0.025, 0.02, 1)); n = mix(k, n, B["nor_gl"]); r = mix(k, r, B["Rough"])
    g = math_('MULTIPLY', sep.outputs[1], math_('SUBTRACT', 1.18, math_('MULTIPLY', hh, 0.72)), cl=True);      # çirk çuxurda yığılır
    dd = nd("ShaderNodeMix", data_type='RGBA', blend_type='MULTIPLY'); L.new(g, dd.inputs[0]); L.new(d, dd.inputs[6]); dd.inputs[7].default_value = (0.34, 0.28, 0.23, 1); d = dd.outputs[2]
    d = mix(math_('MULTIPLY', col.outputs[1], 0.93, cl=True), d, (0.012, 0.01, 0.009, 1))
    nm = nd("ShaderNodeNormalMap", uv_map="UVMap"); nm.inputs[0].default_value = 1.3; L.new(n, nm.inputs[1])
    L.new(d, bs.inputs["Base Color"]); L.new(nm.outputs[0], bs.inputs["Normal"]); L.new(r, bs.inputs["Roughness"])


def render(path, cam, look, fov=68, w=960, h=540, spp=48, exposure=0.0):
    from mathutils import Vector
    s = bpy.context.scene; s.render.engine = 'CYCLES'; s.cycles.samples = spp; s.cycles.use_denoising = True; s.cycles.max_bounces = 4; s.cycles.use_adaptive_sampling = True; s.cycles.volume_step_rate = 4
    s.cycles.sample_clamp_indirect = 3; s.render.resolution_x, s.render.resolution_y = w, h; s.view_settings.view_transform = 'AgX'; s.view_settings.look = 'AgX - Medium High Contrast'; s.view_settings.exposure = exposure
    c = bpy.data.objects.get("Cam")
    if not c: c = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); s.collection.objects.link(c)
    import math
    c.data.angle = math.radians(fov); c.data.clip_start = 0.05; c.location = cam; c.rotation_euler = (Vector(look) - Vector(cam)).to_track_quat('-Z', 'Y').to_euler(); s.camera = c; s.render.filepath = path; s.render.image_settings.file_format = 'JPEG'; bpy.ops.render.render(write_still=True)
