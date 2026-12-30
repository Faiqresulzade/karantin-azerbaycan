// Karantin Azərbaycan - HitFx-in mətbəxi: hissəcik sistemlərinin qurulması, materiallar, ləkə hovuzları və kodla çəkilən ehtiyat teksturalar.
// Əsas teksturalar öz simulyasiyamızdandır (tools/fx: 3D qaz, qan ballistikası) - Resources/FX/T_Fx*: lisenziyası yoxdur. Fayl yoxdursa
// kodla çəkilən sadə forma işləyir (oyun heç vaxt boş və ya bənövşəyi effekt göstərmir).
using BakuQuarantine.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace BakuQuarantine.Gameplay
{
    public sealed partial class HitFx
    {
        // ================================================================ material
        static Shader _sh; static bool _shTried;
        static Texture2D Art(string n) => Resources.Load<Texture2D>("FX/" + n);

        /// <summary>FxParticle materialı; şeyder yoxdursa / cihaz dəstəkləmirsə köhnə URP materialı.</summary>
        internal static Material FxMat(string n, Texture tex, bool fire, float add, Color col, float gain, float soft, float near, float nearLen, int queue)
        {
            if (!_shTried) { _shTried = true; _sh = Resources.Load<Shader>("FxParticle"); if (_sh != null && !_sh.isSupported) { Debug.LogWarning("[BQ] FxParticle şeyderi dəstəklənmir"); _sh = null; } }
            Material m;
            if (_sh != null)
            {
                m = new Material(_sh); m.SetFloat("_Gain", gain); m.SetFloat("_Add", add); m.SetFloat("_Soft", soft); m.SetVector("_Near", new Vector4(near, 1f / Mathf.Max(0.01f, nearLen), 0f, 0f)); m.SetColor("_BaseColor", col);
                if (fire) m.EnableKeyword("_FX_FIRE");
            }
            else
            {
                var src = Resources.Load<Material>(add > 0.5f ? "FX/M_FireAdd" : "FX/M_Smoke"); if (src == null) return null;
                m = new Material(src); m.SetColor("_BaseColor", fire && add < 0.5f ? Color.white : col);
            }
            m.name = "Fx_" + n; m.renderQueue = queue; if (tex != null) m.SetTexture("_BaseMap", tex);
            return m;
        }

        static Material _fireAtlas, _bloodAtlas;
        /// <summary>QuadFx üçün: atlas faylı varmı (yoxdursa bütün xanalar bir sadə şəkildir).</summary>
        internal static Material FireAtlas(out bool sheet)
        {
            var t = Art("T_FxMuzzle"); sheet = t != null;
            if (_fireAtlas == null) _fireAtlas = FxMat("Fire", t != null ? t : GlowTex, t != null, 1f, Color.white, t != null ? 1.35f : 1.0f, 0f, 0.06f, 0.10f, 3012);
            return _fireAtlas;
        }
        internal static Material BloodAtlas(out bool sheet)
        {
            var t = Art("T_FxBlood"); sheet = t != null;
            if (_bloodAtlas == null) _bloodAtlas = FxMat("Blood", t != null ? t : SplatTex, false, 0f, Color.white, 1f, 0f, 0.30f, 0.45f, 3006);
            return _bloodAtlas;
        }

        // ================================================================ sistemlər
        ParticleSystem _puff, _boom, _spark, _ember, _drop, _stone, _wood, _meat, _glass, _cloth, _clod;
        struct Cap { public ParticleSystem Ps; public int Max; public bool Hit; }
        readonly Cap[] _caps = new Cap[11]; int _capN;

        void Build()
        {
            var puff = Art("T_FxPuff"); var boom = Art("T_FxBoom"); var bits = Art("T_FxBits"); var soft = Resources.Load<Texture2D>("FX/T_SoftParticle"); if (soft == null) soft = GlowTex;
            var mPuff = FxMat("Puff", puff != null ? puff : PuffTex, false, 0f, Color.white, 1f, 0.5f, 0.35f, 0.7f, 3004);
            var mBoom = FxMat("Boom", boom != null ? boom : PuffTex, true, 0f, new Color(0.30f, 0.28f, 0.27f), 2.0f, 0.6f, 0.5f, 1.0f, 3003);
            var mBits = FxMat("Bits", bits != null ? bits : soft, false, 0f, Color.white, 1f, 0f, 0.15f, 0.25f, 3007);
            var mSpark = FxMat("Spark", soft, false, 1f, Color.white, 4.5f, 0f, 0.10f, 0.15f, 3011);
            int book = puff != null ? -1 : -2, burst = boom != null ? -1 : -2, bit = bits != null ? 0 : -100;
            _puff = Make("Puff", mPuff, 260, false, -0.012f, 2.0f, puff != null ? 0.80f : 0.45f, puff != null ? 1.30f : 1f, 0.95f, 0.35f, book, false);
            _boom = Make("Boom", mBoom, 26, false, -0.02f, 1.9f, 0.92f, 1.22f, 1f, 0.22f, burst, false);
            _spark = Make("Spark", mSpark, 420, true, 0.75f, 0.9f, 1f, 0.15f, 1f, 0f, -2, true);
            _ember = Make("Ember", mSpark, 170, false, -0.10f, 0.5f, 1f, 0.4f, 0.9f, 0f, -2, false);
            _drop = Make("Drop", mBits, 260, true, 1.35f, 0.15f, 1f, 0.75f, 1f, 0f, bit + 5, true);
            _stone = Make("Stone", mBits, 220, false, 1.6f, 0.25f, 1f, 0.9f, 1f, 9f, bit, true);
            _wood = Make("Wood", mBits, 90, false, 1.3f, 0.7f, 1f, 0.95f, 1f, 11f, bit + 1, true);
            _meat = Make("Meat", mBits, 60, false, 1.6f, 0.15f, 1f, 0.95f, 1f, 7f, bit + 2, true);
            _glass = Make("Glass", mBits, 70, false, 1.6f, 0.2f, 1f, 1f, 1f, 14f, bit + 3, true);
            _cloth = Make("Cloth", mBits, 60, false, 0.35f, 2.2f, 1f, 1f, 1f, 5f, bit + 4, false);
            _clod = Make("Clod", mBits, 130, false, 1.7f, 0.1f, 1f, 0.9f, 1f, 6f, bit + 6, true);
            var n = _ember.noise; n.enabled = true; n.strength = 0.5f; n.frequency = 0.8f; n.scrollSpeed = 0.4f; n.quality = ParticleSystemNoiseQuality.Low;
            // tüstü və toz küləklə sürüşür (müqavimətlə birlikdə sabit yavaş axın alınır)
            var wind = BakuQuarantine.World.StreetLife.WindDir;
            foreach (var ps in new[] { _puff, _boom, _cloth }) { var fo = ps.forceOverLifetime; fo.enabled = true; fo.space = ParticleSystemSimulationSpace.World; fo.x = wind.x * 0.42f; fo.y = ps == _cloth ? 0f : 0.22f; fo.z = wind.z * 0.42f; }
            _flash = Lamp("Flash"); _shot = Lamp("ShotLight");
            GameEvents.OnLocalHitmarker += OnHitmarker; GameEvents.OnPowerUpSpawned += OnPowerSpawn; GameEvents.OnPowerUpGrabbed += OnPowerGrab;
            Limits(); enabled = false;
        }

        void OnDestroy()
        {
            GameEvents.OnLocalHitmarker -= OnHitmarker; GameEvents.OnPowerUpSpawned -= OnPowerSpawn; GameEvents.OnPowerUpGrabbed -= OnPowerGrab;
            if (_i == this) _i = null;
        }

        Light Lamp(string n)
        {
            var g = new GameObject(n); g.transform.SetParent(transform, false); var l = g.AddComponent<Light>(); l.type = LightType.Point; l.shadows = LightShadows.None; l.enabled = false; return l;
        }

        /// <param name="sheet">-1: 8x8 kadr bütün ömür boyu oynayır, 0..7: xırda parçalar atlasının sətri (təsadüfi xana), başqa: tək şəkil</param>
        /// <param name="solid">yerə dəyib sıçrayır (yalnız PerfTier.FxBounce səviyyələrində)</param>
        ParticleSystem Make(string n, Material mat, int max, bool stretch, float gravity, float drag, float size0, float size1, float hold, float spin, int sheet, bool solid)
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
            bool book = sheet == -1, bit = sheet >= 0 && sheet < 8;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(book || bit ? Color.white : new Color(0.62f, 0.62f, 0.62f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(hold, bit ? 0.8f : book ? 0.45f : 0.25f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 100f; lim.dampen = 0f; lim.drag = drag; lim.multiplyDragByParticleSize = false; lim.multiplyDragByParticleVelocity = false;
            if (spin > 0f) { var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-spin, spin); }
            if (book || bit)
            {
                var ts = ps.textureSheetAnimation; ts.enabled = true; ts.mode = ParticleSystemAnimationMode.Grid; ts.numTilesX = 8; ts.numTilesY = 8; ts.cycleCount = 1;
                // od yavaş başlayır ki, tüstüyə tez keçməsin; toz isə dərhal açılır
                if (book) { ts.animation = ParticleSystemAnimationType.WholeSheet; ts.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.03f); ts.frameOverTime = new ParticleSystem.MinMaxCurve(1f, n == "Boom" ? new AnimationCurve(new Keyframe(0f, 0.02f, 0.75f, 0.75f), new Keyframe(1f, 0.97f, 1.1f, 1.1f)) : new AnimationCurve(new Keyframe(0f, 0.02f, 1.4f, 1.4f), new Keyframe(1f, 0.96f, 0.7f, 0.7f))); }
                else { ts.animation = ParticleSystemAnimationType.SingleRow; ts.rowMode = ParticleSystemAnimationRowMode.Custom; ts.rowIndex = sheet; ts.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f); ts.frameOverTime = new ParticleSystem.MinMaxCurve(0f); }
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (stretch) { r.lengthScale = 1.2f; r.velocityScale = bit ? 0.018f : 0.035f; }
            if (book) r.flip = new Vector3(0.5f, 0f, 0f);                                    // yarısı güzgülənir: eyni topa təkrar görünmür
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (mat != null) r.sharedMaterial = mat;
            if (solid)
            {
                var c = ps.collision; c.type = ParticleSystemCollisionType.World; c.mode = ParticleSystemCollisionMode.Collision3D; c.quality = ParticleSystemCollisionQuality.Medium; c.voxelSize = 0.4f; c.collidesWith = Layers.EnvMask;
                c.enableDynamicColliders = false; c.radiusScale = 0.25f; c.dampen = 0.35f; c.bounce = sheet == 5 || sheet == 2 ? 0.02f : 0.38f; c.lifetimeLoss = sheet == 5 ? 0.9f : 0.12f; c.enabled = false;
            }
            _caps[_capN++] = new Cap { Ps = ps, Max = max, Hit = solid };
            ps.Play();
            return ps;
        }

        // ---- səviyyənin büdcəsi: dəyişəndə (menyu, PerfGovernor) yenidən tətbiq olunur
        static PerfTier _t; static int _tl = -1;
        static HitFx I
        {
            get
            {
                if (_i == null) { var go = new GameObject("HitFx"); if (Application.isPlaying) DontDestroyOnLoad(go); _tl = PerfTiers.Level; _t = PerfTiers.All[_tl]; _i = go.AddComponent<HitFx>(); _i.Build(); }
                else if (PerfTiers.Level != _tl) { _tl = PerfTiers.Level; _t = PerfTiers.All[_tl]; _i.Limits(); }
                return _i;
            }
        }
        void Limits()
        {
            for (int i = 0; i < _capN; i++)
            {
                var ps = _caps[i].Ps; var m = ps.main; m.maxParticles = Mathf.RoundToInt(_caps[i].Max * Mathf.Clamp(_t.Fx, 0.5f, 1.5f));
                ps.GetComponent<ParticleSystemRenderer>().maxParticleSize = ps == _boom ? _t.FxScreen * 1.3f : _t.FxScreen;
                if (_caps[i].Hit) { var c = ps.collision; c.enabled = _t.FxBounce; }
            }
        }

        static Transform _cam; static int _camFrame = -1;
        /// <summary>Oyunçu kamerası (kadrda bir dəfə axtarılır).</summary>
        public static Transform Cam
        {
            get { if (_cam == null || _camFrame != Time.frameCount) { _camFrame = Time.frameCount; var c = Camera.main; _cam = c != null ? c.transform : null; } return _cam; }
        }

        // ================================================================ yerdə və divarda qalan ləkələr
        const int StainPool = 96, ScorchPool = 6;
        static Transform[] _stains, _scorch; static int _stainNext, _scorchNext; static Material _stainMat, _scorchMat; static float _stainAt;

        /// <summary>Ləkə hovuzları (yükləmə pərdəsi altında qurulur - ilk qanda kadr donmasın).</summary>
        static void EnsureStains()
        {
            if (_stains != null && _stains[0] != null) return;
            var root = new GameObject("BloodStains").transform; _stainNext = _scorchNext = 0;
            if (_stainMat == null) _stainMat = Mat("BloodStain", "FX/M_Smoke", SplatTex, new Color(0.16f, 0.012f, 0.010f, 0.92f));
            if (_scorchMat == null) _scorchMat = Mat("Scorch", "FX/M_Smoke", PuffTex, new Color(0.018f, 0.016f, 0.015f, 0.88f));
            _stains = Quads(root, "Stain", StainPool, _stainMat); _scorch = Quads(root, "Scorch", ScorchPool, _scorchMat);
        }

        static Transform[] Quads(Transform root, string name, int count, Material m)
        {
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx"); var a = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(root, false); g.GetComponent<MeshFilter>().sharedMesh = quad;
                var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                g.SetActive(false); a[i] = g.transform;
            }
            return a;
        }

        public static void Stain(Vector3 p, Vector3 n, float size)
        {
            if (_tl < 0) _ = I;
            EnsureStains(); _stainNext = (_stainNext + 1) % Mathf.Clamp(_t.FxStains, 8, StainPool); Lay(_stains[_stainNext], p, n, size, F(0.7f, 1.1f));
        }
        static void Lay(Transform t, Vector3 p, Vector3 n, float size, float asp)
        {
            if (t == null) return;
            t.SetPositionAndRotation(p + n * F(0.008f, 0.016f), Quaternion.LookRotation(-n) * Quaternion.Euler(0f, 0f, F(0f, 360f))); t.localScale = new Vector3(size, size * asp, 1f);
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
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
        /// <summary>Lülə alovu tək kvadrat üçün (mağaza kadrları): atlasın birinci ulduzu, fayl yoxdursa kodla çəkilən ulduz. Oyunda alovu Fire() qurur.</summary>
        public static Material MuzzleMat(Color c)
        {
            if (Art("T_FxMuzzle") != null)
            {
                var a = FxMat("MuzzleQuad", Art("T_FxMuzzle"), true, 1f, FireCol * c, 1.8f, 0f, 0f, 0.01f, 3012);
                if (a != null && a.HasProperty("_Gain")) { a.SetTextureScale("_BaseMap", new Vector2(0.25f, 0.25f)); a.SetTextureOffset("_BaseMap", new Vector2(0.25f * Random.Range(0, 4), 0.75f)); return a; }
            }
            if (_flashTex == null) _flashTex = Tex("MuzzleStar", 128, Star(128)); return Mat("Muzzle", "FX/M_FireAdd", _flashTex, c);
        }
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
