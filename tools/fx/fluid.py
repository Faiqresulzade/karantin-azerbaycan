"""Karantin Azərbaycan - kiçik 3D tüstü/od simulyasiyası (numba): partlayış və toz topasının flipbook kadrları üçün.
Sürət sahəsi FFT ilə sıxılmaz edilir, sıxlıq və temperatur MacCormack ilə daşınır, burulğan gücləndirilir. Kənar fayl və lisenziya yoxdur."""
import numpy as np, scipy.fft as sf
from numba import njit, prange

@njit(fastmath=True, inline='always')
def tri(f, x, y, z, n):
    if x < 0: x = 0.0
    if y < 0: y = 0.0
    if z < 0: z = 0.0
    m = n - 1.001
    if x > m: x = m
    if y > m: y = m
    if z > m: z = m
    i = int(x); j = int(y); k = int(z); u = x - i; v = y - j; w = z - k
    a = f[i, j, k] * (1 - w) + f[i, j, k + 1] * w; b = f[i, j + 1, k] * (1 - w) + f[i, j + 1, k + 1] * w
    c = f[i + 1, j, k] * (1 - w) + f[i + 1, j, k + 1] * w; d = f[i + 1, j + 1, k] * (1 - w) + f[i + 1, j + 1, k + 1] * w
    return (a * (1 - v) + b * v) * (1 - u) + (c * (1 - v) + d * v) * u

@njit(parallel=True, fastmath=True)
def advect(f, u, v, w, dt, out, clampf):
    n = f.shape[0]
    for i in prange(n):
        for j in range(n):
            for k in range(n):
                out[i, j, k] = tri(f, i - dt * u[i, j, k], j - dt * v[i, j, k], k - dt * w[i, j, k], n)

@njit(parallel=True, fastmath=True)
def maccormack(f, f1, f0, u, v, w, dt, out):
    n = f.shape[0]
    for i in prange(n):
        for j in range(n):
            for k in range(n):
                x = i - dt * u[i, j, k]; y = j - dt * v[i, j, k]; z = k - dt * w[i, j, k]
                r = f1[i, j, k] + 0.5 * (f[i, j, k] - f0[i, j, k])
                a = min(max(int(x), 0), n - 2); b = min(max(int(y), 0), n - 2); c = min(max(int(z), 0), n - 2)
                lo = 1e9; hi = -1e9
                for p in range(2):
                    for q in range(2):
                        for s in range(2):
                            t = f[a + p, b + q, c + s]
                            if t < lo: lo = t
                            if t > hi: hi = t
                out[i, j, k] = min(max(r, lo), hi)

@njit(parallel=True, fastmath=True)
def vort(u, v, w, eps, fu, fv, fw):
    n = u.shape[0]; ox = np.zeros_like(u); oy = np.zeros_like(u); oz = np.zeros_like(u); m = np.zeros_like(u)
    for i in prange(1, n - 1):
        for j in range(1, n - 1):
            for k in range(1, n - 1):
                a = (w[i, j + 1, k] - w[i, j - 1, k] - v[i, j, k + 1] + v[i, j, k - 1]) * 0.5
                b = (u[i, j, k + 1] - u[i, j, k - 1] - w[i + 1, j, k] + w[i - 1, j, k]) * 0.5
                c = (v[i + 1, j, k] - v[i - 1, j, k] - u[i, j + 1, k] + u[i, j - 1, k]) * 0.5
                ox[i, j, k] = a; oy[i, j, k] = b; oz[i, j, k] = c; m[i, j, k] = np.sqrt(a * a + b * b + c * c)
    for i in prange(2, n - 2):
        for j in range(2, n - 2):
            for k in range(2, n - 2):
                gx = m[i + 1, j, k] - m[i - 1, j, k]; gy = m[i, j + 1, k] - m[i, j - 1, k]; gz = m[i, j, k + 1] - m[i, j, k - 1]
                l = np.sqrt(gx * gx + gy * gy + gz * gz) + 1e-5; gx /= l; gy /= l; gz /= l
                fu[i, j, k] += eps * (gy * oz[i, j, k] - gz * oy[i, j, k])
                fv[i, j, k] += eps * (gz * ox[i, j, k] - gx * oz[i, j, k])
                fw[i, j, k] += eps * (gx * oy[i, j, k] - gy * ox[i, j, k])

