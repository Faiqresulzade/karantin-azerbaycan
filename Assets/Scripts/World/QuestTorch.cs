// Karantin Azərbaycan - tapşırıq məşəli (28 May-da izolyator). Xəritənin möcüzə silahı ilə düzgün ardıcıllıqla vurulur:
// lövhəsindəki nöqtələrin sayı onun növbəsidir. Dördü də yananda silah pulsuz güclənir (WorldState.ServerTorchHit).
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class QuestTorch : MonoBehaviour
    {
        public int Index;
        public bool Electric;
        public Transform Flame;              // alov/qövs nöqtəsi
        public GameObject[] Dots;            // 1-4 nöqtə
        public GameObject Ember;             // yanan nüvə
        public Light Glow;

        public static List<QuestTorch> All => SceneRegistry.Get<QuestTorch>(t => t.Index);
        public Vector3 FlamePoint => Flame ? Flame.position : transform.position + Vector3.up * 2f;

        int _shown = -1; bool _lit; GameObject _fx; float _zapAt;

        void Update()
        {
            var w = WorldState.Instance;
            if (w == null || !w.IsSpawned) return;
            int order = w.TorchOrder(Index);
            if (order != _shown)
            {
                _shown = order;
                for (int i = 0; Dots != null && i < Dots.Length; i++) if (Dots[i]) Dots[i].SetActive(i <= order);
            }
            bool lit = w.TorchLit(Index);
            if (lit != _lit)
            {
                _lit = lit;
                if (Ember) Ember.SetActive(lit);
                if (Glow) Glow.enabled = lit;
                if (_fx) { Destroy(_fx); _fx = null; }
                if (lit && !Electric && Flame) _fx = Vfx.Attach("Burn", Flame, Vector3.zero, 0.7f);
                ProcAudio.PlayAt(lit ? ProcAudio.Ignite() : ProcAudio.Denied(), FlamePoint, 0.9f, 30f);
            }
            if (!lit) return;
            if (Glow) Glow.intensity = 2f + Mathf.PerlinNoise(Time.time * 6f, Index * 3.7f) * 1.4f;
            if (Electric && Time.time >= _zapAt) { _zapAt = Time.time + Random.Range(0.5f, 1.3f); Vfx.Spawn("Zap", FlamePoint, Quaternion.identity, 0.6f, 0.6f); }
        }
    }
}
