"""
Baku Quarantine - prosedural PBR teksturalar (tile olunan).
Hər material üçün URP Lit xəritələri:
  T_<Ad>_Albedo.png              (sRGB)
  T_<Ad>_Normal.png              (OpenGL, +Y)
  T_<Ad>_MetallicSmoothness.png  (R = metallic, A = smoothness)
  T_<Ad>_AO.png                  (ambient occlusion)
  T_<Ad>_Height.png              (parallax / displacement)
İstifadə: python3 gen_textures.py <output_dir> [--size 2048] [--only Limestone,Plaster]
"""
import sys, os, argparse
import numpy as np
from PIL import Image
from scipy.spatial import cKDTree

ap = argparse.ArgumentParser()
ap.add_argument("out", nargs="?", default="Assets/Art/Textures")
ap.add_argument("--size", type=int, default=2048)
ap.add_argument("--only", default="")
A = ap.parse_args()
OUT, N = A.out, A.size
ONLY = set(filter(None, A.only.split(",")))
os.makedirs(OUT, exist_ok=True)
F = np.float32
YY, XX = (np.mgrid[0:N, 0:N].astype(F) + 0.5) / N
_f = np.fft.fftfreq(N).astype(F) * N          # tsikl/tile
FX, FY = np.meshgrid(_f, _f)


# ============================================================ əsas alətlər
def rng_for(name):
    return np.random.default_rng(abs(hash(name)) % (2 ** 32))


def norm01(a):
    a = a - a.min(); return a / (a.max() + 1e-9)


def noise(rng, freq, aniso=(1.0, 1.0)):
    """Periodik noise. freq = tile başına təxmini dalğa sayı."""
    w = rng.standard_normal((N, N)).astype(F)
    filt = np.exp(-((FX / (freq * aniso[0])) ** 2 + (FY / (freq * aniso[1])) ** 2))
    return norm01(np.real(np.fft.ifft2(np.fft.fft2(w) * filt)).astype(F))


def fbm(rng, freq, octaves=6, gain=0.5, aniso=(1.0, 1.0)):
    acc = np.zeros((N, N), F); amp, tot = 1.0, 0.0
    for i in range(octaves):
        acc += noise(rng, freq * 2 ** i, aniso) * amp; tot += amp; amp *= gain
    return acc / tot


def blur(a, px):
    filt = np.exp(-((FX * px / N) ** 2 + (FY * px / N) ** 2) * 2 * np.pi ** 2)
    return np.real(np.fft.ifft2(np.fft.fft2(a) * filt)).astype(F)


def warp(rng, amount, freq):
    """Koordinat təhrifi (domain warp) - təbii, əyri kənarlar üçün."""
    return (XX + (noise(rng, freq) - 0.5) * amount) % 1, (YY + (noise(rng, freq) - 0.5) * amount) % 1


def voronoi(rng, cells, jitter=0.9, x=None, y=None):
    """Periodik Voronoi: F1, F2-F1 (kənara məsafə), hüceyrə id."""
    x = XX if x is None else x; y = YY if y is None else y
    g = np.stack(np.meshgrid(np.arange(cells), np.arange(cells)), -1).reshape(-1, 2).astype(F)
    pts = (g + 0.5 + (rng.random(g.shape) - 0.5) * jitter) / cells
    tiles = [pts + np.array([dx, dy], F) for dx in (-1, 0, 1) for dy in (-1, 0, 1)]
    allp = np.concatenate(tiles); ids = np.tile(np.arange(len(pts)), 9)
    q = np.stack([x.ravel(), y.ravel()], -1)
    d, i = cKDTree(allp).query(q, k=2, workers=-1)
    f1 = d[:, 0].reshape(N, N).astype(F) * cells
    edge = (d[:, 1] - d[:, 0]).reshape(N, N).astype(F) * cells
    return f1, edge, ids[i[:, 0]].reshape(N, N)


def cell_rand(ids, seed):
    r = np.random.default_rng(seed).random(ids.max() + 1).astype(F)
    return r[ids]


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)


def rgb(c):
    return np.array(c, F) / 255.0


def lerp(a, b, t):
    t = np.asarray(t, F)
    if t.ndim == 2 and (np.ndim(a) == 3 or np.ndim(b) == 3):
        t = t[..., None]
    return a + (b - a) * t


def ramp(t, c0, c1):
    return lerp(np.broadcast_to(rgb(c0), (N, N, 3)), np.broadcast_to(rgb(c1), (N, N, 3)), t)


