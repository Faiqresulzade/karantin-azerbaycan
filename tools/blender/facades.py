"""
Bakı binaları - üsluba görə fasad generatoru (3 LOD). Kub kimi evlərin əvəzinə real binalara bənzəyən fasadlar.

Hər bina üçün "spec" (üslub + parametrlər) istinad şəkillərinə baxaraq tools/blender/maps/<xəritə>_specs.json-da
OSM id ilə verilir; verilməyənlərə default_style() OSM teqlərindən (mərtəbə, sahə, tip) üslub seçir.

Üslublar (Bakı memarlığı):
  oldtown     İçərişəhər evi: 1-3 mərtəbə, Abşeron əhəngdaşı, daş çərçivəli pəncərələr, taxta qapaqlar,
              dəmir barmaqlıqlar, şüşəbənd (taxta şüşəli eyvan), düz kir dam, alçaq parapet, kondisioner/antena
  oilboom     neft bumu (1870-1917): rustik 1-ci mərtəbə (dükanlar), hündür seqment tağlı pəncərələr, sandriklər,
              pilyastrlar, mərtəbə kəməri, dişcikli karniz, balyasinalı parapet, dəmir eyvanlar, künc günbəzi
  moorish     mavritaniya üslublu (vağzal, dəmiryol muzeyi): sivri tağlar, dişli (merlon) parapet, künc qüllələri
              və günbəzlər, mərkəzi portal
  stalin      1935-55: simmetrik daş üzlük, dərin karniz, daş eyvanlar, yuxarı mərtəbədə tağlı pəncərələr
  khrush      1958-75: 4-5 mərtəbəli sadə blok, kiçik pəncərələr, şüşələnmiş eyvanlar, çoxlu kondisioner, antena
  panel       1975-90: 9-16 mərtəbə panel, lojiyalar, damda texniki otaq
  podium      müasir alçaq bina: ağ zolaqlar + lent pəncərələr / vitrinlər
  grid_tower  müasir hündür bina: ağ şaquli tirlər + pəncərə şəbəkəsi
LOD0 tam detal, LOD1 düz pəncərələr + əsas karniz, LOD2 prizma.
"""
import math, random
import bmesh
from mathutils import Vector, Matrix
from mathutils.geometry import tessellate_polygon
from bq_lib import add_box, add_cyl, new_obj, finalize
import icheri_kit as K

FMATS = ["M_Limestone", "M_LimestoneWarm", "M_LimestoneGrey", "M_TrimStone", "M_Plaster", "M_PlasterCream",
         "M_PlasterOchre", "M_PlasterGrey", "M_GlassOld", "M_GlassBroken", "M_WoodPainted", "M_Iron", "M_MetalRust",
         "M_RoofTar", "M_Concrete", "M_GlassModern", "M_Steel", "M_PlasterRuined", "M_LimestoneRuined", "M_Rubble",
         "M_Wood", "M_Burnt", "M_StoneBanded", "M_PlasterWhite"]
(LIME, LIME_W, LIME_G, TRIM, PLAS, PLAS_C, PLAS_O, PLAS_G, GLASS, GLASS_BR, WOODP, IRON, RUST, ROOF, CONC, GLASSM,
 STEEL, PLAS_R, LIME_R, RUBBLE, WOOD, BURNT, BANDED, PLAS_W) = range(24)
MAT_BY_NAME = {"LIME": LIME, "LIME_W": LIME_W, "LIME_G": LIME_G, "PLAS": PLAS, "PLAS_C": PLAS_C, "PLAS_O": PLAS_O,
               "PLAS_G": PLAS_G, "CONC": CONC, "GLASSM": GLASSM, "BANDED": BANDED, "PLAS_W": PLAS_W}

STYLES = {
    "oldtown": dict(fh=3.2, gh=3.4, bay=2.8, ww=0.95, wh=1.45, sill=1.0, arch="flat", frame=0.12, sandrik=0.15,
                    pilaster=0, belt=False, rustic=False, cornice=1, dentils=False, parapet="solid", par_h=0.75,
                    balcony="shushaband", p_balc=0.22, ground="house", shutters=0.35, grille=0.45, ac=0.25, dish=0.15,
                    walls=("LIME", "LIME_W", "LIME_G", "LIME", "PLAS_C"), clutter=0.7, blank=0.15),
    "oilboom": dict(fh=4.0, gh=4.6, bay=3.3, ww=1.25, wh=2.35, sill=0.85, arch="segment", frame=0.18, sandrik=0.7,
                    pilaster=2, belt=True, rustic=True, cornice=3, dentils=True, parapet="balustrade", par_h=1.0,
                    balcony="iron", p_balc=0.16, ground="shops", shutters=0.0, grille=0.15, ac=0.3, dish=0.1,
                    walls=("LIME_W", "LIME", "LIME_W"), clutter=0.4, corner_dome=0.6, blank=0.0),
    "moorish": dict(fh=5.2, gh=5.6, bay=3.6, ww=1.5, wh=2.7, sill=0.9, arch="round", frame=0.22, sandrik=0.0,
                    pilaster=1, belt=True, rustic=False, cornice=2, dentils=True, parapet="merlon", par_h=1.1,
                    balcony=None, p_balc=0.0, ground="arcade", shutters=0.0, grille=0.0, ac=0.0, dish=0.0,
                    walls=("BANDED",), clutter=0.0, corner_dome=1.0, turrets=True, portal=True, blank=0.0, patches=0.0),
    "stalin": dict(fh=3.5, gh=4.2, bay=3.3, ww=1.35, wh=2.0, sill=0.85, arch="flat", frame=0.16, sandrik=0.35,
                   pilaster=0, belt=True, rustic=True, cornice=3, dentils=False, parapet="balustrade", par_h=0.9,
                   balcony="stone", p_balc=0.14, ground="shops", shutters=0.0, grille=0.1, ac=0.4, dish=0.15,
                   walls=("LIME_G", "LIME", "PLAS_C"), clutter=0.5, top_arch=True, blank=0.0),
    "khrush": dict(fh=2.9, gh=2.9, bay=3.0, ww=1.4, wh=1.45, sill=0.85, arch="flat", frame=0.0, sandrik=0.0,
                   pilaster=0, belt=False, rustic=False, cornice=1, dentils=False, parapet="low", par_h=0.4,
                   balcony="glazed", p_balc=0.4, ground="plain", shutters=0.0, grille=0.25, ac=0.5, dish=0.35,
                   walls=("LIME_G", "PLAS_G", "LIME"), clutter=0.8, blank=0.05),
    "panel": dict(fh=2.9, gh=3.0, bay=3.2, ww=1.5, wh=1.5, sill=0.85, arch="flat", frame=0.0, sandrik=0.0,
                  pilaster=0, belt=False, rustic=False, cornice=0, dentils=False, parapet="low", par_h=0.5,
                  balcony="loggia", p_balc=0.55, ground="plain", shutters=0.0, grille=0.1, ac=0.5, dish=0.4,
                  walls=("CONC", "PLAS_G"), clutter=0.6, roof_box=True, blank=0.0),
    "podium": dict(fh=4.5, gh=5.0, bay=6.0, ww=4.8, wh=2.6, sill=0.9, arch="flat", frame=0.0, sandrik=0.0,
                   pilaster=0, belt=True, rustic=False, cornice=1, dentils=False, parapet="low", par_h=0.6,
                   balcony=None, p_balc=0.0, ground="glass", shutters=0.0, grille=0.0, ac=0.1, dish=0.0,
                   walls=("PLAS_W",), clutter=0.3, blank=0.0),
    "grid_tower": dict(fh=3.3, gh=4.6, bay=1.7, ww=1.25, wh=2.5, sill=0.45, arch="flat", frame=0.0, sandrik=0.0,
                       pilaster=0, belt=False, rustic=False, cornice=1, dentils=False, parapet="low", par_h=0.8,
                       balcony=None, p_balc=0.0, ground="glass", shutters=0.0, grille=0.0, ac=0.0, dish=0.0,
                       walls=("PLAS_W",), clutter=0.0, fins=True, roof_box=True, blank=0.0),
    # karvansara (Multani, Buxara): qalın kor divarlar, yuxarıda dar yarıq pəncərələr, sivri tağlı pештаq portal
    "caravanserai": dict(fh=4.0, gh=4.6, bay=4.6, ww=0.55, wh=1.0, sill=2.4, arch="pointed", frame=0.1, sandrik=0.0,
                         pilaster=0, belt=False, rustic=False, cornice=0, dentils=False, parapet="solid", par_h=0.6,
                         balcony=None, p_balc=0.0, ground="blank", shutters=0.0, grille=0.7, ac=0.0, dish=0.0,
                         walls=("LIME_W",), clutter=0.0, portal=True, portal_kind="pishtaq", door=False, blank=0.0,
                         patches=0.0, spouts=True),
    # xan sarayı / tarixi malikanə: tağlı pəncərələr, daş çərçivələr, şüşəbənd
    "khan": dict(fh=4.2, gh=4.4, bay=3.2, ww=1.3, wh=2.3, sill=0.75, arch="round", frame=0.2, sandrik=0.0,
                 pilaster=0, belt=True, rustic=False, cornice=2, dentils=False, parapet="solid", par_h=0.7,
                 balcony="shushaband", p_balc=0.3, ground="house", shutters=0.3, grille=0.3, ac=0.0, dish=0.0,
                 walls=("LIME_W",), clutter=0.0, blank=0.0, patches=0.0),
    # məscid (Cümə məscidi): hündür sivri tağlı pəncərələr, pештаq portal, minarə
    "mosque": dict(fh=6.0, gh=6.5, bay=4.2, ww=1.7, wh=3.4, sill=1.3, arch="pointed", frame=0.25, sandrik=0.0,
                   pilaster=1, belt=False, rustic=False, cornice=2, dentils=True, parapet="solid", par_h=0.8,
                   balcony=None, p_balc=0.0, ground="plain", shutters=0.0, grille=0.4, ac=0.0, dish=0.0,
                   walls=("LIME_W",), clutter=0.0, portal=True, portal_kind="pishtaq", minaret=True, blank=0.0, patches=0.0),
    # hamam: alçaq kor divarlar, damda günbəzlər
    "hamam": dict(fh=3.4, gh=3.6, bay=4.0, ww=0.5, wh=0.6, sill=2.2, arch="round", frame=0.08, sandrik=0.0,
                  pilaster=0, belt=False, rustic=False, cornice=0, dentils=False, parapet="low", par_h=0.45,
                  balcony=None, p_balc=0.0, ground="blank", shutters=0.0, grille=0.5, ac=0.0, dish=0.0,
                  walls=("LIME_W", "LIME"), clutter=0.0, domes=True, blank=0.0, patches=0.0),
}


