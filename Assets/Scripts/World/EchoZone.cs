// Karantin Azərbaycan - məkanın əks-sədası: dinləyicinin ətrafına şüalar atılır (tavan varmı, divarlar nə qədər yaxındır) və bir reverb zonası
// ona uyğunlaşır: dar küçədə qısa və sıx, meydanda uzaq və zəif, otaqda boğuq, metroda uzun. Musiqi, elan və menyu səslərinə düşmür
// (AudioDirector və ProcAudio._ui mənbələrində reverbZoneMix = 0). Aşağı səviyyədə söndürülür.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class EchoZone : MonoBehaviour
    {
        AudioReverbZone _z; Transform _cam; float _at; int _ray;
        readonly float[] _wall = new float[8]; float _roof = 30f;
        // room, roomHF (mB), decay (s), decayHF, reflections (mB), refDelay (s), reverb (mB), revDelay (s)
        static readonly float[] Room = { -900f, -1500f, 0.9f, 0.6f, -700f, 0.006f, -400f, 0.012f }, Alley = { -1000f, -900f, 1.5f, 0.75f, -900f, 0.018f, -500f, 0.032f },
                                Square = { -1300f, -1400f, 2.7f, 0.6f, -2200f, 0.09f, -900f, 0.1f }, Metro = { -700f, -900f, 3.6f, 0.6f, -900f, 0.03f, -100f, 0.045f };
        readonly float[] _p = new float[8];
        /// <summary>Ölçülmüş məkan (test və ayar üçün): 0 otaq, 1 dar küçə, 2 meydan, 3 metro.</summary>
        public int Kind { get; private set; }

        void Start()
        {
            var go = new GameObject("Echo"); go.transform.SetParent(transform, false); _z = go.AddComponent<AudioReverbZone>(); _z.reverbPreset = AudioReverbPreset.User; _z.minDistance = 40f; _z.maxDistance = 60f;
            for (int i = 0; i < 8; i++) { _p[i] = Alley[i]; _wall[i] = 6f; } Apply();
        }

        void LateUpdate()
        {
            if (_cam == null) { var c = Camera.main; if (c == null) return; _cam = c.transform; }
            bool on = PerfTiers.Level > 0; if (_z.enabled != on) _z.enabled = on; if (!on) return;
            _z.transform.position = _cam.position; if (Time.time < _at) return; _at = Time.time + 0.06f;
            // hər dəfə bir şüa: yarım saniyəyə tam mənzərə
            var p = _cam.position; _ray = (_ray + 1) % 9;
            if (_ray == 8) _roof = Physics.Raycast(p, Vector3.up, out var u, 30f, Layers.EnvMask, QueryTriggerInteraction.Ignore) ? u.distance : 30f;
            else { float a = _ray * Mathf.PI / 4f; _wall[_ray] = Physics.Raycast(p, new Vector3(Mathf.Cos(a), 0.12f, Mathf.Sin(a)), out var w, 40f, Layers.EnvMask, QueryTriggerInteraction.Ignore) ? w.distance : 40f; }
            float sum = 0f; foreach (var d in _wall) sum += d; float mean = sum / 8f; Kind = _roof < 9f ? (p.y < -0.8f || mean > 9f ? 3 : 0) : mean < 10f ? 1 : 2;
            float open = Mathf.InverseLerp(5f, 18f, mean); for (int i = 0; i < 8; i++) { float want = Kind == 0 ? Room[i] : Kind == 3 ? Metro[i] : Mathf.Lerp(Alley[i], Square[i], open); _p[i] = Mathf.Lerp(_p[i], want, 0.12f); }
            Apply();
        }

        void Apply()
        {
            _z.room = (int)_p[0]; _z.roomHF = (int)_p[1]; _z.decayTime = _p[2]; _z.decayHFRatio = _p[3]; _z.reflections = (int)_p[4]; _z.reflectionsDelay = _p[5]; _z.reverb = (int)_p[6]; _z.reverbDelay = _p[7];
        }
    }
}
