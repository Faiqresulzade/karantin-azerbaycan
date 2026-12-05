// Baku Quarantine - Easter egg möhürü (İçərişəhər: Üç Möhür). Enerji olmadan sönükdür; oyadılanda ruh toplayır,
// dolanda parlayır və götürülə bilir. Vəziyyət WorldState.SealState-dədir.
using System.Collections.Generic;
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class EggSeal : Interactable
    {
        public int Index;
        public Transform Visual;
        public Light Glow;

        public static List<EggSeal> All => SceneRegistry.Get<EggSeal>(s => s.Index);

        public override bool HoldToUse => true;
        public override float HoldTime => GameConfig.SealHoldTime;
        public override bool Silent => true;

        public override string Prompt(InteractContext c)
        {
            var w = c.World;
            if (w == null) return "";
            switch (w.Seal(Index))
            {
                case SealPhase.Dormant: return w.AllGeneratorsOn ? Loc.Get("seal_awaken") : "";
                case SealPhase.Full: return Loc.Get("seal_take");
                default: return "";
            }
        }

        public override bool ServerUse(InteractContext c)
        {
            var w = c.World;
            if (w == null) return false;
            var ph = w.Seal(Index);
            if (ph == SealPhase.Dormant) return w.ServerAwakenSeal(Index);
            if (ph == SealPhase.Full) return w.ServerTakeSeal(Index);
            return false;
        }

        void Update()
        {
            var w = WorldState.Instance;
            if (w == null) return;
            var ph = w.Seal(Index);
            if (Visual) Visual.gameObject.SetActive(ph != SealPhase.Taken);
            if (Glow)
            {
                float fill = Mathf.Clamp01(w.SoulsOf(Index) / (float)GameConfig.SealSoulsNeeded);
                Glow.enabled = ph == SealPhase.Collecting || ph == SealPhase.Full || (ph == SealPhase.Dormant && w.AllGeneratorsOn);
                Glow.color = ph == SealPhase.Full ? new Color(0.45f, 1f, 0.75f) : new Color(0.35f, 0.6f, 1f);
                Glow.intensity = ph == SealPhase.Dormant ? 0.6f + Mathf.Sin(Time.time * 2f) * 0.3f
                               : ph == SealPhase.Full ? 4f + Mathf.Sin(Time.time * 6f) * 1.2f
                               : 1f + fill * 3f;
            }
        }
    }
}
