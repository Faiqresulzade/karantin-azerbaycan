// Karantin Azərbaycan - küçə tələləri. Divardakı açar 1000 xala işə salınır, xal verilmir, oyunçuya da zərər var.
//  Elektrik: generator gücü lazımdır, 25 s küçəni qövslər kəsir - girən zombi dərhal ölür; sonra 50 s soyuyur.
//  Yanğın (Fire): qaz borusu, cərəyan istəmir, 20 s; girən zombi alışır və 1.4 s sonra ölür, odlu zombiyə təsir etmir; 45 s soyuyur.
// Vəziyyət WorldState.TrapEnd/TrapReady siyahılarındadır (Index hər iki növ üçün ümumidir); effektlər hər peer-də çəkilir.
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
        public bool Fire;
        public int RequiredGenerator = -1;
        public Vector3 ZoneCenter, ZoneHalf;          // dünya mərkəzi, yarım ölçü (zona fırlanması ZoneRot)
        public Quaternion ZoneRot = Quaternion.identity;
        public Transform PostA, PostB;                // küçənin iki tərəfindəki dirəklər (qövslərin ucları)
        public Light Indicator;

        public const float ActiveTime = 25f, Cooldown = 50f;
        float ActiveSecs => Fire ? GameConfig.FireTrapTime : ActiveTime;
        float CooldownSecs => Fire ? GameConfig.FireTrapCooldown : Cooldown;
        // yanan zombilər: ölüm vaxtı (server)
        readonly Dictionary<ZombieAI, float> _burning = new Dictionary<ZombieAI, float>();
        readonly List<ZombieAI> _tmp = new List<ZombieAI>();
        GameObject[] _flames;
        public static List<ElectricTrap> All => SceneRegistry.Get<ElectricTrap>(t => t.Index);

        ulong _activator = ulong.MaxValue;
        float _nextTick, _sparkAt;
        bool _visualOn;
        LineRenderer[] _arcs;
        Light _flash;
        AudioSource _hum;
        static Material _arcMat;

        bool Powered(WorldState w) => Fire || w == null || w.GeneratorOn(RequiredGenerator) || WorldState.TurbineNear(transform.position);

        public override string Prompt(InteractContext c)
        {
            var w = c.World;
            if (w == null) return "";
            if (!Powered(w)) return Loc.Get("need_power");
            if (w.TrapActive(Index)) return "";
            if (!w.TrapReady(Index)) return Loc.Get("trap_cooldown");
            return Price($"{Loc.Get("trap_activate")}: {Loc.Get(Fire ? "trap_fire" : "trap_electric")}", Cost);
        }

        public override bool ServerUse(InteractContext c)
        {
            var w = c.World;
            if (w == null || c.Stats == null || !Powered(w) || w.TrapActive(Index) || !w.TrapReady(Index)) return false;
            if (!c.Stats.TrySpend(Cost)) return false;
            _activator = c.ClientId;
            w.ServerActivateTrap(Index, ActiveSecs, CooldownSecs);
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
            if (Fire) UpdateFlames(on, w); else UpdateVisual(on, w);
            if (w == null || !w.IsServer) return;
            if (Fire) { FireTick(on); return; }
            if (!on || Time.time < _nextTick) return;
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

        // ================================================================ yanğın
        void FireTick(bool on)
        {
            // alışanlar zonadan çıxsa da yanıb ölür
            if (_burning.Count > 0)
            {
                _tmp.Clear();
                foreach (var kv in _burning) if (kv.Key == null || kv.Key.IsDead || !kv.Key.IsSpawned || Time.time >= kv.Value) _tmp.Add(kv.Key);
                foreach (var z in _tmp)
                {
                    _burning.Remove(z);
                    if (z != null && z.IsSpawned && !z.IsDead) Combat.DamageZombie(z, 1e7f, _activator, HitZone.Torso, DamageKind.Fire, false);
                }
            }
            if (!on || Time.time < _nextTick) return;
            _nextTick = Time.time + 0.25f;
            foreach (var z in ZombieAI.Active.ToArray())
            {
                if (z == null || z.IsDead || z.Special.Value == ZombieAI.SpecialBurner || !InZone(z.transform.position + Vector3.up * 0.5f)) continue;
                if (z.IsElite || z.IsGuest) { Combat.DamageZombie(z, GameConfig.FireTrapEliteDamage, _activator, HitZone.Torso, DamageKind.Fire, false); continue; }
                if (_burning.ContainsKey(z)) continue;
                _burning[z] = Time.time + GameConfig.FireTrapBurn;
                Networking.GameStateManager.Instance?.BurnFxRpc(z.NetworkObject, GameConfig.FireTrapBurn + 1.2f);
            }
            foreach (var p in PlayerHealth.All)
                if (p != null && p.IsAlive && InZone(p.transform.position + Vector3.up * 0.5f)) p.ServerDamage(GameConfig.FireTrapPlayerDamage, false);
        }

        void UpdateFlames(bool on, WorldState w)
        {
            if (Indicator) Indicator.color = on ? new Color(1f, 0.55f, 0.15f) : w != null && w.TrapReady(Index) ? new Color(0.2f, 1f, 0.3f) : new Color(1f, 0.15f, 0.1f);
            if (on != _visualOn)
            {
                _visualOn = on;
                if (on) BuildFlames();
                else
                {
                    if (_flames != null) foreach (var f in _flames) if (f) Destroy(f);
                    _flames = null;
                    if (_flash) _flash.enabled = false;
                    if (_hum) _hum.Stop();
                }
            }
            if (!on) return;
            if (_flash) _flash.intensity = 2.6f + Mathf.PerlinNoise(Time.time * 9f, Index) * 2.2f;
            if (Time.time >= _sparkAt && PostA != null && PostB != null)
            {
                // alov xətti boyunca közərti və arabir qara tüstü
                _sparkAt = Time.time + (PerfTiers.Level == 0 ? 0.12f : 0.05f); var at = Vector3.Lerp(PostA.position, PostB.position, Random.value); if (!HitFx.Near(at, 26f)) return;
                HitFx.Ember(at + Vector3.up * 0.3f); if (Random.value < 0.12f) HitFx.Exhaust(at + Vector3.up * 1.1f, Vector3.up, 0.6f, 0.3f);
            }
        }

        void BuildFlames()
        {
            if (PostA == null || PostB == null) return;
            if (_flash == null)
            {
                var fl = new GameObject("FlameLight"); fl.transform.position = ZoneCenter + Vector3.up * 0.6f; fl.transform.SetParent(transform, true);
                _flash = fl.AddComponent<Light>(); _flash.type = LightType.Point; _flash.color = new Color(1f, 0.5f, 0.15f); _flash.range = 10f; _flash.shadows = LightShadows.None;
                _hum = gameObject.AddComponent<AudioSource>();
                _hum.spatialBlend = 1f; _hum.maxDistance = 30f; _hum.rolloffMode = AudioRolloffMode.Linear; _hum.loop = true;
                _hum.clip = ProcAudio.Flames(); _hum.volume = 0.8f * GameSettings.SfxVolume;
            }
            _flash.enabled = true; _hum.Play();
            ProcAudio.PlayAt(ProcAudio.Ignite(), ZoneCenter, 1f, 35f);
            // alovlar boru boyunca, ~1.4 m aralıqla (ən çoxu 7 - telefon üçün)
            var a = PostA.position; var b = PostB.position;
            int n = Mathf.Clamp(Mathf.RoundToInt(Vector3.Distance(a, b) / 1.4f), 2, 7);
            _flames = new GameObject[n];
            for (int i = 0; i < n; i++)
            {
                var g = new GameObject("Flame" + i); g.transform.SetParent(transform, false);
                g.transform.SetPositionAndRotation(Vector3.Lerp(a, b, (i + 0.5f) / n) + Vector3.up * 0.05f, Quaternion.identity);
                if (Vfx.Attach("FireFloor", g.transform, Vector3.zero, 0.9f) == null) Vfx.Attach("Burn", g.transform, Vector3.up * 0.4f, 1f);
                _flames[i] = g;
            }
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
                for (int i = 0; i < 2; i++)
                {
                    var side = i == 0 ? PostA : PostB; var sp = side.position + Vector3.up * (0.5f + Random.Range(0, _arcs.Length) * 0.7f); if (!HitFx.Near(sp, 26f)) continue;
                    HitFx.Shower(sp, ((i == 0 ? PostB : PostA).position - side.position).normalized * 0.6f + Random.insideUnitSphere * 0.5f, 9f, 4f, new Color(0.5f, 0.78f, 1f));
                    QuadFx.Fire.Face(QuadFx.Arc + Random.Range(0, 2), sp, Vector3.zero, 0.4f, 0.75f, 0.12f, new Color(0.5f, 0.78f, 1f), 0.9f, Random.Range(0f, 360f));
                }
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
