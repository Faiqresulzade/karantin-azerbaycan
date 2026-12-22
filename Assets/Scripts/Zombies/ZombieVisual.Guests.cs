// Karantin Azərbaycan - qonaq düşmənlərin görünüşü: Dəmir Dalğıc (dalğıc kaskası, sinə zirehi, qarmaq trosu, alov),
// Kabus (parıltı, dalğalanma), Cərəyan Adam (qövslər). Hissələr modelin sümüklərinə bağlanır, növ dəyişəndə silinir.
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Player;
using UnityEngine;

namespace BakuQuarantine.Zombies
{
    public partial class ZombieVisual
    {
        readonly List<GameObject> _guestParts = new List<GameObject>();
        Transform _diverHelmet, _hookArm; LineRenderer _rope; Transform _hookTip; float _guestFxAt;
        static Material _brass, _steel, _glass, _ropeMat, _voltMat;

        static Material GuestMat(ref Material m, string src, Color c, float smooth, float metal, Color? emis = null)
        {
            if (m != null) return m;
            var b = Resources.Load<Material>("FX/" + src);
            if (b == null) return null;
            m = new Material(b); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            if (emis.HasValue) m.SetColor("_EmissionColor", emis.Value);
            return m;
        }

        void ClearGuestParts()
        {
            foreach (var g in _guestParts) if (g) Destroy(g);
            _guestParts.Clear(); _diverHelmet = _hookArm = _hookTip = null; _rope = null;
        }

        /// <summary>Sümüyə (yoxdursa primitiv hissəyə) dünya ölçüsündə forma bağlayır.</summary>
        Transform GuestPart(PrimitiveType t, Transform bone, Vector3 worldOffset, Vector3 worldScale, Material m)
        {
            if (bone == null) return null;
            var go = GameObject.CreatePrimitive(t);
            Destroy(go.GetComponent<Collider>());
            go.name = "GuestPart"; go.layer = gameObject.layer;
            go.transform.localScale = worldScale;
            go.transform.SetPositionAndRotation(bone.position + transform.rotation * worldOffset, transform.rotation);
            go.transform.SetParent(bone, true);
            if (m) go.GetComponent<Renderer>().sharedMaterial = m;
            _guestParts.Add(go);
            return go.transform;
        }

        void BuildGuestParts(byte k)
        {
            Transform Bone(HumanBodyBones b, Transform fallback) => _anim != null && _anim.isHuman && _anim.GetBoneTransform(b) != null ? _anim.GetBoneTransform(b) : fallback;
            var head = Bone(HumanBodyBones.Head, _head); var chest = Bone(HumanBodyBones.Chest, _torso); var arm = Bone(HumanBodyBones.RightLowerArm, _armR);
            if (k == ZombieAI.SpecialHooker)
            {
                GuestMat(ref _brass, "M_Base", new Color(0.55f, 0.4f, 0.17f), 0.6f, 0.9f); GuestMat(ref _steel, "M_Base", new Color(0.2f, 0.21f, 0.22f), 0.5f, 0.85f);
                GuestMat(ref _glass, "M_Emissive", new Color(1f, 0.6f, 0.2f), 0.8f, 0f, new Color(1f, 0.45f, 0.1f) * 3f);
                GuestMat(ref _ropeMat, "M_Base", new Color(0.12f, 0.12f, 0.13f), 0.3f, 0.8f);
                _diverHelmet = GuestPart(PrimitiveType.Sphere, head, new Vector3(0, 0.12f, 0.02f), Vector3.one * 0.44f, _brass);
                if (_diverHelmet != null)
                {
                    var g = GuestPart(PrimitiveType.Sphere, head, new Vector3(0, 0.12f, 0.2f), new Vector3(0.22f, 0.22f, 0.1f), _glass);
                    if (g) g.SetParent(_diverHelmet, true);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        var s = GuestPart(PrimitiveType.Sphere, head, new Vector3(0.19f * i, 0.13f, 0.06f), new Vector3(0.1f, 0.15f, 0.15f), _glass);
                        if (s) s.SetParent(_diverHelmet, true);
                    }
                }
                GuestPart(PrimitiveType.Cylinder, chest, new Vector3(0, 0.26f, 0f), new Vector3(0.6f, 0.05f, 0.5f), _brass);
                GuestPart(PrimitiveType.Cube, chest, new Vector3(0, 0.02f, 0.17f), new Vector3(0.46f, 0.42f, 0.09f), _steel);
                GuestPart(PrimitiveType.Capsule, chest, new Vector3(-0.13f, 0.02f, -0.27f), new Vector3(0.18f, 0.3f, 0.18f), _steel);
                GuestPart(PrimitiveType.Capsule, chest, new Vector3(0.13f, 0.02f, -0.27f), new Vector3(0.18f, 0.3f, 0.18f), _steel);
                _hookArm = GuestPart(PrimitiveType.Cube, arm, new Vector3(0, 0, 0.05f), new Vector3(0.16f, 0.16f, 0.34f), _steel);
                var ro = new GameObject("HookRope"); ro.transform.SetParent(transform, false);
                _rope = ro.AddComponent<LineRenderer>(); _rope.positionCount = 2; _rope.useWorldSpace = true; _rope.widthMultiplier = 0.035f; _rope.enabled = false;
                _rope.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (_ropeMat) _rope.sharedMaterial = _ropeMat;
                _guestParts.Add(ro);
                _hookTip = GuestPart(PrimitiveType.Cube, transform, Vector3.up, new Vector3(0.1f, 0.1f, 0.22f), _steel);
                if (_hookTip) _hookTip.gameObject.SetActive(false);
            }
            else if (k == ZombieAI.SpecialVolt)
            {
                GuestMat(ref _voltMat, "M_Emissive", new Color(0.5f, 0.75f, 1f), 0.5f, 0f, new Color(0.35f, 0.6f, 1f) * 6f);
                GuestPart(PrimitiveType.Sphere, chest, new Vector3(0, 0.05f, 0.12f), Vector3.one * 0.16f, _voltMat);
                GuestPart(PrimitiveType.Sphere, head, new Vector3(0, 0.1f, 0.05f), Vector3.one * 0.2f, _voltMat);
            }
        }

