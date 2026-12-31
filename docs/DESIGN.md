# Baku Quarantine: dizayn qərarları

Son yenilənmə: 2026-12-22. Növbəti sessiyalar işə bu fayldan və `HANDOFF.md`-dən başlamalıdır.

## Məqsəd
- Zombi rejimli birinci şəxs atıcı oyunu: janrın klassik mexanikaları, yerli xəritələr, adlar və hekayə.
- Ən vacib şey qrafikadır və ideal olmalıdır. Üslub realistdir, müasir atıcı oyunlara yaxın.
- Başqa oyunların adı, loqosu, səsi və modeli istifadə olunmur, kodda və mətndə adları çəkilmir. Rəqəmlər öz balansımızdır: `docs/BALANCE.md` (Faig, 2026-12-24).
- Oyun genişlənəcək, ona görə arxitektura indidən böyük qurulur.

## Oyun quruluşu
- Əsas: sonsuz raundlu sağ qalma və generatorlar.
- Raundlar sonsuzdur. Ərazilər xalla alınan qapılarla açılır.
- Evakuasiya və qələbə yalnız Easter egg-in sonu kimi qalır.
- İçkilər: 12 növ, yerli adlarla. 4 içki limiti.
- Var: pəncərə barrikadaları, hər xəritənin öz boss-u, hər xəritənin öz möcüzə silahı (universal Plazma Tapançadan əlavə).
- Rejim: yalnız Survival (1–4 nəfər co-op). Grief və Turned olmayacaq (Faig, 2026-12-22).
- Bank, silah şkafı, rütbə və daimi üstünlüklər telefonda saxlanır, hesab sistemi yoxdur (Faig, 2026-12-22). Yalnız adi ayarlı oyunda işləyir.
- Qan və parçalanma güclüdür, ayarlarda azaltmaq olar.
- Personajlar: hər xəritədə öz danışıqları olan yeni 4 personaj.

### Oyun mexanikaları (2026-12-22-də əlavə olundu)
- Hərəkət və ayarlar: alçaq maneədən aşmaq; oyun ayarları (başlanğıc raundu 1/5/10/15/20, yalnız baş, sandıqsız/içkisiz) - dəyişdirilmiş ayarla rekord və inkişaf yazılmır.
- Gücləndirici 2.0: gücləndirilmiş silah 2000 xala təkrar qoyulur, təsadüfi əlavə (7 növ), patron dolmur.
- Xəritə içi: 4 tapşırıq + mükafat sandığı, 4 ruh sandığı (25 ruh), Bəxt Maşını (1500, təsadüfi içki, yer dəyişir), Zombi Qanı, Xal Kisəsi.
- Qonaq düşmənlər (raund sayına girmir): Dəmir Dalğıc (12-ci raunddan; qarmağı başa atəş buraxdırır), Kabus (11-dən; xal oğurlayır, öləndə qaytarır), Cərəyan Adam (13-dən; güllə zəif, bıçaq/EMP güclü; Tam Patron salır). "Xüsusi düşmənlər" ayarı ilə sönür.
- Daimi inkişaf: bank (1000-1000, çıxarış haqqı 100, hədd 250 000), silah şkafı (1 silah, patron olduğu kimi), 11 daimi üstünlük (`Content/PermaPerks.cs`), 5 rütbə. Menyuda "Döyüş Qeydi".
- Avadanlıq: qalxan, turbin, avtomat turel, atıcı platforma. Hər biri 3 hissə + dəzgah; hissələr komandanındır, yığılandan sonra dəzgahdan pulsuz götürülür. Oyunçuda bir yuva, düymə: qoy / geri götür / qalxanı qaldır.
- Faig seçmədi (2026-12-22, əlavə OLUNMUR): ruh rejimi, teleport/nəqliyyat, divara silah çəkmək, qazıntı, köməkçi personaj. Dörd böyük mexanikadan yalnız tapşırıqla açılan silahı seçdi.

