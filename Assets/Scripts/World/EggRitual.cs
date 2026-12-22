// Baku Quarantine - Easter egg ritual nöqtəsi. Üç möhür götürüləndən sonra iki yoldan biri seçilir (BO2 Buried kimi):
//  Yol 1 (Qız Qalası / dispetçer pultu): 60 s ərzində zombilər rituala axışır, sonra evakuasiya və qələbə.
//  Yol 2 (şəhərin içində ocaq): 75 s yanında durub qorumaq; sonda hamıya bütün içkilər, oyun davam edir.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class EggRitual : Interactable
    {
        public int Path = 1;
        public bool Electric;                // ikinci yol 28 May-da: alov əvəzinə qövslər
        public Light Glow;
        public Transform Circle;

        /// <summary>Yolun nöqtəsi (1 - evakuasiya, 2 - müdafiə).</summary>
        public static EggRitual Of(int path)
        {
            var l = SceneRegistry.Get<EggRitual>(r => r.Path);
            for (int i = 0; i < l.Count; i++) if (l[i] != null && l[i].Path == path) return l[i];
            return null;
        }
        public static EggRitual Instance => Of(1);

        public override bool HoldToUse => true;
        public override float HoldTime => GameConfig.RitualHoldTime;
        public override float Range => 3.5f;
        public override bool Silent => true;

        public override string Prompt(InteractContext c)
        {
            var w = c.World;
            if (w == null || w.RitualStarted || w.DefendDone.Value) return "";
            int n = w.SealsTaken, need = Mathf.Max(1, w.SealState.Count);
            if (n == 0) return "";
            return n >= need ? Loc.Get(Path == 2 ? "defend_start" : "ritual_start") : Loc.Format("ritual_need", n, need);
        }

        public override bool ServerUse(InteractContext c) => c.World != null && c.World.ServerStartRitual(Path);

        bool _burning; float _zapAt;
        /// <summary>Ocaq yananda alov (bir dəfə qurulur), 28 May-da hərdən qövs.</summary>
        void HearthFx(bool on)
        {
            if (!on) return;
            if (!Electric) { if (!_burning) { _burning = true; BakuQuarantine.Gameplay.Vfx.Attach("FireFloor", Circle, Vector3.zero, 0.8f); } return; }
            if (Time.time < _zapAt) return;
            _zapAt = Time.time + Random.Range(0.3f, 0.9f);
            BakuQuarantine.Gameplay.Vfx.Spawn("Zap", Circle.position + Circle.right * Random.Range(-0.5f, 0.5f), Quaternion.identity, 0.6f, 0.7f);
        }

        void Update()
        {
            var w = WorldState.Instance;
            if (w == null) return;
            bool running = w.RitualRunning && w.RitualPath.Value == Path;
            bool done = w.DefendDone.Value;
            bool lit = running || (done ? Path == 2 : w.SealsTaken > 0 && !w.RitualStarted);
            var warm = Path == 2;
            if (Glow)
            {
                if (Glow.enabled != lit) Glow.enabled = lit;
                if (lit)
                {
                    Glow.color = warm ? new Color(1f, 0.6f, 0.2f) : running ? new Color(0.55f, 0.9f, 1f) : new Color(0.35f, 0.6f, 1f);
                    Glow.intensity = running ? 5f + Mathf.Sin(Time.time * 10f) * 2f : done ? 3.5f : 0.5f + w.SealsTaken * 0.8f;
                }
            }
            if (Circle)
            {
                if (Circle.gameObject.activeSelf != lit) Circle.gameObject.SetActive(lit);
                if (lit && warm) HearthFx(running || done);
                if (lit && !warm) Circle.Rotate(0f, (running ? 90f : 15f) * Time.deltaTime, 0f, Space.World);
            }
        }
    }
}
