// Karantin Azərbaycan - xəritə vəziyyətinin surəti (MatchSnapshot) və bərpası (server). Davam edən proseslər (sandıq fırlanır,
// silah gücləndirilir, generator tutulur, boss maşını kilidləyib) sakit vəziyyətə salınır.
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using Unity.Netcode;

namespace BakuQuarantine.World
{
    public partial class WorldState
    {
        static byte[] ToArray(NetworkList<byte> l) { var a = new byte[l.Count]; for (int i = 0; i < a.Length; i++) a[i] = l[i]; return a; }
        static void Fill(NetworkList<byte> l, byte[] a) { for (int i = 0; i < l.Count && a != null && i < a.Length; i++) if (l[i] != a[i]) l[i] = a[i]; }

        public void Capture(MatchSnapshot s)
        {
            s.Doors = unchecked((long)DoorMask.Value);
            s.Boards = ToArray(Boards);
            s.Gens = ToArray(GenState).Select(g => (GenPhase)g == GenPhase.On || (GenPhase)g == GenPhase.Contested ? (byte)GenPhase.On : (byte)GenPhase.Off).ToArray();
            s.Seals = ToArray(SealState); s.Souls = ToArray(SealSouls); s.Chests = ToArray(ChestFill);
            s.BoxLocation = BoxLocation.Value; s.BoxUses = _boxUses; s.BoxMoved = BoxMovedOnce.Value;
            s.SoloQr = SoloQrBought.Value; s.PartMask = PartMask.Value; s.PartSeed = PartSeed.Value; s.Built = BuiltMask.Value; s.Fizz = FizzLocation.Value;
            s.Extra = CaptureExtra();
        }

        public void Apply(MatchSnapshot s)
        {
            if (!IsServer) return;
            DoorMask.Value = unchecked((ulong)s.Doors);
            Fill(Boards, s.Boards); Fill(SealState, s.Seals); Fill(SealSouls, s.Souls); Fill(ChestFill, s.Chests);
            for (int i = 0; i < GenState.Count && i < s.Gens.Length; i++) { GenState[i] = s.Gens[i]; GenProgress[i] = (GenPhase)s.Gens[i] == GenPhase.On ? 1f : 0f; }
            ContestedGen.Value = -1;
            BoxLocation.Value = s.BoxLocation; _boxUses = s.BoxUses; BoxMovedOnce.Value = s.BoxMoved; _pendingTeddy = false;
            Box.Value = BoxPhase.Idle; BoxSpot.Value = -1; BoxWeapon.Value = -1; BoxUser.Value = ulong.MaxValue;
            Pap.Value = PapPhase.Idle; PapWeapon.Value = -1; PapUser.Value = ulong.MaxValue; PapAttach.Value = 0;
            Fizz.Value = FizzPhase.Idle; FizzPerk.Value = -1; FizzUser.Value = ulong.MaxValue; if (s.Fizz >= 0) FizzLocation.Value = s.Fizz;
            SoloQrBought.Value = s.SoloQr; PartMask.Value = s.PartMask; PartSeed.Value = s.PartSeed; BuiltMask.Value = (byte)s.Built;
            RitualEnd.Value = 0; _ritualFinished = false;
            ApplyExtra(s.Extra);
            if (Locked.Count > 0) Locked.Clear();
            for (int i = 0; i < TrapEnd.Count; i++) { TrapEnd[i] = 0; TrapReadyAt[i] = 0; }
            if (GameStateManager.Instance != null && GameStateManager.Instance.Spawner != null) GameStateManager.Instance.Spawner.FocusTarget = null;
            PushEggStage();
        }
    }
}
