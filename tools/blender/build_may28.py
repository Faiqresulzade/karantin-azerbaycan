"""
Baku Quarantine - 28 May xəritəsi (OSM -> Blender -> FBX).
İstifadə: python build_may28.py data/may28.osm [--no-render]
Nəticə:  Assets/Models/Maps/May28_MVP.fbx, preview/may28_*.png

Marşrut (klassik zonaları, Unity GameSetup marşrut faizləri ilə işləyir):
  zona 1: Azadlıq pr. / Süleyman Rəhimov küç. (Tesla abidəsi) - başlanğıc
  zona 2: 28 May metrosunun girişləri, Vağzal meydanı (2 generator)
  zona 3: dəmiryol vağzalı və perronlar - "Son Qatar" evakuasiyası (qatar perrona gəlir)
Markerlər: PlayerSpawn_N, ZombieSpawn_N, Route_NNN, Generator_N, ZoneBarricade_1to2/2to3, BossSpawn,
ExtractionZone, ExtractionTrainStart/Stop, LampLight_N, FireBarrel_N, SmokeColumn_N, Blood_N.
"""
import sys, os, math, random, heapq
import xml.etree.ElementTree as ET
sys.path.insert(0, os.path.dirname(__file__))
import bpy, bmesh
from mathutils import Vector
from bq_lib import *
import build_props as P
from buildings import build_building_lods
import may28_kit as T
import facades as FA
import vegetation as VG
import asset_place as AP
import icheri_kit as K
import json

random.seed(28)
args = [a for a in sys.argv[1:] if not a.startswith("--")]
OSM = args[0] if args else os.path.join(ROOT, "data", "may28.osm")
OUT = os.path.join(ROOT, "Assets", "Models", "Maps", "May28_MVP.fbx")

# Marşrut (lat, lon): OSM bina konturları üzərində grid A* ilə planlaşdırılıb (binalardan >= 2.8 m məsafə),
# vağzalın qərb fasadı boyunca -> Vağzal meydanı -> Puşkin küçəsi -> perronlar. Bax tools/blender/maps/README.
ROUTE_LL = [
    (40.380878, 49.847234),
    (40.380968, 49.847387),
    (40.380986, 49.848059),
    (40.381131, 49.848472),
    (40.380633, 49.848602),
    (40.380235, 49.849132),
    (40.37991, 49.849286),
    (40.379358, 49.848955),
    (40.379358, 49.850371),
    (40.379774, 49.850913),
    (40.37981, 49.851019),
    (40.379882, 49.851019),
    (40.379937, 49.850948),
    (40.380461, 49.850948),
    (40.380597, 49.85076),
    (40.380688, 49.850807),
    (40.380859, 49.851066),
    (40.381294, 49.850925),
    (40.382144, 49.851951),
]
# köhnə istiqamət nöqtələri (yalnız sahənin mərkəzi üçün)
WAYPOINTS = [
    (40.380738, 49.847232),   # Azadlıq / Süleyman Rəhimov (Tesla abidəsi yanı)
    (40.380992, 49.848470),   # Süleyman Rəhimov küçəsi
    (40.380630, 49.848882),   # 28 May metro girişləri
    (40.380286, 49.849472),   # Vağzal meydanı
    (40.380738, 49.850297),   # vağzalın şərq tərəfi
    (40.381643, 49.851358),   # perronlar
    (40.382141, 49.851947),   # perronun sonu - evakuasiya
]
CORRIDOR = 26.0            # marşrutdan bu məsafəyə qədər detallı binalar
SKYLINE = 140.0            # bu məsafəyə qədər sadə siluet binalar (şəhər fonu)
MARGIN = 60.0
CHUNK = 50.0
FLOOR_H = 3.2

# ------------------------------------------------------------------ OSM oxu
root = ET.parse(OSM).getroot()
nodes = {n.get("id"): (float(n.get("lat")), float(n.get("lon")), {t.get("k"): t.get("v") for t in n.findall("tag")})
         for n in root.findall("node")}
ways = []
way_refs = {}
for w in root.findall("way"):
    refs = [nd.get("ref") for nd in w.findall("nd") if nd.get("ref") in nodes]
    tags = {t.get("k"): t.get("v") for t in w.findall("tag")}
    way_refs[w.get("id")] = refs
    if len(refs) >= 2:
        ways.append((w.get("id"), refs, tags))


def assemble_rings(parts):
    """Multipolygon "outer" yollarını qapalı halqalara birləşdirir."""
    segs = [list(p) for p in parts if len(p) >= 2]
    rings = []
    while segs:
        ring = segs.pop(0)
        changed = True
        while ring[0] != ring[-1] and changed:
            changed = False
            for i, s in enumerate(segs):
                if s[0] == ring[-1]: ring = ring + s[1:]
                elif s[-1] == ring[-1]: ring = ring + s[-2::-1]
                elif s[-1] == ring[0]: ring = s[:-1] + ring
                elif s[0] == ring[0]: ring = s[::-1][:-1] + ring
                else: continue
                segs.pop(i); changed = True; break
        if ring[0] == ring[-1] and len(ring) >= 4:
            rings.append(ring)
    return rings


for r in root.findall("relation"):
    tags = {t.get("k"): t.get("v") for t in r.findall("tag")}
    if tags.get("type") != "multipolygon":
        continue
    if not ("building" in tags or tags.get("highway") == "pedestrian" or tags.get("place") == "square"
            or tags.get("leisure") in ("park", "garden") or tags.get("landuse") == "grass"):
        continue
    outer = [way_refs.get(m.get("ref"), []) for m in r.findall("member") if m.get("type") == "way" and m.get("role") in ("outer", "")]
    for k, ring in enumerate(assemble_rings(outer)):
        ways.append((f"r{r.get('id')}_{k}", ring, tags))

LAT0 = sum(p[0] for p in WAYPOINTS) / len(WAYPOINTS); LON0 = sum(p[1] for p in WAYPOINTS) / len(WAYPOINTS)
KX = 111320 * math.cos(math.radians(LAT0)); KY = 110540


def xy(nid):
    la, lo, _ = nodes[nid]
    return Vector(((lo - LON0) * KX, (la - LAT0) * KY))


def ll2xy(ll):
    return Vector(((ll[1] - LON0) * KX, (ll[0] - LAT0) * KY))


WP = [ll2xy(p) for p in WAYPOINTS] + [ll2xy(p) for p in ROUTE_LL]      # sahə: həm köhnə nöqtələr, həm planlaşdırılmış marşrut
XMIN = min(p.x for p in WP) - MARGIN; XMAX = max(p.x for p in WP) + MARGIN
YMIN = min(p.y for p in WP) - MARGIN; YMAX = max(p.y for p in WP) + MARGIN
print(f"Sahə: {XMAX - XMIN:.0f} m x {YMAX - YMIN:.0f} m")


def underground(tags):
    """Tunel, yeraltı keçid, bina içindən keçən yol - səth marşrutu və asfalt üçün yararsız."""
    if tags.get("tunnel") in ("yes", "building_passage", "culvert") or tags.get("indoor") == "yes":
        return True
    lay = tags.get("layer", "0").split(";")[0].strip()
    lvl = tags.get("level", "0").split(";")[0].strip()
    return lay.startswith("-") or lvl.startswith("-")


def inside(p, pad=0.0):
    return XMIN - pad <= p.x <= XMAX + pad and YMIN - pad <= p.y <= YMAX + pad


def clip_seg(a, b, pad=0.0):
    """Seqmenti sahənin düzbucağına kəsir (Liang-Barsky). Kənardadırsa None."""
    x0, y0, x1, y1 = XMIN - pad, YMIN - pad, XMAX + pad, YMAX + pad
    d = b - a; t0, t1 = 0.0, 1.0
    for p_, q_ in ((-d.x, a.x - x0), (d.x, x1 - a.x), (-d.y, a.y - y0), (d.y, y1 - a.y)):
        if abs(p_) < 1e-12:
            if q_ < 0: return None
            continue
        r = q_ / p_
        if p_ < 0: t0 = max(t0, r)
        else: t1 = min(t1, r)
        if t0 > t1: return None
    return a + d * t0, a + d * t1


def poly_area(pts):
    return 0.5 * sum(pts[i].x * pts[i - 1].y - pts[i - 1].x * pts[i].y for i in range(len(pts)))


