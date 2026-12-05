"""
Xəritə qurucuları üçün: xarici yüksək poliqonlu modellər (Assets/Resources/asset_catalog.json) mövcud olan növlərdə
prosedural prop yerinə 'Asset_<növ>_<n>' Empty markeri qoyulur; Unity (ProjectSetup.BuildMapScene) həmin markerdə
uyğun prefab variantını (LODGroup + kolliziya) yaradır. Kataloq yoxdursa hər şey əvvəlki kimi prosedural qalır.
"""
import json, math, os

_cat_kinds = set()
_mount = {}         # növ -> (mount, wallSide)
_empty = None
_count = 0
MAP = {}            # prosedural növ -> asset növü


def init(root, empty_fn, lamp_kind="lamp_old"):
    global _empty, _cat_kinds, MAP
    _empty = empty_fn
    p = os.path.join(root, "Assets", "Resources", "asset_catalog.json")
    if os.path.exists(p):
        cat = json.load(open(p, encoding="utf-8"))
        _cat_kinds = {a["kind"] for a in cat.get("assets", [])}
        for a in cat.get("assets", []):
            _mount[a["kind"]] = (a.get("mount", "ground"), a.get("wallSide", "-x"), (a.get("bounds") or [0.8])[0])
        for k, v in cat.get("kinds", {}).items():          # fallback (məs. bus_burnt -> bus)
            if v.get("fallback") in _cat_kinds:
                _cat_kinds.add(k)
    MAP = {"car": "car", "car_burnt": "car_burnt", "bus": "bus", "bus_burnt": "bus_burnt", "barrel": "barrel",
           "barrier": "barrier", "lamp": lamp_kind, "lamp_off": lamp_kind}
    print("Xarici modellər (növlər):", ", ".join(sorted(_cat_kinds)) or "yoxdur - prosedural")


def has(kind):
    return kind in _cat_kinds


def marker(kind, loc, ang=0.0, z=0.0, tilt=(0.0, 0.0), extra=""):
    """Asset markeri (kataloqda növ yoxdursa None)."""
    global _count
    if kind not in _cat_kinds or _empty is None:
        return None
    e = _empty(f"Asset_{kind}{extra}_{_count}", (loc.x, loc.y, z), 1.0, 'ARROWS')
    e.rotation_euler = (tilt[0], tilt[1], ang)
    _count += 1
    return e


def try_replace(kind, loc, ang, tilt, z):
    """place() üçün: yalnız düz dayanan proplar (aşmış/yıxılmış variantlar prosedural qalır)."""
    ak = MAP.get(kind)
    if ak is None or abs(tilt[0]) > 1e-3 or abs(tilt[1]) > 1e-3:
        return None
    return marker(ak, loc, ang, z, extra="_off" if kind == "lamp_off" else "")


def dress(wall_points, clear, rng, budget):
    """Küçə əşyaları: divar boyunca zibil qutusu, elektrik qutuları, yanğın kranı, xırda əşyalar, örtülü maşın."""
    placed = {k: 0 for k in budget}
    order = [k for k in budget for _ in range(budget[k])]
    rng.shuffle(order)
    pts = wall_points(len(order) * 6)
    i = 0
    for kind in order:
        if not has(kind):
            continue
        while i < len(pts):
            base, n_, t_ = pts[i]; i += 1
            off = {"car_covered": 2.4, "military": 4.5, "debris": 1.0, "sandbag": 0.7}.get(kind, 0.55)
            p = base + n_ * off
            big = off >= 2.0
            if not clear(p, 6.0 if big else (2.8 if kind == "debris" else 2.0), 3.0, 1.6 if big else (0.9 if kind == "debris" else 0.3)):
                continue
            face = math.atan2(n_.y, n_.x)
            if kind in ("car_covered", "military"):
                ang = math.atan2(t_.y, t_.x) + rng.uniform(-0.15, 0.15)
            elif kind in ("clutter", "debris"):
                ang = rng.uniform(0, math.tau)
            else:
                ang = face + math.pi / 2 + rng.uniform(-0.1, 0.1)
            marker(kind, p, ang)
            placed[kind] += 1
            break
    print("Küçə əşyaları:", ", ".join(f"{k} {v}" for k, v in placed.items() if v))
    return placed


def wall_mount(kind):
    return kind in _cat_kinds and _mount.get(kind, ("ground",))[0] == "wall"


WALL_Z = 2.35       # fənərin alt nöqtəsi (model ~1.7 m: üst ~4 m)


def wall_lamp(wall_pt, out_ang, lit):
    """Divar fənəri: model X oxu divara perpendikulyar; wallSide = modelin divara bitişən ucu (-x / +x)."""
    _, side, length = _mount.get("lamp_old", ("wall", "-x", 0.8))
    ang = out_ang if side == "-x" else out_ang + math.pi
    c = wall_pt.copy(); c.x += math.cos(out_ang) * (length / 2 + 0.03); c.y += math.sin(out_ang) * (length / 2 + 0.03)
    return marker("lamp_old", c, ang, WALL_Z, extra="" if lit else "_off")


TREE_KIND = {"plane": "tree_broad", "pine": "tree_pine", "cypress": "tree_cypress"}


def tree(kind, loc, rng):
    """Ağac: kataloqda uyğun növ varsa marker (təsadüfi istiqamət), yoxdursa False."""
    ak = TREE_KIND.get(kind)
    if ak is None or ak not in _cat_kinds:
        return False
    marker(ak, loc, rng.uniform(0, math.tau))
    if "bush" in _cat_kinds and rng.random() < 0.55:          # ağac dibində kol (parklar, bağlar)
        for _ in range(rng.choice((1, 2))):
            a_ = rng.uniform(0, math.tau); r_ = rng.uniform(1.6, 3.0)
            c = loc.copy(); c.x += math.cos(a_) * r_; c.y += math.sin(a_) * r_
            marker("bush", c, rng.uniform(0, math.tau))
    return True
