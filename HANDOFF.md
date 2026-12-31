# Növbəti sessiya üçün qeyd (2026-12-22, axşam)

> Əvvəlcə `docs/DESIGN.md`: qərarlar və bütün mexanikalar oradadır.

## Vəziyyət
- İki mərhələ bitib: oyun mexanikaları (8 faza) və qalan işlər (8 faza: səhvlər, co-op, tapşırıq silahı və Zaman Bombası, yeni oyunçu, 28 May tam testi, xidmətlər, Google Play hazırlığı, son APK).
- **Reklam (yalnız könüllü video, Faig 2026-12-24):** məğlubiyyətdən sonra 3 davam (`GameConfig.ContinuesPerMatch`), matç sonu öldürmələr rütbəyə 2 qat (`MatchJournal.TakeDouble`, tək oyun), matçdan əvvəl +1000 xal (`Services.StartBonus`, Tək oyunçu və Onlayn ekranında), bank +2000 (gündə 5). Açıq otaqda video göstərilmir: oyun dayanır, bağlantı kəsilərdi. Özü açılan reklam yoxdur - mağaza mətni və məxfilik səhifəsi bunu vəd edir.
- **Mağaza yığımı (2026-12-24):** Faig-ə verilən fayl `Karantin-1.0.49-ikonlu.aab` (versionCode 50), budaq `magaza` (d3199f9 = f78e6e6 + iki düzəliş). Private `aab` budağındakı 49 ikonsuzdur: Unity adaptiv ikonu yığıma salmırdı, ikon AAB-a sonradan qoyulub yenidən imzalanıb (`tools/store/patch_aab.py`); növbəti yığımlarda `Editor/Setup/AppIcon.cs` özü yazır. Emulatorda açılır, ikon düzgündür. Yoxlanıb: imza SHA1 05:A2:3A:BE…, target 36, min 26, 16 KB səhifə, AdMob/Firebase/Play Games içində, co-op 0 səhv, internet otağı (Relay) işləyir, host dəyişir. Mağazaya düzəliş lazım olsa `magaza` budağında et, yeni imkanlar `main`-də qalsın.
- **Canlandırma (2026-12-24, növbəti versiya; mağazaya gedən 1.0.49 AAB-da YOXDUR):** Faig seçib: bonusların 3D modelləri və adı, küçə canlıları və külək, sınan əşyalar, şimşək və helikopter, əks-səda və radio, xüsusi hava raundları, səsli replikalar (ElevenLabs). Seçməyib: fərqli zombi davranışı, son öldürmədə yavaş çəkiliş.
  - Modellər: `tools/blender/town/{pickups,life,life_place,newspaper}.py` → private `Assets/Models/Town/{Pickups,Life}.fbx`, `Life_<xəritə>.json`, `Assets/Art/Town/T_Newspaper.png`; `GameSetup.Life.cs` onlardan `Resources/Pickups` və `Resources/Life` qurur.
  - Runtime (hamısını `MapRuntime` əlavə edir): `StreetLife` (ip, paltar - `Cloth.shader`, lampa, sınanlar, radio, siqnal), `StreetLife.Critters` (qarğa, siçovul, qəzet), `SkyFx` (şimşək, helikopter, raund havası; ay, duman, göy və ekspozisiyanı YALNIZ o dəyişir), `EchoZone` (reverb), şəbəkə: `WorldState.Props`, `GameStateManager.Mood`. Sınanların kolliziyası yoxdur, güllə `StreetLife.Bullet` ilə yoxlanır. `Protocol` 5 oldu: köhnə və yeni versiya bir otağa düşmür.
  - Səslər hələ sintezdir (`ProcAudio`), real fayl `Resources/Audio/World/{Crow,Flap,Rat,JarBreak,GlassBreak,Thunder,CarAlarm,RadioStatic,Heli}` qovluğuna qoyulsa, o çalınır. Replikalar: `tools/voice/lines.py` ElevenLabs üçün mətn yığır, `split.py` gələn faylı cümlələrə bölür.
  - Sınaq APK-sı 1.0.53 (e14950e, 24 dekabr): 28 May 0 səhv, co-op 0 səhv, internet otağı 3 dəfə dalbadal 0 səhv, emulatorda açılır. Açıq qeyd: "Boss obyekt kilidlədi" yoxlaması 7 yığımdan birində alınmadı, səbəbi məlum deyil (testə mövqe/mərhələ yazısı əlavə olunub).
  - Test: tüstü testi addım 220-224 (`SmokeTest.Life.cs`), kadrlar `Shots/store/lf_*.jpg`. Commit mesajında `[town]` olanda sürətli yoxlama tam yığımla yanaşı gedir, nəticə `logs-town` və `shots-town` budaqlarındadır.
- **Google Play buraxılışı (2026-12-24):** AdMob (razılıq mesajı dərc olunub), Firebase (`karantin-azerbaycan`) və Play Games layihələri açılıb, ID-lər `ci/services.id`-dədir. Play Console-da saxlanıb, yoxlamaya GÖNDƏRİLMƏYİB: 3 dildə mətn, ikon, banner, 8 yeni kadr (telefon, 7 və 10 düym), qapalı test (3 siyahı, Azərbaycan və Türkiyə), Ads, Advertising ID, Data safety (silinmə linki = məxfilik səhifəsi), yaş reytinqi (IARC 16+, PEGI 16, USK 18, ESRB M; Koreya rədd edib, ora buraxmırıq). Play Games: OAuth ekranı, test SHA-1 ilə Android credential qaralamada, dərc olunmayıb. Məxfilik səhifəsi dərc olunub. İmza açarı private repoda `ci/upload.keystore`. Unity Cloud: layihə `Karantin Azerbaycan` açılıb, Relay və Lobby hazırdır, ID `ci/online.id`-dədir; iki prosesli internet testi `CoopOnline.cs` (CI: `2k_online`, `coop=1` olanda). Qalıb: `google-services.json` (private repo, kök), imzalı AAB (`aab=1`), AAB yüklənəndən sonra mağazanın SHA-1-i ilə ikinci credential, Play Games dərci, Alpha buraxılışı (Faig-in ayrıca təsdiqi ilə).
- Faig-dən gözlənilən: bax DESIGN "Açıq işlər". ID-lər gələndə: `ci/services.id`, `ci/online.id`, private repoda kökdə `google-services.json`; sonra `services_test=0` ilə adi yığım.
- İnternet otağında host dəyişməsi (`RelayManager.Watch`, `HostMigration.WaitForRoom`) `CoopOnline.cs` testi ilə yoxlanır (2026-12-24-də yazılıb, ilk nəticə yığım 51558500661-də).

