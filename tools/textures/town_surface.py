"""Şəhər səthlərinin yaxın plan teksturaları (Assets/Shaders/TownWall.shader, yalnız High və Ultra).
   T_TownDetail.png - 8 növ xırda dənə, yan-yana 512 px (0.5 m): RG normal, B rəng (0.5 = dəyişmir), A hündürlük
   T_TownStone.png  - hörgü xəritəsi, hər hörgü teksturası üçün bir kvadrat: RG daşın mərkəzinə vektor (±0.25 təkrar), B derzə məsafə (4 sm-də 1)
   Hamısı kodla çəkilir / mövcud hündürlük xəritəsindən hesablanır, lisenziya yoxdur. Sıra TownKit.cs-dəki Detail və Stone siyahıları ilə eynidir.
   python3 town_surface.py <Assets/Art/Town> <Assets/Resources/Town>"""
import sys, os
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
from scipy.spatial import cKDTree

S = 512
DETAIL = ["stone", "plaster", "grit", "concrete", "metal", "wood", "weave", "glaze"]
#            tekstura                     ölçü (m)
STONE = [("white_sandstone_blocks_02", 2.0), ("medieval_blocks_05", 2.2), ("rock_tile_floor", 2.6), ("pavement_03", 1.7),
         ("stone_tile_wall", 2.6), ("ablaq", 2.0), ("marble_01", 2.0), ("granite_tile_03", 1.8)]


# ---------------------------------------------------------------- təkrarlanan küy
def band(rng, lo, hi, ax=1.0, ay=1.0, s=S):
    """Dalğa uzunluğu lo..hi piksel olan küy (təkrarlanır), orta 0, yayılma 1. ax/ay: ox üzrə uzadılma."""
    fy, fx = np.meshgrid(np.fft.fftfreq(s), np.fft.fftfreq(s), indexing="ij"); f = np.hypot(fx * ax, fy * ay); f[0, 0] = 1e-9
    w = np.exp(-(np.log(f * np.sqrt(lo * hi)) / np.log(max(1.05, hi / lo)) * 1.6) ** 2); w[0, 0] = 0
    n = np.fft.ifft2(np.fft.fft2(rng.normal(size=(s, s))) * w).real; return n / n.std()


def cells(rng, n, s=S, sq=(1.0, 1.0)):
    """Təkrarlanan Voronoi: (ən yaxın nöqtəyə məsafə, sərhədə məsafə, xana nömrəsi)."""
    p = rng.uniform(0, s, (n, 2)); q = np.concatenate([p + (i * s, j * s) for i in (-1, 0, 1) for j in (-1, 0, 1)]); k = np.tile(np.arange(n), 9)
    y, x = np.mgrid[0:s, 0:s]; d, i = cKDTree(q * sq).query(np.stack([y.ravel() * sq[0], x.ravel() * sq[1]], 1), k=2); a, b = q[i[:, 0]] * sq, q[i[:, 1]] * sq
    e = ((np.stack([y.ravel(), x.ravel()], 1) * sq - (a + b) / 2) * (a - b)).sum(1) / np.maximum(1e-6, np.linalg.norm(a - b, axis=1)); return d[:, 0].reshape(s, s), e.reshape(s, s), k[i[:, 0]].reshape(s, s)


