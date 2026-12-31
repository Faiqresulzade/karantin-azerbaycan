// Baku Quarantine - işıq büdcəsi: xəritədə ~100-120 küçə lampası var, hamısı realtime nöqtə işığıdır. Mobil GPU-da hər
// görünən işıq hər pikseldə hesablanır, ona görə eyni anda yalnız kameraya ən yaxın N lampa yanır (PerfTiers.Lights:
// Low 2 ... Ultra 8), qalanları yalnız halo ilə görünür (SoftFx). Keçid yumşaqdır (0.35 s), sıçrayış görünmür.
// Ultra-da ən yaxın lampa kölgə salır (PerfTiers.LampShadows). Oyun işıqları (perk, qutu, silah divarı) idarə olunmur.
using System.Collections.Generic;
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class LightBudget : MonoBehaviour
    {
        // qatar faraları və helikopter projektoru öz skriptləri ilə yandırılıb-söndürülür - onlara toxunmuruq
        static readonly string[] Managed = { "LampLight_", "LampFlicker_", "FireLight", "ZoneLight_", "BeaconLight", "FlareLight" };

        struct Entry
        {
            public Light L; public LightFlicker F; public Transform T; public GameObject G; public float Base; public float Cur; public bool Want;
            public float Weight; public float Range; public bool Shadow; public bool Lamp;      // Lamp: küçə elektriki (işıqlar sönən raundda SkyFx.Power ilə sönür)
        }

        Entry[] _e = new Entry[0];
        int[] _best = new int[16];
        float[] _bestScore = new float[16];
        float _nextPick;
        static float _power = 1f;
        Transform _cam;

        public static int Count { get; private set; }
        public static int Lit { get; private set; }

        void Start()
        {
            var list = new List<Entry>();
            // söndürülmüş qruplar da (güc işıqları, evakuasiya) - aktivləşəndə büdcəyə qoşulurlar
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
            {
                if (l.type == LightType.Directional || !l.enabled) continue;
                if (l.bakingOutput.isBaked && l.bakingOutput.lightmapBakeType == LightmapBakeType.Baked) continue;   // lightmap-dədir, büdcə tutmasın
                string n = l.name;
                bool match = false;
                foreach (var p in Managed) if (n.StartsWith(p)) { match = true; break; }
                if (!match) continue;
                var f = l.GetComponent<LightFlicker>();
                list.Add(new Entry
                {
                    L = l, F = f, Base = f != null ? f.BaseIntensity : l.intensity, Cur = 1f, Want = true,
                    // böyük səhnə işıqları (projektor, yanğın) uzaqdan da seçilsin
                    Weight = n.StartsWith("BeaconLight") || n.StartsWith("FlareLight") ? 0.6f
                           : n.StartsWith("FireLight") ? 0.8f : 1f,
                    T = l.transform, G = l.gameObject, Range = l.range, Lamp = n.StartsWith("LampLight_") || n.StartsWith("LampFlicker_"),
                });
                l.shadows = LightShadows.None;
            }
            _e = list.ToArray();
            Count = _e.Length;
            _nextPick = 0f;
            Pick();
            for (int i = 0; i < _e.Length; i++) { _e[i].Cur = _e[i].Want ? 1f : 0f; Apply(ref _e[i]); }
        }

        void Pick()
        {
            var c = Camera.main;                                  // menyu önizləməsi -> oyunçu kamerası (keşləmirik)
            if (c == null) return;
            _cam = c.transform;
            var t = PerfTiers.Current;
            int n = Mathf.Clamp(Mathf.Min(t.Lights, HeatGuard.MaxLights), 0, _best.Length);
            var cp = _cam.position; var cf = _cam.forward;
            int have = 0;
            for (int i = 0; i < _e.Length; i++)
            {
                _e[i].Want = false;
                if (_e[i].L == null || !_e[i].G.activeInHierarchy) continue;      // qrupu söndürülüb (məs. güc yoxdur)
                var d = _e[i].T.position - cp;
                float dist = d.magnitude;
                // arxada qalan və işığı kameraya çatmayan lampalar daha az vacibdir
                float behind = Vector3.Dot(d, cf) < 0f && dist > _e[i].Range ? _e[i].Range : 0f;
                float score = (dist + behind) * _e[i].Weight;
                if (have < n) { Insert(i, score, have); have++; }
                else if (n > 0 && score < _bestScore[n - 1]) Insert(i, score, n - 1);
            }
            int shadows = t.LampShadows;
            for (int k = 0; k < have; k++)
            {
                _e[_best[k]].Want = true;
                bool sh = k < shadows;
                if (_e[_best[k]].Shadow != sh) { _e[_best[k]].Shadow = sh; _e[_best[k]].L.shadows = sh ? LightShadows.Soft : LightShadows.None; }
            }
            for (int i = 0; i < _e.Length; i++)
                if (!_e[i].Want && _e[i].Shadow) { _e[i].Shadow = false; _e[i].L.shadows = LightShadows.None; }
        }

        void Insert(int idx, float score, int last)
        {
            int k = last;
            while (k > 0 && _bestScore[k - 1] > score) { _best[k] = _best[k - 1]; _bestScore[k] = _bestScore[k - 1]; k--; }
            _best[k] = idx; _bestScore[k] = score;
        }

        void Update()
        {
            if (Time.unscaledTime >= _nextPick) { _nextPick = Time.unscaledTime + 0.25f; Pick(); }
            float power = SkyFx.Power; bool powered = Mathf.Abs(power - _power) > 0.01f || power != _power && (power <= 0f || power >= 1f); if (powered) _power = power;      // xırda addımlar itməsin: lampa yarıyanıq qalırdı
            float step = Time.unscaledDeltaTime / 0.35f;
            int lit = 0;
            for (int i = 0; i < _e.Length; i++)
            {
                ref var e = ref _e[i];
                if (e.L == null) continue;
                float target = e.Want ? 1f : 0f;
                if (e.Cur != target) { e.Cur = Mathf.MoveTowards(e.Cur, target, step); Apply(ref e); }
                else if (powered && e.Lamp) Apply(ref e);
                if (e.Cur > 0f) lit++;
            }
            Lit = lit;
        }

        static void Apply(ref Entry e)
        {
            if (e.L == null) return;
            float k = e.Lamp ? e.Cur * _power : e.Cur; bool on = k > 0.001f;
            if (e.L.enabled != on) e.L.enabled = on;
            if (e.F != null) e.F.Scale = k;                 // yanıb-sönən işıq intensivliyi özü yazır
            else e.L.intensity = e.Base * k;
        }
    }
}
