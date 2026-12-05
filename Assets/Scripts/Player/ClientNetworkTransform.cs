// Baku Quarantine - sahib-avtoritetli NetworkTransform (oyunçu hərəkəti gecikməsiz olsun).
using Unity.Netcode.Components;

namespace BakuQuarantine.Player
{
    public class ClientNetworkTransform : NetworkTransform
    {
        protected override bool OnIsServerAuthoritative() => false;
    }
}
