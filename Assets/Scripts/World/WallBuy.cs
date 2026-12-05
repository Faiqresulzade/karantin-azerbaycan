// Baku Quarantine - divardan silah alışı (BO2 təbaşir çertyoju): alış, sursat (yarı qiymət; gücləndirilmiş - 4500), Xəncər.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class WallBuy : Interactable
    {
        public int WeaponId;
        public bool Bowie;

        int AmmoCost(InteractContext c) => c.Weapons.IsUpgraded(WeaponId) ? GameConfig.UpgradedAmmoCost : Mathf.Max(10, Cost / 2);

        public override string Prompt(InteractContext c)
        {
            if (c.Weapons == null) return "";
            if (Bowie) return c.Weapons.HasBowie.Value ? "" : Price($"{Loc.Get("buy")}: {Loc.Get("bowie")}", Cost);
            var w = Weapons.Get(WeaponId);
            if (c.Weapons.HasWeapon(WeaponId)) return Price($"{Loc.Get("ammo")}: {Weapons.DisplayName(WeaponId, c.Weapons.IsUpgraded(WeaponId))}", AmmoCost(c));
            return Price($"{Loc.Get("buy")}: {w.Name}", Cost);
        }

        public override bool ServerUse(InteractContext c)
        {
            if (c.Weapons == null || c.Stats == null) return false;
            if (Bowie)
            {
                if (c.Weapons.HasBowie.Value || !c.Stats.TrySpend(Cost)) return false;
                c.Weapons.GrantBowieRpc();
                return true;
            }
            if (c.Weapons.HasWeapon(WeaponId))
            {
                if (!c.Stats.TrySpend(AmmoCost(c))) return false;
                c.Weapons.RefillRpc(WeaponId);
                return true;
            }
            if (!c.Stats.TrySpend(Cost)) return false;
            c.Weapons.GrantWeaponRpc(WeaponId, false);
            return true;
        }
    }
}
