// Karantin Azərbaycan - birlikdə oyunda ünsiyyət: "bura bax" işarəsi və hazır ifadələr. Sərbəst mətn və səsli söhbət yoxdur:
// tanımadığın adamla oynayanda təhqir/spam riski və mağazanın əlavə tələbləri olmasın.
using BakuQuarantine.Core;
using BakuQuarantine.World;
using BakuQuarantine.Zombies;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public enum PingKind : byte { Spot, Danger, Item }

    public partial class PlayerStats
    {
        /// <summary>Hazır ifadələr (Loc "say0".."say7").</summary>
        public const int Phrases = 8;
        float _commAt; double _commServer;

        /// <summary>Kimin, harada, nə: TeamOverlay göstərir.</summary>
        public static event System.Action<PlayerStats, PingKind, Vector3> OnPing;

        void CommsTick()
        {
            if (!GameInput.ConsumePing() || All.Count < 2 || Time.time < _commAt) return;
            var c = GetComponent<MobileFPSController>();
            if (c == null || c.Cam == null) return;
            var o = c.Cam.transform.position; var d = c.Cam.transform.forward;
            var kind = PingKind.Spot; Vector3 at;
            if (Physics.Raycast(o, d, out var h, 90f, Layers.ShotMask, QueryTriggerInteraction.Ignore))
            {
                at = h.point;
                if (h.collider.GetComponentInParent<ZombieAI>() != null) kind = PingKind.Danger;
            }
            else at = o + d * 60f;
            // baxılan yerə yaxın alına bilən əşya varsa onu göstər
            if (kind == PingKind.Spot)
            {
                Interactable best = null; float bd = 2.2f * 2.2f;
                foreach (var it in Interactable.All) { if (it == null || !it.isActiveAndEnabled) continue; float q = it.DistSq(at); if (q < bd) { bd = q; best = it; } }
                if (best != null) { kind = PingKind.Item; at = best.transform.position + Vector3.up; }
            }
            _commAt = Time.time + 0.7f;
            PingRpc(at, kind);
        }

        public void Say(int phrase)
        {
            if (!IsOwner || phrase < 0 || phrase >= Phrases || Time.time < _commAt) return;
            _commAt = Time.time + 0.7f;
            SayRpc((byte)phrase);
        }

        // spam: server eyni oyunçudan 0.5 s-dən tez gələni ötürmür
        bool CommAllowed() { double t = NetworkManager.ServerTime.Time; if (t < _commServer) return false; _commServer = t + 0.5; return true; }

        [Rpc(SendTo.Server)]
        void PingRpc(Vector3 at, PingKind kind) { if (CommAllowed()) PingShowRpc(at, kind); }
        [Rpc(SendTo.ClientsAndHost)]
        void PingShowRpc(Vector3 at, PingKind kind) { ProcAudio.PlayUi(ProcAudio.UiMove(), 0.8f); OnPing?.Invoke(this, kind, at); }

        [Rpc(SendTo.Server)]
        void SayRpc(byte p) { if (p < Phrases && CommAllowed()) SayShowRpc(p); }
        [Rpc(SendTo.ClientsAndHost)]
        void SayShowRpc(byte p)
        {
            var ph = GetComponent<PlayerHealth>();
            var c = ph != null && ph.Character != null ? ph.Character.Color : Color.white;
            GameEvents.Subtitle(DisplayName, c, Loc.Get("say" + p));
            ProcAudio.PlayUi(ProcAudio.UiSelect(), 0.5f);
        }
    }
}
