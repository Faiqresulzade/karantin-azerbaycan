// Baku Quarantine - İçərişəhər Easter egg-i "Üç Möhür" (BO2 Origins/Mob of the Dead ruh sandıqları kimi):
//  1) bütün generatorlar yanır → möhürlər oyanmağa hazır olur
//  2) hər möhürü oyat (saxla); yaxınında öldürülən zombilərin ruhu möhürə axır (12 ruh)
//  3) dolmuş möhürü götür → 4) üç möhürlə Qız Qalasında ritualı başlat və 60 s sağ qal → 5) evakuasiya → qələbə
//  İkinci yol (BO2 Buried-dəki kimi seçim): möhürləri şəhərin içindəki ocağa apar, 75 s onu qoru → hamıya bütün içkilər, oyun davam edir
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

        /// <summary>GameStateManager.EggStage: 0 enerji lazımdır, 1 möhürlər, 2 ritual hazırdır, 3 ritual, 4 evakuasiya, 5 şəhər qorundu (ikinci yol).</summary>
        int ComputeEggStage()
        {
            if (DefendDone.Value) return 5;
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
            if (!FeedHead(pos)) FillChest(pos);
        }

        public bool ServerTakeSeal(int i)
        {
            if (!IsServer || Seal(i) != SealPhase.Full) return false;
            SealState[i] = (byte)SealPhase.Taken;
            GameStateManager.Instance?.AnnounceAll("seal_taken", SealsTaken);
            PushEggStage();
            return true;
        }

        /// <param name="path">1 - evakuasiya (oyun qələbə ilə bitir), 2 - şəhəri qoru (oyun davam edir)</param>
        public bool ServerStartRitual(int path = 1)
        {
            if (!IsServer || RitualStarted || DefendDone.Value || SealState.Count == 0 || SealsTaken < SealState.Count) return false;
            float time = path == 2 ? GameConfig.DefendTime : GameConfig.RitualTime;
            RitualPath.Value = (byte)path;
            RitualEnd.Value = NetworkManager.ServerTime.Time + time;
            _ritualFinished = false;
            GameStateManager.Instance?.AnnounceAll(path == 2 ? "defend" : "ritual", Mathf.RoundToInt(time));
            var r = EggRitual.Of(path);
            if (r != null && GameStateManager.Instance != null && GameStateManager.Instance.Spawner != null)
                GameStateManager.Instance.Spawner.FocusTarget = r.transform;
            PushEggStage();
            return true;
        }

        void TickRitual()
        {
            if (!RitualStarted || _ritualFinished) { if (Time.frameCount % 30 == 0) PushEggStage(); return; }
            var r = EggRitual.Of(RitualPath.Value);
            if (RitualPath.Value == 2) TickDefend(r);
            if (NetworkManager.ServerTime.Time < RitualEnd.Value) return;
            _ritualFinished = true;
            var gs = GameStateManager.Instance;
            if (gs != null)
            {
                if (gs.Spawner != null && r != null && gs.Spawner.FocusTarget == r.transform) gs.Spawner.FocusTarget = null;
                if (RitualPath.Value == 2) FinishDefend(); else gs.StartExtraction();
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