def ashlar(rng, rows, cols_avg, mortar, chip):
    """Qeyri-bərabər ölçülü daş bloklar (Abşeron əhəngdaşı hörgüsü)."""
    hs = rng.uniform(0.7, 1.3, rows); hs = np.cumsum(np.r_[0, hs / hs.sum()])
    wx, wy = warp(rng, chip, 40)
    row = np.clip(np.searchsorted(hs, wy, side="right") - 1, 0, rows - 1)
    y0, y1 = hs[row], hs[row + 1]
    edge_y = np.minimum(wy - y0, y1 - wy)
    edge_x = np.full((N, N), 1.0, F); bid = np.zeros((N, N), np.int64)
    for r in range(rows):
        m = row == r
        n = max(2, int(round(cols_avg * rng.uniform(0.8, 1.2))))
        ws = rng.uniform(0.6, 1.4, n); xs = np.cumsum(np.r_[0, ws / ws.sum()])
        off = rng.random()
        xx = (wx[m] + off) % 1
        c = np.clip(np.searchsorted(xs, xx, side="right") - 1, 0, n - 1)
        edge_x[m] = np.minimum(xx - xs[c], xs[c + 1] - xx)
        bid[m] = r * 1000 + c
    edge = np.minimum(edge_x * 0.6, edge_y)          # metrik deyil, sadəcə forma
    block = smooth(mortar, mortar * 3.5, edge)
    return block, edge, bid


def pores(rng, density, size_freq):
    return smooth(1 - density, 1 - density * 0.4, noise(rng, size_freq)) * smooth(0.55, 0.8, noise(rng, 30))


def streaks(rng, freq=18):
    """Şaquli yağış/çirk axıntıları."""
    s = noise(rng, freq, aniso=(1.0, 0.06))
    return smooth(0.55, 0.9, s * (0.6 + 0.4 * noise(rng, 6)))


def cavity_ao(h, radius=10, strength=3.0):
    return np.clip(1 - np.maximum(blur(h, radius) - h, 0) * strength, 0, 1)


def normal_map(h, strength):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * strength * N / 512
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * strength * N / 512
    n = np.dstack([-dx, dy, np.ones_like(h)])       # şəkil y aşağı -> OpenGL +Y
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * 0.5 + 0.5


def save(name, albedo, height, smoothness, metallic=None, nstr=6.0, ao=None, ao_radius=10, ao_str=3.0, alpha=None):
    if ONLY and name not in ONLY:
        return
    if ao is None:
        ao = cavity_ao(height, ao_radius, ao_str)
    albedo = np.clip(albedo, 0, 1)
    metallic = np.zeros((N, N), F) if metallic is None else np.broadcast_to(np.asarray(metallic, F), (N, N))
    smoothness = np.broadcast_to(np.asarray(smoothness, F), (N, N))
    height = np.broadcast_to(np.asarray(height, F), (N, N))
    u8 = lambda a: (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)
    p = f"{OUT}/T_{name}"
    if alpha is not None:
        Image.fromarray(u8(np.dstack([albedo, alpha])), "RGBA").save(p + "_Albedo.png", optimize=True)
    else:
        Image.fromarray(u8(albedo)).save(p + "_Albedo.png", optimize=True)
    Image.fromarray(u8(normal_map(height, nstr))).save(p + "_Normal.png", optimize=True)
    ms = np.dstack([metallic, metallic, metallic, np.clip(smoothness, 0, 1)])
    Image.fromarray(u8(ms), "RGBA").save(p + "_MetallicSmoothness.png", optimize=True)
    Image.fromarray(u8(ao)).save(p + "_AO.png", optimize=True)
    Image.fromarray((np.clip(height, 0, 1) * 65535).astype(np.uint16)).save(p + "_Height.png")
    print("ok", name, flush=True)


def want(name):
    return not ONLY or name in ONLY


# ============================================================ 1) Abşeron əhəngdaşı hörgü
def limestone(name="Limestone", rows=7, cols=3.2, seed_tint=(214, 190, 146)):
    rng = rng_for(name)
    block, edge, bid = ashlar(rng, rows, cols, 0.0035, 0.008)
    r1, r2 = cell_rand(bid, 1), cell_rand(bid, 2)
    surf = fbm(rng, 6, 7)
    pit = pores(rng, 0.12, 260)
    chip = smooth(0.7, 0.85, noise(rng, 50)) * (1 - smooth(0.0, 0.02, edge))   # kənar qopmaları
    h = 0.35 + block * (0.4 + 0.15 * surf + 0.08 * (r1 - 0.5)) - pit * 0.1 - chip * 0.15
    h = np.clip(h, 0, 1)
    base = ramp(surf, (176, 150, 108), seed_tint)
    base *= (0.86 + 0.24 * r1)[..., None]
    base = lerp(base, base * rgb((255, 235, 215)), r2 * 0.5)                  # isti/soyuq fərq
    mortar = ramp(noise(rng, 80), (165, 150, 124), (192, 178, 150))
    alb = lerp(mortar, base, block)
    st = streaks(rng)
    alb = lerp(alb, alb * rgb((120, 110, 95)), st * 0.45)                      # yağış izləri
    alb = lerp(alb, alb * 0.55, pit * 0.8)
    lich = smooth(0.7, 0.85, fbm(rng, 10, 5)) * 0.35                           # liken/kif ləkələri
    alb = lerp(alb, rgb((95, 100, 80)) * np.ones_like(alb), lich)
    sm = 0.18 + 0.08 * surf - pit * 0.1 + st * 0.05
    save(name, alb, h, sm, nstr=6, ao_str=1.5)


