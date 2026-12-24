// Baku Quarantine - silah cədvəli. janrın mexanikası (divardan alış, sandıq, gücləndirmə, güllə keçməsi,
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
        // zərər və zona çarpanları öz balansımızdır: docs/BALANCE.md
        public float Damage;                 // bir güllə / bir saçma
        public float HeadMult = 1f, NeckMult = 1f, TorsoMult = 1f, LimbMult = 1f;
        public float UpgDamage;              // gücləndirilmiş: 0 = Damage x2
        public float UpgHeadMult, UpgNeckMult, UpgTorsoMult, UpgLimbMult;   // 0 = adi çarpan
        public int Pellets = 1, UpgPellets;
        public int Penetration = 1;          // bir güllənin vura biləcəyi zombi sayı
        public float FireRate;               // atəş / san
        public int Mag, Reserve;
        public float Reload, ReloadEmpty;    // tam müddət: daraqda patron var / boşdur (san)
        public float ReloadAdd;              // patron bu anda daraqda sayılır - ondan sonra ləğv etsən də qalır (klassik "reload cancel")
        public float UpgReload, UpgReloadEmpty, UpgReloadAdd;
        /// <summary>Patron-patron doldurma (klassik segmentedReload): başlanğıc, bir patron, son. SegStep > 0 olanda işləyir.</summary>
        public float SegStart, SegStep, SegAdd, SegEnd;
        /// <summary>Gücləndiriləndə birdən doldurulur (sürətli doldurucu).</summary>
        public bool UpgWhole;
        public FireMode? UpgMode;
        public float BurstGap = 0.2f;        // seriyalar arası fasilə
        public float SpreadHip, SpreadAds;
        public float Range = 100f;           // güllənin çatdığı məsafə
        public float FalloffStart = 1000f, FalloffEnd, MinDamage;             // zərər Damage-dən MinDamage-ə düşür
        public float UpgFalloffStart, UpgFalloffEnd, UpgMinDamage;
        public float Recoil;
        public float AdsFov = 50f;           // klassik bucaq (4:3 üfüqi); şaquli bucağa GameConfig.VFov çevirir
        public float AdsTime = 0.25f;        // nişana keçmə müddəti (san)
        public float MoveMul = 1f;
        public int WallCost;                 // 0 = divarda satılmır
        public bool InBox;
        public int BoxWeight = 10;
        public float Splash, SplashDamage, SplashMin;   // partlayıcı silahlar (vurduğu nöqtədə): mərkəzdə / kənarda
        public DamageKind Kind = DamageKind.Bullet;
        /// <summary>mərmi hər raundda əlavə təsadüfi zərər verir (0-100 x raund).</summary>
        public bool RoundBonus;
        // gücləndirilmiş
        public int UpgMag, UpgReserve;
        public UpgradeEffect UpgEffect;
        public float UpgSplash, UpgSplashDamage, UpgSplashMin;
        /// <summary>Zəncirvari ildırım: ilk zərbədən sonra yaxındakı neçə zombiyə keçir (0 = yox).</summary>
        public int Chain, UpgChain;
        public float ChainRange = 6f;
        public Color Tint = new Color(0.2f, 0.2f, 0.22f);
        /// <summary>Yeni silahlar: modeli import olunmayıbsa sandıqda çıxmır (primitiv silah göstərməyək).</summary>
        public bool ModelRequired;
        /// <summary>Gücləndiriləndə iki əldə (klassik qoşa tapança): sol əldə ikinci nüsxə, növbə ilə atəş, 1.6x sürət.</summary>
        public bool DualWieldUpg;
        /// <summary>Səs sinfi (revolver-ov tüfəngi ov tüfəngi kimi səslənir); null = öz sinfi.</summary>
        public WeaponClass? SoundClass;
        /// <summary>Atılan bıçaq: izi yoxdur, tiyə uçub dəydiyi yerə sancılır; əldə olanda bıçaq zərbəsi Xəncər qədər;
        /// gücləndirilmiş - yıxılmış yoldaşa atanda onu diriltir.</summary>
        public bool Ballistic;

        public bool IsWonder => Class == WeaponClass.Wonder;
        public WeaponClass SoundAs => SoundClass ?? Class;
        public string Name => Loc.Name(NameAz, NameEn);
        public string UpgName => Loc.Name(UpgNameAz, UpgNameEn);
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
                Class = WeaponClass.Pistol, Mode = FireMode.Semi, Damage = 22, HeadMult = 3.2f, NeckMult = 3, TorsoMult = 1.15f, LimbMult = 0.85f, Penetration = 2,
                FireRate = 10, Mag = 8, Reserve = 88, Reload = 1.73f, ReloadEmpty = 1.91f, ReloadAdd = 1.11f, RoundBonus = true,
                SpreadHip = 2.0f, SpreadAds = 0, Range = 80, Recoil = 1.6f, AdsFov = 60, AdsTime = 0.1f,
                UpgMag = 12, UpgReserve = 60, UpgDamage = 1100, UpgHeadMult = 1, UpgNeckMult = 1, UpgTorsoMult = 1, UpgLimbMult = 1, UpgReload = 2.33f, UpgReloadEmpty = 2.33f, UpgReloadAdd = 1.27f, UpgSplash = 5.1f, UpgSplashDamage = 1300, UpgSplashMin = 80, UpgEffect = UpgradeEffect.ExplosiveRounds, DualWieldUpg = true, Tint = new Color(0.25f, 0.25f, 0.27f) },

            new WeaponDef { Id = Qala14, Key = "qala14", NameAz = "Qala-14", NameEn = "Qala-14", UpgNameAz = "Qala-14 Qüdrət", UpgNameEn = "Qala-14 Might",
                Class = WeaponClass.Rifle, Mode = FireMode.Semi, Damage = 100, HeadMult = 3, NeckMult = 3, TorsoMult = 1.25f, Penetration = 4,
                FireRate = 9.8f, Mag = 8, Reserve = 104, Reload = 2.31f, ReloadEmpty = 2.84f, ReloadAdd = 1.47f,
                SpreadHip = 2.5f, SpreadAds = 0, Range = 140, Recoil = 2.4f, MoveMul = 0.95f, AdsFov = 50, AdsTime = 0.25f, WallCost = 500,
                UpgMag = 16, UpgReserve = 208, UpgDamage = 190, UpgHeadMult = 6, UpgNeckMult = 6, UpgTorsoMult = 2, UpgLimbMult = 1, Tint = new Color(0.36f, 0.24f, 0.14f) },

            new WeaponDef { Id = Olimp, Key = "olimp", NameAz = "Olimp", NameEn = "Olimp", UpgNameAz = "Olimp Əjdaha", UpgNameEn = "Olimp Dragon",
                Class = WeaponClass.Shotgun, Mode = FireMode.Semi, Damage = 85, Pellets = 8, Penetration = 2, FalloffStart = 8.1f, FalloffEnd = 19, MinDamage = 21,
                FireRate = 4.8f, Mag = 2, Reserve = 40, Reload = 2.85f, ReloadEmpty = 2.85f, ReloadAdd = 1.99f,
                SpreadHip = 7f, SpreadAds = 5f, Range = 22, Recoil = 5f, AdsFov = 55, WallCost = 500,
                UpgMag = 2, UpgReserve = 64, UpgDamage = 210, UpgPellets = 12, UpgMinDamage = 53, UpgEffect = UpgradeEffect.Burn, Tint = new Color(0.3f, 0.2f, 0.12f) },

            new WeaponDef { Id = Simsek, Key = "simsek", NameAz = "Şimşək SMG", NameEn = "Simsek SMG", UpgNameAz = "Şimşək Fırtına", UpgNameEn = "Simsek Storm",
                Class = WeaponClass.Smg, Mode = FireMode.Auto, Damage = 95, HeadMult = 4, NeckMult = 4, Penetration = 2, FalloffStart = 21.5f, FalloffEnd = 29.6f, MinDamage = 65,
                FireRate = 13.1f, Mag = 30, Reserve = 150, Reload = 2.12f, ReloadEmpty = 2.7f, ReloadAdd = 1.43f,
                SpreadHip = 3.0f, SpreadAds = 0, Range = 60, Recoil = 0.9f, AdsFov = 55, AdsTime = 0.2f, WallCost = 1100, InBox = true, BoxWeight = 6,
                UpgMag = 40, UpgReserve = 240, UpgDamage = 130, UpgHeadMult = 5, UpgNeckMult = 5, UpgMinDamage = 95, Tint = new Color(0.12f, 0.12f, 0.13f) },

            new WeaponDef { Id = Baki74, Key = "baki74", NameAz = "Bakı-74", NameEn = "Baku-74", UpgNameAz = "Bakı-74 Küləyi", UpgNameEn = "Baku-74 Wind",
                Class = WeaponClass.Smg, Mode = FireMode.Auto, Damage = 130, HeadMult = 4, NeckMult = 4, Penetration = 4, FalloffStart = 21.5f, FalloffEnd = 35, MinDamage = 85,
                FireRate = 11.9f, Mag = 20, Reserve = 160, Reload = 2.04f, ReloadEmpty = 2.52f, ReloadAdd = 1.33f,
                SpreadHip = 3.2f, SpreadAds = 0, Range = 65, Recoil = 1.1f, AdsFov = 55, AdsTime = 0.2f, WallCost = 1300, InBox = true, BoxWeight = 6,
                UpgMag = 40, UpgReserve = 280, UpgDamage = 205, UpgHeadMult = 5, UpgNeckMult = 5, UpgMinDamage = 150, Tint = new Color(0.32f, 0.22f, 0.12f) },

            new WeaponDef { Id = Abseron, Key = "abseron12", NameAz = "Abşeron 12", NameEn = "Absheron 12", UpgNameAz = "Abşeron Gurultu", UpgNameEn = "Absheron Thunder",
                Class = WeaponClass.Shotgun, Mode = FireMode.Semi, Damage = 290, Pellets = 4, Penetration = 2, FalloffStart = 10.8f, FalloffEnd = 24.3f, MinDamage = 14,
                FireRate = 1.43f, Mag = 6, Reserve = 54, Reload = 0.52f, ReloadEmpty = 0.52f, SegStart = 0.42f, SegStep = 0.52f, SegAdd = 0.28f, SegEnd = 0.8f,
                SpreadHip = 6.5f, SpreadAds = 4.5f, Range = 25, Recoil = 4.5f, AdsFov = 55, WallCost = 1400, InBox = true, BoxWeight = 6,
                UpgMag = 10, UpgReserve = 80, UpgDamage = 565, UpgFalloffStart = 10.8f, UpgFalloffEnd = 26.9f, UpgMinDamage = 28, Tint = new Color(0.3f, 0.2f, 0.12f) },

            new WeaponDef { Id = Xezer, Key = "xezer", NameAz = "Xəzər AR", NameEn = "Caspian AR", UpgNameAz = "Xəzər Dalğası", UpgNameEn = "Caspian Wave",
                Class = WeaponClass.Rifle, Mode = FireMode.Auto, Damage = 140, HeadMult = 4, NeckMult = 4, Penetration = 4, FalloffStart = 35.8f, FalloffEnd = 53.7f, MinDamage = 95,
                FireRate = 13.1f, Mag = 35, Reserve = 280, Reload = 2.62f, ReloadEmpty = 3.41f, ReloadAdd = 1.84f,
                SpreadHip = 3.0f, SpreadAds = 0, Range = 120, Recoil = 1.2f, MoveMul = 0.95f, AdsFov = 50, AdsTime = 0.25f, InBox = true, BoxWeight = 10,
                UpgMag = 35, UpgReserve = 455, UpgDamage = 210, UpgHeadMult = 5, UpgNeckMult = 5, UpgMinDamage = 140, Tint = new Color(0.28f, 0.3f, 0.22f) },

            new WeaponDef { Id = Sahdag, Key = "sahdag", NameAz = "Şahdağ M3", NameEn = "Shahdag M3", UpgNameAz = "Şahdağ Zirvə", UpgNameEn = "Shahdag Summit",
                Class = WeaponClass.Rifle, Mode = FireMode.Burst, Burst = 3, Damage = 105, HeadMult = 4, NeckMult = 4, Penetration = 4, FalloffStart = 40.4f, FalloffEnd = 60.5f, MinDamage = 75,
                FireRate = 14.8f, Mag = 30, Reserve = 150, Reload = 2.15f, ReloadEmpty = 2.5f, ReloadAdd = 1.38f,
                SpreadHip = 2.6f, SpreadAds = 0, Range = 120, Recoil = 1.3f, MoveMul = 0.95f, AdsFov = 50, AdsTime = 0.25f, WallCost = 1250,
                UpgMode = FireMode.Auto, UpgMag = 30, UpgReserve = 330, UpgDamage = 160, UpgHeadMult = 5, UpgNeckMult = 5, UpgMinDamage = 105, Tint = new Color(0.18f, 0.19f, 0.18f) },

            new WeaponDef { Id = Bayil, Key = "bayil", NameAz = "Bayıl LMG", NameEn = "Bayil LMG", UpgNameAz = "Bayıl Qalası", UpgNameEn = "Bayil Fortress",
                Class = WeaponClass.Lmg, Mode = FireMode.Auto, Damage = 135, HeadMult = 3, NeckMult = 2, Penetration = 5, FalloffStart = 33.7f, FalloffEnd = 80.8f, MinDamage = 95,
                FireRate = 13.2f, Mag = 90, Reserve = 360, Reload = 6.51f, ReloadEmpty = 6.51f, ReloadAdd = 4.46f,
                SpreadHip = 4.0f, SpreadAds = 0, Range = 120, Recoil = 1.5f, AdsFov = 45, AdsTime = 0.45f, MoveMul = 0.875f, InBox = true, BoxWeight = 10,
                UpgMag = 125, UpgReserve = 625, UpgDamage = 170, UpgHeadMult = 4, UpgNeckMult = 3, UpgMinDamage = 135, Tint = new Color(0.2f, 0.22f, 0.2f) },

            new WeaponDef { Id = Sumqayit, Key = "sumqayit", NameAz = "Sumqayıt-57", NameEn = "Sumgait-57", UpgNameAz = "Sumqayıt Sərhədi", UpgNameEn = "Sumgait Frontier",
                Class = WeaponClass.Smg, Mode = FireMode.Auto, Damage = 95, HeadMult = 4, NeckMult = 4, Penetration = 4,
                FireRate = 11.9f, Mag = 50, Reserve = 200, Reload = 2.47f, ReloadEmpty = 3.04f, ReloadAdd = 1.61f,
                SpreadHip = 2.8f, SpreadAds = 0.3f, Range = 70, Recoil = 0.85f, AdsFov = 55, AdsTime = 0.2f, InBox = true, BoxWeight = 10,
                UpgMag = 50, UpgReserve = 400, UpgDamage = 190, UpgHeadMult = 5, UpgNeckMult = 5, UpgFalloffStart = 11.4f, UpgFalloffEnd = 36.4f, UpgMinDamage = 110, Tint = new Color(0.16f, 0.18f, 0.2f) },

            new WeaponDef { Id = Neft, Key = "neft", NameAz = "Neft Daşı", NameEn = "Oil Rock", UpgNameAz = "Neft Daşı Fəvvarə", UpgNameEn = "Oil Rock Gusher",
                Class = WeaponClass.Sniper, Mode = FireMode.Semi, Damage = 590, HeadMult = 7, NeckMult = 4, LimbMult = 1.5f, Penetration = 5,
                FireRate = 6.4f, Mag = 12, Reserve = 84, Reload = 3.18f, ReloadEmpty = 3.71f, ReloadAdd = 2.23f,
                SpreadHip = 6f, SpreadAds = 0, Range = 250, Recoil = 4f, AdsFov = 25, AdsTime = 0.4f, MoveMul = 0.95f, InBox = true, BoxWeight = 6,
                UpgMag = 12, UpgReserve = 168, UpgDamage = 965, UpgHeadMult = 9, UpgNeckMult = 6, UpgLimbMult = 2.5f, Tint = new Color(0.1f, 0.1f, 0.1f) },

            new WeaponDef { Id = Gemiqaya, Key = "gemiqaya", NameAz = "Gəmiqaya", NameEn = "Gamigaya", UpgNameAz = "Gəmiqaya Qəzəbi", UpgNameEn = "Gamigaya Fury",
                Class = WeaponClass.Launcher, Mode = FireMode.Semi, Kind = DamageKind.Explosive, Damage = 650,
                FireRate = 2.9f, Mag = 1, Reserve = 22, Reload = 3.09f, ReloadEmpty = 3.09f, ReloadAdd = 1.41f, Splash = 5.7f, SplashDamage = 345, SplashMin = 110, RoundBonus = true,
                SpreadHip = 1.5f, SpreadAds = 0.5f, Range = 90, Recoil = 3f, AdsFov = 55, AdsTime = 0.4f, MoveMul = 0.9f, InBox = true, BoxWeight = 6,
                UpgMode = FireMode.Auto, UpgMag = 8, UpgReserve = 48, UpgDamage = 1300, UpgSplash = 5.7f, UpgSplashDamage = 650, UpgSplashMin = 110, Tint = new Color(0.25f, 0.27f, 0.2f) },

            new WeaponDef { Id = Beshatan, Key = "beshatan", NameAz = "Beşatan", NameEn = "Six-Shooter", UpgNameAz = "Beşatan Qisas", UpgNameEn = "Six-Shooter Vengeance",
                Class = WeaponClass.Pistol, Mode = FireMode.Semi, Damage = 930, HeadMult = 1.5f, NeckMult = 1.5f, Penetration = 4,
                FireRate = 5.3f, Mag = 6, Reserve = 78, Reload = 2.94f, ReloadEmpty = 2.94f, ReloadAdd = 1.99f, SegStart = 1.05f, SegStep = 0.53f, SegAdd = 0.37f, SegEnd = 0.73f,
                SpreadHip = 1.8f, SpreadAds = 0, Range = 90, Recoil = 3f, AdsFov = 55, AdsTime = 0.2f, InBox = true, BoxWeight = 8,
                UpgWhole = true, UpgMag = 12, UpgReserve = 84, UpgDamage = 930, UpgHeadMult = 3, UpgNeckMult = 3, UpgTorsoMult = 1.5f, UpgLimbMult = 1.25f, Tint = new Color(0.4f, 0.4f, 0.42f) },

            new WeaponDef { Id = Plazma, Key = "plazma", NameAz = "Plazma Tapança", NameEn = "Plasma Pistol", UpgNameAz = "Plazma Tapança Z", UpgNameEn = "Plasma Pistol Z",
                Class = WeaponClass.Wonder, Mode = FireMode.Semi, Kind = DamageKind.Wonder, Damage = 1100,
                FireRate = 2.8f, Mag = 20, Reserve = 140, Reload = 3.18f, ReloadEmpty = 3.18f, ReloadAdd = 2.01f, Splash = 1.63f, SplashDamage = 1600, SplashMin = 325, RoundBonus = true,
                SpreadHip = 0.5f, SpreadAds = 0.2f, Range = 150, Recoil = 1f, AdsFov = 60, InBox = true, BoxWeight = 2,
                UpgMag = 40, UpgReserve = 160, UpgDamage = 1100, UpgSplash = 1.63f, UpgSplashDamage = 2150, UpgSplashMin = 325, Tint = new Color(0.2f, 0.9f, 0.4f) },

            new WeaponDef { Id = Plazma2, Key = "plazma2", NameAz = "Plazma Tapança II", NameEn = "Plasma Pistol II", UpgNameAz = "Plazma Tapança II-Z", UpgNameEn = "Plasma Pistol II-Z",
                Class = WeaponClass.Wonder, Mode = FireMode.Burst, Burst = 3, Kind = DamageKind.Wonder, Damage = 1900, HeadMult = 4, NeckMult = 4, Penetration = 5,
                FireRate = 8.8f, Mag = 21, Reserve = 168, Reload = 2.85f, ReloadEmpty = 2.85f, ReloadAdd = 1.99f,
                SpreadHip = 0.8f, SpreadAds = 0.15f, Range = 150, Recoil = 0.8f, AdsFov = 60, InBox = true, BoxWeight = 2,
                UpgMag = 42, UpgReserve = 210, UpgDamage = 3300, Tint = new Color(0.9f, 0.3f, 0.2f) },

            new WeaponDef { Id = Atesgah, Key = "atesgah", NameAz = "Atəşgah", NameEn = "Ateshgah", UpgNameAz = "Əbədi Atəş", UpgNameEn = "Eternal Fire",
                Class = WeaponClass.Wonder, Mode = FireMode.Semi, Damage = 2100, HeadMult = 1f, Penetration = 6, FireRate = 1.2f, Mag = 6, Reserve = 36,
                Reload = 3.2f, ReloadEmpty = 3.2f, ReloadAdd = 2, SpreadHip = 0.4f, SpreadAds = 0.2f, Range = 70, Recoil = 2.5f,
                Splash = 4f, SplashDamage = 3150, Kind = DamageKind.Fire,
                InBox = false, BoxWeight = 2, UpgMag = 10, UpgReserve = 60, UpgEffect = UpgradeEffect.Burn, UpgSplashDamage = 6300, SplashMin = 1100, UpgSplashMin = 2200, UpgDamage = 4200, Tint = new Color(1f, 0.45f, 0.1f) },

            // 28 May xəritəsinin möcüzə silahı: kontakt şəbəkəsinin cərəyanı - ildırım zombidən zombiyə keçir
            new WeaponDef { Id = Pantoqraf, Key = "pantoqraf", NameAz = "Pantoqraf", NameEn = "Pantograph", UpgNameAz = "Ali Gərginlik", UpgNameEn = "High Voltage",
                Class = WeaponClass.Wonder, Mode = FireMode.Semi, Damage = 3150, UpgDamage = 6300, HeadMult = 1f, Penetration = 1, FireRate = 0.9f, Mag = 3, Reserve = 15,
                Reload = 3.4f, ReloadEmpty = 3.4f, ReloadAdd = 2.1f, SpreadHip = 0.4f, SpreadAds = 0.15f, Range = 60, Recoil = 3f,
                Kind = DamageKind.Electric, Chain = 10, UpgChain = 24, ChainRange = 6.5f,
                InBox = false, BoxWeight = 2, UpgMag = 6, UpgReserve = 30, UpgEffect = UpgradeEffect.Shock, Tint = new Color(0.45f, 0.75f, 1f) },

            // ---- yeni sandıq silahları (Sketchfab CC-BY, tools/assets/weapons.json); modeli gəlməyibsə sandıqda çıxmır
            new WeaponDef { Id = Qobustan, Key = "qobustan", NameAz = "Qobustan S12", NameEn = "Gobustan S12", UpgNameAz = "Qobustan Tufanı", UpgNameEn = "Gobustan Storm",
                Class = WeaponClass.Shotgun, Mode = FireMode.Semi, Damage = 285, Pellets = 4, Penetration = 2, FalloffStart = 8.1f, FalloffEnd = 18.9f, MinDamage = 24,
                FireRate = 7.3f, Mag = 10, Reserve = 30, Reload = 2.9f, ReloadEmpty = 3.52f, ReloadAdd = 2.18f,
                SpreadHip = 6.0f, SpreadAds = 4.2f, Range = 25, Recoil = 3.2f, AdsFov = 55, InBox = true, BoxWeight = 8, ModelRequired = true,
                UpgMag = 10, UpgReserve = 60, UpgDamage = 595, UpgReload = 1.86f, UpgReloadEmpty = 2.28f, UpgReloadAdd = 1.33f, UpgFalloffStart = 10.8f, UpgFalloffEnd = 32.3f, UpgMinDamage = 51, Tint = new Color(0.14f, 0.14f, 0.15f) },

            new WeaponDef { Id = Sirvan, Key = "sirvan", NameAz = "Şirvan F1", NameEn = "Shirvan F1", UpgNameAz = "Şirvan Şahı", UpgNameEn = "Shirvan Shah",
                Class = WeaponClass.Rifle, Mode = FireMode.Auto, Damage = 150, HeadMult = 4, NeckMult = 4, Penetration = 4, FalloffStart = 38.2f, FalloffEnd = 59.7f, MinDamage = 105,
                FireRate = 11.9f, Mag = 30, Reserve = 270, Reload = 2.62f, ReloadEmpty = 3.12f, ReloadAdd = 1.37f,
                SpreadHip = 2.8f, SpreadAds = 0, Range = 110, Recoil = 1.1f, MoveMul = 0.95f, AdsFov = 50, AdsTime = 0.25f, InBox = true, BoxWeight = 10, ModelRequired = true,
                UpgMag = 30, UpgReserve = 390, UpgDamage = 210, UpgHeadMult = 5, UpgNeckMult = 5, UpgMinDamage = 160, Tint = new Color(0.2f, 0.21f, 0.2f) },

            new WeaponDef { Id = Lenkeran, Key = "lenkeran", NameAz = "Lənkəran SAW", NameEn = "Lankaran SAW", UpgNameAz = "Lənkəran Leysanı", UpgNameEn = "Lankaran Downpour",
                Class = WeaponClass.Lmg, Mode = FireMode.Auto, Damage = 180, HeadMult = 3, NeckMult = 2, Penetration = 5, FalloffStart = 33.7f, FalloffEnd = 80.8f, MinDamage = 85,
                FireRate = 13.1f, Mag = 110, Reserve = 440, Reload = 6.58f, ReloadEmpty = 6.58f, ReloadAdd = 4.51f,
                SpreadHip = 4.2f, SpreadAds = 0, Range = 120, Recoil = 1.4f, AdsFov = 45, AdsTime = 0.475f, MoveMul = 0.9f, InBox = true, BoxWeight = 8, ModelRequired = true,
                UpgMag = 110, UpgReserve = 660, UpgDamage = 210, UpgHeadMult = 4, UpgNeckMult = 3, UpgMinDamage = 110, Tint = new Color(0.22f, 0.22f, 0.18f) },

            // janrda gücləndirilmiş ağır snayper partlayıcı güllə atır
            new WeaponDef { Id = Susa, Key = "susa", NameAz = "Şuşa .50", NameEn = "Shusha .50", UpgNameAz = "Şuşa Qartalı", UpgNameEn = "Shusha Eagle",
                Class = WeaponClass.Sniper, Mode = FireMode.Semi, Damage = 635, HeadMult = 10, NeckMult = 10, TorsoMult = 1.5f, Penetration = 5, FalloffStart = 67.3f, FalloffEnd = 107.7f, MinDamage = 530,
                FireRate = 6.4f, Mag = 5, Reserve = 35, Reload = 2.94f, ReloadEmpty = 3.56f, ReloadAdd = 2.18f,
                SpreadHip = 7f, SpreadAds = 0, Range = 300, Recoil = 5.5f, AdsFov = 20, AdsTime = 0.4f, MoveMul = 0.95f, InBox = true, BoxWeight = 5, ModelRequired = true,
                UpgMag = 7, UpgReserve = 49, UpgDamage = 955, UpgTorsoMult = 3, UpgMinDamage = 955, Tint = new Color(0.12f, 0.12f, 0.12f) },

            new WeaponDef { Id = Xinaliq, Key = "xinaliq", NameAz = "Xınalıq 93", NameEn = "Khinalug 93", UpgNameAz = "Xınalıq Üçlüyü", UpgNameEn = "Khinalug Triad",
                Class = WeaponClass.Pistol, Mode = FireMode.Burst, Burst = 3, Damage = 150, HeadMult = 2, NeckMult = 2, Penetration = 2, FalloffStart = 13.5f, FalloffEnd = 48.4f, MinDamage = 95,
                FireRate = 16.4f, BurstGap = 0.14f, Mag = 15, Reserve = 120, Reload = 1.73f, ReloadEmpty = 1.91f, ReloadAdd = 1.17f,
                SpreadHip = 2.2f, SpreadAds = 0, Range = 80, Recoil = 1.0f, AdsFov = 60, AdsTime = 0.125f, InBox = true, BoxWeight = 10, ModelRequired = true,
                UpgMode = FireMode.Auto, UpgMag = 20, UpgReserve = 200, UpgDamage = 190, UpgMinDamage = 140, Tint = new Color(0.2f, 0.2f, 0.22f) },

            // revolver-ov tüfəngi: tapança kimi tutulur, ov tüfəngi kimi səslənir; gücləndirilmiş - yandırıcı saçma
            new WeaponDef { Id = Hakim, Key = "hakim", NameAz = "Hakim .410", NameEn = "Judge .410", UpgNameAz = "Ali Hakim", UpgNameEn = "High Judge",
                Class = WeaponClass.Pistol, SoundClass = WeaponClass.Shotgun, Mode = FireMode.Semi, Damage = 140, Pellets = 8, Penetration = 2, FalloffStart = 12.1f, FalloffEnd = 26.9f, MinDamage = 16,
                FireRate = 4.1f, Mag = 5, Reserve = 70, Reload = 2.76f, ReloadEmpty = 2.76f, ReloadAdd = 1.91f, SegStart = 1.8f, SegStep = 0.64f, SegAdd = 0.58f, SegEnd = 0.9f,
                SpreadHip = 5.5f, SpreadAds = 4f, Range = 20, Recoil = 3.5f, AdsFov = 60, AdsTime = 0.2f, InBox = true, BoxWeight = 8, ModelRequired = true,
                UpgMag = 5, UpgReserve = 95, UpgDamage = 380, UpgPellets = 12, UpgFalloffStart = 21.5f, UpgFalloffEnd = 40.4f, UpgMinDamage = 49, Tint = new Color(0.35f, 0.35f, 0.37f) },

            new WeaponDef { Id = Goygol, Key = "goygol", NameAz = "Göygöl MGL", NameEn = "Goygol MGL", UpgNameAz = "Göygöl Selləri", UpgNameEn = "Goygol Torrent",
                Class = WeaponClass.Launcher, Mode = FireMode.Semi, Kind = DamageKind.Explosive, Damage = 215,
                FireRate = 2.1f, Mag = 6, Reserve = 18, Reload = 2.62f, ReloadEmpty = 2.62f, ReloadAdd = 1.89f, SegStart = 1.99f, SegStep = 0.58f, SegAdd = 0.32f, SegEnd = 0.89f, Splash = 5.1f, SplashDamage = 485, SplashMin = 135, RoundBonus = true,
                SpreadHip = 1.6f, SpreadAds = 0.6f, Range = 80, Recoil = 2.4f, AdsFov = 55, AdsTime = 0.3f, MoveMul = 0.8f, InBox = true, BoxWeight = 6, ModelRequired = true,
                UpgMag = 6, UpgReserve = 54, UpgDamage = 650, UpgSplash = 5.1f, UpgSplashDamage = 970, UpgSplashMin = 135, Tint = new Color(0.24f, 0.25f, 0.2f) },

            // atılan bıçaq: bir atış, tiyə sancılır, bıçaq öldürməsi xalı; gücləndirilmiş - uzaqdan diriltmə
            new WeaponDef { Id = UcanBicaq, Key = "balistik", NameAz = "Uçan Bıçaq", NameEn = "Flying Blade", UpgNameAz = "Diriltmə Bıçağı", UpgNameEn = "Revival Blade",
                Class = WeaponClass.Pistol, Mode = FireMode.Semi, Kind = DamageKind.Melee, Ballistic = true, Damage = 550, HeadMult = 1.5f, NeckMult = 1.5f,
                FireRate = 1.9f, Mag = 1, Reserve = 5, Reload = 1.17f, ReloadEmpty = 1.17f, ReloadAdd = 0.64f,
                SpreadHip = 0.9f, SpreadAds = 0.3f, Range = 45, Recoil = 0.6f, AdsFov = 55, InBox = true, BoxWeight = 6, ModelRequired = true,
                UpgMag = 1, UpgReserve = 11, UpgDamage = 1100, UpgHeadMult = 3, UpgNeckMult = 3, UpgTorsoMult = 1.5f, UpgLimbMult = 1.25f, Tint = new Color(0.3f, 0.3f, 0.32f) },
        };

        static Weapons()
        {
            for (int i = 0; i < All.Length; i++)
            {
                All[i].Id = i;
                if (All[i].UpgMag <= 0) All[i].UpgMag = All[i].Mag;
                if (All[i].UpgReserve <= 0) All[i].UpgReserve = All[i].Reserve * 2;
                if (All[i].UpgDamage <= 0) All[i].UpgDamage = All[i].Damage * 2f;
                if (All[i].UpgPellets <= 0) All[i].UpgPellets = All[i].Pellets;
                if (All[i].UpgHeadMult <= 0) All[i].UpgHeadMult = All[i].HeadMult;
                if (All[i].UpgNeckMult <= 0) All[i].UpgNeckMult = All[i].NeckMult;
                if (All[i].UpgTorsoMult <= 0) All[i].UpgTorsoMult = All[i].TorsoMult;
                if (All[i].UpgLimbMult <= 0) All[i].UpgLimbMult = All[i].LimbMult;
                if (All[i].MinDamage <= 0) All[i].MinDamage = All[i].Damage;
                if (All[i].UpgFalloffStart <= 0) { All[i].UpgFalloffStart = All[i].FalloffStart; All[i].UpgFalloffEnd = All[i].FalloffEnd; }
                if (All[i].UpgMinDamage <= 0) All[i].UpgMinDamage = All[i].UpgDamage * All[i].MinDamage / All[i].Damage;
                if (All[i].UpgReload <= 0) { All[i].UpgReload = All[i].Reload; All[i].UpgReloadEmpty = All[i].ReloadEmpty; All[i].UpgReloadAdd = All[i].ReloadAdd; }
                if (All[i].UpgSplashMin <= 0) All[i].UpgSplashMin = All[i].SplashMin;
                if (All[i].UpgSplashDamage <= 0) All[i].UpgSplashDamage = All[i].SplashDamage * 2f;
                if (All[i].UpgSplash <= 0) All[i].UpgSplash = All[i].Splash;
            }
        }

        public static WeaponDef Get(int id) => (id >= 0 && id < All.Length) ? All[id] : All[0];
        public static WeaponDef ByKey(string key) => All.FirstOrDefault(w => w.Key == key);

        public static float DamageFor(WeaponDef d, bool upg) => upg ? d.UpgDamage : d.Damage;
        public static int PelletsFor(WeaponDef d, bool upg) => upg ? d.UpgPellets : d.Pellets;
        public static FireMode ModeFor(WeaponDef d, bool upg) => upg && d.UpgMode.HasValue ? d.UpgMode.Value : d.Mode;
        public static bool Segmented(WeaponDef d, bool upg) => d.SegStep > 0f && !(upg && d.UpgWhole);
        public static float ReloadTime(WeaponDef d, bool upg, bool empty) => upg ? (empty ? d.UpgReloadEmpty : d.UpgReload) : empty ? d.ReloadEmpty : d.Reload;
        public static float ReloadAddTime(WeaponDef d, bool upg) => upg ? d.UpgReloadAdd : d.ReloadAdd;
        public static float SplashMin(WeaponDef d, bool upg) => upg ? d.UpgSplashMin : d.SplashMin;
        public static int MagFor(WeaponDef d, bool upg) => upg ? d.UpgMag : d.Mag;
        public static int ReserveFor(WeaponDef d, bool upg) => upg ? d.UpgReserve : d.Reserve;
        public static string DisplayName(int id, bool upg) => upg ? Get(id).UpgName : Get(id).Name;
        public static float SplashRadius(WeaponDef d, bool upg) => upg ? d.UpgSplash : d.Splash;
        public static float SplashDamage(WeaponDef d, bool upg) => upg ? d.UpgSplashDamage : d.SplashDamage;
        public static bool HasExplosiveRounds(WeaponDef d, bool upg) => upg && d.UpgEffect == UpgradeEffect.ExplosiveRounds;

        /// <summary>Məsafəyə görə zərər əmsalı: klassik kimi maxDamageRange-dən minDamageRange-ə qədər xətti azalır.</summary>
        public static float Falloff(WeaponDef d, float dist, bool upg = false)
        {
            float a = upg ? d.UpgFalloffStart : d.FalloffStart, b = upg ? d.UpgFalloffEnd : d.FalloffEnd;
            if (dist <= a || b <= a) return 1f;
            float lo = upg ? d.UpgMinDamage / d.UpgDamage : d.MinDamage / d.Damage;
            return Mathf.Lerp(1f, lo, Mathf.Clamp01((dist - a) / (b - a)));
        }

        public static float ZoneMult(WeaponDef d, HitZone z, bool upg = false) => z switch
        {
            HitZone.Head => upg ? d.UpgHeadMult : d.HeadMult,
            HitZone.Neck => upg ? d.UpgNeckMult : d.NeckMult,
            HitZone.Arm or HitZone.Leg => upg ? d.UpgLimbMult : d.LimbMult,
            _ => upg ? d.UpgTorsoMult : d.TorsoMult,
        };
        public static float MaxZoneMult(WeaponDef d, bool upg) => Mathf.Max(ZoneMult(d, HitZone.Head, upg), Mathf.Max(ZoneMult(d, HitZone.Torso, upg), ZoneMult(d, HitZone.Arm, upg)));
    }
}
