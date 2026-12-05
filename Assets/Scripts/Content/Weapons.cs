// Baku Quarantine - silah cədvəli. BO2 mexanikası (divardan alış, sandıq, gücləndirmə, güllə keçməsi,
// zona çarpanları), adlar yerlidir. Şəbəkədə silah = Id (massivdəki indeks). Yeni silah SONA əlavə olunur.
// Vizual: ArtLibrary əvvəlcə Resources/Weapons/<Key>/View axtarır, yoxdursa sinif modeli və ya primitivlər.
using System.Linq;
using UnityEngine;

namespace BakuQuarantine.Core
{
    public enum WeaponClass : byte { Pistol, Rifle, Smg, Shotgun, Lmg, Sniper, Launcher, Wonder }
    public enum FireMode : byte { Semi, Auto, Burst }
    public enum UpgradeEffect : byte { None, ExplosiveRounds, Burn, Shock }

    public class WeaponDef
    {
        public int Id;
        public string Key;
        public string NameAz, NameEn, UpgNameAz, UpgNameEn;
        public WeaponClass Class;
        public FireMode Mode;
        public int Burst = 3;
        public float Damage;                 // gövdəyə bir güllə
        public float HeadMult = 3f, NeckMult = 1.5f, LimbMult = 0.75f;
        public int Pellets = 1;
        public int Penetration = 1;          // bir güllənin vura biləcəyi zombi sayı
        public float FireRate;               // atəş / san
        public int Mag, Reserve;
        public float Reload, ReloadEmpty;
        public float SpreadHip, SpreadAds;
        public float Range = 100f, FalloffStart = 30f, MinDamageFrac = 0.6f;
        public float Recoil;
        public float AdsFov = 52f;
        public float MoveMul = 1f;
        public int WallCost;                 // 0 = divarda satılmır
        public bool InBox;
        public int BoxWeight = 10;
        public float Splash, SplashDamage;   // partlayıcı silahlar (vurduğu nöqtədə)
        public DamageKind Kind = DamageKind.Bullet;
        // gücləndirilmiş (BO2 Pack-a-Punch kimi)
        public float UpgDamageMul = 2f;
        public int UpgMag, UpgReserve;
        public UpgradeEffect UpgEffect;
        public float UpgSplash, UpgSplashDamage;
        /// <summary>Zəncirvari ildırım: ilk zərbədən sonra yaxındakı neçə zombiyə keçir (0 = yox).</summary>
        public int Chain, UpgChain;
        public float ChainRange = 6f;
        public Color Tint = new Color(0.2f, 0.2f, 0.22f);
        /// <summary>Yeni silahlar: modeli import olunmayıbsa sandıqda çıxmır (primitiv silah göstərməyək).</summary>
        public bool ModelRequired;
        /// <summary>Gücləndiriləndə iki əldə (BO2 qoşa tapança): sol əldə ikinci nüsxə, növbə ilə atəş, 1.6x sürət.</summary>
        public bool DualWieldUpg;
        /// <summary>Səs sinfi (revolver-ov tüfəngi ov tüfəngi kimi səslənir); null = öz sinfi.</summary>
        public WeaponClass? SoundClass;
        /// <summary>Atılan bıçaq: izi yoxdur, tiyə uçub dəydiyi yerə sancılır; əldə olanda bıçaq zərbəsi Xəncər qədər;
        /// gücləndirilmiş - yıxılmış yoldaşa atanda onu diriltir.</summary>
        public bool Ballistic;

        public bool IsWonder => Class == WeaponClass.Wonder;
        public WeaponClass SoundAs => SoundClass ?? Class;
        public string Name => Loc.IsEnglish ? NameEn : NameAz;
        public string UpgName => Loc.IsEnglish ? UpgNameEn : UpgNameAz;
    }

    public static class Weapons
    {
        // sabit id-lər (kodda istinad olunanlar)
        public const int Ko9 = 0, Qala14 = 1, Olimp = 2, Simsek = 3, Baki74 = 4, Abseron = 5, Xezer = 6, Sahdag = 7,
                         Bayil = 8, Sumqayit = 9, Neft = 10, Gemiqaya = 11, Beshatan = 12, Plazma = 13, Plazma2 = 14, Atesgah = 15,
                         Pantoqraf = 16,
                         Qobustan = 17, Sirvan = 18, Lenkeran = 19, Susa = 20, Xinaliq = 21, Hakim = 22, Goygol = 23, UcanBicaq = 24;
        public const int StartPistol = Ko9;

