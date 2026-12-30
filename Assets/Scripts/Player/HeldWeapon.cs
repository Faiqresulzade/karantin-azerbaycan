// Karantin Azərbaycan - üçüncü şəxsdə əldə görünən silah: yoldaşların əlində və mağaza kadrlarında. Dünya modeli (Weapons/<key>/World)
// hər kadr iki ovucun arasına qoyulur: arxa tutacaq sağ ovucda, lülə sol ovuca doğru. Yalnız Humanoid modeldə işləyir.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public sealed class HeldWeapon
    {
        readonly Animator _an; readonly Transform _parent, _palmR, _palmL; readonly Vector3 _offR, _offL;
        Transform _gun, _muzzle; Vector3 _gripR, _axis = Vector3.forward; int _id = int.MinValue; bool _upg;

        public Transform Muzzle => _muzzle;
        public Transform Gun => _gun;
        public bool Valid => _palmR != null && _palmL != null;

        public HeldWeapon(Animator an, Transform parent)
        {
            _an = an; _parent = parent;
            if (an == null || !an.isHuman) return;
            _palmR = Palm(HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightHand, out _offR);
            _palmL = Palm(HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftHand, out _offL);
        }

        /// <summary>Ovucun ortası: orta barmağın kökü (yoxdursa biləkdən 8 sm qabaq).</summary>
        Transform Palm(HumanBodyBones finger, HumanBodyBones hand, out Vector3 off)
        {
            off = Vector3.zero; var t = _an.GetBoneTransform(finger); if (t != null) return t;
            var h = _an.GetBoneTransform(hand); if (h == null) return null;
            var low = _an.GetBoneTransform(hand == HumanBodyBones.RightHand ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            if (low != null) off = h.InverseTransformPoint(h.position + (h.position - low.position).normalized * 0.08f);
            return h;
        }

        public void Set(WeaponDef d, bool upg)
        {
            if (d == null || !Valid || d.Id == _id && upg == _upg) return;
            _id = d.Id; _upg = upg; if (_gun) Object.Destroy(_gun.gameObject); _gun = null; _muzzle = null;
            var src = ArtLibrary.WeaponWorld(d); if (src == null) return;
            _gun = new GameObject("Held_" + d.Key).transform; _gun.SetParent(_parent, false);
            var ls = _parent.lossyScale; _gun.localScale = new Vector3(1f / Mathf.Max(1e-3f, ls.x), 1f / Mathf.Max(1e-3f, ls.y), 1f / Mathf.Max(1e-3f, ls.z));
            var m = Object.Instantiate(src, _gun, false); m.transform.localPosition = Vector3.zero;
            foreach (var c in m.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            foreach (var a in m.GetComponentsInChildren<Animator>()) a.enabled = false;
            if (upg) WeaponSystem.AddCamo(m);
            foreach (var t in m.GetComponentsInChildren<Transform>(true)) if (t.name == "Muzzle" || t.name == "muzzle") { _muzzle = t; break; }
            FpArms.MakeGrips(_gun, d, out var gr, out var gl);
            _gripR = gr.localPosition; var axis = gl.localPosition - gr.localPosition;
            _axis = d.Class != WeaponClass.Pistol && axis.magnitude > 0.18f && axis.z > 0f ? axis.normalized : Vector3.forward;      // qısa silahda iki tutacaq yan-yanadır: lülə oxu işlənir
            Object.Destroy(gr.gameObject); Object.Destroy(gl.gameObject);
            if (_muzzle == null) { var b = FpArms.LocalBounds(_gun); _muzzle = new GameObject("Muzzle").transform; _muzzle.SetParent(_gun, false); _muzzle.localPosition = new Vector3(b.center.x, b.max.y - 0.03f, b.max.z); }
        }

        /// <summary>Animasiyadan sonra (LateUpdate). loose - sol əl başqa işdədir: silah sağ əldə əvvəlki istiqamətini saxlayır.</summary>
        public void Tick(bool loose = false)
        {
            if (_gun == null || !Valid) return;
            if (loose) { var keep = _parent.rotation * _lastRot; _gun.SetPositionAndRotation(_palmR.TransformPoint(_offR) - keep * _gripR, keep); return; }
            Vector3 r = _palmR.TransformPoint(_offR), l = _palmL.TransformPoint(_offL), dir = l - r;
            if (dir.sqrMagnitude < 1e-4f) dir = _parent.forward;
            var rot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(_axis, Vector3.up));
            _gun.SetPositionAndRotation(r - rot * _gripR, rot); _lastRot = Quaternion.Inverse(_parent.rotation) * rot;
        }
        Quaternion _lastRot = Quaternion.identity;

        public void Clear() { if (_gun) Object.Destroy(_gun.gameObject); _gun = null; _id = int.MinValue; }
    }
}
