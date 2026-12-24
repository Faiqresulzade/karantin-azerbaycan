"""Küləkdə uçan qəzetin teksturası (uydurma "Qala xəbərləri"). python3 newspaper.py T_Newspaper.png"""
import sys, random
from PIL import Image, ImageDraw, ImageFont, ImageFilter
R = random.Random(7); W, H = 512, 716; INK = (48, 44, 40)
F = lambda s, b=True: ImageFont.truetype(f"/usr/share/fonts/truetype/dejavu/DejaVuSerif{'-Bold' if b else ''}.ttf", s)
im = Image.new("RGB", (W, H), (232, 226, 208)); d = ImageDraw.Draw(im)
def mid(y, t, f): d.text(((W - d.textlength(t, font=f)) / 2, y), t, font=f, fill=INK)
mid(18, "QALA XƏBƏRLƏRİ", F(43)); d.line((20, 74, W - 20, 74), INK, 2); d.line((20, 78, W - 20, 78), INK, 1); mid(83, "SON BURAXILIŞ", F(13)); d.line((20, 104, W - 20, 104), INK, 1)
mid(114, "ŞƏHƏR BAĞLANDI", F(47)); mid(172, "Karantin rayonlarına giriş-çıxış yoxdur", F(17, False))
def col(x, y, w, h):
    while y < y0 + h:
        n = R.randint(3, 8)
        for i in range(n):
            if y > y0 + h: return
            x1 = x + (6 if i == 0 else 0); e = x + (w if i < n - 1 else w * R.uniform(.3, .8))
            while x1 < e: l = R.randint(8, 30); d.line((x1, y, min(e, x1 + l), y), (112, 106, 96), 3); x1 += l + 4
            y += 7
        y += 6
y0 = 206; d.rectangle((20, 206, 326, 396), (96, 92, 86))
for k in range(24): x = 20 + k * 12.8; h = R.randint(30, 110); d.rectangle((x, 396 - h, x + 12.8, 396), (58, 54, 50))                       # şəkil: gecə şəhəri
d.polygon([(232, 396), (238, 262), (276, 262), (282, 396)], (40, 37, 34)); d.ellipse((60, 222, 92, 254), (214, 208, 190))
for x in (340,): col(x, 210, 152, 186)
y0 = 414; [col(20 + i * 160, 414, 152, 200) for i in range(3)]
d.line((20, 630, W - 20, 630), INK, 2); d.text((24, 640), "ELAN: işıqları söndürün, səs salmayın", font=F(20), fill=INK); y0 = 676; col(20, 678, 470, 26)
# köhnəlik: saralma, ləkə, qat izi
st = Image.new("L", (W, H), 0); s = ImageDraw.Draw(st)
for _ in range(14): x, y, r = R.randint(0, W), R.randint(0, H), R.randint(20, 90); s.ellipse((x - r, y - r, x + r, y + r), R.randint(14, 60))
s.rectangle((0, H // 2 - 2, W, H // 2 + 2), 70); s.rectangle((W // 2 - 2, 0, W // 2 + 2, H), 60)
im = Image.composite(Image.new("RGB", (W, H), (120, 92, 58)), im, st.filter(ImageFilter.GaussianBlur(5))); im.resize((512, 512), Image.LANCZOS).save(sys.argv[1])