        public static readonly WeaponDef[] All =
        {
            new WeaponDef { Id = Ko9, Key = "ko9", NameAz = "Ko-9", NameEn = "Ko-9", UpgNameAz = "Ko-9 Qoşa Alov", UpgNameEn = "Ko-9 Twin Flame",
                Class = WeaponClass.Pistol, Mode = FireMode.Semi, Damage = 28, HeadMult = 3.5f, FireRate = 6f, Mag = 8, Reserve = 80,
                Reload = 1.5f, ReloadEmpty = 1.9f, SpreadHip = 2.0f, SpreadAds = 0.4f, Range = 80, FalloffStart = 20, Recoil = 1.6f,
                UpgMag = 12, UpgReserve = 50, UpgEffect = UpgradeEffect.ExplosiveRounds, UpgSplash = 2.2f, UpgSplashDamage = 1000f, DualWieldUpg = true,
                Tint = new Color(0.25f, 0.25f, 0.27f) },

            new WeaponDef { Id = Qala14, Key = "qala14", NameAz = "Qala-14", NameEn = "Qala-14", UpgNameAz = "Qala-14 Qüdrət", UpgNameEn = "Qala-14 Might",
                Class = WeaponClass.Rifle, Mode = FireMode.Semi, Damage = 105, HeadMult = 3f, Penetration = 2, FireRate = 4.5f, Mag = 8, Reserve = 92,
                Reload = 2.2f, ReloadEmpty = 2.7f, SpreadHip = 2.5f, SpreadAds = 0.15f, Range = 140, FalloffStart = 60, Recoil = 2.4f,
                WallCost = 500, UpgMag = 15, UpgReserve = 135, Tint = new Color(0.36f, 0.24f, 0.14f) },

            new WeaponDef { Id = Olimp, Key = "olimp", NameAz = "Olimp", NameEn = "Olimp", UpgNameAz = "Olimp Əjdaha", UpgNameEn = "Olimp Dragon",
                Class = WeaponClass.Shotgun, Mode = FireMode.Semi, Damage = 60, HeadMult = 1.5f, Pellets = 8, FireRate = 3.2f, Mag = 2, Reserve = 38,
                Reload = 2.6f, ReloadEmpty = 2.6f, SpreadHip = 7f, SpreadAds = 5f, Range = 22, FalloffStart = 8, MinDamageFrac = 0.3f, Recoil = 5f,
                WallCost = 500, UpgMag = 2, UpgReserve = 60, UpgEffect = UpgradeEffect.Burn, Tint = new Color(0.3f, 0.2f, 0.12f) },

            new WeaponDef { Id = Simsek, Key = "simsek", NameAz = "Şimşək SMG", NameEn = "Simsek SMG", UpgNameAz = "Şimşək Fırtına", UpgNameEn = "Simsek Storm",
                Class = WeaponClass.Smg, Mode = FireMode.Auto, Damage = 50, HeadMult = 2.2f, FireRate = 12.5f, Mag = 30, Reserve = 120,
                Reload = 2.0f, ReloadEmpty = 2.5f, SpreadHip = 3.0f, SpreadAds = 0.9f, Range = 60, FalloffStart = 18, Recoil = 0.9f,
                WallCost = 1000, InBox = true, BoxWeight = 6, UpgMag = 40, UpgReserve = 200, Tint = new Color(0.12f, 0.12f, 0.13f) },

            new WeaponDef { Id = Baki74, Key = "baki74", NameAz = "Bakı-74", NameEn = "Baku-74", UpgNameAz = "Bakı-74 Küləyi", UpgNameEn = "Baku-74 Wind",
                Class = WeaponClass.Smg, Mode = FireMode.Auto, Damage = 60, HeadMult = 2.2f, FireRate = 11f, Mag = 20, Reserve = 160,
                Reload = 2.1f, ReloadEmpty = 2.6f, SpreadHip = 3.2f, SpreadAds = 0.8f, Range = 65, FalloffStart = 20, Recoil = 1.1f,
                WallCost = 1200, InBox = true, BoxWeight = 6, UpgMag = 40, UpgReserve = 280, Tint = new Color(0.32f, 0.22f, 0.12f) },

            new WeaponDef { Id = Abseron, Key = "abseron12", NameAz = "Abşeron 12", NameEn = "Absheron 12", UpgNameAz = "Abşeron Gurultu", UpgNameEn = "Absheron Thunder",
                Class = WeaponClass.Shotgun, Mode = FireMode.Semi, Damage = 70, HeadMult = 1.5f, Pellets = 8, FireRate = 1.3f, Mag = 6, Reserve = 42,
                Reload = 3.0f, ReloadEmpty = 3.4f, SpreadHip = 6.5f, SpreadAds = 4.5f, Range = 25, FalloffStart = 9, MinDamageFrac = 0.3f, Recoil = 4.5f,
                WallCost = 1500, InBox = true, BoxWeight = 6, UpgMag = 10, UpgReserve = 60, Tint = new Color(0.3f, 0.2f, 0.12f) },

            new WeaponDef { Id = Xezer, Key = "xezer", NameAz = "Xəzər AR", NameEn = "Caspian AR", UpgNameAz = "Xəzər Dalğası", UpgNameEn = "Caspian Wave",
                Class = WeaponClass.Rifle, Mode = FireMode.Auto, Damage = 75, HeadMult = 2.5f, Penetration = 2, FireRate = 10f, Mag = 35, Reserve = 315,
                Reload = 2.4f, ReloadEmpty = 2.9f, SpreadHip = 3.0f, SpreadAds = 0.35f, Range = 120, FalloffStart = 40, Recoil = 1.2f,
                InBox = true, BoxWeight = 10, UpgMag = 50, UpgReserve = 400, Tint = new Color(0.28f, 0.3f, 0.22f) },

            new WeaponDef { Id = Sahdag, Key = "sahdag", NameAz = "Şahdağ M3", NameEn = "Shahdag M3", UpgNameAz = "Şahdağ Zirvə", UpgNameEn = "Shahdag Summit",
                Class = WeaponClass.Rifle, Mode = FireMode.Burst, Burst = 3, Damage = 85, HeadMult = 2.5f, Penetration = 2, FireRate = 11f, Mag = 30, Reserve = 120,
                Reload = 2.3f, ReloadEmpty = 2.8f, SpreadHip = 2.6f, SpreadAds = 0.3f, Range = 120, FalloffStart = 40, Recoil = 1.3f,
                WallCost = 1200, UpgMag = 30, UpgReserve = 270, Tint = new Color(0.18f, 0.19f, 0.18f) },

            new WeaponDef { Id = Bayil, Key = "bayil", NameAz = "Bayıl LMG", NameEn = "Bayil LMG", UpgNameAz = "Bayıl Qalası", UpgNameEn = "Bayil Fortress",
                Class = WeaponClass.Lmg, Mode = FireMode.Auto, Damage = 90, HeadMult = 2.2f, Penetration = 3, FireRate = 11f, Mag = 75, Reserve = 375,
                Reload = 4.2f, ReloadEmpty = 4.8f, SpreadHip = 4.0f, SpreadAds = 0.8f, Range = 120, FalloffStart = 45, Recoil = 1.5f, MoveMul = 0.88f,
                InBox = true, BoxWeight = 10, UpgMag = 125, UpgReserve = 500, Tint = new Color(0.2f, 0.22f, 0.2f) },

            new WeaponDef { Id = Sumqayit, Key = "sumqayit", NameAz = "Sumqayıt-57", NameEn = "Sumgait-57", UpgNameAz = "Sumqayıt Sərhədi", UpgNameEn = "Sumgait Frontier",
                Class = WeaponClass.Smg, Mode = FireMode.Auto, Damage = 52, HeadMult = 2.2f, FireRate = 13f, Mag = 50, Reserve = 250,
                Reload = 2.6f, ReloadEmpty = 3.1f, SpreadHip = 2.8f, SpreadAds = 0.8f, Range = 70, FalloffStart = 22, Recoil = 0.85f,
                InBox = true, BoxWeight = 10, UpgMag = 75, UpgReserve = 450, Tint = new Color(0.16f, 0.18f, 0.2f) },

            new WeaponDef { Id = Neft, Key = "neft", NameAz = "Neft Daşı", NameEn = "Oil Rock", UpgNameAz = "Neft Daşı Fəvvarə", UpgNameEn = "Oil Rock Gusher",
                Class = WeaponClass.Sniper, Mode = FireMode.Semi, Damage = 1000, HeadMult = 3f, Penetration = 4, FireRate = 1f, Mag = 5, Reserve = 50,
                Reload = 3.0f, ReloadEmpty = 3.6f, SpreadHip = 6f, SpreadAds = 0.02f, Range = 250, FalloffStart = 200, MinDamageFrac = 1f, Recoil = 4f, AdsFov = 26f, MoveMul = 0.9f,
                InBox = true, BoxWeight = 6, UpgMag = 8, UpgReserve = 80, Tint = new Color(0.1f, 0.1f, 0.1f) },

            new WeaponDef { Id = Gemiqaya, Key = "gemiqaya", NameAz = "Gəmiqaya", NameEn = "Gamigaya", UpgNameAz = "Gəmiqaya Qəzəbi", UpgNameEn = "Gamigaya Fury",
                Class = WeaponClass.Launcher, Mode = FireMode.Semi, Damage = 300, HeadMult = 1f, FireRate = 1.6f, Mag = 6, Reserve = 18,
                Reload = 3.4f, ReloadEmpty = 3.8f, SpreadHip = 1.5f, SpreadAds = 0.5f, Range = 90, FalloffStart = 90, MinDamageFrac = 1f, Recoil = 3f, MoveMul = 0.9f,
                Splash = 4f, SplashDamage = 1200f, Kind = DamageKind.Explosive,
                InBox = true, BoxWeight = 6, UpgMag = 9, UpgReserve = 36, UpgSplashDamage = 2500f, Tint = new Color(0.25f, 0.27f, 0.2f) },

            new WeaponDef { Id = Beshatan, Key = "beshatan", NameAz = "Beşatan", NameEn = "Six-Shooter", UpgNameAz = "Beşatan Qisas", UpgNameEn = "Six-Shooter Vengeance",
                Class = WeaponClass.Pistol, Mode = FireMode.Semi, Damage = 120, HeadMult = 3f, Penetration = 2, FireRate = 2.6f, Mag = 6, Reserve = 84,
                Reload = 2.8f, ReloadEmpty = 2.8f, SpreadHip = 1.8f, SpreadAds = 0.3f, Range = 90, FalloffStart = 30, Recoil = 3f,
                InBox = true, BoxWeight = 8, UpgMag = 12, UpgReserve = 120, Tint = new Color(0.4f, 0.4f, 0.42f) },

            new WeaponDef { Id = Plazma, Key = "plazma", NameAz = "Plazma Tapança", NameEn = "Plasma Pistol", UpgNameAz = "Plazma Tapança Z", UpgNameEn = "Plasma Pistol Z",
                Class = WeaponClass.Wonder, Mode = FireMode.Semi, Damage = 1000, HeadMult = 1f, FireRate = 3f, Mag = 20, Reserve = 160,
                Reload = 3.0f, ReloadEmpty = 3.0f, SpreadHip = 0.5f, SpreadAds = 0.2f, Range = 150, FalloffStart = 150, MinDamageFrac = 1f, Recoil = 1f,
                Splash = 2.5f, SplashDamage = 1000f, Kind = DamageKind.Wonder,
                InBox = true, BoxWeight = 2, UpgMag = 40, UpgReserve = 200, UpgSplashDamage = 2000f, Tint = new Color(0.2f, 0.9f, 0.4f) },

            new WeaponDef { Id = Plazma2, Key = "plazma2", NameAz = "Plazma Tapança II", NameEn = "Plasma Pistol II", UpgNameAz = "Plazma Tapança II-Z", UpgNameEn = "Plasma Pistol II-Z",
                Class = WeaponClass.Wonder, Mode = FireMode.Burst, Burst = 3, Damage = 450, HeadMult = 2f, Penetration = 3, FireRate = 9f, Mag = 21, Reserve = 162,
                Reload = 2.8f, ReloadEmpty = 2.8f, SpreadHip = 0.8f, SpreadAds = 0.15f, Range = 150, FalloffStart = 150, MinDamageFrac = 1f, Recoil = 0.8f,
                Kind = DamageKind.Wonder, InBox = true, BoxWeight = 2, UpgMag = 45, UpgReserve = 225, Tint = new Color(0.9f, 0.3f, 0.2f) },

            new WeaponDef { Id = Atesgah, Key = "atesgah", NameAz = "Atəşgah", NameEn = "Ateshgah", UpgNameAz = "Əbədi Atəş", UpgNameEn = "Eternal Fire",
                Class = WeaponClass.Wonder, Mode = FireMode.Semi, Damage = 2000, HeadMult = 1f, Penetration = 6, FireRate = 1.2f, Mag = 6, Reserve = 36,
                Reload = 3.2f, ReloadEmpty = 3.2f, SpreadHip = 0.4f, SpreadAds = 0.2f, Range = 70, FalloffStart = 70, MinDamageFrac = 1f, Recoil = 2.5f,
                Splash = 4f, SplashDamage = 3000f, Kind = DamageKind.Fire,
                InBox = false, BoxWeight = 2, UpgMag = 10, UpgReserve = 60, UpgEffect = UpgradeEffect.Burn, UpgSplashDamage = 6000f, Tint = new Color(1f, 0.45f, 0.1f) },

            // 28 May xəritəsinin möcüzə silahı: kontakt şəbəkəsinin cərəyanı - ildırım zombidən zombiyə keçir
            new WeaponDef { Id = Pantoqraf, Key = "pantoqraf", NameAz = "Pantoqraf", NameEn = "Pantograph", UpgNameAz = "Ali Gərginlik", UpgNameEn = "High Voltage",
                Class = WeaponClass.Wonder, Mode = FireMode.Semi, Damage = 3000, HeadMult = 1f, Penetration = 1, FireRate = 0.9f, Mag = 3, Reserve = 15,
                Reload = 3.4f, ReloadEmpty = 3.4f, SpreadHip = 0.4f, SpreadAds = 0.15f, Range = 60, FalloffStart = 60, MinDamageFrac = 1f, Recoil = 3f,
                Kind = DamageKind.Electric, Chain = 10, UpgChain = 24, ChainRange = 6.5f,
                InBox = false, BoxWeight = 2, UpgMag = 6, UpgReserve = 30, UpgEffect = UpgradeEffect.Shock, Tint = new Color(0.45f, 0.75f, 1f) },

            // ---- yeni sandıq silahları (Sketchfab CC-BY, tools/assets/weapons.json); modeli gəlməyibsə sandıqda çıxmır
            new WeaponDef { Id = Qobustan, Key = "qobustan", NameAz = "Qobustan S12", NameEn = "Gobustan S12", UpgNameAz = "Qobustan Tufanı", UpgNameEn = "Gobustan Storm",
                Class = WeaponClass.Shotgun, Mode = FireMode.Semi, Damage = 58, HeadMult = 1.5f, Pellets = 8, FireRate = 4f, Mag = 10, Reserve = 70,
                Reload = 3.0f, ReloadEmpty = 3.5f, SpreadHip = 6.0f, SpreadAds = 4.2f, Range = 25, FalloffStart = 9, MinDamageFrac = 0.3f, Recoil = 3.2f,
                InBox = true, BoxWeight = 8, ModelRequired = true, UpgMag = 20, UpgReserve = 120, Tint = new Color(0.14f, 0.14f, 0.15f) },

            new WeaponDef { Id = Sirvan, Key = "sirvan", NameAz = "Şirvan F1", NameEn = "Shirvan F1", UpgNameAz = "Şirvan Şahı", UpgNameEn = "Shirvan Shah",
                Class = WeaponClass.Rifle, Mode = FireMode.Auto, Damage = 68, HeadMult = 2.5f, Penetration = 2, FireRate = 14f, Mag = 30, Reserve = 270,
                Reload = 2.3f, ReloadEmpty = 2.8f, SpreadHip = 2.8f, SpreadAds = 0.4f, Range = 110, FalloffStart = 35, Recoil = 1.1f,
                InBox = true, BoxWeight = 10, ModelRequired = true, UpgMag = 45, UpgReserve = 360, Tint = new Color(0.2f, 0.21f, 0.2f) },

            new WeaponDef { Id = Lenkeran, Key = "lenkeran", NameAz = "Lənkəran SAW", NameEn = "Lankaran SAW", UpgNameAz = "Lənkəran Leysanı", UpgNameEn = "Lankaran Downpour",
                Class = WeaponClass.Lmg, Mode = FireMode.Auto, Damage = 82, HeadMult = 2.2f, Penetration = 3, FireRate = 13f, Mag = 100, Reserve = 400,
                Reload = 5.2f, ReloadEmpty = 5.8f, SpreadHip = 4.2f, SpreadAds = 0.9f, Range = 120, FalloffStart = 45, Recoil = 1.4f, MoveMul = 0.86f,
                InBox = true, BoxWeight = 8, ModelRequired = true, UpgMag = 150, UpgReserve = 600, Tint = new Color(0.22f, 0.22f, 0.18f) },

            // BO2-də gücləndirilmiş ağır snayper partlayıcı güllə atır
            new WeaponDef { Id = Susa, Key = "susa", NameAz = "Şuşa .50", NameEn = "Shusha .50", UpgNameAz = "Şuşa Qartalı", UpgNameEn = "Shusha Eagle",
                Class = WeaponClass.Sniper, Mode = FireMode.Semi, Damage = 1800, HeadMult = 4f, Penetration = 6, FireRate = 1.4f, Mag = 10, Reserve = 50,
                Reload = 3.6f, ReloadEmpty = 4.2f, SpreadHip = 7f, SpreadAds = 0.02f, Range = 300, FalloffStart = 250, MinDamageFrac = 1f, Recoil = 5.5f, AdsFov = 22f, MoveMul = 0.85f,
                InBox = true, BoxWeight = 5, ModelRequired = true, UpgMag = 15, UpgReserve = 90, UpgEffect = UpgradeEffect.ExplosiveRounds, UpgSplash = 2.5f, UpgSplashDamage = 2500f,
                Tint = new Color(0.12f, 0.12f, 0.12f) },

            new WeaponDef { Id = Xinaliq, Key = "xinaliq", NameAz = "Xınalıq 93", NameEn = "Khinalug 93", UpgNameAz = "Xınalıq Üçlüyü", UpgNameEn = "Khinalug Triad",
                Class = WeaponClass.Pistol, Mode = FireMode.Burst, Burst = 3, Damage = 70, HeadMult = 3f, FireRate = 15f, Mag = 15, Reserve = 120,
                Reload = 1.6f, ReloadEmpty = 2.0f, SpreadHip = 2.2f, SpreadAds = 0.5f, Range = 80, FalloffStart = 22, Recoil = 1.0f,
                InBox = true, BoxWeight = 10, ModelRequired = true, UpgMag = 30, UpgReserve = 180, Tint = new Color(0.2f, 0.2f, 0.22f) },

            // revolver-ov tüfəngi: tapança kimi tutulur, ov tüfəngi kimi səslənir; gücləndirilmiş - yandırıcı saçma
            new WeaponDef { Id = Hakim, Key = "hakim", NameAz = "Hakim .410", NameEn = "Judge .410", UpgNameAz = "Ali Hakim", UpgNameEn = "High Judge",
                Class = WeaponClass.Pistol, SoundClass = WeaponClass.Shotgun, Mode = FireMode.Semi, Damage = 55, HeadMult = 1.5f, Pellets = 6, FireRate = 2.4f, Mag = 5, Reserve = 40,
                Reload = 2.6f, ReloadEmpty = 2.6f, SpreadHip = 5.5f, SpreadAds = 4f, Range = 20, FalloffStart = 8, MinDamageFrac = 0.3f, Recoil = 3.5f,
                InBox = true, BoxWeight = 8, ModelRequired = true, UpgMag = 5, UpgReserve = 60, UpgEffect = UpgradeEffect.Burn, Tint = new Color(0.35f, 0.35f, 0.37f) },

            new WeaponDef { Id = Goygol, Key = "goygol", NameAz = "Göygöl MGL", NameEn = "Goygol MGL", UpgNameAz = "Göygöl Selləri", UpgNameEn = "Goygol Torrent",
                Class = WeaponClass.Launcher, Mode = FireMode.Semi, Damage = 250, HeadMult = 1f, FireRate = 2.4f, Mag = 6, Reserve = 24,
                Reload = 4.4f, ReloadEmpty = 4.4f, SpreadHip = 1.6f, SpreadAds = 0.6f, Range = 80, FalloffStart = 80, MinDamageFrac = 1f, Recoil = 2.4f, MoveMul = 0.92f,
                Splash = 3.6f, SplashDamage = 1100f, Kind = DamageKind.Explosive,
                InBox = true, BoxWeight = 6, ModelRequired = true, UpgMag = 12, UpgReserve = 48, UpgSplashDamage = 2400f, Tint = new Color(0.24f, 0.25f, 0.2f) },

            // atılan bıçaq (BO2): bir atış, tiyə sancılır, bıçaq öldürməsi xalı; gücləndirilmiş - uzaqdan diriltmə
            new WeaponDef { Id = UcanBicaq, Key = "balistik", NameAz = "Uçan Bıçaq", NameEn = "Flying Blade", UpgNameAz = "Diriltmə Bıçağı", UpgNameEn = "Revival Blade",
                Class = WeaponClass.Pistol, Mode = FireMode.Semi, Damage = 2500, HeadMult = 1.5f, Penetration = 1, FireRate = 1.2f, Mag = 1, Reserve = 4,
                Reload = 1.5f, ReloadEmpty = 1.5f, SpreadHip = 0.9f, SpreadAds = 0.3f, Range = 45, FalloffStart = 45, MinDamageFrac = 1f, Recoil = 0.6f,
                Kind = DamageKind.Melee, Ballistic = true,
                InBox = true, BoxWeight = 6, ModelRequired = true, UpgMag = 1, UpgReserve = 9, Tint = new Color(0.3f, 0.3f, 0.32f) },
        };

