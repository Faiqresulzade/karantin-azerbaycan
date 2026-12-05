// Baku Quarantine - partlayış kürəsinin böyüyüb sönməsi (Fx-in köməkçisi).
using UnityEngine;

namespace BakuQuarantine.Gameplay
{
    /// <summary>Partlayış kürəsinin böyüyüb sönməsi.</summary>
    public class FxFade : MonoBehaviour
    {
        float _life, _t, _r;
        Light _l;
        public void Init(float life, float r) { _life = life; _r = r; _l = GetComponent<Light>(); Destroy(gameObject, life); }
        void Update()
        {
            _t += Time.deltaTime;
            float k = Mathf.Clamp01(_t / Mathf.Max(0.01f, _life));
            if (transform.childCount > 0) transform.GetChild(0).localScale = Vector3.one * Mathf.Lerp(_r * 0.4f, _r * 1.4f, k);
            if (_l) _l.intensity = Mathf.Lerp(6f, 0f, k);
        }
    }
}