### İkinci mərhələ (2026-12-22, Faig-in seçimləri ilə)
- **Təbərzin** (tapşırıq silahı): 3 daş şir, hər birinin 5.5 m yaxınlığında 6 zombi öldür → balta öz yerindən götürülür. Ayrıca düymə, saxla = doldur (0.6 / 1.5 s): zərər 1500 / 3500 / 8000, məsafə 14 / 22 / 32 m, 3 / 6 / 12 hədəf (kodda zərər 1000 / 1500 / 2000-dir: `GameConfig.AxeDamage`), 4 s gözləmə, geri qayıdır və yolda bonusları gətirir. Ölüm onu itirir. Kod: `WeaponSystem.Axe`, `Throwable.Axe`, `LionHead`, `AxeStand`.
- **Zaman Bombası** (taktiki yuva, sandıqdan, 2-ci raunddan, oyunda bir dənə): birinci basış anı yadda saxlayır, ikinci basış xəritəni və hamının xalını, silahını, içkisini, yerini həmin ana qaytarır; öldürmə sayı, bank və daimi üstünlüklər qayıtmır. Raund yenidən başlayır, Tam Patron yenisini verir. Kod: `GameStateManager.TimeBomb`, `MatchSnapshot`.
- **Yanğın tələsi**: 1000 xal, elektriksiz, 20 s yanır, 45 s soyuyur. **Dörd məşəl / izolyator**: xəritənin möcüzə silahı ilə nöqtə sırası ilə vur → silah gücləndirilir (atan dərhal, qalanlar gücləndiricidə pulsuz).
- **Easter egg-in ikinci yolu**: ocaq (İçərişəhər) / paylayıcı lövhə (28 May) → 14 m içində 75 s qal → bütün içkilər və oyun davam edir (evakuasiya əvəzinə). `WorldState.RitualPath` 1 = evakuasiya, 2 = şəhəri qoru.
- Kiçiklər: qalxanı yerə sancmaq (düyməni saxla), snayperdə nəfəs (4 s sabit), 3 gizli nar → gizli musiqi, "Asan" çətinlik (zombi canı ×0.7, sayı ×0.75, 10-cu raunda qədər hamı yeriyir, sprint heç vaxt, oyunçu +50; rekord yazılmır), daimi üstünlüklər 14-dür (Snayper Xalı, Tapançaçı, Usta Dülgər əlavə olundu).
- **Tək oyun yadda qalır** (`SaveSlot`): hər raundun əvvəlində və çıxanda. Oyun bitəndə silinir.
- **Co-op**: oyunun ortasında qoşulmaq (növbəti raunda qədər gözləyir), çıxıb qayıtmaq (xal və silah yerində), host çıxanda davam (`HostMigration`), zəngdən qayıdanın öz otağına qoşulması (`RelayManager.AfterPause`), ləqəb, işarə və 7 ifadə, otağa qayıdıb xəritəni dəyişmək. Protokol versiyası `RelayManager.Protocol`: RPC və ya şəbəkə dəyişəni dəyişəndə artır.
- **Yeni oyunçu**: `Coach` (17 oyun içi məsləhət), titrəmə, üç dil (`LocTr` - yeni açar oraya da yazılmalıdır, tüstü testi yoxlayır).

### Xidmətlər (Faig seçdi: video reklam, internet otağı, liderlər cədvəli, statistika, səhv hesabatı)
- Reklam yalnız könüllüdür: (1) tək oyun bitəndə son raundun əvvəlindən davam (matçda 3 dəfəyədək) (liderlər cədvəlinə düşmür), (2) Döyüş Qeydində banka +2000, gündə 5 dəfə. Oyunu kəsən reklam yoxdur, ilk matçdan əvvəl heç nə göstərilmir.
- Kitabxanalar yalnız açarı olanda APK-ya düşür: `ci/services.id` (AdMob, Play Games), private repoda `google-services.json` (Firebase), `ci/online.id` (Unity Cloud). Java: `tools/android/*.java`, Gradle: `Assets/Editor/Setup/AndroidServices.cs`, C#: `Core/Services.cs`. Kitabxana versiyasını yeniləyəndə `ci/unity.trigger`-də `services_test=1` ilə yığ (o APK heç kimə verilmir).
- Razılıq: AİƏ, Böyük Britaniya, İsveçrədə reklam üçün Google pəncərəsi; həmin yerlərdə və Türkiyədə statistika yalnız "bəli" deyəndən sonra. Oyundakı məxfilik mətni build-də olan xidmətlərə görə yığılır (`Services.PrivacyText`), saytdakı səhifə ilə uyğun saxlanmalıdır (`docs/store/privacy.html`).

