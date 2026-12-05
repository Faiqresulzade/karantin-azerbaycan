#!/usr/bin/env python3
"""
Baku Quarantine - Poly Haven CC0 foto-skan PBR teksturalarını layihənin formatına çevirir.

tools/textures/polyhaven.json:  {"Limestone": {"id": "castle_brick_07", "size": 1024}, "Asphalt": "asphalt_02", ...}
Hər açar üçün Assets/Art/Textures/T_<açar>_{Albedo,Normal,AO,Height,MetallicSmoothness}.png yazılır
(prosedur gen_textures.py versiyasının yerinə; materiallar fayl adı ilə bağlıdır, ona görə Unity və Blender avtomatik yenilənir).
Real ölçü (metr / tekstura təkrarı) Assets/Art/Textures/scales.json-a yazılır (bq_lib material_map-də istifadə edir).
Lisenziya: Poly Haven - CC0 (kommersiya üçün sərbəst, müəllif göstərmək tələb olunmur; yenə də docs/CREDITS.md-də qeyd edilir).
"""
import io, json, os, sys, time
import requests
from PIL import Image, ImageOps

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Art", "Textures")
UA = {"User-Agent": "BakuQuarantineTextureBot/1.0 (https://github.com/Faiqresulzade/Baku-quarantine)"}


def get(url):
    for k in range(4):
        try:
            r = requests.get(url, headers=UA, timeout=60)
            if r.status_code == 200:
                return r
            print("HTTP", r.status_code, url)
        except Exception as e:
            print("xəta", e, url)
        time.sleep(2 + 3 * k)
    return None


def pick(files, keys, res):
    """files JSON-dan xəritə URL-i: keys sırası ilə ilk mövcud olan, istənilən ölçüyə ən yaxın."""
    for key in keys:
        if key not in files:
            continue
        by_res = files[key]
        order = [res, "2k", "1k", "4k"]
        for r_ in order:
            if r_ in by_res:
                fmts = by_res[r_]
                for f in ("png", "jpg"):
                    if f in fmts and "url" in fmts[f]:
                        return fmts[f]["url"]
    return None


def load(url, mode):
    r = get(url) if url else None
    if r is None:
        return None
    im = Image.open(io.BytesIO(r.content))
    if im.mode in ("I;16", "I", "F"):
        im = im.point(lambda v: v / 256).convert("L") if im.mode != "F" else im.convert("L")
    return im.convert(mode)


def wetten(alb, smooth, disp, wet):
    """Yağışdan sonra islaq səth: çökəklərdə gölməçə (hamar, tünd), qalan yerdə də hamarlıq artır."""
    import numpy as np
    from PIL import ImageFilter
    h = np.asarray(disp.filter(ImageFilter.GaussianBlur(6)), dtype=np.float32) / 255.0
    lo, hi = np.percentile(h, 8), np.percentile(h, 45)
    pud = np.clip((hi - h) / max(1e-3, hi - lo), 0, 1) ** 1.5           # çökəklik: 1 = gölməçə
    sm = np.asarray(smooth, dtype=np.float32) / 255.0
    sm = np.maximum(sm + 0.25 * wet, sm)                                  # ümumi islaqlıq
    sm = sm * (1 - pud * wet) + 0.93 * pud * wet
    a = np.asarray(alb, dtype=np.float32) / 255.0
    dark = 1.0 - (0.22 + 0.25 * pud[..., None]) * wet                    # islaq daş tündləşir
    a = np.clip(a * dark, 0, 1)
    return Image.fromarray((a * 255 + 0.5).astype("uint8"), "RGB"), Image.fromarray((np.clip(sm, 0, 1) * 255 + 0.5).astype("uint8"), "L")


