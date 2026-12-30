// Karantin Azərbaycan - havanın özü: uçan qor, yağan kül, yer boyu sürünən duman, odlardan qalxan qığılcım.
// Kameranı izləyən üç hissəcik sistemi, teksturalar koddan (HitFx.Puff). Zəif telefonda say azalır, duman seyrəlir.
// Səthə yaxın duman və kameraya yaxın lövhə yumşaq əriyir (FxParticle şeyderi). Quyu buxarı, lampa qığılcımı, ayaq tozu - StreetFx.
// Damaltında və metroda qor və duman söndürülür (RainFx.Dry), kül qalır. MapRuntime xəritə açılanda əlavə edir.
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace BakuQuarantine.World
{
    public class AirFx : MonoBehaviour
    {
        static readonly float[] EmberRate = { 14f, 26f, 42f, 52f }, AshRate = { 20f, 38f, 64f, 80f };
        static readonly int[] MistCount = { 8, 14, 22, 28 };
        ParticleSystem _ember, _ash, _mist;
        Transform _cam; RainFx _rain; int _tier = -1; float _mistAt, _fireAt, _gale = 1f;
        readonly List<Vector3> _fires = new List<Vector3>();

        void Start()
        {
            var add = Resources.Load<Material>("FX/M_FireAdd"); var alpha = Resources.Load<Material>("FX/M_Smoke");
            if (add == null || alpha == null) { enabled = false; return; }
            _ember = Make("Embers", add, null, 300, new Vector3(26f, 7f, 26f), new Vector2(2.6f, 5.5f), new Vector2(0.014f, 0.040f), new Color(1f, 0.46f, 0.12f), 3f);
            var v = _ember.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(0.2f, 0.9f); v.y = new ParticleSystem.MinMaxCurve(0.25f, 1.1f); v.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            var n = _ember.noise; n.enabled = true; n.strength = 0.7f; n.frequency = 0.45f; n.scrollSpeed = 0.3f; n.quality = ParticleSystemNoiseQuality.Low;
            _ash = Make("Ash", alpha, null, 600, new Vector3(18f, 8f, 18f), new Vector2(4f, 7f), new Vector2(0.012f, 0.036f), new Color(0.62f, 0.58f, 0.54f, 0.8f), 1f);
            v = _ash.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(0.1f, 0.5f); v.y = new ParticleSystem.MinMaxCurve(-0.55f, -0.2f); v.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            n = _ash.noise; n.enabled = true; n.strength = 0.35f; n.frequency = 0.5f; n.quality = ParticleSystemNoiseQuality.Low;
            _mist = Make("Mist", alpha, HitFx.PuffTex, 48, Vector3.zero, Vector2.one, Vector2.one, Color.white, 1f);
            var em = _mist.emission; em.enabled = false;
            var sz = _mist.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.75f, 1f, 1.25f));
            _mist.GetComponent<ParticleSystemRenderer>().maxParticleSize = 1.6f;

            _rain = FindFirstObjectByType<RainFx>();
            foreach (var ps in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                if (ps.name == "Fire" || ps.name.StartsWith("Flame_", System.StringComparison.Ordinal)) AddFire(ps.transform.position);
            gameObject.AddComponent<StreetFx>();
            Apply();
        }

        /// <summary>Bir ocaqda bir neçə alov lövhəsi ola bilər: 0.8 m-dən yaxınlar bir sayılır.</summary>
        void AddFire(Vector3 p) { for (int i = 0; i < _fires.Count; i++) if ((_fires[i] - p).sqrMagnitude < 0.64f) return; _fires.Add(p); }

        ParticleSystem Make(string name, Material src, Texture tex, int max, Vector3 box, Vector2 life, Vector2 size, Color c, float glow)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.loop = true; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = max; m.startSpeed = 0f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y); m.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y); m.startColor = c;
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f); m.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var sh = ps.shape; sh.enabled = box != Vector3.zero; if (sh.enabled) { sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box; }
            var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(glow > 1f ? new Color(1f, 0.55f, 0.35f) : Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(glow > 1f ? 0.55f : 0.9f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Billboard; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            // dumanda kəsişmə və kameraya yaxın lövhə yumşalır; ötürülən src yalnız ehtiyatdır (şeyder yoxdursa)
            var mat = HitFx.FxMat("Air" + name, tex != null ? tex : src.GetTexture("_BaseMap"), false, glow > 1f ? 1f : 0f, Color.white, glow, name == "Mist" ? 1.2f : 0f, name == "Mist" ? 0.8f : 0.1f, name == "Mist" ? 2.4f : 0.2f, 3001); if (mat == null) mat = new Material(src);
            r.sharedMaterial = mat; ps.Play();
            return ps;
        }

        void Apply()
        {
            _tier = PerfTiers.Level; _gale = StreetFx.Gale;
            var e = _ember.emission; e.rateOverTime = EmberRate[_tier] * _gale; e = _ash.emission; e.rateOverTime = AshRate[_tier] * _gale;
        }

        void LateUpdate()
        {
            if (_cam == null) { var c = Camera.main; if (c == null) return; _cam = c.transform; }
            if (PerfTiers.Level != _tier || Mathf.Abs(StreetFx.Gale - _gale) > 0.15f || _gale > 1f && StreetFx.Gale <= 1f) Apply();       // raund dəyişəndə qor və kül güclənir
            var p = _cam.position; var f = _cam.forward; f.y = 0f; f.Normalize();
            _ember.transform.position = p + f * 7f + Vector3.up * 0.5f; _ash.transform.position = p + f * 5f + Vector3.up * 2.5f;
            bool dry = p.y < -0.8f;
            if (!dry && _rain != null) for (int i = 0; i < _rain.Dry.Length && !dry; i++) dry = _rain.Dry[i].Contains(new Vector2(p.x, p.z));
            var em = _ember.emission; if (em.enabled == dry) em.enabled = !dry;
            float t = Time.time;
            if (!dry && t >= _mistAt && PerfTiers.All[_tier].Mist)       // Low: iri şəffaf lövhələr zəif GPU-da ən bahalı effektdir
            {
                _mistAt = t + 9f / MistCount[_tier];
                float a = Random.Range(0f, Mathf.PI * 2f), d = Random.Range(6f, 19f);
                var q = p + f * 5f + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                if (Physics.Raycast(q + Vector3.up * 1.5f, Vector3.down, out var h, 6f, Layers.EnvMask, QueryTriggerInteraction.Ignore) && (h.point - p).sqrMagnitude > 16f)
                {
                    var c = RenderSettings.fogColor * 2.1f; c.a = _tier == 0 ? 0.24f : 0.20f;
                    _mist.Emit(new ParticleSystem.EmitParams { position = h.point + Vector3.up * Random.Range(0.25f, 0.7f), velocity = new Vector3(Random.Range(0.15f, 0.4f), 0.02f, Random.Range(-0.15f, 0.15f)),
                        startSize3D = new Vector3(Random.Range(4.5f, 7f), Random.Range(1.4f, 2.2f), 1f), startLifetime = Random.Range(8f, 11f), startColor = c, rotation = Random.Range(-6f, 6f) }, 1);
                }
            }
            if (t >= _fireAt)
            {
                _fireAt = t + (_tier == 0 ? 0.16f : 0.07f);
                int left = _tier == 0 ? 2 : 5, n = _fires.Count, from = n > 0 ? Random.Range(0, n) : 0;                       // çox ocaq olsa da say sabitdir
                for (int i = 0; i < n && left > 0; i++) { var q = _fires[(from + i) % n]; if ((q - p).sqrMagnitude < 26f * 26f && Random.value < 0.5f) { left--; HitFx.Ember(q + Vector3.up * 0.4f); } }
            }
        }
    }
}
