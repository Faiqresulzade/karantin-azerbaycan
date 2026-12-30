// Karantin Azərbaycan - qan, toz, qığılcım və partlayış: beş daimi hissəcik sistemi, hər hadisə yalnız Emit çağırır (obyekt yaranmır,
// silinmir). Əvvəl Asset Store flipbook prefabları işlənirdi: cizgi filmi üslubunda idi (qara konturlu qırmızı disk, ağ "alov") və hər
// güllədə prefab yaradıb silirdi - zəif telefonda əlavə yük. Teksturalar kodla çəkilir (Puff, Splat), ona görə fayl və lisenziya yoxdur.
// Rəng yerin işığına uyğunlaşır (işıq zondları): qaranlıqda toz parlamır.
using BakuQuarantine.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace BakuQuarantine.Gameplay
{
    public sealed class HitFx : MonoBehaviour
    {
        static HitFx _i;
        static HitFx I { get { if (_i == null) { var go = new GameObject("HitFx"); if (Application.isPlaying) DontDestroyOnLoad(go); _i = go.AddComponent<HitFx>(); _i.Build(); } return _i; } }

        ParticleSystem _puff, _splat, _chip, _spark, _fire, _ember;
        Light _flash; float _flashT, _flashLife, _flashPower;

        static readonly Color BloodDark = new Color(0.30f, 0.018f, 0.016f), BloodLit = new Color(0.44f, 0.035f, 0.03f);
        static readonly Color DustCol = new Color(0.47f, 0.44f, 0.39f), Soot = new Color(0.115f, 0.105f, 0.1f), Stone = new Color(0.33f, 0.31f, 0.28f), Soil = new Color(0.36f, 0.29f, 0.22f);

        // ================================================================ qurulma
        void Build()
        {
            var alpha = Resources.Load<Material>("FX/M_Smoke"); var add = Resources.Load<Material>("FX/M_FireAdd");
            var puff = Tex("HitPuff", 128, Puff(128)); var splat = SplatTex;
            _puff = Make("Puff", alpha, puff, 420, false, -0.02f, 2.2f, 0.45f, 1f, 0.9f, 1.1f);
            _splat = Make("Splat", alpha, splat, 140, false, 0.25f, 1.5f, 0.55f, 1f, 0.95f, 0f);
            _chip = Make("Chip", alpha, null, 420, true, 1.7f, 0.2f, 1f, 0.7f, 1f, 0f);
            _spark = Make("Spark", add, null, 360, true, 0.7f, 1f, 1f, 0.2f, 1f, 0f);
            _fire = Make("Fire", add, puff, 90, false, -0.12f, 3f, 0.5f, 1.15f, 0.85f, 1.6f);
            _ember = Make("Ember", add, null, 120, false, -0.10f, 0.5f, 1f, 0.5f, 0.9f, 0f);
            var l = new GameObject("Flash"); l.transform.SetParent(transform, false);
            _flash = l.AddComponent<Light>(); _flash.type = LightType.Point; _flash.shadows = LightShadows.None; _flash.enabled = false;
            enabled = false;
        }

        ParticleSystem Make(string n, Material src, Texture tex, int max, bool stretch, float gravity, float drag, float size0, float size1, float hold, float spin)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.loop = true; m.playOnAwake = true; m.maxParticles = max; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.gravityModifier = gravity; m.startSpeed = 0f; m.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, size0, 0f, (size1 - size0) * 2.4f), new Keyframe(1f, size1, 0f, 0f)));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.62f, 0.62f, 0.62f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(hold, 0.25f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 100f; lim.dampen = 0f; lim.drag = drag; lim.multiplyDragByParticleSize = false; lim.multiplyDragByParticleVelocity = false;
            if (spin > 0f) { var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-spin, spin); }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (stretch) { r.lengthScale = 1.2f; r.velocityScale = 0.035f; }
            r.maxParticleSize = 0.8f; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (src != null)
            {
                var mat = new Material(src) { name = "HitFx_" + n };
                mat.SetColor("_BaseColor", Color.white);
                if (tex != null) mat.SetTexture("_BaseMap", tex);
                r.sharedMaterial = mat;
            }
            ps.Play();
            return ps;
        }

        static void One(ParticleSystem ps, Vector3 p, Vector3 v, float size, float life, Color c)
        {
            var e = new ParticleSystem.EmitParams { position = p, velocity = v, startSize = size, startLifetime = life, startColor = c, rotation = Random.Range(0f, 360f), applyShapeToPosition = false };
            ps.Emit(e, 1);
        }

        static Vector3 R => Random.insideUnitSphere;
        static float F(float a, float b) => Random.Range(a, b);
        static Color A(Color c, float a) { c.a = a; return c; }
        /// <summary>Zəif səviyyədə hissəcik sayı azalır.</summary>
        static int N(float n) => Mathf.Max(1, Mathf.RoundToInt(n * (PerfTiers.Level == 0 ? 0.6f : 1f)));

        static readonly Vector3[] _up = { Vector3.up }; static readonly Color[] _amb = new Color[1];
        /// <summary>Yerin işığı (bişmiş zondlar): hissəciklər işıq almır, ona görə rəngləri özümüz tündləşdiririk.</summary>
        static Color Lit(Color c, Vector3 p, float min)
        {
            LightProbes.GetInterpolatedProbe(p, null, out var sh); sh.Evaluate(_up, _amb);
            float l = Mathf.LinearToGammaSpace(Mathf.Max(0f, _amb[0].r * 0.3f + _amb[0].g * 0.59f + _amb[0].b * 0.11f));
            float k = Mathf.Clamp(0.25f + l * 1.4f, min, 1f);
            return new Color(c.r * k, c.g * k, c.b * k, c.a);
        }

        static int _frame, _count;
        /// <summary>Güllə effekti: kadrda ən çox üç-altı (qırma bir atəşdə 8 saçma vurur).</summary>
        static bool Shot() { if (Time.frameCount != _frame) { _frame = Time.frameCount; _count = 0; } return _count++ < (PerfTiers.Level == 0 ? 3 : 6); }

        // ================================================================ hadisələr
        /// <summary>Güllə zombiyə dəydi: qan atıcıya tərəf sıçrayır.</summary>
        public static void BulletFlesh(Vector3 p, Vector3 toShooter, bool head) {
            if (!Shot()) return;
            Blood(p, toShooter, head ? 1.6f : 1.1f);
            if (GameSettings.GoreEnabled) { Exit(p, -toShooter, head ? 1.5f : 1f); BloodOn(p, -toShooter, head); }
        }

        /// <summary>Güllənin çıxdığı tərəf: qan dumanı və güllə istiqamətində uçan damcılar (klassik kimi hər zərbədə görünür).</summary>
        static void Exit(Vector3 p, Vector3 dir, float k)
        {
            var f = I; Color lit = Lit(BloodLit, p, 0.6f), dark = Lit(BloodDark, p, 0.6f); p += dir * 0.12f;
            for (int i = N(5 * k); i > 0; i--) One(f._puff, p + R * 0.04f, dir * F(1.2f, 3.2f) + R * 0.5f, F(0.16f, 0.36f), F(0.35f, 0.75f), A(Color.Lerp(dark, lit, Random.value), 0.42f));
            for (int i = N(9 * k); i > 0; i--) One(f._chip, p, dir * F(2.2f, 5.5f) + R * 1.1f + Vector3.up * F(0.2f, 1.4f), F(0.012f, 0.032f), F(0.35f, 0.8f), A(dark, 1f));
        }

        // ---- qan ləkələri: arxadakı divarda / yerdə (sabit hovuz, köhnələr yenisi ilə əvəzlənir)
        const int StainPool = 44;
        static Transform[] _stains; static int _stainNext; static Material _stainMat; static float _stainAt;
        static void BloodOn(Vector3 p, Vector3 dir, bool head)
        {
            if (Time.time < _stainAt) return;
            bool wall = Physics.Raycast(p, dir, out var h, 3.6f, Layers.EnvMask, QueryTriggerInteraction.Ignore);
            if (!wall && (Random.value > (head ? 0.9f : 0.45f) || !Physics.Raycast(p + dir * F(0.3f, 0.9f), Vector3.down, out h, 2.6f, Layers.EnvMask, QueryTriggerInteraction.Ignore))) return;
            _stainAt = Time.time + 0.05f;
            Stain(h.point, h.normal, (wall ? F(0.35f, 0.75f) * Mathf.Lerp(1f, 0.7f, h.distance / 3.6f) : F(0.3f, 0.6f)) * (head ? 1.3f : 1f));
        }

        /// <summary>Ləkə hovuzu (yükləmə pərdəsi altında qurulur - ilk qanda kadr donmasın).</summary>
        static void EnsureStains()
        {
            if (_stains != null && _stains[0] != null) return;
            var root = new GameObject("BloodStains").transform; _stains = new Transform[StainPool]; _stainNext = 0;
            if (_stainMat == null) _stainMat = Mat("BloodStain", "FX/M_Smoke", SplatTex, new Color(0.16f, 0.012f, 0.010f, 0.92f));
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            for (int i = 0; i < StainPool; i++)
            {
                var g = new GameObject("Stain", typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(root, false); g.GetComponent<MeshFilter>().sharedMesh = quad;
                var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = _stainMat; r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                g.SetActive(false); _stains[i] = g.transform;
            }
        }

        public static void Stain(Vector3 p, Vector3 n, float size)
        {
            EnsureStains();
            int count = PerfTiers.Level == 0 ? 20 : StainPool; _stainNext = (_stainNext + 1) % count; var t = _stains[_stainNext]; if (t == null) return;
            t.SetPositionAndRotation(p + n * F(0.008f, 0.016f), Quaternion.LookRotation(-n) * Quaternion.Euler(0f, 0f, F(0f, 360f))); t.localScale = new Vector3(size, size * F(0.7f, 1.1f), 1f);
            t.gameObject.SetActive(true);
        }

        /// <summary>Baş və ya əza partlayır: yuxarı fışqıran qan, iri duman, ətrafa ləkələr.</summary>
        public static void Burst(Vector3 p, Vector3 dir, float k)
        {
            Blood(p, Vector3.up, 2f * k); if (!GameSettings.GoreEnabled) return;
            var f = I; Color lit = Lit(BloodLit, p, 0.6f), dark = Lit(BloodDark, p, 0.6f);
            for (int i = N(12 * k); i > 0; i--) One(f._puff, p + R * 0.08f, R * 1.6f + dir * 0.8f + Vector3.up * F(0.2f, 1.4f), F(0.25f, 0.6f), F(0.5f, 1.1f), A(Color.Lerp(dark, lit, Random.value), 0.5f));
            for (int i = N(28 * k); i > 0; i--) One(f._chip, p, R * 2.6f + dir * 1.2f + Vector3.up * F(1f, 3.6f), F(0.016f, 0.05f), F(0.5f, 1.1f), A(dark, 1f));
            for (int i = 0; i < 3; i++) if (Physics.Raycast(p, (R + Vector3.down * 0.8f + dir * 0.5f).normalized, out var h, 3f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) Stain(h.point, h.normal, F(0.35f, 0.8f));
        }

        /// <summary>Lülədən hər atəşdə: qığılcım və tüstü. heavy - qırma, snayper.</summary>
        public static void Muzzle(Vector3 p, Vector3 dir, bool heavy, bool wonder)
        {
            var f = I; if (wonder) return;
            for (int i = N(heavy ? 9 : 4); i > 0; i--) One(f._spark, p, dir * F(5f, 13f) + R * F(0.8f, 2.2f), F(0.006f, 0.014f), F(0.04f, 0.13f), new Color(1f, F(0.62f, 0.86f), 0.4f, 0.9f));
            var c = Lit(new Color(0.52f, 0.50f, 0.47f), p, 0.35f);
            for (int i = N(heavy ? 5 : 1.6f); i > 0; i--) One(f._puff, p + dir * F(0.04f, 0.2f), dir * F(0.7f, 2.2f) + R * 0.25f + Vector3.up * 0.15f, F(0.07f, 0.16f) * (heavy ? 1.7f : 1f), F(0.35f, 0.8f), A(c, heavy ? 0.26f : 0.15f));
        }
        /// <summary>Qızmış lülədən qalxan nazik tüstü (uzun atəşdən sonra).</summary>
        public static void BarrelWisp(Vector3 p) => One(I._puff, p + R * 0.004f, Vector3.up * F(0.18f, 0.35f) + R * 0.05f, F(0.03f, 0.06f), F(0.7f, 1.2f), A(Lit(new Color(0.55f, 0.53f, 0.5f), p, 0.4f), 0.16f));
        /// <summary>Oddan qalxan qığılcım.</summary>
        public static void Ember(Vector3 p) => One(I._ember, p + new Vector3(F(-0.3f, 0.3f), 0f, F(-0.3f, 0.3f)), new Vector3(F(-0.3f, 0.5f), F(0.9f, 2.4f), F(-0.3f, 0.3f)), F(0.012f, 0.03f), F(0.9f, 2.2f), new Color(1f, F(0.38f, 0.66f), 0.14f, 1f));
        /// <summary>Taxta sınır: qıymıqlar və toz.</summary>
        public static void Splinters(Vector3 p, Vector3 n)
        {
            Dust(p, n, 0.45f); var f = I; var c = Lit(new Color(0.42f, 0.29f, 0.17f), p, 0.45f);
            for (int i = N(14); i > 0; i--) One(f._chip, p + R * 0.25f, (n * 1.2f + R * 1.3f + Vector3.up * 0.8f) * F(0.9f, 2.4f), F(0.02f, 0.05f), F(0.5f, 1f), A(c * F(0.7f, 1.2f), 1f));
        }

        /// <summary>Güllə divara / yerə dəydi: toz, qəlpə, qığılcım.</summary>
        public static void BulletWorld(Vector3 p, Vector3 n)
        {
            if (!Shot()) return;
            if (n.y > 0.7f) { Dust(p, n, 0.42f); Sparks(p, n, 2); } else Impact(p, n);
        }

        /// <summary>Qan. k = 1 adi zərbə, 1.5-2 baş / qopan əza.</summary>
        public static void Blood(Vector3 p, Vector3 dir, float k)
        {
            if (!GameSettings.GoreEnabled) { Dust(p, dir, 0.14f); return; }
            var f = I; float s = Mathf.Sqrt(Mathf.Max(0.2f, k)); Color lit = Lit(BloodLit, p, 0.6f), dark = Lit(BloodDark, p, 0.6f);
            for (int i = 0; i < 2; i++) One(f._splat, p + dir * 0.03f + R * 0.03f, dir * F(0.3f, 0.8f), F(0.17f, 0.3f) * s, F(0.12f, 0.22f), A(lit, 0.95f));
            for (int i = N(6 * k); i > 0; i--) One(f._puff, p + R * 0.03f, (dir + R * 0.6f) * F(0.5f, 1.7f), F(0.16f, 0.34f) * s, F(0.3f, 0.6f), A(dark, 0.5f));
            for (int i = N(10 * k); i > 0; i--) One(f._chip, p, (dir * 1.1f + Vector3.up * 0.7f + R) * F(1.1f, 2.6f) * s, F(0.016f, 0.034f), F(0.35f, 0.65f), A(dark, 1f));
        }

        /// <summary>Toz: n - səthin istiqaməti, size - buludun təxmini ölçüsü (m).</summary>
        public static void Dust(Vector3 p, Vector3 n, float size)
        {
            var f = I; Color d = Lit(DustCol, p + n * 0.15f, 0.4f), st = Lit(Stone, p + n * 0.15f, 0.4f);
            for (int i = N(Mathf.Lerp(4f, 12f, size)); i > 0; i--)
                One(f._puff, p + R * size * 0.18f, (n + R * 0.7f) * size * F(0.7f, 1.6f), size * F(0.45f, 0.9f), F(0.5f, 1f) * Mathf.Lerp(1f, 1.6f, size), A(Color.Lerp(d, st, Random.value * 0.5f), 0.34f));
            for (int i = N(3); i > 0; i--) One(f._chip, p, (n + R * 0.7f) * F(1.2f, 2.6f), F(0.012f, 0.03f), F(0.3f, 0.6f), A(st, 1f));
        }

        /// <summary>Zombi yerdən çıxır: torpaq qalxır, xırda kəsəklər ətrafa səpilir.</summary>
        public static void Dirt(Vector3 p)
        {
            var f = I; Color d = Lit(Soil, p + Vector3.up * 0.3f, 0.45f);
            for (int i = N(12); i > 0; i--)
            {
                var o = R; o.y = Mathf.Abs(o.y);
                One(f._puff, p + new Vector3(o.x * 0.3f, 0.08f, o.z * 0.3f), new Vector3(o.x * 1.1f, F(0.5f, 1.9f), o.z * 1.1f), F(0.45f, 0.95f), F(0.8f, 1.6f), A(d, 0.42f));
            }
            for (int i = N(18); i > 0; i--)
            {
                var o = R;
                One(f._chip, p + new Vector3(o.x * 0.25f, 0.06f, o.z * 0.25f), new Vector3(o.x * 1.6f, F(2f, 4.6f), o.z * 1.6f), F(0.02f, 0.055f), F(0.6f, 1f), A(d * 0.8f, 1f));
            }
        }

        /// <summary>Sərt səthə zərbə: toz, qəlpə, qığılcım.</summary>
        public static void Impact(Vector3 p, Vector3 n)
        {
            Dust(p, n, 0.36f); Sparks(p, n, 8);
            // divardan bir az sonra yayılan toz buludu
            var c = Lit(DustCol, p + n * 0.2f, 0.4f);
            for (int i = N(2); i > 0; i--) One(I._puff, p + n * 0.05f, n * F(0.25f, 0.6f) + R * 0.12f, F(0.3f, 0.5f), F(1f, 1.7f), A(c, 0.2f));
        }

        static void Sparks(Vector3 p, Vector3 n, int k)
        {
            var f = I; for (int i = N(k); i > 0; i--) One(f._spark, p + n * 0.02f, (n + R * 0.8f) * F(2.5f, 7f), F(0.008f, 0.018f), F(0.07f, 0.28f), new Color(1f, 0.78f, 0.42f, 0.95f));
        }

        /// <summary>Partlayış. tint: möcüzə silahın rəngi (yoxdursa adi od).</summary>
        public static void Explosion(Vector3 p, float radius, Color? tint = null)
        {
            var f = I; float r = Mathf.Clamp(radius, 1.2f, 7f); var hot = tint ?? new Color(1f, 0.62f, 0.24f); var core = Color.Lerp(hot, Color.white, 0.45f);
            p += Vector3.up * 0.15f;
            for (int i = N(12); i > 0; i--)
            {
                var d = R; d.y = Mathf.Abs(d.y) * 0.9f + 0.15f;
                One(f._fire, p + d * r * 0.1f, d * r * F(0.9f, 1.9f), r * F(0.26f, 0.46f), F(0.22f, 0.48f), A(i % 3 == 0 ? core : hot, 0.85f));
            }
            for (int i = N(10); i > 0; i--)
            {
                var d = R; d.y = Mathf.Abs(d.y) + 0.35f;
                One(f._puff, p + d * r * 0.16f, d * r * F(0.4f, 0.9f), r * F(0.34f, 0.6f), F(1.1f, 2.1f), A(tint.HasValue ? Color.Lerp(Soot, hot, 0.25f) : Soot, 0.5f));
            }
            // yer boyu yayılan toz halqası
            int ring = N(14); var ringCol = Lit(DustCol, p, 0.5f);
            for (int i = 0; i < ring; i++)
            {
                float a = (i + Random.value * 0.6f) / ring * Mathf.PI * 2f; var d = new Vector3(Mathf.Cos(a), 0.12f, Mathf.Sin(a));
                One(f._puff, p + d * r * 0.12f, d * r * F(1.5f, 2.1f), r * F(0.2f, 0.32f), F(0.6f, 1.1f), A(ringCol, 0.3f));
            }
            for (int i = N(16); i > 0; i--) Ember(p + R * r * 0.25f);
            for (int i = N(34); i > 0; i--) { var d = R; d.y = Mathf.Abs(d.y) + 0.2f; One(f._spark, p, d * r * F(1.6f, 4f), F(0.02f, 0.045f), F(0.25f, 0.7f), A(core, 1f)); }
            for (int i = N(24); i > 0; i--) { var d = R; d.y = Mathf.Abs(d.y) + 0.4f; One(f._chip, p, d * r * F(0.9f, 1.9f), F(0.03f, 0.075f), F(0.7f, 1.3f), A(Soot, 1f)); }
            f.Flash(p + Vector3.up * 0.5f, r * 2.6f, hot, 7f, 0.22f);
        }

        /// <summary>İldırım dəydi: mavi-ağ qığılcımlar, kiçik parıltı və işıq (zəncirvari ildırımın hər nöqtəsi).</summary>
        public static void Zap(Vector3 p, Vector3 dir)
        {
            var f = I; var hot = new Color(0.45f, 0.75f, 1f);
            for (int i = N(16); i > 0; i--) One(f._spark, p + R * 0.12f, (R * 1.1f + dir * 0.4f + Vector3.up * 0.3f) * F(1.6f, 5f), F(0.008f, 0.02f), F(0.10f, 0.34f), A(Color.Lerp(hot, Color.white, Random.value * 0.7f), 1f));
            for (int i = N(3); i > 0; i--) One(f._fire, p + R * 0.08f, R * 0.4f, F(0.18f, 0.34f), F(0.10f, 0.20f), A(hot, 0.7f));
            f.Flash(p, 4.5f, hot, 3.5f, 0.18f);
        }

        /// <summary>Alov püskürməsi (yanan zombinin hücumu).</summary>
        public static void Flame(Vector3 p, Vector3 dir)
        {
            var f = I;
            for (int i = N(14); i > 0; i--) { float t = Random.value; One(f._fire, p + dir * t * 0.9f + R * 0.12f, (dir + R * 0.25f) * F(2.2f, 4.4f), F(0.3f, 0.62f), F(0.25f, 0.55f), new Color(1f, F(0.42f, 0.66f), 0.17f, 0.8f)); }
            for (int i = N(5); i > 0; i--) One(f._puff, p + dir * F(0.6f, 1.6f), (dir + Vector3.up) * F(0.6f, 1.2f), F(0.5f, 0.9f), F(0.7f, 1.2f), A(Soot, 0.32f));
            f.Flash(p + dir * 0.6f, 5f, new Color(1f, 0.55f, 0.2f), 3f, 0.3f);
        }

        /// <summary>Yüklənmə pərdəsi altında: teksturalar və materiallar əvvəlcədən hazır olsun (ShaderWarmup).</summary>
        public static void Warm(Vector3 p)
        {
            var f = I; EnsureStains();
            foreach (var ps in new[] { f._puff, f._splat, f._chip, f._spark, f._fire, f._ember }) One(ps, p, Vector3.up * 0.01f, 0.03f, 0.6f, new Color(1f, 1f, 1f, 0.02f));
        }

        void Flash(Vector3 p, float range, Color c, float power, float life)
        {
            _flash.transform.position = p; _flash.range = range; _flash.color = c; _flash.intensity = power; _flash.enabled = true;
            _flashT = 0f; _flashLife = life; _flashPower = power; enabled = true;
        }

        void Update()
        {
            _flashT += Time.deltaTime; float k = 1f - _flashT / _flashLife;
            _flash.intensity = _flashPower * Mathf.Max(0f, k) * k;
            if (k <= 0f) { _flash.enabled = false; enabled = false; }
        }

        static Mesh _chunk;
        /// <summary>Uçan parça (torpaq kəsəyi, ət): küncləri əyilmiş kub, üzləri yastı - hamar kub/kürə kimi görünmür.</summary>
        public static Mesh Chunk
        {
            get
            {
                if (_chunk != null) return _chunk;
                var rnd = new System.Random(5); var c = new Vector3[8];
                for (int i = 0; i < 8; i++)
                {
                    float J() => 0.24f + (float)rnd.NextDouble() * 0.28f;
                    c[i] = new Vector3((i & 1) == 0 ? -J() : J(), (i & 2) == 0 ? -J() : J(), (i & 4) == 0 ? -J() : J());
                }
                int[] q = { 0, 2, 3, 1, 4, 5, 7, 6, 0, 1, 5, 4, 2, 6, 7, 3, 0, 4, 6, 2, 1, 3, 7, 5 };
                var v = new Vector3[36]; var t = new int[36]; int n = 0;
                for (int i = 0; i < 24; i += 4) foreach (int k in new[] { 0, 1, 2, 0, 2, 3 }) { v[n] = c[q[i + k]]; t[n] = n; n++; }
                _chunk = new Mesh { name = "Chunk", vertices = v, triangles = t }; _chunk.RecalculateNormals(); _chunk.RecalculateBounds();
                return _chunk;
            }
        }

        static Texture2D _flashTex, _holeTex, _puffTex, _glowTex, _splatTex;
        static Texture2D SplatTex => _splatTex != null ? _splatTex : _splatTex = Tex("HitSplat", 128, Splat(128));      // sıçrayan qan və ləkə eyni şəkildir
        public static Texture2D PuffTex => _puffTex != null ? _puffTex : _puffTex = Tex("AirPuff", 128, Puff(128));
        /// <summary>Yumşaq dairəvi parıltı (zombi gözləri).</summary>
        public static Texture2D GlowTex
        {
            get
            {
                if (_glowTex != null) return _glowTex;
                const int s = 64; var px = new Color32[s * s];
                for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f, r = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)); r = r * r * (3f - 2f * r);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(Mathf.Pow(r, 1.6f) * 255f));
                }
                return _glowTex = Tex("Glow", s, px);
            }
        }
        static Material Mat(string n, string src, Texture tex, Color c)
        {
            var b = Resources.Load<Material>(src); if (b == null) return null;
            var m = new Material(b) { name = n }; m.SetColor("_BaseColor", c);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            return m;
        }
        /// <summary>Lülə alovu: ulduz şəkilli, kənarı yumşaq (əvvəl parlaq ağ kürə idi).</summary>
        public static Material MuzzleMat(Color c) { if (_flashTex == null) _flashTex = Tex("MuzzleStar", 128, Star(128)); return Mat("Muzzle", "FX/M_FireAdd", _flashTex, c); }
        /// <summary>Güllə izi (xətt): rəng və şəffaflıq LineRenderer-dən gəlir, ucları əriyir.</summary>
        public static Material TracerMat() => Mat("Tracer", "FX/M_FireAdd", null, Color.white);
        /// <summary>Divarda güllə yeri: kənarı dağınıq tünd ləkə (əvvəl qara kvadrat idi).</summary>
        public static Material HoleMat() { if (_holeTex == null) _holeTex = Tex("BulletHole", 64, Puff(64)); return Mat("BulletHole", "FX/M_Smoke", _holeTex, new Color(0.02f, 0.018f, 0.016f, 1f)); }

        // ================================================================ teksturalar (kodla)
        static Texture2D Tex(string n, int size, Color32[] px)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = n, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }

        static float Hash(int x, int y) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFF) / 65535f; } }
        static float Noise(float x, float y)
        {
            int xi = (int)Mathf.Floor(x), yi = (int)Mathf.Floor(y); float u = x - xi, v = y - yi; u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v);
            float a = Hash(xi, yi), b = Hash(xi + 1, yi), c = Hash(xi, yi + 1), d = Hash(xi + 1, yi + 1);
            return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
        }
        static float Fbm(float x, float y) => Noise(x, y) * 0.5f + Noise(x * 2.1f + 7f, y * 2.1f + 3f) * 0.27f + Noise(x * 4.3f + 1f, y * 4.3f + 9f) * 0.15f + Noise(x * 8.7f + 5f, y * 8.7f + 2f) * 0.08f;
        static float Step(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }

        /// <summary>Lülə alovu: isti mərkəz və uzunluğu fərqli altı dil.</summary>
        public static Color32[] Star(int s)
        {
            var ang = new[] { 0.1f, 1.25f, 2.05f, 3.2f, 4.3f, 5.35f }; var len = new[] { 0.95f, 0.6f, 0.8f, 0.9f, 0.55f, 0.75f };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f, r = Mathf.Sqrt(u * u + v * v), n = Fbm(u * 3f + 13f, v * 3f + 4f);
                    float m = 0f;
                    for (int i = 0; i < 6; i++)
                    {
                        float cx = Mathf.Cos(ang[i]), cy = Mathf.Sin(ang[i]), t = u * cx + v * cy, d = Mathf.Abs(v * cx - u * cy);
                        if (t <= 0f || t > len[i]) continue;
                        float k = 1f - t / len[i], w = 0.03f + 0.13f * k;
                        m = Mathf.Max(m, Step(0f, 1f, 1f - d / w) * k * (0.6f + n * 0.8f));
                    }
                    float core = Step(0.42f, 0f, r), glow = Step(1f, 0f, r) * 0.28f, a = Mathf.Clamp01(m * 1.1f + core + glow * (0.5f + n)) * Step(1f, 0.85f, r), hot = Mathf.Clamp01(core * 1.1f + m * 0.35f);
                    px[y * s + x] = new Color32(255, (byte)(Mathf.Lerp(0.62f, 0.97f, hot) * 255f), (byte)(Mathf.Lerp(0.28f, 0.85f, hot) * 255f), (byte)(a * 255f));
                }
            return px;
        }

        /// <summary>Tüstü/toz topası: kənarı səs-küylə yeyilmiş yumşaq bulud, üstü bir az açıq.</summary>
        public static Color32[] Puff(int s)
        {
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f, r = Mathf.Sqrt(u * u + v * v);
                    float n = Fbm(u * 2.2f + 11f, v * 2.2f + 5f), a = Step(0.02f, 0.85f, (1f - r) * 1.25f + (n - 0.5f) * 1.15f - 0.08f) * Step(1f, 0.7f, r);
                    float l = Mathf.Clamp01(0.7f + v * 0.12f + (Fbm(u * 3.1f + 31f, v * 3.1f + 17f) - 0.5f) * 0.7f);
                    byte g = (byte)(l * 255f); px[y * s + x] = new Color32(g, g, g, (byte)(a * 255f));
                }
            return px;
        }

        /// <summary>Qan ləkəsi: ortada birləşən damcılar, ətrafda səpələnmiş xırdalar.</summary>
        public static Color32[] Splat(int s)
        {
            var rnd = new System.Random(11); const int k = 34; var cx = new float[k]; var cy = new float[k]; var cr = new float[k];
            for (int i = 0; i < k; i++)
            {
                double a = rnd.NextDouble() * System.Math.PI * 2; bool inner = i < 12;
                float d = inner ? (float)rnd.NextDouble() * 0.3f : 0.3f + (float)rnd.NextDouble() * 0.6f;
                cx[i] = (float)System.Math.Cos(a) * d; cy[i] = (float)System.Math.Sin(a) * d; cr[i] = inner ? 0.13f + (float)rnd.NextDouble() * 0.14f : 0.018f + (float)rnd.NextDouble() * 0.06f * (1.1f - d);
            }
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s * 2f - 1f, v = (y + 0.5f) / s * 2f - 1f, n = (Fbm(u * 5f + 3f, v * 5f + 8f) - 0.5f) * 0.16f, m = 0f, deep = 0f;
                    u += n; v -= n;
                    for (int i = 0; i < k; i++)
                    {
                        float dx = u - cx[i], dy = v - cy[i], q = 1f - Mathf.Sqrt(dx * dx + dy * dy) / cr[i];
                        if (q > m) m = q;
                        if (i < 12 && q > 0f) deep += q;
                    }
                    float al = Step(0f, 0.28f, m); byte g = (byte)(Mathf.Clamp01(1f - deep * 0.2f) * 255f);
                    px[y * s + x] = new Color32(g, g, g, (byte)(al * 255f));
                }
            return px;
        }
    }
}
