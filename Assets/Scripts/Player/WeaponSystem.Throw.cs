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
                if (LethalKind.Value == 1) Throw(ThrowableKind.Semtex, GameConfig.SemtexFuse, false);   // Semtex bişirilmir
                else { _cooking = true; _cookStart = Time.time; _reloadEnd = 0; _burstLeft = 0; }
            }
            if (_cooking)
            {
                float cooked = Time.time - _cookStart;
                if (!held || cooked >= GameConfig.GrenadeFuse) Throw(ThrowableKind.Frag, Mathf.Max(0.05f, GameConfig.GrenadeFuse - cooked), !held);
            }
            _grenadeWasHeld = held;
            UpdateAxe(canThrow && !_cooking);

            if (GameInput.ConsumeTactical() && canThrow && !_cooking && Tactical.Value > 0)
            {
                if (TacticalKind.Value == 2) UseTimeBomb();
                else if (TacticalKind.Value == 1) Throw(ThrowableKind.Emp, GameConfig.EmpFuse, false);
                else Throw(ThrowableKind.Decoy, GameConfig.DecoyLifetime, false);
            }
            if (GameInput.ConsumeMine() && canThrow && !_cooking && Mines.Value > 0) PlaceMine();
        }

        float _bombReady;
        /// <summary>Zaman Bombası (BO2 Buried): birinci basış yerə qoyur (o anın surəti), ikincisi həmin raunda qaytarır.</summary>
        void UseTimeBomb()
        {
            if (Time.time < _bombReady) return;
            _bombReady = Time.time + 1.2f; _throwUntil = Time.time + 0.45f; _throwAxe = true;
            TimeBombRpc();
        }

        [Rpc(SendTo.Server)]
        void TimeBombRpc() { if (!ServerUseTimeBomb()) _stats.InteractResultRpc(false); }

        public bool ServerUseTimeBomb()
        {
            var gs = GameStateManager.Instance;
            if (!IsServer || gs == null || !_health.IsAlive || TacticalKind.Value != 2 || Tactical.Value <= 0) return false;
            return gs.BombPlaced && gs.BombOwner.Value == OwnerClientId ? gs.ServerTriggerBomb(_health) : gs.ServerPlaceBomb(_health);
        }

        /// <summary>Claymore: oyunçunun 1 m qarşısında yerə, baxdığı istiqamətə.</summary>
        void PlaceMine()
        {
            var cam = _ctrl.Cam.transform;
            var f = cam.forward; f.y = 0f; if (f.sqrMagnitude < 0.01f) f = transform.forward; f.Normalize();
            var start = transform.position + f * 1.0f + Vector3.up * 1.2f;
            var p = Physics.Raycast(start, Vector3.down, out var hit, 3f, Layers.EnvMask, QueryTriggerInteraction.Ignore) ? hit.point : transform.position + f * 1.0f;
            Mines.Value = Mathf.Max(0, Mines.Value - 1); _throwAxe = false;
            _throwUntil = Time.time + 0.45f;
            OnThrowAnim();
            PlaceMineRpc(p, f);
        }

        [Rpc(SendTo.Server)]
        void PlaceMineRpc(Vector3 pos, Vector3 forward)
        {
            if (!_health.IsAlive) return;
            if (Vector3.Distance(pos, transform.position) > 3f) return;
            var gs = GameStateManager.Instance;
            if (gs == null || gs.ThrowablePrefab == null) return;
            Throwable.ServerLimitMines(OwnerClientId, GameConfig.MaxMines - 1);
            forward.y = 0f; if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            var go = Instantiate(gs.ThrowablePrefab, pos + Vector3.up * 0.02f, Quaternion.LookRotation(forward.normalized));
            go.GetComponent<Throwable>().ServerInit(ThrowableKind.Claymore, OwnerClientId, Vector3.zero, 600f);
            go.GetComponent<NetworkObject>().Spawn(true);
        }

        void Throw(ThrowableKind kind, float fuseLeft, bool inHand)
        {
            _cooking = false; _throwAxe = false;
            _throwUntil = Time.time + 0.45f;
            OnThrowAnim();
            if (kind == ThrowableKind.Frag || kind == ThrowableKind.Semtex) Lethal.Value = Mathf.Max(0, Lethal.Value - 1);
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
                         Mathf.Clamp(fuseLeft, 0.05f, kind == ThrowableKind.Decoy ? GameConfig.DecoyLifetime : kind == ThrowableKind.Semtex ? GameConfig.SemtexFuse : kind == ThrowableKind.Emp ? GameConfig.EmpFuse : GameConfig.GrenadeFuse));
            go.GetComponent<NetworkObject>().Spawn(true);
        }
    }
}
