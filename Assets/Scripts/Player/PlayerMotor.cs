// Baku Quarantine - oyunçu hərəkəti (BO2): yeriş, enerjili qaçış, tullanma, çömelmə/uzanma (bas = çömel,
// saxla = uzan), qaçarkən dalış (dolphin dive), düşmə zərəri, yıxılmış halda sürünmə.
// Sahib-avtoritetlidir (CharacterController + ClientNetworkTransform); poza başqalarına NetStance ilə ötürülür.
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : NetworkBehaviour
    {
        const float ProneHoldTime = 0.35f;

        public readonly NetworkVariable<Stance> NetStance = new NetworkVariable<Stance>(Stance.Stand,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public Stance Stance => _stance;
        public bool IsSprinting { get; private set; }
        public bool IsDiving => _diveAir || Time.time < _diveRecoverUntil;
        public bool IsGrounded => _cc != null && _cc.isGrounded;
        public float Stamina01 => Mathf.Clamp01(_sprintLeft / Mathf.Max(0.01f, _sprintMax));
        public float EyeHeight => _eye;
        public Vector3 Velocity { get; private set; }
        public float MoveAmount { get; private set; }     // 0..1, kamera yırğalanması üçün
        /// <summary>Yerə enmə zərbəsi (0..1, kamera əyilməsi üçün; MobileFPSController azaldır).</summary>
        public float LandImpact { get; set; }

        // hərəkət hissi: ani sürət dəyişməsi əvəzinə sürətlənmə/yavaşlama, havada az idarə
        const float AccelGround = 32f, DecelGround = 42f, AccelAir = 7f;
        const float CoyoteTime = 0.12f, JumpBuffer = 0.15f, SnapDistance = 0.45f;
        Vector3 _hVel; float _lastGroundedAt = -9f, _jumpQueuedAt = -9f; bool _jumped;

        CharacterController _cc;
        PlayerHealth _health;
        WeaponSystem _weapons;
        Stance _stance = Stance.Stand;
        float _vy, _eye = GameConfig.EyeStand;
        float _sprintLeft = GameConfig.SprintDuration, _sprintMax = GameConfig.SprintDuration, _restTimer, _sprintTime;
        bool _exhausted;
        bool _crouchWasHeld, _crouchHoldUsed; float _crouchHeldFor;
        bool _diveAir; float _diveRecoverUntil; Vector3 _diveVel;
        bool _wasGrounded = true; float _apexY;
        float _lungeUntil; Vector3 _lungeVel;

        public override void OnNetworkSpawn()
        {
            _cc = GetComponent<CharacterController>();
            _health = GetComponent<PlayerHealth>();
            _weapons = GetComponent<WeaponSystem>();
            ApplyCollider(Stance.Stand);
        }

        public void Teleport(Vector3 pos)
        {
            bool was = _cc.enabled;
            _cc.enabled = false;
            transform.position = pos;
            _cc.enabled = was && _health.Life.Value != LifeState.Dead;
            _vy = 0f; _diveAir = false; _wasGrounded = true; _apexY = pos.y; _hVel = Vector3.zero; _jumped = false;
        }

        /// <summary>Sahib hər kadr çağırır (MobileFPSController).</summary>
        public void Tick(Vector2 move, bool blocked)
        {
            if (_cc == null || !_cc.enabled) return;
            float dt = Time.deltaTime;
            bool downed = _health.IsDowned;
            int perks = _health.PerkMask.Value;
            bool ads = _weapons != null && _weapons.IsAds;
            _sprintMax = Perks.SprintDuration(perks);

            if (downed)
            {
                if (_stance != Stance.Prone) ForceStance(Stance.Prone);
                IsSprinting = false; _diveAir = false;
            }
            else if (!blocked)
            {
                HandleStanceInput();
                if (GameInput.ConsumeJump()) _jumpQueuedAt = Time.time;          // tullanma buferi: yerə dəyməzdən az əvvəl basılsa da işləsin
                if (Time.time - _jumpQueuedAt <= JumpBuffer && TryJump()) _jumpQueuedAt = -9f;
            }
            else { GameInput.ConsumeJump(); GameInput.ConsumeProne(); }

            // ---- qaçış və enerji
            bool wantSprint = !downed && !blocked && GameInput.Sprint && move.y > 0.5f && !ads && !IsDiving &&
                              (_weapons == null || !_weapons.BlocksSprint);
            if (wantSprint && _stance != Stance.Stand && !_diveAir) TrySetStance(Stance.Stand);
            bool canSprint = _sprintLeft > 0.05f && (!_exhausted || _sprintLeft > _sprintMax * 0.35f) && _stance == Stance.Stand;
            IsSprinting = wantSprint && canSprint && IsGrounded;
            if (IsSprinting)
            {
                _sprintLeft -= dt; _sprintTime += dt; _restTimer = 0f;
                if (_sprintLeft <= 0f) { _sprintLeft = 0f; _exhausted = true; }
            }
            else
            {
                _sprintTime = 0f; _restTimer += dt;
                if (_restTimer > GameConfig.SprintRecoverDelay) _sprintLeft = Mathf.Min(_sprintMax, _sprintLeft + GameConfig.SprintRecoverRate * dt);
                if (_sprintLeft >= _sprintMax * 0.35f) _exhausted = false;
            }

            // ---- sürət
            float speed = downed ? GameConfig.CrawlSpeed : IsSprinting ? GameConfig.SprintSpeed : GameConfig.WalkSpeed;
            if (!downed)
            {
                speed *= Perks.MoveMul(perks);
                if (_stance == Stance.Crouch) speed *= GameConfig.CrouchSpeedMul;
                else if (_stance == Stance.Prone) speed *= GameConfig.ProneSpeedMul;
                if (ads) speed *= GameConfig.AdsSpeedMul;
                if (_weapons != null) speed *= _weapons.CurrentDef.MoveMul;
                if (move.y < -0.1f) speed *= GameConfig.BackwardSpeedMul;
            }
            if (Time.time < _diveRecoverUntil) speed *= 0.2f;
            var mv = blocked ? Vector2.zero : move;
            var dir = transform.right * mv.x + transform.forward * mv.y;
            var want = dir * speed;
            bool onGround = _cc.isGrounded;
            bool slowing = want.sqrMagnitude < _hVel.sqrMagnitude - 0.01f || Vector3.Dot(want, _hVel) < 0f;
            float rate = !onGround ? AccelAir : slowing ? DecelGround : AccelGround;
            _hVel = Vector3.MoveTowards(_hVel, want, rate * dt);
            Vector3 horiz = _diveAir ? _diveVel : _hVel;
            if (Time.time < _lungeUntil) horiz += _lungeVel;
            if (_diveAir) _diveVel = Vector3.MoveTowards(_diveVel, Vector3.zero, dt * 2f);

            // ---- cazibə, düşmə
            bool grounded = _cc.isGrounded;
            if (grounded && _vy < 0f) _vy = -2f;
            _vy += Physics.gravity.y * dt;
            var before = transform.position;
            _cc.Move((horiz + Vector3.up * _vy) * dt);
            Velocity = (transform.position - before) / Mathf.Max(dt, 1e-4f);
            MoveAmount = Mathf.Clamp01(new Vector2(Velocity.x, Velocity.z).magnitude / GameConfig.SprintSpeed);

            grounded = _cc.isGrounded;
            // yerə yapışma: enişdə/pilləkəndə aşağı düşəndə qısa "uçuş" olmasın (titrəmə və düşmə səsi)
            if (!grounded && _wasGrounded && !_jumped && !_diveAir && _vy <= 0f &&
                Physics.SphereCast(transform.position + Vector3.up * (_cc.radius + 0.05f), _cc.radius * 0.9f, Vector3.down, out var gh, SnapDistance + 0.05f, Layers.EnvMask, QueryTriggerInteraction.Ignore))
            {
                _cc.Move(Vector3.down * (gh.distance + 0.02f));
                grounded = _cc.isGrounded;
            }
            if (grounded) { _lastGroundedAt = Time.time; _jumped = false; }
            if (!grounded) _apexY = _wasGrounded ? transform.position.y : Mathf.Max(_apexY, transform.position.y);
            if (grounded && !_wasGrounded) OnLanded(_apexY - transform.position.y, perks);
            _wasGrounded = grounded;

            // ---- göz hündürlüyü
            float targetEye = downed ? GameConfig.EyeDowned : _stance == Stance.Crouch ? GameConfig.EyeCrouch : _stance == Stance.Prone ? GameConfig.EyeProne : GameConfig.EyeStand;
            _eye = Mathf.Lerp(_eye, targetEye, dt * 9f);
        }

        // ================================================================ poza
        void HandleStanceInput()
        {
            // ayrıca UZAN düyməsi (Böyük Qayıdış kimi): uzanmışsa qalx, qaçarkən - dalış (BO2 dolphin dive)
            if (GameInput.ConsumeProne())
            {
                if (IsSprinting && _sprintTime >= GameConfig.DiveMinSprint && IsGrounded) StartDive();
                else if (_stance == Stance.Prone) { if (!TrySetStance(Stance.Stand)) TrySetStance(Stance.Crouch); }
                else TrySetStance(Stance.Prone);
            }
            bool held = GameInput.CrouchHeld;
            float dt = Time.deltaTime;
            if (held && !_crouchWasHeld)
            {
                _crouchHeldFor = 0f; _crouchHoldUsed = false;
                if (IsSprinting && _sprintTime >= GameConfig.DiveMinSprint && IsGrounded)
                {
                    StartDive();
                    _crouchHoldUsed = true;
                }
            }
            if (held)
            {
                _crouchHeldFor += dt;
                if (!_crouchHoldUsed && _crouchHeldFor >= ProneHoldTime) { TrySetStance(Stance.Prone); _crouchHoldUsed = true; }
            }
            else if (_crouchWasHeld && !_crouchHoldUsed)
            {
                // qısa basış: ayaqda -> çömel, çömelmiş/uzanmış -> bir pillə qalx
                if (_stance == Stance.Stand) TrySetStance(Stance.Crouch);
                else if (_stance == Stance.Crouch) TrySetStance(Stance.Stand);
                else TrySetStance(Stance.Crouch);
            }
            _crouchWasHeld = held;
        }

        bool TryJump()
        {
            if (_stance != Stance.Stand) { TrySetStance(_stance == Stance.Prone ? Stance.Crouch : Stance.Stand); return true; }
            // coyote: kənardan yenicə düşübsə də tullana bilər
            if (_jumped || IsDiving || (!_cc.isGrounded && Time.time - _lastGroundedAt > CoyoteTime)) return false;
            _vy = Mathf.Sqrt(2f * -Physics.gravity.y * GameConfig.JumpHeight);
            _jumped = true;
            return true;
        }

        void StartDive()
        {
            _diveVel = transform.forward * GameConfig.DiveForwardSpeed;
            _vy = GameConfig.DiveUpSpeed;
            _diveAir = true;
            ForceStance(Stance.Prone);
        }

        void OnLanded(float drop, int perks)
        {
            LandImpact = Mathf.Max(LandImpact, Mathf.Clamp01((drop + (_jumped ? 0.4f : 0f)) / 3f));
            if (_diveAir)
            {
                _diveAir = false;
                _diveRecoverUntil = Time.time + GameConfig.DiveRecoverTime;
                if (Perks.Has(perks, Perks.Flopper)) FlopperBlastRpc(transform.position);
            }
            if (drop > GameConfig.FallDamageMinHeight && !Perks.Has(perks, Perks.Flopper))
                FallDamageRpc((drop - GameConfig.FallDamageMinHeight) * GameConfig.FallDamagePerMeter);
        }

        /// <summary>Bıçaq zərbəsində hədəfə doğru qısa sıçrayış (BO2 lunge).</summary>
        public void Lunge(Vector3 dir, float distance)
        {
            if (distance <= 0.05f || _health.IsDowned) return;
            const float t = 0.12f;
            _lungeVel = dir * Mathf.Min(distance, GameConfig.KnifeLungeRange) / t;
            _lungeUntil = Time.time + t;
        }

        public bool TrySetStance(Stance s)
        {
            if (s == _stance) return true;
            if (HeightFor(s) > HeightFor(_stance) && !HasHeadroom(HeightFor(s))) return false;
            ForceStance(s);
            return true;
        }

        void ForceStance(Stance s)
        {
            _stance = s;
            ApplyCollider(s);
            if (IsOwner && NetStance.Value != s) NetStance.Value = s;
        }

        static float HeightFor(Stance s) => s == Stance.Crouch ? GameConfig.CrouchHeight : s == Stance.Prone ? GameConfig.ProneHeight : GameConfig.StandHeight;

        void ApplyCollider(Stance s)
        {
            if (_cc == null) return;
            float h = HeightFor(s);
            _cc.height = h;
            _cc.center = new Vector3(0f, h * 0.5f, 0f);
        }

        bool HasHeadroom(float height)
        {
            float r = _cc.radius * 0.9f;
            var bottom = transform.position + Vector3.up * (r + 0.05f);
            var top = transform.position + Vector3.up * (height - r);
            return !Physics.CheckCapsule(bottom, top, r, Layers.EnvMask, QueryTriggerInteraction.Ignore);
        }

        // ================================================================ server
        [Rpc(SendTo.Server)]
        void FallDamageRpc(float dmg)
        {
            if (_health != null) _health.ServerDamage(Mathf.Clamp(dmg, 0f, 400f), false);
        }

        [Rpc(SendTo.Server)]
        void FlopperBlastRpc(Vector3 pos)
        {
            if (_health == null || !Perks.Has(_health.PerkMask.Value, Perks.Flopper)) return;
            if (Vector3.Distance(pos, transform.position) > 4f) return;
            Combat.ServerExplosion(pos, GameConfig.FlopperBlastRadius, GameConfig.FlopperBlastDamage, OwnerClientId, DamageKind.Explosive, false);
        }
    }
}
