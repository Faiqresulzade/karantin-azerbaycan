// Baku Quarantine - narın yağış: kameranı izləyən hissəcik sistemi (uzanan cizgilər). Keyfiyyətə görə sıxlıq:
// Low - söndürülür, Medium - az, High/Ultra - tam. Səhnə qurulanda (ProjectSetup.SetupAtmosphere) Material verilir.
using UnityEngine;
using UnityEngine.Rendering;

namespace BakuQuarantine.World
{
    public class RainFx : MonoBehaviour
    {
        public Material Material;
        public float Rate = 900f;
        /// <summary>Damaltı yerlər (dünya X, Z): kamera içəridə olanda yağış çəkilmir. Səhnə qurulanda verilir (xəritə JSON-u, "dry").</summary>
        public Rect[] Dry = new Rect[0];

        ParticleSystem _ps;
        Transform _cam;
        int _quality = -1;
        ParticleSystemRenderer _rend;

        void Start()
        {
            if (Material == null) { enabled = false; return; }
            var go = new GameObject("RainParticles");
            go.transform.SetParent(transform, false);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.loop = true; main.playOnAwake = true; main.prewarm = true; main.duration = 2f;
            main.startLifetime = 1.1f; main.startSpeed = new ParticleSystem.MinMaxCurve(13f, 16f);
            main.startSize3D = true;
            main.startSizeX = 0.025f; main.startSizeY = new ParticleSystem.MinMaxCurve(0.5f, 0.8f); main.startSizeZ = 1f;
            main.maxParticles = 1100;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.2f;
            var sh = _ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(26f, 1f, 26f);
            sh.rotation = new Vector3(90f, 0, 0);                     // qutunun "irəli" oxu aşağı baxsın
            var vel = _ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.8f, -0.4f); vel.y = new ParticleSystem.MinMaxCurve(-1f, -1f); vel.z = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
            var col = _ps.collision; col.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            _rend = r; r.sharedMaterial = Material;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.035f; r.lengthScale = 1f;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            ApplyQuality();
            _ps.Play();
        }

        void ApplyQuality()
        {
            _quality = QualitySettings.GetQualityLevel();
            var em = _ps.emission;
            float k = BakuQuarantine.Core.PerfTiers.Current.Rain;
            em.rateOverTime = Rate * k;
            _ps.gameObject.SetActive(k > 0f);
        }

        void LateUpdate()
        {
            if (_ps == null) return;
            if (QualitySettings.GetQualityLevel() != _quality) ApplyQuality();
            if (_cam == null) { var c = Camera.main; if (c == null) return; _cam = c.transform; }
            // kameranın bir az qabağında və yuxarısında (baxdığı yerə daha çox yağsın)
            var p = _cam.position; bool dry = p.y < -0.8f;                     // yeraltı
            for (int i = 0; i < Dry.Length && !dry; i++) dry = Dry[i].Contains(new Vector2(p.x, p.z));
            if (_rend.enabled == dry) _rend.enabled = !dry;
            var f = _cam.forward; f.y = 0;
            _ps.transform.position = _cam.position + f.normalized * 6f + Vector3.up * 9f;
        }
    }
}
