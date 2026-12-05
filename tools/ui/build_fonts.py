"""
UI şriftləri (SIL Open Font License): Big Shoulders Stencil Display, Barlow Condensed, JetBrains Mono.
tools/ui/fonts/<Ad>.{latin,latinext}.woff2 (Böyük Qayıdış-dakı alt dəstlər) -> Assets/Resources/UI/Fonts/<Ad>.ttf
(latin + latin-ext birləşdirilir: Azərbaycan hərfləri ə ğ ı ş ç ö ü). CI: pip install fonttools brotli.
"""
import glob, os, sys
from fontTools.ttLib import TTFont
from fontTools import merge

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, "tools", "ui", "fonts")
OUT = os.path.join(ROOT, "Assets", "Resources", "UI", "Fonts")
TMP = os.path.join(ROOT, "cache", "fonts")
os.makedirs(OUT, exist_ok=True); os.makedirs(TMP, exist_ok=True)


def to_ttf(woff2, out):
    f = TTFont(woff2)
    f.flavor = None
    f.save(out)
    return out


names = sorted({os.path.basename(p).split(".")[0] for p in glob.glob(os.path.join(SRC, "*.woff2"))})
for n in names:
    parts = [to_ttf(os.path.join(SRC, f"{n}.{s}.woff2"), os.path.join(TMP, f"{n}.{s}.ttf"))
             for s in ("latin", "latinext") if os.path.exists(os.path.join(SRC, f"{n}.{s}.woff2"))]
    dst = os.path.join(OUT, n + ".ttf")
    try:
        m = merge.Merger(options=merge.Options(drop_tables=["vmtx", "vhea", "MATH", "GSUB", "GPOS", "GDEF"]))
        font = m.merge(parts)
        font.save(dst)
        cmap = font.getBestCmap()
        print(f"OK {n}: {len(cmap)} simvol, ə={'var' if 0x259 in cmap else 'YOX'} ş={'var' if 0x15F in cmap else 'YOX'}")
    except Exception as e:
        print(f"!!! {n} birləşmədi ({e}); yalnız latin + ayrıca latin-ext")
        import shutil
        shutil.copy(parts[0], dst)
        if len(parts) > 1:
            shutil.copy(parts[1], os.path.join(OUT, n + "_Ext.ttf"))
sys.exit(0)
