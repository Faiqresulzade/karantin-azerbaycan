// Baku Quarantine - asset-lərin konvensiyaya görə tapılması. Import olunan model/səs/ikon müəyyən yola
// qoyulur (bax docs/ASSETS.md) və oyun onu avtomatik götürür; yoxdursa ehtiyat (Blender modeli və ya primitiv) işləyir.
//   Resources/Weapons/<key>/View.prefab     - birinci şəxs (əllər + silah), Weapons/<key>/World.prefab - üçüncü şəxs
//   Resources/Weapons/WM_<Class>.prefab     - ehtiyat sinif modeli (Blender)
//   Resources/Characters/Players/<key>      - oyunçu personajı (Humanoid + Animator)
//   Resources/Characters/Arms/<key>|default - birinci şəxs qollar
//   Resources/Characters/Zombies/zombie_<n> - zombi variantları (Humanoid), Bosses/<key>
//   Resources/UI/{Weapons,Perks,PowerUps}/<key> - ikonlar (Sprite)
//   Resources/Audio/<qrup>/<ad>               - səslər
using System.Collections.Generic;
using UnityEngine;

namespace BakuQuarantine.Core
{
    public static class ArtLibrary
    {
        static readonly Dictionary<string, Object> _cache = new Dictionary<string, Object>();
        static readonly Dictionary<string, AudioClip[]> _clipSets = new Dictionary<string, AudioClip[]>();
        static readonly Dictionary<string, GameObject[]> _prefabSets = new Dictionary<string, GameObject[]>();

        public static T Load<T>(string path) where T : Object
        {
            string k = typeof(T).Name + ":" + path;
            if (_cache.TryGetValue(k, out var o)) return o as T;
            var r = Resources.Load<T>(path);
            _cache[k] = r;
            return r;
        }

        public static void ClearCache() { _cache.Clear(); _clipSets.Clear(); _prefabSets.Clear(); }

        static string ClassModel(WeaponClass c) => c switch
        {
            WeaponClass.Sniper => "Rifle",
            WeaponClass.Launcher => "Lmg",
            _ => c.ToString(),
        };

        // ---------------------------------------------------------------- silahlar
        public static GameObject WeaponView(WeaponDef d)
        {
            var p = Load<GameObject>($"Weapons/{d.Key}/View");
            return p != null ? p : Load<GameObject>("Weapons/WM_" + ClassModel(d.Class));
        }

        /// <summary>Asset Store/Mixamo modelidirsə (əllər daxil) - true; ehtiyat Blender modelidirsə - false.</summary>
        public static bool HasImportedView(WeaponDef d) => Load<GameObject>($"Weapons/{d.Key}/View") != null;
        /// <summary>Qumbara/bıçaq/aldadıcı modeli (frag, knife, decoy) - Resources/Weapons/Equip/&lt;açar&gt;; yoxdursa null.</summary>
        public static GameObject Equipment(string key) => Load<GameObject>($"Weapons/Equip/{key}");

        public static GameObject WeaponWorld(WeaponDef d)
        {
            var p = Load<GameObject>($"Weapons/{d.Key}/World");
            return p != null ? p : Load<GameObject>("Weapons/WM_" + ClassModel(d.Class));
        }

        public static Sprite WeaponIcon(WeaponDef d) => Load<Sprite>($"UI/Weapons/{d.Key}");
        public static Sprite PerkIcon(int perk) => perk >= 0 && perk < Perks.Count ? Load<Sprite>($"UI/Perks/{Perks.Keys[perk]}") : null;
        public static Sprite PowerUpIcon(PowerUpKind k) => Load<Sprite>($"UI/PowerUps/{PowerUps.Keys[(int)k]}");

        // ---------------------------------------------------------------- personajlar
        public static GameObject PlayerCharacter(CharacterDef c) => c == null ? null : Load<GameObject>($"Characters/Players/{c.Key}");

        public static GameObject FirstPersonArms(CharacterDef c)
        {
            var p = c != null ? Load<GameObject>($"Characters/Arms/{c.Key}") : null;
            return p != null ? p : Load<GameObject>("Characters/Arms/default");
        }

        public static GameObject[] ZombieModels()
        {
            const string key = "zombies";
            if (_prefabSets.TryGetValue(key, out var set)) return set;
            set = Resources.LoadAll<GameObject>("Characters/Zombies");
            _prefabSets[key] = set;
            return set;
        }

        public static GameObject BossModel(string bossKey) => Load<GameObject>($"Characters/Bosses/{bossKey}");

        // ---------------------------------------------------------------- səslər
        public static AudioClip Sound(string path) => Load<AudioClip>("Audio/" + path);

        /// <summary>Qovluqdakı bütün variantlar (məs. Audio/Zombies/Groan). Boşdursa massiv boşdur.</summary>
        public static AudioClip[] Sounds(string folder)
        {
            if (_clipSets.TryGetValue(folder, out var set)) return set;
            set = Resources.LoadAll<AudioClip>("Audio/" + folder);
            _clipSets[folder] = set;
            return set;
        }

        /// <summary>Silah səsi: Audio/Weapons/&lt;açar&gt;/&lt;növ&gt; -> Audio/Weapons/_&lt;Sinif&gt;/&lt;növ&gt;; Fire3p yoxdursa Fire. Tapılmasa null (prosedur səs).</summary>
        public static AudioClip WeaponSound(WeaponDef d, string kind)
        {
            if (d == null) return null;
            var c = RandomSound($"Weapons/{d.Key}/{kind}") ?? RandomSound($"Weapons/_{d.SoundAs}/{kind}");
            if (c == null && kind == "Fire3p") c = WeaponSound(d, "Fire");
            return c;
        }

        public static AudioClip RandomSound(string folder)
        {
            var s = Sounds(folder);
            return s.Length == 0 ? null : s[Random.Range(0, s.Length)];
        }
    }
}
