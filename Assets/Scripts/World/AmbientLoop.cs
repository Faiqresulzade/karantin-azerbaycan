// Karantin Azərbaycan - yerə bağlı dövrlü səs (od çəlləyi və s.): Resources/Audio/<Key> qovluğundan təsadüfi klip,
// 3D, uzaqda susur. Fayl yoxdursa heç nə etmir.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class AmbientLoop : MonoBehaviour
    {
        public string Key = "World/Fire";
        public float Volume = 0.5f, MaxDistance = 14f;
        AudioSource _src;

        void Start()
        {
            var clip = ArtLibrary.RandomSound(Key);
            if (clip == null) { enabled = false; return; }
            _src = gameObject.AddComponent<AudioSource>();
            _src.clip = clip; _src.loop = true; _src.spatialBlend = 1f;
            _src.rolloffMode = AudioRolloffMode.Linear; _src.minDistance = 1.5f; _src.maxDistance = MaxDistance;
            _src.dopplerLevel = 0f; _src.pitch = Random.Range(0.92f, 1.08f);
            _src.volume = Volume * GameSettings.SfxVolume;
            _src.time = Random.Range(0f, Mathf.Max(0f, clip.length - 0.1f));      // çəlləklər eyni anda başlamasın
            _src.Play();
            GameSettings.OnChanged += Apply;
        }

        void Apply() { if (_src) _src.volume = Volume * GameSettings.SfxVolume; }
        void OnDestroy() => GameSettings.OnChanged -= Apply;
    }
}
