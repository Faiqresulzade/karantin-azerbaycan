"""
Baku Quarantine - İçərişəhər MVP xəritəsi (OSM -> Blender -> FBX).
İstifadə: python3 build_map.py <icherisheher.osm>
Nəticə:  Assets/Models/Maps/Icherisheher_MVP.fbx, tools/blender/Icherisheher_MVP.blend, preview/map_*.png
"""
import sys, os, math, random
import xml.etree.ElementTree as ET
sys.path.insert(0, os.path.dirname(__file__))
import bpy, bmesh
from mathutils import Vector, Matrix
from bq_lib import *
import build_props as P
from buildings import build_building_lods
import icheri_kit as K
import asset_place as AP

random.seed(7)
OSM = sys.argv[1]

# Fallback koordinatlar (OSM-də ad tapılmazsa)
MAIDEN_FALLBACK = (40.36611, 49.83722)
GATES_FALLBACK = (40.3687644, 49.8362943)  # OSM node 4827120023 "Qoşa Qala Qapısı" (historic=castle)
MARGIN_X, MARGIN_Y = 55.0, 30.0            # şərq-qərb / şimal-cənub əlavə sahə (m)
CHUNK = 50.0           # birləşdirmə bloku (m) - occlusion culling üçün
FLOOR_H = 3.3

# ------------------------------------------------------------------ OSM oxu
root = ET.parse(OSM).getroot()
nodes = {n.get("id"): (float(n.get("lat")), float(n.get("lon")), {t.get("k"): t.get("v") for t in n.findall("tag")})
         for n in root.findall("node")}
ways = []
for w in root.findall("way"):
    refs = [nd.get("ref") for nd in w.findall("nd") if nd.get("ref") in nodes]
    tags = {t.get("k"): t.get("v") for t in w.findall("tag")}
    if len(refs) >= 2:
        ways.append((w.get("id"), refs, tags))
way_by_id = {w[0]: w for w in ways}
# multipolygon binaların "outer" hissələri
for r in root.findall("relation"):
    tags = {t.get("k"): t.get("v") for t in r.findall("tag")}
    area_rel = tags.get("type") == "multipolygon" and (tags.get("leisure") in ("park", "garden") or tags.get("landuse") in ("grass", "forest")
                                                      or tags.get("historic") in ("castle", "archaeological_site") or "area:highway" in tags)
    if "building" in tags or area_rel:
        for m in r.findall("member"):
            if m.get("type") == "way" and m.get("role") == "outer" and m.get("ref") in way_by_id:
                wid, refs, wt = way_by_id[m.get("ref")]
                ways.append((wid + "_r", refs, {**tags, **wt} if "building" in tags else {**wt, **tags}))


def find_named(keys):
    # əvvəlcə tarixi abidə kimi işarələnmiş node/way (məs. avtobus dayanağı eyni adı daşıya bilər)
    for nid, (la, lo, tags) in nodes.items():
        nm = (tags.get("name", "") + " " + tags.get("name:az", "") + " " + tags.get("name:en", "")).lower()
        if "historic" in tags and any(k in nm for k in keys):
            return (la, lo), None
    for wid, refs, tags in ways:
        nm = (tags.get("name", "") + " " + tags.get("name:az", "") + " " + tags.get("name:en", "")).lower()
        if any(k in nm for k in keys):
            la = sum(nodes[r][0] for r in refs) / len(refs); lo = sum(nodes[r][1] for r in refs) / len(refs)
            return (la, lo), wid
    for nid, (la, lo, tags) in nodes.items():
        nm = (tags.get("name", "") + " " + tags.get("name:az", "") + " " + tags.get("name:en", "")).lower()
        if any(k in nm for k in keys):
            return (la, lo), None
    return None, None


maiden_ll, maiden_wid = find_named(["qız qalası", "qiz qalasi", "maiden tower"])
gates_ll, _ = find_named(["qoşa qala", "qosha qala", "double gate", "şamaxı qapı", "shamakhi gate"])
maiden_ll = maiden_ll or MAIDEN_FALLBACK
gates_ll = gates_ll or GATES_FALLBACK
print("Qız Qalası:", maiden_ll, "| Qoşa Qala:", gates_ll)

LAT0 = (maiden_ll[0] + gates_ll[0]) / 2; LON0 = (maiden_ll[1] + gates_ll[1]) / 2
KX = 111320 * math.cos(math.radians(LAT0)); KY = 110540


def xy(nid):
    la, lo, _ = nodes[nid]
    return Vector(((lo - LON0) * KX, (la - LAT0) * KY))


def ll2xy(ll):
    return Vector(((ll[1] - LON0) * KX, (ll[0] - LAT0) * KY))


M_XY, G_XY = ll2xy(maiden_ll), ll2xy(gates_ll)
XMIN = min(M_XY.x, G_XY.x) - MARGIN_X; XMAX = max(M_XY.x, G_XY.x) + MARGIN_X
YMIN = min(M_XY.y, G_XY.y) - MARGIN_Y; YMAX = max(M_XY.y, G_XY.y) + MARGIN_Y
print(f"Sahə: {XMAX - XMIN:.0f} m x {YMAX - YMIN:.0f} m")


def inside(p, pad=0.0):
    return XMIN - pad <= p.x <= XMAX + pad and YMIN - pad <= p.y <= YMAX + pad


def poly_area(pts):
    return 0.5 * sum(pts[i].x * pts[i - 1].y - pts[i - 1].x * pts[i].y for i in range(len(pts)))


reset_scene()
static_objs = []      # sonra chunk-lara birləşdiriləcək
markers = []          # Unity üçün Empty-lər


def empty(name, loc, size=1.0, shape='PLAIN_AXES'):
    e = bpy.data.objects.new(name, None)
    e.location = (loc[0], loc[1], loc[2] if len(loc) > 2 else 0)
    e.empty_display_type = shape; e.empty_display_size = size
    bpy.context.scene.collection.objects.link(e); markers.append(e)
    return e


AP.init(ROOT, empty, lamp_kind="lamp_old")



# ------------------------------------------------------------------ İlkin marşrut (dəhliz üçün): Qoşa Qala -> Qız Qalası
import heapq as _hq
def _early_route():
    walkset = {"footway", "pedestrian", "steps", "service", "residential", "living_street", "path", "unclassified", "tertiary", "secondary"}
    g = {}
    for wid, refs, tags in ways:
        if tags.get("highway") not in walkset: continue
        for i in range(len(refs) - 1):
            a, b = refs[i], refs[i + 1]
            if not (inside(xy(a), 15) or inside(xy(b), 15)):      # son marşrutla eyni qraf (road_segments)
                continue
            L = (xy(a) - xy(b)).length
            g.setdefault(a, []).append((b, L)); g.setdefault(b, []).append((a, L))
    s_ = min(g, key=lambda n: (xy(n) - G_XY).length); t_ = min(g, key=lambda n: (xy(n) - M_XY).length)
    dist_ = {s_: 0.0}; prev_ = {}; pq = [(0.0, s_)]
    while pq:
        d, u = _hq.heappop(pq)
        if u == t_: break
        if d > dist_.get(u, 1e18): continue
        for v, w in g[u]:
            if d + w < dist_.get(v, 1e18): dist_[v] = d + w; prev_[v] = u; _hq.heappush(pq, (d + w, v))
    ids = [t_]
    while ids[-1] != s_ and ids[-1] in prev_: ids.append(prev_[ids[-1]])
    return [G_XY] + [xy(n) for n in reversed(ids)] + [M_XY]

ROUTE0 = _early_route()
_R0_CUM = [0.0]
for _i in range(1, len(ROUTE0)):
    _R0_CUM.append(_R0_CUM[-1] + (ROUTE0[_i] - ROUTE0[_i - 1]).length)

# ---- dairəvi yollar (klassik "loop"): marşrutdan ayrılıb qayıdan REAL küçələr. Hər biri marşrutla birlikdə dövrə yaradır,
#      pullu keçidlərin arxasında ayrıca zona (4) olur. via = lokal koordinatlar (m), ən yaxın OSM düyünlərinə bağlanır.
LOOP_VIA = [
    [(-21.7, 46.0), (-36.0, -54.5), (-58.5, -92.0), (-53.0, -125.0), (1.5, -99.0)],    # 0: qərb küçəsi (Xan sarayının altı) -> Qız Qalası meydanı
    [(-44.0, -66.5), (-9.0, -60.0), (25.0, -41.0)],                                    # 1: qərb küçəsindən marşruta qayıdan köndələn küçə
]
LOOP_R = 10.0            # dairəvi yolun oynanan yarımeni (m)


def _loops():
    walkset = {"footway", "pedestrian", "steps", "service", "residential", "living_street", "path", "unclassified", "tertiary", "secondary"}
    g = {}
    for wid, refs, tags in ways:
        if tags.get("highway") not in walkset: continue
        for a, b in zip(refs[:-1], refs[1:]):
            if not (inside(xy(a), 5) and inside(xy(b), 5)): continue
            L = (xy(a) - xy(b)).length
            g.setdefault(a, []).append((b, L)); g.setdefault(b, []).append((a, L))
    out = []
    for via in LOOP_VIA:
        ids = [min(g, key=lambda n: (xy(n) - Vector(v)).length) for v in via]
        full = [ids[0]]
        for s_, t_ in zip(ids[:-1], ids[1:]):
            dist_ = {s_: 0.0}; prev_ = {}; pq = [(0.0, s_)]
            while pq:
                d, u = _hq.heappop(pq)
                if u == t_: break
                if d > dist_.get(u, 1e18): continue
                for v, w in g[u]:
                    if d + w < dist_.get(v, 1e18): dist_[v] = d + w; prev_[v] = u; _hq.heappush(pq, (d + w, v))
            seg = [t_]
            while seg[-1] != s_: seg.append(prev_[seg[-1]])
            full += list(reversed(seg))[1:]
        out.append([xy(n) for n in full])
    return out


LOOPS = _loops()
for _k, _lp in enumerate(LOOPS):
    print(f"Dairəvi yol {_k}: {len(_lp)} nöqtə, {sum((_lp[i] - _lp[i - 1]).length for i in range(1, len(_lp))):.0f} m")


def poly_dist(p, pts):
    best = 1e9
    for i in range(1, len(pts)):
        a, b = pts[i - 1], pts[i]; d = b - a; L2 = d.length_squared or 1e-9
        t = max(0.0, min(1.0, (p - a).dot(d) / L2)); best = min(best, (a + d * t - p).length)
    return best


def loop_dist(p):
    return min(poly_dist(p, lp) for lp in LOOPS) if LOOPS else 1e9


ROUTE_CLR = 1.45         # bina konturu marşrut xəttinə bundan yaxın ola bilməz (OSM konturları dar keçidləri bağlayır)


def _route_clear(pts):
    """Marşruta 1.45 m-dən yaxın təpələri kənara itələyir (keçid ~2.9 m qalır). Başlanğıc qapısı və qala ətrafı istisna."""
    out = []; moved = 0
    for v in pts:
        best = None
        for i in range(1, len(ROUTE0)):
            a, b = ROUTE0[i - 1], ROUTE0[i]; d = b - a; L2 = d.length_squared or 1e-9
            t = max(0.0, min(1.0, (v - a).dot(d) / L2))
            q = a + d * t; dd = (v - q).length
            if best is None or dd < best[0]:
                best = (dd, q, _R0_CUM[i - 1] + (_R0_CUM[i] - _R0_CUM[i - 1]) * t)
        dd, q, s_ = best
        if 0.15 < dd < ROUTE_CLR and 12.0 < s_ < _R0_CUM[-1] - 20.0:
            v = q + (v - q).normalized() * ROUTE_CLR; moved += 1
        for lp in LOOPS:                                   # dairəvi yollar da eyni qaydada açıq qalır
            for i in range(1, len(lp)):
                a, b = lp[i - 1], lp[i]; d = b - a; L2 = d.length_squared or 1e-9
                q = a + d * max(0.0, min(1.0, (v - a).dot(d) / L2)); dd = (v - q).length
                if 0.15 < dd < ROUTE_CLR:
                    v = q + (v - q).normalized() * ROUTE_CLR; moved += 1
        out.append(v)
    return out, moved


