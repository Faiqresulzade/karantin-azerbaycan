// Karantin Azərbaycan - oyun ayarları (BO2 "Custom Game"): başlanğıc raundu, yalnız başa atəş, "sehr" (sandıq, içkilər,
// gücləndirici, bonuslar). Host menyuda seçir (GameSettings), oyunda GameStateManager.RulesPacked ilə hamıya paylanır.
// Standart olmayan ayarla oynanan oyun rekord sayılmır.
using UnityEngine;

namespace BakuQuarantine.Core
{
    public struct MatchRules
    {
        public int StartRound;
        public bool HeadshotsOnly;
        public bool Magic;

        /// <summary>BO2-dəki seçimlər.</summary>
        public static readonly int[] StartRounds = { 1, 5, 10, 15, 20 };
        public static MatchRules Default => new MatchRules { StartRound = 1, HeadshotsOnly = false, Magic = true };
        public bool IsDefault => StartRound <= 1 && !HeadshotsOnly && Magic;

        public static MatchRules FromSettings() => new MatchRules { StartRound = GameSettings.StartRound, HeadshotsOnly = GameSettings.HeadshotsOnly, Magic = GameSettings.Magic };

        public int Pack() => Mathf.Clamp(StartRound, 1, 255) | (HeadshotsOnly ? 1 << 8 : 0) | (Magic ? 0 : 1 << 9);
        public static MatchRules Unpack(int v) => new MatchRules { StartRound = Mathf.Max(1, v & 0xFF), HeadshotsOnly = (v & (1 << 8)) != 0, Magic = (v & (1 << 9)) == 0 };

        /// <summary>Yüksək raunddan başlayanda oyunçuya silah almaq üçün başlanğıc xalı verilir.</summary>
        public int StartPoints => GameConfig.StartPoints * Mathf.Max(1, StartRound);

        /// <summary>Menyuda qısa təsvir: "Raund 1 · Standart".</summary>
        public string Summary()
        {
            string s = Loc.Format("r_round_fmt", StartRound);
            if (HeadshotsOnly) s += " · " + Loc.Get("r_headshots");
            if (!Magic) s += " · " + Loc.Get("r_nomagic");
            return IsDefault ? s + " · " + Loc.Get("r_standard") : s;
        }
    }
}
