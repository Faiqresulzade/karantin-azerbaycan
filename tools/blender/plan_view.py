"""Xəritənin 2D planı (yuxarıdan): binalar, yollar, divarlar, marşrut, markerlər. bpy olmadan .blend oxumur - build_map-dan sonra işlədilir."""
import sys, os, math
sys.path.insert(0, os.path.dirname(__file__))
import bpy
from PIL import Image, ImageDraw
bpy.ops.wm.open_mainfile(filepath=sys.argv[1])
objs = [o for o in bpy.data.objects]
S = 4.0  # px/m
xs, ys = [], []
for o in objs:
    if o.type == 'MESH' and o.name.endswith("_LOD2") or o.name == "Static_CityWalls":
        for v in o.data.vertices:
            w = o.matrix_world @ v.co; xs.append(w.x); ys.append(w.y)
x0, x1, y0, y1 = min(xs) - 20, max(xs) + 20, min(ys) - 20, max(ys) + 20
W, H = int((x1 - x0) * S), int((y1 - y0) * S)
img = Image.new("RGB", (W, H), (60, 58, 54)); d = ImageDraw.Draw(img)
P = lambda x, y: ((x - x0) * S, (y1 - y) * S)
def draw_mesh(o, fill, only_top=True):
    me = o.data
    for poly in me.polygons:
        if only_top and poly.normal.z < 0.9: continue
        pts = [P(*(o.matrix_world @ me.vertices[i].co).xy) for i in poly.vertices]
        d.polygon(pts, fill=fill)
for o in objs:
    if o.name == "Static_Ground": draw_mesh(o, None)
for o in objs:
    if o.type == 'MESH' and o.name.endswith("_LOD2"): draw_mesh(o, (205, 185, 140))
    if o.name.startswith("Static_Chunk") and o.name.endswith("_Props"): draw_mesh(o, (150, 130, 95))
    if o.name == "Static_CityWalls": draw_mesh(o, (120, 90, 50))
    if o.name.startswith("Static_MaidenTower") or "MaidenTower" in o.name: draw_mesh(o, (230, 120, 40))
cols = {"PlayerSpawn": (0, 255, 0), "ZombieSpawn": (255, 0, 0), "Generator": (255, 255, 0), "ZoneBarricade": (255, 0, 255),
        "ExtractionZone": (0, 200, 255), "BossSpawn": (255, 80, 0), "HelicopterLanding": (0, 120, 255), "Route": (255, 255, 255), "LampLight": (255, 200, 120)}
for o in objs:
    if o.type == 'EMPTY':
        k = o.name.split("_")[0]
        if k in cols:
            x, y = P(o.location.x, o.location.y); r = 2 if k in ("Route", "LampLight") else 6
            d.ellipse([x - r, y - r, x + r, y + r], fill=cols[k])
            if k not in ("Route", "LampLight", "ZombieSpawn"): d.text((x + 8, y - 6), o.name, fill=cols[k])
    elif o.name.startswith("Dyn_"):
        x, y = P(o.location.x, o.location.y); d.rectangle([x - 2, y - 2, x + 2, y + 2], fill=(90, 160, 90))
img.save(sys.argv[2]); print(W, H)
