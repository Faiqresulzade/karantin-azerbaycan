// Baku Quarantine - birinci şəxs qollar (klassik kimi əllər silahda). Mənbə: oyunçunun öz Mixamo personajı (Resources/Characters/Arms/<açar>).
// Qollar klipsizdir: model T-pozada ölçülür, hər kadr çiyin -> dirsək -> bilək kodla qurulur, ovuc silahın tutacağına oturur, barmaqlar onu
// tutur. Ona görə silah hərəkət edəndə (geri təpmə, qaçış, doldurma) əllər onunla gedir və səkkiz personajda da eyni alınır.
// Tutma yerləri (Grips) və duruşlar (Styles) hər silahın modelində ölçülüb (docs/DESIGN.md).
using System.Collections.Generic;
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.Player
{
    /// <summary>Əlin duruşu: tapança tutacağı, onu dəstəkləyən sol əl, qundağın altı, ön dəstək, daraq, barmaq ucu (patron, sürgü), şüşə (qumbara da),
    /// yumruq (bıçağın dəstəyi, kastet, balta), boş əl, qarmaq (halqanı çəkən barmaq). Yumruq, boş əl və tutacaq sol əldə sağın güzgüsüdür.</summary>
    public enum GripStyle : byte { Grip, Support, Under, Fore, Mag, Pinch, Bottle, Fist, Open, Hook }

    [DefaultExecutionOrder(150)]                 // silahın yeri bu kadr üçün hesablanandan sonra
    public class FpArms : MonoBehaviour
    {
        public Transform GripR, GripL;
        public GripStyle StyleR = GripStyle.Grip, StyleL = GripStyle.Under;
        /// <summary>Duruşun dəyişmə tezliyi (1/s): doldurmada yumşaq, bıçaqda cəld.</summary>
        [System.NonSerialized] public float Rate = 18f;

        // ================================================================ duruşlar (silahın öz oxlarında: x sağ, y yuxarı, z lülə)
        sealed class Style
        {
            public Vector3 Off, F, N; public float Along; public float[] Curl; public Vector3[] Thumb;     // F barmaqların, N ovucun istiqaməti; Curl 4 barmaq x 3 oynaq
            public Style(Vector3 off, Vector3 f, Vector3 n, float along, float[] curl, Vector3[] thumb) { Off = off; F = f; N = n; Along = along; Curl = curl; Thumb = thumb; }
        }
        static readonly Style[] Styles =
        {
            new Style(new Vector3(0.004f, 0f, -0.012f), new Vector3(-0.18f, -0.12f, 1f), new Vector3(-1f, 0f, 0.1f), 0.75f, new[] { 8f, 14f, 10f, 55f, 75f, 40f, 60f, 78f, 40f, 62f, 80f, 40f }, new[] { new Vector3(0.6f, 0.5f, 0.7f), new Vector3(0.85f, 0.5f, 0.2f), new Vector3(0.95f, 0.3f, 0f) }),   // Grip
            new Style(new Vector3(-0.016f, -0.01f, 0.022f), new Vector3(0.35f, -0.35f, 1f), new Vector3(1f, 0.1f, -0.1f), 0.75f, new[] { 50f, 60f, 30f, 55f, 62f, 30f, 58f, 64f, 30f, 60f, 66f, 30f }, new[] { new Vector3(0.6f, 0.35f, 0.7f), new Vector3(0.9f, 0.3f, 0.3f), new Vector3(1f, 0.1f, 0.1f) }),   // Support
            new Style(new Vector3(0.010f, -0.002f, 0f), new Vector3(0.75f, 0.1f, 0.65f), new Vector3(-0.25f, 1f, 0f), 0.75f, new[] { 45f, 45f, 25f, 50f, 50f, 25f, 52f, 52f, 25f, 55f, 55f, 25f }, new[] { new Vector3(0.28f, 0.80f, 0.42f), new Vector3(0.55f, 0.82f, 0.12f), new Vector3(0.88f, 0.45f, 0.05f) }),   // Under
            new Style(new Vector3(-0.006f, 0f, -0.01f), new Vector3(0.2f, 0f, 1f), new Vector3(1f, 0f, 0.1f), 0.75f, new[] { 55f, 75f, 40f, 58f, 78f, 40f, 60f, 80f, 40f, 62f, 82f, 40f }, new[] { new Vector3(0.6f, 0.5f, 0.7f), new Vector3(0.85f, 0.5f, 0.2f), new Vector3(0.95f, 0.3f, 0f) }),   // Fore
            new Style(new Vector3(0f, 0f, 0f), new Vector3(0.35f, 0.55f, 0.75f), new Vector3(1f, -0.25f, -0.2f), 0.75f, new[] { 35f, 45f, 25f, 38f, 48f, 25f, 40f, 50f, 25f, 42f, 52f, 25f }, new[] { new Vector3(0.5f, 0.5f, 0.7f), new Vector3(0.7f, 0.6f, 0.3f), new Vector3(0.75f, 0.6f, 0.1f) }),   // Mag
            new Style(new Vector3(0f, 0f, 0f), new Vector3(0.45f, 0.45f, 0.75f), new Vector3(0.9f, -0.35f, -0.1f), 1.45f, new[] { 30f, 38f, 20f, 34f, 40f, 20f, 45f, 45f, 25f, 50f, 50f, 25f }, new[] { new Vector3(0.7f, 0.55f, 0.4f), new Vector3(0.8f, 0.65f, 0.1f), new Vector3(0.75f, 0.65f, -0.1f) }),   // Pinch
            new Style(new Vector3(0f, 0f, 0f), new Vector3(-0.1f, 0f, 1f), new Vector3(-1f, 0f, 0.1f), 0.75f, new[] { 40f, 45f, 25f, 42f, 48f, 25f, 45f, 50f, 25f, 48f, 52f, 25f }, new[] { new Vector3(0.6f, 0.5f, 0.7f), new Vector3(0.85f, 0.5f, 0.2f), new Vector3(0.95f, 0.3f, 0f) }),   // Bottle
            new Style(new Vector3(0.002f, 0f, -0.006f), new Vector3(-0.12f, 0f, 1f), new Vector3(-1f, 0f, 0.1f), 0.75f, new[] { 58f, 80f, 45f, 60f, 82f, 45f, 62f, 84f, 45f, 64f, 86f, 45f }, new[] { new Vector3(0.75f, 0.5f, 0.45f), new Vector3(0.7f, 0.65f, 0.1f), new Vector3(0.45f, 0.75f, -0.35f) }),   // Fist
            new Style(new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 1f), new Vector3(-1f, 0f, 0f), 0.6f, new[] { 8f, 14f, 10f, 12f, 18f, 12f, 16f, 22f, 14f, 20f, 26f, 16f }, new[] { new Vector3(0.55f, 0.3f, 0.85f), new Vector3(0.8f, 0.3f, 0.5f), new Vector3(0.9f, 0.25f, 0.3f) }),   // Open
            new Style(new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 1f), new Vector3(-1f, 0f, 0f), 1.02f, new[] { 34f, 62f, 50f, 52f, 70f, 45f, 58f, 76f, 45f, 62f, 80f, 45f }, new[] { new Vector3(0.75f, 0.45f, 0.5f), new Vector3(0.85f, 0.5f, 0.15f), new Vector3(0.85f, 0.5f, 0f) }),   // Hook
        };

        // sağ əl (t, h), sol əl (t, h, duruş): t lülənin ucundan qundağa, h modelin dibindən yuxarı (0..1)
        static readonly Dictionary<string, (float rt, float rh, float lt, float lh, GripStyle ls)> Grips = new Dictionary<string, (float, float, float, float, GripStyle)>
        {
            { "ko9", (0.79f, 0.3f, 0.79f, 0.22f, GripStyle.Support) }, { "xinaliq", (0.86f, 0.36f, 0.86f, 0.28f, GripStyle.Support) }, { "beshatan", (0.87f, 0.26f, 0.87f, 0.18f, GripStyle.Support) },
            { "hakim", (0.88f, 0.24f, 0.88f, 0.16f, GripStyle.Support) }, { "plazma", (0.8f, 0.32f, 0.46f, 0.27f, GripStyle.Fore) }, { "plazma2", (0.88f, 0.27f, 0.28f, 0.36f, GripStyle.Under) },
            { "qala14", (0.72f, 0.5f, 0.38f, 0.58f, GripStyle.Under) }, { "olimp", (0.66f, 0.55f, 0.33f, 0.62f, GripStyle.Under) }, { "simsek", (0.58f, 0.4f, 0.2f, 0.6f, GripStyle.Under) },
            { "baki74", (0.89f, 0.45f, 0.33f, 0.66f, GripStyle.Under) }, { "abseron12", (0.685f, 0.42f, 0.28f, 0.62f, GripStyle.Under) }, { "sahdag", (0.65f, 0.28f, 0.32f, 0.52f, GripStyle.Under) },
            { "bayil", (0.73f, 0.64f, 0.41f, 0.75f, GripStyle.Under) }, { "sumqayit", (0.575f, 0.47f, 0.25f, 0.33f, GripStyle.Under) }, { "neft", (0.8f, 0.3f, 0.5f, 0.55f, GripStyle.Under) },
            { "gemiqaya", (0.365f, 0.2f, 0.47f, 0.35f, GripStyle.Fore) }, { "atesgah", (0.62f, 0.27f, 0.27f, 0.66f, GripStyle.Under) }, { "qobustan", (0.69f, 0.36f, 0.215f, 0.33f, GripStyle.Fore) },
            { "sirvan", (0.565f, 0.33f, 0.3f, 0.5f, GripStyle.Under) }, { "lenkeran", (0.69f, 0.48f, 0.3f, 0.6f, GripStyle.Under) }, { "susa", (0.785f, 0.35f, 0.53f, 0.45f, GripStyle.Under) },
            { "goygol", (0.69f, 0.28f, 0.222f, 0.25f, GripStyle.Fore) }, { "pantoqraf", (0.635f, 0.34f, 0.4f, 0.22f, GripStyle.Fore) }, { "xezer", (0.69f, 0.5f, 0.32f, 0.72f, GripStyle.Under) }
        };

        sealed class Side
        {
            public float Sg; public Transform Up, Mid, End; public readonly Transform[] Fing = new Transform[12], Thumb = new Transform[3];
            public Quaternion UpR, MidL, EndL, EndR, B0; public readonly Quaternion[] FingL = new Quaternion[12], ThumbL = new Quaternion[3]; public float Palm, Idx;
            // cari (yumşaldılmış) duruş
            public bool Set; public Quaternion Basis; public Vector3 Off; public float Along; public readonly float[] Curl = new float[12]; public readonly Vector3[] ThumbDir = new Vector3[3];
        }
        Side _r, _l; Transform _pivot; int _frame = -1;
        /// <summary>Hər iki qolun sümükləri tapılıb.</summary>
        public bool Ready { get; private set; }
        /// <summary>Biləyin hədəfindən məsafəsi (m) - test üçün.</summary>
        public float Miss { get; private set; }

        void LateUpdate() => Solve();

        public void Solve()
        {
            float k = Application.isPlaying ? 1f - Mathf.Exp(-Time.deltaTime * Rate) : 1f;
            if (Application.isPlaying) { if (_frame == Time.frameCount) return; _frame = Time.frameCount; }
            Miss = 0f; Reach(_r, GripR, StyleR, k); Reach(_l, GripL, StyleL, k);
        }

        void Reach(Side s, Transform goal, GripStyle style, float blend)
        {
            if (s == null || goal == null || goal.parent == null || !goal.gameObject.activeInHierarchy) return;
            // 1) duruş: tutacaq dəyişəndə əl bir anda yox, yumşaq dönür
            var st = Styles[(int)style]; bool flip = s.Sg < 0f && (style == GripStyle.Grip || style >= GripStyle.Fist);        // qoşa tapança, bıçaq, boş əl: sol əl sağın güzgüsüdür
            Vector3 M(Vector3 v) => flip ? new Vector3(-v.x, v.y, v.z) : v;
            var basis = Quaternion.LookRotation(M(st.F), M(st.N)); if (!s.Set) { blend = 1f; s.Set = true; }
            s.Basis = Quaternion.Slerp(blend >= 1f ? basis : s.Basis, basis, blend); s.Off = Vector3.Lerp(s.Off, M(st.Off), blend); s.Along = Mathf.Lerp(s.Along, st.Along, blend);
            for (int i = 0; i < 12; i++) s.Curl[i] = Mathf.Lerp(s.Curl[i], st.Curl[i], blend);
            for (int i = 0; i < 3; i++) s.ThumbDir[i] = Vector3.Lerp(s.ThumbDir[i], st.Thumb[i], blend);

            // 2) T-poza bərpa olunur, çiyin həmişə eyni yerdədir
            var root = transform.rotation; var rig = goal.parent.rotation;
            s.Up.rotation = root * s.UpR; s.Mid.localRotation = s.MidL; s.End.localRotation = s.EndL;
            for (int i = 0; i < 12; i++) if (s.Fing[i]) s.Fing[i].localRotation = s.FingL[i];
            for (int i = 0; i < 3; i++) if (s.Thumb[i]) s.Thumb[i].localRotation = s.ThumbL[i];
            Vector3 a = _pivot.TransformPoint(new Vector3(0.19f * s.Sg, -0.24f, -0.10f)); s.Up.position = a;

            // 3) bilək: ovucun ortası tutacaqda olsun
            var b1 = rig * s.Basis; Vector3 f = b1 * Vector3.forward, n = b1 * Vector3.up, side = Vector3.Cross(f, n);
            Vector3 t = goal.position + rig * s.Off - f * (s.Palm * s.Along) - n * 0.030f;
            float lab = (s.Mid.position - a).magnitude, lcb = (s.End.position - s.Mid.position).magnitude, d = (t - a).magnitude, max = (lab + lcb) * 0.97f;
            if (d > max) { a += (t - a) * (1f - max / d); s.Up.position = a; d = max; }                          // uzaq tutacaq: çiyin irəli verilir (kadrdan kənardadır)
            d = Mathf.Max(d, Mathf.Abs(lab - lcb) + 0.02f);
            var dir = (t - a).normalized; float x = (lab * lab - lcb * lcb + d * d) / (2f * d), h = Mathf.Sqrt(Mathf.Max(0f, lab * lab - x * x));
            var pole = _pivot.TransformDirection(new Vector3(0.35f * s.Sg, -1f, -0.1f)); pole = (pole - dir * Vector3.Dot(pole, dir)).normalized;
            var elbow = a + dir * x + pole * h;
            s.Up.rotation = Quaternion.FromToRotation(s.Mid.position - a, elbow - a) * s.Up.rotation;
            s.Mid.rotation = Quaternion.FromToRotation(s.End.position - s.Mid.position, t - s.Mid.position) * s.Mid.rotation;

            // 4) əlin dönməsi: burulmanın yarısını bilək, yarısını qol götürür
            var want = b1 * Quaternion.Inverse(s.B0) * s.EndR; var q = want * Quaternion.Inverse(s.End.rotation); var ax = (s.End.position - s.Mid.position).normalized;
            float tw = Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(q.x * ax.x + q.y * ax.y + q.z * ax.z, q.w) * Mathf.Rad2Deg);
            s.Mid.rotation = Quaternion.AngleAxis(tw * 0.5f, ax) * s.Mid.rotation; s.End.rotation = want; Miss = Mathf.Max(Miss, (s.End.position - t).magnitude);

            // 5) barmaqlar
            for (int j = 0; j < 4; j++)
            {
                float c = 0f;
                for (int i = 0; i < 3; i++) { c += s.Curl[j * 3 + i]; Aim(s.Fing[j * 3 + i], Quaternion.AngleAxis(c, side) * f); }
            }
            for (int i = 0; i < 3; i++) Aim(s.Thumb[i], f * s.ThumbDir[i].x + n * s.ThumbDir[i].y + side * (s.ThumbDir[i].z * s.Idx));
        }

        static void Aim(Transform b, Vector3 dir)
        {
            if (b == null || b.childCount == 0) return;
            b.rotation = Quaternion.FromToRotation(b.GetChild(0).position - b.position, dir) * b.rotation;
        }

        static Side Measure(Animator an, bool left)
        {
            HumanBodyBones B(HumanBodyBones l, HumanBodyBones r) => left ? l : r;
            var s = new Side { Sg = left ? -1f : 1f };
            s.Up = an.GetBoneTransform(B(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm)); s.Mid = an.GetBoneTransform(B(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm)); s.End = an.GetBoneTransform(B(HumanBodyBones.LeftHand, HumanBodyBones.RightHand));
            if (s.Up == null || s.Mid == null || s.End == null) return null;
            int t0 = (int)B(HumanBodyBones.LeftThumbProximal, HumanBodyBones.RightThumbProximal);              // sıra: baş, şəhadət, orta, adsız, çeçələ - hərəsi 3 sümük
            for (int i = 0; i < 3; i++) s.Thumb[i] = an.GetBoneTransform((HumanBodyBones)(t0 + i));
            for (int i = 0; i < 12; i++) s.Fing[i] = an.GetBoneTransform((HumanBodyBones)(t0 + 3 + i));
            Transform ind = s.Fing[0], mid = s.Fing[3] ? s.Fing[3] : ind, pky = s.Fing[9] ? s.Fing[9] : s.Fing[6];
            var inv = Quaternion.Inverse(an.transform.rotation); Vector3 f, ac;
            if (mid != null) { f = inv * (mid.position - s.End.position); s.Palm = f.magnitude; } else { f = inv * (s.End.position - s.Mid.position); s.Palm = 0.10f; }
            f.Normalize(); ac = ind != null && pky != null && ind != pky ? inv * (ind.position - pky.position) : Vector3.forward;
            var n = Vector3.Cross(f, ac).normalized; if (n.y > 0f) n = -n;                                       // T-pozada ovuc yerə baxır
            s.B0 = Quaternion.LookRotation(f, n); s.Idx = Vector3.Dot(Vector3.Cross(f, n), ac) >= 0f ? 1f : -1f;
            s.UpR = inv * s.Up.rotation; s.EndR = inv * s.End.rotation; s.MidL = s.Mid.localRotation; s.EndL = s.End.localRotation;
            for (int i = 0; i < 12; i++) if (s.Fing[i]) s.FingL[i] = s.Fing[i].localRotation;
            for (int i = 0; i < 3; i++) if (s.Thumb[i]) s.ThumbL[i] = s.Thumb[i].localRotation;
            return s;
        }

        /// <summary>Qolları kameranın altına yerləşdirir: baş sümüyü pivotun bir az arxasında, model kamera ilə eyni istiqamətdə.</summary>
        public static FpArms Rig(GameObject prefab, Transform pivot)
        {
            if (prefab == null || pivot == null) return null;
            var root = Instantiate(prefab, pivot, false);
            root.name = "FpArms";
            root.transform.localRotation = Quaternion.identity;
            root.transform.localPosition = Vector3.zero;
            foreach (var c in root.GetComponentsInChildren<Collider>()) DestroyImmediate(c);
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;   // sərhəd qutusu kameranın arxasında qalsa da görünsün
            }
            var anim = root.GetComponentInChildren<Animator>();
            if (anim == null || !anim.isHuman) { if (Application.isPlaying) Destroy(root); else DestroyImmediate(root); return null; }
            // animator işləməyə başlamayıb: sümüklər T-pozadadır, ölçülər buradan götürülür; sonra söndürülür (duruşu Solve qurur)
            var arms = anim.gameObject.GetComponent<FpArms>();
            if (arms == null) arms = anim.gameObject.AddComponent<FpArms>();
            arms._pivot = pivot; arms._r = Measure(anim, false);
            if (arms._r == null) { anim.Rebind(); arms._r = Measure(anim, false); }
            arms._l = Measure(anim, true); arms.Ready = arms._r != null && arms._l != null;
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            anim.applyRootMotion = false; anim.enabled = false;
            if (head != null)
            {
                // göz başın mərkəzindən ~9 sm yuxarı/irəli: kamera orda olsun, bədən bir az arxada
                var eye = head.position + root.transform.up * 0.08f + root.transform.forward * 0.06f;
                root.transform.position += pivot.position - eye - pivot.forward * 0.04f;
                head.localScale = Vector3.zero;              // baş/saç kameranın içində görünməsin
            }
            return arms;
        }

        /// <summary>Silahın tutacaq nöqtələri (ovucun ortası): ölçülmüş cədvəldən, tanınmayan modeldə sərhədlərdən.</summary>
        public static GripStyle MakeGrips(Transform view, WeaponDef d, out Transform gripR, out Transform gripL)
        {
            var b = LocalBounds(view); bool pistol = d != null && d.Class == WeaponClass.Pistol;
            if (d == null || !Grips.TryGetValue(d.Key, out var g)) g = pistol ? (0.80f, 0.32f, 0.80f, 0.24f, GripStyle.Support) : (0.68f, 0.40f, 0.33f, 0.60f, GripStyle.Under);
            Transform At(string n, float t, float h)
            {
                var x = new GameObject(n).transform; x.SetParent(view, false);
                x.localPosition = new Vector3(b.center.x, b.min.y + h * b.size.y, b.max.z - t * b.size.z); return x;
            }
            gripR = At("GripR", g.rt, g.rh); gripL = At("GripL", g.lt, g.lh);
            return g.ls;
        }

        public static Bounds LocalBounds(Transform view)
        {
            bool any = false; var bb = new Bounds();
            foreach (var mf in view.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || mf.name.Contains("LOD1") || mf.name.Contains("LOD2")) continue;
                var m = view.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = m.MultiplyPoint3x4(c);
                    if (!any) { bb = new Bounds(p, Vector3.zero); any = true; } else bb.Encapsulate(p);
                }
            }
            return any ? bb : new Bounds(new Vector3(0, 0, 0.3f), new Vector3(0.06f, 0.15f, 0.6f));
        }
    }
}
