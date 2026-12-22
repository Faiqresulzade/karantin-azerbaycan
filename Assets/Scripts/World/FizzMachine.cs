// Karantin Azərbaycan - Bəxt Maşını (BO2 Der Wunderfizz): 1500 xala təsadüfi içki. Xəritədə bir neçə yeri var, eyni anda biri
// işləyir (üstündə ildırım və işıq); bir neçə istifadədən sonra başqa yerə keçir. Vəziyyət WorldState.Fizz-dədir.
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class FizzMachine : Interactable
    {
        public int Location;
        public int RequiredGenerator = -1;
        public Renderer Orb;
        public Light Glow;

        public static List<FizzMachine> All => SceneRegistry.Get<FizzMachine>(s => s.Location);

        MaterialPropertyBlock _mpb; float _next; int _shown = -1; float _zapAt;
        static readonly int P_Base = Shader.PropertyToID("_BaseColor"), P_Emis = Shader.PropertyToID("_EmissionColor");

        bool Powered(WorldState w) => w == null || w.GeneratorOn(RequiredGenerator) || WorldState.TurbineNear(transform.position);

        public override string Prompt(InteractContext c)
        {
            var w = c.World;
            if (w == null || c.Health == null || !GameStateManager.MagicOn || w.FizzLocation.Value != Location) return "";
            if (w.Fizz.Value == FizzPhase.Result) return w.FizzUser.Value == c.ClientId ? $"{Loc.Get("take")}: {Perks.Name(w.FizzPerk.Value)}" : "";
            if (w.Fizz.Value != FizzPhase.Idle) return "";
            if (!Powered(w)) return Loc.Get("need_power");
            if (Perks.CountOf(c.Health.OwnedPerks) >= c.Health.PerkLimit) return Loc.Format("perk_limit", c.Health.PerkLimit);
            return Price(Loc.Get("fizz"), GameConfig.FizzCost);
        }

        public override bool ServerUse(InteractContext c)
        {
            var w = c.World;
            if (w == null || c.Health == null || c.Stats == null || !GameStateManager.MagicOn || w.FizzLocation.Value != Location) return false;
            if (w.Fizz.Value == FizzPhase.Result) return w.ServerTakeFizz(c.Health);
            return Powered(w) && w.ServerUseFizz(c.Health, c.Stats);
        }

        void Update()
        {
            var w = WorldState.Instance;
            if (w == null) return;
            bool here = w.FizzLocation.Value == Location && w.Fizz.Value != FizzPhase.Moving && Powered(w) && GameStateManager.MagicOn;
            if (Glow) { if (Glow.enabled != here) Glow.enabled = here; }
            int show = !here ? -1 : w.Fizz.Value == FizzPhase.Result ? w.FizzPerk.Value : _shown;
            if (here && w.Fizz.Value == FizzPhase.Spinning && Time.time >= _next) { _next = Time.time + 0.14f; show = (Mathf.Max(0, _shown) + 1 + Random.Range(0, Perks.Count - 1)) % Perks.Count; }
            if (here && w.Fizz.Value == FizzPhase.Idle) show = -2;
            if (show != _shown)
            {
                _shown = show;
                var c = show >= 0 ? Perks.Colors[show] : show == -2 ? new Color(0.45f, 0.75f, 1f) : new Color(0.05f, 0.05f, 0.06f);
                if (Orb)
                {
                    if (_mpb == null) _mpb = new MaterialPropertyBlock();
                    _mpb.SetColor(P_Base, c); _mpb.SetColor(P_Emis, show == -1 ? Color.black : c * 4f);
                    Orb.SetPropertyBlock(_mpb);
                }
                if (Glow) Glow.color = c;
            }
            if (here && Glow) Glow.intensity = w.Fizz.Value == FizzPhase.Spinning ? 4f + Mathf.Sin(Time.time * 30f) * 2f : 2.4f;
            if (here && Time.time >= _zapAt)
            {
                _zapAt = Time.time + Random.Range(2.5f, 5f);
                var cam = Camera.main;
                if (cam != null && (cam.transform.position - transform.position).sqrMagnitude < 40f * 40f)
                    BakuQuarantine.Gameplay.Vfx.Spawn("Zap", transform.position + Vector3.up * 2.5f + transform.forward * 0.45f, Quaternion.identity, 0.8f, 0.8f);
            }
        }
    }
}
