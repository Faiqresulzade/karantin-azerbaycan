"""Bina detalları: fasad relyefi (sandrik, arxivolt, pilyastr, dişcik, konsol), dam xətti (məhəccər divar, kirəmit, baca, antena, çən),
   küçə təsərrüfatı (novdan, qaz borusu, kabel, sayğac, kondisioner, boşqab antena), qapılar, arxa fon evləri və Bakı silueti.
   Qayda: siluet verən iri hissə binanın öz obyektinə, xırda detal `Det_*` obyektinə düşür (zəif telefonda 30 m-dən sonra çəkilmir).
   Boru və qutular `finish()`-də, yəni bütün oyun nöqtələri (PLACES) məlum olandan sonra qoyulur - heç birini örtmür."""
import math, random, bpy
from mathutils import Vector as V
from kit import *
import play

T, BLK = "M_TownTrim", (0, 1, .2, 1)                                       # BLK: his kanalı tam - dəmir materialı qapqara görünür (ayrıca material və draw call lazım deyil)
FAC = []                                                                    # finish() üçün: fasadların siyahısı


# ================================================================ relyef
HOOD = [(0, 0), (.05, 0), (.07, .05), (.16, .1), (.17, .16), (0, .22)]


def hood(b, f, o, r, style="cornice", w=.2, brackets=True):
    """Pəncərənin üstü: tağlıda arxivolt halqası, düzdə sandrik (karniz + konsol), "pediment" - üçbucaq alınlıq."""
    u0, u1, sp, top = o['u'], o['u'] + o['w'], o['v'] + o['h'] - o.get('arch', 0), o['v'] + o['h']; col = (0, .32, 1, 0)
    if o.get('arch'):
        n = 10; c, ar, m = o['w'] / 2, o['arch'], (u0 + u1) / 2; q = w * 1.25; E = lambda i, d: (m - (c + d) * math.cos(math.pi * i / n), sp + (ar + d) * math.sin(math.pi * i / n))
        if o.get('point'):                                                  # sivri tağ: nöqtələr əyrinin özündən, normal boyu çıxır
            Z = [(o['w'] * (1 - math.cos(math.pi * i / n)) / 2) for i in range(n + 1)]; N = [(-1, 0)] + [(lambda t: (-t.y, t.x))(V((Z[i + 1] - Z[i - 1], arch_z(o, Z[i + 1]) - arch_z(o, Z[i - 1]))).normalized()) for i in range(1, n)] + [(1, 0)]; E = lambda i, d: (u0 + Z[i] + N[i][0] * d, arch_z(o, Z[i]) + N[i][1] * d * (1.12 if i == n // 2 else 1))
        pr = [(q, .03), (q + .01, .1), (q + .07, .125), (q + .1, .02)]
        for i in range(n):
            for (d0, y0), (d1, y1) in zip(pr, pr[1:]): b.poly([f.at(*E(i, d0), y0), f.at(*E(i + 1, d0), y0), f.at(*E(i + 1, d1), y1), f.at(*E(i, d1), y1)], T, col)
        for s, x in ((-1, u0 - q - .1), (1, u1 + q - .02)): rstone(b, f, x, sp - .16, x + .12, sp + .02, 0, .15, rnd=r)
        return
    z = top + .29; sweep(b, f, z, HOOD, u0=u0 - w - .12, u1=u1 + w + .12, step=9, rnd=r)
    if brackets:
        for x in (u0 - w + .0, u1 + w - .13): corbel(b, f, x, z, .13, .26, .13)
    if style == "pediment": m = (u0 + u1) / 2; a, c = u0 - w - .1, u1 + w + .1; fstone(b, f, [(a, z + .2), (c, z + .2), (m, z + .62)], 0, .06, rnd=r); [beam(b, f.at(p[0], p[1], .09), f.at(q[0], q[1], .09), .17, .07, T, col, r) for p, q in (((a, z + .22), (m, z + .66)), ((m, z + .66), (c, z + .22)))]
    if style == "segment":
        m, c = (u0 + u1) / 2, (u1 - u0) / 2 + w + .1; P = [(m - c * math.cos(math.pi * i / 8), z + .2 + .34 * math.sin(math.pi * i / 8)) for i in range(9)]; b.poly([f.at(*p, .05) for p in P][::-1], T, col)
        for p, q in zip(P, P[1:]): beam(b, f.at(*p, .09), f.at(*q, .09), .17, .07, T, col, r)


def corbel(b, f, u, v, w, h, d, mat=T, col=(0, .4, 1, 0)):
    """Konsol: aşağıdan yuxarı açılan S profilli dayaq. (u, v) sol yuxarı künc."""
    P = [(0, -h), (.04, -h), (d * .38, -h * .62), (d * .62, -h * .4), (d, -h * .24), (d, 0)]
    for (o0, z0), (o1, z1) in zip(P, P[1:]): b.poly([f.at(u, v + z0, o0), f.at(u + w, v + z0, o0), f.at(u + w, v + z1, o1), f.at(u, v + z1, o1)], mat, col)
    q = P + [(0, 0)]; b.poly([f.at(u, v + z, o) for o, z in q], mat, col); b.poly([f.at(u + w, v + z, o) for o, z in q][::-1], mat, col)


def apron(b, f, o, r, w=.2, h=.42):
    """Pəncərə altı daş lövhə, ortasında oyma romb."""
    u0, u1, v = o['u'] - w * .4, o['u'] + o['w'] + w * .4, o['v'] - .15; m = (u0 + u1) / 2; rstone(b, f, u0, v - h, u1, v, 0, .045, rnd=r, ch=.03); q = h * .3; c = v - h / 2; fstone(b, f, [(m - q, c), (m, c - q), (m + q, c), (m, c + q)], .02, .085, rnd=r, ch=.03)


def pilaster(b, f, u, v0, v1, r, w=.36):
    """Yastı sütun: altlıq, gövdə, başlıq."""
    bar(b, f, u - w / 2, v0 + .2, u + w / 2, v1 - .24, -.02, .07, T, (0, .35, 1, 0), "lr"); rstone(b, f, u - w / 2 - .05, v0, u + w / 2 + .05, v0 + .2, 0, .11, rnd=r); rstone(b, f, u - w / 2 - .03, v1 - .24, u + w / 2 + .03, v1 - .13, 0, .1, rnd=r); rstone(b, f, u - w / 2 - .08, v1 - .13, u + w / 2 + .08, v1, 0, .14, rnd=r)


def dentils(b, f, v, u0=0.0, u1=None, step=.27, w=.13, h=.12, d=.13, miss=.05, rnd=random, top=None):
    """Karnizin altında diş sırası."""
    u1 = f.L if u1 is None else u1; n = max(1, int((u1 - u0) / step)); q = (u1 - u0) / n
    for i in range(n):
        u = u0 + q * (i + .5)
        if rnd.random() < miss or (top and top(u) < v + h + .3): continue
        bar(b, f, u - w / 2, v, u + w / 2, v + h, 0, d, T, (0, .3 + .2 * rnd.random(), 1, 0), "lrb")


def modillions(b, f, v, step=.85, w=.17, h=.34, d=.34, rnd=random, top=None):
    """İri karnizi saxlayan konsol sırası."""
    n = max(2, round(f.L / step))
    for i in range(n):
        u = f.L * (i + .5) / n
        if (top and top(u) < v + .3) or rnd.random() < .04: continue
        corbel(b, f, u - w / 2, v, w, h, d)


def niche(b, f, u, v, w, h, r, arch=.5, fill=T):
    """Kor tağça: divarı bölən taxça - içi tünd, kənarı profil halqalı."""
    o = dict(u=u - w / 2, w=w, v=v, h=h, arch=arch); n = 10; sp = v + h - arch; E = lambda i: (u - w / 2 * math.cos(math.pi * i / n), sp + arch * math.sin(math.pi * i / n)); b.poly([f.at(u - w / 2, v, .012), f.at(u + w / 2, v, .012)] + [f.at(*E(i), .012) for i in range(n + 1)][::-1], fill, (0, .85, .7, 0))
    hood(b, f, o, r, w=.02); [bar(b, f, x, v, x + .12, sp - .16, 0, .09, T, (0, .35, 1, 0), "lr") for x in (u - w / 2 - .12, u + w / 2)]; rstone(b, f, u - w / 2 - .2, v - .12, u + w / 2 + .2, v, 0, .13, rnd=r)


def star(b, f, u, v, R, r, y=.0):
    """Səkkizguşə ulduz qabartması: iki üst-üstə kvadrat, ortada düymə."""
    for k, (a, o) in enumerate(((0, .05), (math.pi / 4, .075))): fstone(b, f, [(u + R * math.cos(a + math.pi / 2 * i + math.pi / 4), v + R * math.sin(a + math.pi / 2 * i + math.pi / 4)) for i in range(4)], y, y + o, .03, rnd=r)
    fstone(b, f, [(u + R * .32 * math.cos(math.pi / 3 * i), v + R * .32 * math.sin(math.pi / 3 * i)) for i in range(6)], y + .05, y + .12, .03, rnd=r)


def alfiz(b, f, u, v, w, h, r, m=.42):
    """Mavritan pəncərəsinin düzbucaqlı çərçivəsi."""
    a, c, z0, z1 = u - w / 2 - m, u + w / 2 + m, v - .32, v + h + .5; [bar(b, f, *q, 0, .1, T, (0, .35, 1, 0)) for q in ((a, z0, a + .11, z1), (c - .11, z0, c, z1), (a, z1, c, z1 + .11), (a, z0 - .11, c, z0))]


def gable(b, f, u, H, w, h, r, mat=T):
    """Fasadın ortasında attik: pilləli alınlıq, dairəvi göz pəncərəsi."""
    c = u; q = w / 2; P = [(c - q, H), (c + q, H), (c + q, H + h * .45), (c + q * .72, H + h * .5), (c + q * .5, H + h * .86), (c + q * .18, H + h), (c - q * .18, H + h), (c - q * .5, H + h * .86), (c - q * .72, H + h * .5), (c - q, H + h * .45)]
    b.poly([f.at(*p, -.02) for p in P], mat, (.3, .45, 1, 0)); b.poly([f.at(*p, -.34) for p in P][::-1], mat, (.3, .5, 1, 0))
    for i in range(1, len(P) - 0):
        p, e = P[i], P[(i + 1) % len(P)]
        if i < len(P) - 1: b.poly([f.at(*p, .06), f.at(*p, -.4), f.at(*e, -.4), f.at(*e, .06)], T, (0, .5, 1, 0)); d = V((e[0] - p[0], e[1] - p[1])).normalized() * .09; b.poly([f.at(*p, .06), f.at(*e, .06), f.at(e[0] - d.y, e[1] + d.x, .06), f.at(p[0] - d.y, p[1] + d.x, .06)], T, (0, .4, 1, 0)); b.poly([f.at(p[0] - d.y, p[1] + d.x, .06), f.at(e[0] - d.y, e[1] + d.x, .06), f.at(e[0] - d.y, e[1] + d.x, -.02), f.at(p[0] - d.y, p[1] + d.x, -.02)], T, (0, .6, 1, 0))
    m = 12; z = H + h * .52; R = h * .17; C = lambda k, o: [f.at(c + k * math.cos(2 * math.pi * i / m), z + k * math.sin(2 * math.pi * i / m), o) for i in range(m)]; A, B, D = C(R * 1.5, .0), C(R * 1.35, .08), C(R, .02); b.poly(C(R, -.01), "M_TownPlasterIn", (.9, .6, .3, .9))
    for i in range(m): j = (i + 1) % m; b.poly([A[i], A[j], B[j], B[i]], T, (0, .4, 1, 0)); b.poly([B[i], B[j], D[j], D[i]], T, (0, .5, 1, 0))


def rustic(b, f, v0, v1, skip, r, h=.46):
    """Birinci mərtəbənin iri daş zolaqları: üfüqi çıxıntılar, açıqlıqlarda kəsilir. skip: (u0, u1, v0, v1)."""
    n = round((v1 - v0) / h)
    for k in range(n):
        z0, z1 = v0 + (v1 - v0) * k / n + .02, v0 + (v1 - v0) * (k + 1) / n - .02; a = .02
        for q in sorted([(c - .02, d + .02) for c, d, e, g in skip if e < z1 and g > z0]) + [(f.L - .02, 99)]:
            if q[0] - a > .25: rstone(b, f, a, z0, min(q[0], f.L - .02), z1, 0, .04, ch=.03, rnd=r, col=(0, .4 + .25 * (k == 0), 1, 0), mat=T)
            a = max(a, q[1])


# ================================================================ dam xətti
def parapet(b, f, H, r, h=.5, u0=0.0, u1=None, miss=.1, step=1.35, mat=T, body=None, lite=False):
    """Dam kənarında alçaq divar: üstü daş örtüklü, yer-yer sınıb töküldüyü üçün göydə düz xətt vermir."""
    u1 = f.L if u1 is None else u1; n = max(1, round((u1 - u0) / step)); w = (u1 - u0) / n; low = 0
    for i in range(n):
        a, c = u0 + w * i, u0 + w * (i + 1); low = low - 1 if low else (r.randint(1, 2) if r.random() < miss else 0); q = h * (r.uniform(.25, .6) if low else 1)
        bar(b, f, a, H - .02, c, H + q, -.3, -.02, body or mat, (0, .5, 1, 0), "lrt" if lite else "lrtk")
        if lite: bar(b, f, a, H + q, c, H + q + .12, -.36, .07, mat, (0, .4 + .2 * r.random(), 1, 0), "lrb")
        elif not low: rstone(b, f, a - .01, H + q, c + .01, H + q + .11, -.36, .06, rnd=r, ch=.02)
        elif r.random() < .7: block(b, f.at((a + c) / 2 + r.uniform(-.2, .2), H + q + .08, -.16), (r.uniform(.3, .5), .24, .2), f.rot + r.uniform(-.3, .3), T, .03, .02, r, (0, .7, 1, .1), (r.uniform(-.2, .2), 0))


def baluster(b, f, H, r, u0=0.0, u1=None, h=.85):
    """Daş sürahili məhəccər (Stalin dövrü evinin damı): dirəklər, qarınlı sütuncuqlar, üst daş."""
    u1 = f.L if u1 is None else u1; n = max(1, round((u1 - u0) / 3.2)); w = (u1 - u0) / n; bar(b, f, u0, H, u1, H + .16, -.3, .02, T, (0, .5, 1, 0), "t"); gone = r.randrange(n + 2)
    for i in range(n + 1): u = u0 + w * i; u = min(max(u, u0 + .18), u1 - .18); rstone(b, f, u - .18, H + .1, u + .18, H + h + .1, -.32, .05, rnd=r); rstone(b, f, u - .23, H + h + .1, u + .23, H + h + .2, -.36, .1, rnd=r)
    for i in range(n):
        a, c = u0 + w * i + .18, u0 + w * (i + 1) - .18
        if i == gone: continue
        bar(b, f, a, H + h - .1, c, H + h + .04, -.28, .02, T, (0, .4, 1, 0), "bt"); m = max(2, round((c - a) / .34))
        for k in range(m):
            if r.random() < .1: continue
            p = f.at(a + (c - a) * (k + .5) / m, 0, -.13); lathe5(b, p.x, p.y, H + .16, [(.07, 0), (.09, .16), (.045, .4), (.075, h - .26)], T)


def lathe5(b, x, y, z, prof, mat, n=5, col=(0, .4, 1, 0), cap=False):
    L = [[V((x + q * math.cos(2 * math.pi * i / n), y + q * math.sin(2 * math.pi * i / n), z + h)) for i in range(n)] for q, h in prof]
    for A, B in zip(L, L[1:]):
        for i in range(n): j = (i + 1) % n; b.poly([A[i], A[j], B[j], B[i]], mat, col)
    if cap: b.poly(L[-1], mat, col)


def tiles(b, f, H, r, u0=0.0, u1=None, over=.45, back=3.4, pitch=.42, ends=True, mat="M_TownRoof"):
    """Kirəmit dam: maili səth, küçəyə çıxan saçaq, altında tirlər və taxta, kənarda yarımdairə kirəmit ucları."""
    u1 = f.L if u1 is None else u1; g = (0, .4, 1, 0); z = lambda o: H + .04 + (over - o) * pitch; P = lambda u, o, d=0.0: f.at(u, z(o) + d, o); m = max(1, round((u1 - u0) / 4)); dp = [r.uniform(-.03, .02) for _ in range(m + 1)]
    for i in range(m):                                                      # səth bir az əyilib - köhnə dam
        a, c = u0 + (u1 - u0) * i / m, u0 + (u1 - u0) * (i + 1) / m; b.poly([P(a, over, dp[i]), P(c, over, dp[i + 1]), P(c, -back, dp[i] * 2), P(a, -back, dp[i] * 2)], mat, g, uv=[(a, 0), (c, 0), (c, over + back), (a, over + back)])
    b.poly([P(u0, over + .04, -.07), P(u0, -.1, -.07), P(u1, -.1, -.07), P(u1, over + .04, -.07)], "M_TownWood", (0, .7, 1, 0)); bar(b, f, u0, z(over) - .1, u1, z(over) + .012, over - .05, over, "M_TownWood", (0, .5, 1, 0), "b")
    for i in range(max(2, round((u1 - u0) / .62))): u = u0 + .1 + (u1 - u0 - .2) * i / max(1, round((u1 - u0) / .62) - 1); q = [P(u - .045, over - .08, -.19), P(u + .045, over - .08, -.19), P(u + .045, over - .08, -.07), P(u - .045, over - .08, -.07)]; b.poly(q, "M_TownWood", g); e = [P(u - .045, -.05, -.2), P(u + .045, -.05, -.2)]; b.poly([e[0], e[1], q[1], q[0]], "M_TownWood", g); b.poly([e[0], q[0], q[3], P(u - .045, -.05, -.07)], "M_TownWood", g); b.poly([q[1], e[1], P(u + .045, -.05, -.07), q[2]], "M_TownWood", g)
    for u, s in ((u0, -1), (u1, 1)): q = [P(u, 0, -.06), P(u, -back, -.06), f.at(u, H - .1, -back), f.at(u, H - .1, 0)]; b.poly(q, T, (.2, .5, 1, 0)); b.poly(q[::-1], T, (.2, .6, 1, 0))
    if not ends: return
    n = round((u1 - u0) / .25)
    for i in range(n):
        if r.random() < .06: continue
        u = u0 + (u1 - u0) * (i + .5) / n; j = r.uniform(-.015, .015); R = [(-.105, 0), (-.06, .062), (.06, .062), (.105, 0)]; A = [P(u + a, over + .035 + j, h) for a, h in R]; B = [P(u + a, over - .7, h + .012) for a, h in R]; b.poly(A[::-1], mat, (0, .55, 1, 0))
        for k in range(3): b.poly([A[k], A[k + 1], B[k + 1], B[k]], mat, (0, .3 + .3 * r.random(), 1, 0), uv=[(u + R[k][0], 0), (u + R[k + 1][0], 0), (u + R[k + 1][0], .7), (u + R[k][0], .7)])


def chimney(b, p, h, r, w=.6, d=.45, rot=0.0, mat="M_TownCore"):
    """Baca: daş gövdə, çıxıntılı başlıq, saxsı borular."""
    x, y, z = p; block(b, (x, y, z + h / 2), (w, d, h), rot, mat, .02, .015, r, (0, .5, 1, .15), skip=('-z',)); block(b, (x, y, z + h + .05), (w + .16, d + .16, .12), rot, T, .02, .01, r, (0, .5, 1, .3)); c, s = math.cos(rot), math.sin(rot)
    for k in (-1, 1): q = k * w * .24; lathe5(b, x + q * c, y + q * s, z + h + .1, [(.1, 0), (.085, .3), (.11, .36)], mat, 6, (0, .7, 1, .5), True)


def antenna(b, p, h, r, mat="M_TownIron"):
    """Köhnə televizor antenası: dirək, ox, köndələn çubuqlar, iki dartqı."""
    p = V(p); a = r.uniform(0, 6.3); d = V((math.cos(a), math.sin(a), 0)); s = V((-d.y, d.x, 0)); t = p + V((r.uniform(-.12, .12), r.uniform(-.12, .12), h)); tube(b, [p, t], .02, mat, 3)
    for z, L, n in ((-.08, 1.3, 6), (-.75, .7, 3)):
        c = t + V((0, 0, z)); tube(b, [c - d * L * .4, c + d * L * .6], .013, mat, 3)
        for i in range(n): q = c + d * L * (-.36 + .92 * i / max(1, n - 1)); l = .42 - .035 * i; tube(b, [q - s * l, q + s * l], .008, mat, 3)
    for k in (1, -1): tube(b, [t - V((0, 0, h * .3)), p + s * k * h * .45 + V((0, 0, -.05))], .005, mat, 3)


def dish(b, p, az, r, R=.42, mat=T, arm=.3, iron="M_TownIron"):
    """Boşqab antena: iki üzlü çökək disk, qol və başlıq."""
    p = V(p); d = V((math.cos(az) * .82, math.sin(az) * .82, .57)); s = V((-math.sin(az), math.cos(az), 0)); u = d.cross(s) * -1; u = u if u.z > 0 else -u; n = 10; c = p + d * .12
    A = [c + (s * math.cos(2 * math.pi * i / n) + u * math.sin(2 * math.pi * i / n)) * R + d * .09 for i in range(n)]
    for i in range(n): q = [c, A[i], A[(i + 1) % n]]; fl = (q[1] - q[0]).cross(q[2] - q[0]).dot(d) > 0; b.poly(q if fl else q[::-1], mat, (0, .35, 1, 0)); b.poly([x - d * .012 for x in (q[::-1] if fl else q)], mat, (0, .5, 1, 0))
    e = c + d * .42 - u * .1; tube(b, [c - u * R * .9 + d * .06, e], .011, iron, 3); block(b, e, (.07, .07, .1), az, iron, .01, 0, r); tube(b, [p + V((0, 0, .02)), p - V((math.cos(az) * arm, math.sin(az) * arm, .06))], .022, iron, 4)


def tank(b, x, y, z, r, q=.55, h=1.0, legs=.55, mat=T):
    """Damda su çəni: metal ayaqlar üstündə silindr, qapaq, boru."""
    for i in range(4): a = math.pi / 4 + i * math.pi / 2; c, s = math.cos(a) * q * .8, math.sin(a) * q * .8; beam(b, (x + c, y + s, z), (x + c, y + s, z + legs), .06, .06, mat, (0, .9, 1, .5), r)
    lathe5(b, x, y, z + legs, [(.02, 0), (q, 0), (q * 1.02, h * .5), (q, h), (q * .3, h + .16), (.02, h + .17)], mat, 10, (0, .5, 1, 0)); tube(b, [(x + q, y, z + legs + .1), (x + q + .12, y, z + legs + .1), (x + q + .12, y, z)], .025, mat, 4, (0, .9, 1, .5))


def cabin(b, f, u, H, r, w=2.6, d=2.2, h=2.2, back=1.4, mat=None, lit=False):
    """Damdakı otaq / pilləkən çıxışı: maili tənəkə dam, bir pəncərə."""
    g = Frame(f.at(u - w / 2, 0, -back)[:2], f.at(u + w / 2, 0, -back)[:2]); m = mat or T; o = dict(u=w * .32, w=.8, v=.8, h=.95)
    for a in ((g.at(0, 0), g.at(w, 0)), (g.at(w, 0), g.at(w, 0, -d)), (g.at(0, 0, -d), g.at(0, 0))): q = Frame(a[0][:2], a[1][:2]); b.poly([q.at(0, H), q.at(q.L, H), q.at(q.L, H + h), q.at(0, H + h)], m, (.35, .5, 1, 0))
    b.poly([g.at(o['u'], H + .8, .015), g.at(o['u'] + .8, H + .8, .015), g.at(o['u'] + .8, H + 1.75, .015), g.at(o['u'], H + 1.75, .015)], "M_TownGlassLit" if lit else "M_TownDark", (0, 0, 1, 0)); [bar(b, g, *e, 0, .05, T, sides="lrbt") for e in ((o['u'] - .08, H + .72, o['u'] + .88, H + .8), (o['u'] - .08, H + 1.75, o['u'] + .88, H + 1.85), (o['u'] + .37, H + .8, o['u'] + .43, H + 1.75))]
    b.poly([g.at(-.2, H + h, .25), g.at(w + .2, H + h, .25), g.at(w + .2, H + h + .3, -d), g.at(-.2, H + h + .3, -d)], "M_TownTar", (0, .5, 1, 0)); bar(b, g, -.2, H + h - .1, w + .2, H + h, .2, .25, T, (0, .5, 1, 0), "b")


def roofline(b, d, f, H, r, kind="parapet", n=None, top=None, body=None, u0=0.0, u1=None):
    """Damın kənarı + damın üstündəkilər. top verilirsə (dağılmış ev) yalnız salamat hissədə."""
    u1 = f.L if u1 is None else u1
    if top:
        U = [u0 + .5 * i for i in range(int((u1 - u0) / .5) + 1) if top(u0 + .5 * i) > H - .15]
        if not U: return
        u0, u1 = (U[0], U[-1]) if U[-1] - U[0] < len(U) * .55 else (U[0], next(u for u in U if u + .5 not in U and top(u + .5) <= H - .15))
        if u1 - u0 < 1: return
    back = 1.1
    if kind == "parapet": parapet(b, f, H, r, u0=u0, u1=u1, body=body)
    elif kind == "tiles": tiles(b, f, H, r, u0=u0, u1=u1)
    elif kind == "balustrade": baluster(b, f, H, r, u0=u0, u1=u1)
    z = lambda o: H + (.04 + (.45 - o) * .42 if kind == "tiles" else .02); n = max(1, round((u1 - u0) / 4.5)) if n is None else n; X = [u0 + (u1 - u0) * (i + r.uniform(.25, .75)) / n for i in range(n)]
    for i, u in enumerate(X):
        k = r.choice(("chimney", "antenna", "tank", "antenna", "chimney", "dish")); k = "chimney" if i == 0 and kind == "tiles" else k; k = "chimney" if k == "tank" and kind == "tiles" else k
        if k == "chimney": o = -r.uniform(.9, 1.6); p = f.at(u, z(o) - .15, o); chimney(b, p, r.uniform(1.1, 1.7), r, r.uniform(.55, .95), .45, f.rot, body or T)
        elif k == "antenna": o = -r.uniform(.4, 1.0); antenna(d, f.at(u, z(o), o), r.uniform(1.9, 3.0), r)
        elif k == "tank": p = f.at(u, 0, -1.3); tank(b, p.x, p.y, H, r, r.uniform(.5, .65), r.uniform(.8, 1.1))
        else: dish(d, f.at(u, z(-.2) + (.75 if kind != "tiles" else .3), -.15), f.rot - math.pi / 2 + r.uniform(-.7, .7), r)


# ================================================================ qapı
def door(b, f, o, r, kind=None, mat="M_TownPaint", inset=.3):
    """Küçə qapısı: qutu çərçivə, iki lay (oyma lövhəli / taxta / dəmir), tağda barmaqlıqlı işıqlıq, dəstək, dəmir ətək, kandar daşı."""
    kind = kind or r.choice(("panel", "panel", "iron")); u0, w, v0, ar = o['u'], o['w'], o['v'], o.get('arch', 0); u1 = u0 + w; h = o['h'] - ar; h = h if ar else h - .5; y = -inset; C = (0, .45, 1, 0); m = (u0 + u1) / 2; D = "M_TownIron" if kind == "iron" else mat
    for a, c, q in ((u0, u0 + .09, "r"), (u1 - .09, u1, "l")): bar(b, f, a, v0, c, v0 + h, y - .05, y + .07, mat, C, q)
    bar(b, f, u0, v0 + h - .05, u1, v0 + h + .06, y - .05, y + .08, mat, C, "bt"); top = v0 + h - .05
    for s, (a, c) in enumerate(((u0 + .09, m - .01), (m + .01, u1 - .09))):
        q = r.uniform(-.012, .012); b.poly([f.at(a, v0, y + q), f.at(c, v0, y + q), f.at(c, top, y + q), f.at(a, top, y + q)], D, (0, .5, 1, 0), uv=[(a, 0), (c, 0), (c, h), (a, h)])
        if kind == "iron":                                                  # qaynaq haşiyəsi və köndələn qabırğalar
            for z in (.12, .5, .88): bar(b, f, a, v0 + h * z - .025, c, v0 + h * z + .025, y, y + .03, D, (0, .3, 1, 0), "bt")
            for x in (a, c - .04): bar(b, f, x, v0, x + .04, top, y, y + .03, D, (0, .3, 1, 0), "lr")
        else:
            for z0, z1 in ((.16, .62), (.7, 1.28), (1.36, h - .14)):
                if z1 - z0 > .2: fstone(b, f, [(a + .07, v0 + z0), (c - .07, v0 + z0), (c - .07, v0 + z1), (a + .07, v0 + z1)], y + q - .01, y + q + .028, .035, mat, (0, .35, 1, 0), r, sides=())
            b.poly([f.at(a, v0, y + q + .004), f.at(c, v0, y + q + .004), f.at(c, v0 + .14, y + q + .004), f.at(a, v0 + .14, y + q + .004)], "M_TownIron", (0, .5, 1, 0))
    bar(b, f, m - .035, v0, m + .035, top, y, y + .045, D, C, "lr"); beam(b, f.at(m + .1, v0 + .98, y + .07), f.at(m + .1, v0 + 1.2, y + .07), .025, .03, "M_TownIron", (0, .1, 1, 0)); bar(b, f, m + .06, v0 + .94, m + .14, v0 + 1.24, y, y + .035, "M_TownIron", (0, .1, 1, 0))
    if ar:                                                                  # işıqlıq
        c = w / 2; n = 8; E = lambda t, k: (m - c * k * math.cos(t), v0 + h + ar * k * math.sin(t)); b.poly([f.at(*E(math.pi * i / n, 1), y - .03) for i in range(n + 1)][::-1], "M_TownIron", BLK)
        for i in range(1, 7): t = math.pi * i / 7; tube(b, [f.at(*E(t, .22), y + .02), f.at(*E(t, .98), y + .02)], .012, n=3)
        for k in (.22, .6): tube(b, [f.at(*E(math.pi * i / 6, k), y + .02) for i in range(7)], .012, n=3)
    else: b.poly([f.at(u0, v0 + h, y - .03), f.at(u1, v0 + h, y - .03), f.at(u1, v0 + o['h'], y - .03), f.at(u0, v0 + o['h'], y - .03)], "M_TownIron", BLK); [bar(b, f, x - .02, v0 + h, x + .02, v0 + o['h'], y - .03, y + .02, mat, C, "lr") for x in (u0 + w / 3, u0 + 2 * w / 3)]


def step_stone(b, f, o, r):
    """Kandar: ayaqdan yeyilmiş daş pillə."""
    rstone(b, f, o['u'] - .1, -.12, o['u'] + o['w'] + .1, .1, -.45, .2, ch=.03, rnd=r, col=(0, .6, 1, 0))


# ================================================================ küçə təsərrüfatı
def clips(b, f, u, v, y): bar(b, f, u - .055, v - .02, u + .055, v + .02, -.02, y + .05, "M_TownIron", (0, .4, 1, 0))


def drain(b, f, u, H, r, foot=.15):
    """Novdan: karnizin altında qıf, divar boyu boru, aşağıda dirsək; yer-yer əyilib."""
    y = .11; q = r.uniform(-.05, .05); P = [(u, H - .3, .36), (u, H - .62, y), (u + q, H * .5, y), (u, .42, y), (u, foot, .3)]
    tube(b, [f.at(*p) for p in P], .052, "M_TownIron", 6, (0, .45, 1, 0)); p = f.at(u, 0, .36); lathe5(b, p.x, p.y, H - .34, [(.055, 0), (.14, .2), (.14, .28)], "M_TownIron", 6, (0, .4, 1, 0)); [clips(b, f, u + q * (1 - abs(z / H - .5) * 2), z, y) for z in (H * .28, H * .5, H * .78)]


def wires(b, f, u0, u1, v, r, n=2):
    """Divar boyu sallanan kabellər, çini izolyatorlu qarmaqlar."""
    m = max(1, round((u1 - u0) / 2.1)); w = (u1 - u0) / m
    for i in range(m + 1): u = u0 + w * i; bar(b, f, u - .025, v - .05, u + .025, v + .03, -.02, .1, "M_TownIron", (0, .4, 1, 0))
    for k in range(n):
        s = .05 + .05 * k; z = v + .02 - .05 * k; P = []
        for i in range(m): e = s * r.uniform(.6, 1.6); P += [f.at(u0 + w * i, z, .08 + .02 * k), f.at(u0 + w * (i + .33), z - e, .075 + .02 * k), f.at(u0 + w * (i + .67), z - e, .075 + .02 * k)]
        tube(b, P + [f.at(u1, z, .08 + .02 * k)], .009 + .004 * (k == 0), "M_TownIron", 3)


def gas(b, f, u0, u1, blocked, v0, v1, r):
    """Sarı qaz borusu: Bakı məhəllələrinin nişanı - divar boyu gedir, qapı və lövhənin üstündən П şəklində aşır."""
    y = .13; P = [(u0, v0)]
    for a, c in blocked:
        if c <= u0 + .2 or a >= u1 - .2: continue
        a, c = max(a, u0 + .1), min(c, u1 - .1); P += [(a, v0), (a, v1), (c, v1), (c, v0)] if a > P[-1][0] + .15 or P[-1][1] == v0 else []
    P.append((u1, v0)); q = [P[0]] + [p for a, p in zip(P, P[1:]) if abs(p[0] - a[0]) + abs(p[1] - a[1]) > .03]; Y = "M_TownYellow"
    for (a, c), (e, g) in zip(q, q[1:]): beam(b, f.at(a, c, y), f.at(e, g, y), .055, .055, Y, (0, .3, 1, 0), r)
    for a in (q[0], q[-1]): beam(b, f.at(*a, y + .03), f.at(*a, -.05), .055, .055, Y, (0, .3, 1, 0), r)      # ucu divara girir
    for a, c in q[1:-1]: block(b, f.at(a, c, y), (.075, .075, .075), f.rot, Y, .02, 0, r)
    x = u0 + .8
    while x < u1:
        if not any(a - .15 < x < c + .15 for a, c in blocked): clips(b, f, x, v0, y)
        x += 2.4


def meter(b, f, u, v, r):
    """Sayğac / paylayıcı qutu: dəmir qapaq, yuxarı gedən iki boru."""
    w, h = r.uniform(.34, .46), r.uniform(.46, .62); rstone(b, f, u - w / 2, v, u + w / 2, v + h, 0, .17, ch=.012, mat="M_TownIron", col=(0, .1, 1, 0), rnd=r); bar(b, f, u + w * .22, v + h * .42, u + w * .3, v + h * .58, .16, .19, "M_TownIron"); [tube(b, [f.at(u + s, v + h, .06), f.at(u + s, v + h + r.uniform(.5, 1.1), .05)], .018, "M_TownIron", 4) for s in (-.08, .06)]


def aircon(b, f, u, v, r):
    """Kondisionerin xarici bloku: ağ qutu, ventilyator halqası, dayaq, axan su izi."""
    W = T; rstone(b, f, u - .41, v, u + .41, v + .56, .06, .36, ch=.015, mat=W, rnd=r, col=(0, .08, 1, 0)); n = 10; c = f.at(u - .1, v + .28, .366); C = lambda q, o: [c + f.d * math.cos(2 * math.pi * i / n) * q + V((0, 0, math.sin(2 * math.pi * i / n) * q)) + f.n * o for i in range(n)]
    b.poly(C(.22, 0), "M_TownIron", BLK); [beam(b, c + f.n * .012 + f.d * .21 * math.cos(a) + V((0, 0, .21 * math.sin(a))), c + f.n * .012 - f.d * .21 * math.cos(a) - V((0, 0, .21 * math.sin(a))), .01, .012, W) for a in (0, 1.05, 2.1)]
    for s in (-.28, .28): beam(b, f.at(u + s, v - .03, 0), f.at(u + s, v - .03, .36), .035, .035, "M_TownIron"); beam(b, f.at(u + s, v - .28, .01), f.at(u + s, v - .05, .3), .025, .025, "M_TownIron")
    tube(b, [f.at(u + .41, v + .12, .2), f.at(u + .52, v + .02, .06), f.at(u + .52, v - .7, .04)], .016, "M_TownIron", 3)


def laundry(b, p, q, r, sag=.25):
    """İki divar arasında paltar ipi: köynək, şalvar, mələfə."""
    p, q = V(p), V(q); L = (q - p).length; cable(b, p, q, sag, .008, 8); d = (q - p).normalized(); f = Frame(p[:2], q[:2], 0); x = .7
    S = dict(shirt=[(-.2, -.62), (.2, -.62), (.2, -.2), (.38, -.3), (.42, -.12), (.2, 0), (-.2, 0), (-.42, -.12), (-.38, -.3), (-.2, -.2)], pants=[(-.18, -.95), (-.04, -.95), (0, -.35), (.04, -.95), (.18, -.95), (.2, 0), (-.2, 0)], sheet=[(-.6, -1.0), (0, -1.06), (.6, -1.0), (.6, 0), (-.6, 0)], towel=[(-.22, -.7), (.22, -.7), (.22, 0), (-.22, 0)])
    while x < L - .7:
        k = r.choice(("shirt", "shirt", "pants", "sheet", "towel")); t = x / L; z = p.z + (q.z - p.z) * t - sag * 4 * t * (1 - t); m = r.choice(("M_TownSack", "M_TownSack", "M_TownCloth")); g = (0, r.uniform(.2, .7), 1, 0); a = r.uniform(-.1, .1); P = [f.at(x + u, z + v, a * v) for u, v in S[k]]; b.poly(P, m, g); b.poly([e - f.n * .01 for e in P][::-1], m, g); x += (1.5 if k == "sheet" else .85) + r.uniform(0, .7)


def pots(b, f, u0, u1, v, out, r):
    """Balkon / pəncərə altlığında dibçəklər: yaşıllıq kənddəki kimi dağınıq yarpaqlarla."""
    x = u0 + .15
    while x < u1 - .1:
        p = f.at(x, v, out); q = r.uniform(.07, .1); lathe5(b, p.x, p.y, p.z, [(q * .7, 0), (q, .15), (q * 1.12, .17)], "M_TownWood", 6)
        for _ in range(7): a = r.uniform(0, 6.3); l = r.uniform(.12, .26); e = p + V((math.cos(a) * l, math.sin(a) * l, .17 + r.uniform(.04, .28))); c = p + V((0, 0, .16)); s = V((-math.sin(a), math.cos(a), 0)) * .035; b.poly([c, (c + e) / 2 + s + V((0, 0, .05)), e, (c + e) / 2 - s + V((0, 0, .05))], "M_TownPaint", (0, .3, 1, 0)); b.poly([c, (c + e) / 2 - s + V((0, 0, .05)), e, (c + e) / 2 + s + V((0, 0, .05))], "M_TownPaint", (0, .3, 1, 0))
        x += r.uniform(.3, .75)


# ================================================================ ikinci keçid: fasad boyu təsərrüfat (bütün oyun nöqtələri məlumdur)
def reg(nm, f, H, d, occ=(), ups=(), belt=3.4, seed=0, base=0.0, pipes=1, run=True, yellow=None, u0=0.0, u1=None):
    """Fasadı finish() üçün qeyd edir. occ: yerdə tutulmuş (u0, u1, hündürlük), ups: yuxarı pəncərələr (u0, u1). d: Det_ buferi (finish() qurur)."""
    FAC.append(dict(nm=nm, f=f, H=H, d=d, occ=list(occ), ups=list(ups), belt=belt, r=random.Random(seed * 13 + 5), base=base, pipes=pipes, run=run, yellow=yellow, u0=u0, u1=f.L if u1 is None else u1))


def near_places(f):
    """Fasadın üstündəki oyun nöqtələri (u aralıqları): enli əşyanın ətrafı daha geniş boş qalır."""
    q = []
    for n, p in play.PLACES.items():
        if n.startswith("Trap_"): continue
        e = V((p[0], p[1], 0)) - V((f.o.x, f.o.y, 0)); u, y = e.dot(f.d), e.dot(f.n)
        m = 1.0 if n.startswith(("I_Box", "I_Bench")) else .85 if n.startswith(("I_Wall", "I_Win", "I_Pap", "I_Reward", "LionHead")) else .66
        if -.5 < u < f.L + .5 and -.4 < y < .9: q.append((u - m, u + m))
    return q


def finish():
    """Novdan, qaz, kabel, qutu: boş yerlərə. Sonra bütün Det_ buferləri qurulur."""
    for e in FAC:
        f, r, d = e['f'], e['r'], e['d']; P = near_places(f); busy = [(a - .14, c + .14) for a, c, *_ in e['occ']] + P; free = lambda u, q=.12, B=(): e['u0'] + q < u < e['u1'] - q and not any(a - q < u < c + q for a, c in (*busy, *B))
        up = [(a - .42, c + .42) for a, c in e['ups']]; L = e['u1'] - e['u0']
        if e['pipes']:                                                      # novdan: künclərə yaxın, pəncərə və nöqtələrdən kənar
            X = [e['u0'] + .75, e['u1'] - .75] + [e['u0'] + L * k / 24 for k in range(1, 24)]; k = 0
            for u in X:
                if k >= e['pipes'] + (L > 14): break
                if free(u, .13, up) and all(abs(u - z) > 5 for z in e.get('dr', ())): drain(d, f, u, e['H'], r); e.setdefault('dr', []).append(u); busy.append((u - .1, u + .1)); k += 1
        if e['run']:
            z = e['belt'] + .36; wires(d, f, e['u0'] + .3, e['u1'] - .3, z, r, r.choice((2, 2, 3)))
        if e['yellow'] if e['yellow'] is not None else r.random() < .45:
            tall = sorted((a - .45, c + .45) for a, c, *h in e['occ'] if h and h[0] > 2.35); m = []
            for a, c in tall:
                if m and a < m[-1][1] + 1.9: m[-1] = (m[-1][0], max(c, m[-1][1]))
                else: m.append((a, c))
            if e['belt'] > 3.1: gas(d, f, e['u0'] + .55, e['u1'] - .55, m, 2.86, e['belt'] + .22, r)
        for _ in range(1 + (L > 12)):
            for _ in range(12):
                u = r.uniform(e['u0'] + .5, e['u1'] - .5)
                if free(u, .3): meter(d, f, u, r.uniform(1.25, 1.5), r); busy.append((u - .25, u + .25)); break
    for d in {id(e['d']): e['d'] for e in FAC}.values():
        if d.f: d.build()
    FAC.clear()


# ================================================================ arxa fon
def bg_wall(b, f, z0, z1, r, mat, lo=3.2, fh=3.3, cols=None, lit=.12, w=1.0, h=1.55, deep=.2, bays=2.6, plain=False):
    """Arxa evin divarı: həqiqi pəncərə çuxurları, altlıq, sandrik, çərçivə; `lo`-dan aşağısı (görünməyən) bütöv üzdür."""
    s = r.uniform(0, 7); g = lambda z: (clamp(.35 + .5 * r.random()), clamp(.35 + .4 * sstep(1.6, 0, z1 - z) + .15 * r.random()), 1, 0)
    def q(a, c, e, k, m=mat, o=0.0): b.poly([f.at(a, c, o), f.at(e, c, o), f.at(e, k, o), f.at(a, k, o)], m, [g(c), g(c), g(k), g(k)], uv=[(a + s, c), (e + s, c), (e + s, k), (a + s, k)])
    n = cols or max(1, round(f.L / bays)); rows = max(1, int((z1 - max(lo, z0) - .3) / fh))
    if plain or f.L < 2: q(0, z0, f.L, z1); return
    y = z1 - .75 - h; Y = [y - fh * k for k in range(rows) if y - fh * k > z0 + .4]; top = z1; X = [f.L * (i + .5) / n for i in range(n)]
    for k, v in enumerate(Y):
        q(0, v + h, f.L, top); top = v; a = 0.0
        for u in X:
            if not any(shown(f.at(u + s, v + e, .05), f.n) for s, e in ((0, h), (-w / 2, h * .6), (w / 2, h * .6))): continue
            q(a, v, u - w / 2, v + h); a = u + w / 2; u0, u1 = u - w / 2, u + w / 2; A = f.at; on = r.random() < lit; shut = r.random() < .16
            for p in ([A(u0, v, 0), A(u0, v, -deep), A(u0, v + h, -deep), A(u0, v + h, 0)], [A(u1, v, -deep), A(u1, v, 0), A(u1, v + h, 0), A(u1, v + h, -deep)], [A(u0, v + h, -deep), A(u1, v + h, -deep), A(u1, v + h, 0), A(u0, v + h, 0)]): b.poly(p, T, (0, .5, 1, 0))
            b.poly([A(u0, v, -deep), A(u1, v, -deep), A(u1, v + h, -deep), A(u0, v + h, -deep)], "M_TownGlassLit" if on else "M_TownDark", (0, 0, 1, 0))
            if shut and not on: q(u0, v, u1, v + h, T, -.05)
            else: bar(b, f, u - .035, v, u + .035, v + h, -deep, -deep + .05, T, (0, .5, 1, 0), "lr"); bar(b, f, u0, v + h * .66, u1, v + h * .66 + .06, -deep, -deep + .05, T, (0, .5, 1, 0), "b")
            if on and r.random() < .8: e = r.uniform(.3, .6); q(*((u0, v, u0 + w * e, v + h) if r.random() < .5 else (u0, v + h * (1 - e), u1, v + h)), T, -deep + .02)       # pərdə / jalüz: işıqlı pəncərələr eyni görünmür
            bar(b, f, u0 - .14, v - .12, u1 + .14, v, 0, .12, T, (0, .5, 1, 0), "lrb"); bar(b, f, u0 - .16, v + h + .02, u1 + .16, v + h + .2, 0, .1, T, (0, .4, 1, 0), "lrb")
        q(a, v, f.L, v + h)
    q(0, z0, f.L, top)


EYE, BVH = [], [None]                                                       # oyunçunun ola biləcəyi nöqtələr və ön plan (look doldurur)


def look(z0=-1.0):
    """Arxa fondan əvvəl: gəzilən nöqtələr və qabaqdakı binaların BVH-si. Heç bir nöqtədən görünməyən arxa pəncərə çəkilmir."""
    from mathutils.bvhtree import BVHTree
    r = random.Random(5); P = [(m[1], m[2], m[3]) for m in play.MARK if m[0].startswith(("Route", "Loop", "ZombieSpawn", "Blood", "Generator", "PlayerSpawn"))] + [(p[0] + p[3], p[1] + p[4], p[2]) for n, p in play.PLACES.items() if not n.startswith("Trap_")]; P = [p for p in P if p[2] > z0]
    EYE[:] = [(x + r.uniform(-1.6, 1.6) * k, y + r.uniform(-1.6, 1.6) * k, z + 1.75) for x, y, z in P for k in (0, 1, 1)]; vs, fs = [], []
    for o in bpy.data.objects:
        if o.type != 'MESH' or o.name.startswith(("COL_", "Bg_", "Prop_", "Det_", "Bar_", "SignText", "Ground_")): continue
        n = len(vs); vs += [o.matrix_world @ v.co for v in o.data.vertices]; fs += [[n + i for i in p.vertices] for p in o.data.polygons]
    BVH[0] = BVHTree.FromPolygons(vs, fs)


def shown(p, n, lim=78.0):
    """p nöqtəsi gəzilən yerdən görünürmü (dumandan uzaqdakı sayılmır)."""
    if not BVH[0]: return True
    for e in EYE:
        d = p - V(e); l = d.length
        if l < lim and d.dot(n) < 0 and BVH[0].ray_cast(V(e), d / l, l - .15)[0] is None: return True
    return False


def seen(f, z, lim=95.0):
    """Divarın üzü gəzilən yerlərdən heç olmasa birinə baxırmı."""
    c = f.at(f.L / 2, 0); return any((V((x, y, 0)) - V((c.x, c.y, 0))).dot(f.n) > .5 and math.hypot(x - c.x, y - c.y) < lim for x, y, z in EYE) if EYE else True


def bg_house(x, y, w, d, h, seed, kind=None, lit=.13, mats=("M_TownWall", "M_TownWallB", "M_TownWallC"), lo=3.6, z0=0.0):
    """Arxa fondakı ev (`z0`: divarın altı - evin altından keçid gedirsə tavandan yuxarı başlasın, yoxsa divar yolu kəsir; `lo`: bundan aşağısı qabaqdakı evlərin arxasındadır, pəncərə çəkilmir): pəncərə dərinliyi, karniz, müxtəlif dam (yastı + məhəccər, kirəmit çadır, pilləli), bacalar, çən, antena, boşqab."""
    r = random.Random(seed); b = Buf("Bg_House"); m = r.choice(mats); kind = kind or r.choice(("flat", "hip", "step", "flat", "hip")); hx = h - (r.uniform(2.6, 3.3) if kind == "step" and h > 9 else 0); P = [(x, y), (x + w, y), (x + w, y + d), (x, y + d)]; F = []
    for a, c in zip(P, P[1:] + P[:1]):
        f = Frame(a, c); s = seen(f, h); F.append((f, s)); bg_wall(b, f, z0, hx, r, m, lo, lit=lit, plain=not s); sweep(b, f, hx - .3, CORNICE, step=8, rnd=r) if s else None
    b.poly([V((*p, hx)) for p in P], "M_TownTar", (0, .4, 1, 0))
    if kind == "hip":
        e = .5; Q = [V((x - e, y - e, hx + .05)), V((x + w + e, y - e, hx + .05)), V((x + w + e, y + d + e, hx + .05)), V((x - e, y + d + e, hx + .05))]; k = min(w, d) / 2 + e; z = hx + k * r.uniform(.42, .55); A, B = (V((x - e + k, y + d / 2, z)), V((x + w + e - k, y + d / 2, z))) if w >= d else (V((x + w / 2, y - e + k, z)), V((x + w / 2, y + d + e - k, z)))
        R = [[Q[0], Q[1], B, A], [Q[1], Q[2], B], [Q[2], Q[3], A, B], [Q[3], Q[0], A]] if w >= d else [[Q[0], Q[1], A], [Q[1], Q[2], B, A], [Q[2], Q[3], B], [Q[3], Q[0], A, B]]
        for q in R: b.poly(q, "M_TownRoof", (0, .45, 1, 0))
        b.poly([p - V((0, 0, .04)) for p in Q][::-1], T, (0, .8, 1, 0)); beam(b, A, B, .22, .14, "M_TownRoof", (0, .3, 1, 0), r)
    else:
        for f, s in F: parapet(b, f, hx, r, h=.55, miss=.12, step=2.8, lite=True) if s else None
    x0, y0, w0, d0, z = x, y, w, d, hx
    if hx < h:                                                              # geri çəkilmiş üst mərtəbə
        i = 1.6; x0, y0, w0, d0, z = x + i, y + i, w - i * 2 - r.uniform(0, w * .3), d - i * 2, h; Q = [(x0, y0), (x0 + w0, y0), (x0 + w0, y0 + d0), (x0, y0 + d0)]
        for a, c in zip(Q, Q[1:] + Q[:1]): f = Frame(a, c); bg_wall(b, f, hx, h, r, r.choice(mats[:2]), hx, lit=lit * 1.5, plain=not seen(f, h)); bar(b, f, -.25, h - .02, f.L + .25, h + .14, -.2, .3, T, (0, .5, 1, 0), "lrb")
        b.poly([V((*p, h)) for p in Q], "M_TownTar", (0, .4, 1, 0))
    D = "M_TownTar"
    if kind == "hip":
        for _ in range(r.randint(1, 3)): q = r.uniform(.25, .75); p = (x + w * q, y + d * r.uniform(.3, .7)); chimney(b, (*p, hx + min(w, d) * .12), min(w, d) * .2 + r.uniform(.6, 1.1), r, r.uniform(.6, 1.0), .5, 0, m)
        antenna(b, (x + w * r.uniform(.3, .7), y + d * .5, hx + min(w, d) * .2), 3.0, r, D)
    else:
        for f, s in F:                                                      # küçəyə baxan kənarda antena, çən, boşqab, baca
            if not s: continue
            for _ in range(max(1, round(f.L / 5))):
                k = r.choice(("antenna", "tank", "chimney", "dish", "antenna", "chimney")); u = r.uniform(.6, f.L - .6); o = -r.uniform(.8, 1.4)
                if k == "antenna": antenna(b, f.at(u, hx, o), r.uniform(2.0, 3.4), r, D)
                elif k == "tank": p = f.at(u, 0, -1.2); tank(b, p.x, p.y, hx, r, r.uniform(.55, .8), r.uniform(.9, 1.3), .5, T)
                elif k == "chimney": chimney(b, f.at(u, hx, o), r.uniform(1.0, 1.9), r, r.uniform(.6, 1.0), .5, f.rot, m)
                else: dish(b, f.at(u, hx + .7, -.1), f.rot - math.pi / 2 + r.uniform(-.8, .8), r, .5, iron=D)
    b.build()


# ---------------------------------------------------------------- uzaq siluet (duman ~70 m-dən sonra hər şeyi bir rəngə gətirir: burada forma və tək-tək güclü işıq vacibdir)
FAR, LED = "M_TownConc", "M_TownBulb"


def litwin(b, f, u0, u1, z0, z1, o, r, mat="M_TownGlassLit"):
    """Uzaq binada yanan pəncərə: çərçivə ilə bölünmüş şüşələr, yarısında yığılmış pərdə. (Tək düz kvadrat havada asılı kağız kimi görünürdü.)"""
    if r.random() < .16: mat = "M_TownGlassBlue"                            # televizor işığı
    n = 3 if u1 - u0 > 1.7 else 2; g = .075; w = (u1 - u0 - g * (n - 1)) / n; zt = z0 + (z1 - z0) * .7; c = (0, 0, 1, 0)
    for i in range(n):
        a = u0 + i * (w + g)
        for p, q in ((z0, zt - g / 2), (zt + g / 2, z1)): b.poly([f.at(a, p, o), f.at(a + w, p, o), f.at(a + w, q, o), f.at(a, q, o)], mat, c)
    k = r.random(); L = u1 - u0; d = o + .02
    if k < .6:                                                              # pərdə: yanlardan yığılıb, aşağısı daha dardır
        for s, e in ((u0, 1), (u1, -1)):
            if k < .3 or e > 0: t, m = L * r.uniform(.2, .34), L * r.uniform(.08, .16); P = [f.at(s, z0, d), f.at(s + e * m, z0, d), f.at(s + e * m * 1.1, z0 + (z1 - z0) * .45, d), f.at(s + e * t, z1, d), f.at(s, z1, d)]; b.poly(P if e > 0 else P[::-1], "M_TownDark", c)
    elif k < .75: h = r.uniform(.3, .55); b.poly([f.at(u0, z1 - (z1 - z0) * h, d), f.at(u1, z1 - (z1 - z0) * h, d), f.at(u1, z1, d), f.at(u0, z1, d)], "M_TownDark", c)      # yarıya qədər endirilmiş jalüz


def flame_tower(b, x, y, H, W, rot, r, lit=1.0, broken=False):
    """Alov qülləsi: linza kəsikli, ortası dolu, ucu bir yana burulan alov forması; fasadda alov dilləri kimi qalxan LED zolaqlar (uzaqdan yalnız siluet və işıq qalır)."""
    n, m = 12, 18; c0, s0 = math.cos(rot), math.sin(rot); top = .74 if broken else 1.0
    def P(i, k):
        t = k / m * top; q = W * (.72 + .28 * math.sin(math.pi * min(1, .18 + t * .95))) * max(.02, 1 - max(0, t - .42) / .58) ** .62 * (1 if t < .985 else .3); a = 2 * math.pi * i / n; e = W * (1.05 * max(0, t - .35) ** 1.9 - .25 * math.sin(math.pi * t)); u, v = q * math.cos(a) + e, q * .6 * math.sin(a); return V((x + u * c0 - v * s0, y + u * s0 + v * c0, H * t))
    G = [[P(i, k) for i in range(n)] for k in range(m + 1)]
    for k in range(m):
        for i in range(n): j = (i + 1) % n; b.poly([G[k][i], G[k][j], G[k + 1][j], G[k + 1][i]], FAR, (0, .5, .8, 0))
    b.poly(G[m], FAR, (0, .6, 1, .6))
    if broken:                                                              # zirvəsi uçub: çılpaq armatur, içində köz
        c = sum(G[m], V((0, 0, 0))) / n; [tube(b, [p, p.lerp(c, r.uniform(-.2, .3)) + V((0, 0, r.uniform(1.5, 6)))], .16, FAR, 3, (0, .6, .8, .5)) for p in G[m][::1]]; [b.poly([p + V((0, 0, .2)), q + V((0, 0, .2)), q + V((0, 0, r.uniform(.8, 2))), p + V((0, 0, r.uniform(.8, 2)))], LED) for p, q in list(zip(G[m], G[m][1:]))[::3]]
    tongue = [r.uniform(.45, .95) for _ in range(n * 2 + 1)]
    for k in range(2, m * 2):                                               # hər zolaq - bir mərtəbənin işığı
        t = k / 2; h0 = int(t); w0 = t - h0
        if h0 >= m: break
        for i in range(n * 2):
            z = t / m / tongue[i]
            if z > 1 or r.random() > lit * (.85 - .6 * z): continue
            f = lambda aa: (G[h0][int(aa) % n] * (1 - aa % 1) + G[h0][(int(aa) + 1) % n] * (aa % 1)) * (1 - w0) + (G[h0 + 1][int(aa) % n] * (1 - aa % 1) + G[h0 + 1][(int(aa) + 1) % n] * (aa % 1)) * w0
            wd = .42 * (1 - .55 * z); p, q = f(i / 2 + .04), f(i / 2 + .04 + wd); c = sum(G[h0], V((0, 0, 0))) / n; o = V(((p + q) / 2 - c).to_2d().to_3d()).normalized() * .16; hg = V((0, 0, .34)); b.poly([p + o, q + o, q + o + hg, p + o + hg], LED)


def tv_tower(b, x, y, H, r):
    """Teleqüllə: konusvarı beton gövdə, dairəvi salon, antena iynəsi, işarə işıqları."""
    lathe5(b, x, y, 0, [(H * .034, 0), (H * .02, H * .22), (H * .0135, H * .55), (H * .032, H * .575), (H * .04, H * .59), (H * .04, H * .615), (H * .02, H * .635), (H * .011, H * .645), (H * .009, H * .76), (H * .0045, H * .765), (H * .003, H * .985)], FAR, 10, (0, .5, .8, 0), True)
    for z, q in ((.6, .041), (.6, .041), (.765, .01), (.985, .004)):
        for i in range(8 if q > .02 else 3):
            a = 2 * math.pi * i / (8 if q > .02 else 3) + .2; c = V((x + math.cos(a) * (q * H + .05), y + math.sin(a) * (q * H + .05), z * H)); s = V((-math.sin(a), math.cos(a), 0)) * .24; b.poly([c - s, c + s, c + s + V((0, 0, .3)), c - s + V((0, 0, .3))], LED)
            

def slab_tower(b, x, y, w, d, H, r, lit=.05, cut=0.0, mast=True, rot=0.0, sides=None):
    """Uzaq hündürmərtəbə: gövdə, geri çəkilən üst hissə, üfüqi balkon zolaqları, tək-tək güclü pəncərə."""
    c, s = math.cos(rot), math.sin(rot); R = lambda a, e: (x + a * c - e * s, y + a * s + e * c); M = [(0, 0, w, d, 0, H * (1 - cut))] + ([(w * .16, d * .16, w * .68, d * .68, H * (1 - cut), H)] if cut else [])
    for a, e, ww, dd, z0, z1 in M:
        P = [R(a, e), R(a + ww, e), R(a + ww, e + dd), R(a, e + dd)]
        for p, q in zip(P, P[1:] + P[:1]):
            f = Frame(p, q); b.poly([f.at(0, z0), f.at(f.L, z0), f.at(f.L, z1), f.at(0, z1)], FAR, (0, .5, .8, 0))
            if not seen(f, z1, 140): continue
            n, m = max(1, int(f.L / 2.8)), int((z1 - z0) / 3.3)
            for j in range(1, m):
                for i in range(n):
                    if r.random() < lit: u, v = f.L * (i + .5) / n, z0 + 3.3 * j; litwin(b, f, u - .6, u + .6, v, v + 1.35, .06, r)
            bar(b, f, -.2, z1, f.L + .2, z1 + 1.0, -.3, .25, FAR, (0, .5, .8, 0), "lrb")
        b.poly([V((*p, z1)) for p in P], FAR, (0, .6, 1, 0))
    if mast:
        p = R(w * r.uniform(.35, .65), d * .5); lathe5(b, p[0], p[1], H, [(1.6, 0), (1.6, 1.8), (.14, 1.9), (.05, H * .16 + 3)], FAR, 6, (0, .5, .8, 0)); q = V((p[0], p[1], H + H * .16 + 3)); [b.poly([q + V((e, g, 0)) * .3 * k + V((0, 0, .25 * j)) for k, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))], LED) for e, g in ((1, 0), (0, 1))]


