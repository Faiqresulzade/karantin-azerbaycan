"""
UI ikonları (Böyük Qayıdış üslubu: ağ, xətli/dolu, 24x24) və silah siluetləri (64x20) -> PNG.
Çıxış: Assets/Resources/UI/Icons/ic_<ad>.png (128 px), Assets/Resources/UI/Weapons/w_<sinif>.png (320x100 px).
CI: rsvg-convert (librsvg2-bin). Lokal yoxlama: python3 tools/ui/icons.py
"""
import os, subprocess, sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT_I = os.path.join(ROOT, "Assets", "Resources", "UI", "Icons")
OUT_W = os.path.join(ROOT, "Assets", "Resources", "UI", "Weapons")
TMP = os.path.join(ROOT, "cache", "ui_svg")
OS = 'fill="none" stroke="#fff" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"'


def svg24(body):
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" width="128" height="128" color="#fff">{body}</svg>'


def svg64(body):
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 20" width="320" height="100" color="#fff">{body}</svg>'


F = 'fill="#fff"'
ICONS = {
    "fire": f'<path d="M12 2.5c1.9 1.7 3 4.2 3 6.8V16H9V9.3c0-2.6 1.1-5.1 3-6.8z" {F}/><rect x="8.4" y="17.2" width="7.2" height="4.3" rx="1" {F}/>',
    "ads": f'<circle cx="12" cy="12" r="7.2" {OS}/><path d="M12 2.5v5M12 16.5v5M2.5 12h5M16.5 12h5" {OS}/><circle cx="12" cy="12" r="1.3" {F}/>',
    "jump": f'<path d="M12 4.5l6 6.2h-3.8v5.6H9.8v-5.6H6z" {F}/><path d="M5 20h14" {OS}/>',
    "crouch": f'<circle cx="14.2" cy="4.6" r="2.3" {F}/><path d="M13.4 8.2l-3.2 5 4.8 2 .3 5.3M10.2 13.2l-3.4 3.4 1.6 4.4M12.2 10.2l4.8.6" {OS}/>',
    "prone": f'<path d="M12 2.6v5.2M9.4 5.4L12 8l2.6-2.6" {OS} stroke-width="2.2"/><circle cx="4.8" cy="14.2" r="2.5" {F}/><path d="M8.4 15.2l8.4.7" {OS} stroke-width="3.4"/><path d="M16.8 15.9l4.8 1.6" {OS} stroke-width="2.4"/><path d="M8.8 13.4L3 11.6" {OS} stroke-width="1.6"/><path d="M2 20.4h20" {OS} stroke-width="1.6" opacity=".55"/>',
    "reload": f'<path d="M19.5 12a7.5 7.5 0 1 1-2.3-5.4" {OS}/><path d="M18.2 2.8l-.6 4.6-4.5-.8" {OS}/><rect x="10.2" y="9.2" width="3.6" height="6.6" rx=".8" {F}/>',
    "frag": f'<ellipse cx="11.5" cy="14.5" rx="6" ry="6.8" {F}/><rect x="9.3" y="5.6" width="4.4" height="3.2" rx=".6" {F}/><path d="M13.6 6.4c3.6-.4 5.4 1.4 5.6 4.6" {OS}/><circle cx="8" cy="5.4" r="1.9" {OS} stroke-width="1.6"/><path d="M6.2 13h10.6M6.6 16.6h9.8" stroke="#000" stroke-opacity=".35" stroke-width="1.2"/>',
    "knife": f'<path d="M3.5 20.5l7.8-7.8M13.2 10.8L20.5 3.5c-.6 4.6-2.6 8-6.1 10.2" {OS}/><path d="M9.6 11l3.4 3.4" {OS} stroke-width="2.6"/>',
    "pause": f'<rect x="6.5" y="5" width="3.6" height="14" rx="1" {F}/><rect x="13.9" y="5" width="3.6" height="14" rx="1" {F}/>',
    "hand": f'<path d="M8.5 12V5.8a1.5 1.5 0 0 1 3 0V11M11.5 10.5V4.5a1.5 1.5 0 0 1 3 0V11M14.5 10.8V6a1.5 1.5 0 0 1 3 0v8.5c0 3.6-2.6 6-6 6-2.6 0-4.2-1.3-5.4-3.4L4 13.2a1.4 1.4 0 0 1 2.3-1.6l2.2 2.4" {OS} stroke-width="1.8"/>',
    "back": f'<path d="M6.5 6.5l11 11M17.5 6.5l-11 11" {OS} stroke-width="2.4"/>',
    "run": f'<circle cx="14.5" cy="4.2" r="2.2" {F}/><path d="M8 9.5l4-2 3 2.6 3 .8M12 7.5l-1.8 5.6 3.6 2.4-1 5.5M10.2 13.1L6.5 15l-2 0" {OS}/>',
    "lock": f'<rect x="5.5" y="10.5" width="13" height="10" rx="2" {F}/><path d="M8.5 10.5V7.5a3.5 3.5 0 0 1 7 0v3" {OS}/>',
    "swap": f'<path d="M4 8h14M14.5 4.5L18 8l-3.5 3.5" {OS}/><path d="M20 16H6M9.5 12.5L6 16l3.5 3.5" {OS}/>',
    # birlikdə oyun: "bura bax" işarəsi və hazır ifadələr
    "ping": f'<path d="M12 21.5c-3.6-4.4-6-7.6-6-11a6 6 0 0 1 12 0c0 3.4-2.4 6.6-6 11z" {OS}/><circle cx="12" cy="10.4" r="2.3" {F}/>',
    "say": f'<path d="M4.5 5h15v10.5h-8L7 19.5v-4H4.5z" {OS}/><circle cx="8.6" cy="10.2" r="1.1" {F}/><circle cx="12" cy="10.2" r="1.1" {F}/><circle cx="15.4" cy="10.2" r="1.1" {F}/>',
    # Təbərzin (tapşırıqla açılan silah), Zaman Bombası, od tələsi
    "axe": f'<path d="M6 21L15.5 6.5" {OS} stroke-width="2.4"/><path d="M12.2 7.2c.4-3 2.4-4.9 5.6-5 2.6 2.4 3.4 6 1.8 9.4-2-1.8-4.2-3.2-7.4-4.4z" {F}/>',
    "emp": f'<path d="M13.6 2.4L5.4 13.6h5.3l-1.3 8L18 10.2h-5.5z" {F}/>',
    "clock": f'<circle cx="12" cy="13" r="7.8" {OS}/><path d="M12 8.6V13l3 2.2M9.5 2.6h5M12 2.6v2.6" {OS}/>',
    "flame": f'<path d="M12.4 2.5c.6 3.4-4.9 6-4.9 11.2A4.6 4.6 0 0 0 12 18.6a4.6 4.6 0 0 0 4.6-4.9c0-2-.9-3.4-1.9-4.7-.3 1.4-.9 2.2-1.8 2.6.6-3.4.5-6.5-.5-9.1z" {F}/><path d="M6 21.4h12" {OS}/>',
    # sirena (BO2 "Monkey Bomb" əvəzi): qırmızı işıqlı qutu + səs dalğaları
    "siren": f'<path d="M7 18v-6a5 5 0 0 1 10 0v6z" {F}/><rect x="5" y="18" width="14" height="3" rx="1" {F}/><path d="M3.5 7.5L2 6M20.5 7.5L22 6M12 4V2" {OS} stroke-width="1.8"/><path d="M10 13.5a2 2 0 0 1 2-2" stroke="#000" stroke-opacity=".4" stroke-width="1.4" fill="none"/>',
    "shield": f'<path d="M12 2.6l7.6 2.6v6.2c0 4.8-3.2 8.2-7.6 10-4.4-1.8-7.6-5.2-7.6-10V5.2z" {F}/><path d="M8 8.2h8v3H8z" fill="#000" opacity=".5"/>',
    "turbine": f'<path d="M12 12v9M8.5 21h7" {OS}/><path d="M12 9.4c-.6-3-.2-5 1.2-7 1.6 2.4 1.4 4.8 0 7zM10.2 11.4c-2.9 1-4.9.9-7.1-.2 2-2 4.4-2.2 6.8-1.2zM13.9 10.2c2.3-2 4.2-2.6 6.6-2.2-1.2 2.6-3.3 3.8-6 3.6z" {F}/><circle cx="12" cy="10.6" r="1.7" {F}/>',
    "turret": f'<rect x="4.5" y="7.2" width="9" height="5.4" rx="1" {F}/><path d="M13.5 9.9H22" {OS} stroke-width="2.6"/><path d="M9 12.6v3M9 15.6L4.5 21M9 15.6l4.5 5.4M9 15.6V21" {OS}/>',
    "spring": f'<path d="M3.5 20.6h17" {OS} stroke-width="2.4"/><path d="M7 18l10-1.8L7 14.4l10-1.8L7 10.8" {OS}/><path d="M12 8.6V2.8M9 5.4l3-2.8 3 2.8" {OS}/>',
    "settings": f'<circle cx="12" cy="12" r="3.2" {OS}/><path d="M12 2.8v2.6M12 18.6v2.6M2.8 12h2.6M18.6 12h2.6M5.5 5.5l1.9 1.9M16.6 16.6l1.9 1.9M5.5 18.5l1.9-1.9M16.6 7.4l1.9-1.9" {OS}/>',
    "heart": f'<path d="M12 20.5s-8-4.8-8-10.6A4.4 4.4 0 0 1 12 7.3a4.4 4.4 0 0 1 8 2.6c0 5.8-8 10.6-8 10.6z" {F}/>',
    "skull": f'<path d="M12 2.8c-4.6 0-8 3.2-8 7.6 0 2.6 1.2 4.4 3 5.4V19h10v-3.2c1.8-1 3-2.8 3-5.4 0-4.4-3.4-7.6-8-7.6z" {F}/><circle cx="8.8" cy="11" r="2" fill="#000" opacity=".55"/><circle cx="15.2" cy="11" r="2" fill="#000" opacity=".55"/><path d="M10 19v2M14 19v2" stroke="#fff" stroke-width="1.6"/>',
    "points": f'<path d="M12 3l2.6 5.6 6.1.7-4.5 4.2 1.2 6L12 16.6 6.6 19.5l1.2-6L3.3 9.3l6.1-.7z" {F}/>',
}

