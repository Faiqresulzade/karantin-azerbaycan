// Baku Quarantine - interaktiv nöqtələrin baza sinfi (divardan silah, içki maşını, sandıq, gücləndirici,
// qapı, barrikada, generator). Hər peer eyni ID-ləri ada görə sıralamaqla alır; oyunçu ID-ni server-ə göndərir,
// server yoxlayıb ServerUse çağırır. Prompt yerli oyunçu üçün ekranda göstərilən mətndir ("" = heç nə).
using System.Collections.Generic;
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using UnityEngine;

namespace BakuQuarantine.World
{
    public struct InteractContext
    {
        public PlayerHealth Health;
        public PlayerStats Stats;
        public WeaponSystem Weapons;
        public GameStateManager Game;
        public WorldState World;
        public bool Solo;
        public ulong ClientId => Health != null ? Health.OwnerClientId : ulong.MaxValue;
        public int Points => Stats != null ? Stats.Points.Value : 0;
        public int PerkMask => Health != null ? Health.PerkMask.Value : 0;

        public static InteractContext For(PlayerHealth h) => new InteractContext
        {
            Health = h,
            Stats = h != null ? h.GetComponent<PlayerStats>() : null,
            Weapons = h != null ? h.GetComponent<WeaponSystem>() : null,
            Game = GameStateManager.Instance,
            World = WorldState.Instance,
            Solo = PlayerHealth.All.Count <= 1,
        };
    }

    public abstract class Interactable : MonoBehaviour
    {
        public int Cost;
        [System.NonSerialized] public int Id = -1;

        /// <summary>Saxlayaraq istifadə (generator).</summary>
        public virtual bool HoldToUse => false;
        public virtual float HoldTime => 1.2f;
        /// <summary>Saxladıqca təkrar istifadə (barrikada bərpası).</summary>
        public virtual bool Repeating => false;
        public virtual float RepeatInterval(InteractContext c) => 0.6f;
        public virtual float Range => GameConfig.InteractRange;
        /// <summary>Oyunçudan obyektə məsafənin kvadratı. Uzun maneələr (qapı/dağıntı) ən yaxın kənardan ölçür.</summary>
        public virtual float DistSq(Vector3 pos) => (transform.position - pos).sqrMagnitude;
        /// <summary>Alış səsi/nəticəsi göstərilməsin (barrikada).</summary>
        public virtual bool Silent => false;
        /// <summary>İstifadə zamanı silah endirilsin (barrikada bərpası).</summary>
        public virtual bool LowersWeapon => false;

        public abstract string Prompt(InteractContext c);
        public abstract bool ServerUse(InteractContext c);

        // ---------------------------------------------------------------- boss kilidi (Qala Keşikçisi)
        /// <summary>Boss bu obyekti kilidləyə bilər (içki maşını, sandıq, gücləndirici).</summary>
        public virtual bool Lockable => false;
        /// <summary>Boss hazırda bunu hədəf seçə bilər (məs. enerjisi olan maşın, sandığın olduğu yer).</summary>
        public virtual bool BossTargetable(WorldState w) => Lockable;
        public bool IsLocked => Id >= 0 && WorldState.Instance != null && WorldState.Instance.IsLocked(Id);

        /// <summary>Ekran təklifi: kilidlidirsə "Kilidi aç [2000]", əks halda obyektin öz təklifi.</summary>
        public string PromptFor(InteractContext c) => IsLocked ? Price(Loc.Get("unlock"), GameConfig.BossUnlockCost) : Prompt(c);

        /// <summary>Server: kilidlidirsə açır (2000 xal), əks halda obyektin öz istifadəsi.</summary>
        public bool UseFor(InteractContext c)
        {
            if (IsLocked) return c.World != null && c.World.ServerUnlock(this, c.Stats);
            return ServerUse(c);
        }

        // ---------------------------------------------------------------- reyestr
        static List<Interactable> _all;
        static int _sceneHandle = -1, _checkedFrame = -1;

        static bool AnyDestroyed()
        {
            // hər kadr bütün siyahını yoxlamaq (LINQ + Unity null müqayisəsi) bahadır - saniyədə bir dəfə kifayətdir
            if (Time.frameCount - _checkedFrame < 60 && _checkedFrame >= 0) return false;
            _checkedFrame = Time.frameCount;
            for (int i = 0; i < _all.Count; i++) if (_all[i] == null) return true;
            return false;
        }

        public static List<Interactable> All
        {
            get
            {
                int h = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
                if (_all == null || _sceneHandle != h || AnyDestroyed())
                {
                    _sceneHandle = h;
                    _all = FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                        .OrderBy(i => i.name, System.StringComparer.Ordinal).ToList();
                    for (int i = 0; i < _all.Count; i++) _all[i].Id = i;
                }
                return _all;
            }
        }

        public static Interactable ById(int id) => (id >= 0 && id < All.Count) ? All[id] : null;

        /// <summary>Ən yaxın interaktiv (təklif mətni boş olmayan).</summary>
        public static Interactable Nearest(Vector3 pos, InteractContext c) => Nearest(pos, c, out _);

        /// <summary>Ən yaxın interaktiv və onun təklif mətni. Mətn (sətir yaradır) yalnız məsafəyə görə ən yaxın
        /// namizədlər üçün hesablanır - əvvəl radiusdakı hər obyekt üçün hər kadr hesablanırdı.</summary>
        public static Interactable Nearest(Vector3 pos, InteractContext c, out string prompt)
        {
            prompt = "";
            var all = All;
            float floor = -1f;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                Interactable best = null; float bd = float.MaxValue;
                for (int k = 0; k < all.Count; k++)
                {
                    var i = all[k];
                    if (i == null || !i.isActiveAndEnabled) continue;
                    float d = i.DistSq(pos);
                    if (d <= floor || d >= bd) continue;
                    float r = i.Range;
                    if (d > r * r) continue;
                    bd = d; best = i;
                }
                if (best == null) return null;
                var p = best.PromptFor(c);
                if (!string.IsNullOrEmpty(p)) { prompt = p; return best; }
                floor = bd;                                      // təklifi yoxdur - növbəti yaxına bax
            }
            return null;
        }

        protected static string Price(string label, int cost) => $"{label} [{(PlayerStats.Local != null ? PlayerStats.Local.CostNow(cost) : cost)}]";
    }
}
