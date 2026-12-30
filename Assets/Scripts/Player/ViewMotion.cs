// Karantin Azərbaycan - birinci şəxs hərəkətləri (yalnız yerli oyunçunun gördüyü): yeriş, qaçış, geri təpmə, nişana keçid, silahı
// çıxarma/qoyma, bıçaq, qumbara, mina, balta. Hamısı koddur: hərəkətin yolu açar nöqtələrdən keçən hamar əyridir (Track), atəş, addım və
// zərbələr yaylara (Spring) təkan verir - ona görə heç nə düz xətlə getmir və bir anda dayanmır.
// Sinif NetworkBehaviour-dan asılı deyil: WeaponSystem.View doldurur, ShotCapture və tools/anim (Unity-siz səhnə) da eyni kodu işlədir.
// Oxlar: pivot = kamera (x sağ, y yuxarı, z irəli, metr). Əl çərçivəsi: Y - baş barmaq tərəfi (tiyə, baltanın sapı), Z - barmaqlar, sağ
// əldə ovuc -X-ə, solda +X-ə baxır.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.Player
{
    /// <summary>Sönən yay. Hesab gizli Eyler üsulu ilədir: 15 kadr/san-də də partlamır.</summary>
    public struct Spring
    {
        public Vector3 X, V;
        /// <param name="w">tezlik (rad/s)</param><param name="z">sönmə (1 = titrəmir)</param>
        public Vector3 Step(float dt, Vector3 to, float w, float z)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt(dt / 0.017f), 1, 6); float h = dt / n, k = 1f / (1f + 2f * z * w * h + w * w * h * h);
            for (int i = 0; i < n; i++) { V = (V + (to - X) * (w * w * h)) * k; X += V * h; }
            return X;
        }
        /// <summary>Təkan: yay təxminən bu qədər uzanıb qayıdacaq (yarısı dərhal görünür - aşağı kadr sürətində atəş "itməsin").</summary>
        public void Kick(Vector3 peak, float w) { X += peak * 0.4f; V += peak * (w * 1.1f); }
    }

    /// <summary>Açar nöqtələrdən keçən hamar yol: yer + istiqamət (y və z oxları ilə verilir).</summary>
    public sealed class Track
    {
        readonly float[] _t; readonly float[,] _v, _m;                 // 7 ədəd: yer (3) + kvaternion (4)
        public float End => _t[_t.Length - 1];

        /// <summary>hold - hərəkət bu nöqtədə dayanır (zərbə, tutma).</summary>
        public Track(params (float t, Vector3 p, Vector3 y, Vector3 z, bool hold)[] k) : this(0f, k) { }
        /// <param name="tilt">əşya əldə bu qədər irəli əyilib (bıçaq): y - tiyənin, z - ağzının istiqaməti, əl ona görə dönür</param>
        public Track(float tilt, params (float t, Vector3 p, Vector3 y, Vector3 z, bool hold)[] k)
        {
            int n = k.Length; _t = new float[n]; _v = new float[n, 7]; _m = new float[n, 7]; var last = Quaternion.identity;
            for (int i = 0; i < n; i++)
            {
                var y = k[i].y.normalized; var z = (k[i].z - y * Vector3.Dot(k[i].z, y)).normalized; var q = Quaternion.LookRotation(z, y) * Quaternion.Euler(-tilt, 0f, 0f);
                if (i > 0 && q.x * last.x + q.y * last.y + q.z * last.z + q.w * last.w < 0f) { q.x = -q.x; q.y = -q.y; q.z = -q.z; q.w = -q.w; }
                last = q; _t[i] = k[i].t; var p = k[i].p;
                _v[i, 0] = p.x; _v[i, 1] = p.y; _v[i, 2] = p.z; _v[i, 3] = q.x; _v[i, 4] = q.y; _v[i, 5] = q.z; _v[i, 6] = q.w;
            }
            for (int i = 0; i < n; i++)
                for (int c = 0; c < 7 && !k[i].hold; c++)
                {
                    float a = i > 0 ? (_v[i, c] - _v[i - 1, c]) / (_t[i] - _t[i - 1]) : 0f, b = i < n - 1 ? (_v[i + 1, c] - _v[i, c]) / (_t[i + 1] - _t[i]) : 0f;
                    _m[i, c] = i == 0 ? b : i == n - 1 ? a : (a * (_t[i + 1] - _t[i]) + b * (_t[i] - _t[i - 1])) / (_t[i + 1] - _t[i - 1]);
                }
        }

        static readonly float[] R = new float[7];
        public void Eval(float t, out Vector3 p, out Quaternion q)
        {
            int n = _t.Length, i = 0; while (i < n - 2 && t > _t[i + 1]) i++;
            float h = _t[i + 1] - _t[i], u = Mathf.Clamp01((t - _t[i]) / h), u2 = u * u, u3 = u2 * u;
            float a = 2f * u3 - 3f * u2 + 1f, b = (u3 - 2f * u2 + u) * h, c = 3f * u2 - 2f * u3, d = (u3 - u2) * h;
            for (int k = 0; k < 7; k++) R[k] = a * _v[i, k] + b * _m[i, k] + c * _v[i + 1, k] + d * _m[i + 1, k];
            p = new Vector3(R[0], R[1], R[2]);
            float s = 1f / Mathf.Max(1e-5f, Mathf.Sqrt(R[3] * R[3] + R[4] * R[4] + R[5] * R[5] + R[6] * R[6]));
            q = new Quaternion(R[3] * s, R[4] * s, R[5] * s, R[6] * s);
        }
    }

    public sealed partial class ViewMotion
    {
        // ================================================================ giriş (WeaponSystem.View hər kadr doldurur)
        public struct Input
        {
            public float Dt, Ads, Move, Step;                     // Step: kameranın addım fazası (eyni addımla yırğalanırlar)
            public bool Sprint, Lower;                            // Lower: silah görünməsin (diriltmə, maneə aşma, qalxan, içki)
            public Vector3 Vel; public Vector2 Look;              // kamera oxlarında sürət (m/s), baxışın dönmə sürəti (dərəcə/s)
            public float Land;                                    // yerə enmə əyilməsi (m, mənfi)
            public float Stow; public bool Drawing;               // silah dəyişmə: 1 = tam enib; Drawing - yenisi qalxır
            public float Reload, ReloadAdd, Seg; public bool Empty; public int Clip;
        }

        readonly Transform _pivot;
        WeaponDef _d; Transform _view, _viewL, _gripR, _gripL; FpArms _arms; WeaponRig _rig; GripStyle _styleL; bool _pistol;
        Vector3 _hip, _ads, _adsC, _gripLocal; Quaternion _adsRot;
        Spring _p, _r, _pl, _rl, _sway, _lean, _leanR;            // geri təpmə və zərbələr (sağ, sol silah), baxış ətaləti, bədən ətaləti
        float _time, _sprint, _reloading, _lower, _adsWas, _adsArc; bool _adsIn, _wasReload;
        Vector3 _rigP, _gapP; Quaternion _rigQ = Quaternion.identity, _gapQ = Quaternion.identity;
        // sərbəst əllər: çərçivə (dönmə) və içində hədəf nöqtə
        readonly Transform _fr, _fl, _hr, _hl;
        public Transform HandR => _fr; public Transform HandL => _fl;

        public ViewMotion(Transform pivot)
        {
            _pivot = pivot;
            Transform N(string n, Transform p) { var t = new GameObject(n).transform; t.SetParent(p, false); return t; }
            _fr = N("HandFrameR", pivot); _hr = N("Goal", _fr); _fl = N("HandFrameL", pivot); _hl = N("Goal", _fl);
        }

        /// <summary>Yeni silah: modeli, tutacaqları və skeleti.</summary>
        public void Bind(WeaponDef d, Transform view, Transform viewL, FpArms arms, WeaponRig rig, Transform gripR, Transform gripL, GripStyle styleL)
        {
            _d = d; _view = view; _viewL = viewL; _arms = arms; _rig = rig; _gripR = gripR; _gripL = gripL; _styleL = styleL;
            if (rig != null) rig.RestStyle = styleL;
            _rigP = _gapP = Vector3.zero; _rigQ = _gapQ = Quaternion.identity; _wasReload = false;
            _pistol = WeaponRig.Short(d); _gripLocal = gripR != null ? gripR.localPosition : new Vector3(0f, -0.02f, -0.05f);
            if (viewL != null) { _hip = new Vector3(0.14f, -0.128f, 0.44f); _ads = new Vector3(0.10f, -0.105f, 0.40f); _adsRot = Quaternion.identity; _adsC = _ads; }      // qoşa tapança mərkəzə gəlmir
            else { _hip = WeaponRig.Hip(d); WeaponRig.Ads(d, out _ads, out _adsRot); _adsC = new Vector3(0f, 0f, WeaponRig.SightOf(d).Dist); }
        }

        // ================================================================ təkanlar
        const float KickW = 23f, KickZ = 0.52f;
        // geri (m), yuxarı (m), lülə qalxır (dərəcə), yana burulma (dərəcə)
        static readonly Vector4[] Recoil =
        {
            new Vector4(0.024f, 0.004f, 7.5f, 2.2f),       // tapança
            new Vector4(0.026f, 0.002f, 2.6f, 1.8f),       // tüfəng
            new Vector4(0.017f, 0.001f, 1.7f, 1.5f),       // pulemyot-tapança
            new Vector4(0.075f, 0.010f, 8.5f, 3.2f),       // ov tüfəngi
            new Vector4(0.028f, 0.002f, 2.1f, 2.4f),       // pulemyot
            new Vector4(0.090f, 0.012f, 9.0f, 2.6f),       // snayper
            new Vector4(0.080f, 0.006f, 6.0f, 2.0f),       // qumbaraatan
            new Vector4(0.032f, 0.003f, 4.0f, 1.6f),       // möcüzə silah
        };

        /// <summary>Atəş: silah çiyinə təpilir, lülə qalxır və yayla yerinə qayıdır. Nişanda nişangah xətti az pozulur.</summary>
        public void Fired(bool left)
        {
            if (_d == null) return;
            var k = Recoil[(int)_d.Class]; if (_d.Key == "beshatan" || _d.Key == "hakim") k *= 1.6f;
            float ab = Smooth(_adsWas), side = Random.Range(-1f, 1f);
            var p = new Vector3(side * 0.0025f, k.y, -k.x) * Mathf.Lerp(1f, 0.6f, ab);
            var r = new Vector3(-k.z * Mathf.Lerp(1f, 0.2f, ab), side * 0.9f * Mathf.Lerp(1f, 0.25f, ab), (side > 0f ? -1f : 1f) * k.w * Random.Range(0.5f, 1f) * Mathf.Lerp(1f, 0.55f, ab));
            if (left) { _pl.Kick(p, KickW); _rl.Kick(r, KickW); } else { _p.Kick(p, KickW); _r.Kick(r, KickW); }
        }

        /// <summary>Toxunma: daraq oturdu, sürgü çırpıldı, balta ələ qayıtdı.</summary>
        public void Jolt(Vector3 pos, Vector3 euler) { _p.Kick(pos, KickW); _r.Kick(euler, KickW); }

        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        static float E(float t, float a, float b) => Smooth((t - a) / Mathf.Max(1e-4f, b - a));

        // ================================================================ hər kadr
        public void Tick(in Input i)
        {
            float dt = Mathf.Min(i.Dt, 0.1f); if (_view == null || _d == null) return;
            _time += dt;
            TickAct(dt);
            _sprint = Mathf.MoveTowards(_sprint, i.Sprint && Act == ViewAct.None ? 1f : 0f, dt * (i.Sprint ? 4.2f : 6f));
            _lower = Mathf.MoveTowards(_lower, i.Lower ? 1f : 0f, dt * 5.5f);
            float ab = Smooth(i.Ads), sb = Smooth(_sprint), calm = 1f - 0.88f * ab, move = i.Move * (1f - sb);
            _reloading = Mathf.MoveTowards(_reloading, i.Reload >= 0f ? 1f : 0f, dt * 5f); sb *= 1f - 0.7f * Smooth(_reloading);      // qaçarkən doldurma: silah görünən yerdə qalır

            // 1) nişana keçid: düz xətt yox, silah azca enib çiyinə oturur; çatanda yüngül təkan
            if (i.Ads > _adsWas) _adsIn = true; else if (i.Ads < _adsWas) _adsIn = false;
            if (i.Ads >= 1f && _adsWas < 1f) Jolt(new Vector3(0f, -0.0012f, -0.0035f), new Vector3(-0.25f, 0f, 0.4f));
            _adsWas = i.Ads; _adsArc = Mathf.Sin(Mathf.Clamp01(i.Ads) * Mathf.PI);
            var pos = Vector3.Lerp(_hip, _ads, ab) + new Vector3(0f, -0.012f, _adsIn ? -0.022f : 0.004f) * _adsArc;
            var rot = Quaternion.Slerp(Quaternion.identity, _adsRot, ab);
            var c = Vector3.Lerp(pos + rot * _gripLocal, _adsC, ab);                             // fırlanma mərkəzi: beldə biləkdir, nişanda nişangah
            var e = new Vector3(1.5f, 0f, _adsIn ? -5.5f : -3f) * _adsArc; var d = Vector3.zero;

            // 2) nəfəs: heç vaxt donuq dayanmır
            float br = Mathf.Sin(_time * 1.55f);
            e += new Vector3(0.32f * br, 0.22f * Mathf.Sin(_time * 0.83f), 0.35f * Mathf.Sin(_time * 0.61f + 1f)) * calm; d.y += 0.0016f * br * calm;

            // 3) yeriş: hər addımda silah azca enir, ağırlıq ayaqdan ayağa keçir
            float s1 = Mathf.Sin(i.Step - 0.35f), s2 = Mathf.Cos(2f * i.Step - 0.6f);
            d += new Vector3(0.0085f * s1, 0.0050f * s2, 0.0030f * s2) * (move * calm);
            e += new Vector3(-0.75f * s2, 1.0f * s1, -1.5f * s1) * (move * calm);

            // 4) bədənin ətaləti: tərpənəndə silah geri qalır, yana gedəndə əyilir, düşəndə qalxır
            var v = i.Vel; var lag = new Vector3(Mathf.Clamp(-v.x * 0.0022f, -0.014f, 0.014f), Mathf.Clamp(-v.y * 0.0045f, -0.02f, 0.03f), Mathf.Clamp(-v.z * 0.0024f, -0.016f, 0.012f)) * calm;
            d += _lean.Step(dt, lag, 10f, 0.6f);
            e += _leanR.Step(dt, new Vector3(Mathf.Clamp(v.y * 0.7f, -6f, 4f), 0f, Mathf.Clamp(-v.x * 0.75f, -4f, 4f)) * calm, 10f, 0.55f);
            d.y += i.Land * 0.35f; e.x -= i.Land * 45f * calm;

            // 5) baxış ətaləti: dönəndə lülə geri qalır, dayananda azca keçib qayıdır
            var sw = new Vector3(Mathf.Clamp(i.Look.y * 0.020f, -4.5f, 4.5f), Mathf.Clamp(-i.Look.x * 0.020f, -4.5f, 4.5f), 0f) * calm; sw.z = sw.y * 0.6f;
            sw = _sway.Step(dt, sw, 15f, 0.62f); e += sw; d += new Vector3(sw.y * 0.0022f, sw.x * 0.0018f, 0f);

            // 6) qaçış: silah sinəyə çəkilir, lülə yana baxır; qollar addımla işləyir
            var se = Vector3.zero;
            if (sb > 0f)
            {
                float a = Mathf.Sin(i.Step), b = Mathf.Cos(2f * i.Step - 0.4f), run = sb * Mathf.Max(0.35f, i.Move);
                var sp = _pistol ? new Vector3(0.030f, -0.020f, -0.030f) : new Vector3(-0.050f, 0.002f, -0.035f);
                se = (_pistol ? new Vector3(-10f, -22f, 16f) : new Vector3(-7f, -40f, 12f)) * sb;
                d += sp * sb + new Vector3(0.020f * a, 0.011f * b, 0.010f * (_pistol ? a : b)) * run;
                se += new Vector3(-3.2f * b, 4.6f * a, -5.2f * a) * run;
            }

            // 7) atəş və zərbələr
            var kp = _p.Step(dt, Vector3.zero, KickW, KickZ); var kr = _r.Step(dt, Vector3.zero, KickW, KickZ);

            // 8) doldurma, silah dəyişmə, əl işi
            if (_rig != null)
            {
                _rig.Tick(dt, i.Reload, i.ReloadAdd, i.Empty, i.Clip, i.Seg);
                if (_rig.TakeJolt(out var jp, out var jr)) Jolt(jp, jr);
                // doldurma kəsiləndə (bıçaq, qaçış, silah dəyişmə) silah bir kadrda yerinə tullanmır: qalan məsafə 0.2 s-də sönür
                bool now = i.Reload >= 0f; if (_wasReload && !now) { _gapP = _rigP - _rig.PosOffset; _gapQ = Quaternion.Inverse(_rig.RotOffset) * _rigQ; }
                _wasReload = now; float fade = 1f - Mathf.Exp(-dt * 15f); _gapP = Vector3.Lerp(_gapP, Vector3.zero, fade); _gapQ = Quaternion.Slerp(_gapQ, Quaternion.identity, fade);
                _rigP = _rig.PosOffset + _gapP; _rigQ = _rig.RotOffset * _gapQ;
            }
            else if (i.Reload >= 0f) { float s = Mathf.Sin(i.Reload * Mathf.PI); d += new Vector3(0f, -0.2f * s, -0.03f * s); se.x += 25f * s; }
            var stowE = Vector3.zero; var stowP = Vector3.zero;
            if (i.Stow != 0f)
            {
                // köhnəsi lüləsi aşağı enir, yenisi yandan qalxıb yerini azca keçir və oturur (Stow özü sıçrayışlıdır)
                float s = i.Stow;
                stowP = (i.Drawing ? new Vector3(0.05f, -0.30f, -0.05f) : new Vector3(0.03f, -0.30f, -0.07f)) * s;
                stowE = (i.Drawing ? new Vector3(26f, 24f, -34f) : new Vector3(34f, -10f, 16f)) * s;
            }
            float low = Mathf.Max(Smooth(_lower), Down);
            stowP += new Vector3(0.05f, -0.36f, -0.10f) * low + GunP; stowE += new Vector3(30f, -12f, 14f) * low + GunE;

            Pose(_view, pos, rot, c, d + kp + stowP, e + kr, se + stowE, _rigP, _rigQ);
            if (_viewL != null)
            {
                // sol tapança: sağın güzgü yerində, öz geri təpməsi ilə
                var lp = _pl.Step(dt, Vector3.zero, KickW, KickZ); var lr = _rl.Step(dt, Vector3.zero, KickW, KickZ); var x = d + stowP; x.x = -x.x;
                x += lp; x.y -= 0.42f * LeftDown; var es = se + stowE; es.y = -es.y; es.z = -es.z;
                Pose(_viewL, new Vector3(-pos.x, pos.y, pos.z), rot, new Vector3(-c.x, c.y, c.z), x, e + lr, es, Vector3.zero, Quaternion.identity);
            }
            SolveHands(i, sb);
        }

        static void Pose(Transform t, Vector3 pos, Quaternion rot, Vector3 c, Vector3 d, Vector3 e, Vector3 big, Vector3 rigP, Quaternion rigQ)
        {
            var q = Quaternion.Euler(big) * Quaternion.Euler(e);
            t.localPosition = c + q * (pos - c) + d + rigP; t.localRotation = q * rot * rigQ;
        }
    }
}
