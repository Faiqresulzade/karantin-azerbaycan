// Karantin Azərbaycan - ruh sandığı (Origins): yaxınında ölən zombilərin ruhu dolur, dolanda sandıq yerə batır.
// Vəziyyət WorldState.ChestFill-dədir; dördü də dolanda hər oyunçu mükafat sandığından əlavə içki yeri ala bilər.
using System.Collections.Generic;
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class SoulChest : MonoBehaviour
    {
        public int Index;
        public Transform Visual, Fill;       // Fill: içindəki parıltı (dolduqca qalxır)
        public Light Glow;

        public static List<SoulChest> All => SceneRegistry.Get<SoulChest>(s => s.Index);

        float _sink;

        void Update()
        {
            var w = WorldState.Instance;
            if (w == null || Visual == null) return;
            float f = Mathf.Clamp01(w.ChestSoulsOf(Index) / (float)GameConfig.ChestSouls);
            bool full = f >= 1f;
            if (Fill && !full) Fill.localScale = new Vector3(Fill.localScale.x, Mathf.Lerp(Fill.localScale.y, Mathf.Max(0.02f, 0.42f * f), Time.deltaTime * 4f), Fill.localScale.z);
            if (Glow) { bool on = f > 0f && _sink < 1f; if (Glow.enabled != on) Glow.enabled = on; if (on) Glow.intensity = 0.6f + 2.4f * f; }
            if (!full || _sink >= 1f) return;
            _sink = Mathf.MoveTowards(_sink, 1f, Time.deltaTime / 2.5f);
            Visual.localPosition = new Vector3(0f, -1.3f * _sink * _sink, 0f);
            if (_sink >= 1f) Visual.gameObject.SetActive(false);
        }
    }
}
