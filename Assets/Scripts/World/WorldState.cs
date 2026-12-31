// Baku Quarantine - xəritənin şəbəkə vəziyyəti (server yazır, hamı oxuyur): pullu qapılar, pəncərə barrikadaları,
// sirli sandıq (yer dəyişməsi, Ucuz Bazar), silah gücləndirici, generatorlar, solo Dirilmə İçkisi sayı.
// İnteraktivlər (World/*.cs) vizualı buradan oxuyur, alışları buradakı server metodları ilə edir.
using System.Collections.Generic;
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using BakuQuarantine.Zombies;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.World
{
    public enum BoxPhase : byte { Idle, Spinning, Result, Teddy, Moving }
    public enum PapPhase : byte { Idle, Working, Ready }
    public enum GenPhase : byte { Off, Capturing, On, Contested }

    public partial class WorldState : NetworkBehaviour
    {
        public const int ItemDecoy = -2;      // sandıqdan sirena çıxır
        public const int ItemEmp = -3;        // sandıqdan EMP qumbarası
        public const int ItemTimeBomb = -4;   // sandıqdan Zaman Bombası (eyni anda oyunda bir dənə)

        public static WorldState Instance { get; private set; }

        public readonly NetworkVariable<ulong> DoorMask = new NetworkVariable<ulong>(0);
        public NetworkList<byte> Boards;
        public NetworkList<byte> GenState;
        public NetworkList<float> GenProgress;

        public readonly NetworkVariable<int> BoxLocation = new NetworkVariable<int>(0);
        public readonly NetworkVariable<int> BoxSpot = new NetworkVariable<int>(-1);          // fırlanma hansı yerdədir
        public readonly NetworkVariable<BoxPhase> Box = new NetworkVariable<BoxPhase>(BoxPhase.Idle);
        public readonly NetworkVariable<int> BoxWeapon = new NetworkVariable<int>(-1);
        public readonly NetworkVariable<ulong> BoxUser = new NetworkVariable<ulong>(ulong.MaxValue);
        public readonly NetworkVariable<double> BoxEnd = new NetworkVariable<double>(0);
        public readonly NetworkVariable<bool> BoxMovedOnce = new NetworkVariable<bool>(false);

        public readonly NetworkVariable<PapPhase> Pap = new NetworkVariable<PapPhase>(PapPhase.Idle);
        public readonly NetworkVariable<int> PapWeapon = new NetworkVariable<int>(-1);
        public readonly NetworkVariable<ulong> PapUser = new NetworkVariable<ulong>(ulong.MaxValue);
        public readonly NetworkVariable<double> PapEnd = new NetworkVariable<double>(0);
        /// <summary>Təkrar gücləndirmədə çıxan əlavə (0 = adi gücləndirmə).</summary>
        public readonly NetworkVariable<byte> PapAttach = new NetworkVariable<byte>(0);
        byte _papOldAttach;

        public readonly NetworkVariable<int> SoloQrBought = new NetworkVariable<int>(0);
        public readonly NetworkVariable<int> ContestedGen = new NetworkVariable<int>(-1);
        public readonly NetworkVariable<double> ContestEnd = new NetworkVariable<double>(0);

        int _boxUses;
        double Now => NetworkManager.ServerTime.Time;

        void Awake()
        {
            Boards = new NetworkList<byte>();
            GenState = new NetworkList<byte>();
            GenProgress = new NetworkList<float>();
            Locked = new NetworkList<int>();
            ChestFill = new NetworkList<byte>();
            SealState = new NetworkList<byte>();
            SealSouls = new NetworkList<byte>();
            TrapEnd = new NetworkList<double>();
            TrapReadyAt = new NetworkList<double>();
            HeadFed = new NetworkList<byte>();
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            Locked.OnListChanged += OnLockedChanged;
            RefreshLockVisuals();
            if (!IsServer) return;
            GamePause.Resumed += OnPauseResumed;
            Locked.Clear();
            SealState.Clear(); SealSouls.Clear();
            for (int i = 0; i < EggSeal.All.Count; i++) { SealState.Add((byte)SealPhase.Dormant); SealSouls.Add(0); }
            Boards.Clear();
            foreach (var w in BarricadeWindow.All) Boards.Add((byte)GameConfig.BoardsPerWindow);
            InitTraps();
            InitObjectives();
            InitQuests();
            InitGadgets();
            GenState.Clear(); GenProgress.Clear();
            foreach (var g in GeneratorPoint.All) { GenState.Add((byte)GenPhase.Off); GenProgress.Add(0f); }
            var spots = MysteryBoxSpot.All;
            var starts = spots.Where(s => s.StartCandidate).ToList();
            if (starts.Count == 0) starts = spots;
            BoxLocation.Value = starts.Count > 0 ? starts[Random.Range(0, starts.Count)].Location : 0;
        }

        public override void OnNetworkDespawn()
        {
            Locked.OnListChanged -= OnLockedChanged;
            GamePause.Resumed -= OnPauseResumed;
            if (Instance == this) Instance = null;
        }

        void OnPauseResumed(double at, double secs)
        {
            BoxEnd.Value = GamePause.Shift(BoxEnd.Value, at, secs);
            PapEnd.Value = GamePause.Shift(PapEnd.Value, at, secs);
            ContestEnd.Value = GamePause.Shift(ContestEnd.Value, at, secs);
            RitualEnd.Value = GamePause.Shift(RitualEnd.Value, at, secs);
            ShiftTraps(at, secs);
            ShiftEmp(at, secs);
            AlarmEnd.Value = GamePause.Shift(AlarmEnd.Value, at, secs);
            FizzEnd.Value = GamePause.Shift(FizzEnd.Value, at, secs);
        }

        // ================================================================ zonalar və qapılar
        public bool DoorOpen(int i) => i >= 0 && i < 64 && (DoorMask.Value & (1UL << i)) != 0;

        /// <summary>Zona əlçatandırmı (1-ci zonadan açıq qapılarla).</summary>
        public bool ZoneReachable(int zone) => zone <= 1 || (ReachMask() & ZoneBit(zone)) != 0;

        public static int ZoneBit(int zone) => zone >= 0 && zone < 32 ? 1 << zone : 0;

        /// <summary>Əlçatan zonalar bit maskası kimi (0 və 1 həmişə var).</summary>
        public int ReachMask()
        {
            int reach = 3;
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (var d in DoorBuy.All)
                {
                    if (!DoorOpen(d.Index)) continue;
                    int a = ZoneBit(d.ZoneA), b = ZoneBit(d.ZoneB);
                    if ((reach & (a | b)) != 0 && (reach | a | b) != reach) { reach |= a | b; grew = true; }
                }
            }
            return reach;
        }

        public bool ServerOpenDoor(DoorBuy door)
        {
            if (!IsServer || DoorOpen(door.Index)) return false;
            DoorMask.Value |= 1UL << door.Index;
            DoorOpenedRpc(door.Index);
            return true;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void DoorOpenedRpc(int i) => GameEvents.DoorOpened(i);

        // ================================================================ barrikadalar
        public int BoardsAt(int i) => i >= 0 && i < Boards.Count ? Boards[i] : 0;
        public int BrokenWindows => Enumerable.Range(0, Boards.Count).Count(i => Boards[i] < GameConfig.BoardsPerWindow);

        public bool ServerTearBoard(int i)
        {
            if (!IsServer || i < 0 || i >= Boards.Count || Boards[i] == 0) return false;
            Boards[i] = (byte)(Boards[i] - 1);
            return true;
        }

        /// <summary>Oyunçu bir taxta bərpa edir; klassik raund limitinə qədər +10 xal.</summary>
        public bool ServerRepairBoard(int i, PlayerStats st)
        {
            if (!IsServer || i < 0 || i >= Boards.Count || Boards[i] >= GameConfig.BoardsPerWindow) return false;
            int add = st != null && st.HasPerma(PermaPerks.Carpenter) ? 2 : 1;          // Dülgər: bir dəfəyə iki taxta
            Boards[i] = (byte)Mathf.Min(GameConfig.BoardsPerWindow, Boards[i] + add);
            if (st != null)
            {
                st.BoardsRepaired.Value++;
                st.PermaStep(PermaPerks.Carpenter);
                int round = GameStateManager.Instance != null ? GameStateManager.Instance.Round.Value : 1;
                if (st.RebuildPointsThisRound < GameConfig.RebuildCapPerRound(round))
                {
                    st.RebuildPointsThisRound += GameConfig.BoardPoints;
                    st.AddPoints(GameConfig.BoardPoints);
                }
            }
            return true;
        }

        public void ServerRepairAll()
        {
            if (!IsServer) return;
            for (int i = 0; i < Boards.Count; i++) Boards[i] = (byte)GameConfig.BoardsPerWindow;
        }

        // ================================================================ sirli sandıq
        public bool FireSale => GameStateManager.Instance != null && GameStateManager.Instance.FireSaleActive;
        public bool BoxBusy => Box.Value != BoxPhase.Idle;
        public bool BoxAt(int location) => GameStateManager.MagicOn && (FireSale || BoxLocation.Value == location) && Box.Value != BoxPhase.Moving;
        public int BoxCostNow => FireSale ? GameConfig.FireSaleBoxCost : GameConfig.BoxCost;

        public bool ServerUseBox(MysteryBoxSpot spot, PlayerHealth ph, PlayerStats st, WeaponSystem ws)
        {
            if (!IsServer || Box.Value != BoxPhase.Idle || !BoxAt(spot.Location)) return false;
            if (!st.TrySpend(BoxCostNow)) return false;
            bool usedFireSale = FireSale;
            if (spot.Location == BoxLocation.Value) _boxUses++;
            var map = Maps.Current;
            bool teddy = !usedFireSale && spot.Location == BoxLocation.Value && MysteryBoxSpot.All.Count > 1 &&
                         GameConfig.RollBoxMove(_boxUses, BoxMovedOnce.Value);
            BoxSpot.Value = spot.Location;
            BoxUser.Value = ph.OwnerClientId;
            if (teddy)
            {
                st.Refund(BoxCostNow);               // oyuncaq ayı çıxanda xal qaytarılır
                BoxWeapon.Value = -1;
            }
            else BoxWeapon.Value = PickBoxItem(map, ws, ph);
            if (teddy) st.PermaLose(PermaPerks.Lucky);
            Box.Value = BoxPhase.Spinning;
            BoxEnd.Value = Now + GameConfig.BoxSpinTime;
            _pendingTeddy = teddy;
            return true;
        }

        bool _pendingTeddy;

        int PickBoxItem(MapDef map, WeaponSystem ws, PlayerHealth ph)
        {
            var pool = Weapons.All.Where(w => map.InBox(w) && !ws.HasWeapon(w.Id)).ToList();
            var pst = ph.GetComponent<PlayerStats>();
            bool lucky = pst != null && pst.HasPerma(PermaPerks.Lucky);        // Bəxtli Sandıq: möcüzə silah ehtimalı artır
            int W(WeaponDef w) => lucky && w.IsWonder ? w.BoxWeight * GameConfig.PermaLuckyMul : w.BoxWeight;
            var gs = GameStateManager.Instance;
            int bomb = gs != null && gs.Round.Value >= 2 && gs.BombFree ? GameConfig.TimeBombWeight : 0;
            int total = pool.Sum(W) + bomb + (ws.TacticalKind.Value == 2 || ws.Tactical.Value < GameConfig.MaxTactical ? 8 : 0);
            if (total <= 0) return pool.Count > 0 ? pool[0].Id : Weapons.Qala14;
            int r = Random.Range(0, total);
            foreach (var w in pool) { if (r < W(w)) return w.Id; r -= W(w); }
            if (r < bomb) return ItemTimeBomb;
            return Random.value < 0.4f ? ItemEmp : ItemDecoy;
        }

        public bool ServerTakeBoxItem(MysteryBoxSpot spot, PlayerHealth ph, WeaponSystem ws)
        {
            if (!IsServer || Box.Value != BoxPhase.Result || BoxSpot.Value != spot.Location) return false;
            if (ph.OwnerClientId != BoxUser.Value) return false;
            int item = BoxWeapon.Value;
            if (item == ItemDecoy) ws.GrantTacticalKindRpc(GameConfig.MaxTactical, 0);
            else if (item == ItemEmp) ws.GrantTacticalKindRpc(GameConfig.MaxTactical, 1);
            else if (item == ItemTimeBomb) ws.GrantTacticalKindRpc(1, 2);
            else if (item >= 0) { ws.GrantWeaponRpc(item, false); ph.GetComponent<PlayerStats>()?.PermaStep(PermaPerks.Lucky); }
            Box.Value = BoxPhase.Idle; BoxSpot.Value = -1; BoxWeapon.Value = -1; BoxUser.Value = ulong.MaxValue;
            ph.VoiceRpc(item >= 0 && Weapons.Get(item).IsWonder ? "box_wonder" : "box_weapon");
            return true;
        }

        void TickBox()
        {
            if (Box.Value == BoxPhase.Idle || Now < BoxEnd.Value) return;
            switch (Box.Value)
            {
                case BoxPhase.Spinning:
                    if (_pendingTeddy) { Box.Value = BoxPhase.Teddy; BoxEnd.Value = Now + 2.5f; }
                    else { Box.Value = BoxPhase.Result; BoxEnd.Value = Now + GameConfig.BoxPickTime; }
                    break;
                case BoxPhase.Result:
                    Box.Value = BoxPhase.Idle; BoxSpot.Value = -1; BoxWeapon.Value = -1; BoxUser.Value = ulong.MaxValue;
                    break;
                case BoxPhase.Teddy:
                    Box.Value = BoxPhase.Moving; BoxEnd.Value = Now + GameConfig.BoxMoveTime;
                    break;
                case BoxPhase.Moving:
                {
                    var others = MysteryBoxSpot.All.Where(s => s.Location != BoxLocation.Value).ToList();
                    if (others.Count > 0) BoxLocation.Value = others[Random.Range(0, others.Count)].Location;
                    BoxMovedOnce.Value = true; _boxUses = 0; _pendingTeddy = false;
                    Box.Value = BoxPhase.Idle; BoxSpot.Value = -1; BoxUser.Value = ulong.MaxValue;
                    BoxMovedRpc(BoxLocation.Value);
                    break;
                }
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        void BoxMovedRpc(int loc) => GameEvents.BoxMoved(loc);

        // ================================================================ silah gücləndirici
        public bool PowerForPap => GameStateManager.MagicOn && (GenState.Count == 0 || AllGeneratorsOn);

        public bool ServerUsePap(PlayerHealth ph, PlayerStats st, WeaponSystem ws)
        {
            if (!IsServer || Pap.Value != PapPhase.Idle || !PowerForPap) return false;
            int id = ws.CurrentWeaponId;
            if (id < 0 || !ws.HasWeapon(id)) return false;
            bool free = !ws.IsUpgraded(id) && FreeUpgrade(id);           // dörd məşəl yandırılıb
            // gücləndirilmiş silah 2000 xala təkrar qoyulur - təsadüfi əlavə (hazırkından fərqli), patron dolmur
            bool repack = ws.IsUpgraded(id);
            var cur = ws.AttachOf(id);
            var att = repack ? Attachments.Pick(Weapons.Get(id), cur) : Attachment.None;
            if (repack && att == Attachment.None) return false;
            if (!free && !st.TrySpend(repack ? GameConfig.RepackCost : GameConfig.UpgradeCost)) return false;
            PapAttach.Value = (byte)att; _papOldAttach = (byte)cur;
            ws.RemoveWeaponRpc(id);
            Pap.Value = PapPhase.Working; PapWeapon.Value = id; PapUser.Value = ph.OwnerClientId;
            PapEnd.Value = Now + GameConfig.UpgradeTime;
            return true;
        }

        public bool ServerTakePap(PlayerHealth ph, WeaponSystem ws)
        {
            if (!IsServer || Pap.Value != PapPhase.Ready || ph.OwnerClientId != PapUser.Value) return false;
            if (PapAttach.Value != 0) ws.GrantRepackRpc(PapWeapon.Value, PapAttach.Value);
            else ws.GrantWeaponRpc(PapWeapon.Value, true);
            ph.VoiceRpc("pap");
            Pap.Value = PapPhase.Idle; PapWeapon.Value = -1; PapUser.Value = ulong.MaxValue;
            return true;
        }

        void TickPap()
        {
            if (Pap.Value == PapPhase.Idle || Now < PapEnd.Value) return;
            if (Pap.Value == PapPhase.Working) { Pap.Value = PapPhase.Ready; PapEnd.Value = Now + GameConfig.UpgradePickTime; }
            else { Pap.Value = PapPhase.Idle; PapWeapon.Value = -1; PapUser.Value = ulong.MaxValue; }   // götürülmədi: itdi
        }

        // ================================================================ generatorlar
        public GenPhase Gen(int i) => i >= 0 && i < GenState.Count ? (GenPhase)GenState[i] : GenPhase.On;
        public bool GeneratorOn(int i) => i < 0 || Gen(i) == GenPhase.On || Gen(i) == GenPhase.Contested;
        public bool AllGeneratorsOn { get { for (int i = 0; i < GenState.Count; i++) if (!GeneratorOn(i)) return false; return true; } }
        public float GenProgressOf(int i) => i >= 0 && i < GenProgress.Count ? GenProgress[i] : 0f;

        public static int PlayersNear(Vector3 p, float r)
        {
            int n = 0;
            foreach (var x in PlayerHealth.All) if (x.IsAlive && Vector3.Distance(x.transform.position, p) <= r) n++;
            return n;
        }

        static int ZombiesNear(Vector3 p, float r)
        {
            int n = 0; var a = ZombieAI.Active;
            for (int i = 0; i < a.Count; i++) { var z = a[i]; if (z != null && !z.IsDead && Vector3.Distance(z.transform.position, p) < r) n++; }
            return n;
        }

        public int GeneratorCost(GeneratorPoint g) => GameConfig.GeneratorCostPerPlayer * Mathf.Max(1, PlayersNear(g.transform.position, GameConfig.GeneratorRadius));

        public bool ServerStartGenerator(GeneratorPoint g, PlayerStats st)
        {
            int i = g.Index;
            if (!IsServer || i < 0 || i >= GenState.Count || Gen(i) != GenPhase.Off) return false;
            if (!st.TrySpend(GeneratorCost(g))) return false;
            GenState[i] = (byte)GenPhase.Capturing;
            GenProgress[i] = 0f;
            GameStateManager.Instance?.AnnounceAll("gen_on", i + 1);
            if (GameStateManager.Instance != null) GameStateManager.Instance.Spawner.FocusTarget = g.transform;
            return true;
        }

        float _genLeft;
        void TickGenerators()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < GenState.Count && i < GeneratorPoint.All.Count; i++)
            {
                var g = GeneratorPoint.All[i];
                var pos = g.transform.position;
                var phase = (GenPhase)GenState[i];
                if (phase == GenPhase.Capturing)
                {
                    int players = PlayersNear(pos, GameConfig.GeneratorRadius);
                    int zombies = ZombiesNear(pos, 3f);
                    float p = GenProgress[i];
                    if (players > 0) _genLeft = 0f;
                    if (players > 0 && zombies == 0) p += dt / GameConfig.GeneratorCaptureTime;
                    else if (zombies > 0) p -= dt / (GameConfig.GeneratorCaptureTime * 0.75f) * zombies;
                    else p -= dt / (GameConfig.GeneratorCaptureTime * 3f);
                    p = Mathf.Clamp01(p);
                    GenProgress[i] = p;
                    if (p >= 1f)
                    {
                        GenState[i] = (byte)GenPhase.On;
                        // tapşırıq: tutma bitəndə yanında olan hər oyunçuya sayılır
                        foreach (var x in PlayerHealth.All)
                            if (x.IsAlive && Vector3.Distance(x.transform.position, pos) <= GameConfig.GeneratorRadius)
                            { var xs = x.GetComponent<PlayerStats>(); if (xs != null) xs.GenMask.Value |= 1 << i; }
                        GameStateManager.Instance?.AnnounceAll("gen_done", i + 1);
                        if (AllGeneratorsOn) GameStateManager.Instance?.AnnounceAll("power_on", 0);
                        if (GameStateManager.Instance != null) GameStateManager.Instance.Spawner.FocusTarget = null;
                    }
                    else if (p <= 0f && players == 0 && (zombies > 0 || (_genLeft += dt) > 10f))              // yanında heç kim qalmayıb: hücum bitir (zombi çatmasa da)
                    {
                        GenState[i] = (byte)GenPhase.Off; _genLeft = 0f;
                        GameStateManager.Instance?.AnnounceAll("gen_lost", i + 1);
                        if (GameStateManager.Instance != null) GameStateManager.Instance.Spawner.FocusTarget = null;
                    }
                }
                else if (phase == GenPhase.Contested)
                {
                    // zombilər generatoru geri almağa çalışır: yanında zombi varsa irəliləyiş azalır
                    int zombies = ZombiesNear(pos, 3f);
                    float p = GenProgress[i];
                    if (zombies > 0) p -= dt / 15f * zombies;
                    GenProgress[i] = Mathf.Clamp01(p);
                    if (GenProgress[i] <= 0f)
                    {
                        GenState[i] = (byte)GenPhase.Off; ContestedGen.Value = -1;
                        GameStateManager.Instance?.AnnounceAll("gen_lost", i + 1);
                        if (GameStateManager.Instance != null) GameStateManager.Instance.Spawner.FocusTarget = null;
                    }
                    else if (Now >= ContestEnd.Value)
                    {
                        GenState[i] = (byte)GenPhase.On; GenProgress[i] = 1f; ContestedGen.Value = -1;
                        GameStateManager.Instance?.AnnounceAll("gen_defended", i + 1);
                        if (GameStateManager.Instance != null) GameStateManager.Instance.Spawner.FocusTarget = null;
                    }
                }
            }
        }

        /// <summary>raund başında zombilər yanan generatorlardan birini geri almağa gəlir.</summary>
        public void ServerMaybeStartContest(int round)
        {
            if (!IsServer || round < GameConfig.GeneratorRecaptureFirstRound || ContestedGen.Value >= 0) return;
            if (Random.value > 0.3f) return;
            var on = Enumerable.Range(0, GenState.Count).Where(i => Gen(i) == GenPhase.On).ToList();
            if (on.Count == 0) return;
            int g = on[Random.Range(0, on.Count)];
            GenState[g] = (byte)GenPhase.Contested;
            GenProgress[g] = 1f;
            ContestedGen.Value = g;
            ContestEnd.Value = Now + GameConfig.GeneratorRecaptureTime;
            GameStateManager.Instance?.AnnounceAll("gen_attack", g + 1);
            if (GameStateManager.Instance != null && g < GeneratorPoint.All.Count) GameStateManager.Instance.Spawner.FocusTarget = GeneratorPoint.All[g].transform;
        }

        void Update()
        {
            if (!IsSpawned || !IsServer) return;
            TickBox();
            TickPap();
            TickGenerators();
            TickRitual();
            TickEmp();
            TickFizz();
            TickChallenges();
        }
    }
}