WEAPONS = {
    "rifle": f'<path {F} d="M2 9.2h7.6l2.2-1.6h19.6v-1.4h2.2v1.4h15.2l.6-1h1.6v1h9.6v1.6h-9.4l-.4 1H39.6l-2.4 1.2-1.6 6.1-3.3-.6 1.2-4.6-1.6-.5H25.4l-2.2 3.2h-2.6l1.1-3.2h-6.1L9.6 14.4 2 15.2z"/><path {F} opacity=".55" d="M24.6 11.6h4.8l1.6 6.6-3.2.6z"/>',
    "pistol": f'<path {F} d="M14 6.2h30.2l1.4 1.4v3.2H30.4l-1.8 1.6-1.4 6.6h-6.4l2.2-7.2-1.4-1.4H14z"/><path {F} opacity=".6" d="M45.6 7.4h9.4v2.6h-9.4z"/>',
    "launcher": f'<path {F} d="M5 9h40v3.2H5z"/><path {F} d="M45 7.2h3.4l5-2.4 7.2 5.4-7.2 5.4-5-2.4H45z" opacity=".85"/><path {F} d="M2 8.2h4v5H2zM18 12.2h3l-1.2 5.6h-2.6zM29 12.2h3l-1.2 5.6h-2.6zM22 6.2h4v2.8h-4z"/>',
    "smg": f'<path {F} d="M4 7.4h10v1.6H6.2v3.2H4z"/><path {F} d="M14 6.4h27v4.8H14z"/><path {F} d="M41 7.6h11v2.2H41z"/><path {F} d="M20 11.2h4.4l-1.4 6.2h-3.4z"/><path {F} opacity=".7" d="M30 11.2h3.6l.8 7.6h-3.6z"/><path {F} opacity=".55" d="M44 6.6h2v1h-2z"/>',
    "shotgun": f'<path {F} d="M2 9.6l9.4-1.6h6v4.2H11.2L2 14.2z"/><path {F} d="M17.4 7.4h14v4.6h-14z"/><path {F} d="M31.4 7.6h30.6v1.8H31.4z"/><path {F} d="M31.4 10.2h24v1.6h-24z"/><path {F} opacity=".7" d="M38 9.6h10v2.8H38z"/><path {F} d="M19.6 12h3.6l-1.2 4.2h-3.2z"/>',
    "lmg": f'<path {F} d="M2 8.4h10l2-1.6v5.8H2z"/><path {F} d="M14 5.8h20v6.4H14z"/><path {F} d="M34 6.8h13v3.8H34z"/><path {F} d="M47 7.8h15v1.8H47z"/><path {F} opacity=".75" d="M19.5 12.2h9v6h-9z"/><path {F} d="M22 4.2h8v1.6h-8z"/><path d="M51 9.6l-3 8.4M51 9.6l3 8.4" stroke="#fff" stroke-width="1.4" fill="none"/>',
    "sniper": f'<path {F} d="M2 9.6l8.4-1.4H20v3.8H11L2 14z"/><path {F} d="M20 8.2h12.4v3.6H20z"/><path {F} d="M32.4 8.8H62v1.5H32.4z"/><path {F} d="M19.6 4h15v3H19.6z"/><path {F} opacity=".7" d="M17.6 4.4h2v2.2h-2zM34.6 4.4h2.2v2.2h-2.2z"/><path {F} d="M22.4 11.8h3.2l-1.4 5h-3z"/><path {F} d="M30.6 6.6h3.4v1.4h-3.4z"/>',
    "wonder": f'<path {F} d="M12 6h24c4.4 0 6.6 1.8 6.6 4s-2.2 4-6.6 4H12z"/><path {F} opacity=".85" d="M44 6.6h3v6.8h-3zM48.4 7.4h3v5.2h-3zM52.8 8.2h3v3.6h-3z"/><path {F} d="M16 14h5.4l-2 6h-5.2z"/><path {F} opacity=".7" d="M22 3h9v3h-9z"/><circle cx="58.6" cy="10" r="1.6" {F} opacity=".6"/>',
}


