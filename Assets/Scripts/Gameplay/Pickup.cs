// Baku Quarantine - yerdən götürülən obyektlər: power-up-lar (BO2), Kərkəs Şərbəti düşmələri (patron/xal)
// və Məzar Daşı. Server yaxınlığı yoxlayır; 15 san sonra yanıb-sönür, 26 san sonra yox olur (power-up).
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Gameplay
{
    public enum PickupType : byte { PowerUp, VultureAmmo, VulturePoints, Tombstone, VultureGas }

    public class Pickup : NetworkBehaviour
    {
        public static readonly List<Pickup> All = new List<Pickup>();

        public readonly NetworkVariable<PickupType> Type = new NetworkVariable<PickupType>(PickupType.PowerUp);
        public readonly NetworkVariable<PowerUpKind> Kind = new NetworkVariable<PowerUpKind>(PowerUpKind.MaxAmmo);
        public readonly NetworkVariable<ulong> OwnerId = new NetworkVariable<ulong>(ulong.MaxValue);   // Məzar Daşı sahibi

        // Məzar Daşı məlumatı (server)
        public int SavedPerks, SavedS0 = -1, SavedS1 = -1, SavedS2 = -1, SavedUpg, SavedAttach;

        float _spawnTime, _lifetime;
        Transform _visual;
        Renderer[] _renderers;
        Light _light;

        public void ServerInit(PickupType type, PowerUpKind kind, ulong owner, float lifetime)
        {
            Type.Value = type; Kind.Value = kind; OwnerId.Value = owner; _lifetime = lifetime;
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            _spawnTime = Time.time;
            if (_lifetime <= 0f) _lifetime = Type.Value == PickupType.Tombstone ? 9999f : Type.Value == PickupType.PowerUp ? GameConfig.PowerUpLifetime : Type.Value == PickupType.VultureGas ? GameConfig.VultureGasLife : 20f;
            BuildVisual();
            if (Type.Value == PickupType.PowerUp) GameEvents.PowerUpSpawned(Kind.Value, transform.position);
        }

        public override void OnNetworkDespawn() => All.Remove(this);

        void BuildVisual()
        {
            var mat = Resources.Load<Material>("FX/M_Emissive");
            var baseMat = Resources.Load<Material>("FX/M_Base");
            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);
            _visual.localPosition = Vector3.up * 0.9f;
            if (Type.Value == PickupType.VultureGas) { BuildGas(); return; }
            Color c; PrimitiveType shape; Vector3 scale;
            switch (Type.Value)
            {
                case PickupType.PowerUp: c = PowerUps.Colors[(int)Kind.Value]; shape = PrimitiveType.Cube; scale = new Vector3(0.35f, 0.35f, 0.12f); break;
                case PickupType.VultureAmmo: c = new Color(0.9f, 0.8f, 0.3f); shape = PrimitiveType.Cube; scale = new Vector3(0.18f, 0.12f, 0.1f); break;
                case PickupType.VulturePoints: c = new Color(0.4f, 1f, 0.5f); shape = PrimitiveType.Sphere; scale = Vector3.one * 0.16f; break;
                default: c = new Color(0.55f, 0.5f, 0.45f); shape = PrimitiveType.Cube; scale = new Vector3(0.5f, 0.8f, 0.15f); break;
            }
            var a = Resources.Load<GameObject>($"Pickups/{(Type.Value == PickupType.PowerUp ? PowerUps.Keys[(int)Kind.Value] : Type.Value.ToString())}");
            GameObject vis;
            if (a != null) vis = Instantiate(a, _visual, false);
            else
            {
                vis = GameObject.CreatePrimitive(shape);
                Destroy(vis.GetComponent<Collider>());
                vis.transform.SetParent(_visual, false);
                vis.transform.localScale = scale;
                var r = vis.GetComponent<Renderer>();
                var src = Type.Value == PickupType.Tombstone ? baseMat : mat;
                if (src) { var m = new Material(src); m.SetColor("_BaseColor", c); if (src == mat) m.SetColor("_EmissionColor", c * 3f); r.sharedMaterial = m; }
            }
            _renderers = _visual.GetComponentsInChildren<Renderer>();
            if (Type.Value == PickupType.PowerUp) Vfx.Attach("PowerUpGlow", transform, Vector3.up * 0.9f, 0.6f);   // BO2 kimi parıltı (prefab yoxdursa heç nə)
            if (Type.Value == PickupType.Tombstone) _visual.localPosition = Vector3.up * 0.4f;
            _light = _visual.gameObject.AddComponent<Light>();
            _light.type = LightType.Point; _light.range = Type.Value == PickupType.PowerUp ? 4f : 2f; _light.intensity = 2.5f;
            _light.color = Type.Value == PickupType.PowerUp ? new Color(0.4f, 1f, 0.4f) : c; _light.shadows = LightShadows.None;
        }

        /// <summary>Yaşıl qaz buludu: Kərkəs Şərbəti olan oyunçu içində dayananda zombilər onu görmür.</summary>
        void BuildGas()
        {
            _visual.localPosition = Vector3.up * 0.3f;
            var ps = _visual.gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.4f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.4f); main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.45f, 0.85f, 0.2f, 0.32f); main.maxParticles = 24; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 7f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = GameConfig.VultureGasRadius * 0.7f; sh.rotation = new Vector3(90f, 0f, 0f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var r = _visual.GetComponent<ParticleSystemRenderer>();
            var m = Resources.Load<Material>("FX/M_Smoke");
            if (m) r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderers = new Renderer[] { r };
            ps.Play();
        }

        /// <summary>BO2: Kərkəs düşmələrini və qazını yalnız bu içkisi olan oyunçu görür.</summary>
        bool VisibleToLocal()
        {
            if (Type.Value != PickupType.VultureAmmo && Type.Value != PickupType.VulturePoints && Type.Value != PickupType.VultureGas) return true;
            var me = PlayerHealth.Local;
            return me != null && Perks.Has(me.PerkMask.Value, Perks.Vulture);
        }

        void Update()
        {
            float age = Time.time - _spawnTime;
            if (_visual && Type.Value != PickupType.Tombstone && Type.Value != PickupType.VultureGas)
            {
                _visual.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
                _visual.localPosition = Vector3.up * (0.9f + Mathf.Sin(Time.time * 2f) * 0.08f);
            }
            // BO2: 15 san sonra yanıb-sönür
            bool blink = Type.Value == PickupType.PowerUp && age > GameConfig.PowerUpBlinkAfter;
            bool vis = !blink || Mathf.Repeat(age * (age > GameConfig.PowerUpLifetime - 4f ? 6f : 3f), 1f) < 0.6f;
            vis &= VisibleToLocal();
            if (_renderers != null) foreach (var r in _renderers) if (r) r.enabled = vis;
            if (_light) _light.enabled = vis;

            if (!IsSpawned || !IsServer) return;
            if (age > _lifetime) { NetworkObject.Despawn(true); return; }
            if (Type.Value == PickupType.VultureGas)
            {
                foreach (var p in PlayerHealth.All)
                    if (p.IsAlive && Perks.Has(p.PerkMask.Value, Perks.Vulture) &&
                        (p.transform.position - transform.position).sqrMagnitude < GameConfig.VultureGasRadius * GameConfig.VultureGasRadius)
                        p.ServerHide(GameConfig.VultureGasLinger);
                return;
            }
            foreach (var p in PlayerHealth.All)
            {
                if (!p.IsAlive || p.WhosWhoActive.Value) continue;
                if ((p.transform.position - transform.position).sqrMagnitude > GameConfig.PowerUpGrabRadius * GameConfig.PowerUpGrabRadius) continue;
                if (TryGrab(p)) { NetworkObject.Despawn(true); return; }
            }
        }

        bool TryGrab(PlayerHealth p)
        {
            var gs = GameStateManager.Instance;
            switch (Type.Value)
            {
                case PickupType.PowerUp:
                    gs?.ApplyPowerUp(Kind.Value, p.OwnerClientId, transform.position);
                    return true;
                case PickupType.VultureAmmo:
                    if (!Perks.Has(p.PerkMask.Value, Perks.Vulture)) return false;
                    var ws = p.GetComponent<WeaponSystem>();
                    if (ws != null) ws.VultureAmmoRpc();
                    return true;
                case PickupType.VulturePoints:
                    if (!Perks.Has(p.PerkMask.Value, Perks.Vulture)) return false;
                    p.GetComponent<PlayerStats>()?.AddPoints(Random.Range(2, 6) * 10);
                    return true;
                case PickupType.Tombstone:
                    if (p.OwnerClientId != OwnerId.Value) return false;
                    p.ServerRestoreFromTombstone(SavedPerks, SavedS0, SavedS1, SavedS2, SavedUpg, SavedAttach);
                    return true;
            }
            return false;
        }
    }
}