def grid_tower(b, x, y, w, d, H, r, lit=.07, litm="M_TownGlassLit", mat=FAR, fh=3.3, bay=2.7, crown=True, lim=95.0):
    """Çoxmərtəbəli bina: tünd şüşə müstəvi, qabağında üfüqi qurşaqlar və şaquli dirəklər (dərinlik həqiqidir), tək-tək işıqlı pəncərə. Bir üzü ~200 üçbucaq."""
    P = [(x, y), (x + w, y), (x + w, y + d), (x, y + d)]; m = int(H / fh); g = lambda: (0, .4 + .25 * r.random(), .85, 0)
    for a, c in zip(P, P[1:] + P[:1]):
        f = Frame(a, c)
        if not seen(f, H, lim): b.poly([f.at(0, 0), f.at(f.L, 0), f.at(f.L, H), f.at(0, H)], mat, (0, .5, .8, 0)); continue
        n = max(2, round(f.L / bay)); q = f.L / n; b.poly([f.at(0, 0, -.35), f.at(f.L, 0, -.35), f.at(f.L, H, -.35), f.at(0, H, -.35)], "M_TownDark", (0, 0, 1, 0)); top = H if crown else H
        for j in range(m + 1): z = fh * j; bar(b, f, 0, z - .1, f.L, min(H, z + 1.0), -.35, 0, mat, g(), "bt")
        for i in range(n + 1): u = min(max(q * i, .3), f.L - .3); bar(b, f, u - (.3 if i in (0, n) else .17), 0, u + (.3 if i in (0, n) else .17), H, -.35, .06, mat, g(), "lr")
        for j in range(m):
            for i in range(n):
                if r.random() < lit: u0, u1 = q * i + .2, q * (i + 1) - .2; z0, z1 = fh * j + 1.0, fh * (j + 1) - .1; k = r.random(); z0 = z0 + (z1 - z0) * .4 if k < .25 else z0; u1 = u0 + (u1 - u0) * .5 if k > .6 else u1; litwin(b, f, u0, u1, z0, z1, -.3, r, litm)
                elif r.random() < .1: u0, z0 = q * i + .2, fh * j + 1.0; rstone(b, f, u0, z0 - 1.05, q * (i + 1) - .2, z0 + .1, 0, .7, mat=mat, ch=.02, rnd=r, col=(0, .7, .8, 0))                       # bağlanmış balkon
        bar(b, f, -.15, H, f.L + .15, H + 1.1, -.3, .2, mat, (0, .5, .8, 0), "lrb")
    b.poly([V((*p, H)) for p in P], mat, (0, .6, 1, 0))
    if crown:
        cw, cd = w * r.uniform(.35, .5), d * r.uniform(.45, .6); X, Y = x + (w - cw) * r.uniform(.3, .7), y + (d - cd) / 2; Q = [(X, Y), (X + cw, Y), (X + cw, Y + cd), (X, Y + cd)]; h = r.uniform(2.6, 4.2); [b.poly([V((*a, H)), V((*c, H)), V((*c, H + h)), V((*a, H + h))], mat, (0, .5, .8, 0)) for a, c in zip(Q, Q[1:] + Q[:1])]; b.poly([V((*p, H + h)) for p in Q], mat)
        lathe5(b, X + cw / 2, Y + cd / 2, H + h, [(.22, 0), (.12, H * .12 + 2), (.03, H * .2 + 3)], mat, 4, (0, .5, .8, 0)); [antenna(b, (x + w * r.uniform(.1, .9), y + d * r.uniform(.05, .95), H), r.uniform(2.5, 4), r, "M_TownDark") for _ in range(2)]