def _pip(p, poly):
    c = False; n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[i - 1]
        if (a.y > p.y) != (b.y > p.y) and p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y + 1e-12) + a.x:
            c = not c
    return c


reset_scene()
static_objs = []
decor_objs = []
markers = []
lod_objs = []


def empty(name, loc, size=1.0, shape='PLAIN_AXES'):
    e = bpy.data.objects.new(name, None)
    e.location = (loc[0], loc[1], loc[2] if len(loc) > 2 else 0)
    e.empty_display_type = shape; e.empty_display_size = size
    bpy.context.scene.collection.objects.link(e); markers.append(e)
    return e


AP.init(ROOT, empty, lamp_kind="lamp_modern")


# ------------------------------------------------------------------ Marşrut: nöqtələr arası Dijkstra
WALK = {"footway", "pedestrian", "steps", "service", "residential", "living_street", "path", "unclassified",
        "tertiary", "secondary", "primary", "secondary_link", "tertiary_link", "cycleway"}
# bina konturları (marşrut binaların içindən keçməsin: OSM-də bina içi dəhlizlər çox vaxt adi footway kimidir)
BLD_POLYS = []
for wid, refs, tags in ways:
    if "building" in tags and refs[0] == refs[-1] and len(refs) >= 4:
        pp_ = [xy(r) for r in refs[:-1]]
        BLD_POLYS.append((min(q.x for q in pp_), min(q.y for q in pp_), max(q.x for q in pp_), max(q.y for q in pp_), pp_))


def in_building(p, shrink=0.8):
    for x0, y0, x1, y1, poly in BLD_POLYS:
        if x0 + shrink <= p.x <= x1 - shrink and y0 + shrink <= p.y <= y1 - shrink and _pip(p, poly):
            return True
    return False


graph = {}
for wid, refs, tags in ways:
    if (tags.get("highway") not in WALK and tags.get("railway") != "platform") or underground(tags):
        continue
    for i in range(len(refs) - 1):
        a, b = refs[i], refs[i + 1]
        pa_, pb_ = xy(a), xy(b)
        L = (pa_ - pb_).length
        if in_building((pa_ + pb_) / 2) or (L > 6 and (in_building(pa_ + (pb_ - pa_) * 0.25) or in_building(pa_ + (pb_ - pa_) * 0.75))):
            continue
        graph.setdefault(a, []).append((b, L)); graph.setdefault(b, []).append((a, L))


def shortest(pa, pb):
    if not graph:
        return [pa, pb]
    s_ = min(graph, key=lambda n: (xy(n) - pa).length); t_ = min(graph, key=lambda n: (xy(n) - pb).length)
    dist = {s_: 0.0}; prev = {}; pq = [(0.0, s_)]
    while pq:
        d, u = heapq.heappop(pq)
        if u == t_: break
        if d > dist.get(u, 1e18): continue
        for v, w in graph[u]:
            if d + w < dist.get(v, 1e18):
                dist[v] = d + w; prev[v] = u; heapq.heappush(pq, (d + w, v))
    if t_ not in dist or dist[t_] > 2.6 * (pb - pa).length + 40:
        return [pa, pb]                                   # yol tapılmadı / çox dolanbacdır - düz xətt
    ids = [t_]
    while ids[-1] != s_: ids.append(prev[ids[-1]])
    return [pa] + [xy(n) for n in reversed(ids)] + [pb]


route_pts = [ll2xy(p) for p in ROUTE_LL]
# çox kəskin geri dönüşləri sadələşdir (Dijkstra snap-ı)
clean = [route_pts[0]]
for q in route_pts[1:]:
    if len(clean) >= 2 and (q - clean[-2]).length < (clean[-1] - clean[-2]).length * 0.5:
        clean[-1] = q
    else:
        clean.append(q)
route_pts = clean
route_len = [0.0]
for i in range(1, len(route_pts)):
    route_len.append(route_len[-1] + (route_pts[i] - route_pts[i - 1]).length)
print(f"Marşrut: {len(route_pts)} nöqtə, {route_len[-1]:.0f} m")


def along(f):
    s = max(0.0, min(1.0, f)) * route_len[-1]
    for i in range(1, len(route_pts)):
        if route_len[i] >= s:
            a, b = route_pts[i - 1], route_pts[i]
            t = (s - route_len[i - 1]) / max(1e-6, route_len[i] - route_len[i - 1])
            d = (b - a).normalized() if (b - a).length > 1e-6 else Vector((1, 0))
            return a + (b - a) * t, d
    return route_pts[-1], (route_pts[-1] - route_pts[-2]).normalized()


def perp(d):
    return Vector((d.y, -d.x))


def route_dist(p):
    best = 1e9
    for i in range(1, len(route_pts)):
        a, b = route_pts[i - 1], route_pts[i]; d = b - a; L2 = d.length_squared or 1e-9
        t = max(0.0, min(1.0, (p - a).dot(d) / L2)); best = min(best, (a + d * t - p).length)
    return best