### Əsas mexanikalar
Tullanma, çömelmə, uzanma, qaçarkən uzanmaya dalış, stamina ilə qaçış, bıçaq, qumbaralar, power-up-lar (Tam Sursat, Ani Ölüm, Qoşa Xal, Bomba, Dülgər, Ucuz Bazar), güllənin bir neçə zombidən keçməsi, ayağı qopan sürünən zombilər, sandığın yer dəyişməsi, yıxılanda tapança ilə son müdafiə.

## Qrafika və performans
- Hər cihaz öz səviyyəsində işləyir: güclü telefonda Ultra və 60 FPS, zəif telefonda Low/Medium və 30 FPS. Bunun üçün mövcud URP Low/Medium/High/Ultra səviyyələri və `QualityAutoSelector` istifadə olunur.
- Test telefonu köhnə və zəif cihazdır (4 GB RAM, Mali-G52). Low səviyyəsi onda yoxlanır.
- Yaddaş (2026-12-22): Lit şeyderi 11 520 variantla yığılırdı və telefonda 474 MB yer tuturdu. `ShaderStripper` yalnız dörd səviyyənin işlətdiyi 240 variantı saxlayır. Yeni işıq növü, kölgə rejimi və ya səviyyə əlavə olunanda `ShaderStripper.Drop` da yenilənməlidir. FPS panelində tətbiqin yaddaşı ("RAM") görünür.
- Qayda: sabit kadr tezliyi gözəllikdən önəmlidir ("donma" ən pis təcrübədir). Səviyyə GPU modelinə görə seçilir, oyun zamanı `PerfGovernor` əvvəlcə 3D render çözünürlüyünü endirir, sonra səviyyəni; UI həmişə tam çözünürlükdədir.
- Mobil render qaydaları: Forward (Forward+ yox), eyni anda az realtime işıq (`LightBudget`), nöqtə işıqlarına kölgə yox (Ultra-da 1), kölgəni sadə mesh salır (`_ShadowProxy`), LOD keçid animasiyası yox, dərinlik teksturası/SSAO/MSAA yalnız güclü səviyyələrdə, uzaq müstəvi duman həddində.
- **İşıqsız yığım olmaz (2026-12-30):** səhnələr hər yığımda sıfırdan qurulur, köhnə bişirmə onlara bağlanmır. `bake=0` ilə yığılan 1.0.64-də lightmap yox idi, `ShaderStripper` də Lit-in bütün işıqlandırma variantlarını atmışdı: silah, əllər, zombilər və maşınlar görünmürdü. İndi `build=1` bişirməni məcburi açır, `CiEntry.BuildAndroid` işıqsız səhnədə və ya variantsız Lit-də yığımı uğursuz sayır.
- Tekstura ölçüsü `Editor/Bootstrap/TextureBudget.cs`-dədir, onu `tools/ci/tex_budget.py` yazır: modelin üstündəki piksel sıxlığı ekranın göstərə biləcəyindən çoxdursa kiçildir. Faig (2026-12-30): zombilər 1024, silahların görünüşü dəyişməsin.
- Lampanın havadakı işığı (Faig, 2026-12-30: "üçbucaq görünür, realda belə deyil"): içi boş konus mesh yoxdur. `LampScatter.shader` hər lampa üçün bir kvadratda dumanda səpilən işığı hesablayır, heç yerdə düz kənar qalmır (Low-da söndürülüb, yalnız halo). Halo lampanın şüşəsinin üstündə, rəngi lampanın öz rəngindədir (isti / lüminessent). Belə xırda detallara xüsusi fikir verilir: hər xəritə dəyişikliyindən sonra kadrlara tam ölçüdə baxılır.
- Səthlərin yaxın planı (2026-12-30): `TownWall.shader`-də dənə teksturasını Low 4.8 m-dən, Medium 8 m-dən yaxın pikseldə oxuyur (bir əlavə oxunuş, məsafəyə görə budaq, `World/TownSurface.cs` `Near` cədvəli), `_BQ_SURF_HQ` hissəsi isə (hörgü xəritəsi, gölməçə, lampa parıltısı) yalnız High və Ultra-dadır. Yeni tekstura üçün `TownKit.Fines`-ə sətir yazılır (dənə növü, hörgü sıraları), hörgüdürsə `tools/textures/town_surface.py`-də `STONE`-a da. Unity-siz baxış: `tools/textures/surface_preview.py`.
- Mesh sıxışdırması: xəritə meshlərində "Low" qalmalıdır (söndürülsə vertex sıxışdırması işə düşür, UV 16 bit olur, 100-dək təkrarlanan UV-lərdə tekstura sürüşür). Silahlarda "Off" qalmalıdır: endirmə ölçüsü eynidir, GPU-da isə "Off" yüngüldür.
- Kod qaydaları: `Update`-də sətir yaratma, LINQ, `GetComponent`, `new GameObject`/`Instantiate` yoxdur - dəyər dəyişəndə yaz, keşlə, hovuzdan götür. Yeni effekt/material əlavə olunanda `ShaderWarmup`-a görünməsi təmin edilsin.

