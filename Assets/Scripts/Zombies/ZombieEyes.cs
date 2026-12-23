// Karantin Azərbaycan - zombilərin yanan gözləri (BO2-nin əsas əlaməti): qaranlıqda uzaqdan yalnız sarı-narıncı gözlər görünür, öləndə sönür.
// Bütün gözlər bir hissəcik sistemindədir (bir çəkiliş): hər kadrda ZombieAI.Active üzrə yerləri yenilənir, ayrıca obyekt və işıq yoxdur.
using BakuQuarantine.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace BakuQuarantine.Zombies
{
    [DefaultExecutionOrder(200)]                 // animasiyadan və ZombieVisual-dan sonra
    public sealed class ZombieEyes : MonoBehaviour
    {
        const int Max = 160;
        ParticleSystem _ps; readonly ParticleSystem.Particle[] _buf = new ParticleSystem.Particle[Max];
        static readonly Color Core = new Color(1f, 0.92f, 0.62f), Halo = new Color(1f, 0.52f, 0.10f);

        void Start()
        {
            var src = Resources.Load<Material>("FX/M_FireAdd"); if (src == null) { enabled = false; return; }
            var go = new GameObject("ZombieEyes"); go.transform.SetParent(transform, false);
            _ps = go.AddComponent<ParticleSystem>(); _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = _ps.main; m.loop = true; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = Max; m.startSpeed = 0f; m.startLifetime = 1000f; m.simulationSpeed = 0f;
            var e = _ps.emission; e.enabled = false; var s = _ps.shape; s.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Billboard; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.minParticleSize = 0f; r.maxParticleSize = 0.5f;
            var mat = new Material(src) { name = "ZombieEyes" }; mat.SetTexture("_BaseMap", HitFx.GlowTex); mat.SetColor("_BaseColor", new Color(2.4f, 2.4f, 2.4f, 1f)); r.sharedMaterial = mat;
            _ps.Play();
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (_ps == null || cam == null) return;
            var cp = cam.transform.position; int n = 0;
            foreach (var z in ZombieAI.Active)
            {
                if (z == null || z.IsDead || n > Max - 4) continue;
                var v = z.Visual; if (v == null || !v.TryEyes(out var a, out var b, out var fwd)) continue;
                var to = cp - a; float d = to.magnitude; if (d > 70f || d < 0.05f) continue;
                float face = Mathf.Clamp01((Vector3.Dot(fwd, to / d) + 0.10f) * 2.2f); if (face <= 0f) continue;      // arxadan baxanda parıltı başın kənarından görünməsin
                float core = Mathf.Clamp(d * 0.0024f, 0.026f, 0.10f);
                bool cold = z.Special.Value == ZombieAI.SpecialGhost || z.Special.Value == ZombieAI.SpecialVolt;
                var hc = cold ? new Color(0.25f, 0.62f, 1f) : Halo; var cc = cold ? new Color(0.75f, 0.92f, 1f) : Core;
                var push = to / d * 0.012f;
                Put(ref n, a + push, core * 4.2f, hc, face * 0.55f); Put(ref n, b + push, core * 4.2f, hc, face * 0.55f);
                Put(ref n, a + push, core, cc, face); Put(ref n, b + push, core, cc, face);
            }
            _ps.SetParticles(_buf, n);
        }

        void Put(ref int n, Vector3 p, float size, Color c, float a)
        {
            c.a = a;
            _buf[n++] = new ParticleSystem.Particle { position = p, startSize = size, startColor = c, startLifetime = 1000f, remainingLifetime = 500f, velocity = Vector3.zero };
        }
    }
}