        void AnimateGuest(ZombieAI z, bool alive)
        {
            byte k = z.Special.Value; var act = z.Act.Value;
            if (k == ZombieAI.SpecialHooker)
            {
                bool helm = z.Helmet.Value;
                if (_diverHelmet && _diverHelmet.gameObject.activeSelf != helm)
                {
                    _diverHelmet.gameObject.SetActive(helm);
                    if (!helm) PlayOneShot("Zombies/HelmetOff", ProcAudio.Hitmarker(), 1f);
                }
                PlayerHealth victim = alive && act == GuestAct.Hook ? PlayerHealth.ForClient(z.HookTarget.Value) : null;
                bool on = victim != null && _rope != null;
                if (_rope && _rope.enabled != on) { _rope.enabled = on; if (on) ProcAudio.PlayAt(ProcAudio.BladeLaunch(), transform.position + Vector3.up * 1.4f, 1f, 35f); }
                if (_hookTip && _hookTip.gameObject.activeSelf != on) _hookTip.gameObject.SetActive(on);
                if (on)
                {
                    var a = _hookArm != null ? _hookArm.position : transform.position + Vector3.up * 1.4f;
                    var b = victim.transform.position + Vector3.up * 1.05f;
                    _rope.SetPosition(0, a); _rope.SetPosition(1, b);
                    if (_hookTip) _hookTip.SetPositionAndRotation(b, Quaternion.LookRotation(b - a));
                }
                if (alive && act == GuestAct.Flame && Time.time >= _guestFxAt)
                {
                    _guestFxAt = Time.time + 0.22f;
                    var o = _hookArm != null ? _hookArm.position : transform.position + Vector3.up * 1.3f;
                    BakuQuarantine.Gameplay.Vfx.Spawn("FlameBurst", o + transform.forward * 1.2f, transform.rotation, 1.2f, 1.1f);
                }
                // qarmaq atılmazdan əvvəl xəbərdarlıq: şüşələr parlayır, fısıltı
                if (alive && act == GuestAct.Windup && Time.time >= _guestFxAt)
                { _guestFxAt = Time.time + 1.1f; if (_audio) _audio.PlayOneShot(ProcAudio.Fuse(), GameSettings.SfxVolume); }
            }
            else if (k == ZombieAI.SpecialGhost)
            {
                if (_specialLight) _specialLight.intensity = 1.6f + Mathf.Sin(Time.time * 5f) * 0.8f;
                if (_model && _rag == null) _model.transform.localScale = _modelBaseScale * (_specialScale * (1f + 0.04f * Mathf.Sin(Time.time * 9f)));
            }
            else if (alive && Time.time >= _guestFxAt)
            {
                _guestFxAt = Time.time + Random.Range(0.5f, 1.1f);
                BakuQuarantine.Gameplay.Vfx.Spawn("Zap", transform.position + Vector3.up * 1.3f, Quaternion.identity, 0.7f, 0.8f, 0.1f);
                if (_specialLight) _specialLight.intensity = Random.Range(1.5f, 4f);
            }
        }
    }
}
