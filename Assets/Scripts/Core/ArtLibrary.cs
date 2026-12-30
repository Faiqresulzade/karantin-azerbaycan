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

        public static void ClearCache() { _cache.Clear(); _clipSets.Clear(); _prefabSets.Clear(); _weaponSets.Clear(); _views = null; }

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
        public static bool HasImportedView(WeaponDef d)
        {
            // siyahını GameSetup yazır (Resources/weapon_views.txt): sandıq silah seçəndə 8 modeli bir kadrda yükləyib oyunu dondururdu
            if (_views == null)
            {
                var t = Resources.Load<TextAsset>("weapon_views");
                _hasViewList = t != null;
                _views = new HashSet<string>(t != null ? t.text.Split('\n') : new string[0]);
            }
            if (!_hasViewList) return Load<GameObject>($"Weapons/{d.Key}/View") != null;
            bool has = _views.Contains(d.Key);
#if UNITY_EDITOR
            if (!has && Load<GameObject>($"Weapons/{d.Key}/View") != null)
            {
                Debug.LogError("[BQ] weapon_views.txt köhnədir (GameSetup-u işə sal): " + d.Key);
                return true;
            }
#endif
            return has;
        }
        static HashSet<string> _views; static bool _hasViewList;

        /// <summary>Qumbara/bıçaq/aldadıcı modeli (frag, knife, decoy) - Resources/Weapons/Equip/&lt;açar&gt;; yoxdursa null.</summary>
        public static GameObject Equipment(string key) => Load<GameObject>($"Weapons/Equip/{key}");

        public static GameObject WeaponWorld(WeaponDef d)
        {
            var p = Load<GameObject>($"Weapons/{d.Key}/World");
            return p != null ? p : Load<GameObject>("Weapons/WM_" + ClassModel(d.Class));
        }

        /// <summary>WeaponWorld kimi, amma kadrı saxlamır: model yaddaşda deyilsə arxa fonda yükləyir və hələlik false qaytarır.</summary>
        public static bool TryWeaponWorld(WeaponDef d, out GameObject model)
        {
            string path = $"Weapons/{d.Key}/World", k = nameof(GameObject) + ":" + path;
            if (_cache.ContainsKey(k)) { model = WeaponWorld(d); return true; }
            model = null;
            if (!_loading.Add(k)) return false;
            var r = Resources.LoadAsync<GameObject>(path);
            r.completed += _ => { _cache[k] = r.asset; _loading.Remove(k); };
            return false;
        }
        static readonly HashSet<string> _loading = new HashSet<string>();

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

        /// <summary>Matçın ilk dəqiqələrində mütləq lazım olanlar yükləmə pərdəsi altında oxunur. İlk zombi, ilk inilti, ilk partlayış
        /// və ilk boss modeli/səsi diskdən əsas axında açırdı - oyun o anda donurdu.</summary>
        public static void WarmMatch(MapDef map)
        {
            ZombieModels();
            if (map == null) return;
            BossModel(map.BossKey);
            foreach (var s in WarmSounds) Sounds(s);
            var d = Weapons.Get(map.StartWeapon);
            foreach (var kind in new[] { "Fire", "Fire3p", "MagOut", "MagIn", "Bolt" })
                if (WeaponSound(d, kind) == null) Sounds("Weapons/_Common/" + kind);
        }

        static readonly string[] WarmSounds =
        {
            "Zombies/Groan", "Zombies/Sprint", "Zombies/Attack", "Zombies/Hurt", "Zombies/Death", "Zombies/BodyFall", "Zombies/Flesh", "Zombies/Gore",
            "Zombies/Footstep", "Zombies/Crawl", "FX/Impact", "FX/Ricochet", "FX/Shell", "FX/Explosion", "FX/Electric", "World/WoodBreak", "World/WoodHammer",
        };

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
            var s = WeaponSet(d, kind);
            return s.Length == 0 ? null : s[Random.Range(0, s.Length)];
        }

        // tapılmış dəst yadda qalır: hər atəşdə 4 yol sətri yığılırdı
        static readonly Dictionary<(int id, string kind), AudioClip[]> _weaponSets = new Dictionary<(int id, string kind), AudioClip[]>();
        static AudioClip[] WeaponSet(WeaponDef d, string kind)
        {
            if (d == null) return System.Array.Empty<AudioClip>();
            if (_weaponSets.TryGetValue((d.Id, kind), out var s)) return s;
            s = Sounds($"Weapons/{d.Key}/{kind}");
            if (s.Length == 0) s = Sounds($"Weapons/_{d.SoundAs}/{kind}");
            if (s.Length == 0 && kind == "Fire3p") s = WeaponSet(d, "Fire");
            _weaponSets[(d.Id, kind)] = s;
            return s;
        }

        public static AudioClip RandomSound(string folder)
        {
            var s = Sounds(folder);
            return s.Length == 0 ? null : s[Random.Range(0, s.Length)];
        }
    }
}