# ============================================================ 2) Suvaq (çatlar, qopmuş yerlər)
def plaster():
    name = "Plaster"; rng = rng_for(name)
    base_n = fbm(rng, 4, 7)
    alb = ramp(base_n, (196, 178, 146), (236, 224, 200))
    wx, wy = warp(rng, 0.08, 6)
    _, edge, _ = voronoi(rng, 6, 1.0, wx, wy)
    crack = (1 - smooth(0.0, 0.008, edge)) * smooth(0.62, 0.75, noise(rng, 4))
    peel = smooth(0.66, 0.70, fbm(rng, 3, 6))                                  # suvaq qopub, daş görünür
    block, _, bid = ashlar(rng, 16, 7, 0.008, 0.01)
    brick = lerp(ramp(noise(rng, 60), (130, 116, 92), (150, 134, 106)),
                 ramp(cell_rand(bid, 3), (168, 142, 100), (205, 180, 136)), block)
    alb = lerp(alb, brick, peel)
    st = streaks(rng, 12)
    alb = lerp(alb, alb * rgb((140, 128, 108)), st * 0.5)
    alb = lerp(alb, alb * 0.45, crack)
    h = 0.75 + base_n * 0.08 - crack * 0.5 - peel * (0.35 - block * 0.15)
    rim = smooth(0.58, 0.66, fbm(rng, 3, 6)) * (1 - peel)                       # qopma kənarı
    alb = lerp(alb, alb * 0.8, rim * 0.6)
    sm = 0.12 + base_n * 0.05
    save(name, alb, np.clip(h, 0, 1), sm, nstr=5)


# ============================================================ 3) Daş döşəmə (küçələr)
def cobblestone():
    name = "Cobblestone"; rng = rng_for(name)
    wx, wy = warp(rng, 0.02, 20)
    f1, edge, cid = voronoi(rng, 14, 0.75, wx, wy)
    r1, r2 = cell_rand(cid, 4), cell_rand(cid, 5)
    dome = np.sqrt(np.clip(smooth(0.0, 0.35, edge), 0, 1))
    surf = fbm(rng, 30, 5)
    gap = 1 - smooth(0.03, 0.09, edge)
    h = dome * (0.75 + 0.15 * r1 + 0.1 * surf) * (1 - gap * 0.9)
    stone = ramp(surf, (92, 86, 78), (150, 140, 124)) * (0.75 + 0.45 * r1)[..., None]
    stone = lerp(stone, stone * rgb((255, 225, 190)), r2 * 0.35)
    worn = smooth(0.4, 0.9, dome) * 0.15                                         # ayaq altında cilalanma
    stone = stone * (1 + worn)[..., None]
    dirt = ramp(noise(rng, 90), (38, 34, 28), (64, 56, 44))
    alb = lerp(stone, dirt, gap)
    sm = (0.28 + worn * 1.5 + r2 * 0.08) * (1 - gap) + 0.06 * gap
    save(name, alb, np.clip(h, 0, 1), sm, nstr=9, ao_radius=14, ao_str=2.5)


# ============================================================ 4) Asfalt
def asphalt():
    name = "Asphalt"; rng = rng_for(name)
    agg = np.random.default_rng(9).random((N, N)).astype(F)
    agg = blur(agg, 1.2); agg = norm01(agg)
    stones = smooth(0.62, 0.75, agg)
    base = fbm(rng, 5, 6)
    alb = ramp(base, (34, 34, 36), (62, 61, 60))
    alb = lerp(alb, ramp(noise(rng, 200), (90, 88, 84), (140, 136, 128)), stones * 0.6)
    wx, wy = warp(rng, 0.1, 5)
    _, edge, _ = voronoi(rng, 4, 1.0, wx, wy)
    crack = (1 - smooth(0.0, 0.01, edge)) * smooth(0.5, 0.7, noise(rng, 4))
    patch = smooth(0.7, 0.72, fbm(rng, 3, 4))
    alb = lerp(alb, alb * 0.7, patch)
    alb = lerp(alb, alb * 0.3, crack)
    h = 0.6 + stones * 0.15 + base * 0.1 - crack * 0.5 + patch * 0.03
    sm = 0.1 + stones * 0.08 + patch * 0.05
    save(name, alb, np.clip(h, 0, 1), sm, nstr=5)


# ============================================================ 5) Beton
def concrete():
    name = "Concrete"; rng = rng_for(name)
    base = fbm(rng, 4, 7)
    pit = pores(rng, 0.08, 300)
    alb = ramp(base, (118, 117, 112), (178, 176, 168))
    alb = lerp(alb, alb * rgb((150, 140, 120)), streaks(rng, 14) * 0.5)
    alb = lerp(alb, alb * 0.5, pit)
    spl = smooth(0.75, 0.78, fbm(rng, 6, 5))                                      # qopmuş künc/ləkə
    alb = lerp(alb, alb * 0.82, spl)
    h = 0.7 + base * 0.12 - pit * 0.25 - spl * 0.1
    sm = 0.15 + base * 0.05
    save(name, alb, np.clip(h, 0, 1), sm, nstr=5)


