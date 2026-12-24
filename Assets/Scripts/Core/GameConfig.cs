// Baku Quarantine - BO2 Zombies balansı: raund axını, oyunçu, xal, zombi, power-up, sandıq, gücləndirmə.
// Mexanikalar BO2-dəki kimidir, adlar yerlidir. Rəqəmlər BO1/BO2 skriptləri və icma ölçmələrinə əsaslanır
// (bax docs/DESIGN.md). Silahlar: Weapons.cs, içkilər: Perks.cs, power-up-lar: PowerUps.cs, xəritələr: Maps.cs.
using UnityEngine;

namespace BakuQuarantine.Core
{
    public enum GameState : byte { WaitingForPlayers, RoundBreak, RoundActive, Extraction, MatchEnded }
    public enum LifeState : byte { Alive, Downed, Dead }
    public enum MatchResult : byte { None, Victory, Defeat }
    public enum Stance : byte { Stand, Crouch, Prone }
    public enum HitZone : byte { Torso, Head, Neck, Arm, Leg }
    public enum DamageKind : byte { Bullet, Melee, Explosive, Wonder, Electric, Fire, Nuke, Generic }
    public enum ZombieGait : byte { Walk, Run, Sprint, Crawl }

    public static class GameConfig
    {
        // ================================================================ raund axını
        public const float FirstRoundDelay = 6f;        // oyun başlayandan 1-ci raunda qədər
        public const float BetweenRoundTime = 10f;      // BO2: raundlar arası

        // ================================================================ oyunçu
        public const float PlayerBaseHp = 100f;         // zombi zərbəsi 60: 2-ci zərbədə yıxılır
        public const float PlayerJuggHp = 250f;         // Zireh İçkisi: 5-ci zərbədə yıxılır
        public const float RegenDelay = 2.4f, RegenDelayLow = 5f, LowHealthFrac = 0.2f;
        public const float RegenPerSec = 200f;          // BO2: tam bərpa ~0.5 san
        public const float WalkSpeed = 4.83f, SprintSpeed = 7.24f;   // BO2: 190 düym/san, qaçış x1.5
        public const float CrouchSpeedMul = 0.6f, ProneSpeedMul = 0.25f, AdsSpeedMul = 0.65f, BackwardSpeedMul = 0.7f, StrafeSpeedMul = 0.8f;
        public const float CrawlSpeed = 1.0f;           // yıxılmış halda
        public const float StaminUpSpeedMul = 1.07f;
        public const float SprintDuration = 4f, SprintDurationStaminUp = 8f;
        public const float SprintRecoverDelay = 1f, SprintRecoverRate = 1.2f;   // saniyə enerji / saniyə
        public const float JumpHeight = 1.0f;
        public const float DiveMinSprint = 0.25f, DiveForwardSpeed = 7.5f, DiveUpSpeed = 3.0f, DiveRecoverTime = 0.6f;
        public const float StandHeight = 1.8f, CrouchHeight = 1.25f, ProneHeight = 0.6f;
        public const float EyeStand = 1.62f, EyeCrouch = 1.05f, EyeProne = 0.38f, EyeDowned = 0.45f;
        public const float FallDamageMinHeight = 4.5f, FallDamagePerMeter = 22f;
        public const float BleedOutTime = 45f;
        public const float ReviveTime = 3f, ReviveTimeQuick = 1.5f, ReviveRange = 2.3f;
        public const float SoloQuickReviveTime = 10f;   // solo + Dirilmə İçkisi: özünü diriltmə
        public const int SoloQuickReviveUses = 3, SoloQuickReviveCost = 500;
        public const float DownedPointLoss = 0.05f, BleedOutPointLoss = 0.10f;
        public const int MaxPerks = 4;
        public const float InteractRange = 2.6f;
        public const float MaxLookPitch = 85f;
        public const float ZoneSplit1 = 0.30f, ZoneSplit2 = 0.80f;   // İçərişəhər marşrut zonaları (build_map.py ilə eyni)
        public const float ExtractionRadius = 9f, ExtractionTime = 60f;

        // ================================================================ xal (BO2)
        public const int StartPoints = 500;
        public const int PointsHit = 10;                 // öldürməyən hər zərbə
        public const int KillTorso = 60, KillLimb = 50, KillNeck = 70, KillHead = 100, KillMelee = 130, KillExplosive = 50;
        public const int NukePoints = 400, CarpenterPoints = 200, BoardPoints = 10, BossKillPoints = 500;

