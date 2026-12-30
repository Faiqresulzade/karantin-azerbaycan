// Karantin Azərbaycan - oyunçuların yaranması və matçın davamı (server): oyunun ortasında qoşulan (növbəti raunda qədər
// tamaşaçı), çıxıb qayıdan oyunçunun yerinin saxlanması, yoxlama nöqtələri (hər raundun əvvəli + 20 s-dən bir). Tək oyunda nöqtə
// telefona yazılır (SaveSlot), birlikdə oyunda hamıya göndərilir - host çıxsa, oyun başqa telefonda davam edir (HostMigration).
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BakuQuarantine.Core;
using BakuQuarantine.Player;
using BakuQuarantine.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace BakuQuarantine.Networking
{
    public partial class GameStateManager
    {
        /// <summary>Növbəti xəritə bu surətdən davam etsin (LoadMap-dan əvvəl yazılır; bir dəfəlik).</summary>
        public static MatchSnapshot PendingResume;
        /// <summary>Davam edən matçda gözlənilən oyunçu sayı (host dəyişəndə qalanlar yenidən qoşulur).</summary>
        public static int ExpectedPlayers = 1;
        /// <summary>Tək oyun bitdi: son raundun əvvəlindən davam etmək olar (ən çox GameConfig.ContinuesPerMatch dəfə, könüllü video ilə - EndMatchUI).</summary>
        public static MatchSnapshot SecondChance { get; private set; }
        /// <summary>Bu matç neçə dəfə video ilə davam etdirilib.</summary>
        public int ContinuesUsed { get; private set; }
        public bool UsedSecondChance => ContinuesUsed > 0;

        /// <summary>Bu matç yaddaşdan və ya başqa hostdan davam edir (nəticə jurnalı təkrar saymasın).</summary>
        public readonly NetworkVariable<bool> ResumedMatch = new NetworkVariable<bool>(false);
        /// <summary>Hostun nəbzi: dayananda clientlər "host gözlənilir" görür.</summary>
        public readonly NetworkVariable<byte> Beat = new NetworkVariable<byte>(0);

        // oyunçu kodu -> son məlum vəziyyət (çıxıb qayıdan və ya davam etdirilən oyunçu buradan bərpa olunur)
        readonly Dictionary<string, MatchSnapshot.PlayerPart> _parts = new Dictionary<string, MatchSnapshot.PlayerPart>();
        readonly Dictionary<PlayerHealth, MatchSnapshot.PlayerPart> _onRespawn = new Dictionary<PlayerHealth, MatchSnapshot.PlayerPart>();
        MatchSnapshot _applyWorld;
        float _checkAt = -1f, _waitUntil, _beatAt;
        public MatchSnapshot LastSnapshot { get; private set; }

        static bool SoloRun => RelayManager.Instance == null || RelayManager.Instance.IsSolo;

        // ================================================================ yaranma
        void SpawnPlayers()
        {
            foreach (var id in NetworkManager.ConnectedClientsIds.ToList()) SpawnPlayer(id, false);
        }

        void OnClientJoined(ulong id)
        {
            if (!IsSpawned || !IsServer || id == NetworkManager.ServerClientId || PlayerHealth.ForClient(id) != null) return;
            SpawnPlayer(id, true);
        }

        void OnClientGone(ulong id)
        {
            if (!IsSpawned || !IsServer || id == NetworkManager.ServerClientId) return;
            BombOwnerLost(id);
            var peer = RelayManager.PeerOf(id);
            if (peer != null && State.Value != GameState.MatchEnded) NoticeNameRpc("net_left", peer.Name.Length > 0 ? peer.Name : "P" + (id + 1));
        }

        void SpawnPlayer(ulong id, bool late)
        {
            var peer = RelayManager.PeerOf(id);
            string pid = peer != null ? peer.Id : PlayerIdentity.Id;
            _parts.TryGetValue(pid, out var part);
            var used = PlayerHealth.All.Select(p => p.CharacterId.Value).ToList();
            int slot = 0;
            while (slot < 3 && used.Contains(Characters.ForSlot(Map, slot).Id)) slot++;
            int ch = part != null && !used.Contains(part.Char) ? part.Char : Characters.ForSlot(Map, slot).Id;

            var spawns = MapMarkers.Find("PlayerSpawn_");
            int n = PlayerHealth.All.Count;
            Vector3 pos = late ? RespawnPoint(n) : spawns.Count > 0 ? spawns[n % spawns.Count].position : Vector3.zero;
            if (!late && part != null && NavMesh.SamplePosition(part.Pos, out var nh, 1.5f, NavMesh.AllAreas)) pos = nh.position;
            var rot = part != null && !late ? Quaternion.Euler(0, part.Yaw, 0) : Quaternion.LookRotation(Flat(MapMarkers.RoutePoint(0.06f) - pos));

            var go = Instantiate(PlayerPrefab, pos + Vector3.up * 0.1f, rot);
            go.GetComponent<NetworkObject>().SpawnAsPlayerObject(id, true);
            var ph = go.GetComponent<PlayerHealth>();
            var ps = go.GetComponent<PlayerStats>();
            if (ph != null) ph.CharacterId.Value = ch;
            if (ps != null)
            {
                ps.Pid = pid;
                ps.Nick.Value = peer != null ? peer.Name : "";
                ps.Points.Value = Rules.StartPoints;
            }
            if (Rules.Easy && ph != null) ph.ServerRefreshMaxHp(true);
            // raund gedərkən qoşulan növbəti raundda oyuna girir
            bool wait = late && (State.Value == GameState.RoundActive || State.Value == GameState.Extraction);
            if (wait && ph != null) ph.ServerWaitForRound();
            if (part != null && ph != null)
            {
                RestoreStats(ps, part);
                if (wait) _onRespawn[ph] = part; else RestoreBody(ph, part);
            }
            if (late) NoticeNameRpc("net_joined_name", ps != null ? ps.DisplayName : "");
        }

        static void RestoreStats(PlayerStats st, MatchSnapshot.PlayerPart p)
        {
            if (st == null) return;
            st.Points.Value = p.Points; st.Earned.Value = p.Earned; st.Kills.Value = p.Kills; st.Headshots.Value = p.Heads; st.Revives.Value = p.Revives;
            st.Downs.Value = p.Downs; st.DoorsBought.Value = p.Doors; st.BoardsRepaired.Value = p.Boards; st.Spent.Value = p.Spent;
            st.GenMask.Value = p.GenMask; st.Claimed.Value = (byte)p.Claimed; st.NotifiedChallenges = p.Notified;
        }

        static void RestoreBody(PlayerHealth ph, MatchSnapshot.PlayerPart p)
        {
            ph.ServerRestorePerks(p.Perks, p.ExtraPerks);
            if (p.Load.Length > 0) ph.GetComponent<WeaponSystem>()?.RestoreFullRpc(p.Load);
            var g = ph.GetComponent<PlayerGadget>();
            if (g != null) { if (p.Gadget != 0) g.ServerGive((Gadget)p.Gadget, p.GadgetCharge); else g.ServerClear(); }
        }

        /// <summary>Oyunçunun indiki vəziyyəti; yerdə olan və ya ölən üçün son canlı vəziyyəti (xal və statistika yeni).</summary>
        MatchSnapshot.PlayerPart CapturePlayer(PlayerHealth ph)
        {
            var st = ph.GetComponent<PlayerStats>();
            if (st == null || string.IsNullOrEmpty(st.Pid)) return null;
            bool body = ph.IsAlive && !ph.WhosWhoActive.Value;
            MatchSnapshot.PlayerPart p;
            if (!body && _parts.TryGetValue(st.Pid, out var last)) p = last.Copy(); else p = new MatchSnapshot.PlayerPart { Pid = st.Pid, Pos = ph.transform.position };
            p.Name = st.Nick.Value.ToString(); p.Char = ph.CharacterId.Value;
            p.Points = st.Points.Value; p.Earned = st.Earned.Value; p.Kills = st.Kills.Value; p.Heads = st.Headshots.Value; p.Revives = st.Revives.Value;
            p.Downs = st.Downs.Value; p.Doors = st.DoorsBought.Value; p.Boards = st.BoardsRepaired.Value; p.Spent = st.Spent.Value;
            p.GenMask = st.GenMask.Value; p.Claimed = st.Claimed.Value; p.Notified = st.NotifiedChallenges;
            if (!body) return p;
            p.Pos = ph.transform.position; p.Yaw = ph.transform.eulerAngles.y;
            p.Perks = ph.OwnedPerks; p.ExtraPerks = ph.ExtraPerks.Value;
            var ws = ph.GetComponent<WeaponSystem>(); if (ws != null) p.Load = ws.CaptureLoadout();
            var g = ph.GetComponent<PlayerGadget>(); if (g != null) { p.Gadget = g.Held.Value; p.GadgetCharge = g.Charge.Value; }
            return p;
        }

        /// <summary>Oyundan çıxan oyunçu (obyekti silinməmiş): qayıdanda yerinə qayıtsın.</summary>
        public void RememberLeaver(PlayerStats st)
        {
            if (!IsServer || State.Value == GameState.MatchEnded || st == null || !st.TryGetComponent<PlayerHealth>(out var ph)) return;
            var p = CapturePlayer(ph);
            if (p != null) _parts[p.Pid] = p;
            _onRespawn.Remove(ph);
        }

        // ================================================================ yoxlama nöqtəsi
        /// <summary>Matçın indiki surəti; saxlamaq mümkün deyilsə (oyun başlamayıb, ritual/evakuasiya gedir) null.</summary>
        public MatchSnapshot Capture()
        {
            var w = WorldState.Instance;
            if (!IsServer || w == null || _applyWorld != null || w.RitualStarted) return null;
            if (State.Value != GameState.RoundActive && State.Value != GameState.RoundBreak) return null;
            int next = State.Value == GameState.RoundActive ? Round.Value : Round.Value == 0 ? Rules.StartRound : Round.Value + 1;
            // surət raundu əvvəldən başladır: bu raunda düşən boss, sürü və Dalğıc təkrar gəlməlidir
            bool active = State.Value == GameState.RoundActive;
            var s = new MatchSnapshot
            {
                Map = Map.Key, Rules = RulesPacked.Value, Round = next,
                BossRound = active && (_bossQueued || _boss != null) ? Round.Value : _bossRound,
                SpecialRound = active && SpecialRound.Value ? Round.Value : _specialRound,
                HookRound = active && _hookNow == Round.Value ? Round.Value : _hookRound,
                DropInc = _dropIncrement, DropAt = _scoreToDrop, Continues = ContinuesUsed,
            };
            w.Capture(s);
            foreach (var ph in PlayerHealth.All)
            {
                var p = CapturePlayer(ph);
                if (p == null) continue;
                // gücləndiricidə qalan silah itməsin: hazır kimi yuvaya qayıdır
                if (w.Pap.Value != PapPhase.Idle && w.PapWeapon.Value >= 0 && w.PapUser.Value == ph.OwnerClientId) WeaponSystem.AddToLoadout(p.Load, w.PapWeapon.Value, true, w.PapAttach.Value);
                _parts[p.Pid] = p;
                s.Players.Add(p);
            }
            // müvəqqəti düşən oyunçular da siyahıda qalır (host dəyişəndə yerləri itməsin)
            foreach (var kv in _parts) if (s.Players.Count < 8 && s.Of(kv.Key) == null) s.Players.Add(kv.Value);
            return s.Players.Count > 0 ? s : null;
        }

        /// <param name="disk">tək oyunda telefona da yaz</param>
        public void Checkpoint(bool disk)
        {
            var s = Capture();
            if (s == null) return;
            LastSnapshot = s;
            if (SoloRun) { if (disk) SaveSlot.Write(s); }
            else if (NetworkManager.ConnectedClientsIds.Count > 1) SnapshotRpc(s.ToBytes(), LastPeers = PeerTable());
        }

        void TickCheckpoint()
        {
            if (Time.unscaledTime >= _beatAt) { _beatAt = Time.unscaledTime + 0.5f; Beat.Value++; }
            if (_checkAt < 0f || Time.time < _checkAt) return;
            bool first = Round.Value != _checkRound;
            _checkRound = Round.Value;
            _checkAt = Time.time + 20f;
            Checkpoint(first);
        }
        int _checkRound = -1;

        void OnApplicationPause(bool paused) { if (paused && IsSpawned && IsServer && SoloRun) Checkpoint(true); }

        /// <summary>Son göndərilmiş oyunçu siyahısı (host arxa fondan qayıdanda kimə qoşulacağını bilsin).</summary>
        public string LastPeers { get; private set; } = "";

        /// <summary>clientId|kod|ünvan siyahısı: host itəndə kimin yeni host olacağını hamı eyni cür hesablasın.</summary>
        string PeerTable()
        {
            var sb = new StringBuilder();
            foreach (var id in NetworkManager.ConnectedClientsIds.OrderBy(x => x))
            {
                if (id == NetworkManager.ServerClientId) continue;
                var p = RelayManager.PeerOf(id);
                if (p == null) continue;
                if (sb.Length > 0) sb.Append(';');
                sb.Append(id).Append('|').Append(p.Id).Append('|').Append(RelayManager.AddressOf(id));
            }
            return sb.ToString();
        }

        [Rpc(SendTo.NotServer)]
        void SnapshotRpc(byte[] data, string peers) => HostMigration.Remember(data, peers);

        // ================================================================ davam
        void BeginResume(MatchSnapshot s)
        {
            ResumedMatch.Value = true;
            ContinuesUsed = s.Continues;
            Round.Value = Mathf.Max(0, s.Round - 1);
            // köhnə versiyanın yaddaşında boss və sürü 5-8-ci raunda yazılıb: yüngül raundlara düşməsin
            _bossRound = Mathf.Max(s.BossRound, GameConfig.EasyRounds + 1); _specialRound = Mathf.Max(s.SpecialRound, GameConfig.EasyRounds + 2);
            _hookRound = s.HookRound == 0 ? 0 : Mathf.Max(s.HookRound, GameConfig.HookFirstRound);
            _dropIncrement = s.DropInc; _scoreToDrop = s.DropAt;
            foreach (var p in s.Players) _parts[p.Pid] = p;
            // tək oyunun yaddaşı başqa kodla yazılıbsa (oyun silinib yenidən qurulub) - yenə eyni oyunçudur
            if (SoloRun && s.Players.Count == 1) _parts[PlayerIdentity.Id] = s.Players[0];
            _applyWorld = s;
            _waitUntil = Time.time + 14f;
        }

        /// <summary>Məğlubiyyətdən sonra son raundu yenidən oynat (mükafatlı video baxılıb).</summary>
        public void UseSecondChance()
        {
            var s = SecondChance;
            SecondChance = null;
            if (s == null || !IsServer || !SoloRun) return;
            s.Continues++; MatchJournal.KeepDoubled();
            SaveSlot.Write(MatchSnapshot.From(s.ToBytes()));       // oyun bitəndə silinmişdi: davamın ilk saniyələrində ölən və ya proqramı bağlayan oyunçu qalan haqqını itirməsin
            PendingResume = s; ExpectedPlayers = 1;
            RelayManager.SelectedMap = Maps.ByKey(s.Map).Id;
            HostRestart();
        }

        /// <summary>Xəritə obyektləri hazır olanda (ilk kadr) surəti tətbiq edir. True - bu kadrda başqa iş görülməsin.</summary>
        bool TickResume()
        {
            if (_applyWorld == null) return false;
            var w = WorldState.Instance;
            if (w == null || !w.IsSpawned) return true;
            var s = _applyWorld; _applyWorld = null;
            w.Apply(s);
            return false;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void NoticeNameRpc(string key, string name) => GameEvents.Notice(string.Format(Loc.Get(key), PlayerIdentity.Clean(name)));
    }
}
