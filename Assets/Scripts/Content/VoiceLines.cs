// Baku Quarantine - personaj danışıqları (janrda hər personajın öz replikaları var). Səs faylı varsa
// Resources/Audio/Voice/<personaj>/<hadisə>/* çalınır, yoxdursa yalnız altyazı göstərilir.
// Hadisə açarları: downed, revived_other, perk (perk_<açar> yoxdursa), box_weapon, box_wonder, pap, door, whoswho.
using System.Collections.Generic;
using UnityEngine;

namespace BakuQuarantine.Core
{
    public static class VoiceLines
    {
        // personaj -> hadisə -> (AZ variantları, EN variantları)
        static readonly Dictionary<string, Dictionary<string, (string[], string[])>> Lines = new Dictionary<string, Dictionary<string, (string[], string[])>>
        {
            ["kamran"] = new Dictionary<string, (string[], string[])>
            {
                ["downed"] = (new[] { "Vuruldum! Örtün məni!", "Ayaqlarım tutmur... kömək!" }, new[] { "I'm hit! Cover me!", "Can't stand... help!" }),
                ["revived_other"] = (new[] { "Qalx, əsgər! Sıradan çıxmaq olmaz.", "Hələ tez deyil, qalx!" }, new[] { "Up, soldier! No one leaves the line.", "Not yet, get up!" }),
                ["perk"] = (new[] { "Bu, nizamnamədə yox idi... amma işləyir.", "Güc gəldi." }, new[] { "That wasn't in the manual... but it works.", "I can feel it." }),
                ["box_weapon"] = (new[] { "Silahdır - bəsdir.", "Bununla işləyərik." }, new[] { "A gun is a gun.", "We can work with this." }),
                ["box_wonder"] = (new[] { "Bu hansı ordunun silahıdır?!", "Belə şeyi heç görməmişdim!" }, new[] { "Whose army made this?!", "Never seen anything like it!" }),
                ["pap"] = (new[] { "İndi danışaq.", "Bu artıq başqa silahdır." }, new[] { "Now we're talking.", "That's a different weapon now." }),
                ["door"] = (new[] { "Keçid açıqdır, irəli!", "Yol təmizdir." }, new[] { "Path is open, move!", "Way is clear." }),
                ["whoswho"] = (new[] { "Bu mənəm? Bədənimə qayıtmalıyam!" }, new[] { "Is that me? I need to get back to my body!" }),
            },
            ["leyla"] = new Dictionary<string, (string[], string[])>
            {
                ["downed"] = (new[] { "Qan itirirəm... tez olun!", "Mən də xəstəyə çevrildim..." }, new[] { "I'm bleeding out... hurry!", "Now I'm the patient..." }),
                ["revived_other"] = (new[] { "Nəbz var. Qalx!", "Sarğı sonra, indi vuruş!" }, new[] { "Pulse is good. Up!", "Bandages later, fight now!" }),
                ["perk"] = (new[] { "Tərkibini bilmək istəmirəm.", "Ürək döyüntüm dəyişdi..." }, new[] { "I don't want to know what's in it.", "My heart rate just changed..." }),
                ["box_weapon"] = (new[] { "Neştər deyil, amma olar.", "Yaxşı, bu kəsər." }, new[] { "Not a scalpel, but fine.", "Good, this will cut." }),
                ["box_wonder"] = (new[] { "Fizika qanunları buna necə icazə verir?" }, new[] { "How do the laws of physics allow this?" }),
                ["pap"] = (new[] { "Doza artırıldı." }, new[] { "Dosage increased." }),
                ["door"] = (new[] { "Ehtiyatla, içəridə nə olduğunu bilmirik." }, new[] { "Careful, we don't know what's inside." }),
                ["whoswho"] = (new[] { "Klinik ölüm... yox, bədənimi tapmalıyam!" }, new[] { "Clinical death... no, I must find my body!" }),
            },
            ["rauf"] = new Dictionary<string, (string[], string[])>
            {
                ["downed"] = (new[] { "Məmur yerə düşdü! Kömək!", "Ehtiyat qüvvə lazımdır!" }, new[] { "Officer down! Help!", "Need backup!" }),
                ["revived_other"] = (new[] { "Qanun adına, qalx!", "Növbən bitməyib." }, new[] { "In the name of the law, get up!", "Your shift isn't over." }),
                ["perk"] = (new[] { "Bunu protokola yazmayacağam.", "Gecə növbəsi üçün tam olar." }, new[] { "This stays off the record.", "Perfect for the night shift." }),
                ["box_weapon"] = (new[] { "Müsadirə olundu.", "Bu da dəlil kimi gedir." }, new[] { "Confiscated.", "Logging this as evidence." }),
                ["box_wonder"] = (new[] { "Bunun icazəsi kimdədir?!" }, new[] { "Who has a permit for this?!" }),
                ["pap"] = (new[] { "Silahım indi qanunsuzdur." }, new[] { "My weapon is now illegal." }),
                ["door"] = (new[] { "Ərazi açıldı, irəli!" }, new[] { "Area cleared, move in!" }),
                ["whoswho"] = (new[] { "Özümü cinayət yerində tapdım..." }, new[] { "I found myself at the crime scene..." }),
            },
            ["nigar"] = new Dictionary<string, (string[], string[])>
            {
                ["downed"] = (new[] { "Qazıntı yerinə düşdüm... kömək!", "Bu daşlar məni basdıracaq!" }, new[] { "I'm down in the dig site... help!", "These stones will bury me!" }),
                ["revived_other"] = (new[] { "Tarixə düşmək hələ tezdir!", "Qalx, hələ öyrənəcəyimiz çox şey var." }, new[] { "Too early to become history!", "Up, there's so much left to learn." }),
                ["perk"] = (new[] { "Qədim resept kimi dadır.", "Şirvanşahlar bunu içsəydi..." }, new[] { "Tastes like an ancient recipe.", "If the Shirvanshahs had this..." }),
                ["box_weapon"] = (new[] { "Muzeyə vermərəm bunu." }, new[] { "This isn't going to a museum." }),
                ["box_wonder"] = (new[] { "Bu artefakt hansı dövrə aiddir?!" }, new[] { "What era is this artifact from?!" }),
                ["pap"] = (new[] { "Bərpa işləri tamamlandı." }, new[] { "Restoration complete." }),
                ["door"] = (new[] { "Bu keçid XII əsrdən qalıb..." }, new[] { "This passage dates to the 12th century..." }),
                ["whoswho"] = (new[] { "Ruhum qaladan çıxdı... qayıtmalıyam!" }, new[] { "My spirit left the fortress... I must return!" }),
            },
            // ---- 28 May heyəti
            ["elchin"] = new Dictionary<string, (string[], string[])>
            {
                ["downed"] = (new[] { "Relsdən çıxdım... kömək edin!", "Təcili əyləc! Yerdəyəm!" }, new[] { "I'm off the rails... help!", "Emergency brake! I'm down!" }),
                ["revived_other"] = (new[] { "Qatar gözləmir, qalx!", "Növbəti stansiyaya hələ var, qalx." }, new[] { "The train won't wait, get up!", "Not your stop yet. Up." }),
                ["perk"] = (new[] { "Növbədən qabaq içilən çaydan yaxşıdır.", "Tam sürətlə irəli!" }, new[] { "Beats the tea before a shift.", "Full speed ahead!" }),
                ["box_weapon"] = (new[] { "Kabinədə mənə belə şey verməmişdilər.", "Yaxşı, yola düşdük." }, new[] { "They never gave me one of these in the cab.", "Good, off we go." }),
                ["box_wonder"] = (new[] { "Bu, 825 voltdan güclüdür!" }, new[] { "This beats 825 volts!" }),
                ["pap"] = (new[] { "Depoda yaxşı işləyiblər.", "Mühərriki dəyişdilər, deyəsən." }, new[] { "The depot did good work.", "Feels like a new engine." }),
                ["door"] = (new[] { "Yol açıqdır, yaşıl işıq!" }, new[] { "Line is clear, green light!" }),
                ["whoswho"] = (new[] { "Mən iki stansiyada birdən ola bilmərəm!" }, new[] { "I can't be at two stations at once!" }),
            },
            ["sevda"] = new Dictionary<string, (string[], string[])>
            {
                ["downed"] = (new[] { "Birbaşa efirdəyik... və mən yıxılmışam!", "Bu xəbəri başqası yazacaq... kömək!" }, new[] { "We're live... and I'm down!", "Someone else will write this story... help!" }),
                ["revived_other"] = (new[] { "Qalx, müsahibə bitməyib.", "Sən bu hekayənin qəhrəmanısan, qalx!" }, new[] { "Up, the interview isn't over.", "You're the hero of this story, get up!" }),
                ["perk"] = (new[] { "Dadı reklamdakı kimi deyil.", "Mənbəmi açıqlamayacağam." }, new[] { "Doesn't taste like the advert.", "I won't reveal my source." }),
                ["box_weapon"] = (new[] { "Qələmdən iti çıxdı.", "Bu artıq baş xəbərdir." }, new[] { "Sharper than my pen.", "Now that's a headline." }),
                ["box_wonder"] = (new[] { "Buna heç kim inanmayacaq. Kamera hanı?!" }, new[] { "No one will believe this. Where's my camera?!" }),
                ["pap"] = (new[] { "Redaktə olundu." }, new[] { "Edited and approved." }),
                ["door"] = (new[] { "Jurnalist hər qapıdan keçər." }, new[] { "A journalist gets through every door." }),
                ["whoswho"] = (new[] { "Özüm haqqında nekroloq yazmayacağam!" }, new[] { "I'm not writing my own obituary!" }),
            },
            ["tural"] = new Dictionary<string, (string[], string[])>
            {
                ["downed"] = (new[] { "Belim sındı, qardaş... əl ver!", "Yıxıldım! Relsin üstündəyəm!" }, new[] { "My back's gone, brother... a hand!", "I'm down! On the tracks!" }),
                ["revived_other"] = (new[] { "Ver əlini. Ağır iş hələ qabaqdadır.", "Qalx, qardaş, növbə bitməyib." }, new[] { "Give me your hand. The heavy work is still ahead.", "Up, brother, the shift isn't done." }),
                ["perk"] = (new[] { "Qolum yenə gəldi yerinə.", "Bir stəkan da ver." }, new[] { "My arms work again.", "Pour me another." }),
                ["box_weapon"] = (new[] { "Çəkicdən yüngüldür.", "Bununla işləmək olar." }, new[] { "Lighter than my hammer.", "I can work with this." }),
                ["box_wonder"] = (new[] { "Bu nədi ə?!", "Atam belə alət görməyib!" }, new[] { "What on earth is this?!", "My father never saw a tool like this!" }),
                ["pap"] = (new[] { "Usta işidir." }, new[] { "Now that's craftsmanship." }),
                ["door"] = (new[] { "Çəkil, mən açım.", "Belə dağıntını hər gün daşıyıram." }, new[] { "Step aside, I've got it.", "I haul rubble like this every day." }),
                ["whoswho"] = (new[] { "O yatan mənəm?! Qaldırın onu!" }, new[] { "That's me lying there?! Get him up!" }),
            },
            ["aysel"] = new Dictionary<string, (string[], string[])>
            {
                ["downed"] = (new[] { "Sistem nasazlığı... kömək!", "Dayaq çökdü... buradayam!" }, new[] { "System failure... help!", "Support collapsed... over here!" }),
                ["revived_other"] = (new[] { "Yenidən işə salındı. Qalx!", "Hesablama düzdür: sağ qalırsan." }, new[] { "Rebooted. Get up!", "The math checks out: you live." }),
                ["perk"] = (new[] { "Məhsuldarlıq otuz faiz artdı.", "Bunun sxemini görmək istərdim." }, new[] { "Efficiency up thirty percent.", "I'd love to see the schematics." }),
                ["box_weapon"] = (new[] { "Konstruksiyası sadədir, bəyəndim.", "Dözümlülük əmsalı yaxşıdır." }, new[] { "Simple design. I like it.", "Good tolerances." }),
                ["box_wonder"] = (new[] { "Bu, enerjinin saxlanma qanununu pozur!" }, new[] { "This violates conservation of energy!" }),
                ["pap"] = (new[] { "İkinci versiya həmişə yaxşı olur." }, new[] { "Version two is always better." }),
                ["door"] = (new[] { "Yük daşıyan divar deyildi, yaxşı ki." }, new[] { "Good thing it wasn't load-bearing." }),
                ["whoswho"] = (new[] { "Ehtiyat nüsxə işə düşdü... əsli bərpa etməliyəm!" }, new[] { "Backup is running... I must restore the original!" }),
            },
        };

        /// <summary>Altyazı mətni (yoxdursa null).</summary>
        public static string Pick(string character, string key) => Pick(character, key, -1);

        /// <summary>index: səslənən faylın nömrəsi (0-dan) - altyazı səslə eyni cümlə olsun; -1 təsadüfi.</summary>
        public static string Pick(string character, string key, int index)
        {
            if (character == null || !Lines.TryGetValue(character, out var set)) return null;
            if (!set.TryGetValue(key, out var v))
            {
                if (key.StartsWith("perk_") && set.TryGetValue("perk", out var p)) v = p;
                else return null;
            }
            var arr = Loc.IsEnglish ? v.Item2 : v.Item1;
            if (arr.Length == 0) return null;
            var line = arr[index >= 0 && index < arr.Length ? index : Random.Range(0, arr.Length)];
            return Loc.Name(line, line);                                    // türkcə: LocTr.Names, yoxdursa Azərbaycanca
        }
    }
}
