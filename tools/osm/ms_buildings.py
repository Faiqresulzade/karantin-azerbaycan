"""
Microsoft Global ML Building Footprints (ODbL) -> data/<ad>_ms.geojson
OSM-də çəkilməmiş evləri tapmaq üçün (xəritə qurucuları onları yalnız OSM binası olmayan yerlərdə istifadə edir).
Hər tools/osm/<ad>.overpassql faylının nwr(cənub,qərb,şimal,şərq) bbox-u götürülür, onu əhatə edən quadkey
faylları yüklənir və yalnız bbox-a düşən konturlar saxlanılır.
Mənbə: https://github.com/microsoft/GlobalMLBuildingFootprints  (lisenziya: ODbL - kreditlərdə qeyd olunur)
İstifadə: python3 tools/osm/ms_buildings.py
"""
import csv, glob, gzip, io, json, math, os, re, sys, urllib.request

LINKS = "https://minedbuildings.z5.web.core.windows.net/global-buildings/dataset-links.csv"
UA = {"User-Agent": "BakuQuarantineMapBot/1.0 (github.com/Faiqresulzade)"}


def get(url, timeout=180):
    req = urllib.request.Request(url, headers=UA)
    with urllib.request.urlopen(req, timeout=timeout) as r:
        return r.read()


def quadkey(lat, lon, z):
    lat = max(-85.05, min(85.05, lat))
    n = 2 ** z
    x = int((lon + 180.0) / 360.0 * n)
    y = int((1.0 - math.log(math.tan(math.radians(lat)) + 1.0 / math.cos(math.radians(lat))) / math.pi) / 2.0 * n)
    q = ""
    for i in range(z, 0, -1):
        d = 0; m = 1 << (i - 1)
        if x & m: d += 1
        if y & m: d += 2
        q += str(d)
    return q


def main():
    bboxes = {}
    for q in sorted(glob.glob("tools/osm/*.overpassql")):
        m = re.search(r"nwr\(([-0-9.]+),([-0-9.]+),([-0-9.]+),([-0-9.]+)\)", open(q, encoding="utf-8").read())
        if m:
            bboxes[os.path.splitext(os.path.basename(q))[0]] = tuple(float(v) for v in m.groups())
    print("bbox:", bboxes)
    try:
        rows = list(csv.DictReader(io.StringIO(get(LINKS).decode("utf-8"))))
    except Exception as e:
        print("!!! dataset-links.csv yüklənmədi:", e); return 0
    print("dataset-links sətir:", len(rows))
    cache = {}
    for name, (s, w, n, e) in bboxes.items():
        corners = [(s, w), (s, e), (n, w), (n, e)]
        qk16 = {quadkey(la, lo, 16) for la, lo in corners}
        sel = [r for r in rows if any(k.startswith(str(r.get("QuadKey", "")).strip()) for k in qk16) and str(r.get("QuadKey", "")).strip()]
        print(f"=== {name}: quadkey faylları", [(r["Location"], r["QuadKey"]) for r in sel])
        feats = []
        for r in sel:
            url = r["Url"]
            if url not in cache:
                try:
                    raw = gzip.decompress(get(url))
                except Exception as ex:
                    print("!!! yüklənmədi", url, ex); cache[url] = []; continue
                lines = raw.decode("utf-8").splitlines()
                cache[url] = lines
                print("  ", url.rsplit("/", 1)[-1], len(lines), "kontur")
            for ln in cache[url]:
                ln = ln.strip()
                if not ln:
                    continue
                try:
                    f = json.loads(ln)
                except ValueError:
                    continue
                g = f.get("geometry") or {}
                ring = (g.get("coordinates") or [[]])[0] if g.get("type") == "Polygon" else []
                if not ring:
                    continue
                if any(s <= la <= n and w <= lo <= e for lo, la in ring):
                    feats.append({"type": "Feature", "geometry": {"type": "Polygon", "coordinates": [ring]},
                                  "properties": {"h": (f.get("properties") or {}).get("height", -1)}})
        out = f"data/{name}_ms.geojson"
        if feats:
            json.dump({"type": "FeatureCollection", "license": "ODbL (Microsoft Global ML Building Footprints)",
                       "features": feats}, open(out, "w", encoding="utf-8"), separators=(",", ":"))
            print(f"{name}: {len(feats)} kontur -> {out} ({os.path.getsize(out) // 1024} KB)")
        else:
            print(f"{name}: kontur tapılmadı")
    return 0


if __name__ == "__main__":
    sys.exit(main())
