# Karantin Azərbaycan - Google Play ekran şəkilləri: qurulmuş səhnələr (store=2, Shots/store/sc_*.jpg) + üç dildə qısa yazı -> 1920x1080.
#   python3 shots.py <kadrlar qovluğu> <çıxış qovluğu> [şrift qovluğu]      (şrift: BigShouldersStencil-Black.ttf)
# PICK: kadr, yazının yeri (top/bottom, left/right/center), kəsim (mərkəz x, y, böyütmə), işıq, üç dildə yazı; |söz| qızılı rəngdədir.
import os, sys
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

PICK = [
    dict(src="sc_horde_c", pos="bottom-left", gain=1.06, t=("BAKI |KARANTİNDƏDİR|", "BAKÜ |KARANTİNADA|", "BAKU IS |QUARANTINED|")),
    dict(src="sc_team_b", pos="bottom-left", gain=1.04, t=("|DOSTLARINLA| ONLAYN OYNA", "|ARKADAŞLARINLA| ONLINE OYNA", "PLAY ONLINE |WITH FRIENDS|")),
    dict(src="sc_boss_a", pos="bottom-right", gain=1.08, t=("|QALA KEŞİKÇİSİNİ| DAYANDIR", "|KALE BEKÇİSİNİ| DURDUR", "STOP THE |FORTRESS GUARD|")),
    dict(src="sc_fp_dual_0", pos="top-left", gain=1.10, t=("HƏR RAUND |DAHA ÇOX ZOMBİ|", "HER RAUNT |DAHA ÇOK ZOMBİ|", "|MORE ZOMBIES| EVERY ROUND")),
    dict(src="sc_boom_a", pos="bottom-left", gain=1.04, t=("PARTLAT, QAÇ, |SAĞ QAL|", "PATLAT, KAÇ, |HAYATTA KAL|", "BLAST, RUN, |SURVIVE|")),
    dict(src="sc_fp_metro_0", pos="top-left", gain=1.08, t=("İKİNCİ XƏRİTƏ: |28 MAY|", "İKİNCİ HARİTA: |28 MAYIS|", "SECOND MAP: |28 MAY|")),
    dict(src="sc_poster_a", pos="bottom-left", gain=1.16, crop=(0.52, 0.56, 1.18), t=("|8 QƏHRƏMANDAN| BİRİNİ SEÇ", "|8 KAHRAMANDAN| BİRİNİ SEÇ", "CHOOSE ONE OF |8 HEROES|")),
    dict(src="sc_fp_hud_0", pos="top-center", gain=1.12, room=1130, t=("DÜYMƏLƏRİ |ÖZÜNƏ GÖRƏ DÜZ|", "DÜĞMELERİ |KENDİNE GÖRE DİZ|", "SET THE BUTTONS |YOUR WAY|")),
]
W, H = 1920, 1080
CREAM, GOLD = (244, 240, 230), (255, 190, 70)
FONT = "BigShouldersStencil-Black.ttf"


def grade(bgr, gain=1.0, sat=1.1):
    """Kontrast, doyğunluq, kənarların qaralması və yüngül itilik (mağazada kiçik görünəndə də oxunsun)."""
    lut = np.clip((np.arange(256) / 255.0 * gain), 0, 1); lut = lut + 0.10 * (lut - 0.5) * (1 - np.abs(2 * lut - 1)) * 2
    im = cv2.LUT(bgr, (np.clip(lut, 0, 1) * 255).astype(np.uint8))
    hsv = cv2.cvtColor(im, cv2.COLOR_BGR2HSV); hsv[..., 1] = cv2.LUT(hsv[..., 1], np.clip(np.arange(256) * sat, 0, 255).astype(np.uint8)); im = cv2.cvtColor(hsv, cv2.COLOR_HSV2BGR)
    im = cv2.addWeighted(im, 1.35, cv2.GaussianBlur(im, (0, 0), 1.6), -0.35, 0)
    y, x = np.mgrid[0:H, 0:W].astype(np.float32); r = np.sqrt(((x - W / 2) / (W * 0.62)) ** 2 + ((y - H / 2) / (H * 0.70)) ** 2)
    v = (np.clip(1.0 - 0.45 * np.clip(r - 0.55, 0, 1) ** 1.4, 0, 1) * 255).astype(np.uint8)
    return cv2.multiply(im, cv2.merge([v, v, v]), scale=1 / 255)


