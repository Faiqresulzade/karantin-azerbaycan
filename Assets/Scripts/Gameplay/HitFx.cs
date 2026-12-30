// Karantin Azərbaycan - döyüş effektləri: lülə alovu, güllə zərbəsi (səthə görə), qan, toz, qığılcım, partlayış, buxar. Bir neçə daimi hissəcik
// sistemi (HitFx.Kit.cs) və istiqamətli kvadratlar (QuadFx) var, hər hadisə yalnız onlara hissəcik verir: obyekt yaranmır, silinmir.
// Sayı PerfTiers.Fx... verir: zəif telefonda az, amma iri və kadr-kadr çəkilmiş hissəcik, güclüdə bol. Rəng yerin işığına uyğunlaşır
// (işıq zondları): qaranlıqda toz parlamır. Real işıq yalnız High/Ultra atəşində və partlayışdadır.
using BakuQuarantine.Core;
using BakuQuarantine.World;
using UnityEngine;

namespace BakuQuarantine.Gameplay
{
    public sealed partial class HitFx : MonoBehaviour
    {
        static HitFx _i;

        static readonly Color BloodDark = new Color(0.30f, 0.018f, 0.016f), BloodLit = new Color(0.44f, 0.035f, 0.03f), BloodWet = new Color(0.62f, 0.10f, 0.085f), Flesh = new Color(0.55f, 0.13f, 0.11f), Rag = new Color(0.30f, 0.28f, 0.27f);
        static readonly Color DustCol = new Color(0.86f, 0.81f, 0.72f), Soot = new Color(0.20f, 0.185f, 0.175f), Stone = new Color(0.80f, 0.75f, 0.66f), Soil = new Color(0.62f, 0.51f, 0.39f), Timber = new Color(0.92f, 0.73f, 0.50f), Sand = new Color(0.84f, 0.73f, 0.54f);
        /// <summary>Barıt alovunun rəngi (nüvəsini şeyder ağardır); gücləndirilmiş silahda bənövşəyi.</summary>
        static readonly Color FireCol = new Color(1f, 0.62f, 0.29f), UpgCol = new Color(0.74f, 0.42f, 1f), SparkCol = new Color(1f, 0.74f, 0.40f);

        // ================================================================ köməkçilər
        static void Put(ParticleSystem ps, Vector3 p, Vector3 v, float size, float life, Color c, float rot)
        {
            var e = new ParticleSystem.EmitParams { position = p, velocity = v, startSize = size, startLifetime = life, startColor = c, rotation = rot, applyShapeToPosition = false };
            ps.Emit(e, 1);
        }
        static void One(ParticleSystem ps, Vector3 p, Vector3 v, float size, float life, Color c) => Put(ps, p, v, size, life, c, Random.Range(0f, 360f));
        /// <summary>Tüstü/toz topası. Kadrlarda işıq yuxarıdandır, ona görə yalnız bir az əyilir.</summary>
        static void Smoke(Vector3 p, Vector3 v, float size, float life, Color c, float a) => Put(I._puff, p, v, size * 1.3f, life, A(c, a * 0.82f), Random.Range(-28f, 28f));

        static Vector3 R => Random.insideUnitSphere;
        static float F(float a, float b) => Random.Range(a, b);
        static Color A(Color c, float a) { c.a = a; return c; }
        /// <summary>Səviyyəyə görə say, ən azı bir.</summary>
        static int N(float n) => Mathf.Max(1, Mathf.RoundToInt(n * _t.Fx));
        /// <summary>Səviyyəyə görə say; kəsr hissəsi ehtimaldır, sıfır ola bilər.</summary>
        static int M(float n) => (int)(n * _t.Fx + Random.value);
        /// <summary>Xırda parçalar uzaqda görünmür: kameradan FxDist-ə qədər 1 -> 0.</summary>
        static float Detail(Vector3 p) { var c = Cam; return c == null ? 1f : Mathf.Clamp01(1.35f - Vector3.Distance(c.position, p) / Mathf.Max(1f, _t.FxDist)); }
        static Vector3 ToCam(Vector3 p, float d) { var c = Cam; return c == null ? Vector3.zero : (c.position - p).normalized * d; }
        static float DistSq(Vector3 p) { var c = Cam; return c == null ? 0f : (c.position - p).sqrMagnitude; }

        static readonly Vector3[] _up = { Vector3.up }; static readonly Color[] _amb = new Color[1]; static Vector3 _litP; static float _litAt = -9f, _litL;
        /// <summary>Yerin işığı (bişmiş zondlar): hissəciklər işıq almır, ona görə rəngləri özümüz tündləşdiririk.</summary>
        static Color Lit(Color c, Vector3 p, float min)
        {
            if ((p - _litP).sqrMagnitude > 0.5f || Time.time - _litAt > 0.3f)                     // bir zərbənin bütün hissələri eyni zonddan (axtarış ucuz deyil)
            {
                LightProbes.GetInterpolatedProbe(p, null, out var sh); sh.Evaluate(_up, _amb); _litP = p; _litAt = Time.time;
                _litL = Mathf.LinearToGammaSpace(Mathf.Max(0f, _amb[0].r * 0.3f + _amb[0].g * 0.59f + _amb[0].b * 0.11f));
            }
            float k = Mathf.Clamp(0.25f + _litL * 1.4f, min, 1f);
            return new Color(c.r * k, c.g * k, c.b * k, c.a);
        }

        static int _frame, _count;
        /// <summary>Güllə effekti: kadrda ən çox FxShots (qırma bir atəşdə 8-12 saçma vurur).</summary>
        static bool Shot() { _ = I; if (Time.frameCount != _frame) { _frame = Time.frameCount; _count = 0; } return _count++ < _t.FxShots; }

        static float _smokeLeft = 4f, _smokeAt;
        /// <summary>Lülə tüstüsünün büdcəsi (topa/saniyə): avtomatda ekran tüstü ilə dolmasın.</summary>
        static bool SmokeOk()
        {
            _smokeLeft = Mathf.Min(_t.FxSmoke * 0.4f + 1f, _smokeLeft + Mathf.Max(0f, Time.time - _smokeAt) * _t.FxSmoke); _smokeAt = Time.time;
            if (_smokeLeft < 1f) return false; _smokeLeft -= 1f; return true;
        }

        static void Sparks(Vector3 p, Vector3 n, float k, float speed, float spread, Color c)
        {
            var f = I; for (int i = M(k); i > 0; i--) One(f._spark, p + n * 0.02f, (n + R * spread) * F(0.35f, 1f) * speed, F(0.014f, 0.032f), F(0.12f, 0.5f), A(Color.Lerp(c, Color.white, Random.value * 0.4f), 0.95f));
        }