        /// <summary>BO2: pəncərə bərpasından bir raundda qazanıla biləcək maksimum xal.</summary>
        public static int RebuildCapPerRound(int round) => Mathf.Clamp(50 * round - 10, 40, 490);

        /// <summary>Öldürücü zərbənin ümumi xalı (BO2 cədvəli).</summary>
        public static int KillPoints(HitZone zone, DamageKind kind)
        {
            switch (kind)
            {
                case DamageKind.Melee: return KillMelee;
                case DamageKind.Explosive:
                case DamageKind.Wonder:
                case DamageKind.Fire:
                case DamageKind.Electric: return KillExplosive;
                case DamageKind.Nuke: return 0;
            }
            switch (zone)
            {
                case HitZone.Head: return KillHead;
                case HitZone.Neck: return KillNeck;
                case HitZone.Arm:
                case HitZone.Leg: return KillLimb;
                default: return KillTorso;
            }
        }

        // ================================================================ zombilər (BO2)
        public const int MaxActiveZombies = 24;
        public const int MaxActiveZombiesLow = 18;       // zəif cihazda host üçün
        public const int PoolSize = 26;
        public const float ZombieHitDamage = 60f;        // BO2: 100 canla 2-ci, Zireh ilə (250) 5-ci zərbədə yıxılır
        public const float ZombieAttackRange = 1.45f, ZombieAttackCooldown = 1.0f;
        public const float WalkerSpeed = 0.85f, RunnerSpeed = 3.0f, SprinterSpeed = 4.7f, CrawlerSpeed = 0.45f;   // m/san; klip sürətlərinə yaxın. Sprinter oyunçunun yerişindən (4.83) bir az yavaşdır
        public const float ZombieRelocateDistance = 48f, ZombieRelocateTime = 14f;
        public const float CrawlerDamageFrac = 0.1f, CrawlerChance = 0.5f;   // partlayış ayaqları qopara bilər
        public const int BoardsPerWindow = 6;
        public const float BoardTearTime = 1.15f, BoardRepairTime = 0.65f;

        /// <summary>BO2 zombi sayı düsturu.</summary>
        public static int ZombiesForRound(int round, int players)
        {
            float max = 24f;
            float mult = round / 5f;
            if (mult < 1f) mult = 1f;
            if (round >= 10) mult *= round * 0.15f;
            if (players <= 1) max += Mathf.Floor(0.5f * 6f * mult);
            else max += Mathf.Floor((players - 1) * 6f * mult);
            switch (round)
            {
                case 1: max *= 0.25f; break;
                case 2: max *= 0.3f; break;
                case 3: max *= 0.5f; break;
                case 4: max *= 0.7f; break;
                case 5: max *= 0.9f; break;
            }
            return Mathf.Max(1, Mathf.FloorToInt(max));
        }

        /// <summary>BO2 zombi canı: 150, hər raundda +100 (9-a qədər), 10-dan sonra ×1.1.</summary>
        public static float ZombieHealth(int round)
        {
            if (round < 10) return 150f + 100f * (Mathf.Max(1, round) - 1);
            float h = 950f;
            for (int r = 10; r <= round; r++) h *= 1.1f;
            return h;
        }

        /// <summary>BO1/BO2 sürət seçimi: move_speed = raund×8, rand(move_speed, move_speed+35): ≤35 yeriyir, ≤70 qaçır, qalanı sprint.
        /// 1-ci raundda move_speed = 1-dir (BO2 _zm.gsc): hamı yeriyir. "Asan": raund×2, aralıq 25, sprint yoxdur.</summary>
        public static ZombieGait RollGait(int round, bool easy = false)
        {
            int ms = round <= 1 ? 1 : round * (easy ? 2 : 8);
            int r = Random.Range(ms, ms + (easy ? 25 : 35));
            return r <= 35 ? ZombieGait.Walk : r <= 70 || easy ? ZombieGait.Run : ZombieGait.Sprint;
        }

        /// <summary>Yerdən çıxma və pəncərədən aşma müddəti: BO2-də də yeriyən zombi ağır-ağır, sprinter tez çıxır.</summary>
        public static float RiseTime(ZombieGait g) => g == ZombieGait.Walk ? 3.6f : g == ZombieGait.Run ? 2.6f : g == ZombieGait.Sprint ? 1.8f : 1.2f;
        public static float ClimbTime(ZombieGait g) => g == ZombieGait.Walk ? 2.3f : g == ZombieGait.Run ? 1.6f : 0.9f;
        public const float BossRiseTime = 2.0f;
        /// <summary>BO2: 4-cü raunddan raundun sonuncu zombisi qaçmağa başlayır.</summary>
        public const int LastRunnerFromRound = 4;

