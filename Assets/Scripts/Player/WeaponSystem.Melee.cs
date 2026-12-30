// Baku Quarantine - bıçaq: yaxın zərbə, yaxındakı zombiyə "lunge", doldurmanı ləğv edir (reload cancel).
// Zərər: bıçaq 150, Xəncər (divardan alınır) 1000. Öldürmə xalı 130. Sol əl çalır (ViewMotion); zərbə tiyə çatanda sayılır (KnifeHit).
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Zombies;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public partial class WeaponSystem
    {
        float _knifeUntil, _knifeReady, _knifeHitAt = -1f; int _knifeN;
        ZombieAI _knifeTarget; HitZone _knifeZone;

        void TryKnife()
        {
            if (Time.time < _knifeReady || IsSwitching || IsThrowing || _motor.IsDiving) return;
            _knifeReady = Time.time + GameConfig.KnifeCooldown;
            _knifeUntil = Time.time + 0.4f;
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
            // boşa: kəsmələr növbələşir; hədəfdə hər üçüncüsü sancma
            var act = HasKastet.Value ? ViewAct.Punch : target != null && _knifeN % 3 == 1 ? ViewAct.Stab : _knifeN % 2 == 0 ? ViewAct.Slash : ViewAct.Chop; _knifeN++;
            _mo?.Begin(act, _knifeModel); HandsRpc((byte)act, 0);
            _knifeTarget = target; _knifeZone = zone; _knifeHitAt = Time.time + ViewMotion.KnifeHit;
            _ctrl.ViewPunch(act == ViewAct.Slash ? new Vector3(0.2f, 1.1f, -0.9f) : act == ViewAct.Chop ? new Vector3(0.5f, -1.1f, 0.9f) : new Vector3(-0.6f, 0.4f, 0.4f));
            if (target == null) return;
            if (dist > GameConfig.KnifeRange)
            {
                var dir = target.transform.position - transform.position; dir.y = 0;
                _motor.Lunge(dir.normalized, Mathf.Max(0f, dir.magnitude - 1.1f));
            }
        }

        /// <summary>Tiyə hədəfə çatdı (düymədən 0.11 s sonra).</summary>
        void KnifeLand()
        {
            _knifeHitAt = -1f; var cam = _ctrl.Cam.transform; var z = _knifeTarget; _knifeTarget = null;
            if (z == null || !z.IsSpawned) { BakuQuarantine.World.StreetLife.Swing(cam.position, cam.forward); return; }
            if (z.IsDead) return;
            MeleeRpc(z.NetworkObject, _knifeZone);
            _mo?.Jolt(new Vector3(0f, 0f, -0.006f), new Vector3(-1f, 0f, 2f)); _ctrl.ViewPunch(new Vector3(0.8f, 0f, 0.5f));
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
