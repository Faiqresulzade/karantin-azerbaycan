// Karantin Azərbaycan - dəzgah: hissələr tapılanda avadanlığı yığır (saxla), sonra istənilən qədər pulsuz verir.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class Workbench : Interactable
    {
        public Gadget Kind;
        public Transform Top;          // modelin qoyulduğu yer
        public Light Glow;
        Transform _model; int _shown = -1;

        bool Built(WorldState w) => w != null && w.GadgetBuilt(Kind);
        public override bool HoldToUse => !Built(WorldState.Instance);
        public override float HoldTime => 2.2f;

        public override string Prompt(InteractContext c)
        {
            var w = c.World;
            if (w == null || c.Health == null) return "";
            var g = c.Health.GetComponent<BakuQuarantine.Player.PlayerGadget>();
            if (g == null) return "";
            if (Built(w))
                return g.Held.Value == (byte)Kind && g.Charge.Value > 0.98f ? "" : Loc.Format("gd_take", Gadgets.Name(Kind));
            int n = Gadgets.PartsOwned(w.PartMask.Value, Kind);
            return n >= Gadgets.PartsPer ? Loc.Format("gd_build", Gadgets.Name(Kind)) : Loc.Format("gd_missing", Gadgets.Name(Kind), n, Gadgets.PartsPer);
        }

        public override bool ServerUse(InteractContext c)
        {
            var w = c.World;
            if (w == null || c.Health == null) return false;
            if (!Built(w)) return w.ServerBuildGadget(Kind);
            var g = c.Health.GetComponent<BakuQuarantine.Player.PlayerGadget>();
            return g != null && g.ServerGive(Kind);
        }

        void Update()
        {
            var w = WorldState.Instance;
            if (w == null || !w.IsSpawned) return;
            int st = Built(w) ? 99 : Gadgets.PartsOwned(w.PartMask.Value, Kind);
            if (st == _shown) return;
            _shown = st;
            if (Glow) { Glow.enabled = st > 0; Glow.intensity = st == 99 ? 3f : 1.2f; }
            if (_model) Destroy(_model.gameObject);
            _model = null;
            if (Top == null || st == 0) return;
            if (st == 99)
            {
                _model = Gadgets.Build(Kind, Top);
                _model.localScale = Vector3.one * (Kind == Gadget.Launcher ? 0.6f : 0.75f);
                if (Kind == Gadget.Shield) { _model.localPosition = new Vector3(0, 0.12f, 0); _model.localRotation = Quaternion.Euler(-78f, 0, 0); }
            }
            else
            {
                _model = new GameObject("Parts").transform; _model.SetParent(Top, false);
                for (int i = 0, k = 0; i < Gadgets.PartsPer; i++)
                {
                    if ((w.PartMask.Value & Gadgets.PartBit(Kind, i)) == 0) continue;
                    var p = Gadgets.BuildPart(Kind, i, _model); var m = p.Find("Mark"); if (m) m.gameObject.SetActive(false);
                    p.localScale = Vector3.one * 0.5f; p.localPosition = new Vector3(-0.45f + 0.45f * k++, 0, 0);
                }
            }
        }
    }
}
