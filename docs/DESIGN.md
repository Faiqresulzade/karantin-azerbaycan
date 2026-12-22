# Baku Quarantine: dizayn qərarları

Son yenilənmə: 2026-12-22. Növbəti sessiyalar işə bu fayldan və `HANDOFF.md`-dən başlamalıdır.

## Məqsəd
- Oyun BO2 Zombies-in eyni mexanikalı kopyasıdır. Fərqli olan yalnız xəritələrdir.
- Ən vacib şey qrafikadır və ideal olmalıdır. Üslub realistdir, müasir COD-a yaxın.
- BO2-nin adları, loqoları, səsləri və modelləri istifadə olunmur. Mexanikalar birəbir köçürülür, adlar yerlidir.
- Oyun genişlənəcək, ona görə arxitektura indidən böyük qurulur.

## Oyun quruluşu
- Əsas nümunə: BO2 Survival mexanikaları və Origins kimi generatorlar.
- Raundlar sonsuzdur. Ərazilər xalla alınan qapılarla açılır.
- Evakuasiya və qələbə yalnız Easter egg-in sonu kimi qalır.
- İçkilər: BO2-dəki bütün içkilər, yerli adlarla. 4 içki limiti.
- Var: pəncərə barrikadaları, hər xəritənin öz boss-u, hər xəritənin öz möcüzə silahı (universal Plazma Tapançadan əlavə).
- Rejim: yalnız Survival (1–4 nəfər co-op). Grief və Turned olmayacaq (Faig, 2026-12-22).
- Bank, silah şkafı, rütbə və daimi üstünlüklər telefonda saxlanır, hesab sistemi yoxdur (Faig, 2026-12-22). Yalnız adi ayarlı oyunda işləyir.
- Qan və parçalanma BO2 səviyyəsindədir, ayarlarda azaltmaq olar.
- Personajlar: BO2 kimi hər xəritədə öz danışıqları olan yeni 4 personaj.

### BO2 mexanikaları (2026-12-22-də əlavə olundu)
- Hərəkət və ayarlar: alçaq maneədən aşmaq; oyun ayarları (başlanğıc raundu 1/5/10/15/20, yalnız baş, sandıqsız/içkisiz) - dəyişdirilmiş ayarla rekord və inkişaf yazılmır.
- Gücləndirici 2.0: gücləndirilmiş silah 2000 xala təkrar qoyulur, təsadüfi əlavə (7 növ), patron dolmur.
- Xəritə içi: 4 tapşırıq + mükafat sandığı, 4 ruh sandığı (25 ruh), Bəxt Maşını (1500, təsadüfi içki, yer dəyişir), Zombi Qanı, Xal Kisəsi.
- Qonaq düşmənlər (raund sayına girmir): Dəmir Dalğıc (8-ci raunddan; qarmağı başa atəş buraxdırır), Kabus (xal oğurlayır, öləndə qaytarır), Cərəyan Adam (güllə zəif, bıçaq/EMP güclü; Tam Patron salır). "Xüsusi düşmənlər" ayarı ilə sönür.
- Daimi inkişaf: bank (1000-1000, çıxarış haqqı 100, hədd 250 000), silah şkafı (1 silah, patron olduğu kimi), 11 daimi üstünlük (`Content/PermaPerks.cs`), 5 rütbə. Menyuda "Döyüş Qeydi".
- Avadanlıq: qalxan, turbin, avtomat turel, atıcı platforma. Hər biri 3 hissə + dəzgah; hissələr komandanındır, yığılandan sonra dəzgahdan pulsuz götürülür. Oyunçuda bir yuva, düymə: qoy / geri götür / qalxanı qaldır.
- Faig hələ seçməyib (sual cavabsız qaldı, əlavə OLUNMAYIB): Afterlife/ruh rejimi, teleport/nəqliyyat, tapşırıqla açılan silah, divara silah çəkmək.

### BO2 standartı ilə ediləcəklər
Tullanma, çömelmə, uzanma, qaçarkən uzanmaya dalış, stamina ilə qaçış, bıçaq, qumbaralar, power-up-lar (Max Ammo, Insta-Kill, Double Points, Nuke, Carpenter, Fire Sale), güllənin bir neçə zombidən keçməsi, ayağı qopan sürünən zombilər, sandığın yer dəyişməsi, yıxılanda tapança ilə son müdafiə, BO2 xal dəyərləri.

