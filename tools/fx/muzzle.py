"""Karantin Azərbaycan - lülə alovu atlası (T_FxMuzzle, 4x4 xana): 3D qaz simulyasiyasından alov dilləri + kodla çəkilən halqa, şimşək, parıltı.
Sətir 0: öndən ulduz (4), 1: yandan alov dili (4, soldan sağa), 2: ov tüfəngi (2), elektrik ulduzu (2), 3: parıltı, halqa, qığılcım şüaları, közərti ləkəsi.
python3 muzzle.py <çıxış.npy>  (yalnız parlaqlıq saxlanır; rəngi şeyder verir)"""
import sys, os, numpy as np; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sims import *

def field(px, sx, sy, rng, octs=4, fall=0.55):
    """2D hamar səs-küy (orta 0, sapma 1), ox üzrə ayrı tezlik."""
    f = np.zeros((px, px)); a = 1.0
    for o in range(octs):
        q = rng.standard_normal((int(sy * 2 ** o) + 4, int(sx * 2 ** o) + 4)); z = zoom(q, (px / (q.shape[0] - 3), px / (q.shape[1] - 3)), order=3); f += a * z[:px, :px]; a *= fall
    return (f - f.mean()) / f.std()

def at(f, u, v):
    """Sahədən nümunə: u, v 0..1 (kənarda sıxılır)."""
    from scipy.ndimage import map_coordinates
    n = f.shape[0]; return map_coordinates(f, [np.clip(v, 0, 1) * (n - 1), np.clip(u, 0, 1) * (n - 1)], order=1)

def tongue(X, Y, rng, ang, L, W, ox=0.0, oy=0.0, rag=1.0):
    """Bir alov dili: (ox, oy)-dan ang bucağına; uc nazilir, içi uzununa zolaqlıdır, kənarı yeyilib."""
    x, y = X - ox, Y - oy; t = (x * np.cos(ang) + y * np.sin(ang)) / L; d = (-x * np.sin(ang) + y * np.cos(ang)) / W
    a, b, c = field(256, 3, 3, rng), field(256, 2.2, 7, rng), field(256, 5, 5, rng); q = np.clip(t, 0, 1.2)
    d = d + rag * 0.20 * q * at(a, t * 0.8, d * 0.18 + 0.5); t2 = t + rag * 0.10 * at(c, t * 0.8, d * 0.2 + 0.5) * q
    w = np.clip(t2 + 0.10, 0, 1) ** 0.42 * np.clip(1.02 - t2, 0, 1) ** 0.62 * 1.15 + 1e-3; e = np.clip(1 - np.abs(d) / w, 0, 1)
    k = np.clip(0.80 + 0.42 * at(b, t * 0.55, d / w * 0.32 + 0.5), 0.08, 1.8); return np.where(t2 > -0.1, e ** (0.75 + 0.5 * q) * k * np.clip(1.15 - q, 0, 1) ** 0.75, 0) * np.clip((t2 + 0.1) / 0.1, 0, 1)

def join(l): r = np.zeros_like(l[0]); [np.maximum(r, a, out=r) for a in l]; return r * 0.75 + np.clip(sum(l), 0, 1.6) * 0.25

def lines(px, seed, count, inner, outer, w, jag=0.0):
    """Mərkəzdən çıxan nazik şüalar / sınıq şimşəklər."""
    rng = np.random.default_rng(seed); s = 3; im = np.zeros((px * s, px * s), np.float32); from PIL import ImageDraw
    for _ in range(count):
        a = rng.uniform(0, 2 * np.pi); L = outer * rng.uniform(0.45, 1.0); p = [(inner * np.cos(a), inner * np.sin(a))]; st = 14 if jag else 2; b = a
        for i in range(1, st): b = a + rng.uniform(-jag, jag); r = inner + (L - inner) * i / (st - 1); p.append((r * np.cos(b * 0.35 + a * 0.65), r * np.sin(b * 0.35 + a * 0.65)))
        lay = Image.new('F', im.shape); dr = ImageDraw.Draw(lay)
        for i in range(len(p) - 1):
            k = 1 - i / len(p); dr.line([((q[0] * 0.5 + 0.5) * px * s, (q[1] * 0.5 + 0.5) * px * s) for q in (p[i], p[i + 1])], fill=float(0.4 + 0.6 * k), width=max(1, int(w * px * s * (0.35 + 0.65 * k))))
        im = np.maximum(im, np.asarray(lay) * rng.uniform(0.5, 1))
    a = np.asarray(Image.fromarray(im).resize((px, px), Image.LANCZOS)); return np.clip(a, 0, 1)

