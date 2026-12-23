"""Alov flipbook-u (8x8, 1024): kodla, fayl/lisenziya yoxdur. python3 flame.py T_Flame.png"""
import sys, numpy as np
from PIL import Image
rng = np.random.default_rng(4); G = rng.random((64, 64, 64), np.float32)


def noise(x, y, z):
    xi, yi, zi = np.floor(x).astype(int), np.floor(y).astype(int), np.floor(z).astype(int); u, v, w = x - xi, y - yi, z - zi; u, v, w = (q * q * (3 - 2 * q) for q in (u, v, w))
    g = lambda a, b, c: G[(xi + a) & 63, (yi + b) & 63, (zi + c) & 63]; l = lambda a, b, t: a + (b - a) * t
    return l(l(l(g(0, 0, 0), g(1, 0, 0), u), l(g(0, 1, 0), g(1, 1, 0), u), v), l(l(g(0, 0, 1), g(1, 0, 1), u), l(g(0, 1, 1), g(1, 1, 1), u), v), w)


def fbm(x, y, z): return noise(x, y, z) * .5 + noise(x * 2.1, y * 2.1, z * 1.7 + 9) * .27 + noise(x * 4.3, y * 4.3, z * 2.6 + 21) * .15 + noise(x * 8.5, y * 8.5, z * 3.9 + 5) * .08


def frame(t, S=128):
    v, u = np.mgrid[0:S, 0:S].astype(np.float32); u = (u + .5) / S * 2 - 1; v = 1 - (v + .5) / S
    rise = v * 3.0 - t * 5.0
    x = u + (fbm(u * 1.4 + 3, rise * .8, t * 1.3 + 0 * u) - .5) * 1.5 * v ** .8
    w = .62 * np.clip(1 - v, 0, 1) ** .55 * (.55 + .45 * np.clip(v / .16, 0, 1))
    n = fbm(x * 3.2 + 7, rise * 1.5, t * 1.6 + 0 * u); d = 1 - (np.abs(x) / np.maximum(w, .02)) ** 1.6 - v * .98 + (n - .5) * (1.0 + 2.2 * v)
    d = np.clip(d * 1.35, 0, 1); q = np.clip((v - .02 - .16 * (u / .5) ** 2 - (n - .5) * .08) / .16, 0, 1); d *= q * q * (3 - 2 * q); d *= np.clip((1 - np.abs(u)) / .12, 0, 1) * np.clip((1 - v) / .1, 0, 1); return d


def main(out):
    S, N = 128, 64; A = np.zeros((1024, 1024, 4), np.float32)
    for i in range(N):
        k = i / N; d = frame(k) * (1 - k) + frame(k + 1) * k if False else frame(k * 1.0) * min(1, (1 - k) * 4) + frame(k - 1.0) * max(0, 1 - (1 - k) * 4)
        r = np.clip(d * 2.6, 0, 1); g = np.clip(d * 1.45 - .3, 0, 1) ** 1.3; b = np.clip(d * 1.3 - .85, 0, 1) ** 1.6; y, x = i // 8 * S, i % 8 * S
        A[y:y + S, x:x + S] = np.stack([r, g * .82, b * .7, np.clip(d * 1.6, 0, 1)], -1)
    Image.fromarray((A * 255).astype(np.uint8), 'RGBA').save(out)


def smoke(out, S=256):
    """4 tüstü topası (2x2): alfa = sıxlıq, rəng = yumşaq işıq-kölgə"""
    A = np.zeros((S * 2, S * 2, 4), np.float32); v, u = np.mgrid[0:S, 0:S].astype(np.float32); u = (u + .5) / S * 2 - 1; v = (v + .5) / S * 2 - 1
    for i in range(4):
        n = fbm(u * 2.2 + 11 * i, v * 2.2 + 5, 0 * u + i * 3.7); r = np.sqrt(u * u + v * v) + (n - .5) * .75; a = np.clip(1.05 - r * 1.25, 0, 1); a = a * a * (3 - 2 * a) * (.55 + .7 * n) * np.clip((1 - np.maximum(abs(u), abs(v))) / .12, 0, 1)
        c = np.clip(.55 + (fbm(u * 2.2 + 11 * i, v * 2.2 + 5.25, 0 * u + i * 3.7) - n) * 2.2 + (n - .5) * .9, .15, 1); y, x = i // 2 * S, i % 2 * S; A[y:y + S, x:x + S] = np.stack([c, c, c, np.clip(a, 0, 1)], -1)
    Image.fromarray((A * 255).astype(np.uint8), 'RGBA').save(out)


def ember(out, S=512):
    """Yanan çat: közərən yarıqlar arasında qaralmış qabıq (dikişsiz, torus koordinatı)"""
    v, u = np.mgrid[0:S, 0:S].astype(np.float32) / S * 2 * np.pi; k = 1.1; a, b, c, e = np.cos(u) * k, np.sin(u) * k, np.cos(v) * k, np.sin(v) * k
    f = lambda q, o: fbm((a + c * .7) * q + o, (b + e * .7) * q + o * 2, (c - b * .6) * q + o * 3)
    n = f(2.4, 7) + .35 * f(6, 13); n = (n - n.min()) / (n.max() - n.min()); h = np.clip(1 - np.abs(n - .5) * 5.2, 0, 1) ** 1.5 + np.clip(n - .72, 0, 1) * 1.6; h = np.clip(h + .05, 0, 1)
    A = np.stack([np.clip(h * 1.5, 0, 1), np.clip(h * .85 - .12, 0, 1) ** 1.4, np.clip(h - .72, 0, 1) ** 1.5], -1); Image.fromarray((A * 255).astype(np.uint8)).save(out)


main(sys.argv[1])
if len(sys.argv) > 3: ember(sys.argv[3])
if len(sys.argv) > 2: smoke(sys.argv[2])
