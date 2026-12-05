"""
OSM-də çəkilməmiş binalar: Microsoft Global ML Building Footprints (ODbL) konturları ilə doldurma.
bpy-siz (numpy + PIL + scipy) - xəritə qurucuları və lokal plan skriptləri eyni kodu işlədir.

1) MS konturu OSM binası ilə üst-üstə düşmürsə (və küçəyə/parka girmirsə) - konturun özü bina olur.
2) Qismən üst-üstə düşənlər (ML bəzən bir neçə evi bir ləkə kimi tapır): OSM binaları, küçələr, açıq yerlər
   çıxılır, qalan sahə ən yaxın küçəyə paralel 5-9 m enli sahələrə (evlərə) bölünür.
Marşrut dəhlizinə (route_dist < min_route) düşən hissələr atılır - planlaşdırılmış yol bağlanmasın.
"""
import json, math, random
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage


def load(path, ll2local):
    """GeoJSON -> [[(x, y), ...], ...] lokal metrlə."""
    out = []
    try:
        fc = json.load(open(path, encoding="utf-8"))
    except (OSError, ValueError):
        return out
    for f in fc.get("features", []):
        g = f.get("geometry") or {}
        rings = []
        if g.get("type") == "Polygon":
            rings = (g.get("coordinates") or [])[:1]
        elif g.get("type") == "MultiPolygon":
            rings = [p[0] for p in g.get("coordinates") or [] if p]
        for ring in rings:
            pts = [ll2local(la, lo) for lo, la in ring]
            if len(pts) >= 4 and pts[0] == pts[-1]:
                pts = pts[:-1]
            if len(pts) >= 3:
                out.append(pts)
    return out


def _area(pts):
    return 0.5 * abs(sum(pts[i - 1][0] * pts[i][1] - pts[i][0] * pts[i - 1][1] for i in range(len(pts))))


def _simplify(pts, eps=0.6):
    """Ramer-Douglas-Peucker (qapalı kontur)."""
    if len(pts) <= 4:
        return pts

    def rdp(seq):
        if len(seq) < 3:
            return seq
        a, b = np.array(seq[0]), np.array(seq[-1])
        ab = b - a; L = np.hypot(*ab) or 1e-9
        d = [abs(ab[0] * (p[1] - a[1]) - ab[1] * (p[0] - a[0])) / L for p in seq[1:-1]]
        i = int(np.argmax(d))
        if d[i] > eps:
            return rdp(seq[:i + 2])[:-1] + rdp(seq[i + 1:])
        return [seq[0], seq[-1]]
    k = max(range(len(pts)), key=lambda i: (pts[i][0] - pts[0][0]) ** 2 + (pts[i][1] - pts[0][1]) ** 2)
    out = rdp(pts[:k + 1])[:-1] + rdp(pts[k:] + [pts[0]])[:-1]
    return out if len(out) >= 3 else pts


def route_mask(route_xy, shape, ox, oy, res, width):
    """Marşrut dəhlizi (hər tərəfə `width` m) rastr kimi - bina bu zolağa girməməlidir."""
    H, W = shape
    im = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(im)
    pts = [((x - ox) / res, (oy - y) / res) for x, y in route_xy]
    r = width / res
    dr.line(pts, fill=255, width=max(1, int(2 * r)))
    for x, y in pts:
        dr.ellipse([x - r, y - r, x + r, y + r], fill=255)
    return np.asarray(im) > 0


def compute(ms_polys, occ, street, open_, ox, oy, res, keep_fn, segs, route_m=None, seed=7):
    """occ/street/open_/route_m: bool[H, W]; (ox, oy) sol-yuxarı künc; segs: küçə seqmentləri [((x0,y0),(x1,y1))].
    route_m: marşrut dəhlizi (route_mask) - ona toxunan konturlar/sahələr atılır.
    Qaytarır: [(pts, kind)] - kind "ms" (MS konturu) və ya "lot" (bölünmüş sahə)."""
    H, W = occ.shape
    if route_m is None:
        route_m = np.zeros_like(occ)

    def topx(p):
        return ((p[0] - ox) / res, (oy - p[1]) / res)

    occ_d = ndimage.binary_dilation(occ, iterations=3)                 # OSM binası + 1.5 m
    street_d = ndimage.binary_dilation(street, iterations=1)
    out = []
    partial = Image.new("L", (W, H), 0); pd = ImageDraw.Draw(partial)
    for poly in ms_polys:
        if not keep_fn(sum(p[0] for p in poly) / len(poly), sum(p[1] for p in poly) / len(poly)):
            continue
        im = Image.new("L", (W, H), 0); ImageDraw.Draw(im).polygon([topx(p) for p in poly], fill=255)
        m = np.asarray(im) > 0
        n = int(m.sum())
        if n < 40:                                                     # < 10 m²
            continue
        f_occ = (m & occ).sum() / n; f_st = (m & street).sum() / n; f_open = (m & open_).sum() / n
        near_route = bool((m & route_m).any())
        if f_occ < 0.05 and f_st < 0.08 and f_open < 0.1 and not near_route:
            out.append((_simplify(poly), "ms"))
            continue
        if f_occ > 0.85:                                                # OSM-də artıq var
            continue
        pd.polygon([topx(p) for p in poly], fill=255)
    gap = (np.asarray(partial) > 0) & ~occ_d & ~street_d & ~open_ & ~route_m
    gap = ndimage.binary_opening(gap, iterations=3)
    lab, nlab = ndimage.label(gap)
    rnd = random.Random(seed)
    for k in range(1, nlab + 1):
        ys, xs = np.nonzero(lab == k)
        if len(xs) * res * res < 22:
            continue
        P = np.stack([ox + (xs + 0.5) * res, oy - (ys + 0.5) * res], 1)
        cen = P.mean(0)
        if not keep_fn(*cen):
            continue
        t = _street_dir(cen, segs); n_ = np.array((-t[1], t[0]))
        U = (P - cen) @ t; V = (P - cen) @ n_
        u = U.min()
        while u < U.max() - 1.5:
            w = rnd.uniform(5.0, 9.0)
            sel = (U >= u) & (U < u + w)
            if sel.sum() * res * res >= 14:
                v0, v1 = np.percentile(V[sel], 3), np.percentile(V[sel], 97)
                u0, u1 = max(u, U[sel].min()), min(u + w, U[sel].max() + res)
                if v1 - v0 >= 3.0 and u1 - u0 >= 3.0:
                    rect = [tuple(cen + t * uu + n_ * vv) for uu, vv in ((u0, v0), (u1, v0), (u1, v1), (u0, v1))]
                    rim = Image.new("L", (W, H), 0); ImageDraw.Draw(rim).polygon([topx(p) for p in rect], fill=255)
                    if not (np.asarray(rim) > 0)[route_m].any():
                        out.append(([(float(x), float(y)) for x, y in rect], "lot"))
            u += w
    return out


def _street_dir(c, segs):
    best, bd = np.array((1.0, 0.0)), 1e18
    for a, b in segs:
        a = np.asarray(a, float); b = np.asarray(b, float)
        d = b - a; L2 = float(d @ d)
        if L2 < 0.01:
            continue
        t = max(0.0, min(1.0, float((c - a) @ d) / L2)); q = a + d * t
        dd = float(((q - c) ** 2).sum())
        if dd < bd:
            bd, best = dd, d / math.sqrt(L2)
    return best
