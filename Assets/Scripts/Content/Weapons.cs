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
        // zərər və zona çarpanları BO2 silah fayllarındandır (məsafələr düymdən metrə çevrilib); mənbələr: docs/BO2_NUMBERS.md
        public float Damage;                 // bir güllə / bir saçma
        public float HeadMult = 1f, NeckMult = 1f, TorsoMult = 1f, LimbMult = 1f;
        public float UpgDamage;              // gücləndirilmiş: 0 = Damage x2
        public float UpgHeadMult, UpgNeckMult, UpgTorsoMult, UpgLimbMult;   // 0 = adi çarpan
        public int Pellets = 1, UpgPellets;
        public int Penetration = 1;          // bir güllənin vura biləcəyi zombi sayı
        public float FireRate;               // atəş / san
        public int Mag, Reserve;
        public float Reload, ReloadEmpty;    // tam müddət: daraqda patron var / boşdur (san)
        public float ReloadAdd;              // patron bu anda daraqda sayılır - ondan sonra ləğv etsən də qalır (BO2 "reload cancel")
        public float UpgReload, UpgReloadEmpty, UpgReloadAdd;
        /// <summary>Patron-patron doldurma (BO2 segmentedReload): başlanğıc, bir patron, son. SegStep > 0 olanda işləyir.</summary>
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
        public float AdsFov = 50f;           // CoD bucağı (4:3 üfüqi); şaquli bucağa GameConfig.VFov çevirir
        public float AdsTime = 0.25f;        // nişana keçmə müddəti (san)
        public float MoveMul = 1f;
        public int WallCost;                 // 0 = divarda satılmır
        public bool InBox;
        public int BoxWeight = 10;
        public float Splash, SplashDamage, SplashMin;   // partlayıcı silahlar (vurduğu nöqtədə): mərkəzdə / kənarda
        public DamageKind Kind = DamageKind.Bullet;
        /// <summary>BO2: mərmi hər raundda əlavə təsadüfi zərər verir (0-100 x raund).</summary>
        public bool RoundBonus;
        // gücləndirilmiş (BO2 Pack-a-Punch kimi)
        public int UpgMag, UpgReserve;
        public UpgradeEffect UpgEffect;
        public float UpgSplash, UpgSplashDamage, UpgSplashMin;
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
                Class = WeaponClass.Pistol, Mode = FireMode.Semi, Damage = 20, HeadMult = 3.5f, NeckMult = 3.5f, TorsoMult = 1.25f, LimbMult = 0.85f, Penetration = 2,
                FireRate = 10.4f, Mag = 8, Reserve = 80, Reload = 1.63f, ReloadEmpty = 1.8f, ReloadAdd = 1.05f, RoundBonus = true,
                SpreadHip = 2.0f, SpreadAds = 0, Range = 80, Recoil = 1.6f, AdsFov = 60, AdsTime = 0.1f,
                UpgMag = 12, UpgReserve = 50, UpgDamage = 1000, UpgHeadMult = 1, UpgNeckMult = 1, UpgTorsoMult = 1, UpgLimbMult = 1, UpgReload = 2.2f, UpgReloadEmpty = 2.2f, UpgReloadAdd = 1.2f, UpgSplash = 5.1f, UpgSplashDamage = 1200, UpgSplashMin = 75, UpgEffect = UpgradeEffect.ExplosiveRounds, DualWieldUpg = true, Tint = new Color(0.25f, 0.25f, 0.27f) },

            new WeaponDef { Id = Qala14, Key = "qala14", NameAz = "Qala-14", NameEn = "Qala-14", UpgNameAz = "Qala-14 Qüdrət", UpgNameEn = "Qala-14 Might",
                Class = WeaponClass.Rifle, Mode = FireMode.Semi, Damage = 105, HeadMult = 3, NeckMult = 3, TorsoMult = 1.25f, Penetration = 4,
                FireRate = 10.4f, Mag = 8, Reserve = 96, Reload = 2.2f, ReloadEmpty = 2.7f, ReloadAdd = 1.4f,
                SpreadHip = 2.5f, SpreadAds = 0, Range = 140, Recoil = 2.4f, MoveMul = 0.95f, AdsFov = 50, AdsTime = 0.25f, WallCost = 500,
                UpgMag = 16, UpgReserve = 192, UpgDamage = 200, UpgHeadMult = 6, UpgNeckMult = 6, UpgTorsoMult = 2, UpgLimbMult = 1, Tint = new Color(0.36f, 0.24f, 0.14f) },

            new WeaponDef { Id = Olimp, Key = "olimp", NameAz = "Olimp", NameEn = "Olimp", UpgNameAz = "Olimp Əjdaha", UpgNameEn = "Olimp Dragon",
                Class = WeaponClass.Shotgun, Mode = FireMode.Semi, Damage = 80, Pellets = 8, Penetration = 2, FalloffStart = 7.6f, FalloffEnd = 17.8f, MinDamage = 20,
                FireRate = 5, Mag = 2, Reserve = 38, Reload = 3f, ReloadEmpty = 3f, ReloadAdd = 2.1f,
                SpreadHip = 7f, SpreadAds = 5f, Range = 22, Recoil = 5f, AdsFov = 55, WallCost = 500,
                UpgMag = 2, UpgReserve = 60, UpgDamage = 200, UpgPellets = 12, UpgMinDamage = 50, UpgEffect = UpgradeEffect.Burn, Tint = new Color(0.3f, 0.2f, 0.12f) },

            new WeaponDef { Id = Simsek, Key = "simsek", NameAz = "Şimşək SMG", NameEn = "Simsek SMG", UpgNameAz = "Şimşək Fırtına", UpgNameEn = "Simsek Storm",
                Class = WeaponClass.Smg, Mode = FireMode.Auto, Damage = 100, HeadMult = 4, NeckMult = 4, Penetration = 2, FalloffStart = 20.3f, FalloffEnd = 27.9f, MinDamage = 70,
                FireRate = 12.5f, Mag = 30, Reserve = 120, Reload = 2f, ReloadEmpty = 2.55f, ReloadAdd = 1.35f,
                SpreadHip = 3.0f, SpreadAds = 0, Range = 60, Recoil = 0.9f, AdsFov = 55, AdsTime = 0.2f, WallCost = 1000, InBox = true, BoxWeight = 6,
                UpgMag = 40, UpgReserve = 200, UpgDamage = 140, UpgHeadMult = 5, UpgNeckMult = 5, UpgMinDamage = 100, Tint = new Color(0.12f, 0.12f, 0.13f) },

            new WeaponDef { Id = Baki74, Key = "baki74", NameAz = "Bakı-74", NameEn = "Baku-74", UpgNameAz = "Bakı-74 Küləyi", UpgNameEn = "Baku-74 Wind",
                Class = WeaponClass.Smg, Mode = FireMode.Auto, Damage = 120, HeadMult = 4, NeckMult = 4, Penetration = 4, FalloffStart = 20.3f, FalloffEnd = 33f, MinDamage = 80,
                FireRate = 12.5f, Mag = 20, Reserve = 160, Reload = 2.15f, ReloadEmpty = 2.65f, ReloadAdd = 1.4f,
                SpreadHip = 3.2f, SpreadAds = 0, Range = 65, Recoil = 1.1f, AdsFov = 55, AdsTime = 0.2f, WallCost = 1200, InBox = true, BoxWeight = 6,
                UpgMag = 40, UpgReserve = 280, UpgDamage = 190, UpgHeadMult = 5, UpgNeckMult = 5, UpgMinDamage = 140, Tint = new Color(0.32f, 0.22f, 0.12f) },

            new WeaponDef { Id = Abseron, Key = "abseron12", NameAz = "Abşeron 12", NameEn = "Absheron 12", UpgNameAz = "Abşeron Gurultu", UpgNameEn = "Absheron Thunder",
                Class = WeaponClass.Shotgun, Mode = FireMode.Semi, Damage = 310, Pellets = 4, Penetration = 2, FalloffStart = 10.2f, FalloffEnd = 22.9f, MinDamage = 15,
                FireRate = 1.35f, Mag = 6, Reserve = 48, Reload = 0.55f, ReloadEmpty = 0.55f, SegStart = 0.45f, SegStep = 0.55f, SegAdd = 0.3f, SegEnd = 0.85f,
                SpreadHip = 6.5f, SpreadAds = 4.5f, Range = 25, Recoil = 4.5f, AdsFov = 55, WallCost = 1500, InBox = true, BoxWeight = 6,
                UpgMag = 10, UpgReserve = 70, UpgDamage = 600, UpgFalloffStart = 10.2f, UpgFalloffEnd = 25.4f, UpgMinDamage = 30, Tint = new Color(0.3f, 0.2f, 0.12f) },

            new WeaponDef { Id = Xezer, Key = "xezer", NameAz = "Xəzər AR", NameEn = "Caspian AR", UpgNameAz = "Xəzər Dalğası", UpgNameEn = "Caspian Wave",
                Class = WeaponClass.Rifle, Mode = FireMode.Auto, Damage = 150, HeadMult = 4, NeckMult = 4, Penetration = 4, FalloffStart = 38.1f, FalloffEnd = 57.1f, MinDamage = 100,
                FireRate = 12.5f, Mag = 35, Reserve = 315, Reload = 2.5f, ReloadEmpty = 3.25f, ReloadAdd = 1.75f,
                SpreadHip = 3.0f, SpreadAds = 0, Range = 120, Recoil = 1.2f, MoveMul = 0.95f, AdsFov = 50, AdsTime = 0.25f, InBox = true, BoxWeight = 10,
                UpgMag = 35, UpgReserve = 490, UpgDamage = 220, UpgHeadMult = 5, UpgNeckMult = 5, UpgMinDamage = 150, Tint = new Color(0.28f, 0.3f, 0.22f) },

            new WeaponDef { Id = Sahdag, Key = "sahdag", NameAz = "Şahdağ M3", NameEn = "Shahdag M3", UpgNameAz = "Şahdağ Zirvə", UpgNameEn = "Shahdag Summit",
                Class = WeaponClass.Rifle, Mode = FireMode.Burst, Burst = 3, Damage = 100, HeadMult = 4, NeckMult = 4, Penetration = 4, FalloffStart = 38.1f, FalloffEnd = 57.1f, MinDamage = 70,
                FireRate = 15.6f, Mag = 30, Reserve = 120, Reload = 2.03f, ReloadEmpty = 2.36f, ReloadAdd = 1.3f,
                SpreadHip = 2.6f, SpreadAds = 0, Range = 120, Recoil = 1.3f, MoveMul = 0.95f, AdsFov = 50, AdsTime = 0.25f, WallCost = 1200,
                UpgMode = FireMode.Auto, UpgMag = 30, UpgReserve = 270, UpgDamage = 150, UpgHeadMult = 5, UpgNeckMult = 5, UpgMinDamage = 100, Tint = new Color(0.18f, 0.19f, 0.18f) },

            new WeaponDef { Id = Bayil, Key = "bayil", NameAz = "Bayıl LMG", NameEn = "Bayil LMG", UpgNameAz = "Bayıl Qalası", UpgNameEn = "Bayil Fortress",
                Class = WeaponClass.Lmg, Mode = FireMode.Auto, Damage = 140, HeadMult = 3, NeckMult = 2, Penetration = 5, FalloffStart = 31.8f, FalloffEnd = 76.2f, MinDamage = 100,
                FireRate = 12.5f, Mag = 100, Reserve = 400, Reload = 7, ReloadEmpty = 7, ReloadAdd = 4.8f,
                SpreadHip = 4.0f, SpreadAds = 0, Range = 120, Recoil = 1.5f, AdsFov = 45, AdsTime = 0.45f, MoveMul = 0.875f, InBox = true, BoxWeight = 10,
                UpgMag = 125, UpgReserve = 750, UpgDamage = 180, UpgHeadMult = 4, UpgNeckMult = 3, UpgMinDamage = 140, Tint = new Color(0.2f, 0.22f, 0.2f) },

            new WeaponDef { Id = Sumqayit, Key = "sumqayit", NameAz = "Sumqayıt-57", NameEn = "Sumgait-57", UpgNameAz = "Sumqayıt Sərhədi", UpgNameEn = "Sumgait Frontier",
                Class = WeaponClass.Smg, Mode = FireMode.Auto, Damage = 90, HeadMult = 4, NeckMult = 4, Penetration = 4,
                FireRate = 12.5f, Mag = 50, Reserve = 200, Reload = 2.6f, ReloadEmpty = 3.2f, ReloadAdd = 1.7f,
                SpreadHip = 2.8f, SpreadAds = 0.3f, Range = 70, Recoil = 0.85f, AdsFov = 55, AdsTime = 0.2f, InBox = true, BoxWeight = 10,
                UpgMag = 50, UpgReserve = 350, UpgDamage = 175, UpgHeadMult = 5, UpgNeckMult = 5, UpgFalloffStart = 10.8f, UpgFalloffEnd = 34.3f, UpgMinDamage = 100, Tint = new Color(0.16f, 0.18f, 0.2f) },

            new WeaponDef { Id = Neft, Key = "neft", NameAz = "Neft Daşı", NameEn = "Oil Rock", UpgNameAz = "Neft Daşı Fəvvarə", UpgNameEn = "Oil Rock Gusher",
                Class = WeaponClass.Sniper, Mode = FireMode.Semi, Damage = 550, HeadMult = 7, NeckMult = 4, LimbMult = 1.5f, Penetration = 5,
                FireRate = 6.9f, Mag = 12, Reserve = 96, Reload = 3, ReloadEmpty = 3.5f, ReloadAdd = 2.1f,
                SpreadHip = 6f, SpreadAds = 0, Range = 250, Recoil = 4f, AdsFov = 25, AdsTime = 0.4f, MoveMul = 0.95f, InBox = true, BoxWeight = 6,
                UpgMag = 12, UpgReserve = 192, UpgDamage = 900, UpgHeadMult = 9, UpgNeckMult = 6, UpgLimbMult = 2.5f, Tint = new Color(0.1f, 0.1f, 0.1f) },

            new WeaponDef { Id = Gemiqaya, Key = "gemiqaya", NameAz = "Gəmiqaya", NameEn = "Gamigaya", UpgNameAz = "Gəmiqaya Qəzəbi", UpgNameEn = "Gamigaya Fury",
                Class = WeaponClass.Launcher, Mode = FireMode.Semi, Kind = DamageKind.Explosive, Damage = 600,
                FireRate = 3.1f, Mag = 1, Reserve = 20, Reload = 3.29f, ReloadEmpty = 3.29f, ReloadAdd = 1.5f, Splash = 5.7f, SplashDamage = 320, SplashMin = 100, RoundBonus = true,
                SpreadHip = 1.5f, SpreadAds = 0.5f, Range = 90, Recoil = 3f, AdsFov = 55, AdsTime = 0.4f, MoveMul = 0.9f, InBox = true, BoxWeight = 6,
                UpgMode = FireMode.Auto, UpgMag = 8, UpgReserve = 40, UpgDamage = 1200, UpgSplash = 5.7f, UpgSplashDamage = 600, UpgSplashMin = 100, Tint = new Color(0.25f, 0.27f, 0.2f) },

            new WeaponDef { Id = Beshatan, Key = "beshatan", NameAz = "Beşatan", NameEn = "Six-Shooter", UpgNameAz = "Beşatan Qisas", UpgNameEn = "Six-Shooter Vengeance",
                Class = WeaponClass.Pistol, Mode = FireMode.Semi, Damage = 1000, HeadMult = 1.5f, NeckMult = 1.5f, Penetration = 4,
                FireRate = 5, Mag = 6, Reserve = 84, Reload = 2.8f, ReloadEmpty = 2.8f, ReloadAdd = 1.9f, SegStart = 1f, SegStep = 0.5f, SegAdd = 0.35f, SegEnd = 0.7f,
                SpreadHip = 1.8f, SpreadAds = 0, Range = 90, Recoil = 3f, AdsFov = 55, AdsTime = 0.2f, InBox = true, BoxWeight = 8,
                UpgWhole = true, UpgMag = 12, UpgReserve = 96, UpgDamage = 1000, UpgHeadMult = 3, UpgNeckMult = 3, UpgTorsoMult = 1.5f, UpgLimbMult = 1.25f, Tint = new Color(0.4f, 0.4f, 0.42f) },

            new WeaponDef { Id = Plazma, Key = "plazma", NameAz = "Plazma Tapança", NameEn = "Plasma Pistol", UpgNameAz = "Plazma Tapança Z", UpgNameEn = "Plasma Pistol Z",
                Class = WeaponClass.Wonder, Mode = FireMode.Semi, Kind = DamageKind.Wonder, Damage = 1000,
                FireRate = 3.03f, Mag = 20, Reserve = 160, Reload = 3, ReloadEmpty = 3, ReloadAdd = 1.9f, Splash = 1.63f, SplashDamage = 1500, SplashMin = 300, RoundBonus = true,
                SpreadHip = 0.5f, SpreadAds = 0.2f, Range = 150, Recoil = 1f, AdsFov = 60, InBox = true, BoxWeight = 2,
                UpgMag = 40, UpgReserve = 200, UpgDamage = 1000, UpgSplash = 1.63f, UpgSplashDamage = 2000, UpgSplashMin = 300, Tint = new Color(0.2f, 0.9f, 0.4f) },

            new WeaponDef { Id = Plazma2, Key = "plazma2", NameAz = "Plazma Tapança II", NameEn = "Plasma Pistol II", UpgNameAz = "Plazma Tapança II-Z", UpgNameEn = "Plasma Pistol II-Z",
                Class = WeaponClass.Wonder, Mode = FireMode.Burst, Burst = 3, Kind = DamageKind.Wonder, Damage = 2000, HeadMult = 4, NeckMult = 4, Penetration = 5,
                FireRate = 8.3f, Mag = 21, Reserve = 162, Reload = 3, ReloadEmpty = 3, ReloadAdd = 2.1f,
                SpreadHip = 0.8f, SpreadAds = 0.15f, Range = 150, Recoil = 0.8f, AdsFov = 60, InBox = true, BoxWeight = 2,
                UpgMag = 42, UpgReserve = 201, UpgDamage = 3500, Tint = new Color(0.9f, 0.3f, 0.2f) },

            new WeaponDef { Id = Atesgah, Key = "atesgah", NameAz = "Atəşgah", NameEn = "Ateshgah", UpgNameAz = "Əbədi Atəş", UpgNameEn = "Eternal Fire",
                Class = WeaponClass.Wonder, Mode = FireMode.Semi, Damage = 2000, HeadMult = 1f, Penetration = 6, FireRate = 1.2f, Mag = 6, Reserve = 36,
                Reload = 3.2f, ReloadEmpty = 3.2f, ReloadAdd = 2.0f, SpreadHip = 0.4f, SpreadAds = 0.2f, Range = 70, Recoil = 2.5f,
                Splash = 4f, SplashDamage = 3000f, Kind = DamageKind.Fire,
                InBox = false, BoxWeight = 2, UpgMag = 10, UpgReserve = 60, UpgEffect = UpgradeEffect.Burn, UpgSplashDamage = 6000f, SplashMin = 1050f, UpgSplashMin = 2100f, UpgDamage = 4000, Tint = new Color(1f, 0.45f, 0.1f) },

            // 28 May xəritəsinin möcüzə silahı: kontakt şəbəkəsinin cərəyanı - ildırım zombidən zombiyə keçir
            new WeaponDef { Id = Pantoqraf, Key = "pantoqraf", NameAz = "Pantoqraf", NameEn = "Pantograph", UpgNameAz = "Ali Gərginlik", UpgNameEn = "High Voltage",
                Class = WeaponClass.Wonder, Mode = FireMode.Semi, Damage = 3000, UpgDamage = 6000, HeadMult = 1f, Penetration = 1, FireRate = 0.9f, Mag = 3, Reserve = 15,
                Reload = 3.4f, ReloadEmpty = 3.4f, ReloadAdd = 2.1f, SpreadHip = 0.4f, SpreadAds = 0.15f, Range = 60, Recoil = 3f,
                Kind = DamageKind.Electric, Chain = 10, UpgChain = 24, ChainRange = 6.5f,
                InBox = false, BoxWeight = 2, UpgMag = 6, UpgReserve = 30, UpgEffect = UpgradeEffect.Shock, Tint = new Color(0.45f, 0.75f, 1f) },

            // ---- yeni sandıq silahları (Sketchfab CC-BY, tools/assets/weapons.json); modeli gəlməyibsə sandıqda çıxmır
            new WeaponDef { Id = Qobustan, Key = "qobustan", NameAz = "Qobustan S12", NameEn = "Gobustan S12", UpgNameAz = "Qobustan Tufanı", UpgNameEn = "Gobustan Storm",
                Class = WeaponClass.Shotgun, Mode = FireMode.Semi, Damage = 270, Pellets = 4, Penetration = 2, FalloffStart = 7.6f, FalloffEnd = 17.8f, MinDamage = 23,
                FireRate = 7.8f, Mag = 10, Reserve = 30, Reload = 3.05f, ReloadEmpty = 3.7f, ReloadAdd = 2.3f,
                SpreadHip = 6.0f, SpreadAds = 4.2f, Range = 25, Recoil = 3.2f, AdsFov = 55, InBox = true, BoxWeight = 8, ModelRequired = true,
                UpgMag = 10, UpgReserve = 50, UpgDamage = 560, UpgReload = 1.96f, UpgReloadEmpty = 2.4f, UpgReloadAdd = 1.4f, UpgFalloffStart = 10.2f, UpgFalloffEnd = 30.5f, UpgMinDamage = 48, Tint = new Color(0.14f, 0.14f, 0.15f) },

            new WeaponDef { Id = Sirvan, Key = "sirvan", NameAz = "Şirvan F1", NameEn = "Shirvan F1", UpgNameAz = "Şirvan Şahı", UpgNameEn = "Shirvan Shah",
                Class = WeaponClass.Rifle, Mode = FireMode.Auto, Damage = 140, HeadMult = 4, NeckMult = 4, Penetration = 4, FalloffStart = 40.6f, FalloffEnd = 63.5f, MinDamage = 100,
                FireRate = 12.5f, Mag = 30, Reserve = 240, Reload = 2.5f, ReloadEmpty = 2.97f, ReloadAdd = 1.3f,
                SpreadHip = 2.8f, SpreadAds = 0, Range = 110, Recoil = 1.1f, MoveMul = 0.95f, AdsFov = 50, AdsTime = 0.25f, InBox = true, BoxWeight = 10, ModelRequired = true,
                UpgMag = 30, UpgReserve = 360, UpgDamage = 195, UpgHeadMult = 5, UpgNeckMult = 5, UpgMinDamage = 150, Tint = new Color(0.2f, 0.21f, 0.2f) },

            new WeaponDef { Id = Lenkeran, Key = "lenkeran", NameAz = "Lənkəran SAW", NameEn = "Lankaran SAW", UpgNameAz = "Lənkəran Leysanı", UpgNameEn = "Lankaran Downpour",
                Class = WeaponClass.Lmg, Mode = FireMode.Auto, Damage = 195, HeadMult = 3, NeckMult = 2, Penetration = 5, FalloffStart = 31.8f, FalloffEnd = 76.2f, MinDamage = 90,
                FireRate = 12.5f, Mag = 100, Reserve = 400, Reload = 7, ReloadEmpty = 7, ReloadAdd = 4.8f,
                SpreadHip = 4.2f, SpreadAds = 0, Range = 120, Recoil = 1.4f, AdsFov = 45, AdsTime = 0.475f, MoveMul = 0.9f, InBox = true, BoxWeight = 8, ModelRequired = true,
                UpgMag = 100, UpgReserve = 600, UpgDamage = 225, UpgHeadMult = 4, UpgNeckMult = 3, UpgMinDamage = 120, Tint = new Color(0.22f, 0.22f, 0.18f) },

            // BO2-də gücləndirilmiş ağır snayper partlayıcı güllə atır
            new WeaponDef { Id = Susa, Key = "susa", NameAz = "Şuşa .50", NameEn = "Shusha .50", UpgNameAz = "Şuşa Qartalı", UpgNameEn = "Shusha Eagle",
                Class = WeaponClass.Sniper, Mode = FireMode.Semi, Damage = 600, HeadMult = 10, NeckMult = 10, TorsoMult = 1.5f, Penetration = 5, FalloffStart = 63.5f, FalloffEnd = 101.6f, MinDamage = 500,
                FireRate = 6.9f, Mag = 5, Reserve = 30, Reload = 3.1f, ReloadEmpty = 3.75f, ReloadAdd = 2.3f,
                SpreadHip = 7f, SpreadAds = 0, Range = 300, Recoil = 5.5f, AdsFov = 20, AdsTime = 0.4f, MoveMul = 0.95f, InBox = true, BoxWeight = 5, ModelRequired = true,
                UpgMag = 7, UpgReserve = 42, UpgDamage = 900, UpgTorsoMult = 3, UpgMinDamage = 900, Tint = new Color(0.12f, 0.12f, 0.12f) },

            new WeaponDef { Id = Xinaliq, Key = "xinaliq", NameAz = "Xınalıq 93", NameEn = "Khinalug 93", UpgNameAz = "Xınalıq Üçlüyü", UpgNameEn = "Khinalug Triad",
                Class = WeaponClass.Pistol, Mode = FireMode.Burst, Burst = 3, Damage = 160, HeadMult = 2, NeckMult = 2, Penetration = 2, FalloffStart = 12.7f, FalloffEnd = 45.7f, MinDamage = 100,
                FireRate = 15.6f, BurstGap = 0.14f, Mag = 15, Reserve = 105, Reload = 1.63f, ReloadEmpty = 1.8f, ReloadAdd = 1.1f,
                SpreadHip = 2.2f, SpreadAds = 0, Range = 80, Recoil = 1.0f, AdsFov = 60, AdsTime = 0.125f, InBox = true, BoxWeight = 10, ModelRequired = true,
                UpgMode = FireMode.Auto, UpgMag = 20, UpgReserve = 180, UpgDamage = 200, UpgMinDamage = 150, Tint = new Color(0.2f, 0.2f, 0.22f) },

            // revolver-ov tüfəngi: tapança kimi tutulur, ov tüfəngi kimi səslənir; gücləndirilmiş - yandırıcı saçma
            new WeaponDef { Id = Hakim, Key = "hakim", NameAz = "Hakim .410", NameEn = "Judge .410", UpgNameAz = "Ali Hakim", UpgNameEn = "High Judge",
                Class = WeaponClass.Pistol, SoundClass = WeaponClass.Shotgun, Mode = FireMode.Semi, Damage = 130, Pellets = 8, Penetration = 2, FalloffStart = 11.4f, FalloffEnd = 25.4f, MinDamage = 15,
                FireRate = 4.4f, Mag = 5, Reserve = 75, Reload = 2.6f, ReloadEmpty = 2.6f, ReloadAdd = 1.8f, SegStart = 1.7f, SegStep = 0.6f, SegAdd = 0.55f, SegEnd = 0.85f,
                SpreadHip = 5.5f, SpreadAds = 4f, Range = 20, Recoil = 3.5f, AdsFov = 60, AdsTime = 0.2f, InBox = true, BoxWeight = 8, ModelRequired = true,
                UpgMag = 5, UpgReserve = 100, UpgDamage = 350, UpgPellets = 12, UpgFalloffStart = 20.3f, UpgFalloffEnd = 38.1f, UpgMinDamage = 45, Tint = new Color(0.35f, 0.35f, 0.37f) },

            new WeaponDef { Id = Goygol, Key = "goygol", NameAz = "Göygöl MGL", NameEn = "Goygol MGL", UpgNameAz = "Göygöl Selləri", UpgNameEn = "Goygol Torrent",
                Class = WeaponClass.Launcher, Mode = FireMode.Semi, Kind = DamageKind.Explosive, Damage = 200,
                FireRate = 2.2f, Mag = 6, Reserve = 18, Reload = 2.5f, ReloadEmpty = 2.5f, ReloadAdd = 1.8f, SegStart = 1.9f, SegStep = 0.55f, SegAdd = 0.3f, SegEnd = 0.85f, Splash = 5.1f, SplashDamage = 450, SplashMin = 125, RoundBonus = true,
                SpreadHip = 1.6f, SpreadAds = 0.6f, Range = 80, Recoil = 2.4f, AdsFov = 55, AdsTime = 0.3f, MoveMul = 0.8f, InBox = true, BoxWeight = 6, ModelRequired = true,
                UpgMag = 6, UpgReserve = 48, UpgDamage = 600, UpgSplash = 5.1f, UpgSplashDamage = 900, UpgSplashMin = 125, Tint = new Color(0.24f, 0.25f, 0.2f) },

            // atılan bıçaq (BO2): bir atış, tiyə sancılır, bıçaq öldürməsi xalı; gücləndirilmiş - uzaqdan diriltmə
            new WeaponDef { Id = UcanBicaq, Key = "balistik", NameAz = "Uçan Bıçaq", NameEn = "Flying Blade", UpgNameAz = "Diriltmə Bıçağı", UpgNameEn = "Revival Blade",
                Class = WeaponClass.Pistol, Mode = FireMode.Semi, Kind = DamageKind.Melee, Ballistic = true, Damage = 500, HeadMult = 1.5f, NeckMult = 1.5f,
                FireRate = 2, Mag = 1, Reserve = 4, Reload = 1.1f, ReloadEmpty = 1.1f, ReloadAdd = 0.6f,
                SpreadHip = 0.9f, SpreadAds = 0.3f, Range = 45, Recoil = 0.6f, AdsFov = 55, InBox = true, BoxWeight = 6, ModelRequired = true,
                UpgMag = 1, UpgReserve = 9, UpgDamage = 1000, UpgHeadMult = 3, UpgNeckMult = 3, UpgTorsoMult = 1.5f, UpgLimbMult = 1.25f, Tint = new Color(0.3f, 0.3f, 0.32f) },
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

        /// <summary>Məsafəyə görə zərər əmsalı: BO2 kimi maxDamageRange-dən minDamageRange-ə qədər xətti azalır.</summary>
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
