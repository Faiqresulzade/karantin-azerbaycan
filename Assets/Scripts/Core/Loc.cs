// Baku Quarantine - AZ/EN lokalizasiya. Açar tapılmasa açarın özü göstərilir.
// Xəritəyə xas mətn: "<açar>@<xəritə>" (məs. "ritual@may28") həmin xəritədə ümumi açarın yerinə işlənir.
using System.Collections.Generic;
using UnityEngine;

namespace BakuQuarantine.Core
{
    public static class Loc
    {
        const string PrefKey = "bq_lang";
        static int _en = -1;                 // keş: PlayerPrefs hər Get-də oxunmasın (Android-də JNI çağırışıdır)
        public static bool IsEnglish { get { if (_en < 0) _en = PlayerPrefs.GetInt(PrefKey, 0); return _en == 1; } }
        public static void SetEnglish(bool en) { _en = en ? 1 : 0; PlayerPrefs.SetInt(PrefKey, _en); PlayerPrefs.Save(); }

        static readonly Dictionary<string, string[]> T = new Dictionary<string, string[]>
        {
            // ---- menyu
            { "title", new[] { "KARANTİN AZƏRBAYCAN", "KARANTIN AZERBAIJAN" } },
            { "solo", new[] { "TƏK OYNA", "PLAY SOLO" } },
            { "create", new[] { "OTAQ YARAT", "CREATE ROOM" } },
            { "join", new[] { "OTAĞA QOŞUL", "JOIN ROOM" } },
            { "code_hint", new[] { "6 simvollu kod", "6-character code" } },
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
            // ---- menyu (BO2 axını, BQ üslubu)
            { "m_zombies", new[] { "ZOMBİLƏR", "ZOMBIES" } },
            { "m_solo", new[] { "TƏK OYUNÇU", "SOLO" } },
            { "m_solo_sub", new[] { "Xəritə və rejim seç, tək başına sağ qal", "Pick a map and a mode, survive on your own" } },
            { "m_online", new[] { "ONLAYN", "ONLINE" } },
            { "m_online_sub", new[] { "2–4 nəfər birlikdə · otaq kodu ilə", "2–4 players together · with a room code" } },
            { "m_online_off", new[] { "Onlayn rejim tezliklə açılacaq", "Online mode is coming soon" } },
            { "m_settings_sub", new[] { "Qrafika, nəzarət, səs, dil", "Graphics, controls, audio, language" } },
            { "m_controls", new[] { "NƏZARƏT", "CONTROLS" } },
            { "m_controls_sub", new[] { "Düymələr və hərəkətlər", "Buttons and moves" } },
            { "m_credits_sub", new[] { "Xəritə məlumatları, modellər, şriftlər", "Map data, models, fonts" } },
            { "m_quit", new[] { "ÇIXIŞ", "QUIT" } },
            { "m_quit_q", new[] { "Oyundan çıxılsın?", "Quit the game?" } },
            { "m_privacy", new[] { "Məxfilik siyasəti", "Privacy policy" } },
            { "m_foot", new[] { "Küçələr və binalar real Bakı xəritəsinə əsaslanır", "Streets and buildings follow the real map of Baku" } },
            { "m_back", new[] { "← GERİ", "← BACK" } },
            { "m_custom", new[] { "Tək oyunçu · fərdi oyun", "Solo · custom game" } },
            { "m_map", new[] { "Xəritə", "Map" } },
            { "m_rules", new[] { "OYUN AYARLARI", "GAME SETTINGS" } },
            { "m_rules_note", new[] { "Standart olmayan ayarla oynanan oyun rekord sayılmır.", "Games with non-standard settings don't count as a best result." } },
            { "r_start_round", new[] { "Başlanğıc raundu", "Starting round" } },
            { "r_headshots", new[] { "Yalnız başa atəş", "Headshots only" } },
            { "r_magic", new[] { "Sandıq, içki, bonuslar", "Box, perks, power-ups" } },
            { "r_nomagic", new[] { "sandıqsız və içkisiz", "no box or perks" } },
            { "r_round_fmt", new[] { "Raund {0}", "Round {0}" } },
            { "r_standard", new[] { "standart", "standard" } },
            { "m_not_ranked", new[] { "Fərdi ayarlar: rekord yazılmır", "Custom settings: no best result saved" } },
            { "m_special", new[] { "Xüsusi düşmənlər", "Special enemies" } },
            { "trap_electric", new[] { "Elektrik tələsi", "Electric trap" } },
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
                "<b>SİRENA</b> — zombiləri özünə çəkir.\n" +
                "<b>BIÇAQ</b> — yaxın zərbə, ən çox xal verir.\n" +
                "<b>İSTİFADƏ</b> — silah, içki, Sirli Qutu, keçid. Barrikada, generator və yoldaşı diriltmək üçün basıb saxla.\n" +
                "<b>Düymələrin yeri və ölçüsü</b> — Fasilə → Nəzarət → Düymələri düzəlt.",
                "<b>Joystick (left)</b> — move. Push to the edge — sprint. Push up and release on the lock — auto-run.\n" +
                "<b>Right side of the screen</b> — swipe to look around. Gyro is in settings.\n" +
                "<b>FIRE</b> — big button on the right, a second one on the left. Hold it; auto-fire is in settings.\n" +
                "<b>AIM</b> — tap to aim down sights, tap again to leave.\n" +
                "<b>JUMP · CROUCH · PRONE</b> — bottom right. JUMP at a low obstacle — climb over it. PRONE while sprinting — dive.\n" +
                "<b>RELOAD</b> — or tap the selected weapon slot again.\n" +
                "<b>Weapon slots</b> — bottom centre; tap to switch.\n" +
                "<b>GRENADE</b> — hold to cook, release to throw.\n" +
                "<b>SIREN</b> — draws zombies to it.\n" +
                "<b>KNIFE</b> — melee, worth the most points.\n" +
                "<b>USE</b> — weapons, perks, Mystery Box, passages. Hold it for barriers, generators and reviving.\n" +
                "<b>Button layout and size</b> — Pause → Controls → Edit buttons." } },
            { "m_controls_pc", new[] {
                "<b>W A S D</b> — hərəkət · <b>Siçan</b> — bax\n<b>Sol düymə</b> — atəş · <b>Sağ düymə</b> — nişan\n<b>Shift</b> — qaç · <b>Space</b> — tullan\n" +
                "<b>C / Ctrl</b> — çömbəl · <b>Z</b> — uzan (qaçarkən — irəli atıl)\n<b>R</b> — doldur · <b>Q / təkər</b> — silahı dəyiş\n" +
                "<b>G</b> (saxla) — qumbara · <b>F</b> — sirena · <b>V</b> — bıçaq\n<b>E</b> (saxla) — istifadə: al, aç, bərpa et, dirilt\n<b>Esc</b> — fasilə",
                "<b>W A S D</b> — move · <b>Mouse</b> — look\n<b>Left button</b> — fire · <b>Right button</b> — aim\n<b>Shift</b> — sprint · <b>Space</b> — jump\n" +
                "<b>C / Ctrl</b> — crouch · <b>Z</b> — prone (while sprinting — dive)\n<b>R</b> — reload · <b>Q / wheel</b> — switch weapon\n" +
                "<b>G</b> (hold) — grenade · <b>F</b> — siren · <b>V</b> — knife\n<b>E</b> (hold) — use: buy, open, rebuild, revive\n<b>Esc</b> — pause" } },
            { "m_privacy_text", new[] {
                "<b>Karantin Azərbaycan</b> şəxsi məlumat toplamır və heç kimə ötürmür.\n\n" +
                "• Ayarlar, düymə düzülüşü və rekordlar yalnız telefonun özündə saxlanır; oyunu silsən, onlar da silinir.\n" +
                "• Oyunda reklam, analitika və alış yoxdur.\n" +
                "• Onlayn rejim (açılanda) oyunçuları otaq kodu ilə birləşdirmək üçün Unity Gaming Services xidmətindən istifadə edir. Bunun üçün anonim identifikator yaradılır; ad, e-poçt, yer məlumatı soruşulmur.\n" +
                "• İnternet yalnız onlayn rejimdə lazımdır; kamera, mikrofon və kontaktlar istifadə olunmur.\n\n" +
                "Tam məxfilik siyasəti: faiqresulzade.github.io/karantin-azerbaycan-privacy\nSuallar: faigrasulzada@gmail.com",
                "<b>Karantin Azerbaijan</b> does not collect personal data and does not share any data.\n\n" +
                "• Settings, button layout and best results are stored only on your phone; uninstalling the game removes them.\n" +
                "• The game has no ads, no analytics and no purchases.\n" +
                "• Online mode (once available) uses Unity Gaming Services to connect players by room code. An anonymous identifier is created for this; no name, e-mail or location is requested.\n" +
                "• Internet access is only needed for online mode; the camera, microphone and contacts are not used.\n\n" +
                "Full privacy policy: faiqresulzade.github.io/karantin-azerbaycan-privacy\nQuestions: faigrasulzada@gmail.com" } },
            // ---- fasilə, yükləmə, oyun sonu
            { "m_paused", new[] { "FASİLƏ", "PAUSED" } },
            { "m_resume", new[] { "DAVAM ET", "RESUME" } },
            { "m_to_menu", new[] { "MENYUYA QAYIT", "QUIT TO MENU" } },
            { "m_leave_q", new[] { "Oyundan çıxılsın? Bu oyun rekord kimi yazılmayacaq.", "Leave the game? This match won't count as a best result." } },
            { "m_tip", new[] { "Məsləhət", "Tip" } },
            { "m_new_record", new[] { "YENİ REKORD!", "NEW BEST!" } },
            { "m_best_fmt", new[] { "Rekord: raund {0} · {1} xal", "Best: round {0} · {1} pts" } },
            { "m_player", new[] { "Oyunçu", "Player" } },
            { "tip_0", new[] { "Barrikadanın hər taxtası xal verir, amma bir raundda qazanılan xalın həddi var.", "Every board you rebuild pays points, up to a limit per round." } },
            { "tip_1", new[] { "Bıçaqla öldürmək 130, başdan vurmaq 100 xal verir — ilk raundlarda bıçaq qızıldır.", "A knife kill pays 130 points, a headshot 100 — the knife is gold in the early rounds." } },
            { "tip_2", new[] { "Tək oyunda Dirilmə İçkisi 500 xaldır və səni 3 dəfə ayağa qaldırır.", "In solo, Revive Brew costs 500 and gets you back up 3 times." } },
            { "tip_3", new[] { "Güc yoxdursa içki maşınları və Gücləndirici işləmir — generatorları işə sal və zombilərdən qoru.", "Without power, perks and the upgrader stay dead — start the generators and defend them." } },
            { "tip_4", new[] { "Sirli Qutu 950 xala təsadüfi silah verir; bəzən qutu başqa yerə köçür.", "The Mystery Box gives a random weapon for 950; sometimes it moves away." } },
            { "tip_5", new[] { "Gücləndirici 5000 xala silahını daha güclü versiyaya çevirir, sonra 2000 xala ona əlavə taxır.", "The upgrader makes your weapon stronger for 5000, then fits an attachment for 2000." } },
            { "tip_6", new[] { "Eyni anda ən çox 4 içki içmək olar.", "You can hold at most 4 perks at a time." } },
            { "tip_7", new[] { "Tam Patron bütün silahları doldurur, Ani Ölüm hər zombini bir zərbəyə yıxır.", "Full Ammo refills every weapon, One Shot drops any zombie in one hit." } },
            { "tip_8", new[] { "Dülgər bütün barrikadaları bərpa edir və 200 xal verir, Bomba isə 400.", "Carpenter rebuilds every barrier and pays 200, the Blast pays 400." } },
            { "tip_9", new[] { "Yıxılan yoldaşı 45 saniyə içində dirilt, yoxsa oyundan çıxır.", "Revive a downed teammate within 45 seconds or they're out." } },
            { "tip_10", new[] { "Qumbaranı bir az saxla — havada partlayanda zombilər qaça bilmir.", "Cook the grenade for a moment — an air burst leaves zombies no time to run." } },
            { "tip_11", new[] { "Sirena zombiləri özünə çəkir: dar küçədə nəfəs almaq üçün at.", "The siren pulls zombies to it: throw one to breathe in a tight street." } },
            { "tip_12", new[] { "Kölgə Əkizi: yıxılanda ikinci bədəndə oyuna davam edirsən.", "Shadow Twin: when you go down, you keep playing in a second body." } },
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
            { "repack", new[] { "Əlavə tax", "Fit an attachment" } },
            { "perk_emp", new[] { "Maşın EMP-dən söndü", "Machine knocked out by EMP" } },
            { "stealth", new[] { "ZOMBİLƏR SƏNİ GÖRMÜR", "ZOMBIES CAN'T SEE YOU" } },
            { "need_power", new[] { "Güc yoxdur (generatorlar)", "No power (generators)" } },
            { "perk_limit", new[] { "İçki limiti: 4", "Perk limit: 4" } },
            { "open_door", new[] { "Keçidi aç", "Clear the way" } },
            { "rebuild", new[] { "Barrikadanı bərpa et (saxla)", "Rebuild barrier (hold)" } },
            { "generator", new[] { "Generatoru işə sal (saxla)", "Start generator (hold)" } },
            { "frag", new[] { "Qumbara", "Grenade" } },
            { "decoy", new[] { "Sirena", "Siren" } },
            { "semtex", new[] { "Yapışan qumbara", "Sticky grenade" } },
            { "emp", new[] { "EMP qumbarası", "EMP grenade" } },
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
            { "btn_tactical", new[] { "SİRENA", "SIREN" } },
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
                "Xəritə datası: © OpenStreetMap iştirakçıları (ODbL)\nBina konturları: Microsoft Global ML Building Footprints (ODbL)\nFoto-skan teksturalar və modellər: Poly Haven (CC0)\nKod, xəritələr, prosedural modellər və səslər: Baku Quarantine komandası\n\n3D modellər (CC BY 4.0, creativecommons.org/licenses/by/4.0):",
                "Map data: © OpenStreetMap contributors (ODbL)\nBuilding footprints: Microsoft Global ML Building Footprints (ODbL)\nPhoto-scanned textures and models: Poly Haven (CC0)\nCode, maps, procedural models and sounds: Baku Quarantine team\n\n3D models (CC BY 4.0, creativecommons.org/licenses/by/4.0):" } },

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
            { "boss@may28", new[] { "MAŞİNİST OYANDI!", "THE DRIVER HAS RISEN!" } },
            { "boss_dead@may28", new[] { "Maşinist məhv edildi", "The Driver is destroyed" } },
            { "boss_lock@may28", new[] { "Maşinist bir obyekti kilidlədi!", "The Driver locked something down!" } },
        };

        // xəritə üzrə əvəzlər: "@may28" -> (açar -> mətn)
        static Dictionary<string, Dictionary<string, string[]>> _mapT;
        static int _sceneHandle = int.MinValue;
        static Dictionary<string, string[]> _cur;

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
                if (m.Scene == sc.name) { _mapT.TryGetValue(m.Key, out _cur); break; }
            return _cur;
        }

        public static string Get(string key)
        {
            if (key == null) return null;
            var mt = CurrentMapTable();
            if (mt != null && mt.TryGetValue(key, out var mv)) return IsEnglish ? mv[1] : mv[0];
            if (T.TryGetValue(key, out var v)) return IsEnglish ? v[1] : v[0];
            return key;
        }

        public static string Format(string key, params object[] args) => string.Format(Get(key), args);
    }
}
