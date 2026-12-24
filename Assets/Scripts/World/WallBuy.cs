// Baku Quarantine - divardan silah alışı (klassik təbaşir çertyoju): alış, sursat (yarı qiymət; gücləndirilmiş - 4500), Xəncər.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class WallBuy : Interactable
    {
        public int WeaponId;
        public bool Bowie;
        public int Equip;          // 0 silah/xəncər, 1 Claymore (mina), 2 Semtex (yapışan qumbara), 3 elektrik kasteti

        int AmmoCost(InteractContext c) => c.Weapons.IsUpgraded(WeaponId) ? GameConfig.UpgradedAmmoCost : Mathf.Max(10, Cost / 2);

        public override string Prompt(InteractContext c)
        {
            if (c.Weapons == null) return "";
            if (Equip == 1) return c.Weapons.HasClaymore.Value && c.Weapons.Mines.Value >= GameConfig.MaxMines ? "" : Price($"{Loc.Get("buy")}: {Loc.Get("claymore")}", Cost);
            if (Equip == 2) return c.Weapons.LethalKind.Value == 1 && c.Weapons.Lethal.Value >= GameConfig.MaxGrenades ? "" : Price($"{Loc.Get("buy")}: {Loc.Get("semtex")}", Cost);
            if (Equip == 3) return c.Weapons.HasKastet.Value ? "" : Price($"{Loc.Get("buy")}: {Loc.Get("galva")}", Cost);
            if (Bowie) return c.Weapons.HasBowie.Value ? "" : Price($"{Loc.Get("buy")}: {Loc.Get("bowie")}", Cost);
            var w = Weapons.Get(WeaponId);
            if (c.Weapons.HasWeapon(WeaponId)) return Price($"{Loc.Get("ammo")}: {Weapons.DisplayName(WeaponId, c.Weapons.IsUpgraded(WeaponId))}", AmmoCost(c));
            return Price($"{Loc.Get("buy")}: {w.Name}", Cost);
        }

        public override bool ServerUse(InteractContext c)
        {
            if (c.Weapons == null || c.Stats == null) return false;
            if (Equip == 1)
            {
                if ((c.Weapons.HasClaymore.Value && c.Weapons.Mines.Value >= GameConfig.MaxMines) || !c.Stats.TrySpend(Cost)) return false;
                c.Weapons.GrantClaymoreRpc();
                return true;
            }
            if (Equip == 2)
            {
                if ((c.Weapons.LethalKind.Value == 1 && c.Weapons.Lethal.Value >= GameConfig.MaxGrenades) || !c.Stats.TrySpend(Cost)) return false;
                c.Weapons.GrantSemtexRpc();
                return true;
            }
            if (Equip == 3)
            {
                if (c.Weapons.HasKastet.Value || !c.Stats.TrySpend(Cost)) return false;
                c.Weapons.GrantKastetRpc();
                return true;
            }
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
            // Təzə Başlayan (daimi üstünlük): ən ucuz divar silahının yerinə bir dəfə Plazma Tapança
            if (WeaponId == Weapons.Qala14 || WeaponId == Weapons.Olimp)
            {
                if (c.Stats.HasPerma(PermaPerks.Rookie) && !c.Weapons.HasWeapon(Weapons.Plazma))
                {
                    c.Stats.PermaLose(PermaPerks.Rookie);
                    c.Weapons.GrantWeaponRpc(Weapons.Plazma, false);
                    c.Health.VoiceRpc("box_wonder");
                    return true;
                }
                c.Stats.PermaStep(PermaPerks.Rookie);
            }
            c.Weapons.GrantWeaponRpc(WeaponId, false);
            return true;
        }
    }
}
