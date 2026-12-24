"""Divardakı təbaşir cizgiləri (klassik wall-buy): silah modelinin yan siluetindən. python3 chalk.py <fbx qovluğu> <çıxış>"""
import sys, os, math, bpy, numpy as np
from PIL import Image, ImageDraw, ImageFilter
src, out = sys.argv[1], sys.argv[2]; W, H, K = 1024, 512, 2; rng = np.random.default_rng(1)
N = lambda s: np.asarray(Image.fromarray(rng.normal(0, 1, (H // s + 1, W // s + 1)).astype(np.float32)).resize((W, H), Image.BICUBIC))


def finish(edge, fill, name):
    """edge/fill: 0..1 maska -> təbaşir: qırıq xətt, toz, içəridə seyrək ştrix"""
    n = N(3) * .5 + N(9) * .5; y, x = np.mgrid[0:H, 0:W]; hatch = (np.sin((x + y * 1.1) * .16 + N(40) * 1.2) > .72) * np.clip(.55 + .5 * N(6), 0, 1); e = np.asarray(Image.fromarray((edge * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.1)), np.float32) / 255; dust = np.asarray(Image.fromarray((edge * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(9)), np.float32) / 255
    a = np.clip(e * 1.5 * np.clip(.95 + .55 * n, .15, 1.3), 0, 1) + fill * hatch * .34 + dust * .35 * np.clip(.6 + .7 * N(4), 0, 1.4); a = np.clip(a, 0, 1); im = np.dstack([np.full_like(a, 1.0), np.full_like(a, .97), np.full_like(a, .9), a]); Image.fromarray((im * 255).astype(np.uint8), "RGBA").resize((512, 256), Image.LANCZOS).save(f"{out}/T_Chalk_{name}.png")


def weapon(fbx, name, frac=.86):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=fbx); P, T = [], []; dg = bpy.context.evaluated_depsgraph_get()
    for o in bpy.data.objects:
        if o.type != 'MESH': continue
        me = o.data; me.calc_loop_triangles(); b = len(P); P += [tuple(o.matrix_world @ v.co) for v in me.vertices]; T += [[b + i for i in t.vertices] for t in me.loop_triangles]
    P = np.array(P); e = np.ptp(P, axis=0); ax = np.argsort(-e); h, v, d = ax[0], ax[1], ax[2]
    if v == 0 or (e[ax[1]] < 1.0 and h != 2 and e[2] > e[ax[2]] * 1.0 and 2 in (ax[1], ax[2])): v = 2 if h != 2 else ax[1]; d = [i for i in range(3) if i not in (h, v)][0]
    c = (P.max(0) + P.min(0)) / 2; s = min(W * frac / e[h], H * .8 / e[v]) * K; X = (P[:, h] - c[h]) * s + W * K / 2; Y = H * K / 2 - (P[:, v] - c[v]) * s; Z = P[:, d]; Z = (Z - Z.min()) / max(1e-6, np.ptp(Z)); T = np.array(T); o = np.argsort(Z[T].mean(1))
    im = Image.new("L", (W * K, H * K), 0); dr = ImageDraw.Draw(im)
    for t in T[o]: dr.polygon([(X[i], Y[i]) for i in t], fill=int(40 + 215 * Z[t].mean()))
    m = im.point(lambda q: 255 if q > 0 else 0); r = 5; E = np.asarray(m.filter(ImageFilter.MaxFilter(2 * r + 1)), np.float32) - np.asarray(m.filter(ImageFilter.MinFilter(2 * r + 1)), np.float32)
    dep = im.filter(ImageFilter.MedianFilter(5)); I = np.asarray(dep.filter(ImageFilter.MaxFilter(5)), np.float32) - np.asarray(dep.filter(ImageFilter.MinFilter(5)), np.float32); I = np.clip((I - 26) / 40, 0, 1) * (np.asarray(m.filter(ImageFilter.MinFilter(9))) > 0) * .75
    q = lambda a: np.asarray(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).resize((W, H), Image.BOX), np.float32) / 255; finish(np.maximum(q(E), q(I * 255)), q(np.asarray(m, np.float32)), name); print(name, "oxlar", h, v, d, np.round(e, 2))


def drawn(name, f):
    im = Image.new("L", (W * K, H * K), 0); d = ImageDraw.Draw(im); f(d, lambda x, y: (W * K / 2 + x * K, H * K / 2 + y * K)); m = Image.new("L", (W * K, H * K), 0); ImageDraw.Draw(m); a = np.asarray(im.resize((W, H), Image.BOX), np.float32) / 255; finish(a, np.zeros_like(a), name)


def claymore(d, p):
    d.line([p(-230, -60), p(-150, -110), p(0, -128), p(150, -110), p(230, -60), p(230, 60), p(150, 20), p(0, 2), p(-150, 20), p(-230, 60), p(-230, -60)], fill=255, width=16, joint="curve")
    for s in (-1, 1): d.line([p(s * 130, 26), p(s * 165, 150)], fill=255, width=14); d.line([p(s * 130, 26), p(s * 90, 150)], fill=255, width=14); d.line([p(s * 60, -124), p(s * 60, -160)], fill=255, width=14)
    for i in range(5): d.line([p(-140 + 70 * i, -60 - (18 - 4 * abs(i - 2))), p(-140 + 70 * i + 34, -62 - (18 - 4 * abs(i - 2)))], fill=255, width=9)


def semtex(d, p):
    d.rounded_rectangle([*p(-150, -60), *p(150, 110)], 40, outline=255, width=16); d.line([p(-60, -60), p(-60, 110)], fill=255, width=10); d.line([p(60, -60), p(60, 110)], fill=255, width=10); d.rectangle([*p(-34, -120), *p(34, -60)], outline=255, width=14); d.line([p(0, -120), p(60, -170), p(120, -150)], fill=255, width=10, joint="curve"); d.ellipse([*p(108, -168), *p(136, -140)], outline=255, width=9)


for f, n in (("RifleM14", "qala14"), ("ShotgunOU", "olimp"), ("SmgMP5", "simsek"), ("SmgAKS74U", "baki74"), ("RifleM16", "sahdag"), ("ShotgunR870", "abseron12"), ("KnifeSurvival", "bowie"), ("KnuckleDusters", "galva")): weapon(f"{src}/w_{f}.fbx", n, .86 if n not in ("galva", "bowie") else .5 if n == "galva" else .72)
drawn("claymore", claymore); drawn("semtex", semtex)
