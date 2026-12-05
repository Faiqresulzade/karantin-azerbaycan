"""Tekstura önizləməsi: albedo * işıq(normal) * AO, kontakt vərəqəsi."""
import sys, glob, os, numpy as np
from PIL import Image, ImageDraw
d, out = sys.argv[1], sys.argv[2]; W = 300
names = sorted({os.path.basename(f)[2:].rsplit('_', 1)[0] for f in glob.glob(d + '/T_*_Albedo.png')})
sheet = Image.new('RGB', (W * 4, W * ((len(names) + 3) // 4)), (20, 20, 20))
L = np.array([-0.5, 0.6, 0.62]); L /= np.linalg.norm(L)
for i, n in enumerate(names):
    a = np.asarray(Image.open(f'{d}/T_{n}_Albedo.png').convert('RGB').resize((W, W)), float) / 255
    nm = np.asarray(Image.open(f'{d}/T_{n}_Normal.png').convert('RGB').resize((W, W)), float) / 127.5 - 1
    ao = np.asarray(Image.open(f'{d}/T_{n}_AO.png').convert('L').resize((W, W)), float)[..., None] / 255
    ms = np.asarray(Image.open(f'{d}/T_{n}_MetallicSmoothness.png').resize((W, W)), float)[..., 3:4] / 255
    lam = np.clip((nm * L).sum(2, keepdims=True), 0, 1)
    H = (L + [0, 0, 1]); H /= np.linalg.norm(H)
    spec = np.clip((nm * H).sum(2, keepdims=True), 0, 1) ** (2 + ms * 80) * ms * 0.6
    img = np.clip(a * (0.25 + 0.95 * lam) * ao + spec, 0, 1)
    tile = Image.fromarray((img * 255).astype(np.uint8))
    ImageDraw.Draw(tile).text((6, 6), n, fill=(255, 255, 0))
    sheet.paste(tile, ((i % 4) * W, (i // 4) * W))
sheet.save(out)
