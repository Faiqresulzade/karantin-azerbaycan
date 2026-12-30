"""Teksturaların lazım olan ölçüsünü yığılmış oyundan hesablayır -> Assets/Editor/Bootstrap/TextureBudget.cs.

İstifadə: python3 -I tools/ci/tex_budget.py <datapack.unity3d> <TextureBudget.cs> [--zombie 1024] [--player 2048] [--need 3800] [--ms 1] [--ao 0.5]
  pip install UnityPy numpy

Qayda: modelin üstündə tekstura neçə piksel/metr verir (UV sahəsi / real sahə), ekran isə ən yaxından neçəsini göstərə bilir?
  Birinci şəxs silahı kameradan ~0.35 m-dədir, Ultra səviyyədə (1260p) ekran ~3800 piksel/m göstərir (--need). Yarıya endiriləndə də
  bu sıxlıq qalırsa, tekstura kiçildilir: oyunçu fərqi görə bilməz. Bundan başqa:
  - düz rəngli tekstura 64 pikseldir; yarıya endirib-böyüdəndə orta fərq < 1/255 olan da yarıya enir;
  - --ms, --ao: metal/hamarlıq və AO xəritələri üçün tələbin payı (AO yumşaqdır, yarısı bəsdir);
  - personajın saç teksturası bədəndən 5-9 dəfə sıx idi: 1024 yenə bədəndən sıxdır.
Yeni silah və ya personaj əlavə olunandan sonra növbəti yığımın datapack-i ilə yenidən işlət və AssetImportRules.GetVersion-u artır.
"""
import argparse, collections, re
import numpy as np
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler

ap = argparse.ArgumentParser()
ap.add_argument("src"); ap.add_argument("out")
ap.add_argument("--need", type=float, default=3800); ap.add_argument("--ms", type=float, default=1.0); ap.add_argument("--ao", type=float, default=0.5)
ap.add_argument("--zombie", type=int, default=2048); ap.add_argument("--player", type=int, default=2048); ap.add_argument("--hair", type=int, default=1024)
a = ap.parse_args()
env = UnityPy.load(a.src)

WEAPON = re.compile(r"(SM_W_|WPN_)")
CHAR = re.compile(r"(Ch\d\d_|parasite|Yaku|Fuz|zombie_|prisoner|Soldier|Guard_)")
ZOMBIE = re.compile(r"(Ch10_|parasite|Yaku|Fuz|zombie_|prisoner|Guard_)")
HAIR = re.compile(r"Ch(07|17|27|33|37|41)_1002")


def components(go):
    for c in go.m_Component:
        yield c.component if hasattr(c, "component") else c[1]


def scale_of(go):
    s = np.ones(3); tr = next((c.read() for c in components(go) if c.type.name in ("Transform", "RectTransform")), None)
    while tr is not None:
        l = tr.m_LocalScale; s = s * np.array([l.x, l.y, l.z]); f = tr.m_Father
        tr = f.read() if f and f.path_id else None
    return s


cache = {}
def geometry(m, key):
    if key not in cache:
        h = MeshHandler(m); h.process(); v = np.asarray(h.m_Vertices, float).reshape(-1, 3)
        uv = np.asarray(h.m_UV0, float).reshape(len(v), -1)[:, :2] if h.m_UV0 is not None and len(h.m_UV0) else None
        cache[key] = None if uv is None else (v, uv, [np.asarray(t).reshape(-1, 3) for t in h.get_triangles()])
    return cache[key]


# ---- silah teksturalarının sıxlığı: üçbucaqların dörddə biri bundan seyrəkdir (sahəyə görə), ən tələbkar istifadə götürülür
density = {}
for o in env.objects:
    if o.type.name != "MeshRenderer":
        continue
    r = o.read(); go = r.m_GameObject.read()
    mp = next((c.read().m_Mesh for c in components(go) if c.type.name == "MeshFilter"), None)
    if not mp or not mp.path_id:
        continue
    try: m = mp.read()
    except FileNotFoundError: continue                       # Unity-nin daxili meshləri (kub, kvad)
    if not WEAPON.match(m.m_Name) or "LOD1" in m.m_Name:
        continue
    g = geometry(m, (mp.path_id, m.m_Name))
    if g is None:
        continue
    v, uv, subs = g; s = scale_of(go)
    for i, tri in enumerate(subs):
        if i >= len(r.m_Materials) or not r.m_Materials[i].path_id or len(tri) == 0:
            continue
        P = v[tri] * s; U = uv[tri]
        wa = 0.5 * np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1)
        e1 = U[:, 1] - U[:, 0]; e2 = U[:, 2] - U[:, 0]; ua = 0.5 * np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0])
        ok = wa > 1e-10
        if not ok.any():
            continue
        d = np.sqrt(ua[ok] / wa[ok]); k = np.argsort(d); cw = np.cumsum(wa[ok][k]); q = float(d[k][np.searchsorted(cw, 0.25 * cw[-1])])
        for _, t in r.m_Materials[i].read().m_SavedProperties.m_TexEnvs:
            if t.m_Texture and t.m_Texture.path_id:
                try: n = t.m_Texture.read().m_Name
                except Exception: continue
                density[n] = min(density.get(n, 9e9), q)


