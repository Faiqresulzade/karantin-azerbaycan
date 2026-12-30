#!/usr/bin/env python3
"""Avtomobil modellərinin materialları. GAZ-24 modelinin mənbəyində 24 materialın hamısı ağdır (şüşə, təkər, xrom da): xəritədə bütöv ağ maşın görünürdü (2026-12-30).
Hissələrə rəng verir (hissənin nə olduğu hər materialı ayrıca boyayıb render etməklə tapılıb). Rənglər xəttidir (glTF kimi).
VAZ-2107: kuzov boyası tam metal yazılıb, fənər altında qızıl, kölgədə qara görünürdü - adi boya olur.
İstifadə: fix_cars.py <private Assets>/Art/asset_materials.json [çıxış]"""
import json, sys

P = {  # material: (rəng, metal, hamarlıq, növ)
    11: ((.150, .185, .175), 0, .52, "opaque"), 9: ((.150, .185, .175), 0, .52, "opaque"),       # kuzov, dam: solmuş boz-yaşıl
    13: ((.012, .016, .018, .62), 0, .94, "blend"), 12: ((.35, .37, .4), .9, .92, "opaque"),        # şüşələr, güzgü
    5: ((.42, .41, .39), .85, .62, "opaque"), 1: ((.42, .41, .39), .85, .6, "opaque"), 18: ((.42, .41, .39), .85, .6, "opaque"), 23: ((.42, .41, .39), .85, .6, "opaque"), 17: ((.3, .3, .29), .6, .5, "opaque"),   # xrom
    10: ((.21, .215, .2), .2, .4, "opaque"),                                                        # disk
    8: ((.013, .013, .012), 0, .22, "opaque"), 21: ((.013, .013, .012), 0, .25, "opaque"), 22: ((.016, .015, .014), 0, .3, "opaque"),   # təkər, rezin, kip
    6: ((.025, .022, .02), .3, .25, "opaque"), 7: ((.035, .026, .02), 0, .2, "opaque"),             # körpü, döşəmə
    2: ((.02, .018, .017), 0, .3, "opaque"), 16: ((.02, .018, .017), 0, .3, "opaque"), 19: ((.02, .018, .017), 0, .3, "opaque"),
    0: ((.62, .62, .56), .1, .88, "opaque"), 15: ((.45, .40, .30), .1, .8, "opaque"), 3: ((.42, .13, .02), 0, .75, "opaque"), 4: ((.25, .012, .008), 0, .8, "opaque"),   # fara, dönmə, arxa fənər
    14: ((.45, .45, .42), 0, .4, "opaque"), 20: ((.45, .45, .42), 0, .4, "opaque"),                 # nömrə
}
VAZ = {21: ((.55, .54, .50), 0, .55), 0: ((.62, .61, .57), 0, .55), 25: ((.62, .61, .57), 0, .55)}
d = json.load(open(sys.argv[1])); n = 0
for m in d["materials"]:
    if m["name"].startswith("M_A_VAZ2107_") and int(m["name"].rsplit("_", 1)[1]) in VAZ: c, met, sm = VAZ[int(m["name"].rsplit("_", 1)[1])]; m.update(color=[*c, 1.0], metallic=float(met), smoothness=sm); continue
    if m["name"].startswith("M_A_TirePile_"): m.update(color=[.013, .013, .012, 1.0], smoothness=.22)      # təkər yığını da ağ idi
    if not m["name"].startswith("M_A_GAZ24_"): continue
    c, met, sm, al = P[int(m["name"].rsplit("_", 1)[1])]; m.update(color=list(c) + ([1.0] if len(c) == 3 else []), metallic=float(met), smoothness=sm, alpha=al); n += 1
json.dump(d, open(sys.argv[-1], "w"), indent=1, ensure_ascii=False); print("GAZ24:", n, "material")
