// Baku Quarantine - sadə vizual effektlər (partlayış, elektrik). Import olunan VFX varsa Resources/FX/<ad> prefabı işlənir:
// FX/Explosion, FX/ExplosionFire, FX/ExplosionWonder, FX/Shock.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.Gameplay
{
    public static class Fx
    {
        public static void Explosion(Vector3 pos, float radius, DamageKind kind)
        {
            string key = kind == DamageKind.Fire ? "FX/ExplosionFire" : kind == DamageKind.Wonder ? "FX/ExplosionWonder" : "FX/Explosion";
            var prefab = ArtLibrary.Load<GameObject>(key);
            Color c = kind == DamageKind.Wonder ? new Color(0.3f, 1f, 0.4f) : kind == DamageKind.Fire ? new Color(1f, 0.45f, 0.1f) : new Color(1f, 0.65f, 0.3f);
            if (prefab != null)
            {
                Vfx.Spawn(key.Substring(3), pos, Quaternion.identity, 5f, Mathf.Clamp(radius / 4f, 0.6f, 2f));
                if (kind != DamageKind.Wonder) Vfx.Spawn("Shockwave", pos + Vector3.up * 0.1f, Quaternion.identity, 2f, Mathf.Clamp(radius / 5f, 0.5f, 2f));
                Vfx.Spawn("Shrapnel", pos, Quaternion.identity, 3f);
                Vfx.Spawn("Distortion", pos, Quaternion.identity, 2f);
            }
            else Flash(pos, radius, c, 0.35f);
            var clip = ArtLibrary.RandomSound("FX/Explosion");
            ProcAudio.PlayAt(clip != null ? clip : ProcAudio.Gunshot(WeaponClass.Shotgun), pos, 1f, 80f);
        }

        public static void Shock(Vector3 pos, float radius)
        {
            var prefab = ArtLibrary.Load<GameObject>("FX/Shock");
            if (prefab != null) Vfx.Spawn("Shock", pos, Quaternion.identity, 2.5f);
            else Flash(pos, radius, new Color(0.35f, 0.75f, 1f), 0.25f);
            var sc = ArtLibrary.RandomSound("FX/Electric");
            ProcAudio.PlayAt(sc != null ? sc : ProcAudio.Hitmarker(), pos, 1f, 30f);
        }

        /// <summary>Zəncirvari ildırım: nöqtələr arasında sınıq xətlər (LineRenderer), hər nöqtədə qısa işıq.</summary>
        public static void Chain(Vector3[] pts)
        {
            if (pts == null || pts.Length < 2) return;
            var prefab = ArtLibrary.Load<GameObject>("FX/Chain");
            var root = new GameObject("FxChain");
            var m = Resources.Load<Material>("FX/M_Emissive");
            Material mm = null;
            var c = new Color(0.5f, 0.8f, 1f);
            if (m) { mm = new Material(m); mm.SetColor("_BaseColor", c); mm.SetColor("_EmissionColor", c * 8f); }
            for (int i = 1; i < pts.Length; i++)
            {
                var a = pts[i - 1]; var b = pts[i];
                Vfx.Spawn("Lightning", b + Vector3.up, Quaternion.LookRotation(b - a == Vector3.zero ? Vector3.forward : b - a), 1.2f, 0.7f);
                Vfx.Spawn("Zap", b + Vector3.up, Quaternion.identity, 1.5f);
                if (prefab != null) { var seg = Object.Instantiate(prefab, a, Quaternion.LookRotation(b - a), root.transform); seg.transform.localScale = new Vector3(1, 1, Vector3.Distance(a, b)); continue; }
                var go = new GameObject("Bolt" + i); go.transform.SetParent(root.transform, false);
                var lr = go.AddComponent<LineRenderer>();
                const int n = 8;
                lr.positionCount = n; lr.widthMultiplier = 0.07f; lr.numCapVertices = 2;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
                if (mm) lr.sharedMaterial = mm;
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)(n - 1);
                    var p = Vector3.Lerp(a, b, t);
                    if (k > 0 && k < n - 1) p += Random.insideUnitSphere * 0.35f;
                    lr.SetPosition(k, p);
                }
                var l = new GameObject("BoltLight").AddComponent<Light>();
                l.transform.SetParent(root.transform, false); l.transform.position = b;
                l.type = LightType.Point; l.range = 5f; l.intensity = 4f; l.color = c; l.shadows = LightShadows.None;
            }
            Object.Destroy(root, 0.35f);
            if (mm) Object.Destroy(mm, 0.4f);
            ProcAudio.PlayAt(ProcAudio.Hitmarker(), pts[0], 1f, 40f);
        }

        static void Flash(Vector3 pos, float radius, Color c, float life)
        {
            var go = new GameObject("FxFlash");
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.range = radius * 2.5f; l.intensity = 6f; l.color = c; l.shadows = LightShadows.None;
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(s.GetComponent<Collider>());
            s.transform.SetParent(go.transform, false);
            s.transform.localScale = Vector3.one * radius * 0.6f;
            var m = Resources.Load<Material>("FX/M_Emissive");
            if (m) { var mm = new Material(m); mm.SetColor("_BaseColor", c); mm.SetColor("_EmissionColor", c * 5f); s.GetComponent<Renderer>().sharedMaterial = mm; Object.Destroy(mm, life + 0.1f); }
            go.AddComponent<FxFade>().Init(life, radius);
        }
    }
}