        // ================================================================ atəş
        /// <summary>Lülə alovu: isti nüvə, hər atəşdə başqa ulduz, silaha görə yan dillər və uzun dil, parıltı, barıt qığılcımı, tüstü. Nişan
        /// alanda kiçilir, solğunlaşır və aşağı düşür ki, hədəfi örtməsin. mine - yerli oyunçu (muzzle-a bağlıdır), yoxsa yoldaş (məsafəyə görə ucuz).</summary>
        public static void Fire(Transform muzzle, Vector3 p, Vector3 dir, WeaponDef d, bool upg, float ads, bool mine)
        {
            var f = I; var cam = Cam; if (cam == null || d == null || d.Ballistic) return;
            float far = mine ? 0f : Vector3.Distance(cam.position, p); if (far > 75f) return;
            var cls = d.SoundAs; bool wonder = d.IsWonder, gun = cls == WeaponClass.Shotgun, sniper = cls == WeaponClass.Sniper, big = gun || sniper || cls == WeaponClass.Launcher;
            float k = cls switch { WeaponClass.Pistol => 0.26f, WeaponClass.Smg => 0.30f, WeaponClass.Rifle => 0.40f, WeaponClass.Lmg => 0.46f, WeaponClass.Shotgun => 0.54f, WeaponClass.Sniper => 0.56f, WeaponClass.Launcher => 0.50f, _ => 0.42f };
            var c = wonder ? d.Tint : upg ? UpgCol : FireCol; var tie = mine ? muzzle : null;
            if (!mine) { k *= 1.25f; ads = 0f; }
            float vis = Mathf.Lerp(1f, 0.40f, ads), s = k * F(0.85f, 1.2f) * Mathf.Lerp(1f, 0.55f, ads), life = big ? 0.075f : 0.052f; Vector3 up = cam.up, right = cam.right, o = p + dir * 0.03f - up * (0.04f * ads);
            var q = QuadFx.Fire;
            q.Face(QuadFx.Glow, o, Vector3.zero, s * (_tl == 0 ? 1.7f : 2.4f), s * (_tl == 0 ? 2.1f : 3.0f), life * 1.35f, c, (_t.FxLight ? 0.13f : 0.22f) * vis, 0f, tie);            // aşağı səviyyədə işığı bu əvəz edir
            q.Face(wonder ? QuadFx.Arc + Random.Range(0, 2) : gun ? QuadFx.Blast + Random.Range(0, 2) : QuadFx.Star + Random.Range(0, 4), o, Vector3.zero, s, s * 1.3f, life, c, vis, F(0f, 360f), tie);
            q.Face(QuadFx.Hot, o, Vector3.zero, s * 0.46f, s * 0.30f, life * 0.85f, Color.Lerp(c, Color.white, 0.35f), 0.85f * vis, F(0f, 360f), tie);
            // yan dillər: tüfəngdə alovsöndürənin yarıqları, snayperdə geri baxan əyləc
            if (sniper || cls == WeaponClass.Rifle || cls == WeaponClass.Lmg || cls == WeaponClass.Smg && _tl > 0)
                for (int i = -1; i <= 1; i += 2)
                {
                    var v = (right * i + up * F(-0.10f, 0.24f) + dir * (sniper ? -0.18f : F(0.2f, 0.5f))).normalized;
                    q.Along(QuadFx.Tongue + Random.Range(0, 4), o, v, s * (sniper ? 0.9f : 0.5f), s * (sniper ? 1.7f : F(0.7f, 1.05f)), 0.5f, life, c, 0.8f * vis, tie);
                }
            // irəli uzanan dil: yandan (yoldaşda) və kənardan baxanda görünür, nişanda çəkilmir - mərkəzi tutardı
            if (ads < 0.5f) q.Along(QuadFx.Tongue + Random.Range(0, 4), o, dir, s * 0.9f, s * (big ? 2.6f : 1.9f), 0.45f, life * 1.1f, c, 0.75f, tie);
            if (upg && !wonder && _tl > 0) q.Face(QuadFx.Arc + Random.Range(0, 2), o, Vector3.zero, s * 0.8f, s * 1.5f, life * 1.5f, c, 0.6f * vis, F(0f, 360f), tie);
            if (wonder && _tl > 0) q.Face(QuadFx.Ring, o, Vector3.zero, s * 0.3f, s * 1.9f, 0.14f, c, 0.45f * vis, 0f, tie);

            float det = mine ? 1f : Mathf.Clamp01(1f - far / 40f);
            for (int i = M((big ? 13f : 5.5f) * det); i > 0; i--) One(f._spark, p, dir * F(4f, 14f) + R * F(0.8f, big ? 3.4f : 2.2f), F(0.006f, 0.015f), F(0.05f, big ? 0.32f : 0.18f), A(wonder || upg ? Color.Lerp(c, Color.white, F(0.1f, 0.6f)) : new Color(1f, F(0.62f, 0.86f), 0.4f), 0.9f));
            if (wonder) { for (int i = M(4f * det); i > 0; i--) One(f._ember, p + R * 0.05f, dir * F(0.4f, 2f) + R * 0.5f, F(0.012f, 0.03f), F(0.3f, 0.8f), A(c, 1f)); }
            else if (far < 30f) Fumes(p, dir, right, up, big ? 2f : 1f, sniper || gun, Mathf.Lerp(1f, 0.45f, ads));
            if (_t.FxLight && far < 35f && (mine || !f._shotMine || !f._shot.enabled)) f.Shine(p + dir * 0.18f, big ? 10f : 7.5f, Color.Lerp(c, Color.white, 0.25f), big ? 6.5f : cls == WeaponClass.Pistol ? 3f : 4f, big ? 0.10f : 0.07f, mine);
        }

        /// <summary>Barıt tüstüsü: qabağa üfürülür, küləklə yana çəkilir. Nişanda solğundur.</summary>
        static void Fumes(Vector3 p, Vector3 dir, Vector3 right, Vector3 up, float n, bool side, float vis)
        {
            var c = Lit(new Color(0.66f, 0.64f, 0.60f), p, 0.35f);
            for (int i = Mathf.CeilToInt(n * Mathf.Min(1f, _t.Fx)); i > 0; i--) if (SmokeOk()) Smoke(p + dir * F(0.06f, 0.25f), dir * F(1.0f, 2.8f) + right * F(-0.35f, 0.35f) + up * F(-0.1f, 0.25f), F(0.16f, 0.26f) * (n > 1f ? 1.6f : 1f), F(0.7f, 1.5f), c, (n > 1f ? 0.34f : 0.21f) * vis);
            if (side && _tl > 0) for (int i = -1; i <= 1; i += 2) if (SmokeOk()) Smoke(p, right * i * F(1.2f, 2.2f) + dir * 0.4f, F(0.18f, 0.28f), F(0.6f, 1.1f), c, 0.24f * vis);
        }

