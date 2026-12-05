// Baku Quarantine - birinci şəxs qollar (BO2 kimi əllər silahda). Mənbə: oyunçunun öz Mixamo personajı (Resources/Characters/Arms/<açar>),
// "tüfəng nişan" / "tapança" pozası + Humanoid IK: əllər silahın tutacaq nöqtələrinə (GripR/GripL) çəkilir, ona görə silah prosedur
// hərəkət edəndə (geri təpmə, qaçış, doldurma) əllər onunla gedir. Baş sümüyü gizlədilir, kamera gözün yerindədir.
using UnityEngine;

namespace BakuQuarantine.Player
{
    public class FpArms : MonoBehaviour
    {
        public Transform GripR, GripL;
        [Range(0, 1)] public float Weight = 1f;
        Animator _anim;
        static readonly int P_Pistol = Animator.StringToHash("Pistol"), P_Sprint = Animator.StringToHash("Sprint");

        public Animator Anim => _anim;

        void Awake() => _anim = GetComponent<Animator>();

        // Öz iki sümüklü IK-mız (Animator IK əvəzinə): LateUpdate-də animasiyadan sonra işləyir, redaktorda da (kadr çəkiləndə)
        // Solve() ilə çağırılır. Dirsək animasiyadakı istiqamətdə bükülür, əl tutacaq nöqtəsinə çəkilir.
        void LateUpdate() => Solve();

        public void Solve()
        {
            if (_anim == null || !_anim.isHuman || Weight <= 0f) return;
            Reach(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, GripR);
            Reach(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, GripL);
        }

        void Reach(HumanBodyBones ub, HumanBodyBones mb, HumanBodyBones eb, Transform goal)
        {
            if (goal == null || !goal.gameObject.activeInHierarchy) return;
            Transform up = _anim.GetBoneTransform(ub), mid = _anim.GetBoneTransform(mb), end = _anim.GetBoneTransform(eb);
            if (up == null || mid == null || end == null) return;
            Vector3 a = up.position, b = mid.position, c = end.position;
            Vector3 t = Vector3.Lerp(c, goal.position, Weight);
            float lab = (b - a).magnitude, lcb = (c - b).magnitude;
            if (lab < 1e-4f || lcb < 1e-4f) return;
            float lat = Mathf.Clamp((t - a).magnitude, 1e-3f, lab + lcb - 1e-3f);
            float ac_ab0 = Angle(c - a, b - a), ba_bc0 = Angle(a - b, c - b);
            float ac_ab1 = Mathf.Acos(Mathf.Clamp((lcb * lcb - lab * lab - lat * lat) / (-2f * lab * lat), -1f, 1f));
            float ba_bc1 = Mathf.Acos(Mathf.Clamp((lat * lat - lab * lab - lcb * lcb) / (-2f * lab * lcb), -1f, 1f));
            Vector3 axis = Vector3.Cross(c - a, b - a);
            if (axis.sqrMagnitude < 1e-8f) axis = Vector3.Cross(c - a, -transform.up);   // qol düzdürsə dirsək aşağı bükülsün
            axis.Normalize();
            up.rotation = Quaternion.AngleAxis((ac_ab1 - ac_ab0) * Mathf.Rad2Deg, axis) * up.rotation;
            mid.rotation = Quaternion.AngleAxis((ba_bc1 - ba_bc0) * Mathf.Rad2Deg, axis) * mid.rotation;
            up.rotation = Quaternion.FromToRotation(end.position - a, t - a) * up.rotation;
        }

        static float Angle(Vector3 x, Vector3 y) => Mathf.Acos(Mathf.Clamp(Vector3.Dot(x.normalized, y.normalized), -1f, 1f));

        public void SetPose(bool pistol, bool sprint)
        {
            if (_anim == null || _anim.runtimeAnimatorController == null) return;
            _anim.SetBool(P_Pistol, pistol);
            _anim.SetBool(P_Sprint, sprint);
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
            if (anim == null) { if (Application.isPlaying) Destroy(root); else DestroyImmediate(root); return null; }
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.applyRootMotion = false;
            var arms = anim.gameObject.GetComponent<FpArms>();
            if (arms == null) arms = anim.gameObject.AddComponent<FpArms>();
            arms._anim = anim;
            anim.Update(0f);
            var head = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head != null)
            {
                // göz başın mərkəzindən ~9 sm yuxarı/irəli: kamera orda olsun, bədən bir az arxada
                var eye = head.position + root.transform.up * 0.08f + root.transform.forward * 0.06f;
                root.transform.position += pivot.position - eye - pivot.forward * 0.04f;
                head.localScale = Vector3.zero;              // baş/saç kameranın içində görünməsin
            }
            return arms;
        }

        /// <summary>Silah modelinin (LOD0) yerli sərhədlərindən tutacaq nöqtələri: sağ əl tapança tutacağında, sol əl ön tərəfdə.</summary>
        public static void MakeGrips(Transform view, bool pistol, out Transform gripR, out Transform gripL)
        {
            var b = LocalBounds(view);
            float L = b.size.z, H = b.size.y;
            gripR = new GameObject("GripR").transform; gripR.SetParent(view, false);
            gripL = new GameObject("GripL").transform; gripL.SetParent(view, false);
            if (pistol)
            {
                gripR.localPosition = new Vector3(b.center.x + 0.005f, b.min.y + H * 0.3f, b.min.z + L * 0.22f);
                gripL.localPosition = new Vector3(b.center.x - 0.03f, b.min.y + H * 0.22f, b.min.z + L * 0.2f);
            }
            else
            {
                // real ölçülər: tapança tutacağı stokdan ~25-30 sm, ön əl ~45-50 sm (insan qolunun çatdığı qədər)
                gripR.localPosition = new Vector3(b.center.x + 0.01f, b.min.y + H * 0.35f, b.min.z + Mathf.Min(0.3f, L * 0.32f));
                gripL.localPosition = new Vector3(b.center.x - 0.02f, b.min.y + H * 0.45f, b.min.z + Mathf.Min(0.5f, L * 0.62f));
            }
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