# ------------------------------------------------------------------ Binalar
route_samples = []
for i_ in range(1, len(route_pts)):
    a_, b_ = route_pts[i_ - 1], route_pts[i_]
    n_ = max(1, int((b_ - a_).length // 2.0))
    route_samples += [a_ + (b_ - a_) * (k_ / n_) for k_ in range(n_ + 1)]
SPECS = {}
_sp_path = os.path.join(os.path.dirname(__file__), "maps", "may28_specs.json")
if os.path.exists(_sp_path):
    SPECS = {k: v for k, v in json.load(open(_sp_path, encoding="utf-8")).items() if not k.startswith("_")}
buildings = []         # detallı: (pts, h, c, tags) - tags["_id"] = OSM id
skyline = []           # fon binaları (oyunçu çata bilmir): sadələşdirilmiş fasad (detail="far")
canopies = []          # dayanaq/perron örtükləri: altından keçmək olur
for wid, refs, tags in ways:
    is_part = "building:part" in tags and "building" not in tags
    if ("building" not in tags and not is_part) or refs[0] != refs[-1] or tags.get("building") == "construction":
        continue
    is_canopy = tags.get("building") == "roof" or tags.get("amenity") == "shelter" or tags.get("covered") == "yes"
    tags = dict(tags); tags["_id"] = wid; tags["_part"] = is_part
    pts = [xy(r) for r in refs[:-1]]
    if len(pts) < 3:
        continue
    c = sum(pts, Vector((0.0, 0.0))) / len(pts)
    A = abs(poly_area(pts))
    if A < 8 or not inside(c, 80):
        continue
    if tags.get("height", "").replace(".", "").isdigit():
        h = float(tags["height"])
    elif tags.get("building:levels", "").isdigit():
        h = int(tags["building:levels"]) * FLOOR_H
    else:
        h = random.choice([3, 4, 5, 5, 9]) * FLOOR_H if A > 150 else random.choice([1, 2, 3]) * FLOOR_H
    rd = route_dist(c)
    if is_canopy:
        if rd <= SKYLINE and inside(c, 40):
            canopies.append((pts, c, tags))
        continue
    # marşrutun üstünə düşən bina (OSM keçid, tağ və s.) - keçid boş qalsın
    if any(route_dist(q) < 1.5 for q in pts) and A < 400 and tags.get("building") != "train_station":
        continue
    # marşrut bu binanın içindən keçirsə (qrafdan kənar düz xətt hissəsi) - bina çıxarılır, keçid açıq qalsın
    if any(_pip(q, pts) for q in route_samples):
        print("Marşrut binadan keçir, çıxarıldı:", tags.get("name", wid), f"{A:.0f} m2")
        continue
    if not is_part and any(_pip(c, b[0]) or _pip(b[2], pts) for b in buildings + skyline if not b[3].get("_part")):
        continue
    if wid in SPECS or rd <= CORRIDOR + 8:
        buildings.append((pts, min(h, 62.0), c, tags))
    elif rd <= SKYLINE and inside(c, 40):
        skyline.append((pts, min(h, 55.0), c, tags))
print("Binalar: detallı", len(buildings), "| fon", len(skyline), "| örtük", len(canopies),
      "| spec ilə:", sum(1 for b in buildings if b[3]["_id"] in SPECS), "/", len(SPECS))
print("Marşrut nöqtələri:", [(round(q.x), round(q.y)) for q in route_pts])

# rasterlər: gizli divarlar (bitişik binalar) üçün tutum xəritəsi
import numpy as np
from PIL import Image, ImageDraw
RES = 0.5
RW, RH = int((XMAX - XMIN + 160) / RES) + 1, int((YMAX - YMIN + 160) / RES) + 1
OX, OY = XMIN - 80, YMAX + 80


def px(p):
    return ((p.x - OX) / RES, (OY - p.y) / RES)


occ_im = Image.new("L", (RW, RH), 0); occ_d = ImageDraw.Draw(occ_im)
for pts, h, c, tags in buildings + skyline:
    occ_d.polygon([px(q) for q in pts], fill=255)

# ---- Microsoft ML bina konturları (ODbL): OSM-də çəkilməmiş evlər (stansiyanın şimal-qərbindəki köhnə məhəllə və s.)
import msgaps
ms_path = os.path.splitext(OSM)[0] + "_ms.geojson"
if os.path.exists(ms_path):
    _st = Image.new("L", (RW, RH), 0); _sd = ImageDraw.Draw(_st)
    _op = Image.new("L", (RW, RH), 0); _odr = ImageDraw.Draw(_op)
    _SW = {"trunk": 16, "primary": 14, "secondary": 11, "tertiary": 9, "residential": 5.5, "service": 5, "pedestrian": 5,
           "living_street": 5, "unclassified": 6}
    _segs = []
    for wid, refs, tags in ways:
        _pp = [xy(r) for r in refs]
        if tags.get("highway") and not (tags.get("area") == "yes" and refs[0] == refs[-1]):
            _sd.line([px(q) for q in _pp], fill=255, width=max(1, int(_SW.get(tags["highway"], 3.2) / RES)))
            _segs += [((a_.x, a_.y), (b_.x, b_.y)) for a_, b_ in zip(_pp[:-1], _pp[1:])]
        if tags.get("railway") == "rail":
            _sd.line([px(q) for q in _pp], fill=255, width=int(3.5 / RES))
        if refs[0] == refs[-1] and len(refs) > 3 and "building" not in tags and not tags.get("place") and (
                tags.get("leisure") in ("park", "garden", "playground") or tags.get("landuse") in ("grass", "forest")
                or "area:highway" in tags or (tags.get("highway") in ("pedestrian", "footway") and tags.get("area") == "yes")
                or tags.get("amenity") == "parking" or tags.get("railway") == "platform" or tags.get("public_transport") == "platform"):
            _odr.polygon([px(q) for q in _pp], fill=255)
    _ms = msgaps.load(ms_path, lambda la, lo: tuple(ll2xy((la, lo))))
    _rm = msgaps.route_mask([(q.x, q.y) for q in route_pts], (RH, RW), OX, OY, RES, 3.5)
    _out = msgaps.compute(_ms, np.asarray(occ_im) > 0, np.asarray(_st) > 0, np.asarray(_op) > 0, OX, OY, RES,
                          lambda x, y: inside(Vector((x, y)), 40) and route_dist(Vector((x, y))) <= SKYLINE, _segs, _rm)
    _spec_b = [(b[0], SPECS[b[3]["_id"]]) for b in buildings + skyline if b[3]["_id"] in SPECS]
    nadd = 0
    for k_, (pp_, kind_) in enumerate(_out):
        pts = [Vector(q) for q in pp_]
        c = sum(pts, Vector((0.0, 0.0))) / len(pts)
        ov_ = None
        for sp_pts, o_ in _spec_b:                            # abidəyə bitişik hissə - onun üslubu
            if _pip(c, sp_pts) or min(min((q - sp_pts[i]).length for i in range(len(sp_pts))) for q in pts) < 2.0:
                ov_ = dict(o_); break
        Rk = random.Random(k_ * 17 + 3)
        lv = Rk.choices([1, 2, 3, 4], [0.3, 0.4, 0.2, 0.1])[0]
        tg = {"building": "yes", "building:levels": str(lv), "_id": f"ms{k_}", "_part": False, "_ov": ov_}
        (buildings if route_dist(c) <= CORRIDOR + 8 else skyline).append((pts, lv * FLOOR_H, c, tg))
        occ_d.polygon([px(q) for q in pts], fill=255)
        nadd += 1
    print(f"MS konturları: {len(_ms)}, əlavə binalar: {nadd}")
OCC = np.asarray(occ_im) > 0


def is_hidden(p):
    x, y = px(p); x, y = int(x), int(y)
    return 0 <= x < RW and 0 <= y < RH and OCC[y, x]


station_objs = []
interior_s = []
bld_idx = 0
style_count = {}
for pts, h, c, tags, detail in [b + ("full",) for b in buildings] + [b + ("far",) for b in skyline]:
    levels = int(tags["building:levels"]) if tags.get("building:levels", "").isdigit() else max(1, int(round(h / FLOOR_H)))
    A_ = abs(poly_area(pts))
    ov = tags.get("_ov") or SPECS.get(tags["_id"])
    style = ov["style"] if ov and "style" in ov else FA.default_style(tags, levels, A_, "may28")
    R_ = random.Random(bld_idx * 31 + 5)
    spec = FA.make_spec(style, (ov or {}).get("floors", levels), R_, {k: v for k, v in (ov or {}).items() if k not in ("style", "floors", "landmark")})
    if ov and ov.get("landmark") and not tags.get("_ov") and detail == "full":
        empty(f"Landmark_{ov['landmark']}", (c.x, c.y, 0), 3, 'CUBE')
    landmark = ov is not None
    rd_ = R_.random()
    dmg = 0 if (landmark or rd_ < 0.35) else (1 if rd_ < 0.85 else 2)
    door_fn = None
    if detail == "full" and not ov and len(interior_s) < 4 and style in FA.INTERIOR_STYLES and 30 <= A_ <= 420:
        d_, s_ = FA.route_pos(c, route_pts)
        if d_ <= 18 and all(abs(s_ - x) >= 45 for x in interior_s):
            door_fn = lambda q: route_dist(q) < 14
    try:
        n_int = len(FA.INTERIORS)
        objs_, hh_ = FA.build(pts, spec, bld_idx, is_hidden, dmg, detail=detail, interior=door_fn)
        if len(FA.INTERIORS) > n_int:
            interior_s.append(FA.route_pos(c, route_pts)[1])
    except Exception as e:                                   # fasad xətası xəritəni dayandırmasın
        print("!!! fasad xətası", tags["_id"], style, e)
        objs_ = build_building_lods(pts, h, bld_idx, random.Random(bld_idx), is_hidden, 1)
    lod_objs.append(objs_)
    style_count[style] = style_count.get(style, 0) + 1
    if style == "moorish" and detail == "full":
        station_objs.append((objs_[0], c))
    bld_idx += 1
for pts, c, tags in canopies:
    lod_objs.append(FA.build_canopy(pts, bld_idx)); bld_idx += 1
print("Üslublar:", style_count, "| örtüklər:", len(canopies))
for k, it in enumerate(FA.INTERIORS):                       # otaq: tavanda lampa, kadr üçün marker
    cx, cy = it["center"]
    empty(f"LampLight_int{k}", (cx, cy, it["h"] - 0.35), 0.3, 'SPHERE')
    ox, oy = it["out"]
    empty(f"Interior_{k}", (it["door"][0] + ox * 2.2, it["door"][1] + oy * 2.2, 1.6), 0.5, 'CUBE')
print("İçəri girilən otaqlar:", len(FA.INTERIORS))

# ------------------------------------------------------------------ Yer, yollar, meydanlar
gbm = bmesh.new()
gfar = ground_plane(gbm, (XMIN - 12, YMIN - 12, XMAX + 12, YMAX + 12), (XMIN - 150, YMIN - 150, XMAX + 150, YMAX + 150))
road_widths = {"trunk": 16, "primary": 14, "secondary": 11, "tertiary": 9, "residential": 7, "unclassified": 6, "service": 5, "secondary_link": 7}
road_segments = []
for wid, refs, tags in ways:
    hw = tags.get("highway")
    if not hw or underground(tags):
        continue
    pts = [xy(r) for r in refs]
    if refs[0] == refs[-1] and hw == "pedestrian" and len(pts) > 3:          # meydan (sahə)
        if inside(sum(pts, Vector((0.0, 0.0))) / len(pts), 20):
            FA._cap(gbm, FA._ccw([Vector((q.x, q.y)) for q in pts[:-1]]), 0.015, 2)   # çökük (concave) n-gon yox: üçbucaqlar
        continue
    for i in range(len(pts) - 1):
        a, b = pts[i], pts[i + 1]
        if not (inside(a, 30) or inside(b, 30)):
            continue
        road_segments.append((a, b, hw, refs[i], refs[i + 1]))
        if hw in road_widths:
            d = b - a
            if d.length < 0.2:
                continue
            m = (a + b) / 2
            ang = math.atan2(d.y, d.x); t_ = d.normalized(); n_ = Vector((-t_.y, t_.x)); w_ = road_widths[hw]
            add_box(gbm, (d.length + 0.6, w_, 0.03), loc=(m.x, m.y, 0), rot_z=ang, mat=1)
            if w_ >= 9:                                                   # yol nişanları: qırıq orta xətt
                k_ = 1.0
                while k_ < d.length - 1.0:
                    q_ = a + t_ * k_
                    add_box(gbm, (2.6, 0.14, 0.012), loc=(q_.x, q_.y, 0.03), rot_z=ang, mat=3)
                    k_ += 6.0
# piyada keçidləri (OSM highway=crossing): zebra
zebras = 0
for nid, (la, lo, tg) in nodes.items():
    if tg.get("highway") != "crossing" and tg.get("crossing") is None:
        continue
    q_ = ll2xy((la, lo))
    if not inside(q_, 10):
        continue
    best_ = None
    for a, b, hw, _, _ in road_segments:
        if hw not in road_widths:
            continue
        d = b - a; L2 = d.length_squared or 1e-9
        t = max(0.0, min(1.0, (q_ - a).dot(d) / L2)); dd = (a + d * t - q_).length
        if dd < 2.0 and (best_ is None or dd < best_[0]):
            best_ = (dd, d.normalized(), road_widths[hw])
    if best_ is None:
        continue
    _, t_, w_ = best_
    ang = math.atan2(t_.y, t_.x)
    for k in range(-int(w_ / 2 / 0.9), int(w_ / 2 / 0.9) + 1):
        c_ = q_ + Vector((-t_.y, t_.x)) * (k * 0.9)
        add_box(gbm, (2.8, 0.45, 0.012), loc=(c_.x, c_.y, 0.03), rot_z=ang + math.pi / 2 + math.pi / 2, mat=3)
    zebras += 1
print("Piyada keçidləri:", zebras)
drop_undersides(gbm, 0.031)
go = new_obj("Ground", gbm, ["M_PlatformConcrete", "M_Asphalt", "M_Cobblestone", "M_RoadPaint", "M_Concrete"]); finalize(go); static_objs.append(go)
go = new_obj("GroundFar", gfar, ["M_PlatformConcrete"]); finalize(go); static_objs.append(go)

# ------------------------------------------------------------------ Parklar və çəmənliklər (OSM): ot, bordür, ağaclar
park_bm = bmesh.new(); trunk_bms, canopy_bms = {}, {}
TR = random.Random(5)
n_trees = 0
for wid, refs, tags in ways:
    if refs[0] != refs[-1] or len(refs) < 4 or "building" in tags:
        continue
    if not (tags.get("leisure") in ("park", "garden") or tags.get("landuse") in ("grass", "forest")):
        continue
    poly = [xy(r) for r in refs[:-1]]
    c_ = sum(poly, Vector((0.0, 0.0))) / len(poly)
    if not inside(c_, 40):
        continue
    pp_ = clip_poly(FA._ccw([Vector((q.x, q.y)) for q in poly]), XMIN - 150, YMIN - 150, XMAX + 150, YMAX + 150)
    if len(pp_) >= 3:
        FA._cap(park_bm, pp_, 0.05 if tags.get("landuse") == "grass" else 0.06, 0)
    for i in range(len(pp_)):
        a_, b_ = pp_[i], pp_[(i + 1) % len(pp_)]
        if (b_ - a_).length < 0.3 or not inside((a_ + b_) / 2, 149.5):
            continue
        K.Wall(a_, b_).box(park_bm, (b_ - a_).length / 2, 0.12, 0, ((b_ - a_).length, 0.25, 0.2), 1)
    xs_ = [q.x for q in poly]; ys_ = [q.y for q in poly]
    y_ = min(ys_) + 3
    while y_ < max(ys_) - 2:
        x_ = min(xs_) + 3
        while x_ < max(xs_) - 2:
            p_ = Vector((x_ + TR.uniform(-2.5, 2.5), y_ + TR.uniform(-2.5, 2.5)))
            if _pip(p_, poly) and FA._edge_dist(p_, poly) > 1.5 and route_dist(p_) > 3.0:
                key = (int((p_.x - XMIN) // CHUNK), int((p_.y - YMIN) // CHUNK))
                tk_ = TR.choices(["plane", "pine", "cypress"], [0.6, 0.25, 0.15])[0]
                if not AP.tree(tk_, p_, TR):          # yüksək poliqonlu xarici ağac yoxdursa prosedural
                    VG.add_tree(trunk_bms.setdefault(key, bmesh.new()), canopy_bms.setdefault(key, bmesh.new()), p_, tk_, TR)
                n_trees += 1
            x_ += 9.0
        y_ += 9.0
if park_bm.verts:
    po_ = new_obj("Parks", park_bm, ["M_Grass", "M_TrimStone"]); finalize(po_); static_objs.append(po_)
else:
    park_bm.free()
for key, tb in trunk_bms.items():
    o_ = new_obj(f"Trunks_{key[0]}_{key[1]}", tb, VG.TRUNK_MATS); finalize(o_); static_objs.append(o_)
for key, cb in canopy_bms.items():
    o_ = new_obj(f"Canopy_{key[0]}_{key[1]}", cb, VG.CANOPY_MATS); finalize(o_); decor_objs.append(o_)
print("Parklar/çəmənlik ağacları:", n_trees)

# ------------------------------------------------------------------ Dəmiryol: relslər, perronlar
rail_bm = bmesh.new()
rail_lines = []
for wid, refs, tags in ways:
    if tags.get("railway") not in ("rail", "light_rail") or tags.get("tunnel") == "yes":
        continue
    pts = [xy(r) for r in refs]
    for i in range(len(pts) - 1):
        cs = clip_seg(pts[i], pts[i + 1], 10)
        if cs is None or (cs[1] - cs[0]).length < 0.3:
            continue
        a, b = cs
        near = min(route_dist(a), route_dist(b)) < 90
        T.rail_segment(rail_bm, a, b, sleepers=near)
        rail_lines.append((a, b))
if rail_bm.verts:
    ro = new_obj("Static_Rails", rail_bm, T.RAIL_MATS); finalize(ro); static_objs.append(ro)
else:
    rail_bm.free()
plat_n = 0
platform_lines = []
for wid, refs, tags in ways:
    if tags.get("railway") != "platform":
        continue
    pts = [xy(r) for r in refs]
    if refs[0] == refs[-1] and len(pts) > 3:                       # sahə: ən uzun ox boyunca
        c = sum(pts[:-1], Vector((0.0, 0.0))) / (len(pts) - 1)
        far = max(pts, key=lambda q: (q - c).length)
        d = (far - c).normalized()
        L = max((q - c).dot(d) for q in pts) - min((q - c).dot(d) for q in pts)
        wdt = max(4.0, min(9.0, abs(poly_area(pts[:-1])) / max(1.0, L)))
        pts = [c - d * L / 2, c + d * L / 2]
    else:
        wdt = 7.0
    # xətti perron: yaxın seqmentləri birləşdir (qısa OSM parçaları), sonra sahəyə kəs
    merged_pts = [pts[0]]
    for q in pts[1:]:
        if len(merged_pts) >= 2:
            d1 = (merged_pts[-1] - merged_pts[-2]).normalized(); d2 = (q - merged_pts[-1])
            if d2.length > 1e-6 and d1.dot(d2.normalized()) > 0.985:
                merged_pts[-1] = q; continue
        merged_pts.append(q)
    for i in range(len(merged_pts) - 1):
        cs = clip_seg(merged_pts[i], merged_pts[i + 1], 0)
        if cs is None or (cs[1] - cs[0]).length < 3:
            continue
        a, b = cs
        ob = T.build_platform(a, b, width=wdt, canopy=(b - a).length > 12, name=f"Platform_{plat_n}")
        if ob:
            static_objs.append(ob); platform_lines.append((a, b)); plat_n += 1
print("Rels seqmenti:", len(rail_lines), "| perron:", plat_n)

# ------------------------------------------------------------------ Prop şablonları
templates = {
    "barrier": P.build_concrete_barrier(), "sandbag": P.build_sandbag_wall(),
    "barricade": P.build_quarantine_barricade(), "generator": P.build_generator(),
    "checkpoint": P.build_checkpoint(), "car": P.build_car(), "lamp": P.build_street_lamp(),
    "barrel": P.build_barrel(), "metro": T.build_metro_entrance(), "wagon": T.build_wagon(),
    "loco": T.build_locomotive(), "bus": T.build_bus(), "kiosk": T.build_kiosk(), "pole": T.build_catenary_pole(),
    "hoarding": P.build_hoarding(),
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
variant("wagon", "wagon_burnt", {0: "M_Burnt", 1: "M_GlassBroken", 4: "M_Burnt"})
variant("bus", "bus_burnt", {0: "M_Burnt", 1: "M_GlassBroken"})
for t in templates.values():
    t.hide_render = True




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


bpolys = []
for pts, h, c, tags in buildings:
    xs = [q.x for q in pts]; ys = [q.y for q in pts]
    bpolys.append((min(xs), min(ys), max(xs), max(ys), pts))
for a, b in platform_lines:                                       # perronlar da "bloklanmış" sayılır
    d = (b - a).normalized(); n_ = Vector((-d.y, d.x)) * 3.6
    poly = [a - n_, b - n_, b + n_, a + n_]
    bpolys.append((min(q.x for q in poly), min(q.y for q in poly), max(q.x for q in poly), max(q.y for q in poly), poly))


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


def on_rail(p, pad=2.2):
    for a, b in rail_lines:
        d = b - a; L2 = d.length_squared or 1e-9
        t = max(0, min(1, (p - a).dot(d) / L2))
        if (a + d * t - p).length < pad:
            return True
    return False


def free_spot(p, side_dir, max_off=7.0, pad=0.8):
    for k in [0, 1, -1, 2, -2, 3, -3, 4, -4, 5, -5, 6, -6, 7, -7, 8, -8]:
        q = p + side_dir * k
        if abs(k) <= max_off and inside(q, -2) and not blocked(q, pad) and not on_rail(q):
            return q
    return None


for i, q in enumerate(route_pts):
    empty(f"Route_{i:03d}", (q.x, q.y, 0.1), 0.4, 'PLAIN_AXES')


def barricade_line(f, name):
    p, d = along(f); sd = perp(d)
    w_l = next((k for k in range(1, 16) if blocked(p + sd * k, 0.3) or on_rail(p + sd * k, 1.0)), 8)
    w_r = next((k for k in range(1, 16) if blocked(p - sd * k, 0.3) or on_rail(p - sd * k, 1.0)), 8)
    k = -w_r + 1.0
    while k <= w_l - 1.0:
        place("barricade", p + sd * k, math.atan2(sd.y, sd.x), static=False); k += 2.0
    empty(name, (p.x, p.y, 0), 3, 'CUBE')


# ------------------------------------------------------------------ Zona 1: başlanğıc (blokpost, oyunçu spawn-ları)
p0, d0 = along(0.05); s0 = perp(d0)
cp = free_spot(p0 + s0 * 5, s0, 5, 1.8)
if cp:
    place("checkpoint", cp, math.atan2(d0.y, d0.x))
for f, kk in ((0.08, 1), (0.08, -1), (0.11, 1), (0.11, -1)):
    p, d = along(f); q = free_spot(p + perp(d) * kk * 3.0, perp(d) * kk, 3, 1.4)
    if q:
        place("sandbag", q, math.atan2(d.y, d.x) + math.pi / 2)
for i in range(4):
    p, d = along(0.015 + i * 0.01)
    empty(f"PlayerSpawn_{i + 1}", (p.x, p.y, 0.1), 0.5, 'SINGLE_ARROW')
# Tesla abidəsi (sadə postament + obelisk; real heykəl deyil)
for nid, (la, lo, tg) in nodes.items():
    if tg.get("historic") == "monument" and "tesla" in tg.get("name", "").lower():
        mp = ll2xy((la, lo))
        if inside(mp, -5) and not blocked(mp, 1.0):
            mbm = bmesh.new()
            add_box(mbm, (2.4, 2.4, 1.2), loc=(mp.x, mp.y, 0), mat=0)
            add_box(mbm, (1.4, 1.4, 1.6), loc=(mp.x, mp.y, 1.2), mat=0)
            add_cyl(mbm, 0.45, 0.25, 3.2, loc=(mp.x, mp.y, 2.8), seg=12, mat=1)
            mo = new_obj("SM_Monument", mbm, ["M_Ashlar", "M_Iron"]); finalize(mo); static_objs.append(mo)
            bpolys.append((mp.x - 1.4, mp.y - 1.4, mp.x + 1.4, mp.y + 1.4,
                           [mp + Vector((-1.3, -1.3)), mp + Vector((1.3, -1.3)), mp + Vector((1.3, 1.3)), mp + Vector((-1.3, 1.3))]))
        break

# ---- zona sərhədləri: marşrutu kəsən xətt + paralel küçə/meydanlardan keçid qalmasın deyə əlavə barrikadalar (zones.py)
import zones as ZN
from scipy import ndimage
D_PLAY = 40.0                                                   # oynanan dəhliz: marşrutdan 40 m (meydanlar genişdir)
_walk = ~ndimage.binary_dilation(np.asarray(occ_im) > 0, iterations=1)
_x0, _y0 = [int(v) for v in px(Vector((XMIN + 0.6, YMAX - 0.6)))]
_x1, _y1 = [int(v) for v in px(Vector((XMAX - 0.6, YMIN + 0.6)))]
_G0 = ZN.Grid(_walk, OX, OY, RES)
PLAY, EXITS = ZN.play_region(_G0, _walk, [(q.x, q.y) for q in route_pts], D_PLAY, (_x0, _y0, _x1, _y1))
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
    _pl = [a_ - nrm_, b_ - nrm_, b_ + nrm_, a_ + nrm_]
    bpolys.append((min(q.x for q in _pl), min(q.y for q in _pl), max(q.x for q in _pl), max(q.y for q in _pl), _pl))
    if L_ >= 2.0:
        mid_ = (a_ + b_) / 2
        rp_ = min(route_pts, key=lambda q: (q - mid_).length)
        exit_spawns.append(mid_ + (rp_ - mid_).normalized() * 2.5)
print(f"Oynanan dəhliz: {D_PLAY:.0f} m, sahə {PLAY.sum() * RES * RES:.0f} m², çıxış hasarları {len(exit_segs)}")
ZG = ZN.Grid(PLAY, OX, OY, RES)
P_START = ZG.walk_point(along, 0.02, 0.12)
P_END = ZG.walk_point(along, 0.985, 0.85)                       # son nöqtə qalanın/binanın içində ola bilər
Z2P = ZG.walk_point(along, 0.48, 0.40)                         # 2-ci zonanın nümayəndə nöqtəsi
_conn = (not ZG.separated(ZG.m, P_START, P_END), not ZG.separated(ZG.m, P_START, Z2P))
print("Dəhliz əlaqəli (kəsiksiz): başlanğıc-son", _conn[0], "| başlanğıc-zona2", _conn[1])
if not all(_conn):
    print("!!! DƏHLİZ KƏSİLİB: marşrutun gedilməz nöqtələri (faiz):", [k / 200.0 for k in range(201) if not ZG.ok(along(k / 200.0)[0])][:40])


def place_cut(a, b, tag):
    d = b - a; L = d.length
    n = max(1, int(round(L / 2.0)))
    for k in range(n):
        ob = place("barricade", a + d * ((k + 0.5) / n), math.atan2(d.y, d.x), static=False)
        ob.name = f"SM_QuarantineBarricade_{tag}"


F1, cuts1, M1, sep1 = ZN.split_zone(ZG, ZG.m, along, 0.30, P_START, Z2P, span=0.05, max_extra=8)
for a, b, _ in cuts1:
    place_cut(a, b, "Z12")
_p = along(F1)[0]; empty("ZoneBarricade_1to2", (_p.x, _p.y, 0), 3, 'CUBE')
print(f"Zona 1|2: f={F1:.2f}, xətlər {len(cuts1)} ({', '.join(f'{(a - b).length:.0f}m' for a, b, _ in cuts1)}), ayrıldı: {sep1}")
F2, cuts2, M12, sep2 = ZN.split_zone(ZG, M1, along, 0.66, Z2P, P_END, span=0.05, max_extra=8)
for a, b, _ in cuts2:
    place_cut(a, b, "Z23")
_p = along(F2)[0]; empty("ZoneBarricade_2to3", (_p.x, _p.y, 0), 3, 'CUBE')
print(f"Zona 2|3: f={F2:.2f}, xətlər {len(cuts2)} ({', '.join(f'{(a - b).length:.0f}m' for a, b, _ in cuts2)}), ayrıldı: {sep2}")
ZLAB, ZIDS = ZN.component_ids(ZG, M12, [P_START, Z2P, P_END])
print("Zona komponentləri:", ZIDS, "| hamısı ayrı:", len(set(ZIDS)) == 3 and 0 not in ZIDS)


def route_frac(p):
    best, bf = 1e9, 0.0
    for i in range(1, len(route_pts)):
        a, b = route_pts[i - 1], route_pts[i]; d = b - a; L2 = d.length_squared or 1e-9
        t = max(0.0, min(1.0, (p - a).dot(d) / L2)); dd = (a + d * t - p).length
        if dd < best:
            best, bf = dd, (route_len[i - 1] + t * (route_len[i] - route_len[i - 1])) / route_len[-1]
    return bf


def zone_consistent(p):
    s_ = ZG.snap(p, M12, 2.0)
    if s_ is None:
        return False
    z = 0 if route_frac(p) < F1 else (1 if route_frac(p) < F2 else 2)
    return int(ZLAB[s_[1], s_[0]]) == ZIDS[z]

# ------------------------------------------------------------------ Zona 2: metro girişləri + 2 generator
zi = 0
metro_n = 0
metro_pts = []
for nid, (la, lo, tg) in nodes.items():
    if tg.get("railway") != "subway_entrance" and tg.get("entrance") is None:
        continue
    p0_ = ll2xy((la, lo))
    if not inside(p0_, -4) or route_dist(p0_) > CORRIDOR + 10:
        continue
    if tg.get("railway") != "subway_entrance" and (p0_ - ll2xy((40.38063, 49.84888))).length > 110:
        continue                                               # yalnız 28 May meydanı ətrafındakı girişlər
    # giriş nöqtəsi çox vaxt binanın konturundadır: yaxında boş yer axtar (marşrutun üstündə olmasın)
    p = None
    for r_ in (0.0, 3.0, 5.0, 7.0, 9.0):
        for k_ in range(12 if r_ > 0 else 1):
            q_ = p0_ + Vector((math.cos(k_ / 12 * math.tau), math.sin(k_ / 12 * math.tau))) * r_
            if inside(q_, -4) and not blocked(q_, 3.4) and not on_rail(q_, 4.5) and route_dist(q_) > 4.5 \
                    and all((q_ - mm).length > 12 for mm in metro_pts):
                p = q_; break
        if p is not None:
            break
    if p is None:
        continue
    # üzü marşruta baxsın
    best = min(range(len(route_pts)), key=lambda k: (route_pts[k] - p).length)
    to = (route_pts[best] - p)
    ang = math.atan2(to.y, to.x) - math.pi / 2
    place("metro", p, ang)
    fwd = Vector((math.cos(ang + math.pi / 2), math.sin(ang + math.pi / 2)))
    sp = p + fwd * 3.2
    if zone_consistent(sp):
        empty(f"ZombieSpawn_{zi}", (sp.x, sp.y, 0), 1.2, 'SINGLE_ARROW'); zi += 1
    bpolys.append((p.x - 3.4, p.y - 3.4, p.x + 3.4, p.y + 3.4,
                   [p + Vector((math.cos(ang) * sx * 3.1 - math.sin(ang) * sy * 2.2, math.sin(ang) * sx * 3.1 + math.cos(ang) * sy * 2.2))
                    for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]))
    metro_n += 1; metro_pts.append(p)
    if metro_n >= 4:
        break
print("Metro girişi:", metro_n)

for i, f in enumerate((0.42, 0.56)):
    p, d = along(f); sd = perp(d) * (1 if i == 0 else -1)
    g = free_spot(p + sd * 2.5, sd, 7, 1.3) or p
    place("generator", g, math.atan2(d.y, d.x), static=False)
    empty(f"Generator_{i + 1}", (g.x, g.y, 0), 2, 'CUBE')


# ------------------------------------------------------------------ Zona 3: vağzal, perron, evakuasiya qatarı
pe, de = along(0.975)
sq = free_spot(pe, perp(de), 6, 2.0) or pe
empty("ExtractionZone", (sq.x, sq.y, 0), 6, 'CIRCLE')
bs = free_spot(along(0.9)[0] + perp(along(0.9)[1]) * 4, perp(along(0.9)[1]), 6, 1.5) or along(0.9)[0]
empty("BossSpawn", (bs.x, bs.y, 0), 2, 'SPHERE')
# evakuasiya qatarı: ExtractionZone-a ən yaxın rels xətti boyunca
if rail_lines:
    def _closest_on(a, b, p):
        d = b - a; L2 = d.length_squared or 1e-9
        t = max(0, min(1, (p - a).dot(d) / L2)); return a + d * t
    a, b = min(rail_lines, key=lambda s: (_closest_on(s[0], s[1], sq) - sq).length)
    stop = _closest_on(a, b, sq)
    tdir = (b - a).normalized()
    if (stop + tdir * 10 - route_pts[-1]).length < (stop - tdir * 10 - route_pts[-1]).length:
        tdir = -tdir                                         # qatar marşrutun əks tərəfindən gəlir
    start = stop + tdir * 160
    empty("ExtractionTrainStop", (stop.x, stop.y, 0.0), 3, 'SINGLE_ARROW').rotation_euler = (0, 0, math.atan2(-tdir.y, -tdir.x))
    empty("ExtractionTrainStart", (start.x, start.y, 0.0), 3, 'SINGLE_ARROW').rotation_euler = (0, 0, math.atan2(-tdir.y, -tdir.x))
    # perron yanında tərk edilmiş qatar (başqa xətdə) + relsdən çıxmış vaqon
    others = sorted([s for s in rail_lines if (s[0] - a).length > 4 or (s[1] - b).length > 4],
                    key=lambda s: (_closest_on(s[0], s[1], along(0.85)[0]) - along(0.85)[0]).length)
    if others:
        oa, ob_ = others[0]
        od = (ob_ - oa).normalized(); oc = _closest_on(oa, ob_, along(0.85)[0])
        ang = math.atan2(od.y, od.x)
        for k in range(-2, 2):
            kind = "loco" if k == -2 else ("wagon_burnt" if k == 0 else "wagon")
            q = oc + od * (k * 24.5)
            if inside(q, -5):
                place(kind, q, ang, z=0.44)
        dq = oc + od * 60 + Vector((-od.y, od.x)) * 4.0
        if inside(dq, -6) and not blocked(dq, 2.5):
            place("wagon_burnt", dq, ang + 0.35, tilt=(math.radians(14), 0.0), z=0.6)
    # kontakt şəbəkəsi dirəkləri
    for (ra, rb) in rail_lines[::3]:
        q = (ra + rb) / 2
        d = (rb - ra).normalized(); n_ = Vector((-d.y, d.x))
        pq_ = q + n_ * 3.2
        if route_dist(q) < 70 and not blocked(pq_, 0.5) and route_dist(pq_) > 2.0:
            place("pole", pq_, math.atan2(-n_.y, -n_.x))

# ------------------------------------------------------------------ Küçə: lampalar, maşınlar, avtobuslar, köşklər
acc = 0.0; li = 0
for a, b, hw, _, _ in road_segments:
    d = b - a; L = d.length
    if L < 0.5 or not (inside(a) and inside(b)) or hw == "steps":
        continue
    t = d.normalized(); nrm = Vector((t.y, -t.x)); w = road_widths.get(hw, 3.5)
    s = 0.0
    while s < L:
        step = 18.0 - acc
        if s + step > L:
            acc += L - s; break
        s += step; acc = 0.0
        base = a + t * s
        if route_dist(base) > CORRIDOR + 20:
            continue
        side_ok = None
        for sgn in (1, -1):
            for off in (w / 2 + 0.6, w / 2 + 1.5):
                q = base + nrm * sgn * off
                if not blocked(q, 0.35) and inside(q, -1) and not on_rail(q):
                    side_ok = (q, sgn); break
            if side_ok:
                break
        if not side_ok:
            continue
        p, sgn = side_ok
        ang_l = math.atan2(-nrm.y * sgn, -nrm.x * sgn)
        rl = random.random()
        if rl < 0.15:
            decor_objs.append(place("lamp_off", p, ang_l + random.uniform(-0.6, 0.6), static=False,
                                    tilt=(math.radians(random.uniform(78, 87)), 0.0), z=0.12))
        elif rl < 0.45:
            place("lamp_off", p, ang_l, static=False)
        else:
            place("lamp", p, ang_l, static=False)
            kind_l = "LampFlicker" if random.random() < 0.3 else "LampLight"
            empty(f"{kind_l}_{li}", (p.x, p.y, 3.6), 0.3, 'SPHERE'); li += 1
        if hw in road_widths and random.random() < 0.5:
            q = base - nrm * (w / 4)
            if not blocked(q, 1.6) and not on_rail(q, 3.0):
                ca = math.atan2(t.y, t.x) + random.uniform(-0.5, 0.5); rc = random.random()
                if hw in ("primary", "secondary") and rc < 0.12:
                    place("bus_burnt" if random.random() < 0.5 else "bus", q, ca)
                elif rc < 0.5: place("car_burnt", q, ca)
                elif rc < 0.62: place("car_burnt", q, ca, tilt=(math.pi, 0.0), z=1.45)
                elif rc < 0.72: place("car", q, ca, tilt=(math.radians(90), 0.0), z=0.92)
                else: place("car", q, ca)
        elif random.random() < 0.25:
            q = p + t * 1.2
            if not blocked(q, 0.4):
                place("barrel", q)
print("Lampalar:", li)
kio = 0
lamp_pts = [Vector((m.location.x, m.location.y)) for m in markers if m.name.startswith(("LampLight_", "LampFlicker_"))]
for f in (0.2, 0.38, 0.5, 0.62):
    p, d = along(f)
    for sgn in (1, -1):
        q = free_spot(p + perp(d) * sgn * 8, perp(d) * sgn, 3, 2.0)
        if q and route_dist(q) > 6.0 and all((q - lp).length > 2.5 for lp in lamp_pts) and kio < 4:
            place("kiosk", q, math.atan2(-perp(d).y * sgn, -perp(d).x * sgn) - math.pi / 2); kio += 1
            break

# ------------------------------------------------------------------ Zombi spawn: dalanlar + sərhəd keçidləri
deg = {}
for a, b, hw, ra, rb in road_segments:
    deg[ra] = deg.get(ra, 0) + 1; deg[rb] = deg.get(rb, 0) + 1
G0 = route_pts[0]
for nid, c in deg.items():
    p = xy(nid)
    if c == 1 and inside(p, -5) and (p - G0).length > 30 and not blocked(p, 0.3) and ZG.ok(p) and zone_consistent(p):
        empty(f"ZombieSpawn_{zi}", (p.x, p.y, 0), 1.2, 'SINGLE_ARROW'); zi += 1
for p in exit_spawns:                                       # dəhliz çıxışları (hasarın arxasından gələn zombilər)
    if zone_consistent(p) and not blocked(p, 0.3):
        empty(f"ZombieSpawn_{zi}", (p.x, p.y, 0), 1.2, 'SINGLE_ARROW'); zi += 1
print("Zombi spawn nöqtələri:", zi, "| dəhliz çıxışları:", len(exit_segs))
bx = [(Vector((XMIN, YMIN)), Vector((XMAX, YMIN))), (Vector((XMAX, YMIN)), Vector((XMAX, YMAX))),
      (Vector((XMAX, YMAX)), Vector((XMIN, YMAX))), (Vector((XMIN, YMAX)), Vector((XMIN, YMIN)))]

cbm = bmesh.new()
for e0, e1 in bx + exit_segs:                                 # düzbucaqlı + dəhliz çıxış hasarları
    m = (e0 + e1) / 2; d = e1 - e0
    add_box(cbm, (d.length + 0.6, 0.6, 14), loc=(m.x, m.y, 0), rot_z=math.atan2(d.y, d.x))
col = new_obj("Boundary_COL", cbm, []); col.hide_render = True

# ------------------------------------------------------------------ XARABALIQ: dağıntı, zibil, od, qan
_keep = [Vector((m.location.x, m.location.y)) for m in markers
         if m.name.startswith(("PlayerSpawn", "ZombieSpawn", "Generator", "ZoneBarricade", "BossSpawn", "ExtractionZone"))]
_inter = [along(f)[0] for f in (0.06, 0.12, 0.22, 0.36, 0.50, 0.58, 0.66, 0.74, 0.86, 0.95)]


def clear(p, route_clear=2.6, mark_clear=3.0, pad=0.3):
    if not inside(p, -2) or blocked(p, pad) or on_rail(p, 2.0):
        return False
    if route_dist(p) < route_clear or (p - sq).length < 11.0:
        return False
    if any((p - k).length < mark_clear for k in _keep) or any((p - k).length < 4.5 for k in _inter):
        return False
    return True


DR = random.Random(128)
decor_bms = {}
DMATS = ["M_Rubble", "M_Concrete", "M_Wood", "M_SovietPlaster", "M_Weeds", "M_Burnt", "M_PlasterRuined"]


def dbm(p):
    key = (int((p.x - XMIN) // CHUNK), int((p.y - YMIN) // CHUNK))
    if key not in decor_bms:
        decor_bms[key] = bmesh.new()
    return decor_bms[key]


def wall_points(count):
    out = []
    if not buildings:
        return out
    for _ in range(count * 6):
        if len(out) >= count:
            break
        pts_b, hb, cb, _t = buildings[DR.randrange(len(buildings))]
        i = DR.randrange(len(pts_b)); a, b = pts_b[i], pts_b[(i + 1) % len(pts_b)]
        d = b - a
        if d.length < 2.0:
            continue
        t_ = d.normalized(); n_ = Vector((t_.y, -t_.x))
        if (cb - (a + b) / 2).dot(n_) > 0:
            n_ = -n_
        out.append((a + d * DR.uniform(0.15, 0.85), n_, t_))
    return out


piles = 0
for base, n_, t_ in wall_points(170):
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
    po = new_obj(f"RubblePile_{piles}", pb, ["M_Rubble", "M_Concrete", "M_Wood"]); finalize(po)
    static_objs.append(po); piles += 1

for _ in range(1100):
    p = Vector((DR.uniform(XMIN, XMAX), DR.uniform(YMIN, YMAX)))
    if not inside(p, -2) or blocked(p, 0.1) or route_dist(p) > CORRIDOR + 10:
        continue
    bmx = dbm(p)
    r_ = DR.random()
    if r_ < 0.6:
        add_box(bmx, (DR.uniform(0.07, 0.3), DR.uniform(0.07, 0.25), DR.uniform(0.05, 0.16)), loc=(p.x, p.y, 0), rot_z=DR.uniform(0, math.pi), mat=0 if DR.random() < 0.7 else 1)
    elif r_ < 0.8:
        add_box(bmx, (DR.uniform(0.6, 1.6), DR.uniform(0.08, 0.2), 0.05), loc=(p.x, p.y, 0), rot_z=DR.uniform(0, math.pi), mat=2)
    else:
        add_box(bmx, (DR.uniform(0.2, 0.5), DR.uniform(0.2, 0.4), 0.02), loc=(p.x, p.y, 0), rot_z=DR.uniform(0, math.pi), mat=3 if DR.random() < 0.5 else 5)


def weed(bmx, p, ang, w, h):
    for rot in (ang, ang + math.pi / 2):
        dx, dy = math.cos(rot) * w / 2, math.sin(rot) * w / 2
        vs = [bmx.verts.new((p.x - dx, p.y - dy, 0)), bmx.verts.new((p.x + dx, p.y + dy, 0)),
              bmx.verts.new((p.x + dx, p.y + dy, h)), bmx.verts.new((p.x - dx, p.y - dy, h))]
        f = bmx.faces.new(vs); f.material_index = 4


wc = 0
for base, n_, t_ in wall_points(420):
    p = base + n_ * DR.uniform(0.15, 0.4)
    if not inside(p, -1) or blocked(p, 0.05):
        continue
    for k in range(DR.randint(1, 3)):
        q = p + t_ * DR.uniform(-0.7, 0.7)
        weed(dbm(q), q, DR.uniform(0, math.pi), DR.uniform(0.5, 1.1), DR.uniform(0.35, 0.9)); wc += 1
for a, b in rail_lines:                                          # rels arasında ot
    for k in range(int((b - a).length // 3)):
        q = a + (b - a) * DR.random() + Vector((DR.uniform(-1, 1), DR.uniform(-1, 1)))
        if route_dist(q) < 90:
            weed(dbm(q), q, DR.uniform(0, math.pi), DR.uniform(0.3, 0.8), DR.uniform(0.2, 0.6)); wc += 1

for base, n_, t_ in wall_points(60)[:25]:
    p = base + n_ * 1.2
    if clear(p, 2.0):
        decor_objs.append(place("barricade", p, DR.uniform(0, math.tau), static=False, tilt=(math.radians(88), 0.0), z=0.05))
sb = 0
for base, n_, t_ in wall_points(40):
    p = base + n_ * 0.9
    if sb < 10 and clear(p, 2.4):
        place("sandbag", p, math.atan2(t_.y, t_.x) + DR.uniform(-0.3, 0.3)); sb += 1

fires = 0
for base, n_, t_ in wall_points(80):
    p = base + n_ * 1.1
    if fires < 12 and clear(p, 2.2):
        place("barrel", p, 0.0)
        empty(f"FireBarrel_{fires}", (p.x, p.y, 0.95), 0.5, 'SPHERE'); fires += 1
tall = sorted([b for b in buildings if b[1] > 15], key=lambda b: DR.random())[:6]
for i, (pts_b, hb, cb, _t) in enumerate(tall):
    empty(f"SmokeColumn_{i}", (cb.x, cb.y, hb + 0.5), 1.0, 'CONE')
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
AP.dress(wall_points, clear, DR, {"trash": 22, "utility": 16, "hydrant": 10, "clutter": 30, "car_covered": 6, "military": 3, "barrier": 8, "sandbag": 12, "debris": 16})
print(f"Xarabalıq: yığın {piles}, ot {wc}, od {fires}, qan {bl}")

# evakuasiya qatarı üçün ayrıca prop modelləri (Unity GameSetup: Assets/Models/Props/SM_Locomotive, SM_Wagon)
for key, fname in (("loco", "SM_Locomotive"), ("wagon", "SM_Wagon")):
    src = templates[key]
    export_fbx(os.path.join(ROOT, "Assets", "Models", "Props", fname + ".fbx"), [src])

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
    if ob.name in ("Ground", "GroundFar", "Static_Rails"):
        key = (ob.name.replace("Static_", ""),)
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
dgroups = {}
for ob in decor_objs:
    vs = ob.data.vertices
    c = ob.matrix_world @ (sum((v.co for v in vs), Vector()) / max(1, len(vs)))
    dgroups.setdefault((int((c.x - XMIN) // CHUNK), int((c.y - YMIN) // CHUNK)), []).append(ob)
for key, objs in dgroups.items():
    join_named(objs, f"Decor_Chunk_{key[0]}_{key[1]}")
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
for k, o in enumerate(dynamic):
    o.name = "Dyn_" + o.name.split(".")[0] + f"_{k}"

meshes = [o for o in bpy.data.objects if o.type == 'MESH' and o.name != "Boundary_COL"]
t_lod = [tri_count([o for o in meshes if o.name.endswith(f"_LOD{i}")]) for i in range(3)]
t_other = tri_count([o for o in meshes if "_LOD" not in o.name])
print(f"Üçbucaq: binalar LOD0={t_lod[0]} LOD1={t_lod[1]} LOD2={t_lod[2]} | qalan={t_other}")
print("Statik obyektlər:", len(merged), "| dinamik:", len(dynamic), "| marker:", len(markers))

# ---- yoxlama üçün yuxarıdan plan (preview/may28_layout.png): dəhliz, binalar, zona barrikadaları, hasarlar, spawn-lar
_rgb = np.zeros((RH, RW, 3), np.uint8) + 238
_rgb[PLAY] = (250, 250, 245)
_lim = Image.fromarray(_rgb); _ld = ImageDraw.Draw(_lim)
for pts_, h_, c_, tg_ in buildings + skyline:
    _ld.polygon([px(q) for q in pts_], fill=(150, 150, 175) if not str(tg_.get("_id", "")).startswith("ms") else (200, 140, 90), outline=(60, 60, 60))
_ld.line([px(q) for q in route_pts], fill=(0, 0, 0), width=3)
for a_, b_ in exit_segs:
    _ld.line([px(a_), px(b_)], fill=(255, 140, 0), width=4)
for cuts_, col_ in ((cuts1, (220, 0, 0)), (cuts2, (0, 60, 220))):
    for a_, b_, main_ in cuts_:
        _ld.line([px(a_), px(b_)], fill=col_, width=5 if main_ else 3)
for m_ in markers:
    x_, y_ = px(Vector((m_.location.x, m_.location.y)))
    c_ = (255, 0, 0) if m_.name.startswith("ZombieSpawn") else (240, 200, 0) if m_.name.startswith("Generator") else \
        (0, 200, 220) if m_.name.startswith(("ExtractionZone", "ExtractionTrain")) else (0, 180, 0) if m_.name.startswith("PlayerSpawn") else None
    if c_:
        _ld.ellipse([x_ - 4, y_ - 4, x_ + 4, y_ + 4], fill=c_, outline=(0, 0, 0))
_ld.rectangle([px(Vector((XMIN, YMAX))), px(Vector((XMAX, YMIN)))], outline=(0, 0, 255), width=2)
_x0c, _y0c = [int(v) for v in px(Vector((XMIN - 15, YMAX + 15)))]; _x1c, _y1c = [int(v) for v in px(Vector((XMAX + 15, YMIN - 15)))]
_lim.crop((max(0, _x0c), max(0, _y0c), min(RW, _x1c), min(RH, _y1c))).save(os.path.join(ROOT, "preview", "may28_layout.png"))

export_fbx(OUT, list(bpy.data.objects))
write_material_map()
print("FBX:", OUT, f"{os.path.getsize(OUT) / 1e6:.1f} MB")

if "--no-render" not in sys.argv:
    for o in bpy.data.objects:
        if o.name.endswith(("_LOD1", "_LOD2")):
            o.hide_render = True
    pv = os.path.join(ROOT, "preview")
    pc, dc = along(0.20); tc, _ = along(0.32)
    render_preview(os.path.join(pv, "may28_street.png"), (pc.x, pc.y, 1.7), (tc.x, tc.y, 3.0), lens=20)
    cx, cy = (XMIN + XMAX) / 2, (YMIN + YMAX) / 2
    render_preview(os.path.join(pv, "may28_aerial.png"), (cx - 80, cy - 260, 190), (cx, cy, 0), lens=28)
    pm, _ = along(0.40); tm, _ = along(0.55)
    render_preview(os.path.join(pv, "may28_square.png"), (pm.x, pm.y, 1.7), (tm.x, tm.y, 4.0), lens=20)
    pp, _ = along(0.82); tp, _ = along(1.0)
    render_preview(os.path.join(pv, "may28_platform.png"), (pp.x, pp.y, 2.9), (tp.x, tp.y, 2.5), lens=22)
    _OCCF = np.asarray(occ_im) > 0

    def _occ_at(q):
        x_, y_ = px(q); x_, y_ = int(x_), int(y_)
        return 0 <= x_ < RW and 0 <= y_ < RH and bool(_OCCF[y_, x_])

    def view_cam(lc):
        """Abidəyə 22-46 m-dən maneəsiz baxan, marşruta ən yaxın nöqtə (oyunçunun gördüyü kimi)."""
        best = None
        for r_ in (28, 34, 40, 46, 22):
            for k_ in range(24):
                a_ = k_ / 24 * math.tau
                q = lc + Vector((math.cos(a_), math.sin(a_))) * r_
                if _occ_at(q) or not inside(q, -2):
                    continue
                if all(not _occ_at(q + (lc - q) * (i / 20.0)) for i in range(1, 11)):
                    sc = route_dist(q)
                    if best is None or sc < best[0]:
                        best = (sc, q)
        return best[1] if best else None

    for m_ in [m for m in markers if m.name.startswith("Landmark_")]:
        lc = Vector((m_.location.x, m_.location.y))
        cam_ = view_cam(lc)
        if cam_ is None:
            continue
        render_preview(os.path.join(pv, f"may28_{m_.name[9:].lower()}.png"), (cam_.x, cam_.y, 1.8), (lc.x, lc.y, 7.0), lens=20)