if __name__ == '__main__':
    px = 256; W = 4; sh = np.zeros((W * px, W * px), np.float32); g = (np.arange(px) + 0.5) / px * 2 - 1; X, Y = np.meshgrid(g, g); R = np.sqrt(X * X + Y * Y); rng = np.random.default_rng(1)
    def put(r, c, e): sh[r * px:(r + 1) * px, c * px:(c + 1) * px] = np.clip(e, 0, 1) * np.clip((1 - np.maximum(np.abs(X), np.abs(Y))) * 9, 0, 1)
    puffy = lambda e, k=0.35: np.clip(e + gaussian_filter(e, 7) * k + gaussian_filter(e, 22) * k * 0.8, 0, 1)
    for c in range(4):                                   # öndən: 3-6 dil, uzunluqları fərqli, ortada isti nüvə
        k = [5, 4, 6, 3][c]; a0 = rng.uniform(0, 6.28); l = []
        for i in range(k): l.append(tongue(X, Y, rng, a0 + (i + rng.uniform(-0.2, 0.2)) / k * 6.28, rng.uniform(0.55, 0.92), rng.uniform(0.15, 0.24)))
        for i in range(k + 3): l.append(tongue(X, Y, rng, rng.uniform(0, 6.28), rng.uniform(0.28, 0.48), rng.uniform(0.09, 0.15)) * 0.8)
        put(0, c, puffy(join(l) * 0.72 + np.exp(-(R / 0.15) ** 2) * 0.7, 0.28))
    for c in range(4):                                   # yandan: uzun dil, dibində iki qısa
        l = [tongue(X, Y, rng, rng.uniform(-0.03, 0.03), [1.72, 1.5, 1.8, 1.3][c], [0.30, 0.38, 0.24, 0.42][c], -0.90)] + [tongue(X, Y, rng, q * rng.uniform(0.18, 0.42), rng.uniform(0.6, 1.0), 0.16, -0.90) * 0.8 for q in (-1, 1)]
        put(1, c, puffy(join(l) * 0.78 + np.exp(-(((X + 0.80) / 0.16) ** 2 + (Y / 0.10) ** 2)) * 0.7, 0.28))
    for c in range(2):                                   # ov tüfəngi: dağınıq iri alov
        l = [tongue(X, Y, rng, rng.uniform(0, 6.28), rng.uniform(0.5, 0.95), rng.uniform(0.2, 0.36), rag=1.7) * rng.uniform(0.6, 1) for _ in range(13)]; q = field(px, 5, 5, rng); put(2, c, puffy(join(l) * 0.62 + np.exp(-((R + 0.05 * q) / 0.34) ** 2) * (0.55 + 0.2 * q), 0.3))
    for c in range(2):
        e = lines(px, 80 + c, 15, 0.02, 0.95, 0.011, 0.5); put(2, 2 + c, np.clip(e + gaussian_filter(e, 4) * 1.6 + gaussian_filter(e, 14) * 1.2 + np.exp(-(R / 0.16) ** 2), 0, 1.0))
    put(3, 0, np.clip(1 - R, 0, 1) ** 2.2 * (3 - 2 * np.clip(1 - R, 0, 1)) * 0.9)
    q = noise3(48, 5, 3, rng)[24]; q = cell(q, px); put(3, 1, np.exp(-((R - 0.80 - 0.008 * q) / 0.06) ** 2) * (0.8 + 0.2 * q) + np.clip(R / 0.8, 0, 1) ** 6 * (R < 0.8) * 0.28)
    e = lines(px, 90, 46, 0.06, 0.95, 0.007); put(3, 2, np.clip(e + gaussian_filter(e, 3) * 0.8 + np.exp(-(R / 0.10) ** 2), 0, 1))
    put(3, 3, np.clip(np.exp(-(R / 0.30) ** 2) * (1 + 0.25 * q) + 0.35 * np.exp(-(R / 0.55) ** 2), 0, 1))
    np.save(sys.argv[1], sh * 0.92)
