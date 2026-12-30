"""Bakı naxışları: xalça atlası (2x2, dörd öz həndəsi naxışımız), hamam kaşısı, ablaq hörgü, köhnə boya. Kodla çəkilir, lisenziya yoxdur, hamısı təkrarlanır.
   python3 gen_tex.py <tex qovluğu> [--town <Assets/Art/Town>]      --town: Unity faylları (T_<ad>_AH, _N, T_PaintWorn) birbaşa yazılır"""
import sys, os, math, random
import numpy as np
from PIL import Image, ImageDraw
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "textures"))
from town_surface import band, cells, pits, lines, blur, step
out = sys.argv[1]; TOWN = sys.argv[sys.argv.index("--town") + 1] if "--town" in sys.argv else None
C = lambda s: np.array([int(s[i:i + 2], 16) for i in (0, 2, 4)], np.float32)


def down(a, size): return np.asarray(Image.fromarray(np.clip(a + .5, 0, 255).astype(np.uint8)).resize((size, size), Image.LANCZOS))
def mean(a, m, c): return a * (np.asarray(c, np.float32) / np.maximum(1e-3, a[m].mean(0)))      # rəng balansı dəyişməsin: orta rəng verilən qiymətdə qalır


def save(d, rgb, H, size, rel=.012, low=0.):
    """rel: normalın gücü (hündürlük 0-255, çıxış ölçüsündə). low: alfadakı ən kiçik hündürlük (şeyderdə çuxurun kölgəsi buna görədir)."""
    p = f"{out}/{d}"; os.makedirs(p, exist_ok=True); a, h = down(rgb, size), np.asarray(Image.fromarray(H.astype(np.float32)).resize((size, size), Image.LANCZOS)); hh = np.clip(h, 0, 255).astype(np.uint8)
    gx, gy = np.roll(h, -1, 1) - np.roll(h, 1, 1), np.roll(h, -1, 0) - np.roll(h, 1, 0); n = np.dstack([-gx * rel, gy * rel, np.ones_like(h)]); n /= np.linalg.norm(n, axis=2, keepdims=True); n = ((n * .5 + .5) * 255 + .5).astype(np.uint8)
    for k, v in (("Diffuse", a), ("Displacement", hh), ("Rough", np.clip(215 - h * .3, 0, 255).astype(np.uint8)), ("nor_gl", n)): Image.fromarray(v).save(f"{p}/{k}.png")
    if TOWN: lo, hi = np.percentile(hh, (1, 99)); Image.fromarray(np.dstack([a, ((low + (1 - low) * np.clip((hh - lo) / max(1e-3, hi - lo), 0, 1)) * 255).astype(np.uint8)]), "RGBA").save(f"{TOWN}/T_{d}_AH.png"); Image.fromarray(n).save(f"{TOWN}/T_{d}_N.png")


