// Baku Quarantine - xəritələr və personajlar. Mexanikalar bütün xəritələrdə eynidir (BO2), fərqli olan:
// səhnə, 4 personaj (BO2 kimi hər xəritədə yeni heyət), boss, möcüzə silah, sandığın silah siyahısı, içki dəsti.
// Yeni xəritə: Maps.All-a MapDef + Characters-ə 4 personaj + Assets/Scenes/<Scene>.unity.
using System.Linq;
using UnityEngine;

namespace BakuQuarantine.Core
{
    public class CharacterDef
    {
        public int Id;
        public string Key, MapKey;
        public string NameAz, NameEn, RoleAz, RoleEn;
        public Color Color;
        public string Name => Loc.IsEnglish ? NameEn : NameAz;
        public string Role => Loc.IsEnglish ? RoleEn : RoleAz;
    }

    public class MapDef
    {
        public int Id;
        public string Key, Scene;
        public string NameAz, NameEn, SubAz, SubEn;
        public int StartWeapon = Weapons.StartPistol;
        public int WonderWeapon = -1;          // xəritəyə xas möcüzə silah (sandıqda nadir)
        public int[] ExtraBoxWeapons = new int[0];
        public string BossKey;
        public string BossNameAz, BossNameEn;
        public bool Available = true;          // səhnə hazırdır?
        public string Name => Loc.IsEnglish ? NameEn : NameAz;
        public string Sub => Loc.IsEnglish ? SubEn : SubAz;
        public string BossName => Loc.IsEnglish ? BossNameEn : BossNameAz;
        public CharacterDef[] Crew => Characters.All.Where(c => c.MapKey == Key).OrderBy(c => c.Id).ToArray();

        public bool InBox(WeaponDef w) => (w.InBox && (!w.ModelRequired || ArtLibrary.HasImportedView(w))) || w.Id == WonderWeapon || ExtraBoxWeapons.Contains(w.Id);
    }

    public static class Maps
    {
        public static readonly MapDef[] All =
        {
            new MapDef { Key = "icherisheher", Scene = "02_Map_Icherisheher",
                NameAz = "İçərişəhər", NameEn = "Icherisheher", SubAz = "Qoşa Qala qapısından Qız Qalasına", SubEn = "From the Double Gates to the Maiden Tower",
                WonderWeapon = Weapons.Atesgah, BossKey = "fortress_guard", BossNameAz = "Qala Keşikçisi", BossNameEn = "Fortress Guard" },

            new MapDef { Key = "may28", Scene = "03_Map_28May",
                NameAz = "28 May", NameEn = "28 May", SubAz = "Metro stansiyası və vağzal meydanı", SubEn = "Metro station and railway square",
                WonderWeapon = Weapons.Pantoqraf, BossKey = "metro_driver", BossNameAz = "Maşinist", BossNameEn = "The Driver" },
        };

        static Maps() { for (int i = 0; i < All.Length; i++) All[i].Id = i; }

        public static MapDef Get(int id) => (id >= 0 && id < All.Length) ? All[id] : All[0];
        public static MapDef ByScene(string scene) => All.FirstOrDefault(m => m.Scene == scene) ?? All[0];
        public static MapDef ByKey(string key) => All.FirstOrDefault(m => m.Key == key) ?? All[0];

        /// <summary>Hazırda açıq olan xəritə (səhnə adına görə).</summary>
        public static MapDef Current => ByScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
    }

    public static class Characters
    {
        public static readonly CharacterDef[] All =
        {
            // İçərişəhər
            new CharacterDef { Key = "kamran", MapKey = "icherisheher", NameAz = "Kamran", NameEn = "Kamran", RoleAz = "karantin əsgəri", RoleEn = "quarantine soldier", Color = new Color(0.95f, 0.85f, 0.35f) },
            new CharacterDef { Key = "leyla", MapKey = "icherisheher", NameAz = "Leyla", NameEn = "Leyla", RoleAz = "həkim", RoleEn = "doctor", Color = new Color(0.4f, 0.75f, 1f) },
            new CharacterDef { Key = "rauf", MapKey = "icherisheher", NameAz = "Rauf", NameEn = "Rauf", RoleAz = "polis", RoleEn = "police officer", Color = new Color(0.45f, 0.95f, 0.5f) },
            new CharacterDef { Key = "nigar", MapKey = "icherisheher", NameAz = "Nigar", NameEn = "Nigar", RoleAz = "arxeoloq", RoleEn = "archaeologist", Color = new Color(1f, 0.55f, 0.85f) },
            // 28 May
            new CharacterDef { Key = "elchin", MapKey = "may28", NameAz = "Elçin", NameEn = "Elchin", RoleAz = "metro maşinisti", RoleEn = "metro driver", Color = new Color(0.95f, 0.85f, 0.35f) },
            new CharacterDef { Key = "sevda", MapKey = "may28", NameAz = "Sevda", NameEn = "Sevda", RoleAz = "jurnalist", RoleEn = "journalist", Color = new Color(0.4f, 0.75f, 1f) },
            new CharacterDef { Key = "tural", MapKey = "may28", NameAz = "Tural", NameEn = "Tural", RoleAz = "dəmiryol fəhləsi", RoleEn = "railway worker", Color = new Color(0.45f, 0.95f, 0.5f) },
            new CharacterDef { Key = "aysel", MapKey = "may28", NameAz = "Aysel", NameEn = "Aysel", RoleAz = "mühəndis", RoleEn = "engineer", Color = new Color(1f, 0.55f, 0.85f) },
        };

        static Characters() { for (int i = 0; i < All.Length; i++) All[i].Id = i; }

        public static CharacterDef Get(int id) => (id >= 0 && id < All.Length) ? All[id] : All[0];

        /// <summary>Xəritədəki oyunçu sırasına görə personaj (BO2: hər oyunçuya heyətdən biri).</summary>
        public static CharacterDef ForSlot(MapDef map, int slot)
        {
            var crew = map.Crew;
            return crew.Length == 0 ? All[0] : crew[Mathf.Abs(slot) % crew.Length];
        }
    }
}
