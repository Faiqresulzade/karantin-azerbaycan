// Baku Quarantine - İçərişəhər Easter egg-i "Üç Möhür" (BO2 Origins/Mob of the Dead ruh sandıqları kimi):
//  1) bütün generatorlar yanır → möhürlər oyanmağa hazır olur
//  2) hər möhürü oyat (saxla); yaxınında öldürülən zombilərin ruhu möhürə axır (12 ruh)
//  3) dolmuş möhürü götür → 4) üç möhürlə Qız Qalasında ritualı başlat və 60 s sağ qal → 5) evakuasiya → qələbə
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.World
{
    public enum SealPhase : byte { Dormant, Collecting, Full, Taken }

    public partial class WorldState
    {
        public NetworkList<byte> SealState;
        public NetworkList<byte> SealSouls;
        /// <summary>0 = ritual başlamayıb; əks halda bitmə vaxtı (server vaxtı).</summary>
        public readonly NetworkVariable<double> RitualEnd = new NetworkVariable<double>(0);

        bool _ritualFinished;

        public SealPhase Seal(int i) => i >= 0 && i < SealState.Count ? (SealPhase)SealState[i] : SealPhase.Dormant;
        public int SoulsOf(int i) => i >= 0 && i < SealSouls.Count ? SealSouls[i] : 0;
        public int SealsTaken { get { int n = 0; for (int i = 0; i < SealState.Count; i++) if (SealState[i] == (byte)SealPhase.Taken) n++; return n; } }
        public bool RitualStarted => RitualEnd.Value > 0;
        public bool RitualRunning => RitualStarted && !_ritualFinished && NetworkManager != null && NetworkManager.ServerTime.Time < RitualEnd.Value;
        public float RitualLeft => RitualStarted ? Mathf.Max(0f, (float)(RitualEnd.Value - NetworkManager.ServerTime.Time)) : 0f;

        /// <summary>GameStateManager.EggStage: 0 enerji lazımdır, 1 möhürlər, 2 ritual hazırdır, 3 ritual, 4 evakuasiya.</summary>
        int ComputeEggStage()
        {
            if (RitualStarted) return _ritualFinished ? 4 : 3;
            if (SealState.Count > 0 && SealsTaken >= SealState.Count) return 2;
            return AllGeneratorsOn ? 1 : 0;
        }

        void PushEggStage()
        {
            var gs = GameStateManager.Instance;
            if (gs != null && gs.IsServer) gs.EggStage.Value = ComputeEggStage();
        }

        public bool ServerAwakenSeal(int i)
        {
            if (!IsServer || Seal(i) != SealPhase.Dormant || !AllGeneratorsOn) return false;
            SealState[i] = (byte)SealPhase.Collecting;
            GameStateManager.Instance?.AnnounceAll("seal_awake", i + 1);
            PushEggStage();
            return true;
        }

        /// <summary>Hər zombi ölümündə (server): oyanmış möhürün radiusundadırsa ruhu möhürə axır.</summary>
        public void ServerZombieDied(Vector3 pos)
        {
            if (!IsServer) return;
            var seals = EggSeal.All;
            for (int i = 0; i < SealState.Count && i < seals.Count; i++)
            {
                if (Seal(i) != SealPhase.Collecting || seals[i] == null) continue;
                if (Vector3.Distance(seals[i].transform.position, pos) > GameConfig.SealSoulRadius) continue;
                int n = SealSouls[i] + 1;
                SealSouls[i] = (byte)Mathf.Min(255, n);
                SoulFxRpc(pos + Vector3.up, i);
                if (n >= GameConfig.SealSoulsNeeded)
                {
                    SealState[i] = (byte)SealPhase.Full;
                    GameStateManager.Instance?.AnnounceAll("seal_full", i + 1);
                }
                return;     // bir ruh - bir möhür
            }
            FillChest(pos);
        }

        public bool ServerTakeSeal(int i)
        {
            if (!IsServer || Seal(i) != SealPhase.Full) return false;
            SealState[i] = (byte)SealPhase.Taken;
            GameStateManager.Instance?.AnnounceAll("seal_taken", SealsTaken);
            PushEggStage();
            return true;
        }

        public bool ServerStartRitual()
        {
            if (!IsServer || RitualStarted || SealState.Count == 0 || SealsTaken < SealState.Count) return false;
            RitualEnd.Value = NetworkManager.ServerTime.Time + GameConfig.RitualTime;
            _ritualFinished = false;
            GameStateManager.Instance?.AnnounceAll("ritual", Mathf.RoundToInt(GameConfig.RitualTime));
            var r = EggRitual.Instance;
            if (r != null && GameStateManager.Instance != null && GameStateManager.Instance.Spawner != null)
                GameStateManager.Instance.Spawner.FocusTarget = r.transform;
            PushEggStage();
            return true;
        }

        void TickRitual()
        {
            if (!RitualStarted || _ritualFinished) { if (Time.frameCount % 30 == 0) PushEggStage(); return; }
            if (NetworkManager.ServerTime.Time < RitualEnd.Value) return;
            _ritualFinished = true;
            var gs = GameStateManager.Instance;
            if (gs != null)
            {
                if (gs.Spawner != null && EggRitual.Instance != null && gs.Spawner.FocusTarget == EggRitual.Instance.transform) gs.Spawner.FocusTarget = null;
                gs.StartExtraction();
            }
            PushEggStage();
        }

        /// <summary>Test/debug: ritual müddətini qısaldır (server).</summary>
        public void ServerSetRitualEnd(double serverTime) { if (IsServer && RitualStarted) RitualEnd.Value = serverTime; }

        [Rpc(SendTo.ClientsAndHost)]
        void SoulFxRpc(Vector3 from, int seal)
        {
            var seals = EggSeal.All;
            if (seal < 0 || seal >= seals.Count || seals[seal] == null) return;
            SoulWisp.Spawn(from, seals[seal].transform.position + Vector3.up * 1.0f);
        }
    }
}
