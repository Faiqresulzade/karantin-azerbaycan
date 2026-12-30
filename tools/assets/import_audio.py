"""
Asset Store səs paketlərindən (.unitypackage) oyunun gözlədiyi Resources/Audio yollarına seçilmiş səsləri OGG kimi yazır.
Paketin tamamı repoya qoyulmur (1+ GB WAV): yalnız lazım olanlar, sıxılmış (SFX mono q5, musiqi stereo q3).
İstifadə: python3 tools/assets/import_audio.py <paketlər_qovluğu>
  Paketlər fayl adına görə tapılır (Unity-nin Asset Store qovluğundan və ya söhbət yükləməsindən).
Yollar (ArtLibrary.RandomSound qovluqdakı variantlardan təsadüfi seçir):
  Weapons/<açar>/Fire|Fire3p|Reload, Weapons/_<Sinif>/Fire|Fire3p|Reload, Zombies/Groan|Sprint|Attack|Hurt|Death,
  FX/Explosion, Music/Ambient/<xəritə>, Music/GameOver|Victory
"""
import glob, os, subprocess, sys, tarfile, tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Assets", "Resources", "Audio")

WOC = ("Weapons_of_Choice", "Assets/Weapons of Choice FREE - Komposite Sound/")
PAG = ("Post_Apocalypse_Guns", "Assets/PostApocalypseGunsDemo/")
SCI = ("Sci-fi_Guns_SFX", "Assets/Scifi Guns SFX Pack/")
ZSP = ("Zombie_Sound_Pack", "Assets/ZombieHorrorPackageFree/WAV/")
ZVP = ("Zombie_Voice_Audio", "Assets/Tybug Studios/Zombie Voice Pack - Free/")
FSE = ("Free_Sound_Effects_Pack_Starter", "Assets/Free Pack/")
LAM = ("LAMENT", "Assets/LAMENTSTARTER/")
AHM = ("Atmospheric_Horror_Music", "Assets/Music Atmosphere Horror/Evan Moxie Kitchener - Atmospheric Horror Music - ")
HA2 = ("Free_Horror_Ambience_2", "Assets/free horror ambience 2/")


def rng(pre, fmt, n, start=1):
    return [fmt.format(i) for i in range(start, start + n)]


