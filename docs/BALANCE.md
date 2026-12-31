# Balans rəqəmləri

Rəqəmlər 2026-12-24-də Faig-in seçimi ilə öz balansımıza keçirilib. Kodda yerləri: `Assets/Scripts/Content/Weapons.cs`, `Core/GameConfig.cs`,
`Content/Perks.cs`. Rəqəmi dəyişəndə `SmokeTest.Rules.cs` 63-64-cü addımlarını, qiymət mətnlərini (`Loc.cs`, `LocTr.cs`) və bu cədvəli də yenilə.

## Silahlar

| Silah | Zərər | Baş × | Atəş/s | Daraq / ehtiyat | Doldurma (boş) | Güclənmiş zərər | Güc. daraq / ehtiyat |
|---|---|---|---|---|---|---|---|
| Ko-9 | 22 | 3.2 | 10 | 8 / 88 | 1.73 (1.91) | 1100 | 12 / 60 |
| Qala-14 | 100 | 3 | 9.8 | 8 / 104 | 2.31 (2.84) | 190 | 16 / 208 |
| Olimp | 85×8 | 1 | 4.8 | 2 / 40 | 2.85 (2.85) | 210×12 | 2 / 64 |
| Şimşək SMG | 95 | 4 | 13.1 | 30 / 150 | 2.12 (2.7) | 130 | 40 / 240 |
| Bakı-74 | 130 | 4 | 11.9 | 20 / 160 | 2.04 (2.52) | 205 | 40 / 280 |
| Abşeron 12 | 290×4 | 1 | 1.43 | 6 / 54 | 0.52 (0.52) | 565×4 | 10 / 80 |
| Xəzər AR | 140 | 4 | 13.1 | 35 / 280 | 2.62 (3.41) | 210 | 35 / 455 |
| Şahdağ M3 | 105 | 4 | 14.8 | 30 / 150 | 2.15 (2.5) | 160 | 30 / 330 |
| Bayıl LMG | 135 | 3 | 13.2 | 90 / 360 | 6.51 (6.51) | 170 | 125 / 625 |
| Sumqayıt-57 | 95 | 4 | 11.9 | 50 / 200 | 2.47 (3.04) | 190 | 50 / 400 |
| Neft Daşı | 590 | 7 | 6.4 | 12 / 84 | 3.18 (3.71) | 965 | 12 / 168 |
| Gəmiqaya | 650 | 1 | 2.9 | 1 / 22 | 3.09 (3.09) | 1300 | 8 / 48 |
| Beşatan | 930 | 1.5 | 5.3 | 6 / 78 | 2.94 (2.94) | 930 | 12 / 84 |
| Plazma Tapança | 1100 | 1 | 2.8 | 20 / 140 | 3.18 (3.18) | 1100 | 40 / 160 |
| Plazma Tapança II | 1900 | 4 | 8.8 | 21 / 168 | 2.85 (2.85) | 3300 | 42 / 210 |
| Atəşgah | 2100 | 1 | 1.2 | 6 / 36 | 3.2 (3.2) | 4200 | 10 / 60 |
| Pantoqraf | 3150 | 1 | 0.9 | 3 / 15 | 3.4 (3.4) | 6300 | 6 / 30 |
| Qobustan S12 | 285×4 | 1 | 7.3 | 10 / 30 | 2.9 (3.52) | 595×4 | 10 / 60 |
| Şirvan F1 | 150 | 4 | 11.9 | 30 / 270 | 2.62 (3.12) | 210 | 30 / 390 |
| Lənkəran SAW | 180 | 3 | 13.1 | 110 / 440 | 6.58 (6.58) | 210 | 110 / 660 |
| Şuşa .50 | 635 | 10 | 6.4 | 5 / 35 | 2.94 (3.56) | 955 | 7 / 49 |
| Xınalıq 93 | 150 | 2 | 16.4 | 15 / 120 | 1.73 (1.91) | 190 | 20 / 200 |
| Hakim .410 | 140×8 | 1 | 4.1 | 5 / 70 | 2.76 (2.76) | 380×12 | 5 / 95 |
| Göygöl MGL | 215 | 1 | 2.1 | 6 / 18 | 2.62 (2.62) | 650 | 6 / 54 |
| Uçan Bıçaq | 550 | 1.5 | 1.9 | 1 / 5 | 1.17 (1.17) | 1100 | 1 / 11 |

