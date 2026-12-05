"""
.unitypackage-dən yalnız seçilmiş asset-ləri və onların bütün asılılıqlarını (GUID ilə istinad olunan material, tekstura,
şeyder, mesh...) çıxarır. Paketin tamamı (demo səhnələr, 4K nümunələr) repoya düşməsin deyə.
İstifadə:
  python3 tools/assets/unitypackage_pick.py paket.unitypackage <layihə_kökü> --into Assets/Imported/VFX/Ad "Assets/yol/A.prefab" ...
  --max-tex 1024 : PNG/TGA/JPG teksturaları bu ölçüyə kiçildir (meta dəyişmir)
"""
import argparse, io, os, re, sys, tarfile

GUID_RE = re.compile(rb"guid: ([0-9a-f]{32})")
TEXT_EXT = (".prefab", ".mat", ".asset", ".shadergraph", ".shadersubgraph", ".controller", ".anim", ".vfx", ".shader",
            ".hlsl", ".cginc", ".overrideController", ".mask", ".physicMaterial", ".flare", ".renderTexture", ".cubemap")


def load(path):
    ent = {}
    with tarfile.open(path, "r:gz") as tar:
        for m in tar:
            if not m.isfile():
                continue
            parts = m.name.split("/")
            if len(parts) < 2:
                continue
            g, kind = parts[-2], parts[-1]
            if kind in ("asset", "asset.meta", "pathname"):
                ent.setdefault(g, {})[kind] = tar.extractfile(m).read()
    for g, e in ent.items():
        if "pathname" in e:
            e["path"] = e["pathname"].decode("utf-8").splitlines()[0].strip()
    return ent


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("pkg"); ap.add_argument("root"); ap.add_argument("roots", nargs="+")
    ap.add_argument("--into", required=True); ap.add_argument("--max-tex", type=int, default=0)
    a = ap.parse_args()
    ent = load(a.pkg)
    by_path = {e["path"]: g for g, e in ent.items() if "path" in e}
    todo = []
    for r in a.roots:
        if r not in by_path:
            print("!!! tapılmadı:", r); continue
        todo.append(by_path[r])
    keep, seen = [], set()
    while todo:
        g = todo.pop()
        if g in seen or g not in ent:
            continue
        seen.add(g); keep.append(g)
        e = ent[g]
        if "asset" in e and e["path"].endswith(TEXT_EXT):
            for ref in GUID_RE.findall(e["asset"]):
                ref = ref.decode()
                if ref in ent and ref not in seen:
                    todo.append(ref)
    # kök qovluq: hamısının ortaq "Assets/<naşir>/<paket>" hissəsi -> --into
    paths = [ent[g]["path"] for g in keep]
    common = os.path.commonpath([os.path.dirname(p) for p in paths]) if paths else "Assets"
    total = 0
    for g in keep:
        e = ent[g]
        rel = os.path.relpath(e["path"], common)
        dst = os.path.join(a.root, a.into, rel)
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        data = e.get("asset")
        if data is not None:
            if a.max_tex and dst.lower().endswith((".png", ".tga", ".jpg", ".jpeg", ".psd", ".tif")):
                data = shrink(data, a.max_tex, dst)
            open(dst, "wb").write(data); total += len(data)
        if "asset.meta" in e:
            open(dst + ".meta", "wb").write(e["asset.meta"])
    # qovluq .meta-ları paketdə varsa yazılıb; yoxdursa Unity özü yaradır
    print(f"{os.path.basename(a.pkg)}: {len(keep)} asset, {total / 1e6:.1f} MB -> {a.into}")


def shrink(data, mx, dst):
    try:
        from PIL import Image
        im = Image.open(io.BytesIO(data)); im.load()
        if max(im.size) <= mx:
            return data
        k = mx / max(im.size)
        im = im.resize((max(1, round(im.size[0] * k)), max(1, round(im.size[1] * k))), Image.LANCZOS)
        o = io.BytesIO()
        ext = os.path.splitext(dst)[1].lower()
        fmt = {".png": "PNG", ".tga": "TGA", ".jpg": "JPEG", ".jpeg": "JPEG", ".tif": "TIFF"}.get(ext)
        if fmt is None:
            return data
        if fmt == "JPEG" and im.mode == "RGBA":
            im = im.convert("RGB")
        im.save(o, fmt)
        return o.getvalue()
    except Exception as ex:
        print("   tekstura kiçildilmədi:", dst, ex)
        return data


if __name__ == "__main__":
    main()
