// Karantin Azərbaycan - divardakı daş şir başı (BO2 Mob of the Dead-dəki üç baş): yaxınında ölən zombiləri yeyir.
// 6 zombidən sonra doyub yenidən daşa çevrilir; üçü də doyanda Təbərzin götürülə bilər (AxeStand). Vəziyyət WorldState.HeadFed-dədir.
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class LionHead : MonoBehaviour
    {
        public int Index;
        public Transform Head, Jaw;
        public GameObject Eyes;              // yanan gözlər (oyananda)
        public Light Glow;

        public static List<LionHead> All => SceneRegistry.Get<LionHead>(h => h.Index);

        float _chew, _jaw, _out; Vector3 _rest; bool _init;

        /// <summary>Bir zombini yedi: ruhu ağzına uçur, baş irəli çıxıb çeynəyir.</summary>
        public void Eat(Vector3 from)
        {
            _chew = 1.6f;
            var at = Head ? Head.position : transform.position + Vector3.up * 1.7f;
            SoulWisp.Spawn(from, at);
            ProcAudio.PlayAt(ProcAudio.Growl(), at, 0.9f, 26f);
            Vfx.Spawn("Blood", at + transform.forward * 0.25f, Quaternion.LookRotation(transform.forward), 1.4f, 0.8f, 0.05f);
        }

        void Update()
        {
            var w = WorldState.Instance;
            if (w == null || Head == null) return;
            if (!_init) { _init = true; _rest = Head.localPosition; }
            int meals = w.HeadMealsOf(Index);
            bool full = meals >= GameConfig.HeadMeals, awake = meals > 0 && !full || _chew > 0f;
            _chew = Mathf.Max(0f, _chew - Time.deltaTime);
            // oyaq baş divardan bir az irəli çıxır və ağzı aralıdır; yeyəndə çənə tez-tez açılıb-yumulur
            _out = Mathf.MoveTowards(_out, awake ? 1f : 0f, Time.deltaTime * 2f);
            float want = _chew > 0f ? 0.5f + 0.5f * Mathf.Sin(Time.time * 17f) : awake ? 0.45f + 0.12f * Mathf.Sin(Time.time * 2.2f) : 0f;
            _jaw = Mathf.MoveTowards(_jaw, want, Time.deltaTime * 9f);
            Head.localPosition = _rest + new Vector3(0f, 0f, 0.14f * _out);
            if (Jaw) Jaw.localRotation = Quaternion.Euler(28f * _jaw, 0f, 0f);
            bool eyes = awake || full;
            if (Eyes && Eyes.activeSelf != eyes) Eyes.SetActive(eyes);
            if (Glow)
            {
                if (Glow.enabled != eyes) Glow.enabled = eyes;
                if (eyes) { Glow.color = full ? new Color(0.5f, 1f, 0.6f) : new Color(1f, 0.35f, 0.15f); Glow.intensity = full ? 1.2f : 1f + 1.6f * meals / GameConfig.HeadMeals + (_chew > 0f ? 1.5f : 0f); }
            }
        }
    }
}