# (hədəf qovluq, paket, [paket içi yollar], rejim) ; rejim: sfx | music[:saniyə]
MAP = [
    # --- silahlar: sinif üzrə (açar üzrə qovluq varsa o üstündür)
    ("Weapons/_Pistol/Fire", WOC, rng(0, "GUN/Pistol_01_Fire_0{}_SFX.wav", 5), "sfx"),
    ("Weapons/_Pistol/Reload", WOC, ["GUN/Handling_Gun_01_Reload_Sq_SFX.wav"], "sfx"),
    ("Weapons/_Rifle/Fire", PAG, ["AssaultRifles/AutoGun_1p_01.wav", "AssaultRifles/AutoGun_1p_02.wav"], "sfx"),
    ("Weapons/_Rifle/Fire3p", PAG, ["AssaultRifles/AutoGun_3p_01.wav", "AssaultRifles/AutoGun_3p_02.wav", "AssaultRifles/AutoGun_far_01.wav"], "sfx"),
    ("Weapons/_Smg/Fire", PAG, ["AssaultRifles/AutoGun_1p_01.wav", "AssaultRifles/AutoGun_1p_02.wav"], "sfx:hp"),
    ("Weapons/_Smg/Fire3p", PAG, ["AssaultRifles/AutoGun_3p_01.wav", "AssaultRifles/AutoGun_3p_02.wav"], "sfx:hp"),
    ("Weapons/_Lmg/Fire", FSE, ["Machine Gun 1.wav"], "sfx"),
    ("Weapons/_Lmg/Fire3p", PAG, ["AssaultRifles/AutoGun_far_01.wav", "AssaultRifles/AutoGun_far_02.wav"], "sfx"),
    ("Weapons/_Lmg/Reload", PAG, ["Miniguns_loop/Minigun_Reload_04.wav"], "sfx"),
    ("Weapons/_Shotgun/Fire", PAG, rng(0, "Shotguns/JackHammer_1p_0{}.wav", 3), "sfx"),
    ("Weapons/_Shotgun/Fire3p", PAG, rng(0, "Shotguns/JackHammer_3p_0{}.wav", 3), "sfx"),
    ("Weapons/_Shotgun/Reload", PAG, ["Shotguns/JackHammer_Reload.wav"], "sfx"),
    ("Weapons/_Sniper/Fire", PAG, rng(0, "SniperRifles/AntiMaterialRifle_1p_0{}.wav", 3), "sfx"),
    ("Weapons/_Sniper/Fire3p", PAG, rng(0, "SniperRifles/AntiMaterialRifle_far_0{}.wav", 3), "sfx"),
    ("Weapons/_Launcher/Fire", FSE, ["Missile - Shot 4.wav"], "sfx"),
    ("Weapons/_Rifle/Reload", WOC, ["GUN/Handling_Gun_01_Clip_Out_SFX.wav", "GUN/Handling_Gun_01_Clip_In_SFX.wav"], "sfx"),
    ("Weapons/_Smg/Reload", PAG, ["Pistols/Pistol_ClipIn_05.wav"], "sfx"),
    ("Weapons/_Wonder/Fire", SCI, rng(0, "Gun1_{}.wav", 4), "sfx"),
    ("Weapons/plazma2/Fire", SCI, rng(0, "Gun3_{}.wav", 4), "sfx"),
    ("Weapons/pantoqraf/Fire", PAG, rng(0, "Pistols/Zapper_1p_0{}.wav", 3), "sfx"),
    ("Weapons/pantoqraf/Fire3p", PAG, rng(0, "Pistols/Zapper_3p_0{}.wav", 3), "sfx"),
    ("Weapons/atesgah/Fire", FSE, ["Dragon Spit Fire 1.wav"], "sfx"),
    ("Weapons/_Wonder/Reload", SCI, ["Gun1_Load.wav"], "sfx"),
    # --- zombilər
    ("Zombies/Groan", ZSP, rng(0, "VO/Zombie01/Zombie001_Idle_A_00{}.wav", 3) + rng(0, "VO/Zombie03/Zombie003_Idle_A_00{}.wav", 3), "sfx"),
    ("Zombies/Groan", ZVP, ["Zombie Moan/zombie_moan_001.wav", "Zombie Growl/zombie_growl_010.wav", "Zombie Growl/zombie_growl_023.wav",
                            "Zombie Grunt/zombie_grunt_006.wav"], "sfx"),
    ("Zombies/Sprint", ZVP, ["Zombie Aggressive/zombie_agressive_039.wav", "Zombie Aggressive/zombie_agressive_044.wav", "Zombie Hiss/zombie_hiss_010.wav"], "sfx"),
    ("Zombies/Attack", ZSP, rng(0, "VO/Zombie01/Zombie001_Attack_A_00{}.wav", 3) + rng(0, "VO/Zombie03/Zombie003_Attack_A_00{}.wav", 3)
     + ["Bite/Zombie_Attack_Bite_001.wav", "Bite/Zombie_Attack_Bite_002.wav"], "sfx"),
    ("Zombies/Hurt", ZSP, rng(0, "VO/Zombie01/Zombie001_Hurt_A_00{}.wav", 3) + rng(0, "VO/Zombie03/Zombie003_Hurt_A_00{}.wav", 3), "sfx"),
    ("Zombies/Death", ZVP, ["Zombie Death/zombie_death_004.wav", "Zombie Death/zombie_death_010.wav"], "sfx"),
    ("Zombies/BodyFall", ZSP, rng(0, "BodyFall/Foley_BodyFall_00{}.wav", 3), "sfx"),
    ("Zombies/Flesh", ZSP, rng(0, "Impact/Impact_Flesh_00{}.wav", 3) + ["Impact/Impact_Flesh_Gory_Light_001.wav", "Impact/Impact_Flesh_Gory_Light_002.wav"], "sfx"),
    ("Zombies/Footstep", ZSP, rng(0, "Footsteps/Footsteps_Zombie_concret_00{}.wav", 4), "sfx"),
    # klassik hissi (2026-12-05): başa dəyəndə qan sıçrayışı, sürünən zombinin səsi
    ("Zombies/Gore", ZSP, rng(0, "Blood/Blood_Splash_A_00{}.wav", 3), "sfx"),
    ("Zombies/Crawl", ZSP, rng(0, "Foley/Foley_Crawling_A_00{}.wav", 3), "sfx"),
    # --- effektlər
    ("FX/Explosion", FSE, ["Explosion 1.wav", "Explosion 2.wav", "Explosion 8.wav"], "sfx"),
    ("FX/Ricochet", WOC, ["BULLETS/Ricochets/Ricochet_01_SFX.wav", "BULLETS/Ricochets/Ricochet_02_SFX.wav"], "sfx"),
    ("FX/Shell", WOC, ["BULLETS/Shell/Shell_Short_01_SFX.wav", "BULLETS/Shell/Shell_Short_02_SFX.wav"], "sfx"),
    ("FX/Impact", FSE, ["Bullet Impact 14.wav", "Bullet Impact 21.wav"], "sfx"),
    ("FX/PowerUp", FSE, ["Magic Spell_Coins_2.wav"], "sfx"),
    ("FX/Electric", FSE, ["Magic Spell_Electricity Spell_1.wav"], "sfx"),
    # --- musiqi və atmosfer (uzunluq kəsilir, sonda yavaş-yavaş sönür)
    ("Music/Ambient/icherisheher", HA2, ["ha-undercurrent.wav", "ha-distillery.wav"], "music:150"),
    ("Music/Ambient/may28", HA2, ["ha-pressure.wav", "ha-backrooms.wav"], "music:150"),
    ("Music/Menu", AHM, ["15. The Hunt.wav"], "music:150"),
    ("Music/GameOver", LAM, ["grief.wav"], "music:75"),
    ("Music/Victory", LAM, ["shared sorrow.wav"], "music:75"),
    ("Music/Boss", LAM, ["infected nearby.wav"], "music:180"),
    # raund siqnalları (klassik cinglinin yerinə: tutqun ildırım + xəyal səsi)
    # raund başlanğıcı: Faig seçdi (2026-12-05) - sadə simli, 8 s (əvvəl 30 s-lik ildırım dövrü idi). Əl ilə: ha-simplestring_1 0-8 s, loudnorm -16
    ("Music/RoundStart", HA2, ["ha-simplestring_1.wav"], "music:8"),
    ("Music/RoundEnd", FSE, ["Ghost Manifestation 2.wav"], "music:8"),
]


