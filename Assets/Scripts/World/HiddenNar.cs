// Karantin Azərbaycan - gizli narlar: üçü də tapılanda gizli musiqi çalınır (WorldState.ServerFindNar).
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    /// <summary>Gizli nar (janrdaki gizli mahnı kimi): xəritədə üç dənədir, üçünü də tapanda musiqi çalınır.</summary>
    public class HiddenNar : Interactable
    {
        public int Index;
        public GameObject Visual;

        public override float Range => 1.7f;
        public override bool Silent => true;
        public override string Prompt(InteractContext c) => Found ? "" : Loc.Get("nar");
        public bool Found => WorldState.Instance != null && (WorldState.Instance.NarMask.Value & (1 << Index)) != 0;
        public override bool ServerUse(InteractContext c) => c.World != null && c.World.ServerFindNar(Index);

        void Update() { if (Visual && Visual.activeSelf == Found && WorldState.Instance != null) Visual.SetActive(!Found); }
    }
}
