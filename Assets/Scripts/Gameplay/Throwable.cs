// Baku Quarantine - atılmış qumbara / sirena (server fizikası, NetworkTransform ilə client-lərə).
// Sirena: 8 san ərzində radiusdakı zombiləri özünə çəkir (BO2 "monkey bomb" mexanikası), sonra partlayır.
using System.Collections.Generic;
using BakuQuarantine.Core;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Gameplay
{
    [RequireComponent(typeof(Rigidbody))]
    public class Throwable : NetworkBehaviour
    {
        public static readonly List<Throwable> ActiveDecoys = new List<Throwable>();

        public readonly NetworkVariable<ThrowableKind> Kind = new NetworkVariable<ThrowableKind>(ThrowableKind.Frag);

        public bool IsDecoy => Kind.Value == ThrowableKind.Decoy;

        ulong _owner;
        Vector3 _initVel;
        float _fuse, _explodeAt, _beep;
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
            if (IsServer)
            {
                _rb.isKinematic = false;
                _rb.linearVelocity = _initVel;
                _rb.angularVelocity = Random.insideUnitSphere * 8f;
                _explodeAt = Time.time + _fuse;
            }
            else _rb.isKinematic = true;
            if (IsDecoy) ActiveDecoys.Add(this);
            BuildVisual();
        }

        public override void OnNetworkDespawn() => ActiveDecoys.Remove(this);

        void BuildVisual()
        {
            var mat = Resources.Load<Material>("FX/M_Base");
            var emis = Resources.Load<Material>("FX/M_Emissive");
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

        void Update()
        {
            if (_light) _light.enabled = Mathf.Repeat(Time.time * 3f, 1f) < 0.5f;
            if (!IsSpawned || !IsServer) return;
            if (!IsDecoy && Time.time > _beep) { _beep = Time.time + 0.5f; }
            if (Time.time >= _explodeAt) Explode();
        }

        void Explode()
        {
            if (IsDecoy) Combat.ServerExplosion(transform.position, GameConfig.DecoyBlastRadius, GameConfig.DecoyBlastDamage, _owner, DamageKind.Explosive, false);
            else Combat.ServerExplosion(transform.position, GameConfig.GrenadeRadius, GameConfig.GrenadeMaxDamage, _owner, DamageKind.Explosive, true);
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
