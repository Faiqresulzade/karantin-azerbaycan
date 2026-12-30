"""Karantin Azərbaycan - simulyasiyadan flipbook: partlayış (T_FxBoom) və toz/tüstü topası (T_FxPuff).
python3 sims.py boom|puff <çıxış.png> [kub ölçüsü]   (8x8 kadr, hər kadr 128 px)
Kanallar: R - işıqlanma, G - od (temperatur), A - örtmə (sRGB kodlu; import adi rəngli tekstura kimidir)."""
import sys, os, time, numpy as np; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from PIL import Image
from scipy.ndimage import zoom, gaussian_filter
from numba import njit, prange
from fluid import Fluid, noise3

@njit(fastmath=True)
def shade(d, k, lx, lz):
    """İşıq yuxarıdan (bir az soldan və qabaqdan): hər voksela çatan işıq."""
    n = d.shape[0]; s = np.ones_like(d)
    for j in range(n - 2, -1, -1):
        for i in range(n):
            for q in range(n):
                x = i + lx; z = q + lz
                if x < 0: x = 0.0
                if z < 0: z = 0.0
                if x > n - 1.01: x = n - 1.01
                if z > n - 1.01: z = n - 1.01
                a = int(x); b = int(z); u = x - a; v = z - b
                t = (s[a, j + 1, b] * (1 - u) + s[a + 1, j + 1, b] * u) * (1 - v) + (s[a, j + 1, b + 1] * (1 - u) + s[a + 1, j + 1, b + 1] * u) * v
                s[i, j, q] = t * np.exp(-k * d[i, j + 1, q])
    return s

@njit(parallel=True, fastmath=True)
def march(d, t, s, amb, kd, ke, hot):
    n = d.shape[0]; L = np.zeros((n, n), np.float32); E = np.zeros((n, n), np.float32); A = np.zeros((n, n), np.float32)
    for i in prange(n):
        for j in range(n):
            tr = 1.0; l = 0.0; e = 0.0
            for k in range(n - 1, -1, -1):
                q = d[i, j, k]; h = t[i, j, k]
                if q < 0.002 and h < 0.02: continue
                a = 1 - np.exp(-kd * q); hh = max(0.0, h - hot)
                e += tr * ke * hh * hh * hh * (0.35 + q); l += tr * a * (0.22 + 0.78 * s[i, j, k]) * amb[i, j, k]; tr *= 1 - a
                if tr < 0.004: break
            L[i, j] = l; E[i, j] = e; A[i, j] = 1 - tr
    return L, E, A

def srgb(x): x = np.clip(x, 0, 1); return np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(np.maximum(x, 1e-9), 1 / 2.4) - 0.055)
def cell(im, px): return np.asarray(Image.fromarray(im.astype(np.float32), 'F').resize((px, px), Image.LANCZOS))
def view(a): return a.T[::-1]                       # (x, y) -> sətir yuxarıdan aşağı

def edge(px, w=7):
    g = np.linspace(-1, 1, px); r = np.maximum(np.abs(g[:, None]), np.abs(g[None, :])); return np.clip((1 - r) * px / 2 / w, 0, 1)

def curl(n, o0, octs, rng, fall=0.6):
    """Sıxılmaz təsadüfi sürət sahəsi."""
    a, b, c = (noise3(n, o0, octs, rng, fall) for _ in range(3)); d = lambda f, k: np.gradient(f, axis=k)
    u, v, w = d(c, 1) - d(b, 2), d(a, 2) - d(c, 0), d(b, 0) - d(a, 1); m = np.sqrt((u * u + v * v + w * w).mean()); return [(q / m).astype(np.float32) for q in (u, v, w)]

def boom(n, seed=4):
    rng = np.random.default_rng(seed); f = Fluid(n); g = np.arange(n) - n / 2; x, y, z = np.meshgrid(g, g + n * 0.13, g, indexing='ij'); r = np.sqrt(x * x + y * y + z * z) / n
    m = noise3(n, 4, 4, rng); blob = np.clip((0.110 + 0.022 * m - r) / 0.02, 0, 1).astype(np.float32); f.d[:] = blob * np.clip(1 + 0.35 * noise3(n, 9, 3, rng), 0.2, 2); f.t[:] = blob * np.clip(1.15 + 0.25 * noise3(n, 7, 3, rng), 0.5, 1.6)
    q = np.sqrt(x * x * 1.0 + (y - n * 0.13) ** 2 + z * z) / n; rim = (1 - 0.25 * np.clip((q - 0.37 - 0.03 * m) / 0.11, 0, 1)).astype(np.float32)          # kubun divarına çatmasın
    c0, c1 = curl(n, 5, 4, rng), curl(n, 7, 3, rng)
    for q, c in zip('uvw', c0): getattr(f, q)[:] = c * blob * n * 0.012
    for _ in range(26):                                  # ayrı-ayrı dillər: hər istiqamətdə fərqli sürət
        a = rng.standard_normal(3); a[1] = abs(a[1]) * 0.9 - 0.15; a /= np.linalg.norm(a); c = np.clip((x * a[0] + y * a[1] + z * a[2]) / (n * np.maximum(r, 1e-3)) - 0.80, 0, 1) / 0.20
        for q, b in zip('uvw', a): getattr(f, q)[:] += (c * blob * b * n * rng.uniform(0.015, 0.075)).astype(np.float32)
    amb = (0.92 + 0.13 * noise3(n, 10, 3, rng)).astype(np.float32)
    for fr in range(64):
        yield f, amb, fr
        sub = 4 if fr < 12 else 2; p = fr / 64
        for q in range(sub):
            div = None; k = 0.030 * n * np.exp(-fr / 14) * np.clip(f.d * 2, 0, 1) / sub
            for w, c in zip('uvw', c1): getattr(f, w)[:] += (c * k * (0.6 if fr < 12 else 0.42)).astype(np.float32)
            if fr < 18: h = np.clip(f.t, 0, 1.2); div = (h * 0.21 * (1 - fr / 18) ** 2 * np.clip(1 + 0.8 * m, 0.1, 3)).astype(np.float32)
            f.step((1.7 if fr < 12 else 1.5) / sub, buoy=0.085 * n / 128, eps=0.7 if fr < 24 else 0.4, drag=0.035, div=div, cool=0.027 if fr < 12 else 0.040, thin=0.0 if fr < 20 else 0.035 + 0.09 * max(0, p - 0.45)); f.d *= rim; f.t *= rim

