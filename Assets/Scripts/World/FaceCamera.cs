// Baku Quarantine - dünya yazısı (TextMesh: qapı qiyməti və s.) həmişə kameraya üzlə dönür, yalnız Y oxu ətrafında.
// Əvvəl iki üzlü yazı iki nüsxə ilə edilirdi: şrift şeyderi iki tərəfli çəkdiyi üçün arxadan güzgü kimi tərs yazı
// düzünün üstünə düşürdü. İndi bir nüsxə var və kameraya dönür. Görünməyəndə heç nə etmir.
using UnityEngine;

namespace BakuQuarantine.World
{
    public class FaceCamera : MonoBehaviour
    {
        static Camera _cam;
        Renderer _r;

        void Awake() => _r = GetComponent<Renderer>();

        void LateUpdate()
        {
            if (_r != null && !_r.isVisible) return;
            if (_cam == null || !_cam.isActiveAndEnabled) { _cam = Camera.main; if (_cam == null) return; }
            Face(_cam.transform.position);
        }

        void Face(Vector3 eye)
        {
            var d = transform.position - eye; d.y = 0f;
            if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(d);   // TextMesh -Z tərəfdən düz oxunur
        }

        /// <summary>Redaktorda (play rejimi olmadan) kadr çəkiləndə: bütün yazıları verilən nöqtəyə çevir.</summary>
        public static void FaceAll(Vector3 eye)
        {
            foreach (var f in Object.FindObjectsByType<FaceCamera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) f.Face(eye);
        }
    }
}
