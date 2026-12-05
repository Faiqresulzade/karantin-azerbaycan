// Baku Quarantine - Easter egg ritual nöqtəsi (Qız Qalası). Üç möhür götürüləndən sonra saxlayaraq başladılır;
// 60 s ərzində zombilər rituala axışır, bitəndə evakuasiya başlayır (GameStateManager.StartExtraction).
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class EggRitual : Interactable
    {
        public Light Glow;
        public Transform Circle;

        public static EggRitual Instance
        {
            get { var l = SceneRegistry.Get<EggRitual>(r => 0); return l.Count > 0 ? l[0] : null; }
        }

        public override bool HoldToUse => true;
        public override float HoldTime => GameConfig.RitualHoldTime;
        public override float Range => 3.5f;
        public override bool Silent => true;

        public override string Prompt(InteractContext c)
        {
            var w = c.World;
            if (w == null || w.RitualStarted) return "";
            int n = w.SealsTaken, need = Mathf.Max(1, w.SealState.Count);
            if (n == 0) return "";
            return n >= need ? Loc.Get("ritual_start") : Loc.Format("ritual_need", n, need);
        }

        public override bool ServerUse(InteractContext c) => c.World != null && c.World.ServerStartRitual();

        void Update()
        {
            var w = WorldState.Instance;
            if (w == null) return;
            bool running = w.RitualRunning;
            if (Glow)
            {
                Glow.enabled = running || w.SealsTaken > 0;
                Glow.color = running ? new Color(0.55f, 0.9f, 1f) : new Color(0.35f, 0.6f, 1f);
                Glow.intensity = running ? 5f + Mathf.Sin(Time.time * 10f) * 2f : 0.5f + w.SealsTaken * 0.8f;
            }
            if (Circle)
            {
                Circle.gameObject.SetActive(running || w.SealsTaken > 0);
                Circle.Rotate(0f, (running ? 90f : 15f) * Time.deltaTime, 0f, Space.World);
            }
        }
    }
}
