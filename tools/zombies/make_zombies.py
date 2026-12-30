"""Karantin Azərbaycan - şəhər sakinlərindən zombilər: oyunçu modellərinin öz UV-sində yeni teksturalar və ölü üz forması.

  python3 mesh.py <priv Assets> <npz qovluğu>                                 # bir dəfə: həndəsə (Blender)
  python3 make_zombies.py <priv Assets> <npz qovluğu> <çıxış Assets> [açar ...] [--size 1024] [--work 2048]

Çıxış (private repo): Imported/Mixamo/Zombies/<açar>/Z_<Açar>_Diffuse.png (RGB rəng, A hamarlıq), Z_<Açar>_Normal.png, Z_<Açar>_Face.bytes.
Maskalar həndəsədən gəlir: hər teksel üçün 3D nöqtə, normal, geyim hissəsi və sümük payı hesablanır; ləkə, damar, yara və cırıqlar 3D küylə
çəkilir - ona görə UV tikişlərində kəsilmir. Eyni FBX həm oyunçu, həm zombidir: geyimin rəngi tam dəyişir ki, yoldaş zombi ilə qarışmasın.
"""
import argparse, os, sys, time
import cv2
import numpy as np
from scipy import ndimage as ndi
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import face as fc
from skins import SKINS

rs = np.random.RandomState(7); VOL = rs.rand(32, 32, 32).astype(np.float32)
def noise(p, f, seed=0):
    """3D qiymət küyü 0..1 (p: N×3 metr, f: 1/m)."""
    q = p * f + np.array([seed * 7.31, seed * 3.17, seed * 5.77], np.float32); i = np.floor(q).astype(np.int32); t = q - i; t = t * t * (3 - 2 * t); i &= 31; j = (i + 1) & 31
    a, b, c = t[:, 0], t[:, 1], t[:, 2]
    V = lambda x, y, z: VOL[x, y, z]
    x0 = V(i[:, 0], i[:, 1], i[:, 2]) * (1 - a) + V(j[:, 0], i[:, 1], i[:, 2]) * a; x1 = V(i[:, 0], j[:, 1], i[:, 2]) * (1 - a) + V(j[:, 0], j[:, 1], i[:, 2]) * a
    y0 = V(i[:, 0], i[:, 1], j[:, 2]) * (1 - a) + V(j[:, 0], i[:, 1], j[:, 2]) * a; y1 = V(i[:, 0], j[:, 1], j[:, 2]) * (1 - a) + V(j[:, 0], j[:, 1], j[:, 2]) * a
    return (x0 * (1 - b) + x1 * b) * (1 - c) + (y0 * (1 - b) + y1 * b) * c
def fbm(p, f, n=4, seed=0, gain=0.5):
    s, a, t = 0, 1.0, 0
    for o in range(n): s = s + a * noise(p, f * 2 ** o, seed + o * 11); t += a; a *= gain
    return s / t
