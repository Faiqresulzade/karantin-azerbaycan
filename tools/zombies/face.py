"""Karantin Azərbaycan - ölü üz: diri insan başının formasını dəyişir (çənə sallanır, ağız açılır, dişlər görünür, yanaqlar və gözlər çökür).

FBX dəyişmir. Nəticə təpə-təpə sürüşmədir (<ad>_Face.bytes); Unity-də MeshTrim.Deform onu UV + yerə görə tapıb zombi meshinə əlavə edir.
Altı modelin başı eyni quruluşdadır: baş dərisi bir UV adası, ağız kisəsi (297 təpə) ayrı ada, hər göz iki ada.
"""
import heapq, struct
from collections import defaultdict
import numpy as np

def islands(tv, tuv):
    """Üçbucaqların UV adası nömrəsi (eyni təpə + eyni UV birləşdirir)."""
    key = {}; ids = np.zeros(tv.shape, int)
    for i in range(len(tv)):
        for j in range(3): ids[i, j] = key.setdefault((tv[i, j], round(tuv[i, j, 0], 5), round(tuv[i, j, 1], 5)), len(key))
    p = np.arange(len(key))
    def f(a):
        while p[a] != a: p[a] = p[p[a]]; a = p[a]
        return a
    for t in ids:
        a = f(t[0])
        for j in (1, 2):
            b = f(t[j])
            if a != b: p[b] = a
    return np.array([f(t[0]) for t in ids])

def dist(adj, P, src):
    d = np.full(len(P), 9.0); h = [(0.0, int(s)) for s in src]
    for _, s in h: d[s] = 0
    heapq.heapify(h)
    while h:
        a, v = heapq.heappop(h)
        if a > d[v]: continue
        for w in adj[v]:
            e = a + float(np.linalg.norm(P[v] - P[w]))
            if e < d[w]: d[w] = e; heapq.heappush(h, (e, w))
    return d

