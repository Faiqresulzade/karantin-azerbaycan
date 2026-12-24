"""Küçə canlılarının yerləri: xəritənin FBX-i və <ad>.json-u oxunur, real həndəsəyə şüa atılır -> Life_<açar>.json (Unity oxu: x, z, y).
   python3 life_place.py <Models/Town qovluğu> <çıxış qovluğu> [Icheri May28]"""
import sys, os, json, math, random
import bpy
from mathutils import Vector as V
from mathutils.bvhtree import BVHTree
SRC, OUT = sys.argv[1], sys.argv[2]; UP = V((0, 0, 1))
KEYS = {"Icheri": "icherisheher", "May28": "may28"}


def load(name):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f"{SRC}/{name}.fbx"); vs, fs, cv, cf, cars = [], [], [], [], []
    for o in bpy.data.objects:
        if o.type != 'MESH': continue
        M = o.matrix_world; v = [M @ p.co for p in o.data.vertices]
        if "covered_car" in o.name or "car_burnt" in o.name.lower():
            lo = V([min(p[i] for p in v) for i in range(3)]); hi = V([max(p[i] for p in v) for i in range(3)]); cars.append(((lo + hi) / 2, hi - lo, o.name))
        a, b = (cv, cf) if o.name.startswith("COL_") else (vs, fs); k = len(a); a += v; b += [tuple(k + i for i in p.vertices) for p in o.data.polygons]
    return BVHTree.FromPolygons(vs, fs), BVHTree.FromPolygons(cv, cf) if cf else None, cars


