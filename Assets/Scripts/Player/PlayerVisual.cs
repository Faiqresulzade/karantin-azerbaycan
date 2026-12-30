// Baku Quarantine - oyunçunun üçüncü şəxs görünüşü (başqa oyunçular üçün): poza (ayaq üstə/çömelmiş/uzanmış/yıxılmış),
// personaj rəngi, Kölgə Əkizinin yerdə qalan bədəni. Import olunmuş personaj (Resources/Characters/Players/<key>,
// Humanoid + Animator) varsa parametrlər: Speed (float), Stance (int), Downed (bool), Dead (bool), Ads (bool), Fire (trigger).
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public class PlayerVisual : MonoBehaviour
    {
        static readonly int P_Speed = Animator.StringToHash("Speed"), P_Stance = Animator.StringToHash("Stance"),
            P_Downed = Animator.StringToHash("Downed"), P_Dead = Animator.StringToHash("Dead"), P_Ads = Animator.StringToHash("Ads");

        PlayerHealth _health;
        PlayerMotor _motor;
        WeaponSystem _weapons;
        Transform _body;
        GameObject _model, _ghostBody;
        Animator _anim;
        HeldWeapon _held;                         // yoldaşın əlindəki silah
        RemoteHands _hands;                       // yoldaşın bıçağı, qumbarası, doldurması
        int _charShown = -1;
        Vector3 _lastPos;

        void Awake()
        {
            _health = GetComponent<PlayerHealth>();
            _motor = GetComponent<PlayerMotor>();
            _weapons = GetComponent<WeaponSystem>();
            _body = transform.Find("Body");
        }

        void Update()
        {
            if (_health == null || !_health.IsSpawned || _body == null) return;
            bool owner = _health.IsOwner;
            if (_charShown != _health.CharacterId.Value) ApplyCharacter(owner);

            var life = _health.Life.Value;
            bool show = life != LifeState.Dead;
            if (_body.gameObject.activeSelf != show) _body.gameObject.SetActive(show);
            var stance = _motor != null ? _motor.NetStance.Value : Stance.Stand;
            Quaternion rot = Quaternion.identity; Vector3 pos = Vector3.zero; Vector3 scale = Vector3.one;
            if (life == LifeState.Downed) { rot = Quaternion.Euler(-75f, 0, 0); pos = new Vector3(0, 0.25f, 0); }
            else if (stance == Stance.Prone) { rot = Quaternion.Euler(-82f, 0, 0); pos = new Vector3(0, 0.22f, 0); }
            else if (stance == Stance.Crouch) scale = new Vector3(1f, 0.7f, 1f);
            _body.localRotation = Quaternion.Slerp(_body.localRotation, rot, Time.deltaTime * 10f);
            _body.localPosition = Vector3.Lerp(_body.localPosition, pos, Time.deltaTime * 10f);
            if (_model == null) _body.localScale = Vector3.Lerp(_body.localScale, scale, Time.deltaTime * 10f);

            if (_anim && _anim.isActiveAndEnabled)
            {
                float speed = (transform.position - _lastPos).magnitude / Mathf.Max(Time.deltaTime, 1e-4f);
                _anim.SetFloat(P_Speed, speed);
                _anim.SetInteger(P_Stance, (int)stance);
                _anim.SetBool(P_Downed, life == LifeState.Downed);
                _anim.SetBool(P_Dead, life == LifeState.Dead);
                _anim.SetBool(P_Ads, _weapons != null && _weapons.IsAds);
            }
            _lastPos = transform.position;

            // Kölgə Əkizi: əsl bədən yerdə uzanır
            bool ghost = _health.WhosWhoActive.Value;
            if (ghost && _ghostBody == null) _ghostBody = BuildGhost();
            if (_ghostBody)
            {
                _ghostBody.SetActive(ghost);
                if (ghost) _ghostBody.transform.position = _health.BodyPos.Value;
            }
        }

        void ApplyCharacter(bool owner)
        {
            _charShown = _health.CharacterId.Value;
            var c = _health.Character;
            var prefab = ArtLibrary.PlayerCharacter(c);
            if (_model) Destroy(_model);
            _anim = null; _held = null; _hands = null; if (_weapons != null) { _weapons.RemoteAct = null; _weapons.RemoteReload = null; }
            if (prefab != null)
            {
                _model = Instantiate(prefab, _body, false);
                _model.name = "Model";
                foreach (var col in _model.GetComponentsInChildren<Collider>()) Destroy(col);
                _anim = _model.GetComponentInChildren<Animator>();
                if (_anim != null && _anim.isHuman) _held = new HeldWeapon(_anim, _model.transform);
                if (_held != null && !owner && _weapons != null) { _hands = new RemoteHands(_anim, _model.transform); _weapons.RemoteAct = _hands.Begin; _weapons.RemoteReload = _hands.Reload; }
                foreach (Transform ch in _body) if (ch.gameObject != _model) ch.gameObject.SetActive(false);
            }
            else
            {
                // primitiv: gövdəni personaj rəngi ilə işarələ
                var torso = _body.Find("Torso");
                if (torso)
                {
                    var r = torso.GetComponent<Renderer>();
                    var mpb = new MaterialPropertyBlock(); r.GetPropertyBlock(mpb);
                    mpb.SetColor("_BaseColor", Color.Lerp(new Color(0.22f, 0.26f, 0.18f), c.Color, 0.35f));
                    r.SetPropertyBlock(mpb);
                }
            }
            var mode = owner ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
            foreach (var r in _body.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = mode;
        }

        void LateUpdate()
        {
            if (_model == null || _health == null || !_health.IsSpawned) return;
            // öz bədənimiz yalnız kölgə üçündür; Low-da kölgə yoxdur - Animator, sümüklər və əl IK-sı boş yerə işləməsin
            bool hide = _health.IsOwner && PerfTiers.Level == 0;
            if (_model.activeSelf == hide) _model.SetActive(!hide);
            if (hide || _held == null || _weapons == null) return;
            int id = _weapons.CurrentWeaponId; bool upg = _weapons.CurrentUpgraded;
            if (id != _heldId || upg != _heldUpg || _held.Gun == null)
            {
                _heldId = id; _heldUpg = upg; _held.Set(Weapons.Get(id), upg);
                if (_held.Gun != null)
                {
                    foreach (var t in _held.Gun.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = _model.layer;
                    var mode = _health.IsOwner ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
                    foreach (var r in _held.Gun.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = mode;
                }
            }
            bool loose = false, hideGun = false;
            if (_hands != null && _health.Life.Value == LifeState.Alive) loose = _hands.Tick(transform.position + Vector3.up * (_motor != null && _motor.NetStance.Value == Stance.Crouch ? 1.15f : 1.62f), transform.rotation, out hideGun);
            _held.Tick(loose);
            if (_held.Gun != null && _held.Gun.gameObject.activeSelf == hideGun) _held.Gun.gameObject.SetActive(!hideGun);
        }
        int _heldId = int.MinValue; bool _heldUpg;

        GameObject BuildGhost()
        {
            var g = new GameObject("WhosWhoBody");
            var m = Resources.Load<Material>("FX/M_Base");
            var part = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(g.transform, false);
            part.transform.localPosition = new Vector3(0, 0.3f, 0);
            part.transform.localRotation = Quaternion.Euler(-80f, 0, 0);
            part.transform.localScale = new Vector3(0.6f, 0.82f, 0.45f);
            if (m) { var r = part.GetComponent<Renderer>(); r.sharedMaterial = m; var mpb = new MaterialPropertyBlock(); mpb.SetColor("_BaseColor", new Color(0.3f, 0.22f, 0.35f)); r.SetPropertyBlock(mpb); }
            var l = g.AddComponent<Light>(); l.type = LightType.Point; l.range = 3f; l.intensity = 2f; l.color = new Color(0.7f, 0.3f, 0.9f); l.shadows = LightShadows.None;
            return g;
        }

        void OnDestroy() { if (_ghostBody) Destroy(_ghostBody); }
    }
}
