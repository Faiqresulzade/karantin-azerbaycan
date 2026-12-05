// Baku Quarantine - birinci şəxs idarəetmə: kamera və baxış (toxunma/giroskop/siçan), hərəkət PlayerMotor-a ötürülür,
// interaktivlər (bas / saxla / saxladıqca təkrarla), yoldaşı diriltmə, Kölgə Əkizinin öz bədənini diriltməsi, ölüdə izləyici.
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using BakuQuarantine.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BakuQuarantine.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class MobileFPSController : NetworkBehaviour
    {
        public Camera Cam { get; private set; }
        public bool IsSprinting => _motor != null && _motor.IsSprinting;
        public string Prompt { get; private set; } = "";
        Interactable _nearest; string _nearestPrompt = ""; float _nearestAt;
        public float HoldProgress { get; private set; }
        /// <summary>Diriltmə / barrikada bərpası zamanı silah endirilir.</summary>
        public bool IsInteractBusy { get; private set; }

        PlayerMotor _motor;
        PlayerHealth _health;
        WeaponSystem _weapons;
        float _yaw, _pitch, _fov = 72f;
        float _interactHeld, _interactCooldown, _repeatAt;
        PlayerHealth _reviveTarget;
        float _selfBodyHold;
        int _spectateIndex;

        public override void OnNetworkSpawn()
        {
            _motor = GetComponent<PlayerMotor>();
            _health = GetComponent<PlayerHealth>();
            _weapons = GetComponent<WeaponSystem>();
            _yaw = transform.eulerAngles.y;
            if (!IsOwner) return;

            var camGo = new GameObject("PlayerCamera");
            Cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            camGo.tag = "MainCamera";
            Cam.nearClipPlane = 0.03f; Cam.farClipPlane = 450f; Cam.fieldOfView = 72f; Cam.useOcclusionCulling = true;
            QualityAutoSelector.ApplyCamera(Cam);
            Cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camGo.transform.SetParent(transform, false);
            camGo.transform.localPosition = new Vector3(0, GameConfig.EyeStand, 0);

            var dust = Resources.Load<GameObject>("FX/AmbientDust");
            if (dust != null)
            {
                var d = Instantiate(dust, camGo.transform, false);
                // toz sıxlığı keyfiyyətə görə (Low-da 25%)
                foreach (var ps in d.GetComponentsInChildren<ParticleSystem>())
                {
                    var em = ps.emission; em.rateOverTimeMultiplier *= PerfTiers.Current.Dust;
                    var main = ps.main; main.maxParticles = Mathf.Max(8, Mathf.RoundToInt(main.maxParticles * PerfTiers.Current.Dust));
                }
            }

            var preview = GameObject.Find("PreviewCamera");
            if (preview) preview.SetActive(false);
        }

        public void Teleport(Vector3 pos) { if (_motor != null) _motor.Teleport(pos); }

        public void AddRecoil(float pitchDeg, float yawDeg)
        {
            _pitch = Mathf.Clamp(_pitch - pitchDeg, -GameConfig.MaxLookPitch, GameConfig.MaxLookPitch);
            _yaw += yawDeg;
        }

        public void SetFov(float fov) => _fov = fov;

        void Update()
        {
            if (!IsSpawned || !IsOwner || Cam == null) return;
            GameInput.UpdateCursor();
            var gs = GameStateManager.Instance;
            bool ended = gs != null && gs.State.Value == GameState.MatchEnded;

            if (_health.Life.Value == LifeState.Dead || ended && _health.Life.Value != LifeState.Alive)
            {
                Spectate();
                return;
            }
            if (Cam.transform.parent != transform)
            {
                Cam.transform.SetParent(transform, false);
                Cam.transform.localRotation = Quaternion.identity;
            }

            bool downed = _health.IsDowned;
            bool ads = _weapons != null && _weapons.IsAds;
            // ---- baxış
            var look = GameInput.ConsumeLook(ads);
            _yaw += look.x;
            _pitch = Mathf.Clamp(_pitch - look.y, -GameConfig.MaxLookPitch, GameConfig.MaxLookPitch);
            transform.rotation = Quaternion.Euler(0, _yaw, 0);

            // ---- hərəkət
            _motor.Tick(ended ? Vector2.zero : GameInput.Move, ended || IsInteractBusy && !downed);
            float roll = _motor.IsSprinting ? Mathf.Sin(Time.time * 13f) * 0.6f : 0f;
            Cam.transform.localPosition = new Vector3(0, _motor.EyeHeight, 0);
            Cam.transform.localRotation = Quaternion.Euler(_pitch, 0, roll);
            float targetFov = _fov + (_motor.IsSprinting ? 6f : 0f);
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, targetFov, Time.deltaTime * 12f);

            UpdateInteraction(downed || ended);
        }

        // ================================================================ interaktivlər / diriltmə
        void UpdateInteraction(bool blocked)
        {
            Prompt = ""; HoldProgress = 0f; IsInteractBusy = false;
            _interactCooldown -= Time.deltaTime;
            var gs = GameStateManager.Instance;
            if (blocked || gs == null) { StopRevive(); _interactHeld = 0; _selfBodyHold = 0; return; }

            // 0) Kölgə Əkizi: öz bədənini dirilt
            if (_health.WhosWhoActive.Value && Vector3.Distance(transform.position, _health.BodyPos.Value) <= GameConfig.ReviveRange)
            {
                Prompt = Loc.Get("revive_self");
                if (GameInput.Interact)
                {
                    IsInteractBusy = true;
                    _selfBodyHold += Time.deltaTime;
                    HoldProgress = Mathf.Clamp01(_selfBodyHold / GameConfig.ReviveTime);
                    if (_selfBodyHold >= GameConfig.ReviveTime) { _health.WhosWhoReviveRpc(); _selfBodyHold = -10f; }
                }
                else _selfBodyHold = 0f;
                return;
            }

            // 1) yıxılmış yoldaş
            PlayerHealth downedMate = null;
            foreach (var p in PlayerHealth.All)
                if (p != _health && p.IsDowned && Vector3.Distance(p.transform.position, transform.position) <= GameConfig.ReviveRange)
                { downedMate = p; break; }
            if (downedMate != null && !_health.WhosWhoActive.Value)
            {
                Prompt = Loc.Get("revive_hold");
                if (GameInput.Interact)
                {
                    IsInteractBusy = true;
                    if (_reviveTarget != downedMate) { StopRevive(); _reviveTarget = downedMate; _health.ReviveHoldRpc(downedMate.NetworkObject, true); }
                    Prompt = Loc.Get("reviving"); HoldProgress = downedMate.ReviveProgress.Value;
                }
                else StopRevive();
                return;
            }
            StopRevive();

            // 2) interaktiv nöqtələr (axtarış və təklif mətni saniyədə ~12 dəfə; saxlama/giriş hər kadr)
            var ctx = InteractContext.For(_health);
            if (Time.unscaledTime >= _nearestAt || _nearest == null || !_nearest.isActiveAndEnabled)
            {
                _nearestAt = Time.unscaledTime + 0.08f;
                _nearest = Interactable.Nearest(transform.position, ctx, out _nearestPrompt);
            }
            var it = _nearest;
            if (it == null) { _interactHeld = 0; return; }
            Prompt = _nearestPrompt;
            if (string.IsNullOrEmpty(Prompt)) { _interactHeld = 0; return; }

            if (!GameInput.Interact) { _interactHeld = 0f; return; }
            _interactHeld += Time.deltaTime;
            if (it.Repeating)
            {
                IsInteractBusy = it.LowersWeapon;
                float interval = it.RepeatInterval(ctx);
                HoldProgress = 1f - Mathf.Clamp01((_repeatAt - Time.time) / Mathf.Max(0.05f, interval));
                if (Time.time >= _repeatAt) { _repeatAt = Time.time + interval; InteractRpc(it.Id); }
                return;
            }
            float need = it.HoldToUse ? it.HoldTime : 0.05f;
            HoldProgress = it.HoldToUse ? Mathf.Clamp01(_interactHeld / need) : 0f;
            if (_interactHeld >= need && _interactCooldown <= 0f)
            {
                InteractRpc(it.Id);
                _interactCooldown = 0.6f;
                _interactHeld = -10f;          // buraxana qədər təkrarlanmasın
            }
        }

        void StopRevive()
        {
            if (_reviveTarget != null)
            {
                if (_reviveTarget.IsSpawned) _health.ReviveHoldRpc(_reviveTarget.NetworkObject, false);
                _reviveTarget = null;
            }
        }

        [Rpc(SendTo.Server)]
        void InteractRpc(int interactableId, RpcParams p = default)
        {
            GameStateManager.Instance?.HandleInteract(p.Receive.SenderClientId, interactableId);
        }

        // ================================================================ izləyici
        void Spectate()
        {
            Prompt = ""; HoldProgress = 0; IsInteractBusy = false;
            if (GameInput.ConsumeSwap()) _spectateIndex++;
            PlayerHealth target = null;
            int n = 0;
            foreach (var p in PlayerHealth.All) if (p != _health && !p.IsDead) n++;
            if (n > 0)
            {
                int k = _spectateIndex % n, i = 0;
                foreach (var p in PlayerHealth.All)
                    if (p != _health && !p.IsDead) { if (i == k) { target = p; break; } i++; }
            }
            if (Cam.transform.parent != null) Cam.transform.SetParent(null, true);
            Vector3 focus = target != null ? target.transform.position + Vector3.up * 1.6f : transform.position + Vector3.up * 1.6f;
            var look = GameInput.ConsumeLook(false);
            _yaw += look.x;
            var want = focus - Quaternion.Euler(20f, _yaw, 0) * Vector3.forward * 4.5f;
            Cam.transform.position = Vector3.Lerp(Cam.transform.position, want, Time.deltaTime * 5f);
            Cam.transform.rotation = Quaternion.LookRotation(focus - Cam.transform.position);
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner && Cam != null) Destroy(Cam.gameObject);
        }
    }
}
