// Baku Quarantine - generator (Origins kimi): oyunçu başına 200 xal, 30 san ərzində yanında dayanıb zombilərdən qorumaq lazımdır.
// Yanan generator içki maşınlarına və gücləndiriciyə güc verir; sonrakı raundlarda zombilər onu geri almağa çalışa bilər.
using System.Collections.Generic;
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class GeneratorPoint : Interactable
    {
        public int Index;
        public Light Lamp;

        public static List<GeneratorPoint> All => SceneRegistry.Get<GeneratorPoint>(g => g.Index);

        public override bool HoldToUse => true;
        public override float Range => 3f;

        AudioSource _hum;

        public override string Prompt(InteractContext c)
        {
            var w = c.World;
            if (w == null) return "";
            return w.Gen(Index) == GenPhase.Off ? Price(Loc.Get("generator"), w.GeneratorCost(this)) : "";
        }

        public override bool ServerUse(InteractContext c) => c.World != null && c.Stats != null && c.World.ServerStartGenerator(this, c.Stats);

        void Update()
        {
            var w = WorldState.Instance;
            if (w == null) return;
            var ph = w.Gen(Index);
            if (Lamp)
            {
                Lamp.enabled = ph != GenPhase.Off;
                Lamp.color = ph == GenPhase.Contested ? new Color(1f, 0.25f, 0.15f) : ph == GenPhase.Capturing ? new Color(1f, 0.85f, 0.4f) : new Color(1f, 0.75f, 0.35f);
                Lamp.intensity = ph == GenPhase.Capturing || ph == GenPhase.Contested ? 2.5f + Mathf.Sin(Time.time * 9f) * 1.5f : 4f;
            }
            bool run = ph != GenPhase.Off;
            if (run && _hum == null)
            {
                _hum = gameObject.AddComponent<AudioSource>();
                _hum.clip = ProcAudio.Generator(); _hum.loop = true; _hum.spatialBlend = 1f; _hum.maxDistance = 30f;
                _hum.rolloffMode = AudioRolloffMode.Linear; _hum.volume = 0.5f; _hum.Play();
            }
            if (_hum) _hum.enabled = run;
        }
    }
}