def default_style(tags, levels, area, map_key):
    """Spec yoxdursa OSM teqlərindən üslub (Bakı mərkəzi üçün tipik paylanma)."""
    b = tags.get("building", "yes")
    if map_key == "icherisheher":                      # qala divarlarının içi: ənənəvi daş evlər, iri olanlar XIX əsr
        return "oilboom" if levels >= 4 or area > 900 else "oldtown"
    if b in ("office", "commercial", "retail", "hotel") and levels >= 6:
        return "grid_tower" if levels >= 9 else "podium"
    if b in ("retail", "commercial", "supermarket") or (levels <= 2 and area > 1500):
        return "podium"
    if levels >= 9:
        return "panel"
    if levels in (5,) and area > 500:
        return "khrush"
    if levels >= 6:
        return "stalin"
    if levels >= 3:
        return "oilboom"
    return "oldtown"


def make_spec(style, levels, rnd, overrides=None):
    sp = dict(STYLES.get(style, STYLES["oldtown"]))
    sp["style"] = style
    sp["floors"] = max(1, int(levels))
    sp["wall"] = MAT_BY_NAME[rnd.choice(sp["walls"])]
    if overrides:
        ov = dict(overrides)
        if "wall" in ov and isinstance(ov["wall"], str):
            ov["wall"] = MAT_BY_NAME.get(ov["wall"], sp["wall"])
        sp.update(ov)
    return sp


# ---------------------------------------------------------------------------------------------- köməkçilər
def _face(bm, pts, want, mat):
    vs = [bm.verts.new(p) for p in pts]
    f = bm.faces.new(vs)
    f.normal_update()
    if f.normal.dot(want) < 0:
        f.normal_flip()
    f.material_index = mat
    return f