def crane(b, x, y, H, a, r):
    """Liman kranı: dörd ayaq, gövdə, maili ox."""
    d = V((math.cos(a), math.sin(a), 0)); s = V((-d.y, d.x, 0)); c = V((x, y, 0)); K = FAR; g = (0, .5, .8, 0)
    for i in (-1, 1):
        for j in (-1, 1): beam(b, c + d * i * 3.2 + s * j * 3, c + d * i * 1.6 + s * j * 1.5 + V((0, 0, H * .55)), .5, .5, K, g, r)
    block(b, c + V((0, 0, H * .6)), (4.2, 3.6, H * .12), a, K, .1, 0, r, g); e = c + d * H * .9 + V((0, 0, H * 1.05)); t = c - d * 1.2 + V((0, 0, H * .98)); beam(b, c + d * 1.4 + V((0, 0, H * .64)), e, .55, .7, K, g, r); beam(b, c + V((0, 0, H * .64)), t, .5, .5, K, g, r); tube(b, [t, e], .1, K, 3, g); tube(b, [e, e - V((0, 0, H * .5))], .07, K, 3, g); tube(b, [t, c - d * 3.4 + V((0, 0, H * .62))], .1, K, 3, g); b.poly([e + s * .3 * k + V((0, 0, .3 * j)) for k, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))], LED); b.poly([e + s * .3 * k + V((0, 0, .3 * j)) for k, j in ((1, -1), (-1, -1), (-1, 1), (1, 1))], LED)


