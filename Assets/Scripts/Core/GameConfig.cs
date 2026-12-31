// Baku Quarantine - oyun balansı: raund axını, oyunçu, xal, zombi, power-up, sandıq, gücləndirmə.
// Mexanikalar janrın klassik qaydalarıdır, adlar yerlidir. Rəqəmlər öz balansımızdır, janrın klassik axınına yaxındır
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
        public const float BetweenRoundTime = 9f;       // raundlar arası

        // ================================================================ oyunçu
        public const float PlayerBaseHp = 100f;         // zombi zərbəsi 55: 2-ci zərbədə yıxılır
        public const float PlayerArmorHp = 240f;         // Zireh İçkisi: 5-ci zərbədə yıxılır
        public const float RegenDelay = 2.6f, RegenDelayLow = 4.6f, LowHealthFrac = 0.2f;
        public const float RegenPerSec = 180f;          // tam bərpa ~0.5 san
        public const float WalkSpeed = 4.9f, SprintSpeed = 7.1f;
        public const float CrouchSpeedMul = 0.6f, ProneSpeedMul = 0.25f, AdsSpeedMul = 0.65f, BackwardSpeedMul = 0.7f, StrafeSpeedMul = 0.8f;
        public const float CrawlSpeed = 1.0f;           // yıxılmış halda
        public const float StaminaSpeedMul = 1.07f;
        public const float SprintDuration = 4.4f, SprintDurationStamina = 8.5f;
        public const float SprintRecoverDelay = 1f, SprintRecoverRate = 1.2f;   // saniyə enerji / saniyə
        public const float JumpHeight = 1.0f;
        public const float DiveMinSprint = 0.25f, DiveForwardSpeed = 7.5f, DiveUpSpeed = 3.0f, DiveRecoverTime = 0.6f;
        public const float StandHeight = 1.8f, CrouchHeight = 1.25f, ProneHeight = 0.6f;
        public const float EyeStand = 1.62f, EyeCrouch = 1.05f, EyeProne = 0.38f, EyeDowned = 0.45f;
        public const float FallDamageMinHeight = 4.5f, FallDamagePerMeter = 22f;
        public const float BleedOutTime = 48f;
        public const float ReviveTime = 3f, ReviveTimeQuick = 1.5f, ReviveRange = 2.3f;
        public const float SoloQuickReviveTime = 10f;   // solo + Dirilmə İçkisi: özünü diriltmə
        public const int SoloQuickReviveUses = 3, SoloReviveCost = 500;
        public const float DownedPointLoss = 0.05f, BleedOutPointLoss = 0.10f;
        public const int MaxPerks = 4;
        public const float InteractRange = 2.6f;
        public const float MaxLookPitch = 85f;
        public const float ZoneSplit1 = 0.30f, ZoneSplit2 = 0.80f;   // İçərişəhər marşrut zonaları (build_map.py ilə eyni)
        public const float ExtractionRadius = 9f, ExtractionTime = 60f;

        // ================================================================ xal
        public const int StartPoints = 500;
        public const int PointsHit = 10;                 // öldürməyən hər zərbə
        public const int KillTorso = 60, KillLimb = 50, KillNeck = 80, KillHead = 110, KillMelee = 140, KillExplosive = 50;
        public const int NukePoints = 450, CarpenterPoints = 220, BoardPoints = 10, BossKillPoints = 500;

        /// <summary>pəncərə bərpasından bir raundda qazanıla biləcək maksimum xal.</summary>
        public static int RebuildCapPerRound(int round) => Mathf.Clamp(50 * round - 10, 40, 490);

        /// <summary>Öldürücü zərbənin ümumi xalı.</summary>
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

        // ================================================================ zombilər
        public const int MaxActiveZombies = 24;
        public const int MaxActiveZombiesLow = 18;       // zəif cihazda host üçün
        public const int PoolSize = 26;
        /// <summary>Yüngül hissə (Faig, 2026-12-31): bu raunda qədər zombi az, zəif və yavaşdır; boss, sürü, qonaq və xüsusi düşmən yoxdur.
        /// Sonra 5-8 raund ərzində addım-addım əvvəlki çətinliyə qayıdır, yuxarı raundlar dəyişməyib.</summary>
        public const int EasyRounds = 10;
        /// <summary>1-5: hamı yeriyir; 6-10: 5-10 zombidən biri qaçır (sprint yoxdur).</summary>
        public const int FirstRunRound = 6;
        public const float ZombieHitMax = 55f;           // 100 canla 2-ci, Zireh ilə (240) 5-ci zərbədə yıxılır (17-ci raunddan)
        /// <summary>Bir zərbə: əvvəl 21 (100 canla 5 zərbə), 8-10-cu raundda 25-26 (4 zərbə), 12-də 3, 16-dan 2.</summary>
        public static float ZombieHit(int round)
            => round <= EasyRounds ? 21f + 0.6f * (Mathf.Max(1, round) - 1) : Mathf.Min(ZombieHitMax, 26.4f + 4.1f * (round - EasyRounds));
        public const float ZombieAttackRange = 1.45f, ZombieAttackCooldown = 1.0f;
        /// <summary>İki zərbənin arası: yüngül raundlarda 1.4 s, 14-dən 1 s.</summary>
        public static float ZombieHitPause(int round) => ZombieAttackCooldown + Mathf.Clamp(0.1f * (EasyRounds + 4 - round), 0f, 0.4f);
        public const float WalkerSpeed = 0.75f, RunnerSpeed = 3.0f, SprinterSpeed = 4.7f, CrawlerSpeed = 0.45f;   // m/san; klip sürətlərinə yaxın. Sprinter oyunçunun yerişindən (4.9) bir az yavaşdır
        public const float ZombieRelocateDistance = 48f, ZombieRelocateTime = 14f, WalkerRelocateDistance = 30f, WalkerRelocateTime = 8f;
        public const float CrawlerDamageFrac = 0.1f, CrawlerChance = 0.5f;   // partlayış ayaqları qopara bilər
        public const int BoardsPerWindow = 6;
        public const float BoardTearTime = 1.15f, BoardRepairTime = 0.65f;

        static readonly int[] EasyCounts = { 6, 8, 10, 12, 15, 17, 19, 21, 23, 25 };

        /// <summary>Raundun zombi sayı: ilk 10 raund cədvəldən (6-25), 11-16 arası köhnə saya yaxınlaşır, sonra sürətlə artır.</summary>
        public static int ZombiesForRound(int round, int players)
        {
            round = Mathf.Max(1, round);
            if (round <= EasyRounds) return Mathf.FloorToInt(EasyCounts[round - 1] * (1f + 0.28f * Mathf.Max(0, players - 1)));
            float mult = round / 5f * round * 0.15f;
            float max = 23f + Mathf.Floor((players <= 1 ? 0.5f : players - 1) * 6f * mult);
            return Mathf.FloorToInt(max * Mathf.Lerp(0.78f, 1f, (round - EasyRounds) / 6f));
        }

        /// <summary>Eyni anda neçə zombi: 1-ci raundda 5, 10-da 14, 13-dən tam sürü (hər əlavə oyunçu +3).</summary>
        public static int AliveCap(int round, int players)
            => (round <= EasyRounds ? 4 + Mathf.Max(1, round) : 14 + 3 * (round - EasyRounds)) + 3 * Mathf.Max(0, players - 1);

        /// <summary>Zombi canı: 100, hər raundda +45 (10-da 505), sonra ×1.15 - 24-cü raundda köhnə əyriyə (980 × 1.09^n) çatır.</summary>
        public static float ZombieHealth(int round)
        {
            round = Mathf.Max(1, round);
            if (round <= EasyRounds) return 100f + 45f * (round - 1);
            return Mathf.Min(505f * Mathf.Pow(1.15f, round - EasyRounds), 980f * Mathf.Pow(1.09f, round - 9));
        }

        /// <summary>Sürət seçimi: 1-5 hamı yeriyir; 6-10 hər 5-10 zombidən biri qaçır; 11-dən yeriyən azalır, 13-dən sprint başlayır
        /// (18-də yeriyən qalmır, 21-də onda doqquzu sprint). "Asan": 10-a qədər qaçan yoxdur, sprint heç vaxt.</summary>
        public static ZombieGait RollGait(int round, bool easy = false)
        {
            float r = Random.value;
            if (easy) return r < Mathf.Clamp(0.06f * (round - EasyRounds), 0f, 0.6f) ? ZombieGait.Run : ZombieGait.Walk;
            GaitShare(round, out float walk, out float sprint);
            return r < walk ? ZombieGait.Walk : r < walk + sprint ? ZombieGait.Sprint : ZombieGait.Run;
        }

        /// <summary>Raundda yeriyən və sprint edənlərin payı (qalanı qaçır).</summary>
        public static void GaitShare(int round, out float walk, out float sprint)
        {
            sprint = Mathf.Clamp(0.1f * (round - 12), 0f, 0.95f);
            walk = round < FirstRunRound ? 1f : round <= EasyRounds ? 0.9f - 0.025f * (round - FirstRunRound) : Mathf.Clamp01(0.8f - 0.1f * (round - EasyRounds));
        }

        /// <summary>Yerdən çıxma və pəncərədən aşma müddəti: yeriyən zombi ağır-ağır, sprinter tez çıxır.</summary>
        public static float RiseTime(ZombieGait g) => g == ZombieGait.Walk ? 3.6f : g == ZombieGait.Run ? 2.6f : g == ZombieGait.Sprint ? 1.8f : 1.2f;
        public static float ClimbTime(ZombieGait g) => g == ZombieGait.Walk ? 2.3f : g == ZombieGait.Run ? 1.6f : 0.9f;
        public const float BossRiseTime = 2.0f;
        /// <summary>Raundun sonuncu zombisi sürətlənir: 6-dan qaçır, 11-dən sprint edir; 1-5-də yeriyir.</summary>
        public static bool LastRunner(int round, out ZombieGait gait) { gait = round > EasyRounds ? ZombieGait.Sprint : ZombieGait.Run; return round >= FirstRunRound; }

        public static float GaitSpeed(ZombieGait g) => g switch
        {
            ZombieGait.Run => RunnerSpeed,
            ZombieGait.Sprint => SprinterSpeed,
            ZombieGait.Crawl => CrawlerSpeed,
            _ => WalkerSpeed,
        };

        /// <summary>İki zombinin gəlməsi arası: 3.2 s-dən 10-cu raundda 2.0 s-ə; 15-dən əvvəlki əyri (2.1 s × 0.945^n, alt hədd 0.3).</summary>
        public static float SpawnDelay(int round)
        {
            round = Mathf.Max(1, round);
            float full = Mathf.Max(0.3f, 2.1f * Mathf.Pow(0.945f, round - 1));
            return round <= EasyRounds ? 3.2f - 0.13f * (round - 1) : Mathf.Max(full, 2.03f - 0.2f * (round - EasyRounds));
        }

        // ================================================================ power-up-lar
        public const int PowerUpFirstThreshold = 2200;   // komandanın ümumi xalı bu qədər artanda düşür
        public const float PowerUpThresholdMul = 1.12f;
        public const int PowerUpMaxPerRound = 4;
        public const float PowerUpRandomChance = 0.022f;   // hər öldürmədə təsadüfi şans
        public const float PowerUpLifetime = 28f, PowerUpBlinkAfter = 17f, PowerUpGrabRadius = 1.6f;
        public const float PowerUpDuration = 30f;         // Ani Ölüm, Qoşa Xal, Ucuz Bazar
        public const int CarpenterMinBrokenWindows = 5;
        public const float ZombieBloodTime = 30f;          // götürən oyunçunu zombilər görmür
        public const int StashMin = 200, StashMax = 1000;  // Xal Kisəsi: götürənə təsadüfi xal

        // ================================================================ avadanlıq
        public const float ShieldHp = 1500f, ShieldBashDamage = 1000f, ShieldBashRange = 2.4f, ShieldBashCooldown = 0.9f, ShieldBashWear = 0.02f;
        public const float TurbineLife = 120f, TurbineRadius = 8f, TurretGridRange = 60f;
        public const float TurretRange = 16f, TurretInterval = 0.16f, TurretFireLife = 60f, TurretDamage = 60f, TurretDamagePerRound = 14f;
        public const float LauncherRadius = 1.8f, LauncherCooldown = 3f, LauncherUses = 30f;

        // ================================================================ daimi inkişaf: bank, daimi üstünlüklər
        public const int BankStep = 1000, BankFee = 100, BankCap = 250000;
        /// <summary>Könüllü video: banka bonus və gündəlik say (Services).</summary>
        public const int AdBankPoints = 2000, AdBankPerDay = 5;
        /// <summary>Tək oyunda məğlubiyyətdən sonra video ilə neçə dəfə davam etmək olar.</summary>
        public const int ContinuesPerMatch = 3;
        /// <summary>Matçdan əvvəl baxılan video: oyuna bu qədər artıq xalla başlanır (matçda bir dəfə).</summary>
        public const int AdStartPoints = 1000;
        public const float PermaArmorHp = 90f, PermaHeadMul = 2f;
        public const int PermaArmorEarnRound = 5, PermaArmorMaxRound = 15, PermaDoubleEarn = 5000, PermaLuckyMul = 3, CashBackMax = 1000, PermaSniperPoints = 50;

        // ================================================================ qonaq düşmənlər: raund sayına girmir, ayrıca gəlir
        // Dəmir Dalğıc: zirehli, oyunçunu qarmaqla çəkir, yaxında alov; başına atəş qarmağı buraxdırır
        public const int HookFirstRound = EasyRounds + 2;
        public const float HookMinDist = 4.5f, HookMaxDist = 15f, HookWindup = 0.9f, HookMaxTime = 3f, HookPullSpeed = 6.5f, HookCooldown = 8f;
        public const float HookBreakFrac = 0.05f, HookHitDamage = 45f, FlameRange = 3.4f, FlameTime = 1.6f, FlameTick = 9f;
        // Kabus: can yox, xal oğurlayır; öldürüləndə oğurlanan xal qayıdır, 3 oğurluqdan sonra yox olur
        public const int GhostFirstRound = EasyRounds + 1, GhostStealMin = 50, GhostStealMax = 2000, GhostMaxSteals = 3;
        public const float GhostChance = 0.35f, GhostStealFrac = 0.1f;
        // Cərəyan Adam: güllə az təsir edir, bıçaq və EMP zəif yeridir; uzaqdan ildırım vurur
        public const int VoltFirstRound = EasyRounds + 3;
        public const float VoltChance = 0.3f, VoltRange = 14f, VoltCooldown = 4f, VoltDamage = 30f, VoltBulletMul = 0.15f, VoltMeleeMul = 4f;

        // ================================================================ xəritə içi tapşırıqlar
        public const int ChallengeHeadshots = 115, ChallengeSpend = 30000;
        public const int ChestSouls = 25;                  // bir ruh sandığı üçün
        public const float ChestRadius = 7f;
        // Bəxt Maşını: 1500 xala təsadüfi içki, bir neçə istifadədən sonra yerini dəyişir
        public const int FizzCost = 1500, FizzMinUses = 3;
        public const float FizzSpinTime = 4.5f, FizzPickTime = 10f, FizzMoveTime = 3f, FizzMoveChance = 0.4f;

        // ================================================================ sandıq və gücləndirmə
        public const int BoxCost = 1000, FireSaleBoxCost = 50;
        public const float BoxSpinTime = 4.2f, BoxPickTime = 11f, BoxMoveTime = 6f;
        public const int UpgradeCost = 5500, UpgradedAmmoCost = 4000;
        public const int RepackCost = 2200;              // gücləndirilmiş silaha təsadüfi əlavə (patron dolmur)
        public const float UpgradeTime = 3.6f, UpgradePickTime = 15f;

        /// <summary>Qutunun köçmə şansı: ilk 4 istifadədə yox; 4-8 arası 14%; ilk köçdən əvvəl 9-da mütləq;
        /// ilk köçdən sonra 9-13 arası 32%, sonra 48%.</summary>
        public static bool RollBoxMove(int usesHere, bool movedBefore)
        {
            if (usesHere < 4) return false;
            if (!movedBefore && usesHere >= 9) return true;
            if (usesHere < 9) return Random.value < 0.14f;
            if (!movedBefore) return false;
            return Random.value < (usesHere < 14 ? 0.32f : 0.48f);
        }

        // ================================================================ generatorlar
        public const int GeneratorCostPerPlayer = 200;
        public const float GeneratorCaptureTime = 30f, GeneratorRadius = 9f;
        public const int GeneratorRecaptureFirstRound = EasyRounds + 1;      // yüngül raundlarda hücum yoxdur
        public const float GeneratorRecaptureTime = 60f;

        // ================================================================ silah/avadanlıq
        public const int StartGrenades = 2, GrenadesPerRound = 2, MaxGrenades = 4, MaxTactical = 3;
        public const float GrenadeFuse = 3.5f, GrenadeRadius = 6.5f, GrenadeMaxDamage = 320f, GrenadeMinDamage = 80f, SemtexMinDamage = 60f;
        /// <summary>Maşın siqnalı (WorldState.Props): güllə ilə işə düşmə şansı, müddət, zombiləri çəkmə məsafəsi.</summary>
        public const float AlarmChance = 0.4f, AlarmTime = 9f, AlarmRadius = 16f;
        public const float DecoyLifetime = 8f, DecoyRadius = 18f, DecoyBlastRadius = 4.5f, DecoyBlastDamage = 5000f, DecoyBlastMin = 450f;
        public const float KnifeDamage = 145f, BowieDamage = 1080f, KnifeRange = 1.8f, KnifeLungeRange = 3.2f, KnifeCooldown = 0.5f;
        public const int BowieCost = 2800;
        public const int KastetCost = 5600; public const float KastetDamage = 1620f;      // elektrik kasteti
        // klassik avadanlığı: Semtex (yapışan, divardan), EMP (sandıqdan, zombiləri dondurur), Claymore (divardan mina, raundda +2)
        public const int SemtexCost = 300, ClaymoreCost = 900, MaxMines = 2;
        public const float SemtexFuse = 2f, EmpFuse = 1.4f, EmpRadius = 9f, EmpStun = 5f;
        // EMP radiusdakı içki maşınlarını söndürür (sahib olanlarda effekt də dayanır; tək oyunda Dirilmə İçkisi istisna),
        // sandığı/gücləndiricini dayandırır, yerdəki bonusları və sirenaları silir, partlayışa düşən oyunçunun HUD-u itir
        public const float EmpPerkRadius = 11f, EmpPerkOffTime = 45f, EmpHudTime = 4f;
        // Kərkəs Şərbəti: divar arxasından görmə məsafəsi, ölən zombidən yaşıl qaz (içində zombilər görmür)
        public const float KerkesSightRange = 28f, KerkesGasChance = 0.12f, KerkesGasRadius = 2.4f, KerkesGasLife = 12f, KerkesGasLinger = 2.5f;
        public const float ClaymoreArm = 1f, ClaymoreTrigger = 2.6f, ClaymoreRadius = 5.1f, ClaymoreDamage = 215f, ClaymoreMin = 55f;
        // qumbara hər zombiyə əlavə 100-200 + raund, mina 100-200 x raund, mərmi 0-100 x raund zərər verir
        public static float GrenadeBonus(int round) => Random.Range(100f, 200f) + round;
        public static float MineBonus(int round) => Random.Range(100f, 200f) * Mathf.Max(1, round);
        public static float RocketBonus(int round) => Random.Range(0f, 100f) * Mathf.Max(1, round);

        /// <summary>Klassik baxış bucağı (4:3 ekranda üfüqi) -> Unity-nin şaquli bucağı. 65 = şaquli 51 dərəcə.</summary>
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
        public const float BossSpeed = 3.2f, BossAggroRange = 7f, BossLockReach = 2.4f, BossLockTime = 1.8f, BossLockCooldown = 20f, BossLockGiveUp = 30f;
        public const float BossSlamRadius = 3.2f, BossSlamDamage = 70f;

        // ================================================================ Easter egg (İçərişəhər: Üç Möhür)
        // 1) bütün generatorlar → 2) üç möhürü oyat, hər biri yaxınında 12 zombi ruhu toplasın → 3) möhürləri götür
        // → 4) Qız Qalasında ritual, 60 s sağ qal → 5) evakuasiya (60 s) → qələbə
        public const int SealCount = 3, SealSoulsNeeded = 12;
        public const float SealSoulRadius = 7f, RitualTime = 60f, RitualHoldTime = 2.5f, SealHoldTime = 1.5f;
        // ikinci yol: şəhəri qoru (evakuasiya əvəzinə) - müddət yalnız oyunçu ocağın yanındadırsa gedir; sonda hamıya bütün içkilər
        public const float DefendTime = 75f, DefendRadius = 14f;

        // ================================================================ Təbərzin
        // hər daş şir yaxınında ölən 6 zombini yeyir; üçü də doyanda hər oyunçu Təbərzini götürə bilər: atılır, kəsir, qayıdır
        public const int HeadMeals = 6;
        public const float HeadRadius = 5.5f, AxeSpeed = 24f, AxeCooldown = 4f, AxeChargeA = 0.6f, AxeChargeB = 1.5f;
        /// <summary>Doldurma səviyyəsinə görə (0 - dərhal atılan): zərər, uçuş məsafəsi, kəsilən zombi sayı.</summary>
        public static readonly float[] AxeDamage = { 1000f, 1500f, 2000f }, AxeDist = { 14f, 22f, 32f };
        public static readonly int[] AxeHits = { 3, 6, 12 };

        // ================================================================ yanğın tələsi: cərəyan istəmir (qaz), zombi alışıb bir az sonra ölür
        public const int FireTrapCost = 1000;
        public const float FireTrapTime = 20f, FireTrapCooldown = 45f, FireTrapBurn = 1.4f, FireTrapPlayerDamage = 10f, FireTrapEliteDamage = 250f;

        // ================================================================ Zaman Bombası: qoyulan anın surəti, sonra həmin raunda qayıdış
        public const float TimeBombPause = 4f;
        public const int TimeBombWeight = 4;

        // ================================================================ dörd məşəl: möcüzə silahı pulsuz gücləndirən tapşırıq
        public const float TorchHitRadius = 1.7f;

        // ================================================================ snayper nəfəsi: nişanda bu qədər saniyə sabit, sonra əl titrəyir
        public const float BreathTime = 4f, BreathRecover = 1.6f, SwayDegrees = 0.55f;

        // ================================================================ "Asan" çətinlik
        public const float EasyHealth = 0.7f, EasyCount = 0.75f, EasyPlayerHp = 50f;
    }
}
