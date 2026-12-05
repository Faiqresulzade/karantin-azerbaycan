// Baku Quarantine - yanıb-sönən işıq: xarab küçə lampaları (qəfil sönmə) və od (yumşaq titrəmə).
// Xarab lampa deterministikdir (Seed > 0): eyni funksiya SoftFx şeyderində lampanın halosunu da söndürür, ona görə
// işıq və halo sinxrondur. Scale - LightBudget-in sönmə/yanma keçidi (0..1).
using UnityEngine;

namespace BakuQuarantine.Core
{
    [RequireComponent(typeof(Light))]
    public class LightFlicker : MonoBehaviour
    {
        public enum Mode { BrokenLamp, Fire }
        public Mode Kind = Mode.BrokenLamp;
        public float BaseIntensity = 3f;
        public float Seed;                  // > 0: deterministik naxış (SeedFor(marker adı)); 0: təsadüfi
        public Renderer Emissive;           // varsa, lampa başlığı da sönür
        [System.NonSerialized] public float Scale = 1f;

        Light _l;
        float _next, _target, _seed;
        bool _on = true, _emisOn = true;
        MaterialPropertyBlock _mpb;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        void Awake()
        {
            _l = GetComponent<Light>();
            _seed = Random.value * 100f;
            _target = BaseIntensity;
        }

        void Update()
        {
            if (Kind == Mode.Fire)
            {
                float n = Mathf.PerlinNoise(_seed, Time.time * 6f) * 0.6f + Mathf.PerlinNoise(_seed + 7f, Time.time * 17f) * 0.4f;
                _l.intensity = BaseIntensity * (0.65f + 0.7f * n) * Scale;
                return;
            }
            if (Seed > 0f)
            {
                float k = Pattern(Time.timeSinceLevelLoad, Seed);
                _l.intensity = BaseIntensity * k * Scale;
                SetEmissive(k > 0.5f);
                return;
            }
            if (Time.time >= _next)
            {
                // çox vaxt yanır, arabir qısa seriyalarla sönür
                if (_on) { _on = Random.value > 0.35f; _next = Time.time + (_on ? Random.Range(0.8f, 4f) : Random.Range(0.04f, 0.25f)); }
                else { _on = true; _next = Time.time + Random.Range(0.05f, 0.6f); }
                _target = _on ? BaseIntensity * Random.Range(0.75f, 1.05f) : BaseIntensity * Random.Range(0f, 0.15f);
                SetEmissive(_on);
            }
            _l.intensity = Mathf.Lerp(_l.intensity, _target * Scale, Time.deltaTime * 30f);
        }

        void SetEmissive(bool on)
        {
            if (Emissive == null || on == _emisOn) return;
            _emisOn = on;
            _mpb ??= new MaterialPropertyBlock();
            Emissive.GetPropertyBlock(_mpb);
            _mpb.SetColor(EmissionId, new Color(1f, 0.68f, 0.35f) * (on ? 6f : 0.2f));
            Emissive.SetPropertyBlock(_mpb);
        }

        // ---------------------------------------------------------------- SoftFx.shader-dəki BqFlicker ilə bit-bit eyni
        static uint Hash(uint x)
        {
            unchecked { x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15; x *= 0x846ca68bu; x ^= x >> 16; return x; }
        }

        static float Hash01(uint x) => (Hash(x) & 0xFFFFFFu) / 16777216f;

        /// <summary>Xarab lampanın parlaqlığı (0.04..1.05) - t: Time.timeSinceLevelLoad (şeyderdə _Time.y).</summary>
        public static float Pattern(float t, float seed)
        {
            unchecked
            {
                uint s = (uint)(seed * 1000f + 0.5f);
                uint w = (uint)Mathf.Floor(t * 0.4f);
                if (Hash01(w * 7919u + s * 13u) < 0.55f) return 1f;
                uint k = (uint)Mathf.Floor(t * 9f);
                if (Hash01(k * 104729u + s * 31u) < 0.32f) return 0.04f;
                return 0.8f + 0.25f * Hash01(k * 1299709u + s);
            }
        }

        /// <summary>Marker adından sabit toxum (0.001..0.997). ProjectSetup.FlickerSeed ilə eynidir.</summary>
        public static float SeedFor(string name)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (char c in name) { h ^= c; h *= 16777619u; }
                return (h % 997u + 1u) / 1000f;
            }
        }
    }
}