def minaret(b, x, y, H, r, q=1.25, mat="M_TownWall"):
    """Minarə: kvadrat altlıq, daş gövdə, stalaktitli eyvan, günbəz və ay ulduzlu mil."""
    block(b, (x, y, H * .14), (q * 2.6, q * 2.6, H * .28), 0, mat, .1, .02, r, (0, .4, 1, 0)); z = H * .28; g = (0, .35, 1, 0); n = 14
    for (a, c), (e, h), m in zip([(q, 0), (q * .97, H * .22), (q * .94, H * .44), (q * 1.12, H * .47), (q * 1.3, H * .49), (q * 1.5, H * .515), (q * 1.52, H * .53)], [(q * .97, H * .22), (q * .94, H * .44), (q * 1.12, H * .47), (q * 1.3, H * .49), (q * 1.5, H * .515), (q * 1.52, H * .53), (.05, H * .53)], (mat, mat, T, T, T, T, T)): lathe5(b, x, y, z, [(a, c), (e, h)], m, n, g)
    for i in range(n): a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n; A, B = [V((x + q * 1.46 * math.cos(t), y + q * 1.46 * math.sin(t), z + H * .53)) for t in (a0, a1)]; [beam(b, p, p + V((0, 0, .95)), .09, .09, T, g, r) for p in (A,)]; beam(b, A + V((0, 0, .95)), B + V((0, 0, .95)), .12, .1, T, g, r); b.poly([A, B, B + V((0, 0, .8)), A + V((0, 0, .8))], T, g); b.poly([B, A, A + V((0, 0, .8)), B + V((0, 0, .8))], T, g)
    lathe5(b, x, y, z + H * .53, [(q * .72, 0), (q * .7, H * .1), (q * .86, H * .112), (q * .84, H * .125), (q * .62, H * .16), (q * .3, H * .19), (.06, H * .205), (.04, H * .25)], T, n, g); a = V((x, y, z + H * .53 + H * .05)); [b.poly([a + V((math.cos(t) * (q * .72 + .02) - math.sin(t) * s0, math.sin(t) * (q * .72 + .02) + math.cos(t) * s0, h0)) for s0, h0 in ((-.22, -H * .045), (.22, -H * .045), (.22, H * .02), (0, H * .035), (-.22, H * .02))], "M_TownDark") for t in (.4, 1.97, 3.54, 5.11)]