def find_pkg(folder, key):
    hits = [p for p in glob.glob(os.path.join(folder, "*.unitypackage")) if key.lower() in os.path.basename(p).lower()]
    return hits[0] if hits else None


def read_pkg(path, wanted):
    """İki keçid: guid -> yol, sonra yalnız lazım olan faylların baytları."""
    names = {}
    with tarfile.open(path, "r:gz") as tar:
        for m in tar:
            parts = m.name.split("/")
            if m.isfile() and len(parts) >= 2 and parts[-1] == "pathname":
                names[parts[-2]] = tar.extractfile(m).read().decode("utf-8").splitlines()[0].strip()
    need = {g for g, pn in names.items() if pn in wanted}
    out = {}
    with tarfile.open(path, "r:gz") as tar:
        for m in tar:
            parts = m.name.split("/")
            if m.isfile() and len(parts) >= 2 and parts[-1] == "asset" and parts[-2] in need:
                out[names[parts[-2]]] = tar.extractfile(m).read()
    return out


def convert(src_bytes, dst, mode):
    # "-map 0:a": wav-ın üzlük şəkli ogg-a video axını kimi düşürdü, Unity həmin klipi aça bilmirdi (bax: fix_audio.py)
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as t:
        t.write(src_bytes); tmp = t.name
    if mode.startswith("music"):
        sec = int(mode.split(":")[1]) if ":" in mode else 180
        af = f"atrim=0:{sec},afade=t=in:d=1.5,afade=t=out:st={max(1, sec - 6)}:d=6,loudnorm=I=-20:TP=-2"
        args = ["-af", af, "-ac", "2", "-ar", "44100", "-c:a", "libvorbis", "-q:a", "3"]
    else:
        af = "loudnorm=I=-16:TP=-1"
        if mode.endswith(":hp"):
            af = "highpass=f=180,atempo=1.0," + af          # SMG: tüfəngdən bir az "yüngül"
        args = ["-af", af, "-ac", "1", "-ar", "44100", "-c:a", "libvorbis", "-q:a", "5"]
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", tmp, "-map", "0:a", "-map_metadata", "-1"] + args + [dst], check=True)
    os.unlink(tmp)


def main():
    folder = sys.argv[1]
    want, miss, done = {}, [], 0
    for target, (key, base), files, mode in MAP:
        pkg = find_pkg(folder, key)
        if not pkg:
            miss.append(f"{target}: paket yoxdur ({key})"); continue
        want.setdefault(pkg, set()).update(base + f for f in files)
    data = {pkg: read_pkg(pkg, w) for pkg, w in want.items()}
    for target, (key, base), files, mode in MAP:
        pkg = find_pkg(folder, key)
        if not pkg:
            continue
        for f in files:
            raw = data[pkg].get(base + f)
            if raw is None:
                miss.append(f"{target}: tapılmadı {base + f}"); continue
            name = os.path.splitext(os.path.basename(f))[0].replace(" ", "_").replace(".", "")
            convert(raw, os.path.join(OUT, target, name + ".ogg"), mode)
            done += 1
    print(f"Səslər: {done} fayl yazıldı")
    for m in miss:
        print("!!!", m)


if __name__ == "__main__":
    main()
