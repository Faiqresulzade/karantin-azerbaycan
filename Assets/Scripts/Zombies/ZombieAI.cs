// Baku Quarantine - zombi süni intellekti. Server avtoritetlidir; client-lərə NetworkTransform + vəziyyət dəyişənləri.
//  - doğulma: yerdən qalxma (riser) və ya binanın içindən pəncərəyə gəlib taxtaları qoparıb içəri dırmaşma
//  - sürət: yeriyən / qaçan / sprint (klassik düsturu), partlayış ayaqları qopararsa sürünən
//  - hədəf: ən yaxın canlı oyunçu, yaxında sirena varsa ona; uzaqda qalarsa oyunçulara yaxın yerdə yenidən doğulur
//  - büdrəmə, yıxılıb qalxma, baxınma: ZombieAI.Moves.cs
//  - parçalanma: qol qopması, başın partlaması (ayarlarda azaldıla bilər), ayaqlar (sürünən)
//  - görünüş: import olunan model (Resources/Characters/Zombies, Animator) və ya primitiv model prosedur animasiya ilə
using System.Collections.Generic;
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using BakuQuarantine.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace BakuQuarantine.Zombies
{
    public enum ZombiePhase : byte { Rising, ToWindow, Tearing, Climbing, Chasing, Dead, Locking }

    [RequireComponent(typeof(NavMeshAgent))]
    public partial class ZombieAI : NetworkBehaviour
    {
        public const byte LostArmL = 1, LostArmR = 2, LostHead = 4, LostLegs = 8;
        public static readonly List<ZombieAI> Active = new List<ZombieAI>();

        public bool IsBoss;

        public readonly NetworkVariable<bool> Dead = new NetworkVariable<bool>(false);
        public readonly NetworkVariable<ZombieGait> Gait = new NetworkVariable<ZombieGait>(ZombieGait.Walk);
        public readonly NetworkVariable<ZombiePhase> Phase = new NetworkVariable<ZombiePhase>(ZombiePhase.Chasing);
        public readonly NetworkVariable<byte> AttackCount = new NetworkVariable<byte>(0);
        public readonly NetworkVariable<byte> Lost = new NetworkVariable<byte>(0);
        /// <summary>Partlayışla ölüm: cəsədin atılma sürəti (m/s). Sıfırdırsa adi ölüm animasiyası (client ragdoll qurur).</summary>
        public readonly NetworkVariable<Vector3> DeathPush = new NetworkVariable<Vector3>(Vector3.zero);
        /// <summary>Görünüş: 0 = server hələ deməyib (bədən öz modelini göstərir), qalanı = serverdəki bədənin Skin-i + 1.</summary>
        public readonly NetworkVariable<byte> Variant = new NetworkVariable<byte>(0);
        /// <summary>Hovuzdakı nömrə: bədənin modeli bir dəfə qurulur və ömürləri boyu qalır (ZombiePool.Warm).</summary>
        [System.NonSerialized] public byte Skin;
        /// <summary>Xüsusi düşmən: 0 adi, 1 partlayan, 2 sıçrayan, 3 yanıq (ana menyuda açılır).</summary>
        public readonly NetworkVariable<byte> Special = new NetworkVariable<byte>(0);
        public const byte SpecialExploder = 1, SpecialJumper = 2, SpecialBurner = 3;
        public const byte SpecialHooker = 4, SpecialGhost = 5, SpecialVolt = 6;      // qonaq düşmənlər (ZombieAI.Guests.cs)
        float _fuseAt = -1f, _leapAt, _leapStart, _leapDur; Vector3 _leapFrom, _leapTo; bool _leaping;

        /// <summary>Server: spawnerdən sonra xüsusi düşmən et (can, sürət).</summary>
        public void ServerMakeSpecial(byte kind)
        {
            if (!IsServer || IsBoss) return;
            CancelMove();                                   // yarımçıq büdrəmə Act-ı tuturdu, qonaq düşmən onu özü işlədir
            Special.Value = kind;
            switch (kind)
            {
                case SpecialExploder: _maxHp *= 0.8f; Gait.Value = ZombieGait.Run; break;
                case SpecialJumper: _maxHp *= 0.6f; Gait.Value = ZombieGait.Sprint; _speedMul *= 1.12f; break;
                case SpecialBurner: _maxHp *= 1.4f; Gait.Value = ZombieGait.Run; break;
                default: InitGuest(kind); break;
            }
            _hp = _maxHp; _fuseAt = -1f; _leaping = false; _leapAt = Time.time + Random.Range(2f, 4f);
            ApplySpeed();
        }

        /// <summary>Partlayan: ölüm anında / oyunçuya çatanda partlayır - öz bədəni parçalanır, yaxındakı zombilər də ölür
        /// (öldürənə xal), oyunçulara məsafəyə görə 70-25 zərər (Zərbə Dalğası içkisi qoruyur). Zəncirvari partlayış mümkündür.</summary>
        void ServerBloaterBlast(ulong attacker)
        {
            var pos = transform.position + Vector3.up * 0.9f;
            ServerExplosionDeath(pos - transform.forward * 0.4f, 1.5f);
            Lost.Value |= LostArmL | LostArmR | LostHead;
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || !p.IsAlive || Perks.Has(p.PerkMask.Value, Perks.Flopper)) continue;
                float d = Vector3.Distance(p.transform.position + Vector3.up, pos);
                if (d < 3.4f) p.ServerDamage(Mathf.Lerp(70f, 25f, d / 3.4f), true);
            }
            Combat.ServerExplosion(pos, 4f, 900f, attacker, DamageKind.Explosive, false);
        }

        /// <summary>Oyunçuya çatan partlayan özünü partladır: adi ölüm yolu (xal yoxdur), o da partlayışı çağırır.</summary>
        void ServerSelfDetonate()
        {
            if (Dead.Value) return;
            ServerDamage(_hp + 1f, ulong.MaxValue, HitZone.Torso, DamageKind.Explosive);
        }
        public readonly NetworkVariable<bool> Stunned = new NetworkVariable<bool>(false);
        /// <summary>Boss: kaska hələ başdadır (başa atəşin yalnız 25%-i keçir).</summary>
        public readonly NetworkVariable<bool> Helmet = new NetworkVariable<bool>(true);

        public bool IsDead => Dead.Value;
        public bool IsCrawler => Gait.Value == ZombieGait.Crawl;
        public float Health => _hp;
        public float MaxHealth => _maxHp;
        public Vector3 AimPoint => IsDown && _vis != null && _vis.TryChestPoint(out var c) ? c : transform.position + Vector3.up * (IsCrawler ? 0.35f : IsBoss ? 1.45f : 1.08f);
        public BarricadeWindow Window => _window;
        /// <summary>Baş nöqtəsi (Qartal Gözü): aktiv modelin baş zonası, tapılmasa hündürlüyə görə.</summary>
        public Vector3 HeadPoint
        {
            get
            {
                if (_vis != null && _vis.TryHeadPoint(out var p)) return p;
                return transform.position + Vector3.up * (IsCrawler ? 0.45f : IsBoss ? 2.3f : 1.62f);
            }
        }

        NavMeshAgent _agent;
        ZombieVisual _vis;
        public ZombieVisual Visual => _vis;
        Collider[] _colliders;
        // server
        float _hp, _maxHp, _repathAt, _attackAt, _deadAt, _stunUntil, _phaseUntil, _phaseStart, _farFor, _tearAt, _speedMul = 1f;
        BarricadeWindow _window;
        ZombieSpawner _spawner;
        PlayerHealth _target;
        Vector3 _climbFrom, _climbTo;
        int _round;
        // boss
        float _helmetHp, _nextLockAt, _lockGiveUp;
        Interactable _lockTarget; int _lockSkip = -1;

        void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _vis = GetComponent<ZombieVisual>();
            _colliders = GetComponentsInChildren<Collider>(true);
        }

        public override void OnNetworkSpawn()
        {
            Active.Add(this);
            _agent.enabled = false;
            Dead.OnValueChanged += OnDeadChanged;
            SetColliders(!Dead.Value);
            if (_vis) _vis.ResetVisual();
        }

        public override void OnNetworkDespawn()
        {
            Active.Remove(this);
            Dead.OnValueChanged -= OnDeadChanged;
            if (_agent) _agent.enabled = false;
        }

        void OnDeadChanged(bool o, bool n)
        {
            SetColliders(!n);
            if (!n && _vis) _vis.ResetVisual();
        }

        void SetColliders(bool on)
        {
            if (_vis != null) { _vis.SetHitboxes(on); return; }
            foreach (var c in _colliders) if (c) c.enabled = on;
        }

        // ================================================================ server: başlanğıc
        /// <summary>window != null: binanın içindən pəncərəyə gəlir; əks halda yerdən qalxır.</summary>
        public void ServerScaleHealth(float k) { _maxHp *= k; _hp = _maxHp; }

        public void ServerInit(ZombieSpawner spawner, int round, ZombieGait gait, BarricadeWindow window, bool keepHealth = false)
        {
            _spawner = spawner; _round = Mathf.Max(1, round);
            Dead.Value = false; Stunned.Value = false;
            if (!keepHealth)
            {
                _maxHp = IsBoss ? BossHealth(_round) : GameConfig.ZombieHealth(_round);
                if (GameStateManager.Instance != null && GameStateManager.Instance.Rules.Easy) _maxHp *= GameConfig.EasyHealth;
                _hp = _maxHp;
                Lost.Value = 0;
                DeathPush.Value = Vector3.zero;
                Special.Value = 0; ResetGuest();
                Variant.Value = (byte)(Skin + 1);           // eyni bədən = eyni model: doğulanda Instantiate yoxdur
            }
            _fuseAt = -1f; _leaping = false; _hasDest = false; CancelMove();
            Gait.Value = IsBoss ? ZombieGait.Run : gait;
            if (IsBoss && !keepHealth)
            {
                _helmetHp = _maxHp * GameConfig.BossHelmetFrac;
                Helmet.Value = true;
                _lockTarget = null; _lockSkip = -1;
                _nextLockAt = Time.time + 10f;
            }
            _speedMul = Random.Range(0.92f, 1.08f) * (_round <= GameConfig.EasyRounds && gait == ZombieGait.Run ? 0.85f : 1f);   // 6-10: yüngül qaçış
            _deadAt = 0; _attackAt = Time.time + 0.6f; _farFor = 0f; _stunUntil = 0f; _idleFor = _offMesh = 0f; _idleAt = transform.position; if (!keepHealth) _noFocusUntil = _focusFor = 0f;
            _window = window;
            if (window != null && window.Outside != null)
            {
                _agent.enabled = false;
                transform.position = window.Outside.position;
                Phase.Value = ZombiePhase.ToWindow;
                _tearAt = 0f;
            }
            else
            {
                Phase.Value = ZombiePhase.Rising;
                _phaseStart = Time.time; _phaseUntil = Time.time + RiseTime;
                EnableAgentAt(transform.position);
                if (_agent.isOnNavMesh) _agent.isStopped = true;
            }
            ApplySpeed();
        }

        /// <summary>Avtomatik testlər və şəkil çəkilişi gözləməsin deyə qısaldır; oyunda həmişə 1.</summary>
        public static float RiseScale = 1f;
        /// <summary>Yerdən çıxma müddəti (server və görünüş eyni dəyəri işlədir).</summary>
        public float RiseTime => IsBoss ? GameConfig.BossRiseTime : GameConfig.RiseTime(Gait.Value) * RiseScale;

        /// <summary>Raundun sonuncu zombisi sürətlənir (GameConfig.LastRunner).</summary>
        public void ServerLastRunner(ZombieGait to)
        {
            if (!IsServer || Dead.Value || IsBoss || IsGuest || IsCrawler || Special.Value != 0 || Gait.Value == ZombieGait.Sprint || Gait.Value == to || Phase.Value != ZombiePhase.Chasing) return;
            Gait.Value = to; ApplySpeed();
        }

        public static float BossHealth(int round) => GameConfig.ZombieHealth(round) * 14f + 3000f;

        void EnableAgentAt(Vector3 p)
        {
            if (NavMesh.SamplePosition(p, out var hit, 4f, NavMesh.AllAreas)) p = hit.position;
            transform.position = p;
            _hasDest = false;                               // agent yenidən qoşulur: köhnə yol yoxdur
            _agent.enabled = true;
            if (_agent.isOnNavMesh) _agent.Warp(p);
            _agent.acceleration = 24f; _agent.angularSpeed = 600f; _agent.autoBraking = false;
            _agent.stoppingDistance = GameConfig.ZombieAttackRange * 0.75f;
        }

        // Hədəf az tərpənibsə və yol sağlamdırsa yenidən hesablanmır (sürüdə ən bahalı iş). Yaxında (5 m) həmişə təzələnir ki, zərbə
        // məsafəsi dəqiq qalsın; ən çoxu 1.2 s-dən bir yenə soruşulur - açılan qapı/maneə NavMesh-i kəsəndə isPathStale demir.
        Vector3 _lastDest; bool _hasDest; float _destAt;
        void GoTo(Vector3 d)
        {
            if (_hasDest && Time.time - _destAt < 1.2f && (d - _lastDest).sqrMagnitude < 0.16f && (d - transform.position).sqrMagnitude > 25f
                && _agent.hasPath && !_agent.isPathStale && _agent.pathStatus == NavMeshPathStatus.PathComplete) return;
            _lastDest = d; _destAt = Time.time; _hasDest = true;
            _agent.SetDestination(d);
        }

        void ApplySpeed()
        {
            float s = IsBoss ? GameConfig.BossSpeed : IsGuest ? GuestSpeed : GameConfig.GaitSpeed(Gait.Value) * _speedMul * (Time.time < _catchUntil && (Gait.Value == ZombieGait.Walk || Gait.Value == ZombieGait.Run) ? CatchUp : 1f);
            if (_agent) _agent.speed = s;
            if (_agent) _agent.height = IsCrawler ? 0.7f : IsBoss ? 2.6f : 1.8f;
        }

        // ================================================================ server: zərər
        public bool ServerDamage(float dmg, ulong attacker, HitZone zone, DamageKind kind)
        {
            if (!IsServer || Dead.Value) return false;
            if (IsElite)
            {
                bool ballistic = kind == DamageKind.Bullet || kind == DamageKind.Melee;
                if (zone == HitZone.Head && Helmet.Value && ballistic)
                {
                    // kaska: zərərin çoxunu udur, sınanda baş açılır
                    _helmetHp -= dmg;
                    dmg *= GameConfig.BossHelmetPassThrough;
                    if (_helmetHp <= 0f) Helmet.Value = false;
                }
                else if (zone != HitZone.Head && kind == DamageKind.Bullet) dmg *= GameConfig.BossBodyArmor;   // gövdə zirehi
            }
            if (Special.Value == SpecialBurner && kind == DamageKind.Fire) dmg *= 0.1f;      // yanıq oda davamlıdır
            if (IsGuest) dmg = GuestDamage(dmg, zone, kind);
            _hp -= dmg;
            if (_hp > 0f)
            {
                // qol qopması (yalnız görünüş; ayar client-də yoxlanır)
                if (zone == HitZone.Arm && dmg >= _maxHp * 0.25f && (Lost.Value & (LostArmL | LostArmR)) != (LostArmL | LostArmR))
                    Lost.Value |= (Lost.Value & LostArmL) == 0 && Random.value < 0.5f ? LostArmL : (Lost.Value & LostArmR) == 0 ? LostArmR : LostArmL;
                React(dmg, zone, kind);
                return false;
            }
            Dead.Value = true;
            Phase.Value = ZombiePhase.Dead;
            if (IsGuest) GuestDied(attacker); else EndMoveDead();
            if (!IsGuest && zone == HitZone.Head && (kind == DamageKind.Bullet || kind == DamageKind.Melee) && Random.value < 0.75f) Lost.Value |= LostHead;
            _deadAt = Time.time;
            if (_agent.enabled && _agent.isOnNavMesh) _agent.isStopped = true;
            GameStateManager.Instance?.OnZombieKilled(this, attacker, zone, kind);
            if (Special.Value == SpecialExploder) ServerBloaterBlast(attacker);
            return true;
        }

        /// <summary>Partlayışla öldü: cəsəd mərkəzdən uzağa və yuxarı atılır, yaxında olanların əzaları qopur.</summary>
        public void ServerExplosionDeath(Vector3 center, float radius)
        {
            if (!IsServer || IsElite) return;
            var d = AimPoint - center; d.y = 0f;
            float k = 1f - Mathf.Clamp01(d.magnitude / Mathf.Max(0.5f, radius));
            if (d.sqrMagnitude < 0.01f) { var r = Random.insideUnitCircle; d = new Vector3(r.x, 0f, r.y); }
            var dir = d.normalized + Vector3.up * Mathf.Lerp(0.6f, 1.3f, k);
            DeathPush.Value = dir.normalized * Mathf.Lerp(4.5f, 11f, k);
            if (k > 0.35f && Random.value < 0.75f)
            {
                byte gib = 0;
                if (Random.value < 0.6f) gib |= LostArmL;
                if (Random.value < 0.6f) gib |= LostArmR;
                if (Random.value < 0.45f) gib |= LostLegs;
                if (k > 0.7f && Random.value < 0.35f) gib |= LostHead;
                Lost.Value |= gib;
            }
        }

        /// <summary>Platforma: ölən zombi yuxarı və irəli atılır.</summary>
        public void ServerLaunch(Vector3 forward)
        {
            if (!IsServer || IsElite) return;
            DeathPush.Value = (forward * 0.55f + Vector3.up).normalized * 13f;
        }

        /// <summary>partlayış ayaqları qopara bilər (zombi sürünən olur).</summary>
        public void ServerTryCrawler(float dmg)
        {
            if (!IsServer || Dead.Value || IsBoss || IsGuest || IsCrawler) return;
            if (dmg < (_hp + dmg) * GameConfig.CrawlerDamageFrac || Random.value > GameConfig.CrawlerChance) return;
            CancelMove();
            Gait.Value = ZombieGait.Crawl;
            Lost.Value |= LostLegs;
            ApplySpeed();
        }

        public void ServerStun(float t)
        {
            if (!IsServer || Dead.Value || IsElite) return;
            _stunUntil = Mathf.Max(_stunUntil, Time.time + t);
            Stunned.Value = true;
        }

        /// <summary>Uzaqda qalan zombi oyunçulara yaxın yerdə yenidən doğulur (canını saxlayır).</summary>
        public void ServerRelocate(Vector3 pos, BarricadeWindow window)
        {
            if (_agent.enabled) _agent.enabled = false;
            transform.position = pos;
            ServerInit(_spawner, _round, Gait.Value, window, true);
        }

        // ================================================================ server: davranış
        void ServerTick()
        {
            if (Dead.Value)
            {
                if (Time.time - _deadAt > (DeathPush.Value != Vector3.zero ? 4.35f + (Skin & 7) * 0.04f : 2.4f)) NetworkObject.Despawn(true);      // hovuz handler qaytarır; havaya atılan cəsəd yerə düşsün (ragdoll-lar ayrı kadrlarda sökülür)
                return;
            }
            bool stunned = Time.time < _stunUntil;
            if (Stunned.Value != stunned) Stunned.Value = stunned;

            switch (Phase.Value)
            {
                case ZombiePhase.Rising:
                    if (Time.time >= _phaseUntil)
                    {
                        Phase.Value = ZombiePhase.Chasing;
                        if (_agent.isOnNavMesh) _agent.isStopped = false;
                        MaybeLook();
                    }
                    return;

                case ZombiePhase.ToWindow:
                {
                    if (_window == null) { StartChase(transform.position); return; }
                    var dst = _window.Outside.position;
                    var to = dst - transform.position; to.y = 0f;
                    if (to.magnitude < 0.25f || _window.Outside == null)
                    {
                        Phase.Value = ZombiePhase.Tearing;
                        _tearAt = Time.time + GameConfig.BoardTearTime;
                    }
                    else transform.position = Vector3.MoveTowards(transform.position, dst, GameConfig.GaitSpeed(Gait.Value) * Time.deltaTime);
                    FaceTowards(_window.transform.position);
                    return;
                }

                case ZombiePhase.Tearing:
                {
                    if (_window == null) { StartChase(transform.position); return; }
                    FaceTowards(_window.Inside.position);
                    if (stunned) return;
                    // pəncərədən yaxında duran oyunçunu vurur
                    if (Time.time >= _attackAt)
                    {
                        foreach (var p in PlayerHealth.All)
                        {
                            if (!p.IsTargetable) continue;
                            if (Vector3.Distance(p.transform.position, _window.transform.position) < 1.3f)
                            {
                                _attackAt = Time.time + GameConfig.ZombieHitPause(_round);
                                AttackCount.Value++;
                                p.ServerDamage(GameConfig.ZombieHit(_round), true, transform.position);
                                break;
                            }
                        }
                    }
                    var ws = WorldState.Instance;
                    int boards = ws != null ? ws.BoardsAt(_window.Index) : 0;
                    if (boards <= 0)
                    {
                        Phase.Value = ZombiePhase.Climbing;
                        _climbFrom = transform.position; _climbTo = _window.Inside.position;
                        _phaseStart = Time.time; _phaseUntil = Time.time + GameConfig.ClimbTime(Gait.Value);
                    }
                    else if (Time.time >= _tearAt)
                    {
                        _tearAt = Time.time + GameConfig.BoardTearTime;
                        ws.ServerTearBoard(_window.Index);
                        AttackCount.Value++;
                    }
                    return;
                }

                case ZombiePhase.Climbing:
                {
                    float t = Mathf.Clamp01((Time.time - _phaseStart) / Mathf.Max(0.1f, _phaseUntil - _phaseStart));
                    var p = Vector3.Lerp(_climbFrom, _climbTo, t);
                    p.y += Mathf.Sin(t * Mathf.PI) * 0.2f;          // hündürlüyü əsasən dırmaşma klipi verir
                    transform.position = p;
                    FaceTowards(_climbTo + (_climbTo - _climbFrom));
                    if (t >= 1f) StartChase(_climbTo);
                    return;
                }
            }

            // ---- sıçrayışın uçuşu (agent söndürülüb)
            if (_leaping)
            {
                float lt = Mathf.Clamp01((Time.time - _leapStart) / Mathf.Max(0.1f, _leapDur));
                var lp = Vector3.Lerp(_leapFrom, _leapTo, lt); lp.y += Mathf.Sin(lt * Mathf.PI) * 1.3f;
                transform.position = lp;
                if (lt >= 1f)
                {
                    _leaping = false; _leapAt = Time.time + Random.Range(4f, 6.5f);
                    EnableAgentAt(_leapTo);
                    foreach (var p in PlayerHealth.All)
                        if (p != null && p.IsAlive && Vector3.Distance(p.transform.position, _leapTo) < 1.7f) { p.ServerDamage(GameConfig.ZombieHit(_round), true, _leapFrom); break; }
                }
                return;
            }
            // ---- təqib
            if (!_agent.enabled || !_agent.isOnNavMesh)
            {
                EnableAgentAt(transform.position);
                if ((_offMesh += Time.deltaTime) > 3f) { _offMesh = 0f; if (!IsBoss && !IsGuest && _spawner != null) _spawner.Relocate(this); }
                return;
            }
            _offMesh = 0f;
            if (IsBoss) { BossTick(); return; }
            if (MoveTick(stunned)) return;
            if (stunned) { _agent.isStopped = true; _hasDest = false; return; }
            if (IsGuest) { GuestTick(); return; }
            _agent.isStopped = false;
            if (Time.time >= _repathAt)
            {
                var decoy = Throwable.NearestDecoy(transform.position);
                var focus = _spawner != null ? _spawner.FocusTarget : null;
                _target = NearestPlayer();
                Vector3 dest; bool toFocus = false, toPlayer = false;
                if (decoy != null) dest = decoy.transform.position;
                else if (WorldState.Instance != null && WorldState.Instance.AlarmLure(transform.position, out var car)) dest = car;      // maşın siqnalı yaxındakıları çəkir
                else if (focus != null && (Skin & 1) == 0 && Time.time >= _noFocusUntil && (_target == null || Vector3.Distance(_target.transform.position, focus.position) > 6f && Vector3.Distance(_target.transform.position, transform.position) > 8f)) { dest = focus.position; toFocus = true; }      // yarısı: InstanceID həmişə cüt idi və hamısı generatora gedirdi
                else if (_target != null) { dest = _target.transform.position; toPlayer = true; }
                else dest = WanderPoint();
                float every = (dest - transform.position).sqrMagnitude > 22f * 22f ? 0.6f : 0.3f;      // uzaqdakı seyrək düşünür
                _repathAt = Time.time + every;
                GoTo(dest);
                ApplySpeed();
                if (toFocus) _farFor = 0f; else UpdateRelocation(every);                                        // generatora gedəni oyunçunun yanına qaytarma: 2026-12-31 bu, sonsuz dövrə idi
                if (Phase.Value != ZombiePhase.Chasing) return;                                                // köçürüldü: yenidən yerdən çıxır
                if (toFocus || toPlayer) { WatchStuck(dest, every, toFocus); if (Phase.Value != ZombiePhase.Chasing) return; }
                else _idleFor = 0f;
            }
            if (_target == null) return;
            var tp = _target.transform.position;
            var dir = tp - transform.position; dir.y = 0;
            float dist = dir.magnitude;
            if (dist < 3f) FaceTowards(tp);
            if (Time.time >= _stumbleAt && Clumsy) { MaybeStumble(dist); if (Act.Value != GuestAct.None) return; }
            // partlayan: oyunçuya çatanda fitil (0.9 s), sonra partlayır
            if (Special.Value == SpecialExploder)
            {
                if (_fuseAt < 0f && dist < 1.8f && Mathf.Abs(tp.y - transform.position.y) < 1.8f) { _fuseAt = Time.time + 0.9f; AttackCount.Value++; }
                if (_fuseAt > 0f && Time.time >= _fuseAt) { ServerSelfDetonate(); return; }
            }
            // sıçrayan: 3.5-8 m-dən oyunçunun üstünə tullanır
            if (Special.Value == SpecialJumper && Time.time >= _leapAt && dist > 3.5f && dist < 8f && Mathf.Abs(tp.y - transform.position.y) < 1.2f
                && !Physics.Linecast(transform.position + Vector3.up, tp + Vector3.up, Layers.EnvMask, QueryTriggerInteraction.Ignore)
                && Throwable.NearestDecoy(transform.position) == null)
            {
                _leaping = true; _leapStart = Time.time; _leapDur = Mathf.Lerp(0.45f, 0.7f, (dist - 3.5f) / 4.5f);
                _leapFrom = transform.position; _leapTo = tp - dir.normalized * 1.1f;
                if (NavMesh.SamplePosition(_leapTo, out var lh, 1.5f, NavMesh.AllAreas)) _leapTo = lh.position; else _leaping = false;
                if (_leaping) { _agent.enabled = false; AttackCount.Value++; FaceTowards(tp); return; }
                _leapAt = Time.time + 1.5f;
            }
            float range = GameConfig.ZombieAttackRange * (IsBoss ? 1.5f : IsCrawler ? 0.8f : 1f);
            if (dist <= range && Mathf.Abs(tp.y - transform.position.y) < 1.8f && Time.time >= _attackAt)
            {
                _attackAt = Time.time + (IsBoss ? GameConfig.ZombieAttackCooldown * 1.4f : GameConfig.ZombieHitPause(_round));
                AttackCount.Value++;
                var tst = IsElite ? null : _target.GetComponent<PlayerStats>();
                if (tst != null && tst.PermaAvenge()) { Combat.DamageZombie(this, _hp + 1f, _target.OwnerClientId, HitZone.Torso, DamageKind.Melee); return; }
                if (IsBoss) BossSlam(); else _target.ServerDamage(GameConfig.ZombieHit(_round) * (Special.Value == SpecialBurner ? 1.6f : 1f), true, transform.position);
            }
        }

        void BossSlam()
        {
            var at = transform.position + transform.forward;
            foreach (var p in PlayerHealth.All)
                if (p.IsAlive && Vector3.Distance(p.transform.position, at) < GameConfig.BossSlamRadius)
                    p.ServerDamage(GameConfig.BossSlamDamage);
            GameStateManager.Instance?.ExplosionFxRpc(at, GameConfig.BossSlamRadius, (byte)DamageKind.Generic);
        }

        /// <summary>Qala Keşikçisi: yaxında oyunçu varsa ona hücum edir, yoxdursa ən yaxın işləyən
        /// içki maşınını / sandığı / gücləndiricini kilidləməyə gedir.</summary>
        void BossTick()
        {
            var ws = WorldState.Instance;
            if (Phase.Value == ZombiePhase.Locking)
            {
                if (_agent.isOnNavMesh) _agent.isStopped = true;
                if (_lockTarget != null) FaceTowards(_lockTarget.transform.position);
                if (Time.time < _phaseUntil) return;
                if (_lockTarget != null && ws != null && ws.ServerLock(_lockTarget))
                    GameStateManager.Instance?.ExplosionFxRpc(_lockTarget.transform.position + Vector3.up * 0.5f, 2.2f, (byte)DamageKind.Fire);
                _lockTarget = null;
                _nextLockAt = Time.time + GameConfig.BossLockCooldown;
                Phase.Value = ZombiePhase.Chasing;
                if (_agent.isOnNavMesh) _agent.isStopped = false;
                return;
            }
            _agent.isStopped = false;
            if (Time.time >= _repathAt)
            {
                _repathAt = Time.time + 0.3f;
                _target = NearestPlayer();
                float pd = _target != null ? Vector3.Distance(_target.transform.position, transform.position) : float.MaxValue;
                if (pd < GameConfig.BossAggroRange) _lockTarget = null;
                else if (_lockTarget == null && Time.time >= _nextLockAt && ws != null)
                {
                    _lockTarget = ws.NearestLockTarget(transform.position, 70f, _lockSkip); _lockSkip = -1; _lockGiveUp = Time.time + GameConfig.BossLockGiveUp;
                    if (_lockTarget == null) _nextLockAt = Time.time + 3f;                                   // hazırda çata biləcəyi obyekt yoxdur: oyunçuya gedir
                }
                if (_lockTarget != null && Time.time >= _lockGiveUp) { _lockSkip = _lockTarget.Id; _lockTarget = null; }      // yolda ilişib: növbəti dəfə başqa obyekt
                if (_lockTarget != null && (_lockTarget.IsLocked || !_lockTarget.BossTargetable(ws))) _lockTarget = null;
                Vector3 dest = _lockTarget != null ? _lockTarget.transform.position : _target != null ? _target.transform.position : transform.position;
                _agent.SetDestination(dest);
                ApplySpeed();
            }
            if (_lockTarget != null)
            {
                var d = _lockTarget.transform.position - transform.position; d.y = 0f;
                if (d.magnitude <= GameConfig.BossLockReach)
                {
                    Phase.Value = ZombiePhase.Locking;
                    _phaseUntil = Time.time + GameConfig.BossLockTime;
                    AttackCount.Value++;
                }
                return;
            }
            if (_target == null) return;
            var tp = _target.transform.position;
            var dir = tp - transform.position; dir.y = 0;
            float dist = dir.magnitude;
            if (dist < 4f) FaceTowards(tp);
            if (dist <= GameConfig.ZombieAttackRange * 1.5f && Mathf.Abs(tp.y - transform.position.y) < 2f && Time.time >= _attackAt)
            {
                _attackAt = Time.time + GameConfig.ZombieAttackCooldown * 1.4f;
                AttackCount.Value++;
                BossSlam();
            }
        }

        /// <summary>Test jurnalı: hara gedir.</summary>
        public string LockTargetName => _lockTarget != null ? $"{_lockTarget.name} {_lockTarget.transform.position}" : "yoxdur";

        /// <summary>Test: bossu dərhal ən yaxın kilidlənə bilən obyektə göndərir (server).</summary>
        public void ServerForceLockRun() { if (IsServer && IsBoss) _nextLockAt = 0f; }

        // hədəf yoxdur (hamı gizlənib): zombi yaxınlıqda məqsədsiz dolaşır
        Vector3 _wander; float _wanderAt;
        Vector3 WanderPoint()
        {
            if (Time.time >= _wanderAt || (_wander - transform.position).sqrMagnitude < 1f)
            {
                _wanderAt = Time.time + Random.Range(2f, 4f);
                var o = Random.insideUnitCircle * 5f;
                _wander = NavMesh.SamplePosition(transform.position + new Vector3(o.x, 0f, o.y), out var h, 2f, NavMesh.AllAreas) ? h.position : transform.position;
            }
            return _wander;
        }

        void StartChase(Vector3 at)
        {
            Phase.Value = ZombiePhase.Chasing;
            EnableAgentAt(at);
            _window = null;
            MaybeLook();
        }

        PlayerHealth NearestPlayer()
        {
            PlayerHealth best = null; float bd = float.MaxValue;
            foreach (var p in PlayerHealth.All)
            {
                if (!p.IsTargetable) continue;
                float d = (p.transform.position - transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        void UpdateRelocation(float every = 0.3f)
        {
            if (IsBoss || _spawner == null) return;
            float minD = float.MaxValue;
            foreach (var p in PlayerHealth.All) if (p.IsAlive) minD = Mathf.Min(minD, Vector3.Distance(p.transform.position, transform.position));
            // yeriyən zombi 30 m-i 40 saniyəyə keçir: oyunçu uzaqlaşıbsa (və onu görmürsə) tez köçürülür
            bool slow = Gait.Value == ZombieGait.Walk || Gait.Value == ZombieGait.Crawl;
            if (minD > (slow ? GameConfig.WalkerRelocateDistance : GameConfig.ZombieRelocateDistance)) _farFor += every; else _farFor = 0f;
            if (_farFor > (slow ? GameConfig.WalkerRelocateTime : GameConfig.ZombieRelocateTime) && (minD > GameConfig.ZombieRelocateDistance || !Seen())) { _farFor = 0f; _spawner.Relocate(this); }
        }

        bool Seen()
        {
            var c = transform.position + Vector3.up * 1.2f;
            foreach (var p in PlayerHealth.All)
                if (p.IsAlive && !Physics.Linecast(p.transform.position + Vector3.up * 1.6f, c, Layers.EnvMask, QueryTriggerInteraction.Ignore)) return true;
            return false;
        }

        // İlişmə nəzarəti: hədəfinə çatmamış yerindən tərpənməyən zombi (yolsuz çıxıntı, bağlı qapının arxası) başqa yerdən gəlir - raund heç vaxt ilişib qalmır.
        Vector3 _idleAt; float _idleFor, _offMesh, _noFocusUntil, _focusFor;
        void WatchStuck(Vector3 dest, float every, bool toFocus)
        {
            var p = transform.position;
            var d = dest - p; float dy = Mathf.Abs(d.y); d.y = 0f; float dist = d.magnitude;
            if (dy < 1.8f && dist < (toFocus ? 4f : GameConfig.ZombieAttackRange * 1.3f)) { _idleFor = 0f; return; }        // çatıb
            if (toFocus && (_focusFor += every) > 45f) { _noFocusUntil = float.MaxValue; _repathAt = 0f; return; }           // generatora ən çoxu 45 s yol gedir, sonra oyunçuya
            if ((p - _idleAt).sqrMagnitude > 1f) { _idleAt = p; _idleFor = 0f; return; }
            _idleFor += every;
            bool whole = _agent.pathPending || _agent.pathStatus == NavMeshPathStatus.PathComplete;
            if (_idleFor < (whole ? 20f : dist < 4f && dy < 1.8f ? 12f : 6f)) return;
            _idleFor = 0f;
            if (toFocus) { _noFocusUntil = float.MaxValue; _repathAt = 0f; return; }                                       // generatora yol yoxdur: oyunçuya getsin
            if (_spawner != null && !_spawner.Relocate(this)) _idleFor = -10f;                                                // oyunçu özü çatılmaz yerdədir: gözləyir
        }

        void FaceTowards(Vector3 p)
        {
            var d = p - transform.position; d.y = 0;
            if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), Time.deltaTime * 8f);
        }

        // ================================================================ hamı: animasiya, səs
        void Update()
        {
            if (!IsSpawned) return;
            if (IsServer) ServerTick();
            if (_vis) _vis.Tick(this);
        }
    }
}