# ============================================================ 6) Qum torbası
def sandbag():
    name = "Sandbag"; rng = rng_for(name)
    rows, cols = 6, 3
    ry = (YY * rows) % 1; row = np.floor(YY * rows)
    rx = (XX * cols + 0.5 * (row % 2)) % 1
    bid = (row * 10 + np.floor(XX * cols + 0.5 * (row % 2)) % cols).astype(np.int64)
    bulge = np.sin(np.clip(ry, 0, 1) * np.pi) ** 0.6 * np.sin(np.clip(rx, 0, 1) * np.pi) ** 0.25
    crease = noise(rng, 40, aniso=(0.3, 1.0))
    weave = (np.sin(XX * N * 0.9) * 0.5 + 0.5) * 0.5 + (np.sin(YY * N * 0.9) * 0.5 + 0.5) * 0.5
    seam = 1 - smooth(0.0, 0.02, np.abs(rx - 0.5))
    h = bulge * (0.8 + 0.12 * crease) + weave * 0.04 - seam * 0.05
    r1 = cell_rand(bid, 6)
    alb = ramp(fbm(rng, 8, 5), (112, 100, 68), (168, 150, 104)) * (0.82 + 0.3 * r1)[..., None]
    alb = lerp(alb, rgb((96, 98, 70)) * np.ones_like(alb), r1 * 0.35)            # bəziləri zeytuni
    alb = alb * (0.88 + 0.12 * weave)[..., None]
    dirt = smooth(0.0, 0.25, 1 - bulge) * 0.5
    alb = lerp(alb, alb * 0.45, dirt)
    save(name, alb, np.clip(h, 0, 1), 0.08 + weave * 0.04, nstr=10, ao_radius=18, ao_str=2.0)


# ============================================================ 7) Hərbi boyalı metal (qopmuş boya, pas)
def metal_rust(name="MetalRust", paint_cols=((62, 70, 48), (88, 96, 66)), chip_at=0.62):
    rng = rng_for(name)
    wear = fbm(rng, 5, 7)
    chip = smooth(chip_at, chip_at + 0.04, wear)          # boya qopub
    rust = smooth(0.66, 0.8, wear + noise(rng, 30) * 0.1)  # dərin qopma -> pas
    bare = chip * (1 - rust)
    paint = ramp(fbm(rng, 3, 4), *paint_cols)                 # zeytuni hərbi boya (Iron: qara çuqun)
    rustc = ramp(fbm(rng, 30, 5), (82, 38, 16), (156, 82, 38))
    steel = ramp(noise(rng, 120), (120, 122, 124), (170, 172, 174))
    alb = lerp(paint, steel, bare); alb = lerp(alb, rustc, rust)
    scratch = smooth(0.92, 0.97, noise(rng, 300, aniso=(0.05, 1.0))) * (1 - chip)
    alb = lerp(alb, steel, scratch * 0.7)
    st = streaks(rng, 16) * (1 - chip)
    alb = lerp(alb, rustc * 0.8, st * 0.4)
    h = 0.7 - chip * 0.08 + rust * (noise(rng, 150) - 0.5) * 0.1
    met = np.clip(bare + scratch * 0.7, 0, 1)
    sm = 0.35 * (1 - chip) + 0.6 * bare - 0.25 * rust
    save(name, alb, np.clip(h, 0, 1), np.clip(sm, 0.05, 1), met, nstr=4)


# ============================================================ 8) Köhnə taxta (eyvanlar, qapılar)
def wood():
    name = "Wood"; rng = rng_for(name)
    n = 7; ws = rng.uniform(0.7, 1.3, n); xs = np.cumsum(np.r_[0, ws / ws.sum()])
    plank = np.clip(np.searchsorted(xs, XX, side="right") - 1, 0, n - 1)
    px = (XX - xs[plank]) / (xs[plank + 1] - xs[plank])
    r = np.random.default_rng(3).random((n, 3)).astype(F)
    warpg = noise(rng, 6, aniso=(1.0, 0.2)) * 3
    kx, ky = r[plank, 0], r[plank, 1]
    kd = np.sqrt(((px - (0.3 + 0.4 * kx)) * 4) ** 2 + ((YY - ky) * 1.0) ** 2)
    knot = np.exp(-kd * 6)
    grain = np.sin((px * 9 + warpg + knot * 3 + r[plank, 2] * 10) * np.pi * 2) * 0.5 + 0.5
    fine = noise(rng, 400, aniso=(1.0, 0.04))
    gap = 1 - smooth(0.0, 0.025, np.minimum(px, 1 - px))
    weather = fbm(rng, 4, 5)
    c = ramp(grain * 0.6 + fine * 0.4, (70, 44, 26), (132, 90, 54))
    c = lerp(c, ramp(fine, (110, 104, 96), (150, 144, 134)), smooth(0.45, 0.8, weather) * 0.7)  # boz aşınma
    c = lerp(c, c * 0.5, knot * 0.8)
    alb = lerp(c, c * 0.25, gap)
    h = 0.75 + grain * 0.06 + fine * 0.05 - gap * 0.6 - knot * 0.05
    sm = 0.12 + grain * 0.06
    save(name, alb, np.clip(h, 0, 1), sm, nstr=6)


