// Karantin Azərbaycan - snayper görünüşü (BO2): dürbün dairəsi, kənarlar qara, nazik cizgilər və ölçü nöqtələri. Tekstura koddandır.
using BakuQuarantine.Player;
using UnityEngine;
using UnityEngine.UI;

namespace BakuQuarantine.UI
{
    public sealed class ScopeOverlay : MonoBehaviour
    {
        GameObject _root; bool _on;

        public void Init(RectTransform parent)
        {
            var root = UiKit.Stretch(parent, "Scope"); root.SetAsFirstSibling(); _root = root.gameObject;
            var fit = UiKit.At(root, "Lens", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            fit.anchorMin = new Vector2(0.5f, 0f); fit.anchorMax = new Vector2(0.5f, 1f); fit.sizeDelta = Vector2.zero;
            var ar = fit.gameObject.AddComponent<AspectRatioFitter>(); ar.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth; ar.aspectRatio = 1f;
            var img = fit.gameObject.AddComponent<RawImage>(); img.texture = Lens(512); img.raycastTarget = false;
            foreach (float s in new[] { -1f, 1f })                // dairənin sağ və solu tam qara
            {
                var bar = UiKit.At(fit, "Bar", new Vector2(s < 0 ? 0f : 1f, 0.5f), Vector2.zero, Vector2.zero);
                bar.anchorMin = new Vector2(s < 0 ? 0f : 1f, 0f); bar.anchorMax = new Vector2(s < 0 ? 0f : 1f, 1f); bar.pivot = new Vector2(s < 0 ? 1f : 0f, 0.5f);
                bar.sizeDelta = new Vector2(3000f, 0f); bar.anchoredPosition = new Vector2(-s * 1f, 0f);
                UiKit.Image(bar, Color.black).raycastTarget = false;
            }
            _root.SetActive(false);
        }

        public void Tick(WeaponSystem ws)
        {
            bool on = ws != null && ws.ScopeView;
            if (on == _on) return;
            _on = on; _root.SetActive(on);
        }

        static Texture2D Lens(int s)
        {
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f, r = Mathf.Sqrt(u * u + v * v), au = Mathf.Abs(u), av = Mathf.Abs(v);
                    float a = Mathf.Clamp01((r - 0.80f) / 0.16f); a = a * a;                                          // kənarda tündləşmə, sonra qara
                    if (r > 0.955f) a = 1f;
                    bool line = (au < 0.0022f || av < 0.0022f) || (r > 0.30f && (au < 0.009f || av < 0.009f));      // nazik mərkəz, qalın kənar
                    bool dot = false; for (int k = 1; k < 6; k++) { float q = k * 0.05f; dot |= (Mathf.Abs(au - q) < 0.0045f && av < 0.0045f) || (Mathf.Abs(av - q) < 0.0045f && au < 0.0045f); }
                    if (line || dot) a = Mathf.Max(a, 0.92f);
                    px[y * s + x] = new Color32(0, 0, 0, (byte)(a * 255f));
                }
            var t = new Texture2D(s, s, TextureFormat.RGBA32, true) { name = "ScopeLens", wrapMode = TextureWrapMode.Clamp }; t.SetPixels32(px); t.Apply(true, true);
            return t;
        }
    }
}