        /// <summary>Alovsuz atəş izi: yalnız qığılcım və tüstü (mağaza kadrları alovu özü qoyur). heavy - qırma, snayper.</summary>
        public static void Muzzle(Vector3 p, Vector3 dir, bool heavy, bool wonder)
        {
            var f = I; if (wonder) return; var cam = Cam;
            for (int i = N(heavy ? 13f : 6f); i > 0; i--) One(f._spark, p, dir * F(5f, 13f) + R * F(0.8f, 2.6f), F(0.006f, 0.015f), F(0.05f, 0.2f), new Color(1f, F(0.62f, 0.86f), 0.4f, 0.9f));
            Fumes(p, dir, cam != null ? cam.right : Vector3.right, Vector3.up, heavy ? 2f : 1f, heavy, 1f);
        }
        /// <summary>Qızmış lülədən qalxan nazik tüstü (uzun atəşdən sonra).</summary>
        public static void BarrelWisp(Vector3 p) => Smoke(p + R * 0.004f, Vector3.up * F(0.22f, 0.42f) + R * 0.06f, F(0.035f, 0.075f), F(0.8f, 1.4f), Lit(new Color(0.62f, 0.60f, 0.57f), p, 0.4f), 0.22f);
        /// <summary>Atılan gilizin arxasınca zəif tüstü (yalnız High/Ultra).</summary>
        public static void ShellWisp(Vector3 p) { _ = I; if (_tl >= 2) Smoke(p, R * 0.08f + Vector3.up * 0.1f, F(0.02f, 0.035f), F(0.25f, 0.5f), Lit(new Color(0.62f, 0.60f, 0.57f), p, 0.4f), 0.20f); }

        // ================================================================ güllə zombiyə dəydi
        static Vector3 _fleshP, _fleshN; static bool _fleshHead; static float _fleshAt = -9f, _bloodAt = -9f, _plankAt = -9f;

        /// <summary>Güllə zombiyə dəydi: qan atıcıya tərəf püskürür, arxadan çıxır, divara və yerə səpilir. Başda daha güclü. mine - yerli oyunçunun gülləsi.</summary>
        public static void BulletFlesh(Vector3 p, Vector3 toShooter, bool head, bool mine = true)
        {
            if (mine) { _fleshP = p; _fleshN = toShooter; _fleshHead = head; _fleshAt = Time.time; }
            if (!Shot()) return;
            bool rapid = Time.time - _bloodAt < 0.14f; _bloodAt = Time.time;                 // avtomat atəşdə sıçrantılar üst-üstə yığılıb hədəfi örtməsin
            Blood(p, toShooter, head ? 1.6f : rapid ? 0.7f : 1f, true);
            if (GameSettings.GoreEnabled) BloodOn(p, -toShooter, head);
        }