# ============================================================ 9) Karantin zolaqları (boyalı metal)
def hazard():
    name = "HazardStripes"; rng = rng_for(name)
    stripe = smooth(0.48, 0.52, ((XX + YY) * 6) % 1)
    red, white = rgb((176, 28, 26)), rgb((222, 220, 208))
    alb = lerp(np.broadcast_to(red, (N, N, 3)), np.broadcast_to(white, (N, N, 3)), stripe)
    wear = fbm(rng, 6, 6); chip = smooth(0.68, 0.7, wear)
    steel = ramp(noise(rng, 100), (90, 90, 92), (140, 140, 142))
    alb = lerp(alb, steel, chip)
    dirt = fbm(rng, 3, 5)
    alb = alb * (0.7 + 0.3 * dirt)[..., None]
    alb = lerp(alb, alb * rgb((120, 100, 80)), streaks(rng, 10) * 0.5)
    h = 0.7 - chip * 0.05
    save(name, alb, h, 0.45 * (1 - chip) + 0.3 * chip, chip * 0.8, nstr=3)


# ============================================================ 10) Pəncərə (taxta çərçivə + çirkli şüşə)
def window():
    name = "Window"; rng = rng_for(name)
    fx, fy = np.abs(XX - 0.5), np.abs(YY - 0.5)
    frame = np.maximum(smooth(0.43, 0.44, fx), smooth(0.43, 0.44, fy))
    mull = np.maximum(1 - smooth(0.015, 0.02, np.abs(XX - 0.5)), 1 - smooth(0.015, 0.02, np.abs(YY - 0.38)))
    fr = np.clip(frame + mull, 0, 1)
    glass = ramp(fbm(rng, 4, 5), (14, 18, 24), (46, 54, 62))
    grime = fbm(rng, 6, 5) * smooth(0.2, 0.0, np.minimum(np.minimum(XX, 1 - XX), np.minimum(YY, 1 - YY)) - 0.05)
    glass = lerp(glass, rgb((90, 84, 70)) * np.ones_like(glass), smooth(0.3, 0.9, fbm(rng, 5, 5)) * 0.3)
    paint = ramp(fbm(rng, 10, 5), (78, 50, 30), (110, 74, 44))
    alb = lerp(glass, paint, fr)
    h = 0.4 + fr * 0.5
    sm = 0.9 * (1 - fr) - grime * 0.3 + fr * 0.2
    save(name, alb, h, np.clip(sm, 0, 1), nstr=8)


# ============================================================ 11) Dam (kir/bitum)
def roof():
    name = "RoofTar"; rng = rng_for(name)
    base = fbm(rng, 6, 6)
    alb = ramp(base, (28, 27, 26), (60, 57, 52))
    gravel = smooth(0.7, 0.8, norm01(blur(np.random.default_rng(5).random((N, N)).astype(F), 1.5)))
    alb = lerp(alb, ramp(noise(rng, 200), (110, 104, 96), (150, 144, 134)), gravel * 0.5)
    pud = smooth(0.7, 0.73, fbm(rng, 3, 4))
    h = 0.6 + gravel * 0.15 + base * 0.1 - pud * 0.1
    save(name, alb, np.clip(h, 0, 1), 0.15 + pud * 0.6, nstr=5)


# ============================================================ XARABALIQ teksturaları
def soot_streaks(rng, strength=1.0):
    """Pəncərə/yanğın hisi: yuxarıya doğru qaralan şaquli ləkələr."""
    s = noise(rng, 7, aniso=(1.0, 0.12))
    m = smooth(0.5, 0.85, s * (0.55 + 0.45 * fbm(rng, 3, 4)))
    return np.clip(m * strength, 0, 1)


def plaster_ruined():
    name = "PlasterRuined"; rng = rng_for(name)
    base_n = fbm(rng, 4, 7)
    alb = ramp(base_n, (150, 138, 116), (205, 192, 168))
    wx, wy = warp(rng, 0.1, 6)
    _, edge, _ = voronoi(rng, 5, 1.0, wx, wy)
    crack = (1 - smooth(0.0, 0.01, edge)) * smooth(0.45, 0.6, noise(rng, 4))
    peel = smooth(0.52, 0.56, fbm(rng, 3, 6))                                  # böyük qopmuş sahələr
    block, _, bid = ashlar(rng, 14, 6, 0.008, 0.012)
    brick = lerp(ramp(noise(rng, 60), (95, 84, 66), (120, 106, 84)),
                 ramp(cell_rand(bid, 3), (140, 118, 84), (185, 160, 118)), block)
    alb = lerp(alb, brick, peel)
    soot = soot_streaks(rng, 0.85)
    alb = lerp(alb, alb * rgb((40, 36, 32)), soot)
    moss = smooth(0.62, 0.8, fbm(rng, 5, 5)) * 0.55
    alb = lerp(alb, ramp(noise(rng, 90), (52, 62, 40), (85, 95, 58)), moss)
    alb = lerp(alb, alb * rgb((120, 110, 95)), streaks(rng, 10) * 0.6)
    alb = lerp(alb, alb * 0.3, crack)
    h = 0.75 + base_n * 0.08 - crack * 0.5 - peel * (0.4 - block * 0.18) + moss * 0.05
    save(name, alb, np.clip(h, 0, 1), 0.08 + moss * 0.1, nstr=6)


