# Karantin Azərbaycan - raund işarələri: qanla çəkilmiş çubuqlar (1-5) və rəqəmlər (0-9). Orijinal çəkilişdir, koddan yaranır.
#   python3 tools/ui/round_marks.py  ->  Assets/Resources/UI/Round/{t0..t4,d0..d9}.png
import math, os, random
from PIL import Image, ImageDraw, ImageFilter, ImageChops
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Resources", "UI", "Round")
K = 4


def arc(cx, cy, rx, ry, a0, a1, n=26):
    return [(cx + rx * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy + ry * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


D = {  # 0..1 qutuda ştrixlər
    0: [arc(.5, .5, .30, .40, -70, 300)],
    1: [[(.30, .26), (.54, .08), (.52, .5), (.55, .93)]],
    2: [arc(.48, .30, .27, .21, -170, 40) + [(.45, .66), (.20, .90)], [(.17, .89), (.84, .86)]],
    3: [arc(.45, .29, .28, .20, -160, 85), arc(.44, .69, .33, .22, -85, 160)],
    4: [[(.60, .06), (.38, .38), (.14, .64)], [(.10, .63), (.90, .60)], [(.66, .32), (.63, .65), (.66, .95)]],
    5: [[(.80, .09), (.28, .11)], [(.29, .09), (.25, .45)] + arc(.45, .67, .33, .24, -100, 150)],
    6: [[(.70, .07), (.40, .30), (.22, .60)] + arc(.50, .69, .28, .22, 200, -160)],
    7: [[(.14, .11), (.84, .09)], [(.84, .08), (.58, .45), (.42, .94)]],
    8: [arc(.5, .28, .23, .19, 60, -300), arc(.5, .70, .30, .23, -80, 290)],
    9: [arc(.50, .31, .27, .22, 10, 372) + [(.74, .55), (.62, .94)]],
}


def dense(p, step=.006):
    r = []
    for (x0, y0), (x1, y1) in zip(p, p[1:]):
        n = max(1, int(math.hypot(x1 - x0, y1 - y0) / step))
        r += [(x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n) for i in range(n)]
    return r + [p[-1]]


def paint(strokes, w, h, width, seed):
    rnd = random.Random(seed); W, H = w * K, h * K
    a = Image.new("L", (W, H), 0); lum = Image.new("L", (W, H), 200)
    for st in strokes:
        p = dense(st); m = len(p); base = width * H
        # əsas fırça: qalınlığı dəyişən dairələr, sonra quru tüklər və səpələnmiş damcılar
        da = ImageDraw.Draw(a); ph = rnd.random() * 9
        for i, (x, y) in enumerate(p):
            t = i / m; r = base * (.36 + .11 * math.sin(t * 7 + ph) + .05 * rnd.random()) * (1 - .42 * max(0, t - .72) / .28) * min(1, .55 + t * 6)
            X, Y = x * W + base * .05 * math.sin(t * 23 + ph), y * H
            da.ellipse([X - r, Y - r, X + r, Y + r], fill=255)
        for b in range(34):
            off = rnd.uniform(-.62, .62) * base; s0 = rnd.uniform(0, .5); s1 = min(1, s0 + rnd.uniform(.25, .9)); th = rnd.uniform(.02, .06) * base
            q = p[int(s0 * (m - 1)): int(s1 * (m - 1)) + 1]
            pts = []
            for i in range(0, len(q) - 1, 3):
                dx, dy = q[min(i + 3, len(q) - 1)][0] - q[i][0], q[min(i + 3, len(q) - 1)][1] - q[i][1]; L = math.hypot(dx * W, dy * H) or 1
                pts.append((q[i][0] * W - dy * H / L * off, q[i][1] * H + dx * W / L * off))
            if len(pts) > 1: da.line(pts, fill=255 if abs(off) > base * .3 else 0 if rnd.random() < .16 and s0 > .2 else 255, width=max(1, int(th)))
        for _ in range(16):
            i = rnd.randrange(m); r = base * rnd.uniform(.02, .10); X = p[i][0] * W + rnd.gauss(0, base * .75); Y = p[i][1] * H + rnd.gauss(0, base * .75); da.ellipse([X - r, Y - r, X + r, Y + r], fill=255)
        for _ in range(rnd.randint(1, 3)):      # axan damcı
            i = rnd.randrange(m // 3, m); X, Y = p[i][0] * W, p[i][1] * H; r = base * rnd.uniform(.06, .11); L = base * rnd.uniform(.5, 1.5)
            for k in range(30): f = k / 29; rr = r * (1 - .45 * f) if f < .9 else r * 1.25; da.ellipse([X - rr, Y + L * f - rr, X + rr, Y + L * f + rr], fill=255)
    noise = Image.effect_noise((W // 5, H // 5), 95).resize((W, H), Image.BICUBIC).filter(ImageFilter.GaussianBlur(K))
    a = ImageChops.multiply(a.filter(ImageFilter.GaussianBlur(K * .7)), noise.point(lambda v: 255 if v > 92 else int(max(0, v - 60) * 7.9)))
    lum = noise.point(lambda v: int(118 + min(137, v * .75)))
    a, lum = a.resize((w, h), Image.LANCZOS), lum.resize((w, h), Image.LANCZOS)
    return Image.merge("RGBA", (lum, lum, lum, a))


os.makedirs(OUT, exist_ok=True); random.seed(3)
for n, st in D.items():
    paint(st, 176, 256, .150, 40 + n).save(os.path.join(OUT, f"d{n}.png"))
for i, (x0, x1) in enumerate([(.55, .45), (.42, .52), (.58, .50), (.44, .56)]):
    paint([[(x0, .06), ((x0 + x1) / 2 + .06, .5), (x1, .94)]], 72, 256, .105, 7 + i).save(os.path.join(OUT, f"t{i}.png"))
paint([[(.03, .80), (.35, .60), (.70, .36), (.97, .16)]], 320, 256, .105, 77).save(os.path.join(OUT, "t4.png"))
