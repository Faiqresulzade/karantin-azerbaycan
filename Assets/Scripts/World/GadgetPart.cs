// Karantin Azərbaycan - avadanlıq hissəsi: iki mümkün yerdən birində çıxır (hər oyunda təsadüfi), götürən komandanın adına götürür.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class GadgetPart : Interactable
    {
        public Gadget Kind;
        public int Part;
        public Vector3 AltPos; public Quaternion AltRot = Quaternion.identity;

        Vector3 _pos; Quaternion _rot; Transform _vis, _mark; int _seed = int.MinValue;

        public override float Range => 2f;
        public int Bit => Gadgets.PartBit(Kind, Part);

        void Awake() { _pos = transform.position; _rot = transform.rotation; }

        public override string Prompt(InteractContext c)
            => c.World == null || (c.World.PartMask.Value & Bit) != 0 ? "" : Loc.Format("gd_part", Gadgets.PartName(Kind, Part), Gadgets.Name(Kind));

        public override bool ServerUse(InteractContext c) => c.World != null && c.World.ServerPickPart(this);

        void Update()
        {
            var w = WorldState.Instance;
            if (w == null || !w.IsSpawned) return;
            if (_seed != w.PartSeed.Value)
            {
                _seed = w.PartSeed.Value;
                bool alt = (_seed & Bit) != 0;
                transform.SetPositionAndRotation(alt ? AltPos : _pos, alt ? AltRot : _rot);
            }
            bool show = (w.PartMask.Value & Bit) == 0;
            if (show && _vis == null) { _vis = Gadgets.BuildPart(Kind, Part, transform); _mark = _vis.Find("Mark"); }
            if (_vis == null) return;
            if (_vis.gameObject.activeSelf != show) _vis.gameObject.SetActive(show);
            if (show && _mark) _mark.localPosition = new Vector3(0, 1.15f + Mathf.Sin(Time.time * 2.5f) * 0.05f, 0);
        }
    }
}