        public static float GaitSpeed(ZombieGait g) => g switch
        {
            ZombieGait.Run => RunnerSpeed,
            ZombieGait.Sprint => SprinterSpeed,
            ZombieGait.Crawl => CrawlerSpeed,
            _ => WalkerSpeed,
        };

        /// <summary>BO2: spawn gecikməsi 2.0 san, hər raund ×0.95 (mobil üçün alt hədd 0.3).</summary>
        public static float SpawnDelay(int round) => Mathf.Max(0.3f, 2.0f * Mathf.Pow(0.95f, Mathf.Max(1, round) - 1));

        // ================================================================ power-up-lar (BO2)
        public const int PowerUpFirstThreshold = 2000;   // komandanın ümumi xalı bu qədər artanda düşür
        public const float PowerUpThresholdMul = 1.14f;
        public const int PowerUpMaxPerRound = 4;
        public const float PowerUpRandomChance = 0.02f;   // hər öldürmədə təsadüfi şans
        public const float PowerUpLifetime = 26f, PowerUpBlinkAfter = 15f, PowerUpGrabRadius = 1.6f;
        public const float PowerUpDuration = 30f;         // Ani Ölüm, Qoşa Xal, Ucuz Bazar
        public const int CarpenterMinBrokenWindows = 5;
        public const float ZombieBloodTime = 30f;          // Origins: götürən oyunçunu zombilər görmür
        public const int StashMin = 200, StashMax = 1000;  // Xal Kisəsi (Origins "Blood Money"): götürənə təsadüfi xal

        // ================================================================ avadanlıq (BO2 buildables)
        public const float ShieldHp = 1500f, ShieldBashDamage = 1000f, ShieldBashRange = 2.4f, ShieldBashCooldown = 0.9f, ShieldBashWear = 0.02f;
        public const float TurbineLife = 120f, TurbineRadius = 8f, TurretGridRange = 60f;
        public const float TurretRange = 16f, TurretInterval = 0.16f, TurretFireLife = 60f, TurretDamage = 60f, TurretDamagePerRound = 14f;
        public const float LauncherRadius = 1.8f, LauncherCooldown = 3f, LauncherUses = 30f;

        // ================================================================ daimi inkişaf (BO2): bank, daimi üstünlüklər
        public const int BankStep = 1000, BankFee = 100, BankCap = 250000;
        /// <summary>Könüllü video: banka bonus və gündəlik say (Services).</summary>
        public const int AdBankPoints = 2000, AdBankPerDay = 5;
        public const float PermaArmorHp = 90f, PermaHeadMul = 2f;
        public const int PermaArmorEarnRound = 5, PermaArmorMaxRound = 15, PermaDoubleEarn = 5000, PermaLuckyMul = 3, CashBackMax = 1000, PermaSniperPoints = 50;

        // ================================================================ qonaq düşmənlər (BO2): raund sayına girmir, ayrıca gəlir
        // Dəmir Dalğıc (Panzer Soldat): zirehli, oyunçunu qarmaqla çəkir, yaxında alov; başına atəş qarmağı buraxdırır
        public const int HookFirstRound = 8;
        public const float HookMinDist = 4.5f, HookMaxDist = 15f, HookWindup = 0.9f, HookMaxTime = 3f, HookPullSpeed = 6.5f, HookCooldown = 8f;
        public const float HookBreakFrac = 0.05f, HookHitDamage = 45f, FlameRange = 3.4f, FlameTime = 1.6f, FlameTick = 9f;
        // Kabus (Buried ruhu): can yox, xal oğurlayır; öldürüləndə oğurlanan xal qayıdır, 3 oğurluqdan sonra yox olur
        public const int GhostFirstRound = 5, GhostStealMin = 50, GhostStealMax = 2000, GhostMaxSteals = 3;
        public const float GhostChance = 0.35f, GhostStealFrac = 0.1f;
        // Cərəyan Adam (Avogadro): güllə az təsir edir, bıçaq və EMP zəif yeridir; uzaqdan ildırım vurur
        public const int VoltFirstRound = 10;
        public const float VoltChance = 0.3f, VoltRange = 14f, VoltCooldown = 4f, VoltDamage = 30f, VoltBulletMul = 0.15f, VoltMeleeMul = 4f;