def puff(n, seed=9):
    """Toz/tüstü topası: dillərlə dağılır, burulur, sonra parça-parça əriyir."""
    rng = np.random.default_rng(seed); f = Fluid(n); g = np.arange(n) - n / 2; x, y, z = np.meshgrid(g, g + n * 0.03, g, indexing='ij'); r = np.sqrt(x * x + y * y + z * z) / n
    m = noise3(n, 4, 4, rng); blob = np.clip((0.12 + 0.035 * m - r) / 0.03, 0, 1).astype(np.float32); f.d[:] = blob * np.clip(1 + 0.6 * noise3(n, 7, 4, rng), 0.05, 2.6); f.t[:] = blob
    rim = (1 - 0.25 * np.clip((r - 0.36 - 0.03 * m) / 0.11, 0, 1)).astype(np.float32); c0, c1, c2 = curl(n, 4, 4, rng), curl(n, 6, 4, rng), curl(n, 4, 3, rng)
    for q, c in zip('uvw', c0): getattr(f, q)[:] = c * blob * n * 0.020
    for _ in range(34):
        a = rng.standard_normal(3); a /= np.linalg.norm(a); c = np.clip((x * a[0] + y * a[1] + z * a[2]) / (n * np.maximum(r, 1e-3)) - 0.80, 0, 1) / 0.20
        for q, b in zip('uvw', a): getattr(f, q)[:] += (c * blob * b * n * rng.uniform(0.02, 0.085)).astype(np.float32)
    amb = (0.95 + 0.10 * noise3(n, 10, 3, rng)).astype(np.float32)
    for fr in range(64):
        yield f, amb, fr
        sub = 4 if fr < 12 else 2; p = fr / 64
        for q in range(sub):
            k = 0.022 * n * (0.35 + 0.65 * np.exp(-fr / 16)) * np.clip(f.d * 2, 0, 1) / sub
            for w, a, b in zip('uvw', c1, c2): getattr(f, w)[:] += ((a * (1 - p) + b * p) * k * 0.6).astype(np.float32)
            div = (np.clip(f.t, 0, 1.2) * 0.20 * (1 - fr / 16) ** 2 * np.clip(1 + 0.8 * m, 0.1, 3)).astype(np.float32) if fr < 16 else None
            f.step((1.7 if fr < 12 else 1.5) / sub, buoy=0.012 * n / 128, eps=0.7 if fr < 24 else 0.45, drag=0.04, div=div, cool=0.03, thin=0.012 + 0.05 * p); f.d *= rim

if __name__ == '__main__':
    kind, path = sys.argv[1], sys.argv[2]; n = int(sys.argv[3]) if len(sys.argv) > 3 else 128; seed = int(sys.argv[4]) if len(sys.argv) > 4 else 4; px = 128; W = 8
    kd, ke, hot, ks = (0.26, 0.26, 0.08, 0.13) if kind == 'boom' else (0.075, 0.0, 9.0, 0.10); q = 128 / n
    sheet = np.zeros((W * px, W * px, 3), np.float32); t0 = time.time(); ed = edge(px)
    for f, amb, fr in (boom if kind == 'boom' else puff)(n, seed):
        L, E, A = march(f.d, f.t, shade(f.d, ks * q, -0.45, 0.55), amb, kd * q, ke * q, hot); L, E, A = (np.maximum(0, cell(view(v), px)) for v in (L, E, A))
        l = L / np.maximum(A, 1e-3); w = gaussian_filter(A, 5) + 1e-4; l = np.where(A > 0.02, l, gaussian_filter(L, 5) / w)       # örtməsiz yerdə rəng sızmasın
        a, b = divmod(fr, W); sheet[a * px:(a + 1) * px, b * px:(b + 1) * px] = np.stack([l, E * ed, A * ed], -1)
        if fr % 8 == 0: print(fr, f'{time.time() - t0:.0f}s', 'A', round(float(A.max()), 2), 'E', round(float(E.max()), 2), 'tmax', round(float(f.t.max()), 2), flush=True)
    np.save(path + '.npy', sheet)
