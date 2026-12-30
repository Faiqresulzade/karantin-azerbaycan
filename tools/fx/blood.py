"""Karantin Azərbaycan - qan sıçrantısı atlası (T_FxBlood, 8x8 xana, hər sətir bir variant, 8 kadr): 0-3 mərkəzdən ətrafa, 4-7 soldan sağa.
Damcılar və liflər ballistik uçur, sahə kimi birləşir, işıqlanma hündürlükdən gəlir. python3 blood.py <çıxış.npy>  (kanallar: işıq, 0, örtmə)"""
import sys, os, numpy as np; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sims import *
from muzzle import field

@njit(parallel=True, fastmath=True)
def splat(px, ax, ay, bx, by, r, wgt):
    F = np.zeros((px, px), np.float32)
    for i in prange(px):
        y = (i + 0.5) / px * 2 - 1
        for j in range(px):
            x = (j + 0.5) / px * 2 - 1; f = 0.0
            for q in range(ax.shape[0]):
                dx = bx[q] - ax[q]; dy = by[q] - ay[q]; l = dx * dx + dy * dy + 1e-9; t = ((x - ax[q]) * dx + (y - ay[q]) * dy) / l
                t = 0.0 if t < 0 else 1.0 if t > 1 else t
                ex = x - ax[q] - dx * t; ey = y - ay[q] - dy * t; rr = r[q] * (0.45 + 0.55 * t); d = (ex * ex + ey * ey) / (rr * rr)
                if d < 6: f += wgt[q] * np.exp(-d)
            F[i, j] = f
    return F

def step(a, b, x): x = np.clip((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x)

def row(seed, side, px=384):
    rng = np.random.default_rng(seed); P = []; ligs = 15 if side else 19
    for _ in range(ligs):                                # lif: bir istiqamətdə ardıcıl damcılar (qabaqdakı sürətli və xırda)
        a = rng.normal(0, 0.27) if side else rng.uniform(0, 2 * np.pi); z = 1.0 if side else np.sqrt(rng.uniform(0.15, 1)); v = rng.uniform(0.8, 2.6) * z; m = rng.integers(3, 8); r0 = rng.uniform(0.030, 0.062)
        for i in range(m): q = 1 - i / m * rng.uniform(0.5, 0.9); P.append((a + rng.normal(0, 0.045), v * q, r0 * (0.55 + 0.6 * i / m), 1.0))
    for _ in range(90 if side else 80):                  # xırda damcılar
        a = rng.normal(0, 0.42) if side else rng.uniform(0, 2 * np.pi); P.append((a, rng.uniform(0.5, 3.4) * (1 if side else np.sqrt(rng.uniform(0.1, 1))), rng.uniform(0.007, 0.018), 1.0))
    P = np.array(P); ox = -0.80 if side else 0.0; hz = field(px, 4, 4, rng, 5); hole = field(px, 6, 6, rng, 4); g = (np.arange(px) + 0.5) / px * 2 - 1; X, Y = np.meshgrid(g, g); out = []
    for fr in range(8):
        t = 0.05 + (fr / 7) ** 0.85 * 0.95; k = 1.7; s = lambda q: (1 - np.exp(-k * np.maximum(q, 0))) / k; c, n = np.cos(P[:, 0]), np.sin(P[:, 0]); G = 0.24
        far, near = P[:, 1] * s(t), P[:, 1] * s(t - 0.055 - 0.05 * (1 - t)); r = P[:, 2] * (1.15 - 0.62 * t) * (0.7 + 0.5 * min(1, t * 4))
        F = splat(px, (ox + c * near * 0.95).astype(np.float32), (n * near * 0.95 + G * t * t).astype(np.float32), (ox + c * far * 0.95).astype(np.float32), (n * far * 0.95 + G * t * t).astype(np.float32), r.astype(np.float32), P[:, 3].astype(np.float32))
        cx = ox + (0.10 + 0.55 * s(t)) if side else 0.0; rad = 0.16 + 0.52 * s(t) * (1.0 if side else 1.25); B = np.exp(-(((X - cx) / rad) ** 2 + ((Y - G * t * t * 0.4) / (rad * (0.55 if side else 1))) ** 2) * 1.6)      # ortadakı pərdə: deşik-deşik dağılır
        F = F + 1.15 * B * np.clip(1.25 - 1.55 * t + 0.42 * hole, 0, 1.6); a = step(0.34, 0.62, F); h = np.sqrt(np.clip(F - 0.3, 0, 1.7)); h = gaussian_filter(h, px / 384 * 2.0)
        gy, gx = np.gradient(h * px / 26); nz = 1 / np.sqrt(1 + gx * gx + gy * gy); nx, ny = -gx * nz, -gy * nz; dif = np.clip(nx * -0.45 + ny * -0.62 + nz * 0.64, 0, 1); sp = np.clip(nx * -0.36 + ny * -0.55 + nz * 0.75, 0, 1) ** 26
        l = 0.22 + 0.62 * dif + 0.75 * sp - 0.10 * np.clip(F - 1, 0, 1.5); mist = np.clip(np.exp(-(((X - cx) / (rad * 1.5)) ** 2 + (Y / (rad * (0.85 if side else 1.45))) ** 2) * 1.7) * (0.55 + 0.34 * hz), 0, 1) * 0.62 * (1 - t) ** 0.7
        A = a + (1 - a) * mist; L = (l * a + 0.55 * (1 - a) * mist) / np.maximum(A, 1e-3); L = np.where(A > 0.03, L, 0.5); out.append((L, A))
    return out

if __name__ == '__main__':
    px = 128; sh = np.zeros((8 * px, 8 * px, 3), np.float32); ed = edge(px, 6)
    for r in range(8):
        for c, (L, A) in enumerate(row(100 + r, r >= 4)): A = cell(A, px); L = cell(L, px); sh[r * px:(r + 1) * px, c * px:(c + 1) * px] = np.stack([np.clip(L, 0, 1.0), 0 * L, np.clip(A, 0, 1) * ed], -1)
        print('qan', r, flush=True)
    np.save(sys.argv[1], sh)
