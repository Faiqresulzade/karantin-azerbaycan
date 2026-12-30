#!/usr/bin/env python3
"""11 səs faylının ogg-unda üzlük şəkli (theora axını) var idi: Unity-nin FSBTool-u "Internal error from FMOD" verib klipi boş saxlayırdı. Nəticədə partlayış,
pulemyot, raketatan, güllə dəyməsi, elektrik, Atəşgah, bonus və raund sonu səsləri heç bir versiyada eşidilmirdi (2026-12-30-da tapılıb).
Şəkil atılır, uzun quyruqlar kəsilir (12 s-lik partlayış, hər atəşdə 8.6 s-lik alov), güllə dəyməsi bir az alçaldılır.
İstifadə: fix_audio.py <giriş Assets> <çıxış Assets>"""
import os, subprocess, sys

A = "Resources/Audio/"
T = {  # fayl: (başlanğıc s, uzunluq s, sönmə s, dB)
    "FX/Explosion/Explosion_1.ogg": (0, 3.6, 1.0, 0), "FX/Explosion/Explosion_2.ogg": (0, 4.2, 1.4, 2), "FX/Explosion/Explosion_8.ogg": (.02, 4.2, 1.3, 0),
    "FX/Impact/Bullet_Impact_14.ogg": (0, .42, .18, -5), "FX/Impact/Bullet_Impact_21.ogg": (.005, .5, .2, -5),
    "FX/Electric/Magic_Spell_Electricity_Spell_1.ogg": (.07, 2.2, .9, 0), "FX/PowerUp/Magic_Spell_Coins_2.ogg": (.58, 3.8, 1.2, 0),
    "Weapons/_Lmg/Fire/Machine_Gun_1.ogg": (0, .9, .25, 3), "Weapons/_Launcher/Fire/Missile_-_Shot_4.ogg": (0, 2.8, .9, 0),
    "Weapons/atesgah/Fire/Dragon_Spit_Fire_1.ogg": (.16, 1.5, .7, -1), "Music/RoundEnd/Ghost_Manifestation_2.ogg": (.95, 7.0, 1.6, 0),
}
for f, (ss, ln, fd, db) in T.items():
    src, dst = os.path.join(sys.argv[1], A + f), os.path.join(sys.argv[2], A + f); os.makedirs(os.path.dirname(dst), exist_ok=True)
    af = f"atrim={ss}:{ss + ln},asetpts=PTS-STARTPTS,afade=t=in:d=0.004,afade=t=out:st={ln - fd}:d={fd},volume={db}dB,alimiter=limit=0.95:level=false"
    subprocess.run(["ffmpeg", "-nostdin", "-y", "-loglevel", "error", "-i", src, "-map", "0:a", "-map_metadata", "-1", "-af", af, "-ar", "44100", "-c:a", "libvorbis", "-q:a", "5", dst], check=True)
print(len(T), "səs düzəldi")
