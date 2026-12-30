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
        // kamera hissi: baş yırğalanması, yerə enmə əyilməsi, yan addımda meyl
        Vector2 _kickTo, _kickNow; float _kickRoll;
        float _bobPhase, _bobAmt, _landDip, _landVel, _strafeRoll;
        // nişan yardımı (toxunma)
        bool _wasAds; float _snapUntil; BakuQuarantine.Zombies.ZombieAI _assistTarget; float _assistScanAt;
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
            Cam.nearClipPlane = 0.03f; Cam.farClipPlane = 450f; Cam.fieldOfView = GameConfig.VFov(GameSettings.FieldOfView); Cam.useOcclusionCulling = true;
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
            // klassik "view kick": nişan sıçrayır və özü geri qayıdır, yalnız kiçik hissəsi qalır
            _pitch = Mathf.Clamp(_pitch - pitchDeg * 0.2f, -GameConfig.MaxLookPitch, GameConfig.MaxLookPitch);
            _yaw += yawDeg * 0.4f;
            _kickTo.x = Mathf.Min(_kickTo.x + pitchDeg * 1.25f, 7f); _kickTo.y = Mathf.Clamp(_kickTo.y + yawDeg * 1.2f, -2.5f, 2.5f);
            _kickRoll = Mathf.Clamp(_kickRoll + Random.Range(-0.5f, 0.5f) * Mathf.Min(2f, pitchDeg + 0.3f), -1.6f, 1.6f);
        }

        /// <summary>Əl işinin kameraya təkanı (dərəcə: yuxarı, sağa, meyl); nişan dəyişmir, özü qayıdır.</summary>
        public void ViewPunch(Vector3 deg) { _kickTo.x = Mathf.Clamp(_kickTo.x + deg.x, -4f, 7f); _kickTo.y = Mathf.Clamp(_kickTo.y + deg.y, -2.5f, 2.5f); _kickRoll = Mathf.Clamp(_kickRoll + deg.z, -2f, 2f); }

        /// <summary>Addımın fazası: silah və kamera eyni addımla yırğalanır.</summary>
        public float BobPhase => _bobPhase;

        public void SetFov(float fov) => _fov = fov;
        /// <summary>Bu kadrda tətbiq olunan baxış dəyişməsi (dərəcə) - silah ətaləti üçün.</summary>
        public Vector2 LastLook { get; private set; }
        /// <summary>Yerə enmə əyilməsi (m, mənfi) - silah da enir.</summary>
        public float LandDip => _landDip;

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
            look = AimAssist(look, ads, downed || ended);
            LastLook = look;
            _yaw += look.x;
            _pitch = Mathf.Clamp(_pitch - look.y, -GameConfig.MaxLookPitch, GameConfig.MaxLookPitch);
            transform.rotation = Quaternion.Euler(0, _yaw, 0);

            // ---- hərəkət
            var mv = ended ? Vector2.zero : GameInput.Move;
            _motor.Tick(mv, ended || IsInteractBusy && !downed);
            UpdateCameraFeel(mv, ads);
            float targetFov = _fov + (_motor.IsSprinting ? 2f : 0f);
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, targetFov, Time.deltaTime * 12f);

            UpdateInteraction(downed || ended);
        }

        // ================================================================ kamera hissi
        void UpdateCameraFeel(Vector2 mv, bool ads)
        {
            float dt = Time.deltaTime;
            var hv = _motor.Velocity; hv.y = 0f;
            float spd = hv.magnitude;
            bool moving = _motor.IsGrounded && spd > 0.4f;
            // addım tezliyi sürətə bağlı (yeriş ~1.9 Hz, qaçış ~2.6 Hz)
            _bobPhase += dt * Mathf.Lerp(7.5f, 10.5f, Mathf.InverseLerp(GameConfig.WalkSpeed, GameConfig.SprintSpeed, spd)) * (moving ? 1f : 0f);
            float amt = moving ? Mathf.Clamp01(spd / GameConfig.WalkSpeed) * (_motor.IsSprinting ? 1.6f : 1f) * (ads ? 0.15f : 1f) : 0f;
            _bobAmt = Mathf.Lerp(_bobAmt, amt, dt * 8f);
            float bobS = Mathf.Sin(_bobPhase), bobY = bobS * bobS * 0.028f * _bobAmt;            // hər addımda aşağı-yuxarı (sin² - hamar, yuxarıda "sınıq" yoxdur)
            float bobRoll = Mathf.Sin(_bobPhase) * 0.45f * _bobAmt;                       // addımda yüngül yan meyl
            // yerə enmə: kamera yay kimi aşağı enib qayıdır
            if (_motor.LandImpact > 0.01f) { _landVel -= _motor.LandImpact * 2.2f; _motor.LandImpact = 0f; }
            _landVel += (-_landDip * 140f - _landVel * 16f) * dt;
            _landDip = Mathf.Clamp(_landDip + _landVel * dt, -0.22f, 0.05f);
            // yan addımda kamera meyli (strafe tilt)
            _strafeRoll = Mathf.Lerp(_strafeRoll, -mv.x * (ads ? 0.4f : 1.4f), dt * 6f);
            Cam.transform.localPosition = new Vector3(0, _motor.EyeHeight - bobY + _landDip, 0);
            _kickNow = Vector2.Lerp(_kickNow, _kickTo, 1f - Mathf.Exp(-dt * 38f)); _kickTo *= Mathf.Exp(-dt * 8.5f); _kickRoll *= Mathf.Exp(-dt * 10f);
            Cam.transform.localRotation = Quaternion.Euler(Mathf.Clamp(_pitch - _kickNow.x - _landDip * 12f, -89f, 89f), _kickNow.y, bobRoll + _strafeRoll + _kickRoll);
        }

        // ================================================================ nişan yardımı (toxunma)
        /// <summary>Mobil tipli: (1) hədəf üzərində baxış yavaşlayır, (2) oyunçu hərəkət edəndə/atəş açanda nişan
        /// hədəfi yumşaq izləyir, (3) nişan almağa başlayanda yaxın hədəfə tez çəkilir. Yalnız görünən, menzildəki zombilər.</summary>
        Vector2 AimAssist(Vector2 look, bool ads, bool blocked)
        {
            bool startedAds = ads && !_wasAds; _wasAds = ads;
            if (blocked || !GameSettings.AimAssist || !GameInput.UsingTouch && !Application.isEditor || _weapons == null) { _assistTarget = null; return look; }
            var d = _weapons.CurrentDef;
            var cam = Cam.transform;
            // saniyədə 10 dəfə; dərhal: nişan başlayanda (konus genişlənir) və hədəf öləndə. Hədəf yoxdursa hər kadr axtarılmır
            if (Time.time >= _assistScanAt || startedAds || _assistTarget != null && _assistTarget.IsDead)
            {
                _assistScanAt = Time.time + 0.1f;
                _assistTarget = null;
                float best = ads ? 14f : 9f, range = Mathf.Min(d.Range, 45f);
                foreach (var z in BakuQuarantine.Zombies.ZombieAI.Active)
                {
                    if (z == null || z.IsDead) continue;
                    var to = z.AimPoint - cam.position;
                    float dist = to.magnitude;
                    if (dist > range || dist < 0.5f) continue;
                    float ang = Vector3.Angle(cam.forward, to);
                    if (ang >= best) continue;
                    if (Physics.Linecast(cam.position, z.AimPoint, Layers.EnvMask, QueryTriggerInteraction.Ignore)) continue;
                    best = ang; _assistTarget = z;
                }
            }
            var t = _assistTarget;
            if (t == null) return look;
            // Qartal Gözü: nişan alanda gövdə əvəzinə başa çəkilir
            var dir = (ads && Perks.Has(_health.PerkMask.Value, Perks.Deadshot) ? t.HeadPoint : t.AimPoint) - cam.position;
            float yawTo = Mathf.DeltaAngle(_yaw, Quaternion.LookRotation(dir).eulerAngles.y);
            float pitchTo = Mathf.DeltaAngle(_pitch, Quaternion.LookRotation(dir).eulerAngles.x);
            float off = new Vector2(yawTo, pitchTo).magnitude;
            // 3) nişan başlayanda çəkilmə (0.12 s ərzində fərqin ~75%-i)
            if (startedAds && off < 14f) _snapUntil = Time.time + 0.12f;
            if (Time.time < _snapUntil)
            {
                float k = 1f - Mathf.Exp(-Time.deltaTime * 22f);
                look.x += yawTo * k; look.y -= pitchTo * k;
                return look;
            }
            // 1) yavaşlama: nişan hədəfin üstündə/yanındadırsa barmaq hərəkəti zəifləyir
            float near = ads ? 4.5f : 3.5f;
            if (off < near) look *= Mathf.Lerp(ads ? 0.45f : 0.55f, 1f, off / near);
            // 2) izləmə: oyunçu hərəkət edir, baxır və ya atəş açırsa hədəfə yumşaq çəkilmə (dərəcə/s, fərqlə mütənasib)
            bool active = GameInput.Move.sqrMagnitude > 0.04f || look.sqrMagnitude > 0.0001f || GameInput.Fire;
            if (active && off < (ads ? 8f : 6f))
            {
                float pull = (ads ? 9f : 5f) * Time.deltaTime * Mathf.Clamp01(off / 1.5f);
                var v = new Vector2(yawTo, -pitchTo).normalized * Mathf.Min(pull, off);
                look += v;
            }
            return look;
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
            if (Time.unscaledTime >= _nearestAt || _nearest != null && !_nearest.isActiveAndEnabled)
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
