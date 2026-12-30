// Karantin Azərbaycan - atılmış Təbərzinin uçuşu (server): baxılan istiqamətdə gedir, konusdakı ən yaxın zombiyə yönəlir, kəsib
// növbətisinə keçir; divara dəyəndə, məsafə və ya kəsik sayı bitəndə sahibinə qayıdır. Yolundakı bonuslar qayıdanda sahibinə verilir.
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using BakuQuarantine.Zombies;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Gameplay
{
    public partial class Throwable
    {
        public bool IsAxe => Kind.Value == ThrowableKind.Axe;
        static readonly List<Throwable> Axes = new List<Throwable>();

        public static Throwable AxeOf(ulong owner)
        {
            for (int i = 0; i < Axes.Count; i++) if (Axes[i] != null && Axes[i].IsSpawned && Axes[i]._owner == owner) return Axes[i];
            return null;
        }

        int _axeLevel, _axeHits; bool _axeBack; float _axeFlown; Vector3 _axeDir; ZombieAI _axeAim;
        readonly HashSet<ZombieAI> _axeCut = new HashSet<ZombieAI>();
        readonly List<PowerUpKind> _axeLoot = new List<PowerUpKind>();
        Transform _axeSpin; float _axeWhoosh;

        public void ServerInitAxe(ulong owner, Vector3 dir, int level)
        {
            ServerInit(ThrowableKind.Axe, owner, Vector3.zero, 999f);
            _axeDir = dir; _axeLevel = level;
        }

        void AxeTick()
        {
            var owner = PlayerHealth.ForClient(_owner);
            if (owner == null || owner.IsDead || Time.time - _spawnedAt > 11f) { AxeDone(owner); return; }
            // kiçik addımlarla: aşağı kadr tezliyində də zombinin üstündən tullanmasın
            float left = GameConfig.AxeSpeed * (_axeBack ? 1.15f : 1f) * Mathf.Min(Time.deltaTime, 0.25f);
            var p = transform.position;
            while (left > 0f)
            {
                float step = Mathf.Min(left, 0.45f); left -= step;
                if (!_axeBack)
                {
                    if (_axeAim == null || _axeAim.IsDead || _axeCut.Contains(_axeAim)) _axeAim = NextCut(p);
                    if (_axeAim != null) _axeDir = Vector3.RotateTowards(_axeDir, (_axeAim.AimPoint - p).normalized, step * 0.55f, 0f).normalized;
                    if (Physics.Raycast(p, _axeDir, out var hit, step + 0.2f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) { _axeBack = true; AxeClangRpc(hit.point); continue; }
                    p += _axeDir * step; _axeFlown += step;
                    if (_axeFlown >= GameConfig.AxeDist[_axeLevel] || _axeHits >= GameConfig.AxeHits[_axeLevel]) _axeBack = true;
                }
                else
                {
                    var to = owner.transform.position + Vector3.up * 1.2f - p;
                    if (to.magnitude <= Mathf.Max(step, 1f)) { transform.position = p; AxeDone(owner); return; }
                    p += to.normalized * step;                  // klassik kimi: qayıdanda divardan keçir
                }
                AxeCut(p); AxeLoot(p);
                if (!IsSpawned) return;
            }
            transform.position = p;
        }

        ZombieAI NextCut(Vector3 p)
        {
            ZombieAI best = null; float bd = 7f * 7f;
            for (int i = 0; i < ZombieAI.Active.Count; i++)
            {
                var z = ZombieAI.Active[i];
                if (z == null || z.IsDead || _axeCut.Contains(z)) continue;
                var to = z.AimPoint - p; float d = to.sqrMagnitude;
                if (d >= bd || Vector3.Angle(_axeDir, to) > 75f || Physics.Linecast(p, z.AimPoint, Layers.EnvMask, QueryTriggerInteraction.Ignore)) continue;
                bd = d; best = z;
            }
            return best;
        }

        void AxeCut(Vector3 p)
        {
            for (int i = ZombieAI.Active.Count - 1; i >= 0; i--)
            {
                if (i >= ZombieAI.Active.Count) continue;                       // öldürmə siyahını dəyişə bilər
                var z = ZombieAI.Active[i];
                if (z == null || z.IsDead || _axeCut.Contains(z) || (z.AimPoint - p).sqrMagnitude > 1f) continue;
                _axeCut.Add(z); _axeHits++;
                Combat.DamageZombie(z, GameConfig.AxeDamage[_axeLevel], _owner, HitZone.Torso, DamageKind.Wonder);
                AxeHitRpc(z.AimPoint);
            }
        }

        void AxeLoot(Vector3 p)
        {
            for (int i = Pickup.All.Count - 1; i >= 0; i--)
            {
                var k = Pickup.All[i];
                if (k == null || !k.IsSpawned || k.Type.Value != PickupType.PowerUp || (k.transform.position + Vector3.up * 0.9f - p).sqrMagnitude > 1.7f * 1.7f) continue;
                _axeLoot.Add(k.Kind.Value);
                k.NetworkObject.Despawn(true);
            }
        }

        void AxeDone(PlayerHealth owner)
        {
            var gs = GameStateManager.Instance;
            foreach (var k in _axeLoot) gs?.ApplyPowerUp(k, _owner, transform.position);
            _axeLoot.Clear();
            if (owner != null) owner.GetComponent<WeaponSystem>()?.AxeBackRpc(true);
            NetworkObject.Despawn(true);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void AxeHitRpc(Vector3 at)
        {
            HitFx.Blood(at, Vector3.up, 1.4f);
            var s = ArtLibrary.RandomSound("Zombies/Gore");
            ProcAudio.PlayAt(s != null ? s : ProcAudio.Swipe(), at, 0.8f, 28f);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void AxeClangRpc(Vector3 at)
        {
            HitFx.Impact(at, Vector3.up); HitFx.Shower(at, Vector3.up * 0.6f, 14f, 6f, new Color(0.6f, 0.8f, 1f));
            var s = ArtLibrary.RandomSound("World/MetalHit");
            ProcAudio.PlayAt(s != null ? s : ProcAudio.BoardSlam(), at, 0.7f, 26f);
        }

        void BuildAxeVisual()
        {
            _axeSpin = new GameObject("Spin").transform; _axeSpin.SetParent(transform, false);
            _axeSpin.localRotation = Quaternion.Euler(0f, 90f, 0f);                         // tiyələr uçuş müstəvisində fırlanır
            var m = Gadgets.BuildAxe(_axeSpin);
            m.localPosition = new Vector3(0f, 0.12f, 0f);
            _light = gameObject.AddComponent<Light>();
            _light.type = LightType.Point; _light.range = 4f; _light.intensity = 2.2f; _light.color = new Color(0.45f, 0.7f, 1f); _light.shadows = LightShadows.None;
            var em = Resources.Load<Material>("FX/M_Emissive");
            var tr = gameObject.AddComponent<TrailRenderer>();
            tr.time = 0.22f; tr.widthMultiplier = 0.16f; tr.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f); tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (em) { var mm = new Material(em); mm.SetColor("_BaseColor", new Color(0.5f, 0.75f, 1f)); mm.SetColor("_EmissionColor", new Color(0.3f, 0.6f, 1f) * 2.5f); tr.sharedMaterial = mm; }
        }

        void AxeAnimate()
        {
            if (_axeSpin) _axeSpin.Rotate(0f, 0f, -1080f * Time.deltaTime, Space.Self);
            if (Time.time >= _trailAt) { _trailAt = Time.time + 0.035f; HitFx.Motes(transform.position, new Color(0.45f, 0.72f, 1f), 1.2f, 0.18f, 0.3f); }
            if (Time.time >= _axeWhoosh) { _axeWhoosh = Time.time + 0.32f; ProcAudio.PlayAt(ProcAudio.Swipe(), transform.position, 0.45f, 22f); }
        }

        // ================================================================ Zaman Bombasının yerdəki modeli (məntiq: GameStateManager.TimeBomb.cs)
        public bool IsTimeBomb => Kind.Value == ThrowableKind.TimeBomb;
        Transform _hand; float _tickAt;

        void BuildTimeBombVisual()
        {
            var m = Gadgets.BuildTimeBomb(transform);
            _hand = m.Find("Hand");
            _light = gameObject.AddComponent<Light>();
            _light.type = LightType.Point; _light.range = 3.5f; _light.intensity = 1.8f; _light.color = new Color(0.4f, 1f, 0.55f); _light.shadows = LightShadows.None;
        }

        void TimeBombAnimate()
        {
            if (Time.time < _tickAt) return;
            _tickAt = Time.time + 1f;
            if (_hand) _hand.Rotate(0f, 0f, 30f, Space.Self);                          // əks istiqamətdə: zaman geri sayılır
            if (_light) _light.intensity = _light.intensity > 1.5f ? 1.1f : 1.8f;
            ProcAudio.PlayAt(ProcAudio.Tick(), transform.position, 0.6f, 14f);
        }
    }
}
