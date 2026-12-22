// Baku Quarantine - içki maşını (BO2 Perk-a-Cola): generator gücü lazımdır (Origins), limit 4,
// solo Dirilmə İçkisi 500 xal və 3 dəfədən sonra maşın yox olur.
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class PerkMachine : Interactable
    {
        public int Perk;
        public int RequiredGenerator = -1;
        public Light IndicatorLight;
        public GameObject Visual;

        static bool Solo => PlayerHealth.All.Count <= 1;

        bool Powered(WorldState w) => w == null || ((w.GeneratorOn(RequiredGenerator) || WorldState.TurbineNear(transform.position)) && !w.PerkEmped(Perk));

        public override bool Lockable => true;
        public override bool BossTargetable(WorldState w) => Powered(w) && gameObject.activeInHierarchy;
        bool SoloQrGone(WorldState w) => Perk == Perks.Revive && Solo && w != null && w.SoloQrBought.Value >= GameConfig.SoloQuickReviveUses;

        public override string Prompt(InteractContext c)
        {
            if (c.Health == null || SoloQrGone(c.World) || !GameStateManager.MagicOn) return "";
            if (!Powered(c.World)) return Loc.Get(c.World.PerkEmped(Perk) ? "perk_emp" : "need_power");
            if (Perks.Has(c.Health.OwnedPerks, Perk)) return "";
            if (Perks.CountOf(c.Health.OwnedPerks) >= c.Health.PerkLimit) return Loc.Format("perk_limit", c.Health.PerkLimit);
            return Price(Perks.Name(Perk), Perks.CostFor(Perk, c.Solo));
        }

        public override bool ServerUse(InteractContext c)
        {
            if (c.Health == null || c.Stats == null || SoloQrGone(c.World) || !Powered(c.World) || !GameStateManager.MagicOn) return false;
            if (Perks.Has(c.Health.OwnedPerks, Perk) || Perks.CountOf(c.Health.OwnedPerks) >= c.Health.PerkLimit) return false;
            int cost = Perks.CostFor(Perk, c.Solo), paid = c.Stats.CostNow(cost);
            if (!c.Stats.TrySpend(cost)) return false;
            if (!c.Health.ServerAddPerk(Perk)) { c.Stats.Refund(cost); return false; }
            if (Perk == Perks.Revive && c.Solo && c.World != null) c.World.SoloQrBought.Value++;
            c.Stats.PermaPerkBought(Perk, paid);
            c.Health.VoiceRpc("perk_" + Perks.Keys[Perk]);
            return true;
        }

        void Update()
        {
            var w = WorldState.Instance;
            bool gone = SoloQrGone(w) || !GameStateManager.MagicOn;
            bool on = Powered(w) && !gone;
            if (IndicatorLight) IndicatorLight.enabled = on;
            if (Visual && Visual.activeSelf == gone) Visual.SetActive(!gone);
        }
    }
}
