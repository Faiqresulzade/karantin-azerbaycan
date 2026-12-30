// Karantin Azərbaycan - yoldaşın əl işləri üçüncü şəxsdə (co-op): bıçaq, yumruq, qumbara, mina, balta və doldurma. Yollar birinci
// şəxsdəki ViewMotion əyriləridir: yoldaşın gözündən eyni nöqtələrə iki sümüklü IK ilə çatılır, yəni ekranda gördüyü hərəkəti hamı görür.
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public sealed class RemoteHands
    {
        readonly Transform _root, _props; readonly Transform[] _r = new Transform[3], _l = new Transform[3];
        Transform _prop; ViewAct _act; float _at = -9f, _reloadAt = -9f, _reloadDur = 1f;
        public bool Ready => _r[0] != null && _r[1] != null && _r[2] != null && _l[0] != null && _l[1] != null && _l[2] != null;

        public RemoteHands(Animator an, Transform root)
        {
            _root = root;
            _r[0] = an.GetBoneTransform(HumanBodyBones.RightUpperArm); _r[1] = an.GetBoneTransform(HumanBodyBones.RightLowerArm); _r[2] = an.GetBoneTransform(HumanBodyBones.RightHand);
            _l[0] = an.GetBoneTransform(HumanBodyBones.LeftUpperArm); _l[1] = an.GetBoneTransform(HumanBodyBones.LeftLowerArm); _l[2] = an.GetBoneTransform(HumanBodyBones.LeftHand);
            _props = new GameObject("RemoteProps").transform; _props.SetParent(root, false);
            var s = root.lossyScale; _props.localScale = new Vector3(1f / Mathf.Max(1e-3f, s.x), 1f / Mathf.Max(1e-3f, s.y), 1f / Mathf.Max(1e-3f, s.z));
        }

        public void Begin(ViewAct act, ThrowableKind kind)
        {
            if (_prop != null) Object.Destroy(_prop.gameObject); _prop = null; _act = act; _at = Time.time; _reloadAt = -9f;
            if (act == ViewAct.None) return;
            _prop = new GameObject("Prop").transform; _prop.SetParent(_props, false);
            var t = new GameObject("Model").transform; t.SetParent(_prop, false);
            if (act <= ViewAct.Punch)
            {
                var pf = ArtLibrary.Equipment(act == ViewAct.Punch ? "knuckles" : "knife"); if (pf == null) return;
                Object.Instantiate(pf, t, false); t.localPosition = act == ViewAct.Punch ? ViewMotion.KastetAt : ViewMotion.KnifeAt; t.localRotation = act == ViewAct.Punch ? ViewMotion.KastetRot : ViewMotion.KnifeRot;
            }
            else if (kind == ThrowableKind.Axe) Gadgets.BuildAxe(t).localScale = Vector3.one * 0.9f;
            else if (kind == ThrowableKind.TimeBomb) Gadgets.BuildTimeBomb(t).localScale = Vector3.one * 0.42f;
            else { Throwable.BuildModel(kind, t); if (kind == ThrowableKind.Frag) t.localRotation = Quaternion.Euler(180f, 0f, 0f); }
            foreach (var c in _prop.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            foreach (var x in _prop.GetComponentsInChildren<Transform>(true)) x.gameObject.layer = _root.gameObject.layer;
        }

        public void Reload(float dur) { _reloadAt = Time.time; _reloadDur = Mathf.Max(0.3f, dur); }

        /// <summary>Animasiyadan sonra, silah yerinə qoyulmazdan əvvəl. eye - yoldaşın göz nöqtəsi. Qaytarır: sol əl silahdan ayrılıb; hide - silah görünmür.</summary>
        public bool Tick(Vector3 eye, Quaternion face, out bool hide)
        {
            hide = false; if (!Ready) return false;
            Vector3 At(Vector3 p) => eye + face * (p + new Vector3(0f, -0.10f, 0.02f));
            if (_act != ViewAct.None)
            {
                float t = Time.time - _at;
                if (!ViewMotion.Path(_act, t, out var rp, out var rq, out float rw, out var lp, out var lq, out float lw, out bool shown)) { Begin(ViewAct.None, ThrowableKind.Frag); return false; }
                if (rw > 0f) Reach(_r, Vector3.Lerp(_r[2].position, At(rp), rw), 1f); if (lw > 0f) Reach(_l, Vector3.Lerp(_l[2].position, At(lp), lw), -1f);
                bool left = _act <= ViewAct.Punch, both = _act == ViewAct.Place; hide = !left && Mathf.Max(rw, lw) > 0.5f;
                if (_prop != null)
                {
                    if (_prop.gameObject.activeSelf != shown) _prop.gameObject.SetActive(shown);
                    var h = left ? _l : _r; var palm = h[2].position + (h[2].position - h[1].position).normalized * 0.08f;
                    _prop.SetPositionAndRotation(both ? (_l[2].position + _r[2].position) * 0.5f : palm, face * (left ? lq : rq));
                }
                return lw > 0.05f;
            }
            float u = (Time.time - _reloadAt) / _reloadDur; if (u < 0f || u > 1f) return false;
            // doldurma: sol əl kəmərə enir, yeni daraqla qayıdır, sonra tutacağa
            float down = Mathf.SmoothStep(0f, 1f, u / 0.22f) * (1f - Mathf.SmoothStep(0f, 1f, (u - 0.32f) / 0.26f)), grab = Mathf.SmoothStep(0f, 1f, u / 0.12f) * (1f - Mathf.SmoothStep(0f, 1f, (u - 0.72f) / 0.2f));
            var mag = Vector3.Lerp(_l[2].position, _r[2].position + face * new Vector3(-0.05f, -0.06f, 0.16f), grab); var belt = _root.position + Vector3.up * 0.95f + face * new Vector3(-0.22f, 0f, 0.14f);
            Reach(_l, Vector3.Lerp(mag, belt, down), -1f); return grab > 0.1f;
        }

        static void Reach(Transform[] b, Vector3 t, float side)
        {
            Vector3 a = b[0].position; float ab = (b[1].position - a).magnitude, bc = (b[2].position - b[1].position).magnitude; var to = t - a; float d = Mathf.Clamp(to.magnitude, Mathf.Abs(ab - bc) + 0.02f, (ab + bc) * 0.98f);
            var dir = to.normalized; float x = (ab * ab - bc * bc + d * d) / (2f * d), h = Mathf.Sqrt(Mathf.Max(0f, ab * ab - x * x));
            var pole = b[1].position - a; pole = pole - dir * Vector3.Dot(pole, dir) + Vector3.down * 0.15f; pole -= dir * Vector3.Dot(pole, dir); pole.Normalize();      // dirsək animasiyadakı tərəfdə qalır
            b[0].rotation = Quaternion.FromToRotation(b[1].position - a, dir * x + pole * h) * b[0].rotation;
            b[1].rotation = Quaternion.FromToRotation(b[2].position - b[1].position, a + dir * d - b[1].position) * b[1].rotation;
        }
    }
}
