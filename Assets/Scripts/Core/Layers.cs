// Baku Quarantine - fizika qatları (ProjectSetup TagManager-də yaradır).
namespace BakuQuarantine.Core
{
    public static class Layers
    {
        public const int Default = 0, IgnoreRaycast = 2, Environment = 8, Props = 9, Barricade = 10, Zombie = 11, PlayerBody = 12, Interactable = 13,
                         Decor = 14,   // kolliziyasız dekor (dağıntı, ot, ağac tacları) - zəif cihazda yaxından kəsilir
                         Foliage = 15; // xarici ağac/kol modelləri: səviyyəyə görə uzaqdan kəsilir, kölgəsi Low/Medium-da sönür

        /// <summary>Statik mühit: divarlar, yer, proplar (oyunçu/zombi/interaktivlər daxil deyil).</summary>
        public const int EnvMask = (1 << Default) | (1 << Environment) | (1 << Props) | (1 << Foliage);

        /// <summary>Güllə üçün: mühit + barrikadalar + zombilər (oyunçu bədəni və trigger-lər xaric).</summary>
        public const int ShotMask = EnvMask | (1 << Barricade) | (1 << Zombie) | (1 << Interactable);
    }
}
