# Yeni şəhər üslubu

Xəritə kodla qurulur, əl ilə Blender faylı saxlanmır.

| Fayl | Nə edir |
|---|---|
| `kit.py` | divar, pəncərə, balkon, şüşəbənd, uçqun və s. (nöqtə rəngi: R suvaq, G çirk, B AO, A his) |
| `bina.py` | fasad relyefi (sandrik, arxivolt, dişcik, pilyastr), dam xətti, qapı, novdan / qaz / kabel (`finish`), arxa fon evləri və uzaq siluet (Alov qüllələri, teleqüllə, minarə, liman) |
| `baku.py` | xalça, şəbəkə, baştağ, günbəz, samovar, piştaxta, Qız Qalası |
| `play.py` | kolliziya, avtomat/pəncərə yerləri (`put`, `zwin`), props, işıqlar |
| `street.py` | əsas küçə (2-ci zona) |
| `icheri.py` | bütün İçərişəhər xəritəsi; `VIEWS` - yoxlama kadrları |
| `may28.py` | bütün 28 May xəritəsi: meydan, küçə, metro (z = -5.4), vağzal, perron |
| `rail.py` | vaqon, elektrovoz, metro vaqonu, rels, perron dirəyi, kontakt şəbəkəsi, saat |
| `interact.py` | oyun əşyaları: qazlı su avtomatı, cehiz sandığı, ustaxana, dəzgah... |
| `chalk.py` | divardakı təbaşir silah cizgiləri |
| `gen_tex.py` | xalça, kaşı, ablaq, köhnə boya teksturaları (`--town <Art/Town>` Unity fayllarını birbaşa yazır) |
| `../../textures/town_surface.py` | səthlərin yaxın planı: dənə (8 növ, bütün səviyyələr) və hörgü xəritəsi (High/Ultra) -> `Resources/Town`. `T_*_AH` dəyişəndə yenidən işlət |
| `../../textures/surface_preview.py` | Unity-siz önizləmə: `TownWall.shader`-in öz mətni ilə divar/yer, əvvəl və sonra (`--tier=low`, `medium`) |
| `fetch.py` | Poly Haven (CC0) tekstura və modellərini yükləyir |
| `export.py` | Unity üçün FBX, tekstura və JSON |
| `walk.py` | yoxlama: içindən keçilən görünən divar varmı (hər ixracdan sonra işlət) |
| `plan.py`, `backface.py` | yoxlama: yuxarıdan plan, tərs üzlər |

```
python3 fetch.py && python3 gen_tex.py tex
python3 icheri.py m.blend --render out --fast     # şəkillər
python3 export.py m.blend <Assets> Icheri
python3 may28.py y.blend && python3 export.py y.blend <Assets> May28
python3 interact.py i.blend --export <Assets>/Models/Town/Interact.fbx
```
Poly Haven faylları əlçatan deyilsə (props hazır xəritə FBX-lərindən, teksturalar `Assets/Art/Town`-dan götürülür; nəticə eynidir):
```
python3 proplib.py <private Assets> <out>
export TOWN_LIB=<out>/proplib.blend TOWN_TEX=<out>/tex TOWN_CARS=<private Assets>
python3 icheri.py i.blend && python3 export.py i.blend <Assets surəti> Icheri
```
`TOWN_CARS` 28 May üçün vacibdir: avtomobil işarələri (`Asset_*`) kataloqdan oxunur, yoxdursa JSON-a düşmür.

Unity tərəfi: `Assets/Editor/Setup/ProjectSetup.Town.cs`, `TownKit.cs`; avtomatlar `Place_<ad>` markerindən yerini götürür (`GameSetup.Exact`).
Sürətli yoxlama (yalnız bu xəritə): `ci/unity.trigger` -> `town=1`, `townmap=icherisheher` və ya `may28`.