def convert(name, aid, size, wet=0.0):
    info = get(f"https://api.polyhaven.com/info/{aid}")
    files = get(f"https://api.polyhaven.com/files/{aid}")
    if info is None or files is None:
        print(f"!!! {name}: {aid} tapılmadı"); return None
    info = info.json(); files = files.json()
    res = "2k" if size > 1024 else "1k"
    alb = load(pick(files, ["Diffuse", "diff", "Color"], res), "RGB")
    nor = load(pick(files, ["nor_gl", "Normal"], res), "RGB")
    rough = load(pick(files, ["Rough", "rough", "Roughness"], res), "L")
    ao = load(pick(files, ["AO", "ao"], res), "L")
    disp = load(pick(files, ["Displacement", "disp", "Height"], res), "L")
    metal = load(pick(files, ["Metal", "metal", "Metalness"], res), "L")
    arm = load(pick(files, ["arm"], res), "RGB") if (rough is None or ao is None) else None
    if arm is not None:
        a_, r_, m_ = arm.split()
        ao = ao or a_; rough = rough or r_; metal = metal or m_
    if alb is None:
        print(f"!!! {name}: albedo yoxdur ({aid})"); return None
    S = (size, size)
    alb = alb.resize(S, Image.LANCZOS)
    nor = (nor or Image.new("RGB", S, (128, 128, 255))).resize(S, Image.LANCZOS)
    rough = (rough or Image.new("L", S, 180)).resize(S, Image.LANCZOS)
    ao = (ao or Image.new("L", S, 255)).resize(S, Image.LANCZOS)
    disp = (disp or Image.new("L", S, 128)).resize(S, Image.LANCZOS)
    metal = (metal or Image.new("L", S, 0)).resize(S, Image.LANCZOS)
    smooth = ImageOps.invert(rough)
    if wet > 0:
        alb, smooth = wetten(alb, smooth, disp, wet)
    ms = Image.merge("RGBA", (metal, Image.new("L", S, 0), Image.new("L", S, 0), smooth))
    base = os.path.join(OUT, f"T_{name}")
    alb.save(base + "_Albedo.png", optimize=True)
    nor.save(base + "_Normal.png", optimize=True)
    Image.merge("RGB", (ao, ao, ao)).save(base + "_AO.png", optimize=True)
    disp.save(base + "_Height.png", optimize=True)
    ms.save(base + "_MetallicSmoothness.png", optimize=True)
    dims = info.get("dimensions") or []
    meters = round(max(dims) / 1000.0, 2) if dims else None
    print(f"{name}: {aid} ({info.get('name')}) -> {size}px, ölçü {meters} m")
    return {"id": aid, "name": info.get("name"), "meters": meters,
            "authors": list((info.get("authors") or {}).keys()), "license": "CC0 (Poly Haven)"}


ONLY = set(sys.argv[sys.argv.index("--only") + 1].split(",")) if "--only" in sys.argv else None


def hdris(cfg):
    """Gecə səması: Poly Haven CC0 HDRI (2k .hdr) -> Assets/Art/Sky/HDRI_<xəritə>.hdr (ProjectSetup skybox kubu edir)."""
    out = os.path.join(ROOT, "Assets", "Art", "Sky")
    os.makedirs(out, exist_ok=True)
    n = 0
    for key, aid in cfg.get("_hdri", {}).items():
        r = get(f"https://api.polyhaven.com/files/{aid}")
        if r is None:
            continue
        try:
            url = r.json()["hdri"]["2k"]["hdr"]["url"]
        except Exception as e:
            print("HDRI faylı tapılmadı", aid, e); continue
        f = get(url)
        if f is None:
            continue
        open(os.path.join(out, f"HDRI_{key}.hdr"), "wb").write(f.content)
        print(f"HDRI {key}: {aid} ({len(f.content) // 1024} KB)")
        n += 1
    return n


def main():
    cfg = json.load(open(os.path.join(ROOT, "tools", "textures", "polyhaven.json"), encoding="utf-8"))
    if ONLY and "hdri" in ONLY:
        print(f"HDRI: {hdris(cfg)}")
        return
    scales_path = os.path.join(OUT, "scales.json")
    scales = json.load(open(scales_path)) if os.path.exists(scales_path) else {}
    credits = []
    ok = 0
    for name, v in cfg.items():
        if name.startswith("_"):
            continue
        aid = v if isinstance(v, str) else v["id"]
        size = 1024 if isinstance(v, str) else int(v.get("size", 1024))
        if ONLY and name not in ONLY:
            continue
        r = convert(name, aid, size, 0.0 if isinstance(v, str) else float(v.get("wet", 0.0)))
        if r is None:
            continue
        ok += 1
        if r["meters"]:
            scales[name] = r["meters"] if isinstance(v, str) or "meters" not in v else float(v["meters"])
        credits.append((name, r))
    json.dump(scales, open(scales_path, "w"), indent=1, sort_keys=True)
    if ONLY:
        print(f"Hazır (yalnız {','.join(sorted(ONLY))}): {ok}")
        return
    lines = ["# Tekstura mənbələri", "", "Poly Haven (polyhaven.com) - CC0. Müəllif göstərmək məcburi deyil, minnətdarlıqla qeyd edirik.", ""]
    for name, r in credits:
        lines.append(f"- T_{name}: {r['name']} (`{r['id']}`), müəlliflər: {', '.join(r['authors']) or '-'}")
    os.makedirs(os.path.join(ROOT, "docs"), exist_ok=True)
    open(os.path.join(ROOT, "docs", "CREDITS_TEXTURES.md"), "w", encoding="utf-8").write("\n".join(lines) + "\n")
    print(f"Hazır: {ok}/{len([k for k in cfg if not k.startswith('_')])}")
    if ok == 0:
        sys.exit(1)


if __name__ == "__main__":
    main()