## Qrafika və performans
- Hər cihaz öz səviyyəsində işləyir: güclü telefonda Ultra və 60 FPS, zəif telefonda Low/Medium və 30 FPS. Bunun üçün mövcud URP Low/Medium/High/Ultra səviyyələri və `QualityAutoSelector` istifadə olunur.
- Test telefonu köhnə və zəif cihazdır. Low/Medium səviyyələri onda yoxlanır.
- Qayda: sabit kadr tezliyi gözəllikdən önəmlidir ("donma" ən pis təcrübədir). Səviyyə GPU modelinə görə seçilir, oyun zamanı `PerfGovernor` əvvəlcə 3D render çözünürlüyünü endirir, sonra səviyyəni; UI həmişə tam çözünürlükdədir.
- Mobil render qaydaları: Forward (Forward+ yox), eyni anda az realtime işıq (`LightBudget`), nöqtə işıqlarına kölgə yox (Ultra-da 1), kölgəni sadə mesh salır (`_ShadowProxy`), LOD keçid animasiyası yox, dərinlik teksturası/SSAO/MSAA yalnız güclü səviyyələrdə, uzaq müstəvi duman həddində.
- Kod qaydaları: `Update`-də sətir yaratma, LINQ, `GetComponent`, `new GameObject`/`Instantiate` yoxdur - dəyər dəyişəndə yaz, keşlə, hovuzdan götür. Yeni effekt/material əlavə olunanda `ShaderWarmup`-a görünməsi təmin edilsin.

