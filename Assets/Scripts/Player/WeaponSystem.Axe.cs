// Karantin Azərbaycan - Təbərzin: tapşırıqla açılır (LionHead, AxeStand), tükənmir. Düyməni saxlamaq onu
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
                _mo?.Begin(ViewAct.Axe, HeldModel(ThrowableKind.Axe));
                ProcAudio.PlayUi(ProcAudio.Charge(0), 0.6f);
            }
            if (_axeCharging)
            {
                int l = AxeLevelNow;
                if (l != _axeLevel) { _axeLevel = l; ProcAudio.PlayUi(ProcAudio.Charge(l), 0.8f); }
                if (!canThrow) { _axeCharging = false; _mo?.Cancel(); }
                else if (!held) ThrowAxe(l);
            }
            _axeWas = held;
        }

        void ThrowAxe(int level)
        {
            _axeCharging = false; _axeOut = true; _axeOutAt = Time.time;
            Schedule(ThrowableKind.Axe, Mathf.Max(Time.time, _axeFrom + 0.2f), ViewMotion.ThrowOut, 0f, level);
        }

        void LaunchAxe(int level)
        {
            var cam = _ctrl.Cam.transform;
            AxeRpc(cam.position + cam.forward * 0.55f + cam.right * 0.05f, cam.forward, (byte)level);
        }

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
            if (caught) { ProcAudio.PlayUi(ProcAudio.Catch(), 0.9f); _mo?.Jolt(new Vector3(0.008f, -0.018f, -0.022f), new Vector3(3f, 3f, -5f)); }
        }
    }
}
