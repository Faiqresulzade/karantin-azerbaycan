// Karantin Azərbaycan - əl işləri: bıçaq (sol əl çalır, sağ əl silahı saxlayır), kastet, qumbara (halqa çəkilir, qol arxaya gedir, atılır),
// Semtex / sirena / EMP, mina, Zaman Bombası, balta. Yollar Track-dır; oyun məntiqi (zərbənin, atışın anı) aşağıdakı sabitlərdən götürür.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public enum ViewAct : byte { None, Slash, Chop, Stab, Punch, Frag, Toss, Place, Axe }

    public sealed partial class ViewMotion
    {
        // ================================================================ vaxtlar (san) - WeaponSystem də bunları işlədir
        /// <summary>Bıçaq: düymədən zərbənin dəydiyi ana, hərəkətin tam müddəti.</summary>
        public const float KnifeHit = 0.11f, KnifeTime = 0.52f;
        /// <summary>Qumbara: silah enir, halqa çəkilir - bundan əvvəl atılmır. Buraxandan əldən çıxana qədər, sonra silah qalxır.</summary>
        public const float FragReady = 0.36f, ThrowOut = 0.15f, ThrowEnd = 0.48f;
        public const float TossReady = 0.15f;
        /// <summary>Mina və Zaman Bombası: yerə qoyulduğu an, hərəkətin sonu.</summary>
        public const float PlaceOut = 0.34f, PlaceEnd = 0.68f;

        /// <summary>Silah dəyişmə: köhnəsi enir, yenisi qalxır.</summary>
        public const float HolsterTime = 0.16f, DrawTime = 0.36f;
        /// <summary>Yeni silah qalxmağa başlayandan nə vaxt atəş aça bilər.</summary>
        public const float DrawReady = 0.30f;
        /// <summary>Dəyişmənin gedişi (san) -> Stow: enmə sürətlənir, qalxma yerini azca keçib qayıdır.</summary>
        public static float StowAt(float s)
        {
            if (s < HolsterTime) { float k = Mathf.Clamp01(s / HolsterTime); return k * k; }
            float u = Mathf.Clamp01((s - HolsterTime) / DrawTime) - 1f; return -(2.1f * u * u * u + 1.1f * u * u);
        }

        // əşyaların əl çərçivəsində yeri: bıçağın dəstəyi, qumbaranın gövdəsi, kastetin halqaları ovucdadır
        public static readonly Vector3 KastetAt = new Vector3(0f, 0f, 0.035f);
        public const float KnifeTilt = 32f;
        public static readonly Quaternion KnifeRot = Quaternion.Euler(KnifeTilt - 90f, 0f, 0f), FragRot = Quaternion.Euler(0f, 150f, 0f) * Quaternion.Euler(180f, 0f, 0f), KastetRot = Quaternion.LookRotation(Vector3.up, Vector3.right);
        /// <summary>Weapons/Equip/frag prefabı başıaşağıdır və mərkəzi 5.75 sm-dədir (AssetPipeline.AutoOrient): burada düzəlir.</summary>
        public static readonly Vector3 FragAt = new Vector3(-0.030f, -0.050f, 0.004f) - FragRot * new Vector3(0f, 0.0575f, 0.0047f);
        public static readonly Vector3 KnifeAt = KnifeRot * new Vector3(0f, 0f, 0.100f);

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // ---------------------------------------------------------------- sol əl: soldan sağa kəsmə (ovuc yuxarı), sağdan sola aşağı, irəli sancma, yumruq
        static readonly Track SlashL = new Track(KnifeTilt,
            (0.00f, V(-0.25f, -0.32f, 0.24f), V(-0.45f, 0.70f, 0.50f), V(0.75f, 0.30f, 0.55f), false), (0.065f, V(-0.265f, -0.085f, 0.33f), V(-0.72f, 0.66f, 0.10f), V(0.45f, 0.35f, 0.80f), true),
            (0.11f, V(-0.075f, -0.075f, 0.45f), V(-0.12f, 0.72f, 0.68f), V(1f, 0.05f, 0.15f), false), (0.155f, V(0.12f, -0.125f, 0.45f), V(0.72f, 0.36f, 0.58f), V(0.65f, -0.30f, -0.60f), false),
            (0.24f, V(0.19f, -0.20f, 0.38f), V(0.97f, 0.02f, 0.24f), V(0.20f, -0.45f, -0.85f), true), (0.37f, V(0.02f, -0.44f, 0.28f), V(0.60f, 0.10f, 0.75f), V(0.60f, -0.60f, -0.40f), false));
        static readonly Track ChopL = new Track(KnifeTilt,
            (0.00f, V(-0.10f, -0.36f, 0.26f), V(0.35f, 0.85f, 0.40f), V(-0.40f, 0.30f, 0.80f), false), (0.07f, V(0.105f, -0.005f, 0.38f), V(0.62f, 0.78f, 0.05f), V(-0.45f, 0.30f, 0.80f), true),
            (0.115f, V(-0.05f, -0.055f, 0.48f), V(-0.10f, 0.66f, 0.74f), V(-0.95f, -0.30f, 0.15f), false), (0.16f, V(-0.22f, -0.16f, 0.44f), V(-0.76f, 0.22f, 0.60f), V(-0.60f, -0.55f, -0.55f), false),
            (0.25f, V(-0.27f, -0.23f, 0.37f), V(-0.95f, -0.10f, 0.28f), V(-0.20f, -0.65f, -0.70f), true), (0.37f, V(-0.24f, -0.46f, 0.27f), V(-0.60f, 0.10f, 0.75f), V(-0.40f, -0.80f, 0f), false));
        static readonly Track StabL = new Track(KnifeTilt,
            (0.00f, V(-0.20f, -0.36f, 0.22f), V(-0.05f, 0.65f, 0.75f), V(0.15f, -0.80f, 0.55f), false), (0.065f, V(-0.20f, -0.205f, 0.24f), V(0.12f, 0.42f, 0.90f), V(0.20f, -0.90f, 0.40f), true),
            (0.115f, V(-0.045f, -0.085f, 0.56f), V(0.16f, 0.24f, 0.96f), V(0.45f, -0.85f, 0.20f), true), (0.19f, V(-0.035f, -0.095f, 0.55f), V(0.24f, 0.16f, 0.96f), V(0.75f, -0.62f, 0f), true),
            (0.27f, V(-0.13f, -0.20f, 0.38f), V(0.02f, 0.52f, 0.85f), V(0.20f, -0.90f, 0.40f), false), (0.37f, V(-0.20f, -0.45f, 0.26f), V(-0.05f, 0.65f, 0.75f), V(0.15f, -0.80f, 0.55f), false));
        static readonly Track PunchL = new Track(
            (0.00f, V(-0.24f, -0.34f, 0.16f), V(0.10f, 1f, 0f), V(0.10f, 0f, 1f), false), (0.065f, V(-0.26f, -0.17f, 0.18f), V(0.15f, 1f, -0.10f), V(0.20f, 0.15f, 1f), true),
            (0.115f, V(-0.030f, -0.055f, 0.56f), V(0.90f, 0.10f, -0.35f), V(0.30f, 0.38f, 0.88f), true), (0.18f, V(-0.035f, -0.068f, 0.53f), V(0.90f, 0.10f, -0.35f), V(0.30f, 0.34f, 0.88f), true),
            (0.27f, V(-0.16f, -0.19f, 0.36f), V(0.60f, 0.80f, -0.2f), V(0.25f, 0.30f, 0.9f), false), (0.37f, V(-0.24f, -0.44f, 0.24f), V(0.10f, 1f, 0f), V(0.10f, 0.10f, 1f), false));

        // ---------------------------------------------------------------- sağ əl: qumbarı qaldırma, atış; sol əl: halqa, tarazlıq
        static readonly Vector3 HoldP = V(0.105f, -0.105f, 0.36f), HoldY = V(-0.22f, 1f, -0.05f), HoldZ = V(-0.55f, 0.05f, 0.85f);
        static readonly Track RaiseR = new Track((0.00f, V(0.17f, -0.46f, 0.24f), V(-0.10f, 0.80f, 0.60f), V(-0.35f, -0.20f, 0.90f), false), (0.17f, HoldP, HoldY, HoldZ, true), (0.24f, V(0.125f, -0.112f, 0.35f), V(-0.12f, 1f, -0.08f), HoldZ, true), (0.36f, HoldP, HoldY, HoldZ, true));
        static readonly Track ThrowR = new Track(
            (0.00f, HoldP, HoldY, HoldZ, true), (0.075f, V(0.235f, 0.015f, 0.19f), V(0.12f, 0.75f, -0.65f), V(-0.35f, 0.60f, 0.72f), true), (0.15f, V(0.055f, 0.070f, 0.57f), V(-0.12f, 0.75f, 0.66f), V(-0.25f, -0.55f, 0.80f), false),
            (0.24f, V(-0.13f, -0.15f, 0.54f), V(-0.45f, 0.45f, 0.78f), V(-0.30f, -0.88f, 0.35f), false), (0.35f, V(-0.12f, -0.46f, 0.32f), V(-0.40f, 0.70f, 0.60f), V(-0.20f, -0.75f, 0.60f), false));
        static readonly Track PinL = new Track(      // halqaya nisbətən (son nöqtə - kadrdan kənar)
            (0.00f, V(-0.26f, -0.34f, -0.06f), V(-0.30f, 1f, 0f), V(0.75f, 0.50f, 0.45f), false), (0.17f, Vector3.zero, V(-0.12f, 1f, 0.10f), V(0.95f, 0.10f, 0.28f), true), (0.21f, V(-0.003f, 0.002f, 0f), V(-0.12f, 1f, 0.10f), V(0.95f, 0.10f, 0.28f), true),
            (0.28f, V(-0.135f, 0.012f, -0.02f), V(-0.45f, 1f, 0.10f), V(0.90f, 0.35f, 0.28f), false), (0.41f, V(-0.34f, -0.33f, -0.08f), V(-0.60f, 0.90f, 0f), V(0.75f, 0.60f, 0.40f), false));
        static readonly Track BalanceL = new Track((0.00f, V(-0.34f, -0.42f, 0.24f), V(0.30f, 0.90f, 0.20f), V(0.25f, 0.30f, 1f), false), (0.09f, V(-0.23f, -0.15f, 0.44f), V(0.55f, 0.80f, 0f), V(0.20f, 0.25f, 1f), false),
            (0.18f, V(-0.27f, -0.20f, 0.38f), V(0.55f, 0.80f, 0f), V(0.20f, 0.10f, 1f), false), (0.33f, V(-0.36f, -0.46f, 0.22f), V(0.30f, 0.90f, 0.20f), V(0.25f, 0.20f, 1f), false));
        static readonly Track ChopR = new Track(     // balta: çiyin üstündən irəli
            (0.00f, V(0.25f, 0.005f, 0.25f), V(0.10f, 0.80f, -0.60f), V(-0.10f, 0.60f, 0.80f), true), (0.05f, V(0.265f, 0.03f, 0.19f), V(0.10f, 0.65f, -0.75f), V(-0.10f, 0.75f, 0.65f), true), (0.15f, V(0.05f, 0.055f, 0.58f), V(-0.05f, 0.45f, 0.90f), V(-0.10f, -0.90f, 0.45f), false),
            (0.24f, V(-0.13f, -0.17f, 0.52f), V(-0.35f, 0.10f, 0.92f), V(-0.20f, -1f, 0.05f), false), (0.35f, V(-0.12f, -0.46f, 0.32f), V(-0.30f, 0.45f, 0.80f), V(-0.20f, -0.80f, 0.45f), false));
        static readonly Track AxeUpR = new Track((0.00f, V(0.24f, -0.50f, 0.24f), V(-0.10f, 0.95f, 0.30f), V(-0.20f, -0.30f, 0.90f), false), (0.22f, V(0.25f, 0.005f, 0.25f), V(0.10f, 0.80f, -0.60f), V(-0.10f, 0.60f, 0.80f), true));
        static readonly Track PlaceProp = new Track((0.00f, V(0f, -0.46f, 0.26f), V(0f, 1f, 0.2f), V(0f, -0.2f, 1f), false), (0.15f, V(0f, -0.155f, 0.42f), V(0f, 1f, -0.15f), V(0f, 0.15f, 1f), true), (0.20f, V(0f, -0.160f, 0.42f), V(0f, 1f, -0.12f), V(0f, 0.12f, 1f), true),
            (0.34f, V(0f, -0.330f, 0.62f), V(0f, 1f, 0.35f), V(0f, -0.35f, 1f), true), (0.48f, V(0f, -0.50f, 0.34f), V(0f, 1f, 0.3f), V(0f, -0.3f, 1f), false));

        // ================================================================ vəziyyət
        public ViewAct Act { get; private set; }
        float _at, _rel; bool _pinOut, _long;                      // _at - başlayandan, _rel - buraxandan (mənfi: hələ əldədir)
        Transform _prop, _ring, _pin, _ringHome; Vector3 _ringP, _pinP; Quaternion _ringQ, _pinQ;
        float _propHalf = 0.03f;
        /// <summary>Silahın bütöv enməsi (iki əl məşğuldur) və bir əldə saxlananda yana çəkilməsi.</summary>
        float Down, LeftDown; Vector3 GunP, GunE;
        /// <summary>Halqa çəkildi (səs üçün, bir dəfə).</summary>
        public System.Action PinPulled;
        public bool PropShown => _prop != null && _prop.gameObject.activeSelf;
        /// <summary>Əldəki əşyanın yeri (qumbaranın uçuşu buradan başlayır).</summary>
        public Vector3 HandPos => _fr.position;

        /// <summary>Hərəkəti başladır. prop - əldə görünən əşya (bıçaq sol, qalanı sağ çərçivəyə keçir), half - minanın yarı eni.</summary>
        public void Begin(ViewAct act, Transform prop, float half = 0.03f)
        {
            Finish();
            Act = act; _at = 0f; _rel = -1f; _pinOut = false; _prop = prop; _propHalf = half; _ring = _pin = null; _long = !_pistol;
            if (prop == null) return;
            var pp = prop.localPosition; var pr = prop.localRotation;
            prop.SetParent(act <= ViewAct.Punch ? _fl : act == ViewAct.Place ? _pivot : _fr, false); prop.localPosition = pp; prop.localRotation = pr;
            if (act != ViewAct.Frag) return;
            foreach (var t in prop.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith("_ring")) { _ring = t; _ringP = t.localPosition; _ringQ = t.localRotation; _ringHome = t.parent; }
                else if (t.name.EndsWith("_pin")) { _pin = t; _pinP = t.localPosition; _pinQ = t.localRotation; }
        }

        /// <summary>Düymə buraxıldı: at.</summary>
        public void Release() { if (_rel < 0f) _rel = 0f; }

        /// <summary>Yarımçıq qaldı (yıxıldı, əl başqa işə keçdi): əşya itir, silah qalxır.</summary>
        public void Cancel() { if (Act == ViewAct.Place) { Finish(); return; } if (Act > ViewAct.Punch) { Show(false); _rel = Mathf.Max(_rel, ThrowEnd - 0.27f); } }

        /// <summary>Dərhal bitir (ölüm, silahın dəyişməsi): əşyalar öz yerinə qayıdır.</summary>
        public void Finish()
        {
            if (_ring != null) { _ring.SetParent(_ringHome, false); _ring.localPosition = _ringP; _ring.localRotation = _ringQ; if (_pin != null) { _pin.SetParent(_ringHome, false); _pin.localPosition = _pinP; _pin.localRotation = _pinQ; _pin.gameObject.SetActive(true); } _ring.gameObject.SetActive(true); }
            if (_prop != null) { if (_prop.gameObject.activeSelf) _prop.gameObject.SetActive(false); }
            _ring = _pin = _prop = null; Act = ViewAct.None; Down = LeftDown = 0f; GunP = GunE = Vector3.zero;
        }

        static float Bump(float t, float a, float b, float c, float d) => E(t, a, b) * (1f - E(t, c, d));

        void TickAct(float dt)
        {
            if (Act == ViewAct.None) return;
            _at += dt; if (_rel >= 0f) _rel += dt;
            float t = _at;
            if (Act <= ViewAct.Punch)
            {
                if (t >= KnifeTime) { Finish(); return; }
                // sağ əl silahı özünə çəkir, lülə yuxarı-sağa; zərbənin çəkisi silahı da aparır
                float k = Bump(t, 0f, 0.09f, 0.25f, KnifeTime), hit = Bump(t, 0.06f, 0.12f, 0.12f, 0.26f), s = Act == ViewAct.Chop ? 1f : Act == ViewAct.Slash ? -1f : 0f;
                GunP = (_long ? new Vector3(0.055f, -0.075f, -0.075f) : new Vector3(0.050f, -0.050f, -0.060f)) * k + new Vector3(0.012f * s, -0.012f, -0.020f) * hit;
                GunE = (_long ? new Vector3(-9f, 15f, -24f) : new Vector3(-13f, 10f, -17f)) * k + new Vector3(3f, 5f * s, -4f) * hit;
                LeftDown = k; return;
            }
            bool place = Act == ViewAct.Place;
            float end = place ? PlaceEnd : ThrowEnd, x = place ? t : _rel;
            if (x >= end) { Finish(); return; }
            Down = Mathf.Min(E(t, 0f, 0.15f), x < 0f ? 1f : 1f - E(x, end - 0.27f, end)); LeftDown = Down;
        }

        // ================================================================ əllərin hədəfi
        void SetFrame(Transform f, Vector3 p, Quaternion q, float w, Transform gun)
        {
            // w: 0 - silahın tutacağında, 1 - öz yolunda (keçid əyri xətlə, kamera oxlarında)
            if (w < 1f && gun != null) { var gp = _pivot.InverseTransformPoint(gun.position); var gq = Quaternion.Inverse(_pivot.rotation) * gun.parent.rotation; p = Vector3.Lerp(gp, p, w); q = Quaternion.Slerp(gq, q, w); }
            f.localPosition = p; f.localRotation = q;
        }

        void Use(bool right, GripStyle st)
        {
            if (_arms == null) return;
            if (right) { _arms.GripR = _hr; _arms.StyleR = st; } else { _arms.GripL = _hl; _arms.StyleL = st; }
        }

        void SolveHands(in Input i, float sb)
        {
            if (_arms != null)
            {
                bool rr = _rig != null && _rig.RightBusy, rl = _rig != null && _rig.HandBusy;
                _arms.GripR = rr ? _rig.HandRight : _gripR; _arms.StyleR = rr ? _rig.RightStyle : GripStyle.Grip;
                _arms.GripL = rl ? _rig.Hand : _gripL; _arms.StyleL = rl ? _rig.HandStyle : _styleL;
            }
            var gl = _gripL; Vector3 p; Quaternion q; float t = _at; if (_arms != null) _arms.Rate = Act == ViewAct.None ? 13f : 26f;
            if (Act == ViewAct.None && _arms != null) { Carry(true, i.Dt); Carry(false, i.Dt); }
            else _was[0] = _was[1] = null;
            if (Act == ViewAct.None)
            {
                // tapança ilə qaçış: sol qol addımla işləyir; silah qalxanda sol əl tutacağa sonra çatır
                float run = _pistol && _viewL == null && i.Reload < 0f ? sb : 0f, late = i.Drawing && _viewL == null ? Smooth(i.Stow * 1.6f) : 0f, w = Mathf.Max(run, late);
                if (w <= 0f || gl == null) return;
                float a = Mathf.Sin(i.Step), up = Mathf.Cos(i.Step);
                p = new Vector3(-0.215f - 0.045f * a, -0.225f + 0.060f * a, 0.36f + 0.085f * a) + new Vector3(0f, 0.012f * up, 0f); if (late > run) p = new Vector3(-0.20f, -0.40f, 0.30f);
                q = Quaternion.Euler(-28f - 22f * a, 24f, 16f);
                SetFrame(_fl, p, q, w, gl); Use(false, w > 0.35f ? run >= late ? GripStyle.Fist : GripStyle.Open : _styleL);
                return;
            }
            if (Act <= ViewAct.Punch)
            {
                (Act == ViewAct.Slash ? SlashL : Act == ViewAct.Chop ? ChopL : Act == ViewAct.Stab ? StabL : PunchL).Eval(t, out p, out q);
                float w = Bump(t, 0f, 0.045f, 0.34f, KnifeTime - 0.02f); Show(t > 0.025f && t < 0.36f);
                SetFrame(_fl, p, q, w, gl); if (w > 0.02f) Use(false, t < 0.38f ? GripStyle.Fist : _styleL);
                return;
            }
            if (Act == ViewAct.Place)
            {
                PlaceProp.Eval(t, out p, out q); if (_prop != null) { Show(t < PlaceOut); if (t < PlaceOut) { _prop.localPosition = p; _prop.localRotation = q; } }
                float w = Bump(t, 0.02f, 0.10f, PlaceEnd - 0.22f, PlaceEnd - 0.10f), open = E(t, PlaceOut, PlaceOut + 0.1f) * 0.05f; var h = new Vector3(_propHalf + open, 0f, 0f);
                SetFrame(_fr, p + q * h, q * Quaternion.Euler(0f, -18f, 0f), w, _gripR); SetFrame(_fl, p - q * h, q * Quaternion.Euler(0f, 18f, 0f), w, gl);
                if (w > 0.02f) { Use(true, GripStyle.Open); Use(false, GripStyle.Open); }
                return;
            }
            // ---- sağ əl qumbara / balta ilə, sol əl halqada, sonra tarazlıqda
            float wr = E(t, 0.02f, 0.10f) * (_rel < 0f ? 1f : 1f - E(_rel, 0.30f, 0.38f)), wl = E(t, 0.01f, 0.09f) * (_rel < 0f ? 1f : 1f - E(_rel, 0.31f, 0.44f));
            bool axe = Act == ViewAct.Axe, frag = Act == ViewAct.Frag; bool shown = _rel < ThrowOut;
            if (_rel < 0f)
            {
                (axe ? AxeUpR : RaiseR).Eval(t, out p, out q);
                float hold = E(t, 0.3f, 0.6f); p += new Vector3(Mathf.PerlinNoise(_time * 2.1f, 0.3f) - 0.5f, Mathf.PerlinNoise(_time * 2.4f, 0.7f) - 0.5f, 0f) * (0.012f * hold); q *= Quaternion.Euler(2.2f * Mathf.Sin(_time * 1.9f) * hold, 0f, 0f);
            }
            else (axe ? ChopR : ThrowR).Eval(_rel, out p, out q);
            SetFrame(_fr, p, q, wr, _gripR); Show(shown && t > 0.03f);
            if (wr > 0.02f) Use(true, !shown ? GripStyle.Open : axe ? GripStyle.Fist : GripStyle.Bottle);
            if (_rel < 0f)
            {
                if (frag)
                {
                    var ring = _ring != null && !_pinOut ? _pivot.InverseTransformPoint(_ring.position) : _ringAt; if (_ring != null && !_pinOut) _ringAt = ring;
                    PinL.Eval(t, out p, out q); SetFrame(_fl, p + ring, q, wl, gl);
                    if (!_pinOut && t >= 0.215f)
                    {
                        _pinOut = true; PinPulled?.Invoke(); Jolt(new Vector3(0.004f, 0f, 0f), Vector3.zero);
                        if (_ring != null) { _ring.SetParent(_fl, true); if (_pin != null) _pin.SetParent(_fl, true); }
                    }
                    if (_ring != null && _pinOut) { bool on = t < 0.42f; if (_ring.gameObject.activeSelf != on) { _ring.gameObject.SetActive(on); if (_pin != null) _pin.gameObject.SetActive(on); } }
                    if (wl > 0.02f) Use(false, GripStyle.Hook);
                }
                else { SetFrame(_fl, new Vector3(-0.30f, -0.46f, 0.24f), Quaternion.identity, wl, gl); if (wl > 0.02f) Use(false, GripStyle.Open); }
                return;
            }
            BalanceL.Eval(_rel, out p, out q); SetFrame(_fl, p, q, wl, gl); if (wl > 0.02f) Use(false, _rel > 0.38f ? _styleL : GripStyle.Open);
        }
        Vector3 _ringAt;

        /// <summary>Hərəkətin yolu görünüşsüz (yoldaşın üçüncü şəxsdəki əlləri üçün). Atış: qol dərhal arxaya gedir. false - bitdi.</summary>
        public static bool Path(ViewAct act, float t, out Vector3 rp, out Quaternion rq, out float rw, out Vector3 lp, out Quaternion lq, out float lw, out bool shown)
        {
            rp = lp = Vector3.zero; rq = lq = Quaternion.identity; rw = lw = 0f; shown = false;
            if (act == ViewAct.None) return false;
            if (act <= ViewAct.Punch)
            {
                (act == ViewAct.Slash ? SlashL : act == ViewAct.Chop ? ChopL : act == ViewAct.Stab ? StabL : PunchL).Eval(t, out lp, out lq); lw = Bump(t, 0f, 0.045f, 0.34f, KnifeTime - 0.02f); shown = t > 0.025f && t < 0.36f;
                return t < KnifeTime;
            }
            if (act == ViewAct.Place)
            {
                PlaceProp.Eval(t, out var p, out var q); rp = p + q * new Vector3(0.11f, 0f, 0f); lp = p - q * new Vector3(0.11f, 0f, 0f); rq = lq = q; rw = lw = Bump(t, 0.02f, 0.10f, PlaceEnd - 0.22f, PlaceEnd - 0.05f); shown = t < PlaceOut;
                return t < PlaceEnd;
            }
            (act == ViewAct.Axe ? ChopR : ThrowR).Eval(t, out rp, out rq); BalanceL.Eval(t, out lp, out lq); rw = Bump(t, 0f, 0.06f, 0.30f, 0.44f); lw = Bump(t, 0f, 0.08f, 0.31f, 0.46f); shown = t < ThrowOut;
            return t < ThrowEnd;
        }

        // doldurma yarımçıq kəsiləndə əlin hədəfi bir anda başqa yerə keçir: qalan məsafə 0.15 s-də sönür, əl tullanmır
        readonly Transform[] _was = new Transform[2]; readonly Vector3[] _wasAt = new Vector3[2], _gap = new Vector3[2];
        void Carry(bool right, float dt)
        {
            int k = right ? 1 : 0; var g = right ? _arms.GripR : _arms.GripL; if (g == null) return;
            var at = _pivot.InverseTransformPoint(g.position);
            if (_was[k] != null && _was[k] != g && (_wasAt[k] - at).sqrMagnitude > 0.0004f) _gap[k] = _wasAt[k] - at;
            _was[k] = g; _gap[k] *= Mathf.Exp(-dt * 16f);
            if (_gap[k].sqrMagnitude > 0.000025f)
            {
                var f = right ? _fr : _fl; f.localPosition = at + _gap[k]; f.localRotation = Quaternion.Inverse(_pivot.rotation) * g.parent.rotation; _wasAt[k] = f.localPosition;
                if (right) _arms.GripR = _hr; else _arms.GripL = _hl;
            }
            else { _gap[k] = Vector3.zero; _wasAt[k] = at; }
        }

        void Show(bool on) { if (_prop != null && _prop.gameObject.activeSelf != on) _prop.gameObject.SetActive(on); }
    }
}