        // ================================================================ xəritə içi tapşırıqlar (Origins)
        public const int ChallengeHeadshots = 115, ChallengeSpend = 30000;
        public const int ChestSouls = 25;                  // bir ruh sandığı üçün
        public const float ChestRadius = 7f;
        // Bəxt Maşını (Der Wunderfizz): 1500 xala təsadüfi içki, bir neçə istifadədən sonra yerini dəyişir
        public const int FizzCost = 1500, FizzMinUses = 3;
        public const float FizzSpinTime = 4.5f, FizzPickTime = 10f, FizzMoveTime = 3f, FizzMoveChance = 0.4f;

        // ================================================================ sandıq və gücləndirmə (BO2)
        public const int BoxCost = 950, FireSaleBoxCost = 10;
        public const float BoxSpinTime = 4.2f, BoxPickTime = 12f, BoxMoveTime = 6f;
        public const int UpgradeCost = 5000, UpgradedAmmoCost = 4500;
        public const int RepackCost = 2000;              // BO2: gücləndirilmiş silaha təsadüfi əlavə (patron dolmur)
        public const float UpgradeTime = 3.6f, UpgradePickTime = 15f;

        /// <summary>BO1/BO2 "oyuncaq ayı" şansı: ilk 4 istifadədə yox; 4-7 arası 15%; ilk köçdən əvvəl 8-də mütləq;
        /// ilk köçdən sonra 8-12 arası 30%, 13+ 50%.</summary>
        public static bool RollBoxMove(int usesHere, bool movedBefore)
        {
            if (usesHere < 4) return false;
            if (!movedBefore && usesHere >= 8) return true;
            if (usesHere < 8) return Random.value < 0.15f;
            if (!movedBefore) return false;
            return Random.value < (usesHere < 13 ? 0.30f : 0.50f);
        }

        // ================================================================ generatorlar (Origins tipli)
        public const int GeneratorCostPerPlayer = 200;
        public const float GeneratorCaptureTime = 30f, GeneratorRadius = 9f;
        public const int GeneratorRecaptureFirstRound = 6;
        public const float GeneratorRecaptureTime = 60f;

        // ================================================================ silah/avadanlıq
        public const int StartGrenades = 2, GrenadesPerRound = 2, MaxGrenades = 4, MaxTactical = 3;
        public const float GrenadeFuse = 3.5f, GrenadeRadius = 6.5f, GrenadeMaxDamage = 300f, GrenadeMinDamage = 75f, SemtexMinDamage = 55f;
        public const float DecoyLifetime = 8f, DecoyRadius = 18f, DecoyBlastRadius = 4.5f, DecoyBlastDamage = 5000f, DecoyBlastMin = 450f;
        public const float KnifeDamage = 150f, BowieDamage = 1000f, KnifeRange = 1.8f, KnifeLungeRange = 3.2f, KnifeCooldown = 0.5f;
        public const int BowieCost = 3000;
        public const int GalvaCost = 6000; public const float GalvaDamage = 1500f;      // elektrik kasteti (BO2 Galvaknuckles)
        // BO2 avadanlığı: Semtex (yapışan, divardan), EMP (sandıqdan, zombiləri dondurur), Claymore (divardan mina, raundda +2)
        public const int SemtexCost = 250, ClaymoreCost = 1000, MaxMines = 2;
        public const float SemtexFuse = 2f, EmpFuse = 1.4f, EmpRadius = 9f, EmpStun = 5f;
        // BO2: EMP radiusdakı içki maşınlarını söndürür (sahib olanlarda effekt də dayanır; tək oyunda Dirilmə İçkisi istisna),
        // sandığı/gücləndiricini dayandırır, yerdəki bonusları və sirenaları silir, partlayışa düşən oyunçunun HUD-u itir
        public const float EmpPerkRadius = 11f, EmpPerkOffTime = 45f, EmpHudTime = 4f;
        // Kərkəs Şərbəti (BO2 Vulture Aid): divar arxasından görmə məsafəsi, ölən zombidən yaşıl qaz (içində zombilər görmür)
        public const float VultureSightRange = 28f, VultureGasChance = 0.12f, VultureGasRadius = 2.4f, VultureGasLife = 12f, VultureGasLinger = 2.5f;
        public const float ClaymoreArm = 1f, ClaymoreTrigger = 2.6f, ClaymoreRadius = 5.1f, ClaymoreDamage = 200f, ClaymoreMin = 50f;
        // BO2: qumbara hər zombiyə əlavə 100-200 + raund, mina 100-200 x raund, mərmi 0-100 x raund zərər verir
        public static float GrenadeBonus(int round) => Random.Range(100f, 200f) + round;
        public static float MineBonus(int round) => Random.Range(100f, 200f) * Mathf.Max(1, round);
        public static float RocketBonus(int round) => Random.Range(0f, 100f) * Mathf.Max(1, round);