def sst(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def mix(a, b, m): return a + (b - a) * (m[:, None] if np.ndim(a) == 2 or np.ndim(b) == 2 else m)
def C(*c): return np.array(c, np.float32) / 255.0

# ================================================================ həndəsə -> teksel
class Maps:
    def __init__(s, d, R):
        s.R = R; idx = np.full((R, R), -1, np.int32); T, U, N, Wt, part = [], [], [], [], []; s.parts = [p for p in d["parts"]]; off = 0; tri = []
        for pi, p in enumerate(s.parts):
            if "yelash" in p or "yeleash" in p: continue
            keep = ~d[p + "|hair"]; tv = d[p + "|tv"][keep]; uv = d[p + "|tuv"][keep]
            if len(tv) == 0: continue
            tri.append((d[p + "|P"][tv], d[p + "|N"][tv], d[p + "|W"][tv], uv, np.full(len(tv), pi)))
        P, N, W, UV, Pi = (np.concatenate([t[i] for t in tri]) for i in range(5))
        px = np.stack([UV[..., 0] * R - 0.5, (1 - UV[..., 1]) * R - 0.5], -1)
        q = np.round(px * 256).astype(np.int32)
        for i in range(len(q)): cv2.fillConvexPoly(idx, q[i], i, cv2.LINE_8, 8)
        ys, xs = np.nonzero(idx >= 0); k = idx[ys, xs]; s.mask = idx >= 0; s.ys, s.xs = ys, xs
        a, b, c = px[k, 0], px[k, 1], px[k, 2]; pt = np.stack([xs, ys], -1).astype(np.float64)
        v0, v1, v2 = b - a, c - a, pt - a; den = v0[:, 0] * v1[:, 1] - v1[:, 0] * v0[:, 1]; den[np.abs(den) < 1e-9] = 1e-9
        w1 = np.clip((v2[:, 0] * v1[:, 1] - v1[:, 0] * v2[:, 1]) / den, 0, 1); w2 = np.clip((v0[:, 0] * v2[:, 1] - v2[:, 0] * v0[:, 1]) / den, 0, 1 - w1); w0 = 1 - w1 - w2
        I = lambda A: (A[k, 0] * w0[:, None] + A[k, 1] * w1[:, None] + A[k, 2] * w2[:, None]).astype(np.float32)
        s.p, n, s.w, s.part = I(P), I(N), I(W), Pi[k]; s.n = n / np.maximum(1e-6, np.linalg.norm(n, axis=1))[:, None]; s.tri = k; s.off = np.cumsum([0] + [len(t[0]) for t in tri])
        # tekselin metrlə ölçüsü (normal xəritədə hündürlük üçün)
        e1, e2 = P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]; A3 = np.linalg.norm(np.cross(e1, e2), axis=1); q1, q2 = px[:, 1] - px[:, 0], px[:, 2] - px[:, 0]
        s.mpp = np.sqrt(np.maximum(A3, 1e-12) / np.maximum(1e-3, np.abs(q1[:, 0] * q2[:, 1] - q1[:, 1] * q2[:, 0])))[k].astype(np.float32)
        s.names = np.array([p.split("_", 1)[1] for p in s.parts])
    def img(s, v, fill=0.0):
        o = np.full((s.R, s.R) + v.shape[1:], fill, np.float32); o[s.ys, s.xs] = v; return o
    def at(s, im): return im[s.ys, s.xs]
    def isp(s, *names): return np.isin(s.names[s.part], names)

def load(path, R, mode=cv2.IMREAD_UNCHANGED):
    im = cv2.imread(path, mode); im = cv2.resize(im, (R, R), interpolation=cv2.INTER_AREA if im.shape[0] >= R else cv2.INTER_CUBIC)
    return (im[..., :3][..., ::-1] if im.ndim == 3 else im).astype(np.float32) / 255.0
lum = lambda c: c @ np.array([0.30, 0.59, 0.11], np.float32)

