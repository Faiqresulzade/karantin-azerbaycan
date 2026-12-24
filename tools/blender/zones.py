"""
Zona sərhədləri (klassik qapıları): marşrutu kəsən barrikada xətti + yan yollardan "sızma" olmasın deyə əlavə kəsiklər.
Real xəritədə (park, meydan, paralel küçə) zonalar tək xətlə ayrılmır - burada gedilə bilən raster üzərində
əlaqəlilik yoxlanılır və lazım olsa ən dar keçidlərə əlavə barrikadalar qoyulur.
"""
import math
from collections import deque
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage
from mathutils import Vector


class Grid:
    def __init__(self, walk, ox, oy, res):
        """walk: bool[H, W] (True = gedilə bilər); (ox, oy) = sol-yuxarı küncün dünya koordinatı."""
        self.m = walk.copy()
        self.ox, self.oy, self.res = ox, oy, res
        self.H, self.W = walk.shape

    def px(self, p):
        return int((p.x - self.ox) / self.res), int((self.oy - p.y) / self.res)

    def world(self, x, y):
        return Vector((self.ox + (x + 0.5) * self.res, self.oy - (y + 0.5) * self.res))

    def ok(self, p, m=None):
        m = self.m if m is None else m
        x, y = self.px(p)
        return 0 <= x < self.W and 0 <= y < self.H and bool(m[y, x])

    def snap(self, p, m=None, rmax=4.0):
        """Ən yaxın gedilə bilən piksel (nöqtə divara çox yaxın ola bilər)."""
        m = self.m if m is None else m
        x0, y0 = self.px(p)
        r = int(rmax / self.res)
        best = None
        for dy in range(-r, r + 1):
            for dx in range(-r, r + 1):
                x, y = x0 + dx, y0 + dy
                if 0 <= x < self.W and 0 <= y < self.H and m[y, x]:
                    d = dx * dx + dy * dy
                    if best is None or d < best[0]:
                        best = (d, x, y)
        return (best[1], best[2]) if best else None

    def cut_line(self, p, dirv, m=None, maxlen=26.0):
        """p nöqtəsindən dirv-ə perpendikulyar, hər iki tərəfdə maneəyə qədər xətt."""
        m = self.m if m is None else m
        sd = Vector((dirv.y, -dirv.x)).normalized()
        ends = []
        for sg in (1, -1):
            k = 0.0
            while k < maxlen and self.ok(p + sd * sg * (k + 0.5), m):
                k += 0.5
            ends.append(p + sd * sg * (k + 0.7))
        return ends[0], ends[1]

    def apply_cut(self, m, a, b, width=1.6):
        im = Image.fromarray(m.astype(np.uint8) * 255)
        ImageDraw.Draw(im).line([((a.x - self.ox) / self.res, (self.oy - a.y) / self.res),
                                 ((b.x - self.ox) / self.res, (self.oy - b.y) / self.res)], fill=0, width=max(2, int(width / self.res)))
        return np.asarray(im) > 0

    def separated(self, m, pa, pb):
        """pa və pb ayrı komponentlərdədirmi. Nöqtə gedilə bilən yerə yaxın deyilsə - False (bilinmir, ayrılmış sayılmır)."""
        lab, _ = ndimage.label(m)
        a = self.snap(pa, m); b = self.snap(pb, m)
        if a is None or b is None:
            return False
        return lab[a[1], a[0]] != lab[b[1], b[0]]

    def walk_point(self, along, f0, f1, m=None):
        """Marşrut üzrə f0-dan f1-ə doğru ilk gedilə bilən nöqtə (məs. son nöqtə qalanın içindədirsə)."""
        m = self.m if m is None else m
        n = 60
        for i in range(n + 1):
            p = along(f0 + (f1 - f0) * i / n)[0]
            if self.ok(p, m):
                return p
        return along(f0)[0]

    def path(self, m, pa, pb):
        """BFS ən qısa yol (piksel siyahısı) pa -> pb; yoxdursa None."""
        a = self.snap(pa, m); b = self.snap(pb, m)
        if a is None or b is None:
            return None
        H, W = m.shape
        prev = np.full(H * W, -1, np.int64)
        seen = np.zeros(H * W, bool)
        s = a[1] * W + a[0]; t = b[1] * W + b[0]
        seen[s] = True
        dq = deque([s])
        flat = m.ravel()
        while dq:
            u = dq.popleft()
            if u == t:
                break
            uy, ux = divmod(u, W)
            for v, ok in ((u - 1, ux > 0), (u + 1, ux < W - 1), (u - W, uy > 0), (u + W, uy < H - 1)):
                if ok and not seen[v] and flat[v]:
                    seen[v] = True; prev[v] = u; dq.append(v)
        if not seen[t]:
            return None
        out = [t]
        while out[-1] != s:
            out.append(int(prev[out[-1]]))
        out.reverse()
        return [(v % W, v // W) for v in out]


def split_zone(G, m, along, f_target, p_from, p_to, span=0.1, max_extra=5, avoid=()):
    """Marşrutu f_target yaxınlığında kəsən əsas xətt + p_from ilə p_to-nu ayırana qədər əlavə xətlər.
    Qaytarır: (f, [(a, b, is_main)], yeni maska, ayrıldımı)."""
    best = None
    k = 0
    while k <= span * 100 + 1e-6:
        for df in ((k / 100.0,) if k == 0 else (k / 100.0, -k / 100.0)):
            f = f_target + df
            p, d = along(f)
            a, b = G.cut_line(p, d, m)
            L = (a - b).length
            if L > 24.0:
                continue
            m2 = G.apply_cut(m, a, b)
            sep = G.separated(m2, p_from, p_to)
            score = (0 if sep else 1, L + abs(df) * 60.0)
            if best is None or score < best[0]:
                best = (score, f, a, b, m2, sep)
        k += 1
    if best is None:                                     # heç bir xətt 24 m-dən qısa deyil - ən yaxın nöqtədə qoy
        p, d = along(f_target); a, b = G.cut_line(p, d, m, 40.0)
        m2_ = G.apply_cut(m, a, b)
        best = (None, f_target, a, b, m2_, G.separated(m2_, p_from, p_to))
    _, f, a, b, m2, sep = best
    cuts = [(a, b, True)]
    it = 0
    while not sep and it < max_extra:
        pth = G.path(m2, p_from, p_to)
        if not pth:
            break
        dist = ndimage.distance_transform_edt(m2) * G.res
        pts = [G.world(x, y) for x, y in pth]
        cand = None
        for i in range(6, len(pts) - 6, 2):
            q = pts[i]
            if (q - p_from).length < 10 or (q - p_to).length < 10:
                continue
            if any(_seg_dist(q, ca, cb) < 7.0 for ca, cb, _ in cuts) or any((q - z).length < 5.0 for z in avoid):
                continue
            w = dist[pth[i][1], pth[i][0]]
            if cand is None or w < cand[0]:
                cand = (w, i)
        if cand is None:
            break
        i = cand[1]
        dvec = pts[min(len(pts) - 1, i + 6)] - pts[max(0, i - 6)]
        if dvec.length < 1e-3:
            break
        a2, b2 = G.cut_line(pts[i], dvec.normalized(), m2)
        m2 = G.apply_cut(m2, a2, b2)
        cuts.append((a2, b2, False))
        sep = G.separated(m2, p_from, p_to)
        it += 1
    return f, cuts, m2, sep


def _seg_dist(p, a, b):
    d = b - a; L2 = d.length_squared or 1e-9
    t = max(0.0, min(1.0, (p - a).dot(d) / L2))
    return (a + d * t - p).length


def component_ids(G, m, points):
    lab, _ = ndimage.label(m)
    out = []
    for p in points:
        s = G.snap(p, m)
        out.append(int(lab[s[1], s[0]]) if s else 0)
    return lab, out


def _runs(G, m, p, dirv, half):
    """p-dən hər iki tərəfə: gedilə bilən parçalar. Nazik divarları (<2.5 m) keçir, qalın maneədə dayanır. Qaytarır: (a, b, [(a, b)])."""
    t = np.arange(-half, half + 0.25, 0.25)
    ok = np.array([G.ok(p + dirv * float(s), m) for s in t])
    mid = len(t) // 2
    if not ok[max(0, mid - 4):mid + 5].any():
        return None
    ends = []
    for sg in (-1, 1):
        i, gap, last = mid, 0, mid
        while 0 <= i < len(t):
            if ok[i]: gap = 0; last = i
            else:
                gap += 1
                if gap > 10: break
            i += sg
        else:
            return None                                          # maxlen-ə çatdı: bu istiqamətdə divar yoxdur
        ends.append(last)
    i0, i1 = min(ends), max(ends)
    runs, cur = [], None
    for i in range(i0, i1 + 2):
        w = i <= i1 and ok[i]
        if w and cur is None: cur = i
        if not w and cur is not None:
            if i - cur >= 2: runs.append((p + dirv * float(t[cur] - 0.35), p + dirv * float(t[i - 1] + 0.35)))
            cur = None
    return p + dirv * float(t[i0] - 0.5), p + dirv * float(t[i1] + 0.5), runs


def line_cut(G, m, along, f_target, p_from, p_to, span=0.06, half=30.0, step=0.004):
    """p_from ilə p_to-nu TƏK düz xətlə ayıran ən qısa kəsik (marşrut f_target ± span, istənilən bucaq).
    Qaytarır: split_zone kimi (f, [(a, b, əsas)], maska, ayrıldımı)."""
    cands = []
    n = int(span / step)
    for i in range(-n, n + 1):
        f = f_target + i * step
        p, d = along(f)
        for deg in range(0, 180, 6):
            v = Vector((math.cos(math.radians(deg)), math.sin(math.radians(deg))))
            r = _runs(G, m, p, v, half)
            if r is None or not r[2]:
                continue
            cands.append((sum((a - b).length for a, b in r[2]) + 0.6 * len(r[2]) + abs(i * step) * 30.0, f, r))
    cands.sort(key=lambda c: c[0])
    for cost, f, (a, b, runs) in cands[:400]:
        m2 = G.apply_cut(m, a, b)
        if G.separated(m2, p_from, p_to):
            return f, [(x, y, k == 0) for k, (x, y) in enumerate(runs)], m2, True
    return f_target, [], m, False


def local_cut(G, m, along, f_near, span):
    """Dar küçəni f_near yaxınlığında ən ensiz yerdə kəsir."""
    best = None
    for i in range(-10, 11):
        f = f_near + span * i / 10.0
        p, d = along(f)
        for deg in (0, 10, -10, 20, -20, 30, -30):
            a0 = math.atan2(d.x, -d.y) + math.radians(deg)
            r = _runs(G, m, p, Vector((math.cos(a0), math.sin(a0))), 14.0)
            if r is None or not r[2]:
                continue
            c = sum((a - b).length for a, b in r[2]) + 0.6 * len(r[2])
            if best is None or c < best[0]:
                best = (c, f, r)
    if best is None:
        a, b = G.cut_line(*along(f_near), m)
        return f_near, [(a, b, True)], G.apply_cut(m, a, b), False
    _, f, (a, b, runs) = best
    return f, [(x, y, k == 0) for k, (x, y) in enumerate(runs)], G.apply_cut(m, a, b), True


def play_region(G, walk, route_pts_xy, radius, rect_px=None, extra=()):
    """Oynanan sahə: marşruta `radius` m-dən yaxın, gedilə bilən piksellər (dəhliz). route_pts_xy: [(x, y)].
    Qaytarır: (region bool[H, W], exits [((x0, y0), (x1, y1))]) - exits = dəhlizin kənarında küçə/meydan çıxışları
    (hasar qoyulmalı yerlər)."""
    H, W = walk.shape
    im = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(im)
    pts = [((x - G.ox) / G.res, (G.oy - y) / G.res) for x, y in route_pts_xy]
    r = radius / G.res
    dr.line(pts, fill=255, width=int(2 * r))
    for x, y in pts:
        dr.ellipse([x - r, y - r, x + r, y + r], fill=255)
    for pl, r2 in extra:                                        # dairəvi yollar: daha ensiz zolaq
        q = [((x - G.ox) / G.res, (G.oy - y) / G.res) for x, y in pl]; rr = r2 / G.res
        dr.line(q, fill=255, width=int(2 * rr))
        for x, y in q:
            dr.ellipse([x - rr, y - rr, x + rr, y + rr], fill=255)
    corr = np.asarray(im) > 0
    if rect_px is not None:
        x0, y0, x1, y1 = rect_px
        rm = np.zeros_like(corr); rm[y0:y1, x0:x1] = True
        corr &= rm
    region = corr & walk
    # marşrutla əlaqəsi olmayan adacıqları at
    lab, n = ndimage.label(region)
    keep = set()
    for x, y in pts[::3] + pts[-1:]:
        xi, yi = int(x), int(y)
        if 0 <= xi < W and 0 <= yi < H and lab[yi, xi]:
            keep.add(int(lab[yi, xi]))
    region = np.isin(lab, list(keep)) if keep else region
    # çıxışlar: gedilə bilən, dəhliz kənarındakı (2 piksellik zolaq) piksellər
    band = corr & ~ndimage.binary_erosion(corr, iterations=3)
    ex = band & walk & ndimage.binary_dilation(region, iterations=2)
    elab, en = ndimage.label(ex, structure=np.ones((3, 3), bool))
    exits = []
    for k in range(1, en + 1):
        ys, xs = np.nonzero(elab == k)
        if len(xs) < 3:
            continue
        P = np.stack([G.ox + (xs + 0.5) * G.res, G.oy - (ys + 0.5) * G.res], 1)
        c = P.mean(0)
        u, s, vt = np.linalg.svd(P - c, full_matrices=False)
        ax = vt[0]
        proj = (P - c) @ ax
        a = c + ax * (proj.min() - 0.6); b = c + ax * (proj.max() + 0.6)
        exits.append((tuple(a), tuple(b)))
    return region, exits