_clr_moved = 0
CORRIDOR = 22.0          # marşrutdan bu məsafəyə qədər detallı binalar; o yana arxa fon siluetləri


def route0_dist(p):
    best = 1e9
    for i in range(1, len(ROUTE0)):
        a, b = ROUTE0[i - 1], ROUTE0[i]; d = b - a; L2 = d.length_squared or 1e-9
        t = max(0.0, min(1.0, (p - a).dot(d) / L2)); best = min(best, (a + d * t - p).length)
    return best


def route0_at(f):
    cum = [0.0]
    for i in range(1, len(ROUTE0)): cum.append(cum[-1] + (ROUTE0[i] - ROUTE0[i - 1]).length)
    s = f * cum[-1]
    for i in range(1, len(ROUTE0)):
        if cum[i] >= s:
            t = (s - cum[i - 1]) / max(1e-6, cum[i] - cum[i - 1])
            return ROUTE0[i - 1].lerp(ROUTE0[i], t), (ROUTE0[i] - ROUTE0[i - 1]).normalized()
    return ROUTE0[-1], (ROUTE0[-1] - ROUTE0[-2]).normalized()


# Qoşa Qala qapısı zonası: qüllələr + keçid boş qalmalıdır (içəridə bina keçidi bağlamasın)
_GD0 = (route0_at(0.04)[0] - G_XY).normalized(); _GT0 = Vector((_GD0.y, -_GD0.x))
GATE_ZONE = [G_XY + _GD0 * a + _GT0 * b for a, b in ((-7, -14), (-7, 14), (7, 14), (7, 5), (20, 5), (20, -5), (7, -5), (7, -14))]


def in_gate_zone(p):
    q = p - G_XY; s_ = q.dot(_GD0); t_ = q.dot(_GT0)
    return (abs(s_) < 7 and abs(t_) < 14) or (0 <= s_ < 20 and abs(t_) < 5)


print(f"İlkin marşrut: {len(ROUTE0)} nöqtə")

# ------------------------------------------------------------------ Binalar: yalnız real OSM konturları (kub doldurma YOXDUR)
# Hər bina OSM-dəki real konturla qurulur; üslub İçərişəhər poliqonuna (qala divarlarının içi) və spec faylına görə.
# OSM-də olmayan evlər üçün (varsa) Microsoft ML bina konturları (ODbL) küçəyə paralel sahələrə bölünür.
# Bina olmayan küçə kənarları: real açıq yer (park, meydan) deyilsə - həyət divarı (İçərişəhərə xas kor daş divar + taxta darvaza).
import json
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage
import facades as FA
import vegetation as VG

lod_objs = []         # (Bld_x_LOD0, LOD1, LOD2)
collapsed_pts = []
collapsed = []        # uçmuş binalar (mərkəz, dam hündürlüyü) - tüstü sütunları üçün
extra_polys = []      # həyət divarları, xarabalıq hasarları - yerləşdirmə yoxlaması üçün maneələr
BACK = 75.0           # oynanan sahədən kənar fon binaları (sadələşdirilmiş fasad, oyunçu çata bilmir)

SPECS = {}
_sp = os.path.join(os.path.dirname(os.path.abspath(__file__)), "maps", "icherisheher_specs.json")
if os.path.exists(_sp):
    SPECS = {k: v for k, v in json.load(open(_sp, encoding="utf-8")).items() if not k.startswith("_")}


def _inpoly(q, poly):
    ins = False
    for k in range(len(poly)):
        a_, b_ = poly[k], poly[k - 1]
        if (a_.y > q.y) != (b_.y > q.y) and q.x < (b_.x - a_.x) * (q.y - a_.y) / (b_.y - a_.y + 1e-12) + a_.x:
            ins = not ins
    return ins


OLD_POLY = None
for wid, refs, tags in ways:
    nm_ = tags.get("name", "") + " " + tags.get("name:en", "")
    if tags.get("place") in ("neighbourhood", "quarter", "suburb") and refs[0] == refs[-1] and \
            any(k in nm_ for k in ("Şəhər", "Sheher", "Icheri", "Old City")):
        OLD_POLY = [xy(r) for r in refs[:-1]]
        break
print("İçərişəhər poliqonu:", "var" if OLD_POLY else "yoxdur (hamısı köhnə şəhər sayılır)")

blds = []
dup_skipped = 0
for wid, refs, tags in ways:
    is_part = "building:part" in tags and "building" not in tags
    if ("building" not in tags and not is_part) or refs[0] != refs[-1] or tags.get("building") == "construction":
        continue
    base_id = wid.split("_")[0]
    if base_id == maiden_wid:
        continue
    pts = [xy(r) for r in refs[:-1]]
    if len(pts) < 3:
        continue
    pts, _mv = _route_clear(pts); _clr_moved += _mv
    c = sum(pts, Vector((0.0, 0.0))) / len(pts)
    A = abs(poly_area(pts))
    if A < 6 or not inside(c, BACK) or (c - M_XY).length < 10:
        continue
    if in_gate_zone(c) or any(in_gate_zone(q) for q in pts):
        continue
    if not is_part and any(_inpoly(c, b["pts"]) or _inpoly(b["c"], pts) for b in blds if not b["part"]):
        dup_skipped += 1
        continue
    old = OLD_POLY is None or _inpoly(c, OLD_POLY)
    R0 = random.Random(int(base_id) if base_id.isdigit() else abs(hash(base_id)) % 99991)
    if tags.get("height", "").replace(".", "", 1).isdigit():
        lv = max(1, int(round(float(tags["height"]) / FLOOR_H)))
    elif tags.get("building:levels", "").isdigit():
        lv = int(tags["building:levels"])
    elif old:
        lv = 1 if A < 45 else R0.choices([1, 2, 3], [0.18, 0.6, 0.22])[0]
    else:
        lv = R0.choice([3, 4, 4, 5])
    blds.append(dict(id=base_id, pts=pts, c=c, A=A, lv=min(lv, 16), old=old, part=is_part, tags=tags,
                     canopy=tags.get("building") == "roof" or tags.get("amenity") == "shelter",
                     far=not any(inside(q, 2.0) for q in pts) or (route0_dist(c) > 48 and min(loop_dist(q) for q in pts) > 9), gap=False))
print("OSM binaları:", len(blds), "| təkrar atıldı:", dup_skipped, "| marşrutdan itələnən təpə:", _clr_moved)

# ---- rasterlər (0.5 m): binalar, küçələr, real açıq yerlər
RES = 0.5
EX = BACK + 12
OX, OY = XMIN - EX, YMAX + EX
RW, RH = int((XMAX - XMIN + 2 * EX) / RES) + 1, int((YMAX - YMIN + 2 * EX) / RES) + 1


def px(p):
    return ((p.x - OX) / RES, (OY - p.y) / RES)


def ipx(p):
    x, y = px(p)
    return int(x), int(y)


def mask():
    im = Image.new("L", (RW, RH), 0)
    return im, ImageDraw.Draw(im)


def at(arr, p):
    x, y = ipx(p)
    return 0 <= x < RW and 0 <= y < RH and bool(arr[y, x])


STREET_W = {"trunk": 16, "primary": 14, "secondary": 11, "tertiary": 9, "residential": 5.5, "service": 5,
            "pedestrian": 5, "living_street": 5, "unclassified": 6}
occ_im, occ_d = mask(); street_im, street_d = mask(); open_im, open_d = mask()
green_polys = []      # (pts, tags): ot + ağac
site_polys = []       # (pts, tags): tarixi kompleks (Xan sarayı) - hasar divarı
for b in blds:
    if not b["canopy"]:
        occ_d.polygon([px(q) for q in b["pts"]], fill=255)
for wid, refs, tags in ways:
    hw = tags.get("highway")
    pts = [xy(r) for r in refs]
    if hw and not (tags.get("area") == "yes" and refs[0] == refs[-1]):
        street_d.line([px(q) for q in pts], fill=255, width=max(1, int(STREET_W.get(hw, 3.2) / RES)))
    if refs[0] != refs[-1] or len(refs) < 4 or "building" in tags or tags.get("place") in ("neighbourhood", "quarter", "suburb", "city"):
        continue
    poly = pts[:-1]
    is_green = tags.get("leisure") in ("park", "garden") or tags.get("landuse") in ("grass", "forest", "flowerbed") \
        or tags.get("natural") in ("wood", "scrub", "grassland")
    is_open = is_green or tags.get("leisure") == "playground" or tags.get("amenity") == "parking" \
        or tags.get("historic") in ("castle", "archaeological_site") or "area:highway" in tags \
        or (hw in ("pedestrian", "footway") and tags.get("area") == "yes") or tags.get("place") == "square"
    if is_open:
        open_d.polygon([px(q) for q in poly], fill=255)
    if is_green and any(inside(q, BACK) for q in poly):
        green_polys.append((poly, tags))
    if tags.get("historic") == "castle" and tags.get("name") and any(inside(q, 5) for q in poly):
        site_polys.append((poly, tags))
STREET = np.asarray(street_im) > 0
OPEN = np.asarray(open_im) > 0
print("Parklar/bağlar:", len(green_polys), "| tarixi komplekslər:", [t.get("name") for _, t in site_polys])

# ---- Microsoft ML bina konturları (data/<ad>_ms.geojson, ODbL): OSM-də olmayan evlər (bax msgaps.py)
import msgaps
ms_path = os.path.splitext(OSM)[0] + "_ms.geojson"
gap_lots = 0
if os.path.exists(ms_path):
    _segs = []
    for wid, refs, tags in ways:
        if tags.get("highway"):
            _pp = [xy(r) for r in refs]
            _segs += [((a_.x, a_.y), (b_.x, b_.y)) for a_, b_ in zip(_pp[:-1], _pp[1:])]
    _ms = msgaps.load(ms_path, lambda la, lo: tuple(ll2xy((la, lo))))
    _rm = msgaps.route_mask([(q.x, q.y) for q in ROUTE0], STREET.shape, OX, OY, RES, 3.0)
    for lp_ in LOOPS:
        _rm = _rm | msgaps.route_mask([(q.x, q.y) for q in lp_], STREET.shape, OX, OY, RES, 2.2)
    _out = msgaps.compute(_ms, np.asarray(occ_im) > 0, STREET, OPEN, OX, OY, RES,
                          lambda x, y: inside(Vector((x, y)), BACK), _segs, _rm)
    _spec_polys = [(b["pts"], SPECS.get(b["id"]) or SPECS.get("name:" + b["tags"].get("name", ""))) for b in blds]
    _spec_polys = [(p_, o_) for p_, o_ in _spec_polys if o_]
    for k_, (pp_, kind_) in enumerate(_out):
        pts = [Vector(q) for q in pp_]
        cc = sum(pts, Vector((0.0, 0.0))) / len(pts)
        if in_gate_zone(cc) or (cc - M_XY).length < 12 or any(in_gate_zone(q) for q in pts):
            continue
        ov_ = None
        for sp_pts, o_ in _spec_polys:                         # abidəyə bitişik (məs. karvansaranın həyəti) - onun üslubu
            if _inpoly(cc, sp_pts) or min(FA._edge_dist(q, sp_pts) for q in pts) < 2.0:
                ov_ = {kk: vv for kk, vv in o_.items() if kk != "landmark"}
                break
        Rk = random.Random(k_ * 13 + 1)
        blds.append(dict(id=f"ms{k_}", pts=pts, c=cc, A=abs(poly_area(pts)), lv=Rk.choices([1, 2, 3], [0.25, 0.55, 0.2])[0],
                         old=OLD_POLY is None or _inpoly(cc, OLD_POLY), part=False, tags={"building": "yes"}, canopy=False,
                         far=not any(inside(q, 2.0) for q in pts) or (route0_dist(cc) > 48 and min(loop_dist(q) for q in pts) > 9), gap=True, ov=ov_))
        occ_d.polygon([px(q) for q in pts], fill=255)
        gap_lots += 1
    print(f"MS konturları: {len(_ms)}, əlavə binalar: {gap_lots} (birbaşa {sum(1 for o in _out if o[1] == 'ms')}, sahə {sum(1 for o in _out if o[1] == 'lot')})")
else:
    print("MS kontur faylı yoxdur:", os.path.basename(ms_path))
OCC = np.asarray(occ_im) > 0


