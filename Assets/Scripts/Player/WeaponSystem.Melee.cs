// Baku Quarantine - bıçaq: yaxın zərbə, yaxındakı zombiyə "lunge", doldurmanı ləğv edir (reload cancel).
// Zərər: bıçaq 150, Xəncər (divardan alınır) 1000. Öldürmə xalı 130.
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Zombies;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public partial class WeaponSystem
    {
        float _knifeUntil, _knifeReady, _knifeAnimStart = -9f;

        public float KnifeAnim => Mathf.Clamp01((Time.time - _knifeAnimStart) / 0.35f);

        void TryKnife()
        {
            if (Time.time < _knifeReady || IsSwitching || IsThrowing || _motor.IsDiving) return;
            _knifeReady = Time.time + GameConfig.KnifeCooldown;
            _knifeUntil = Time.time + 0.4f;
            _knifeAnimStart = Time.time;
            _reloadEnd = 0;                     // bıçaq doldurmanı ləğv edir
            _burstLeft = 0;
            ProcAudio.PlayUi(ProcAudio.Swipe(), 0.8f);
            OnKnifeAnim();

            var cam = _ctrl.Cam.transform;
            ZombieAI target = null; HitZone zone = HitZone.Torso; float dist = 99f;
            // əvvəl birbaşa qarşıda, sonra kiçik konusda ən yaxın zombi
            if (Physics.SphereCast(cam.position, 0.35f, cam.forward, out var hit, GameConfig.KnifeLungeRange, _shotMask, QueryTriggerInteraction.Ignore))
            {
                var hb = hit.collider.GetComponent<HitBox>();
                var z = hb != null ? hb.Owner : hit.collider.GetComponentInParent<ZombieAI>();
                if (z != null && !z.IsDead) { target = z; zone = hb != null ? hb.Zone : HitZone.Torso; dist = hit.distance; }
            }
            if (target == null)
            {
                foreach (var z in ZombieAI.Active)
                {
                    if (z == null || z.IsDead) continue;
                    var to = z.AimPoint - cam.position;
                    float d = to.magnitude;
                    if (d > GameConfig.KnifeLungeRange || d >= dist) continue;
                    if (Vector3.Angle(cam.forward, to) > 35f) continue;
                    target = z; dist = d; zone = HitZone.Torso;
                }
            }
            if (target == null) { BakuQuarantine.World.StreetLife.Swing(cam.position, cam.forward); return; }
            if (dist > GameConfig.KnifeRange)
            {
                var dir = target.transform.position - transform.position; dir.y = 0;
                _motor.Lunge(dir.normalized, Mathf.Max(0f, dir.magnitude - 1.1f));
            }
            MeleeRpc(target.NetworkObject, zone);
        }

        [Rpc(SendTo.Server)]
        void MeleeRpc(NetworkObjectReference zombieRef, HitZone zone)
        {
            if (!zombieRef.TryGet(out var no)) return;
            var z = no.GetComponent<ZombieAI>();
            if (z == null || z.IsDead || !_health.IsAlive) return;
            if (Vector3.Distance(z.transform.position, transform.position) > GameConfig.KnifeLungeRange + 1.5f) return;
            float dmg = HasBowie.Value ? GameConfig.BowieDamage : GameConfig.KnifeDamage;
            if (CurrentDef.Ballistic) dmg = Mathf.Max(dmg, GameConfig.BowieDamage);      // atılan bıçaq əldədirsə zərbə Xəncər qədər
            bool galva = HasKastet.Value;
            if (galva) dmg = Mathf.Max(dmg, GameConfig.KastetDamage);
            bool killed = Combat.DamageZombie(z, dmg, OwnerClientId, zone, DamageKind.Melee);
            if (!galva) return;
            // elektrik kasteti: qığılcım, sağ qalanı və yanındakıları sərsəmlədir (klassik kimi geri itələyir)
            BakuQuarantine.Networking.GameStateManager.Instance?.ShockFxRpc(z.AimPoint, 1.1f);
            if (!killed) z.ServerStun(1.0f);
            foreach (var o in ZombieAI.Active)
                if (o != null && o != z && !o.IsDead && Vector3.Distance(o.transform.position, z.transform.position) < 1.8f) o.ServerStun(0.7f);
        }
    }
}