def limestone_ruined():
    name = "LimestoneRuined"; rng = rng_for(name)
    block, edge, bid = ashlar(rng, 7, 3.2, 0.005, 0.02)
    r1 = cell_rand(bid, 1); missing = cell_rand(bid, 7) > 0.975                 # düşmüş bloklar
    surf = fbm(rng, 6, 7)
    chip = smooth(0.55, 0.75, noise(rng, 40)) * (1 - smooth(0.0, 0.035, edge))
    h = 0.35 + block * (0.4 + 0.15 * surf) - chip * 0.25
    h = np.where(missing, 0.05 + surf * 0.1, h)
    base = ramp(surf, (150, 128, 92), (196, 172, 128)) * (0.8 + 0.25 * r1)[..., None]
    mortar = ramp(noise(rng, 80), (120, 108, 88), (150, 136, 112))
    alb = lerp(mortar, base, block)
    alb = np.where(missing[..., None], rgb((96, 82, 64)) * (0.7 + 0.3 * surf[..., None]), alb)
    alb = lerp(alb, alb * rgb((35, 32, 30)), soot_streaks(rng, 0.7))
    alb = lerp(alb, ramp(noise(rng, 90), (50, 60, 38), (80, 92, 55)), smooth(0.66, 0.82, fbm(rng, 5, 5)) * 0.5)
    save(name, alb, np.clip(h, 0, 1), 0.12 + 0.05 * surf, nstr=7, ao_str=2.0)


def rubble():
    name = "Rubble"; rng = rng_for(name)
    f1a, ea, ida = voronoi(rng, 9, 1.0)
    f1b, eb, idb = voronoi(rng, 22, 1.0)
    big = np.sqrt(np.clip(smooth(0.0, 0.3, ea), 0, 1)); small = np.sqrt(np.clip(smooth(0.0, 0.3, eb), 0, 1))
    pick = cell_rand(ida, 11) > 0.45
    h = np.where(pick, big * 0.9, small * 0.6) + fbm(rng, 30, 4) * 0.1
    r1 = np.where(pick, cell_rand(ida, 12), cell_rand(idb, 13))
    stone = lerp(ramp(r1, (110, 100, 86), (185, 168, 132)), ramp(r1, (70, 66, 62), (120, 116, 110)), (cell_rand(idb, 14) > 0.7).astype(F))
    dust = ramp(fbm(rng, 10, 5), (70, 62, 52), (120, 108, 90))
    alb = lerp(dust, stone, smooth(0.08, 0.3, h))
    alb = lerp(alb, alb * 0.5, smooth(0.6, 0.9, noise(rng, 6)) * 0.4)            # his
    save(name, alb, np.clip(h, 0, 1), 0.1, nstr=9, ao_radius=12, ao_str=2.5)


def burnt():
    name = "Burnt"; rng = rng_for(name)
    n = fbm(rng, 6, 7)
    rust = smooth(0.55, 0.75, fbm(rng, 8, 5))
    ash = smooth(0.7, 0.85, noise(rng, 40))
    alb = ramp(n, (12, 11, 10), (45, 40, 36))
    alb = lerp(alb, ramp(fbm(rng, 30, 4), (70, 34, 16), (130, 66, 30)), rust * 0.85)
    alb = lerp(alb, rgb((140, 136, 130)) * np.ones_like(alb), ash * 0.5)
    blister = smooth(0.75, 0.8, noise(rng, 120))
    h = 0.6 + n * 0.1 + blister * 0.08 - rust * 0.05
    met = (1 - rust) * (1 - ash) * 0.35
    save(name, alb, np.clip(h, 0, 1), 0.18 + (1 - rust) * 0.15, met, nstr=5)


def window_broken():
    name = "WindowBroken"; rng = rng_for(name)
    fx, fy = np.abs(XX - 0.5), np.abs(YY - 0.5)
    frame = np.maximum(smooth(0.43, 0.44, fx), smooth(0.43, 0.44, fy))
    mull = np.maximum(1 - smooth(0.015, 0.02, np.abs(XX - 0.5)), 1 - smooth(0.015, 0.02, np.abs(YY - 0.38)))
    fr = np.clip(frame + mull, 0, 1)
    # qırıq şüşə: kənarlarda dişli qalıqlar, ortası boş (qaranlıq interyer)
    f1, edge, cid = voronoi(rng, 7, 1.0)
    d_edge = np.minimum(np.minimum(XX, 1 - XX), np.minimum(YY, 1 - YY))
    shard = (cell_rand(cid, 21) > 0.55) & (d_edge < 0.12 + 0.1 * cell_rand(cid, 22))
    hole = rgb((6, 6, 7)) * (0.6 + 0.4 * fbm(rng, 4, 4))[..., None]
    glass = ramp(fbm(rng, 6, 4), (40, 48, 54), (90, 98, 100))
    alb = np.where(shard[..., None], glass, hole)
    alb = lerp(alb, ramp(fbm(rng, 10, 5), (40, 28, 18), (70, 48, 30)), fr)       # yanıq çərçivə
    alb = lerp(alb, alb * 0.4, soot_streaks(rng, 0.6))
    h = 0.3 + fr * 0.6 + shard * 0.1
    sm = np.where(shard, 0.85, 0.05) * (1 - fr) + fr * 0.1
    save(name, alb, h, sm, nstr=7)