def loss(im, f):
    h, w = im.shape[0] // f * f, im.shape[1] // f * f; b = im[:h, :w].reshape(h // f, f, w // f, f, 4).mean((1, 3))
    return float(np.sqrt(((im[:h, :w] - np.repeat(np.repeat(b, f, 0), f, 1)) ** 2).mean()))


sizes = {}; before = after = 0
def astc6(w, h):
    s = 0
    while True:
        s += ((w + 5) // 6) * ((h + 5) // 6) * 16
        if w == 1 and h == 1: return s
        w = max(1, w // 2); h = max(1, h // 2)

for o in env.objects:
    if o.type.name != "Texture2D":
        continue
    d = o.read(); n = d.m_Name; w = d.m_Width; nw = w; full = (d.m_StreamData.size if d.m_StreamData else 0)
    if n in density:
        im = np.asarray(d.image.convert("RGBA")).astype(np.float32); kind = n.split("_")[-1]
        need = a.need * {"MetallicSmoothness": a.ms, "AO": a.ao, "Emission": 0.5}.get(kind, 1.0)
        while nw > 256 and density[n] * nw / 2 >= need: nw //= 2
        if im.reshape(-1, 4).std(0).max() < 2: nw = min(nw, 64)
        else:
            if loss(im, 2) < 1: nw = min(nw, w // 2)
            if loss(im, 4) < 1: nw = min(nw, w // 4)
    elif CHAR.match(n):
        nw = 256 if "Emissive" in n else min(w, a.hair) if HAIR.match(n) else min(w, a.zombie if ZOMBIE.match(n) else a.player)
    elif n == "T_Blood_Albedo": nw = 1024
    else: continue
    before += full; after += astc6(nw, max(1, nw * d.m_Height // w))
    if nw != w: sizes[n] = nw

by = collections.defaultdict(list)
for n, s in sorted(sizes.items()): by[s].append(n)
with open(a.out, "w", encoding="utf-8") as f:
    f.write(f"""// Karantin Azərbaycan - teksturaların Android ölçüsü. BU FAYLI tools/ci/tex_budget.py YAZIR (qayda da orada izah olunub), əl ilə dəyişmə.
// Parametrlər: need={a.need:.0f} ms={a.ms:g} ao={a.ao:g} zombie={a.zombie} player={a.player} hair={a.hair}
using System.Collections.Generic;

namespace BakuQuarantine.EditorTools
{{
    public static class TextureBudget
    {{
        static readonly Dictionary<string, int> Size = Build();

        /// <summary>Teksturanın telefondakı ən böyük tərəfi; siyahıda yoxdursa standart ölçü.</summary>
        public static int SizeOf(string file, int standard) => Size.TryGetValue(file, out var s) && s < standard ? s : standard;

        static Dictionary<string, int> Build()
        {{
            var d = new Dictionary<string, int>();
            void Add(int size, string names) {{ foreach (var n in names.Split(' ')) d[n] = size; }}
""")
    for s in sorted(by):
        names = by[s]
        f.write(f"            Add({s},\n")
        lines = []; cur = ""
        for n in names:
            if len(cur) + len(n) > 120: lines.append(cur); cur = ""
            cur += (" " if cur else "") + n
        lines.append(cur)
        f.write(" \" +\n".join("                \"" + l for l in lines) + "\");\n")
    f.write("            return d;\n        }\n    }\n}\n")
print(f"tekstura {len(sizes)} kiçildi; silah + personaj {before/1e6:.1f} -> {after/1e6:.1f} MB (ASTC 6x6)")
