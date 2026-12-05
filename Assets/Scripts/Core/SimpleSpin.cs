// Baku Quarantine - sadə fırlanma/yellənmə (helikopter pərləri, siqnal işığı).
using UnityEngine;

namespace BakuQuarantine.Core
{
    public class SimpleSpin : MonoBehaviour
    {
        public Vector3 DegreesPerSecond = new Vector3(0, 720, 0);
        public float BobAmplitude;
        public float BobSpeed = 1f;
        Vector3 _base;
        void OnEnable() { _base = transform.localPosition; }
        void Update()
        {
            transform.Rotate(DegreesPerSecond * Time.deltaTime, Space.Self);
            if (BobAmplitude > 0) transform.localPosition = _base + Vector3.up * Mathf.Sin(Time.time * BobSpeed) * BobAmplitude;
        }
    }
}