def free_box(mask, bagtri, d, f, R):
    """Atlasda ağız üçün boş düzbucaqlı (UV): 1024-də 64 x 48-dən başlayıb kiçilir."""
    k = max(1, R // 256); free = ~(cv2.dilate(mask.astype(np.uint8), np.ones((3, 3), np.uint8), iterations=max(1, R // 512)) > 0)
    I = cv2.integral(free.astype(np.uint8))
    for w, h in ((96, 64), (80, 56), (64, 48), (56, 40), (48, 36), (40, 30), (32, 24), (24, 18)):
        w, h = w * R // 1024, h * R // 1024; S = I[h:, w:] - I[:-h, w:] - I[h:, :-w] + I[:-h, :-w]; ys, xs = np.nonzero(S == w * h)
        if len(ys): y, x = int(ys[0]), int(xs[0]); return (x + 1) / R, 1 - (y + h - 1) / R, (x + w - 1) / R, 1 - (y + 1) / R
    raise SystemExit("atlasda ağız üçün boş yer yoxdur")

def draw_mouth(O, N, box, n, sd):
    """Diş sıraları (yuxarı 40%, aşağı 32%) və boşluq (qırmızıdan qaraya)."""
    x0, x1, y0, y1 = int(round(box[0] * n)), int(round(box[2] * n)), int(round((1 - box[3]) * n)), int(round((1 - box[1]) * n)); w, h = x1 - x0, y1 - y0; rn = np.random.RandomState(sd)
    yy, xx = np.mgrid[0:h * 4, 0:w * 4].astype(np.float32); yy /= h * 4; xx /= w * 4; o = np.zeros((h * 4, w * 4, 4), np.float32); nn = np.zeros((h * 4, w * 4, 3), np.float32); nn[..., 2] = 1
    for a, b, cnt, dirn in ((0.0, 0.41, 12, 1), (0.41, 0.75, 11, -1)):
        t = np.clip((yy - a) / (b - a), 0, 1); t = t if dirn > 0 else 1 - t; i = (yy >= a) & (yy < b); c = xx * cnt; k = np.clip(c.astype(int), 0, cnt - 1); fx = c - k
        ton, miss = rn.uniform(0.55, 1.05, cnt).astype(np.float32), rn.rand(cnt) < 0.12; gum = 0.36 + 0.10 * np.abs(fx - 0.5) * 2; edge = 0.96 - rn.uniform(0, 0.13, cnt)[k]
        g = np.repeat((C(96, 26, 26) * 1.0)[None, None], h * 4, 0).repeat(w * 4, 1) * (0.55 + 0.6 * t[..., None]); T = C(170, 146, 98) * ton[k][..., None] * (1.05 - 0.45 * np.clip((t - gum) / 0.6, 0, 1)[..., None] * 0 - 0.5 * np.clip(1 - (t - gum) / 0.14, 0, 1)[..., None])
        gap = np.clip((np.abs(fx - 0.5) - 0.40) / 0.07, 0, 1); T = T * (1 - 0.88 * gap[..., None]); T = np.where((miss[k] | (t > edge))[..., None], C(22, 6, 6), T); c4 = np.where((t < gum)[..., None], g, T)
        o[i, :3] = c4[i]; o[i, 3] = 0.6; nn[i, 0] = ((fx - 0.5) * 1.1)[i]
    i = yy >= 0.75; t = np.clip((yy - 0.75) / 0.25, 0, 1); o[i, :3] = (C(66, 14, 14) * (1 - t[..., None]) ** 1.6 + C(8, 3, 3) * t[..., None])[i]; o[i, 3] = 0.45
    nn /= np.linalg.norm(nn, axis=-1, keepdims=True); O[y0:y1, x0:x1] = cv2.resize(o, (w, h), interpolation=cv2.INTER_AREA); N[y0:y1, x0:x1] = cv2.resize(nn, (w, h), interpolation=cv2.INTER_AREA)

# ================================================================ bir zombi
def make(key, S, a):
    t0 = time.time(); R = a.work; ch = a.src + "/Imported/Mixamo/Characters/Textures/" + S["model"] + "/" + S["tex"]
    d = np.load(f"{a.npz}/{S['model']}.npz"); m = Maps(d, R); f = fc.Face(d); D = fc.deform(f, seed=S["seed"], **S.get("face", {})); box = free_box(m.mask, f.isl == f.bag, d, f, R)
    sd = S["seed"] * 13; p, n = m.p, m.n
    base = m.at(load(ch + "_1001_Diffuse.png", R)); gl = m.at(load(ch + "_1001_Glossiness.png", R, cv2.IMREAD_GRAYSCALE)); nb = load(ch + "_1001_Normal.png", R) * 2 - 1
    col = base.copy(); smo = np.full(len(p), 0.15, np.float32); hgt = np.zeros(len(p), np.float32)       # hündürlük mm
    # xırda relyef: normal xəritənin divergensiyası (qabarıq kənar açıq, batıq yer çirkli)
    div = cv2.GaussianBlur(cv2.Sobel(nb[..., 0], cv2.CV_32F, 1, 0) - cv2.Sobel(nb[..., 1], cv2.CV_32F, 0, 1), (0, 0), R / 1400)
    cav = np.clip(m.at(div) * 0.9, -1, 1)
    eL, eR = f.eyes; ez = (eL[2] + eR[2]) / 2; zm = f.zm; yl = f.ylip
    body = m.isp("Body"); headz = p[:, 2] > d["bone_Neck"][2] - 0.10
    # Body hissəsinin adaları: göz, ağız kisəsi, dəri
    bi = m.parts.index(f.part); o0 = [i for i, x in enumerate([q for q in m.parts if "yelash" not in q and "yeleash" not in q]) if x == f.part][0]
    isl = np.full(len(p), -1); isl[body] = f.isl[(m.tri[body] - m.off[o0])]
    eye, bag = np.isin(isl, f.balls), body & (isl == f.bag) & (f.bag >= 0); skin = body & ~eye & ~bag
    hand = m.w[:, 2] + m.w[:, 3] * 0.6; front = sst(0.1, -0.35, n[:, 1])
    big, mid, fin = fbm(p, 9, 3, sd), fbm(p, 38, 3, sd + 1), fbm(p, 190, 3, sd + 2)
    L0 = lum(base)
    # ---------------------------------------------------------------- dəri
    def dead_skin(Ls):
        """Ls: işıqlıq detalı (1 = orta)."""
        T1, T2, T3 = (C(*c) for c in S["skin"])                                        # əsas ton, kölgə/göyərti, sarımtıl
        c = mix(np.repeat(T1[None], len(p), 0), T3, sst(0.45, 0.7, big)); c = mix(c, T2, sst(0.42, 0.66, mid * 0.5 + big * 0.5) * 0.75)
        return c * np.clip(Ls, 0.22, 1.28)[:, None] * (0.84 + 0.28 * fin)[:, None]
    ref = np.median(L0[skin & (p[:, 2] > zm - 0.02) & (p[:, 2] < ez + 0.03) & (np.abs(p[:, 0]) < 0.07)]); rh = np.median(L0[skin & (hand > 0.5)]) if (skin & (hand > 0.5)).any() else ref
    Li = m.img(L0, float(ref)); hp_ = m.at(Li / np.maximum(0.05, cv2.GaussianBlur(Li, (0, 0), R / 170))); Ls = np.where(hand > 0.5, L0 / rh, L0 / ref); Ls = 1 + (Ls - 1) * np.where(Ls < 1, 0.95, 0.5) + (hp_ - 1) * 0.9 + cav * 0.30
    # qurumuş dəri: xırda qırışlar və məsamələr (rəngdə və relyefdə)
    cr = np.maximum(1 - np.abs(noise(p * [1, 1, 1.7], 150, sd + 3) - 0.5) * 9, 0) * sst(0.42, 0.6, fbm(p, 24, 2, sd + 4)); Ls = Ls * (1 - 0.13 * cr) * (0.90 + 0.22 * noise(p, 420, sd + 12)); hgt += skin * (0.30 * noise(p, 420, sd + 12) - 0.20 * cr)
    sk = dead_skin(Ls)
    if "scalp" in S:                                                                          # kaskanın izi silinir, başda seyrək yağlı tük qalır
        z0 = S["scalp"]; t = sst(z0 - 0.012, z0 + 0.012, p[:, 2]) * skin * headz; st = noise(p * [1, 0.22, 0.6], 900, sd + 16); T1 = C(*S["skin"][0]); c = T1 * ((0.80 + 0.30 * mid) * (1 - 0.14 * cr))[:, None]; c = mix(c, C(34, 30, 26), sst(0.50, 0.78, st) * (0.35 + 0.65 * sst(0.4, 0.6, big)) * sst(z0 + 0.002, z0 + 0.03, p[:, 2]) * 0.8); sk = mix(sk, c, t)
    # damarlar: əyilmiş küyün nazik zolaqları - gicgah, boyun, alın, əllər
    wp = p + 0.010 * np.stack([noise(p, 55, sd + 5), noise(p, 55, sd + 6), noise(p, 55, sd + 7)], 1)
    ve = np.maximum(1 - np.abs(noise(wp, 34, sd + 8) - 0.5) * 34, 0.8 * (1 - np.abs(noise(wp, 62, sd + 9) - 0.5) * 26)); ve = np.clip(ve, 0, 1) * sst(0.40, 0.62, fbm(p, 14, 2, sd + 10))
    dE = np.minimum(np.linalg.norm((p - eL) * [1, 0.6, 1.15], axis=1), np.linalg.norm((p - eR) * [1, 0.6, 1.15], axis=1))
    vz = np.clip(sst(0.045, 0.07, np.abs(p[:, 0])) + sst(zm - 0.02, zm - 0.05, p[:, 2]) + sst(ez + 0.02, ez + 0.05, p[:, 2]) + 0.4, 0, 1)
    sk = mix(sk, C(52, 46, 74) * (0.5 + 0.5 * Ls[:, None]), ve * 0.62 * vz); hgt += ve * vz * 0.25 * skin
    # göz çuxurları: tünd bənövşəyi-qəhvəyi, qapağın kənarı qızarmış
    so = sst(0.043, 0.013, dE + (mid - 0.5) * 0.012); sk = mix(sk, C(44, 27, 30) * (0.55 + 0.45 * Ls[:, None]), so * S.get("socket", 0.80)); sk = mix(sk, C(92, 26, 20), sst(0.0195, 0.0158, dE) * 0.40)
    # yanaq çuxuru, burun altı, qulaq, barmaq ucları
    for sx in (1, -1):
        g = np.exp(-(((p - np.array([sx * 0.052, yl + 0.040, zm + 0.014], np.float32)) / [0.017, 0.03, 0.021]) ** 2).sum(1)); sk = mix(sk, sk * [0.52, 0.47, 0.50], g * 0.85 * skin)
        wr = d["bone_LeftHand" if sx > 0 else "bone_RightHand"]; tip = sst(0.09, 0.19, sx * (p[:, 0] - wr[0])); sk = mix(sk, C(46, 34, 44) * Ls[:, None], tip * sst(0.35, 0.65, mid) * 0.8)
    lip = np.exp(-(((p - np.array([f.cx, yl, zm], np.float32)) / [0.024, 0.02, 0.0062]) ** 2).sum(1)); sk = mix(sk, C(74, 44, 46) * (0.6 + 0.5 * fin[:, None]), np.clip(lip * 1.2, 0, 1) * 0.75)
    # göyərmə ləkələri
    br = sst(0.60, 0.72, fbm(p, 17, 3, sd + 14)); sk = mix(sk, sk * [0.66, 0.50, 0.68], br * 0.75)
    rot = sst(0.60, 0.72, fbm(p, 26, 5, sd + 15, 0.65)); sk = mix(sk, C(70, 56, 40) * (0.45 + 0.8 * fin[:, None]), rot * 0.62); hgt -= rot * skin * 0.35 * mid
    ssk = 0.30 + 0.16 * big - rot * 0.1 + gl * 0.15

    flesh = mix(np.repeat(C(92, 16, 12)[None], len(p), 0), C(34, 5, 5), sst(0.42, 0.66, fbm(p, 120, 3, sd + 20))); flesh = mix(flesh, C(168, 118, 78), sst(0.66, 0.76, fbm(p, 160, 2, sd + 21)) * 0.55)
    def snap(q, on):                                                                       # təxmini nöqtəni səthə oturdur
        i = np.nonzero(on)[0][::7]; return p[i[np.argmin(((p[i] - np.asarray(q, np.float32)) ** 2).sum(1))]]
    def wound(q, rad, k=0.45, el=(1, 1, 1), sg=0):
        """0 mərkəz .. 1 kənar .. (yaranın məsafə sahəsi, kənarı küylə dişli)."""
        q = np.asarray(q, np.float32); return np.linalg.norm((p - q) / (np.asarray(el, np.float32) * rad), axis=1) + k * (fbm(p, 1.6 / rad, 3, sd + 30 + sg) - 0.5) * 2
    def flesh_in(c, s_, h, w, on, depth=2.2):
        i = sst(1.0, 0.90, w) * on; e = np.exp(-((w - 1.06) / 0.10) ** 2) * on; o = sst(1.9, 1.05, w) * on
        c = mix(c, c * [0.62, 0.36, 0.36], o * 0.75); c = mix(c, C(70, 14, 12), e * 0.8); c = mix(c, flesh * (0.75 + 0.6 * fin[:, None]), i)
        return c, s_ * (1 - i) + 0.62 * i, h - depth * i * (0.6 + 0.8 * mid) + 1.1 * e
    for j, (q, rad) in enumerate(S.get("bites", [])):
        q = np.array(q, np.float32); q = snap(q + [0, 0, zm] if abs(q[2]) < 0.35 else q, skin); w = wound(q, rad, 0.5, sg=j); sk, ssk, hgt = flesh_in(sk, ssk, hgt, w, skin.astype(np.float32))

    # ---------------------------------------------------------------- geyim
    cl = np.zeros_like(col); scl = np.full(len(p), 0.12, np.float32); cloth = np.zeros(len(p), bool); shoe = np.zeros(len(p), bool)
    for names, st in S["cloth"]:
        i = m.isp(*names.split()); cloth |= i
        if not i.any(): continue
        L = L0[i]; md = np.median(L); lo, hi = np.percentile(L, 3), max(np.percentile(L, 97), md + 0.02)
        kD, kB = C(*st["c"]), C(*st.get("light", tuple(min(255, int(x * 1.5 + 12)) for x in st["c"])))
        x = L / max(md, 0.02); c = np.where((L > md + (hi - md) * 0.55)[:, None] & (hi / max(md, 0.02) > 1.6), kB, kD * np.clip(1 + (x - 1) * st.get("k", 0.9), 0.35, 1.7)[:, None])
        if "stripe" in st:                                                                  # damalı / zolaqlı parça: ikinci rəng
            u = p[i]; s1 = st["stripe"]; g = (np.abs(((u[:, 2] * s1[3]) % 1) - 0.5) < 0.17) | ((np.abs(((np.where(np.abs(n[i, 0]) > 0.75, u[:, 1], u[:, 0]) * s1[3]) % 1) - 0.5) < 0.17) & (s1[4] > 0)); c = mix(c, C(*s1[:3]) * np.clip(x, 0.5, 1.3)[:, None], g.astype(np.float32) * 0.75)
        cl[i] = c * (1 + cav[i] * 0.35)[:, None]
        if st.get("shoe"): shoe |= i; scl[i] = 0.30
        if st.get("gloss"): scl[i] = st["gloss"]
    weave = 0.90 + 0.20 * fbm(p, 700, 2, sd + 40); cl *= weave[:, None]
    cl *= (0.62 + 0.62 * fbm(p, 7, 4, sd + 41))[:, None]                                     # solma və kir
    gr = sst(0.50, 0.70, fbm(p, 16, 4, sd + 42)); cl = mix(cl, C(62, 52, 38) * (0.6 + 0.7 * fin[:, None]), gr * 0.55 * cloth)
    # dizdən aşağı və ayaqqabı: palçıq
    mud = sst(0.46, 0.30, p[:, 2] + 0.55 * (fbm(p, 14, 4, sd + 43) - 0.5)) * (cloth | shoe)
    cl = mix(cl, C(64, 50, 34) * (0.5 + 0.8 * fbm(p, 60, 3, sd + 44))[:, None], mud * 0.88); scl = scl * (1 - mud) + 0.06 * mud; hgt += mud * 0.5 * fin
    # cırıqlar: içində yaralı dəri, kənarda sökülmüş açıq saplar, parçanın kölgəsi
    under = mix(dead_skin(np.ones(len(p), np.float32) + cav * 0.0), flesh, sst(0.36, 0.54, fbm(p, 30, 3, sd + 50)) * 0.9); under = mix(under, C(40, 6, 6), sst(0.45, 0.70, mid) * 0.6) * 0.82
    w = np.full(len(p), 9.0, np.float32); clo = cloth & ~shoe
    for j, h in enumerate(S.get("holes", [])): w = np.minimum(w, wound(snap(h[0], clo), h[1], 0.62, h[2] if len(h) > 2 else (1, 1, 1), sg=60 + j))
    hole = sst(1.0, 0.955, w) * clo; fr = np.exp(-((w - 1.05) / 0.055) ** 2) * clo; sh = sst(0.72, 1.0, w) * hole
    stain = sst(2.2, 1.0, w + (mid - 0.5) * 1.2) * clo
    cl = mix(cl, C(52, 12, 10) * (0.6 + 0.6 * fin[:, None]), stain * 0.80); thr = sst(0.42, 0.60, noise(p * [1, 1, 0.25], 900, sd + 51)); cl = mix(cl, np.clip(cl * 1.8 + 0.10, 0, 1), fr * thr * 0.7)
    cl = mix(cl, under * (1 - 0.72 * sh)[:, None], hole); scl = scl * (1 - hole) + 0.45 * hole; hgt += (fr * 0.9 - hole * 1.6) * clo
    # caynaq izləri: üç paralel yarıq
    for j, (a0, a1, wd) in enumerate(S.get("claws", [])):
        a0, a1 = np.array(a0, np.float32), np.array(a1, np.float32); ax = a1 - a0; ln = np.linalg.norm(ax); ax /= ln; side = np.cross(ax, [0, 1, 0]); side /= np.linalg.norm(side); fy = np.sign(a0[1]) or -1
        q = p - a0; t = q @ ax / ln; u = q @ side + 0.010 * (noise(p, 40, sd + 70 + j) - 0.5) * 2; on = (np.sign(n[:, 1]) == fy) | (np.abs(n[:, 1]) < 0.2)
        for k in (-1, 0, 1):
            tt = t + 0.10 * k; ww = wd * np.sqrt(np.clip(4 * tt * (1 - tt), 0, 1)) * (0.7 + 0.6 * noise(p, 90, sd + 75 + k)); x = np.abs(u - k * wd * 3.4) / np.maximum(ww, 1e-5); i = sst(1.05, 0.8, x) * on * (tt > 0) * (tt < 1) * (np.abs(q[:, 1]) < 0.16)
            e = np.exp(-((x - 1.2) / 0.3) ** 2) * on * (tt > 0) * (tt < 1) * (np.abs(q[:, 1]) < 0.16); s2 = sst(3.6, 1.0, x + (mid - 0.5)) * on * (tt > -0.05) * (tt < 1.1) * (np.abs(q[:, 1]) < 0.16)
            cl = mix(cl, C(56, 12, 10), s2 * 0.6); sk = mix(sk, sk * [0.6, 0.32, 0.32], s2 * 0.6); cl = mix(cl, flesh * (0.55 + 0.5 * fin[:, None]), i); sk = mix(sk, flesh, i)
            scl = scl * (1 - i) + 0.55 * i; ssk = ssk * (1 - i) + 0.55 * i; hgt += e * 0.7 - i * 1.6
    col = np.where((cloth | shoe)[:, None], cl, np.where(skin[:, None], sk, col)); smo = np.where(cloth | shoe, scl, np.where(skin, ssk, smo))

    # ---------------------------------------------------------------- qan: ağızdan sinəyə axan, əllər, sıçrantı
    g = S.get("gore", 1.0); x = p[:, 0] - f.cx - S.get("bib_x", 0.0); dn = zm + 0.004 - p[:, 2]
    vs = noise(p * [1, 1, 0.10], 150, sd + 80); wv = noise(p * [1, 1, 0.16], 60, sd + 79)          # şaquli axın zolaqları
    dl = 0.05 + (0.10 + 0.30 * g * wv ** 2) * np.where(cloth, 1.0, 0.75); sp = 0.026 + 0.17 * np.clip(dn, 0, 0.4)
    run = sst(1.0, 0.72, dn / dl + 0.5 * (fbm(p, 42, 4, sd + 82) - 0.5)) * sst(1.1, 0.75, np.abs(x) / sp + 0.8 * (mid - 0.5)) * (dn > -0.004) * front * (p[:, 1] < yl + 0.09 + np.clip(dn, 0, 0.1) * 1.2)
    bib = run * np.where(cloth, sst(0.30, 0.55, vs * 0.5 + fbm(p, 30, 3, sd + 81) * 0.5), sst(0.50, 0.62, vs * 0.65 + wv * 0.35))
    ring = sst(1.0, 0.55, np.sqrt((x / 0.034) ** 2 + ((p[:, 2] - zm + 0.007) / 0.020) ** 2) + 1.1 * (fbm(p, 70, 4, sd + 83) - 0.5)) * front * (p[:, 1] < yl + 0.05)
    # sıçrantı: seyrək sahələrdə xırda damcılar (iki ölçü)
    zn = sst(0.50, 0.66, fbm(p, 8, 2, sd + 85)); spl = np.maximum(sst(0.80, 0.86, noise(p, 330, sd + 84)), sst(0.80, 0.85, noise(p + 0.004 * mid[:, None], 150, sd + 86)) * 0.9) * zn
    ha = np.zeros(len(p), np.float32)
    for sx, amt in ((1, S.get("hand_l", 1.0)), (-1, S.get("hand_r", 1.0))):
        wr = d["bone_LeftHand" if sx > 0 else "bone_RightHand"]; al = sx * (p[:, 0] - wr[0]); ha = np.maximum(ha, sst(-0.10, 0.10, al + 0.26 * (fbm(p, 26, 4, sd + 88 + sx) - 0.5)) * amt * (np.abs(p[:, 0]) > 0.45) * (sx * p[:, 0] > 0))
    bl = np.clip(np.maximum.reduce([bib * 0.95, ring * 0.9 * g, np.clip(spl, 0, 1) * 0.85, ha * 0.85 * sst(0.30, 0.55, fbm(p, 45, 3, sd + 90))]), 0, 1) * ~eye
    wet = sst(0.45, 0.75, fbm(p, 55, 3, sd + 91)) * bl; blood = mix(np.repeat(C(56, 13, 9)[None], len(p), 0), C(92, 10, 7), wet * 0.75); blood = mix(blood, C(24, 6, 5), sst(0.50, 0.75, fbm(p, 95, 2, sd + 92)) * 0.7)
    dry = np.where(skin, 0.86, 0.80); col = mix(col, blood * (0.75 + 0.5 * fin[:, None]), bl * dry); smo = smo * (1 - bl) + np.where(skin, 0.34 + 0.36 * wet, 0.18 + 0.28 * wet) * bl; hgt += wet * 0.35

    # ---------------------------------------------------------------- göz: ağı saralmış, damarlı, bəbək südlü; ağız: tünd, dişlər
    for c in f.eyes:
        i = eye & ((p[:, 0] > 0) == (c[0] > 0)); q = p[i]; fr_ = np.array([c[0], q[:, 1].min(), c[2]]); r = np.hypot(q[:, 0] - fr_[0], q[:, 2] - fr_[2])
        sc = mix(np.repeat(C(150, 138, 112)[None], i.sum(), 0), C(128, 44, 34), np.clip(sst(0.006, 0.015, r) * 0.75 + ve[i] * 0.4, 0, 1)); ir = sst(0.0068, 0.0060, r); sc = mix(sc, C(176, 182, 172), ir * 0.95); sc = mix(sc, C(96, 100, 98), np.exp(-((r - 0.0062) / 0.0007) ** 2) * 0.8); sc = mix(sc, C(120, 126, 122), sst(0.0026, 0.0018, r) * 0.7)
        col[i] = sc; smo[i] = 0.75
    col[bag] = C(30, 6, 7); smo[bag] = 0.3

    # ================================================================ yazmaq
    H = m.img(hgt * 0.001 * S.get("relief", 1.0)); ok = m.mask; mp = m.img(m.mpp, 1.0)
    gx = np.zeros_like(H); gy = np.zeros_like(H); o2 = ok[:, 2:] & ok[:, :-2]; gx[:, 1:-1][o2] = (H[:, 2:] - H[:, :-2])[o2] / 2; o2 = ok[2:] & ok[:-2]; gy[1:-1][o2] = (H[2:] - H[:-2])[o2] / 2
    sx_, sy_ = np.clip(gx / mp, -1.2, 1.2), np.clip(gy / mp, -1.2, 1.2); nz = np.maximum(nb[..., 2], 0.2); N = np.stack([nb[..., 0] / nz - sx_, nb[..., 1] / nz + sy_, np.ones_like(H)], -1); N /= np.linalg.norm(N, axis=-1, keepdims=True)
    O = np.dstack([m.img(np.clip(col, 0, 1)), m.img(np.clip(smo, 0.02, 0.95))]); near = ndi.distance_transform_edt(~ok, return_distances=False, return_indices=True); O = O[near[0], near[1]]; N = N[near[0], near[1]]
    if a.size != R: O = cv2.resize(O, (a.size, a.size), interpolation=cv2.INTER_AREA); N = cv2.resize(N, (a.size, a.size), interpolation=cv2.INTER_AREA); N /= np.linalg.norm(N, axis=-1, keepdims=True)
    draw_mouth(O, N, box, a.size, sd)
    b = cv2.GaussianBlur(O[..., :3], (0, 0), 1.0); O[..., :3] = np.clip(O[..., :3] + (O[..., :3] - b) * 0.45, 0, 1)
    nm = "Z_" + key.capitalize(); od = f"{a.out}/Imported/Mixamo/Zombies/{key}"; os.makedirs(od, exist_ok=True)
    cv2.imwrite(f"{od}/{nm}_Diffuse.png", np.round(np.dstack([O[..., 2], O[..., 1], O[..., 0], O[..., 3]]) * 255).astype(np.uint8), [cv2.IMWRITE_PNG_COMPRESSION, 9])
    cv2.imwrite(f"{od}/{nm}_Normal.png", np.round((N[..., ::-1] * 0.5 + 0.5) * 255).astype(np.uint8), [cv2.IMWRITE_PNG_COMPRESSION, 9])
    nv = fc.write_bytes(f"{od}/{nm}_Face.bytes", f, D, fc.mouth(f, D, box))
    # gözlərin yeri (ZombieVisual.EyeAt): baş sümüyünə nisbətən, Unity oxları (X = -Blender X, Y = Z, Z = -Y)
    hb = d["bone_Head"]; E = []
    for c in f.eyes:
        i = np.linalg.norm(f.P[f.ve] - c, axis=1) < 0.03; v = f.ve[i]; q = f.P[v] + D[v]; y = q[:, 1].min() - 0.001; E.append((-(q[:, 0].mean() - hb[0]), c[2] - hb[2], -(y - hb[1])))
    print(f"{key}: {time.time() - t0:.0f} s, üz {nv}, gözlər " + ", ".join("(" + ", ".join(f"{x:.3f}f" for x in e) + ")" for e in E), flush=True)

if __name__ == "__main__":
    ap = argparse.ArgumentParser(); ap.add_argument("src"); ap.add_argument("npz"); ap.add_argument("out"); ap.add_argument("keys", nargs="*"); ap.add_argument("--size", type=int, default=1024); ap.add_argument("--work", type=int, default=2048)
    a = ap.parse_args()
    for k in a.keys or SKINS: make(k, SKINS[k], a)
