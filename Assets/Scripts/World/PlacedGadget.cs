// Karantin Azərbaycan - yerə qoyulmuş avadanlıq (server): turbin cərəyan verir və yeyilir, turel cərəyanla atəş açır,
// platforma üstünə çıxan zombiləri havaya atır, yerə sancılmış qalxan arxasındakı oyunçunu qoruyur. Sahibi yaxınlaşıb düymə ilə geri götürə bilər (qalan ömrü ilə).
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using BakuQuarantine.Zombies;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class PlacedGadget : NetworkBehaviour
    {
        public static readonly List<PlacedGadget> Active = new List<PlacedGadget>();

        public readonly NetworkVariable<Gadget> Kind = new NetworkVariable<Gadget>(Gadget.None);
        public readonly NetworkVariable<float> Charge = new NetworkVariable<float>(1f);
        public readonly NetworkVariable<ulong> Owner = new NetworkVariable<ulong>(ulong.MaxValue);
        /// <summary>Turel: cərəyan var; platforma: hazırdır.</summary>
        public readonly NetworkVariable<bool> On = new NetworkVariable<bool>(false);
        public readonly NetworkVariable<Vector3> AimAt = new NetworkVariable<Vector3>(Vector3.zero);

        float _charge = 1f, _next, _syncAt, _checkAt, _spin;
        ZombieAI _target;
        Transform _model, _spinT, _head, _plate; Renderer _lamp; LineRenderer _tracer; float _tracerOff, _plateKick;
        AudioSource _audio;

        public void ServerInit(Gadget kind, ulong owner, float charge) { Kind.Value = kind; Owner.Value = owner; Charge.Value = _charge = Mathf.Clamp01(charge); }
        public float ChargeNow => _charge;
        public void ServerRepair() { if (IsServer) _charge = 1f; }

        /// <summary>Yerə sancılmış qalxan zərbə ilə oyunçunun arasındadırsa zərbəni o udur (server).</summary>
        public static bool ShieldBlocks(Vector3 from, Vector3 to, float dmg)
        {
            for (int i = 0; i < Active.Count; i++)
            {
                var g = Active[i];
                if (g == null || !g.IsSpawned || g.Kind.Value != Gadget.Shield) continue;
                // parça (yerüstü) qalxanın 0.9 m enli xəttini kəsirmi
                var t = g.transform; var a = t.InverseTransformPoint(from); var b = t.InverseTransformPoint(to);
                if (Mathf.Abs(b.z) > 1.7f || a.z * b.z >= 0f) continue;
                float x = Mathf.Lerp(a.x, b.x, a.z / (a.z - b.z));
                if (Mathf.Abs(x) > 0.6f) continue;
                g._charge -= dmg / GameConfig.ShieldHp;
                g.ClangRpc();
                return true;
            }
            return false;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void ClangRpc() => ProcAudio.PlayAt(ProcAudio.BoardSlam(), transform.position + Vector3.up * 0.6f, 0.7f, 18f);

        public override void OnNetworkSpawn() => Active.Add(this);
        public override void OnNetworkDespawn() => Active.Remove(this);
        public override void OnDestroy() { Active.Remove(this); base.OnDestroy(); }

        public static PlacedGadget Of(ulong owner, Gadget kind)
        {
            foreach (var g in Active) if (g != null && g.IsSpawned && g.Owner.Value == owner && g.Kind.Value == kind) return g;
            return null;
        }

        /// <summary>Oyunçunun yaxınlığındakı öz avadanlığı.</summary>
        public static PlacedGadget NearOwn(ulong owner, Vector3 pos)
        {
            for (int i = 0; i < Active.Count; i++)
            {
                var g = Active[i];
                if (g != null && g.Owner.Value == owner && (g.transform.position - pos).sqrMagnitude < 2.4f * 2.4f) return g;
            }
            return null;
        }

        void Update()
        {
            if (!IsSpawned) return;
            if (_model == null && Kind.Value != Gadget.None) BuildVisual();
            Animate();
            if (IsServer) ServerTick();
        }

        void ServerTick()
        {
            float dt = Time.deltaTime;
            switch (Kind.Value)
            {
                case Gadget.Turbine: _charge -= dt / GameConfig.TurbineLife; if (!On.Value) On.Value = true; break;
                case Gadget.Turret: TurretTick(); break;
                case Gadget.Launcher: LauncherTick(); break;
            }
            if (Time.time >= _syncAt) { _syncAt = Time.time + 0.5f; Charge.Value = Mathf.Max(0f, _charge); }
            if (_charge <= 0f) ServerBreak();
        }

        /// <summary>Ömrü bitdi və ya EMP: dağılır (dəzgahdan yenisi pulsuzdur).</summary>
        public void ServerBreak()
        {
            if (!IsServer || !IsSpawned) return;
            GameStateManager.Instance?.ShockFxRpc(transform.position + Vector3.up * 0.6f, 1.2f);
            PlayerStats.ForClient(Owner.Value)?.NoticeRpc("gd_broken", (int)Kind.Value);
            NetworkObject.Despawn(true);
        }

        // ---------------------------------------------------------------- turel
        void TurretTick()
        {
            if (Time.time >= _checkAt)
            {
                _checkAt = Time.time + 0.3f;
                bool p = WorldState.Instance != null && WorldState.Instance.PowerAt(transform.position);
                if (On.Value != p) On.Value = p;
                _target = p ? FindTarget() : null;
            }
            if (!On.Value || _target == null || _target.IsDead || Time.time < _next) return;
            _next = Time.time + GameConfig.TurretInterval;
            _charge -= GameConfig.TurretInterval / GameConfig.TurretFireLife;
            var at = _target.AimPoint;
            AimAt.Value = at;
            int round = GameStateManager.Instance != null ? GameStateManager.Instance.Round.Value : 1;
            Combat.DamageZombie(_target, GameConfig.TurretDamage + GameConfig.TurretDamagePerRound * round, Owner.Value, HitZone.Torso, DamageKind.Bullet);
            ShotRpc(at);
        }

        ZombieAI FindTarget()
        {
            ZombieAI best = null; float bd = GameConfig.TurretRange * GameConfig.TurretRange;
            var from = transform.position + Vector3.up * 0.85f;
            for (int i = 0; i < ZombieAI.Active.Count; i++)
            {
                var z = ZombieAI.Active[i];
                if (z == null || z.IsDead) continue;
                float d = (z.AimPoint - from).sqrMagnitude;
                if (d >= bd || Physics.Linecast(from, z.AimPoint, Layers.EnvMask, QueryTriggerInteraction.Ignore)) continue;
                bd = d; best = z;
            }
            return best;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void ShotRpc(Vector3 at)
        {
            var from = _head != null ? _head.position + _head.forward * 0.6f : transform.position + Vector3.up * 0.8f;
            ProcAudio.PlayAt(ProcAudio.Gunshot(WeaponClass.Lmg), from, 0.5f, 32f);
            if (_tracer) { _tracer.SetPosition(0, from); _tracer.SetPosition(1, at); _tracer.enabled = true; _tracerOff = Time.time + 0.05f; }
        }

        // ---------------------------------------------------------------- platforma
        void LauncherTick()
        {
            bool ready = Time.time >= _next;
            if (On.Value != ready) On.Value = ready;
            if (!ready || Time.time < _checkAt) return;
            _checkAt = Time.time + 0.1f;
            bool step = false;
            var c = transform.position;
            foreach (var z in ZombieAI.Active) if (z != null && !z.IsDead && Flat(z.transform.position - c) < 0.75f && Mathf.Abs(z.transform.position.y - c.y) < 1.2f) { step = true; break; }
            if (!step) return;
            _next = Time.time + GameConfig.LauncherCooldown;
            int n = 0;
            foreach (var z in ZombieAI.Active.ToArray())
            {
                if (z == null || z.IsDead || Flat(z.transform.position - c) > GameConfig.LauncherRadius || Mathf.Abs(z.transform.position.y - c.y) > 1.5f) continue;
                if (z.IsElite) { Combat.DamageZombie(z, z.Health * 0.1f + 200f, Owner.Value, HitZone.Torso, DamageKind.Explosive); continue; }
                if (Combat.DamageZombie(z, z.Health + 1f, Owner.Value, HitZone.Torso, DamageKind.Explosive)) { z.ServerLaunch(transform.forward); n++; }
            }
            _charge -= 1f / GameConfig.LauncherUses;
            LaunchRpc();
        }

        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

        [Rpc(SendTo.ClientsAndHost)]
        void LaunchRpc()
        {
            _plateKick = 1f;
            ProcAudio.PlayAt(ProcAudio.BladeLaunch(), transform.position, 1f, 30f);
            Vfx.Spawn("Dust", transform.position + Vector3.up * 0.2f, Quaternion.identity, 1.2f, 1.2f, 0.05f);
        }

        // ---------------------------------------------------------------- görünüş
        void BuildVisual()
        {
            _model = Gadgets.Build(Kind.Value, transform);
            if (Kind.Value == Gadget.Shield)
            {
                _model.localPosition = new Vector3(0f, 0.55f, 0f); _model.localScale = new Vector3(1.4f, 1f, 1.4f);
                if (IsServer)
                {
                    // zombilər sancılmış qalxanın yanından keçir (dar yerdə keçid bağlanır)
                    var ob = gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                    ob.shape = UnityEngine.AI.NavMeshObstacleShape.Box; ob.center = new Vector3(0f, 0.6f, 0f); ob.size = new Vector3(0.95f, 1.2f, 0.18f); ob.carving = true;
                }
            }
            _spinT = _model.Find("Spin"); _head = _model.Find("Head"); _plate = _model.Find("Plate");
            foreach (var r in _model.GetComponentsInChildren<Renderer>()) if (r.name == "Lamp") _lamp = r;
            if (Kind.Value == Gadget.Turret)
            {
                _tracer = gameObject.AddComponent<LineRenderer>(); _tracer.positionCount = 2; _tracer.widthMultiplier = 0.03f; _tracer.enabled = false;
                _tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var m = Resources.Load<Material>("FX/M_Emissive"); if (m) _tracer.sharedMaterial = m;
            }
            else if (Kind.Value == Gadget.Turbine)
            {
                _audio = gameObject.AddComponent<AudioSource>(); _audio.clip = ProcAudio.Generator(); _audio.loop = true; _audio.spatialBlend = 1f;
                _audio.rolloffMode = AudioRolloffMode.Linear; _audio.maxDistance = 16f; _audio.volume = 0.35f * GameSettings.SfxVolume; _audio.pitch = 1.3f; _audio.Play();
            }
        }

        void Animate()
        {
            if (_model == null) return;
            if (_tracer && _tracer.enabled && Time.time >= _tracerOff) _tracer.enabled = false;
            // lampa: işləyir - daimi, ömrü azdır - yanıb-sönür, cərəyan yoxdur - sönük
            if (_lamp) { bool l = On.Value && (Charge.Value > 0.2f || Mathf.Repeat(Time.time, 0.5f) < 0.25f); if (_lamp.enabled != l) _lamp.enabled = l; }
            if (_spinT) { _spin += Time.deltaTime * Mathf.Lerp(250f, 900f, Charge.Value); _spinT.localRotation = Quaternion.Euler(0, 0, _spin); }
            if (_head)
            {
                var want = On.Value && AimAt.Value != Vector3.zero ? Quaternion.LookRotation(AimAt.Value - _head.position) : transform.rotation * Quaternion.Euler(On.Value ? 0f : 22f, 0, 0);
                _head.rotation = Quaternion.Slerp(_head.rotation, want, Time.deltaTime * 14f);
            }
            if (_plate)
            {
                _plateKick = Mathf.MoveTowards(_plateKick, 0f, Time.deltaTime * 1.4f);
                _plate.localPosition = new Vector3(0, 0.1f + _plateKick * 0.55f, 0); _plate.localRotation = Quaternion.Euler(-_plateKick * 35f, 0, 0);
            }
        }
    }
}
