// Baku Quarantine - zombi ruhu: ölən zombidən möhürə uçan parlaq kürə (yalnız görünüş).
using UnityEngine;

namespace BakuQuarantine.World
{
    public class SoulWisp : MonoBehaviour
    {
        Vector3 _from, _to; float _t0, _dur;

        public static void Spawn(Vector3 from, Vector3 to)
        {
            var prefab = BakuQuarantine.Core.ArtLibrary.Load<GameObject>("FX/Soul");
            GameObject go;
            if (prefab != null) go = Instantiate(prefab, from, Quaternion.identity);
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(go.GetComponent<Collider>());
                go.transform.position = from;
                go.transform.localScale = Vector3.one * 0.18f;
                var m = Resources.Load<Material>("FX/M_Emissive");
                if (m)
                {
                    var mm = new Material(m);
                    mm.SetColor("_BaseColor", new Color(0.5f, 0.8f, 1f)); mm.SetColor("_EmissionColor", new Color(0.5f, 0.8f, 1f) * 6f);
                    go.GetComponent<Renderer>().sharedMaterial = mm;
                    Destroy(mm, 2f);
                }
                var l = go.AddComponent<Light>();
                l.type = LightType.Point; l.range = 2.5f; l.intensity = 2f; l.color = new Color(0.5f, 0.8f, 1f); l.shadows = LightShadows.None;
            }
            go.name = "SoulWisp";
            var w = go.AddComponent<SoulWisp>();
            w._from = from; w._to = to; w._t0 = Time.time; w._dur = Mathf.Clamp(Vector3.Distance(from, to) / 9f, 0.35f, 1.2f);
        }

        void Update()
        {
            float t = Mathf.Clamp01((Time.time - _t0) / _dur);
            var p = Vector3.Lerp(_from, _to, t);
            p.y += Mathf.Sin(t * Mathf.PI) * 1.2f;
            transform.position = p;
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
