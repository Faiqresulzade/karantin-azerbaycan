"""Karantin Azərbaycan - xırda parçalar atlası (T_FxBits, 8x8 xana, hər sətir bir növ): 0 daş, 1 taxta qıymığı, 2 ət, 3 şüşə, 4 parça/kağız/kül, 5 damcı, 6 kərpic/torpaq kəsəyi, 7 metal qəlpə.
python3 bits.py <çıxış.npy>  (kanallar: işıq, 0, örtmə)"""
import sys, os, numpy as np; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sims import *
from muzzle import field
from blood import splat, step
from PIL import ImageDraw
S = 256

def poly(rng, n, jag, ax=1.0, ay=1.0, rad=0.78):
    a = np.sort(rng.uniform(0, 2 * np.pi, n) * 0.35 + np.arange(n) / n * 2 * np.pi * 1.0); r = rad * rng.uniform(1 - jag, 1, n); return np.stack([np.cos(a) * r * ax, np.sin(a) * r * ay], 1)
def rot(p, t): c, s = np.cos(t), np.sin(t); return p @ np.array([[c, s], [-s, c]])
def facets(p, c, rng, lo, hi, edge=0.0):
    im = Image.new('F', (S, S)); al = Image.new('F', (S, S)); d, q = ImageDraw.Draw(im), ImageDraw.Draw(al); T = lambda v: ((v[0] * 0.5 + 0.5) * S, (v[1] * 0.5 + 0.5) * S); L = np.array([-0.55, -0.83])
    for i in range(len(p)):
        a, b = p[i], p[(i + 1) % len(p)]; m = (a + b) / 2 - c; m /= np.linalg.norm(m) + 1e-6; d.polygon([T(a), T(b), T(c)], fill=float(np.clip(lo + (hi - lo) * (0.5 + 0.5 * m @ L) + rng.uniform(-0.07, 0.07), 0, 1)))
        if edge: d.line([T(a), T(b)], fill=float(edge), width=5)
    q.polygon([T(v) for v in p], fill=1.0); return np.asarray(im), np.asarray(al)

def make(r, c):
    rng = np.random.default_rng(1000 + r * 8 + c); n1 = field(S, 5, 5, rng); n2 = field(S, 14, 14, rng); g = (np.arange(S) + 0.5) / S * 2 - 1; X, Y = np.meshgrid(g, g)
    if r in (0, 6):
        p = rot(poly(rng, rng.integers(6, 9), 0.42 if r == 0 else 0.25, 1, rng.uniform(0.6, 0.95)), rng.uniform(0, 6)); l, a = facets(p, rng.uniform(-0.22, 0.22, 2), rng, 0.24, 0.95); return l * (1 + 0.10 * n2 + 0.08 * n1), a
    if r == 1:
        L = 0.92; w = rng.uniform(0.13, 0.30); k = 7; xs = np.linspace(-L, L, k); top = [(x, -w * (1 - abs(x / L) ** 3) * rng.uniform(0.35, 1.1)) for x in xs]; bot = [(x, w * (1 - abs(x / L) ** 3) * rng.uniform(0.35, 1.1)) for x in xs[::-1]]
        p = rot(np.array(top + bot[1:-1]), rng.uniform(-0.25, 0.25)); l, a = facets(p, np.array([0.0, 0.0]), rng, 0.45, 0.85); s = field(S, 1.2, 26, rng); return np.clip(0.62 + 0.20 * s + 0.12 * n2 + (l - 0.6) * 0.35, 0.08, 1), a
    if r in (2, 5):
        m = 9 if r == 2 else 3; ax, ay = rng.uniform(-0.34, 0.34, m) * (1 if r == 2 else 0.3), rng.uniform(-0.30, 0.30, m) * (1 if r == 2 else 0.3); bx, by = (ax + rng.uniform(-0.2, 0.2, m), ay + rng.uniform(-0.2, 0.2, m)) if r == 2 else (ax, ay)
        R = rng.uniform(0.15, 0.30, m) if r == 2 else rng.uniform(0.30, 0.46, m) / 0.45; F = splat(S, *(q.astype(np.float32) for q in (ax, ay, bx, by, R)), np.ones(m, np.float32)); F = F * (1 + (0.16 * n1 if r == 2 else 0.04 * n1)); a = step(0.30, 0.42, F)
        h = gaussian_filter(np.sqrt(np.clip(F - 0.25, 0, 2)) + (0.05 * n2 if r == 2 else 0), 3); gy, gx = np.gradient(h * S / 5); nz = 1 / np.sqrt(1 + gx * gx + gy * gy); nx, ny = -gx * nz, -gy * nz
        return 0.24 + 0.62 * np.clip(nx * -0.45 + ny * -0.62 + nz * 0.64, 0, 1) + 0.9 * np.clip(nx * -0.36 + ny * -0.55 + nz * 0.75, 0, 1) ** 24 + (0.05 * n1 if r == 2 else 0), a
    if r == 7: p = rot(poly(rng, rng.integers(4, 7), 0.5, 1, rng.uniform(0.3, 0.6), 0.88), rng.uniform(0, 6)); l, a = facets(p, rng.uniform(-0.3, 0.3, 2), rng, 0.12, 1.0, 0.8); return l * (1 + 0.14 * n2), a
    if r == 3:
        p = rot(poly(rng, rng.integers(3, 6), 0.45, 1, rng.uniform(0.35, 0.8), 0.9), rng.uniform(0, 6)); l, a = facets(p, rng.uniform(-0.3, 0.3, 2), rng, 0.30, 0.62, 1.0); return l, a * (0.42 + 0.58 * np.clip(l * 1.2, 0, 1) ** 2)
    q = np.sqrt((X / rng.uniform(0.62, 0.8)) ** 2 + (Y / rng.uniform(0.35, 0.72)) ** 2) + 0.16 * n1 + 0.05 * n2; return np.clip(0.66 + 0.16 * n1 + 0.07 * n2, 0.1, 1), step(1.0, 0.93, q)

if __name__ == '__main__':
    px = 64; sh = np.zeros((8 * px, 8 * px, 3), np.float32); ed = edge(px, 3)
    for r in range(8):
        for c in range(8):
            l, a = make(r, c); w = gaussian_filter(a.astype(np.float64), 9) + 1e-3; l = np.where(a > 0.02, l, gaussian_filter((l * a).astype(np.float64), 9) / w); sh[r * px:(r + 1) * px, c * px:(c + 1) * px] = np.stack([np.clip(cell(l, px), 0, 1), np.zeros((px, px)), np.clip(cell(a, px), 0, 1) * ed], -1)
    np.save(sys.argv[1], sh)
