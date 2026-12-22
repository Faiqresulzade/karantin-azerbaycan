"""
İçərişəhər modul kit-i (Blender bpy) - Abşeron daş evləri və landmarklar.

Ev fasadı (LOD0):
  - daş hörgü divar (ashlar / kobud daş / köhnə suvaq), künc daşları (quoin), plintus, mərtəbə kəmərləri
  - sivri/dairəvi tağlı qapılar, oyma daş portal (çərçivə + niş + "stalaktit" sırası), daş pilləkən
  - dərin pəncərələr: daş üstlük/altlıq, dəmir barmaqlıq, taxta qapaqlar, bəzilərində dairəvi tağ
  - taxta eyvan (məhəccər dirəkləri), şüşəbənd (taxta şəbəkə + şüşə, dirəklər), tir ucları, su novları
  - pilləli karniz, alçaq parapet, bitum dam; zədə: qırıq/taxta vurulmuş pəncərə, uçmuş üst mərtəbə
LOD1: eyni kütlə, düz pəncərələr; LOD2: prizma.
Landmarklar: Qız Qalası (detallı), Qoşa Qala qapıları, minarə, günbəzli məscid, küçə üstü tağ.
"""
import math, random
import bmesh
from mathutils import Vector, Matrix
from mathutils.geometry import tessellate_polygon
from bq_lib import add_box, add_cyl, new_obj, finalize

# material indeksləri (KIT_MATS sırası ilə)
KIT_MATS = ["M_Ashlar", "M_RubbleStone", "M_PlasterOld", "M_TrimStone", "M_GlassOld", "M_GlassBroken",
            "M_WoodPainted", "M_WoodOld", "M_Iron", "M_RoofTar", "M_Rubble"]
ASHLAR, RUBBLE_ST, PLASTER, TRIM, GLASS, GLASS_BR, WOOD_P, WOOD_O, IRON, ROOF, RUBBLE = range(11)


def _place(bm, verts, M, mat):
    """Hissəni yerinə qoyur. Wall.M() güzgü matrisidir (X divar boyu, Y çölə, Z yuxarı - sol əlli), belə matris üzləri
    içəri çevirir: oyunda yaxın üz görünmürdü, işıq bake-də isə divar qapalı qutunun içi kimi tam qara çıxırdı."""
    bmesh.ops.transform(bm, matrix=M, verts=verts)
    faces = list({f for v in verts for f in v.link_faces})
    if M.determinant() < 0:
        bmesh.ops.reverse_faces(bm, faces=faces)
    for f in faces:
        f.material_index = mat


def add_box_m(bm, size, M, mat):
    """İstənilən fırlanma ilə qutu: M = dünya matrisi (mərkəz)."""
    r = bmesh.ops.create_cube(bm, size=1.0)
    _place(bm, r["verts"], M @ Matrix.Diagonal((size[0], size[1], size[2], 1)), mat)


def add_cyl_m(bm, r, h, M, seg, mat, r2=None):
    res = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=h)
    _place(bm, res["verts"], M, mat)


def face(bm, pts, want, mat):
    vs = [bm.verts.new(p) for p in pts]
    f = bm.faces.new(vs)
    f.normal_update()
    if f.normal.dot(want) < 0:
        f.normal_flip()
    f.material_index = mat
    return f


def arch_curve(o0, o1, zs, kind, seg):
    """Tağ əyrisi (s, z) nöqtələri o0 -> o1. kind: 'pointed' (sivri), 'round', 'segment' (alçaq qövs), 'flat'."""
    w = o1 - o0
    if kind == "flat":
        return [(o0, zs), (o1, zs)]
    if kind == "segment":                         # alçaq seqment tağ (neft bumu dövrü pəncərələri)
        r = 0.2 * w
        R = (w * w / 4 + r * r) / (2 * r); cz = zs + r - R; cs = (o0 + o1) / 2
        a0 = math.asin(min(1.0, (w / 2) / R))
        return [(cs + R * math.sin(-a0 + 2 * a0 * i / seg), cz + R * math.cos(-a0 + 2 * a0 * i / seg)) for i in range(seg + 1)]
    c = 0.5 if kind == "round" else 0.66
    R = c * w
    cos_apex = max(-1.0, min(1.0, (w / 2 - R) / R))
    phi_apex = math.acos(cos_apex)
    left = []
    for i in range(seg + 1):
        phi = math.pi - (math.pi - phi_apex) * i / seg
        left.append((o0 + R + R * math.cos(phi), zs + R * math.sin(phi)))
    right = [(o0 + o1 - s, z) for (s, z) in reversed(left[:-1])]
    return left + right


def arch_rise(w, kind):
    if kind == "flat": return 0.0
    if kind == "segment": return 0.2 * w
    c = 0.5 if kind == "round" else 0.66
    R = c * w
    return R * math.sin(math.acos(max(-1.0, min(1.0, (w / 2 - R) / R))))


