// Karantin Azərbaycan - Təbərzinin asıldığı yer: üç daş şir (LionHead) doyanda hər oyunçu öz baltasını götürür.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    /// <summary>Təbərzinin asıldığı yer: şirlər doyanda hər oyunçu birini götürə bilir (BO2: hərəyə bir).</summary>
    public class AxeStand : Interactable
    {
        public Transform Slot;               // balta burada fırlanır
        public Light Glow;
        Transform _model;

        public override bool HoldToUse => true;
        public override float HoldTime => 1.2f;

        public override string Prompt(InteractContext c)
        {
            var w = c.World;
            if (w == null || c.Weapons == null || c.Weapons.HasAxe.Value) return "";
            return w.AxeReady ? Loc.Get("axe_take") : Loc.Format("axe_hungry", w.HeadsFull, w.HeadFed.Count);
        }

        public override bool ServerUse(InteractContext c)
        {
            var w = c.World;
            if (w == null || c.Weapons == null || !w.AxeReady || c.Weapons.HasAxe.Value) return false;
            c.Weapons.GrantAxeRpc();
            c.Health.VoiceRpc("box_wonder");
            c.Stats?.NoticeRpc("axe_got", 0);
            return true;
        }

        void Update()
        {
            var w = WorldState.Instance;
            if (w == null || !w.IsSpawned) return;
            var me = Player.PlayerHealth.Local;
            var mine = me != null ? me.GetComponent<Player.WeaponSystem>() : null;
            bool show = w.AxeReady && (mine == null || !mine.HasAxe.Value);
            if (show && _model == null && Slot) { _model = Gadgets.BuildAxe(Slot); _model.localScale = Vector3.one * 1.1f; }
            if (_model && _model.gameObject.activeSelf != show) _model.gameObject.SetActive(show);
            if (_model && show) { _model.localRotation = Quaternion.Euler(0f, Time.time * 60f, 0f); _model.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 1.6f) * 0.05f, 0f); }
            if (Glow && Glow.enabled != show) Glow.enabled = show;
        }
    }
}