def _opening(W, bm, o0, o1, z0, zs, kind, z_top, wall_mat, infill, reveal_mat, depth, lod, ring=0.0, ring_mat=TRIM, seg=8, open_=False):
    """Açılış: tağ üstündəki divar (z_top-a qədər), yan üzlər, içlik (şüşə/qapı), istəyə görə ön çərçivə halqası.
    Sol/sağ dayaqları və altını çağıran qurur. Qaytarır: açılışın ən üst nöqtəsi."""
    curve = K.arch_curve(o0, o1, zs, kind, seg if lod == 0 else max(2, seg // 2))
    top = max(z for _, z in curve)
    if z_top > top + 0.02:
        W.poly(bm, curve + [(o1, z_top), (o0, z_top)], wall_mat)
    D = -depth if (lod == 0 or open_) else -0.03
    if lod == 0 or open_:                       # açıq qapı: tunel (divar qalınlığı) hər LOD-da - kolliziya LOD1-dən
        prof = [(o0, z0)] + curve + [(o1, z0)]
        cen = W.p((o0 + o1) / 2, 0, (z0 + top) / 2)
        for (s1_, z1_), (s2_, z2_) in zip(prof[:-1], prof[1:]):
            a0, b0 = W.p(s1_, 0, z1_), W.p(s2_, 0, z2_)
            a1, b1 = W.p(s1_, D, z1_), W.p(s2_, D, z2_)
            _face(bm, [a0, b0, b1, a1], Vector(cen - (a0 + b0) / 2), reveal_mat)
        if z0 > 0.01:
            _face(bm, [W.p(o0, 0, z0), W.p(o1, 0, z0), W.p(o1, D, z0), W.p(o0, D, z0)], Vector((0, 0, 1)), reveal_mat)
    if infill is not None:
        W.poly(bm, [(o0, z0)] + curve + [(o1, z0)], infill, d=D)
    if lod == 0 and ring > 0:
        fw = ring
        outer = K.arch_curve(o0 - fw, o1 + fw, zs, kind, seg) if kind != "flat" else [(o0 - fw, zs + fw), (o1 + fw, zs + fw)]
        band = [(o0 - fw, z0)] + outer + [(o1 + fw, z0), (o1, z0)] + list(reversed(curve)) + [(o0, z0)]
        W.poly(bm, band, ring_mat, d=0.04)
        top = max(top, max(z for _, z in outer))
    return top


def _rbox(W, bm, s, d, z, size, mat, rot_y=0.0):
    """Divar müstəvisində (çölə baxan ox ətrafında) fırlanmış qutu - sandrik üçbucağı üçün."""
    M = W.M(s, d, z) @ Matrix.Rotation(rot_y, 4, 'Y') @ Matrix.Translation((0, 0, size[2] / 2))
    K.add_box_m(bm, size, M, mat)


def _ccw(pts):
    a = 0.5 * sum(pts[i - 1].x * pts[i].y - pts[i].x * pts[i - 1].y for i in range(len(pts)))
    return pts if a > 0 else pts[::-1]


def _cap(bm, pts, z, mat):
    vs = [bm.verts.new((p.x, p.y, z)) for p in pts]
    for tri in tessellate_polygon([[Vector((p.x, p.y, 0.0)) for p in pts]]):
        v3 = [vs[k] for k in tri]
        if len(set(v3)) < 3:
            continue
        try:
            f = bm.faces.new(v3)
        except ValueError:
            continue
        f.normal_update()
        if f.normal.z < 0:
            f.normal_flip()
        f.material_index = mat


# ---------------------------------------------------------------------------------------------- eyvanlar
def _balcony(W, bm, sp, c, z0, ow, lod, R, damage):
    kind = sp["balcony"]
    if kind == "iron":                                         # neft bumu: konsollu daş döşəmə + dəmir məhəccər
        bw, dep = ow + 1.1, 0.95
        W.box(bm, c, dep / 2, z0 - 0.18, (bw, dep, 0.18), TRIM)
        if lod == 0:
            for sgn in (-1, 1):
                W.box(bm, c + sgn * (bw / 2 - 0.25), 0.3, z0 - 0.62, (0.16, 0.55, 0.44), TRIM)
            W.box(bm, c, dep - 0.03, z0 + 0.92, (bw, 0.05, 0.05), IRON)
            n = int(bw / 0.13)
            for k in range(n + 1):
                if damage and R.random() < 0.15:
                    continue
                W.box(bm, c - bw / 2 + k * bw / n, dep - 0.03, z0, (0.025, 0.025, 0.92), IRON)
            for sgn in (-1, 1):
                W.box(bm, c + sgn * (bw / 2 - 0.02), dep / 2, z0 + 0.92, (0.05, dep, 0.05), IRON)
        else:
            W.box(bm, c, dep - 0.03, z0, (bw, 0.04, 0.95), IRON)
    elif kind == "stone":                                      # Stalin: balyasinalı daş eyvan
        bw, dep = ow + 1.2, 1.0
        W.box(bm, c, dep / 2, z0 - 0.22, (bw, dep, 0.22), TRIM)
        if lod == 0:
            W.box(bm, c, dep - 0.08, z0 + 0.85, (bw, 0.16, 0.12), TRIM)
            n = int(bw / 0.3)
            for k in range(n + 1):
                W.box(bm, c - bw / 2 + 0.08 + k * (bw - 0.16) / n, dep - 0.08, z0, (0.12, 0.12, 0.85), TRIM)
        else:
            W.box(bm, c, dep - 0.08, z0, (bw, 0.14, 0.95), TRIM)
    elif kind == "glazed":                                     # xruşşovka: sakinlərin şüşələdiyi eyvan (müxtəlif)
        bw = ow + R.uniform(0.9, 1.6); dep = R.uniform(0.8, 1.25)
        lowm = R.choice([RUST, PLAS_G, CONC, STEEL])
        W.box(bm, c, dep / 2, z0 - 0.15, (bw, dep, 0.15), CONC)
        W.box(bm, c, dep - 0.04, z0, (bw, 0.08, 1.0), lowm)
        for sgn in (-1, 1):
            W.box(bm, c + sgn * (bw / 2 - 0.04), dep / 2, z0, (0.08, dep, 1.0), lowm)
        if R.random() < 0.75:                                  # şüşələnib
            gm = GLASS_BR if (damage and R.random() < 0.6) else GLASS
            p0 = W.p(c - bw / 2, dep - 0.02, 0); p1 = W.p(c + bw / 2, dep - 0.02, 0)
            fr = K.Wall(Vector((p0.x, p0.y)), Vector((p1.x, p1.y)))
            fr.rect(bm, 0.03, bw - 0.03, z0 + 1.0, z0 + 2.4, gm)
            if lod == 0:
                m = 0.0
                while m <= bw + 1e-3:
                    fr.box(bm, min(m, bw), 0.02, z0 + 1.0, (0.06, 0.06, 1.4), STEEL)
                    m += 0.75
            W.box(bm, c, dep / 2 + 0.03, z0 + 2.4, (bw + 0.1, dep + 0.1, 0.12), RUST)
        elif lod == 0:
            W.box(bm, c, dep - 0.04, z0 + 1.0, (bw, 0.04, 0.04), STEEL)
    elif kind == "loggia":                                     # panel: qabarıq parapet panelləri
        bw = sp["bay"] - 0.2; dep = 0.6
        W.box(bm, c, dep / 2, z0 - 0.12, (bw, dep, 0.12), CONC)
        W.box(bm, c, dep - 0.05, z0, (bw, 0.1, 1.05), CONC)
        if R.random() < 0.5:
            p0 = W.p(c - bw / 2, dep - 0.03, 0); p1 = W.p(c + bw / 2, dep - 0.03, 0)
            K.Wall(Vector((p0.x, p0.y)), Vector((p1.x, p1.y))).rect(bm, 0.05, bw - 0.05, z0 + 1.05, z0 + 2.5, GLASS)
    elif kind == "shushaband":                                 # İçərişəhər: taxta şüşəbənd
        bw2, dep = ow + 1.7, 0.95
        gm = GLASS_BR if (damage and R.random() < 0.6) else GLASS
        W.box(bm, c, dep / 2, z0 - 0.25, (bw2, dep, 1.05), WOODP)
        if lod == 0:
            for sgn in (-1, 1):
                W.box(bm, c + sgn * (bw2 / 2 - 0.2), 0.35, z0 - 0.75, (0.12, 0.6, 0.5), WOOD)
            p0 = W.p(c - bw2 / 2, dep, 0); p1 = W.p(c + bw2 / 2, dep, 0)
            front = K.Wall(Vector((p0.x, p0.y)), Vector((p1.x, p1.y)))
            nfr = 4 if bw2 < 3 else 5
            for kk in range(nfr):
                fs0 = kk * bw2 / nfr + 0.05; fs1 = (kk + 1) * bw2 / nfr - 0.05
                front.rect(bm, fs0, fs1, z0 + 0.8, z0 + 2.25, gm)
                front.box(bm, (fs0 + fs1) / 2, 0.01, z0 + 1.45, (fs1 - fs0, 0.04, 0.04), WOODP)   # kiçik şəbəkə
                if kk < nfr - 1:
                    front.box(bm, (kk + 1) * bw2 / nfr, 0.02, z0 + 0.8, (0.1, 0.1, 1.45), WOODP)
            W.box(bm, c, dep / 2, z0 + 0.75, (bw2, dep, 0.08), WOODP)
            W.box(bm, c, dep / 2 + 0.06, z0 + 2.25, (bw2 + 0.25, dep + 0.25, 0.22), WOODP)
            for sgn in (-1, 1):
                W.box(bm, c + sgn * (bw2 / 2 - 0.03), dep / 2, z0 + 0.8, (0.06, dep, 1.45), gm)
        else:
            W.box(bm, c, dep / 2, z0 - 0.25, (bw2, dep, 2.75), WOODP)


# ---------------------------------------------------------------------------------------------- fasad
def _facade(bm, W, sp, lod, R, H, zf, hidden, damage, wall, p_broken, p_board):
    L = W.L
    floors = len(zf)
    if hidden:
        W.rect(bm, 0, L, 0, H, wall)
        return
    if lod == 2 or L < 2.3:
        W.rect(bm, 0, L, 0, H, wall)
        if lod == 1 and sp["cornice"] > 0:
            W.box(bm, L / 2, 0.12, H - 0.3, (L + 0.2, 0.26, 0.3), TRIM)
        return
    n = max(1, int(round(L / sp["bay"])))
    bw = L / n
    door_bay = n // 2 if (L > 4.0 and sp.get("door", True)) else -1
    pspan = sp.get("portal_span")                                  # (s0, s1): portalın arxasındakı divar kor qalır
    if pspan and door_bay >= 0 and pspan[0] - 0.3 < (door_bay + 0.5) * bw < pspan[1] + 0.3:
        door_bay = -1
    for fl in range(floors):
        z0 = zf[fl]; z1 = zf[fl + 1] if fl + 1 < floors else H
        fh = z1 - z0
        for k in range(n):
            s0, s1 = k * bw, (k + 1) * bw
            c = (s0 + s1) / 2
            if pspan and s1 > pspan[0] - 0.2 and s0 < pspan[1] + 0.2:   # portalın arxası
                W.rect(bm, s0, s1, z0, z1, wall)
                continue
            ground = fl == 0
            is_door = ground and k == door_bay and sp["ground"] in ("house", "plain", "shops", "arcade", "blank")
            if ((not is_door) and sp.get("blank", 0) and R.random() < sp["blank"]) or (ground and sp["ground"] == "blank" and not is_door):
                W.rect(bm, s0, s1, z0, z1, wall)
                continue
            kind = sp["arch"]
            if ground and sp["ground"] == "shops" and not is_door:
                ow = min(bw - 0.9, 3.2); oz0 = z0 + 0.15; zs = z0 + min(fh - 0.9, 3.1)
                infill = RUST if R.random() < 0.6 else (GLASS_BR if R.random() < p_broken + 0.2 else GLASS)
                kind = "flat" if sp["style"] != "oilboom" else "segment"
            elif ground and sp["ground"] == "glass":
                ow = bw - 0.35; oz0 = z0 + 0.1; zs = z0 + fh - 0.8
                infill = GLASS_BR if R.random() < p_broken else GLASSM
                kind = "flat"
            elif ground and sp["ground"] == "arcade":
                ow = min(bw - 0.8, 2.2); oz0 = z0 + (0.0 if is_door else 0.6); zs = z0 + fh - 1.6 - K.arch_rise(ow, kind) * 0.2
                infill = WOOD if is_door else (GLASS_BR if R.random() < p_broken else GLASS)
            elif is_door:
                ow = min(1.5 if sp["style"] in ("oilboom", "stalin") else 1.25, bw - 0.7)
                oz0 = z0; zs = z0 + (2.9 if sp["style"] in ("oilboom", "stalin") else 2.3)
                infill = WOOD if R.random() > p_broken else BURNT
                kind = "flat" if sp["style"] in ("khrush", "panel", "podium", "grid_tower") else ("round" if sp["style"] == "oldtown" else kind)
            else:
                top_floor = fl == floors - 1
                ow = min(sp["ww"], bw - 0.6)
                oz0 = z0 + sp["sill"]
                k_ = "round" if (sp.get("top_arch") and top_floor) else kind
                kind = k_
                zs = oz0 + sp["wh"] - K.arch_rise(ow, kind)
                broken = R.random() < p_broken
                infill = GLASS_BR if broken else (GLASSM if sp["style"] in ("podium", "grid_tower") else GLASS)
            zs = min(zs, z1 - 0.35 - K.arch_rise(ow, kind))
            if zs <= oz0 + 0.3:
                W.rect(bm, s0, s1, z0, z1, wall)
                continue
            o0, o1 = c - ow / 2, c + ow / 2
            W.rect(bm, s0, o0, z0, z1, wall)
            W.rect(bm, o1, s1, z0, z1, wall)
            if oz0 > z0 + 1e-3:
                W.rect(bm, o0, o1, z0, oz0, wall)
            ring = sp["frame"] if (sp["frame"] > 0 and not (ground and sp["ground"] in ("shops", "glass"))) else 0.0
            depth = 0.32 if sp["style"] in ("oldtown", "oilboom", "moorish", "stalin") else 0.18
            open_ = is_door and sp.get("open_door") and lod < 2
            if open_:                                                    # içəri girilən bina: qapı açıq, tunel divar qalınlığında
                infill = None; depth = WALL_T + 0.01
            top = _opening(W, bm, o0, o1, oz0, zs, kind, z1, wall, infill, TRIM if sp["frame"] > 0 or sp["style"] == "oldtown" else wall,
                           depth, lod, ring=ring, open_=open_)
            if open_:
                sp["door_at"] = (W.p(o0, 0, 0), W.p(o1, 0, 0), top)
            if lod != 0:
                continue
            # ---- LOD0 detallar
            if is_door:                                                                              # daş pillə
                W.box(bm, c, 0.35, 0, (ow + 0.7, 0.7, 0.16), TRIM)
            if not ground or sp["ground"] in ("house", "plain"):
                if not is_door and sp["style"] not in ("podium", "grid_tower"):
                    W.box(bm, c, 0.1, oz0 - 0.09, (ow + 0.3, 0.2, 0.09), TRIM)                     # altlıq
                if sp["sandrik"] > 0 and not is_door and R.random() < sp["sandrik"] and top + 0.55 < z1:
                    if sp["style"] == "oilboom" and fl == 1:                                        # üçbucaq sandrik
                        W.box(bm, c, 0.12, top + 0.05, (ow + 0.6, 0.24, 0.12), TRIM)
                        half = (ow + 0.6) / 2; ang = math.atan2(0.45, half)
                        ln = math.hypot(half, 0.45)
                        _rbox(W, bm, c - half / 2, 0.12, top + 0.17, (ln, 0.22, 0.1), TRIM, -ang)
                        _rbox(W, bm, c + half / 2, 0.12, top + 0.17, (ln, 0.22, 0.1), TRIM, ang)
                    else:                                                                            # düz sandrik + konsollar
                        W.box(bm, c, 0.13, top + 0.06, (ow + 0.55, 0.26, 0.14), TRIM)
                        for sgn in (-1, 1):
                            W.box(bm, c + sgn * (ow / 2 + 0.17), 0.08, top - 0.3, (0.12, 0.16, 0.36), TRIM)
            if not is_door and not ground and R.random() < sp["shutters"]:                         # taxta qapaqlar
                for sgn in (-1, 1):
                    W.box(bm, c + sgn * (ow / 2 + 0.26), 0.05, oz0, (0.48, 0.05, zs - oz0), WOODP)
            if not is_door and R.random() < (sp["grille"] * (1.6 if ground else 0.7)):            # dəmir barmaqlıq
                nb = max(2, int(ow / 0.14))
                for b_ in range(1, nb):
                    W.box(bm, o0 + b_ * ow / nb, -0.08, oz0, (0.025, 0.025, zs - oz0), IRON)
                for zz in (oz0 + (zs - oz0) * 0.33, oz0 + (zs - oz0) * 0.66):
                    W.box(bm, c, -0.08, zz, (ow, 0.025, 0.025), IRON)
            if not is_door and R.random() < p_board:                                                # taxta vurulub
                for pk in range(3):
                    zz = oz0 + (zs - oz0) * (0.15 + pk * 0.3) + R.uniform(-0.05, 0.05)
                    W.box(bm, c + R.uniform(-0.05, 0.05), 0.06, zz, (ow + 0.35, 0.04, 0.17), WOOD)
            if damage and not ground and R.random() < 0.18:                                         # his izi
                W.rect(bm, o0 - 0.2, o1 + 0.2, top, min(z1, top + 1.4), BURNT, d=0.02)
            if R.random() < sp["ac"] and not ground:                                                # kondisioner
                W.box(bm, c + (ow / 2 + 0.55) * R.choice((-1, 1)), 0.2, oz0 - 0.1, (0.8, 0.32, 0.55), STEEL)
            if R.random() < sp["dish"] * 0.4 and not ground:                                        # peyk antenası
                W.cyl(bm, c - ow / 2 - 0.5, 0.3, oz0 + 0.8, 0.35, 0.06, 10, STEEL, axis='Y')
            # rustika (1-ci mərtəbə dayaqlarında üfüqi novlar)
            if ground and sp["rustic"]:
                zz = z0 + 0.45
                while zz < z1 - 0.4:
                    W.box(bm, (s0 + o0) / 2, 0.03, zz, (o0 - s0, 0.06, 0.07), TRIM)
                    W.box(bm, (o1 + s1) / 2, 0.03, zz, (s1 - o1, 0.06, 0.07), TRIM)
                    zz += 0.5
            # eyvan
            if (not ground) and sp["balcony"] and R.random() < sp["p_balc"] and fl < floors:
                if not (damage >= 2 and fl == floors - 1):
                    _balcony(W, bm, sp, c, z0, ow, lod, R, damage)
    # ---- suvaq yamaqları, su boruları, novçalar (köhnə evlərin "yaşanmış" görünüşü)
    if lod == 0:
        for _ in range(R.randint(0, 3) if R.random() < sp.get("patches", 0.35) else 0):
            pw_ = R.uniform(0.8, 2.4); ph_ = R.uniform(0.6, 1.8)
            ps = R.uniform(0.2, max(0.3, L - pw_ - 0.2)); pz = R.uniform(0.3, max(0.4, H - ph_ - 0.6))
            W.rect(bm, ps, min(L - 0.05, ps + pw_), pz, pz + ph_, PLAS_C if wall != PLAS_C else LIME_G, d=0.012)
        if sp["style"] in ("oldtown", "oilboom", "khrush", "stalin", "khan") and R.random() < 0.55 and L > 3.0:
            s_ = R.choice((0.25, L - 0.25))
            W.cyl(bm, s_, 0.12, 0.2, 0.06, H - 0.2, 6, RUST if R.random() < 0.6 else IRON)
            W.box(bm, s_, 0.2, 0.05, (0.3, 0.3, 0.12), RUST)
        if sp.get("spouts") or sp["style"] == "oldtown":
            m = R.uniform(1.0, 3.0)
            while m < L - 0.5:
                W.box(bm, m, 0.3, H - 0.35, (0.16, 0.6, 0.14), TRIM)                              # daş novça
                m += R.uniform(3.5, 7.0)
    # ---- şaquli/üfüqi memarlıq elementləri
    if lod == 0:
        if sp["pilaster"]:
            for k in range(0, n + 1, max(1, int(sp["pilaster"]))):
                s = k * bw
                s = min(max(s, 0.25), L - 0.25)
                W.box(bm, s, 0.07, zf[1] if floors > 1 else 0, (0.5, 0.14, H - (zf[1] if floors > 1 else 0) - 0.4), TRIM)
                W.box(bm, s, 0.1, H - 0.75, (0.66, 0.2, 0.35), TRIM)                              # kapitel
        if sp.get("fins"):
            m = 0.0
            while m <= L + 1e-3:
                W.box(bm, min(m, L), 0.18, zf[1] if floors > 1 else 0, (0.22, 0.36, H - (zf[1] if floors > 1 else 0)), PLAS_W)
                m += sp["bay"]
    if sp["belt"] and floors > 1:
        W.box(bm, L / 2, 0.08, zf[1] - 0.22, (L + 0.12, 0.16 if lod else 0.18, 0.24), TRIM)
        if sp["style"] == "stalin" and floors > 3:
            W.box(bm, L / 2, 0.08, zf[-1] - 0.2, (L + 0.12, 0.16, 0.2), TRIM)
    if sp["cornice"] >= 1:
        W.box(bm, L / 2, 0.1, H - 0.35, (L + 0.2, 0.2, 0.22), TRIM)
    if sp["cornice"] >= 2 and lod == 0:
        W.box(bm, L / 2, 0.25, H - 0.13, (L + 0.5, 0.5, 0.16), TRIM)
    if sp["cornice"] >= 3 and lod == 0:
        W.box(bm, L / 2, 0.38, H + 0.03, (L + 0.76, 0.76, 0.12), TRIM)
    if sp["dentils"] and lod == 0:
        m = 0.2
        while m < L - 0.1:
            W.box(bm, m, 0.12, H - 0.62, (0.13, 0.22, 0.2), TRIM)
            m += 0.34


def _parapet(bm, W, sp, lod, H, hidden, wall, R):
    L = W.L
    kind = sp["parapet"] if not hidden else "solid"
    ph = sp["par_h"]
    top0 = H + (0.15 if sp["cornice"] >= 3 else 0.0)
    if kind == "low" or lod == 2:
        W.box(bm, L / 2, -0.12, H, (L, 0.24, 0.4 if kind == "low" else ph), wall)
    elif kind == "solid":
        W.box(bm, L / 2, -0.15, H, (L, 0.3, ph), wall)
        if lod == 0:
            W.box(bm, L / 2, -0.12, H + ph, (L + 0.1, 0.4, 0.08), TRIM)
    elif kind == "balustrade":
        W.box(bm, L / 2, -0.1, top0, (L, 0.3, 0.18), TRIM)                 # plintus
        W.box(bm, L / 2, -0.1, top0 + ph - 0.14, (L + 0.06, 0.34, 0.14), TRIM)  # tutacaq
        if lod == 0:
            s = 0.0
            while s <= L + 1e-3:
                W.box(bm, min(s, L), -0.1, top0, (0.36, 0.36, ph), TRIM)  # postament
                s += 2.4
            s = 0.25
            while s < L - 0.1:
                if s % 2.4 > 0.25:
                    W.box(bm, s, -0.1, top0 + 0.18, (0.11, 0.11, ph - 0.32), TRIM)
                s += 0.28
        else:
            W.box(bm, L / 2, -0.1, top0 + 0.18, (L, 0.2, ph - 0.32), TRIM)
    elif kind == "merlon":                                           # mavritaniya dişli parapeti
        W.box(bm, L / 2, -0.12, H, (L, 0.32, 0.35), wall)
        if lod == 0:
            m = 0.0
            while m < L - 0.5:
                W.box(bm, m + 0.35, -0.12, H + 0.35, (0.5, 0.3, ph - 0.35), wall)
                W.box(bm, m + 0.35, -0.12, H + ph, (0.3, 0.28, 0.22), TRIM)
                m += 1.05
        else:
            W.box(bm, L / 2, -0.12, H + 0.35, (L, 0.3, ph - 0.35), wall)


def _corner_dome(bm, a, b, c, H, sp, lod, wall, small=False):
    """Küncdə qabarıq qüllə + günbəz (neft bumu/mavritaniya Bakısına xas)."""
    e1 = (b - a).normalized(); e2 = (c - b).normalized()
    bis = (e2 - e1)
    if bis.length < 1e-3:
        return
    bis.normalize()                                     # içəri doğru bisektor
    r = 0.9 if small else 1.5
    q = b + bis * (r * 0.55)
    z0 = 0.0 if small else max(0.0, H - (H * 0.45))
    seg = 8 if lod == 0 else 6
    th = H + (1.6 if small else 2.4)
    add_cyl(bm, r, r, th - z0, loc=(q.x, q.y, z0), seg=seg, mat=wall)            # add_cyl: loc = alt
    add_cyl(bm, r + 0.15, r + 0.15, 0.25, loc=(q.x, q.y, th - 0.25), seg=seg, mat=TRIM)
    if lod <= 1:
        K.add_dome(bm, Vector((q.x, q.y, th)), r * 0.95, 1.25 if not small else 1.4, 12 if lod == 0 else 8, 5 if lod == 0 else 3, ROOF if small else RUST)
        if lod == 0:
            add_cyl(bm, 0.05, 0.02, 1.0, loc=(q.x, q.y, th + r * 0.95 * (1.4 if small else 1.25) - 0.05), seg=6, mat=IRON)


def portal_span(L, sp):
    pw = min(9.0 if sp.get("portal_kind", "moorish") == "moorish" else 8.0, L * 0.34)
    return (L / 2 - pw / 2, L / 2 + pw / 2)


def _portal(bm, W, sp, lod, H, zf, wall):
    """Çıxıntılı portal: iki dayaq + dərin sivri tağlı keçid (qapı içəridə), üstdə qurşaq.
    moorish: yanlarda minarəvari qüllələr, dişlər, kiçik günbəz (vağzal, muzey);
    pishtaq: düzbucaqlı çərçivə, tağın başında muqərnəs hissi (karvansara)."""
    L = W.L
    kind = sp.get("portal_kind", "moorish")
    s0, s1 = portal_span(L, sp)
    pw = s1 - s0; c = L / 2
    ph = H + (3.0 if kind == "moorish" else 0.7)
    dep = 1.25
    ow = pw * (0.46 if kind == "moorish" else 0.5)
    o0, o1 = c - ow / 2, c + ow / 2
    zs = min(ph * 0.52, 5.5 if kind == "pishtaq" else 7.0)
    W.box(bm, (s0 + o0) / 2, dep / 2, 0, (o0 - s0, dep, ph), wall)                 # sol dayaq
    W.box(bm, (o1 + s1) / 2, dep / 2, 0, (s1 - o1, dep, ph), wall)                 # sağ dayaq
    pa = W.p(s0, dep, 0); pb = W.p(s1, dep, 0)
    P = K.Wall(Vector((pa.x, pa.y)), Vector((pb.x, pb.y)))
    akind = "round" if kind == "moorish" else "pointed"
    top = _opening(P, bm, o0 - s0, o1 - s0, 0.0, zs, akind, ph, wall, WOOD, TRIM, dep - 0.06, min(lod, 1),
                   ring=(0.35 if lod == 0 else 0.0))
    if kind == "moorish" and lod <= 1 and top + 2.4 < ph - 0.5:                # tağın üstündə dairəvi pəncərə (oculus)
        oz = top + 1.3
        P.cyl(bm, c - s0, 0.0, oz, 1.0, 0.18, 16 if lod == 0 else 10, TRIM, axis='Y')
        P.cyl(bm, c - s0, 0.1, oz, 0.75, 0.04, 16 if lod == 0 else 10, GLASS, axis='Y')
    _face(bm, [W.p(o0, 0, ph), W.p(o1, 0, ph), W.p(o1, dep, ph), W.p(o0, dep, ph)], Vector((0, 0, 1)), wall)   # üst qapaq
    W.box(bm, c, dep / 2 + 0.05, ph - 0.45, (pw + 0.2, dep + 0.1, 0.45), TRIM)    # üst qurşaq
    if lod == 0:
        for sgn in (-1, 1):                                                         # alfiz: tağı əhatə edən çərçivə
            P.box(bm, 0.22 if sgn < 0 else pw - 0.22, 0.03, 0.0, (0.26, 0.06, ph - 0.45), TRIM)
        if top + 0.7 < ph - 0.45:
            P.box(bm, pw / 2, 0.03, top + 0.35, (pw - 0.2, 0.06, 0.26), TRIM)
        if kind == "pishtaq":                                                       # muqərnəs: tağın başında pilləli daşlar
            for row in range(3):
                zz = zs + K.arch_rise(ow, "pointed") * (0.25 + row * 0.22)
                half = ow / 2 * (0.8 - row * 0.25)
                m = -half
                while m <= half + 1e-3:
                    P.box(bm, c - s0 + m, -0.35 - row * 0.12, zz, (0.22, 0.3, 0.22), TRIM)
                    m += 0.32
    if kind == "moorish":
        for sgn in (-1, 1):                                                         # yan qüllələr (minarəvari)
            s = c + sgn * (pw / 2 - 0.35)
            q = W.p(s, dep, 0)
            add_cyl(bm, 0.5, 0.5, ph + 2.2, loc=(q.x, q.y, 0.0), seg=8 if lod == 0 else 6, mat=wall)
            if lod <= 1:
                add_cyl(bm, 0.62, 0.62, 0.3, loc=(q.x, q.y, ph + 1.0), seg=8, mat=TRIM)
                K.add_dome(bm, Vector((q.x, q.y, ph + 2.2)), 0.55, 1.6, 8, 3, ROOF)
        if lod == 0:
            m = 0.3
            while m < pw - 0.3:                                                     # portal üstü dişlər
                W.box(bm, c - pw / 2 + m, dep / 2, ph, (0.45, dep - 0.1, 0.7), wall)
                m += 0.95
            q = W.p(c, dep * 0.4, 0)
            add_cyl(bm, 1.5, 1.5, 0.4, loc=(q.x, q.y, ph), seg=12, mat=TRIM)
            K.add_dome(bm, Vector((q.x, q.y, ph + 0.4)), 1.4, 1.2, 12, 5, ROOF)


def _minaret(bm, pts, H, lod, wall, is_hidden):
    """Minarə: binanın görünən qabarıq küncündə; gövdə, şərəfə (balkon), yuxarı gövdə, konus papaq."""
    n = len(pts)
    best = None
    for i in range(n):
        a, b, c = pts[i - 1], pts[i], pts[(i + 1) % n]
        e1, e2 = (b - a), (c - b)
        if e1.length < 3 or e2.length < 3:
            continue
        e1.normalize(); e2.normalize()
        if e1.x * e2.y - e1.y * e2.x <= 0.3:
            continue
        out = b + (Vector((e1.y, -e1.x)) + Vector((e2.y, -e2.x))) * 1.5
        if is_hidden and is_hidden(out):
            continue
        score = b.y                                            # şimala ən yaxın künc (küçə tərəfi adətən)
        if best is None or score > best[0]:
            best = (score, b + (e2 - e1).normalized() * 1.8)
    if best is None:
        return
    q = best[1]
    seg = (14, 10, 6)[lod]
    mh = H + 15.0
    add_cyl(bm, 1.3, 1.15, mh, loc=(q.x, q.y, 0.0), seg=seg, mat=wall)
    add_cyl(bm, 1.75, 1.75, 0.4, loc=(q.x, q.y, mh - 3.4), seg=seg, mat=TRIM)
    if lod == 0:
        for k in range(16):                                    # şərəfə məhəccəri
            a_ = k / 16 * math.tau
            add_box(bm, (0.12, 0.12, 0.9), loc=(q.x + math.cos(a_) * 1.65, q.y + math.sin(a_) * 1.65, mh - 3.0), mat=TRIM)
    add_cyl(bm, 0.95, 0.9, 2.8, loc=(q.x, q.y, mh), seg=seg, mat=wall)
    add_cyl(bm, 1.05, 0.06, 2.6, loc=(q.x, q.y, mh + 2.8), seg=seg, mat=ROOF)


def _domes(bm, pts, H, lod, R):
    """Hamam damı: poliqonun içində şəbəkə ilə kiçik günbəzlər (barabanla), təpədə işıq dəliyi."""
    xs = [p.x for p in pts]; ys = [p.y for p in pts]
    step = 4.6
    y = min(ys) + 2.4
    placed = 0
    while y < max(ys) - 2.0:
        x = min(xs) + 2.4
        while x < max(xs) - 2.0:
            q = Vector((x, y))
            if _pip(q, pts) and _edge_dist(q, pts) > 1.9:
                r = R.uniform(1.4, 1.9) if placed else 2.2
                add_cyl(bm, r + 0.15, r + 0.15, 0.45, loc=(q.x, q.y, H), seg=12 if lod == 0 else 8, mat=TRIM)
                if lod <= 1:
                    K.add_dome(bm, Vector((q.x, q.y, H + 0.45)), r, 0.75, 12 if lod == 0 else 8, 4 if lod == 0 else 2, LIME_W)
                    if lod == 0:
                        add_cyl(bm, 0.25, 0.25, 0.3, loc=(q.x, q.y, H + 0.45 + r * 0.72), seg=6, mat=GLASS)
                placed += 1
            x += step
        y += step
    return placed


def _pip(p, poly):
    ins = False
    for i in range(len(poly)):
        a, b = poly[i], poly[i - 1]
        if (a.y > p.y) != (b.y > p.y) and p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y + 1e-12) + a.x:
            ins = not ins
    return ins


def _edge_dist(p, poly):
    best = 1e9
    for i in range(len(poly)):
        a, b = poly[i - 1], poly[i]; d = b - a; L2 = d.length_squared or 1e-9
        t = max(0.0, min(1.0, (p - a).dot(d) / L2)); best = min(best, (a + d * t - p).length)
    return best


def _roof_clutter(bm, pts, H, sp, R, lod):
    if lod != 0 or R.random() > sp.get("clutter", 0):
        return
    cen = sum(pts, Vector((0.0, 0.0))) / len(pts)
    for k in range(R.randint(1, 3)):
        q = cen + Vector((R.uniform(-2.5, 2.5), R.uniform(-2.5, 2.5)))
        r_ = R.random()
        if r_ < 0.4:                                                   # su çəni
            add_cyl(bm, 0.55, 0.55, 1.1, loc=(q.x, q.y, H + 0.25), seg=10, mat=STEEL)
            for dx, dy in ((-0.4, -0.4), (0.4, -0.4), (-0.4, 0.4), (0.4, 0.4)):
                add_box(bm, (0.06, 0.06, 0.25), loc=(q.x + dx, q.y + dy, H), mat=IRON)
        elif r_ < 0.65:                                                # kondisioner
            add_box(bm, (0.9, 0.4, 0.7), loc=(q.x, q.y, H), rot_z=R.uniform(0, 3.14), mat=STEEL)
        elif r_ < 0.85:                                                # antena
            add_cyl(bm, 0.03, 0.02, 2.4, loc=(q.x, q.y, H), seg=5, mat=IRON)
            add_box(bm, (1.0, 0.04, 0.04), loc=(q.x, q.y, H + 1.9), mat=IRON)
        else:                                                          # pilləkən çıxışı
            add_box(bm, (2.2, 2.2, 2.4), loc=(q.x, q.y, H), rot_z=R.uniform(0, 3.14), mat=sp["wall"])
    if sp.get("roof_box"):
        add_box(bm, (4.0, 3.0, 2.6), loc=(cen.x, cen.y, H), mat=CONC if sp["style"] == "panel" else PLAS_W)


# ---------------------------------------------------------------------------------------------- bina
WALL_T = 0.45                 # içəri girilən binada xarici divarın qalınlığı (otaq divarı bu qədər içəridə)
INTERIORS = []                # qurulan otaqlar: xəritə qurucusu işıq markeri qoyur
INTERIOR_STYLES = ("oldtown", "oilboom", "stalin", "khrush", "khan")


def _inset(pts, d):
    """CCW çoxbucağı içəri d qədər sıxır (miter); çox iti künclərdə məhdudlaşdırılır."""
    n = len(pts); out = []
    for i in range(n):
        a, b, c = pts[i - 1], pts[i], pts[(i + 1) % n]
        e1 = (b - a).normalized(); e2 = (c - b).normalized()
        n1 = Vector((-e1.y, e1.x)); n2 = Vector((-e2.y, e2.x))
        m = n1 + n2
        if m.length < 1e-4:
            m = n1
        m.normalize()
        k = max(0.35, m.dot(n1))
        out.append(b + m * (d / k))
    return out


def route_pos(c, route):
    """(məsafə, qövs mövqeyi) - nöqtənin marşrut xəttinə ən yaxın yeri."""
    best = (1e9, 0.0); acc = 0.0
    for i in range(1, len(route)):
        a, b = route[i - 1], route[i]; d = b - a; L = d.length
        if L < 1e-6:
            continue
        t = max(0.0, min(1.0, (c - a).dot(d) / (L * L)))
        dd = (a + d * t - c).length
        if dd < best[0]:
            best = (dd, acc + L * t)
        acc += L
    return best


def choose_interiors(cands, route, n=4, spacing=45.0, max_dist=16.0):
    """cands: [(açar, mərkəz, üslub, sahə)] - marşruta yaxın, bir-birindən aralı N bina (klassik kimi içəri girilən otaqlar)."""
    scored = []
    for key, c, style, area in cands:
        if style not in INTERIOR_STYLES or not (30.0 <= area <= 420.0):
            continue
        d, s_ = route_pos(c, route)
        if d <= max_dist:
            scored.append((d, s_, key))
    scored.sort()
    chosen = []
    for d, s_, key in scored:
        if all(abs(s_ - s2) >= spacing for s2, _ in chosen):
            chosen.append((s_, key))
        if len(chosen) >= n:
            break
    return {k for _, k in chosen}


def _interior(bm, pts, door, H_room, lod, R, idx):
    """Birinci mərtəbədə otaq: içəri divarlar (qapı yerində boşluq), döşəmə, tavan, LOD0-da mebel; LOD1-də kolliziya üçün eyni divarlar."""
    inner = _inset(pts, WALL_T)
    n = len(inner)
    cen = sum(inner, Vector((0.0, 0.0))) / n
    p0, p1, dtop = door
    dmid = Vector(((p0.x + p1.x) / 2, (p0.y + p1.y) / 2))
    door_top = min(dtop, H_room - 0.1)
    # qapının düşdüyü içəri divar: qapı mərkəzinə ən yaxın kənar
    di = min(range(n), key=lambda i: _seg_dist(dmid, inner[i], inner[(i + 1) % n]))
    for i in range(n):
        a, b = inner[i], inner[(i + 1) % n]
        L = (b - a).length
        if L < 0.05:
            continue
        t = (b - a) / L
        inward = Vector((-t.y, t.x, 0))
        def q(s_, z):
            v = a + t * s_
            return Vector((v.x, v.y, z))
        def quad(s0, s1, z0, z1, mat):
            if s1 - s0 > 1e-3 and z1 - z0 > 1e-3:
                _face(bm, [q(s0, z0), q(s1, z0), q(s1, z1), q(s0, z1)], inward, mat)
        if i == di:
            g0 = max(0.0, min(L, (Vector((p0.x, p0.y)) - a).dot(t)))
            g1 = max(0.0, min(L, (Vector((p1.x, p1.y)) - a).dot(t)))
            g0, g1 = min(g0, g1), max(g0, g1)
            quad(0, g0, 0, H_room, PLAS_C); quad(g1, L, 0, H_room, PLAS_C); quad(g0, g1, door_top, H_room, PLAS_C)
        else:
            quad(0, L, 0, H_room, PLAS_C)
            if lod == 0:                                                  # süpürgəlik
                quad(0, L, 0, 0.12, WOODP)
    # qapı tunelinin döşəməsi (xarici divardan otağa)
    a_, b_ = inner[di], inner[(di + 1) % n]
    tt = (b_ - a_).normalized(); inw_ = Vector((-tt.y, tt.x))
    q0, q1 = Vector((p0.x, p0.y)), Vector((p1.x, p1.y))
    _face(bm, [Vector((v.x, v.y, 0.03)) for v in (q0, q1, q1 + inw_ * (WALL_T + 0.02), q0 + inw_ * (WALL_T + 0.02))], Vector((0, 0, 1)), WOOD)
    # döşəmə (yuxarı baxır) və tavan (aşağı baxır)
    tris = tessellate_polygon([[Vector((p.x, p.y, 0)) for p in inner]])
    for tr in tris:
        _face(bm, [Vector((inner[k].x, inner[k].y, 0.03)) for k in tr], Vector((0, 0, 1)), WOOD)
        _face(bm, [Vector((inner[k].x, inner[k].y, H_room)) for k in tr], Vector((0, 0, -1)), PLAS_W)
    if lod > 1:
        return
    # mebel (LOD0 və LOD1 - kolliziya da olsun): arxa divar boyu rəf, ortada masa, yeşiklər; qapı yolu boş qalır
    far = max(range(n), key=lambda i: ((inner[i] + inner[(i + 1) % n]) / 2 - dmid).length)
    a, b = inner[far], inner[(far + 1) % n]
    L = (b - a).length
    if L > 1.6:
        t = (b - a) / L; inw = Vector((-t.y, t.x))
        mid = (a + b) / 2 + inw * 0.28
        ang = math.atan2(t.y, t.x)
        add_box(bm, (min(2.6, L - 0.8), 0.45, 1.9), loc=(mid.x, mid.y, 0.03), rot_z=ang, mat=WOOD)
    spots = []
    for _ in range(12):
        v = cen + Vector((R.uniform(-1, 1), R.uniform(-1, 1))) * 2.2
        if (v - dmid).length < 2.0 or not _pip(v, inner) or _edge_dist(v, inner) < 0.7:
            continue
        if any((v - u).length < 1.3 for u in spots):
            continue
        spots.append(v)
        if len(spots) >= 3:
            break
    for k, v in enumerate(spots):
        if k == 0:
            add_box(bm, (1.4, 0.8, 0.78), loc=(v.x, v.y, 0.03), rot_z=R.uniform(0, 3.14), mat=WOOD)          # masa
        elif k == 1:
            add_box(bm, (0.6, 0.6, 0.5), loc=(v.x, v.y, 0.03), rot_z=R.uniform(0, 3.14), mat=WOODP)          # yeşik
        else:
            add_box(bm, (0.9, 0.5, 0.95), loc=(v.x, v.y, 0.03), rot_z=R.uniform(0, 3.14), mat=STEEL)         # şkaf/soyuducu
    if lod == 0:
        INTERIORS.append(dict(idx=idx, center=(cen.x, cen.y), h=H_room, door=(dmid.x, dmid.y),
                              out=((dmid - cen).normalized().x, (dmid - cen).normalized().y)))


def _seg_dist(p, a, b):
    d = b - a; L2 = d.length_squared or 1e-9
    t = max(0.0, min(1.0, (p - a).dot(d) / L2))
    return (a + d * t - p).length


def build(pts, spec, idx, is_hidden=None, damage=0, name=None, detail="full", front_fn=None, interior=None):
    """interior: None və ya door_fn(nöqtə) -> bool - qapının çölü oyun sahəsindədirsə həmin divarda açıq qapı və otaq."""
    """pts: OSM konturu (Vector 2D). spec: make_spec() nəticəsi. Qaytarır: ([LOD0, LOD1, LOD2], divar hündürlüyü).
    detail="far": oyunçunun çata bilmədiyi fon binası - LOD0 sadələşdirilmiş (LOD1 həndəsəsi) qurulur."""
    pts = _ccw([Vector((p.x, p.y)) for p in pts])
    sp = spec
    floors = sp["floors"]
    door_wall = -1
    if interior is not None and detail == "full" and sp["style"] in INTERIOR_STYLES and sp.get("door", True):
        bestL = 0.0
        for i in range(len(pts)):
            a, b = pts[i], pts[(i + 1) % len(pts)]
            L = (b - a).length
            mid = (a + b) / 2
            out = Vector(((b - a).y, -(b - a).x)).normalized()
            if L < 4.5 or (is_hidden and is_hidden(mid + out * 1.0)) or not interior(mid + out * 2.5):
                continue
            if L > bestL:
                bestL = L; door_wall = i
        if door_wall >= 0:
            sp = dict(sp); sp["portal"] = False
            damage = min(damage, 1)
    collapse = damage >= 2 and floors >= 3
    wall_floors = floors - 1 if collapse else floors
    zf = [0.0] + [sp["gh"] + i * sp["fh"] for i in range(max(0, wall_floors - 1))]
    H = sp["gh"] + sp["fh"] * (wall_floors - 1) if wall_floors > 1 else sp["gh"]
    wall = sp["wall"]
    if damage >= 1 and wall in (LIME, LIME_W, LIME_G) and idx % 3 == 0:
        wall = LIME_R
    elif damage >= 1 and wall in (PLAS, PLAS_C, PLAS_O, PLAS_G) and idx % 3 == 0:
        wall = PLAS_R
    p_broken = (0.04, 0.5, 0.8)[min(damage, 2)]
    p_board = (0.0, 0.15, 0.22)[min(damage, 2)]
    n = len(pts)
    # portal üçün ən uzun görünən divar
    longest = -1
    if sp.get("portal"):                                   # portal: küçəyə baxan ən uzun görünən divar
        best = 0
        for i in range(n):
            a, b = pts[i], pts[(i + 1) % n]
            mid = (a + b) / 2
            out = Vector(((b - a).y, -(b - a).x)).normalized()
            if (b - a).length < 9.0 or (is_hidden and is_hidden(mid + out * 1.0)):
                continue
            score = (b - a).length * (3.0 if front_fn and (front_fn(mid + out * 3.0) or front_fn(mid + out * 6.0)) else 1.0)
            if score > best:
                best = score; longest = i
    objs = []
    lod_list = (0, 1, 2) if detail == "full" else (1, 2, 2)
    for lod in lod_list:
        R = random.Random(idx * 7919 + 17)
        bm = bmesh.new()
        for i in range(n):
            a, b = pts[i], pts[(i + 1) % n]
            if (b - a).length < 0.3:
                continue
            W = K.Wall(a, b)
            out = W.p(W.L / 2, 1.0, 0)
            hidden = is_hidden is not None and is_hidden(Vector((out.x, out.y)))
            sp2 = dict(sp)
            if i == longest and not hidden and W.L >= 9.0:
                sp2["portal_span"] = portal_span(W.L, sp)
            if i == door_wall:
                sp2["open_door"] = True
                if sp2.get("ground") not in ("house", "plain", "shops", "arcade", "blank"):
                    sp2["ground"] = "plain"
            _facade(bm, W, sp2, lod, R, H, zf, hidden, damage, wall, p_broken, p_board)
            if sp2.get("door_at") and lod < 2:
                H_room = (zf[1] - 0.3) if len(zf) > 1 else (H - 0.5)
                _interior(bm, pts, sp2["door_at"], max(2.6, H_room), lod, random.Random(idx * 101 + 3), idx)
            if collapse:
                s = 0.0
                while s < W.L - 0.2:
                    seg_ = min(W.L - s, R.uniform(0.9, 2.2) * (1.6 if lod == 1 else 1.0))
                    if R.random() > 0.3 and lod < 2:
                        rh = sp["fh"] * R.uniform(0.15, 1.0)
                        W.box(bm, s + seg_ * 0.5, -0.15, H, (seg_, 0.3, rh), wall)
                    s += seg_
            else:
                _parapet(bm, W, sp, lod, H, hidden, wall, R)
            if sp2.get("portal_span"):
                _portal(bm, W, sp, lod, H, zf, wall)
        _cap(bm, pts, H + 0.02, RUBBLE if collapse else ROOF)
        if not collapse:
            for i in range(n):                                         # künc qüllələri / günbəzlər
                a, b, c = pts[i - 1], pts[i], pts[(i + 1) % n]
                if (b - a).length < 4 or (c - b).length < 4:
                    continue
                e1 = (b - a).normalized(); e2 = (c - b).normalized()
                if e1.x * e2.y - e1.y * e2.x <= 0.35:                   # yalnız qabarıq künc
                    continue
                o1 = b + Vector((e1.y, -e1.x)) * 1.5; o2 = b + Vector((e2.y, -e2.x)) * 1.5
                if is_hidden and (is_hidden(o1) or is_hidden(o2)):
                    continue
                if sp.get("turrets"):
                    _corner_dome(bm, a, b, c, H, sp, lod, wall, small=True)
                elif sp.get("corner_dome", 0) and R.random() < sp["corner_dome"] and floors >= 3:
                    _corner_dome(bm, a, b, c, H, sp, lod, wall)
                    break                                              # bir künc kifayətdir
            _roof_clutter(bm, pts, H, sp, R, lod)
            if sp.get("domes"):
                _domes(bm, pts, H, lod, R)
            if sp.get("minaret"):
                _minaret(bm, pts, H, lod, wall, is_hidden)
        if lod == 0 and collapse:
            cen = sum(pts, Vector((0.0, 0.0))) / len(pts)
            for k in range(R.randint(4, 9)):
                q = cen + Vector((R.uniform(-2, 2), R.uniform(-2, 2)))
                add_box(bm, (R.uniform(0.6, 1.8), R.uniform(0.6, 1.8), R.uniform(0.2, 0.9)), loc=(q.x, q.y, H), rot_z=R.uniform(0, 3.14), mat=RUBBLE)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.001)
        ob = new_obj(f"{name or 'Bld'}_{idx}_LOD{len(objs)}", bm, FMATS)
        finalize(ob)
        objs.append(ob)
    return objs, H