class Wall:
    """Divarın lokal koordinatı: s (divar boyu), d (çölə), z (yuxarı)."""
    def __init__(self, a, b):
        self.a = Vector((a.x, a.y, 0)); d = b - a
        self.L = d.length
        self.t = Vector((d.x / self.L, d.y / self.L, 0))
        self.n = Vector((self.t.y, -self.t.x, 0))
        self.ang = math.atan2(self.t.y, self.t.x)

    def p(self, s, d, z):
        return self.a + self.t * s + self.n * d + Vector((0, 0, z))

    def M(self, s, d, z, rx=0.0):
        """Bu nöqtədə divara bağlı lokal matris: X = divar boyu, Y = çölə, Z = yuxarı."""
        basis = Matrix((self.t, self.n, Vector((0, 0, 1)))).transposed().to_4x4()
        return Matrix.Translation(self.p(s, d, z)) @ basis @ Matrix.Rotation(rx, 4, 'X')

    def rect(self, bm, s0, s1, z0, z1, mat, d=0.0):
        if s1 - s0 < 1e-3 or z1 - z0 < 1e-3: return
        face(bm, [self.p(s0, d, z0), self.p(s1, d, z0), self.p(s1, d, z1), self.p(s0, d, z1)], self.n, mat)

    def poly(self, bm, sz, mat, d=0.0, want=None):
        """Ön üzlü çoxbucaq (s, z siyahısı) - qabarıq olmasa da tessellate ilə üçbucaqlara bölünür."""
        if len(sz) < 3: return
        vs = [bm.verts.new(self.p(s, d, z)) for s, z in sz]
        for tri in tessellate_polygon([[Vector((s, z, 0)) for s, z in sz]]):
            try:
                f = bm.faces.new([vs[i] for i in tri])
            except ValueError:
                continue
            f.normal_update()
            if f.normal.dot(want if want is not None else self.n) < 0: f.normal_flip()
            f.material_index = mat

    def box(self, bm, s, d, z, size, mat):
        """size = (boy, qalınlıq, hündürlük); (s, d) mərkəz, z alt."""
        add_box_m(bm, size, self.M(s, d, z + size[2] / 2), mat)

    def cyl(self, bm, s, d, z, r, h, seg, mat, axis='Z'):
        """axis 'Z': z = alt; axis 'Y': divardan çölə uzanan (mərkəz d-də)."""
        if axis == 'Y':
            M = self.M(s, d, z) @ Matrix.Rotation(math.pi / 2, 4, 'X')
        else:
            M = self.M(s, d, z + h / 2)
        add_cyl_m(bm, r, h, M, seg, mat)

    # ---------------------------------------------------------------- açılış (qapı/pəncərə) tağla
    def opening(self, bm, o0, o1, z0, zs, kind, z_top, wall_mat, infill_mat, frame_mat, depth, lod, seg=8):
        """o0..o1 eni, z0 alt, zs tağın başlanğıcı. Açılışın ətrafındakı divarı (z0..z_top) özü qurur
        (sol/sağ dayaqları çağıran qurur). Tağlı yuxarı hissə tək çoxbucaqdır."""
        curve = arch_curve(o0, o1, zs, kind, seg if lod == 0 else max(2, seg // 2))
        top = max(z for _, z in curve)
        # açılışın altı (pəncərə)
        if z0 > 0.01: pass
        # yuxarıdakı divar: tağ əyrisi + z_top
        if z_top > top + 0.02:
            self.poly(bm, curve + [(o1, z_top), (o0, z_top)], wall_mat)
        # dərinlik (yan üzlər, tağın içi)
        D = -depth if lod == 0 else -0.03
        prof = [(o0, z0)] + curve + [(o1, z0)]
        for (s1_, z1_), (s2_, z2_) in zip(prof[:-1], prof[1:]):
            a0, b0 = self.p(s1_, 0, z1_), self.p(s2_, 0, z2_)
            a1, b1 = self.p(s1_, D, z1_), self.p(s2_, D, z2_)
            mid = (a0 + b0) / 2
            inward = Vector((self.p((o0 + o1) / 2, 0, (z0 + top) / 2) - mid))
            face(bm, [a0, b0, b1, a1], inward, frame_mat if lod == 0 else wall_mat)
        if z0 > 0.01:   # pəncərə altlığının üstü
            face(bm, [self.p(o0, 0, z0), self.p(o1, 0, z0), self.p(o1, D, z0), self.p(o0, D, z0)], Vector((0, 0, 1)), frame_mat)
        # içlik (şüşə / qapı) dərinlikdə
        self.poly(bm, [(o0, z0)] + curve + [(o1, z0)], infill_mat, d=D)
        # ön çərçivə (tağ boyunca daş bordür)
        if lod == 0 and frame_mat is not None:
            fw = 0.14
            outer = arch_curve(o0 - fw, o1 + fw, zs, kind, seg) if kind != "flat" else [(o0 - fw, zs + fw), (o1 + fw, zs + fw)]
            ring = [(o0 - fw, z0)] + outer + [(o1 + fw, z0), (o1, z0)] + list(reversed(curve)) + [(o0, z0)]
            self.poly(bm, ring, frame_mat, d=0.035)
            for s_ in (o0 - fw, o1):
                face(bm, [self.p(s_, 0, z0), self.p(s_ + fw, 0, z0), self.p(s_ + fw, 0.035, z0), self.p(s_, 0.035, z0)], Vector((0, 0, -1)), frame_mat)
        return top


# ================================================================== EV
def build_house(pts, h_req, idx, rnd, is_hidden=None, damage=0, street_side=None):
    area = 0.5 * sum(pts[i - 1].x * pts[i].y - pts[i].x * pts[i - 1].y for i in range(len(pts)))
    if area < 0: pts = pts[::-1]
    R0 = random.Random(idx * 131 + 7)
    FH = R0.uniform(3.0, 3.5)
    floors = max(1, min(3, int(round(h_req / FH))))
    collapse = damage >= 2 and floors >= 2
    wf = floors - 1 if collapse else floors
    h = wf * FH
    rr = R0.random()
    wall_mat = ASHLAR if rr < 0.62 else (RUBBLE_ST if rr < 0.85 else PLASTER)
    quoins = R0.random() < 0.55
    belts = R0.random() < 0.5
    beams = R0.random() < 0.35
    p_broken = (0.1, 0.55, 0.85)[min(damage, 2)]
    p_board = (0.0, 0.2, 0.3)[min(damage, 2)]
    objs = []
    for lod in (0, 1, 2):
        R = random.Random(idx * 7919)          # yerləşmə qərarları (bütün LOD-larda eyni ardıcıllıq)
        Rd = random.Random(idx * 104729)       # yalnız LOD0 detalları
        bm = bmesh.new()
        n = len(pts)
        door_done = False
        for i in range(n):
            a, b = pts[i], pts[(i + 1) % n]
            if (b - a).length < 0.3: continue
            w = Wall(a, b)
            mid = w.p(w.L / 2, 1.0, 0)
            hidden = is_hidden is not None and is_hidden(Vector((mid.x, mid.y)))
            if hidden or lod == 2 or w.L < 2.2:
                w.rect(bm, 0, w.L, 0, h, wall_mat)
                if not hidden and lod < 2 and not collapse:
                    w.box(bm, w.L / 2, 0.06, h - 0.05, (w.L + 0.1, 0.16, 0.2), TRIM)
                if lod == 2 or hidden:
                    continue
            else:
                # --- bay-lər (qeyri-bərabər)
                cuts = [0.0]
                while cuts[-1] < w.L - 2.0:
                    cuts.append(min(w.L, cuts[-1] + R.uniform(2.3, 3.6)))
                if w.L - cuts[-1] < 1.2: cuts[-1] = w.L
                else: cuts.append(w.L)
                bays = list(zip(cuts[:-1], cuts[1:]))
                door_bay = R.randrange(len(bays)) if (not door_done and w.L > 3.0) else -1
                if door_bay >= 0: door_done = True
                balcony_bays = set()
                if wf >= 2 and R.random() < 0.45:
                    k = R.randrange(len(bays)); balcony_bays.add(k)
                    if k + 1 < len(bays) and R.random() < 0.4: balcony_bays.add(k + 1)
                balc_style = R.random()
                for fl in range(wf):
                    z0 = fl * FH; z1 = z0 + FH
                    for k, (s0, s1) in enumerate(bays):
                        c = (s0 + s1) / 2; bw = s1 - s0
                        is_door = fl == 0 and k == door_bay
                        if is_door:
                            ow = min(bw - 0.5, R.uniform(1.15, 1.55))
                            kind = R.choice(["pointed", "pointed", "pointed", "round", "flat"])
                            oz0 = 0.0
                            zs = R.uniform(1.95, 2.3)
                            inf = GLASS_BR if (damage >= 1 and R.random() < 0.35) else WOOD_P
                        else:
                            if R.random() < (0.35 if fl == 0 else 0.15):
                                w.rect(bm, s0, s1, z0, z1, wall_mat); continue
                            ow = min(bw - 0.6, R.uniform(0.75, 1.15) if fl == 0 else R.uniform(0.9, 1.25))
                            kind = "round" if (fl >= 1 and R.random() < 0.3) else "flat"
                            oz0 = z0 + (R.uniform(1.2, 1.5) if fl == 0 else R.uniform(0.8, 1.0))
                            zs = oz0 + (R.uniform(0.8, 1.1) if fl == 0 else R.uniform(1.3, 1.6))
                            inf = GLASS_BR if R.random() < p_broken else GLASS
                        if fl > 0 and not is_door: zs = min(zs, z1 - 0.35 - arch_rise(ow, kind))
                        if is_door: zs = min(zs, z1 - 0.3 - arch_rise(ow, kind))
                        o0, o1 = c - ow / 2, c + ow / 2
                        w.rect(bm, s0, o0, z0, z1, wall_mat)
                        w.rect(bm, o1, s1, z0, z1, wall_mat)
                        if oz0 > z0: w.rect(bm, o0, o1, z0, oz0, wall_mat)
                        top = w.opening(bm, o0, o1, oz0, zs, kind, z1, wall_mat, inf, TRIM, 0.32 if not is_door else 0.4, lod)
                        if lod != 0: continue
                        # --- detallar
                        if kind == "flat" and not is_door:
                            w.box(bm, c, 0.06, zs, (ow + 0.36, 0.14, 0.24), TRIM)               # üstlük
                        if not is_door:
                            w.box(bm, c, 0.07, oz0 - 0.09, (ow + 0.26, 0.16, 0.09), TRIM)        # altlıq
                        if is_door:
                            for st in range(Rd.randint(1, 2)):                                        # daş pilləkən
                                w.box(bm, c, 0.25 + st * 0.3, 0, (ow + 0.8 - st * 0.2, 0.3 + (1 - st) * 0.3, 0.16 * (2 - st)), TRIM)
                            if Rd.random() < 0.35:                                                   # oyma portal
                                pw = ow + 0.9; ph = top + 0.55
                                w.box(bm, c - pw / 2 + 0.12, 0.08, 0, (0.24, 0.18, ph), TRIM)
                                w.box(bm, c + pw / 2 - 0.12, 0.08, 0, (0.24, 0.18, ph), TRIM)
                                w.box(bm, c, 0.08, ph - 0.25, (pw, 0.2, 0.28), TRIM)
                                for m in range(7):                                                  # stalaktit sırası
                                    ss = c - pw / 2 + 0.3 + m * (pw - 0.6) / 6
                                    w.box(bm, ss, 0.12, ph - 0.42, (0.11, 0.12, 0.16), TRIM)
                            if inf == WOOD_P:                                                        # qapı tayları
                                w.box(bm, c, -0.38, 0.0, (0.05, 0.02, zs), IRON)
                        else:
                            if fl == 0 and Rd.random() < 0.65:                                        # dəmir barmaqlıq
                                nb = max(3, int(ow / 0.14))
                                for bb in range(nb):
                                    ss = o0 + (bb + 0.5) * ow / nb
                                    w.cyl(bm, ss, -0.05, oz0, 0.012, top - oz0, 5, IRON)
                                for zz in (oz0 + 0.3, top - 0.3):
                                    w.box(bm, c, -0.05, zz, (ow, 0.025, 0.025), IRON)
                            elif Rd.random() < 0.4:                                                   # taxta qapaqlar
                                sh = top - oz0
                                open_ = Rd.random() < 0.6
                                for side in (-1, 1):
                                    if open_:
                                        w.box(bm, c + side * (ow / 2 + ow / 4 + 0.06), 0.05, oz0, (ow / 2, 0.04, sh), WOOD_P)
                                    else:
                                        w.box(bm, c + side * ow / 4, 0.02, oz0, (ow / 2 - 0.02, 0.04, sh), WOOD_P)
                            if Rd.random() < p_board and inf == GLASS_BR:                              # taxta ilə vurulub
                                for pk in range(3):
                                    zz = oz0 + (top - oz0) * (0.15 + pk * 0.3)
                                    w.box(bm, c, 0.06, zz, (ow + 0.35, 0.04, 0.15), WOOD_O)
                        # --- eyvan / şüşəbənd
                        if fl >= 1 and k in balcony_bays and not is_door:
                            ruined = damage >= 1 and Rd.random() < 0.5
                            if balc_style < 0.55:
                                sb_w, dep = bw - 0.15, 1.0
                                w.box(bm, c, dep / 2, z0 - 0.25, (sb_w, dep, 0.9), WOOD_P)                     # alt panel
                                p0 = w.p(c - sb_w / 2, dep, 0); p1 = w.p(c + sb_w / 2, dep, 0)
                                fr = Wall(Vector((p0.x, p0.y)), Vector((p1.x, p1.y)))
                                cols = max(3, int(sb_w / 0.55))
                                gl = GLASS_BR if (damage >= 1 and Rd.random() < 0.7) else GLASS
                                fr.rect(bm, 0, sb_w, z0 + 0.65, z0 + 2.35, gl, d=-0.03)
                                for cc in range(cols + 1):                                                    # şaquli şəbəkə
                                    fr.box(bm, cc * sb_w / cols, 0.0, z0 + 0.65, (0.06, 0.06, 1.7), WOOD_P)
                                for zz in (z0 + 0.65, z0 + 1.3, z0 + 1.85, z0 + 2.33):                        # üfüqi şəbəkə
                                    fr.box(bm, sb_w / 2, 0.0, zz, (sb_w, 0.06, 0.05), WOOD_P)
                                for side in (-1, 1):
                                    w.box(bm, c + side * (sb_w / 2 - 0.03), dep / 2, z0 + 0.65, (0.06, dep, 1.7), WOOD_P)
                                w.box(bm, c, dep / 2 + 0.05, z0 + 2.38, (sb_w + 0.25, dep + 0.2, 0.18), WOOD_O)     # dam
                                for side in (-1, 1):                                                          # dayaq tirləri (çəp)
                                    add_box_m(bm, (0.1, 0.1, 1.2), w.M(c + side * (sb_w / 2 - 0.25), dep * 0.45, z0 - 0.75, rx=math.radians(-40)), WOOD_O)
                            else:
                                bw2, dep = min(bw + 0.4, ow + 1.6), 1.0
                                w.box(bm, c, dep / 2, z0 - 0.14, (bw2, dep, 0.14), WOOD_O)
                                nposts = max(4, int(bw2 / 0.18))
                                for kk in range(nposts + 1):
                                    if ruined and Rd.random() < 0.4: continue
                                    ss = c - bw2 / 2 + kk * bw2 / nposts
                                    w.cyl(bm, ss, dep - 0.05, z0, 0.018, 0.95, 5, IRON)
                                if not ruined: w.box(bm, c, dep - 0.05, z0 + 0.95, (bw2, 0.05, 0.05), IRON)
                                for side in (-1, 1):
                                    add_box_m(bm, (0.08, 0.08, 0.9), w.M(c + side * (bw2 / 2 - 0.2), dep * 0.4, z0 - 0.55, rx=math.radians(-40)), IRON)
                # --- ümumi detallar
                if lod == 0:
                    w.box(bm, w.L / 2, 0.04, 0, (w.L + 0.08, 0.1, 0.5), TRIM)                               # plintus
                    if belts:
                        for fl in range(1, wf):
                            w.box(bm, w.L / 2, 0.05, fl * FH - 0.06, (w.L + 0.1, 0.12, 0.14), TRIM)          # mərtəbə kəməri
                    if beams and not collapse:
                        nb = int(w.L / 0.65)
                        for bb in range(nb):
                            w.cyl(bm, (bb + 0.5) * w.L / nb, 0.12, h - 0.55, 0.07, 0.28, 6, WOOD_O, axis='Y')   # tir ucları
                    if not collapse:
                        for sp in range(Rd.randint(0, 2)):
                            w.box(bm, Rd.uniform(0.5, w.L - 0.5), 0.35, h - 0.25, (0.16, 0.7, 0.12), WOOD_O)       # su novu
                if not collapse:
                    if lod == 0:
                        w.box(bm, w.L / 2, 0.06, h - 0.1, (w.L + 0.12, 0.16, 0.14), TRIM)                     # karniz pillələri
                        w.box(bm, w.L / 2, 0.12, h + 0.04, (w.L + 0.26, 0.26, 0.12), TRIM)
                        w.box(bm, w.L / 2, 0.18, h + 0.16, (w.L + 0.38, 0.38, 0.1), TRIM)
                    else:
                        w.box(bm, w.L / 2, 0.12, h - 0.1, (w.L + 0.26, 0.28, 0.36), TRIM)
            if lod == 2: continue
            # --- künc daşları
            if lod == 0 and quoins and not hidden:
                zq = 0.5; alt = 0
                while zq < h - 0.3:
                    lw = 0.42 if alt % 2 == 0 else 0.28
                    w.box(bm, lw / 2, 0.025, zq, (lw, 0.05, 0.36), TRIM)
                    zq += 0.4; alt += 1
            # --- parapet və ya uçmuş üst mərtəbə
            if collapse:
                Rs = random.Random(idx * 97 + i)
                s = 0.0
                while s < w.L - 0.2:
                    seg = min(w.L - s, Rs.uniform(0.8, 2.0))
                    hit = Rs.random() > 0.3; rh = FH * Rs.uniform(0.15, 1.0)
                    step = Rs.random() < 0.55; sp_ = Rs.uniform(0.3, 0.7); sh_ = Rs.uniform(0.2, 0.7)
                    if hit:
                        w.box(bm, s + seg / 2, -0.2, h, (seg, 0.4, rh), wall_mat)
                        if lod == 0 and step:
                            w.box(bm, s + seg * sp_, -0.2, h + rh, (seg * 0.45, 0.4, sh_), wall_mat)
                    s += seg
            elif not hidden:
                w.box(bm, w.L / 2, -0.15, h + 0.2, (w.L, 0.3, 0.38), wall_mat)                                  # alçaq parapet
                if lod == 0: w.box(bm, w.L / 2, -0.15, h + 0.58, (w.L + 0.04, 0.36, 0.07), TRIM)               # üst daş
        # --- dam
        top = [bm.verts.new((p.x, p.y, h + 0.02)) for p in pts]
        for tri in tessellate_polygon([[Vector((p.x, p.y, 0.0)) for p in pts]]):
            vs = [top[k] for k in tri]
            if len(set(vs)) < 3: continue
            try: f = bm.faces.new(vs)
            except ValueError: continue
            f.normal_update()
            if f.normal.z < 0: f.normal_flip()
            f.material_index = RUBBLE if collapse else ROOF
        cen = sum(pts, Vector((0.0, 0.0))) / len(pts)
        if lod == 0:
            if collapse:
                for k in range(Rd.randint(5, 10)):
                    q = cen + Vector((Rd.uniform(-2, 2), Rd.uniform(-2, 2)))
                    add_box(bm, (Rd.uniform(0.6, 1.8), Rd.uniform(0.6, 1.8), Rd.uniform(0.2, 0.9)), loc=(q.x, q.y, h), rot_z=Rd.uniform(0, 3.14), mat=RUBBLE)
                for k in range(Rd.randint(2, 4)):
                    q = cen + Vector((Rd.uniform(-1.5, 1.5), Rd.uniform(-1.5, 1.5)))
                    add_box_m(bm, (Rd.uniform(2.0, 3.5), 0.16, 0.16), Matrix.Translation((q.x, q.y, h + 0.5)) @ Matrix.Rotation(Rd.uniform(0, 3.14), 4, 'Z') @ Matrix.Rotation(Rd.uniform(-0.5, 0.5), 4, 'Y'), WOOD_O)
            elif Rd.random() < 0.35:
                add_box(bm, (1.1, 1.1, 0.9), loc=(cen.x, cen.y, h), mat=ASHLAR)                                 # dam üstü otaqcıq
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
        ob = new_obj(f"Bld_{idx}_LOD{lod}", bm, KIT_MATS)
        finalize(ob)
        objs.append(ob)
    return objs, h


# ================================================================== Qız Qalası (detallı)
def build_maiden_tower(name="SM_MaidenTower"):
    """Hündürlük 29.5 m, diametr 16.5 m; şərqdə çıxıntı (buttress); daş qurşaq cərgələri,
    dar pəncərə yarıqları, cənub qapısı, üstdə parapet."""
    bm = bmesh.new()
    H, Rr = 29.5, 8.25
    SEG = 48
    # gövdə: hər 1.5 m bir az içəri çəkilən halqalar (daş cərgələri silueti)
    z = 0.0; k = 0
    while z < H - 1.4:
        hh = 1.5
        r1 = Rr - 0.004 * z + (0.04 if k % 2 == 0 else 0.0)
        add_cyl(bm, r1, r1 - 0.006, hh, loc=(0, 0, z), seg=SEG, mat=0)
        # daş cərgələri arasında çıxıntılı hörgü xətti (uzaqdan da görünən üfüqi qurşaqlar)
        add_cyl(bm, r1 + 0.09, r1 + 0.09, 0.14, loc=(0, 0, z + hh - 0.07), seg=SEG, mat=1)
        z += hh; k += 1
    # şərq çıxıntısı (yuvarlaq uclu)
    add_box(bm, (6.5, 8.6, H - 0.8), loc=(9.0, 0, 0), mat=0)
    add_cyl(bm, 4.3, 4.25, H - 0.8, loc=(12.2, 0, 0), seg=24, mat=0)
    # çıxıntıda çıxıntılı daş "qabırğalar" (Qız Qalasının tanınan relyefi)
    for zz in [i * 0.9 + 3.0 for i in range(26)]:
        for yy in (-4.0, -2.0, 0.0, 2.0, 4.0):
            add_box(bm, (0.25, 0.45, 0.35), loc=(16.55, yy * 0.95, zz), mat=1)
    # dar pəncərə yarıqları (dərin)
    for ang, zz in [(200, 7), (245, 11.5), (160, 15), (290, 19), (120, 23), (220, 25.5), (330, 9), (100, 13)]:
        a = math.radians(ang)
        M = Matrix.Translation((math.cos(a) * (Rr - 0.15), math.sin(a) * (Rr - 0.15), zz + 0.8)) @ Matrix.Rotation(a, 4, 'Z')
        add_box_m(bm, (0.6, 0.35, 1.6), M, 2)
        add_box_m(bm, (0.15, 0.9, 2.0), M @ Matrix.Translation((0.32, 0, 0)), 1)     # daş çərçivə
        add_box_m(bm, (0.15, 0.9, 2.0), M @ Matrix.Translation((-0.32, 0, 0)), 1)
    # cənub qapısı (sivri tağ hissi: pilləli)
    for i, (w_, h_) in enumerate([(2.2, 3.4), (1.9, 3.7), (1.6, 3.95)]):
        add_box(bm, (w_, 0.5, h_), loc=(0, -Rr + 0.1 + i * 0.05, 0), mat=2 if i == 2 else 1)
    # yuxarı: parapet + daş qurşaq
    add_cyl(bm, Rr + 0.25, Rr + 0.25, 0.5, loc=(0, 0, H - 1.6), seg=SEG, mat=1)
    for i in range(48):                                                               # parapet altında daş konsollar
        a = i / 48 * math.tau
        M = Matrix.Translation((math.cos(a) * (Rr + 0.12), math.sin(a) * (Rr + 0.12), H - 2.3)) @ Matrix.Rotation(a, 4, 'Z')
        add_box_m(bm, (0.35, 0.3, 0.7), M, 1)
    for i in range(36):
        a = i / 36 * math.tau
        M = Matrix.Translation((math.cos(a) * (Rr + 0.05), math.sin(a) * (Rr + 0.05), H - 0.55)) @ Matrix.Rotation(a, 4, 'Z')
        add_box_m(bm, (0.5, 0.9, 1.1 if i % 2 == 0 else 0.7), M, 0)
    add_cyl(bm, Rr - 0.5, Rr - 0.5, 0.2, loc=(0, 0, H - 1.2), seg=SEG, mat=3)      # dam
    add_cyl(bm, 8.8, 8.7, 1.2, loc=(0, 0, 0), seg=SEG, mat=1)                         # bünövrə
    ob = new_obj(name, bm, ["M_FortStone", "M_TrimStone", "M_GlassBroken", "M_RoofTar"])
    return finalize(ob)


# ================================================================== Qoşa Qala qapıları
def build_double_gates(center, along_dir, wall_len_each=12.0, name="QoshaQalaGates"):
    """İki dairəvi qüllə + aralarında sivri tağlı qapı + dişli divar (yuvarlaq başlı dişlər)."""
    bm = bmesh.new()
    d = along_dir.normalized(); side = Vector((d.y, -d.x))
    ang = math.atan2(side.y, side.x)
    GW, WH, WT = 5.0, 9.0, 3.2
    for sgn in (-1, 1):
        tc = center + side * sgn * (GW / 2 + 4.3)
        add_cyl(bm, 4.0, 3.75, 11.0, loc=(tc.x, tc.y, 0), seg=40, mat=0)
        add_cyl(bm, 4.25, 4.25, 0.45, loc=(tc.x, tc.y, 11.0), seg=40, mat=1)
        for i in range(16):
            a = i / 16 * math.tau
            q = tc + Vector((math.cos(a), math.sin(a))) * 3.95
            add_box(bm, (0.9, 0.6, 1.0), loc=(q.x, q.y, 11.45), rot_z=a + math.pi / 2, mat=0)
            add_cyl_m(bm, 0.45, 0.6, Matrix.Translation((q.x, q.y, 12.45)) @ Matrix.Rotation(a, 4, 'Z') @ Matrix.Rotation(math.pi / 2, 4, 'Y'), 8, 0)
        for zz in (3.0, 6.5):                                                         # mazğallar
            a = ang + (0 if sgn > 0 else math.pi)
            q = tc + Vector((math.cos(a + 0.9 * sgn), math.sin(a + 0.9 * sgn))) * 3.8
            add_box(bm, (0.25, 0.6, 1.2), loc=(q.x, q.y, zz), rot_z=a, mat=2)
        # divar
        L = wall_len_each
        m = tc + side * sgn * (3.6 + L / 2)
        add_box(bm, (L, WT, WH), loc=(m.x, m.y, 0), rot_z=ang, mat=0)
        for k in range(int(L / 1.6)):
            q = tc + side * sgn * (3.6 + (k + 0.5) * 1.6) + d * (WT / 2 - 0.3)
            add_box(bm, (0.9, 0.55, 1.0), loc=(q.x, q.y, WH), rot_z=ang, mat=0)
            add_cyl_m(bm, 0.45, 0.55, Matrix.Translation((q.x, q.y, WH + 1.0)) @ Matrix.Rotation(ang + math.pi / 2, 4, 'Z') @ Matrix.Rotation(math.pi / 2, 4, 'Y'), 8, 0)
    # qapı: sivri tağlı keçid - ön/arxa üz, tağ altı tavan, keçidin yan divarları
    o0, o1 = 0.6, 0.6 + GW
    curve = arch_curve(o0, o1, 4.2, "pointed", 10)
    base0 = center - side * (GW / 2 + 0.6)
    walls = []
    for dsign in (1, -1):
        bpt = base0 + d * (WT / 2) * dsign
        wa = Wall(bpt, bpt + side * (GW + 1.2)); walls.append(wa)
        want = Vector((d.x, d.y, 0)) * dsign
        wa.poly(bm, curve + [(o1, WH), (o0, WH)], 0, want=want)
        outer = arch_curve(o0 - 0.35, o1 + 0.35, 4.2, "pointed", 10)
        ring = [(o0 - 0.35, 0)] + outer + [(o1 + 0.35, 0), (o1, 0)] + list(reversed(curve)) + [(o0, 0)]
        wa.poly(bm, ring, 1, d=0.06 * dsign, want=want)
    wf_, wb_ = walls
    for (s1_, z1_), (s2_, z2_) in zip(curve[:-1], curve[1:]):
        face(bm, [wf_.p(s1_, 0, z1_), wf_.p(s2_, 0, z2_), wb_.p(s2_, 0, z2_), wb_.p(s1_, 0, z1_)], Vector((0, 0, -1)), 1)
    add_box(bm, (GW + 1.2, WT, 0.6), loc=(center.x, center.y, WH), rot_z=ang, mat=1)
    ob = new_obj(name, bm, ["M_FortStone", "M_TrimStone", "M_GlassBroken"])
    return finalize(ob)


def add_dome(bm, c, r, zscale, seg, rings, mat):
    """Yarımkürə günbəz (yuxarıda tək təpə)."""
    prev = None
    for j in range(rings + 1):
        lat = (math.pi / 2) * j / rings
        if j == rings:
            apex = bm.verts.new((c.x, c.y, c.z + r * zscale))
            for k in range(seg):
                f = bm.faces.new((prev[k], prev[(k + 1) % seg], apex)); f.material_index = mat
            break
        ring = [bm.verts.new((c.x + math.cos(k / seg * math.tau) * r * math.cos(lat), c.y + math.sin(k / seg * math.tau) * r * math.cos(lat),
                              c.z + r * zscale * math.sin(lat))) for k in range(seg)]
        if prev:
            for k in range(seg):
                f = bm.faces.new((prev[k], prev[(k + 1) % seg], ring[(k + 1) % seg], ring[k])); f.material_index = mat
        prev = ring


# ================================================================== minarə + günbəzli məscid
def build_mosque(center, facing, name="SM_Mosque"):
    bm = bmesh.new()
    f = facing.normalized(); side = Vector((f.y, -f.x)); ang = math.atan2(f.y, f.x)
    # əsas həcm 9x9x6, günbəz
    add_box(bm, (9.0, 9.0, 6.0), loc=(center.x, center.y, 0), rot_z=ang, mat=0)
    add_box(bm, (9.6, 9.6, 0.4), loc=(center.x, center.y, 6.0), rot_z=ang, mat=1)
    add_cyl(bm, 3.6, 3.6, 1.2, loc=(center.x, center.y, 6.4), seg=32, mat=0)               # baraban
    add_dome(bm, Vector((center.x, center.y, 7.6)), 3.7, 0.95, 32, 10, 0)
    # portal (sivri tağ niş)
    pc = center + f * 4.55
    w = Wall(pc - side * 2.2, pc + side * 2.2)
    w.box(bm, 2.2, 0.15, 0, (4.4, 0.3, 6.8), 1)
    curve = arch_curve(1.0, 3.4, 3.2, "pointed", 10)
    w.poly(bm, [(1.0, 0)] + curve + [(3.4, 0)], 2, d=0.32)
    for m in range(9):
        w.box(bm, 1.0 + m * 0.3, 0.33, 5.0, (0.16, 0.12, 0.2), 1)
    # minarə (silindr, eyvan, konus)
    mc = center - side * 6.0 + f * 2.5
    add_cyl(bm, 1.5, 1.6, 0.8, loc=(mc.x, mc.y, 0), seg=16, mat=1)
    add_cyl(bm, 1.25, 1.1, 16.0, loc=(mc.x, mc.y, 0.8), seg=20, mat=0)
    for zz in (5.0, 9.5):
        add_cyl(bm, 1.32, 1.32, 0.25, loc=(mc.x, mc.y, zz), seg=20, mat=1)
    add_cyl(bm, 1.1, 1.75, 0.9, loc=(mc.x, mc.y, 16.8), seg=20, mat=1)                    # stalaktit eyvan (konus)
    add_cyl(bm, 1.8, 1.8, 0.15, loc=(mc.x, mc.y, 17.7), seg=20, mat=1)
    for i in range(20):
        a = i / 20 * math.tau
        add_box(bm, (0.06, 0.06, 0.9), loc=(mc.x + math.cos(a) * 1.7, mc.y + math.sin(a) * 1.7, 17.85), mat=3)
    add_cyl(bm, 0.85, 0.8, 3.0, loc=(mc.x, mc.y, 17.85), seg=16, mat=0)
    add_cyl(bm, 0.9, 0.05, 2.2, loc=(mc.x, mc.y, 20.85), seg=16, mat=1)
    ob = new_obj(name, bm, ["M_Ashlar", "M_TrimStone", "M_GlassBroken", "M_Iron"])
    return finalize(ob)


# ================================================================== küçə üstü tağ (iki bina arasında)
def build_street_arch(a, b, height, name):
    bm = bmesh.new()
    d = b - a; L = d.length
    if L < 1.5: return None
    w = Wall(a, b)
    o0, o1 = 0.0, L
    curve = arch_curve(o0, o1, height, "pointed", 10)
    top = max(z for _, z in curve) + 1.0
    for dd in (0.6, -0.6):
        w.poly(bm, curve + [(o1, top), (o0, top)], 0, d=dd, want=w.n * (1 if dd > 0 else -1))
    for (s1_, z1_), (s2_, z2_) in zip(curve[:-1], curve[1:]):                                # tağın altı (intrados)
        face(bm, [w.p(s1_, 0.6, z1_), w.p(s2_, 0.6, z2_), w.p(s2_, -0.6, z2_), w.p(s1_, -0.6, z1_)], Vector((0, 0, -1)), 1)
    face(bm, [w.p(0, 0.6, top), w.p(L, 0.6, top), w.p(L, -0.6, top), w.p(0, -0.6, top)], Vector((0, 0, 1)), 0)
    w.box(bm, L / 2, 0.0, top, (L + 0.2, 1.4, 0.15), 1)
    ob = new_obj(name, bm, ["M_Ashlar", "M_TrimStone"])
    return finalize(ob)
