#!/usr/bin/env python3
"""Yerdəki qan ləkələri: 2x2 atlas (gölməçə, sıçrantı, sürütmə izi, damcılar) -> T_Blood_Albedo.png (RGBA, GameSetup-dakı DecalProjector-lar).
Əvvəlki tekstura kənarı bulanıq tək ləkə idi, yerdə düz qırmızı oval kimi görünürdü (Faig, 2026-12-30).
İstifadə: blood_decal.py <private Assets>/Art/Textures/T_Blood_Albedo.png"""
import sys
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, zoom

N = 1024; rng = np.random.default_rng(28)
Y, X = np.mgrid[0:N, 0:N] / N * 2 - 1


def noise(f, o=4, seed=0):
    r = np.random.default_rng(seed); a = np.zeros((N, N)); w = 1.0
    for _ in range(o):
        g = r.random((f + 3, f + 3)); a += w * zoom(g, N / (f + 1) * 1.02, order=3)[:N, :N]; f *= 2; w *= .5
    return (a - a.min()) / (a.max() - a.min())


def step(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def drop(F, x, y, r, ang=0.0, k=1.0):
    """Bir damcı (k > 1: uzanmış) sahəyə hündürlük kimi əlavə olunur."""
    R = r * k * 2.2; s = (np.abs(X - x) < R) & (np.abs(Y - y) < R)
    if not s.any(): return
    c, q = np.cos(ang), np.sin(ang); u = (X[s] - x) * c + (Y[s] - y) * q; v = -(X[s] - x) * q + (Y[s] - y) * c
    F[s] = np.maximum(F[s], 1 - np.sqrt((u / (r * k)) ** 2 + (v / (r * (1 - .35 * np.clip(u / (r * k), -1, 1)))) ** 2))


def splat(kind, seed):
    r = np.random.default_rng(seed); wx, wy = noise(5, 5, seed + 1) - .5, noise(5, 5, seed + 2) - .5
    P = np.full((N, N), -1.0); D = np.full((N, N), -1.0)
    if kind == "pool":
        for i in range(9): a = r.uniform(0, 6.3); d = r.uniform(0, .3); q = r.uniform(.16, .34); P = np.maximum(P, 1 - np.hypot(X + wx * .35 - np.cos(a) * d, Y + wy * .35 - np.sin(a) * d) / q)
        for i in range(3):                                                    # yerin mailinə axan dillər
            a = r.uniform(-.6, .6) + 1.2; L = r.uniform(.3, .55); t = np.clip((X * np.cos(a) + Y * np.sin(a)) / L, 0, 1); P = np.maximum(P, 1 - np.hypot(X + wx * .25 - np.cos(a) * L * t, Y + wy * .25 - np.sin(a) * L * t) / (.12 - .05 * t))
        n, far = 70, .8
    elif kind == "splash":
        for i in range(6): a = r.uniform(0, 6.3); d = r.uniform(0, .13); q = r.uniform(.08, .17); P = np.maximum(P, 1 - np.hypot(X + wx * .3 - np.cos(a) * d, Y + wy * .3 - np.sin(a) * d) / q)
        for i in range(15):                                                   # sıçrayan dillər: ucu yumru, yanında qopmuş damcı
            a = r.uniform(0, 6.3); L = r.uniform(.12, .42); q = r.uniform(.02, .042); t = np.clip((X * np.cos(a) + Y * np.sin(a)) / L, 0, 1); P = np.maximum(P, 1 - np.hypot(X - np.cos(a) * L * t + wx * .16, Y - np.sin(a) * L * t + wy * .16) / (q * (1.5 - 1.75 * t + .95 * t * t)))
            for k in range(3): d = L + .05 + .1 * k * r.uniform(.6, 1.4); drop(P, np.cos(a) * d - .08 * wx[int(N * .5), int(N * .5)], np.sin(a) * d, q * (.62 - .16 * k), a, 1.9)
        n, far = 190, .93
    elif kind == "drag":
        for i in range(5): d = r.uniform(-.1, .1); P = np.maximum(P, 1 - np.hypot(X + .55 + wx * .2 - d * .6, Y + wy * .2 - d) / r.uniform(.13, .22))
        str_ = noise(3, 2, seed + 5)[:, :1].repeat(N, 1); lines = zoom(np.random.default_rng(seed + 6).random((90, 6)), (N / 90, N / 6), order=1)[:N, :N]      # bədən sürünəndə qalan paralel cizgilər
        yy = Y + .07 * np.sin(X * 3.1) + wy * .06; band = 1 - np.abs(yy) / (.21 + .03 * str_); fade = 1 - step(-.35, 1.0, X); D = np.where(X > -.6, np.minimum(band * 3, 1) * step(-.6, -.42, X) * step(.92 - 1.25 * fade, 1.2 - .95 * fade, lines), -1) - .001; n, far = 45, .9
    else:
        for i in range(16): a = r.uniform(0, 6.3); d = r.uniform(0, .75); drop(P, np.cos(a) * d, np.sin(a) * d, r.uniform(.025, .075), a, r.uniform(1, 1.35))
        n, far = 150, .92
    for i in range(n):
        a = r.uniform(0, 6.3); d = far * r.beta(2.2, 1.7); q = .004 + .022 * r.random() ** 4 * (1.2 - d); drop(P, np.cos(a) * d, np.sin(a) * d, q, a, 1 + 1.8 * r.random() * d)
    fine = noise(60, 3, seed + 9); e = .012
    A = step(0, e * 2.2, P + (fine - .5) * .035); thin = np.clip(D, 0, 1)
    A = np.maximum(A, thin * (.35 + .55 * fine)); A *= step(1.0, .93, np.hypot(X, Y) if kind != "drag" else np.maximum(np.abs(X), np.abs(Y)))
    depth = np.clip(P * 2.4, 0, 1); rim = np.exp(-((P - .035) / .035) ** 2) * (P > 0)                      # quruyan kənar daha tünddür
    big = noise(9, 4, seed + 12); dens = np.clip(.35 + .6 * depth + .35 * rim + .25 * (big - .5) - .5 * (thin > 0) * (P < 0), 0, 1)
    lo, hi = np.array([118, 16, 11.]), np.array([44, 5, 5.]); C = lo + (hi - lo) * dens[..., None]; C *= (.9 + .2 * fine)[..., None]
    a8 = A * (.72 + .26 * np.clip(dens, 0, 1))
    return np.dstack([np.clip(C, 0, 255), np.clip(a8, 0, 1) * 255]).astype(np.uint8)


out = np.zeros((2 * N, 2 * N, 4), np.uint8)
for i, k in enumerate(("pool", "splash", "drag", "drops")): out[(i // 2) * N:(i // 2 + 1) * N, (i % 2) * N:(i % 2 + 1) * N] = splat(k, 41 + 7 * i)
m = out[..., 3] == 0; bg = np.array([70, 8, 7], np.uint8); out[..., :3][m] = bg                                    # şəffaf yerin rəngi mip-lərdə ağarmasın
Image.fromarray(out).save(sys.argv[1], optimize=True); print(sys.argv[1], out.shape)
