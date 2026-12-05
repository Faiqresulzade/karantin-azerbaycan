// Baku Quarantine - zombinin zərbə zonası (baş, boyun, gövdə, qol, ayaq). BO2-dəki kimi zona həm zərəri,
// həm də öldürmə xalını müəyyən edir. GameSetup primitiv modelə, import pipeline-ı isə Humanoid sümüklərinə əlavə edir.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.Zombies
{
    public class HitBox : MonoBehaviour
    {
        public HitZone Zone = HitZone.Torso;
        public ZombieAI Owner;

        void Awake()
        {
            if (Owner == null) Owner = GetComponentInParent<ZombieAI>(true);
        }
    }
}
