"""
İçərişəhər binaları - 3 LOD səviyyəsi.
LOD0: girintili pəncərələr (yan üzlər + şüşə), daş altlıq/üstlük, plintus, karniz,
      taxta eyvanlar və şüşəbəndlər, parapet, bitum dam.
LOD1: düz divar + pəncərə quad-ları, sadə karniz, eyvan qutusu.
LOD2: sadə prizma + dam.
Material sırası: 0 Plaster, 1 Limestone, 2 Window, 3 Wood, 4 RoofTar
"""
import math, random
import bmesh
from mathutils import Vector
from mathutils.geometry import tessellate_polygon
from bq_lib import add_box, new_obj, finalize

MATS = ["M_Plaster", "M_Limestone", "M_Window", "M_Wood", "M_RoofTar", "M_WindowBroken", "M_PlasterRuined", "M_LimestoneRuined", "M_Rubble"]
W_GLASS, W_WOOD, W_ROOF, W_BROKEN, W_PLASTER_R, W_LIME_R, W_RUBBLE = 2, 3, 4, 5, 6, 7, 8
FLOOR_H = 3.3
WIN_W, WIN_H, SILL_Z = 1.0, 1.5, 0.95
DOOR_W, DOOR_H = 1.3, 2.4
REVEAL = 0.28
BAY = 3.0


def face(bm, pts, want_normal, mat):
    vs = [bm.verts.new(p) for p in pts]
    f = bm.faces.new(vs)
    f.normal_update()
    if f.normal.dot(want_normal) < 0:
        f.normal_flip()
    f.material_index = mat
    return f


class Wall:
    """Divarın lokal koordinatı: s (divar boyu), d (çölə doğru), z (yuxarı)."""
    def __init__(self, a, b):
        self.a = Vector((a.x, a.y, 0)); d = b - a
        self.L = d.length
        self.t = Vector((d.x / self.L, d.y / self.L, 0))
        self.n = Vector((self.t.y, -self.t.x, 0))
        self.ang = math.atan2(self.t.y, self.t.x)

    def p(self, s, d, z):
        return self.a + self.t * s + self.n * d + Vector((0, 0, z))

    def rect(self, bm, s0, s1, z0, z1, mat, d=0.0):
        if s1 - s0 < 1e-3 or z1 - z0 < 1e-3:
            return
        face(bm, [self.p(s0, d, z0), self.p(s1, d, z0), self.p(s1, d, z1), self.p(s0, d, z1)], self.n, mat)

    def box(self, bm, s, d, z, size, mat):
        """size = (divar boyu, qalınlıq, hündürlük); (s, d) mərkəz, z alt."""
        w = self.p(s, d, 0)
        add_box(bm, size, loc=(w.x, w.y, z), rot_z=self.ang, mat=mat)

    def opening(self, bm, s0, s1, z0, z1, wall_mat, trim_mat, lod, glass_mat=None):
        """Pəncərə/qapı boşluğu: yan üzlər + içəridə şüşə/qapı."""
        if lod == 0:
            D = -REVEAL
            face(bm, [self.p(s0, 0, z0), self.p(s0, D, z0), self.p(s0, D, z1), self.p(s0, 0, z1)], self.t, trim_mat)
            face(bm, [self.p(s1, 0, z0), self.p(s1, D, z0), self.p(s1, D, z1), self.p(s1, 0, z1)], -self.t, trim_mat)
            face(bm, [self.p(s0, 0, z1), self.p(s1, 0, z1), self.p(s1, D, z1), self.p(s0, D, z1)], Vector((0, 0, -1)), trim_mat)
            face(bm, [self.p(s0, 0, z0), self.p(s1, 0, z0), self.p(s1, D, z0), self.p(s0, D, z0)], Vector((0, 0, 1)), trim_mat)
            self.rect(bm, s0, s1, z0, z1, glass_mat if glass_mat is not None else (2 if z0 > 0.01 else 3), d=D)
        else:
            self.rect(bm, s0, s1, z0, z1, glass_mat if glass_mat is not None else (2 if z0 > 0.01 else 3), d=0.02)


