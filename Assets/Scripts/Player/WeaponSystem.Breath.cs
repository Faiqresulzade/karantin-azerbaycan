// Karantin Azərbaycan - snayper nəfəsi (klassik "hold breath"). Nişan alanda nəfəs özü saxlanır: 4 s nişan sabitdir, sonra əl titrəyir;
// nişandan çıxanda nəfəs qayıdır. Ayrıca düymə yoxdur - telefonda barmaq çatmır. Əyilmək və uzanmaq titrəməni azaldır.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public partial class WeaponSystem
    {
        float _breath = 1f; Vector2 _breathSway;

        /// <summary>Qalan nəfəs 0..1 (yalnız snayper nişanında göstərilir); -1 - göstərmə.</summary>
        public float Breath => CurrentDef.Class == WeaponClass.Sniper && _adsBlend > 0.6f ? _breath : -1f;

        void UpdateBreath(WeaponDef d)
        {
            bool scoped = d.Class == WeaponClass.Sniper && _adsBlend > 0.9f;
            _breath = Mathf.Clamp01(_breath + (scoped ? -1f / GameConfig.BreathTime : 1f / GameConfig.BreathRecover) * Time.deltaTime);
            var want = Vector2.zero;
            if (scoped)
            {
                // nəfəs bitdikcə artan, iki tezlikli yavaş dalğa
                float k = Mathf.InverseLerp(0.35f, 0f, _breath) * GameConfig.SwayDegrees;
                if (_motor.Stance == Stance.Crouch) k *= 0.6f; else if (_motor.Stance == Stance.Prone) k *= 0.3f;
                if (Perks.Has(_health.PerkMask.Value, Perks.Deadshot)) k *= 0.5f;
                float t = Time.time;
                want = new Vector2(Mathf.Sin(t * 1.3f) + 0.4f * Mathf.Sin(t * 2.9f + 1f), 0.8f * Mathf.Sin(t * 1.7f + 0.6f) + 0.3f * Mathf.Sin(t * 3.7f)) * k;
            }
            // yalnız fərq tətbiq olunur: kamera nişandan çıxanda öz yerinə qayıdır
            var d2 = want - _breathSway; _breathSway = want;
            if (d2.sqrMagnitude > 1e-9f) _ctrl.AddRecoil(d2.y, d2.x);
        }
    }
}