## UI
- UI Böyük Qayıdış-dan götürülür (Faig, 2026-12-04): eyni düzülüş, ikonlar, silah yuvaları (silah silueti + patron), şriftlər (Big Shoulders Stencil, Barlow Condensed, JetBrains Mono - OFL) və rənglər (mis #e8c872, kağız #f2efe6, təhlükə #ff4b3e). BO2-yə xas elementlər (təbaşir raund sayğacı, xal) bu üslubda qalır.
- Menyu və oyundan kənar ekranlar (Faig seçdi, 2026-12-04):
  - Axın BO2 kimi addım-addım: ZOMBİLƏR → Tək oyunçu (xəritə ‹ ›, rejim, personaj, rekord → Oyuna başla) / Onlayn (otaq yarat / kodla qoşul → otaq: 4 oyunçu kartı, hazıram, host başladır) / Ayarlar / Nəzarət / Kreditlər / Çıxış.
  - Görünüş BQ: soldan qaralan fon, mono "eyebrow", üç rəngli zolaq, stensil başlıq, `.mbtn` bəndləri, mis `.pbtn` (kəsik künc), `.card` panellər.
  - Fon: xəritənin CI-da ən yüksək keyfiyyətdə çəkilmiş kadrı + canlı effekt (yavaş kamera hərəkəti, sürünən duman, toz, kadrdakı lampaların halosu, xarab lampalar yanıb-sönür). Canlı 3D səhnə seçilmədi (zəif telefon).
  - Personaj BO2 kimi avtomatik: lobbidəki yerə görə xəritənin 4 nəfərlik heyətindən.
  - Əlavələr: yükləmə ekranında məsləhətlər, hər xəritə üçün ən yaxşı nəticə (raund + xal, telefonda), menyu səsləri və ekranlar arası yumşaq keçidlər. Xəritə kartında tarixi faktlar seçilmədi.

## Kontrollar və platforma
- Oyunçu düymələrin yerini özü dəyişə bilir (COD Mobile kimi).
- Gyro ilə nişan almaq olur.
- Ayarlarda avtomatik və ya əl ilə atəş seçilir.
- Geympad dəstəyi seçilməyib.
- Platforma: əvvəl Android, iOS sonra.

## Xəritələr
- İndi: İçərişəhər (Qoşa Qala → Qız Qalası). Boss: Qala Keşikçisi. Möcüzə silah: Atəşgah. Easter egg: "Üç Möhür" → Qız Qalasında ritual → helikopterlə evakuasiya.
- Növbəti: 28 May (Tesla abidəsi → 28 May metrosu → Vağzal meydanı → perronlar). Boss: Maşinist. Easter egg: 3 akkumulyator → dispetçer pultu → "Son Qatar" ilə evakuasiya. Hazırlıq: `tools/blender/build_may28.py` + `may28_kit.py`, `MapDef.Available` smoke testdən sonra açılır.
- Daha çox xəritə zamanla əlavə olunacaq.

### Realizm: binalar real həyatdakı kimi (1:1)
- Uydurma "kub" binalar yoxdur. Hər bina real konturla qurulur: OSM konturu, OSM-də olmayanlar üçün Microsoft Global ML Building Footprints (ODbL, `tools/osm/ms_buildings.py` → `data/<ad>_ms.geojson`, `tools/blender/msgaps.py`).
- Fasadlar üsluba görə qurulur (`tools/blender/facades.py`): `oldtown` (İçərişəhər evi, şüşəbənd), `oilboom` (neft bumu), `moorish` (vağzal, muzey), `stalin`, `khrush`, `panel`, `podium`, `grid_tower`, `caravanserai`, `khan`, `hamam`, `mosque` (minarə ilə). 3 LOD; oyunçunun çata bilmədiyi fon binaları sadələşdirilmiş (`detail="far"`).
- Abidələr üçün üslub və parametrlər istinad şəkillərinə baxaraq `tools/blender/maps/<xəritə>_specs.json`-da OSM id ilə verilir (`landmark` açarı Unity-də `Landmark_<ad>` markeri və kadr yaradır). İstinad şəkilləri `refs` budağındadır (yalnız baxmaq üçün, oyuna daxil edilmir).
- Real açıq yerlər OSM-dən: parklar və bağlar (ot, cığırlar, ağaclar - OSM-dəki `natural=tree` nöqtələri dəqiq yerində), meydanlar, arxeoloji qazıntılar, tarixi kompleks hasarları. Küçə kənarında bina yoxdursa, arxada isə ev varsa - həyət divarı (İçərişəhərə xas kor daş divar, taxta darvaza).
- Teksturalar foto-skan (Poly Haven, CC0, `tools/textures/polyhaven.json`), real ölçü ilə (`Assets/Art/Textures/scales.json`); prosedurallar yalnız boşluqlar üçün (şüşə, ot, yarpaq, ablaq).
- Oynanan sahə marşrut boyu dəhlizdir (İçərişəhər 36 m, 28 May 40 m): dəhlizin kənarına çıxan küçə və meydanlara metal hasar qoyulur, zombilər o çıxışlardan gəlir (BO2 xəritə sərhədi kimi). Arxadakı real şəhər görünür, amma ora getmək olmur.
- İçərişəhərdə dairəvi yollar var (`build_map.py` `LOOP_VIA`): Xan sarayının altındakı qərb küçəsi + köndələn küçə 4-cü zonadır, üç pullu keçidi var (2→4 şimal, 2→4 köndələn, 4→3). Unity yolu `Loop_<yol>_<sıra>_Z<zona>` markerlərindən oxuyur; düzülüşdə 10.xx/20.xx faizləri bu yollardır (`MapMarkers.PathPoint`). 28 May hələ xəttidir.
- Zona sərhədi: İçərişəhərdə iki zonanı tək başına ayıran ən qısa düz xətt (`zones.line_cut`). 28 May köhnə üsulla: marşrutu kəsən barrikada + əlavə barrikadalar (`_Z12`/`_Z23` teqi ilə eyni qapıya bağlanır). Yoxlama planı: `preview/<xəritə>_layout.png`.
- Maşın, ağac, lampa, küçə əşyaları - xarici yüksək poliqonlu pulsuz modellər (Poly Haven CC0, Sketchfab CC-BY), `tools/assets/assets.json`.
- Pəncərələrin arxasında saxta otaqlar (interior mapping), marşruta yaxın bir neçə binanın birinci mərtəbəsinə girmək olur (BO2 daxili zonaları kimi).
- Atmosfer: gecə, ay işığı, natrium lampaların halosu və işıq konusu, yerə yayılan duman, narın yağış, islaq daş; işıq CI-da bake olunur.

### Yeni xəritə necə əlavə olunur
1. OSM: `tools/osm/<ad>.overpassql` (bbox) → `Fetch OSM data` workflow-u `data/<ad>.osm` yazır.
2. Blender: `tools/blender/build_<ad>.py` (marşrut nöqtələri, landmarklar, markerlər) → `ci/blender.trigger`-də `scripts=build_<ad>.py data/<ad>.osm` → `Blender` workflow-u FBX-i (`Assets/Models/Maps/`) və önizləmələri (`preview/`) repoya yazır.
3. Markerlər (FBX-də Empty): `Route_NNN`, `PlayerSpawn_N`, `ZombieSpawn_N`, `ZoneBarricade_1to2/2to3` (zona sərhədləri buradan hesablanır), `Generator_N`, `BossSpawn`, `ExtractionZone`, `HelicopterLanding` və ya `ExtractionTrainStart/Stop`, `LampLight_N`, `FireBarrel_N`, `SmokeColumn_N`, `Blood_N`.
4. Unity: `ProjectSetup.MapSpecs` (səhnə, işıq, duman) + `GameSetup.Layouts` (qapı qiymətləri, divar silahları, içkilər, sandıq yerləri, pəncərələr, Easter egg) + `Maps.All` (MapDef: boss, möcüzə silah, 4 personaj) + `Loc` (`açar@xəritə` əvəzləri).

## Boss və Easter egg (BO2 standartı)
- Boss (Mob of the Dead-dəki kimi): raund 5–7-də ilk dəfə, sonra hər 4–6 raunddan bir. Kaska başı qoruyur (atəşin 25%-i keçir, kaska qırılır), gövdə zirehi güllənin 35%-ni keçirir. Oyunçu yaxında deyilsə enerjili içki maşınını, sandığı və ya gücləndiricini kilidləyir; açmaq 2000 xal. Öləndə power-up düşür, öldürənə 500 xal.
- Easter egg: generatorlar → 3 obyekti oyat → hər birinin yanında 12 zombi öldür (ruh/enerji axır) → götür → ritual/pult (60 s müdafiə) → evakuasiya (60 s) → zonada olan varsa qələbə.

## Asset-lər və lisenziya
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
- Asset-lər gələndə: silah/personaj/zombi modelləri, səslər, musiqi (`docs/ASSETS.md`).