# ---------------------------------------------------------------- xalça
def carpet(seed, field, border, accents, G=64):
    """Pilləli romb medalyonlar, qarmaqlı kənar zolaqlar: G x G şəbəkə, dörd tərəfə simmetrik. Nəticə 2G x 2G ilmədir: rənglərin arasında bir ilmə tünd kontur."""
    r = random.Random(seed); g = np.zeros((G, G), int); hf = G // 2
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
                u, v = hf - 1 - x, hf - 1 - y; c = 0                       # mərkəz medalyonu
                k = (u // 2 * 2) * 1.55 + (v // 2 * 2)
                if k < 20: c = 1
                if k < 17: c = 2
                if k < 14.5: c = 4
                if k < 9: c = 3
                if k < 6: c = 1
                if k < 3: c = 2
                if c == 0:
                    a, d = (x - 13) % 9, (y - 13) % 9
                    if abs(a - 4) + abs(d - 4) < 2.2: c = 2 + (x // 9 + y // 9 + seed) % 3
                    if abs(a - 4) + abs(d - 4) < .8: c = 1
            g[y, x] = c
    g[:, hf:] = g[:, :hf][:, ::-1]; g[hf:] = g[:hf][::-1]
    K = np.kron(g, np.ones((2, 2), int)); N = K.shape[0]; F = K.copy(); y, x = np.mgrid[0:N, 0:N]; e = np.minimum(np.minimum(x, N - 1 - x), np.minimum(y, N - 1 - y)); inner = e >= 26
    w = inner & (K == 0) & ((np.minimum(x, N - 1 - x) + np.minimum(y, N - 1 - y)) % 6 == 0) & ((np.minimum(x, N - 1 - x) - np.minimum(y, N - 1 - y)) % 6 == 0); F[w] = 1      # yerin xırda güllü naxışı
    for dy, dx in ((0, 1), (1, 0)):                                        # kontur
        a, b = K, np.roll(K, (-dy, -dx), (0, 1)); F[(a != b) & (a != 3) & (b != 3) & (e >= 6)] = 3
    n = np.random.default_rng(40 + seed); s = 8; S = N * s; P = np.array([field, border] + accents, np.float32); im = P[F].repeat(s, 0).repeat(s, 1)
    tone = n.normal(0, 1, (N, N)).repeat(s, 0).repeat(s, 1); ab = 1 + .045 * tone + .05 * np.sin(np.mgrid[0:S, 0:S][0] / S * 6.283 * 3 + seed) + .05 * band(n, S / 6, S / 2, s=S)
    v, u = np.mgrid[0:S, 0:S] % s; k = np.sin((u + .5) / s * math.pi) ** .7 * np.sin((v + .5) / s * math.pi) ** .5; pile = band(n, 2, 5, s=S)      # hər ilmə ayrıca qabarıqdır, tük səpələnib
    worn = step(.6, 2.2, band(n, S / 8, S / 3, s=S)) * .16; im = im * ab[..., None] * (.70 + .42 * k + .05 * pile)[..., None]; im = im * (1 - worn[..., None]) + np.array([150, 132, 104], np.float32) * (.75 + .3 * k)[..., None] * worn[..., None]
    return mean(im, np.ones((S, S), bool), P[K].reshape(-1, 3).mean(0) * 1.06), 110 + 60 * k + 10 * tone * k + 9 * pile - 40 * worn


T = [carpet(1, C("7a1a1c"), C("1c2747"), [C("d9c7a0"), C("20140f"), C("b8641f")]), carpet(2, C("1d2c4e"), C("7d1f1d"), [C("d8c8a6"), C("1a120e"), C("3f6a58")]),
     carpet(3, C("8c2a1c"), C("2f4a3b"), [C("e0cfa6"), C("1c130f"), C("c58a2b")]), carpet(4, C("a98a5c"), C("6d1a1b"), [C("e2d6b8"), C("22160f"), C("23375c")])]
save("carpet", np.vstack([np.hstack([T[0][0], T[1][0]]), np.hstack([T[2][0], T[3][0]])]), np.vstack([np.hstack([T[0][1], T[1][1]]), np.hstack([T[2][1], T[3][1]])]), 1024, .020, .4)

# ---------------------------------------------------------------- hamam kaşısı: səkkizguşə + xaç
S = 1024; q = S // 8; n = np.random.default_rng(3); r = random.Random(5); idm = Image.new("I", (S * 3, S * 3), 0); di = ImageDraw.Draw(idm); cols = {}; wob = random.Random(11)
star = lambda cx, cy, R, a=0.: [(cx + math.cos(math.pi / 8 * k + a) * (R if k % 2 == 0 else R * .765), cy + math.sin(math.pi / 8 * k + a) * (R if k % 2 == 0 else R * .765)) for k in range(16)]
for j in range(8):
    for i in range(8):
        lig = (i + j) % 2 == 1; cols[j * 8 + i + 1] = (r.choice([(196, 188, 164), (184, 176, 152), (24, 58, 96)]) if lig else r.choice([(28, 104, 112), (32, 118, 122), (24, 88, 108), (36, 124, 116), (30, 98, 104)]), wob.gauss(0, .012), wob.uniform(-1, 1), wob.uniform(-1, 1))
        for oy in range(3):
            for ox in range(3): di.polygon(star(i * q + q / 2 + ox * S, j * q + q / 2 + oy * S, q * .66 * .735, cols[j * 8 + i + 1][1]), fill=j * 8 + i + 1)
I = np.asarray(idm)[S:2 * S, S:2 * S]; from scipy.ndimage import distance_transform_edt as edt
D = edt(np.tile(I > 0, (3, 3)) & (np.tile(I, (3, 3)) == np.roll(np.tile(I, (3, 3)), 1, 1)) & (np.tile(I, (3, 3)) == np.roll(np.tile(I, (3, 3)), 1, 0)))[S:2 * S, S:2 * S]; y, x = np.mgrid[0:S, 0:S]; lx, ly = (x % q) - q / 2 + .5, (y % q) - q / 2 + .5; rr, an = np.hypot(lx, ly), np.arctan2(ly, lx)
base = np.zeros((S, S, 3), np.float32); tx, ty = np.zeros((S, S)), np.zeros((S, S)); blue = np.zeros((S, S), bool)
for k, (c, _, a, b) in cols.items(): m = I == k; base[m] = c; tx[m] = a; ty[m] = b; blue[m] = c[0] < 100
glz = band(n, 40, 160, s=S); br = band(n, 3, 12, 1, 5, s=S); fine = band(n, 2, 5, s=S); dd, e, _ = cells(n, 900, s=S); crk = np.clip(1.2 - np.abs(e + band(n, 10, 40, s=S)) / 1.1, 0, 1) * step(-.4, .8, band(n, 100, 300, s=S)); inn = step(3, 16, D)
a = base * (1 + .10 * glz + .05 * br * blue - .16 * (1 - inn) + .10 * np.exp(-(rr / (q * .2)) ** 2) * blue)[..., None]
pet = np.abs(rr - q * (.13 + .075 * np.abs(np.cos(an * 4)))) ; line = np.clip(1.6 - pet / 1.8, 0, 1) * (I > 0); dot = np.clip(1.5 - np.abs(rr - q * .045) / 1.6, 0, 1) * (I > 0); mot = np.maximum(line, dot) * .62                          # içində səkkizləçək gül
a = a * (1 - mot[..., None]) + np.where(blue[..., None], np.array([206, 200, 176], np.float32), np.array([38, 100, 118], np.float32)) * mot[..., None]; a *= (1 - .34 * crk * (I > 0))[..., None]
chip = (I > 0) & (D < 15) & (band(n, 14, 50, s=S) - D * .10 > .95); soft = blur(chip.astype(float), 1.0); a = a * (1 - soft[..., None]) + np.array([150, 112, 84], np.float32) * (1 + .10 * fine)[..., None] * soft[..., None]      # qopmuş künc: gil görünür
G = edt(np.tile(I == 0, (3, 3)))[S:2 * S, S:2 * S]; cr = step(1.5, 4.5, G); g = np.array([96, 92, 80], np.float32) * (1 + .10 * fine)[..., None] * (1 - cr[..., None]) + np.array([132, 126, 106], np.float32) * (1 + .03 * fine + .06 * glz - .10 * np.exp(-G / 7))[..., None] * cr[..., None]      # arada boz-sarı xaç kaşı
t = np.clip(D / 2.2, 0, 1)[..., None]; im = g * (1 - t) + a * t; pp = pits(n, 260, 1.2, 5, s=S) * (1 - t[..., 0]); im *= (1 - .55 * pp)[..., None]
save("hamam_tile", mean(im, np.ones((S, S), bool), (108.9, 131.1, 124.1)), 66 + 8 * fine * (1 - np.maximum(t[..., 0], cr)) + 92 * cr - 30 * pp + t[..., 0] * (np.clip(D, 0, 10) * 2.2 + 100 + (tx * lx + ty * ly) * .16 + 3 * glz - 14 * crk - 58 * soft), 512, .010)

# ---------------------------------------------------------------- ablaq hörgü (tarixi vağzal): 0.5 m-lik açıq və tünd daş sıraları, 2 x 2 m
S = 1024; n = np.random.default_rng(9); r = random.Random(9); y, x = np.mgrid[0:S, 0:S] + .5; im = np.zeros((S, S, 3), np.float32); H = np.zeros((S, S), np.float32); wx, wy = band(n, 60, 260, s=S) * .8 + band(n, 6, 24, s=S) * .5, band(n, 60, 260, s=S) * .8 + band(n, 6, 24, s=S) * .5
fine, mid, big, bed = band(n, 2, 4, s=S), band(n, 8, 28, s=S), band(n, 80, 300, s=S), band(n, 4, 16, 7, 1, s=S); peck = band(n, 5, 10, s=S); po = pits(n, 1500, .9, 8, s=S, mask=np.clip(.25 + .4 * band(n, 60, 200, s=S), 0, 1), flat=.7); chips = band(n, 10, 46, s=S); light = np.zeros((S, S), bool)
for j in range(4):
    X = -r.randint(40, 200); cut = []
    while X < S - 150: cut.append(X); X += r.randint(230, 420); [r.uniform(-9, 9)]
    cut = [c for c in cut if c < S - 170]; W = [(c, (cut + [cut[0] + S])[i + 1]) for i, c in enumerate(cut)]
    for a0, b0 in W:
        k, h1, tilt, slope = r.gauss(0, .055), r.uniform(-1, 1), r.uniform(-1, 1), r.uniform(-1, 1); cx, hw = (a0 + b0) / 2, (b0 - a0) / 2; dx = (x - cx + S / 2) % S - S / 2; dy = y - (j * 256 + 128); X, Y = dx + wx, dy + wy
        qx, qy = np.abs(X) - (hw - 2.6 - 7), np.abs(Y) - (128 - 2.6 - 7); sd = 7 - (np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0)); sd = sd - np.clip(chips * 4 - 7.4, 0, 7)             # kənara məsafə (px), qırıq künclər
        m = sd > 0; c = np.array((206, 190, 156) if j % 2 else (150, 126, 96), np.float32); t = np.clip(sd / 3.0, 0, 1); mar = step(16, 24, sd)                                                    # mar: yonulmuş haşiyənin içi (döyəcləmə)
        v = 1 + k + .055 * big + .045 * mid + .06 * bed * (.6 + .4 * mar) + .05 * fine - .42 * po + .10 * np.exp(-((sd - 4) / 3.5) ** 2) - .035 * step(26, 0, sd) + .05 * peck * mar - .05 * dy / 128
        col = c * v[..., None] * (1 + np.array([.028, 0, -.032]) * (h1 + .12 * big[..., None])); im[m] = (im * (1 - t[..., None]) + col * t[..., None])[m]; H[m] = (150 * np.clip(sd / 8, 0, 1) ** .55 + 26 + 12 * tilt + (dx / hw * tilt + dy / 128 * slope) * 7 + 5 * mid + 8 * peck * mar + 4 * fine - 58 * po - 7 * (1 - mar) * step(4, 14, sd))[m]; light |= m & (j % 2 == 1)
jm = im.sum(2) == 0; mort = np.array([118, 106, 86], np.float32) * (1 + .12 * fine + .14 * mid)[..., None]; im[jm] = mort[jm]; H[jm] = (30 + 7 * fine + 6 * mid)[jm]; soot = np.clip(blur((H < 60).astype(float), 5) * 1.3 - .1, 0, 1)
run = step(.7, 2.2, band(n, 8, 40, .12, 1, s=S)) * .16; im *= (1 - .09 * soot * (H >= 60) - run)[..., None]; im[light] = mean(im, light, (206, 190, 156))[light]; dk = ~light & ~jm; im[dk] = mean(im, dk, (141, 118, 89))[dk]
save("ablaq", im, H, 512, .011)

# ---------------------------------------------------------------- köhnə boya: rəng Unity-də material rəngi ilə verilir. Tünd ləkə yoxdur (rəngləyəndə kamuflyaj kimi görünürdü): tük cızıq, xırda qopuq, altında pas axını
S = 1024; n = np.random.default_rng(21); peel, big, grime = band(n, 4, 9, s=S), band(n, 90, 360, s=S), band(n, 6, 46, .10, 1, s=S); f = band(n, 14, 48, s=S) * .72 + band(n, 4, 10, s=S) * .24 + big * .55; chip, prim = step(1.78, 1.83, f), step(1.60, 1.66, f)
sc = blur(lines(n, 170, 16, 150, 0, .5, 1, s=S) + lines(n, 90, 16, 120, 1.57, .4, 1, s=S), .5); sh = blur(lines(n, 60, 20, 120, .3, 1.2, 1, s=S), .5); rust = np.zeros((S, S)); a = chip.copy()
for i in range(90): a = np.roll(a, 1, 0) * .955; rust = np.maximum(rust, a)
rust = blur(rust, 1.6) * np.clip(.55 + .4 * grime, 0, 1); b = 207 + 4 * peel + 8 * big - 13 * np.clip(grime - .5, 0, 3) + 2 * band(n, 2, 3, s=S); im = np.dstack([b, b, b]).astype(np.float32); im *= 1 - np.array([.10, .22, .34], np.float32) * (rust * .8)[..., None]
im = im * (1 - prim[..., None] * .55) + np.array([176, 170, 160], np.float32) * prim[..., None] * .55; ru = np.array([92, 56, 36], np.float32) * (1 + .22 * band(n, 2, 6, s=S))[..., None]; im = im * (1 - chip[..., None]) + ru * chip[..., None]; im = im - 58 * np.clip(sc, 0, 1)[..., None] + 26 * np.clip(sh, 0, 1)[..., None]
im = mean(im, np.ones((S, S), bool), (188, 187, 186)); Image.fromarray(down(im, 512)).save(f"{out}/T_PaintWorn.png")
if TOWN: Image.fromarray(down(im, 512)).save(f"{TOWN}/T_PaintWorn.png")