def weeds():
    name = "Weeds"; rng = rng_for(name)
    # ot dəstəsi (alfa ilə): dibdən yuxarı daralan bıçaqlar
    alpha = np.zeros((N, N), F); col = np.zeros((N, N, 3), F)
    r = np.random.default_rng(5)
    for _ in range(70):
        x0 = r.uniform(0.05, 0.95); hgt = r.uniform(0.35, 0.95); w = r.uniform(0.008, 0.02); bend = r.uniform(-0.15, 0.15)
        t = np.clip((1 - YY) / hgt, 0, 1)                                  # 0 dib, 1 uc
        cx = x0 + bend * t * t
        d = np.abs(XX - cx) / (w * (1 - t) + 1e-4)
        blade = (d < 1) & ((1 - YY) < hgt)
        shade = r.uniform(0.6, 1.0)
        c = np.array([r.uniform(60, 100), r.uniform(85, 125), r.uniform(35, 55)], F) / 255 * shade
        col = np.where(blade[..., None], c * (0.6 + 0.4 * t[..., None]), col)
        alpha = np.maximum(alpha, blade.astype(F))
    save(name, col, alpha * 0.5, 0.15, nstr=2, alpha=alpha)


def blood():
    name = "Blood"; rng = rng_for(name)
    d = np.sqrt((XX - 0.5) ** 2 + (YY - 0.5) ** 2)
    blob = smooth(0.42, 0.25, d + (fbm(rng, 4, 5) - 0.5) * 0.35)
    drops = smooth(0.8, 0.84, noise(rng, 60)) * smooth(0.5, 0.3, d)
    a = np.clip(blob + drops, 0, 1)
    col = ramp(fbm(rng, 10, 4), (60, 4, 4), (110, 10, 8))
    save(name, col, a * 0.2, 0.55 * a, nstr=1, alpha=a * 0.92)


def leaves():
    """Ağac tacı üçün yarpaq dəstəsi (alfa ilə kəsilir): budaqlar + müxtəlif tonlu yarpaqlar, kənarlar şəffaf."""
    name = "Leaves"; r = np.random.default_rng(17)
    col = np.zeros((N, N, 3), F); alpha = np.zeros((N, N), F); h = np.zeros((N, N), F)
    S = N / 1024.0
    # budaqlar: aşağı mərkəzdən yuxarı/yana açılan nazik xətlər
    for _ in range(9):
        x0, y0 = 0.5 + r.uniform(-0.06, 0.06), 0.98
        ang = r.uniform(-1.9, -1.25); L = r.uniform(0.45, 0.8)
        for t in np.linspace(0, 1, int(260 * S)):
            x = x0 + np.cos(ang) * L * t + 0.05 * np.sin(t * 5 + ang); y = y0 + np.sin(ang) * L * t
            wpx = max(1, int((3.5 - 2.5 * t) * S))
            xi, yi = int(x * N), int(y * N)
            sl = (slice(max(0, yi - wpx), min(N, yi + wpx)), slice(max(0, xi - wpx), min(N, xi + wpx)))
            col[sl] = rgb((58, 44, 32)); alpha[sl] = 1.0; h[sl] = 0.4
    # yarpaqlar: uclu ellips, təsadüfi bucaq, açıq/tünd yaşıl (Abşeron yayı - bir az saralmış)
    for _ in range(int(1500)):
        cx, cy = r.uniform(0.06, 0.94), r.uniform(0.04, 0.9)
        th_ = np.arctan2(cy - 0.47, cx - 0.5)
        lim = 0.39 + 0.05 * np.sin(5 * th_ + 1.3) + 0.035 * np.sin(9 * th_ + 0.4)
        if np.hypot(cx - 0.5, (cy - 0.47) * 1.1) > lim + r.uniform(-0.02, 0.05):
            continue                                            # nizamsız dairəvi dəstə forması
        ln = r.uniform(0.022, 0.04); wd = ln * r.uniform(0.32, 0.5); a = r.uniform(0, np.pi)
        R_ = int(ln * N) + 2
        xi, yi = int(cx * N), int(cy * N)
        y0_, y1_, x0_, x1_ = max(0, yi - R_), min(N, yi + R_), max(0, xi - R_), min(N, xi + R_)
        yy, xx = np.mgrid[y0_:y1_, x0_:x1_].astype(F)
        dx = xx / N - cx; dy = yy / N - cy
        u = dx * np.cos(a) + dy * np.sin(a); v = -dx * np.sin(a) + dy * np.cos(a)
        prof = wd * np.clip(1 - (np.abs(u) / ln) ** 1.6, 0, 1) ** 0.7
        m = (np.abs(u) < ln) & (np.abs(v) < prof)
        if not m.any():
            continue
        base = np.array([r.uniform(38, 70), r.uniform(62, 102), r.uniform(22, 40)], F) / 255
        if r.random() < 0.12:
            base = base * np.array([1.25, 1.1, 0.8], F)        # saralmış yarpaq
        shade = (0.72 + 0.4 * (0.5 - v / (prof + 1e-6) * 0.5))[..., None]
        vein = np.where(np.abs(v) < 0.0016, 0.85, 1.0)[..., None]
        reg = col[y0_:y1_, x0_:x1_]
        reg[m] = (base * shade * vein)[m]
        alpha[y0_:y1_, x0_:x1_][m] = 1.0
        h[y0_:y1_, x0_:x1_][m] = 0.5 + 0.5 * (1 - np.abs(v / (prof + 1e-6)))[m]
    save(name, col, h, 0.25, nstr=3, alpha=alpha)


