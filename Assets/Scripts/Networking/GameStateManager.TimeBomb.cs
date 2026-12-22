// Karantin Azərbaycan - Zaman Bombası (BO2 Buried). Sandıqdan çıxır, xəritədə eyni anda bir dənədir. Qoyulanda matçın surəti çıxarılır;
// sahibi yenidən basanda hamı həmin ana qayıdır: raund, xal, silah, patron, içkilər, mövqelər, qapılar və xəritənin vəziyyəti.
// Qayıtmır: öldürmə/yıxılma statistikası, daimi üstünlüklər, bank. Tam Patron yenisini verir. Sahibi ölsə və ya çıxsa bomba itir.
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Player;
using BakuQuarantine.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace BakuQuarantine.Networking
{
    public partial class GameStateManager
    {
        /// <summary>Qoyulmuş bombanın qaytaracağı raund; 0 - bomba qoyulmayıb.</summary>
        public readonly NetworkVariable<int> BombRound = new NetworkVariable<int>(0);
        public readonly NetworkVariable<ulong> BombOwner = new NetworkVariable<ulong>(ulong.MaxValue);
        public bool BombPlaced => BombRound.Value > 0;

        MatchSnapshot _bomb; Throwable _bombObj;

        /// <summary>Sandıq bomba verə bilər: heç kimdə yoxdur və qoyulmayıb.</summary>
        public bool BombFree
        {
            get
            {
                if (BombPlaced) return false;
                foreach (var p in PlayerHealth.All)
                    if (p != null && p.TryGetComponent<WeaponSystem>(out var w) && w.TacticalKind.Value == 2 && w.Tactical.Value > 0) return false;
                return true;
            }
        }

        public bool ServerPlaceBomb(PlayerHealth ph)
        {
            if (!IsServer || BombPlaced || ph == null || !ph.IsAlive || ph.WhosWhoActive.Value || ThrowablePrefab == null) return false;
            var s = Capture();
            var st = ph.GetComponent<PlayerStats>();
            var me = s != null && st != null ? s.Of(st.Pid) : null;
            if (me == null) return false;
            if (me.Load.Length > 15) me.Load[15] = 0;                    // qayıdanda bomba artıq xərclənib
            _bomb = s;
            BombRound.Value = s.Round; BombOwner.Value = ph.OwnerClientId;
            var at = ph.transform.position + ph.transform.forward * 0.9f;
            if (Physics.Linecast(ph.transform.position + Vector3.up * 0.6f, at + Vector3.up * 0.6f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) at = ph.transform.position;
            if (NavMesh.SamplePosition(at, out var hit, 1.5f, NavMesh.AllAreas)) at = hit.position;
            var go = Instantiate(ThrowablePrefab, at, Quaternion.LookRotation(Flat(ph.transform.position - at)));
            _bombObj = go.GetComponent<Throwable>();
            _bombObj.ServerInit(ThrowableKind.TimeBomb, ph.OwnerClientId, Vector3.zero, 1e9f);
            go.GetComponent<NetworkObject>().Spawn(true);
            AnnounceRpc("bomb_set", s.Round);
            return true;
        }

        public bool ServerTriggerBomb(PlayerHealth ph)
        {
            if (!IsServer || !BombPlaced || _bomb == null || ph == null || !ph.IsAlive || BombOwner.Value != ph.OwnerClientId) return false;
            if (State.Value != GameState.RoundActive && State.Value != GameState.RoundBreak) return false;
            if (WorldState.Instance == null || WorldState.Instance.RitualStarted) return false;
            var s = _bomb;
            ClearBomb();
            TravelBack(s);
            return true;
        }

        void ClearBomb()
        {
            _bomb = null; BombRound.Value = 0; BombOwner.Value = ulong.MaxValue;
            if (_bombObj != null && _bombObj.IsSpawned) _bombObj.NetworkObject.Despawn(true);
            _bombObj = null;
        }

        /// <summary>Bombanın sahibi öldü və ya oyundan çıxdı.</summary>
        void BombOwnerLost(ulong id) { if (BombPlaced && BombOwner.Value == id) ClearBomb(); }

        void TravelBack(MatchSnapshot s)
        {
            _spawner.ServerClear();
            _boss = null; BossActive.Value = false; _bossQueued = false; SpecialRound.Value = false;
            _bossRound = s.BossRound; _specialRound = s.SpecialRound; _hookRound = s.HookRound;
            foreach (var t in Throwable.All.ToArray()) if (t != null && t.IsSpawned) t.NetworkObject.Despawn(true);
            foreach (var g in PlacedGadget.Active.ToArray()) if (g != null && g.IsSpawned) g.NetworkObject.Despawn(true);
            WorldState.Instance.Apply(s);
            int late = 0;
            foreach (var ph in PlayerHealth.All.ToArray())
            {
                var st = ph.GetComponent<PlayerStats>();
                var p = st != null ? s.Of(st.Pid) : null;
                if (p == null)                                             // bombadan sonra qoşulan: öz əşyaları ilə birinci oyunçunun yanına
                {
                    ph.TeleportRpc(s.Players[0].Pos + Quaternion.Euler(0, 90f * late++, 0) * Vector3.forward * 1.2f + Vector3.up * 0.1f);
                    continue;
                }
                st.Points.Value = p.Points; st.Spent.Value = p.Spent; st.GenMask.Value = p.GenMask; st.Claimed.Value = (byte)p.Claimed; st.NotifiedChallenges = p.Notified;
                RestoreBody(ph, p);
                ph.TeleportRpc(p.Pos + Vector3.up * 0.1f);
                _onRespawn.Remove(ph);
            }
            Round.Value = s.Round <= Rules.StartRound ? 0 : s.Round - 1;
            SetState(GameState.RoundBreak, GameConfig.TimeBombPause);
            TimeTravelRpc(s.Round);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void TimeTravelRpc(int round)
        {
            GameEvents.TimeTravel(round);
            GameEvents.Announce("bomb_back", round);
            ProcAudio.PlayUi(ProcAudio.TimeWarp(), 1f);
        }
    }
}
