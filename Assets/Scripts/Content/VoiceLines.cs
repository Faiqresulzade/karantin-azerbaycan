// Baku Quarantine - personaj danışıqları (BO2-də hər personajın öz replikaları var). Səs faylı varsa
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
        };

        /// <summary>Altyazı mətni (yoxdursa null).</summary>
        public static string Pick(string character, string key)
        {
            if (character == null || !Lines.TryGetValue(character, out var set)) return null;
            if (!set.TryGetValue(key, out var v))
            {
                if (key.StartsWith("perk_") && set.TryGetValue("perk", out var p)) v = p;
                else return null;
            }
            var arr = Loc.IsEnglish ? v.Item2 : v.Item1;
            return arr.Length == 0 ? null : arr[Random.Range(0, arr.Length)];
        }
    }
}
