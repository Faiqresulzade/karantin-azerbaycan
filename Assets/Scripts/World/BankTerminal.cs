// Karantin Azərbaycan - bankomat (BO2 bankı): sol yarısı xal yatırır, sağ yarısı çıxarır (1000-1000, çıxarış haqqı 100).
// Balans telefonda saxlanır və növbəti oyunlarda qalır.
using BakuQuarantine.Core;

namespace BakuQuarantine.World
{
    public class BankTerminal : Interactable
    {
        public bool Withdraw;

        public override float Range => 1.9f;

        public override string Prompt(InteractContext c)
        {
            if (c.Stats == null) return "";
            if (!c.Stats.ProfileOn.Value) return Loc.Get("profile_off");
            int b = c.Stats.Bank.Value;
            if (Withdraw) return b < GameConfig.BankStep ? Loc.Format("bank_empty", b) : Loc.Format("bank_out", GameConfig.BankStep - GameConfig.BankFee, b);
            return b + GameConfig.BankStep > GameConfig.BankCap ? Loc.Format("bank_full", b) : Loc.Format("bank_in", GameConfig.BankStep, b);
        }

        public override bool ServerUse(InteractContext c) => c.Stats != null && (Withdraw ? c.Stats.ServerWithdraw() : c.Stats.ServerDeposit());
    }
}
