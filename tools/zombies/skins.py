"""Zombi növləri (make_zombies.py, preview.py). Ölçülər metr, Blender oxları: X modelin solu, -Y ön, Z yuxarı. bites-də |Z| < 0.35-dirsə dodaq
xəttindən sayılır; nöqtə ən yaxın səthə oturdulur. cloth: geyim hissələri və yeni rəng (light - ağ/parlaq naxışın rəngi). hair: saç rənginin vuruğu
(xətti; 1-dən böyük açıqlaşdırır; bindings.json-a 1/2.2 qüvvəti yazılır - Unity rəngi sRGB sayır). drop: zombidə olmayan hissələr. scalp: kaskanın altındakı başın sərhədi (Z)."""
GREEN = ((108, 112, 88), (76, 66, 72), (120, 110, 76))
BLUE = ((100, 110, 106), (70, 62, 80), (112, 108, 86))
WAX = ((124, 112, 84), (88, 66, 66), (110, 100, 64))
GREY = ((106, 104, 92), (72, 60, 66), (112, 100, 74))

SKINS = {
    # fəhlə: kaskasız, göy-boz jilet (oyunçu Tural narıncı jilet və ağ kaskadadır)
    "fehle": dict(model="Player_Tural_Pete", tex="Ch17", seed=3, skin=GREEN, drop=["Helmet"], hair=(0.9, 0.86, 0.78), face=dict(jaw=9, skew=0.002), scalp=1.690,
        cloth=[("Shirt", dict(c=(104, 92, 70))), ("Vest", dict(c=(46, 56, 60), light=(112, 110, 94))), ("Pants", dict(c=(70, 66, 58))), ("Boots", dict(c=(54, 42, 32), shoe=1))],
        bites=[((-0.06, -0.07, 0.045), 0.020), ((0.045, -0.04, -0.075), 0.026)],
        holes=[((0.10, -0.14, 1.20), 0.050), ((-0.12, -0.10, 0.52), 0.055), ((0.46, 0.0, 1.42), 0.050), ((-0.32, 0.0, 1.45), 0.04), ((-0.10, 0.12, 1.25), 0.07), ((0.13, 0.05, 0.75), 0.045, (1, 1, 2.2))],
        claws=[((-0.10, -0.12, 1.33), (0.05, -0.12, 1.08), 0.006)]),
    # müəllimə: xardal pencək, çallaşmış saç
    "muellime": dict(model="Player_Nigar_Martha", tex="Ch27", seed=11, skin=GREY, hair=(5.5, 8.2, 9.8), face=dict(jaw=12, skew=-0.004, cheek=0.0075),
        cloth=[("Suit", dict(c=(126, 98, 56))), ("Pants", dict(c=(58, 56, 62))), ("Shirt", dict(c=(158, 148, 126))), ("Heels", dict(c=(52, 36, 32), shoe=1))],
        bites=[((0.05, -0.05, -0.06), 0.030), ((-0.05, -0.12, 0.05), 0.016)],
        holes=[((-0.10, -0.12, 1.32), 0.045), ((0.40, 0.0, 1.38), 0.055), ((-0.48, 0.0, 1.38), 0.05), ((0.11, -0.08, 0.50), 0.05), ((-0.12, -0.08, 0.72), 0.040, (1, 1, 2.4)), ((0.10, 0.10, 1.15), 0.06), ((0.09, -0.12, 1.08), 0.035, (1, 1, 2.0))], gore=1.1),
    # məmur: qəhvəyi kostyum, boz köynək, tünd qırmızı qalstuk (oyunçu Elçin göy kostyumdadır)
    "memur": dict(model="Player_Elchin_Joe", tex="Ch33", seed=23, skin=WAX, hair=(1.5, 1.45, 1.35), face=dict(jaw=11, skew=0.004),
        cloth=[("Suit", dict(c=(92, 76, 58))), ("Pants", dict(c=(80, 68, 54))), ("Shirt", dict(c=(166, 158, 136))), ("Tie", dict(c=(84, 24, 22))), ("Belt", dict(c=(38, 28, 22))), ("Shoes", dict(c=(44, 34, 28), shoe=1))],
        bites=[((0.06, -0.08, 0.03), 0.026), ((-0.04, -0.04, -0.07), 0.024)],
        holes=[((-0.18, -0.06, 1.44), 0.055), ((0.44, 0.0, 1.42), 0.055), ((0.12, -0.12, 1.10), 0.05), ((-0.11, -0.10, 0.50), 0.06), ((0.12, -0.08, 0.80), 0.040, (1, 1, 2.4)), ((0.02, 0.12, 1.30), 0.08)], gore=1.2, hand_r=0.7),
    # tibb bacısı: firuzəyi tibb geyimi (oyunçu Leyla ağ xalatdadır)
    "hekim": dict(model="Player_Leyla_Suzie", tex="Ch41", seed=31, skin=BLUE, hair=(1.6, 1.4, 1.2), face=dict(jaw=13, skew=0.003, eye=0.0045),
        cloth=[("Coat", dict(c=(96, 128, 120))), ("Shirt", dict(c=(150, 150, 138))), ("Pants", dict(c=(70, 94, 92))), ("Shoe", dict(c=(60, 54, 50), shoe=1))],
        bites=[((-0.05, -0.05, -0.05), 0.032), ((0.045, -0.13, 0.055), 0.017)],
        holes=[((0.11, -0.12, 1.30), 0.045), ((-0.42, 0.0, 1.38), 0.055), ((0.50, 0.0, 1.38), 0.05), ((0.11, -0.08, 0.55), 0.05), ((-0.12, 0.05, 0.80), 0.045, (1, 1, 2.2)), ((-0.08, 0.10, 1.25), 0.06), ((-0.06, -0.12, 1.05), 0.035, (1, 1, 2.6))], gore=1.35),
    # idmançı: yaşılımtıl boz idman geyimi (oyunçu Aysel çəhrayıdadır)
    "idmanci": dict(model="Player_Aysel_Jody", tex="Ch37", seed=43, skin=GREEN, hair=(1.7, 1.5, 1.2), face=dict(jaw=8, skew=-0.003, cheek=0.007),
        cloth=[("Shirt", dict(c=(72, 98, 80), light=(168, 164, 144))), ("Pants", dict(c=(88, 84, 84))), ("Sneakers", dict(c=(132, 126, 112), shoe=1)), ("Zipper", dict(c=(90, 88, 80)))],
        bites=[((0.055, -0.08, 0.02), 0.022), ((-0.055, -0.11, 0.06), 0.016)],
        holes=[((-0.10, -0.12, 1.20), 0.05), ((0.36, 0.0, 1.38), 0.06), ((-0.52, 0.0, 1.37), 0.045), ((0.11, -0.08, 0.46), 0.055), ((-0.12, -0.05, 0.85), 0.045, (1, 1, 2.0)), ((0.12, 0.08, 1.30), 0.05)],
        claws=[((0.11, -0.12, 1.36), (-0.04, -0.12, 1.12), 0.0055)], gore=0.9),
    # satıcı: damalı tünd qırmızımtıl kostyum (oyunçu Sevda göydədir)
    "satici": dict(model="Player_Sevda_Louise", tex="Ch07", seed=57, skin=WAX, hair=(2.6, 1.9, 1.4), face=dict(jaw=14, skew=0.0, eye=0.004),
        cloth=[("Suit", dict(c=(96, 50, 46), stripe=(118, 104, 86, 22, 1))), ("Shirt", dict(c=(160, 150, 132))), ("Pants", dict(c=(66, 62, 58))), ("Heels", dict(c=(40, 34, 34), shoe=1))],
        bites=[((0.055, -0.04, -0.07), 0.026), ((-0.055, -0.09, 0.035), 0.022)],
        holes=[((0.17, -0.05, 1.42), 0.05), ((-0.40, 0.0, 1.38), 0.055), ((-0.11, -0.12, 1.12), 0.05), ((-0.11, -0.08, 0.52), 0.055), ((0.12, -0.06, 0.72), 0.042, (1, 1, 2.3)), ((-0.05, 0.10, 1.35), 0.07)], gore=1.1),
}