        /// <summary>Server öldürməni təsdiqlədi (hitmarker): son zərbə yerində ikinci, güclü püskürmə.</summary>
        static void OnHitmarker(bool lethal)
        {
            if (!lethal || Time.time - _fleshAt > 0.4f || !GameSettings.GoreEnabled) return;
            _fleshAt = -9f; var p = _fleshP; var n = _fleshN; Blood(p, (n * 0.6f + Vector3.up * 0.7f).normalized, _fleshHead ? 1.7f : 1.25f, _fleshHead);
            var c = Lit(BloodDark, p, 0.6f); for (int i = M(2.5f); i > 0; i--) Smoke(p + R * 0.1f, R * 0.7f + Vector3.up * 0.5f, F(0.35f, 0.6f), F(0.7f, 1.3f), c, 0.4f);
            if (Physics.Raycast(p + R * 0.3f, Vector3.down, out var h, 2.6f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) Stain(h.point, h.normal, F(0.5f, 0.9f));
        }

        /// <summary>Qan. k = 1 adi zərbə, 1.5-2 baş / qopan əza; dir - püskürən tərəf.</summary>
        public static void Blood(Vector3 p, Vector3 dir, float k) => Blood(p, dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.up, k, false);

        static void Blood(Vector3 p, Vector3 n, float k, bool exit)
        {
            var f = I; if (!GameSettings.GoreEnabled) { Dust(p, n, 0.16f); return; }
            var q = QuadFx.Blood; float s = Mathf.Sqrt(Mathf.Max(0.2f, k)), det = Detail(p); Color wet = Lit(BloodWet, p, 0.55f), lit = Lit(BloodLit, p, 0.6f), dark = Lit(BloodDark, p, 0.6f); var near = ToCam(p, 0.12f);
            q.Splash(false, p + near, n, n * 0.5f, 0.46f * s, F(0.95f, 1.25f) * s, F(0.36f, 0.48f), wet, 1f);                                      // atıcıya tərəf
            if (_tl > 0 && k > 0.8f) q.Splash(true, p + near * 0.6f, (n * 0.3f + Vector3.up * F(-0.15f, 0.6f) + R * 0.9f).normalized, Vector3.zero, 0.42f * s, F(0.9f, 1.25f) * s, F(0.32f, 0.44f), wet, 1f);
            if (exit) q.Splash(true, p - n * 0.14f, (-n + R * 0.4f + Vector3.up * 0.18f).normalized, Vector3.zero, 0.6f * s, F(1.3f, 1.75f) * s, F(0.34f, 0.46f), wet, 1f);      // arxadan çıxan şırnaq
            for (int i = N(2.4f * k); i > 0; i--) Smoke(p + R * 0.05f, (n * 0.6f + R * 0.8f) * F(0.4f, 1.4f), F(0.3f, 0.5f) * s, F(0.6f, 1.2f), Color.Lerp(dark, lit, Random.value), 0.55f);
            for (int i = M(10f * k * det); i > 0; i--) One(f._drop, p + near * 0.5f, (n * 1.1f + Vector3.up * 0.9f + R) * F(1.1f, 3.0f) * s, F(0.02f, 0.05f), F(0.5f, 1.0f), A(wet, 1f));
            for (int i = M((k > 1.3f ? 3f : 0.8f) * k * det); i > 0; i--) One(f._meat, p, (Vector3.up * 1.2f + R * 1.1f - n * (exit ? 0.9f : -0.4f)) * F(1.1f, 2.7f), F(0.03f, 0.065f), F(0.6f, 1.1f), A(Lit(Flesh, p, 0.5f), 1f));
            if (!exit) return;
            for (int i = M(1.8f * k); i > 0; i--) Smoke(p - n * 0.16f, -n * F(1.4f, 3.2f) + R * 0.5f, F(0.3f, 0.55f) * s, F(0.6f, 1.1f), Color.Lerp(dark, lit, Random.value), 0.4f);
            for (int i = M(8f * k * det); i > 0; i--) One(f._drop, p - n * 0.12f, -n * F(2.2f, 5.5f) + R * 1.1f + Vector3.up * F(0.2f, 1.5f), F(0.018f, 0.042f), F(0.45f, 0.9f), A(wet, 1f));
            for (int i = M(0.9f * det); i > 0; i--) One(f._cloth, p, (n + R) * F(0.6f, 1.6f), F(0.03f, 0.06f), F(0.6f, 1.2f), A(Lit(Rag, p, 0.45f), 1f));
        }

        static void BloodOn(Vector3 p, Vector3 dir, bool head)
        {
            if (Time.time < _stainAt) return;
            bool wall = Physics.Raycast(p, dir, out var h, 3.6f, Layers.EnvMask, QueryTriggerInteraction.Ignore);
            if (!wall && (Random.value > (head ? 0.9f : 0.5f) || !Physics.Raycast(p + dir * F(0.3f, 0.9f), Vector3.down, out h, 2.6f, Layers.EnvMask, QueryTriggerInteraction.Ignore))) return;
            _stainAt = Time.time + 0.05f;
            float s = (wall ? F(0.4f, 0.85f) * Mathf.Lerp(1f, 0.7f, h.distance / 3.6f) : F(0.3f, 0.65f)) * (head ? 1.35f : 1f);
            Stain(h.point, h.normal, s);
            if (_tl > 0 && Random.value < (head ? 0.8f : 0.35f)) { var t = Vector3.Cross(h.normal, dir + R * 0.3f).normalized; Stain(h.point + t * F(0.2f, 0.45f) * s, h.normal, s * F(0.3f, 0.55f)); }      // yanında xırdası
        }

        /// <summary>Baş və ya əza partlayır: yuxarı fışqıran qan, iri duman, ət parçaları, ətrafa ləkələr.</summary>
        public static void Burst(Vector3 p, Vector3 dir, float k)
        {
            var f = I; if (!GameSettings.GoreEnabled) { Dust(p, Vector3.up, 0.3f); return; }
            float s = Mathf.Sqrt(k), det = Detail(p); Color wet = Lit(BloodWet, p, 0.55f), lit = Lit(BloodLit, p, 0.6f), dark = Lit(BloodDark, p, 0.6f); var q = QuadFx.Blood; var near = ToCam(p, 0.15f);
            q.Splash(false, p + near, Vector3.up, Vector3.up * 0.4f, 0.7f * s, 1.7f * s, 0.5f, wet, 1f);
            for (int i = N(2.2f); i > 0; i--) q.Splash(true, p + near * 0.5f, (Vector3.up * F(0.5f, 1.4f) + dir * F(-0.2f, 0.9f) + R * 0.8f).normalized, Vector3.zero, 0.6f * s, F(1.2f, 1.9f) * s, F(0.38f, 0.52f), wet, 1f);
            for (int i = N(5f * k); i > 0; i--) Smoke(p + R * 0.08f, R * 1.4f + dir * 0.8f + Vector3.up * F(0.2f, 1.6f), F(0.32f, 0.7f) * s, F(0.6f, 1.3f), Color.Lerp(dark, lit, Random.value), 0.5f);
            for (int i = N(28f * k * Mathf.Max(0.3f, det)); i > 0; i--) One(f._drop, p, R * 2.4f + dir * 1.2f + Vector3.up * F(1f, 4f), F(0.016f, 0.05f), F(0.5f, 1.1f), A(wet, 1f));
            for (int i = M(9f * k * det); i > 0; i--) One(f._meat, p, R * 2f + dir * F(0.2f, 1.6f) + Vector3.up * F(1f, 3.4f), F(0.03f, 0.075f), F(0.7f, 1.3f), A(Lit(Flesh, p, 0.5f), 1f));
            for (int i = _tl == 0 ? 2 : 4; i > 0; i--) if (Physics.Raycast(p, (R + Vector3.down * 0.8f + dir * 0.5f).normalized, out var h, 3f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) Stain(h.point, h.normal, F(0.35f, 0.9f));
        }

        // ================================================================ güllə dünyaya dəydi
        public static void BulletWorld(Vector3 p, Vector3 n) => BulletWorld(p, n, n.y > 0.7f ? Surface.Ground : Surface.Stone, -n);

        /// <summary>Güllə divara / yerə / əşyaya dəydi: səthə görə toz, qəlpə, qığılcım, qıymıq, qırıntı. dir - güllənin istiqaməti.</summary>
        public static void BulletWorld(Vector3 p, Vector3 n, Surface s, Vector3 dir)
        {
            if (!Shot()) return;
            var f = I; float det = Detail(p); var off = Vector3.Reflect(dir, n); var o = (n + off * 0.7f).normalized; var at = p + n * 0.15f;
            switch (s)
            {
                case Surface.Metal:
                    Sparks(p, o, 24f * Mathf.Max(0.3f, det), 8.5f, 0.6f, SparkCol);
                    QuadFx.Fire.Face(Random.value < 0.4f ? QuadFx.Rays : QuadFx.Hot, p + n * 0.03f, Vector3.zero, F(0.28f, 0.44f), 0.14f, 0.09f, FireCol, 0.9f, F(0f, 360f));
                    QuadFx.Fire.Flat(QuadFx.Hot, p + n * 0.008f, n, 0.11f, 0.07f, F(0.5f, 0.9f), new Color(1f, 0.45f, 0.14f), 0.8f);            // qızmış deşik soyuyur
                    Smoke(p, n * F(0.5f, 1f) + Vector3.up * 0.2f, F(0.18f, 0.28f), F(0.7f, 1.3f), Lit(new Color(0.6f, 0.58f, 0.55f), at, 0.4f), 0.3f);
                    break;
                case Surface.Wood:
                    Splint(p, n, 11f * det, 1.15f); Smoke(p, n * F(0.8f, 1.6f), F(0.3f, 0.45f), F(0.7f, 1.2f), Lit(Timber, at, 0.4f), 0.48f); if (M(0.7f) > 0) Smoke(p, n * 0.4f + R * 0.2f, F(0.35f, 0.5f), F(1f, 1.7f), Lit(DustCol, at, 0.4f), 0.24f);
                    break;
                case Surface.Glass:
                    Shards(p, o, 9f * Mathf.Max(0.35f, det)); Sparks(p, o, 2f, 4f, 0.8f, Color.white); Smoke(p, n * 0.5f, F(0.12f, 0.2f), 0.5f, Lit(new Color(0.75f, 0.78f, 0.8f), at, 0.4f), 0.2f);
                    break;
                case Surface.Sand:
                    Puffs(p, n, 0.5f, 3f, Sand, 0.5f, at); Bits(f._clod, p, n, 9f * det, 2.2f, 0.014f, 0.034f, Lit(Sand, at, 0.4f));
                    break;
                case Surface.Soft:
                    Smoke(p, n * F(0.5f, 1f), F(0.25f, 0.4f), F(0.6f, 1.1f), Lit(DustCol, at, 0.4f), 0.34f);
                    for (int i = M(4f * det); i > 0; i--) One(f._cloth, p, (o + R * 0.8f) * F(0.8f, 2.4f), F(0.03f, 0.06f), F(0.6f, 1.3f), A(Lit(Rag, at, 0.45f), 1f));
                    break;
                case Surface.Ground:
                    // yerə dəyən güllə tozu şaquli atır
                    Smoke(p, n * F(2.2f, 3.4f) + off * 0.5f, F(0.42f, 0.6f), F(0.7f, 1.2f), Lit(DustCol, at, 0.45f), 0.55f); Puffs(p, n, 0.46f, 1.6f, DustCol, 0.42f, at);
                    Bits(f._stone, p, o, 9f * det, 3.4f, 0.022f, 0.055f, Lit(Stone, at, 0.6f)); Sparks(p, o, 3f, 5.5f, 0.6f, SparkCol);
                    break;
                default:
                    Smoke(p, o * F(1.8f, 3.0f), F(0.38f, 0.56f), F(0.6f, 1.1f), Lit(DustCol, at, 0.45f), 0.55f); Puffs(p, n, 0.44f, 1.6f, DustCol, 0.36f, at);
                    if (M(0.8f) > 0) Smoke(p + n * 0.06f, n * F(0.25f, 0.55f) + R * 0.12f, F(0.55f, 0.8f), F(1.6f, 2.8f), Lit(DustCol, at, 0.4f), 0.17f);      // divarda bir az asılı qalan toz
                    Bits(f._stone, p, o, 12f * det, 3.8f, 0.022f, 0.062f, Lit(Stone, at, 0.6f)); Sparks(p, o, 7f, 6.5f, 0.7f, SparkCol);
                    break;
            }
        }

        static void Puffs(Vector3 p, Vector3 n, float size, float count, Color c, float a, Vector3 at)
        {
            c = Lit(c, at, 0.4f); for (int i = N(count); i > 0; i--) Smoke(p + R * size * 0.18f, (n + R * 0.7f) * size * F(1.2f, 3f), size * F(0.6f, 1.1f), F(0.6f, 1.3f) * Mathf.Lerp(1f, 1.5f, size), c, a);
        }
        static void Bits(ParticleSystem ps, Vector3 p, Vector3 dir, float count, float speed, float s0, float s1, Color c)
        {
            for (int i = M(count); i > 0; i--) One(ps, p, (dir + R * 0.75f + Vector3.up * 0.25f) * F(0.4f, 1f) * speed, F(s0, s1), F(0.5f, 1.1f), A(c * F(0.75f, 1.15f), 1f));
        }
        static void Splint(Vector3 p, Vector3 n, float count, float k)
        {
            var f = I; var c = Lit(Timber, p + n * 0.15f, 0.6f);
            for (int i = M(count); i > 0; i--) One(f._wood, p + R * 0.05f * k, (n * 1.1f + R + Vector3.up * 0.5f) * F(1.1f, 3.4f), F(0.06f, 0.15f) * k, F(0.6f, 1.2f), A(c * F(0.65f, 1.15f), 1f));
        }
        static void Shards(Vector3 p, Vector3 n, float count) { var f = I; for (int i = M(count); i > 0; i--) One(f._glass, p + R * 0.06f, (n + R + Vector3.up * 0.4f) * F(0.9f, 2.8f), F(0.015f, 0.05f), F(0.6f, 1.2f), A(Lit(new Color(0.75f, 0.85f, 0.88f), p, 0.5f), 0.9f)); }

        /// <summary>Şüşə / küp qırıldı: qırıntı, parıltı, toz.</summary>
        public static void Glass(Vector3 p, Vector3 n) { Shards(p, n, 22f * Mathf.Max(0.3f, Detail(p))); Sparks(p, n, 4f, 3f, 1f, Color.white); Dust(p, n, 0.25f); }

        /// <summary>Güllə pəncərənin / səngərin taxtasından keçdi: yalnız qıymıq, az toz - arxadakı zombini örtməsin.</summary>
        public static void Planks(Vector3 p, Vector3 n)
        {
            _ = I; if (Mathf.Abs(Time.time - _plankAt) < 0.11f) return; _plankAt = Time.time;
            Splint(p, n, 6f * Detail(p), 1f); if (Random.value < 0.4f) Smoke(p, n * F(0.8f, 1.5f), F(0.16f, 0.26f), F(0.4f, 0.7f), Lit(Timber, p + n * 0.15f, 0.4f), 0.26f);
        }

        /// <summary>Taxta sınır: qıymıqlar və toz.</summary>
        public static void Splinters(Vector3 p, Vector3 n)
        {
            _ = I; Puffs(p, n, 0.42f, 3f, Timber, 0.40f, p + n * 0.15f); Splint(p, n, 20f * Mathf.Max(0.3f, Detail(p)), 1.35f);
            var c = Lit(DustCol, p, 0.4f); if (_tl > 0) Smoke(p, n * 0.4f + Vector3.up * 0.2f, 0.7f, F(1.4f, 2.2f), c, 0.2f);
        }

        /// <summary>Toz: n - səthin istiqaməti, size - buludun təxmini ölçüsü (m).</summary>
        public static void Dust(Vector3 p, Vector3 n, float size)
        {
            var f = I; Puffs(p, n, Mathf.Max(0.16f, size), Mathf.Lerp(2f, 5f, size), DustCol, 0.38f, p + n * 0.15f); Bits(f._stone, p, n, 4f * Detail(p), 2.2f, 0.012f, 0.03f, Lit(Stone, p + n * 0.15f, 0.4f));
        }

        /// <summary>Zombi yerdən çıxır: torpaq qalxır, kəsəklər ətrafa səpilir, yer boyu toz yayılır.</summary>
        public static void Dirt(Vector3 p)
        {
            var f = I; Color d = Lit(Soil, p + Vector3.up * 0.3f, 0.45f); float det = Detail(p);
            for (int i = N(4.5f); i > 0; i--) { var o = R; Smoke(p + new Vector3(o.x * 0.3f, 0.10f, o.z * 0.3f), new Vector3(o.x * 1.2f, F(0.8f, 2.8f), o.z * 1.2f), F(0.5f, 0.95f), F(0.9f, 1.9f), d, 0.48f); }
            for (int i = N(3f); i > 0; i--) { float a = Random.value * 6.28f; var v = new Vector3(Mathf.Cos(a), 0.06f, Mathf.Sin(a)); Smoke(p + v * 0.2f + Vector3.up * 0.06f, v * F(1.2f, 2.2f), F(0.4f, 0.7f), F(0.9f, 1.6f), d, 0.3f); }
            for (int i = M(26f * Mathf.Max(0.25f, det)); i > 0; i--) { var o = R; One(f._clod, p + new Vector3(o.x * 0.25f, 0.06f, o.z * 0.25f), new Vector3(o.x * 1.7f, F(2f, 5f), o.z * 1.7f), F(0.02f, 0.07f), F(0.7f, 1.2f), A(d * F(0.6f, 0.95f), 1f)); }
        }

        /// <summary>Sərt səthə zərbə: toz, qəlpə, qığılcım.</summary>
        public static void Impact(Vector3 p, Vector3 n)
        {
            Dust(p, n, 0.36f); Sparks(p, n, 20f, 7.5f, 0.8f, SparkCol); QuadFx.Fire.Face(QuadFx.Rays, p + n * 0.05f, Vector3.zero, 0.42f, 0.2f, 0.09f, FireCol, 0.8f, F(0f, 360f));
            var c = Lit(DustCol, p + n * 0.2f, 0.4f); if (M(1f) > 0) Smoke(p + n * 0.05f, n * F(0.25f, 0.6f) + R * 0.12f, F(0.35f, 0.55f), F(1.2f, 2f), c, 0.22f);
        }

        /// <summary>Gücləndirilmiş və ya möcüzə güllənin dəydiyi yer: rəngli qığılcım və kiçik şimşək (adi zərbənin üstünə).</summary>
        public static void Charge(Vector3 p, Vector3 n, Color? tint = null)
        {
            var c = tint ?? UpgCol; Sparks(p, n, 7f * Mathf.Max(0.3f, Detail(p)), 5f, 0.9f, c); var o = p + ToCam(p, 0.08f);
            QuadFx.Fire.Face(QuadFx.Glow, o, Vector3.zero, 0.35f, 0.6f, 0.14f, c, 0.45f, 0f); if (_tl > 0) QuadFx.Fire.Face(QuadFx.Arc + Random.Range(0, 2), o, Vector3.zero, 0.22f, 0.5f, 0.11f, c, 0.8f, F(0f, 360f));
        }

        // ================================================================ partlayış
        static float _blastAt = -9f;
        /// <summary>Partlayış: parıltı, zərbə halqası, od topası (sonra qara tüstü), yer boyu toz, qəlpə, közərti, yanıq ləkəsi. tint: möcüzə silahın rəngi.</summary>
        public static void Explosion(Vector3 p, float radius, Color? tint = null)
        {
            var f = I; float r = Mathf.Clamp(radius * 0.62f, 1.1f, 3.8f), d2 = DistSq(p); var hot = tint ?? FireCol; if (d2 > 110f * 110f) return;      // zərər radiusu görünən oddan böyükdür
            float det = Mathf.Clamp01(1.4f - Mathf.Sqrt(d2) / (_t.FxDist * 1.6f)); var q = QuadFx.Fire; p += Vector3.up * 0.15f;
            float w = Mathf.Clamp01((Time.time - _blastAt) / 0.55f); _blastAt = Time.time;                 // ardıcıl partlayışlar (partlayıcı güllə saniyədə 16 dəfə): üst-üstə düşən tüstü azalır
            // parıltı və zərbə dalğası
            q.Face(QuadFx.Glow, p + Vector3.up * 0.3f, Vector3.zero, r * 1.9f, r * 2.4f, 0.13f, hot, 0.55f, 0f); q.Face(QuadFx.Rays, p + Vector3.up * 0.3f, Vector3.zero, r * 0.9f, r * 1.9f, 0.10f, hot, 0.8f, F(0f, 360f));
            bool floor = Physics.Raycast(p + Vector3.up * 0.4f, Vector3.down, out var g, 2.6f, Layers.EnvMask, QueryTriggerInteraction.Ignore); var gp = floor ? g.point : p; var gn = floor ? g.normal : Vector3.up;
            q.Flat(QuadFx.Ring, gp + gn * 0.06f, gn, r * 0.4f, r * 2.7f, 0.30f, Color.Lerp(hot, Color.white, 0.3f), 0.24f);
            // od topası: bir böyük, ətrafında kiçiklər; kadrlar özü qara tüstüyə keçir
            Put(f._boom, p + Vector3.up * r * 0.20f, Vector3.up * r * 0.25f, r * Mathf.Lerp(1.0f, 1.75f, w), F(2.0f, 2.5f) * Mathf.Lerp(0.5f, 1f, w), A(hot, 0.95f), F(-20f, 20f));
            for (int i = Mathf.Min(6, M(3.4f * w)); i > 0; i--) { var d = R; d.y = Mathf.Abs(d.y) * 0.9f + 0.1f; Put(f._boom, p + d * r * 0.28f, d * r * F(0.7f, 1.4f), r * F(0.75f, 1.2f), F(1.3f, 2.2f) * Mathf.Lerp(0.6f, 1f, w), A(hot, 0.9f), F(-40f, 40f)); }
            // asılı qalan tüstü və yer boyu qaçan toz halqası
            var soot = Lit(tint.HasValue ? Color.Lerp(Soot, hot, 0.22f) : Soot, p, 0.5f); var dust = Lit(DustCol, p, 0.45f);
            for (int i = M(3f * w); i > 0; i--) { var d = R; Smoke(p + new Vector3(d.x, Mathf.Abs(d.y) + 0.4f, d.z) * r * 0.3f, d * r * 0.25f + Vector3.up * r * F(0.25f, 0.5f), r * F(0.55f, 0.85f), F(2.4f, 4.2f), soot, 0.36f); }
            int ring = M(9f * w); for (int i = 0; i < ring; i++) { float a = (i + Random.value * 0.7f) / ring * 6.283f; var d = new Vector3(Mathf.Cos(a), 0.10f, Mathf.Sin(a)); Smoke(gp + d * r * 0.15f + Vector3.up * 0.1f, d * r * F(2.4f, 3.6f), r * F(0.30f, 0.48f), F(0.9f, 1.7f), dust, 0.36f); }
            // qəlpə, qığılcım, közərti
            for (int i = M(16f * w); i > 0; i--) Ember(p + R * r * 0.25f);
            for (int i = M(36f * Mathf.Max(0.35f, det) * Mathf.Lerp(0.25f, 1f, w)); i > 0; i--) { var d = R; d.y = Mathf.Abs(d.y) + 0.2f; One(f._spark, p, d * r * F(2.2f, 5.5f), F(0.02f, 0.05f), F(0.3f, 0.9f), A(Color.Lerp(hot, Color.white, Random.value * 0.5f), 1f)); }
            var st = Lit(Stone, p, 0.4f) * 0.8f; for (int i = M(26f * det * w); i > 0; i--) { var d = R; d.y = Mathf.Abs(d.y) + 0.45f; One(i % 3 == 0 ? f._clod : f._stone, p, d * (2f + r) * F(0.8f, 1.7f), F(0.03f, 0.11f), F(0.9f, 1.6f), A(st * F(0.5f, 1f), 1f)); }
            if (floor && w > 0.5f && !tint.HasValue) { EnsureStains(); _scorchNext = (_scorchNext + 1) % ScorchPool; Lay(_scorch[_scorchNext], gp, gn, r * F(0.7f, 0.95f), 1f); }
            f.Flash(p + Vector3.up * 0.5f, Mathf.Clamp(radius * 2.5f, 4f, 17f), Color.Lerp(hot, Color.white, 0.15f), 8f, 0.28f);
        }

        /// <summary>İldırım dəydi: mavi-ağ qığılcımlar, sınıq şimşək, parıltı və işıq (zəncirvari ildırımın hər nöqtəsi).</summary>
        public static void Zap(Vector3 p, Vector3 dir)
        {
            var f = I; var hot = new Color(0.45f, 0.75f, 1f); var q = QuadFx.Fire; var o = p + ToCam(p, 0.25f);
            q.Face(QuadFx.Arc + Random.Range(0, 2), o, Vector3.zero, 0.55f, 0.95f, 0.13f, hot, 1f, F(0f, 360f)); q.Face(QuadFx.Glow, o, Vector3.zero, 0.8f, 1.3f, 0.2f, hot, 0.45f, 0f);
            if (_tl > 0) q.Face(QuadFx.Arc + Random.Range(0, 2), o + R * 0.2f, Vector3.zero, 0.4f, 0.7f, 0.2f, hot, 0.8f, F(0f, 360f));
            Sparks(p, dir * 0.4f + Vector3.up * 0.3f, 18f, 4.5f, 1.2f, hot);
            f.Flash(p, 4.5f, hot, 3.5f, 0.18f);
        }

        /// <summary>Yerdə yayılan rəngli zərbə halqası (elektrik qumbarası, Albalı dalğası).</summary>
        public static void Wave(Vector3 p, float radius, Color c)
        {
            _ = I; var q = QuadFx.Fire; float r = Mathf.Clamp(radius, 0.8f, 9f); if (Physics.Raycast(p, Vector3.down, out var h, 3f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) p = h.point;
            q.Flat(QuadFx.Ring, p + Vector3.up * 0.08f, Vector3.up, r * 0.3f, r * 2f, 0.38f, c, 0.8f); q.Flat(QuadFx.Glow, p + Vector3.up * 0.05f, Vector3.up, r * 1.2f, r * 1.9f, 0.30f, c, 0.4f);
            if (_tl > 0) q.Flat(QuadFx.Ring, p + Vector3.up * 0.5f, Vector3.up, r * 0.1f, r * 1.4f, 0.46f, c, 0.4f);
            for (int i = N(12f); i > 0; i--) { float a = Random.value * 6.28f; var d = new Vector3(Mathf.Cos(a), F(0.05f, 0.5f), Mathf.Sin(a)); Sparks(p + d * r * F(0.3f, 0.9f), d, 1f, 3.5f, 0.6f, c); }
        }

        /// <summary>Alov püskürməsi (yanan zombinin hücumu).</summary>
        public static void Flame(Vector3 p, Vector3 dir)
        {
            var f = I; var q = QuadFx.Fire;
            for (int i = 0; i < (_tl == 0 ? 1 : 2); i++) q.Along(QuadFx.Tongue + Random.Range(0, 4), p, (dir + R * 0.16f).normalized, 0.7f, F(1.5f, 2.1f), 0.6f, F(0.22f, 0.32f), FireCol, 0.9f);
            for (int i = N(3.5f); i > 0; i--) Put(f._boom, p + dir * F(0.2f, 0.9f) + R * 0.1f, (dir + R * 0.22f) * F(2.4f, 4.4f), F(0.5f, 0.9f), F(0.7f, 1.1f), A(FireCol, 0.9f), F(-60f, 60f));
            for (int i = N(6f); i > 0; i--) One(f._ember, p + dir * F(0.2f, 1f) + R * 0.15f, dir * F(1f, 3f) + R + Vector3.up, F(0.012f, 0.028f), F(0.5f, 1.1f), new Color(1f, F(0.38f, 0.66f), 0.14f, 1f));
            f.Flash(p + dir * 0.6f, 5f, new Color(1f, 0.55f, 0.2f), 3f, 0.3f);
        }

        // ================================================================ dünya hadisələri (maşınlar, qapılar, generator, küçə)
        /// <summary>Sakit ətraf effektləri üçün: nöqtə kameraya d metrdən yaxındır (Low səviyyədə məsafə qısadır).</summary>
        public static bool Near(Vector3 p, float d) { _ = I; if (_tl == 0) d *= 0.6f; return Cam != null && DistSq(p) < d * d; }

        /// <summary>Oddan qalxan qığılcım.</summary>
        public static void Ember(Vector3 p) => One(I._ember, p + new Vector3(F(-0.3f, 0.3f), 0f, F(-0.3f, 0.3f)), new Vector3(F(-0.3f, 0.5f), F(0.9f, 2.4f), F(-0.3f, 0.3f)), F(0.012f, 0.03f), F(0.9f, 2.2f), new Color(1f, F(0.38f, 0.66f), 0.14f, 1f));

        /// <summary>Qalxan rəngli zərrələr: alış, bonus, sandıq, gücləndirici.</summary>
        public static void Motes(Vector3 p, Color c, float count, float spread, float rise)
        {
            var f = I; for (int i = M(count); i > 0; i--) { var o = R; One(f._ember, p + new Vector3(o.x, o.y * 0.6f, o.z) * spread, new Vector3(o.x * 0.4f, rise * F(0.4f, 1.2f), o.z * 0.4f), F(0.014f, 0.036f), F(0.7f, 1.6f), A(Color.Lerp(c, Color.white, Random.value * 0.35f), 1f)); }
        }

        /// <summary>Uğurlu alış / götürmə: parıltı, halqa, zərrələr.</summary>
        public static void Reward(Vector3 p, Color c, float k)
        {
            if (DistSq(p) > 45f * 45f) return; var q = QuadFx.Fire; q.Face(QuadFx.Glow, p, Vector3.zero, 0.7f * k, 1.5f * k, 0.32f, c, 0.6f, 0f); q.Face(QuadFx.Ring, p, Vector3.zero, 0.2f * k, 1.6f * k, 0.36f, c, 0.55f, 0f);
            if (Random.value < 0.5f) q.Face(QuadFx.Rays, p, Vector3.zero, 0.5f * k, 1.1f * k, 0.18f, c, 0.6f, F(0f, 360f)); Motes(p, c, 20f * k, 0.35f * k, 1.4f); Sparks(p, Vector3.up * 0.5f, 10f * k, 3.4f, 1f, c);
        }

        /// <summary>Elektrik / metal qığılcımı aşağı tökülür (lampa, generator, gücləndirici, qatarın təkəri).</summary>
        public static void Shower(Vector3 p, Vector3 dir, float count, float speed, Color c)
        {
            Sparks(p, dir, count, speed, 0.55f, c); QuadFx.Fire.Face(QuadFx.Hot, p, Vector3.zero, 0.22f, 0.10f, 0.08f, c, 0.8f, F(0f, 360f));
        }

        /// <summary>İşləyən mühərrikin tüstüsü.</summary>
        public static void Exhaust(Vector3 p, Vector3 dir, float size, float a) => Smoke(p, dir * F(0.8f, 1.4f) + R * 0.15f, size * F(0.8f, 1.2f), F(1.2f, 2.2f), Lit(Soot * 1.2f, p, 0.5f), a);
        /// <summary>Buxar: quyu qapağı, hamamın günbəzi, qatar.</summary>
        public static void Steam(Vector3 p, float size, float rise, float a) => Smoke(p + new Vector3(F(-0.2f, 0.2f), 0f, F(-0.2f, 0.2f)) * size, new Vector3(F(-0.1f, 0.2f), rise * F(0.8f, 1.3f), F(-0.1f, 0.1f)), size * F(0.8f, 1.25f), F(2.2f, 3.8f), Lit(new Color(0.72f, 0.74f, 0.77f), p + Vector3.up, 0.35f), a);
        /// <summary>Ayaq altından qalxan toz: tullanıb enmə, qaçış. k 0.3 - addım, 1 - ağır enmə.</summary>
        public static void Step(Vector3 p, float k)
        {
            _ = I; var c = Lit(DustCol, p + Vector3.up * 0.2f, 0.4f); int n = N(k > 0.6f ? 6f * k : 1f); for (int i = 0; i < n; i++) { float a = (i + Random.value) / n * 6.283f; var d = new Vector3(Mathf.Cos(a), 0.12f, Mathf.Sin(a)); Smoke(p + d * 0.22f * k + Vector3.up * 0.05f, d * F(0.7f, 1.5f) * k, F(0.22f, 0.4f) * Mathf.Lerp(0.8f, 1.2f, k), F(0.6f, 1.2f), c, 0.12f + 0.2f * k); }
        }
        /// <summary>Uçan qumbaranın / parçanın arxasınca iz.</summary>
        public static void Trail(Vector3 p, float size, float a) => Smoke(p, R * 0.1f, size, F(0.4f, 0.9f), Lit(new Color(0.6f, 0.58f, 0.55f), p, 0.4f), a);
        /// <summary>Yer boyu sürünən iri toz (raund dəyişəndə külək).</summary>
        public static void Gust(Vector3 p, Vector3 v, float size, float a) => Smoke(p, v * 2f, size, F(2.5f, 4f), Lit(DustCol, p + Vector3.up * 0.5f, 0.35f), a);

        /// <summary>Dağıntı açıldı: qutu boyunca toz, qıymıq, daş, yerə tökülən qəlpə.</summary>
        public static void Collapse(Bounds b)
        {
            var f = I; if (DistSq(b.center) > 50f * 50f) return; var e = b.extents; var c = Lit(DustCol, b.center, 0.4f); var st = Lit(Stone, b.center, 0.4f); float area = Mathf.Clamp(e.x + e.z, 0.8f, 5f);
            Vector3 P() => b.center + new Vector3(F(-e.x, e.x), F(-e.y, e.y), F(-e.z, e.z));
            for (int i = N(5f * area); i > 0; i--) Smoke(P(), R * 1.2f + Vector3.up * F(-0.4f, 0.8f), F(0.7f, 1.3f), F(1.4f, 2.8f), c, 0.38f);
            for (int i = N(3f * area); i > 0; i--) { var o = P(); o.y = b.min.y + 0.12f; var d = R; d.y = 0.05f; Smoke(o, d.normalized * F(1.2f, 2.4f), F(0.5f, 0.9f), F(1.2f, 2.2f), c, 0.32f); }
            for (int i = M(16f * area); i > 0; i--) One(f._wood, P(), R * 2f + Vector3.up * F(0.4f, 2.4f), F(0.06f, 0.18f), F(0.8f, 1.5f), A(Lit(Timber, b.center, 0.45f) * F(0.6f, 1.1f), 1f));
            for (int i = M(14f * area); i > 0; i--) One(f._stone, P(), R * 1.8f + Vector3.up * F(0.4f, 2.2f), F(0.03f, 0.09f), F(0.8f, 1.5f), A(st * F(0.6f, 1.1f), 1f));
        }

        // ---- bonus: yeri yaranan anda yadda qalır, götürüləndə həmin yerdə parıldayır (Pickup-a toxunmadan)
        static readonly Vector3[] _powerAt = new Vector3[System.Enum.GetValues(typeof(PowerUpKind)).Length];
        static void OnPowerSpawn(PowerUpKind k, Vector3 p) { int i = (int)k; if (i < _powerAt.Length) _powerAt[i] = p + Vector3.up * 0.7f; Reward(p + Vector3.up * 0.7f, PowerColor(k), 0.8f); }
        static void OnPowerGrab(PowerUpKind k, ulong by) { int i = (int)k; if (i >= _powerAt.Length || _powerAt[i] == Vector3.zero) return; Reward(_powerAt[i], PowerColor(k), 1.35f); _powerAt[i] = Vector3.zero; }
        static Color PowerColor(PowerUpKind k) => (int)k < PowerUps.Colors.Length ? PowerUps.Colors[(int)k] : new Color(0.4f, 1f, 0.5f);

        /// <summary>Yüklənmə pərdəsi altında: teksturalar, materiallar, hovuzlar və səth xəritəsi hazır olsun ki, ilk atəş donmasın (ShaderWarmup).</summary>
        public static void Warm(Vector3 p)
        {
            var f = I; EnsureStains(); SurfaceMap.Build(); var faint = new Color(1f, 1f, 1f, 0.02f);
            for (int i = 0; i < f._capN; i++) One(f._caps[i].Ps, p, Vector3.up * 0.01f, 0.03f, 0.6f, faint);
            QuadFx.Fire.Face(QuadFx.Glow, p, Vector3.zero, 0.03f, 0.03f, 0.3f, Color.white, 0.02f, 0f); QuadFx.Blood.Splash(false, p, Vector3.up, Vector3.zero, 0.03f, 0.03f, 0.3f, Color.white, 0.02f);
        }

        // ================================================================ işıqlar: partlayış (hər səviyyədə bir dənə), atəş (High/Ultra)
        Light _flash, _shot; float _flashT, _flashLife = 1f, _flashPower, _shotT, _shotLife = 1f, _shotPower; bool _shotMine;

        void Flash(Vector3 p, float range, Color c, float power, float life)
        {
            _flash.transform.position = p; _flash.range = range; _flash.color = c; _flash.intensity = power; _flash.enabled = true; _flashT = Time.time; _flashLife = life; _flashPower = power; enabled = true;
        }
        void Shine(Vector3 p, float range, Color c, float power, float life, bool mine)
        {
            _shot.transform.position = p; _shot.range = range; _shot.color = c; _shot.intensity = power; _shot.enabled = true; _shotT = Time.time; _shotLife = life; _shotPower = power; _shotMine = mine; enabled = true;
        }

        void Update()
        {
            bool a = Fade(_flash, _flashT, _flashLife, _flashPower), b = Fade(_shot, _shotT, _shotLife, _shotPower);
            if (!a && !b) enabled = false;
        }
        /// <summary>Yandığı kadrda tam parlaq qalır, sonra vaxta görə sönür (kadr tezliyindən asılı deyil).</summary>
        static bool Fade(Light l, float from, float life, float power)
        {
            if (!l.enabled) return false;
            float k = 1f - (Time.time - from) / life; if (k <= 0f || k > 1f) { l.enabled = false; return false; }
            l.intensity = power * k * k; return true;
        }
    }
}