def crop(im, cx=0.5, cy=0.5, zoom=1.0):
    h, w = im.shape[:2]; cw, ch = w / zoom, h / zoom; x = min(max(cx * w - cw / 2, 0), w - cw); y = min(max(cy * h - ch / 2, 0), h - ch)
    return cv2.resize(im[int(y):int(y + ch), int(x):int(x + cw)], (W, H), interpolation=cv2.INTER_AREA)


def caption(im, text, pos, fonts, room=W - 230):
    vert, side = pos.split("-"); parts = [(p, i % 2 == 1) for i, p in enumerate(text.split("|")) if p]
    size = 132
    while True:
        f = ImageFont.truetype(os.path.join(fonts, FONT), size); wid = sum(f.getlength(p) for p, _ in parts)
        if wid <= room or size < 60: break
        size -= 4
    asc = f.getbbox("QŞİ"); th = asc[3] - asc[1]; pad = 60
    x = {"left": 96, "right": W - 96 - wid, "center": (W - wid) / 2}[side]; y = 78 if vert == "top" else H - 78 - th
    # yazının altında kənardan gələn qaraltı
    yy = np.linspace(0, 1, H, dtype=np.float32); k = np.clip((0.36 - yy) / 0.36, 0, 1) if vert == "top" else np.clip((yy - 0.64) / 0.36, 0, 1)
    a = np.asarray(im, np.float32) * (1 - 0.82 * k ** 0.9)[:, None, None]; im = Image.fromarray(a.astype(np.uint8)).convert("RGBA")
    lay = Image.new("RGBA", (W, H), (0, 0, 0, 0)); sh = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d, ds = ImageDraw.Draw(lay), ImageDraw.Draw(sh); cx = x
    for p, hot in parts:
        ds.text((cx + 5, y - asc[1] + 7), p, font=f, fill=(0, 0, 0, 240)); d.text((cx, y - asc[1]), p, font=f, fill=(GOLD if hot else CREAM) + (255,)); cx += f.getlength(p)
    yb = y + th + 24 if vert == "top" else y - 36
    bx = x if side == "left" else x + wid - 300 if side == "right" else W / 2 - 150
    for i, c in enumerate(((0, 181, 226), (239, 51, 64), (80, 158, 47))): d.rectangle([bx + i * 102, yb, bx + i * 102 + 96, yb + 10], fill=c)
    im.alpha_composite(sh.filter(ImageFilter.GaussianBlur(8))); im.alpha_composite(lay)
    return im.convert("RGB")


if __name__ == "__main__":
    src, out = sys.argv[1], sys.argv[2]; fonts = sys.argv[3] if len(sys.argv) > 3 else "."
    for n, p in enumerate(PICK, 1):
        im = cv2.imread(f"{src}/{p['src']}.jpg")
        if im is None: print("yoxdur:", p["src"]); continue
        im = grade(crop(im, *p.get("crop", (0.5, 0.5, 1.0))), p.get("gain", 1.0), p.get("sat", 1.1)); base = Image.fromarray(cv2.cvtColor(im, cv2.COLOR_BGR2RGB))
        for k, lang in enumerate(("az", "tr", "en")):
            os.makedirs(f"{out}/{lang}", exist_ok=True); caption(base, p["t"][k], p["pos"], fonts, p.get("room", W - 230)).save(f"{out}/{lang}/{n}_{p['src'].split('_')[1] if not p['src'].startswith('sc_fp') else p['src'].split('_')[2]}.jpg", quality=92, subsampling=0)
