// Karantin Azərbaycan - Təbərzin (BO2 Hell's Retriever): tapşırıqla açılır (LionHead, AxeStand), tükənmir. Düyməni saxlamaq onu
// doldurur (3 səviyyə: daha uzağa, daha çox zombi), buraxanda uçur, kəsir, yolundakı bonusları yığır və ələ qayıdır (Throwable.Axe.cs).
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public partial class WeaponSystem
    {
        public readonly NetworkVariable<bool> HasAxe = new NetworkVariable<bool>(false, AllR, OwnerW);

        bool _axeWas, _axeCharging, _axeOut; float _axeFrom, _axeReady, _axeOutAt; int _axeLevel;
        Transform _axeModel;

        public bool AxeCharging => _axeCharging;
        public bool AxeUsable => HasAxe.Value && !_axeOut && Time.time >= _axeReady;
        /// <summary>Düymə üçün: 0 - boşdadır, 1 - hazırdır (soyuma), doldurulanda 0..1 doluluq.</summary>
        public float AxeFill => _axeCharging ? Mathf.Clamp01((Time.time - _axeFrom) / GameConfig.AxeChargeB)
                              : _axeOut ? 0f : 1f - Mathf.Clamp01((_axeReady - Time.time) / GameConfig.AxeCooldown);
        int AxeLevelNow { get { float t = Time.time - _axeFrom; return t < GameConfig.AxeChargeA ? 0 : t < GameConfig.AxeChargeB ? 1 : 2; } }

        [Rpc(SendTo.Owner)]
        public void GrantAxeRpc() { HasAxe.Value = true; _axeOut = false; _axeReady = 0f; }

        void UpdateAxe(bool canThrow)
        {
            bool held = GameInput.AxeHeld;
            if (_axeOut && Time.time - _axeOutAt > 13f) _axeOut = false;            // itmiş bildiriş: əl boş qalmasın
            if (held && !_axeWas && canThrow && AxeUsable && !_axeCharging)
            {
                _axeCharging = true; _axeFrom = Time.time; _axeLevel = 0; _reloadEnd = 0; _burstLeft = 0;
                ProcAudio.PlayUi(ProcAudio.Charge(0), 0.6f);
            }
            if (_axeCharging)
            {
                int l = AxeLevelNow;
                if (l != _axeLevel) { _axeLevel = l; ProcAudio.PlayUi(ProcAudio.Charge(l), 0.8f); }
                if (!canThrow) _axeCharging = false;
                else if (!held) ThrowAxe(l);
            }
            _axeWas = held;
        }

        void ThrowAxe(int level)
        {
            _axeCharging = false; _axeOut = true; _axeOutAt = Time.time;
            _throwUntil = Time.time + 0.45f; _throwAxe = true;
            OnThrowAnim();
            ProcAudio.PlayUi(ProcAudio.Swipe(), 1f);
            var cam = _ctrl.Cam.transform;
            AxeRpc(cam.position + cam.forward * 0.5f + cam.right * 0.2f, cam.forward, (byte)level);
        }
        bool _throwAxe;                     // son atılan balta idi: əldə qumbara göstərilməsin

        [Rpc(SendTo.Server)]
        void AxeRpc(Vector3 origin, Vector3 dir, byte level) { if (ServerThrowAxe(origin, dir, level) == null) AxeBackRpc(false); }

        /// <summary>Server: baltanı buraxır; oyunçunun baltası artıq havadadırsa və ya atmağa haqqı yoxdursa null.</summary>
        public Throwable ServerThrowAxe(Vector3 origin, Vector3 dir, int level)
        {
            var gs = GameStateManager.Instance;
            if (!IsServer || !_health.IsAlive || !HasAxe.Value || gs == null || gs.ThrowablePrefab == null || Throwable.AxeOf(OwnerClientId) != null || dir.sqrMagnitude < 0.1f) return null;
            if (Vector3.Distance(origin, transform.position) > 3.5f) origin = transform.position + Vector3.up * 1.5f;
            var go = Instantiate(gs.ThrowablePrefab, origin, Quaternion.LookRotation(dir));
            var t = go.GetComponent<Throwable>();
            t.ServerInitAxe(OwnerClientId, dir.normalized, Mathf.Clamp(level, 0, 2));
            go.GetComponent<NetworkObject>().Spawn(true);
            return t;
        }

        /// <summary>Balta ələ qayıtdı (caught) və ya atılmadı: soyuma başlayır.</summary>
        [Rpc(SendTo.Owner)]
        public void AxeBackRpc(bool caught)
        {
            _axeOut = false;
            _axeReady = Time.time + (caught ? GameConfig.AxeCooldown : 0.5f);
            if (caught) ProcAudio.PlayUi(ProcAudio.Catch(), 0.9f);
        }

        // ---------------------------------------------------------------- əldə görünüş: doldurulanda balta çiynin üstünə qalxır
        void UpdateAxeView(ref Vector3 gunPos)
        {
            if (_axeModel == null)
            {
                if (!_axeCharging || _viewPivot == null) return;
                _axeModel = Gadgets.BuildAxe(_viewPivot);
                foreach (var r in _axeModel.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (_axeModel.gameObject.activeSelf != _axeCharging) _axeModel.gameObject.SetActive(_axeCharging);
            if (!_axeCharging) return;
            float k = Mathf.Clamp01((Time.time - _axeFrom) / 0.25f), full = AxeFill;
            float shake = full >= 1f ? 0.004f : full * 0.0015f;
            _axeModel.localPosition = Vector3.Lerp(new Vector3(0.3f, -0.45f, 0.45f), new Vector3(0.24f, -0.02f, 0.5f), Mathf.SmoothStep(0f, 1f, k)) + Random.insideUnitSphere * shake;
            _axeModel.localRotation = Quaternion.Euler(-20f - 25f * full, 65f, 8f);
            _axeModel.localScale = Vector3.one * 0.62f;
            gunPos += new Vector3(0.02f, -0.22f * k, 0f);
        }
    }
}
