"""Yuxarıdan plan: kolliziya (boz), avtomat/pəncərə yerləri, marşrut. python3 plan.py m.blend m_play.json out.png"""
import sys, json, bpy
from PIL import Image, ImageDraw, ImageFont
bpy.ops.wm.open_mainfile(filepath=sys.argv[1]); J = json.load(open(sys.argv[2])); S = 16; X0, Y0, X1, Y1 = -36, -28, 24, 78; W, H = (X1 - X0) * S, (Y1 - Y0) * S; im = Image.new("RGB", (W, H), (22, 24, 28)); d = ImageDraw.Draw(im, "RGBA"); P = lambda x, y: ((x - X0) * S, (Y1 - y) * S)
F = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf', 11)
for z, a, b, c, e in J["zones"]: d.rectangle([*P(max(a, X0), min(e, Y1)), *P(min(c, X1), max(b, Y0))], fill=((60, 90, 60, 60), (60, 60, 110, 60), (110, 60, 60, 60), (100, 100, 40, 60))[z - 1])
o = bpy.data.objects["COL_World"]; me = o.data
for p in me.polygons:
    v = [me.vertices[i].co for i in p.vertices]
    if min(q.z for q in v) < 1.0 and max(q.z for q in v) > .7 or (p.normal.z > .9 and .3 < v[0].z): d.polygon([P(q.x, q.y) for q in v], fill=(150, 150, 150, 120), outline=(210, 210, 210, 160))
for n, x, y, z, *_ in J["marks"]:
    c = (90, 200, 255) if n.startswith(("Route", "Loop")) else (255, 80, 80) if n.startswith("Zombie") else (255, 255, 120); q = P(x, y); d.ellipse([q[0] - 3, q[1] - 3, q[0] + 3, q[1] + 3], fill=c)
    if not n.startswith(("Route", "Loop", "Zombie", "Blood")): d.text((q[0] + 4, q[1] - 6), n, fill=c, font=F)
for n, p in J["places"].items():
    q = P(p[0], p[1]); e = P(p[0] + p[3] * .9, p[1] + p[4] * .9); c = (255, 140, 40) if "Win" in n else (120, 255, 140) if "Part" not in n and "Nar" not in n else (200, 140, 255); d.line([q, e], fill=c, width=3); d.text((e[0] + 2, e[1] - 6), n.replace("I_", "").replace("Part_", "p"), fill=c, font=F)
im.save(sys.argv[3]); print(im.size)
