// Baku Quarantine - HUD-da "+xal" kimi yazıların yuxarı üzüb sönməsi.
using UnityEngine;
using UnityEngine.UI;

namespace BakuQuarantine.UI
{
    public class FloatUp : MonoBehaviour
    {
        float _t;
        Text _text;
        RectTransform _rt;

        void Awake() { _text = GetComponent<Text>(); _rt = (RectTransform)transform; }

        void Update()
        {
            _t += Time.deltaTime;
            _rt.anchoredPosition += new Vector2(-30f, 60f) * Time.deltaTime;
            if (_text) { var c = _text.color; c.a = Mathf.Clamp01(1.2f - _t); _text.color = c; }
            if (_t > 1.2f) Destroy(gameObject);
        }
    }
}
