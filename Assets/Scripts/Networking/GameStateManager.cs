// Baku Quarantine - oyun axını: sonsuz raundlar, raundlar arası 10 san, hamı yıxılıb/ölüb qalanda oyun bitir.
// Power-up düşmə qaydası, vaxtlı power-up-lar (Ani Ölüm, Qoşa Xal, Ucuz Bazar), xəritə boss-u (vaxtaşırı),
// ölüləri növbəti raundda qaytarma, qumbara əlavəsi, Məzar Daşı, Easter egg sonu kimi evakuasiya (qələbə).
using System.Collections.Generic;
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Player;
using BakuQuarantine.World;
using BakuQuarantine.Zombies;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace BakuQuarantine.Networking
{
    [RequireComponent(typeof(ZombieSpawner))]
    public partial class GameStateManager : NetworkBehaviour
    {
        public static GameStateManager Instance { get; private set; }

        [Header("Prefablar (GameSetup doldurur)")]
        public GameObject PlayerPrefab;
        public GameObject ThrowablePrefab;
        public GameObject PickupPrefab;
        public GameObject GadgetPrefab;

        public readonly NetworkVariable<GameState> State = new NetworkVariable<GameState>(GameState.WaitingForPlayers);
        public readonly NetworkVariable<int> Round = new NetworkVariable<int>(0);
        public readonly NetworkVariable<double> StateEnd = new NetworkVariable<double>(0);
        public readonly NetworkVariable<int> ZombiesLeft = new NetworkVariable<int>(0);
        public readonly NetworkVariable<MatchResult> Result = new NetworkVariable<MatchResult>(MatchResult.None);
        public readonly NetworkVariable<double> InstaKillUntil = new NetworkVariable<double>(0);
        public readonly NetworkVariable<double> DoublePointsUntil = new NetworkVariable<double>(0);
        public readonly NetworkVariable<double> FireSaleUntil = new NetworkVariable<double>(0);
        public readonly NetworkVariable<bool> BossActive = new NetworkVariable<bool>(false);
        /// <summary>Sürü raundu (klassik köpək raundunun bizim variantı): hamısı qaçan, zəif, çox; sonda Tam Sursat.</summary>
        public readonly NetworkVariable<bool> SpecialRound = new NetworkVariable<bool>(false);
        /// <summary>Raundun havası (World.RoundMood): işıqlar sönüb və ya qatı duman. Boss və sürü raundlarında yoxdur.</summary>
        public readonly NetworkVariable<byte> Mood = new NetworkVariable<byte>(0);
        int _moodRound; byte _moodLast;
        int _specialRound; Vector3 _lastKillPos;
        public readonly NetworkVariable<int> EggStage = new NetworkVariable<int>(0);
        /// <summary>Oyun ayarları (MatchRules.Pack) - host oyun başlayanda yazır.</summary>
        public readonly NetworkVariable<int> RulesPacked = new NetworkVariable<int>(MatchRules.Default.Pack());
        public MatchRules Rules => MatchRules.Unpack(RulesPacked.Value);
        /// <summary>Sandıq, içki, gücləndirici və bonuslar açıqdır (oyun hələ qurulmayıbsa - bəli).</summary>
        public static bool MagicOn => Instance == null || !Instance.IsSpawned || Instance.Rules.Magic;

        double Now => NetworkManager.ServerTime.Time;
        public bool InstaKillActive => IsSpawned && Now < InstaKillUntil.Value;
        public bool DoublePointsActive => IsSpawned && Now < DoublePointsUntil.Value;
        public bool FireSaleActive => IsSpawned && Now < FireSaleUntil.Value;
        public float TimeLeft => Mathf.Max(0f, (float)(StateEnd.Value - Now));
        public float PowerUpLeft(PowerUpKind k)
        {
            if (!IsSpawned) return 0f;
            double until = k == PowerUpKind.InstaKill ? InstaKillUntil.Value : k == PowerUpKind.DoublePoints ? DoublePointsUntil.Value
                : k == PowerUpKind.FireSale ? FireSaleUntil.Value : k == PowerUpKind.ZombieBlood && PlayerHealth.Local != null ? PlayerHealth.Local.BloodUntil.Value : 0;
            return Mathf.Max(0f, (float)(until - Now));
        }
        public MapDef Map => Maps.Current;
        public ZombieSpawner Spawner => _spawner;

        /// <summary>Köhnə HUD/test üçün: ekran bildirişi.</summary>
        public event System.Action<string, int> OnAnnounce;

        ZombieSpawner _spawner;
        readonly PowerUps.Cycle _cycle = new PowerUps.Cycle();
        float _dropIncrement = GameConfig.PowerUpFirstThreshold, _scoreToDrop = -1f, _watchAt;
        bool _dropPending;
        int _dropsThisRound, _bossRound;
        bool _bossQueued;
        ZombieAI _boss;

        // ================================================================ yaşam dövrü
        public override void OnNetworkSpawn()
        {
            Instance = this;
            _spawner = GetComponent<ZombieSpawner>();
            if (IsServer)
            {
                GamePause.Resumed += OnPauseResumed;
                NetworkManager.OnClientConnectedCallback += OnClientJoined;
                NetworkManager.OnClientDisconnectCallback += OnClientGone;
                var resume = PendingResume != null && PendingResume.Map == Map.Key ? PendingResume : null;
                PendingResume = null; SecondChance = null;
                var rules = resume != null ? MatchRules.Unpack(resume.Rules) : MatchRules.FromSettings();
                RulesPacked.Value = rules.Pack();
                int calm = Mathf.Max(rules.StartRound, GameConfig.EasyRounds - 3);      // ilk 10 raundda nə boss, nə sürü: 11-13 və 12-14
                _bossRound = calm + Random.Range(4, 7);
                _specialRound = calm + Random.Range(5, 8);
                if (resume != null) BeginResume(resume); else ExpectedPlayers = 1;
                SpawnPlayers();
                SetState(GameState.WaitingForPlayers, 1.0);
            }
        }

        public override void OnNetworkDespawn()
        {
            GamePause.Resumed -= OnPauseResumed;
            if (NetworkManager != null) { NetworkManager.OnClientConnectedCallback -= OnClientJoined; NetworkManager.OnClientDisconnectCallback -= OnClientGone; }
            if (Instance == this) Instance = null;
        }

        void OnPauseResumed(double at, double secs)
        {
            StateEnd.Value = GamePause.Shift(StateEnd.Value, at, secs);
            InstaKillUntil.Value = GamePause.Shift(InstaKillUntil.Value, at, secs);
            DoublePointsUntil.Value = GamePause.Shift(DoublePointsUntil.Value, at, secs);
            FireSaleUntil.Value = GamePause.Shift(FireSaleUntil.Value, at, secs);
        }

        // ================================================================ oyunçular (yaranma: GameStateManager.Players.cs)
        static Vector3 Flat(Vector3 v) { v.y = 0; return v.sqrMagnitude < 1e-4f ? Vector3.forward : v.normalized; }

        Vector3 RespawnPoint(int index)
        {
            var alive = PlayerHealth.All.Where(p => p.IsAlive).ToList();
            if (alive.Count > 0)
            {
                var c = alive[(index + Random.Range(0, alive.Count)) % alive.Count].transform.position;
                for (int k = 0; k < 8; k++)
                {
                    var off = Quaternion.Euler(0, k * 45f, 0) * Vector3.forward * 2.5f;
                    if (NavMesh.SamplePosition(c + off, out var hit, 2f, NavMesh.AllAreas)) return hit.position;
                }
                return c;
            }
            var spawns = MapMarkers.Find("PlayerSpawn_");
            return spawns.Count > 0 ? spawns[index % spawns.Count].position : Vector3.zero;
        }

        // ================================================================ dövlət maşını (server)
        void SetState(GameState s, double duration)
        {
            State.Value = s;
            StateEnd.Value = Now + duration;
        }

        void Update()
        {
            if (!IsSpawned || !IsServer) return;
            if (State.Value == GameState.MatchEnded || TickResume()) return;
            TickCheckpoint();

            var players = PlayerHealth.All;
            bool anyUp = false;
            for (int i = 0; i < players.Count && !anyUp; i++) anyUp = players[i].IsAlive || players[i].SelfReviving.Value;
            if (players.Count > 0 && State.Value != GameState.WaitingForPlayers && !anyUp)
            {
                EndMatch(MatchResult.Defeat);
                return;
            }

            bool timeUp = Now >= StateEnd.Value;
            switch (State.Value)
            {
                case GameState.WaitingForPlayers:
                    if (timeUp && (RelayManager.EveryoneLoaded || Time.realtimeSinceStartup > RelayManager.LoadStarted + 90f) && players.Count >= NetworkManager.ConnectedClientsIds.Count && (players.Count >= ExpectedPlayers || Time.time > _waitUntil))
                    {
                        SetState(GameState.RoundBreak, GameConfig.FirstRoundDelay);
                        AnnounceRpc("prep", 0);
                    }
                    break;
                case GameState.RoundBreak:
                    if (timeUp) StartRound(Round.Value == 0 ? Rules.StartRound : Round.Value + 1);
                    break;
                case GameState.RoundActive:
                    ZombiesLeft.Value = _spawner.Remaining;
                    if (_bossQueued && _spawner.ToSpawn <= Mathf.CeilToInt(ZombieCount(Round.Value, Mathf.Max(1, players.Count)) * 0.6f))
                        SpawnBossNow();
                    if (_spawner.RoundCleared) EndRound();
                    break;
                case GameState.Extraction:
                    if (timeUp) FinishExtraction();
                    break;
            }
            if (_boss != null && (_boss.IsDead || !_boss.IsSpawned)) { _boss = null; BossActive.Value = false; }
            WatchPowerUpScore();
        }

        /// <summary>Raunddakı zombi sayı; "Asan" çətinlikdə dörddə üçü.</summary>
        int ZombieCount(int r, int players)
        {
            int n = GameConfig.ZombiesForRound(r, players);
            return Rules.Easy ? Mathf.Max(3, Mathf.RoundToInt(n * GameConfig.EasyCount)) : n;
        }

        void StartRound(int r)
        {
            Round.Value = r;
            int players = Mathf.Max(1, PlayerHealth.All.Count);
            bool special = r >= _specialRound && !_bossQueued && r < _bossRound;
            if (r >= _specialRound) _specialRound = r + Random.Range(4, 7);
            SpecialRound.Value = special;
            _spawner.StartRound(r, special ? Mathf.Min(48, 10 + players * 8 + r) : ZombieCount(r, players), special);
            _dropsThisRound = 0;
            foreach (var st in PlayerStats.All) { st.RebuildPointsThisRound = 0; st.PermaRoundStart(r); }
            RespawnDead();
            if (r > 1)
                foreach (var p in PlayerHealth.All)
                    if (p.IsAlive) p.GetComponent<WeaponSystem>()?.GrantGrenadesRpc(GameConfig.GrenadesPerRound);
            WorldState.Instance?.ServerMaybeStartContest(r);
            QueueGuests(r, special);
            if (r >= _bossRound && _boss == null) { _bossQueued = true; _bossRound = r + Random.Range(4, 7); }
            PickMood(r, special);
            SetState(GameState.RoundActive, 0);
            _checkAt = Time.time + 1.5f;                 // raundun əvvəli: yoxlama nöqtəsi
            RoundStartedRpc(r);
            if (special) AnnounceRpc("special", 0);
            else if (Mood.Value != 0) AnnounceRpc(Mood.Value == 1 ? "mood_dark" : "mood_fog", 0);
        }

        /// <summary>Xüsusi hava: ilk dəfə 5-7-ci raundda, sonra hər 4-6 raunddan bir; qaranlıq və duman növbələşir.</summary>
        void PickMood(int r, bool special)
        {
            Mood.Value = 0; if (_moodRound == 0) _moodRound = Mathf.Max(r + 1, Random.Range(5, 8));
            if (r < _moodRound || special || _bossQueued || BossActive.Value) return;
            _moodRound = r + Random.Range(4, 7); _moodLast = (byte)(_moodLast == 0 ? Random.Range(1, 3) : 3 - _moodLast); Mood.Value = _moodLast;
        }

        int _hookRound, _hookNow;             // _hookNow: Dalğıc bu raunda çağırılıb (surət raundu əvvəldən başladanda təkrar gəlsin)
        /// <summary>Qonaq düşmənlər: Dəmir Dalğıc 12-ci raunddan, sonra hər 3-5 raunddan bir (oyunçu çoxdursa iki);
        /// Kabus və Cərəyan Adam şansla. Boss və sürü raundlarında gəlmirlər. "Xüsusi düşmənlər" ayarı ilə sönür.</summary>
        void QueueGuests(int r, bool special)
        {
            if (!GameSettings.SpecialEnemies || special) return;
            if (_hookRound == 0) _hookRound = Mathf.Max(GameConfig.HookFirstRound, r + (r > 1 ? 1 : 0));
            if (r >= _hookRound && !_bossQueued)
            {
                _hookRound = r + Random.Range(3, 6); _hookNow = r;
                _spawner.QueueGuest(ZombieAI.SpecialHooker, Random.Range(12f, 22f));
                if (r >= 16 && PlayerHealth.All.Count >= 3) _spawner.QueueGuest(ZombieAI.SpecialHooker, Random.Range(30f, 45f));
                return;                                     // bir raundda bir növ
            }
            if (r >= GameConfig.VoltFirstRound && Random.value < GameConfig.VoltChance) { _spawner.QueueGuest(ZombieAI.SpecialVolt, Random.Range(10f, 25f)); return; }
            if (r >= GameConfig.GhostFirstRound && Random.value < GameConfig.GhostChance) _spawner.QueueGuest(ZombieAI.SpecialGhost, Random.Range(10f, 25f));
        }

        void EndRound()
        {
            if (SpecialRound.Value)                     // xüsusi raundun sonunda Tam Sursat
            {
                SpawnPickup(PickupType.PowerUp, PowerUpKind.MaxAmmo, _lastKillPos, ulong.MaxValue);
                SpecialRound.Value = false;
            }
            bool broken = WorldState.Instance != null && WorldState.Instance.BrokenWindows > 0;
            foreach (var st in PlayerStats.All) st.PermaRoundEnd(broken);
            Mood.Value = 0;
            RoundEndedRpc(Round.Value);
            SetState(GameState.RoundBreak, GameConfig.BetweenRoundTime);
        }

        void SpawnBossNow()
        {
            _bossQueued = false;
            _boss = _spawner.SpawnBoss(Round.Value);
            if (_boss != null) { BossActive.Value = true; AnnounceRpc("boss", 0); }
        }

        void RespawnDead()
        {
            int i = 0;
            foreach (var p in PlayerHealth.All)
                if (p.IsDead)
                {
                    p.ServerRespawn(RespawnPoint(i++), Map.StartWeapon);
                    if (_onRespawn.TryGetValue(p, out var part)) { RestoreBody(p, part); _onRespawn.Remove(p); }     // çıxıb qayıdan oyunçu
                }
        }

        void EndMatch(MatchResult r)
        {
            Result.Value = r;
            _spawner.StopAll(r == MatchResult.Victory);
            SetState(GameState.MatchEnded, 0);
            SecondChance = SoloRun && r == MatchResult.Defeat && ContinuesUsed < GameConfig.ContinuesPerMatch ? SaveSlot.Peek() : null;
            if (SoloRun) SaveSlot.Clear();
            MatchEndedRpc(r);
        }

        // ================================================================ Easter egg sonu: evakuasiya
        public void StartExtraction()
        {
            if (!IsServer || State.Value == GameState.Extraction || State.Value == GameState.MatchEnded) return;
            SetState(GameState.Extraction, GameConfig.ExtractionTime);
            AnnounceRpc("extraction", 0);
        }

        void FinishExtraction()
        {
            var ex = MapMarkers.First("ExtractionZone");
            Vector3 c = ex ? ex.position : MapMarkers.RoutePoint(1f);
            bool anyIn = PlayerHealth.All.Any(p => p.IsAlive && Vector3.Distance(p.transform.position, c) <= GameConfig.ExtractionRadius);
            EndMatch(anyIn ? MatchResult.Victory : MatchResult.Defeat);
        }

        // ================================================================ zombi hadisələri (server)
        public void OnZombieKilled(ZombieAI z, ulong attacker, HitZone zone, DamageKind kind)
        {
            if (!IsServer || z == null) return;
            var pos = z.transform.position;
            _lastKillPos = pos;
            WorldState.Instance?.ServerZombieDied(pos);
            if (z.IsBoss)
            {
                BossActive.Value = false; _boss = null;
                SpawnPickup(PickupType.PowerUp, NextPowerUp(), pos, ulong.MaxValue);
                AnnounceRpc("boss_dead", 0);
                return;
            }
            if (z.IsGuest)
            {
                if (z.Special.Value == ZombieAI.SpecialHooker) { SpawnPickup(PickupType.PowerUp, NextPowerUp(), pos, ulong.MaxValue); AnnounceRpc("guest_dead", 0); }
                else if (z.Special.Value == ZombieAI.SpecialVolt) SpawnPickup(PickupType.PowerUp, PowerUpKind.MaxAmmo, pos, ulong.MaxValue);   // Cərəyan Adam
                return;
            }
            if (kind == DamageKind.Nuke) return;
            // Kərkəs Şərbəti: içkisi olan oyunçu varsa kiçik düşmələr
            bool kerkes = PlayerHealth.All.Any(p => p.IsAlive && Perks.Has(p.PerkMask.Value, Perks.Kerkes));
            if (kerkes && Random.value < GameConfig.KerkesGasChance) SpawnPickup(PickupType.KerkesGas, PowerUpKind.MaxAmmo, pos, ulong.MaxValue);
            else if (kerkes && Random.value < 0.22f)
                SpawnPickup(Random.value < 0.5f ? PickupType.KerkesAmmo : PickupType.KerkesPoints, PowerUpKind.MaxAmmo, pos + Random.insideUnitSphere * 0.5f, ulong.MaxValue);
            // klassik power-up düşməsi
            if (_dropsThisRound >= GameConfig.PowerUpMaxPerRound) return;
            bool random = Random.value < GameConfig.PowerUpRandomChance;
            if (!random && !_dropPending) return;
            if (!NavMesh.SamplePosition(pos, out var hit, 2.5f, NavMesh.AllAreas)) return;
            SpawnPickup(PickupType.PowerUp, NextPowerUp(), hit.position, ulong.MaxValue);
            _dropsThisRound++;
            if (!random) _dropPending = false;
        }

        void WatchPowerUpScore()
        {
            if (Time.time < _watchAt) return;
            _watchAt = Time.time + 0.5f;
            int total = PlayerStats.TeamEarned + PlayerStats.All.Count * GameConfig.StartPoints;
            if (_scoreToDrop < 0f) _scoreToDrop = total + _dropIncrement;
            if (total > _scoreToDrop)
            {
                _dropIncrement *= GameConfig.PowerUpThresholdMul;
                _scoreToDrop = total + _dropIncrement;
                _dropPending = true;
            }
        }

        PowerUpKind NextPowerUp()
        {
            var w = WorldState.Instance;
            return _cycle.Next(k =>
            {
                switch (k)
                {
                    case PowerUpKind.Carpenter: return w != null && w.BrokenWindows >= GameConfig.CarpenterMinBrokenWindows;
                    case PowerUpKind.FireSale: return w != null && w.BoxMovedOnce.Value && w.Box.Value != BoxPhase.Moving && !FireSaleActive;
                    case PowerUpKind.MaxAmmo: return Round.Value <= 10 || Random.Range(0, 100) >= (Round.Value - 10) * 5;
                }
                return true;
            });
        }

        public Pickup SpawnPickup(PickupType type, PowerUpKind kind, Vector3 pos, ulong owner)
        {
            if (!IsServer || PickupPrefab == null) return null;
            if (type == PickupType.PowerUp && !Rules.Magic) return null;
            var go = Instantiate(PickupPrefab, pos, Quaternion.identity);
            var p = go.GetComponent<Pickup>();
            p.ServerInit(type, kind, owner, 0f);
            go.GetComponent<NetworkObject>().Spawn(true);
            return p;
        }

        /// <summary>Power-up götürüldü (Pickup çağırır).</summary>
        public void ApplyPowerUp(PowerUpKind kind, ulong grabber, Vector3 pos)
        {
            if (!IsServer) return;
            switch (kind)
            {
                case PowerUpKind.MaxAmmo:
                    foreach (var p in PlayerHealth.All) if (!p.IsDead) p.GetComponent<WeaponSystem>()?.RefillAllRpc();
                    break;
                case PowerUpKind.InstaKill: InstaKillUntil.Value = Now + GameConfig.PowerUpDuration; break;
                case PowerUpKind.DoublePoints: DoublePointsUntil.Value = Now + GameConfig.PowerUpDuration; break;
                case PowerUpKind.Nuke:
                    Combat.ServerNuke();
                    foreach (var st in PlayerStats.All) st.AddPoints(GameConfig.NukePoints);
                    break;
                case PowerUpKind.Carpenter:
                    WorldState.Instance?.ServerRepairAll();
                    foreach (var st in PlayerStats.All)
                    {
                        // Usta Dülgər: bonusu özü götürübsə xal iki qat, qalxanı da təmir olunur
                        bool own = st.OwnerClientId == grabber, builder = own && st.HasPerma(PermaPerks.Builder);
                        st.AddPoints(GameConfig.CarpenterPoints * (builder ? 2 : 1));
                        if (builder && st.TryGetComponent<PlayerGadget>(out var pg)) pg.ServerRepairShield();
                        if (own) st.PermaStep(PermaPerks.Builder);
                    }
                    break;
                case PowerUpKind.FireSale: FireSaleUntil.Value = Now + GameConfig.PowerUpDuration; break;
                case PowerUpKind.ZombieBlood:                 // yalnız götürən oyunçu
                {
                    var ph = PlayerHealth.ForClient(grabber);
                    if (ph != null) { ph.ServerHide(GameConfig.ZombieBloodTime); ph.BloodUntil.Value = Now + GameConfig.ZombieBloodTime; }
                    break;
                }
                case PowerUpKind.BonusPoints:
                    PlayerStats.ForClient(grabber)?.AddPoints(Random.Range(GameConfig.StashMin / 50, GameConfig.StashMax / 50 + 1) * 50, false);
                    break;
            }
            PowerUpGrabbedRpc(kind, grabber, pos);
        }

        // ================================================================ oyunçu hadisələri (server)
        public void OnPlayerDowned(PlayerHealth ph) { }

        public void OnPlayerDied(PlayerHealth ph) => BombOwnerLost(ph.OwnerClientId);

        public void SpawnTombstone(PlayerHealth ph, Vector3 pos, int perks, int[] slots, int upg, int attach)
        {
            var p = SpawnPickup(PickupType.Tombstone, PowerUpKind.MaxAmmo, pos, ph.OwnerClientId);
            if (p == null) return;
            p.SavedPerks = perks; p.SavedUpg = upg; p.SavedAttach = attach;
            p.SavedS0 = slots.Length > 0 ? slots[0] : -1; p.SavedS1 = slots.Length > 1 ? slots[1] : -1; p.SavedS2 = slots.Length > 2 ? slots[2] : -1;
        }

        // ================================================================ interaktivlər (server)
        public void HandleInteract(ulong clientId, int interactableId)
        {
            var it = Interactable.ById(interactableId);
            var ph = PlayerHealth.ForClient(clientId);
            if (it == null || ph == null || !ph.IsAlive) return;
            // uzun keçidlər ən yaxın parçadan ölçülür (mərkəzi onlarla metr aralı ola bilər)
            if (Mathf.Sqrt(it.DistSq(ph.transform.position)) > it.Range + 1.5f) return;
            if (ph.WhosWhoActive.Value && it is PerkMachine && !it.IsLocked) return;
            var ctx = InteractContext.For(ph);
            bool ok = it.UseFor(ctx);
            if (!it.Silent && ctx.Stats != null) ctx.Stats.InteractResultRpc(ok);
        }

        public void AnnounceAll(string key, int arg) { if (IsServer) AnnounceRpc(key, arg); }

        // ================================================================ RPC-lər
        [Rpc(SendTo.ClientsAndHost)]
        void AnnounceRpc(string key, int arg)
        {
            OnAnnounce?.Invoke(key, arg);
            GameEvents.Announce(key, arg);
            if (key == "boss" || key == "extraction" || key == "gen_attack" || key == "special" || key == "mood_fog") ProcAudio.PlayUi(ProcAudio.Siren(), 0.6f);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void RoundStartedRpc(int r)
        {
            GameEvents.RoundStarted(r);
            ProcAudio.PlayUi(ProcAudio.Siren(), 0.5f);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void RoundEndedRpc(int r) => GameEvents.RoundEnded(r);

        [Rpc(SendTo.ClientsAndHost)]
        void MatchEndedRpc(MatchResult r) { HostMigration.Forget(); GameEvents.MatchEnded(r); }

        [Rpc(SendTo.ClientsAndHost)]
        void PowerUpGrabbedRpc(PowerUpKind kind, ulong grabber, Vector3 pos)
        {
            GameEvents.PowerUpGrabbed(kind, grabber);
            OnAnnounce?.Invoke("powerup_" + PowerUps.Keys[(int)kind], 0);
            GameEvents.Announce("powerup_" + PowerUps.Keys[(int)kind], 0);
            ProcAudio.PlayUi(ProcAudio.Purchase(), 0.9f);
        }

        [Rpc(SendTo.ClientsAndHost)]
        public void ExplosionFxRpc(Vector3 pos, float radius, byte kind)
        {
            GameEvents.Explosion(pos, radius);
            Fx.Explosion(pos, radius, (DamageKind)kind);
        }

        [Rpc(SendTo.ClientsAndHost)]
        public void ShockFxRpc(Vector3 pos, float radius) => Fx.Shock(pos, radius);

        [Rpc(SendTo.ClientsAndHost)]
        public void ChainFxRpc(Vector3[] points) => Fx.Chain(points);

        /// <summary>Alışmış zombinin üstündə alov (yanğın tələsi).</summary>
        [Rpc(SendTo.ClientsAndHost)]
        public void BurnFxRpc(NetworkObjectReference zombie, float secs)
        {
            if (!zombie.TryGet(out var no) || no == null) return;
            var fx = Vfx.Attach("Burn", no.transform, Vector3.up * 0.9f, 1f);
            if (fx != null) Destroy(fx, secs);
            ProcAudio.PlayAt(ProcAudio.Ignite(), no.transform.position + Vector3.up, 0.7f, 22f);
        }

        // ================================================================ host əmrləri
        public void HostRestart() { if (IsServer) RelayManager.Instance?.LoadMap(); }
    }
}
