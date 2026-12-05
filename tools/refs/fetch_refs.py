#!/usr/bin/env python3
"""
Baku Quarantine - istinad şəkilləri (yalnız modelləmə zamanı baxmaq üçün; oyuna daxil olmur, ayrıca 'refs' budağında saxlanır).

1) Wikimedia Commons: xəritə sahəsindəki geoteqli fotolar (marşrut xəttinə yaxın olanlar), marşrut boyunca sıralanır.
2) Wikidata P18: OSM-də wikidata teqi olan adlı binaların əsas şəkli.
3) Poly Haven: CC0 foto-skan tekstura namizədləri (açar sözlərə görə) - seçmək üçün kontakt vərəqləri.

İstifadə: python fetch_refs.py may28 icherisheher --out /tmp/refs [--textures]
Nəticə:  <out>/<xəritə>/NNN.jpg, <out>/<xəritə>/sheet_NN.jpg (12 şəkillik vərəqlər, nömrəli), <out>/<xəritə>/index.json
         <out>/textures/<açar>.jpg (namizəd vərəqləri), <out>/textures/index.json
"""
import argparse, io, json, math, os, re, sys, time
import xml.etree.ElementTree as ET
import requests
from PIL import Image, ImageDraw, ImageFont

UA = {"User-Agent": "BakuQuarantineRefBot/1.0 (https://github.com/Faiqresulzade/Baku-quarantine; reference photos for 3D modeling)"}
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))

# Marşrut xətləri (lat, lon): fotolar bu xəttə yaxınlığa görə seçilir və sıralanır
ROUTES = {
    "may28": [(40.380738, 49.847232), (40.380992, 49.848470), (40.380630, 49.848882), (40.380286, 49.849472),
              (40.380738, 49.850297), (40.381643, 49.851358), (40.382141, 49.851947)],
    "icherisheher": [(40.3687644, 49.8362943), (40.36780, 49.83620), (40.36700, 49.83660), (40.36611, 49.83722)],
}
NEAR_M = {"may28": 110.0, "icherisheher": 90.0}
MAX_PER_MAP = 180

TEXTURE_QUERIES = {
    "limestone": ["limestone", "sandstone", "castle", "stone wall", "rock wall", "ashlar"],
    "plaster": ["plaster", "stucco", "painted", "beige wall", "wall"],
    "concrete": ["concrete"],
    "asphalt": ["asphalt", "road"],
    "paving": ["cobblestone", "paving", "pavement", "brick floor", "stone floor", "sett"],
    "brick": ["brick"],
    "roof": ["roof", "tar", "bitumen", "corrugated"],
    "metal": ["metal", "rust", "iron", "steel"],
    "wood": ["wood", "plank"],
    "tiles": ["tiles", "tile"],
}


def get(url, **kw):
    for attempt in range(4):
        try:
            r = requests.get(url, headers=UA, timeout=40, **kw)
            if r.status_code == 200:
                return r
            print("HTTP", r.status_code, url[:120])
        except Exception as e:
            print("xəta", e, url[:120])
        time.sleep(2 + attempt * 3)
    return None


def bbox_of(map_key):
    q = open(os.path.join(ROOT, "tools", "osm", map_key + ".overpassql"), encoding="utf-8").read()
    m = re.search(r"nwr\(([-0-9.]+),([-0-9.]+),([-0-9.]+),([-0-9.]+)\)", q)
    s, w, n, e = map(float, m.groups())
    return s, w, n, e


def local_xy(lat, lon, lat0, lon0):
    return ((lon - lon0) * 111320 * math.cos(math.radians(lat0)), (lat - lat0) * 110540)


def route_pos(lat, lon, route):
    """(marşrut boyunca məsafə, xəttə məsafə) metrlə."""
    lat0, lon0 = route[0]
    pts = [local_xy(a, b, lat0, lon0) for a, b in route]
    p = local_xy(lat, lon, lat0, lon0)
    best = (1e18, 0.0); acc = 0.0
    for i in range(1, len(pts)):
        ax, ay = pts[i - 1]; bx, by = pts[i]
        dx, dy = bx - ax, by - ay; L2 = dx * dx + dy * dy or 1e-9
        t = max(0.0, min(1.0, ((p[0] - ax) * dx + (p[1] - ay) * dy) / L2))
        qx, qy = ax + dx * t, ay + dy * t
        d = math.hypot(p[0] - qx, p[1] - qy)
        if d < best[0]:
            best = (d, acc + math.sqrt(L2) * t)
        acc += math.sqrt(L2)
    return best[1], best[0]


