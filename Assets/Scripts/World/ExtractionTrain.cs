// Baku Quarantine - "Son Qatar" (28 May xəritəsi): evakuasiya başlayanda qatar uzaqdan gəlib perronda dayanır.
// Hər peer eyni server vaxtından hesablayır (şəbəkə obyekti lazım deyil). Qələbədən sonra perronda qalır.
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class ExtractionTrain : MonoBehaviour
    {
        public Transform StartPoint, StopPoint;
        /// <summary>Evakuasiya vaxtının bu hissəsində perrona çatır (qalan vaxt minmək üçündür).</summary>
        public float ArriveFraction = 0.7f;

        Renderer[] _rends;
        Light[] _lights;
        AudioSource _audio;
        bool _shown = true, _fallbackSound;

        void Awake()
        {
            _rends = GetComponentsInChildren<Renderer>(true);
            _lights = GetComponentsInChildren<Light>(true);
            Show(false);
        }

        void Show(bool on)
        {
            if (_shown == on) return;
            _shown = on;
            foreach (var r in _rends) if (r) r.enabled = on;
            foreach (var l in _lights) if (l) l.enabled = on;
            if (on && _audio == null)
            {
                _audio = gameObject.AddComponent<AudioSource>();
                var clip = ArtLibrary.RandomSound("FX/Train");
                _fallbackSound = clip == null;
                _audio.clip = clip != null ? clip : ProcAudio.Generator();
                _audio.loop = true; _audio.spatialBlend = 1f; _audio.rolloffMode = AudioRolloffMode.Linear; _audio.maxDistance = 120f;
            }
            if (_audio != null) { if (on) { _audio.volume = 0.9f * GameSettings.SfxVolume; _audio.Play(); } else _audio.Stop(); }
        }

        void Update()
        {
            var gs = GameStateManager.Instance;
            if (gs == null || StartPoint == null || StopPoint == null) { Show(false); return; }
            bool extraction = gs.State.Value == GameState.Extraction;
            bool won = gs.State.Value == GameState.MatchEnded && gs.Result.Value == MatchResult.Victory;
            if (!extraction && !won) { Show(false); return; }
            Show(true);
            float t = 1f;
            if (extraction && gs.NetworkManager != null)
            {
                double left = gs.StateEnd.Value - gs.NetworkManager.ServerTime.Time;
                float elapsed = Mathf.Clamp(GameConfig.ExtractionTime - (float)left, 0f, GameConfig.ExtractionTime);
                t = Mathf.Clamp01(elapsed / (GameConfig.ExtractionTime * ArriveFraction));
            }
            float e = 1f - (1f - t) * (1f - t);                 // sonda əyləc
            transform.position = Vector3.Lerp(StartPoint.position, StopPoint.position, e);
            if (_audio != null) _audio.pitch = (_fallbackSound ? 0.45f : 1f) * Mathf.Lerp(1.15f, 0.7f, e);
            if (extraction && t > 0.45f) Brake(t);
        }

        // əyləc: təkərlərin altından qığılcım, dayananda buxar
        float _fxAt; bool _stopped;
        void Brake(float t)
        {
            var way = (StopPoint.position - StartPoint.position).normalized; var side = Vector3.Cross(Vector3.up, way);
            if (t >= 1f)
            {
                if (_stopped) return; _stopped = true;
                for (int i = 0; i < 8; i++) { var s = transform.position + way * Random.Range(-8f, 8f) + side * (i % 2 == 0 ? 1.4f : -1.4f) + Vector3.up * 0.3f; if (HitFx.Near(s, 40f)) HitFx.Steam(s, 1.1f, 0.6f, 0.34f); }
                return;
            }
            _stopped = false; if (Time.time < _fxAt) return; _fxAt = Time.time + (PerfTiers.Level == 0 ? 0.14f : 0.06f);
            var p = transform.position + way * Random.Range(-8f, 8f) + side * (Random.value < 0.5f ? 1.2f : -1.2f) + Vector3.up * 0.15f; if (HitFx.Near(p, 45f)) HitFx.Shower(p, -way * 0.4f + Vector3.up * 0.5f + side * Random.Range(-0.4f, 0.4f), 10f, 7f, new Color(1f, 0.74f, 0.4f));
        }
    }
}
