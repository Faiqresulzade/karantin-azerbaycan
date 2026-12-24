// Baku Quarantine - sadə vizual effektlər (partlayış, elektrik). Import olunan VFX varsa Resources/FX/<ad> prefabı işlənir:
// FX/ExplosionFire, FX/ExplosionWonder, FX/Shock.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.Gameplay
{
    public static class Fx
    {
        public static void Explosion(Vector3 pos, float radius, DamageKind kind)
        {
            // od, qara tüstü, yer boyu toz, qığılcım və işıq kodladır (HitFx); molotovun qalan alovu və möcüzə silahın dalğası prefabdır
            Color? tint = kind == DamageKind.Wonder ? new Color(0.3f, 1f, 0.4f) : (Color?)null;
            HitFx.Explosion(pos, radius, tint);
            if (kind == DamageKind.Fire) Vfx.Spawn("ExplosionFire", pos, Quaternion.identity, 5f, Mathf.Clamp(radius / 4f, 0.6f, 2f));
            else if (kind == DamageKind.Wonder) Vfx.Spawn("ExplosionWonder", pos, Quaternion.identity, 5f, Mathf.Clamp(radius / 4f, 0.6f, 2f));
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

        static Texture2D _boltTex; static Material _boltCore, _boltHalo;
        /// <summary>Eninə yumşaq kənarlı zolaq (uzununa sabit): ildırım xəttinin teksturası.</summary>
        static Texture2D BoltTex()
        {
            if (_boltTex != null) return _boltTex;
            const int h = 32; _boltTex = new Texture2D(1, h, TextureFormat.RGBA32, false) { name = "Bolt", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[h]; for (int i = 0; i < h; i++) { float d = Mathf.Abs((i + 0.5f) / h * 2f - 1f); byte v = (byte)(255f * Mathf.Pow(Mathf.Clamp01(1f - d), 1.6f)); px[i] = new Color32(v, v, v, v); }
            _boltTex.SetPixels32(px); _boltTex.Apply(); return _boltTex;
        }
        static Material BoltMat(ref Material m, Color c)
        {
            if (m != null) return m;
            var src = Resources.Load<Material>("FX/M_FireAdd"); if (src == null) return null;
            m = new Material(src) { name = "Bolt", hideFlags = HideFlags.HideAndDontSave }; m.SetTexture("_BaseMap", BoltTex()); m.SetColor("_BaseColor", c); return m;
        }

        static void Bolt(Transform root, Vector3[] p, float width, Material m, Color c)
        {
            var go = new GameObject("Bolt"); go.transform.SetParent(root, false); var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = p.Length; lr.SetPositions(p); lr.widthMultiplier = width; lr.numCornerVertices = 1; lr.textureMode = LineTextureMode.Stretch; lr.startColor = lr.endColor = c;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false; if (m) lr.sharedMaterial = m;
        }

        /// <summary>Zəncirvari ildırım: nöqtələr arasında nazik parlaq sınıq xətt + geniş mavi parıltı, budaqlar, hər nöqtədə qısa işıq.</summary>
        public static void Chain(Vector3[] pts)
        {
            if (pts == null || pts.Length < 2) return;
            var root = new GameObject("FxChain"); var c = new Color(0.5f, 0.8f, 1f);
            var core = BoltMat(ref _boltCore, new Color(3.2f, 3.6f, 4f, 1f)); var halo = BoltMat(ref _boltHalo, new Color(0.35f, 0.95f, 2.4f, 1f));
            for (int i = 1; i < pts.Length; i++)
            {
                Vector3 a = pts[i - 1], b = pts[i], ab = b - a; float len = Mathf.Max(0.05f, ab.magnitude);
                Vfx.Spawn("Zap", b, Quaternion.identity, 1.5f);
                int n = Mathf.Clamp(Mathf.RoundToInt(len * 5f), 7, 26); float amp = Mathf.Min(0.24f, len * 0.09f); var side = Vector3.Cross(ab / len, Vector3.up).normalized; if (side.sqrMagnitude < 0.1f) side = Vector3.right; var up = Vector3.Cross(side, ab / len);
                var p = new Vector3[n]; float ox = 0f, oy = 0f;
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)(n - 1), env = Mathf.Sin(t * Mathf.PI);
                    ox = Mathf.Lerp(ox, Random.Range(-1f, 1f), 0.75f); oy = Mathf.Lerp(oy, Random.Range(-1f, 1f), 0.75f);
                    p[k] = Vector3.Lerp(a, b, t) + (side * ox + up * oy) * (amp * Mathf.Sqrt(env));
                }
                Bolt(root.transform, p, 0.20f, halo, new Color(1f, 1f, 1f, 0.55f)); Bolt(root.transform, p, 0.035f, core, Color.white);
                for (int q = 0; q < 2 && n > 6; q++)                                   // yan budaq
                {
                    int s = Random.Range(1, n - 3); var dir = ((p[s + 1] - p[s]).normalized + side * Random.Range(-1f, 1f) + up * Random.Range(-0.7f, 0.7f)).normalized; var br = new Vector3[5]; br[0] = p[s];
                    for (int k = 1; k < 5; k++) br[k] = br[k - 1] + (dir + Random.insideUnitSphere * 0.7f).normalized * Random.Range(0.07f, 0.16f);
                    Bolt(root.transform, br, 0.022f, core, new Color(1f, 1f, 1f, 0.8f));
                }
                var l = new GameObject("BoltLight").AddComponent<Light>();
                l.transform.SetParent(root.transform, false); l.transform.position = b;
                l.type = LightType.Point; l.range = 5f; l.intensity = 4f; l.color = c; l.shadows = LightShadows.None;
            }
            Object.Destroy(root, 0.30f);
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