def blur(a, r): return ndi.gaussian_filter(a, r, mode="wrap")
def step(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def lines(rng, n, lmin, lmax, ang, spread, w=1, s=S):
    """Cızıqlar (təkrarlanır)."""
    im = Image.new("F", (s * 2, s * 2), 0); d = ImageDraw.Draw(im)
    for _ in range(n):
        x, y, a, l, v = rng.uniform(0, s), rng.uniform(0, s), ang + rng.normal(0, spread), rng.uniform(lmin, lmax), rng.uniform(.3, 1); c, z = np.cos(a) * l, np.sin(a) * l; b = rng.normal(0, l * .06)
        for ox in (0, s):
            for oy in (0, s): d.line([x + ox, y + oy, x + ox + c / 2 - z / l * b, y + oy + z / 2 + c / l * b, x + ox + c, y + oy + z], fill=float(v), width=w)
    a = np.asarray(im); return np.maximum(np.maximum(a[:s, :s], a[s:, s:]), np.maximum(a[:s, s:], a[s:, :s]))


def pits(rng, n, rmin, rmax, s=S, rough=.35, mask=None, flat=0.):
    """Məsamələr: dərinlik 0..1, kənarı girintili. mask: sıxlıq sahəsi (yığın-yığın düşür), flat: laylanma boyu uzanma."""
    o = np.zeros((s, s)); wob = band(rng, 3, 14, s=s) * rough
    for _ in range(n):
        cx, cy, r, e, a = rng.uniform(0, s), rng.uniform(0, s), rmin * (rmax / rmin) ** (rng.random() ** 3.2), rng.uniform(.45, 1), rng.uniform(0, 3.14) * (1 - flat)
        if mask is not None and rng.random() > mask[int(cy) % s, int(cx) % s]: continue
        R = int(r * 2.4) + 3
        yy, xx = np.arange(int(cy) - R, int(cy) + R), np.arange(int(cx) - R, int(cx) + R); Y, X = np.meshgrid(yy - cy, xx - cx, indexing="ij"); u, v = X * np.cos(a) + Y * np.sin(a), -X * np.sin(a) + Y * np.cos(a)
        ix = np.ix_(yy % s, xx % s); d = np.hypot(u, v / e) / r + wob[ix] * .5; o[ix] = np.maximum(o[ix], np.clip((1 - d) * 1.6, 0, 1))
    return o


# ---------------------------------------------------------------- xırda dənə: (hündürlük, rəng), hər ikisi 0 ətrafında
def stone(r):                                                            # Abşeron əhəngdaşı: qum dənəsi, yığın-yığın balıqqulağı məsamələri, yonma izi
    M = np.clip(.18 + .55 * step(-.1, 1.4, band(r, 60, 200)), 0, 1); p = pits(r, 2100, .9, 11, mask=M, flat=.7); g = band(r, 2, 4); m = band(r, 8, 30, 1, .7); t = blur(lines(r, 60, 24, 100, .5, .22, 2), .8)
    h = .36 * g + .40 * m - 2.3 * p - .6 * t + .35 * band(r, 40, 160); return h, .30 * g + .30 * m - 1.05 * p + .22 * t + .22 * band(r, 60, 200)


def plaster(r):                                                          # suvaq: qum dənəsi, malanın izi, tək-tək tük çat
    g = band(r, 2, 3.5); t = band(r, 4, 14, .3, 1.0); d, e, _ = cells(r, 9); e = e + band(r, 8, 40) * 3.0; ck = np.clip(1.3 - np.abs(e) / 1.2, 0, 1) * step(.1, .8, band(r, 80, 220)); q = pits(r, 420, .9, 6, mask=np.clip(band(r, 50, 160) * .5 + .3, 0, 1))
    return .62 * g + .42 * t + .30 * band(r, 40, 140) - 1.8 * ck - 1.6 * q, .34 * g + .12 * t + .22 * band(r, 40, 160) - 1.1 * ck - .9 * q


def grit(r):                                                             # asfalt / qranit: 3-9 mm çınqıl, aralarda tünd bitum
    N = 5200; d, e, k = cells(r, N); c = r.normal(size=N)[k]; w = step(.0, 2.2, e + .5 * band(r, 3, 7)); up = step(-1.0, .9, r.normal(size=N))[k]; fine = band(r, 2, 4)
    h = 1.2 * w * (.35 + .65 * up) + .22 * fine + .25 * band(r, 30, 120); return h, blur((.34 * c + .30) * w * (.3 + .7 * up) - .50 * (1 - w), .5) + .20 * fine + .15 * band(r, 40, 160)


def concrete(r):                                                         # beton: hava məsamələri, incə toz, cızıq
    g = band(r, 2, 4); p = pits(r, 230, 1.1, 5.5); s = lines(r, 26, 40, 200, 1.0, .9, 1); d, e, _ = cells(r, 7); e = e + band(r, 8, 50) * 4; ck = np.clip(1 - np.abs(e) / 1.2, 0, 1) * step(.2, 1.1, band(r, 70, 220))
    return .42 * g + .4 * band(r, 14, 60) - 2.4 * p - .5 * s - 1.9 * ck, .26 * g + .34 * band(r, 8, 90) - 1.0 * p + .35 * s - 1.3 * ck


def metal(r):                                                            # boyalı dəmir: portağal qabığı, cızıq, pas çopuru
    p = pits(r, 150, 1.2, 6, rough=.6); s = blur(lines(r, 130, 20, 220, .2, 1.2, 1), .5); return .5 * band(r, 7, 16) + .15 * band(r, 2, 4) - 1.7 * p - 1.2 * s, .12 * band(r, 2, 5) + .25 * band(r, 20, 120) - 1.3 * p + .75 * s


def wood(r):                                                             # köhnə taxta: lif (v boyu), çat
    f = band(r, 2, 6, 1, 60) * .55 + band(r, 6, 24, 1, 34) * .8; c = np.clip(band(r, 4, 14, 1, 70) - 1.7, 0, 1.3); return .7 * f - 2.6 * c + .22 * band(r, 2, 4, 1, 4), .50 * f - 1.3 * c + .30 * band(r, 30, 120, 1, 6)


def weave(r):                                                            # parça/kisə: sadə toxunma, 8 px ip
    y, x = np.mgrid[0:S, 0:S] + .5; T = 8.; wx, wy = band(r, 20, 120) * .8, band(r, 20, 120) * .8; X, Y = (x + wx) / T, (y + wy) / T; chk = (np.floor(X) + np.floor(Y)) % 2; a = np.abs(np.sin(np.pi * X)); b = np.abs(np.sin(np.pi * Y))
    h = np.where(chk > 0, a ** .6 * (.55 + .45 * b), b ** .6 * (.55 + .45 * a)); th = band(r, 6, 40, 1, 8) * (chk > 0) + band(r, 6, 40, 8, 1) * (chk == 0); return (h - h.mean()) * 3.2 + .2 * band(r, 2, 3), (h - h.mean()) * 1.6 + .35 * th


def glaze(r):                                                            # cilalı mərmər, kaşı: tük cızıq, şirə çatı, toz
    d, e, _ = cells(r, 60); e = e + band(r, 10, 40) * 1.6; ck = np.clip(1 - np.abs(e) / .9, 0, 1) * step(0, 1, band(r, 50, 200)); s = blur(lines(r, 60, 30, 260, .7, 1.2, 1), .4)
    return .22 * band(r, 20, 80) - .75 * ck - .45 * s, .16 * band(r, 2, 5) + .3 * band(r, 14, 90) - .8 * ck + .3 * s


#          normal gücü, rəng gücü: şeyder bunları material gücü ilə vurur
AMP = dict(stone=(.90, .27), plaster=(.72, .20), grit=(.95, .34), concrete=(.62, .24), metal=(.45, .24), wood=(.75, .24), weave=(.85, .28), glaze=(.30, .16))


def detail(out):
    im = np.zeros((S, S * len(DETAIL), 4), np.uint8)
    for i, n in enumerate(DETAIL):
        h, c = globals()[n](np.random.default_rng(100 + i)); h, c = h - h.mean(), c - c.mean(); kn, kc = AMP[n]; b = blur(h, .55)
        gx, gy = (np.roll(b, -1, 1) - np.roll(b, 1, 1)) * .5 * kn, (np.roll(b, 1, 0) - np.roll(b, -1, 0)) * .5 * kn; z = 1 / np.sqrt(1 + gx * gx + gy * gy)      # Unity: v yuxarı
        A = np.dstack([-gx * z, -gy * z, np.tanh(c * kc * 1.4), np.tanh(h * .42)]) * .5 + .5; im[:, i * S:(i + 1) * S] = np.clip(A * 255 + .5, 0, 255)
    Image.fromarray(im, "RGBA").save(f"{out}/T_TownDetail.png")


# ---------------------------------------------------------------- hörgü xəritəsi
def label_water(a, h, n):
    """Daşlar: derz = hündürlüyü qonşularından aşağı və ya rəngi fərqli zolaq; daşın içi watershed ilə böyüdülür. 3x3 təkrar kənarları düzəldir."""
    from skimage.segmentation import watershed
    from skimage.measure import label
    P = PARAM[n]; g = a.mean(2) / 255.; H = h / 255.
    joint = P["h"] * np.clip(blur(H, P["r"]) - blur(H, .8), 0, 1) + P["c"] * np.clip(blur(g, P["r"]) - blur(g, .8), 0, 1) + P["e"] * ndi.gaussian_gradient_magnitude(H, 1.0, mode="wrap"); joint = blur(joint, P.get("s", 1.0)); joint /= np.percentile(joint, 98)
    J = np.tile(joint, (3, 3)); free = J < P["t"]; D = ndi.distance_transform_edt(free); m = label(D > P["m"], connectivity=1); L = watershed(-np.minimum(D, P["m"] * 3) + J * 2, m)
    # sərhədində derz olmayan qonşular (daşın içindəki çat, ləkə) və qırıntılar birləşir
    from skimage.graph import rag_boundary, merge_hierarchical
    def w(g, src, dst, x): a, b = g[src].get(x, {"weight": 0., "count": 0}), g[dst].get(x, {"weight": 0., "count": 0}); c = a["count"] + b["count"]; return {"count": c, "weight": (a["count"] * a["weight"] + b["count"] * b["weight"]) / c}
    L = merge_hierarchical(L, rag_boundary(L, J.astype(float)), P["g"], False, True, lambda g, s, d: None, w) + 1
    for _ in range(4):
        ar = np.bincount(L.ravel()); small = np.isin(L, np.flatnonzero((ar < P["a"]) & (ar > 0)))
        if not small.any(): break
        i = ndi.distance_transform_edt(small, return_distances=False, return_indices=True); L = np.where(small, L[tuple(i)], L)
    L = label(L, connectivity=1); return L[S:2 * S, S:2 * S], L


#  h, c, e: hündürlük / rəng / yamacın payı; r: derz eni; t: derz həddi; m: daşın ən kiçik yarımeni; g: birləşmə həddi; a: ən kiçik sahə (px)
PARAM = {"white_sandstone_blocks_02": dict(h=1.0, c=.4, e=0, r=11, t=.42, m=7, g=.30, a=420), "medieval_blocks_05": dict(h=1.0, c=1.2, e=0, r=12, t=.38, m=6, g=.22, a=130), "rock_tile_floor": dict(h=1.2, c=.0, e=0, r=14, t=.36, m=10, g=.42, a=2600),
         "pavement_03": dict(h=1.0, c=.0, e=0, r=6, t=.40, m=4, s=.6, g=.2, a=120), "stone_tile_wall": dict(h=.0, c=1.0, e=.6, r=5, t=.30, m=10, s=.5, g=.2, a=900), "ablaq": dict(h=1.0, c=.0, e=0, r=8, t=.40, m=12, s=.5, g=.3, a=3000), "marble_01": dict(h=.0, c=1.0, e=1.0, r=4, t=.35, m=14, s=.5, g=.45, a=2500), "granite_tile_03": dict(h=1.0, c=.0, e=0, r=5, t=.40, m=20, s=.5, g=.5, a=6000)}


def stonemap(L3, size):
    """RG: mərkəzə vektor, B: derzə məsafə. L3: 3x3 təkrarlanmış nömrələr."""
    ids = np.arange(1, L3.max() + 1); c = np.array(ndi.center_of_mass(np.ones_like(L3), L3, ids)); y, x = np.mgrid[S:2 * S, S:2 * S]; L = L3[S:2 * S, S:2 * S]; cc = c[L - 1]
    dv, du = (cc[..., 0] - y) / S, (cc[..., 1] - x) / S; edge = (L3 != np.roll(L3, 1, 0)) | (L3 != np.roll(L3, 1, 1)); d = ndi.distance_transform_edt(~edge)[S:2 * S, S:2 * S] * size / S
    return np.dstack([np.clip(du * 2 + .5, 0, 1), np.clip(-dv * 2 + .5, 0, 1), np.clip(d / .04, 0, 1)])


def stonearray(art, out, dbg=None):
    im = np.zeros((S, S * len(STONE), 3), np.uint8)
    for i, (n, size) in enumerate(STONE):
        t = Image.open(f"{art}/T_{n}_AH.png"); a = np.asarray(t.convert("RGB").resize((S, S), Image.LANCZOS), np.float32); h = np.asarray(t.getchannel("A").resize((S, S), Image.LANCZOS), np.float32); _, L3 = label_water(a, h, n)
        if dbg:
            L = L3[S:2 * S, S:2 * S]; e = (L != np.roll(L, 1, 0)) | (L != np.roll(L, 1, 1)); v = a.copy(); v[e] = (255, 0, 0); Image.fromarray(v.astype(np.uint8)).save(f"{dbg}/{n}.png"); print(n, len(np.unique(L)))
        im[:, i * S:(i + 1) * S] = np.clip(stonemap(L3, size) * 255 + .5, 0, 255)
    Image.fromarray(im, "RGB").save(f"{out}/T_TownStone.png")


if __name__ == "__main__":
    art, out = sys.argv[1], sys.argv[2]; os.makedirs(out, exist_ok=True); detail(out)
    if "--detail" not in sys.argv: stonearray(art, out, next((a[6:] for a in sys.argv if a.startswith("--dbg=")), None))