def noise3(n, oct0, octs, rng, fall=0.55):
    """Kub üzərində hamar təsadüfi sahə (orta 0, sapma 1)."""
    from scipy.ndimage import zoom
    f = np.zeros((n, n, n), np.float32); a = 1.0
    for o in range(octs):
        s = oct0 * 2 ** o + 3
        if s >= n: break
        g = rng.standard_normal((s, s, s)).astype(np.float32); z = zoom(g, (n / (s - 2)), order=3)[:n + 8, :n + 8, :n + 8]
        f += a * z[:n, :n, :n]; a *= fall
    return (f - f.mean()) / f.std()

class Fluid:
    def __init__(s, n):
        s.n = n; z = lambda: np.zeros((n, n, n), np.float32)
        s.u, s.v, s.w, s.d, s.t = z(), z(), z(), z(), z()
        kx = sf.fftfreq(n).astype(np.float32) * 2 * np.pi; kz = sf.rfftfreq(n).astype(np.float32) * 2 * np.pi
        s.kx = np.sin(kx)[:, None, None]; s.ky = np.sin(kx)[None, :, None]; s.kz = np.sin(kz)[None, None, :]
        k2 = s.kx ** 2 + s.ky ** 2 + s.kz ** 2; k2[k2 < 1e-6] = 1; s.k2 = k2
        s.a, s.b, s.c = z(), z(), z()
    def project(s, div=None):
        U, V, W = (sf.rfftn(x, workers=2) for x in (s.u, s.v, s.w))
        D = 1j * (s.kx * U + s.ky * V + s.kz * W)
        if div is not None: D = D - sf.rfftn(div, workers=2)
        P = -D / s.k2                                     # lap p = div
        s.u = sf.irfftn(U - 1j * s.kx * P, s=s.u.shape, workers=2).astype(np.float32)
        s.v = sf.irfftn(V - 1j * s.ky * P, s=s.u.shape, workers=2).astype(np.float32)
        s.w = sf.irfftn(W - 1j * s.kz * P, s=s.u.shape, workers=2).astype(np.float32)
    def step(s, dt, buoy=0.0, weight=0.0, eps=0.0, drag=0.0, div=None, cool=0.0, thin=0.0):
        fu, fv, fw = np.zeros_like(s.u), np.zeros_like(s.u), np.zeros_like(s.u)
        fv += buoy * s.t - weight * s.d
        if eps > 0: vort(s.u, s.v, s.w, eps, fu, fv, fw)
        s.u += dt * fu; s.v += dt * fv; s.w += dt * fw
        if drag > 0: k = np.float32(np.exp(-drag * dt)); s.u *= k; s.v *= k; s.w *= k
        s.project(div)
        u, v, w = s.u, s.v, s.w
        for q in ('d', 't'):
            f = getattr(s, q); advect(f, u, v, w, dt, s.a, True); advect(s.a, u, v, w, -dt, s.b, True); maccormack(f, s.a, s.b, u, v, w, dt, s.c)
            setattr(s, q, s.c.copy())
        nu, nv, nw = np.empty_like(u), np.empty_like(u), np.empty_like(u)
        advect(u, u, v, w, dt, nu, False); advect(v, u, v, w, dt, nv, False); advect(w, u, v, w, dt, nw, False); s.u, s.v, s.w = nu, nv, nw
        if cool > 0: s.t = np.maximum(0, s.t - dt * cool * (0.15 + s.t ** 2)).astype(np.float32)
        if thin > 0: s.d *= np.float32(np.exp(-thin * dt))