def is_hidden(p):
    """Divarın 1 m çölündə başqa bina varsa - görünməz divar (pəncərə/detal lazım deyil)."""
    return at(OCC, p)


# ---- binaları qur
interior_s = []
style_count = {}
bld_idx = 0
buildings = []        # (pts, H, c): oynanan sahəyə toxunan binalar - yerləşdirmə/dekor üçün
landmarks = {}
layout_blds = []      # (pts, üslub) - preview/map_layout.png üçün
for b in blds:
    if b["canopy"]:
        lod_objs.append(FA.build_canopy(b["pts"], bld_idx)); bld_idx += 1
        continue
    ov = b.get("ov") or SPECS.get(b["id"]) or SPECS.get("name:" + b["tags"].get("name", ""))
    if ov and "style" in ov:
        style = ov["style"]
    elif b["old"]:
        style = FA.default_style(b["tags"], b["lv"], b["A"], "icherisheher")
    else:
        style = "oilboom" if b["lv"] <= 5 else "stalin"
    R_ = random.Random(bld_idx * 31 + 7)
    spec = FA.make_spec(style, (ov or {}).get("floors", b["lv"]), R_, {k: v for k, v in (ov or {}).items() if k not in ("style", "floors", "landmark")})
    rd_ = R_.random()
    dmg = 0 if (ov or rd_ < 0.35) else (1 if rd_ < 0.82 else 2)
    # klassik kimi içəri girilən otaqlar: marşruta yaxın, bir-birindən ≥45 m aralı 4 bina (birinci mərtəbə)
    door_fn = None
    if not b["far"] and not ov and len(interior_s) < 4 and style in FA.INTERIOR_STYLES and 30 <= b["A"] <= 420:
        d_, s_ = FA.route_pos(b["c"], ROUTE0)
        if d_ <= 16 and all(abs(s_ - x) >= 45 for x in interior_s):
            door_fn = lambda q: route0_dist(q) < 12 and at(STREET, q)
    try:
        n_int = len(FA.INTERIORS)
        objs_, H_ = FA.build(b["pts"], spec, bld_idx, is_hidden, dmg, detail="far" if b["far"] else "full",
                             front_fn=lambda q: at(STREET, q), interior=door_fn)
        if len(FA.INTERIORS) > n_int:
            interior_s.append(FA.route_pos(b["c"], ROUTE0)[1])
    except Exception as e:                                       # bir binanın xətası xəritəni dayandırmasın
        import traceback; traceback.print_exc()
        print("!!! fasad xətası", b["id"], style, e)
        bld_idx += 1
        continue
    lod_objs.append(objs_)
    style_count[style] = style_count.get(style, 0) + 1
    layout_blds.append((b["pts"], style))
    if ov and ov.get("landmark"):
        landmarks[ov["landmark"]] = b["c"]
    if any(inside(q, 3.0) for q in b["pts"]):
        buildings.append((b["pts"], H_, b["c"]))
        if dmg == 2 and spec["floors"] >= 3 and not b["far"]:
            collapsed.append((b["c"], H_)); collapsed_pts.append(b["pts"])
    bld_idx += 1
print("Binalar:", bld_idx, "| üslublar:", style_count, "| landmark:", list(landmarks))
for k, it in enumerate(FA.INTERIORS):                       # otaq: tavanda lampa, kadr üçün marker
    cx, cy = it["center"]
    empty(f"LampLight_int{k}", (cx, cy, it["h"] - 0.35), 0.3, 'SPHERE')
    ox, oy = it["out"]
    empty(f"Interior_{k}", (it["door"][0] + ox * 2.2, it["door"][1] + oy * 2.2, 1.6), 0.5, 'CUBE')
print("İçəri girilən otaqlar:", len(FA.INTERIORS))

# ---- həyət divarları: küçə kənarında bina/açıq yer yoxdursa, arxada isə ev varsa (həyət)
ROUTE_KEEP = msgaps.route_mask([(q.x, q.y) for q in ROUTE0], STREET.shape, OX, OY, RES, 2.5)   # marşrut heç vaxt bağlanmamalıdır
for lp_ in LOOPS:
    ROUTE_KEEP = ROUTE_KEEP | msgaps.route_mask([(q.x, q.y) for q in lp_], STREET.shape, OX, OY, RES, 2.0)
yard_bm = bmesh.new()
YMATS = ["M_LimestoneWarm", "M_TrimStone", "M_WoodPainted", "M_Limestone"]
WALKW = {"footway", "pedestrian", "steps", "living_street", "residential", "path", "service", "unclassified"}
yard_runs = 0
for wid, refs, tags in ways:
    hw = tags.get("highway")
    if hw not in WALKW:
        continue
    PW = [xy(r) for r in refs]
    hwid = STREET_W.get(hw, 3.2) / 2
    for i in range(len(PW) - 1):
        a, b = PW[i], PW[i + 1]
        d = b - a; L = d.length
        if L < 2.0 or not (inside(a, 3) or inside(b, 3)):
            continue
        t_ = d / L; n0 = Vector((t_.y, -t_.x))
        for sg in (1, -1):
            n_ = n0 * sg
            flags = []
            s = 1.0
            while s < L - 1.0:
                base = a + t_ * s
                wp_ = base + n_ * (hwid + 0.35)
                # divarın yeri başqa küçənin (yan dalan) və ya marşrutun üstünə düşməsin
                gapf = inside(base, -1.0) and not at(STREET, wp_) and not at(STREET, wp_ + n_ * 0.6) and not at(ROUTE_KEEP, wp_)
                if gapf:
                    for off in np.arange(hwid + 0.3, hwid + 6.0, 0.5):
                        q = base + n_ * off
                        if at(OCC, q) or at(OPEN, q) or (off > hwid + 1.5 and at(STREET, q)):
                            gapf = False; break
                if gapf:                                     # arxada (6-16 m) ev varsa həyətdir, yoxsa açıq meydan
                    gapf = any(at(OCC, base + n_ * off) for off in np.arange(hwid + 6.0, hwid + 16.0, 1.0))
                flags.append((s, gapf))
                s += 1.0
            run = []
            for s, g_ in flags + [(None, False)]:
                if g_:
                    run.append(s)
                    continue
                if len(run) >= 3:
                    s0, s1 = run[0] - 0.5, run[-1] + 0.5
                    Rw = random.Random(int(s0 * 100) + i * 7 + yard_runs)
                    hgt = Rw.uniform(2.6, 3.4); off = hwid + 0.35
                    # Wall.n küçəyə baxsın: d=0 küçə üzü, d<0 həyət tərəfi
                    if sg > 0:
                        W_ = K.Wall(a + t_ * s1 + n_ * off, a + t_ * s0 + n_ * off)
                    else:
                        W_ = K.Wall(a + t_ * s0 + n_ * off, a + t_ * s1 + n_ * off)
                    door_at = W_.L / 2 + Rw.uniform(-1, 1) if W_.L >= 6.0 else -99
                    m_ = 0.0
                    while m_ < W_.L - 1e-3:
                        e_ = min(W_.L, m_ + 2.0)
                        if door_at - 0.8 < (m_ + e_) / 2 < door_at + 0.8:
                            W_.box(yard_bm, (m_ + e_) / 2, -0.25, 2.3, (e_ - m_, 0.5, hgt - 2.3), 0)   # darvaza üstü
                            W_.rect(yard_bm, m_ + 0.05, e_ - 0.05, 0.0, 2.3, 2, d=-0.18)              # taxta darvaza
                            for s_ in (m_ + 0.05, e_ - 0.05):                                         # darvaza yanları
                                W_.box(yard_bm, s_, -0.09, 0, (0.1, 0.18, 2.3), 1)
                        else:
                            W_.box(yard_bm, (m_ + e_) / 2, -0.25, 0, (e_ - m_, 0.5, hgt), 0 if Rw.random() < 0.8 else 3)
                        m_ = e_
                    W_.box(yard_bm, W_.L / 2, -0.25, hgt, (W_.L + 0.1, 0.62, 0.14), 1)                # daş qapaq
                    q0 = W_.p(0, 0, 0); q1 = W_.p(W_.L, 0, 0); q2 = W_.p(W_.L, -0.5, 0); q3 = W_.p(0, -0.5, 0)
                    extra_polys.append([Vector((q.x, q.y)) for q in (q0, q1, q2, q3)])
                    occ_d.polygon([px(Vector((q.x, q.y))) for q in (q0, q1, q2, q3)], fill=255)
                    yard_runs += 1
                run = []
if yard_bm.verts:
    yo = new_obj("YardWalls", yard_bm, YMATS); finalize(yo); static_objs.append(yo)
else:
    yard_bm.free()
print("Həyət divarları:", yard_runs)

# ---- parklar və bağlar: ot, bordür, cığırlar, ağaclar
park_bm = bmesh.new()
trunk_bms, canopy_bms = {}, {}


