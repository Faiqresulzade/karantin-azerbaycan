// Karantin Azərbaycan - xəritə içi tapşırıqlar (BO2 Origins "Challenges"): 1-3 hər oyunçunun özününkü, 4 komandanındır.
// Tamamlananda mükafat sandığından (RewardBox) götürülür: pulsuz gücləndirmə, limitdən artıq içki, bonuslar, əlavə içki yeri.
using BakuQuarantine.Player;
using BakuQuarantine.World;

namespace BakuQuarantine.Core
{
    public static class Challenges
    {
        public const int Headshots = 0, Spend = 1, Generators = 2, Souls = 3, Count = 4;

        public static int Goal(int i, WorldState w) => i switch
        {
            Headshots => GameConfig.ChallengeHeadshots,
            Spend => GameConfig.ChallengeSpend,
            Generators => w != null && w.GenState.Count > 0 ? w.GenState.Count : 2,
            _ => w != null && w.ChestFill != null && w.ChestFill.Count > 0 ? w.ChestFill.Count : 4,
        };

        public static int Progress(int i, PlayerStats s, WorldState w)
        {
            if (s == null) return 0;
            switch (i)
            {
                case Headshots: return s.Headshots.Value;
                case Spend: return s.Spent.Value;
                case Generators: { int n = 0; for (int m = s.GenMask.Value; m != 0; m &= m - 1) n++; return n; }
                default: return w != null ? w.ChestsFull : 0;
            }
        }

        public static bool Done(int i, PlayerStats s, WorldState w) => Progress(i, s, w) >= Goal(i, w);
        public static bool Claimed(int i, PlayerStats s) => s != null && (s.Claimed.Value & (1 << i)) != 0;

        /// <summary>Tamamlanmış, hələ götürülməmiş ilk mükafat (-1 = yoxdur).</summary>
        public static int NextReward(PlayerStats s, WorldState w)
        {
            for (int i = 0; i < Count; i++) if (!Claimed(i, s) && Done(i, s, w)) return i;
            return -1;
        }
    }
}