def run(name):
    R = random.Random(7); T, COL, cars = load(name); J = json.load(open(f"{SRC}/{name}.json")); mk = {m["name"]: V((m["x"], m["z"], m["y"])) for m in J["marks"]}
    P = lambda d: V((d["x"], d["z"], d["y"])); places = [(p["name"], P(p)) for p in J["places"]] + [(m["name"], P(m)) for m in J["marks"] if m["name"].startswith(("Generator", "ZoneBarricade", "PlayerSpawn", "FireBarrel", "Extraction", "BossSpawn", "Helicopter"))]
    paths = {}
    for n in sorted(mk):
        if n.startswith("Route_"): paths.setdefault("R", []).append(mk[n])
        elif n.startswith("Loop_"): paths.setdefault(n[:6], []).append(mk[n])
    dry = [(d["x0"], d["z0"], d["x1"], d["z1"]) for d in J.get("dry", [])]; indoor = lambda p: any(a <= p.x <= c and b <= p.y <= d for a, b, c, d in dry)
    def ray(o, d, m): h = T.ray_cast(o, d, m); return (h[0], h[1] if h[1].dot(d) < 0 else -h[1], h[3]) if h[0] is not None else None
    def ground(p, up=1.6): return ray(p + UP * up, -UP, up + 1.6)
    S = []                                                              # (nöqtə, istiqamət, yol)
    for k, pts in paths.items():
        for a, b in zip(pts, pts[1:]):
            n = max(1, int((b - a).length)); d = (b - a); d.z = 0; d.normalize()
            for i in range(n):
                p = a.lerp(b, i / n); g = ground(p)
                if g: S.append((g[0], d, k))
    near = lambda p, L, r: any((V((q.x - p.x, q.y - p.y, 0))).length < r for q in L); PL = [p for _, p in places]; WIN = [p for n, p in places if n.startswith("I_Win")]
    out = dict(lines=[], lamps=[], perch=[], peck=[], props=[], rats=[], radios=[], cars=[]); u = lambda p: dict(x=round(p.x, 3), y=round(p.z, 3), z=round(p.y, 3))

    # iplər (paltar / lampa): iki üz-üzə divar arasında
    used = []; order = list(range(len(S))); R.shuffle(order); k = 0
    for i in order:
        p, d, _ = S[i]
        if indoor(p) or near(p, used, 8.5) or len(out["lines"]) >= 9: continue
        n = V((-d.y, d.x, 0)); h = R.uniform(4.0, 4.7); o = p + UP * h; a = ray(o, n, 7); b = ray(o, -n, 7)
        if not a or not b or a[1].dot(-n) < .75 or b[1].dot(n) < .75: continue
        w = (a[0] - b[0]).length
        if not 3.0 < w < 10.5 or ray(o, UP, 1.2) or ray(o, -UP, 2.4): continue
        ok = all(not ray(b[0].lerp(a[0], t) - n * 0 + UP * .02, -UP, 1.5) for t in (.2, .35, .5, .65, .8))
        if not ok: continue
        kind = "lamp" if k % 3 == 2 else "cloth"; k += 1; used.append(p); items = []
        if kind == "cloth":
            t = .7
            while t < w - .9:
                c = R.choice(["Sheet", "Shirt", "Trousers", "Shirt", "Carpet", "Sheet"]); W = dict(Sheet=1.25, Shirt=.95, Trousers=.46, Carpet=.8)[c]
                if t + W > w - .5: break
                items.append(dict(kind=c, t=round((t + W / 2) / w, 3))); t += W + R.uniform(.15, .8)
        out["lines"].append(dict(kind=kind, ax=round(b[0].x, 3), ay=round(b[0].z, 3), az=round(b[0].y, 3), bx=round(a[0].x, 3), by=round(a[0].z + R.uniform(-.15, .15), 3), bz=round(a[0].y, 3), items=items))
    # tavandan asılan lampalar (damaltı)
    for i in order:
        p, d, _ = S[i]
        if not indoor(p) or near(p, used, 7) or len(out["lamps"]) >= 6: continue
        q = p + V((-d.y, d.x, 0)) * R.uniform(-1.2, 1.2); c = ray(q + UP * 1.7, UP, 6)
        if c and 2.9 < c[0].z - p.z < 7.5: used.append(p); out["lamps"].append(dict(**u(c[0]), drop=round(max(0.05, c[0].z - p.z - 3.1 - .65), 2)))
    # qarğa: hündür kənarlar (damın, divarın üstü) - marşrutdan görünməlidir
    got = []
    for _ in range(9000):
        if len(got) >= 14: break
        p, d, _k = R.choice(S)
        if indoor(p): continue
        a = R.uniform(0, 6.283); q = p + V((math.cos(a), math.sin(a), 0)) * R.uniform(2.5, 11); h = ray(q + UP * 13, -UP, 11.5)
        if not h or h[1].z < .88 or not 2.2 < h[0].z - p.z < 9.5 or near(h[0], got, 4.5): continue
        f = p - h[0]; f.z = 0; f.normalize(); e = ray(h[0] + f * .5 + UP * .3, -UP, 1.6)
        if e: continue                                                   # kənar deyil
        eye = p + UP * 1.6; t = h[0] + UP * .2; v = t - eye; s = ray(eye, v.normalized(), v.length - .12)
        if s: continue
        got.append(h[0]); out["perch"].append(dict(**u(h[0]), yaw=round(math.degrees(math.atan2(f.x, f.y)) + R.uniform(-70, 70), 1)))
    for _ in range(3000):
        if len(out["peck"]) >= 8: break
        p, d, _k = R.choice(S); q = p + V((-d.y, d.x, 0)) * R.choice((-1, 1)) * R.uniform(.8, 3); g = ground(q)
        if indoor(p) or not g or g[1].z < .9 or near(g[0], PL, 1.6) or near(g[0], got, 6): continue
        got.append(g[0]); out["peck"].append(u(g[0]))
    # sınan əşyalar: divar dibi, qapı / pəncərə / interaktivdən kənarda, keçidi daraltmır
    def spot(p, d, side, gap, clear, free=1.25):
        n = V((-d.y, d.x, 0)) * side; h = ray(p + UP * .45, n, 8)
        if not h or h[1].dot(-n) < .6: return None
        nn = V((h[1].x, h[1].y, 0)).normalized(); q = h[0] + nn * gap; g = ground(V((q.x, q.y, p.z)))
        if not g or g[1].z < .93 or abs(g[0].z - p.z) > .6: return None
        q = g[0]
        if (V((q.x - p.x, q.y - p.y, 0))).length < free or near(q, PL, clear) or near(q, WIN, 2.1): return None
        for s2, _d, _k in S:                                             # digər yolun ortası deyil
            if (V((q.x - s2.x, q.y - s2.y, 0))).length < 1.0 and abs(q.z - s2.z) < 1.5: return None
        for i in range(8):
            a = i * .785; v = V((math.cos(a), math.sin(a), 0)); m = ray(q + UP * .3, v, .34)
            if m and v.dot(-nn) < .5: return None
        if ray(q + UP * .05, UP, .9): return None
        return q, nn
    busy = []; kinds = ["Jar", "Crate", "Bottles", "Jar", "Crate"]; R.shuffle(order)
    for i in order:
        if len(out["radios"]) >= 3: break
        p, d, k = S[i]
        if near(p, busy, 38): continue
        s = spot(p, d, R.choice((-1, 1)), .3, 2.2)
        if s: busy.append(s[0]); out["radios"].append(dict(**u(s[0]), yaw=round(math.degrees(math.atan2(s[1].x, s[1].y)) + R.uniform(-12, 12), 1)))
    n = 0
    for rep in range(4):
        for i in order:
            if len(out["props"]) >= 30: break
            p, d, k = S[i]; side = R.choice((-1, 1)); kd = kinds[n % len(kinds)]; s = spot(p, d, side, dict(Jar=.3, Crate=.36, Bottles=.27)[kd], 1.55)
            if not s or near(s[0], busy, 3.0): continue
            busy.append(s[0]); yaw = math.degrees(math.atan2(s[1].x, s[1].y)); out["props"].append(dict(kind=kd, **u(s[0]), yaw=round(yaw + R.uniform(-22, 22), 1))); n += 1
            if kd == "Jar" and R.random() < .45 and len(out["props"]) < 30:   # cüt küp
                t = V((-s[1].y, s[1].x, 0)) * R.choice((-1, 1)) * .5; g = ground(s[0] + t)
                if g and g[1].z > .93 and not near(g[0], PL, 1.5) and not ray(g[0] + UP * .3, t.normalized(), .3): out["props"].append(dict(kind="Jar", **u(g[0]), yaw=round(R.uniform(0, 360), 1)))
    # siçovul yolu: divar boyu ardıcıl nöqtələr
    for k in paths:
        L = [(p, d) for p, d, kk in S if kk == k]
        for side in (-1, 1):
            cur = []
            for p, d in L + [(None, None)]:
                h = ray(p + UP * .3, V((-d.y, d.x, 0)) * side, 6) if p is not None else None; g = ground(h[0] + V((h[1].x, h[1].y, 0)).normalized() * .22) if h and abs(h[1].z) < .5 else None
                if g and g[1].z > .85 and (not cur or ((g[0] - cur[-1]).length < 1.9 and not ray(cur[-1] + UP * .12, (g[0] - cur[-1]).normalized(), (g[0] - cur[-1]).length))): cur.append(g[0])
                else:
                    if len(cur) >= 7: out["rats"].append([u(q) for q in cur[:16]])
                    cur = [g[0]] if g else []
    R.shuffle(out["rats"]); out["rats"] = [dict(pts=r) for r in out["rats"][:9]]
    for c, s, nm in cars: out["cars"].append(dict(**u(c), sx=round(s.x, 2), sy=round(s.z, 2), sz=round(s.y, 2)))
    json.dump(out, open(f"{OUT}/Life_{KEYS[name]}.json", "w"), indent=0, separators=(",", ":")); print(name, {k: len(v) for k, v in out.items()}, "yol nöqtəsi", len(S))


for n in sys.argv[3:] or list(KEYS): run(n)