def strip_html(s):
    return re.sub(r"<[^>]+>", "", s or "").strip()[:120]


def commons_geo(map_key):
    s, w, n, e = bbox_of(map_key)
    url = ("https://commons.wikimedia.org/w/api.php?action=query&format=json&generator=geosearch"
           f"&ggsbbox={n}|{w}|{s}|{e}&ggslimit=500&ggsnamespace=6&prop=imageinfo|coordinates"
           "&iiprop=url|extmetadata|size|mime&iiurlwidth=900&colimit=500")
    out = []
    cont = {}
    for _ in range(6):
        r = get(url + "".join(f"&{k}={v}" for k, v in cont.items()))
        if r is None:
            break
        js = r.json()
        for pg in js.get("query", {}).get("pages", {}).values():
            ii = (pg.get("imageinfo") or [{}])[0]
            co = (pg.get("coordinates") or [{}])[0]
            if not ii.get("thumburl") or "lat" not in co or not ii.get("mime", "").startswith("image/"):
                continue
            meta = ii.get("extmetadata", {})
            out.append({"title": pg.get("title"), "lat": co["lat"], "lon": co["lon"], "thumb": ii["thumburl"],
                        "page": ii.get("descriptionurl"), "license": strip_html(meta.get("LicenseShortName", {}).get("value")),
                        "author": strip_html(meta.get("Artist", {}).get("value")),
                        "desc": strip_html(meta.get("ImageDescription", {}).get("value"))})
        if "continue" not in js:
            break
        cont = {k: v for k, v in js["continue"].items()}
    return out


def wikidata_images(map_key):
    path = os.path.join(ROOT, "data", map_key + ".osm")
    if not os.path.exists(path):
        return []
    root = ET.parse(path).getroot()
    nodes = {nd.get("id"): (float(nd.get("lat")), float(nd.get("lon"))) for nd in root.findall("node")}
    items = []
    for el in list(root.findall("node")) + list(root.findall("way")) + list(root.findall("relation")):
        t = {x.get("k"): x.get("v") for x in el.findall("tag")}
        q = t.get("wikidata")
        if not q:
            continue
        if el.tag == "node":
            ll = (float(el.get("lat")), float(el.get("lon")))
        else:
            refs = [nodes[nd.get("ref")] for nd in el.findall("nd") if nd.get("ref") in nodes]
            if not refs:
                continue
            ll = (sum(a for a, _ in refs) / len(refs), sum(b for _, b in refs) / len(refs))
        items.append((q, t.get("name", q), ll))
    out = []
    for q, name, ll in items[:60]:
        r = get(f"https://www.wikidata.org/w/api.php?action=wbgetclaims&entity={q}&property=P18&format=json")
        if r is None:
            continue
        claims = r.json().get("claims", {}).get("P18", [])
        for c in claims[:2]:
            fn = c.get("mainsnak", {}).get("datavalue", {}).get("value")
            if not fn:
                continue
            r2 = get("https://commons.wikimedia.org/w/api.php?action=query&format=json&prop=imageinfo"
                     f"&iiprop=url|extmetadata&iiurlwidth=900&titles=File:{requests.utils.quote(fn)}")
            if r2 is None:
                continue
            for pg in r2.json().get("query", {}).get("pages", {}).values():
                ii = (pg.get("imageinfo") or [{}])[0]
                if ii.get("thumburl"):
                    meta = ii.get("extmetadata", {})
                    out.append({"title": pg.get("title"), "lat": ll[0], "lon": ll[1], "thumb": ii["thumburl"],
                                "page": ii.get("descriptionurl"), "license": strip_html(meta.get("LicenseShortName", {}).get("value")),
                                "author": strip_html(meta.get("Artist", {}).get("value")), "desc": "OSM: " + name, "wikidata": q})
    return out


def font(size):
    for f in ("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"):
        if os.path.exists(f):
            return ImageFont.truetype(f, size)
    return ImageFont.load_default()