## Testlər (`ci/unity.trigger`)
- `SmokeTest.cs` (0-15, 30, 50), `SmokeTest.Rules.cs` (60-98), `SmokeTest.Quests.cs` (200-214): bir oyunda ardıcıl gedir, sonda video ilə davam (3 hüquq), bank bonusu, 2 qat rütbə və başlanğıc bonusu (10-17). `may28=1` eyni testi 28 May-da işlədir.
- `coop=1` iki proses (qoşulma, alış, diriltmə, çıxıb qayıtmaq, host dəyişməsi); `coop=2` üç proses (iki dəfə host dəyişməsi, köhnə hostun qayıtması); `coop=3` hər ikisi.
- `smoke=0` İçərişəhər tüstü testini ötürür (yalnız başqa mərhələ yoxlananda; son yığımda həmişə 1).
- `store=1` Google Play kadrları (`Shots/store`, `shots` budağında `store/`), yazılı variant: `tools/store/shots.py`.
- `services_test=1` Google-un sınaq ID-ləri ilə Gradle yoxlaması, `online_check=1` + `compile=1` internet otağı kodunun kompilyasiyası.
- Müddət: yalnız test ~25-30 dəq, bake ilə +15 dəq, IL2CPP yığımı +25-35 dəq.
- **Emulator** (`ci/emulator.trigger` → `.github/workflows/emulator.yml`, ~8 dəq): private reponun `apk` budağındakı APK-nı Android emulatorunda açır, menyudan oyuna keçir, arxa fona atıb qaytarır, saxlanmış oyundan davam edir; kadrlar, log və yaddaş bölgüsü `emu` budağında. FPS ~1-dir (proqram renderi), sürət göstəricisi deyil. `gpu=swangle` istifadə et: köhnə `swiftshader` 261 uniform limitinə görə səhv şəkil verir. APK surəti yalnız orada dəyişdirilir (`tools/ci/emu_patch.py`).

