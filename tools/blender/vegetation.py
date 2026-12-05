"""
Bakı parkları üçün prosedural ağaclar: gövdə + budaqlar (M_Bark) və çarpaz yarpaq kartları (M_Leaves, alfa-kəsik).
Gövdə kolliziyalı statik həndəsəyə, tac isə kolliziyasız dekora gedir (oyunçu yarpaqlara ilişməsin).
Növlər: "plane" (çinar/tut - enli tac), "pine" (Eldar şamı - çətirvari tac), "cypress" (sərv - dar uca).
"""
import math
import bmesh
from mathutils import Vector, Matrix

TRUNK_MATS = ["M_Bark"]
CANOPY_MATS = ["M_Leaves"]


def _branch(bm, p0, p1, r0, r1, seg):
    d = p1 - p0
    L = d.length
    if L < 1e-3:
        return
    res = bmesh.ops.create_cone(bm, cap_ends=False, cap_tris=False, segments=seg, radius1=r0, radius2=r1, depth=L)
    rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation((p0 + p1) / 2) @ rot, verts=res["verts"])
    for f in {f for v in res["verts"] for f in v.link_faces}:
        f.material_index = 0


def _card(bm, c, size, yaw, flat=False):
    """İki çarpaz şaquli kart (X); flat=True: üfüqi kart (tacın üstü)."""
    if flat:
        h = size / 2
        q = [c + Vector((x, y, 0.0)) for x, y in ((-h, -h), (h, -h), (h, h), (-h, h))]
        R = Matrix.Rotation(yaw, 3, 'Z')
        q = [c + R @ (p - c) for p in q]
        f = bm.faces.new([bm.verts.new(p) for p in q]); f.material_index = 0
        return
    for k in range(2):
        a = yaw + k * math.pi / 2
        dx, dy = math.cos(a) * size / 2, math.sin(a) * size / 2
        q = [c + Vector((-dx, -dy, -size / 2)), c + Vector((dx, dy, -size / 2)),
             c + Vector((dx, dy, size / 2)), c + Vector((-dx, -dy, size / 2))]
        f = bm.faces.new([bm.verts.new(p) for p in q]); f.material_index = 0


def add_tree(trunk_bm, canopy_bm, loc, kind, R, scale=1.0):
    """loc: Vector(x, y) yer səviyyəsində. R: random.Random. Həndəsəni verilən bmesh-lərə əlavə edir."""
    base = Vector((loc.x, loc.y, 0.0))
    s = scale * R.uniform(0.85, 1.15)
    if kind == "pine":
        H = 8.5 * s
        lean = Vector((R.uniform(-0.6, 0.6), R.uniform(-0.6, 0.6), 0.0))
        top = base + Vector((0, 0, H)) + lean
        _branch(trunk_bm, base, top, 0.22 * s, 0.1 * s, 7)
        for k in range(4):                                       # yuxarıda yana açılan budaqlar
            a = R.uniform(0, math.tau)
            p0 = base + (top - base) * R.uniform(0.7, 0.92)
            p1 = p0 + Vector((math.cos(a) * 1.8 * s, math.sin(a) * 1.8 * s, R.uniform(0.3, 0.9) * s))
            _branch(trunk_bm, p0, p1, 0.07 * s, 0.03 * s, 5)
        for k in range(9):                                       # çətir: yastı, geniş
            a = R.uniform(0, math.tau); r = R.uniform(0.0, 2.4) * s
            c = top + Vector((math.cos(a) * r, math.sin(a) * r, R.uniform(-0.6, 0.5) * s))
            _card(canopy_bm, c, R.uniform(2.0, 2.8) * s, R.uniform(0, math.pi))
        for k in range(3):
            c = top + Vector((R.uniform(-1, 1) * s, R.uniform(-1, 1) * s, 0.6 * s))
            _card(canopy_bm, c, R.uniform(2.6, 3.4) * s, R.uniform(0, math.pi), flat=True)
    elif kind == "cypress":
        H = 7.5 * s
        _branch(trunk_bm, base, base + Vector((0, 0, 1.4 * s)), 0.16 * s, 0.13 * s, 6)
        n = 9
        for k in range(n):                                       # dar, uca sütun
            t = k / (n - 1)
            z = (1.2 + t * (H - 1.8)) * 1.0
            rr = 0.75 * s * (1.0 - 0.75 * t)
            for j in range(2):
                a = R.uniform(0, math.tau)
                c = base + Vector((math.cos(a) * rr * 0.4, math.sin(a) * rr * 0.4, z))
                _card(canopy_bm, c, max(0.7, rr * 2.2), R.uniform(0, math.pi))
    else:                                                        # plane: enli yarpaqlı ağac
        H = 3.4 * s
        top = base + Vector((R.uniform(-0.2, 0.2), R.uniform(-0.2, 0.2), H))
        _branch(trunk_bm, base, top, 0.26 * s, 0.17 * s, 8)
        ctr = top + Vector((0, 0, 2.2 * s))
        for k in range(R.randint(3, 5)):                         # əsas budaqlar
            a = k / 4.0 * math.tau + R.uniform(-0.4, 0.4)
            p1 = top + Vector((math.cos(a) * 2.1 * s, math.sin(a) * 2.1 * s, R.uniform(1.6, 2.8) * s))
            _branch(trunk_bm, top, p1, 0.12 * s, 0.05 * s, 6)
        for k in range(14):                                      # ellipsoid tac
            u = R.uniform(-1, 1); a = R.uniform(0, math.tau); rr = math.sqrt(max(0.0, 1 - u * u))
            c = ctr + Vector((math.cos(a) * rr * 2.4 * s, math.sin(a) * rr * 2.4 * s, u * 1.7 * s))
            _card(canopy_bm, c, R.uniform(2.2, 3.0) * s, R.uniform(0, math.pi))
        _card(canopy_bm, ctr + Vector((0, 0, 1.6 * s)), 3.4 * s, R.uniform(0, math.pi), flat=True)
    return H