def sheets(items, folder, label_fn, cols=4, rows=3, cell=(420, 315)):
    F = font(22)
    for si in range(0, len(items), cols * rows):
        chunk = items[si:si + cols * rows]
        sheet = Image.new("RGB", (cols * cell[0], rows * cell[1]), (20, 20, 24))
        for k, it in enumerate(chunk):
            try:
                im = Image.open(it["_file"]).convert("RGB")
            except Exception:
                continue
            im.thumbnail((cell[0] - 6, cell[1] - 34))
            x = (k % cols) * cell[0] + 3; y = (k // cols) * cell[1] + 30
            sheet.paste(im, (x, y))
            d = ImageDraw.Draw(sheet)
            d.rectangle([x - 3, y - 30, x + cell[0] - 3, y - 2], fill=(0, 0, 0))
            d.text((x + 4, y - 28), label_fn(it), fill=(255, 220, 90), font=F)
        sheet.save(os.path.join(folder, f"sheet_{si // (cols * rows):02d}.jpg"), quality=82)


def do_map(map_key, out):
    folder = os.path.join(out, map_key); os.makedirs(folder, exist_ok=True)
    route = ROUTES[map_key]
    items = commons_geo(map_key) + wikidata_images(map_key)
    seen = set(); keep = []
    for it in items:
        if it["title"] in seen:
            continue
        seen.add(it["title"])
        along, dist = route_pos(it["lat"], it["lon"], route)
        if dist > NEAR_M[map_key] and "wikidata" not in it:
            continue
        it["along"] = round(along, 1); it["dist"] = round(dist, 1)
        keep.append(it)
    keep.sort(key=lambda it: (it["along"], it["dist"]))
    keep = keep[:MAX_PER_MAP]
    print(f"{map_key}: Commons+Wikidata {len(items)}, marşruta yaxın {len(keep)}")
    for i, it in enumerate(keep):
        r = get(it["thumb"])
        if r is None:
            continue
        fn = os.path.join(folder, f"{i:03d}.jpg")
        try:
            Image.open(io.BytesIO(r.content)).convert("RGB").save(fn, quality=85)
        except Exception:
            continue
        it["_file"] = fn; it["file"] = os.path.basename(fn); it["n"] = i
        time.sleep(0.15)
    keep = [it for it in keep if "_file" in it]
    sheets(keep, folder, lambda it: f"#{it['n']}  {it['along']:.0f}m  ±{it['dist']:.0f}m")
    json.dump([{k: v for k, v in it.items() if not k.startswith("_")} for it in keep],
              open(os.path.join(folder, "index.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)


def do_textures(out):
    folder = os.path.join(out, "textures"); os.makedirs(folder, exist_ok=True)
    r = get("https://api.polyhaven.com/assets?t=textures")
    if r is None:
        print("Poly Haven əlçatmazdır"); return
    assets = r.json()
    index = {}
    for key, words in TEXTURE_QUERIES.items():
        cand = []
        for aid, a in assets.items():
            text = " ".join([aid, a.get("name", "")] + a.get("tags", []) + a.get("categories", [])).lower()
            if any(w in text for w in words):
                cand.append(aid)
        cand = sorted(cand)[:36]
        items = []
        for aid in cand:
            r2 = get(f"https://cdn.polyhaven.com/asset_img/thumbs/{aid}.png?width=400&height=300")
            if r2 is None:
                continue
            fn = os.path.join(folder, f"{key}_{aid}.jpg")
            try:
                Image.open(io.BytesIO(r2.content)).convert("RGB").save(fn, quality=85)
            except Exception:
                continue
            items.append({"_file": fn, "id": aid})
        sub = os.path.join(folder, key); os.makedirs(sub, exist_ok=True)
        sheets(items, sub, lambda it: it["id"][:30], cols=6, rows=6, cell=(300, 250))
        index[key] = [it["id"] for it in items]
        print(f"tekstura {key}: {len(items)} namizəd")
    json.dump(index, open(os.path.join(folder, "index.json"), "w"), indent=1)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("maps", nargs="*")
    ap.add_argument("--out", default="/tmp/refs")
    ap.add_argument("--textures", action="store_true")
    a = ap.parse_args()
    for m in a.maps:
        do_map(m, a.out)
    if a.textures:
        do_textures(a.out)