def sst(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

class Face:
    """Başın işarə nöqtələri: göz mərkəzləri, dodaq xətti (48 təpəlik halqa), ağız kisəsi (dörd modeldə tam, Martada yarımçıq, Luizada yoxdur)."""
    def __init__(s, d):
        s.part = [p for p in d["parts"] if p.endswith("_Body")][0]
        s.P, s.tv, s.tuv = d[s.part + "|P"], d[s.part + "|tv"], d[s.part + "|tuv"]
        P, tv = s.P, s.tv
        isl = islands(tv, s.tuv); s.isl = isl
        high = {k: v for k, v in ((k, np.unique(tv[isl == k])) for k in np.unique(isl)) if P[v][:, 2].mean() > 1.5}
        s.head = max(high, key=lambda k: len(high[k]))
        s.balls = [k for k, v in high.items() if len(v) in (96, 385)]
        s.eyes = sorted((P[high[k]].mean(0) for k in s.balls if len(high[k]) == 385), key=lambda c: -c[0])     # modelin sol gözü (+X), sağ gözü
        b = [k for k, v in high.items() if k != s.head and k not in s.balls and len(v) in (144, 297)]; s.bag = b[0] if b else -1
        s.vh, s.ve = high[s.head], np.unique(np.concatenate([high[k] for k in s.balls])); s.vb = high[s.bag] if b else np.zeros(0, int)
        # dodaq halqası: baş dərisinin ağızdakı açıq kənarı
        e = defaultdict(int)
        for t in tv[isl == s.head]:
            for i in range(3): e[tuple(sorted((int(t[i]), int(t[(i + 1) % 3]))))] += 1
        cx = (s.eyes[0][0] + s.eyes[1][0]) / 2; ez = s.eyes[0][2]; near = lambda v: abs(P[v][0] - cx) < 0.035 and ez - 0.10 < P[v][2] < ez - 0.045 and P[v][1] < s.eyes[0][1] + 0.02
        ring = defaultdict(list)
        for (x, y), n in e.items():
            if n == 1 and near(x) and near(y): ring[x].append(y); ring[y].append(x)
        st = max(ring, key=lambda v: P[v][0]); loop = [st]; prev = None
        while len(loop) < 200:
            nx = [w for w in ring[loop[-1]] if w != prev]
            if not nx or nx[0] == st: break
            prev = loop[-1]; loop.append(nx[0])
        end = min(range(len(loop)), key=lambda i: P[loop[i]][0]); A, B = loop[1:end], loop[end + 1:][::-1]
        s.adj = defaultdict(set)
        for t in tv[isl == s.head]:
            for i in range(3): s.adj[t[i]].add(t[(i + 1) % 3]); s.adj[t[i]].add(t[(i + 2) % 3])
        up = lambda S: np.mean([P[w][2] - P[v][2] for v in S for w in s.adj[v] if w not in ring])
        s.U, s.L = (A, B) if up(A) > up(B) else (B, A); s.corner = (loop[0], loop[end]); s.lip = np.array(loop)
        Q = P[s.lip]; s.zm = float(Q[:, 2].mean()); s.cx = float(Q[:, 0].mean()); s.half = float((Q[:, 0].max() - Q[:, 0].min()) / 2); s.ylip = float(Q[:, 1].min())

def deform(f, jaw=10.0, skew=0.0, cheek=0.006, eye=0.0035, temple=0.004, seed=0):
    """Body hissəsinin təpələrinin sürüşməsi (m, Blender oxları)."""
    P, D = f.P, np.zeros_like(f.P); rng = np.random.default_rng(seed); vh = f.vh
    dU, dL = dist(f.adj, P, f.U), dist(f.adj, P, f.L)
    w = np.zeros(len(P)); w[vh] = sst(-0.016, 0.016, dU[vh] - dL[vh]); w[f.U] = 0; w[f.L] = 1; w[list(f.corner)] = 0.5
    # çənə oynağı qulağın qabağında; boyuna və qulağa doğru təsir azalır
    ez = np.mean([e[2] for e in f.eyes]); hy = f.ylip + 0.105; hz = ez - 0.028; chin = f.zm - 0.045
    W = w * sst(chin - 0.05, chin + 0.004, P[:, 2]) * (1 - sst(hy - 0.055, hy - 0.004, P[:, 1])); W[f.lip] = w[f.lip]
    a = np.radians(jaw) * W; dy, dz = P[:, 1] - hy, P[:, 2] - hz
    D[:, 1] = dy * np.cos(a) - dz * np.sin(a) - dy; D[:, 2] = dy * np.sin(a) + dz * np.cos(a) - dz        # ön -Y-dir: çənə aşağı və bir az geri gedir
    D[:, 0] += skew * W
    # yumşaq batıqlar (baş dərisi + göz almaları birlikdə)
    soft = np.zeros(len(P), bool); soft[vh] = True; soft[f.ve] = True
    G = lambda c, r: np.exp(-((P - c) ** 2).sum(1) / (r * r)) * soft
    for e, sd in zip(f.eyes, (1, -1)):
        k = rng.uniform(0.8, 1.2)
        D[:, 1] += eye * k * G(e, 0.021)
        c = np.array([sd * 0.052, f.ylip + 0.043, f.zm + 0.016]); g = G(c, 0.021); D[:, 0] -= sd * cheek * k * g; D[:, 1] += cheek * 0.5 * g
        c = np.array([sd * 0.070, e[1] + 0.028, e[2] + 0.030]); g = G(c, 0.022); D[:, 0] -= sd * temple * g
    return D

def mouth(f, D, box):
    """Açıq ağızın içi: tünd boşluq, yuxarı və aşağı diş sırası. box: atlasda boş yer (u0, v0, u1, v1). Qaytarır: təpə, normal, uv, üçbucaq.
    Orijinal ağız kisəsi atılır - UV-si 20 pikseldir və iki modeldə yarımçıqdır."""
    Q = f.P + D; u0, v0, u1, v1 = box; V, N, T, F = [], [], [], []
    def line(S, x): S = [f.corner[0], *S, f.corner[1]]; q = Q[S]; o = np.argsort(q[:, 0]); return np.array([np.interp(x, q[o, 0], q[o, i]) for i in range(3)]).T
    lo, hi = Q[f.lip][:, 0].min(), Q[f.lip][:, 0].max(); mid = (lo + hi) / 2
    def strip(S, top, bot, back, va, vb, k=13):
        x = mid + (np.linspace(lo, hi, k) - mid) * 0.90; q = line(S, x); q[:, 2] = q[:, 2] * 0.55 + q[:, 2][1:-1].mean() * 0.45; t = np.sqrt(np.maximum(0, 1 - ((x - mid) / (hi - lo) * 1.9) ** 2)); b = len(V)
        for i in range(k):
            for j, (h, v) in enumerate(((top, va), (bot, vb))):
                V.append(q[i] + [0, back + (0.0015 if j else 0.0), h if j == 0 else h * (0.35 + 0.65 * t[i])]); n = np.array([(x[i] - mid) / (hi - lo) * 1.3, -1, 0]); N.append(n / np.linalg.norm(n)); T.append((u0 + (u1 - u0) * i / (k - 1), v))
            if i: a = b + 2 * i; F.extend([(a - 2, a - 1, a + 1), (a - 2, a + 1, a)])
    h = v1 - v0; strip(f.U, 0.0045, -0.0062, 0.0035, v1, v1 - 0.40 * h); strip(f.L, -0.0045, 0.0044, 0.0030, v1 - 0.42 * h, v1 - 0.74 * h)
    # boşluq: dodaqların arxasında çuxur, dibi qara
    up, dn = line(f.U, mid + (np.linspace(lo, hi, 9) - mid)), line(f.L, mid + (np.linspace(hi, lo, 9) - mid))[1:-1]; R = np.concatenate([up + [0, 0.0055, 0.007], dn + [0, 0.0055, -0.007]]); c = R.mean(0); b = len(V); m = len(R); va, vb = v0 + 0.24 * h, v0 + 0.01 * h
    for r, (sc, dp) in enumerate(((1.0, 0.0), (0.92, 0.018), (0.5, 0.040))):
        for i in range(m): q = c + (R[i] - c) * sc + [0, dp, 0]; V.append(q); n = c + [0, -0.03, 0] - q; N.append(n / np.linalg.norm(n)); T.append((u0 + (u1 - u0) * abs(2 * i / m - 1), va + (vb - va) * r / 3))
    V.append(c + [0, 0.045, 0]); N.append(np.array([0, -1.0, 0])); T.append(((u0 + u1) / 2, vb)); z = len(V) - 1
    for r in range(2):
        for i in range(m): a0, a1 = b + r * m + i, b + r * m + (i + 1) % m; F.extend([(a0, a0 + m, a1 + m), (a0, a1 + m, a1)])
    for i in range(m): F.append((b + 2 * m + i, z, b + 2 * m + (i + 1) % m))
    V, N, T, F = np.array(V), np.array(N), np.array(T), np.array(F)
    c = np.einsum("ij,ij->i", np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]), N[F].mean(1)); F[c < 0] = F[c < 0][:, ::-1]
    return V, N, T, F

def write_bytes(path, f, D, M):
    """'BQF1'; int say + float32[8] (u, v, x, y, z, dx, dy, dz; dx = NaN - üçbucağı atılır); int say + float32[8] (u, v, x, y, z, normal) əlavə təpələr;
    int say + int32[3] əlavə üçbucaqlar. Yerlər m, Blender oxlarında - Unity oxlarını MeshTrim.Deform uyğunluqdan özü tapır."""
    rows = {}
    for t, u, k in zip(f.tv, f.tuv, f.isl):
        for j in range(3): rows.setdefault((int(t[j]), round(float(u[j, 0]), 6), round(float(u[j, 1]), 6)), k)
    a = np.array([(k[1], k[2], *f.P[k[0]], *((np.nan,) * 3 if i == f.bag else D[k[0]])) for k, i in rows.items()], np.float32); V, N, T, F = M
    with open(path, "wb") as o:
        o.write(b"BQF1" + struct.pack("<i", len(a)) + a.tobytes()); o.write(struct.pack("<i", len(V)) + np.hstack([T, V, N]).astype(np.float32).tobytes()); o.write(struct.pack("<i", len(F)) + F.astype(np.int32).tobytes())
    return len(a), len(F)
