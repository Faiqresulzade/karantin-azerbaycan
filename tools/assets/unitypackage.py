#!/usr/bin/env python3
"""Baku Quarantine - .unitypackage faylını Unity olmadan açır (GUID-lər və .meta-lar saxlanılır).

.unitypackage = gzip tar: hər asset üçün <guid>/asset, <guid>/asset.meta, <guid>/pathname (+ preview.png).

İstifadə:
  python3 tools/assets/unitypackage.py list  paket.unitypackage            # içindəkilər
  python3 tools/assets/unitypackage.py extract paket.unitypackage <layihə_kökü> [--prefix Assets/X] [--into Assets/Imported/Paket]
      --prefix: yalnız bu yolla başlayanlar
      --into:   paketdəki "Assets/<Qovluq>/..." yollarını "<into>/..." altına köçürür (Asset Store paketləri
                Assets/ kökünə yayılmasın deyə). .meta GUID-ləri dəyişmir, ona görə paket daxili istinadlar qalır.
  Mövcud fayllar üzərinə yazılmır (--force ilə yazılır).
"""
import argparse
import os
import sys
import tarfile


def read_entries(path):
    entries = {}
    with tarfile.open(path, "r:gz") as tar:
        for m in tar.getmembers():
            if not m.isfile():
                continue
            parts = m.name.split("/")
            if len(parts) < 2:
                continue
            guid, kind = parts[-2], parts[-1]
            e = entries.setdefault(guid, {})
            f = tar.extractfile(m)
            if f is None:
                continue
            if kind == "pathname":
                e["path"] = f.read().decode("utf-8").splitlines()[0].strip()
            elif kind == "asset":
                e["asset"] = f.read()
            elif kind == "asset.meta":
                e["meta"] = f.read()
    return entries


def remap(path, into):
    if not into:
        return path
    p = path.replace("\\", "/")
    if p.startswith("Assets/"):
        rest = p[len("Assets/"):]
        return into.rstrip("/") + "/" + rest
    return into.rstrip("/") + "/" + p


def safe_target(root, rel):
    rel = rel.replace("\\", "/")
    if rel.startswith("/") or ".." in rel.split("/"):
        raise ValueError("təhlükəli yol: " + rel)
    if not (rel.startswith("Assets/") or rel.startswith("Packages/")):
        raise ValueError("Assets/ xaricində yol: " + rel)
    return os.path.join(root, rel)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("cmd", choices=["list", "extract"])
    ap.add_argument("package")
    ap.add_argument("root", nargs="?", default=".")
    ap.add_argument("--prefix", default="")
    ap.add_argument("--into", default="")
    ap.add_argument("--force", action="store_true")
    a = ap.parse_args()

    entries = read_entries(a.package)
    items = sorted((e["path"], e) for e in entries.values() if "path" in e)
    if a.cmd == "list":
        total = 0
        for p, e in items:
            size = len(e.get("asset", b""))
            total += size
            print(f"{size:>12}  {p}")
        print(f"{len(items)} element, {total / 1e6:.1f} MB")
        return

    written = skipped = 0
    for p, e in items:
        if a.prefix and not p.startswith(a.prefix):
            continue
        target_rel = remap(p, a.into)
        target = safe_target(a.root, target_rel)
        if "asset" in e:
            if os.path.exists(target) and not a.force:
                skipped += 1
                continue
            os.makedirs(os.path.dirname(target), exist_ok=True)
            with open(target, "wb") as f:
                f.write(e["asset"])
            written += 1
        else:
            os.makedirs(target, exist_ok=True)       # qovluq
        if "meta" in e:
            meta = target + ".meta"
            if a.force or not os.path.exists(meta):
                with open(meta, "wb") as f:
                    f.write(e["meta"])
    print(f"yazıldı: {written}, keçildi (mövcud): {skipped}")


if __name__ == "__main__":
    sys.exit(main())
