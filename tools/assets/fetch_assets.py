"""
Xarici modelləri yükləyir (CI): Poly Haven (CC0, açıq API) və Sketchfab (CC-BY, SKETCHFAB_TOKEN secret ilə rəsmi Download API).
Nəticə: cache/assets/<Name>/ (glTF/GLB + teksturalar) və meta.json. tools/blender/import_assets.py bunları FBX-ə çevirir.
İstifadə: SKETCHFAB_TOKEN=... python3 tools/assets/fetch_assets.py [--catalog tools/assets/weapons.json] [--only Ad1,Ad2]
"""
import shutil
import io, json, os, sys, time, urllib.request, urllib.error, zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
CAT = os.path.join(ROOT, "tools", "assets", "assets.json")
CACHE = os.path.join(ROOT, "cache", "assets")
UA = {"User-Agent": "BakuQuarantineAssetBot/1.0 (github.com/Faiqresulzade)"}


def get(url, headers=None, timeout=300):
    h = dict(UA); h.update(headers or {})
    req = urllib.request.Request(url, headers=h)
    for attempt in range(3):
        try:
            with urllib.request.urlopen(req, timeout=timeout) as r:
                return r.read()
        except urllib.error.HTTPError as e:
            if e.code in (401, 403, 404):
                raise
            time.sleep(3 * (attempt + 1))
        except Exception:
            time.sleep(3 * (attempt + 1))
    with urllib.request.urlopen(req, timeout=timeout) as r:
        return r.read()


def polyhaven(a, out):
    files = json.loads(get(f"https://api.polyhaven.com/files/{a['id']}"))
    g = files.get("gltf") or {}
    res = next((k for k in ("2k", "1k", "4k") if k in g), None)
    if not res:
        raise RuntimeError("gltf yoxdur")
    ent = g[res]["gltf"]
    main = os.path.join(out, os.path.basename(ent["url"].split("?")[0]))
    open(main, "wb").write(get(ent["url"]))
    for rel, inc in (ent.get("include") or {}).items():
        p = os.path.join(out, rel)
        os.makedirs(os.path.dirname(p), exist_ok=True)
        open(p, "wb").write(get(inc["url"]))
    return main, res


def sketchfab(a, out, token):
    info = json.loads(get(f"https://api.sketchfab.com/v3/models/{a['uid']}/download", {"Authorization": f"Token {token}"}))
    if "glb" in info:
        p = os.path.join(out, "model.glb")
        open(p, "wb").write(get(info["glb"]["url"]))
        return p, "glb"
    if "gltf" in info:
        z = zipfile.ZipFile(io.BytesIO(get(info["gltf"]["url"])))
        z.extractall(out)
        gl = [n for n in z.namelist() if n.lower().endswith(".gltf")]
        return os.path.join(out, gl[0]), "gltf"
    raise RuntimeError("glb/gltf yoxdur: " + ",".join(info.keys()))


def main():
    only = None
    if "--only" in sys.argv:
        only = set(sys.argv[sys.argv.index("--only") + 1].split(","))
    cat_path = CAT
    if "--catalog" in sys.argv:
        cat_path = os.path.join(ROOT, sys.argv[sys.argv.index("--catalog") + 1])
    cat = json.load(open(cat_path, encoding="utf-8"))
    items = cat.get("assets") or cat.get("items") or []
    token = os.environ.get("SKETCHFAB_TOKEN", "").strip()
    print("Sketchfab token:", "var" if token else "YOXDUR (Sketchfab modelləri keçilir)")
    ok = fail = skip = 0
    for a in items:
        if only and a["name"] not in only:
            continue
        out = os.path.join(CACHE, a["name"])
        meta_p = os.path.join(out, "meta.json")
        if os.path.exists(meta_p):
            try:
                same = json.load(open(meta_p, encoding="utf-8")).get("uid") == a.get("uid")
            except Exception:
                same = False
            if same:
                skip += 1
                continue
            shutil.rmtree(out, ignore_errors=True)          # kataloqda model dəyişib: köhnə keşi at
        os.makedirs(out, exist_ok=True)
        try:
            if a["source"] == "polyhaven":
                main_file, res = polyhaven(a, out)
            elif a["source"] == "sketchfab":
                if not token:
                    continue
                main_file, res = sketchfab(a, out, token)
            else:
                continue
            size = sum(os.path.getsize(os.path.join(dp, f)) for dp, _, fs in os.walk(out) for f in fs)
            json.dump({**a, "file": os.path.relpath(main_file, out), "variant": res}, open(meta_p, "w", encoding="utf-8"))
            print(f"OK  {a['name']:14s} {a['source']:9s} {res:5s} {size / 1e6:6.1f} MB")
            ok += 1
        except Exception as e:
            print(f"!!! {a['name']}: {e}")
            fail += 1
    print(f"Yükləndi: {ok}, keşdə: {skip}, xəta: {fail}")


if __name__ == "__main__":
    main()