def build_building_lods(pts, h, idx, rnd, is_hidden=None, damage=0):
    """damage: 0 = salamat, 1 = zədəli (qırıq/taxta vurulmuş pəncərələr, his), 2 = uçuq (üst mərtəbə dağılıb)."""
    area = 0.5 * sum(pts[i - 1].x * pts[i].y - pts[i].x * pts[i - 1].y for i in range(len(pts)))  # standart: CCW > 0
    if area < 0:
        pts = pts[::-1]                           # CCW: Wall.n çölə baxsın
    floors = max(1, int(round(h / FLOOR_H)))
    collapse = damage >= 2 and floors >= 2
    wall_floors = floors - 1 if collapse else floors
    h = wall_floors * FLOOR_H                    # salamat divarların hündürlüyü (dam bu səviyyədədir)
    lime = rnd.random() < 0.3
    if damage == 0 or (damage == 1 and rnd.random() < 0.5):
        wall_mat = 1 if lime else 0
    else:
        wall_mat = W_LIME_R if lime else W_PLASTER_R
    trim = W_LIME_R if damage >= 2 else 1
    style_balcony = rnd.random()
    p_broken = (0.0, 0.55, 0.85)[min(damage, 2)]
    p_board = (0.0, 0.18, 0.25)[min(damage, 2)]
    objs = []
    for lod in (0, 1, 2):
        R = random.Random(idx * 7919)             # hər LOD-da eyni təsadüfi seçimlər
        bm = bmesh.new()
        n = len(pts)
        door_done = False
        for i in range(n):
            a, b = pts[i], pts[(i + 1) % n]
            if (b - a).length < 0.3:
                continue
            w = Wall(a, b)
            mid = w.p(w.L / 2, 1.0, 0)
            hidden = is_hidden is not None and is_hidden(Vector((mid.x, mid.y)))
            if hidden:                                    # qonşu binaya söykənən divar: sadə üz, parapet
                w.rect(bm, 0, w.L, 0, h, wall_mat)
                if not collapse:
                    w.box(bm, w.L / 2, -0.15, h, (w.L, 0.3, 0.75 if lod < 2 else 0.5), wall_mat)
            elif lod == 2 or w.L < 2.6:
                w.rect(bm, 0, w.L, 0, h, wall_mat)
            else:
                bays = max(1, int(w.L // BAY))
                bw = w.L / bays
                door_bay = bays // 2 if (not door_done and w.L > 4.0) else -1
                if door_bay >= 0:
                    door_done = True
                for fl in range(wall_floors):
                    z0 = fl * FLOOR_H; z1 = z0 + FLOOR_H
                    for k in range(bays):
                        s0, s1 = k * bw, (k + 1) * bw
                        c = (s0 + s1) / 2
                        is_door = fl == 0 and k == door_bay
                        blank = (not is_door) and R.random() < 0.18
                        if blank:
                            w.rect(bm, s0, s1, z0, z1, wall_mat); continue
                        ow, oz0, oz1 = (DOOR_W, z0, z0 + DOOR_H) if is_door else (WIN_W, z0 + SILL_Z, z0 + SILL_Z + WIN_H)
                        o0, o1 = c - ow / 2, c + ow / 2
                        broken = R.random() < p_broken
                        boarded = R.random() < p_board
                        glass = (W_BROKEN if broken else W_WOOD) if is_door else (W_BROKEN if broken else W_GLASS)
                        w.rect(bm, s0, o0, z0, z1, wall_mat)          # sol dayaq
                        w.rect(bm, o1, s1, z0, z1, wall_mat)          # sağ dayaq
                        w.rect(bm, o0, o1, z0, oz0, wall_mat)         # altı
                        w.rect(bm, o0, o1, oz1, z1, wall_mat)         # üstü
                        w.opening(bm, o0, o1, oz0, oz1, wall_mat, trim, lod, glass)
                        if lod == 0:
                            w.box(bm, c, 0.05, oz1, (ow + 0.3, 0.12, 0.28), trim)        # daş üstlük
                            if not is_door:
                                w.box(bm, c, 0.06, oz0 - 0.08, (ow + 0.2, 0.14, 0.08), trim)  # daş altlıq
                            if boarded:                                                      # taxta ilə vurulub
                                for pk in range(3):
                                    zz = oz0 + (oz1 - oz0) * (0.18 + pk * 0.3) + R.uniform(-0.05, 0.05)
                                    w.box(bm, c + R.uniform(-0.05, 0.05), 0.05, zz, (ow + 0.35, 0.04, 0.16), W_WOOD)
                        # eyvan / şüşəbənd (2-ci mərtəbədən yuxarı)
                        if fl >= 1 and not is_door and R.random() < 0.16:
                            ruined_balc = damage >= 1 and R.random() < 0.5
                            if style_balcony < 0.5:
                                if lod == 0:
                                    w.box(bm, c, 0.55, z0 - 0.15, (ow + 1.4, 1.1, 0.15), 3)      # döşəmə
                                    for kk in range(9):                                             # məhəccər dirəkləri
                                        if ruined_balc and R.random() < 0.45:
                                            continue
                                        ss = c - (ow + 1.3) / 2 + kk * (ow + 1.3) / 8
                                        w.box(bm, ss, 1.05, z0, (0.05, 0.05, 0.95 * (R.uniform(0.3, 1) if ruined_balc else 1)), 3)
                                    if not ruined_balc:
                                        w.box(bm, c, 1.05, z0 + 0.95, (ow + 1.4, 0.08, 0.06), 3)
                                    for ss in (c - (ow + 1.0) / 2, c + (ow + 1.0) / 2):            # konsollar
                                        w.box(bm, ss, 0.35, z0 - 0.6, (0.12, 0.7, 0.45), 3)
                                else:
                                    w.box(bm, c, 0.55, z0 - 0.15, (ow + 1.4, 1.1, 1.1), 3)
                            else:                                                                   # şüşəbənd
                                bw2, dep = ow + 1.6, 0.9
                                gm = W_BROKEN if (damage >= 1 and R.random() < 0.7) else W_GLASS
                                if lod == 0:
                                    w.box(bm, c, dep / 2, z0 - 0.2, (bw2, dep, 1.0), 3)              # alt taxta panel
                                    p0 = w.p(c - bw2 / 2, dep, 0); p1 = w.p(c + bw2 / 2, dep, 0)
                                    front = Wall(Vector((p0.x, p0.y)), Vector((p1.x, p1.y)))
                                    for kk in range(4):                                             # şüşə çərçivələr
                                        fs0 = kk * bw2 / 4 + 0.05; fs1 = (kk + 1) * bw2 / 4 - 0.05
                                        front.rect(bm, fs0, fs1, z0 + 0.8, z0 + 2.3, gm)
                                        if kk < 3:
                                            front.box(bm, (kk + 1) * bw2 / 4, 0.02, z0 + 0.8, (0.1, 0.1, 1.5), 3)
                                    w.box(bm, c, dep / 2, z0 + 0.75, (bw2, dep, 0.08), 3)
                                    w.box(bm, c, dep / 2 + 0.05, z0 + 2.3, (bw2 + 0.2, dep + 0.2, 0.25), 3)   # dam
                                    for ss in (c - bw2 / 2 + 0.05, c + bw2 / 2 - 0.05):            # yan şüşələr
                                        w.box(bm, ss, dep / 2, z0 + 0.8, (0.06, dep, 1.5), gm)
                                else:
                                    w.box(bm, c, dep / 2, z0 - 0.2, (bw2, dep, 2.75), 3)
                if lod <= 1 and not collapse:
                    if lod == 0:
                        w.box(bm, w.L / 2, 0.03, 0, (w.L + 0.06, 0.08, 0.6), trim)                  # plintus
                        w.box(bm, w.L / 2, 0.08, h - 0.05, (w.L + 0.2, 0.2, 0.15), trim)            # karniz alt
                        w.box(bm, w.L / 2, 0.15, h + 0.1, (w.L + 0.35, 0.32, 0.18), trim)           # karniz üst
                    else:
                        w.box(bm, w.L / 2, 0.1, h - 0.05, (w.L + 0.2, 0.25, 0.3), trim)
                elif lod == 0:
                    w.box(bm, w.L / 2, 0.03, 0, (w.L + 0.06, 0.08, 0.6), trim)
            if lod == 2:
                continue
            if collapse:
                # uçmuş üst mərtəbə: dişli divar qalıqları (qalın qutular - içəridən də görünür)
                s = 0.0
                while s < w.L - 0.2:
                    seg = min(w.L - s, R.uniform(0.9, 2.2) * (1.6 if lod == 1 else 1.0))
                    if R.random() > 0.3:
                        rh = FLOOR_H * R.uniform(0.15, 1.0)
                        w.box(bm, s + seg * 0.5, -0.15, h, (seg, 0.3, rh), wall_mat)
                        if lod == 0 and R.random() < 0.5:                                   # pilləli qırıq kənar
                            w.box(bm, s + seg * R.uniform(0.25, 0.75), -0.15, h + rh, (seg * 0.4, 0.3, R.uniform(0.2, 0.7)), wall_mat)
                    s += seg
            elif not hidden:
                w.box(bm, w.L / 2, -0.15, h, (w.L, 0.3, 0.75 if lod < 2 else 0.5), wall_mat if lod else trim)   # parapet
        # dam (uçmuşda: dağıntı ilə örtülü döşəmə)
        # dam/döşəmə: tessellate_polygon öz-özünü kəsən OSM poliqonlarında da ardıcıl üçbucaqlar verir; hər üçbucaq yuxarı baxır
        top = [bm.verts.new((p.x, p.y, h + 0.02)) for p in pts]
        for tri in tessellate_polygon([[Vector((p.x, p.y, 0.0)) for p in pts]]):
            vs = [top[k] for k in tri]
            if len(set(vs)) < 3:
                continue
            try:
                f = bm.faces.new(vs)
            except ValueError:
                continue
            f.normal_update()
            if f.normal.z < 0:
                f.normal_flip()
            f.material_index = W_RUBBLE if collapse else W_ROOF
        cen = sum(pts, Vector((0.0, 0.0))) / len(pts)
        if lod == 0 and collapse:
            for k in range(R.randint(4, 9)):                                               # dağıntı təpələri
                off = Vector((R.uniform(-1, 1), R.uniform(-1, 1))) * 2.0
                q = cen + off
                add_box(bm, (R.uniform(0.6, 1.8), R.uniform(0.6, 1.8), R.uniform(0.2, 0.9)), loc=(q.x, q.y, h), rot_z=R.uniform(0, 3.14), mat=W_RUBBLE)
            for k in range(R.randint(1, 3)):                                               # sınıq tirlər
                q = cen + Vector((R.uniform(-1.5, 1.5), R.uniform(-1.5, 1.5)))
                add_box(bm, (R.uniform(2.0, 3.5), 0.18, 0.18), loc=(q.x, q.y, h + R.uniform(0.2, 0.8)), rot_z=R.uniform(0, 3.14), mat=W_WOOD)
        elif lod == 0 and R.random() < 0.5:                                                 # dam üstü: su çəni / kondisioner
            add_box(bm, (1.2, 1.2, 1.0), loc=(cen.x, cen.y, h), mat=1)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.001)
        ob = new_obj(f"Bld_{idx}_LOD{lod}", bm, MATS)
        finalize(ob)
        objs.append(ob)
    return objs
