# BO2 rəqəmləri

Silah cədvəli (`Assets/Scripts/Content/Weapons.cs`) BO2 zombi rejiminin ölçülərini işlədir. Adlar və modellər bizimdir.

Mənbələr:
- BO2 silah fayllarının dəyərləri: github.com/Jbleezy/BO2-Reimagined (`weapons/zm`). Modun dəyişdirdikləri README-yə görə geri qaytarılıb.
- M14, MP5, AK-74u, M16, Galil, Olympia: w.atwiki.jp/blackops2_cod (40-42-ci səhifələr).
- RPD və Barrett: callofduty.fandom.com "Upgraded Weapons/Black Ops II".
- Məsafələr düymdən metrə çevrilib (1 düym = 0.0254 m).

| Bizdə | BO2 |
|---|---|
| Ko-9 | M1911 / Mustang and Sally |
| Qala-14 | M14 |
| Olimp | Olympia |
| Şimşək | MP5 |
| Bakı-74 | AK-74u |
| Abşeron 12 | Remington 870 MCS |
| Xəzər AR | Galil |
| Şahdağ M3 | M16A1 |
| Bayıl LMG | RPD |
| Sumqayıt-57 | PDW-57 |
| Neft Daşı | SVU-AS |
| Gəmiqaya | RPG |
| Beşatan | Python |
| Plazma Tapança / II | Ray Gun / Mark II |
| Qobustan S12 | S12 |
| Şirvan F1 | MTAR |
| Lənkəran SAW | LSAT |
| Şuşa .50 | Barrett M82A1 |
| Xınalıq 93 | B23R |
| Hakim .410 | Executioner |
| Göygöl MGL | War Machine |
| Uçan Bıçaq | Ballistic Knife |

Atəşgah və Pantoqraf bizim silahlarımızdır, BO2-də qarşılığı yoxdur.

Dəqiq mənbəsi tapılmayan və oxşar silahdan götürülən dəyərlər: M14, MP5, AK-74u, M16, Galil, Olympia, Python, RPD və Barrett-in
doldurma müddəti; bu silahların uzaq məsafədə zərərinin azalması.

Başqa rəqəmlər:
- Zombi canı: 150, hər raundda +100, 10-cu raunddan x1.1.
- Zombi zərbəsi 60; oyunçu 100, Zireh ilə 250.
- Qumbara 300-75 + 100-200 + raund; Claymore 200-50 + (100-200) x raund; mərmi əlavəsi (0-100) x raund.
- Bıçaq 150, Xəncər 1000, elektrik kasteti 1500.
- Yeriş 4.83 m/s, qaçış 7.24 m/s; baxış bucağı 65 (şaquli 51 dərəcə).
- Zombi sürəti (BO2 `_zm.gsc`, `_zm_utility.gsc`): raund 1-də move_speed 1 (hamı yeriyir), sonra raund x 8; təsadüfi (s, s+35): <=35 yeriş,
  <=70 qaçış, qalanı sprint. "Asan": raund x 2, aralıq 25, sprint yoxdur. 4-cü raunddan sonuncu zombi sprintə keçir (`zombie_speed_up`).
- Zombinin m/s sürəti (0.75 / 3.0 / 4.7), yerdən çıxma (3.6 / 2.6 / 1.8 s) və dırmaşma (2.3 / 1.6 / 0.9 s) müddəti təxminidir: BO2-də
  bunlar animasiya fayllarındadır, skriptdə rəqəm yoxdur.
- Raund 1-də Ko-9: gövdəyə 6, başa 3 güllə; bıçaq 1 zərbə. Qolun arxasında gövdə varsa zərər gövdəyə sayılır.
- Zombi boyu 1.76 m (qadın 1.66), boss 2.35 m; oyunçu 1.80, kamera 1.62. BO2-də zombi ~1.8 m-dir. Miqyas `bindings.json`-dadır: Mixamo
  zombi modellərinin çoxu 2.03-2.07 m gəlir.