        static Weapons()
        {
            for (int i = 0; i < All.Length; i++)
            {
                All[i].Id = i;
                if (All[i].UpgMag <= 0) All[i].UpgMag = All[i].Mag;
                if (All[i].UpgReserve <= 0) All[i].UpgReserve = All[i].Reserve * 2;
                if (All[i].UpgSplashDamage <= 0) All[i].UpgSplashDamage = All[i].SplashDamage * 2f;
                if (All[i].UpgSplash <= 0) All[i].UpgSplash = All[i].Splash;
            }
        }

        public static WeaponDef Get(int id) => (id >= 0 && id < All.Length) ? All[id] : All[0];
        public static WeaponDef ByKey(string key) => All.FirstOrDefault(w => w.Key == key);

        public static float DamageMul(bool upgraded) => upgraded ? 2f : 1f;
        public static int MagFor(WeaponDef d, bool upg) => upg ? d.UpgMag : d.Mag;
        public static int ReserveFor(WeaponDef d, bool upg) => upg ? d.UpgReserve : d.Reserve;
        public static string DisplayName(int id, bool upg) => upg ? Get(id).UpgName : Get(id).Name;
        public static float SplashRadius(WeaponDef d, bool upg) => upg ? d.UpgSplash : d.Splash;
        public static float SplashDamage(WeaponDef d, bool upg) => upg ? d.UpgSplashDamage : d.SplashDamage;
        public static bool HasExplosiveRounds(WeaponDef d, bool upg) => upg && d.UpgEffect == UpgradeEffect.ExplosiveRounds;

        /// <summary>Məsafəyə görə zərər əmsalı (FalloffStart-dan Range-ə qədər xətti azalır).</summary>
        public static float Falloff(WeaponDef d, float dist)
        {
            if (dist <= d.FalloffStart || d.Range <= d.FalloffStart) return 1f;
            float t = Mathf.Clamp01((dist - d.FalloffStart) / (d.Range - d.FalloffStart));
            return Mathf.Lerp(1f, d.MinDamageFrac, t);
        }

        public static float ZoneMult(WeaponDef d, HitZone z) => z switch
        {
            HitZone.Head => d.HeadMult,
            HitZone.Neck => d.NeckMult,
            HitZone.Arm => d.LimbMult,
            HitZone.Leg => d.LimbMult,
            _ => 1f,
        };
    }
}
