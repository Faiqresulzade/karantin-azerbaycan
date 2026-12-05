// Baku Quarantine - oyunçu addım səsləri: addım uzunluğuna görə (qaçışda tez-tez, çöməlmədə sakit),
// tullanıb yerə enəndə ağır addım. Öz oyunçu: 2D, sakit; digər oyunçular: 3D (komanda yoldaşı harada qaçır eşidilir).
// Səslər: Resources/Audio/Player/Footstep (CC0, Fantozzi daş), yoxdursa sintez.
using BakuQuarantine.Core;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Player
{
    [RequireComponent(typeof(PlayerMotor))]
    public class PlayerFootsteps : NetworkBehaviour
    {
        PlayerMotor _motor;
        PlayerHealth _health;
        AudioSource _src;
        Vector3 _lastPos;
        float _stride, _airTime, _lastStep;
        bool _wasGrounded = true, _left;
        AudioClip[] _clips;

        void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            _health = GetComponent<PlayerHealth>();
        }

        public override void OnNetworkSpawn()
        {
            _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = false; _src.dopplerLevel = 0f;
            _src.spatialBlend = IsOwner ? 0f : 1f;
            _src.rolloffMode = AudioRolloffMode.Linear; _src.minDistance = 2f; _src.maxDistance = 22f;
            _clips = ArtLibrary.Sounds("Player/Footstep");
            _lastPos = transform.position;
        }

        void Update()
        {
            if (_src == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            var p = transform.position;
            var d = p - _lastPos; _lastPos = p;
            float hs = new Vector2(d.x, d.z).magnitude / dt;
            if (hs > 15f) return;                                    // teleport

            bool grounded = IsOwner ? _motor.IsGrounded : Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, 0.55f, ~0, QueryTriggerInteraction.Ignore);
            bool downed = _health != null && _health.IsDowned;

            if (!grounded) { _airTime += dt; _wasGrounded = false; return; }
            if (!_wasGrounded)
            {
                // enmə: ağır addım (qısa sıçrayışlarda yox)
                if (_airTime > 0.28f) Step(Mathf.Lerp(0.8f, 1.25f, Mathf.InverseLerp(0.3f, 1.2f, _airTime)), 0.82f);
                _wasGrounded = true; _airTime = 0f; _stride = 0f;
                return;
            }
            _airTime = 0f;
            if (downed || hs < 0.6f) { _stride = Mathf.Max(0f, _stride - dt * 2f); return; }

            var st = _motor.Stance;
            bool sprint = IsOwner ? _motor.IsSprinting : hs > GameConfig.WalkSpeed * 1.15f;
            float strideLen = st == Stance.Prone ? 0.9f : st == Stance.Crouch ? 1.35f : sprint ? 2.25f : 1.75f;
            _stride += hs * dt;
            if (_stride < strideLen || Time.time - _lastStep < 0.18f) return;
            _stride -= strideLen;
            float vol = st == Stance.Prone ? 0.25f : st == Stance.Crouch ? 0.45f : sprint ? 1f : 0.75f;
            Step(vol, sprint ? 1.06f : 1f);
        }

        void Step(float vol, float pitch)
        {
            _lastStep = Time.time; _left = !_left;
            var c = _clips != null && _clips.Length > 0 ? _clips[Random.Range(0, _clips.Length)] : ProcAudio.Step();
            _src.pitch = pitch * Random.Range(0.93f, 1.07f) * (_left ? 1f : 0.97f);
            _src.panStereo = IsOwner ? (_left ? -0.12f : 0.12f) : 0f;
            // öz addımları: yüngül (silah/zombi səslərini basmasın)
            _src.PlayOneShot(c, vol * (IsOwner ? 0.38f : 0.8f) * GameSettings.SfxVolume);
        }
    }
}
