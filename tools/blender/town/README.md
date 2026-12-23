# Yeni şəhər üslubu (BO2 "Town" əhvalı)

Xəritə kodla qurulur, əl ilə Blender faylı saxlanmır.

| Fayl | Nə edir |
|---|---|
| `kit.py` | divar, pəncərə, balkon, şüşəbənd, uçqun və s. (nöqtə rəngi: R suvaq, G çirk, B AO, A his) |
| `baku.py` | xalça, şəbəkə, baştağ, günbəz, samovar, piştaxta, Qız Qalası |
| `play.py` | kolliziya, avtomat/pəncərə yerləri (`put`, `zwin`), props, işıqlar |
| `street.py` | əsas küçə (2-ci zona) |
| `icheri.py` | bütün İçərişəhər xəritəsi; `VIEWS` - yoxlama kadrları |
| `interact.py` | oyun əşyaları: qazlı su avtomatı, cehiz sandığı, ustaxana, dəzgah... |
| `chalk.py` | divardakı təbaşir silah cizgiləri |
| `gen_tex.py` | xalça, kaşı, köhnə boya teksturaları |
| `fetch.py` | Poly Haven (CC0) tekstura və modellərini yükləyir |
| `export.py` | Unity üçün FBX, tekstura və JSON |
| `plan.py`, `backface.py` | yoxlama: yuxarıdan plan, tərs üzlər |

```
python3 fetch.py && python3 gen_tex.py tex
python3 icheri.py m.blend --render out --fast     # şəkillər
python3 export.py m.blend <Assets> Icheri
python3 interact.py i.blend --export <Assets>/Models/Town/Interact.fbx
```
Unity tərəfi: `Assets/Editor/Setup/ProjectSetup.Town.cs`, `TownKit.cs`; avtomatlar `Place_<ad>` markerindən yerini götürür (`GameSetup.Exact`).
Sürətli yoxlama (yalnız bu xəritə): `ci/unity.trigger` -> `town=1`.