Hər silahın baş, boyun, gövdə və qol-ayaq çarpanı var. Məsafə artdıqca zərər düz xətlə azalır.

## Zombi

- Can: 100, hər raundda +45 (10-da 505), sonra x1.15; 24-cü raunddan 980 × 1.09^(n-9). Raund 20-də 2043, raund 30-da 5987.
- Zərbə 21-dən 26-ya (raund 1-10), sonra hər raundda +4.1, 17-dən 55. Oyunçunun canı 100, Zireh İçkisi ilə 240: 1-7-də beş, 8-11-də dörd, 12-15-də üç, 16-dan iki zərbəyə (Zireh ilə 17-dən beş) yıxılır. İki zərbənin arası 1.4 s, 14-dən 1 s.
- Sürət: yeriş 0.75, qaçış 3.0 (6-10-da 2.55), sprint 4.7 m/s. 1-5 hamı yeriyir, 6-10 hər 5-10 zombidən biri qaçır, 11-dən qaçan, 13-dən sprint edən payı artır (`GameConfig.GaitShare`).
  "Asan" çətinlikdə 10-a qədər hamı yeriyir, sprint yoxdur. Raundun sonuncu zombisi 6-dan qaçır, 11-dən sprint edir. Boss, sürü, qonaq və xüsusi düşmənlər, generatora hücum 10-cu raunddan sonra.
- Say (tək): 6, 8, 10, 12, 15, 17, 19, 21, 23, 25, sonra 26, 29, 33, 37, 41, 46 (16-dan əvvəlki düstur). Eyni anda 5-dən 14-ə, 13-dən tam sürü. İki zombinin arası 3.2 s-dən 2.0 s-ə (raund 10), 15-dən əvvəlki əyri.
- Yerdən çıxma 3.6 / 2.6 / 1.8 s, pəncərədən aşma 2.3 / 1.6 / 0.9 s (yeriş / qaçış / sprint).
- İnsan kimi səhvlər (`ZombieAI.Moves.cs`; yalnız adi yeriyən/qaçan, pəncərədə və zərbə vaxtı yoxdur): təqibdən əvvəl 0.5-1.2 s ətrafa baxma (yeriyən 45%, qaçan 20%),
  10-28 s-dən bir 1.05 s büdrəmə (oyunçuya 4.5 m-dən uzaqda), ayağa güllədə 3-25% və ölümcül olmayan partlayışda 20-60% yıxılma (0.85 s yıxılır, 1.55 s qalxır, 9 s təkrar yoxdur).
  İtən yol ×1.15 sürətlə qaytarılır (ən çoxu 8 s), ona görə orta sürət dəyişmir. Yıxılan zombi vurulur, ölsə yerdə qalır.
- Boy: kişi zombi 1.76 m, qadın 1.64-1.72 m, boss 2.35 m. Oyunçu 1.80 m, kamera 1.62 m. Miqyas private repodakı `bindings.json`-dadır.
- Raund 1-də Ko-9 ilə gövdəyə 4, başa 2 güllə; bıçaqla 1 zərbə (raund 1-2). Qolun arxasında gövdə varsa zərər gövdəyə sayılır.

## Xal və qiymətlər

- Başlanğıc 500. Zərbə 10. Öldürmə: gövdə 60, qol-ayaq 50, boyun 80, baş 110, bıçaq 140, partlayış 50.
- Sirli Qutu 1000 (Ucuz Bazar vaxtı 50). Gücləndirmə 5500, əlavə 2200, güclənmiş silahın patronu 4000.
- İçkilər: Zireh 2400, Dirilmə 1400 (təkbaşına 500), Sürət 2800, Qoşa Atəş 2200, Nəfəs Çayı 1900, Dəvə Yükü 3800, Qartal Gözü 1600,
  Məzar Daşı 2100, Kölgə Əkizi 1900, İldırım Albalısı 2200, Kərkəs 2700, Zərbə Dalğası 1800.
- Xəncər 2800 (zərər 1080), elektrik kasteti 5600 (1620), bıçaq zərəri 145, yapışan qumbara 300, mina 900.

## Hərəkət

- Yeriş 4.9, qaçış 7.1 m/s. Baxış bucağı 65 (şaquli 51 dərəcə), ayarlarda 90-a qədər.
- Can 2.6 s sonra bərpa olunmağa başlayır, az qalanda 4.6 s.
