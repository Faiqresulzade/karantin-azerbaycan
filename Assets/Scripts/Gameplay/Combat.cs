// Baku Quarantine - server tərəfində zərər və xal (BO2): zona/növə görə öldürmə xalı, Ani Ölüm, partlayışlar,
// elektrik dalğası, Bomba. Bütün silah/avadanlıq zərəri buradan keçir ki, qaydalar bir yerdə olsun.
using System.Collections.Generic;
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using BakuQuarantine.Zombies;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Gameplay
{
    public static class Combat
    {
        static bool IsServer => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        /// <summary>Zombiyə zərər + xal + statistika. Öldürdüsə true.</summary>
        public static bool DamageZombie(ZombieAI z, float dmg, ulong attacker, HitZone zone, DamageKind kind, bool givePoints = true)
        {
            if (!IsServer || z == null || z.IsDead || dmg <= 0f) return false;
            var gs = GameStateManager.Instance;
            // BO2 "Headshots Only": yalnız başa dəyən zərbə işləyir (tələlər və Bomba istisna - onlar xal vermir)
            if (givePoints && zone != HitZone.Head && gs != null && gs.Rules.HeadshotsOnly) return false;
            if (gs != null && gs.InstaKillActive && !z.IsElite && kind != DamageKind.Nuke) dmg = Mathf.Max(dmg, z.Health + 1f);
            var st = PlayerStats.ForClient(attacker);
            if (zone == HitZone.Head && kind == DamageKind.Bullet && st != null && st.HasPerma(PermaPerks.Marksman)) dmg *= GameConfig.PermaHeadMul;
            bool killed = z.ServerDamage(dmg, attacker, zone, kind);
            if (st != null && givePoints && kind != DamageKind.Nuke)
            {
                int pts = killed ? (z.IsElite ? GameConfig.BossKillPoints : GameConfig.KillPoints(zone, kind)) : GameConfig.PointsHit;
                st.AddPoints(pts);
                if (killed)
                {
                    st.Kills.Value++;
                    if (zone == HitZone.Head && kind == DamageKind.Bullet) { st.Headshots.Value++; st.PermaStep(PermaPerks.Marksman); }
                }
                st.HitConfirmRpc(killed);
            }
            return killed;
        }

        /// <summary>Partlayış: radiusda zombilərə azalan zərər; partlayış ayaqları qopara bilər (sürünən zombi).
        /// bonus: raunda görə əlavə zərər (BO2 - GameConfig.GrenadeBonus / MineBonus / RocketBonus).
        /// hurtAttacker: atanın özünə zərər (BO2; Zərbə Dalğası içkisi qoruyur). Komanda yoldaşlarına zərər yoxdur.</summary>
        public static int ServerExplosion(Vector3 pos, float radius, float maxDamage, ulong attacker, DamageKind kind, bool hurtAttacker, float minDamage = -1f, System.Func<int, float> bonus = null)
        {
            if (!IsServer) return 0;
            int kills = 0; int round = GameStateManager.Instance != null ? GameStateManager.Instance.Round.Value : 1;
            if (minDamage < 0f) minDamage = maxDamage * 0.35f;
            foreach (var z in ZombieAI.Active.ToArray())
            {
                if (z == null || z.IsDead) continue;
                float d = Vector3.Distance(z.AimPoint, pos);
                if (d > radius) continue;
                float dmg = Mathf.Lerp(maxDamage, minDamage, d / radius) + (bonus != null ? bonus(round) : 0f);
                if (DamageZombie(z, dmg, attacker, HitZone.Torso, kind))
                {
                    kills++;
                    if (kind == DamageKind.Explosive || kind == DamageKind.Wonder) z.ServerExplosionDeath(pos, radius);
                }
                else if (kind == DamageKind.Explosive) z.ServerTryCrawler(dmg);
            }
            if (hurtAttacker)
            {
                var ph = PlayerHealth.ForClient(attacker);
                if (ph != null && ph.IsAlive && !Perks.Has(ph.PerkMask.Value, Perks.Flopper))
                {
                    float d = Vector3.Distance(ph.transform.position + Vector3.up, pos);
                    if (d < radius * 0.8f) ph.ServerDamage(Mathf.Lerp(75f, 10f, d / radius), false);
                }
            }
            GameStateManager.Instance?.ExplosionFxRpc(pos, radius, (byte)kind);
            return kills;
        }

        /// <summary>İldırım Albalısı: elektrik dalğası (zərər + qısa sərsəmləmə).</summary>
        public static void ServerShock(Vector3 pos, float radius, float damage, ulong attacker)
        {
            if (!IsServer) return;
            foreach (var z in ZombieAI.Active.ToArray())
            {
                if (z == null || z.IsDead) continue;
                if (Vector3.Distance(z.AimPoint, pos) > radius) continue;
                if (!DamageZombie(z, damage, attacker, HitZone.Torso, DamageKind.Electric)) z.ServerStun(1.5f);
            }
            GameStateManager.Instance?.ShockFxRpc(pos, radius);
        }

        /// <summary>Zəncirvari ildırım (Pantoqraf): hər sıçrayışda ən yaxın vurulmamış zombiyə keçir.</summary>
        public static void ServerChain(ZombieAI first, int count, float range, float damage, ulong attacker)
        {
            if (!IsServer || first == null || count <= 0) return;
            var hit = new HashSet<ZombieAI> { first };
            var pts = new List<Vector3> { first.AimPoint };
            var from = first.AimPoint;
            for (int i = 0; i < count; i++)
            {
                ZombieAI next = null; float bd = range * range;
                foreach (var z in ZombieAI.Active)
                {
                    if (z == null || z.IsDead || hit.Contains(z)) continue;
                    float d2 = (z.AimPoint - from).sqrMagnitude;
                    if (d2 < bd) { bd = d2; next = z; }
                }
                if (next == null) break;
                hit.Add(next);
                from = next.AimPoint; pts.Add(from);
                if (!DamageZombie(next, next.IsElite ? damage * 0.25f : damage, attacker, HitZone.Torso, DamageKind.Electric)) next.ServerStun(1.2f);
            }
            if (pts.Count > 1) GameStateManager.Instance?.ChainFxRpc(pts.ToArray());
        }

        /// <summary>Bomba power-up-ı: bütün adi zombilər ölür (xal verilmir), hər oyunçuya +400.</summary>
        public static void ServerNuke()
        {
            if (!IsServer) return;
            foreach (var z in ZombieAI.Active.ToArray())
                if (z != null && !z.IsDead && !z.IsElite) z.ServerDamage(1e9f, ulong.MaxValue, HitZone.Torso, DamageKind.Nuke);
        }
    }
}
