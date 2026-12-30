// Baku Quarantine - atılmış qumbara / sirena (server fizikası, NetworkTransform ilə client-lərə).
// Sirena: 8 san ərzində radiusdakı zombiləri özünə çəkir, sonra partlayır.
// Semtex: ilk toxunduğu yerə (zombiyə də) yapışır, 2.4 s sonra partlayır. EMP: radiusdakı zombiləri 5 s dondurur (xal vermir).
// Təbərzin və Zaman Bombasının modeli Throwable.Axe.cs-dədir.
// Claymore: yerdə durur, 1 s sonra silahlanır, qarşısındakı konusa zombi girəndə istiqamətli partlayır; oyunçu başına 2.
using System.Collections.Generic;
using BakuQuarantine.Core;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Gameplay
{
    [RequireComponent(typeof(Rigidbody))]
    public partial class Throwable : NetworkBehaviour
    {
        public static readonly List<Throwable> ActiveDecoys = new List<Throwable>();

        public readonly NetworkVariable<ThrowableKind> Kind = new NetworkVariable<ThrowableKind>(ThrowableKind.Frag);

        public bool IsDecoy => Kind.Value == ThrowableKind.Decoy;
        public bool IsMine => Kind.Value == ThrowableKind.Claymore;
        public static readonly List<Throwable> ActiveMines = new List<Throwable>();
        public ulong Owner => _owner;
        Transform _stuckTo; Vector3 _stuckLocal; Quaternion _stuckRot; bool _stuck; float _spawnedAt;

        /// <summary>Server: oyunçunun minası limiti keçirsə ən köhnəsini sil.</summary>
        public static void ServerLimitMines(ulong owner, int keep)
        {
            var mine = ActiveMines.FindAll(m => m != null && m._owner == owner);
            for (int i = 0; i < mine.Count - keep; i++) if (mine[i] != null && mine[i].IsSpawned) mine[i].NetworkObject.Despawn(true);
        }

        ulong _owner;
        Vector3 _initVel;
        float _fuse, _explodeAt, _beep, _trailAt; Vector3 _trailP;
        Rigidbody _rb;
        Light _light;
        AudioSource _audio;

        public void ServerInit(ThrowableKind kind, ulong owner, Vector3 velocity, float fuse)
        {
            Kind.Value = kind; _owner = owner; _initVel = velocity; _fuse = fuse;
        }

        public override void OnNetworkSpawn()
        {
            _rb = GetComponent<Rigidbody>();
            _spawnedAt = Time.time;
            bool still = IsMine || IsAxe || IsTimeBomb;                 // fizika ilə uçmayanlar
            if (still && TryGetComponent<Collider>(out var col)) col.enabled = false;
            if (IsServer && !still)
            {
                _rb.isKinematic = false;
                _rb.linearVelocity = _initVel;
                _rb.angularVelocity = Random.insideUnitSphere * 8f;
                _explodeAt = Time.time + _fuse;
            }
            else
            {
                _rb.isKinematic = true;
                if (IsServer) _explodeAt = Time.time + _fuse;
            }
            if (IsDecoy) ActiveDecoys.Add(this);
            if (IsMine) ActiveMines.Add(this);
            if (IsAxe) Axes.Add(this);
            All.Add(this);
            BuildVisual();
        }

        /// <summary>Səhnədəki bütün atılmış əşyalar (Zaman Bombası qayıdanda silinir).</summary>
        public static readonly List<Throwable> All = new List<Throwable>();

        public override void OnNetworkDespawn() { ActiveDecoys.Remove(this); ActiveMines.Remove(this); Axes.Remove(this); All.Remove(this); }

        // Semtex: ilk toqquşmada yapışır (zombiyə dəyibsə onunla hərəkət edir)
        void OnCollisionEnter(Collision c)
        {
            if (!IsServer || _stuck) return;
            if (Kind.Value == ThrowableKind.Semtex)
            {
                _stuck = true;
                _rb.isKinematic = true;
                var z = c.collider.GetComponentInParent<BakuQuarantine.Zombies.ZombieAI>();
                _stuckTo = z != null ? z.transform : null;
                if (_stuckTo != null) { _stuckLocal = _stuckTo.InverseTransformPoint(transform.position); _stuckRot = Quaternion.Inverse(_stuckTo.rotation) * transform.rotation; }
                ProcAudio.PlayAt(ProcAudio.Hitmarker(), transform.position, 0.6f, 15f);
            }
            else if (Kind.Value == ThrowableKind.Emp && Time.time - _spawnedAt > 0.2f) _explodeAt = Mathf.Min(_explodeAt, Time.time + 0.15f);
        }

        void BuildVisual()
        {
            var mat = Resources.Load<Material>("FX/M_Base");
            var emis = Resources.Load<Material>("FX/M_Emissive");
            if (IsAxe) { BuildAxeVisual(); return; }
            if (IsTimeBomb) { BuildTimeBombVisual(); return; }
            if (IsMine || Kind.Value == ThrowableKind.Semtex || Kind.Value == ThrowableKind.Emp) { BuildGadget(mat, emis); return; }
            var model = ArtLibrary.Equipment(IsDecoy ? "decoy" : "frag");
            if (model != null)
            {
                var m = Instantiate(model, transform, false);
                foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
                if (IsDecoy) m.transform.localScale = Vector3.one * 0.6f;   // vitrin modeli ~24 sm - atılan əşya üçün kiçildilir
            }
            var body = GameObject.CreatePrimitive(IsDecoy ? PrimitiveType.Cylinder : PrimitiveType.Sphere);
            if (model != null) body.GetComponent<Renderer>().enabled = false;
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(transform, false);
            body.transform.localScale = IsDecoy ? new Vector3(0.12f, 0.08f, 0.12f) : new Vector3(0.09f, 0.11f, 0.09f);
            var r = body.GetComponent<Renderer>();
            if (mat) { r.sharedMaterial = mat; var mpb = new MaterialPropertyBlock(); mpb.SetColor("_BaseColor", IsDecoy ? new Color(0.7f, 0.1f, 0.08f) : new Color(0.22f, 0.26f, 0.18f)); r.SetPropertyBlock(mpb); }
            if (IsDecoy)
            {
                var top = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(top.GetComponent<Collider>());
                top.transform.SetParent(transform, false);
                top.transform.localPosition = new Vector3(0, 0.09f, 0); top.transform.localScale = Vector3.one * 0.06f;
                if (emis) { var m = new Material(emis); m.SetColor("_EmissionColor", new Color(1f, 0.15f, 0.1f) * 6f); top.GetComponent<Renderer>().sharedMaterial = m; }
                _light = gameObject.AddComponent<Light>();
                _light.type = LightType.Point; _light.range = 5f; _light.intensity = 3f; _light.color = new Color(1f, 0.15f, 0.1f); _light.shadows = LightShadows.None;
                _audio = gameObject.AddComponent<AudioSource>();
                _audio.spatialBlend = 1f; _audio.maxDistance = 40f; _audio.rolloffMode = AudioRolloffMode.Linear;
                _audio.clip = ProcAudio.Siren(); _audio.loop = true; _audio.volume = 0.6f; _audio.Play();
            }
        }

        /// <summary>Əldə göstərmək üçün model (işıqsız, səssiz): birinci şəxsdə atmazdan əvvəl.</summary>
        public static void BuildModel(ThrowableKind kind, Transform root)
        {
            var mat = Resources.Load<Material>("FX/M_Base"); var emis = Resources.Load<Material>("FX/M_Emissive");
            if (kind == ThrowableKind.Semtex || kind == ThrowableKind.Emp || kind == ThrowableKind.Claymore) { GadgetParts(kind, root, mat, emis); return; }
            var model = ArtLibrary.Equipment(kind == ThrowableKind.Decoy ? "decoy" : "frag");
            if (model != null) { var m = Instantiate(model, root, false); if (kind == ThrowableKind.Decoy) m.transform.localScale = Vector3.one * 0.6f; return; }
            var g = GameObject.CreatePrimitive(kind == ThrowableKind.Decoy ? PrimitiveType.Cylinder : PrimitiveType.Sphere); g.transform.SetParent(root, false); g.transform.localScale = new Vector3(0.07f, 0.09f, 0.07f);
            if (mat) { var r = g.GetComponent<Renderer>(); r.sharedMaterial = mat; var mpb = new MaterialPropertyBlock(); mpb.SetColor("_BaseColor", new Color(0.22f, 0.26f, 0.18f)); r.SetPropertyBlock(mpb); }
        }

        /// <summary>Semtex / EMP / Claymore görünüşü (sadə hissələr + yanıb-sönən işıq).</summary>
        void BuildGadget(Material mat, Material emis)
        {
            var led = GadgetParts(Kind.Value, transform, mat, emis);
            _light = gameObject.AddComponent<Light>();
            _light.type = LightType.Point; _light.range = IsMine ? 1.5f : 2.5f; _light.intensity = 2f; _light.color = led; _light.shadows = LightShadows.None;
        }

        static Color GadgetParts(ThrowableKind kind, Transform root, Material mat, Material emis)
        {
            void Part(PrimitiveType t, Vector3 p, Vector3 sc, Color c, bool glow = false)
            {
                var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(root, false); g.transform.localPosition = p; g.transform.localScale = sc;
                var r = g.GetComponent<Renderer>();
                if (glow && emis) { var m = new Material(emis); m.SetColor("_EmissionColor", c * 5f); r.sharedMaterial = m; }
                else if (mat) { r.sharedMaterial = mat; var mpb = new MaterialPropertyBlock(); mpb.SetColor("_BaseColor", c); r.SetPropertyBlock(mpb); }
            }
            Color led;
            switch (kind)
            {
                case ThrowableKind.Claymore:
                    Part(PrimitiveType.Cube, new Vector3(0, 0.09f, 0), new Vector3(0.22f, 0.13f, 0.04f), new Color(0.24f, 0.27f, 0.17f));      // gövdə
                    Part(PrimitiveType.Cylinder, new Vector3(-0.08f, 0.02f, -0.02f), new Vector3(0.012f, 0.03f, 0.012f), new Color(0.15f, 0.15f, 0.15f));
                    Part(PrimitiveType.Cylinder, new Vector3(0.08f, 0.02f, -0.02f), new Vector3(0.012f, 0.03f, 0.012f), new Color(0.15f, 0.15f, 0.15f));
                    led = new Color(1f, 0.1f, 0.05f);
                    Part(PrimitiveType.Sphere, new Vector3(0, 0.17f, 0.0f), Vector3.one * 0.02f, led, true);
                    break;
                case ThrowableKind.Semtex:
                    Part(PrimitiveType.Sphere, Vector3.zero, new Vector3(0.08f, 0.06f, 0.08f), new Color(0.75f, 0.68f, 0.5f));
                    led = new Color(1f, 0.1f, 0.05f);
                    Part(PrimitiveType.Sphere, new Vector3(0, 0.03f, 0), Vector3.one * 0.022f, led, true);
                    break;
                default:   // EMP
                    Part(PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.07f, 0.05f, 0.07f), new Color(0.2f, 0.22f, 0.26f));
                    led = new Color(0.2f, 0.6f, 1f);
                    Part(PrimitiveType.Cylinder, new Vector3(0, 0.052f, 0), new Vector3(0.05f, 0.004f, 0.05f), led, true);
                    break;
            }
            return led;
        }

        void Update()
        {
            if (IsAxe) { AxeAnimate(); if (IsSpawned && IsServer) AxeTick(); return; }
            if (IsTimeBomb) { TimeBombAnimate(); return; }
            if (_light) _light.enabled = Mathf.Repeat(Time.time * (IsMine ? 1.2f : 3f), 1f) < (IsMine ? 0.15f : 0.5f);
            if (!IsMine && Time.time >= _trailAt)
            {
                // uçuşda nazik tüstü izi, yerdə fitilin qığılcımı
                _trailAt = Time.time + (PerfTiers.Level == 0 ? 0.11f : 0.05f); var at = transform.position; float v = (at - _trailP).sqrMagnitude; _trailP = at;
                if (v > 0.03f) HitFx.Trail(at, 0.09f, 0.26f); else if (Kind.Value == ThrowableKind.Emp) HitFx.Motes(at, new Color(0.3f, 0.65f, 1f), 0.7f, 0.08f, 0.8f); else if (Random.value < 0.35f) HitFx.Motes(at, new Color(1f, 0.55f, 0.2f), 0.8f, 0.05f, 0.7f);
            }
            if (!IsSpawned || !IsServer) return;
            if (_stuck && _stuckTo != null)
            {
                var z = _stuckTo.GetComponent<BakuQuarantine.Zombies.ZombieAI>();
                transform.SetPositionAndRotation(_stuckTo.TransformPoint(_stuckLocal), _stuckTo.rotation * _stuckRot);
                if (z != null && z.IsDead && Time.time < _explodeAt - 0.6f) _stuckTo = null;     // zombi ölüb - yerə düşdüyü yerdə qalır
            }
            if (IsMine)
            {
                if (Time.time - _spawnedAt < GameConfig.ClaymoreArm) return;
                foreach (var z in BakuQuarantine.Zombies.ZombieAI.Active)
                {
                    if (z == null || z.IsDead) continue;
                    var d = z.transform.position - transform.position;
                    if (Mathf.Abs(d.y) > 1.6f) continue;
                    d.y = 0f;
                    if (d.sqrMagnitude > GameConfig.ClaymoreTrigger * GameConfig.ClaymoreTrigger) continue;
                    if (d.sqrMagnitude > 0.25f && Vector3.Dot(transform.forward, d.normalized) < 0.35f) continue;   // yalnız qarşısındakı konus
                    _explodeAt = Mathf.Min(_explodeAt, Time.time + 0.12f);
                    break;
                }
            }
            if (!IsDecoy && Time.time > _beep) { _beep = Time.time + 0.5f; }
            if (Time.time >= _explodeAt) Explode();
        }

        void Explode()
        {
            var pos = transform.position;
            switch (Kind.Value)
            {
                case ThrowableKind.Decoy:
                    Combat.ServerExplosion(pos, GameConfig.DecoyBlastRadius, GameConfig.DecoyBlastDamage, _owner, DamageKind.Explosive, false, GameConfig.DecoyBlastMin);
                    break;
                case ThrowableKind.Emp:
                    foreach (var z in BakuQuarantine.Zombies.ZombieAI.Active.ToArray())
                        if (z != null && !z.IsDead && Vector3.Distance(z.AimPoint, pos) <= GameConfig.EmpRadius) { z.ServerStun(GameConfig.EmpStun); z.ServerEmpHit(_owner); }
                    BakuQuarantine.Networking.GameStateManager.Instance?.ShockFxRpc(pos, GameConfig.EmpRadius);
                    BakuQuarantine.World.WorldState.Instance?.ServerEmp(pos);
                    break;
                case ThrowableKind.Claymore:
                    // istiqamətli: partlayış mərkəzi minanın 1.4 m qarşısında
                    Combat.ServerExplosion(pos + transform.forward * 1.4f + Vector3.up * 0.5f, GameConfig.ClaymoreRadius, GameConfig.ClaymoreDamage, _owner, DamageKind.Explosive, false, GameConfig.ClaymoreMin, GameConfig.MineBonus);
                    break;
                default:   // qumbara, Semtex
                    Combat.ServerExplosion(pos, GameConfig.GrenadeRadius, GameConfig.GrenadeMaxDamage, _owner, DamageKind.Explosive, true,
                        Kind.Value == ThrowableKind.Semtex ? GameConfig.SemtexMinDamage : GameConfig.GrenadeMinDamage, GameConfig.GrenadeBonus);
                    break;
            }
            NetworkObject.Despawn(true);
        }

        /// <summary>Zombi üçün: mövqeyə ən yaxın aktiv sirena (radiusda).</summary>
        public static Throwable NearestDecoy(Vector3 pos)
        {
            Throwable best = null; float bd = GameConfig.DecoyRadius * GameConfig.DecoyRadius;
            foreach (var d in ActiveDecoys)
            {
                if (d == null) continue;
                float s = (d.transform.position - pos).sqrMagnitude;
                if (s < bd) { bd = s; best = d; }
            }
            return best;
        }
    }
}
