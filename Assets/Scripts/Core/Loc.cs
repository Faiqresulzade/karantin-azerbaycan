// Baku Quarantine - AZ/EN/TR lokalizasiya (türkcə: LocTr.cs, çatmayan mətn Azərbaycanca göstərilir). Açar tapılmasa açarın özü göstərilir.
// Xəritəyə xas mətn: "<açar>@<xəritə>" (məs. "ritual@may28") həmin xəritədə ümumi açarın yerinə işlənir.
using System.Collections.Generic;
using UnityEngine;

namespace BakuQuarantine.Core
{
    public enum Lang { Az, En, Tr }

    public static class Loc
    {
        const string PrefKey = "bq_lang";
        static int _lang = -1;               // keş: PlayerPrefs hər Get-də oxunmasın (Android-də JNI çağırışıdır)
        public static Lang Lang
        {
            get { if (_lang < 0) _lang = Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, (int)SystemLang()), 0, 2); return (Lang)_lang; }
            set { _lang = (int)value; PlayerPrefs.SetInt(PrefKey, _lang); PlayerPrefs.Save(); }
        }
        public static bool IsEnglish => Lang == Lang.En;
        public static string LangName => Lang == Lang.En ? "English" : Lang == Lang.Tr ? "Türkçe" : "Azərbaycan";

        /// <summary>İlk açılışda dil: telefon türkcədirsə Türkçe, qalanlarda Azərbaycan (Azərbaycanda telefonların çoxu ingiliscə və ya rusca qurulub).</summary>
        static Lang SystemLang() => Application.systemLanguage == SystemLanguage.Turkish ? Lang.Tr : Lang.Az;

        /// <summary>Kontent adları (silah, içki, bonus, personaj...): ingiliscə - ayrıca, türkcə - LocTr cədvəlindən, yoxdursa Azərbaycanca.</summary>
        public static string Name(string az, string en) => Lang == Lang.En ? en : Lang == Lang.Tr && az != null && LocTr.Names.TryGetValue(az, out var tr) ? tr : az;

        static string Pick(string key, string[] v)
            => Lang == Lang.En ? v[1] : Lang == Lang.Tr && LocTr.Texts.TryGetValue(key, out var tr) ? tr : v[0];

        public static bool Has(string key) => T.ContainsKey(key);

        /// <summary>Test üçün: bütün açarlar.</summary>
        public static IEnumerable<string> Keys => T.Keys;

        static int _tips;
        /// <summary>Yükləmə ekranındakı məsləhətlərin sayı (tip_0, tip_1...).</summary>
        public static int Tips { get { while (T.ContainsKey("tip_" + _tips)) _tips++; return _tips; } }

        static readonly Dictionary<string, string[]> T = new Dictionary<string, string[]>
        {
            // ---- menyu
            { "title", new[] { "KARANTİN AZƏRBAYCAN", "KARANTIN AZERBAIJAN" } },
            { "solo", new[] { "TƏK OYNA", "PLAY SOLO" } },
            { "create", new[] { "İNTERNET OTAĞI", "INTERNET ROOM" } },
            { "join", new[] { "OTAĞA QOŞUL", "JOIN ROOM" } },
            { "code_hint", new[] { "Otaq kodu", "Room code" } },
            { "online_soon", new[] { "Onlayn rejim tezliklə", "Online mode coming soon" } },
            { "settings", new[] { "AYARLAR", "SETTINGS" } },
            { "quality", new[] { "Qrafika", "Graphics" } },
            { "autofire", new[] { "Avtomatik atəş", "Auto-fire" } },
            { "sens", new[] { "Həssaslıq", "Sensitivity" } },
            { "ads_sens", new[] { "Nişan həssaslığı", "ADS sensitivity" } },
            { "gyro", new[] { "Giroskop", "Gyroscope" } },
            { "gyro_off", new[] { "SÖNÜLÜ", "OFF" } },
            { "gyro_ads", new[] { "NİŞANDA", "WHEN AIMING" } },
            { "gyro_always", new[] { "HƏMİŞƏ", "ALWAYS" } },
            { "gore", new[] { "Qan və parçalanma", "Gore" } },
            { "gore_full", new[] { "TAM", "FULL" } },
            { "gore_reduced", new[] { "AZ", "REDUCED" } },
            { "fps", new[] { "FPS göstər", "Show FPS" } },
            { "layout", new[] { "DÜYMƏLƏRİ DÜZƏLT", "EDIT BUTTONS" } },
            { "layout_reset", new[] { "STANDART", "DEFAULT" } },
            { "save", new[] { "SAXLA", "SAVE" } },
            { "on", new[] { "AÇIQ", "ON" } },
            { "off", new[] { "SÖNÜLÜ", "OFF" } },
            { "lang", new[] { "Dil: AZ", "Language: EN" } },
            { "back", new[] { "GERİ", "BACK" } },
            { "ready", new[] { "HAZIRAM", "READY" } },
            { "notready", new[] { "HAZIR DEYİL", "NOT READY" } },
            { "start", new[] { "BAŞLA", "START" } },
            { "leave", new[] { "ÇIX", "LEAVE" } },
            { "lobby", new[] { "OTAQ", "LOBBY" } },
            { "loading", new[] { "Yüklənir...", "Loading..." } },
            { "auto", new[] { "Avto", "Auto" } },
            // ---- menyu (klassik axını, BQ üslubu)
            { "m_zombies", new[] { "ZOMBİLƏR", "ZOMBIES" } },
            { "m_solo", new[] { "TƏK OYUNÇU", "SOLO" } },
            { "m_solo_sub", new[] { "Xəritə və rejim seç, tək başına sağ qal", "Pick a map and a mode, survive on your own" } },
            { "m_online", new[] { "BİRLİKDƏ OYNA", "PLAY TOGETHER" } },
            { "m_online_sub", new[] { "2–4 nəfər · eyni Wi-Fi və ya internet, otaq kodu ilə", "2–4 players · same Wi-Fi or internet, with a room code" } },
            { "m_online_off", new[] { "İnternet üzərindən otaq tezliklə açılacaq", "Internet rooms are coming soon" } },
            { "m_settings_sub", new[] { "Qrafika, nəzarət, səs, dil", "Graphics, controls, audio, language" } },
            { "m_controls", new[] { "NƏZARƏT", "CONTROLS" } },
            { "m_controls_sub", new[] { "Düymələr və hərəkətlər", "Buttons and moves" } },
            { "m_credits_sub", new[] { "Xəritə məlumatları, modellər, şriftlər", "Map data, models, fonts" } },
            { "m_quit", new[] { "ÇIXIŞ", "QUIT" } },
            { "m_quit_q", new[] { "Oyundan çıxılsın?", "Quit the game?" } },
            { "m_privacy", new[] { "Məxfilik siyasəti", "Privacy policy" } },
            { "m_foot", new[] { "İçərişəhər və 28 May: Bakının tanınan yerləri", "The Old City and 28 May: well-known places in Baku" } },
            { "m_back", new[] { "← GERİ", "← BACK" } },
            { "m_custom", new[] { "Tək oyunçu · fərdi oyun", "Solo · custom game" } },
            { "m_map", new[] { "Xəritə", "Map" } },
            { "guest_hook", new[] { "DƏMİR DALĞIC GƏLİR!", "THE IRON DIVER IS COMING!" } },
            { "guest_ghost", new[] { "KABUS XALLARINA GƏLİR!", "A WRAITH IS AFTER YOUR POINTS!" } },
            { "guest_volt", new[] { "CƏRƏYAN ADAM GƏLİR!", "THE LIVE WIRE IS COMING!" } },
            { "guest_dead", new[] { "Təhlükə məhv edildi", "Threat destroyed" } },
            { "hooked", new[] { "QARMAQDASAN! BAŞINA ATƏŞ AÇ!", "HOOKED! SHOOT ITS HEAD!" } },
            { "robbed", new[] { "Kabus {0} xal oğurladı!", "The Wraith stole {0} points!" } },
            { "robbed_back", new[] { "Oğurlanan {0} xal qayıtdı", "{0} stolen points recovered" } },
            { "pp0", new[] { "Xilaskar", "Rescuer" } }, { "pp0_how", new[] { "{0} dəfə dirilt (özün dirilmək də sayılır)", "Revive {0} times (self-revives count)" } },
            { "pp0_fx", new[] { "Diriltmə iki dəfə sürətli", "Revive twice as fast" } },
            { "pp1", new[] { "Canlı Zireh", "Living Armor" } }, { "pp1_how", new[] { "Zireh İçkisini 6-cı raunda qədər al: {0} dəfə", "Buy the Armor perk before round 6: {0} times" } },
            { "pp1_fx", new[] { "+90 can. 15-ci raundda itir", "+90 health. Lost at round 15" } },
            { "pp2", new[] { "Nişançı", "Marksman" } }, { "pp2_how", new[] { "{0} zombini başından öldür", "Kill {0} zombies with headshots" } },
            { "pp2_fx", new[] { "Başa zərər 2 dəfə. Başdan öldürməsiz raunddan sonra itir", "Double headshot damage. Lost after a round without a headshot kill" } },
            { "pp3", new[] { "Dülgər", "Carpenter" } }, { "pp3_how", new[] { "{0} taxta vur", "Rebuild {0} boards" } },
            { "pp3_fx", new[] { "Bir dəfəyə iki taxta. Sınıq pəncərə qoyub taxta vurmasan itir", "Two boards at once. Lost if you ignore broken windows for a round" } },
            { "pp4", new[] { "Ani Qisas", "Instant Revenge" } }, { "pp4_how", new[] { "Ani Ölümü {0} dəfə heç kimi öldürmədən keçir", "Let Insta-Kill run out without a kill {0} times" } },
            { "pp4_fx", new[] { "Ani Ölüm vaxtı sənə toxunan zombi ölür. Bir istifadəlik", "Zombies that touch you during Insta-Kill die. One use" } },
            { "pp5", new[] { "Zərbəyə Dözüm", "Hard Landing" } }, { "pp5_how", new[] { "Hündürdən düşüb {0} dəfə ayaqda qal", "Survive {0} damaging falls" } },
            { "pp5_fx", new[] { "Düşəndə zərər yox, ətrafa partlayış", "No fall damage, you land with an explosion" } },
            { "pp6", new[] { "Qaytarılan Xal", "Cash Back" } }, { "pp6_how", new[] { "{0} içki al", "Buy {0} perks" } },
            { "pp6_fx", new[] { "İçkini çömbəlib alanda yarısı qayıdır (ən çox 1000). Ayaq üstə alsan itir", "Half back (max 1000) when you buy a perk crouched. Lost if you buy standing" } },
            { "pp7", new[] { "Toxunulmaz İçki", "Perk Keeper" } }, { "pp7_how", new[] { "Eyni anda 4 içkin olsun: {0} oyunda", "Hold 4 perks at once: in {0} matches" } },
            { "pp7_fx", new[] { "Yıxılıb diriləndə içkilər qalır. Bir istifadəlik", "Keep your perks after being revived. One use" } },
            { "pp8", new[] { "Bəxtli Sandıq", "Lucky Box" } }, { "pp8_how", new[] { "Sandıqdan {0} silah götür", "Take {0} weapons from the box" } },
            { "pp8_fx", new[] { "Möcüzə silah ehtimalı 3 dəfə. Ayı çıxanda itir", "Triple wonder weapon odds. Lost when the teddy bear shows up" } },
            { "pp9", new[] { "Təzə Başlayan", "Fresh Start" } }, { "pp9_how", new[] { "Divardan Qala-14 və ya Olimp al: {0} dəfə", "Buy the Qala-14 or Olimp off the wall: {0} times" } },
            { "pp9_fx", new[] { "Növbəti alışda yerinə Plazma Tapança çıxır. Bir istifadəlik", "The next one is a Plasma Pistol instead. One use" } },
            { "pp10", new[] { "Yarı Qiymət", "Half Price" } }, { "pp10_how", new[] { "Bir Qoşa Xal vaxtı 5000 xal qazan: {0} dəfə", "Earn 5000 during one Double Points: {0} times" } },
            { "pp10_fx", new[] { "Qoşa Xal vaxtı hər şey yarı qiymətə. Yıxılanda itir", "Everything is half price during Double Points. Lost when you go down" } },
            { "pp11", new[] { "Snayper Xalı", "Sniper Bounty" } }, { "pp11_how", new[] { "{0} zombini snayperlə öldür", "Kill {0} zombies with sniper rifles" } },
            { "pp11_fx", new[] { "Snayper öldürməsinə +50 xal. Yıxılanda itir", "+50 points per sniper kill. Lost when you go down" } },
            { "pp12", new[] { "Tapançaçı", "Gunslinger" } }, { "pp12_how", new[] { "{0} zombini tapança ilə öldür", "Kill {0} zombies with pistols" } },
            { "pp12_fx", new[] { "Tapança öldürməsinin xalı 2 qat. Tapançasız raunddan sonra itir", "Double points for pistol kills. Lost after a round without one" } },
            { "pp13", new[] { "Usta Dülgər", "Master Carpenter" } }, { "pp13_how", new[] { "Dülgər bonusunu {0} dəfə götür", "Pick up {0} Carpenter power-ups" } },
            { "pp13_fx", new[] { "Dülgər bonusu sənə 2 qat xal verir və qalxanını təmir edir", "Carpenter pays you double and repairs your shield" } },
            { "perma_on", new[] { "DAİMİ ÜSTÜNLÜK: {0}", "PERMANENT UPGRADE: {0}" } },
            { "perma_off", new[] { "İtirildi: {0}", "Lost: {0}" } },
            { "profile_off", new[] { "Dəyişdirilmiş ayarlarla oyunda işləmir", "Not available with custom game settings" } },
            { "bank_in", new[] { "Banka yatır [{0}] · balans {1}", "Deposit [{0}] · balance {1}" } },
            { "bank_out", new[] { "Bankdan çıxar +{0} · balans {1}", "Withdraw +{0} · balance {1}" } },
            { "bank_empty", new[] { "Bankda kifayət qədər xal yoxdur · balans {0}", "Not enough points in the bank · balance {0}" } },
            { "bank_full", new[] { "Bank doludur · balans {0}", "The bank is full · balance {0}" } },
            { "locker_store", new[] { "Şkafa qoy: {0}", "Store: {0}" } },
            { "locker_take", new[] { "Şkafdan götür: {0}", "Take: {0}" } },
            { "locker_swap", new[] { "Əldəkini dəyiş: {0}", "Swap for: {0}" } },
            { "locker_empty", new[] { "Silah şkafı boşdur", "The weapon locker is empty" } },
            { "locker_have", new[] { "Bu silah artıq səndədir", "You already carry this weapon" } },
            { "rank0", new[] { "Sümük", "Bone" } }, { "rank1", new[] { "Çarpaz Sümüklər", "Crossed Bones" } }, { "rank2", new[] { "Kəllə", "Skull" } },
            { "rank3", new[] { "Bıçaqlı Kəllə", "Skull and Knives" } }, { "rank4", new[] { "Qırmalı Kəllə", "Skull and Shotguns" } },
            { "rank_next", new[] { "Növbəti: {0} - {1} öldürmə və {2}-ci raund", "Next: {0} - {1} kills and round {2}" } },
            { "m_profile", new[] { "DÖYÜŞ QEYDİ", "COMBAT RECORD" } },
            { "m_profile_sub", new[] { "Rütbə, daimi üstünlüklər, bank", "Rank, permanent upgrades, bank" } },
            { "m_rank", new[] { "Rütbə", "Rank" } }, { "m_perma", new[] { "DAİMİ ÜSTÜNLÜKLƏR", "PERMANENT UPGRADES" } },
            { "m_perma_have", new[] { "AÇIQ", "ACTIVE" } }, { "m_bank", new[] { "Bank", "Bank" } }, { "m_locker", new[] { "Silah şkafı", "Weapon locker" } },
            { "m_none", new[] { "boş", "empty" } }, { "m_total_kills", new[] { "Öldürmə", "Kills" } }, { "m_total_heads", new[] { "Başdan öldürmə", "Headshot kills" } },
            { "m_total_match", new[] { "Oyun / raund", "Matches / rounds" } }, { "m_best_round", new[] { "Ən yaxşı raund", "Best round" } },
            { "m_kpd", new[] { "Bir yıxılmaya öldürmə", "Kills per down" } }, { "m_streak", new[] { "Ardıcıl gün", "Day streak" } },
            { "gd1", new[] { "Qalxan", "Shield" } }, { "gd1_p0", new[] { "Qapı lövhəsi", "Door panel" } }, { "gd1_p1", new[] { "Metal çərçivə", "Metal frame" } }, { "gd1_p2", new[] { "Qoruyucu şüşə", "Visor glass" } },
            { "gd2", new[] { "Turbin", "Turbine" } }, { "gd2_p0", new[] { "Pərvanə", "Fan blades" } }, { "gd2_p1", new[] { "Dinamo", "Dynamo" } }, { "gd2_p2", new[] { "Dirək", "Post" } },
            { "gd3", new[] { "Avtomat Turel", "Auto Turret" } }, { "gd3_p0", new[] { "Köhnə pulemyot", "Old machine gun" } }, { "gd3_p1", new[] { "Patron qutusu", "Ammo can" } }, { "gd3_p2", new[] { "Mühərrik", "Motor" } },
            { "gd4", new[] { "Atıcı Platforma", "Launch Pad" } }, { "gd4_p0", new[] { "Böyük yay", "Big spring" } }, { "gd4_p1", new[] { "Qaz balonu", "Gas bottle" } }, { "gd4_p2", new[] { "Dəmir lövhə", "Steel plate" } },
            { "gd_part", new[] { "Hissəni götür: {0} ({1})", "Take part: {0} ({1})" } },
            { "gd_missing", new[] { "Dəzgah: {0} - hissələr {1}/{2}", "Workbench: {0} - parts {1}/{2}" } },
            { "gd_build", new[] { "Saxla: {0} yığ", "Hold to build: {0}" } },
            { "gd_take", new[] { "Götür: {0}", "Take: {0}" } },
            { "gd_ready", new[] { "BÜTÜN HİSSƏLƏR TAPILDI - DƏZGAHA GEDİN", "ALL PARTS FOUND - GO TO THE WORKBENCH" } },
            { "gd_built", new[] { "{0} YIĞILDI", "{0} BUILT" } },
            { "gd_broken", new[] { "{0} dağıldı - dəzgahdan yenisini götür", "{0} broke - take a new one from the workbench" } },
            { "lan_create", new[] { "EYNİ Wİ-Fİ-DA OTAQ", "SAME WI-FI ROOM" } },
            { "lan_create_sub", new[] { "İnternet lazım deyil · hotspot da olar", "No internet needed · a hotspot works too" } },
            { "lan_created", new[] { "Otaq hazırdır, kodu dostlarına de", "Room is ready, share the code" } },
            { "lan_no_wifi", new[] { "Wi-Fi tapılmadı: Wi-Fi-a qoşul və ya hotspot aç", "No Wi-Fi: connect to Wi-Fi or turn on a hotspot" } },
            { "lan_fail", new[] { "Otaq açılmadı, yenidən yoxla", "Could not open the room, try again" } },
            { "lan_not_found", new[] { "Otaq tapılmadı: kod və Wi-Fi eyni olmalıdır", "Room not found: check the code and the Wi-Fi" } },
            { "net_joined", new[] { "Otağa qoşuldun", "Joined the room" } },
            { "net_no_room", new[] { "Otaq tapılmadı: kodu yoxla", "Room not found: check the code" } },
            { "net_offline", new[] { "İnternet bağlantısı yoxdur", "No internet connection" } },
            { "net_failed", new[] { "Server cavab vermədi, bir az sonra yenidən yoxla", "The server did not answer, try again shortly" } },
            { "net_full", new[] { "Otaq doludur (4 nəfər)", "The room is full (4 players)" } },
            { "net_version", new[] { "Oyunun versiyası fərqlidir: hər iki telefonda yenilə", "Different game version: update it on both phones" } },
            { "net_migrating", new[] { "Host çıxdı - oyun davam edir", "The host left - continuing the game" } },
            { "net_stall", new[] { "Host cavab vermir, gözlənilir…", "Waiting for the host…" } },
            { "net_left", new[] { "{0} çıxdı", "{0} left" } }, { "net_joined_name", new[] { "{0} qoşuldu", "{0} joined" } },
            { "m_nick", new[] { "Adın", "Your name" } }, { "m_nick_hint", new[] { "yoldaşların görəcəyi ad", "the name your team sees" } },
            { "m_to_room", new[] { "OTAĞA QAYIT", "BACK TO ROOM" } }, { "m_to_room_sub", new[] { "Hamı ilə birlikdə: xəritəni və ayarları dəyiş", "With everyone: change the map and settings" } },
            { "m_to_room_q", new[] { "Bu oyun bitəcək və hamı otağa qayıdacaq. Davam edilsin?", "This match will end and everyone returns to the room. Continue?" } },
            { "m_wait_host", new[] { "Hostu gözlə: yeni oyunu o başladır", "Wait for the host to start the next game" } },
            { "m_leave_save_q", new[] { "Oyun saxlanılıb. Sonra {0}-ci raundun əvvəlindən davam edə bilərsən.", "The game is saved. You can continue from the start of round {0} later." } },
            { "say0", new[] { "Kömək et!", "Help me!" } }, { "say1", new[] { "Bura gəl", "Come here" } }, { "say2", new[] { "Qaçaq!", "Let's run!" } }, { "say3", new[] { "Patronum bitdi", "Out of ammo" } },
            { "say4", new[] { "Keçidi açaq", "Open the passage" } }, { "say5", new[] { "Generatoru qoru", "Defend the generator" } }, { "say6", new[] { "Gözlə", "Wait" } }, { "say7", new[] { "Əla!", "Nice!" } },
            { "net_lost", new[] { "Əlaqə kəsildi", "Connection lost" } },
            { "m_rules", new[] { "OYUN AYARLARI", "GAME SETTINGS" } },
            { "m_rules_note", new[] { "Standart olmayan ayarla oynanan oyun rekord sayılmır.", "Games with non-standard settings don't count as a best result." } },
            { "r_start_round", new[] { "Başlanğıc raundu", "Starting round" } },
            { "r_easy", new[] { "Asan", "Easy" } },
            { "r_easy_long", new[] { "Asan çətinlik", "Easy difficulty" } },
            { "r_headshots", new[] { "Yalnız başa atəş", "Headshots only" } },
            { "r_magic", new[] { "Sandıq, içki, bonuslar", "Box, perks, power-ups" } },
            { "r_nomagic", new[] { "sandıqsız və içkisiz", "no box or perks" } },
            { "r_round_fmt", new[] { "Raund {0}", "Round {0}" } },
            { "r_standard", new[] { "standart", "standard" } },
            { "m_not_ranked", new[] { "Fərdi ayarlar: rekord yazılmır", "Custom settings: no best result saved" } },
            { "m_special", new[] { "Xüsusi düşmənlər", "Special enemies" } },
            { "trap_electric", new[] { "Elektrik tələsi", "Electric trap" } },
            { "trap_fire", new[] { "Yanğın tələsi", "Fire trap" } },
            { "trap_activate", new[] { "İşə sal", "Activate" } },
            { "trap_cooldown", new[] { "Tələ soyuyur", "Trap cooling down" } },
            { "z_exploder", new[] { "Partlayan", "Bloater" } },
            { "z_jumper", new[] { "Sıçrayan", "Leaper" } },
            { "z_burner", new[] { "Yanıq", "Burner" } },
            { "m_character", new[] { "Personaj", "Character" } },
            { "m_crew", new[] { "Heyət", "Crew" } },
            { "m_record", new[] { "Rekord", "Best" } },
            { "m_record_none", new[] { "hələ yoxdur", "none yet" } },
            { "m_record_fmt", new[] { "Raund {0} · {1} xal", "Round {0} · {1} pts" } },
            { "m_start", new[] { "OYUNA BAŞLA", "START GAME" } },
            { "m_create_sub", new[] { "Kodu dostlarına göndər, onlar qoşulsun", "Send the code to your friends" } },
            { "m_join_btn", new[] { "QOŞUL", "JOIN" } },
            { "m_room", new[] { "Onlayn otaq", "Online room" } },
            { "m_room_code", new[] { "Otaq kodu", "Room code" } },
            { "m_copy", new[] { "KOPYALA", "COPY" } },
            { "m_copied", new[] { "Kod kopyalandı", "Code copied" } },
            { "m_slot_empty", new[] { "Boş yer — dəvət gözlənilir", "Empty — waiting for a friend" } },
            { "m_host", new[] { "HOST", "HOST" } },
            { "m_you", new[] { "sən", "you" } },
            { "m_waiting", new[] { "GÖZLƏYİR", "WAITING" } },
            { "m_is_ready", new[] { "HAZIR", "READY" } },
            { "m_host_starts", new[] { "Oyunu host başladır", "The host starts the game" } },
            { "m_tab_graphics", new[] { "Qrafika", "Graphics" } },
            { "m_tab_controls", new[] { "Nəzarət", "Controls" } },
            { "m_tab_audio", new[] { "Səs", "Audio" } },
            { "m_tab_game", new[] { "Oyun", "Game" } },
            { "m_gyro_sens", new[] { "Giroskop həssaslığı", "Gyro sensitivity" } },
            { "m_invert_y", new[] { "Y oxunu çevir", "Invert Y" } },
            { "m_ads_mode", new[] { "Nişan almaq", "Aim" } },
            { "m_crouch_mode", new[] { "Çömbəlmək", "Crouch" } },
            { "m_tap", new[] { "Toxun", "Tap" } },
            { "m_hold", new[] { "Saxla", "Hold" } },
            { "m_music", new[] { "Musiqi", "Music" } },
            { "m_sfx", new[] { "Effektlər", "Effects" } },
            { "m_voice", new[] { "Danışıq", "Voice" } },
            { "m_language", new[] { "Dil", "Language" } },
            { "m_quality_note", new[] { "Avto: səviyyə telefonuna görə seçilir, oyunda donma olarsa özü endirilir.", "Auto: picked for your phone and lowered automatically if the game stutters." } },
            { "m_controls_title", new[] { "Sağ qalmağın əlifbası", "Survival basics" } },
            { "m_controls_touch", new[] {
                "<b>Joystik (sol)</b> — hərəkət. Sona qədər itələ — qaç. Yuxarı itələyib kilidin üstündə burax — avtomatik qaçış.\n" +
                "<b>Ekranın sağı</b> — sürüşdür, ətrafa bax. Giroskop ayarlardadır.\n" +
                "<b>ATƏŞ</b> — böyük düymə sağda, ikincisi solda. Basıb saxla; avtomatik atəş ayarlardadır.\n" +
                "<b>NİŞAN</b> — toxun: nişangaha keç, yenə toxun: çıx.\n" +
                "<b>TULLAN · ÇÖMƏL · UZAN</b> — sağ aşağıda. Alçaq maneənin qarşısında TULLAN — üstündən aş. Qaçarkən UZAN — irəli atılıb yerə yat.\n" +
                "<b>DOLDUR</b> — və ya aşağıdakı seçili silah yuvasına yenə toxun.\n" +
                "<b>Silah yuvaları</b> — aşağıda ortada; toxun, silahı dəyiş.\n" +
                "<b>QUMBARA</b> — basıb saxla: fitil yanır, burax: at.\n" +
                "<b>TAKTİKİ</b> — sirena (zombiləri çəkir), EMP və ya Zaman Bombası: hansı səndədirsə.\n" +
                "<b>MİNA</b> — qarşına qoyulur, zombi yaxınlaşanda partlayır.\n" +
                "<b>AVADANLIQ</b> — turbin, turel, platforma: qoy və geri götür. Qalxan: toxun — qaldır, saxla — yerə sanc.\n" +
                "<b>TƏBƏRZİN</b> — saxla: doldur, burax: at; özü geri qayıdır.\n" +
                "<b>BIÇAQ</b> — yaxın zərbə, ən çox xal verir.\n" +
                "<b>İSTİFADƏ</b> — silah, içki, Sirli Qutu, keçid. Barrikada, generator və yoldaşı diriltmək üçün basıb saxla.\n" +
                "<b>Birlikdə oyunda (sol yuxarı)</b> — işarə: baxdığın yeri yoldaşlara göstər; danışıq: hazır ifadələr.\n" +
                "<b>Düymələrin yeri və ölçüsü</b> — Fasilə → Nəzarət → Düymələri düzəlt.",
                "<b>Joystick (left)</b> — move. Push to the edge — sprint. Push up and release on the lock — auto-run.\n" +
                "<b>Right side of the screen</b> — swipe to look around. Gyro is in settings.\n" +
                "<b>FIRE</b> — big button on the right, a second one on the left. Hold it; auto-fire is in settings.\n" +
                "<b>AIM</b> — tap to aim down sights, tap again to leave.\n" +
                "<b>JUMP · CROUCH · PRONE</b> — bottom right. JUMP at a low obstacle — climb over it. PRONE while sprinting — dive.\n" +
                "<b>RELOAD</b> — or tap the selected weapon slot again.\n" +
                "<b>Weapon slots</b> — bottom centre; tap to switch.\n" +
                "<b>GRENADE</b> — hold to cook, release to throw.\n" +
                "<b>TACTICAL</b> — siren (draws zombies), EMP or Time Bomb: whichever you carry.\n" +
                "<b>MINE</b> — placed in front of you, blows up when a zombie comes close.\n" +
                "<b>EQUIPMENT</b> — turbine, turret, launch pad: place and pick up. Shield: tap to raise, hold to plant.\n" +
                "<b>TABARZIN</b> — hold to charge, release to throw; it flies back.\n" +
                "<b>KNIFE</b> — melee, worth the most points.\n" +
                "<b>USE</b> — weapons, perks, Mystery Box, passages. Hold it for barriers, generators and reviving.\n" +
                "<b>Playing together (top left)</b> — ping: show the team where you look; talk: ready-made phrases.\n" +
                "<b>Button layout and size</b> — Pause → Controls → Edit buttons." } },
            { "m_controls_pc", new[] {
                "<b>W A S D</b> — hərəkət · <b>Siçan</b> — bax\n<b>Sol düymə</b> — atəş · <b>Sağ düymə</b> — nişan\n<b>Shift</b> — qaç · <b>Space</b> — tullan\n" +
                "<b>C / Ctrl</b> — çömbəl · <b>Z</b> — uzan (qaçarkən — irəli atıl)\n<b>R</b> — doldur · <b>Q / təkər</b> — silahı dəyiş\n" +
                "<b>G</b> (saxla) — qumbara · <b>F</b> — sirena / EMP / Zaman Bombası · <b>4</b> — mina · <b>V</b> — bıçaq\n<b>B</b> (saxla) — Təbərzin · <b>X</b> — avadanlıq; qalxan: bas — qaldır, saxla — yerə sanc\n<b>E</b> (saxla) — istifadə: al, aç, bərpa et, dirilt · <b>T</b> — yoldaşlara işarə\n<b>Esc</b> — fasilə",
                "<b>W A S D</b> — move · <b>Mouse</b> — look\n<b>Left button</b> — fire · <b>Right button</b> — aim\n<b>Shift</b> — sprint · <b>Space</b> — jump\n" +
                "<b>C / Ctrl</b> — crouch · <b>Z</b> — prone (while sprinting — dive)\n<b>R</b> — reload · <b>Q / wheel</b> — switch weapon\n" +
                "<b>G</b> (hold) — grenade · <b>F</b> — siren / EMP / Time Bomb · <b>4</b> — mine · <b>V</b> — knife\n<b>B</b> (hold) — Tabarzin · <b>X</b> — equipment; shield: press to raise, hold to plant\n<b>E</b> (hold) — use: buy, open, rebuild, revive · <b>T</b> — ping for the team\n<b>Esc</b> — pause" } },
            // ---- məxfilik ekranı (Services.PrivacyText yığır: yalnız build-də olan xidmətlər)
            { "pv_head", new[] { "<b>Karantin Azərbaycan</b> adını, e-poçtunu, telefon nömrəni, kontaktlarını və dəqiq yerini soruşmur; kamera və mikrofondan istifadə etmir.",
                "<b>Karantin Azerbaijan</b> does not ask for your name, e-mail, phone number, contacts or exact location, and does not use the camera or microphone." } },
            { "pv_local", new[] { "• Ayarlar, ləqəb, düymə düzülüşü, rekordlar, saxlanmış oyun və oyundaxili inkişaf (bank, rütbə, daimi üstünlüklər) telefonun özündə saxlanır; oyunu silsən, onlar da silinir.",
                "• Settings, nickname, button layout, best results, the saved game and in-game progress (bank, rank, permanent upgrades) are stored on your phone; uninstalling the game removes them." } },
            { "pv_wifi", new[] { "• Eyni Wi-Fi otağında telefonlar birbaşa bir-biri ilə əlaqə qurur, serverə heç nə getmir. Ləqəbini yalnız otaqdakı yoldaşların görür.",
                "• In a same Wi-Fi room the phones talk directly to each other and nothing goes to a server. Only your teammates in the room see your nickname." } },
            { "pv_online", new[] { "• İnternet otağı oyunçuları birləşdirmək üçün Unity Gaming Services-dən istifadə edir: anonim identifikator, IP ünvanı və ləqəb bu xidmətdən keçir.",
                "• Internet rooms use Unity Gaming Services to connect players: an anonymous identifier, the IP address and the nickname pass through that service." } },
            { "pv_boards", new[] { "• Liderlər cədvəli Google Play Games hesabınla işləyir: orada Play Games adın və ən yaxşı raundun görünür.",
                "• The leaderboard works through your Google Play Games account: it shows your Play Games name and your best round." } },
            { "pv_stats", new[] { "• Anonim statistika və səhv hesabatı (Google Firebase): oynanan xəritə, raund, kadr sürəti, telefonun modeli, ölkə və baş verən səhvlər. Ayarlar > Oyun bölməsindən söndürmək olar.",
                "• Anonymous statistics and crash reports (Google Firebase): the map played, round, frame rate, phone model, country and errors. You can turn this off in Settings > Game." } },
            { "pv_ads", new[] { "• Reklam yalnız sən video düyməsini basanda açılır (Google AdMob). Bunun üçün Google reklam identifikatorundan, IP ünvanından, təxmini yerdən və cihaz məlumatından istifadə edir.",
                "• An ad opens only when you press a video button (Google AdMob). For this Google uses the advertising ID, IP address, approximate location and device information." } },
            { "pv_none", new[] { "• Oyunda reklam, analitika və alış yoxdur.", "• The game has no ads, no analytics and no purchases." } },
            { "pv_none_ads", new[] { "• Oyunda reklam və alış yoxdur.", "• The game has no ads and no purchases." } },
            { "pv_none_stats", new[] { "• Oyunda analitika və alış yoxdur.", "• The game has no analytics and no purchases." } },
            { "pv_buy", new[] { "• Oyunda alış yoxdur.", "• The game has no purchases." } },
            { "pv_foot", new[] { "Tam məxfilik siyasəti: faiqresulzade.github.io/karantin-azerbaycan-privacy\nSuallar: faigrasulzada@gmail.com",
                "Full privacy policy: faiqresulzade.github.io/karantin-azerbaycan-privacy\nQuestions: faigrasulzada@gmail.com" } },
            // ---- könüllü video, liderlər cədvəli, anonim statistika
            { "ad_continue", new[] { "VİDEOYA BAX, DAVAM ET · RAUND {0}", "WATCH A VIDEO, CONTINUE · ROUND {0}" } },
            { "ad_continue_note", new[] { "Qalan davam: {0}/{1} · raundun əvvəlindən, həmin silahlarla", "Continues left: {0}/{1} · from the start of the round with the same weapons" } },
            { "ad_continue_board", new[] { "liderlər cədvəlinə düşmür", "not counted on the leaderboard" } },
            { "ad_failed", new[] { "Video açılmadı və ya sona qədər baxılmadı", "The video did not open or was not watched to the end" } },
            { "ad_bank", new[] { "VİDEOYA BAX: BANKA +{0}  ({1}/{2})", "WATCH A VIDEO: +{0} TO THE BANK  ({1}/{2})" } },
            { "ad_double", new[] { "VİDEOYA BAX: ÖLDÜRMƏLƏR RÜTBƏYƏ 2 QAT  (+{0})", "WATCH A VIDEO: DOUBLE KILLS FOR YOUR RANK  (+{0})" } },
            { "ad_double_ok", new[] { "Rütbəyə +{0} öldürmə yazıldı", "+{0} kills added to your rank" } },
            { "ad_start", new[] { "VİDEOYA BAX: +{0} XALLA BAŞLA", "WATCH A VIDEO: START WITH +{0} POINTS" } },
            { "ad_start_on", new[] { "BONUS HAZIRDIR: NÖVBƏTİ OYUNDA +{0} XAL", "BONUS READY: +{0} POINTS IN YOUR NEXT GAME" } },
            { "ad_start_ok", new[] { "Başlanğıc bonusu: +{0} xal", "Start bonus: +{0} points" } },
            { "m_rank_bonus", new[] { "Rütbə bonusu (öldürmə)", "Rank bonus (kills)" } },
            { "ad_bank_wait", new[] { "VİDEO YÜKLƏNİR...", "LOADING THE VIDEO..." } },
            { "ad_bank_done", new[] { "BANK BONUSU: SABAH YENİDƏN", "BANK BONUS: AGAIN TOMORROW" } },
            { "ad_bank_ok", new[] { "Banka +{0} xal əlavə olundu", "+{0} points added to the bank" } },
            { "m_boards", new[] { "LİDERLƏR CƏDVƏLİ", "LEADERBOARD" } },
            { "m_stats", new[] { "Anonim statistika və səhv hesabatı", "Anonymous statistics and crash reports" } },
            { "m_ad_consent", new[] { "Reklam razılığı", "Ad consent" } },
            { "stats_q", new[] { "Oyunu yaxşılaşdırmaq üçün anonim statistika və səhv hesabatı göndərilsin? Ad və dəqiq yer göndərilmir, sonra ayarlardan söndürmək olar.",
                "Send anonymous statistics and crash reports to help improve the game? No name or exact location is sent, and you can turn it off in the settings." } },
            { "stats_yes", new[] { "GÖNDƏRİLSİN", "ALLOW" } },
            { "stats_no", new[] { "YOX", "NO" } },
            // ---- saxlanmış oyun, məsləhətlər, titrəmə
            { "m_continue", new[] { "DAVAM ET · RAUND {0}", "CONTINUE · ROUND {0}" } },
            { "m_saved_sub", new[] { "Saxlanmış oyun var: {0}, raund {1}", "Saved game: {0}, round {1}" } },
            { "m_new_game", new[] { "YENİ OYUN", "NEW GAME" } },
            { "m_new_game_q", new[] { "Saxlanmış oyun (raund {0}) silinəcək. Yeni oyun başlasın?", "The saved game (round {0}) will be deleted. Start a new one?" } },
            { "m_vibration", new[] { "Titrəmə", "Vibration" } },
            { "m_fov", new[] { "Baxış bucağı", "Field of view" } },
            { "m_bright", new[] { "Parlaqlıq", "Brightness" } },
            { "m_hints", new[] { "Oyun içi məsləhətlər", "In-game hints" } },
            { "coach_move", new[] { "Soldakı çubuqla hərəkət et; sona qədər itələsən, qaçırsan", "Move with the left stick; push it all the way to sprint" } },
            { "coach_move_pc", new[] { "<b>W A S D</b> — hərəkət, <b>Shift</b> — qaç", "<b>W A S D</b> to move, <b>Shift</b> to sprint" } },
            { "coach_look", new[] { "Ekranın sağ tərəfində barmağını sürüşdür: ətrafa bax", "Swipe on the right side of the screen to look around" } },
            { "coach_look_pc", new[] { "Siçanla ətrafa bax", "Look around with the mouse" } },
            { "coach_fire", new[] { "Nişanı zombinin başına tut və ATƏŞ: başdan vuruş 100 xal", "Aim for the head and FIRE: a headshot kill pays 100" } },
            { "coach_reload", new[] { "Patron azalır: DOLDUR", "Low on ammo: RELOAD" } },
            { "coach_knife", new[] { "Zombi yaxındadır: BIÇAQ — 130 xal, patron xərcləmir", "Zombie up close: KNIFE it for 130 points and no ammo" } },
            { "coach_powerup", new[] { "Yaşıl parıltı bonusdur: üstündən keç, tez götür", "That green glow is a power-up: walk over it before it fades" } },
            { "coach_board", new[] { "Taxtaları bərpa et: İSTİFADƏ-ni saxla, hər taxta 10 xal", "Rebuild the boards: hold USE, 10 points each" } },
            { "coach_wall", new[] { "Divardakı təbaşir şəkil silahdır: yaxınlaş və al", "The chalk drawing on the wall is a weapon: walk up and buy it" } },
            { "coach_door", new[] { "1000 xalın var: dağıntını aç, arxasında yeni yerlər var", "You have 1000 points: clear the debris, there is more behind it" } },
            { "coach_gen", new[] { "Generatoru tap, işə sal və yanında qal: içki maşınları cərəyanla işləyir", "Find a generator, start it and stay close: perk machines need power" } },
            { "coach_perk", new[] { "2400 xalın var: Zireh İçkisi al — 5 zərbəyə dözərsən", "You have 2400 points: buy Armor Brew and survive 5 hits" } },
            { "coach_box", new[] { "Sirli Qutu: 1000 xala təsadüfi silah", "Mystery Box: a random weapon for 1000" } },
            { "coach_grenade", new[] { "Çox yığışdılar: QUMBARA-nı bir az saxla, sonra burax", "They are bunched up: hold GRENADE for a moment, then let go" } },
            { "coach_pap", new[] { "Bütün generatorlar işləyir: silahını Gücləndiricidə 5500 xala gücləndir", "All generators are on: upgrade your weapon for 5500" } },
            { "coach_revive", new[] { "Yoldaşın yıxılıb: yanına çat və İSTİFADƏ-ni saxla", "A teammate is down: get there and hold USE" } },
            { "coach_axe", new[] { "TƏBƏRZİN: saxla — doldur, burax — at; özü qayıdır", "TABARZIN: hold to charge, release to throw; it comes back" } },
            { "coach_lion", new[] { "Divardakı daş şir acdır: zombiləri onun yanında öldür", "The stone lion on the wall is hungry: kill zombies next to it" } },
            // ---- fasilə, yükləmə, oyun sonu
            { "m_paused", new[] { "FASİLƏ", "PAUSED" } },
            { "m_resume", new[] { "DAVAM ET", "RESUME" } },
            { "m_to_menu", new[] { "MENYUYA QAYIT", "QUIT TO MENU" } },
            { "m_leave_q", new[] { "Oyundan çıxılsın? Nəticən yazılacaq.", "Leave the game? Your result will be saved." } },
            { "m_tip", new[] { "Məsləhət", "Tip" } },
            { "m_new_record", new[] { "YENİ REKORD!", "NEW BEST!" } },
            { "m_best_fmt", new[] { "Rekord: raund {0} · {1} xal", "Best: round {0} · {1} pts" } },
            { "m_player", new[] { "Oyunçu", "Player" } },
            { "tip_0", new[] { "Barrikadanın hər taxtası xal verir, amma bir raundda qazanılan xalın həddi var.", "Every board you rebuild pays points, up to a limit per round." } },
            { "tip_1", new[] { "Bıçaqla öldürmək 130, başdan vurmaq 100 xal verir — ilk raundlarda bıçaq qızıldır.", "A knife kill pays 130 points, a headshot 100 — the knife is gold in the early rounds." } },
            { "tip_2", new[] { "Tək oyunda Dirilmə İçkisi 500 xaldır və səni 3 dəfə ayağa qaldırır.", "In solo, Revive Brew costs 500 and gets you back up 3 times." } },
            { "tip_3", new[] { "Güc yoxdursa içki maşınları və Gücləndirici işləmir — generatorları işə sal və zombilərdən qoru.", "Without power, perks and the upgrader stay dead — start the generators and defend them." } },
            { "tip_4", new[] { "Sirli Qutu 1000 xala təsadüfi silah verir; bəzən qutu başqa yerə köçür.", "The Mystery Box gives a random weapon for 1000; sometimes it moves away." } },
            { "tip_5", new[] { "Gücləndirici 5500 xala silahını daha güclü versiyaya çevirir, sonra 2200 xala ona əlavə taxır.", "The upgrader makes your weapon stronger for 5500, then fits an attachment for 2200." } },
            { "tip_6", new[] { "Eyni anda 4 içki olar; bütün ruh sandıqlarını doldursan, bir yer də açılır.", "You can hold 4 perks; fill every soul chest to unlock one more slot." } },
            { "tip_7", new[] { "Tam Patron bütün silahları doldurur, Ani Ölüm hər zombini bir zərbəyə yıxır.", "Full Ammo refills every weapon, One Shot drops any zombie in one hit." } },
            { "tip_8", new[] { "Dülgər bütün barrikadaları bərpa edir və 200 xal verir, Bomba isə 400.", "Carpenter rebuilds every barrier and pays 200, the Blast pays 400." } },
            { "tip_9", new[] { "Yıxılan yoldaşı 45 saniyə içində dirilt, yoxsa oyundan çıxır.", "Revive a downed teammate within 45 seconds or they're out." } },
            { "tip_10", new[] { "Qumbaranı bir az saxla — havada partlayanda zombilər qaça bilmir.", "Cook the grenade for a moment — an air burst leaves zombies no time to run." } },
            { "tip_11", new[] { "Sirena zombiləri özünə çəkir: dar küçədə nəfəs almaq üçün at.", "The siren pulls zombies to it: throw one to breathe in a tight street." } },
            { "tip_12", new[] { "Kölgə Əkizi: yıxılanda ikinci bədəndə oyuna davam edirsən.", "Shadow Twin: when you go down, you keep playing in a second body." } },
            { "tip_14", new[] { "Üç daş şirin hər birinin yanında 6 zombi öldür: Təbərzin açılır.", "Kill 6 zombies next to each of the three stone lions to unlock the Tabarzin." } },
            { "tip_15", new[] { "Yanğın tələsi cərəyan istəmir: ilk raundlarda da işləyir.", "The fire trap needs no power: it works from the first rounds." } },
            { "tip_16", new[] { "Zaman Bombası: qoy, sonra yenə bas — hamı həmin raunda qayıdır.", "Time Bomb: place it, press again later — everyone goes back to that round." } },
            { "tip_17", new[] { "Qalxan arxanda olanda arxadan gələn zərbəni tutur. Düyməni saxla — yerə sancılır.", "The shield on your back blocks hits from behind. Hold the button to plant it." } },
            { "tip_18", new[] { "Üç möhürdən sonra iki yol var: evakuasiya, ya da şəhəri qorumaq. İkincidə oyun davam edir.", "After three seals there are two paths: evacuate, or defend the city and keep playing." } },
            { "tip_19", new[] { "Tək oyunu yarımçıq qoya bilərsən: növbəti dəfə həmin raundun əvvəlindən davam et.", "You can leave a solo game and continue from the start of that round later." } },
            { "tip_20", new[] { "Məşəllərin lövhəsindəki nöqtələri say: düzgün ardıcıllıqla yandır, möcüzə silahın pulsuz güclənsin.", "Count the dots under the torches: light them in order and your wonder weapon is upgraded for free." } },
            { "tip_21", new[] { "Snayperlə nişan alanda ilk 4 saniyə nəfəsini saxlayırsan, sonra əlin titrəyir.", "With a sniper you hold your breath for the first 4 seconds, then your aim starts to sway." } },
            { "tip_13", new[] { "Oyun donursa: Ayarlar → Qrafika → Avto. Səviyyə telefonuna uyğun seçilir.", "If the game stutters: Settings → Graphics → Auto picks the right level for your phone." } },
            { "map", new[] { "Xəritə", "Map" } },
            { "coming_soon", new[] { "TEZLİKLƏ", "COMING SOON" } },
            { "players", new[] { "1–4 OYUNÇU · CO-OP", "1–4 PLAYERS · CO-OP" } },
            // ---- raund və bildirişlər
            { "round", new[] { "RAUND", "ROUND" } },
            { "wave", new[] { "RAUND", "ROUND" } },
            { "prep", new[] { "Hazırlaşın...", "Get ready..." } },
            { "intermission", new[] { "Növbəti raund", "Next round" } },
            { "boss", new[] { "QALA KEŞİKÇİSİ GƏLİR!", "THE FORTRESS GUARD IS COMING!" } },
            { "mood_dark", new[] { "İŞIQLAR SÖNDÜ!", "THE LIGHTS ARE OUT!" } },
            { "mood_fog", new[] { "KÜÇƏNİ DUMAN BASDI!", "FOG FILLS THE STREETS!" } },
            { "radio", new[] { "Radio", "Radio" } },
            { "radio_news0", new[] { "Diqqət, danışır Bakı. Şəhərdə karantin davam edir. Evdən çıxmayın.", "Attention, this is Baku. The quarantine continues. Do not leave your homes." } },
            { "radio_news1", new[] { "Metro fəaliyyətini dayandırıb. Stansiyalara yaxınlaşmayın.", "The metro is closed. Stay away from the stations." } },
            { "radio_news2", new[] { "Hərbi helikopterlər gecə boyu şəhərin üzərində uçacaq. İşıq siqnalı verməyin.", "Military helicopters will fly over the city all night. Do not signal them with lights." } },
            { "radio_news3", new[] { "Dişlənən adamı otaqda tək qoyun və qapını bağlayın. Ona yaxınlaşmayın.", "Leave anyone who was bitten alone in a room and lock the door. Do not go near them." } },
            { "radio_news4", new[] { "Sahil yolu bağlıdır. Dənizdən kömək gözləməyin.", "The coast road is closed. Do not expect help from the sea." } },
            { "radio_news5", new[] { "Bu yazı təkrar olunur... studiyada heç kim qalmayıb... bu yazı təkrar olunur...", "This is a recording... no one is left in the studio... this is a recording..." } },
            { "radio_news6", new[] { "İçərişəhərdə atəş səsləri eşidilir. Orada hələ sağ qalanlar var.", "Gunfire can be heard in the Old City. Someone in there is still alive." } },
            { "radio_news7", new[] { "Bu gecə küləyin sürəti artacaq, şimşək çaxacaq. Pəncərələri taxtalayın.", "Strong wind and lightning tonight. Board up your windows." } },
            { "radio_news8", new[] { "Onlar səsə gəlir. Maşın siqnalı işə düşsə, o küçədən uzaqlaşın.", "They come to noise. If a car alarm goes off, leave that street." } },
            { "radio_news9", new[] { "Bizi eşidirsinizsə, tək deyilsiniz. Səhərə qədər dözün.", "If you can hear us, you are not alone. Hold on until morning." } },
            { "special", new[] { "SÜRÜ GƏLİR! HAMISI QAÇIR!", "THE HORDE IS COMING! THEY ALL RUN!" } },
            { "boss_dead", new[] { "Keşikçi məhv edildi", "Guard destroyed" } },
            { "boss_lock", new[] { "Keşikçi bir obyekti kilidlədi!", "The Guard locked something down!" } },
            { "unlock", new[] { "Kilidi aç", "Unlock" } },
            { "seal_awaken", new[] { "Möhürü oyandır (saxla)", "Awaken the seal (hold)" } },
            { "seal_take", new[] { "Möhürü götür (saxla)", "Take the seal (hold)" } },
            { "seal_awake", new[] { "Möhür {0} oyandı - yanında zombi öldürün", "Seal {0} awakened - kill zombies near it" } },
            { "seal_full", new[] { "Möhür {0} ruhla doldu!", "Seal {0} is full of souls!" } },
            { "seal_taken", new[] { "Möhür götürüldü ({0}/3)", "Seal taken ({0}/3)" } },
            { "ritual_start", new[] { "Qız Qalasında ritualı başlat (saxla)", "Begin the ritual at the Maiden Tower (hold)" } },
            { "ritual_need", new[] { "Möhürlər: {0}/{1}", "Seals: {0}/{1}" } },
            { "ritual", new[] { "RİTUAL BAŞLADI - {0} SANİYƏ SAĞ QALIN!", "THE RITUAL HAS BEGUN - SURVIVE {0} SECONDS!" } },
            { "defend_start", new[] { "Şəhər ocağını yandır: qal və qoru (saxla)", "Light the city hearth: stay and defend (hold)" } },
            { "defend", new[] { "OCAĞI QORUYUN! {0} SANİYƏ YANINDAN GETMƏYİN", "DEFEND THE HEARTH! STAY CLOSE FOR {0} SECONDS" } },
            { "defend_done", new[] { "ŞƏHƏR QORUNDU! BÜTÜN İÇKİLƏR SƏNDƏDİR", "THE CITY HOLDS! EVERY PERK IS YOURS" } },
            // ---- tapşırıqlar: daş şirlər, məşəllər, Zaman Bombası, narlar
            { "head_full", new[] { "Daş şir doydu ({0}/3)", "The stone lion is fed ({0}/3)" } },
            { "heads_done", new[] { "ŞİRLƏR DOYDU - TƏBƏRZİN SƏNİ GÖZLƏYİR!", "THE LIONS ARE FED - THE TABARZIN AWAITS!" } },
            { "axe_hungry", new[] { "Şirlər acdır: yanlarında zombi öldür ({0}/{1})", "The lions are hungry: kill zombies near them ({0}/{1})" } },
            { "axe_take", new[] { "Təbərzini götür (saxla)", "Take the Tabarzin (hold)" } },
            { "axe_got", new[] { "TƏBƏRZİN: SAXLA - DOLDUR, BURAX - AT", "TABARZIN: HOLD TO CHARGE, RELEASE TO THROW" } },
            { "torch_lit", new[] { "Məşəl yandı ({0}/4)", "Torch lit ({0}/4)" } },
            { "torch_reset", new[] { "Ardıcıllıq səhvdir - məşəllər söndü", "Wrong order - the torches went out" } },
            { "torch_done", new[] { "DÖRD MƏŞƏL YANIR! ATƏŞGAH GÜCLƏNDİ", "ALL FOUR TORCHES BURN! THE ATESHGAH IS UPGRADED" } },
            { "bomb_set", new[] { "Zaman yadda saxlandı: raund {0}", "Moment stored: round {0}" } },
            { "bomb_back", new[] { "ZAMAN GERİ QAYITDI: RAUND {0}", "TIME TURNED BACK: ROUND {0}" } },
            { "nar", new[] { "Qəribə nar...", "A strange pomegranate..." } },
            { "extraction", new[] { "EVAKUASİYA! Qız Qalası meydanında dayanın", "EXTRACTION! Hold the Maiden Tower square" } },
            { "gen_on", new[] { "Generator işə düşdü - yanında qalıb qoru!", "Generator started - stay and defend it!" } },
            { "gen_done", new[] { "Generator hazırdır", "Generator online" } },
            { "gen_lost", new[] { "Generator söndü!", "Generator lost!" } },
            { "gen_attack", new[] { "Zombilər generatora hücum edir!", "Zombies are attacking a generator!" } },
            { "gen_defended", new[] { "Generator qorundu", "Generator defended" } },
            { "power_on", new[] { "Bütün generatorlar işləyir - güc bərpa olundu!", "All generators running - power restored!" } },
            { "victory", new[] { "QƏLƏBƏ", "VICTORY" } },
            { "defeat", new[] { "OYUN BİTDİ", "GAME OVER" } },
            { "survived", new[] { "{0} raund sağ qaldınız", "You survived {0} rounds" } },
            { "restart", new[] { "YENİDƏN", "RESTART" } },
            { "to_lobby", new[] { "MENYU", "MENU" } },
            { "kills", new[] { "Öldürmə", "Kills" } },
            { "headshots", new[] { "Baş", "Headshots" } },
            { "revives", new[] { "Dirilmə", "Revives" } },
            { "downs", new[] { "Yıxılma", "Downs" } },
            { "points", new[] { "Xal", "Points" } },
            // ---- power-up-lar
            { "powerup_maxammo", new[] { "TAM PATRON!", "FULL AMMO!" } },
            { "powerup_instakill", new[] { "ANİ ÖLÜM!", "ONE SHOT!" } },
            { "powerup_doublepoints", new[] { "QOŞA XAL!", "DOUBLE SCORE!" } },
            { "powerup_nuke", new[] { "BOMBA!", "BLAST!" } },
            { "powerup_carpenter", new[] { "DÜLGƏR!", "CARPENTER!" } },
            { "powerup_firesale", new[] { "UCUZ BAZAR!", "CLEARANCE SALE!" } },
            { "powerup_zombieblood", new[] { "ZOMBİ QANI!", "ZOMBIE BLOOD!" } },
            { "powerup_bonuspoints", new[] { "XAL KİSƏSİ!", "POINT STASH!" } },
            // ---- tapşırıqlar, ruh sandıqları, Bəxt Maşını
            { "ch_progress", new[] { "Baş {0}/{1} · Xərc {2}/{3} · Generator {4}/{5} · Ruh {6}/{7}", "Heads {0}/{1} · Spent {2}/{3} · Generators {4}/{5} · Souls {6}/{7}" } },
            { "ch_claim", new[] { "Mükafatı götür", "Claim reward" } },
            { "ch_all", new[] { "Bütün mükafatlar götürülüb", "All rewards claimed" } },
            { "ch_r0", new[] { "pulsuz gücləndirmə", "free weapon upgrade" } },
            { "ch_r1", new[] { "limitdən artıq təsadüfi içki", "random perk above the limit" } },
            { "ch_r2", new[] { "Zombi Qanı və Tam Patron", "Zombie Blood and Full Ammo" } },
            { "ch_r3", new[] { "əlavə içki yeri", "extra perk slot" } },
            { "ch_done", new[] { "TAPŞIRIQ TAMAM! MÜKAFAT SANDIĞI", "CHALLENGE DONE! REWARD BOX" } },
            { "chest_full", new[] { "Ruh sandığı {0} doldu", "Soul chest {0} is full" } },
            { "chests_done", new[] { "BÜTÜN RUH SANDIQLARI DOLDU!", "ALL SOUL CHESTS ARE FULL!" } },
            { "fizz", new[] { "Bəxt Maşını", "Fortune Fizz" } },
            { "fizz_moved", new[] { "Bəxt Maşını yerini dəyişdi", "The Fortune Fizz has moved" } },
            // ---- oyunçu vəziyyəti
            { "downed", new[] { "YIXILDIN", "YOU ARE DOWN" } },
            { "self_reviving", new[] { "Özünü diriltmə...", "Self-reviving..." } },
            { "dead", new[] { "Öldün - növbəti raundda qayıdacaqsan", "You died - back next round" } },
            { "whoswho", new[] { "KÖLGƏ ƏKİZİ: bədənini dirilt", "SHADOW TWIN: revive your body" } },
            { "revive_hold", new[] { "Dirilt (saxla)", "Revive (hold)" } },
            { "revive_self", new[] { "Bədənini dirilt (saxla)", "Revive your body (hold)" } },
            { "reviving", new[] { "Diriltmə...", "Reviving..." } },
            { "no_ammo", new[] { "PATRON YOXDUR", "NO AMMO" } },
            { "reload_hint", new[] { "DOLDUR", "RELOAD" } },
            // ---- interaktivlər
            { "buy", new[] { "Al", "Buy" } },
            { "ammo", new[] { "Patron", "Ammo" } },
            { "bowie", new[] { "Xəncər", "Dagger" } },
            { "galva", new[] { "Elektrik Kastet", "Shock Knuckles" } },
            { "aim_assist", new[] { "Nişan yardımı", "Aim assist" } },
            { "look_accel", new[] { "Baxış sürətlənməsi", "Look acceleration" } },
            { "box", new[] { "Sirli Qutu", "Mystery Box" } },
            { "take", new[] { "Götür", "Take" } },
            { "upgrade", new[] { "Gücləndir", "Upgrade" } },
            { "upgrade_free", new[] { "Gücləndir: {0} [PULSUZ]", "Upgrade: {0} [FREE]" } },
            { "repack", new[] { "Əlavə tax", "Fit an attachment" } },
            { "perk_emp", new[] { "Maşın EMP-dən söndü", "Machine knocked out by EMP" } },
            { "stealth", new[] { "ZOMBİLƏR SƏNİ GÖRMÜR", "ZOMBIES CAN'T SEE YOU" } },
            { "need_power", new[] { "Güc yoxdur (generatorlar)", "No power (generators)" } },
            { "perk_limit", new[] { "İçki limiti: {0}", "Perk limit: {0}" } },
            { "open_door", new[] { "Keçidi aç", "Clear the way" } },
            { "rebuild", new[] { "Barrikadanı bərpa et (saxla)", "Rebuild barrier (hold)" } },
            { "generator", new[] { "Generatoru işə sal (saxla)", "Start generator (hold)" } },
            { "frag", new[] { "Qumbara", "Grenade" } },
            { "decoy", new[] { "Sirena", "Siren" } },
            { "semtex", new[] { "Yapışan qumbara", "Sticky grenade" } },
            { "emp", new[] { "EMP qumbarası", "EMP grenade" } },
            { "axe", new[] { "Təbərzin", "Tabarzin" } },
            { "timebomb", new[] { "Zaman Bombası", "Time Bomb" } },
            { "claymore", new[] { "Mina", "Claymore" } },
            { "btn_mine", new[] { "MİNA", "MINE" } },
            { "no_points", new[] { "Xal çatmır", "Not enough points" } },
            // ---- toxunma düymələri
            { "btn_fire", new[] { "ATƏŞ", "FIRE" } },
            { "btn_ads", new[] { "NİŞAN", "AIM" } },
            { "btn_reload", new[] { "DOLDUR", "RELOAD" } },
            { "btn_swap", new[] { "DƏYİŞ", "SWAP" } },
            { "btn_jump", new[] { "TULLAN", "JUMP" } },
            { "btn_crouch", new[] { "ÇÖMƏL", "CROUCH" } },
            { "btn_knife", new[] { "BIÇAQ", "KNIFE" } },
            { "btn_grenade", new[] { "QUMBARA", "GRENADE" } },
            { "btn_tactical", new[] { "TAKTİKİ", "TACTICAL" } },
            { "btn_axe", new[] { "TƏBƏRZİN", "TABARZIN" } },
            { "btn_use", new[] { "İSTİFADƏ", "USE" } },
            { "btn_sprint", new[] { "QAÇ", "SPRINT" } },
            { "btn_prone", new[] { "UZAN", "PRONE" } },
            { "btn_interact", new[] { "İSTİFADƏ", "USE" } },
            { "btn_fire2", new[] { "ATƏŞ (SOL)", "FIRE (LEFT)" } },
            { "btn_stick", new[] { "JOYSTİK", "JOYSTICK" } },
            { "autorun", new[] { "Avtomatik qaçış", "Auto-run" } },
            { "layout_pick", new[] { "Düyməni seç və sürüklə", "Select a button and drag it" } },
            { "layout_size", new[] { "Ölçü", "Size" } },
            { "layout_opacity", new[] { "Görünmə", "Opacity" } },
            { "cancel", new[] { "Ləğv et", "Cancel" } },
            { "points_lbl", new[] { "XAL", "POINTS" } },
            { "round_lbl", new[] { "RAUND", "ROUND" } },
            { "credits", new[] { "KREDİTLƏR", "CREDITS" } },
            { "credits_text", new[] {
                "Foto-skan teksturalar və modellər: Poly Haven (CC0)\nKod, xəritələr, prosedural modellər və səslər: Baku Quarantine komandası\n\n3D modellər (CC BY 4.0, creativecommons.org/licenses/by/4.0):",
                "Photo-scanned textures and models: Poly Haven (CC0)\nCode, maps, procedural models and sounds: Baku Quarantine team\n\n3D models (CC BY 4.0, creativecommons.org/licenses/by/4.0):" } },

            // ---- 28 May: Easter egg "Son Qatar" (akkumulyatorlar + dispetçer pultu), evakuasiya qatarla
            { "seal_awaken@may28", new[] { "Akkumulyatoru qoş (saxla)", "Connect the battery (hold)" } },
            { "seal_take@may28", new[] { "Akkumulyatoru götür (saxla)", "Take the battery (hold)" } },
            { "seal_awake@may28", new[] { "Akkumulyator {0} qoşuldu - yanında zombi öldürün", "Battery {0} connected - kill zombies near it" } },
            { "seal_full@may28", new[] { "Akkumulyator {0} doldu!", "Battery {0} is charged!" } },
            { "seal_taken@may28", new[] { "Akkumulyator götürüldü ({0}/3)", "Battery taken ({0}/3)" } },
            { "ritual_start@may28", new[] { "Dispetçer pultundan son qatarı çağır (saxla)", "Call the last train from the dispatch console (hold)" } },
            { "ritual_need@may28", new[] { "Akkumulyatorlar: {0}/{1}", "Batteries: {0}/{1}" } },
            { "ritual@may28", new[] { "QATAR ÇAĞIRILDI - {0} SANİYƏ DAYANIN!", "TRAIN CALLED - HOLD OUT FOR {0} SECONDS!" } },
            { "extraction@may28", new[] { "SON QATAR GƏLİR! Perrona çatın", "THE LAST TRAIN IS ARRIVING! Get to the platform" } },
            { "defend_start@may28", new[] { "Şəbəkəni işə sal: qal və stansiyanı qoru (saxla)", "Start the grid: stay and defend the station (hold)" } },
            { "defend@may28", new[] { "STANSİYANI QORUYUN! {0} SANİYƏ YANINDAN GETMƏYİN", "DEFEND THE STATION! STAY CLOSE FOR {0} SECONDS" } },
            { "defend_done@may28", new[] { "STANSİYA QORUNDU! BÜTÜN İÇKİLƏR SƏNDƏDİR", "THE STATION HOLDS! EVERY PERK IS YOURS" } },
            { "torch_lit@may28", new[] { "İzolyator qoşuldu ({0}/4)", "Insulator charged ({0}/4)" } },
            { "torch_reset@may28", new[] { "Ardıcıllıq səhvdir - izolyatorlar söndü", "Wrong order - the insulators went dark" } },
            { "torch_done@may28", new[] { "ŞƏBƏKƏ QAPANDI! PANTOQRAF GÜCLƏNDİ", "THE CIRCUIT IS CLOSED! THE PANTOGRAPH IS UPGRADED" } },
            { "boss@may28", new[] { "MAŞİNİST OYANDI!", "THE DRIVER HAS RISEN!" } },
            { "boss_dead@may28", new[] { "Maşinist məhv edildi", "The Driver is destroyed" } },
            { "boss_lock@may28", new[] { "Maşinist bir obyekti kilidlədi!", "The Driver locked something down!" } },
        };

        // xəritə üzrə əvəzlər: "@may28" -> (açar -> mətn)
        static Dictionary<string, Dictionary<string, string[]>> _mapT;
        static int _sceneHandle = int.MinValue;
        static Dictionary<string, string[]> _cur;
        static string _suffix = "";

        static Dictionary<string, string[]> CurrentMapTable()
        {
            var sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (sc.handle == _sceneHandle) return _cur;
            _sceneHandle = sc.handle;
            if (_mapT == null)
            {
                _mapT = new Dictionary<string, Dictionary<string, string[]>>();
                foreach (var kv in T)
                {
                    int at = kv.Key.IndexOf('@');
                    if (at <= 0) continue;
                    var map = kv.Key.Substring(at + 1);
                    if (!_mapT.TryGetValue(map, out var d)) _mapT[map] = d = new Dictionary<string, string[]>();
                    d[kv.Key.Substring(0, at)] = kv.Value;
                }
            }
            _cur = null;
            foreach (var m in Maps.All)
                if (m.Scene == sc.name) { _mapT.TryGetValue(m.Key, out _cur); _suffix = "@" + m.Key; break; }
            return _cur;
        }

        public static string Get(string key)
        {
            if (key == null) return null;
            var mt = CurrentMapTable();
            if (mt != null && mt.TryGetValue(key, out var mv)) return Pick(key + _suffix, mv);
            if (T.TryGetValue(key, out var v)) return Pick(key, v);
            return key;
        }

        public static string Format(string key, params object[] args) => string.Format(Get(key), args);
    }
}
