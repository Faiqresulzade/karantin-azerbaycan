# Karantin Azərbaycan - Google Play ekran şəkilləri: CI kadrları (store=1, Shots/store/*.jpg) + üç dildə qısa yazı -> 1920x1080.
#   python3 shots.py <kadrlar qovluğu> <çıxış qovluğu>     (şriftlər: BigShouldersStencil-Black.ttf cari qovluqda)
# PICK: hər səhnədən üç kadr var (<ad>, <ad>_1, <ad>_2) - ən yaxşısının adı yazılır.
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageEnhance

PICK = [
    ("i1_street", ("HƏR RAUND DAHA ÇOX ZOMBİ", "HER RAUNT DAHA ÇOK ZOMBİ", "MORE ZOMBIES EVERY ROUND")),
    ("i2_tower", ("QIZ QALASINA QƏDƏR DÖYÜŞ", "KIZ KALESİ'NE KADAR SAVAŞ", "FIGHT TO THE MAIDEN TOWER")),
    ("i4_boss", ("QALA KEŞİKÇİSİNİ DAYANDIR", "KALE BEKÇİSİNİ DURDUR", "STOP THE FORTRESS GUARD")),
    ("i3_wonder", ("MÖCÜZƏ SİLAHLARI TAP", "MUCİZE SİLAHLARI BUL", "FIND THE WONDER WEAPONS")),
    ("i5_box", ("BƏXTİNİ SANDIQDA SINA", "ŞANSINI SANDIKTA DENE", "TRY YOUR LUCK WITH THE BOX")),
    ("m1_square", ("İKİNCİ XƏRİTƏ: 28 MAY", "İKİNCİ HARİTA: 28 MAYIS", "SECOND MAP: 28 MAY")),
    ("m2_chain", ("BİR ATƏŞ, BÜTÜN DALĞA", "TEK ATIŞ, BÜTÜN DALGA", "ONE SHOT, THE WHOLE WAVE")),
    ("i6_hud", ("DÜYMƏLƏRİ ÖZÜNƏ GÖRƏ DÜZ", "DÜĞMELERİ KENDİNE GÖRE DİZ", "SET THE BUTTONS YOUR WAY")),
]
W, H = 1920, 1080


def compose(src, text, room=W - 200):
    im = Image.open(src).convert("RGB").resize((W, H), Image.LANCZOS)
    im = ImageEnhance.Color(ImageEnhance.Contrast(im).enhance(1.04)).enhance(1.08)
    a = np.asarray(im, np.float32)
    y = np.linspace(0, 1, H, dtype=np.float32)[:, None, None]
    a *= 1 - 0.78 * np.clip((0.30 - y) / 0.30, 0, 1) ** 1.1          # yazı yuxarıda: aşağıda silah və düymələr var
    im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).convert("RGBA")
    size = 118
    f = ImageFont.truetype("BigShouldersStencil-Black.ttf", size)
    d = ImageDraw.Draw(im)
    while d.textbbox((0, 0), text, font=f)[2] > room:
        size -= 4; f = ImageFont.truetype("BigShouldersStencil-Black.ttf", size)
    b = d.textbbox((0, 0), text, font=f)
    x, ty = (W - (b[2] - b[0])) // 2 - b[0], 62 - b[1]
    sh = Image.new("RGBA", im.size, (0, 0, 0, 0))
    ImageDraw.Draw(sh).text((x + 4, ty + 6), text, font=f, fill=(0, 0, 0, 235))
    im.alpha_composite(sh.filter(ImageFilter.GaussianBlur(7)))
    d = ImageDraw.Draw(im)
    d.text((x, ty), text, font=f, fill=(242, 239, 230, 255))
    yb = 62 + (b[3] - b[1]) + 26
    for i, c in enumerate(((0, 181, 226), (239, 51, 64), (80, 158, 47))):
        d.rectangle([W // 2 - 147 + i * 98, yb, W // 2 - 147 + i * 98 + 94, yb + 9], fill=c)
    return im.convert("RGB")


if __name__ == "__main__":
    src, out = sys.argv[1], sys.argv[2]
    for k, lang in enumerate(("az", "tr", "en")):
        os.makedirs(f"{out}/{lang}", exist_ok=True)
        for n, (name, texts) in enumerate(PICK, 1):
            p = f"{src}/{name}.jpg"
            if os.path.exists(p):
                compose(p, texts[k], 1180 if "hud" in name else W - 200).save(         # hud: raund və xal yazının altında qalmasın
                    f"{out}/{lang}/{n}_{name.split('_')[1]}.jpg", quality=93)
