// Baku Quarantine - "Son Qatar" (28 May xəritəsi): evakuasiya başlayanda qatar uzaqdan gəlib perronda dayanır.
// Hər peer eyni server vaxtından hesablayır (şəbəkə obyekti lazım deyil). Qələbədən sonra perronda qalır.
using BakuQuarantine.Core;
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
        }
    }
}
