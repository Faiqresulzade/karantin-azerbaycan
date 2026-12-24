# Karantin Azərbaycan: buraxılış üçün addımlar

Paket adı: `com.azeribaijanquarantine.game`

## 1. Mənə göndərəcəyin ID-lər
Heç biri gizli deyil, söhbətə yaza bilərsən. Hansı gəlsə, onu qoşub yeni APK yığıram; gəlməyənlər söndürülmüş qalır.

| Xidmət | Haradan | Mənə nə lazımdır |
|---|---|---|
| Unity Cloud (internet otağı) | cloud.unity.com → New project → Settings | Project ID. Həmin layihədə Relay və Lobby xidmətlərini aç |
| AdMob (video) | admob.google.com → Apps → Add app → Android, "No" (hələ mağazada deyil) | App ID (`ca-app-pub-…~…`) və bir Rewarded vahidinin ID-si (`ca-app-pub-…/…`). Privacy & messaging bölməsində GDPR mesajı yarat |
| Firebase (statistika, səhv hesabatı) | console.firebase.google.com → Add project → Android tətbiqi, yuxarıdakı paket adı | `google-services.json` faylı. Analytics və Crashlytics açıq olsun |
| Play Games (liderlər cədvəli) | Play Console → Play Games Services → Setup | Layihə ID-si (rəqəm) və iki cədvəlin ID-si (`CgkI…`): "İçərişəhər: ən yüksək raund", "28 May: ən yüksək raund" (Numeric, Larger is better) |

Play Games üçün Android credential yaradanda iki SHA-1 lazımdır:
- sınaq APK-ları: `6D:55:0E:F2:16:1D:18:AB:57:86:40:92:5D:C1:09:57:54:2B:3D:FE`
- mağaza: Play Console → App integrity → App signing key certificate

## 2. İmza açarı
Açarın faylını və parolunu heç kimə, mənə də göndərmə.

1. Terminalda (Java quraşdırılıb):
```
keytool -genkeypair -v -keystore karantin-upload.jks -alias karantin -keyalg RSA -keysize 2048 -validity 10000
```
2. PowerShell-də faylı mətnə çevirib yaddaşa kopyala:
```
[Convert]::ToBase64String([IO.File]::ReadAllBytes("karantin-upload.jks")) | Set-Clipboard
```
3. GitHub → `karantin-azerbaycan` → Settings → Secrets and variables → Actions → New repository secret:

| Ad | Dəyər |
|---|---|
| `ANDROID_KEYSTORE_BASE64` | 2-ci addımda kopyalanan mətn |
| `ANDROID_KEYSTORE_PASS` | açar faylının parolu |
| `ANDROID_KEY_ALIAS` | `karantin` |
| `ANDROID_KEY_PASS` | açarın parolu (ayrıca soruşmayıbsa, eyni parol) |

4. `karantin-upload.jks` faylını və parolu iki ayrı yerdə saxla.

Bundan sonra mənə "açar hazırdır" yaz, imzalı AAB-ni yığıram.

## 3. Play Console cavabları
**Yaş reytinqi (IARC), kateqoriya: Game**
- Zorakılıq: bəli, insana oxşar zombilərə qarşı, real görünüşlü. Qan: bəli. Parçalanma: bəli.
- Qorxu: bəli. Seksual məzmun, söyüş, narkotik, alkoqol, siqaret, qumar: yox (içkilər enerji içkisidir, sandıq yalnız oyundaxili xalla açılır).
- Real pulla alış: yox. İstifadəçilər bir-biri ilə əlaqə qurur: bəli (birlikdə oyun, ləqəb və hazır ifadələr). Yer paylaşılır: yox. Yalnız dəvətlə (otaq kodu): bəli. Bloklama, şikayət, çat moderasiyası: yox.
- 2026-12-24-də göndərilib: şərait və reaksiyalar real, yaxından və tez-tez; insanlara qarşı qan orta, zombilərə qarşı yüksək; qorxu tez-tez, davamlı təhlükə hissi var. Nəticə: IARC 16+, PEGI 16, USK 18, ESRB M, Koreya rədd.

**Hədəf yaş:** 16-17 və 18+. Uşaqlar üçün deyil.

**Reklam:** AdMob qoşulan build-də "bəli". Reklam identifikatoru: bəli (reklam, analitika).

**Məlumat təhlükəsizliyi** (xidmətlər qoşulan build üçün):

| Məlumat | Toplanır | Paylaşılır | Məqsəd |
|---|---|---|---|
| Təxmini yer (IP-dən) | bəli | bəli | reklam, analitika, fırıldağın qarşısını almaq |
| Tətbiqdə hərəkətlər | bəli | bəli | analitika, reklam |
| Səhv qeydləri (Crash logs) | bəli | yox | analitika |
| Diaqnostika | bəli | bəli | analitika, reklam |
| Cihaz və ya başqa identifikator | bəli | bəli | reklam, analitika, fırıldağın qarşısını almaq |

Ötürmə zamanı şifrələnir: bəli. Silinmə sorğusu: bəli, e-poçtla. Xidmətsiz build-də (indiki APK) bu cədvəldən heç nə toplanmır.

**Məxfilik səhifəsi:** https://faiqresulzade.github.io/karantin-azerbaycan-privacy

**Test:** hesabın fərdidirsə və 13 noyabr 2023-dən sonra açılıbsa, bu oyun üçün də 14 gün ərzində 12 testerlik qapalı test lazımdır.
