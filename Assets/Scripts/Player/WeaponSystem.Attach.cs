// Karantin Azərbaycan - silah əlavələri: hər yuvada bir əlavə (8 bit), gücləndiricidə təkrar gücləndirmə, lazer şüası.
// Effektlərin rəqəmləri Attachments-dadır; atəş/doldurma/nişan kodu onları buradan oxuyur.
using BakuQuarantine.Core;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public partial class WeaponSystem
    {
        /// <summary>Yuvaların əlavələri: yuva i üçün bitlər i*8..i*8+7.</summary>
        public readonly NetworkVariable<int> AttachPacked = new NetworkVariable<int>(0, AllR, OwnerW);

        public Attachment SlotAttach(int slot) => slot < 0 || slot > 2 ? Attachment.None : (Attachment)((AttachPacked.Value >> (slot * 8)) & 0xFF);
        public Attachment AttachOf(int id)
        {
            if (id < 0) return Attachment.None;
            for (int i = 0; i < 3; i++) if (SlotWeapon(i) == id) return SlotAttach(i);
            return Attachment.None;
        }
        /// <summary>Əldəki silahın əlavəsi (yıxılmış haldakı tapançada yoxdur).</summary>
        public Attachment CurrentAttach => LastStand ? Attachment.None : AttachOf(CurrentWeaponId);

        static int WithAttach(int packed, int slot, Attachment a) => (packed & ~(0xFF << (slot * 8))) | ((int)a << (slot * 8));
        void SetSlotAttach(int slot, Attachment a)
        {
            int v = WithAttach(AttachPacked.Value, slot, a);
            if (v != AttachPacked.Value) AttachPacked.Value = v;
        }

        // gücləndiricidə olan silahın patronu (təkrar gücləndirmə patron doldurmur - BO2)
        int _stashId = -1, _stashClip, _stashReserve;
        void StashAmmo(int id) { var a = Ammo(id); _stashId = id; _stashClip = a.clip; _stashReserve = a.reserve; }

        /// <summary>Təkrar gücləndirilmiş silah qayıdır: əlavə taxılıb, patron olduğu kimi.</summary>
        [Rpc(SendTo.Owner)]
        public void GrantRepackRpc(int id, byte attach)
        {
            int slot = PlaceWeapon(id, true);
            SetSlotAttach(slot, (Attachment)attach);
            if (_stashId == id) { var a = Ammo(id); a.clip = _stashClip; a.reserve = _stashReserve; }
            _stashId = -1;
            GameEvents.LocalWeapon(id, true);
        }

        /// <summary>Mükafat: əldəki gücləndirilmiş silaha əlavə taxılır (silah dəyişmir).</summary>
        [Rpc(SendTo.Owner)]
        public void FitAttachRpc(int id, byte attach)
        {
            for (int i = 0; i < 3; i++) if (SlotWeapon(i) == id) { SetSlotAttach(i, (Attachment)attach); return; }
        }

        // ---------------------------------------------------------------- silah şkafı (patron telefonda saxlanır, şkaf patron doldurmur)
        /// <param name="takeId">şkafdan götürülən (-1 = yox)</param><param name="storeId">şkafa qoyulan (-1 = yox)</param>
        [Rpc(SendTo.Owner)]
        public void LockerRpc(int takeId, bool takeUpg, byte takeAttach, int storeId)
        {
            int clip = Profile.LockerClip, res = Profile.LockerReserve;
            if (storeId >= 0 && HasWeapon(storeId))
            {
                var a = Ammo(storeId); Profile.LockerClip = a.clip; Profile.LockerReserve = a.reserve;
                if (takeId < 0) RemoveWeaponRpc(storeId);          // götürüləndə yerinə yenisi gəlir
            }
            if (takeId >= 0)
            {
                int slot = PlaceWeapon(takeId, takeUpg);
                SetSlotAttach(slot, (Attachment)takeAttach);
                var a = Ammo(takeId); a.clip = Mathf.Clamp(clip, 0, a.clip); a.reserve = Mathf.Clamp(res, 0, a.reserve);
                GameEvents.LocalWeapon(takeId, takeUpg);
            }
            Profile.Save();
        }

        // ---------------------------------------------------------------- lazer (yalnız sahibin ekranında)
        LineRenderer _laser; Transform _laserDot; Material _laserMat;

        void UpdateAttachVisual()
        {
            bool on = CurrentAttach == Attachment.Laser && _view != null && _muzzle != null && _view.gameObject.activeInHierarchy
                      && !_motor.IsSprinting && !IsSwitching && !IsDrinking && !IsReloading && !HandsBusy && !_motor.IsMantling;
            if (!on)
            {
                if (_laser != null && _laser.enabled) { _laser.enabled = false; _laserDot.gameObject.SetActive(false); }
                return;
            }
            if (_laser == null) BuildLaser();
            _laser.enabled = true;
            var cam = _ctrl.Cam.transform;
            bool hit = Physics.Raycast(cam.position, cam.forward, out var h, 40f, _shotMask, QueryTriggerInteraction.Ignore);
            var end = hit ? h.point : cam.position + cam.forward * 40f;
            _laser.SetPosition(0, _muzzle.position); _laser.SetPosition(1, end);
            if (_laserDot.gameObject.activeSelf != hit) _laserDot.gameObject.SetActive(hit);
            if (hit)
            {
                _laserDot.position = h.point + h.normal * 0.01f;
                _laserDot.localScale = Vector3.one * Mathf.Clamp(h.distance * 0.006f, 0.012f, 0.09f);
            }
        }

        void BuildLaser()
        {
            var em = Resources.Load<Material>("FX/M_Emissive");
            if (em) { _laserMat = new Material(em); _laserMat.SetColor("_BaseColor", new Color(1f, 0.08f, 0.05f)); _laserMat.SetColor("_EmissionColor", new Color(1f, 0.05f, 0.03f) * 5f); }
            var go = new GameObject("Laser"); go.transform.SetParent(transform, false);
            _laser = go.AddComponent<LineRenderer>();
            _laser.positionCount = 2; _laser.useWorldSpace = true; _laser.startWidth = 0.004f; _laser.endWidth = 0.012f;
            _laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; _laser.receiveShadows = false;
            if (_laserMat) _laser.sharedMaterial = _laserMat;
            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(dot.GetComponent<Collider>()); dot.name = "LaserDot"; dot.layer = Layers.IgnoreRaycast;
            dot.transform.SetParent(transform, false);
            var r = dot.GetComponent<Renderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (_laserMat) r.sharedMaterial = _laserMat;
            _laserDot = dot.transform;
        }

        public override void OnDestroy()
        {
            if (_laserMat) Destroy(_laserMat);
            base.OnDestroy();
        }
    }
}
