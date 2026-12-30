// Baku Quarantine - zombi ruhu: ölən zombidən möhürə uçan parlaq kürə (yalnız görünüş).
using System.Collections.Generic;
using BakuQuarantine.Gameplay;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class SoulWisp : MonoBehaviour
    {
        Vector3 _from, _to; float _t0, _dur;
        // import olunan prefab hovuzdan götürülür (möhür dolanda hər ölümdə bir ruh uçur)
        static readonly Stack<SoulWisp> _free = new Stack<SoulWisp>();
        ParticleSystem[] _ps; TrailRenderer[] _trails;                  // null = hovuzsuz

        public static void Spawn(Vector3 from, Vector3 to)
        {
            var prefab = BakuQuarantine.Core.ArtLibrary.Load<GameObject>("FX/Soul");
            GameObject go; SoulWisp w = null;
            while (prefab != null && w == null && _free.Count > 0) w = _free.Pop();      // səhnə ilə silinənlər null-dur
            if (w != null)
            {
                w.transform.SetPositionAndRotation(from, Quaternion.identity);
                w.gameObject.SetActive(true);
                Vfx.Restart(w._ps, w._trails);
                w.Fly(from, to);
                return;
            }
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
            w = go.AddComponent<SoulWisp>();
            if (prefab != null && Vfx.CanPool(prefab))
            {
                w._ps = go.GetComponentsInChildren<ParticleSystem>(true); w._trails = go.GetComponentsInChildren<TrailRenderer>(true);
                foreach (var ps in w._ps) { var m = ps.main; m.stopAction = ParticleSystemStopAction.None; }
            }
            w.Fly(from, to);
        }

        void Fly(Vector3 from, Vector3 to)
        {
            _from = from; _to = to; _t0 = Time.time; _dur = Mathf.Clamp(Vector3.Distance(from, to) / 9f, 0.35f, 1.2f);
        }

        void Update()
        {
            float t = Mathf.Clamp01((Time.time - _t0) / _dur);
            var p = Vector3.Lerp(_from, _to, t);
            p.y += Mathf.Sin(t * Mathf.PI) * 1.2f;
            transform.position = p;
            if (t < 1f) return;
            if (_ps == null) { Destroy(gameObject); return; }
            Vfx.Silence(_ps); gameObject.SetActive(false); _free.Push(this);
        }
    }
}