def dedupe(svg):
    """Təkrarlanan atributlar (BQ-də CSS-ə görə keçərli idi): sonuncu qalır."""
    import re

    def fix(m):
        tag = m.group(0)
        attrs = re.findall(r'([\w:-]+)="([^"]*)"', tag)
        seen = {}
        for k, v in attrs:
            seen[k] = v
        name = re.match(r"<\s*([\w:-]+)", tag).group(1)
        end = "/>" if tag.rstrip().endswith("/>") else ">"
        return "<" + name + "".join(f' {k}="{v}"' for k, v in seen.items()) + end
    return re.sub(r"<[a-zA-Z][^<>]*>", fix, svg)


def render(svg, out, w, h):
    svg = dedupe(svg)
    os.makedirs(os.path.dirname(out), exist_ok=True); os.makedirs(TMP, exist_ok=True)
    src = os.path.join(TMP, os.path.basename(out)[:-4] + ".svg")
    open(src, "w").write(svg)
    subprocess.run(["rsvg-convert", "-w", str(w), "-h", str(h), "-o", out, src], check=True)


def main():
    for k, b in ICONS.items():
        render(svg24(b), os.path.join(OUT_I, f"ic_{k}.png"), 128, 128)
    for k, b in WEAPONS.items():
        render(svg64(b), os.path.join(OUT_W, f"w_{k}.png"), 320, 100)
    print(f"UI ikonları: {len(ICONS)}, silah siluetləri: {len(WEAPONS)}")


if __name__ == "__main__":
    main()
