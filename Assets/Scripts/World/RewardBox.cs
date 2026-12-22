// Karantin Azərbaycan - mükafat sandığı (Origins): yaxınlaşanda tapşırıqların gedişini göstərir, tamamlananın mükafatını verir.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class RewardBox : Interactable
    {
        public Transform Lid;
        public Light Glow;

        public override string Prompt(InteractContext c)
        {
            var w = c.World;
            if (w == null || c.Stats == null) return "";
            int r = Challenges.NextReward(c.Stats, w);
            if (r >= 0) return Loc.Get("ch_claim") + ": " + Loc.Get("ch_r" + r);
            if (c.Stats.Claimed.Value == (1 << Challenges.Count) - 1) return Loc.Get("ch_all");
            var a = new object[Challenges.Count * 2];
            for (int i = 0; i < Challenges.Count; i++)
            {
                int goal = Challenges.Goal(i, w);
                a[i * 2] = Mathf.Min(goal, Challenges.Progress(i, c.Stats, w)); a[i * 2 + 1] = goal;
            }
            return Loc.Format("ch_progress", a);
        }

        public override bool ServerUse(InteractContext c) => c.World != null && c.World.ServerClaimReward(c.Health, c.Stats, c.Weapons);

        void Update()
        {
            var w = WorldState.Instance;
            var me = BakuQuarantine.Player.PlayerStats.Local;
            bool ready = w != null && me != null && Challenges.NextReward(me, w) >= 0;
            if (Lid) Lid.localRotation = Quaternion.Slerp(Lid.localRotation, Quaternion.Euler(ready ? -65f : 0f, 0, 0), Time.deltaTime * 4f);
            if (Glow) { if (Glow.enabled != ready) Glow.enabled = ready; if (ready) Glow.intensity = 3f + Mathf.Sin(Time.time * 4f); }
        }
    }
}
