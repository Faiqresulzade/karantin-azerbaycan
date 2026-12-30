// Karantin Azərbaycan - humanoid (Mixamo) zombi modelindən işləmə vaxtı ragdoll (partlayışla ölüm: klassik kimi havaya atılma).
// Hazır ragdoll prefabı yoxdur: ölüm anında 11 sümüyə Rigidbody + kollayder + CharacterJoint əlavə olunur, Animator söndürülür.
// Eyni anda ən çox MaxActive (zəif telefonda 3) fizika ragdoll-u; qalanlar adi ölüm animasiyası ilə yıxılır.
// Qurulması bahadır (~33 komponent), ona görə bir kadrda ən çox 1-2 bədən (TakeFrame); qalanı növbəti kadrda.
// Hovuzdan qayıdanda Remove: əlavə olunan komponentlər silinir, qatlar bərpa olunur, Animator yenidən qurulur.
using System.Collections.Generic;
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.Zombies
{
    public static class RagdollKit
    {
        public const int MaxActive = 8;
        static int Limit => PerfTiers.Level == 0 ? 3 : MaxActive;
        const float SleepAfter = 3.6f;
        static int _active;

        public sealed class Handle
        {
            public Animator Anim;
            public readonly List<Component> Added = new List<Component>();
            public readonly List<(GameObject go, int layer)> Layers = new List<(GameObject, int)>();
            public readonly List<Rigidbody> Bodies = new List<Rigidbody>();
            public readonly List<(Transform t, Vector3 p, Quaternion r)> Pose = new List<(Transform, Vector3, Quaternion)>();
            public float SleepAt;
            public bool Asleep;
        }

        // sümük, valideyn (ragdoll içində), uşaq (istiqamət/uzunluq üçün), kütlə payı, növ
        static readonly (HumanBodyBones bone, HumanBodyBones parent, HumanBodyBones child, float mass, int shape)[] Spec =
        {
            (HumanBodyBones.Hips,          HumanBodyBones.LastBone,      HumanBodyBones.Spine,         0.20f, 0),   // 0 = qutu
            (HumanBodyBones.Chest,         HumanBodyBones.Hips,          HumanBodyBones.Neck,          0.20f, 0),
            (HumanBodyBones.Head,          HumanBodyBones.Chest,         HumanBodyBones.LastBone,      0.08f, 2),   // 2 = kürə
            (HumanBodyBones.LeftUpperArm,  HumanBodyBones.Chest,         HumanBodyBones.LeftLowerArm,  0.05f, 1),   // 1 = kapsul
            (HumanBodyBones.LeftLowerArm,  HumanBodyBones.LeftUpperArm,  HumanBodyBones.LeftHand,      0.04f, 1),
            (HumanBodyBones.RightUpperArm, HumanBodyBones.Chest,         HumanBodyBones.RightLowerArm, 0.05f, 1),
            (HumanBodyBones.RightLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightHand,     0.04f, 1),
            (HumanBodyBones.LeftUpperLeg,  HumanBodyBones.Hips,          HumanBodyBones.LeftLowerLeg,  0.09f, 1),
            (HumanBodyBones.LeftLowerLeg,  HumanBodyBones.LeftUpperLeg,  HumanBodyBones.LeftFoot,      0.06f, 1),
            (HumanBodyBones.RightUpperLeg, HumanBodyBones.Hips,          HumanBodyBones.RightLowerLeg, 0.09f, 1),
            (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightFoot,     0.06f, 1),
        };

        public static int Active => _active;
        public static bool Full => _active >= Limit;

        static int _frame = -1, _frameLeft;
        /// <summary>Bu kadrda daha bir ragdoll qurmaq olarmı (bir partlayışda çox ölüm kadrı dondurmasın).</summary>
        public static bool TakeFrame()
        {
            if (_frame != Time.frameCount) { _frame = Time.frameCount; _frameLeft = PerfTiers.Level == 0 ? 1 : 2; }
            if (_frameLeft <= 0) return false;
            _frameLeft--; return true;
        }

        /// <summary>Ragdoll qurur və sürətlə atır. Humanoid deyilsə və ya limit dolubsa null.</summary>
        public static Handle Build(Animator anim, Vector3 velocity, float totalMass = 70f)
        {
            if (anim == null || !anim.isHuman || anim.avatar == null || !anim.avatar.isValid || Full) return null;
            var h = new Handle { Anim = anim };
            var bodies = new Dictionary<HumanBodyBones, Rigidbody>();
            foreach (var s in Spec)
            {
                var t = anim.GetBoneTransform(s.bone);
                if (t == null && s.bone == HumanBodyBones.Chest) t = anim.GetBoneTransform(HumanBodyBones.Spine);
                if (t == null || t.lossyScale.sqrMagnitude < 1e-6f) continue;           // qopmuş (sıfır miqyas) əza ragdoll-a girmir
                h.Layers.Add((t.gameObject, t.gameObject.layer));
                h.Pose.Add((t, t.localPosition, t.localRotation));
                t.gameObject.layer = Layers.IgnoreRaycast;                                 // güllə/oyunçu ilə toqquşmasın, yerə düşsün
                var rb = t.gameObject.GetComponent<Rigidbody>();
                if (rb == null) { rb = t.gameObject.AddComponent<Rigidbody>(); h.Added.Add(rb); }
                rb.mass = Mathf.Max(0.5f, totalMass * s.mass);
                rb.linearDamping = 0.05f; rb.angularDamping = 0.6f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.isKinematic = false;
                bodies[s.bone] = rb; h.Bodies.Add(rb);

                Vector3 toChild = Vector3.zero;
                var ct = s.child != HumanBodyBones.LastBone ? anim.GetBoneTransform(s.child) : null;
                if (ct != null) toChild = t.InverseTransformPoint(ct.position);
                float len = toChild.magnitude;
                float sc = Mathf.Max(1e-4f, t.lossyScale.x);
                Collider col;
                if (s.shape == 2)
                {
                    var sph = t.gameObject.AddComponent<SphereCollider>();
                    sph.radius = 0.11f / sc; sph.center = new Vector3(0f, 0.08f / sc, 0f);
                    col = sph;
                }
                else if (s.shape == 1 && len > 1e-4f)
                {
                    var cap = t.gameObject.AddComponent<CapsuleCollider>();
                    var a = toChild / len;
                    cap.direction = Mathf.Abs(a.x) > Mathf.Abs(a.y) ? (Mathf.Abs(a.x) > Mathf.Abs(a.z) ? 0 : 2) : (Mathf.Abs(a.y) > Mathf.Abs(a.z) ? 1 : 2);
                    cap.center = toChild * 0.5f;
                    cap.height = len;
                    cap.radius = Mathf.Clamp(len * 0.2f, 0.035f / sc, 0.09f / sc);
                    col = cap;
                }
                else
                {
                    var box = t.gameObject.AddComponent<BoxCollider>();
                    float l = len > 1e-4f ? len : 0.2f / sc;
                    box.size = new Vector3(0.3f / sc, Mathf.Max(l, 0.15f / sc), 0.2f / sc);
                    box.center = len > 1e-4f ? toChild * 0.5f : Vector3.zero;
                    col = box;
                }
                h.Added.Add(col);
            }
            if (!bodies.ContainsKey(HumanBodyBones.Hips)) { Remove(h); return null; }
            foreach (var s in Spec)
            {
                if (s.parent == HumanBodyBones.LastBone || !bodies.TryGetValue(s.bone, out var rb)) continue;
                var parent = s.parent;
                if (!bodies.TryGetValue(parent, out var prb) && parent == HumanBodyBones.Chest) bodies.TryGetValue(HumanBodyBones.Hips, out prb);
                if (prb == null) continue;
                var j = rb.gameObject.AddComponent<CharacterJoint>();
                j.connectedBody = prb;
                j.enablePreprocessing = false;
                bool knee = s.bone == HumanBodyBones.LeftLowerLeg || s.bone == HumanBodyBones.RightLowerLeg || s.bone == HumanBodyBones.LeftLowerArm || s.bone == HumanBodyBones.RightLowerArm;
                j.lowTwistLimit = new SoftJointLimit { limit = knee ? -5f : -30f };
                j.highTwistLimit = new SoftJointLimit { limit = knee ? 110f : 40f };
                j.swing1Limit = new SoftJointLimit { limit = knee ? 5f : 45f };
                j.swing2Limit = new SoftJointLimit { limit = s.bone == HumanBodyBones.Head ? 35f : 30f };
                h.Added.Insert(0, j);                                                     // Remove: əvvəl oynaqlar silinir
            }
            anim.enabled = false;
            foreach (var rb in h.Bodies)
            {
                rb.linearVelocity = velocity * Random.Range(0.85f, 1.15f);
                rb.angularVelocity = Random.insideUnitSphere * 6f;
            }
            h.SleepAt = Time.time + SleepAfter;
            _active++;
            return h;
        }

        /// <summary>Uçuş bitəndən sonra fizikanı dondurur (CPU), cəsəd olduğu yerdə qalır.</summary>
        public static void Tick(Handle h)
        {
            if (h == null || h.Asleep || Time.time < h.SleepAt) return;
            h.Asleep = true; _active = Mathf.Max(0, _active - 1);
            foreach (var rb in h.Bodies) if (rb) rb.isKinematic = true;
            foreach (var c in h.Added) if (c is Collider col && col) col.enabled = false;
        }

        public static void Remove(Handle h)
        {
            if (h == null) return;
            if (!h.Asleep) { h.Asleep = true; _active = Mathf.Max(0, _active - 1); }
            foreach (var c in h.Added) if (c) Object.DestroyImmediate(c);
            h.Added.Clear(); h.Bodies.Clear();
            foreach (var (go, layer) in h.Layers) if (go) go.layer = layer;
            h.Layers.Clear();
            foreach (var (t, p, r) in h.Pose) if (t) t.SetLocalPositionAndRotation(p, r);      // model təkrar işlənir: oynaqların sürüşməsi qalmasın
            h.Pose.Clear();
            if (h.Anim) { h.Anim.enabled = true; h.Anim.Rebind(); h.Anim.Update(0f); }
        }
    }
}