        /// <summary>CoD baxış bucağı (4:3 ekranda üfüqi) -> Unity-nin şaquli bucağı. BO2 konsolda 65 = şaquli 51 dərəcə.</summary>
        public static float VFov(float cod) => 2f * Mathf.Atan(Mathf.Tan(cod * 0.5f * Mathf.Deg2Rad) * 0.75f) * Mathf.Rad2Deg;
        public const float PenetrationFalloff = 0.75f;
        public const float FlopperBlastRadius = 5f, FlopperBlastDamage = 1500f;
        public const float CherryRadius = 4f, CherryMaxDamage = 1000f, CherryCooldown = 3f;
        public const float WhosWhoTime = 45f;

        // ================================================================ boss: Qala Keşikçisi (İçərişəhər)
        // Kaska başı qoruyur (atəşin 25%-i keçir), gövdə zirehi güllənin 35%-ni keçirir. Oyunçu yaxında deyilsə
        // içki maşınlarını / sandığı / gücləndiricini kilidləyir - açmaq 2000 xal.
        public const int BossUnlockCost = 2000;
        public const float BossHelmetFrac = 0.22f, BossHelmetPassThrough = 0.25f, BossBodyArmor = 0.35f;
        public const float BossSpeed = 3.2f, BossAggroRange = 7f, BossLockReach = 2.4f, BossLockTime = 1.8f, BossLockCooldown = 20f;
        public const float BossSlamRadius = 3.2f, BossSlamDamage = 70f;

        // ================================================================ Easter egg (İçərişəhər: Üç Möhür)
        // 1) bütün generatorlar → 2) üç möhürü oyat, hər biri yaxınında 12 zombi ruhu toplasın → 3) möhürləri götür
        // → 4) Qız Qalasında ritual, 60 s sağ qal → 5) evakuasiya (60 s) → qələbə
        public const int SealCount = 3, SealSoulsNeeded = 12;
        public const float SealSoulRadius = 7f, RitualTime = 60f, RitualHoldTime = 2.5f, SealHoldTime = 1.5f;
        // ikinci yol: şəhəri qoru (evakuasiya əvəzinə) - müddət yalnız oyunçu ocağın yanındadırsa gedir; sonda hamıya bütün içkilər
        public const float DefendTime = 75f, DefendRadius = 14f;

        // ================================================================ Təbərzin (BO2 Hell's Retriever)
        // hər daş şir yaxınında ölən 6 zombini yeyir; üçü də doyanda hər oyunçu Təbərzini götürə bilər: atılır, kəsir, qayıdır
        public const int HeadMeals = 6;
        public const float HeadRadius = 5.5f, AxeSpeed = 24f, AxeCooldown = 4f, AxeChargeA = 0.6f, AxeChargeB = 1.5f;
        /// <summary>Doldurma səviyyəsinə görə (0 - dərhal atılan): zərər, uçuş məsafəsi, kəsilən zombi sayı.</summary>
        public static readonly float[] AxeDamage = { 1000f, 1500f, 2000f }, AxeDist = { 14f, 22f, 32f };
        public static readonly int[] AxeHits = { 3, 6, 12 };

        // ================================================================ yanğın tələsi: cərəyan istəmir (qaz), zombi alışıb bir az sonra ölür
        public const int FireTrapCost = 1000;
        public const float FireTrapTime = 20f, FireTrapCooldown = 45f, FireTrapBurn = 1.4f, FireTrapPlayerDamage = 10f, FireTrapEliteDamage = 250f;

        // ================================================================ Zaman Bombası (BO2 Buried): qoyulan anın surəti, sonra həmin raunda qayıdış
        public const float TimeBombPause = 4f;
        public const int TimeBombWeight = 4;

        // ================================================================ dörd məşəl: möcüzə silahı pulsuz gücləndirən tapşırıq
        public const float TorchHitRadius = 1.7f;

        // ================================================================ snayper nəfəsi: nişanda bu qədər saniyə sabit, sonra əl titrəyir
        public const float BreathTime = 4f, BreathRecover = 1.6f, SwayDegrees = 0.55f;

        // ================================================================ "Asan" çətinlik (BO2 Easy)
        public const float EasyHealth = 0.7f, EasyCount = 0.75f, EasyPlayerHp = 50f;
    }
}
