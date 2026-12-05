// Baku Quarantine - atılan avadanlıq (BO2): qumbara (saxla = bişir, burax = at; 3 san fitil; hər raund +2, maks 4)
// və sirena (zombiləri özünə çəkir, sonra partlayır; sandıqdan gəlir). Server Throwable obyektini spawn edir.
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public partial class WeaponSystem
    {
        bool _cooking, _grenadeWasHeld;
        float _cookStart, _throwUntil;

        public float CookProgress => _cooking ? Mathf.Clamp01((Time.time - _cookStart) / GameConfig.GrenadeFuse) : 0f;

        void UpdateThrowables(int perks)
        {
            bool held = GameInput.GrenadeHeld;
            bool canThrow = !IsSwitching && !IsKnifing && !_motor.IsDiving && !_health.IsDowned;
            if (held && !_grenadeWasHeld && canThrow && Lethal.Value > 0 && !_cooking)
            {
                _cooking = true; _cookStart = Time.time; _reloadEnd = 0; _burstLeft = 0;
            }
            if (_cooking)
            {
                float cooked = Time.time - _cookStart;
                if (!held || cooked >= GameConfig.GrenadeFuse) Throw(ThrowableKind.Frag, Mathf.Max(0.05f, GameConfig.GrenadeFuse - cooked), !held);
            }
            _grenadeWasHeld = held;

            if (GameInput.ConsumeTactical() && canThrow && !_cooking && Tactical.Value > 0)
                Throw(ThrowableKind.Decoy, GameConfig.DecoyLifetime, false);
        }

        void Throw(ThrowableKind kind, float fuseLeft, bool inHand)
        {
            _cooking = false;
            _throwUntil = Time.time + 0.45f;
            OnThrowAnim();
            if (kind == ThrowableKind.Frag) Lethal.Value = Mathf.Max(0, Lethal.Value - 1);
            else Tactical.Value = Mathf.Max(0, Tactical.Value - 1);
            var cam = _ctrl.Cam.transform;
            var origin = cam.position + cam.forward * 0.4f + cam.right * 0.15f - cam.up * 0.1f;
            var vel = inHand ? Vector3.zero : cam.forward * 15f + Vector3.up * 3.5f + _motor.Velocity * 0.5f;
            ThrowRpc(kind, origin, vel, fuseLeft);
        }

        [Rpc(SendTo.Server)]
        void ThrowRpc(ThrowableKind kind, Vector3 origin, Vector3 velocity, float fuseLeft)
        {
            if (!_health.IsAlive) return;
            if (Vector3.Distance(origin, transform.position) > 3f) origin = transform.position + Vector3.up * 1.4f;
            var gs = GameStateManager.Instance;
            if (gs == null || gs.ThrowablePrefab == null) return;
            var go = Instantiate(gs.ThrowablePrefab, origin, Quaternion.identity);
            var t = go.GetComponent<Throwable>();
            t.ServerInit(kind, OwnerClientId, Mathf.Clamp(velocity.magnitude, 0f, 25f) > 0f ? Vector3.ClampMagnitude(velocity, 25f) : Vector3.zero,
                         Mathf.Clamp(fuseLeft, 0.05f, kind == ThrowableKind.Decoy ? GameConfig.DecoyLifetime : GameConfig.GrenadeFuse));
            go.GetComponent<NetworkObject>().Spawn(true);
        }
    }
}