- İşıq: küçə lampaları tam baked. Bake vaxtı kölgəsiz dolğu işıqları qoyulur (`ProjectSetup.BakeFills`), çünki ACES tünd yerləri sıxır və telefonda qapqara görünürdü. Light probe lampaya 2 m-dən yaxın qoyulmur, parlaqlığı `ClampProbes` ilə kəsilir. Ayarlarda "Parlaqlıq" (qamma) var.
- **İstilik (Faig, 2026-12-31: S26 qısa müddətdə qızır):** Avto artıq Ultra seçmir (Ultra yalnız əl ilə: iki kaskad, SSAO, MSAA). `Core/HeatGuard.cs` hər 10 s Android-in istilik başlığını (`getThermalHeadroom`, yoxdursa batareya temperaturu) oxuyur və yükü 4 pillədə azaldır: 1 - səthin yaxın plan şeyderi sadə yol, 2 - çözünürlük 85%, işıq 3, 3 - çözünürlük 75%, işıq 2, kölgə məsafəsi 60%, 4 - 40 FPS (60 Hz ekranda 30). Kadr sürətinə yalnız sonuncu pillədə toxunulur. Səviyyə dəyişmir və yadda qalmır. Menyu, fasilə və nəticə ekranında səhnə 30-da çəkilir (`PerfGovernor.Idle`). FPS panelində: batareya °C, `isti <başlıq>/<pillə>`.
- **Kadrın qiyməti:** `PerfCost.cs` (`ci/unity.trigger`: `town=1 cost=1`, yalnız bölgü `cost=2`) hər effekti növbə ilə söndürüb nisbəti ölçür. Bişirilmiş işıqla (`townbake=1`) rəqəmlər şişir: proqram renderi BC6H/BC7 işıq xəritəsini prosessorda açır (~300 ms), telefonda bu yoxdur.

