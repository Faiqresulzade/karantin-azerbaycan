// Karantin Azərbaycan - avadanlığın server vəziyyəti: tapılan hissələr, yığılanlar, turbinin verdiyi cərəyan.
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.World
{
    public partial class WorldState
    {
        public readonly NetworkVariable<int> PartMask = new NetworkVariable<int>(0);
        public readonly NetworkVariable<int> PartSeed = new NetworkVariable<int>(0);
        public readonly NetworkVariable<byte> BuiltMask = new NetworkVariable<byte>(0);

        public bool GadgetBuilt(Gadget g) => (BuiltMask.Value & (1 << (int)g)) != 0;

        void InitGadgets() { PartMask.Value = 0; BuiltMask.Value = 0; PartSeed.Value = Random.Range(0, 1 << (Gadgets.Count * Gadgets.PartsPer)); }

        public bool ServerPickPart(GadgetPart p)
        {
            if (!IsServer || (PartMask.Value & p.Bit) != 0) return false;
            PartMask.Value |= p.Bit;
            if ((PartMask.Value & Gadgets.AllParts(p.Kind)) == Gadgets.AllParts(p.Kind)) GameStateManager.Instance?.AnnounceAll("gd_ready", 0);
            return true;
        }

        public bool ServerBuildGadget(Gadget g)
        {
            if (!IsServer || GadgetBuilt(g) || (PartMask.Value & Gadgets.AllParts(g)) != Gadgets.AllParts(g)) return false;
            BuiltMask.Value = (byte)(BuiltMask.Value | (1 << (int)g));
            GameStateManager.Instance?.AnnounceAll("gd_built", (int)g);
            return true;
        }

        /// <summary>Yaxında işləyən turbin var (generatoru yanmayan içki maşını, tələ və Bəxt Maşınını işə salır).</summary>
        public static bool TurbineNear(Vector3 pos)
        {
            var a = PlacedGadget.Active;
            for (int i = 0; i < a.Count; i++)
                if (a[i] != null && a[i].Kind.Value == Gadget.Turbine && (a[i].transform.position - pos).sqrMagnitude < GameConfig.TurbineRadius * GameConfig.TurbineRadius) return true;
            return false;
        }

        /// <summary>Turel üçün: turbin və ya ən yaxın generatorun cərəyanı.</summary>
        public bool PowerAt(Vector3 pos)
        {
            if (TurbineNear(pos)) return true;
            int best = -1; float bd = float.MaxValue;
            var g = GeneratorPoint.All;
            for (int i = 0; i < g.Count; i++) { if (g[i] == null) continue; float d = (g[i].transform.position - pos).sqrMagnitude; if (d < bd) { bd = d; best = g[i].Index; } }
            return best >= 0 && bd < GameConfig.TurretGridRange * GameConfig.TurretGridRange && GeneratorOn(best);
        }
    }
}
