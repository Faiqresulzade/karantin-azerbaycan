// Karantin Azərbaycan - silahın birinci şəxsdəki "skeleti": nişangah xətti, belə tutma yeri və klassik tipli doldurma hərəkəti.
// Modeldən ayrılmış hissələr (tools/blender/split_weapons.py): Mag, MagHand, Cyl, Barrels, Slide, Bolt, Pump, Rocket, Shell.
// Hərəkət koddur: silah yana əyilir, sol əl IK ilə darağı çıxarır, yenisini taxır, boşdursa zatvoru çəkir. Vaxtlar klassik silah
// fayllarındandır (WeaponDef.Reload*/Seg*), patron da eyni anda daraqda sayılır. Sinif oyunçudan asılı deyil - ShotCapture də işlədir.
using System.Collections.Generic;
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public enum ReloadKind : byte { Dip, Mag, Cylinder, Break, Tube, Rocket }

    public sealed class WeaponRig
    {
        // ================================================================ nişangah xətti (silah modelinin öz oxlarında, metr)
        public struct Sight { public float X, RearY, FrontY, RearZ, FrontZ, Dist; public bool Dot, Scope; }
        static Sight S(float len, float x, float rearY, float frontY, float rearT, float frontT, float dist, bool dot = false, bool scope = false)
            => new Sight { X = x, RearY = rearY, FrontY = frontY, RearZ = len * (0.5f - rearT), FrontZ = len * (0.5f - frontT), Dist = dist, Dot = dot, Scope = scope };

        static readonly Dictionary<string, Sight> Sights = new Dictionary<string, Sight>
        {
            { "ko9", S(0.216f, 0f, 0.066f, 0.065f, 0.80f, 0.03f, 0.42f) }, { "xinaliq", S(0.24f, 0f, 0.083f, 0.083f, 0.84f, 0.18f, 0.42f) },
            { "beshatan", S(0.29f, 0.002f, 0.070f, 0.068f, 0.67f, 0.02f, 0.42f) }, { "hakim", S(0.3f, 0f, 0.059f, 0.061f, 0.70f, 0.01f, 0.42f) },
            { "qala14", S(1.118f, -0.010f, 0.085f, 0.082f, 0.67f, 0.09f, 0.30f) }, { "simsek", S(0.68f, 0.0075f, 0.121f, 0.123f, 0.57f, 0.06f, 0.30f) },
            { "baki74", S(0.73f, 0.006f, 0.180f, 0.174f, 0.63f, 0.17f, 0.30f) }, { "xezer", S(1f, -0.004f, 0.126f, 0.1255f, 0.399f, 0.05f, 0.36f) },
            { "sahdag", S(1.0f, -0.0075f, 0.118f, 0.104f, 0.61f, 0.15f, 0.26f) }, { "sirvan", S(0.76f, 0f, 0.139f, 0.128f, 0.60f, 0.19f, 0.28f) },
            { "bayil", S(1.037f, 0f, 0.205f, 0.203f, 0.57f, 0.01f, 0.32f) }, { "lenkeran", S(1.0f, 0f, 0.262f, 0.262f, 0.74f, 0.55f, 0.24f, true) },
            { "sumqayit", S(0.5f, 0.013f, 0.092f, 0.092f, 0.65f, 0.40f, 0.26f, true) }, { "abseron12", S(0.98f, 0f, 0.092f, 0.092f, 0.60f, 0.01f, 0.34f) },
            { "olimp", S(1.09f, 0f, 0.113f, 0.118f, 0.54f, 0.01f, 0.36f) }, { "qobustan", S(0.9f, 0.0095f, 0.138f, 0.138f, 0.60f, 0.55f, 0.30f, true) },
            { "neft", S(1.225f, -0.004f, 0.083f, 0.090f, 0.59f, 0.18f, 0.30f, false, true) }, { "susa", S(1.45f, 0f, 0.150f, 0.150f, 0.79f, 0.55f, 0.22f, false, true) },
            { "gemiqaya", S(0.95f, -0.010f, 0.086f, 0.086f, 0.48f, 0.26f, 0.34f, true) }, { "goygol", S(0.8f, -0.006f, 0.200f, 0.200f, 0.50f, 0.42f, 0.32f, true) },
            { "plazma", S(0.32f, 0f, 0.119f, 0.119f, 0.52f, 0.06f, 0.40f, true) }, { "plazma2", S(0.32f, -0.007f, 0.090f, 0.090f, 0.79f, 0.35f, 0.40f, true) },
            { "atesgah", S(1.0f, 0.012f, 0.108f, 0.108f, 0.62f, 0.28f, 0.34f, true) }, { "pantoqraf", S(0.72f, 0f, 0.152f, 0.152f, 0.65f, 0.40f, 0.36f, true) },
            { "balistik", S(0.31f, 0f, 0.022f, 0.022f, 0.90f, 0.20f, 0.40f, true) },
        };

        public static Sight SightOf(WeaponDef d) => Sights.TryGetValue(d.Key, out var s) ? s : S(0.7f, 0f, 0.11f, 0.11f, 0.6f, 0.1f, 0.3f);
        internal static bool Short(WeaponDef d) => d.Class == WeaponClass.Pistol || d.Key.StartsWith("plazma");

        /// <summary>Belə tutma: bütün silahların üst xətti ekranda eyni yerə düşür (modelin mərkəzi hər silahda başqadır).</summary>
        public static Vector3 Hip(WeaponDef d)
        {
            var s = SightOf(d);
            return Short(d) ? new Vector3(0.125f - s.X, -0.062f - s.RearY, 0.45f) : new Vector3(0.15f - s.X, -0.038f - s.RearY, 0.47f);
        }

        /// <summary>Nişan: arxa və ön nişangah kameranın oxuna düşür.</summary>
        public static void Ads(WeaponDef d, out Vector3 pos, out Quaternion rot)
        {
            var s = SightOf(d);
            Vector3 r = new Vector3(s.X, s.RearY, s.RearZ), f = new Vector3(s.X, s.FrontY, s.FrontZ);
            rot = Quaternion.Inverse(Quaternion.LookRotation(f - r, Vector3.up));
            pos = new Vector3(0f, 0f, s.Dist) - rot * r;
        }

        // ================================================================ hissələr
        sealed class Piece { public Transform T; public Vector3 Pos; public Quaternion Rot; public Bounds B; }
        readonly Dictionary<string, Piece> _p = new Dictionary<string, Piece>();
        readonly Transform _view; readonly WeaponDef _d; readonly bool _upg;
        readonly Bounds _b; readonly Transform _hand, _handR, _shellProp;
        Vector3 _gripL, _gripR;
        public readonly ReloadKind Kind;
        /// <summary>Doldurma zamanı sol əlin tutduğu nöqtə (IK hədəfi).</summary>
        public Transform Hand => _hand;
        public Vector3 PosOffset { get; private set; }
        public Quaternion RotOffset { get; private set; } = Quaternion.identity;
        /// <summary>Sol əl silahdan ayrılıb: IK hədəfi Hand olmalıdır.</summary>
        public bool HandBusy { get; private set; }
        /// <summary>Sol əlin bu andakı duruşu (daraq, barmaq ucu, qundaq altı).</summary>
        public GripStyle HandStyle { get; private set; } = GripStyle.Under;
        /// <summary>Sağ əl tutacaqdan ayrılıb (zatvoru çəkir): hədəf HandRight.</summary>
        public bool RightBusy { get; private set; }
        public Transform HandRight => _handR;
        public GripStyle RightStyle { get; private set; } = GripStyle.Pinch;
        /// <summary>Sol əlin silahdakı adi duruşu: doldurmanın sonunda əl tutacağa çatanda ona keçir.</summary>
        public GripStyle RestStyle = GripStyle.Under;
        Vector3 _joltP, _joltR; bool _jolt;
        /// <summary>Bu kadrda toxunma olubsa (daraq oturdu, sürgü çırpıldı) silaha təkan.</summary>
        public bool TakeJolt(out Vector3 pos, out Vector3 euler) { pos = _joltP; euler = _joltR; bool r = _jolt; _jolt = false; return r; }

        public WeaponRig(Transform view, WeaponDef d, bool upg, Transform gripL, Transform gripR = null, Mesh shell = null, Material shellMat = null, float shellLen = 0.06f)
        {
            _view = view; _d = d; _upg = upg;
            foreach (var t in view.GetComponentsInChildren<Transform>(true))
            {
                // Asset Store modellərində öz adları var (WPN_AKM_magazine, WPN_AKM_bolt_carrier)
                string n = t.name.EndsWith("_magazine") ? "Mag" : t.name.EndsWith("_bolt_carrier") ? "Bolt" : t.name;
                if (System.Array.IndexOf(Names, n) >= 0 && !_p.ContainsKey(n))
                    _p[n] = new Piece { T = t, Pos = view.InverseTransformPoint(t.position), Rot = Quaternion.Inverse(view.rotation) * t.rotation, B = BoundsIn(view, t) };
            }
            _b = FpArms.LocalBounds(view);
            _hand = new GameObject("GripReload").transform; _hand.SetParent(view, false);
            _handR = new GameObject("GripReloadR").transform; _handR.SetParent(view, false);
            _gripR = gripR != null ? gripR.localPosition : new Vector3(0f, _b.center.y, _b.center.z);
            _gripL = gripL != null ? gripL.localPosition : new Vector3(0f, _b.center.y, _b.center.z);
            // sürgülü qırma: sol əl sürgüdə dayanır və hər atəşdən sonra onu çəkir
            if (_p.TryGetValue("Pump", out var pump)) { _gripL = new Vector3(pump.B.center.x, pump.B.min.y, pump.B.center.z); if (gripL != null) gripL.localPosition = _gripL; }
            _hand.localPosition = _gripL;
            bool seg = Weapons.Segmented(d, upg);
            Kind = _p.ContainsKey("Rocket") ? ReloadKind.Rocket : _p.ContainsKey("Barrels") ? ReloadKind.Break : _p.ContainsKey("Cyl") ? ReloadKind.Cylinder
                : _p.ContainsKey("Pump") || seg ? ReloadKind.Tube : _p.ContainsKey("Mag") || _p.ContainsKey("MagHand") ? ReloadKind.Mag : ReloadKind.Dip;
            if (_p.TryGetValue("Shell", out var sh)) _shellProp = sh.T;
            else if (shell != null && (Kind == ReloadKind.Cylinder || Kind == ReloadKind.Break || Kind == ReloadKind.Tube))
            {
                var g = new GameObject("ShellProp", typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(view, false);
                g.GetComponent<MeshFilter>().sharedMesh = shell;
                var mr = g.GetComponent<MeshRenderer>(); mr.sharedMaterial = shellMat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                float ext = Mathf.Max(shell.bounds.size.x, Mathf.Max(shell.bounds.size.y, shell.bounds.size.z));
                g.transform.localScale = Vector3.one * (ext > 1e-5f ? shellLen / ext : 1f);
                g.SetActive(false); _shellProp = g.transform;
            }
        }

        static readonly string[] Names = { "Mag", "MagHand", "Cyl", "Barrels", "Slide", "Bolt", "Pump", "Rocket", "Shell" };
        static Bounds BoundsIn(Transform view, Transform t)
        {
            var mf = t.GetComponentInChildren<MeshFilter>(true); if (mf == null || mf.sharedMesh == null) return new Bounds(view.InverseTransformPoint(t.position), Vector3.zero);
            var m = view.worldToLocalMatrix * mf.transform.localToWorldMatrix; var b = mf.sharedMesh.bounds; var r = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero);
            for (int i = 0; i < 8; i++) r.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            return r;
        }

        bool Has(string n) => _p.ContainsKey(n);
        void Move(string n, Vector3 off) => Move(n, off, Quaternion.identity);
        void Move(string n, Vector3 off, Quaternion rot)
        {
            if (!_p.TryGetValue(n, out var p) || p.T == null) return;
            p.T.SetPositionAndRotation(_view.TransformPoint(p.Pos + off), _view.rotation * rot * p.Rot);
        }

        static float Seg(float t, float a, float b) => Mathf.Clamp01((t - a) / Mathf.Max(1e-4f, b - a));
        static float Ease(float t) => t * t * (3f - 2f * t);
        static float E(float t, float a, float b) => Ease(Seg(t, a, b));

        // ================================================================ atəş: sürgü/zatvor arxaya gedib qayıdır, boş daraqda sürgü açıq qalır
        float _cycle = 1f; 
        public void Fired() => _cycle = 0f;

        // ================================================================ hər kadr
        /// <param name="p">doldurma gedişi 0..1; mənfi - doldurulmur</param>
        /// <param name="add">patronun daraqda sayıldığı an (0..1)</param>
        /// <param name="empty">doldurma boş daraqla başlayıb (zatvor çəkilir)</param>
        /// <param name="clip">daraqdakı patron (0 - tapança sürgüsü açıqdır, raketsiz borudur)</param>
        /// <param name="shells">patron-patron doldurmada: cari patronun gedişi 0..1 (mənfi - yox)</param>
        public void Tick(float dt, float p, float add, bool empty, int clip, float shells = -1f)
        {
            _dt = dt; _cycle = Mathf.MoveTowards(_cycle, 1f, dt / (Kind == ReloadKind.Tube && Has("Pump") ? 0.62f : 0.11f));
            float back = Mathf.Sin(Mathf.Clamp01(_cycle) * Mathf.PI);
            bool open = clip == 0 && !(p >= 0f && !empty);
            PosOffset = Vector3.zero; RotOffset = Quaternion.identity; HandBusy = false; HandStyle = GripStyle.Under;
            var hand = _gripL;
            float slide = back, bolt = back;
            Vector3 magOff = Vector3.zero; var magRot = Quaternion.identity; bool magShow = true; RightBusy = false;

            if (Has("Pump"))
            {
                // sürgü: atəşdən 0.12 s sonra arxaya-qabağa
                float k = Mathf.Sin(Ease(Seg(_cycle, 0.18f, 0.95f)) * Mathf.PI);
                Move("Pump", new Vector3(0f, 0f, -0.085f * k)); hand.z -= 0.085f * k;
                RotOffset = Quaternion.Euler(-3f * k, 0f, 4f * k); HandBusy = k > 0.001f;
            }
            if (p >= 0f)
            {
                switch (Kind)
                {
                    case ReloadKind.Mag: MagReload(p, add, empty, ref hand, ref magOff, ref magRot, ref magShow, ref slide, ref bolt, open); break;
                    case ReloadKind.Cylinder: CylReload(p, add, shells, ref hand); break;
                    case ReloadKind.Break: BreakReload(p, add, ref hand); break;
                    case ReloadKind.Tube: TubeReload(p, shells, empty, ref hand); break;
                    case ReloadKind.Rocket: RocketReload(p, add, ref hand); break;
                    default:
                        float s = Mathf.Sin(p * Mathf.PI);
                        PosOffset = new Vector3(0f, -0.12f * s, 0f); RotOffset = Quaternion.Euler(18f * s, 0f, 20f * s);
                        break;
                }
                if (Kind != ReloadKind.Dip) HandBusy = true;
                // patron və sürgü barmaq ucunda, daraq ovucda, raket altdan tutulur; əl silaha qayıdanda öz duruşu (HandBusy sönür)
                bool home = p > add + (1f - add) * (Kind == ReloadKind.Mag ? 0.25f : 0.5f) && (hand - _gripL).sqrMagnitude < 0.0036f;
                HandStyle = home ? RestStyle : Kind == ReloadKind.Mag ? GripStyle.Mag : Kind == ReloadKind.Rocket ? GripStyle.Under : (hand - _gripL).sqrMagnitude < 0.0016f && Has("Pump") ? GripStyle.Under : GripStyle.Pinch;
            }
            else
            {
                if (Kind == ReloadKind.Cylinder) Move("Cyl", Vector3.zero);
                if (Kind == ReloadKind.Break) Move("Barrels", Vector3.zero);
                if (Kind == ReloadKind.Rocket) Show("Rocket", clip > 0, Vector3.zero, Quaternion.identity);
                if (_shellProp != null) ShowShell(false, Vector3.zero, Quaternion.identity);
                if (open && Has("Slide")) slide = 1f;
            }
            if (Has("Slide")) Move("Slide", new Vector3(0f, 0f, -0.030f * slide));
            if (Has("Bolt")) Move("Bolt", new Vector3(0f, 0f, -0.055f * bolt));
            if (Has("Mag")) Show("Mag", magShow, magOff, magRot);
            if (Has("MagHand")) Move("MagHand", p >= 0f ? magOff : Vector3.zero, magRot);
            _hand.localPosition = hand; _lastP = p;
        }

        void Show(string n, bool on, Vector3 off, Quaternion rot)
        {
            if (!_p.TryGetValue(n, out var p) || p.T == null) return;
            if (p.T.gameObject.activeSelf != on) p.T.gameObject.SetActive(on);
            if (on) Move(n, off, rot);
        }

        void ShowShell(bool on, Vector3 pos, Quaternion rot)
        {
            if (_shellProp == null) return;
            if (_p.TryGetValue("Shell", out var s) && s.T == _shellProp) { if (on) { _shellProp.localRotation = _shellProp.localRotation; _shellProp.position = _view.TransformPoint(pos); } else Move("Shell", Vector3.zero); return; }
            if (_shellProp.gameObject.activeSelf != on) _shellProp.gameObject.SetActive(on);
            if (on) { _shellProp.localPosition = pos; _shellProp.localRotation = rot; }
        }

        // ---------------------------------------------------------------- toxunma anları: silah yayla tərpənir (ViewMotion), burada yalnız işarə
        float _lastP = -1f, _lastShell = -1f, _dt, _after = 1f; Vector3 _shellHand;
        bool Cross(float p, float at) => _lastP < at && p >= at;
        void Hit(Vector3 pos, Vector3 euler) { if (_jolt) { _joltP += pos; _joltR += euler; } else { _joltP = pos; _joltR = euler; } _jolt = true; }

        // ---------------------------------------------------------------- daraq: çıxar, yenisini tax, (boşdursa) zatvoru çək
        // Tüfəng: sol əl darağı dartıb aparır, yenisini gətirir, ağza düzür və vurur; zatvoru SAĞ əl çəkir (dəstəyi sağdadır, ekranı örtmür).
        // Tapança: boş daraq öz ağırlığı ilə düşür, sol əl yenisini taxır, sürgü özü irəli çırpılır.
        void MagReload(float p, float add, bool empty, ref Vector3 hand, ref Vector3 mag, ref Quaternion magRot, ref bool magShow, ref float slide, ref float bolt, bool open)
        {
            bool pistol = Short(_d), top = !Has("Mag");                         // yan daraq (P90 tipli): üstdən çıxır
            var m = _p[top ? "MagHand" : "Mag"];
            add = Mathf.Clamp(add, 0.35f, 0.85f);
            float reach = add * 0.17f, outEnd = add * 0.36f, comeIn = add * (pistol ? 0.42f : 0.41f), align = add * 0.78f, push = add * 0.92f, seat = add, tail = 1f - seat;
            float T(float k) => seat + tail * k;                                 // taxılandan sona qədər (0..1)
            _p.TryGetValue("Bolt", out var bp); bool rack = empty && bp != null && bp.B.max.x > _b.center.x, slap = empty && !rack && !Has("Slide") && !top;

            // silah: yaxına və yuxarı, daraq sola baxsın deyə əyilir; daraqsız olanda azca enir, taxılanda yenidən qalxır
            float w = Mathf.Min(E(p, 0f, add * 0.20f), 1f - E(p, T(empty ? 0.66f : 0.25f), 1f)), rest = E(p, outEnd * 0.8f, comeIn) * (1f - E(p, comeIn, align));
            var tilt = pistol ? new Vector3(-19f, -12f, -22f) : top ? new Vector3(-6f, -8f, 26f) : new Vector3(-17f, -11f, -25f);
            PosOffset = (pistol ? new Vector3(-0.040f, 0.072f, -0.015f) : top ? new Vector3(-0.045f, 0.035f, -0.05f) : Bring(tilt, new Vector3(m.B.center.x, m.B.max.y - 0.03f, m.B.center.z))) * w + new Vector3(0.008f, -0.022f, 0.006f) * rest;
            RotOffset = Quaternion.Euler(tilt * w + new Vector3(5f, -3f, 6f) * rest);
            if (Cross(p, reach + 0.004f)) Hit(new Vector3(0f, -0.007f, 0f), new Vector3(1.8f, 0f, 2.5f));
            if (Cross(p, seat - 0.004f)) Hit(new Vector3(0f, pistol ? 0.016f : 0.020f, 0f), new Vector3(pistol ? -5f : -3.6f, 0f, -2f));

            // daraq
            Vector3 dir = top ? new Vector3(-0.30f, -0.06f, -0.06f) : new Vector3(-0.09f, -0.34f, pistol ? -0.10f : 0.02f);
            var grab = top ? m.Pos + new Vector3(-0.02f, 0f, 0f) : new Vector3(m.B.center.x - 0.015f, Mathf.Lerp(m.B.min.y, m.B.max.y, pistol ? 0.04f : 0.30f), m.B.center.z - (pistol ? 0.012f : 0.02f));
            var from = grab + dir;
            if (p < comeIn)
            {
                float o = Seg(p, reach, outEnd);
                if (pistol && !top) { mag = new Vector3(-0.004f, -0.40f, -0.115f) * (o * o); magRot = Quaternion.Euler(-14f * o * o, 0f, 0f); }        // sərbəst düşür
                else { float first = Mathf.Min(1f, o / 0.30f), away = Seg(o, 0.22f, 1f); mag = new Vector3(0f, -0.030f, 0f) * Ease(first) + dir * (away * away); magRot = Quaternion.Euler(top ? 0f : -13f * Ease(first) - 14f * away, 0f, 10f * away); }
                magShow = p < outEnd;
            }
            else if (p < seat)
            {
                // yenisi: aşağıdan əyri yolla gəlir, ağzın altında düzlənir, sonra zərblə oturur
                float c = Seg(p, comeIn, align); c = 1f - (1f - c) * (1f - c) * (1f - 0.5f * c); float k = Seg(p, push, seat), lip = 0.034f * (1f - 0.25f * Seg(p, align, push)) * (1f - k * k);
                var arc = new Vector3(-0.05f, 0f, 0.03f) * Mathf.Sin(c * Mathf.PI);
                mag = Vector3.Lerp(dir, Vector3.zero, c) + arc + (top ? new Vector3(-lip, 0f, 0f) : new Vector3(0f, -lip * c, 0f));
                magRot = Quaternion.Euler((top ? 0f : -26f) * (1f - c), 0f, 18f * (1f - c));
            }
            // sol əl
            bool carry = !(pistol && !top) || p >= comeIn; float toMag = E(p, 0f, reach);
            var with = grab + (carry ? mag : Vector3.zero);
            if (pistol && !top && p < comeIn) hand = Vector3.Lerp(hand, from + new Vector3(-0.04f, -0.08f, 0f), E(p, 0f, outEnd)); else hand = Vector3.Lerp(hand, with, pistol && !top ? 1f : toMag);
            if (p < seat) return;
            if (!empty) { hand = Vector3.Lerp(hand, _gripL, E(p, T(0.10f), T(0.70f))); return; }
            if (Has("Slide"))
            {
                // sürgü saxlayıcısı: baş barmaq basır, sürgü irəli çırpılır
                slide = open ? 1f - Seg(p, T(0.47f), T(0.52f)) : 0f; if (Cross(p, T(0.50f))) Hit(new Vector3(0f, -0.004f, 0.008f), new Vector3(4.5f, 0f, 1.5f));
                hand = Vector3.Lerp(hand, _gripL, E(p, T(0.06f), T(0.46f))); return;
            }
            if (rack)
            {
                float go = E(p, T(0.02f), T(0.26f)), back = E(p, T(0.60f), T(0.88f)), pull = Ease(Seg(p, T(0.30f), T(0.47f))) * (1f - Seg(p, T(0.49f), T(0.535f)));
                hand = Vector3.Lerp(hand, _gripL, E(p, T(0f), T(0.24f)));
                bolt = pull; RightBusy = go > 0.001f && back < 0.999f; RightStyle = go > 0.35f && back < 0.6f ? GripStyle.Hook : GripStyle.Grip;
                var at = new Vector3(bp.B.max.x + 0.010f, bp.B.center.y - 0.004f, bp.B.center.z + 0.012f - 0.055f * pull);
                var follow = new Vector3(0.012f, 0f, -0.045f) * E(p, T(0.49f), T(0.60f));                                                               // buraxandan sonra əl arxaya davam edir
                _handR.localPosition = Vector3.Lerp(Vector3.Lerp(_gripR, at + follow, go) + new Vector3(0.045f, 0.010f, 0f) * Mathf.Sin(go * Mathf.PI), _gripR, back);
                float roll = E(p, T(0.02f), T(0.28f)) * (1f - E(p, T(0.56f), T(0.95f)));
                RotOffset *= Quaternion.Euler(new Vector3(6f, 6f, 42f) * roll); PosOffset += new Vector3(0.012f, -0.030f, 0.01f) * roll + new Vector3(0f, 0f, -0.016f * pull);
                if (Cross(p, T(0.50f))) Hit(new Vector3(0f, 0.002f, 0.010f), new Vector3(2.4f, 0f, -3f));
                return;
            }
            if (slap)
            {
                // zatvor düyməsi solda: ovucla vurur
                var side = new Vector3(_b.center.x - 0.030f, Mathf.Min(m.B.max.y + 0.01f, _b.max.y - 0.05f), m.B.center.z + 0.03f); float go = E(p, T(0.05f), T(0.36f)), hitK = E(p, T(0.38f), T(0.50f)) * (1f - E(p, T(0.52f), T(0.66f)));
                hand = Vector3.Lerp(Vector3.Lerp(hand, side + new Vector3(-0.055f, 0.01f, 0f), go) + new Vector3(0.050f * hitK, 0f, 0f), _gripL, E(p, T(0.56f), T(0.92f)));
                if (Cross(p, T(0.49f))) Hit(new Vector3(0.008f, 0f, 0f), new Vector3(0f, 2f, -4f));
                bolt = open ? 1f - Seg(p, T(0.48f), T(0.53f)) : 0f; return;
            }
            // üst daraq: sol əl geri qayıdarkən dəstəyi çəkir
            hand = Vector3.Lerp(hand, _gripL, E(p, T(0.10f), T(0.80f)));
        }
        /// <summary>Daraq yuvası ekranda görünsün deyə silahın nə qədər qalxıb irəli getməsi (daraq qundaqda olan və iri silahlarda çox).</summary>
        Vector3 Bring(Vector3 tilt, Vector3 well)
        {
            var at = Hip(_d) + Quaternion.Euler(tilt) * well; float z = Mathf.Clamp(0.40f - at.z, -0.05f, 0.16f);
            return new Vector3(Mathf.Clamp(0.045f - at.x, -0.10f, 0f), Mathf.Clamp(-0.235f * (at.z + z) - at.y, 0.03f, 0.16f), z);
        }

        // ---------------------------------------------------------------- revolver / fırlanan qumbaraatan
        void CylReload(float p, float add, float shells, ref Vector3 hand)
        {
            var c = _p["Cyl"]; bool gl = _d.Class == WeaponClass.Launcher;
            float w = Mathf.Min(E(p, 0f, 0.12f), 1f - E(p, 0.88f, 1f));
            // revolver: lülə yuxarı, barabanın arxası oyunçuya; sol əl patronu aşağıdan gətirir (qol ekranı örtmür)
            PosOffset = (gl ? new Vector3(-0.05f, 0.03f, -0.05f) : new Vector3(-0.055f, 0.035f, 0.035f)) * w;
            RotOffset = Quaternion.Euler((gl ? new Vector3(-8f, -14f, -26f) : new Vector3(-34f, 16f, 12f)) * w);
            if (Cross(p, 0.12f)) Hit(new Vector3(0f, -0.004f, 0f), new Vector3(0f, 0f, 4f));
            if (Cross(p, 0.915f)) Hit(new Vector3(0.004f, 0f, 0f), new Vector3(0f, 0f, -5f));
            float openK = Mathf.Min(E(p, 0.04f, 0.16f), 1f - E(p, 0.86f, 0.93f));
            float spin = shells >= 0f ? 60f * Ease(Seg(shells, 0.7f, 1f)) : 0f;
            var swing = gl ? Vector3.zero : new Vector3(-0.042f, -0.012f, 0f) * openK;
            Move("Cyl", swing, Quaternion.Euler(0f, 0f, spin));
            // əl aşağıdan patron gətirir, barabana salır
            var port = c.Pos + swing + new Vector3(-0.008f, 0.012f, -0.05f);
            float t = shells >= 0f ? shells : Seg(p, 0.2f, add);
            var low = port + (gl ? new Vector3(-0.10f, -0.26f, -0.10f) : new Vector3(-0.075f, -0.150f, -0.045f));      // əl kadrın kənarına qədər enir, itmir
            float k = shells >= 0f ? (t < 0.55f ? Ease(t / 0.55f) : 1f - Ease((t - 0.55f) / 0.45f)) : Ease(t);
            var at = Vector3.Lerp(low, port, k);
            hand = Vector3.Lerp(hand, at + new Vector3(-0.01f, -0.015f, -0.02f), Mathf.Min(E(p, 0.02f, 0.14f), 1f - E(p, 0.90f, 1f)));
            ShowShell(openK > 0.5f && (shells >= 0f ? t < 0.55f : t < 0.99f), at, Quaternion.identity);
            if (shells >= 0f && _lastShell < 0.55f && shells >= 0.55f) Hit(new Vector3(0f, 0.004f, 0.003f), new Vector3(1.6f, 0f, 0f)); _lastShell = shells;
        }

        // ---------------------------------------------------------------- qoşalülə: sınır, iki patron, bağlanır
        void BreakReload(float p, float add, ref Vector3 hand)
        {
            float w = Mathf.Min(E(p, 0f, 0.12f), 1f - E(p, 0.84f, 1f));
            PosOffset = new Vector3(-0.05f, 0.035f, -0.03f) * w;
            if (Cross(p, 0.17f)) Hit(new Vector3(0f, -0.006f, 0f), new Vector3(4f, 0f, 0f)); if (Cross(p, 0.825f)) Hit(new Vector3(0f, 0.012f, 0f), new Vector3(-6f, 0f, 2f));
            RotOffset = Quaternion.Euler(-10f * w, -12f * w, -16f * w);
            float open = Mathf.Min(E(p, 0.08f, 0.20f), 1f - Ease(Seg(p, 0.76f, 0.83f)));
            Move("Barrels", Vector3.zero, Quaternion.Euler(30f * open, 0f, 0f));
            var hinge = _p["Barrels"].Pos;
            var port = hinge + new Vector3(0f, 0.045f, -0.045f);
            float a = Seg(p, 0.26f, add), t = Mathf.Repeat(a * 2f, 1f); if (a >= 1f) t = 1f;
            float k = t < 0.6f ? Ease(t / 0.6f) : 1f - Ease((t - 0.6f) / 0.4f);
            var at = Vector3.Lerp(port + new Vector3(-0.085f, -0.20f, -0.08f), port, k);
            hand = Vector3.Lerp(hand, at + new Vector3(-0.01f, -0.02f, -0.02f), Mathf.Min(E(p, 0.12f, 0.26f), 1f - E(p, add, add + 0.10f)));
            ShowShell(a > 0f && a < 1f && t < 0.6f, at, Quaternion.identity);
        }

        // ---------------------------------------------------------------- borulu qırma: patronlar bir-bir altdan
        void TubeReload(float p, float shells, bool empty, ref Vector3 hand)
        {
            float w = Mathf.Min(E(p, 0f, 0.10f), 1f - E(p, 0.90f, 1f));
            PosOffset = new Vector3(-0.045f, 0.045f, -0.05f) * w;
            if (shells >= 0f && _lastShell < 0.53f && shells >= 0.53f) Hit(new Vector3(0f, 0.007f, 0f), new Vector3(-2.2f, 0f, 1f)); _lastShell = shells;
            RotOffset = Quaternion.Euler(-14f * w, -10f * w, -30f * w);
            var port = new Vector3(_b.center.x, _b.center.y + (_b.max.y - _b.center.y) * 0.10f, _b.center.z);
            if (shells >= 0f)
            {
                float k = shells < 0.55f ? Ease(shells / 0.55f) : 1f - Ease((shells - 0.55f) / 0.45f);
                var at = Vector3.Lerp(port + new Vector3(-0.085f, -0.165f, -0.055f), port, k);
                hand = Vector3.Lerp(hand, at + new Vector3(-0.01f, -0.02f, -0.015f), w);
                ShowShell(shells < 0.6f, at, Quaternion.identity); _after = 0f; _shellHand = hand;
                return;
            }
            ShowShell(false, Vector3.zero, Quaternion.identity);
            if (_after < 1f && p > 0.2f)
            {
                // son patrondan sonra əl sürgüyə qayıdır (0.25 s), boş idisə sonda onu çəkir
                _after = Mathf.Min(1f, _after + _dt / 0.25f); float k = empty && Has("Pump") ? Mathf.Sin(Ease(Seg(p, 0.90f, 0.985f)) * Mathf.PI) : 0f; var pull = new Vector3(0f, 0f, -0.085f * k);
                if (Has("Pump")) Move("Pump", pull); if (empty && Has("Pump") && (Cross(p, 0.925f) || Cross(p, 0.965f))) Hit(new Vector3(0f, 0f, p < 0.95f ? -0.008f : 0.006f), new Vector3(p < 0.95f ? -1.5f : 1.5f, 0f, 2f));
                hand = Vector3.Lerp(_shellHand, _gripL, Ease(_after)) + pull;
                if (_after >= 1f && p < 0.995f) _after = 0.9999f;
            }
            else hand = Vector3.Lerp(hand, port + new Vector3(-0.085f, -0.165f, -0.055f), p < 0.5f ? w : 0f);
        }

        // ---------------------------------------------------------------- qumbaraatan: yeni raket lüləyə
        void RocketReload(float p, float add, ref Vector3 hand)
        {
            float w = Mathf.Min(E(p, 0f, 0.14f), 1f - E(p, 0.82f, 1f)); if (Cross(p, add - 0.005f)) Hit(new Vector3(0f, 0f, -0.022f), new Vector3(-1.5f, 0f, 0f));
            PosOffset = new Vector3(-0.03f, -0.02f, -0.12f) * w;
            RotOffset = Quaternion.Euler(new Vector3(-14f, -16f, -8f) * w);
            float k = Seg(p, 0.16f, add);
            var from = new Vector3(-0.12f, -0.42f, -0.05f); var front = new Vector3(0f, 0f, 0.13f);
            var off = k < 0.65f ? Vector3.Lerp(from, front, Ease(k / 0.65f)) : Vector3.Lerp(front, Vector3.zero, Ease((k - 0.65f) / 0.35f));
            Show("Rocket", p > 0.16f, off, Quaternion.Euler(k < 0.65f ? 30f * (1f - k / 0.65f) : 0f, 0f, 0f));
            var r = _p["Rocket"].Pos + off + new Vector3(-0.03f, -0.03f, -0.08f);
            hand = Vector3.Lerp(hand, r, Mathf.Min(E(p, 0.02f, 0.18f), 1f - E(p, add + 0.02f, 0.92f)));
        }
    }
}
