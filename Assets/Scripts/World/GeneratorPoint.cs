// Baku Quarantine - generator: oyunçu başına 200 xal, 30 san ərzində yanında dayanıb zombilərdən qorumaq lazımdır.
// Yanan generator içki maşınlarına və gücləndiriciyə güc verir; sonrakı raundlarda zombilər onu geri almağa çalışa bilər.
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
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
            Effects(ph);
        }

        // işə düşəndə qığılcım və qara tüstü, işləyəndə boru sakit tüstülənir, mübahisəlidirsə qığılcım atır
        GenPhase _was; bool _seen; float _puffAt, _sparkAt;
        void Effects(GenPhase ph)
        {
            float t = Time.time; var top = transform.position + Vector3.up * 1.25f;
            if (_seen && ph != _was && HitFx.Near(top, 45f))
            {
                HitFx.Shower(top + Vector3.down * 0.4f, Vector3.up * 0.8f, 26f, 5f, new Color(1f, 0.75f, 0.4f));
                for (int i = 0; i < 4; i++) HitFx.Exhaust(top, Vector3.up, 0.55f, 0.5f);
                if (ph == GenPhase.On) HitFx.Reward(top, new Color(1f, 0.8f, 0.4f), 1.3f);
            }
            _seen = true; _was = ph; if (ph == GenPhase.Off) return;
            if (t >= _puffAt) { _puffAt = t + (PerfTiers.Level == 0 ? 0.6f : 0.28f); if (HitFx.Near(top, 26f)) HitFx.Exhaust(top, Vector3.up, 0.32f, ph == GenPhase.On ? 0.28f : 0.42f); }
            if (ph != GenPhase.On && t >= _sparkAt) { _sparkAt = t + Random.Range(0.25f, 0.9f); if (HitFx.Near(top, 26f)) HitFx.Shower(transform.position + Vector3.up * Random.Range(0.5f, 1.1f) + Random.insideUnitSphere * 0.3f, Vector3.up * 0.5f + Random.insideUnitSphere * 0.6f, ph == GenPhase.Contested ? 9f : 6f, 3.6f, ph == GenPhase.Contested ? new Color(1f, 0.45f, 0.25f) : new Color(1f, 0.8f, 0.45f)); }
        }
    }
}
