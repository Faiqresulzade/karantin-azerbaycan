// Karantin Azərbaycan - qonaq düşmənlər: Dəmir Dalğıc (qarmaq + alov), Kabus (ruh - xal
// oğurlayır), Cərəyan Adam (ildırım). Adi zombi hovuzundan götürülür, raundun zombi sayına girmir.
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace BakuQuarantine.Zombies
{
    /// <summary>1-3 qonaq düşmənlər; 4-dən sonrakılar adi zombinin hərəkətləridir (ZombieAI.Moves.cs, Animator-un Act parametri).</summary>
    public enum GuestAct : byte { None, Windup, Hook, Flame, Stumble, FallFront, FallBack, UpFront, UpBack, Look, LieFront, LieBack }

    public partial class ZombieAI
    {
        public readonly NetworkVariable<GuestAct> Act = new NetworkVariable<GuestAct>(GuestAct.None);
        /// <summary>Qarmaqda olan oyunçu (Dəmir Dalğıc); ulong.MaxValue = heç kim. Oyunçu hərəkəti (PlayerMotor) buradan oxuyur.</summary>
        public readonly NetworkVariable<ulong> HookTarget = new NetworkVariable<ulong>(ulong.MaxValue);

        public bool IsGuest => Special.Value >= SpecialHooker;
        /// <summary>Zirehli böyük düşmən: Ani Ölüm, Bomba və sərsəmləmə təsir etmir, kaska və gövdə zirehi var.</summary>
        public bool IsElite => IsBoss || Special.Value == SpecialHooker;
        /// <summary>Raundun zombi sayına girmir (boss və qonaqlar) - raund onlarsız da bitir.</summary>
        public bool OutsideRound => IsBoss || IsGuest;

        float _actUntil, _hookReady, _flameReady, _nextFlame, _hookDmg, _guestReady; int _steals;
        PlayerHealth _hooked;
        readonly Dictionary<ulong, int> _stolen = new Dictionary<ulong, int>();

        float GuestSpeed => Special.Value == SpecialHooker ? 3.3f : Special.Value == SpecialGhost ? 4.9f : 2.6f;

        /// <summary>Bu oyunçunu hazırda qarmaqla çəkən düşmən (yoxdursa null).</summary>
        public static ZombieAI HookerOf(ulong client)
        {
            for (int i = 0; i < Active.Count; i++)
            {
                var z = Active[i];
                if (z != null && z.Special.Value == SpecialHooker && !z.Dead.Value && z.HookTarget.Value == client) return z;
            }
            return null;
        }

        void ResetGuest()
        {
            Act.Value = GuestAct.None; HookTarget.Value = ulong.MaxValue; _hooked = null;
            _steals = 0; _stolen.Clear();
        }

        void InitGuest(byte kind)
        {
            Gait.Value = kind == SpecialGhost ? ZombieGait.Sprint : kind == SpecialHooker ? ZombieGait.Run : ZombieGait.Walk;
            float h = GameConfig.ZombieHealth(_round);
            _maxHp = kind == SpecialHooker ? h * 8f + 1500f : kind == SpecialGhost ? h * 0.6f : h * 3f;
            _speedMul = 1f;
            if (kind == SpecialHooker) { _helmetHp = _maxHp * GameConfig.BossHelmetFrac; Helmet.Value = true; }
            _hookReady = Time.time + 5f; _flameReady = Time.time + 2f; _guestReady = Time.time + 2f;
        }

        float GuestDamage(float dmg, HitZone zone, DamageKind kind)
        {
            if (Special.Value == SpecialVolt)
            {
                if (kind == DamageKind.Electric) return 0f;                     // öz elementidir
                if (kind == DamageKind.Melee) return dmg * GameConfig.VoltMeleeMul;
                if (kind == DamageKind.Bullet) return dmg * GameConfig.VoltBulletMul;
            }
            else if (Special.Value == SpecialHooker && _hooked != null)
            {
                // qarmaqdakını xilas etmək: başa atəş və ya kifayət qədər zərər
                _hookDmg += dmg;
                if (zone == HitZone.Head || _hookDmg > _maxHp * GameConfig.HookBreakFrac) ReleaseHook();
            }
            return dmg;
        }

        void ReleaseHook()
        {
            _hooked = null; HookTarget.Value = ulong.MaxValue; Act.Value = GuestAct.None;
            _hookReady = Time.time + GameConfig.HookCooldown;
        }

        bool Sees(PlayerHealth p) => !Physics.Linecast(transform.position + Vector3.up * 1.6f, p.transform.position + Vector3.up * 1.1f, Layers.EnvMask, QueryTriggerInteraction.Ignore);

        void GuestTick()
        {
            if (Time.time >= _repathAt)
            {
                _repathAt = Time.time + 0.3f;
                if (_hooked == null) _target = NearestPlayer();
                _agent.SetDestination(_target != null ? _target.transform.position : WanderPoint());
                ApplySpeed();
                UpdateRelocation();
            }
            _agent.isStopped = Act.Value != GuestAct.None;
            if (_target == null || !_target.IsTargetable) { if (_hooked != null || Act.Value != GuestAct.None) ReleaseHook(); return; }
            var to = _target.transform.position - transform.position; float dy = Mathf.Abs(to.y); to.y = 0f;
            float dist = to.magnitude;
            if (dist < 6f || Act.Value != GuestAct.None) FaceTowards(_target.transform.position);
            switch (Special.Value)
            {
                case SpecialHooker: HookerTick(dist, dy); break;
                case SpecialGhost: GhostTick(dist, dy); break;
                case SpecialVolt: VoltTick(dist, dy); break;
            }
        }

        // ---------------------------------------------------------------- Dəmir Dalğıc
        void HookerTick(float dist, float dy)
        {
            switch (Act.Value)
            {
                case GuestAct.Windup:
                    if (Time.time < _actUntil) return;
                    if (dist > GameConfig.HookMaxDist + 2f || !Sees(_target)) { ReleaseHook(); return; }     // gizlənə bildi
                    _hooked = _target; _hookDmg = 0f;
                    HookTarget.Value = _target.OwnerClientId; Act.Value = GuestAct.Hook; _actUntil = Time.time + GameConfig.HookMaxTime;
                    AttackCount.Value++;
                    _target.GetComponent<PlayerStats>()?.NoticeRpc("hooked", 0);
                    return;
                case GuestAct.Hook:
                    if (_hooked == null || !_hooked.IsAlive || Time.time >= _actUntil || !Sees(_hooked)) { ReleaseHook(); return; }
                    if (dist > 2.1f) return;
                    _hooked.ServerDamage(GameConfig.HookHitDamage);
                    ReleaseHook();
                    StartFlame();
                    return;
                case GuestAct.Flame:
                    if (Time.time >= _actUntil) { Act.Value = GuestAct.None; _flameReady = Time.time + 4f; return; }
                    if (Time.time < _nextFlame) return;
                    _nextFlame = Time.time + 0.25f;
                    foreach (var p in PlayerHealth.All)
                    {
                        if (!p.IsAlive) continue;
                        var d = p.transform.position - transform.position; d.y = 0f;
                        if (d.magnitude < GameConfig.FlameRange && Vector3.Angle(transform.forward, d) < 40f) p.ServerDamage(GameConfig.FlameTick, false);
                    }
                    return;
            }
            if (dist < GameConfig.FlameRange * 0.8f && dy < 1.8f && Time.time >= _flameReady) { StartFlame(); return; }
            if (dist <= GameConfig.ZombieAttackRange * 1.3f && dy < 1.8f && Time.time >= _attackAt)
            {
                _attackAt = Time.time + GameConfig.ZombieAttackCooldown * 1.3f; AttackCount.Value++;
                _target.ServerDamage(GameConfig.HookHitDamage, true, transform.position);
                return;
            }
            if (Time.time >= _hookReady && dist > GameConfig.HookMinDist && dist < GameConfig.HookMaxDist && Sees(_target))
            { Act.Value = GuestAct.Windup; _actUntil = Time.time + GameConfig.HookWindup; }
        }

        void StartFlame() { Act.Value = GuestAct.Flame; _actUntil = Time.time + GameConfig.FlameTime; _nextFlame = Time.time + 0.3f; }

        // ---------------------------------------------------------------- Kabus
        void GhostTick(float dist, float dy)
        {
            if (dist > GameConfig.ZombieAttackRange || dy > 1.8f || Time.time < _attackAt) return;
            _attackAt = Time.time + 2.2f; AttackCount.Value++;
            var st = _target.GetComponent<PlayerStats>();
            if (st != null)
            {
                int take = Mathf.Min(st.Points.Value, Mathf.Clamp(Mathf.RoundToInt(st.Points.Value * GameConfig.GhostStealFrac / 10f) * 10, GameConfig.GhostStealMin, GameConfig.GhostStealMax));
                if (take > 0)
                {
                    st.Points.Value -= take;
                    _stolen.TryGetValue(_target.OwnerClientId, out var had); _stolen[_target.OwnerClientId] = had + take;
                    st.NoticeRpc("robbed", take);
                }
            }
            if (++_steals >= GameConfig.GhostMaxSteals)
            {
                GameStateManager.Instance?.ShockFxRpc(transform.position + Vector3.up, 1.5f);
                NetworkObject.Despawn(true);                                       // xalla birlikdə yox olur
            }
        }

        // ---------------------------------------------------------------- Cərəyan Adam
        void VoltTick(float dist, float dy)
        {
            if (Time.time < _guestReady || dist > GameConfig.VoltRange || !Sees(_target)) return;
            _guestReady = Time.time + GameConfig.VoltCooldown; AttackCount.Value++;
            _target.ServerDamage(GameConfig.VoltDamage);
            _target.EmpHudRpc(0.8f);
            GameStateManager.Instance?.ChainFxRpc(new[] { transform.position + Vector3.up * 1.6f, _target.transform.position + Vector3.up * 1.2f });
        }

        // ---------------------------------------------------------------- EMP / ölüm
        /// <summary>EMP partlayışı: Cərəyan Adam dərhal ölür, Dalğıc qarmağı buraxır.</summary>
        public void ServerEmpHit(ulong attacker)
        {
            if (!IsServer || Dead.Value) return;
            if (Special.Value == SpecialVolt) Combat.DamageZombie(this, 1e8f, attacker, HitZone.Torso, DamageKind.Generic, false);
            else if (_hooked != null) ReleaseHook();
        }

        void GuestDied(ulong attacker)
        {
            HookTarget.Value = ulong.MaxValue; _hooked = null; Act.Value = GuestAct.None;
            foreach (var kv in _stolen)
            {
                var st = PlayerStats.ForClient(kv.Key);
                if (st == null) continue;
                st.Points.Value += kv.Value;
                st.NoticeRpc("robbed_back", kv.Value);
            }
            _stolen.Clear();
        }
    }
}