def chunk_key(p):
    return (int((p.x - XMIN) // CHUNK), int((p.y - YMIN) // CHUNK))


paths_in_parks = []
for wid, refs, tags in ways:
    if tags.get("highway") in ("footway", "path", "pedestrian", "steps") and not (tags.get("area") == "yes"):
        PW = [xy(r) for r in refs]
        for i in range(len(PW) - 1):
            paths_in_parks.append((PW[i], PW[i + 1]))


def path_dist(p):
    best = 1e9
    for a_, b_ in paths_in_parks:
        if abs(a_.x - p.x) > 30 and abs(b_.x - p.x) > 30:
            continue
        d_ = b_ - a_; L2 = d_.length_squared or 1e-9
        t_ = max(0.0, min(1.0, (p - a_).dot(d_) / L2)); best = min(best, (a_ + d_ * t_ - p).length)
    return best


for poly, tags in green_polys:
    PB_ = BACK + 15                                                    # dumandan kənarı çəkmirik (sahil parkı 1.5 km uzanırdı)
    pts_ = clip_poly(FA._ccw([Vector((q.x, q.y)) for q in poly]), XMIN - PB_, YMIN - PB_, XMAX + PB_, YMAX + PB_)
    if len(pts_) < 3:
        continue
    FA._cap(park_bm, pts_, 0.06, 0)                                    # ot
    for i in range(len(pts_)):                                         # daş bordür
        a_, b_ = pts_[i], pts_[(i + 1) % len(pts_)]
        if (b_ - a_).length < 0.3:
            continue
        mid = (a_ + b_) / 2
        if at(OCC, mid) or not inside(mid, PB_ - 0.5):
            continue
        W_ = K.Wall(a_, b_)
        W_.box(park_bm, W_.L / 2, 0.12, 0, (W_.L, 0.25, 0.22), 1)
for a_, b_ in paths_in_parks:                                          # park cığırları (daş döşəmə zolağı)
    m_ = (a_ + b_) / 2
    if any(_inpoly(m_, poly) for poly, _ in green_polys) and (b_ - a_).length > 0.3:
        d_ = b_ - a_
        add_box(park_bm, (d_.length + 0.6, 2.4, 0.04), loc=(m_.x, m_.y, 0.06), rot_z=math.atan2(d_.y, d_.x), mat=2)
if park_bm.verts:
    po_ = new_obj("Parks", park_bm, ["M_Grass", "M_TrimStone", "M_Cobblestone"]); finalize(po_); static_objs.append(po_)
else:
    park_bm.free()

TR = random.Random(5)
trees = []
for nid, (la, lo, tg) in nodes.items():                                # OSM-dəki real ağaclar
    if tg.get("natural") == "tree":
        p_ = ll2xy((la, lo))
        if inside(p_, BACK) and not at(OCC, p_):
            trees.append((p_, "pine" if tg.get("leaf_type") == "needleleaved" else "plane"))
for wid, refs, tags in ways:                                           # OSM ağac cərgələri (küçə ağacları)
    if tags.get("natural") == "tree_row":
        PW = [xy(r) for r in refs]
        for a_, b_ in zip(PW[:-1], PW[1:]):
            L_ = (b_ - a_).length; k_ = 0.0
            while k_ <= L_:
                p_ = a_ + (b_ - a_) * (k_ / max(L_, 1e-6))
                if inside(p_, BACK) and not at(OCC, p_) and all((p_ - t[0]).length > 4.0 for t in trees):
                    trees.append((p_, "plane"))
                k_ += 7.0
for poly, tags in green_polys:                                         # parkın qalan hissəsi: seyrək ağaclar
    xs_ = [q.x for q in poly]; ys_ = [q.y for q in poly]
    y_ = min(ys_) + 3
    while y_ < max(ys_) - 2:
        x_ = min(xs_) + 3
        while x_ < max(xs_) - 2:
            p_ = Vector((x_ + TR.uniform(-2.5, 2.5), y_ + TR.uniform(-2.5, 2.5)))
            if _inpoly(p_, poly) and not at(OCC, p_) and path_dist(p_) > 2.6 and all((p_ - t[0]).length > 5.5 for t in trees) \
                    and FA._edge_dist(p_, poly) > 1.2:
                trees.append((p_, TR.choices(["plane", "pine", "cypress"], [0.55, 0.3, 0.15])[0]))
            x_ += 8.0
        y_ += 8.0
trees = trees[:160]
n_tree_assets = 0
for p_, kind in trees:
    if AP.tree(kind, p_, TR):                     # yüksək poliqonlu xarici ağac (Unity-də yaradılır)
        n_tree_assets += 1
        extra_polys.append([p_ + Vector((math.cos(a_) * 0.35, math.sin(a_) * 0.35)) for a_ in (0, 1.57, 3.14, 4.71)])
        continue
    key = chunk_key(p_)
    tb = trunk_bms.setdefault(key, bmesh.new()); cb = canopy_bms.setdefault(key, bmesh.new())
    VG.add_tree(tb, cb, p_, kind, TR)
    extra_polys.append([p_ + Vector((math.cos(a_) * 0.35, math.sin(a_) * 0.35)) for a_ in (0, 1.57, 3.14, 4.71)])
for key, tb in trunk_bms.items():
    o_ = new_obj(f"Trunks_{key[0]}_{key[1]}", tb, VG.TRUNK_MATS); finalize(o_); static_objs.append(o_)
canopy_objs = []
for key, cb in canopy_bms.items():
    o_ = new_obj(f"Canopy_{key[0]}_{key[1]}", cb, VG.CANOPY_MATS); finalize(o_); canopy_objs.append(o_)
print("Ağaclar:", len(trees), "(OSM:", sum(1 for nid, (la, lo, tg) in nodes.items() if tg.get("natural") == "tree"), ")")

# ---- tarixi kompleks hasarı (Xan sarayı): bina olmayan kənarlar boyu 3.2 m daş divar, cığır keçən yerdə açıq
site_bm = bmesh.new()
for poly, tags in site_polys:
    pts_ = FA._ccw([Vector((q.x, q.y)) for q in poly])
    for i in range(len(pts_)):
        a_, b_ = pts_[i], pts_[(i + 1) % len(pts_)]
        if (b_ - a_).length < 0.8:
            continue
        W_ = K.Wall(a_, b_)
        m_ = 0.0
        while m_ < W_.L - 1e-3:
            e_ = min(W_.L, m_ + 1.5)
            q_ = W_.p((m_ + e_) / 2, 0, 0); q2 = Vector((q_.x, q_.y))
            if not (at(OCC, q2) or at(STREET, q2) or path_dist(q2) < 1.6 or not inside(q2, 2) or at(ROUTE_KEEP, q2)):
                W_.box(site_bm, (m_ + e_) / 2, -0.3, 0, (e_ - m_, 0.6, 3.2), 0)
                W_.box(site_bm, (m_ + e_) / 2, -0.3, 3.2, (e_ - m_ + 0.02, 0.4, 0.45), 0)        # dişli üst
                extra_polys.append([Vector((p.x, p.y)) for p in (W_.p(m_, 0, 0), W_.p(e_, 0, 0), W_.p(e_, -0.6, 0), W_.p(m_, -0.6, 0))])
                occ_d.polygon([px(Vector((p.x, p.y))) for p in (W_.p(m_, 0, 0), W_.p(e_, 0, 0), W_.p(e_, -0.6, 0), W_.p(m_, -0.6, 0))], fill=255)
            m_ = e_
if site_bm.verts:
    so_ = new_obj("SiteWalls", site_bm, ["M_FortStone"]); finalize(so_); static_objs.append(so_)
else:
    site_bm.free()

# ---- arxeoloji qazıntılar (Qədim Bazar, Kəhriz): alçaq xaraba divarlar, sütun altlıqları, dəmir məhəccər
ruin_bm = bmesh.new()
ruins = 0
for nid, (la, lo, tg) in nodes.items():
    if tg.get("historic") not in ("archaeological_site", "ruins"):
        continue
    c0 = ll2xy((la, lo))
    if not inside(c0, -4):
        continue
    spot = None
    for r_ in (0, 2, 4, 6, 8, 10):
        for k_ in range(12 if r_ else 1):
            a_ = k_ / 12 * math.tau
            q = c0 + Vector((math.cos(a_), math.sin(a_))) * r_
            if all(not at(OCC, q + Vector((dx, dy))) and not at(STREET, q + Vector((dx, dy))) and not at(ROUTE_KEEP, q + Vector((dx, dy)))
                   for dx in (-7, -3.5, 0, 3.5, 7) for dy in (-5, -2.5, 0, 2.5, 5)) and route0_dist(q) > 9:
                spot = q; break
        if spot:
            break
    if not spot:
        continue
    Rr = random.Random(int(nid) % 9973)
    ang = Rr.uniform(0, math.pi)
    Wl = K.Wall(spot - Vector((math.cos(ang), math.sin(ang))) * 6, spot + Vector((math.cos(ang), math.sin(ang))) * 6)
    for row in (-3.5, -1.0, 1.5, 3.5):                                  # otaq divarlarının qalıqları
        m_ = 0.3
        while m_ < 11.7:
            if Rr.random() < 0.75:
                ln = Rr.uniform(0.8, 2.4)
                Wl.box(ruin_bm, m_ + ln / 2, row, 0, (ln, 0.55, Rr.uniform(0.3, 1.1)), 0)
            m_ += Rr.uniform(1.6, 3.0)
    for k_ in range(Rr.randint(3, 6)):                                  # sütun altlıqları
        q = Wl.p(Rr.uniform(1, 11), Rr.uniform(-3, 3), 0)
        add_cyl(ruin_bm, 0.32, 0.3, Rr.uniform(0.4, 1.6), loc=(q.x, q.y, 0), seg=10, mat=0)
    rail = [Wl.p(-0.6, -4.8, 0), Wl.p(12.6, -4.8, 0), Wl.p(12.6, 4.8, 0), Wl.p(-0.6, 4.8, 0)]
    for i in range(4):                                                  # məhəccər
        a_, b_ = Vector((rail[i].x, rail[i].y)), Vector((rail[(i + 1) % 4].x, rail[(i + 1) % 4].y))
        Wr = K.Wall(a_, b_)
        m_ = 0.0
        while m_ <= Wr.L + 1e-3:
            Wr.box(ruin_bm, min(m_, Wr.L), 0, 0, (0.06, 0.06, 1.05), 1)
            m_ += 1.6
        for z_ in (0.5, 1.0):
            Wr.box(ruin_bm, Wr.L / 2, 0, z_, (Wr.L, 0.05, 0.05), 1)
    extra_polys.append([Vector((q.x, q.y)) for q in rail])
    occ_d.polygon([px(Vector((q.x, q.y))) for q in rail], fill=255)
    ruins += 1
if ruin_bm.verts:
    ro_ = new_obj("Ruins", ruin_bm, ["M_LimestoneRuined", "M_Iron"]); finalize(ro_); static_objs.append(ro_)
else:
    ruin_bm.free()
print("Arxeoloji sahələr:", ruins)
OCC_ALL = np.asarray(occ_im) > 0       # binalar + divarlar + hasarlar (zona kəsikləri üçün)


# ------------------------------------------------------------------ Qala divarları
wall_bm = bmesh.new()
WALL_H, WALL_T = 9.0, 2.6
for wid, refs, tags in ways:
    if tags.get("barrier") != "city_wall" and tags.get("historic") not in ("city_walls", "citywalls"):
        continue
    pts = [xy(r) for r in refs]
    for i in range(len(pts) - 1):
        a, b = pts[i], pts[i + 1]
        if not (inside(a, 20) or inside(b, 20)):
            continue
        d = b - a; L = d.length
        if L < 0.3:
            continue
        mid = (a + b) / 2; ang = math.atan2(d.y, d.x)
        if in_gate_zone(mid) and (mid - G_XY).length < 9.0:        # qapı modeli öz divarını qurur
            continue
        occ_d.line([px(a), px(b)], fill=255, width=int(WALL_T / RES) + 1)
        add_box(wall_bm, (L + WALL_T * 0.5, WALL_T, WALL_H), loc=(mid.x, mid.y, 0), rot_z=ang, mat=0)
        t = d.normalized(); nrm = Vector((t.y, -t.x))
        for k in range(int(L // 2.2)):                   # dişlər (merlonlar)
            p = a + t * (k + 0.5) * 2.2
            for sgn in (-1, 1):
                q = p + nrm * sgn * (WALL_T / 2 - 0.3)
                add_box(wall_bm, (1.1, 0.6, 1.2), loc=(q.x, q.y, WALL_H), rot_z=ang, mat=0)
if wall_bm.verts:
    wo = new_obj("CityWalls", wall_bm, ["M_Limestone"]); finalize(wo); static_objs.append(wo)
else:
    wall_bm.free()

# ------------------------------------------------------------------ Yer + yollar
gbm = bmesh.new()
gfar = ground_plane(gbm, (XMIN - 12, YMIN - 12, XMAX + 12, YMAX + 12), (XMIN - BACK - 15, YMIN - BACK - 15, XMAX + BACK + 15, YMAX + BACK + 15))
road_widths = {"trunk": 14, "primary": 12, "secondary": 10, "tertiary": 8}   # köhnə şəhər küçələri daş döşəmə qalır
road_segments = []
for wid, refs, tags in ways:
    hw = tags.get("highway")
    if not hw:
        continue
    pts = [xy(r) for r in refs]
    for i in range(len(pts) - 1):
        a, b = pts[i], pts[i + 1]
        if not (inside(a, 15) or inside(b, 15)):
            continue
        road_segments.append((a, b, hw, refs[i], refs[i + 1]))
        if hw in road_widths:
            d = b - a
            if d.length < 0.2:
                continue
            m = (a + b) / 2
            add_box(gbm, (d.length + 0.5, road_widths[hw], 0.03), loc=(m.x, m.y, 0), rot_z=math.atan2(d.y, d.x), mat=1)
drop_undersides(gbm)
go = new_obj("Ground", gbm, ["M_Cobblestone", "M_Asphalt"]); finalize(go); static_objs.append(go)
go = new_obj("GroundFar", gfar, ["M_Cobblestone"]); finalize(go); static_objs.append(go)

# ------------------------------------------------------------------ Qız Qalası
# real yer və istiqamət: silindr OSM man_made=tower konturundan, çıxıntı (buttress) bina konturunun ən uzaq nöqtəsindən
T_XY, T_ANG = M_XY, 0.0
for wid, refs, tags in ways:
    if tags.get("man_made") == "tower" and refs[0] == refs[-1]:
        _pp = [xy(r) for r in refs[:-1]]
        _cc = sum(_pp, Vector((0.0, 0.0))) / len(_pp)
        if (_cc - M_XY).length < 12:
            T_XY = _cc
            break
for wid, refs, tags in ways:
    if wid == maiden_wid and refs[0] == refs[-1]:
        _far = max((xy(r) for r in refs[:-1]), key=lambda q: (q - T_XY).length)
        if (_far - T_XY).length > 11:
            T_ANG = math.atan2(_far.y - T_XY.y, _far.x - T_XY.x)
print(f"Qız Qalası: mərkəz {tuple(round(v, 1) for v in T_XY)}, çıxıntı {math.degrees(T_ANG):.0f}°")
tower = K.build_maiden_tower()
tower.location = (T_XY.x, T_XY.y, 0)
tower.rotation_euler = (0, 0, T_ANG)
static_objs.append(tower)
_tx, _ty = px(T_XY); _tr = 9.0 / RES
occ_d.ellipse([_tx - _tr, _ty - _tr, _tx + _tr, _ty + _tr], fill=255)                     # qala gövdəsi
_bx, _by = px(T_XY + Vector((math.cos(T_ANG), math.sin(T_ANG))) * 12.2); _br = 4.4 / RES
occ_d.ellipse([_bx - _br, _by - _br, _bx + _br, _by + _br], fill=255)                     # çıxıntı

# ------------------------------------------------------------------ Prop şablonları
templates = {
    "barrier": P.build_concrete_barrier(), "sandbag": P.build_sandbag_wall(),
    "barricade": P.build_quarantine_barricade(), "generator": P.build_generator(),
    "checkpoint": P.build_checkpoint(), "car": P.build_car(), "lamp": P.build_street_lamp(),
    "barrel": P.build_barrel(), "hoarding": P.build_hoarding(),
}


def variant(src_key, new_key, slot_map):
    src = templates[src_key]
    ob = src.copy(); ob.data = src.data.copy()
    bpy.context.scene.collection.objects.link(ob)
    for i, mname in slot_map.items():
        ob.data.materials[i] = get_mat(mname)
    templates[new_key] = ob


variant("car", "car_burnt", {0: "M_Burnt", 1: "M_WindowBroken", 2: "M_Burnt"})
variant("lamp", "lamp_off", {1: "M_GlassBroken"})
for t in templates.values():
    t.hide_render = True
decor_objs = []       # kolliziyasız dekor (yıxılmış dirəklər, aşmış barrikadalar, xırda dağıntı, ot, ağac tacları)
decor_objs += canopy_objs




def place(kind, loc, ang=0.0, static=True, tilt=(0.0, 0.0), z=0.0):
    m = AP.try_replace(kind, loc, ang, tilt, z)          # yüksək poliqonlu xarici model (Unity-də yaradılır)
    if m is not None:
        return m
    src = templates[kind]
    ob = src.copy(); ob.data = src.data.copy(); ob.hide_render = False
    ob.location = (loc.x, loc.y, z); ob.rotation_euler = (tilt[0], tilt[1], ang)
    bpy.context.scene.collection.objects.link(ob)
    if static:
        static_objs.append(ob)
    return ob


# ------------------------------------------------------------------ Bina poliqonları (yerləşdirmə yoxlaması)
bpolys = []
for pts in [b[0] for b in buildings] + extra_polys:
    xs = [q.x for q in pts]; ys = [q.y for q in pts]
    bpolys.append((min(xs), min(ys), max(xs), max(ys), pts))
_tpoly = [T_XY + Vector((math.cos(a) * 9, math.sin(a) * 9)) for a in [k / 16 * math.tau for k in range(16)]]
_bpoly = [T_XY + Vector((math.cos(T_ANG), math.sin(T_ANG))) * 12.2 + Vector((math.cos(a) * 4.5, math.sin(a) * 4.5)) for a in [k / 12 * math.tau for k in range(12)]]
for _pl in (_tpoly, _bpoly):
    bpolys.append((min(q.x for q in _pl), min(q.y for q in _pl), max(q.x for q in _pl), max(q.y for q in _pl), _pl))


def _pip(p, poly):
    c = False; n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[i - 1]
        if (a.y > p.y) != (b.y > p.y) and p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y + 1e-12) + a.x:
            c = not c
    return c


def blocked(p, pad=0.8):
    for x0, y0, x1, y1, poly in bpolys:
        if x0 - pad <= p.x <= x1 + pad and y0 - pad <= p.y <= y1 + pad:
            if _pip(p, poly):
                return True
            for i in range(len(poly)):
                a, b = poly[i - 1], poly[i]; d = b - a; L2 = d.length_squared or 1e-9
                t = max(0, min(1, (p - a).dot(d) / L2))
                if (a + d * t - p).length < pad:
                    return True
    return False


def free_spot(p, side_dir, max_off=7.0, pad=0.8):
    for k in [0, 1, -1, 2, -2, 3, -3, 4, -4, 5, -5, 6, -6, 7, -7]:
        q = p + side_dir * k
        if abs(k) <= max_off and inside(q, -2) and not blocked(q, pad):
            return q
    return None


# ------------------------------------------------------------------ Küçə qrafı: Qoşa Qala -> Qız Qalası marşrutu (Dijkstra)
import heapq
graph = {}
walk = {"footway", "pedestrian", "steps", "service", "residential", "living_street", "path", "unclassified", "tertiary", "secondary"}
for a, b, hw, ra, rb in road_segments:
    if hw in walk:
        L = (b - a).length
        graph.setdefault(ra, []).append((rb, L)); graph.setdefault(rb, []).append((ra, L))


def nearest(p):
    return min(graph, key=lambda n: (xy(n) - p).length)


src, dst = nearest(G_XY), nearest(M_XY)
dist = {src: 0.0}; prev = {}; pq = [(0.0, src)]
while pq:
    d, u = heapq.heappop(pq)
    if u == dst:
        break
    if d > dist.get(u, 1e18):
        continue
    for v, w in graph[u]:
        if d + w < dist.get(v, 1e18):
            dist[v] = d + w; prev[v] = u; heapq.heappush(pq, (d + w, v))
route_ids = [dst]
while route_ids[-1] != src and route_ids[-1] in prev:
    route_ids.append(prev[route_ids[-1]])
route_pts = [G_XY] + [xy(n) for n in reversed(route_ids)] + [M_XY]
_rdiff = max(min((q - r).length for r in ROUTE0) for q in route_pts)
print(f"Son marşrut ilkin marşrutdan ən çox {_rdiff:.1f} m fərqlənir" + (" !!! (dəhliz qoruması uyğun gəlmir)" if _rdiff > 2.0 else ""))
route_len = [0.0]
for i in range(1, len(route_pts)):
    route_len.append(route_len[-1] + (route_pts[i] - route_pts[i - 1]).length)
print(f"Marşrut: {len(route_pts)} nöqtə, {route_len[-1]:.0f} m")


def along(f):
    """Marşrutun f hissəsində (0..1) nöqtə və istiqamət."""
    s = f * route_len[-1]
    for i in range(1, len(route_pts)):
        if route_len[i] >= s:
            a, b = route_pts[i - 1], route_pts[i]
            t = (s - route_len[i - 1]) / max(1e-6, route_len[i] - route_len[i - 1])
            d = (b - a).normalized() if (b - a).length > 1e-6 else Vector((1, 0))
            return a + (b - a) * t, d
    return route_pts[-1], (route_pts[-1] - route_pts[-2]).normalized()


def perp(d):
    return Vector((d.y, -d.x))


# ------------------------------------------------------------------ Qoşa Qala qapıları: iki qüllə + qapı tağı + şimal divarı
# (OSM-də qala divarı bu ərazidə xətt kimi yoxdur - qapıdan iki tərəfə sərhəd divarı qururuq)
_gd = (along(0.04)[0] - G_XY).normalized()
_wt = Vector((_gd.y, -_gd.x))
_Lw = 40
for _sg in (-1, 1):
    for k in range(1, 40):
        q = G_XY + _wt * _sg * (5.0 / 2 + 4.3 + 3.6 + k)
        if not inside(q, 2) or blocked(q, 1.0):
            _Lw = min(_Lw, k); break
gw_ob = K.build_double_gates(G_XY, _gd, wall_len_each=max(3.0, float(_Lw)))
static_objs.append(gw_ob)

# --- real abidələr (spec faylındakı "landmark" adları): kamera/önizləmə və GameSetup üçün markerlər
for lname, lc in landmarks.items():
    empty(f"Landmark_{lname}", (lc.x, lc.y, 0), 3, 'CUBE')

# --- dar küçələrin üstündən keçən daş tağlar (İçərişəhərin tanınan detalı)
arches = []
for fi in range(8, 93):
    f = fi / 100.0
    if any(abs(f - a_[0]) < 0.14 for a_ in arches) or len(arches) >= 4: continue
    p, d = along(f); sd = perp(d)
    wl = next((k * 0.25 for k in range(2, 20) if blocked(p + sd * (k * 0.25), 0.02)), None)
    wr = next((k * 0.25 for k in range(2, 20) if blocked(p - sd * (k * 0.25), 0.02)), None)
    if wl is None or wr is None or not (3.0 <= wl + wr <= 6.5): continue
    a_pt = p + sd * (wl + 0.15); b_pt = p - sd * (wr + 0.15)
    ob = K.build_street_arch(a_pt, b_pt, random.uniform(3.3, 3.9), f"StreetArch_{len(arches)}")
    if ob: static_objs.append(ob); arches.append((f, wl + wr))
print("Küçə tağları:", [(round(a_[0], 2), round(a_[1], 1)) for a_ in arches])

empty("Landmark_QoshaQala", (G_XY.x, G_XY.y, 0), 3, 'CUBE')

# Marşrut xətti (Unity-də NavMesh/AI üçün istinad)
for i, q in enumerate(route_pts):
    empty(f"Route_{i:03d}", (q.x, q.y, 0.1), 0.4, 'PLAIN_AXES')


def barricade_line(f, name):
    p, d = along(f); sd = perp(d)
    # küçənin enini tap: hər iki tərəfə binaya qədər
    w_l = next((k for k in range(1, 12) if blocked(p + sd * k, 0.3)), 6)
    w_r = next((k for k in range(1, 12) if blocked(p - sd * k, 0.3)), 6)
    k = -w_r + 1.0
    while k <= w_l - 1.0:
        place("barricade", p + sd * k, math.atan2(sd.y, sd.x), static=False); k += 2.0
    empty(name, (p.x, p.y, 0), 3, 'CUBE')


# Zona 1: Qoşa Qala blokpostu + oyunçu spawn-ları
p0, d0 = along(0.06); s0 = perp(d0)
cp = free_spot(p0 + s0 * 4, s0, 4, 1.8)
if cp:
    place("checkpoint", cp, math.atan2(d0.y, d0.x))
for f, kk in ((0.09, 1), (0.09, -1), (0.12, 1), (0.12, -1)):
    p, d = along(f); q = free_spot(p + perp(d) * kk * 2.5, perp(d) * kk, 3, 1.4)
    if q:
        place("sandbag", q, math.atan2(d.y, d.x) + math.pi / 2)
for i in range(4):
    p, d = along(0.02 + i * 0.012)
    empty(f"PlayerSpawn_{i + 1}", (p.x, p.y, 0.1), 0.5, 'SINGLE_ARROW')

# ---- oynanan sahə: marşrut boyu dəhliz (D_PLAY m). Dəhlizin kənarındakı küçə/meydan çıxışlarına hasar (klassik xəritə sərhədi),
#      zombilər o çıxışlardan gəlir. Zona sərhədləri bu dəhlizin içində hesablanır.
import zones as ZN
D_PLAY = 36.0
_walk = ~ndimage.binary_dilation(np.asarray(occ_im) > 0, iterations=1)
_x0, _y0 = ipx(Vector((XMIN + 0.6, YMAX - 0.6))); _x1, _y1 = ipx(Vector((XMAX - 0.6, YMIN + 0.6)))
_G0 = ZN.Grid(_walk, OX, OY, RES)
PLAY, EXITS = ZN.play_region(_G0, _walk, [(q.x, q.y) for q in route_pts], D_PLAY, (_x0, _y0, _x1, _y1),
                              extra=[([(q.x, q.y) for q in lp_], LOOP_R) for lp_ in LOOPS])
exit_segs, exit_spawns = [], []
for a_, b_ in EXITS:
    a_, b_ = Vector(a_), Vector(b_)
    d_ = b_ - a_; L_ = d_.length
    if L_ < 0.8:
        continue
    ang_ = math.atan2(d_.y, d_.x)
    n_ = max(1, int(math.ceil(L_ / 2.5)))
    for k in range(n_):
        place("hoarding", a_ + d_ * ((k + 0.5) / n_), ang_)
    exit_segs.append((a_, b_))
    nrm_ = Vector((-d_.y, d_.x)).normalized() * 0.3
    extra_polys.append([a_ - nrm_, b_ - nrm_, b_ + nrm_, a_ + nrm_])
    _pl = extra_polys[-1]
    bpolys.append((min(q.x for q in _pl), min(q.y for q in _pl), max(q.x for q in _pl), max(q.y for q in _pl), _pl))
    if L_ >= 2.0:
        mid_ = (a_ + b_) / 2
        rp_ = min(route_pts + [q for lp_ in LOOPS for q in lp_], key=lambda q: (q - mid_).length)
        exit_spawns.append(mid_ + (rp_ - mid_).normalized() * 2.5)
print(f"Oynanan dəhliz: {D_PLAY:.0f} m, sahə {PLAY.sum() * RES * RES:.0f} m², çıxış hasarları {len(exit_segs)}")
ZG = ZN.Grid(PLAY, OX, OY, RES)
P_START = ZG.walk_point(along, 0.02, 0.12)
P_END = ZG.walk_point(along, 0.985, 0.85)                       # son nöqtə qalanın/binanın içində ola bilər
Z2P = ZG.walk_point(along, 0.55, 0.47)                         # 2-ci zonanın nümayəndə nöqtəsi
_conn = (not ZG.separated(ZG.m, P_START, P_END), not ZG.separated(ZG.m, P_START, Z2P))
print("Dəhliz əlaqəli (kəsiksiz): başlanğıc-son", _conn[0], "| başlanğıc-zona2", _conn[1])
if not all(_conn):
    # marşrut boyu 0.25 m addımla komponent dəyişən yerlər (nazik maneə nümunələr arasında qala bilər)
    _lab, _ = ndimage.label(ZG.m)
    _prev = None; _n = int(route_len[-1] / 0.25)
    for k_ in range(_n + 1):
        q_ = along(k_ / _n)[0]
        x_, y_ = ZG.px(q_)
        l_ = int(_lab[y_, x_]) if 0 <= x_ < ZG.W and 0 <= y_ < ZG.H else -1
        if l_ != _prev:
            print(f"!!! DƏHLİZ: f={k_ / _n:.3f} ({q_.x:.1f}, {q_.y:.1f}) komponent {_prev} -> {l_}")
            _prev = l_


def place_cut(a, b, tag):
    d = b - a; L = d.length
    n = max(1, int(math.ceil((L - 0.3) / 2.0)))
    for k in range(n):
        ob = place("barricade", a + d * ((k + 0.5) / n), math.atan2(d.y, d.x), static=False)
        ob.name = f"SM_QuarantineBarricade_{tag}"


# Sərhəd = ən ucuz DÜZ xətt (istənilən bucaqda, həyət divarlarından keçə bilər), tək başına iki zonanı ayırır. Əvvəlki üsul
# marşrutun özünü bir neçə yerdə kəsirdi və oyunçu başlanğıc meydanında qapanırdı.
F1, cuts1, M1, sep1 = ZN.line_cut(ZG, ZG.m, along, 0.31, P_START, Z2P, span=0.06)
if not sep1:
    print("!!! Zona 1|2: tək xətt tapılmadı, köhnə üsul"); F1, cuts1, M1, sep1 = ZN.split_zone(ZG, ZG.m, along, 0.30, P_START, Z2P, span=0.05, max_extra=8)
for a, b, _ in cuts1:
    place_cut(a, b, "Z12")
_p = along(F1)[0]; empty("ZoneBarricade_1to2", (_p.x, _p.y, 0), 3, 'CUBE')
print(f"Zona 1|2: f={F1:.2f}, xətlər {len(cuts1)} ({', '.join(f'{(a - b).length:.0f}m' for a, b, _ in cuts1)}), ayrıldı: {sep1}")

# Zona 2: 2 generator marşruta yaxın, küçənin kənarında
for i, f in enumerate((0.45, 0.65)):
    p, d = along(f); sd = perp(d) * (1 if i == 0 else -1)
    g = free_spot(p + sd * 2, sd, 6, 1.2) or p
    place("generator", g, math.atan2(d.y, d.x), static=False)
    empty(f"Generator_{i + 1}", (g.x, g.y, 0), 2, 'CUBE')

# ---- 4-cü zona (arxa küçə): üç girişi ayrıca pullu keçiddir - A: 2-ci zonadan şimal, B: 2-ci zonadan köndələn küçə, C: 3-cü zonaya
def loop_along(k):
    cum_ = [0.0]
    for i_ in range(1, len(LOOPS[k])): cum_.append(cum_[-1] + (LOOPS[k][i_] - LOOPS[k][i_ - 1]).length)

    def at_(f):
        s_ = max(0.0, min(1.0, f)) * cum_[-1]
        for i_ in range(1, len(cum_)):
            if cum_[i_] >= s_:
                a_, b_ = LOOPS[k][i_ - 1], LOOPS[k][i_]
                return a_ + (b_ - a_) * ((s_ - cum_[i_ - 1]) / max(1e-6, cum_[i_] - cum_[i_ - 1])), (b_ - a_).normalized()
        return LOOPS[k][-1], (LOOPS[k][-1] - LOOPS[k][-2]).normalized()

    def frac_(p):
        best_ = (1e9, 0.0)
        for i_ in range(1, len(cum_)):
            a_, b_ = LOOPS[k][i_ - 1], LOOPS[k][i_]; d_ = b_ - a_; L2_ = d_.length_squared or 1e-9
            t_ = max(0.0, min(1.0, (p - a_).dot(d_) / L2_)); dd_ = (a_ + d_ * t_ - p).length
            best_ = min(best_, (dd_, (cum_[i_ - 1] + (cum_[i_] - cum_[i_ - 1]) * t_) / cum_[-1]))
        return best_[1]
    return at_, frac_


loop_cuts = []           # (yol, faiz, teq, xətlər)
M1L = M1
if LOOPS:
    W_at, W_fr = loop_along(0); B_at, B_fr = loop_along(1)
    for k_, at_, near_, tag_ in ((0, W_at, W_fr(Vector((-22.5, -20.0))), "Z24A"), (1, B_at, B_fr(Vector((-11.0, -60.5))), "Z24B"), (0, W_at, W_fr(Vector((-21.0, -111.0))), "Z43")):
        f_, cs_, M1L, ok_ = ZN.local_cut(ZG, M1L, at_, near_, span=6.0 / sum((LOOPS[k_][i] - LOOPS[k_][i - 1]).length for i in range(1, len(LOOPS[k_]))))
        for a, b, _ in cs_:
            place_cut(a, b, tag_)
        p_ = at_(f_)[0]; empty(f"ZoneBarricade_{tag_}", (p_.x, p_.y, 0), 3, 'CUBE')
        loop_cuts.append((k_, f_, tag_, cs_))
        print(f"Arxa küçə {tag_}: yol {k_} f={f_:.2f}, ({p_.x:.0f}, {p_.y:.0f}), en {sum((a - b).length for a, b, _ in cs_):.1f} m")
    Z4P = ZG.walk_point(lambda f: W_at(f), 0.62, 0.45, M1L)

# əsas sərhəd arxa küçə keçidləri bağlı ikən hesablanır
F2, cuts2, M12, sep2 = ZN.line_cut(ZG, M1L, along, 0.72, Z2P, P_END, span=0.05)
if not sep2:
    print("!!! Zona 2|3: tək xətt tapılmadı, köhnə üsul"); F2, cuts2, M12, sep2 = ZN.split_zone(ZG, M1L, along, 0.80, Z2P, P_END, span=0.05, max_extra=8)
for a, b, _ in cuts2:
    place_cut(a, b, "Z23")
_p = along(F2)[0]; empty("ZoneBarricade_2to3", (_p.x, _p.y, 0), 3, 'CUBE')
print(f"Zona 2|3: f={F2:.2f}, xətlər {len(cuts2)} ({', '.join(f'{(a - b).length:.0f}m' for a, b, _ in cuts2)}), ayrıldı: {sep2}")
ZLAB, ZIDS = ZN.component_ids(ZG, M12, [P_START, Z2P, P_END])
print("Zona komponentləri:", ZIDS, "| hamısı ayrı:", len(set(ZIDS)) == 3 and 0 not in ZIDS)
Z4ID = 0
if LOOPS:
    Z4ID = ZN.component_ids(ZG, M12, [Z4P])[1][0]
    print("Arxa küçə zonası:", Z4ID, "| ayrı:", Z4ID not in ZIDS and Z4ID != 0)
    # yol nöqtələri, hər parça öz zonası ilə (Unity: MapMarkers.ZoneOf / LoopPoint): Loop_<yol>_<sıra>_Z<zona>
    for k_, lp_ in enumerate(LOOPS):
        at_, fr_ = loop_along(k_)
        fs_ = sorted({round(fr_(q), 4) for q in lp_} | {round(c[1], 4) for c in loop_cuts if c[0] == k_})
        cf_ = sorted((c[1], c[2]) for c in loop_cuts if c[0] == k_)
        for i_, f_ in enumerate(fs_):
            if k_ == 0:
                z_ = 2 if f_ < cf_[0][0] - 1e-3 else 4 if f_ < cf_[1][0] - 1e-3 else 3
            else:
                z_ = 4 if f_ < cf_[0][0] - 1e-3 else 2
            q_ = at_(f_)[0]
            empty(f"Loop_{k_}_{i_:03d}_Z{z_}", (q_.x, q_.y, 0.1), 0.4, 'PLAIN_AXES')


def route_frac(p):
    best, bf = 1e9, 0.0
    for i in range(1, len(route_pts)):
        a, b = route_pts[i - 1], route_pts[i]; d = b - a; L2 = d.length_squared or 1e-9
        t = max(0.0, min(1.0, (p - a).dot(d) / L2)); dd = (a + d * t - p).length
        if dd < best:
            best, bf = dd, (route_len[i - 1] + t * (route_len[i] - route_len[i - 1])) / route_len[-1]
    return bf


def zone_consistent(p):
    """Nöqtənin fiziki zonası (barrikadalardan sonra) marşrut faizinə görə zonası ilə eynidirmi."""
    s_ = ZG.snap(p, M12, 2.0)
    if s_ is None:
        return False
    if Z4ID and int(ZLAB[s_[1], s_[0]]) == Z4ID:            # arxa küçə: Unity də ən yaxın yol parçasına baxır
        return loop_dist(p) < 8.0
    z = 0 if route_frac(p) < F1 else (1 if route_frac(p) < F2 else 2)
    return int(ZLAB[s_[1], s_[0]]) == ZIDS[z]

# Zona 3 + Final: Qız Qalası meydanı - qalanın ətrafında boş yer axtar
best = None
for r in (14, 18, 22, 26):
    for k in range(24):
        a = k / 24 * math.tau; q = M_XY + Vector((math.cos(a), math.sin(a))) * r
        if inside(q, -3) and not blocked(q, 5.0):
            best = q; break
    if best:
        break
sq = best or (M_XY - (M_XY - G_XY).normalized() * 16)
print("Evakuasiya meydanı:", tuple(round(v, 1) for v in sq), "| boş yer tapıldı:", best is not None)
empty("ExtractionZone", (sq.x, sq.y, 0), 6, 'CIRCLE')
bs = free_spot(sq + Vector((6, 0)), Vector((0, 1)), 6, 1.5) or sq
empty("BossSpawn", (bs.x, bs.y, 0), 2, 'SPHERE')
hl = free_spot(sq - Vector((6, 0)), Vector((0, 1)), 6, 3.0) or sq
empty("HelicopterLanding", (hl.x, hl.y, 0), 4, 'CIRCLE')
for k in range(8):
    a = k / 8 * math.tau; q = sq + Vector((math.cos(a), math.sin(a))) * 8
    if not blocked(q, 1.4) and inside(q, -2):
        place("sandbag", q, a + math.pi / 2)

# Küçə lampaları + tərk edilmiş maşınlar + çəlləklər yollar boyu
acc = 0.0; li = 0
for a, b, hw, _, _ in road_segments:
    d = b - a; L = d.length
    if L < 0.5 or not (inside(a) and inside(b)) or hw == "steps":
        continue
    t = d.normalized(); nrm = Vector((t.y, -t.x)); w = road_widths.get(hw, 3.0)
    s = 0.0
    while s < L:
        step = 16.0 - acc
        if s + step > L:
            acc += L - s; break
        s += step; acc = 0.0
        base = a + t * s
        side_ok = None
        for sgn in (1, -1):                          # divara yapışıq, amma bina içində deyil
            for off in (w / 2 + 0.4, 1.2, 0.8):
                q = base + nrm * sgn * off
                if not blocked(q, 0.35) and inside(q, -1):
                    side_ok = (q, sgn); break
            if side_ok:
                break
        if not side_ok:
            continue
        p, sgn = side_ok
        ang_l = math.atan2(-nrm.y * sgn, -nrm.x * sgn)
        rl = random.random()
        if AP.wall_mount("lamp_old"):                    # divar fənəri (Viktoriya üslubu, dəmir qol): divara bərkidilir
            wq = None
            for k_ in range(1, 41):
                q_ = p + nrm * sgn * (k_ * 0.1)
                if blocked(q_, 0.02):
                    wq = p + nrm * sgn * ((k_ - 1) * 0.1); break
            if wq is not None:
                lit = rl >= 0.45
                AP.wall_lamp(wq, ang_l, lit)
                if lit:
                    out_ = Vector((math.cos(ang_l), math.sin(ang_l)))
                    lq = wq + out_ * 0.55
                    kind_l = "LampFlicker" if random.random() < 0.3 else "LampLight"
                    empty(f"{kind_l}_{li}", (lq.x, lq.y, 3.1), 0.3, 'SPHERE'); li += 1
                continue
        if rl < 0.15:                                   # yıxılmış dirək (kolliziyasız dekor)
            decor_objs.append(place("lamp_off", p, ang_l + random.uniform(-0.6, 0.6), static=False,
                                    tilt=(math.radians(random.uniform(78, 87)), 0.0), z=0.12))
        elif rl < 0.50:                                 # sönük lampa
            place("lamp_off", p, ang_l, static=False)
        else:
            place("lamp", p, ang_l, static=False)
            kind_l = "LampFlicker" if random.random() < 0.3 else "LampLight"
            empty(f"{kind_l}_{li}", (p.x, p.y, 3.6), 0.3, 'SPHERE'); li += 1
        if hw in road_widths and random.random() < 0.45:
            q = base - nrm * (w / 4)
            if not blocked(q, 1.5):
                ca = math.atan2(t.y, t.x) + random.uniform(-0.5, 0.5); rc = random.random()
                if rc < 0.45: place("car_burnt", q, ca)
                elif rc < 0.6: place("car_burnt", q, ca, tilt=(math.pi, 0.0), z=1.45)          # tərsinə çevrilib
                elif rc < 0.72: place("car", q, ca, tilt=(math.radians(90), 0.0), z=0.92)       # yan üstə
                else: place("car", q, ca)
        elif random.random() < 0.3:
            q = p + t * 1.2
            if not blocked(q, 0.4):
                place("barrel", q)
print("Lampalar:", li)

# ------------------------------------------------------------------ Zombi spawn: dalanlar + sərhəd keçidləri
deg = {}
for a, b, hw, ra, rb in road_segments:
    deg[ra] = deg.get(ra, 0) + 1; deg[rb] = deg.get(rb, 0) + 1
zi = 0
for nid, c in deg.items():
    p = xy(nid)
    if c == 1 and inside(p, -5) and (p - G_XY).length > 25 and not blocked(p, 0.3) and at(PLAY, p) and zone_consistent(p):
        empty(f"ZombieSpawn_{zi}", (p.x, p.y, 0), 1.2, 'SINGLE_ARROW'); zi += 1
for p in exit_spawns:                                       # dəhliz çıxışları (hasarın arxasından gələn zombilər)
    if zone_consistent(p) and not blocked(p, 0.3):
        empty(f"ZombieSpawn_{zi}", (p.x, p.y, 0), 1.2, 'SINGLE_ARROW'); zi += 1
print("Zombi spawn nöqtələri:", zi, "| dəhliz çıxışları:", len(exit_segs))
bx = [(Vector((XMIN, YMIN)), Vector((XMAX, YMIN))), (Vector((XMAX, YMIN)), Vector((XMAX, YMAX))),
      (Vector((XMAX, YMAX)), Vector((XMIN, YMAX))), (Vector((XMIN, YMAX)), Vector((XMIN, YMIN)))]

# Görünməz sərhəd (Unity-də yalnız collider; *_COL adı ilə)
cbm = bmesh.new()
for e0, e1 in bx + exit_segs:                                 # düzbucaqlı + dəhliz çıxış hasarları
    m = (e0 + e1) / 2; d = e1 - e0
    add_box(cbm, (d.length + 0.6, 0.6, 12), loc=(m.x, m.y, 0), rot_z=math.atan2(d.y, d.x))
col = new_obj("Boundary_COL", cbm, []); col.hide_render = True


# ------------------------------------------------------------------ XARABALIQ: dağıntı, ot, zibil, od, tüstü, qan
def route_dist(p):
    best = 1e9
    for i in range(1, len(route_pts)):
        a, b = route_pts[i - 1], route_pts[i]; d = b - a; L2 = d.length_squared or 1e-9
        tt = max(0.0, min(1.0, (p - a).dot(d) / L2))
        best = min(best, (a + d * tt - p).length)
    return min(best, loop_dist(p) + 0.6)                       # dar arxa küçədə təmiz zolaq bir az ensizdir


_keep = [Vector((m.location.x, m.location.y)) for m in markers
         if m.name.startswith(("PlayerSpawn", "ZombieSpawn", "Generator", "ZoneBarricade", "Landmark", "BossSpawn", "HelicopterLanding"))]
_inter = [along(f)[0] for f in (0.06, 0.12, 0.22, 0.36, 0.50, 0.58, 0.66, 0.74)]     # GameSetup interaktivləri


def clear(p, route_clear=2.4, mark_clear=3.0, pad=0.3):
    if not inside(p, -2) or blocked(p, pad):
        return False
    if route_dist(p) < route_clear or (p - sq).length < 11.0:
        return False
    if any((p - k).length < mark_clear for k in _keep) or any((p - k).length < 4.5 for k in _inter):
        return False
    return True


DR = random.Random(99)
decor_bms = {}           # chunk -> bmesh (kolliziyasız)
DMATS = ["M_Rubble", "M_LimestoneRuined", "M_Wood", "M_Concrete", "M_Weeds", "M_Burnt", "M_PlasterRuined"]


def dbm(p):
    key = (int((p.x - XMIN) // CHUNK), int((p.y - YMIN) // CHUNK))
    if key not in decor_bms:
        decor_bms[key] = bmesh.new()
    return decor_bms[key]


def wall_points(count):
    """Bina divarlarının yanında təsadüfi nöqtələr (çölə doğru normal ilə)."""
    out = []
    for _ in range(count * 6):
        if len(out) >= count:
            break
        pts_b, hb, cb = buildings[DR.randrange(len(buildings))]
        i = DR.randrange(len(pts_b)); a, b = pts_b[i], pts_b[(i + 1) % len(pts_b)]
        d = b - a
        if d.length < 2.0:
            continue
        t_ = d.normalized(); n_ = Vector((t_.y, -t_.x))
        if (cb - (a + b) / 2).dot(n_) > 0:
            n_ = -n_                                        # çölə baxan normal
        out.append((a + d * DR.uniform(0.15, 0.85), n_, t_))
    return out


# 1) böyük dağıntı yığınları (kolliziyalı statik)
piles = 0
for base, n_, t_ in wall_points(160):
    if piles >= 55:
        break
    c = base + n_ * DR.uniform(0.9, 1.8)
    if not clear(c, 2.8):
        continue
    pb = bmesh.new()
    for k in range(DR.randint(8, 15)):
        r = DR.uniform(0, 1.5); a_ = DR.uniform(0, math.tau)
        q = c + Vector((math.cos(a_), math.sin(a_))) * r + t_ * DR.uniform(-0.8, 0.8)
        hgt = max(0.0, (1.0 - r / 1.7)) * DR.uniform(0.2, 0.9)
        sz = (DR.uniform(0.25, 0.9), DR.uniform(0.25, 0.8), DR.uniform(0.15, 0.55))
        add_box(pb, sz, loc=(q.x, q.y, hgt * 0.6), rot_z=DR.uniform(0, math.pi), mat=0 if DR.random() < 0.6 else 1)
    for k in range(DR.randint(0, 2)):
        q = c + Vector((DR.uniform(-0.8, 0.8), DR.uniform(-0.8, 0.8)))
        add_box(pb, (DR.uniform(1.4, 2.6), 0.14, 0.14), loc=(q.x, q.y, DR.uniform(0.2, 0.6)), rot_z=DR.uniform(0, math.pi), mat=2)
    po = new_obj(f"RubblePile_{piles}", pb, ["M_Rubble", "M_LimestoneRuined", "M_Wood"]); finalize(po)
    static_objs.append(po); piles += 1

# 2) xırda daşlar və zibil (kolliziyasız, hər yerdə)
for _ in range(900):
    p = Vector((DR.uniform(XMIN, XMAX), DR.uniform(YMIN, YMAX)))
    if not inside(p, -2) or blocked(p, 0.1):
        continue
    bmx = dbm(p)
    r_ = DR.random()
    if r_ < 0.6:
        add_box(bmx, (DR.uniform(0.07, 0.3), DR.uniform(0.07, 0.25), DR.uniform(0.05, 0.16)), loc=(p.x, p.y, 0), rot_z=DR.uniform(0, math.pi), mat=0 if DR.random() < 0.7 else 1)
    elif r_ < 0.8:
        add_box(bmx, (DR.uniform(0.6, 1.6), DR.uniform(0.08, 0.2), 0.05), loc=(p.x, p.y, 0), rot_z=DR.uniform(0, math.pi), mat=2)   # taxta parçası
    else:
        add_box(bmx, (DR.uniform(0.2, 0.5), DR.uniform(0.2, 0.4), 0.02), loc=(p.x, p.y, 0), rot_z=DR.uniform(0, math.pi), mat=3 if DR.random() < 0.5 else 5)  # kağız/zibil

# 2b) uçmuş binalardan küçəyə tökülən daş-kəsək (yastı, kolliziyasız)
spill = 0
for pts_b in collapsed_pts:
    cb = sum(pts_b, Vector((0.0, 0.0))) / len(pts_b)
    for i in range(len(pts_b)):
        a, b = pts_b[i], pts_b[(i + 1) % len(pts_b)]
        d = b - a
        if d.length < 1.5:
            continue
        t_ = d.normalized(); n_ = Vector((t_.y, -t_.x))
        if (cb - (a + b) / 2).dot(n_) > 0:
            n_ = -n_
        k = 0.0
        while k < d.length:
            if DR.random() < 0.55:
                q = a + t_ * k + n_ * DR.uniform(0.2, 2.2)
                if inside(q, -1) and not blocked(q, 0.05):
                    add_box(dbm(q), (DR.uniform(0.3, 1.1), DR.uniform(0.3, 0.9), DR.uniform(0.06, 0.24)), loc=(q.x, q.y, 0),
                            rot_z=DR.uniform(0, math.pi), mat=0 if DR.random() < 0.6 else (1 if DR.random() < 0.6 else 6))
                    spill += 1
            k += DR.uniform(0.6, 1.4)
print("Tökülən dağıntı:", spill)

# 3) ot basmış künclər (divar dibi + daş aralarında)
def weed(bmx, p, ang, w, h):
    for rot in (ang, ang + math.pi / 2):
        dx, dy = math.cos(rot) * w / 2, math.sin(rot) * w / 2
        vs = [bmx.verts.new((p.x - dx, p.y - dy, 0)), bmx.verts.new((p.x + dx, p.y + dy, 0)),
              bmx.verts.new((p.x + dx, p.y + dy, h)), bmx.verts.new((p.x - dx, p.y - dy, h))]
        f = bmx.faces.new(vs); f.material_index = 4

wc = 0
for base, n_, t_ in wall_points(520):
    p = base + n_ * DR.uniform(0.15, 0.4)
    if not inside(p, -1) or blocked(p, 0.05):
        continue
    for k in range(DR.randint(1, 3)):
        q = p + t_ * DR.uniform(-0.7, 0.7)
        weed(dbm(q), q, DR.uniform(0, math.pi), DR.uniform(0.5, 1.1), DR.uniform(0.35, 0.9)); wc += 1
for _ in range(220):
    p = Vector((DR.uniform(XMIN, XMAX), DR.uniform(YMIN, YMAX)))
    if inside(p, -2) and not blocked(p, 0.2):
        weed(dbm(p), p, DR.uniform(0, math.pi), DR.uniform(0.3, 0.7), DR.uniform(0.2, 0.5)); wc += 1

# 4) tərk edilmiş karantin əşyaları: aşmış barrikadalar, dağınıq qum torbaları
for base, n_, t_ in wall_points(60)[:25]:
    p = base + n_ * 1.2
    if clear(p, 2.0):
        decor_objs.append(place("barricade", p, DR.uniform(0, math.tau), static=False, tilt=(math.radians(88), 0.0), z=0.05))
sb = 0
for base, n_, t_ in wall_points(40):
    p = base + n_ * 0.9
    if sb < 10 and clear(p, 2.4):
        place("sandbag", p, math.atan2(t_.y, t_.x) + DR.uniform(-0.3, 0.3)); sb += 1

# 5) yanan çəlləklər, tüstü sütunları, qan ləkələri (Unity effektləri üçün markerlər)
fires = 0
for base, n_, t_ in wall_points(80):
    p = base + n_ * 1.1
    if fires < 12 and clear(p, 2.2):
        place("barrel", p, 0.0)
        empty(f"FireBarrel_{fires}", (p.x, p.y, 0.95), 0.5, 'SPHERE'); fires += 1
for i, (c, hc) in enumerate(sorted(collapsed, key=lambda x: DR.random())[:7]):
    empty(f"SmokeColumn_{i}", (c.x, c.y, hc + 0.5), 1.0, 'CONE')
bl = 0
for _ in range(400):
    if bl >= 30:
        break
    f = DR.uniform(0.03, 0.97); p, d = along(f)
    p = p + perp(d) * DR.uniform(-3.5, 3.5)
    if inside(p, -2) and not blocked(p, 0.3):
        e = empty(f"Blood_{bl}", (p.x, p.y, 0.02), 0.7, 'CIRCLE'); e.rotation_euler = (0, 0, DR.uniform(0, math.tau)); bl += 1

for key, bmx in decor_bms.items():
    o = new_obj(f"DecorTmp_{key[0]}_{key[1]}", bmx, DMATS); finalize(o)
    decor_objs.append(o)
AP.dress(wall_points, clear, DR, {"trash": 14, "utility": 10, "hydrant": 4, "clutter": 26, "car_covered": 3, "sandbag": 8, "debris": 12})
print(f"Xarabalıq: yığın {piles}, ot {wc}, od {fires}, tüstü {min(7, len(collapsed))}, qan {bl}, uçuq bina {len(collapsed)}")

# ------------------------------------------------------------------ Şablonları sil, chunk-lara birləşdir
for t in templates.values():
    for ch in list(t.children):
        bpy.data.objects.remove(ch)
    bpy.data.objects.remove(t)

groups = {}
for ob in static_objs:
    vs = ob.data.vertices
    c = ob.matrix_world @ (sum((v.co for v in vs), Vector()) / max(1, len(vs)))
    key = (int((c.x - XMIN) // CHUNK), int((c.y - YMIN) // CHUNK))
    if ob.name in ("Ground", "GroundFar", "CityWalls"):
        key = (ob.name,)
    groups.setdefault(key, []).append(ob)

merged = []


def join_named(objs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name; ob.data.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    merged.append(ob)
    return ob


for key, objs in groups.items():
    nm = f"Static_{key[0]}" if len(key) == 1 else f"Static_Chunk_{key[0]}_{key[1]}_Props"
    join_named(objs, nm)

# Dekor (kolliziyasız): Decor_Chunk_X_Y
dgroups = {}
for ob in decor_objs:
    vs = ob.data.vertices
    c = ob.matrix_world @ (sum((v.co for v in vs), Vector()) / max(1, len(vs)))
    dgroups.setdefault((int((c.x - XMIN) // CHUNK), int((c.y - YMIN) // CHUNK)), []).append(ob)
for key, objs in dgroups.items():
    join_named(objs, f"Decor_Chunk_{key[0]}_{key[1]}")

# Binalar: hər chunk üçün LOD0/1/2 -> Unity avtomatik LODGroup yaradır (eyni valideyn altında *_LODn)
lod_groups = {}
for trio in lod_objs:
    vs = trio[0].data.vertices
    c = sum((v.co for v in vs), Vector()) / max(1, len(vs))
    key = (int((c.x - XMIN) // CHUNK), int((c.y - YMIN) // CHUNK))
    lod_groups.setdefault(key, [[], [], []])
    for i in range(3):
        lod_groups[key][i].append(trio[i])
for key, lods in lod_groups.items():
    parent = bpy.data.objects.new(f"Buildings_{key[0]}_{key[1]}", None)
    bpy.context.scene.collection.objects.link(parent)
    for i in range(3):
        ob = join_named(lods[i], f"Buildings_{key[0]}_{key[1]}_LOD{i}")
        ob.parent = parent

dynamic = [o for o in bpy.data.objects if o.type == 'MESH' and o not in merged and o.name != "Boundary_COL"]
for o in dynamic:
    o.name = "Dyn_" + o.name.split(".")[0] + f"_{dynamic.index(o)}"

meshes = [o for o in bpy.data.objects if o.type == 'MESH' and o.name != "Boundary_COL"]
t_lod = [tri_count([o for o in meshes if o.name.endswith(f"_LOD{i}")]) for i in range(3)]
t_other = tri_count([o for o in meshes if "_LOD" not in o.name])
print(f"Üçbucaq: binalar LOD0={t_lod[0]} LOD1={t_lod[1]} LOD2={t_lod[2]} | qalan (yer, divar, qala, proplar)={t_other}")
print(f"Ən pis hal (hamısı LOD0): {t_lod[0] + t_other}  | hamısı LOD1: {t_lod[1] + t_other}")
print("Statik obyektlər:", len(merged), "| dinamik:", len(dynamic), "| marker:", len(markers))

# ---- yoxlama üçün yuxarıdan plan: üslublar, dəhliz, zona barrikadaları, hasarlar, spawn-lar (preview/map_layout.png)
_SC = {"oldtown": (196, 170, 120), "oilboom": (170, 140, 100), "caravanserai": (150, 100, 60), "khan": (180, 120, 70),
       "hamam": (200, 200, 150), "mosque": (90, 160, 160), "stalin": (150, 150, 160)}
_rgb = np.zeros((RH, RW, 3), np.uint8) + 238
_rgb[np.asarray(street_im) > 0] = 225
_rgb[np.asarray(occ_im) > 0] = (125, 125, 125)                 # bütün maneələr (qala divarı, qüllə, həyət divarı...)
_rgb[PLAY] = (250, 250, 245)
_lim = Image.fromarray(_rgb); _ld = ImageDraw.Draw(_lim)
for pl, tg in green_polys:
    _ld.polygon([px(q) for q in pl], fill=(170, 215, 150))
for pl, stl in layout_blds:
    _ld.polygon([px(q) for q in pl], fill=_SC.get(stl, (160, 160, 175)), outline=(60, 60, 60))
for pl in extra_polys:
    _ld.polygon([px(q) for q in pl], fill=(120, 80, 50))
for p_, k_ in trees:
    x_, y_ = px(p_); _ld.ellipse([x_ - 2, y_ - 2, x_ + 2, y_ + 2], fill=(40, 110, 40))
_ld.line([px(q) for q in route_pts], fill=(0, 0, 0), width=3)
for a_, b_ in exit_segs:
    _ld.line([px(a_), px(b_)], fill=(255, 140, 0), width=4)
for lp_ in LOOPS:
    _ld.line([px(q) for q in lp_], fill=(90, 0, 140), width=2)
for cuts_, col_ in [(cuts1, (220, 0, 0)), (cuts2, (0, 60, 220))] + [(c_[3], (160, 0, 200)) for c_ in loop_cuts]:
    for a_, b_, main_ in cuts_:
        _ld.line([px(a_), px(b_)], fill=col_, width=5 if main_ else 3)
for m_ in markers:
    x_, y_ = px(Vector((m_.location.x, m_.location.y)))
    c_ = (255, 0, 0) if m_.name.startswith("ZombieSpawn") else (240, 200, 0) if m_.name.startswith("Generator") else \
        (0, 200, 220) if m_.name.startswith(("ExtractionZone", "HelicopterLanding")) else (0, 180, 0) if m_.name.startswith("PlayerSpawn") else None
    if c_:
        _ld.ellipse([x_ - 4, y_ - 4, x_ + 4, y_ + 4], fill=c_, outline=(0, 0, 0))
_ld.rectangle([px(Vector((XMIN, YMAX))), px(Vector((XMAX, YMIN)))], outline=(0, 0, 255), width=2)
_x0c, _y0c = [int(v) for v in px(Vector((XMIN - 15, YMAX + 15)))]; _x1c, _y1c = [int(v) for v in px(Vector((XMAX + 15, YMIN - 15)))]
_lim.crop((max(0, _x0c), max(0, _y0c), min(RW, _x1c), min(RH, _y1c))).save(os.path.join(ROOT, "preview", "map_layout.png"))

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "tools", "blender", "Icherisheher_MVP.blend"))
export_fbx(os.path.join(ROOT, "Assets", "Models", "Maps", "Icherisheher_MVP.fbx"), list(bpy.data.objects))
write_material_map()

if "--no-render" not in sys.argv:
    for o in bpy.data.objects:
        if o.name.endswith(("_LOD1", "_LOD2")):
            o.hide_render = True
    # yaxın plan: marşrutun 40%-də küçə səviyyəsindən, irəliyə baxış (gündüz)
    pc, dc = along(0.40); tc, _ = along(0.52)
    render_preview(os.path.join(ROOT, "preview", "map_closeup.png"), (pc.x, pc.y, 1.7), (tc.x, tc.y, 3.0), lens=20)
    cx, cy = (XMIN + XMAX) / 2, (YMIN + YMAX) / 2
    render_preview(os.path.join(ROOT, "preview", "map_aerial.png"), (cx - 60, cy - 220, 170), (cx, cy, 0), lens=28)
    pe, _ = along(0.86); pt, _ = along(1.0)
    render_preview(os.path.join(ROOT, "preview", "map_street.png"), (pe.x, pe.y, 1.7), (pt.x, pt.y, 12), lens=22, night=True)
    gc_ = G_XY - _gd * 16
    render_preview(os.path.join(ROOT, "preview", "map_gate.png"), (gc_.x, gc_.y, 2.2), (G_XY.x, G_XY.y, 5.5), lens=22)
    _OCCF = np.asarray(occ_im) > 0

    def los_cam(lc, min_d=12.0):
        """Abidəyə maneəsiz baxan, ən azı min_d m uzaqdakı marşrut nöqtəsi."""
        fl = min(range(101), key=lambda k: (along(k / 100.0)[0] - lc).length) / 100.0
        for k in (0, 1, -1, 2, -2, 3, -3, 4, -4, 5, -5, 6, -6, 8, -8, 10, -10, 13, -13):
            q = along(min(1.0, max(0.0, fl + k * 0.02)))[0]
            if (lc - q).length < min_d:
                continue
            if all(not at(_OCCF, q + (lc - q) * (i / 20.0)) for i in range(1, 13)):
                return q
        return None

    for lname, lc in landmarks.items():                       # real abidələr: görünən marşrut nöqtəsindən
        pr = los_cam(lc)
        if pr is None:
            pr = min((along(k / 100.0)[0] for k in range(101)), key=lambda q: (q - lc).length)
        render_preview(os.path.join(ROOT, "preview", f"map_{lname.lower()}.png"), (pr.x, pr.y, 1.7), (lc.x, lc.y, 4.5), lens=20)
    if green_polys:                                            # ən yaxın park (Xan bağı)
        gc = min((sum(pl, Vector((0.0, 0.0))) / len(pl) for pl, _ in green_polys if inside(sum(pl, Vector((0.0, 0.0))) / len(pl))),
                 key=lambda q: route_dist(q), default=None)
        if gc is not None:
            pr = min((along(k / 100.0)[0] for k in range(101)), key=lambda q: (q - gc).length)
            render_preview(os.path.join(ROOT, "preview", "map_garden.png"), (pr.x, pr.y, 1.7), (gc.x, gc.y, 2.5), lens=20)
    if arches:
        pa, da = along(max(0.0, arches[0][0] - 0.04)); ta, _ = along(arches[0][0])
        render_preview(os.path.join(ROOT, "preview", "map_arch.png"), (pa.x, pa.y, 1.7), (ta.x, ta.y, 3.2), lens=20)
