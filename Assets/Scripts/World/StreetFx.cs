// Karantin Azərbaycan - küçənin sakit effektləri: quyu qapağından və hamamın günbəzindən buxar, xarab lampadan arabir tökülən qığılcım,
// tullanıb enəndə və qaçanda ayaq altından toz, raund dəyişəndə külək. Hamısı HitFx-in ümumi sistemlərinə hissəcik verir, məsafə və sayla
// məhduddur; öz obyekti, işığı və ya materialı yoxdur. AirFx əlavə edir (yalnız xəritədə).
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Player;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class StreetFx : MonoBehaviour
    {
        struct Vent { public Vector3 P; public float Size, Rise, Alpha, Every, Range, At; }
        struct Lamp { public Vector3 P; public float Seed, At; public bool Off; }
        Vent[] _vents = new Vent[0]; Lamp[] _lamps = new Lamp[0];
        float _gustEnd = -1f, _gustAt;
        /// <summary>1 - adi, raund dəyişəndə bir neçə saniyə daha çox (AirFx qor və kül sayını buna vurur).</summary>
        public static float Gale { get; private set; } = 1f;
        public int VentCount => _vents.Length;

        void Start()
        {
            var v = new List<Vent>();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                string n = r.name; var b = r.bounds; var top = new Vector3(b.center.x, b.max.y, b.center.z);
                if (n.StartsWith("Prop_water_manhole", System.StringComparison.Ordinal)) v.Add(new Vent { P = top + Vector3.up * 0.05f, Size = 0.75f, Rise = 0.55f, Alpha = 0.17f, Every = 0.42f, Range = 22f });
                else if (n.StartsWith("Hamam_Domes", System.StringComparison.Ordinal)) v.Add(new Vent { P = top, Size = 2.4f, Rise = 0.8f, Alpha = 0.20f, Every = 0.7f, Range = 48f });
            }
            _vents = v.ToArray();
            var l = new List<Lamp>();
            foreach (var f in FindObjectsByType<LightFlicker>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (f.Kind == LightFlicker.Mode.BrokenLamp && f.Seed > 0f) l.Add(new Lamp { P = f.transform.position, Seed = f.Seed });
            _lamps = l.ToArray(); GameEvents.OnRoundStarted += OnRound;
        }
        void OnDestroy() { GameEvents.OnRoundStarted -= OnRound; Gale = 1f; }
        void OnRound(int r) { _gustEnd = Time.time + 4.5f; }

        void Update()
        {
            float t = Time.time; var cam = HitFx.Cam; if (cam == null) return; int lv = PerfTiers.Level;
            for (int i = 0; i < _vents.Length; i++)
            {
                ref var v = ref _vents[i]; if (t < v.At) continue;
                v.At = t + v.Every * (lv == 0 ? 2.4f : lv == 1 ? 1.4f : 1f) * Random.Range(0.8f, 1.2f); if (HitFx.Near(v.P, v.Range)) HitFx.Steam(v.P, v.Size, v.Rise, v.Alpha);
            }
            // xarab lampa sönən anda (LightFlicker və halo ilə eyni naxış) arabir qığılcım tökür
            if (SkyFx.Power > 0.5f)
                for (int i = 0; i < _lamps.Length; i++)
                {
                    ref var l = ref _lamps[i]; bool off = LightFlicker.Pattern(Time.timeSinceLevelLoad, l.Seed) < 0.1f; bool now = off && !l.Off; l.Off = off;
                    if (!now || t < l.At || !HitFx.Near(l.P, 20f)) continue;
                    l.At = t + Random.Range(1.6f, 5f); HitFx.Shower(l.P + Vector3.down * 0.1f, Vector3.down * 0.25f + Random.insideUnitSphere * 0.4f, 11f, 2.4f, new Color(1f, 0.78f, 0.46f));
                }
            Gale = Mathf.MoveTowards(Gale, t < _gustEnd ? (lv == 0 ? 1.8f : 3.2f) : 1f, Time.deltaTime * 1.6f);
            if (t < _gustEnd && lv > 0 && t >= _gustAt)
            {
                // raund başladı: külək toz sürükləyir
                _gustAt = t + (lv == 1 ? 0.45f : 0.24f); var f = cam.forward; f.y = 0f; var q = cam.position + f.normalized * Random.Range(4f, 13f) + new Vector3(Random.Range(-6f, 6f), 0f, Random.Range(-6f, 6f)) - StreetLife.WindDir * 2f;
                if (Physics.Raycast(q, Vector3.down, out var h, 4f, Layers.EnvMask, QueryTriggerInteraction.Ignore) && (h.point - cam.position).sqrMagnitude > 9f) HitFx.Gust(h.point + Vector3.up * 0.35f, StreetLife.WindDir * Random.Range(1.6f, 3f), Random.Range(1.2f, 2.2f), 0.15f);
            }
            Feet(Time.deltaTime);
        }

        // ================================================================ ayaq altından toz
        PlayerMotor _motor; PlayerHealth _me; float _air, _run; Vector3 _was;
        readonly Dictionary<PlayerHealth, Vector3> _mates = new Dictionary<PlayerHealth, Vector3>(); float _matesAt;
        void Feet(float dt)
        {
            var me = PlayerHealth.Local; if (me != _me) { _me = me; _motor = me != null ? me.GetComponent<PlayerMotor>() : null; _air = 0f; if (me != null) _was = me.transform.position; }
            if (_motor != null && dt > 0f)
            {
                var p = _me.transform.position; float go = (p - _was).magnitude; _was = p;
                if (!_motor.IsGrounded) _air += dt;
                else
                {
                    if (_air > 0.35f && go < 3f) HitFx.Step(p, Mathf.Lerp(0.55f, 1.25f, Mathf.InverseLerp(0.35f, 1.1f, _air)));
                    _air = 0f;
                    if (_motor.IsSprinting) { _run += go; if (_run > 2.2f) { _run = 0f; HitFx.Step(p - _me.transform.forward * 0.25f, 0.3f); } }
                }
            }
            // yoldaşların qaçışı: saniyədə bir neçə dəfə yoxlanır
            if (Time.time < _matesAt) return; float step = Time.time - _matesAt + 0.3f; _matesAt = Time.time + 0.3f;
            for (int i = 0; i < PlayerHealth.All.Count; i++)
            {
                var h = PlayerHealth.All[i]; if (h == null || h == _me) continue;
                var p = h.transform.position; bool known = _mates.TryGetValue(h, out var old); _mates[h] = p; if (!known) continue;
                float v = new Vector2(p.x - old.x, p.z - old.z).magnitude / Mathf.Max(0.05f, step); if (v > GameConfig.WalkSpeed * 1.15f && v < 15f && HitFx.Near(p, 25f)) HitFx.Step(p, 0.35f);
            }
        }
    }
}
