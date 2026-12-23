"""Bakı naxışları: xalça atlası (2x2, dörd öz həndəsi naxışımız) və hamam kaşısı. Kodla çəkilir, lisenziya yoxdur.
   python3 gen_tex.py <tex qovluğu>"""
import sys, os, math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
out = sys.argv[1]; rng = np.random.default_rng(3)


def save(d, rgb, h):
    p = f"{out}/{d}"; os.makedirs(p, exist_ok=True); Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8)).save(f"{p}/Diffuse.png"); H = np.clip(h, 0, 255); Image.fromarray(H.astype(np.uint8)).save(f"{p}/Displacement.png")
    Image.fromarray(np.clip(215 - H * .3, 0, 255).astype(np.uint8)).save(f"{p}/Rough.png")
    gx = np.roll(H, -1, 1) - np.roll(H, 1, 1); gy = np.roll(H, -1, 0) - np.roll(H, 1, 0); n = np.dstack([-gx * .012, gy * .012, np.ones_like(H)]); n /= np.linalg.norm(n, axis=2, keepdims=True); Image.fromarray(((n * .5 + .5) * 255).astype(np.uint8)).save(f"{p}/nor_gl.png")


def carpet(seed, field, border, accents, S=512, G=64):
    """Pilləli romb medalyonlar, qarmaqlı kənar zolaqlar: G x G ilmə şəbəkəsi, dörd tərəfə simmetrik."""
    r = random.Random(seed); g = np.zeros((G, G), int); P = [field, border] + accents; hf = G // 2
    for y in range(hf):
        for x in range(hf):
            e = min(x, y)
            if e < 2: c = 3
            elif e < 3: c = 2
            elif e < 9:                                                    # əsas haşiyə: təkrarlanan pilləli üçbucaq
                t = (y if x < y else x) % 8; q = e - 3; c = 1; c = 4 if abs(t - 4) + abs(q - 2.5) < 2.6 else c; c = 2 if abs(t - 4) + abs(q - 2.5) < 1.2 else c
            elif e < 10: c = 3
            elif e < 12: c = 2 + ((x + y) // 2 % 2)
            elif e < 13: c = 3
            else:
                u, v = hf - 1 - x, hf - 1 - y; m = u * 1.5 + v; c = 0      # mərkəz medalyonu
                k = (u // 2 * 2) * 1.55 + (v // 2 * 2)
                if k < 20: c = 1
                if k < 17: c = 2
                if k < 14.5: c = 4
                if k < 9: c = 3
                if k < 6: c = 1
                if k < 3: c = 2
                if c == 0:
                    a, d = (x - 13) % 9, (y - 13) % 9
                    if abs(a - 4) + abs(d - 4) < 2.2 and r.random() > -1: c = 2 + (x // 9 + y // 9 + seed) % 3
                    if abs(a - 4) + abs(d - 4) < .8: c = 1
            g[y, x] = c
    g[:, hf:] = g[:, :hf][:, ::-1]; g[hf:] = g[:hf][::-1]; a = np.array(P)[g].astype(np.float32); im = np.asarray(Image.fromarray(a.astype(np.uint8)).resize((S, S), Image.NEAREST), np.float32)
    v, u = np.mgrid[0:S, 0:S]; knot = 8 * np.sin(v * math.pi / 2) + 5 * np.sin(u * math.pi / 2); n = rng.normal(0, 1, (S // 8, S // 8)); n = np.asarray(Image.fromarray(n.astype(np.float32)).resize((S, S), Image.BICUBIC)); ab = 1 + .035 * np.sin(v * .13 + 3 * seed) + .06 * n
    return im * ab[..., None] + knot[..., None] - 6, 130 + knot * 5 + n * 14


# köhnə boya: tozlu, cızıqlı, kənarda pas - rəng Unity-də material rəngi ilə verilir
S = 512; q = lambda k: np.asarray(Image.fromarray(rng.normal(0, 1, (S // k + 1,) * 2).astype(np.float32)).resize((S, S), Image.BICUBIC)); b = 205 + 16 * q(64) + 10 * q(16) + 5 * q(3); chip = np.clip((q(24) * .6 + q(8) * .5 + q(3) * .25 - 1.05) * 3, 0, 1); im = np.dstack([b, b, b]) * (1 - chip[..., None]) + np.dstack([b * 0 + 74, b * 0 + 46, b * 0 + 30]) * chip[..., None]
sc = Image.new("L", (S, S), 0); sd = ImageDraw.Draw(sc)
for _ in range(90): x, y, a, l = rng.uniform(0, S), rng.uniform(0, S), rng.uniform(-.5, .5) + (1.57 if rng.random() < .5 else 0), rng.uniform(8, 70); sd.line([x, y, x + math.cos(a) * l, y + math.sin(a) * l], fill=int(rng.uniform(40, 130)), width=1)
st = np.clip(q(40) - .3, 0, 1)[..., None] * 60; Image.fromarray(np.clip(im - np.asarray(sc, np.float32)[..., None] * .6 - st, 0, 255).astype(np.uint8)).save(f"{out}/T_PaintWorn.png")

C = lambda s: [int(s[i:i + 2], 16) for i in (0, 2, 4)]
T = [carpet(1, C("7a1a1c"), C("1c2747"), [C("d9c7a0"), C("20140f"), C("b8641f")]), carpet(2, C("1d2c4e"), C("7d1f1d"), [C("d8c8a6"), C("1a120e"), C("3f6a58")]),
     carpet(3, C("8c2a1c"), C("2f4a3b"), [C("e0cfa6"), C("1c130f"), C("c58a2b")]), carpet(4, C("a98a5c"), C("6d1a1b"), [C("e2d6b8"), C("22160f"), C("23375c")])]
A = np.zeros((1024, 1024, 3), np.float32); H = np.zeros((1024, 1024), np.float32)
for i, (a, h) in enumerate(T): y, x = i // 2 * 512, i % 2 * 512; A[y:y + 512, x:x + 512] = a; H[y:y + 512, x:x + 512] = h
save("carpet", A, H)

S = 512; im = Image.new("RGB", (S, S), (120, 122, 112)); d = ImageDraw.Draw(im); hm = Image.new("L", (S, S), 60); dh = ImageDraw.Draw(hm); r = random.Random(5); q = 64      # firuzəyi kaşı: səkkizguşə + xaç
for j in range(-1, 9):
    for i in range(-1, 9):
        cx, cy = i * q + q / 2, j * q + q / 2; b = r.choice([(28, 104, 112), (32, 118, 122), (24, 88, 108), (36, 124, 116), (30, 98, 104)]) if (i + j) % 2 else r.choice([(196, 188, 164), (184, 176, 152), (24, 58, 96)]); R = q * .66
        p = [(cx + math.cos(math.pi / 8 * k + math.pi / 8 * 0) * (R if k % 2 == 0 else R * .765) * .74, cy + math.sin(math.pi / 8 * k) * (R if k % 2 == 0 else R * .765) * .74) for k in range(16)]; d.polygon(p, fill=b); dh.polygon(p, fill=200)
a = np.asarray(im.filter(ImageFilter.GaussianBlur(.7)), np.float32); n = np.asarray(Image.fromarray(rng.normal(0, 1, (64, 64)).astype(np.float32)).resize((S, S), Image.BICUBIC)); save("hamam_tile", a * (1 + .1 * n)[..., None], np.asarray(hm.filter(ImageFilter.GaussianBlur(1.2)), np.float32))

# ablaq hörgü (tarixi vağzal): 0.5 m-lik açıq və tünd daş sıraları, 2 x 2 m
S = 1024; q = lambda k: np.asarray(Image.fromarray(rng.normal(0, 1, (S // k + 1,) * 2).astype(np.float32)).resize((S, S), Image.BICUBIC)); hm = Image.new("L", (S, S), 40); im = Image.new("RGB", (S, S), (70, 60, 48)); d, dh = ImageDraw.Draw(im), ImageDraw.Draw(hm); r = random.Random(9)
for j in range(4):
    x = -r.randint(40, 200); y0 = j * 256
    while x < S:
        w = r.randint(230, 420); k = r.uniform(-9, 9); c = (206 + k, 190 + k, 156 + k) if j % 2 else (150 + k, 126 + k, 96 + k); c = tuple(int(v) for v in c)
        for o in (0, S): d.rounded_rectangle([x + 4 + o, y0 + 4, x + w - 4 + o, y0 + 251], 9, fill=c); dh.rounded_rectangle([x + 4 + o, y0 + 4, x + w - 4 + o, y0 + 251], 9, fill=int(178 + k * 2.5))
        x += w
a = np.asarray(im.filter(ImageFilter.GaussianBlur(1.6)), np.float32); h = np.asarray(hm.filter(ImageFilter.GaussianBlur(2.6)), np.float32); g = 1 + .05 * q(90) + .045 * q(22) + .05 * q(5) + .035 * q(2); pit = np.clip(q(7) * .7 + q(3) * .5 - 1.35, 0, 1)
save("ablaq", a * (g - .35 * pit)[..., None], h + 9 * q(14) + 6 * q(4) - 60 * pit)