def build_canopy(pts, idx, h=3.4, name="Canopy"):
    """Avtobus dayanağı / perron örtüyü (OSM building=roof, amenity=shelter): nazik dam + dirəklər, altından keçmək olur."""
    pts = _ccw([Vector((p.x, p.y)) for p in pts])
    n = len(pts)
    objs = []
    for lod in (0, 1, 2):
        bm = bmesh.new()
        _cap(bm, pts, h + 0.22, ROOF)
        vs = [bm.verts.new((p.x, p.y, h)) for p in pts]               # alt üz (aşağı baxır)
        for tri in tessellate_polygon([[Vector((p.x, p.y, 0.0)) for p in pts]]):
            v3 = [vs[k] for k in tri]
            if len(set(v3)) < 3:
                continue
            try:
                f = bm.faces.new(v3)
            except ValueError:
                continue
            f.normal_update()
            if f.normal.z > 0:
                f.normal_flip()
            f.material_index = STEEL
        for i in range(n):                                             # kənar zolaq
            a, b = pts[i], pts[(i + 1) % n]
            if (b - a).length < 0.05:
                continue
            W = K.Wall(a, b)
            W.rect(bm, 0, W.L, h, h + 0.22, STEEL)
            k = 0.4
            while k <= W.L - 0.4 + 1e-3:                               # dirəklər (0.45 m içəridə)
                q = W.p(k, -0.45, 0)
                add_cyl(bm, 0.09, 0.09, h, loc=(q.x, q.y, 0.0), seg=(8, 6, 4)[lod], mat=STEEL)
                k += 4.5 if W.L > 6 else max(0.5, W.L - 0.8)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.001)
        ob = new_obj(f"{name}_{idx}_LOD{lod}", bm, FMATS)
        finalize(ob)
        objs.append(ob)
    return objs