## Yığım və buraxılış
- APK sabit sınaq açarı ilə imzalanır (private repo `ci/debug.keystore`): yeni APK köhnənin üstünə qurulur. Versiya nömrəsi = workflow-un `run_number`-i.
- Google Play: `build=1 aab=1`; `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASS`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASS` secret-ləri, yoxdursa private repodakı `ci/upload.keystore` + `ci/upload.env` işlənir. AAB private reponun `aab` budağına yazılır.
- Mağaza mətnləri `docs/store/{az,tr,en}.txt`, ikon və banner private repoda `store/` və `Assets/Art/Icon` (yaradan skriptlər `tools/store/`).
- 400 MiB-dan böyük APK söhbətə iki hissə ilə göndərilir (`.001`, `.002` + `birlesdir.bat`).

# Əvvəlki qeyd (2026-12-04)

> Dizayn qərarları (oyun mexanikaları, qrafika, realizm, asset-lər, lisenziya): əvvəlcə `docs/DESIGN.md`-ni oxu.
> Asset-lərin oyuna bağlanması: `docs/ASSETS.md`.

## Son vəziyyət
- oyun mexanikaları (fazalar 1–10) hazırdır; İçərişəhər tam tüstü testi keçir (boss, Easter egg, evakuasiya daxil). 28 May qısa tüstü testi + Pantoqraf (zəncirvari ildırım) yoxlaması; `MapDef.Available = true`.
- Realizm (Faig: "binalar bire bir realda olanla eyni olmalıdır"):
  - Kub doldurma və fon qutuları silindi. Binalar yalnız real konturlarla: OSM + Microsoft ML bina konturları (`data/<ad>_ms.geojson`, `tools/blender/msgaps.py`).
  - Üsluba görə fasad generatoru `tools/blender/facades.py` (12 üslub, 3 LOD, fon binaları `detail="far"`).
  - Abidələr `tools/blender/maps/<xəritə>_specs.json`-da (OSM id → üslub/parametr, `landmark` → `Landmark_<ad>` markeri).
  - İçərişəhər: Xan bağı və parklar (ot, cığır, ağaclar - `vegetation.py`), həyət divarları, arxeoloji sahələr, Xan sarayı hasarı, karvansaralar, hamamlar, Cümə məscidi minarəsi; uydurma məscid silindi.
  - 28 May: A* ilə planlaşdırılmış marşrut (binalardan ≥2.8 m), tarixi vağzal ablaq zolaqlı daşla, Dəmiryol muzeyi, dayanacaq örtükləri, fon binaları fasadlı.
  - Zona sərhədləri əlaqəlilik yoxlaması ilə (`tools/blender/zones.py`), əlavə barrikadalar `_Z12`/`_Z23` adı ilə eyni qapıya bağlanır.
  - Teksturalar: Poly Haven foto-skan (CC0, `tools/textures/polyhaven.json`) + prosedural (`gen_textures.py`: Leaves, Grass, Ablaq).
- Xarici yüksək poliqonlu modellər (avtomatik, CI): `tools/assets/assets.json` kataloqu → `fetch_assets.py` (Poly Haven API, Sketchfab Download API `SKETCHFAB_TOKEN` secret ilə) → `tools/blender/import_assets.py` (birləşdirmə, real ölçü, LOD0/1/2, URP PBR teksturalar, `Assets/Models/Assets/SM_A_*.fbx`, `Assets/Art/asset_materials.json`, `Assets/Resources/asset_catalog.json`, `credits_assets.txt`, `preview/assets/*.png`).
  - Xəritələrdə: `tools/blender/asset_place.py` - kataloqda olan növ üçün prosedural prop yerinə `Asset_<növ>[_off]_<n>` markeri (maşın, avtobus, BTR, lampa, çəllək, beton blok, zibil qutusu, kran, elektrik qutusu, xırda əşyalar). İçərişəhərdə fənərlər divara bərkidilir (`mount: wall`).
  - Unity: `ProjectSetup.PlaceExternalAssets` markerdə variant seçir (indeksə görə), LODGroup, BoxCollider, light probe; `_burnt` → yanmış material variantı, `_off` → emissiyasız. Kreditlər ekranı CC-BY müəlliflərini `credits_assets.txt`-dən göstərir.
  - Yeni model: kataloqa sətir + `ci/blender.trigger`-də `assets=1` (yalnız yeniləri) və ya `assets=force`.
- UI (Böyük Qayıdış üslubu, Faig: "silahlar UI-da böyük qayıdış kimi görünsün, UI ordan götür"):
  - `TouchControlsUI`: BQ düzülüşü "u" vahidində (ekran hündürlüyü/400), ikonlu dairəvi düymələr (`tools/ui/icons.py` → `Resources/UI/Icons`), iri qoşa halqalı atəş, ayrıca UZAN, sirena, qumbara sayğacı, həmişə görünən joystik + avtomatik qaçış kilidi, aşağıda silah yuvaları (siluet `Resources/UI/Weapons` + patron; toxun = keç, aktivə toxun = doldur), can zolağı, yuxarı solda fasilə; redaktor: sürüklə, ölçü, görünmə, ləğv et (layout v2, köhnə saxlanmış düzülüş sıfırlanır).
  - Doldurma xətası: gizlənən düymə (İSTİFADƏ/QUMBARA) basılı ikən söndürüləndə "buraxıldı" gəlmirdi, giriş ilişirdi və doldurma/atəşi bloklayırdı - `TouchButton.OnDisable` buraxır.
  - Şriftlər (OFL): Big Shoulders Stencil, Barlow Condensed, JetBrains Mono - `tools/ui/fonts/*.woff2` → CI (`ui=1`) → `Resources/UI/Fonts/*.ttf`; `UiKit.Font/Display/Bold/Mono`, `UiKit.Up` (Az böyük hərf).
  - HUD: stensil rəqəmlər, panelli təklif + mis irəliləyiş xətti, radial vinyet, BQ hitmarker; menyu düymələri BQ gbtn üslubu. Kadr: `Shots/00_ui_touch.jpg` (`TouchControlsUI.BuildPreview`).
- Menyu və digər ekranlar (Faig seçdi, bax `docs/DESIGN.md` "UI"): `Scripts/UI/Menu/` - `MenuKit` (bənd, əsas düymə, seçici, sürüşgəc, kart, sürüşən mətn, təsdiq), `MenuScreens` (yönləndirici + ekranlar: ZOMBİLƏR, Tək oyunçu, Onlayn, Otaq, Ayarlar, Nəzarət, Kreditlər, Məxfilik), `MenuBackdrop` (KeyArt fonu + effektlər), `UiTween`; `Networking/LobbyUI` menyunu qurur və şəbəkəyə bağlayır (`LobbyState.MapIndex` - host xəritəni seçir). `UI/LoadingScreen` (məsləhət, irəliləmə, ShaderWarmup bitənə qədər qalır), `UI/PauseMenu`, `UI/EndMatchUI` (BO2 cədvəli, `Core/Records` rekord), `UI/SettingsPanel` (tablar). Kətanlar hündürlüyə görə (1080 vahid) miqyaslanır, təhlükəsiz sahə (`SafeAreaFit`).
  - KeyArt: `ShotCapture.CaptureKeyArt` hər xəritə üçün `Assets/Resources/UI/KeyArt/<xəritə>_menu|load.jpg` (2560x1280, Ultra) + `.json` (kadrdakı lampalar); menyu kadrları `Shots/m0*_*.jpg`.
- Qrafika (Faig seçdi: işıq bake, atmosfer, interyerlər, şam/bitkilər):
  - Pəncərələr: `Assets/Shaders/InteriorWindow.shader` (interior mapping - arxada dərin otaq, pərdə, mebel, bəzi otaqlarda işıq), `M_GlassOld`/`M_Window`.
  - İçəri girilən otaqlar: `facades.build(interior=door_fn)` - marşruta yaxın 3-4 binada birinci mərtəbə açıq qapı, tunel, otaq divarları, döşəmə/tavan, mebel (kolliziya LOD1-dən), `LampLight_intN` + `Interior_N` markerləri.
  - Atmosfer: `Assets/Shaders/SoftFx.shader` - lampa halosu, işıq konusu, yerə yayılan duman (Decor layı); `World/RainFx` (Low-da söndürülür); islaq daş/asfalt (`polyhaven.json` "wet"); rəng tonlaması (SMH, xromatik aberrasiya).
  - Probe-lar: dəhliz boyu light probe şəbəkəsi, hər 25 m qutu proyeksiyalı əks probe-u; `BakeLighting` hər xəritəni ayrıca bake edir (`bake=1`, CPU, 4 teksel/m).
  - Ağaclar: zeytun, sərv, şam (CC-BY), kollar ağac diblərində; köklər `sink` ilə yerə basdırılır.
- APK ölçüsü: xarici modellərdə statik birləşdirmə yox idi (hər nüsxə səhnəyə köçürülürdü) - 870 → 335 MB; mesh sıxılması, istifadəsiz vertex kanalları, model teksturaları 1K (`AssetImportRules.GetVersion` artırılanda CI keşi yenidən import edir). Build ölçü hesabatı Unity logunda ("Build ölçüsü").
- Performans (Faig: "oyun çox donur", 2026-12-04) - bax `docs/DESIGN.md` "Qrafika və performans":
  - Səviyyə seçimi GPU modelinə görə (`QualityAutoSelector.Detect`: Adreno/Mali/Xclipse/Immortalis + RAM həddi), əvvəl yalnız RAM-a görə idi (8 GB RAM-lı orta telefon High + tam çözünürlük alırdı). Menyuda "Avto" rejimi.
  - Bütün runtime parametrləri bir cədvəldə: `Core/PerfTiers.cs` (render hündürlüyü 540/720/900/1260p, hədəf FPS, yanan lampa sayı, qat kəsilmə məsafələri, post-effektlər, konus/duman/yağış, kölgə proksiləri). URP asset-ləri: `ProjectSetup.Tiers` (hamısı Forward, LOD keçid animasiyası yox, dərinlik teksturası yalnız High/Ultra, SSAO yalnız Ultra).
  - `Core/PerfGovernor`: FPS hədəfdən aşağıdırsa render miqyası enir (histerezis), ən aşağıda da çatmırsa Avto rejimdə səviyyə enir (cihaz üçün yadda qalır), Low-da 30 FPS-ə keçir. FPS paneli: FPS, CPU/GPU ms, səviyyə (* = avto), render hündürlüyü, yanan işıq sayı.
  - `World/MapRuntime` xəritə açılanda əlavə edir: `LightBudget` (yalnız ən yaxın N lampa realtime, kölgəsiz; Ultra-da ən yaxın 1 kölgəli), `TierVisuals` (bloom/dən/xromatik, konuslar, duman, kölgə proksiləri səviyyəyə görə), `ShaderWarmup` (oyunçu kamerası yarananda ~1 s "Yüklənir" pərdəsi altında kamera bir neçə nöqtədən baxır, iz/güllə izi/səslər hazırlanır - ilk atəşdə/döngədə ilişmə olmasın).
  - Lampa halosu/konusu: 60 m-lik xanalarda birləşdirilmiş meshlər (`ProjectSetup.BuildLampFx`, `SoftFx` `_BQ_COMBINED`), əvvəl hər lampa üçün hissəcik sistemi + mesh idi (~230 obyekt). Xarab lampa naxışı deterministikdir (`LightFlicker.Pattern` = şeyderdə `BqFlicker`).
  - Kölgə proksiləri: xarici modellərin LOD0/LOD1-i kölgə salmır, əvəzinə LOD2 (ağaclarda LOD1) `_ShadowProxy` (ShadowsOnly); binalarda LOD0 əvəzinə LOD1 meshi. Yer (`Static_Ground`) kölgə salmır.
  - Occlusion culling CI-da hər dəfə bake olunur (`PerfTools.BakeOcclusionBatch`), audit (`PerfTools.AuditBatch`) hər xəritə/səviyyə üçün görünən üçbucaq, çəkiliş, kölgə, işıq sayını logda `[BQ-PERF]` sətirləri ilə çap edir.
  - GC/ilişmə: HUD və toxunma idarəsi hər kadr sətir yaratmır, interaktiv axtarışı 12 Hz, iz/güllə izi/3D səs hovuzları, `gcIncremental`, `optimizedFramePacing`, IL2CPP ARM64 (Mono ARMv7 test build-i CPU-da 2-3 dəfə yavaş idi).
  - Dekor qatı (`Decor`, 14), propslar (`Props`, 9) və ağaclar (`Foliage`, 15) səviyyəyə görə məsafədən kəsilir; uzaq müstəvi duman həddinə görə 160-400 m.

## CI necə işləyir
- Unity: `ci/unity.trigger` (`build`, `backend`, `bake`, `shots`, `compile`). `compile=1` yalnız kompilyasiyanı yoxlayır. Telefon üçün `backend=il2cpp` (ARM64).
- Blender: `ci/blender.trigger` (`scripts=ad.py arqumentlər; ...`, `textures=1` Poly Haven, `gentex=Ad1,Ad2` prosedural teksturalar, `assets=1|force` xarici modellər).
- OSM: `tools/osm/*.overpassql` və ya `tools/osm/ms_buildings.py` dəyişəndə `data/<ad>.osm` və `data/<ad>_ms.geojson` yenilənir.
- İstinad şəkilləri: `ci/refs.trigger` → `refs` budağı (Commons + Wikidata, Poly Haven namizədləri). Yalnız baxmaq üçün.
- Nəticələr: `gh run view <id> --log | grep -E "BQ-TEST|error CS|!!!|===== "`. Kadrlar `shots` budağında.
- Bot commit-ləri (Blender, Unity) konfliktsizdir: nəticə kənara qoyulur, ən son `main`-ə keçilir, üstünə yazılır. LFS düzgün işləyir (pointer + obyekt yüklənir).
- Sessiyada LFS filtrləri söndürülüb (`clean=cat`): lokal klonda binar fayllar pointer mətni kimi görünür. LFS obyektini oxumaq lazım olsa: `https://github.com/<repo>.git/info/lfs/objects/batch` (download) - `gh auth token` ilə.

## Yoxlanmalı
- Yeni Blender önizləmələri (`preview/map_*.png`, `preview/may28_*.png`) və Unity kadrları: binalar real şəkillərə nə qədər bənzəyir, zona barrikadaları harda düşüb.
- Qatar modelinin istiqaməti (Blender +X → Unity, `BuildExtractionTrain`-də -90°).

## Asset-lərin əldə edilməsi (2026-12-04, Claude in Chrome, Faig-in hesabları ilə)
- Mixamo (Faig-in Downloads qovluğuna, FBX Binary, 30 fps; o söhbətə yükləyir):
  - Zombilər: Romero, Prisoner B Styperek, Parasite L Starkie, Zombiegirl W Kurniawan, Copzombie L Actisdato, Yaku J Ignite.
  - Boss `fortress_guard`: Castle Guard 01. `metro_driver` boss hələ seçilməyib (Warzombie F Pedroso - II Dünya müharibəsi zabit formasına bənzədiyi üçün götürülmədi).
  - Oyunçular: Swat Guy → kamran, Suzie → leyla, Swat → rauf, Martha → nigar, Joe → elchin, Louise → sevda, Pete → tural, Jody → aysel.
  - Paketlər (.zip, skinsiz animasiyalar + T-poza): Scary Zombie Pack (12), Not So Scary Zombie Pack (24), Pro Rifle Pack (49), Pistol/Handgun Locomotion Pack (20), Creature Pack (19, boss üçün).
  - Tək (Without Skin): Mutant Run (sprint, In Place), Removing Driver (taxta qoparmaq), Climbing Down (hasardan keçib düşmək) + Climbing (qısa hasara dırmaşmaq) - pəncərədən girmək, Prone Idle, Prone Forward (In Place), Laying Moaning + Laying Idle (yıxılmış oyunçu).
  - Paketlərdəki animasiyalar In Place deyil: `AssetPipeline` `applyRootMotion=false` qoyur; idxalda kökün XZ hərəkətini pozaya bişirmək (`lockRootPositionXZ`) lazım ola bilər.
  - Səhvən endi (istifadə etmə): Ninja, Knight D Pelegrini.
- Asset Store (Faig EULA-nı təsdiqlədi, 15 pulsuz paket "My Assets"-də; Faig Package Manager-dən Download edib `%APPDATA%\Unity\Asset Store-5.x`-dən `.unitypackage` yükləyir):
  - VFX: War FX (Jean Moreno), Free Blood VFX - URP, Free - URP Flipbook VFX Bundle Lite (Vefects).
  - Silah səsləri: Weapons of Choice - FREE (Komposite Sound), Post Apocalypse Guns Demo (Sound Earth), Sci-fi Guns SFX Pack (möcüzə silahlar).
  - Zombi/SFX: Zombie Sound Pack - Free Version (Catastic), Zombie Voice Audio Pack - Free (Tybug), Free Sound Effects Pack Starter (Olivier Girardot).
  - Musiqi/atmosfer: LAMENT Post-Apocalyptic Horror Music, Atmospheric Horror Music (Moxie), Free Horror Ambience 2 (N91music).
  - Modellər (ChamferZone): FPS AKM, FPS Grenade, AMMO Types.
  - Əlavə VFX (Faig təsdiqlədi, 2026-12-04 axşam): Free Fire VFX - URP, Easy Shockwaves VFX - URP (Nuke/qumbara), Distortion VFX - URP, Zap VFX - URP + Lightning Bolt Effect (Digital Ruby; Pantoqraf), Trails VFX - URP (güllə izi), Magic Effects FREE (Hovl; bonus və gücləndirici parıltısı), Simple Fake Volume Fog, Free Game VFX Collection (URP), Free Quick Effects Vol. 1.
- Sketchfab silahlar (CC-BY, endirmə CI-da): `tools/assets/weapons.json` (22: 13 silah, 4 möcüzə, 2 bıçaq, qumbara, sirena, FP qollar) → `ci/blender.trigger` `weapons=1` → `tools/blender/import_weapons.py` (istiqamət avtomatik: lülə Unity +Z; `preview/weapons/_sheet.png`-də hamısı sağa baxmalıdır, qırmızı nöqtə = Muzzle; səhv olanlara `flip`/`upside`/`rot`).
  Çıxış: `Assets/Models/Weapons/SM_W_*.fbx` (LOD0/LOD1 + Muzzle), `Assets/Art/weapon_materials.json`, `Resources/weapon_catalog.json`, `credits_weapons.txt` (Kreditlər ekranında).

- Gələn .unitypackage-lər (söhbət yükləməsi, repoda deyil): AMMO Types (patron modelləri - gilizlərin atılması üçün), FPS AKM, FPS Grenade, War FX (köhnə şeyderlər - URP-də çəhrayı), Magic Effects (bonus parıltısı), Trails, Fog, Lightning Bolt, Quick Effects, Game VFX Collection, Distortion VFX. Səslər tools/assets/import_audio.py, VFX tools/assets/unitypackage_pick.py ilə (yalnız seçilmiş + asılılıqlar).

## 2026-12-04 axşam əlavələri
- Birinci şəxs qollar: `Player/FpArms` (oyunçunun Mixamo personajı, baş gizli, IK ilə əllər silahın GripR/GripL nöqtələrində), `AssetPipeline.ArmsController`; 17 Sketchfab silahı `bindings.json` weapons-da. Önizləmə: `Shots/fp_<silah>.jpg`.
- Gilizlər (AMMO Types, hovuz), bonus/sandıq parıltısı (`Vfx.Attach`), sürü raundu (`GameStateManager.SpecialRound`), Maşinist bossu (Copzombie 1.4x), raund siqnalları, Qız Qalası qurşaqları.
- Lightmap bake ayrıca addım (`ProjectSetup.BakeBatch`, xvfb). Play Store: `ci/unity.trigger` `aab=1` + secret-lər ANDROID_KEYSTORE_BASE64, ANDROID_KEYSTORE_PASS, ANDROID_KEY_ALIAS, ANDROID_KEY_PASS (Faig yaradır).
- Səsli replikalar yoxdur (TTS/aktyor lazımdır). Removing Driver oturaq animasiyadır - istifadə olunmur.

## Qalan işlər
- Yüklənən faylları bağlamaq (`docs/ASSETS.md`): Mixamo → `Assets/Imported/Mixamo/` + `bindings.json` (zombilər eyni animasiya dəstini paylaşır), Asset Store paketləri → `unitypackage.py extract`, səslər → `Audio/...` yolları, Sketchfab silahları → `Weapons/<key>/View|World` (FP qollar: Mixamo personajının qolları + Pro Rifle/Pistol paketi variantı nəzərdən keçirilməli).
- İşıq bake: `bake=1` ilə 6-9 dəq işləyir, amma 0 lightmap çıxır (ehtimal: `-nographics` rejimində lightmapper işləmir) - bake-i xvfb ilə (shots addımı kimi) işə salmaq lazımdır. İndi binalar realtime ay işığı + light/reflection probe-larla işıqlanır.
- `ci/unity.trigger`: açarlar AYRI sətirlərdə olmalıdır (`^açar=` oxunur; bir sətirdə yazılanda yalnız birincisi oxunurdu).
- Zəif telefonda real test: FPS panelindəki CPU/GPU ms rəqəmləri hansının darboğaz olduğunu göstərir; `PerfTiers` cədvəli ilə dəqiqləşdir.
- Play Store: AAB + asset paketləri, IL2CPP arm64.
- Sonra: iOS, yeni xəritələr, 28 May üçün dairəvi yollar (Faig İçərişəhəri bəyənsə).

## 2026-12-25: mağaza şəkilləri və personajlar
- Mağaza kadrları: `ci/unity.trigger`-də `town=1, store=2, townmap=...` (`[town]` / `[town28]`). Səhnələr `tools/store/scenes.py` -> `ci/store_scenes.json`, Unity tərəfi `SmokeTest.Scenes.cs`, yerli önizləmə `tools/store/scenes_preview.py` (bpy). `store_only=ad1,ad2` yalnız seçilən səhnələri çəkir, `townbake=0` işıq bişirmir (sürətli). Yazı və kəsim: `tools/store/shots.py`.
- Sürətli kadr yığımından sonra trigger-i tam yığıma qaytar: `store_only`, `townbake`, `store`, `town` sətirləri silinsin.
- Yoldaşın əlində silah: `HeldWeapon.cs` (`PlayerVisual` işlədir). Personaj materialları: Ch##_1002 teksturaları (saç, Kamranın geyimi) private repoda düzəldilib, `AssetPipeline.Pick` də bunu bilir.
- `Fx.Chain`: əsas şüa heç çəkilmirdi (zərfin son nöqtəsində `Sqrt(sin(pi))` = NaN, LineRenderer bütöv itir), yalnız budaqlar görünürdü. Düzəldi; yumşaqlıq yalnız alfadadır (rəngdə də olanda parıltı saç teli qədər nazilirdi). Möcüzə silahın izi `Fx.BeamMat`.
- Boss kilidi: `WorldState.NearestLockTarget` yolu NavMesh ilə yoxlayır (bağlı qapı arxasındakı maşın seçilmir), 30 saniyəyə çatmasa başqa obyekt seçir. Testin köhnə uğursuzluğu həm də real vaxtla ölçülməkdən ola bilərdi (yavaş CI): indi oyun vaxtıdır, mətndə hədəf yazılır.
- Co-op testi yoldaşın əlindəki silahı yoxlayır (`HeldCheck`).
- **Google Play (25 dekabr):** 1.0.49 (50) qapalı test - Alpha-dadır; mağaza səhifəsi (yeni şəkillər, ad, mətnlər, AI etiketi) təsdiqlənib və yayımlanıb. Play Games dərc olunub: iki cədvəl, üç Android credential (yükləmə açarı, indiki və əvvəlki Play imzası), OAuth ekranı "In production".
- Növbəti buraxılışın qeydləri: `docs/store/whatsnew.txt` (üç dil, hər biri 500 işarədən az).
- **1.0.64 (64), commit 13c94c7, CI 51744293262: YÜKLƏMƏ, işıqsız yığılıb (aşağıda 2026-12-30).** Mağaza faylı private `aab` budağında idi. Testlər: İçərişəhər 259, 28 May 261, co-op 24+24, internet otağı 8+7, uğursuz 0. AAB yoxlanıb: yükləmə açarı ilə imza, targetSdk 36, 16 KB səhifə, icazələr 1.0.49 ilə eyni, ikon yerində; ondan alınan universal APK emulatorda açılır. Play-ə yükləməni Faig özü edir (Alpha). Protocol 5: 1.0.49 ilə birlikdə oynamaq olmur.
- Emulatorda ilk açılışda oyun menyuda bağlanırdı (1.0.60 və 1.0.68; PAUSE, SAVE_STATE, DESTROY). Səbəb 2026-12-30-da tapıldı: yeni emulator mövzunu hələ qurur, `CONFIG_ASSETS_PATHS` (0x80000000) dəyişəndə Android ekranı yenidən yaradır, Unity isə bu halda prosesi bağlayır. Oyunun səhvi deyil; telefonda yalnız sistem mövzusu/divar kağızı rəngi dəyişəndə ola bilər (saxlanmış oyun qalır). `emu_lib.sh` indi sistemin tam açılmasını gözləyir.
- Hələ real telefonda yoxlanmayıb: reklam, liderlər cədvəli, Firebase, sürət.

## 2026-12-30: performans və ölçü (`performans` budağı)
**1.0.64 mağaza faylı YARARSIZDIR, yükləmə.** `bake=0` ilə yığılıb: lightmap və zond yoxdur, `ShaderStripper` işıqlandırma variantlarının hamısını atıb (Lit 1956 -> 30), silah, əllər, zombilər və maşınlar telefonda görünmür. İndi `build=1` bişirməni məcburi açır, `CiEntry.BuildAndroid` işıqsız səhnədə və variantsız Lit-də yığımı uğursuz sayır.

**Ölçü (1.0.64 -> 1.0.66, sıxılmamış məlumat):** 537 -> 450 MB, üstəlik 1.0.66-da işıq xəritələri də var (39 MB). Personaj teksturaları 162 -> 59 MB, silah 178 -> 151 MB (görünüş dəyişmir: ASTC 6x6 və ekranın göstərə bilmədiyi artıq piksellər). Kölgə maskası RGBA4444 idi (11 MB), ASTC oldu (2.5 MB).
- `TextureBudget.cs` (yaradan: `tools/ci/tex_budget.py`), `AssetImportRules.ImportedTexture`, `ProjectSetup.PackLightmaps`.
- `MeshTrim`: birinci şəxs əllərində yalnız qol üçbucaqları qalır (50k -> 10k), Romero 49.6k -> 13.4k üçbucaq.

**Sürət:** hər atəşdə yaddaş ayırma yoxdur (`WeaponSystem.RayAll`), zombi bədənləri və sandıq silahları əvvəlcədən hazırlanır, qan/toz/ruh/parça hovuzları, animator parametrləri yalnız dəyişəndə yazılır, Low-da 3 ragdoll, yer dumanı və anizotropiya yox. Kölgə xəritəsinin ölçüsü və dəri çəkilərinin sayı indiyə qədər səviyyəyə görə qoyulmurdu (`ProjectSetup.Assign` enum yazmırdı) - düzəldi. Xəritə dəyişəndə və yaddaş azalanda `ArtLibrary.ClearCache`.
- `PerfTools` auditi indi bişirilmiş işıqları və kölgəsi maskada olan statik obyektləri saymır: köhnə "kölgə" sətirləri ilə müqayisə etmə.
- Real telefonda FPS, yüklənmə vaxtı və yaddaş HƏLƏ ÖLÇÜLMƏYİB.

**Pəncərədəki zombi ölmürdü (Faig, 2026-12-30):** `COL_World` divarı bütöv qutudur, güllə görünməz divara dəyirdi (62 pəncərənin hamısında). `Editor/Setup/WindowCut.cs` kolliziyada açıqlığı kəsir, oyunçu üçün `WinBlock` qutusu qoyur (IgnoreRaycast qatı). Test: `SmokeTest.Rules` addım 68.

**1.0.68 (68), commit 45c1901, CI 52733683213: yüklənə bilən mağaza faylı.** Private `aab` budağındadır (329 MB; 1.0.64 357 MB idi). Testlər: İçərişəhər, 28 May, co-op, internet otağı, uğursuz 0; pəncərə testi 23/23 və 39/39 divar. Yükləmə açarı ilə imza, targetSdk 36, sıxılmamış məlumat 423 MB. Fayldan alınan universal APK (`bundletool`, private `apk-store` budağı, `ci/emulator.trigger`: `branch=apk-store`) emulatorda işləyir: menyu, 28 May, arxa fon, saxlanmış oyundan davam. Lampanın üçbucaq işığı bu versiyada hələ var, düzəlişi `keyfiyyet` budağındadır.

**Sonraya saxlanıb:** R8 (3-4 MB, reklam/liderlər səssiz itə bilər), IL2CPP OptimizeSize (8-10 MB, CPU riski), managed stripping Medium + link.xml, avtomat hissələrini birləşdirmək (~260-344 çəkiliş az), props/maşın LOD-ları, oyunçu teksturaları 1024 (26 MB).

**Ölçmə aləti:** `tools/ci/inv_datapack.py <data.unity3d> <çıxış.csv>` (UnityPy).

## 2026-12-30: keyfiyyət işi (`keyfiyyet` budağı)
Faig: zombilər insana oxşasın (görünüş və hərəkət; göz parıltısı və səs qalsın; mövcud insan modellərindən düzəlt), binalar, divar/yer teksturası, küçə əşyaları və fon binaları daha keyfiyyətli, effektlər "kino kimi, bol" (zəif telefonda az).
- Poly Haven bu mühitdən açılmır, CI ilə gətirmək də icazə verilməyib. Xəritə mövcud fayllardan qurulur: `tools/blender/town/proplib.py` (README-yə bax).
- **Zombilər:** 8 növ; 6-sı oyunçu modellərindən `tools/zombies/make_zombies.py` ilə (fəhlə, müəllimə, məmur, həkim, idmançı, satıcı): dəri, yara, paltar teksturası və üz forması (`Z_*_Face.bytes`). Parazit, Yaku, Romero, Məhbus çıxarılıb. Hərəkət: `ZombieAI.Moves.cs` (büdrəmə, yıxılma, qalxma; server qərar verir, `Act` ilə ötürülür, Protocol dəyişmir), `ZombieVisual.Body.cs` (axsamaq, baxış, qol - yalnız yaxında). Batch rejimində təsadüfi yıxılma söndürülüb (`ZombieAI.Quirks`), test addım 69.
- **Binalar:** `tools/blender/town/bina.py` (pəncərə, qapı, dam, boru, kabel; fonda Alov Qüllələri, teleqüllə, liman). `Bg_Far*` statik deyil.
- **Küçə əşyaları:** `tools/blender/town/dress2.py` (`--check` oyun yerlərini yoxlayır, `--palette` `TP_d2pal` teksturasını yazır). `Dress2_*` Props qatındadır, uzaqdan kəsilir. Xəritə dəyişəndə `life_place.py` təkrar işlədilməlidir.
- **Səth:** `TownWall.shader` + `World/TownSurface.cs`: High/Ultra-da hörgü və dənə xəritələri, gölməçə; Low/Medium-da yalnız yaxında bir əlavə oxunuş (`_BQNear`). `T_*_AH` hörgü teksturası dəyişsə `tools/textures/town_surface.py` təkrar.
- **Effektlər:** `HitFx`, `HitFx.Kit`, `QuadFx`, `SurfaceMap` (səth obyektin adından tapılır), `StreetFx`, `FxParticle.shader`; teksturalar `tools/fx`. Say əmsalı Low/Medium/High/Ultra: 0.5 / 0.8 / 1.25 / 1.8. Low və Medium-da lülənin real işığı yoxdur, əvəzinə parıltı.
- **Xırda detallar (Faig istəyi):** `LampScatter.shader`, halo yeri `play.HALO` -> JSON `h`; südlü lampa `M_TownOpal`; uzaq pəncərə `bina.litwin`; `BarrelFlame`; qan ləkəsi 2x2 atlas (`tools/textures/blood_decal.py`, `DecalProjector.uvBias`, yalnız High/Ultra); GAZ-24 və VAZ-2107 rəngləri `tools/blender/fix_cars.py` (mənbədə tam ağ / tam metal idi, private `Art/asset_materials.json`; "Sprinter" də rəngsizdir, xəritədə yoxdur).
- **İtmiş səslər (2026-12-30-da tapılıb):** 11 ogg-un içində üzlük şəkli (theora axını) var idi, FSBTool onları import etmirdi, klip boş qalırdı: partlayış, pulemyot, raketatan, güllə dəyməsi, elektrik, Atəşgah, bonus və raund sonu səsi heç bir versiyada eşidilmirdi (1.0.68 də daxil). Düzəliş `tools/assets/fix_audio.py`; test `SmokeTest.SoundFiles`; `CiEntry` indi yığım xətası olanda (`totalErrors > 0`) dayanır.
- **Maşın materialları:** `tools/blender/fix_cars.py` (rənglər), sonra `merge_car.py` (düz rənglər bir palitrada: GAZ-24 24 -> 2 çəkiliş, VAZ-2107 35 -> 13).
- **Zondlar:** `ProjectSetup.ClampProbes` zəif zondlara yumşaq dolğu verir (hədd 0.17), zombilər qaranlıq küçədə divarlar qədər oxunur.
- **CI yaddaşı:** yeni xəritələrdə bişirmənin sonunda (əks olunma zondları) 16 GB çatmırdı, sistem Unity-ni öldürürdü (kod 137) və kadrlar işıqsız çıxırdı. `unity.yml` 14 GB swap qoyur, bişirmə alınmasa sürətli yoxlama dayanır. `Low` kadrları `ShotCapture.TierLook` ilə oyundakı kimi çəkilir.
- **1.0.79 (79), commit 58fd6d3, CI 52787478983 (`keyfiyyet` budağı):** testlər İçərişəhər 276, 28 May 274, co-op, internet otağı, uğursuz 0; səs 177/177; yığım xətası 0. AAB 352 MB (1.0.68: 329), yükləmə açarı ilə imza, private `aab` budağında; ondan alınan universal APK (376 MB, `ci/debug.keystore`) `apk-store`-da, emulatorda işləyir (Low, 28 May). Yaddaş: İçərişəhər 834 MB; 28 May 964 MB (məğlubiyyət ekranında reklam WebView-u ilə), 1.0.68-də 819 (reklamsız). Zond dolğusu zombiləri cəmi 7-9% açdı - kifayət deyilsə paltar rəngini aç. `main`-ə birləşdirmə Faig telefonda baxandan sonra.
- **1.0.101 (101), commit db02ae1, CI 53040780846 (`keyfiyyet` budağı):** Faig (S26, 12/256, Avto): (1) metronun girişində qapı açılandan sonra divar görünürdü, içəridən çöl qara idi. Səbəb: arxa fon evi (`may28.py` backdrop 0) keçidin üstünə düşürdü, həm də occlusion-da örtən obyekt idi; altı 4.6 m-dən başlayır. Yoxlama: `tools/blender/town/walk.py`, `SmokeTest.OpenPassages`. (2) telefon qızır: Avto daha Ultra seçmir, `HeatGuard` (bax `docs/DESIGN.md`), menyu və fasilədə 30 kadr. Testlər: uğursuz 0; tüstü testindəki 6 və 13 "xəta" keçid testinin öz PhysX yazısıdır, sonra düzəldi (sürətli yoxlamada 0). Emulatorda işləyir (867 MB), istilik oxunuşu xəta vermir. **S26-da istilik ölçülməyib:** FPS panelinin şəkli gözlənilir. Azalmasa növbəti addım: Vulkan sınağı (GLES3-də çəkiliş prosessora baha başa gəlir), High-da kölgə və post-effekt.
- **1.0.94 (94), commit 4b90004, CI 52995435815 (`keyfiyyet` budağı):** "6-cı raunda gəldim, zombi gəlmədi" (Faig, 28 May, 3 dəqiqədən çox) düzəldi. Testin təkrarladığı üç səbəb: (1) zombi NavMesh-in kəsik parçasında doğulurdu (28 May: 3.9 m çıxıntı, metroda `ZombieSpawn_8`) və raund bitmirdi; (2) `GetInstanceID() & 1` həmişə cüt idi, generator hədəf olanda zombilərin hamısı ora gedirdi; (3) yarımçıq qoyulan generator hədəf olaraq qalırdı. Onun telefonunda hansının olduğu dəqiq bilinmir. Yeni test `SmokeTest.Flow.cs`: 32 hal, hər iki xəritədə bütün raundlar bitir. Tam testlər uğursuz 0; emulatorda işləyir (875 MB). 1.0.83 mağazaya yüklənməsin.
- **1.0.83 (83), commit 9923c4e, CI 52853031130 (`keyfiyyet` budağı):** yüngül ilk 10 raund (`docs/BALANCE.md`), kodla yazılmış yeni əl hərəkətləri (bıçaq, qumbara, doldurma, qaçış/yeriş, silah dəyişmə, atəş/nişan), personajın öz əlləri. Testlər İçərişəhər, 28 May, co-op, internet otağı: uğursuz 0; səs 177/177; yığım xətası 0. AAB 352 MB, yükləmə açarı ilə imza, private `aab` budağında; ondan alınan universal APK (376 MB) `apk-store`-da, emulatorda işləyir (Low, 28 May, 962 MB, çökmə yox). Real telefonda sürət və hərəkətlər yoxlanmayıb. `main`-ə birləşdirmə Faig telefonda baxandan sonra.
- **Hərəkət vərəqləri:** `Shots/fp_motion.jpg`, `fp_reload.jpg`. Vərəqdə patron ağ silindr görünür (`ShotCapture` teksturasız `M_Base` verir), oyunda `AmmoMat` ilə teksturalıdır. Unity-siz önizləmə: `tools/anim`.
- Köhnə FBX-də hər props-un ilk nüsxəsi döndərilməmişdi (qapı divara perpendikulyar), yeni ixracda düzəlib.
- LFS yükləməsi bu mühitdən bağlıdır: yeni fayllar private `keyfiyyet` budağına adi git obyekti kimi yazılır, `main`-də CI onları LFS-ə çevirir.
- `ci/unity.trigger`-də `private_ref=<budaq>`: yeni model və teksturalar private reponun ayrıca budağından yoxlanır, `main`-ə toxunmur.

**Yarımçıq (digər):** real telefonda reklam/liderlər/Firebase/sürət yoxlaması; ElevenLabs səsləri (Faig-in girişi və planı lazımdır, ya da ləğv); "Bakını geri al" TikTok sınağı ("video" deyəndən sonra, əvvəl ssenari); emulatorda menyu bağlanması səbəbi; ödəniş hesabı problemi, 2027 fevral tacir statusu, AdMob PIN/bank/vergi (Faig-in özü); yeni AAB-ı Play Console Alpha-ya yükləmək (Faig-in özü, ≥12 tester ≥14 gün; Alpha yalnız yeni versionCode qəbul edir).
