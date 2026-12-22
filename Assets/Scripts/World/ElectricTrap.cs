// Karantin Azərbaycan - elektrik tələsi (BO2): divardakı açar 1000 xala işə salınır (generator gücü lazımdır),
// 25 s küçəni elektrik qövsləri kəsir - zonaya girən zombi yanır (xal verilmir, BO2 kimi), oyunçuya da zərər var;
// sonra 50 s soyuyur. Vəziyyət WorldState.TrapEnd/TrapReady siyahılarındadır; qövslər hər peer-də çəkilir.
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Player;
using BakuQuarantine.Zombies;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class ElectricTrap : Interactable
    {
        public int Index;
        public int RequiredGenerator = -1;
        public Vector3 ZoneCenter, ZoneHalf;          // dünya mərkəzi, yarım ölçü (zona fırlanması ZoneRot)
        public Quaternion ZoneRot = Quaternion.identity;
        public Transform PostA, PostB;                // küçənin iki tərəfindəki dirəklər (qövslərin ucları)
        public Light Indicator;

        public const float ActiveTime = 25f, Cooldown = 50f;
        public static List<ElectricTrap> All => SceneRegistry.Get<ElectricTrap>(t => t.Index);

        ulong _activator = ulong.MaxValue;
        float _nextTick, _sparkAt;
        bool _visualOn;
        LineRenderer[] _arcs;
        Light _flash;
        AudioSource _hum;
        static Material _arcMat;

        bool Powered(WorldState w) => w == null || w.GeneratorOn(RequiredGenerator) || WorldState.TurbineNear(transform.position);

        public override string Prompt(InteractContext c)
        {
            var w = c.World;
            if (w == null) return "";
            if (!Powered(w)) return Loc.Get("need_power");
            if (w.TrapActive(Index)) return "";
            if (!w.TrapReady(Index)) return Loc.Get("trap_cooldown");
            return Price($"{Loc.Get("trap_activate")}: {Loc.Get("trap_electric")}", Cost);
        }

        public override bool ServerUse(InteractContext c)
        {
            var w = c.World;
            if (w == null || c.Stats == null || !Powered(w) || w.TrapActive(Index) || !w.TrapReady(Index)) return false;
            if (!c.Stats.TrySpend(Cost)) return false;
            _activator = c.ClientId;
            w.ServerActivateTrap(Index, ActiveTime, Cooldown);
            return true;
        }

        bool InZone(Vector3 p)
        {
            var l = Quaternion.Inverse(ZoneRot) * (p - ZoneCenter);
            return Mathf.Abs(l.x) <= ZoneHalf.x && Mathf.Abs(l.y) <= ZoneHalf.y && Mathf.Abs(l.z) <= ZoneHalf.z;
        }

        void Update()
        {
            var w = WorldState.Instance;
            bool on = w != null && w.TrapActive(Index);
            UpdateVisual(on, w);
            if (!on || w == null || !w.IsServer || Time.time < _nextTick) return;
            _nextTick = Time.time + 0.2f;
            foreach (var z in ZombieAI.Active.ToArray())
            {
                if (z == null || z.IsDead || !InZone(z.transform.position + Vector3.up * 0.5f)) continue;
                if (z.IsElite) { Combat.DamageZombie(z, 600f, _activator, HitZone.Torso, DamageKind.Electric, false); continue; }
                if (Combat.DamageZombie(z, 1e7f, _activator, HitZone.Torso, DamageKind.Electric, false))
                    Networking.GameStateManager.Instance?.ShockFxRpc(z.transform.position + Vector3.up, 1.2f);
            }
            foreach (var p in PlayerHealth.All)
                if (p != null && p.IsAlive && InZone(p.transform.position + Vector3.up * 0.5f)) p.ServerDamage(18f, false);
        }

        void UpdateVisual(bool on, WorldState w)
        {
            if (Indicator) Indicator.color = on ? new Color(0.3f, 0.7f, 1f) : (w != null && Powered(w) && w.TrapReady(Index)) ? new Color(0.2f, 1f, 0.3f) : new Color(1f, 0.15f, 0.1f);
            if (!on)
            {
                if (_visualOn && _arcs != null) { foreach (var a in _arcs) a.enabled = false; if (_flash) _flash.enabled = false; if (_hum) _hum.Stop(); }
                _visualOn = false;
                return;
            }
            _visualOn = true;
            if (PostA == null || PostB == null) return;
            if (_arcs == null) BuildArcs();
            if (_hum && !_hum.isPlaying) _hum.Play();
            // qövslər: dirəklər arasında 3 hündürlükdə titrəyən sınıq xətlər
            for (int i = 0; i < _arcs.Length; i++)
            {
                var a = _arcs[i];
                a.enabled = Random.value > 0.12f;
                float h = 0.5f + i * 0.7f;
                var p0 = PostA.position + Vector3.up * h; var p1 = PostB.position + Vector3.up * h;
                int n = a.positionCount;
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)(n - 1);
                    var p = Vector3.Lerp(p0, p1, t);
                    if (k > 0 && k < n - 1) p += Random.insideUnitSphere * 0.28f * Mathf.Sin(t * Mathf.PI);
                    a.SetPosition(k, p);
                }
            }
            if (_flash) { _flash.enabled = true; _flash.intensity = Random.Range(1.5f, 4f); }
            if (Time.time >= _sparkAt)
            {
                _sparkAt = Time.time + Random.Range(0.25f, 0.5f);
                var post = Random.value < 0.5f ? PostA : PostB;
                Vfx.Spawn("Zap", post.position + Vector3.up * 2.25f, Quaternion.identity, 0.6f, 0.7f);
            }
        }

        void BuildArcs()
        {
            if (_arcMat == null)
            {
                var em = Resources.Load<Material>("FX/M_Emissive");          // Fx.Chain ildırımı ilə eyni material
                if (em != null)
                {
                    _arcMat = new Material(em);
                    _arcMat.SetColor("_BaseColor", new Color(0.6f, 0.85f, 1f)); _arcMat.SetColor("_EmissionColor", new Color(0.5f, 0.8f, 1f) * 8f);
                }
            }
            _arcs = new LineRenderer[3];
            for (int i = 0; i < 3; i++)
            {
                var g = new GameObject("Arc" + i); g.transform.SetParent(transform, false);
                var lr = g.AddComponent<LineRenderer>();
                lr.positionCount = 12; lr.widthMultiplier = 0.045f; if (_arcMat) lr.sharedMaterial = _arcMat;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.useWorldSpace = true; lr.enabled = false;
                _arcs[i] = lr;
            }
            var fl = new GameObject("ArcLight"); fl.transform.position = ZoneCenter + Vector3.up * 1.2f; fl.transform.SetParent(transform, true);
            _flash = fl.AddComponent<Light>(); _flash.type = LightType.Point; _flash.color = new Color(0.5f, 0.8f, 1f); _flash.range = 9f; _flash.shadows = LightShadows.None;
            _hum = gameObject.AddComponent<AudioSource>();
            _hum.spatialBlend = 1f; _hum.maxDistance = 35f; _hum.rolloffMode = AudioRolloffMode.Linear; _hum.loop = true;
            _hum.clip = ProcAudio.Generator(); _hum.pitch = 1.8f; _hum.volume = 0.7f * GameSettings.SfxVolume;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = Matrix4x4.TRS(ZoneCenter, ZoneRot, Vector3.one);
            Gizmos.color = new Color(0.3f, 0.7f, 1f, 0.35f);
            Gizmos.DrawCube(Vector3.zero, ZoneHalf * 2f);
        }
    }
}