def grass():
    """Park çəmənliyi: quru-yaşıl qarışıq ot, torpaq ləkələri (tile olunur)."""
    name = "Grass"; rng = rng_for(name)
    big = fbm(rng, 3, 4); mid = fbm(rng, 14, 4)
    blades = noise(rng, 220, (1.0, 0.35)) * 0.6 + noise(rng, 260, (0.35, 1.0)) * 0.4
    dirt = smooth(0.62, 0.75, big * 0.6 + mid * 0.4)
    green = ramp(blades * 0.7 + mid * 0.3, (58, 78, 34), (118, 132, 62))
    dry = ramp(blades, (120, 108, 62), (168, 150, 96))
    soil = ramp(mid, (92, 76, 58), (130, 112, 86))
    col = lerp(lerp(green, dry, smooth(0.45, 0.7, big)), soil, dirt * 0.85)
    h = blades * (1 - dirt * 0.7) + mid * 0.3
    save(name, col, h, 0.12, nstr=4)


def ablaq():
    """Mavritaniya üslublu vağzal (28 May, 1880): krem daş cərgələr arasında nazik qəhvəyi-bej zolaqlar (ablaq)."""
    name = "Ablaq"; rng = rng_for(name)
    hs = []
    for i in range(5):                                  # 2.4 m tile: 5 cüt (0.36 m krem + 0.12 m zolaq)
        hs += [0.75, 0.25]
    hs = np.cumsum(np.r_[0, np.array(hs) / sum(hs)])
    wx, wy = warp(rng, 0.004, 40)
    row = np.clip(np.searchsorted(hs, wy, side="right") - 1, 0, len(hs) - 2)
    y0, y1 = hs[row], hs[row + 1]
    edge_y = np.minimum(wy - y0, y1 - wy)
    edge_x = np.full((N, N), 1.0, F); bid = np.zeros((N, N), np.int64)
    for r in range(len(hs) - 1):
        m = row == r
        n = int(rng.integers(3, 5)) if r % 2 == 0 else int(rng.integers(5, 8))
        ws = rng.uniform(0.7, 1.3, n); xs = np.cumsum(np.r_[0, ws / ws.sum()])
        xx = (wx[m] + rng.random()) % 1
        c = np.clip(np.searchsorted(xs, xx, side="right") - 1, 0, n - 1)
        edge_x[m] = np.minimum(xx - xs[c], xs[c + 1] - xx); bid[m] = r * 1000 + c
    edge = np.minimum(edge_x * 0.6, edge_y)
    block = smooth(0.003, 0.01, edge)
    r1 = cell_rand(bid, 1); surf = fbm(rng, 6, 6)
    thin = (row % 2 == 1)
    cream = ramp(surf, (205, 188, 152), (236, 224, 196)) * (0.92 + 0.12 * r1)[..., None]
    band = ramp(surf, (150, 118, 82), (182, 146, 104)) * (0.9 + 0.15 * r1)[..., None]
    base = np.where(thin[..., None], band, cream)
    mortar = ramp(noise(rng, 80), (180, 168, 142), (205, 194, 170))
    alb = lerp(mortar, base, block)
    alb = lerp(alb, alb * rgb((140, 128, 110)), streaks(rng) * 0.3)
    h = 0.4 + block * (0.35 + 0.1 * surf) + thin * 0.04
    save(name, alb, np.clip(h, 0, 1), 0.22 + 0.06 * surf, nstr=5, ao_str=1.2)


JOBS = [("Limestone", limestone), ("Plaster", plaster), ("Cobblestone", cobblestone), ("Asphalt", asphalt),
        ("Concrete", concrete), ("Sandbag", sandbag), ("MetalRust", metal_rust), ("Wood", wood),
        ("HazardStripes", hazard), ("Window", window), ("RoofTar", roof), ("Iron", lambda: metal_rust("Iron", ((22, 22, 24), (40, 39, 38)), 0.68)),
        ("PlasterRuined", plaster_ruined), ("LimestoneRuined", limestone_ruined), ("Rubble", rubble),
        ("Burnt", burnt), ("WindowBroken", window_broken), ("Weeds", weeds), ("Blood", blood),
        ("Leaves", leaves), ("Grass", grass), ("Ablaq", ablaq)]
for nm, fn in JOBS:
    if want(nm):
        fn()