## UI
- UI Böyük Qayıdış-dan götürülür (Faig, 2026-12-04): eyni düzülüş, ikonlar, silah yuvaları (silah silueti + patron), şriftlər (Big Shoulders Stencil, Barlow Condensed, JetBrains Mono - OFL) və rənglər (mis #e8c872, kağız #f2efe6, təhlükə #ff4b3e). Janra xas elementlər (təbaşir raund sayğacı, xal) bu üslubda qalır.
- Menyu və oyundan kənar ekranlar (Faig seçdi, 2026-12-04):
  - Axın addım-addım: ZOMBİLƏR → Tək oyunçu (xəritə ‹ ›, rejim, personaj, rekord → Oyuna başla) / Onlayn (otaq yarat / kodla qoşul → otaq: 4 oyunçu kartı, hazıram, host başladır) / Ayarlar / Nəzarət / Kreditlər / Çıxış.
  - Görünüş BQ: soldan qaralan fon, mono "eyebrow", üç rəngli zolaq, stensil başlıq, `.mbtn` bəndləri, mis `.pbtn` (kəsik künc), `.card` panellər.
  - Fon: xəritənin CI-da ən yüksək keyfiyyətdə çəkilmiş kadrı + canlı effekt (yavaş kamera hərəkəti, sürünən duman, toz, kadrdakı lampaların halosu, xarab lampalar yanıb-sönür). Canlı 3D səhnə seçilmədi (zəif telefon).
  - Personaj avtomatik: lobbidəki yerə görə xəritənin 4 nəfərlik heyətindən.
  - Əlavələr: yükləmə ekranında məsləhətlər, hər xəritə üçün ən yaxşı nəticə (raund + xal, telefonda), menyu səsləri və ekranlar arası yumşaq keçidlər. Xəritə kartında tarixi faktlar seçilmədi.

## Kontrollar və platforma
- Oyunçu düymələrin yerini özü dəyişə bilir (COD Mobile kimi).
- Gyro ilə nişan almaq olur.
- Ayarlarda avtomatik və ya əl ilə atəş seçilir.
- Geympad dəstəyi seçilməyib.
- Platforma: əvvəl Android, iOS sonra.

## Xəritələr
İki xəritə də yığcamdır: gecə, yanğın, dağıntı, sıx divarlar, çoxlu dairə. Modellər `tools/blender/town`-dadır.
- İçərişəhər: Qoşa Qala meydanı → çayxana küçəsi → Qız Qalası meydanı; arxada hamam həyəti və dalan (4-cü zona). Boss: Qala Keşikçisi. Möcüzə silah: Atəşgah. Easter egg: "Üç Möhür" → ritual → helikopterlə evakuasiya.
- 28 May: metro qabağı meydan → Vağzal küçəsi (dönərxana) → vağzal meydanı, kassa zalı, perron; 4-cü zona yeraltı metro stansiyasıdır (iki pilləkən və küçədən yeraltı keçid). Boss: Maşinist. Easter egg: 3 akkumulyator → dispetçer pultu → "Son Qatar" ilə evakuasiya.
- Hər xəritədə 5 pullu keçid var. Köhnə OSM əsaslı böyük xəritələr (aşağıdakı bölmə) artıq işlənmir, qurucu skriptlər yalnız arxiv üçün qalır.

### Realizm: binalar real həyatdakı kimi (1:1)
- Uydurma "kub" binalar yoxdur. Hər bina real konturla qurulur: OSM konturu, OSM-də olmayanlar üçün Microsoft Global ML Building Footprints (ODbL, `tools/osm/ms_buildings.py` → `data/<ad>_ms.geojson`, `tools/blender/msgaps.py`).
- Fasadlar üsluba görə qurulur (`tools/blender/facades.py`): `oldtown` (İçərişəhər evi, şüşəbənd), `oilboom` (neft bumu), `moorish` (vağzal, muzey), `stalin`, `khrush`, `panel`, `podium`, `grid_tower`, `caravanserai`, `khan`, `hamam`, `mosque` (minarə ilə). 3 LOD; oyunçunun çata bilmədiyi fon binaları sadələşdirilmiş (`detail="far"`).
- Abidələr üçün üslub və parametrlər istinad şəkillərinə baxaraq `tools/blender/maps/<xəritə>_specs.json`-da OSM id ilə verilir (`landmark` açarı Unity-də `Landmark_<ad>` markeri və kadr yaradır). İstinad şəkilləri `refs` budağındadır (yalnız baxmaq üçün, oyuna daxil edilmir).
- Real açıq yerlər OSM-dən: parklar və bağlar (ot, cığırlar, ağaclar - OSM-dəki `natural=tree` nöqtələri dəqiq yerində), meydanlar, arxeoloji qazıntılar, tarixi kompleks hasarları. Küçə kənarında bina yoxdursa, arxada isə ev varsa - həyət divarı (İçərişəhərə xas kor daş divar, taxta darvaza).
- Teksturalar foto-skan (Poly Haven, CC0, `tools/textures/polyhaven.json`), real ölçü ilə (`Assets/Art/Textures/scales.json`); prosedurallar yalnız boşluqlar üçün (şüşə, ot, yarpaq, ablaq).
- Oynanan sahə marşrut boyu dəhlizdir (İçərişəhər 36 m, 28 May 40 m): dəhlizin kənarına çıxan küçə və meydanlara metal hasar qoyulur, zombilər o çıxışlardan gəlir. Arxadakı real şəhər görünür, amma ora getmək olmur.
- İçərişəhərdə dairəvi yollar var (`build_map.py` `LOOP_VIA`): Xan sarayının altındakı qərb küçəsi + köndələn küçə 4-cü zonadır, üç pullu keçidi var (2→4 şimal, 2→4 köndələn, 4→3). Unity yolu `Loop_<yol>_<sıra>_Z<zona>` markerlərindən oxuyur; düzülüşdə 10.xx/20.xx faizləri bu yollardır (`MapMarkers.PathPoint`). 28 May hələ xəttidir.
- Zona sərhədi: İçərişəhərdə iki zonanı tək başına ayıran ən qısa düz xətt (`zones.line_cut`). 28 May köhnə üsulla: marşrutu kəsən barrikada + əlavə barrikadalar (`_Z12`/`_Z23` teqi ilə eyni qapıya bağlanır). Yoxlama planı: `preview/<xəritə>_layout.png`.
- Maşın, ağac, lampa, küçə əşyaları - xarici yüksək poliqonlu pulsuz modellər (Poly Haven CC0, Sketchfab CC-BY), `tools/assets/assets.json`.
- Pəncərələrin arxasında saxta otaqlar (interior mapping), marşruta yaxın bir neçə binanın birinci mərtəbəsinə girmək olur.
- Atmosfer: gecə, ay işığı, natrium lampaların halosu və dumanda səpilən yumşaq işığı, yerə yayılan duman, havada qor və kül (AirFx; yağış söndürülüb); işıq CI-da bake olunur.

### Yeni xəritə necə əlavə olunur
1. OSM: `tools/osm/<ad>.overpassql` (bbox) → `Fetch OSM data` workflow-u `data/<ad>.osm` yazır.
2. Blender: `tools/blender/build_<ad>.py` (marşrut nöqtələri, landmarklar, markerlər) → `ci/blender.trigger`-də `scripts=build_<ad>.py data/<ad>.osm` → `Blender` workflow-u FBX-i (`Assets/Models/Maps/`) və önizləmələri (`preview/`) repoya yazır.
3. Markerlər (FBX-də Empty): `Route_NNN`, `PlayerSpawn_N`, `ZombieSpawn_N`, `ZoneBarricade_1to2/2to3` (zona sərhədləri buradan hesablanır), `Generator_N`, `BossSpawn`, `ExtractionZone`, `HelicopterLanding` və ya `ExtractionTrainStart/Stop`, `LampLight_N`, `FireBarrel_N`, `SmokeColumn_N`, `Blood_N`.
4. Unity: `ProjectSetup.MapSpecs` (səhnə, işıq, duman) + `GameSetup.Layouts` (qapı qiymətləri, divar silahları, içkilər, sandıq yerləri, pəncərələr, Easter egg) + `Maps.All` (MapDef: boss, möcüzə silah, 4 personaj) + `Loc` (`açar@xəritə` əvəzləri).

## Raund çətinliyi (Faig, 2026-12-31: "ilk 10 raund çətin olmamalıdır")
- **1–5:** hamı yeriyir. **6–10:** 5–10 zombidən biri yüngül qaçır, sprint yoxdur. **11-dən** qaçan, **13-dən** sprint edən payı hər raundda 10% artır (21-də onda doqquzu sprint).
- Say (tək): 6, 8, 10, 12, 15, 17, 19, 21, 23, 25; eyni anda 5-dən 14-ə. Can: 100, hər raundda +45 (10-da 505), sonra ×1.15; 24-cü raunddan köhnə əyri. Zərbə: 1–7 beş, 8–11 dörd, 12-dən üç, 16-dan iki zərbəyə yıxılır; iki zərbənin arası 1.4 s, 14-dən 1 s.
- Boss, sürü raundu, qonaq və xüsusi düşmənlər, generatora hücum yalnız 10-cu raunddan sonra. Rəqəmlərin hamısı `GameConfig`-dədir (`EasyRounds`, `ZombieHit`, `GaitShare`, `AliveCap`).
- **Zombi axını (2026-12-31, "6-cı raunda gəldim, zombi gəlmədi"):** zombi yalnız oyunçuya tam yolu olan yerdə doğulur (`ZombieSpawner.PickLocation`), 1–10-da yolu 24 m-dən qısa yer seçilir. Yerində ilişən zombi 6–20 saniyəyə başqa yerdən gəlir (`ZombieAI.WatchStuck`). Generatora hücumda zombilərin yarısı generatora, yarısı oyunçuya gedir; bir zombi generatora ən çoxu 45 s yol gedir, yarımçıq qoyulmuş generator boşalandan 10 s sonra sönür. Yoxlama: `SmokeTest.Flow.cs` (`ci/unity.trigger`: `town=1 flow=1 townbake=0 townmap=...`, `[town]` / `[town28]`) — doğulma yeri, qapı, NavMesh və ya raund qaydası dəyişəndə hər iki xəritədə işlət.

## Boss və Easter egg
- Boss: raund 11–13-də ilk dəfə, sonra hər 4–6 raunddan bir. Kaska başı qoruyur (atəşin 25%-i keçir, kaska qırılır), gövdə zirehi güllənin 35%-ni keçirir. Oyunçu yaxında deyilsə enerjili içki maşınını, sandığı və ya gücləndiricini kilidləyir; açmaq 2000 xal. Öləndə power-up düşür, öldürənə 500 xal.
- Easter egg: generatorlar → 3 obyekti oyat → hər birinin yanında 12 zombi öldür (ruh/enerji axır) → götür → ritual/pult (60 s müdafiə) → evakuasiya (60 s) → zonada olan varsa qələbə.

## Asset-lər və lisenziya
- **Zombilər insandır (Faig, 2026-12-30):** görünüş və hərəkət ölmüş şəhər sakininə oxşayır, yad məxluqa yox; gözlər sarı parlayır, səslər qalır. Modellər layihədəki oyunçu personajlarından düzəldilir (`tools/zombies`, bax ASSETS.md §6), yeriş tərzi hər zombidə başqadır (`ZombieVisual.Body.cs`), büdrəyir və yıxılıb qalxır (`ZombieAI.Moves.cs`).
- Mənbələr: Unity Asset Store, Mixamo və oxşar saytlar. Silah, personaj və zombi modelləri ilə yanaşı silah və zombi səsləri və musiqi də axtarılır.
- Büdcə: yalnız pulsuz asset-lər.
- Oyun kommersiyadır. Ona görə "yalnız qeyri-kommersiya" (NC) lisenziyalı asset-lər istifadə olunmur. Başqa oyunlardan çıxarılmış asset-lər də istifadə olunmur.
- Repo private qalır, çünki Asset Store lisenziyası paketləri açıq paylaşmağa icazə vermir. Ağır fayllar Git LFS-də saxlanır.
- İş axını:
  - Mixamo: FBX saytdan endirilir və söhbətə yüklənir.
  - Asset Store: paket Unity Editor-da Package Manager → My Assets → Download ilə endirilir. `.unitypackage` faylı `%AppData%\Unity\Asset Store-5.x\` (Windows) və ya `~/Library/Unity/Asset Store-5.x/` (macOS) qovluğundan götürülüb söhbətə yüklənir.
  - Claude faylı açır, GUID-ləri saxlayaraq `Assets/`-ə yerləşdirir, lazım olsa Blender-də uyğunlaşdırır.
- Blender `pip install bpy` ilə GitHub Actions-da işləyir (`.github/workflows/blender.yml`). Sessiyanın özündə Blender yoxdur.
- Import pipeline-ı: `docs/ASSETS.md` (unitypackage açıcı, `Assets/Imported/bindings.json`, Mixamo → Humanoid, URP materialları, Animator, sümüklərə zərbə zonaları).
- OSM datası və Microsoft bina konturları ODbL lisenziyasındadır: oyunun "Kreditlər" bölməsində "© OpenStreetMap contributors" və "Microsoft Global ML Building Footprints" yazılır (Poly Haven CC0 da qeyd olunur).

## Arxitektura prinsipləri (plan)
- Xəritələr, silahlar, içkilər, power-up-lar, zombi növləri və boss-lar data ilə (ScriptableObject) təsvir olunur. Yeni məzmun koda toxunmadan əlavə olunur.
- Hər xəritənin öz paketi olur: səhnə və xəritə datası (boss, möcüzə silah, personajlar, sandıq və içki yerləri).
- `GameConfig`-dəki statik cədvəllər mərhələli şəkildə data-ya köçürülür.

## Açıq işlər
- Faig-dən: telefonda FPS və balans rəyi, Unity Cloud Project ID, AdMob / Firebase / Play Games ID-ləri, imza açarı (GitHub Secrets).
- 28 May-da dairəvi yollar (İçərişəhər rəyindən sonra). Dost siyahısı və təsadüfi oyunçu axtarışı yoxdur.
- Asset-lər gələndə: personajların səsyazması, yeni modellər (`docs/ASSETS.md`).


### Birinci şəxs əllər (2026-12-24)
`FpArms.cs` animasiya klipi işlətmir: personaj modelinin sümükləri T-pozada ölçülür, hər kadr çiyin → dirsək → bilək kodla qurulur, ovuc silahın tutacağına oturur, barmaqlar bükülür. Tutma nöqtələri `Grips` cədvəlindədir (t: lülədən qundağa, h: dibdən yuxarı, 0..1), əlin duruşları `Styles`-da (tutacaq, dəstək əli, qundaq altı, ön dəstək, daraq, barmaq ucu, şüşə). Doldurmada duruşu `WeaponRig.HandStyle` seçir.

### Birinci şəxs hərəkətləri (Faig, 2026-12-31: "ən çox da bomba və bıçaq")
- Hamısı koddur, klip yoxdur. `ViewMotion.cs`: silahın pozası = bel/nişan + yeriş, qaçış, baxış və bədən ətaləti + atəş və zərbə yayları (`Spring`) + silah dəyişmə. `ViewMotion.Hands.cs`: bıçaq (soldan sağa, sağdan sola, sancma), kastet, qumbara (halqa çəkilir → bişirmə → atış), Semtex/sirena/EMP, mina və Zaman Bombası, balta; yollar açar nöqtələrdən keçən `Track` əyriləridir.
- Oyun məntiqi hərəkətə bağlıdır: bıçaq 0.11 s sonra vurur (`KnifeHit`), qumbara halqa çəkilməmiş atılmır (`FragReady` 0.36 s) və düymə buraxılandan 0.15 s sonra əldən çıxır (`ThrowOut`), mina 0.34 s-də yerə qoyulur. Fitil düymə basılandan sayılır.
- Doldurma (`WeaponRig`): sol əl darağı aparıb yenisini gətirir, zatvoru SAĞ əl çəkir (ekranı örtmür), tapançada boş daraq düşür və sürgü özü çırpılır; daraq yuvası hər silahda ekrana gətirilir (`Bring`). Kəsiləndə silah və əl yerinə hamar qayıdır.
- Silah dəyişəndə köhnəsi 0.16 s-ə enir, yenisi 0.36 s-ə qalxır (atəş 0.30 s-dən).
- Qollar personajın öz əli və geyimidir (`AssetPipeline.ArmsMaterial`), dərinin paltar altında qalan hissəsi və yuxarı qoldakı ləvazimat atılır (`MeshTrim.Arms`). Co-op-da yoldaşın eyni hərəkətləri `RemoteHands`-dədir.
- Yoxlama: `tools/anim` (Unity-siz, saniyələr), CI kadrı `Shots/fp_motion.jpg`, test addımı 73.

### Əks zondları
Bake-dən sonra `ProjectSetup.FixReflections` hər `ReflectionProbe-*.exr` faylını yoxlayır: zond öz-özünü əks etdirəndə yazılan ~65000 parlaqlıq (oyunda ağ döşəmə kvadratı) təmizlənir. Loqda "Əks zondu … pozuq piksel" sətirləri.
