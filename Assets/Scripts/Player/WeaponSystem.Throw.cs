// Baku Quarantine - atılan avadanlıq: qumbara (saxla = bişir, burax = at; 3 san fitil; hər raund +2, maks 4)
// və sirena (zombiləri özünə çəkir, sonra partlayır; sandıqdan gəlir). Server Throwable obyektini spawn edir.
// Əl hərəkəti ViewMotion-dadır: əşya əldən çıxan anda doğulur (_pend). Düyməyə tez basıb buraxanda da halqa əvvəl çəkilir.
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

        // əldən çıxacaq əşya: RelAt - qol tərpənir, At - əşya doğulur
        struct Pending { public bool On, Swung; public ThrowableKind Kind; public float RelAt, At, Fuse; public int Level; }
        Pending _pend;

        void Schedule(ThrowableKind k, float relAt, float outAfter, float fuse = 0f, int level = 0)
        {
            _pend = new Pending { On = true, Kind = k, RelAt = relAt, At = relAt + outAfter, Fuse = fuse, Level = level };
            _throwUntil = relAt + (k == ThrowableKind.Claymore || k == ThrowableKind.TimeBomb ? ViewMotion.PlaceEnd - 0.12f : ViewMotion.ThrowEnd - 0.08f);
        }

        /// <summary>Hər kadr (əl məşğul olsa da): bıçağın zərbəsi və atışın anı.</summary>
        void TickHands()
        {
            if (_knifeHitAt > 0f && Time.time >= _knifeHitAt) KnifeLand();
            if (!_pend.On) return;
            if (!_pend.Swung && Time.time >= _pend.RelAt) { _pend.Swung = true; _mo?.Release(); HandsRpc((byte)(_pend.Kind == ThrowableKind.Axe ? ViewAct.Axe : _pend.Kind == ThrowableKind.Claymore || _pend.Kind == ThrowableKind.TimeBomb ? ViewAct.Place : ViewAct.Toss), (byte)_pend.Kind); if (_pend.Kind != ThrowableKind.Claymore && _pend.Kind != ThrowableKind.TimeBomb) { OnThrowAnim(); ProcAudio.PlayUi(ProcAudio.Swipe(), 0.7f); } }
            if (Time.time < _pend.At) return;
            var p = _pend; _pend.On = false; float until = _throwUntil;
            switch (p.Kind)
            {
                case ThrowableKind.Claymore: PlaceMine(); _ctrl.ViewPunch(new Vector3(-1.6f, 0f, 0f)); break;
                case ThrowableKind.TimeBomb: TimeBombRpc(); _ctrl.ViewPunch(new Vector3(-1.6f, 0f, 0f)); break;
                case ThrowableKind.Axe: LaunchAxe(p.Level); _ctrl.ViewPunch(new Vector3(-1.4f, -0.8f, 0.8f)); break;
                default: Throw(p.Kind, p.Kind == ThrowableKind.Frag ? Mathf.Max(0.05f, GameConfig.GrenadeFuse - (Time.time - _cookStart)) : p.Fuse, false); _ctrl.ViewPunch(new Vector3(-1.2f, -0.7f, 0.7f)); break;
            }
            _throwUntil = until;                                             // qolun qayıtması üçün vaxt dəyişmir
        }

        /// <summary>Əldəki iş yarımçıq qalır (yıxıldı, öldü, silahlar sıfırlandı): əşya xərclənmir.</summary>
        void DropHands() { if (_pend.On && _pend.Kind == ThrowableKind.Axe) _axeOut = false; _cooking = false; _axeCharging = false; _pend.On = false; _knifeHitAt = -1f; _knifeTarget = null; _mo?.Cancel(); }

        void UpdateThrowables(int perks)
        {
            bool held = GameInput.GrenadeHeld;
            bool canThrow = !IsSwitching && !IsKnifing && !_motor.IsDiving && !_health.IsDowned && !_pend.On && Time.time >= _throwUntil && !_holstering;
            if (held && !_grenadeWasHeld && canThrow && Lethal.Value > 0 && !_cooking)
            {
                _reloadEnd = 0; _burstLeft = 0;
                if (LethalKind.Value == 1) Toss(ThrowableKind.Semtex, GameConfig.SemtexFuse);              // Semtex bişirilmir
                else { _cooking = true; _cookStart = Time.time; _mo?.Begin(ViewAct.Frag, HeldModel(ThrowableKind.Frag)); }
            }
            if (_cooking && !_pend.On)
            {
                float cooked = Time.time - _cookStart;
                if (cooked >= GameConfig.GrenadeFuse) { Throw(ThrowableKind.Frag, 0.05f, true); _mo?.Cancel(); }         // əldə partladı
                else if (!held) Schedule(ThrowableKind.Frag, Mathf.Max(Time.time, _cookStart + ViewMotion.FragReady), ViewMotion.ThrowOut);
            }
            _grenadeWasHeld = held;
            UpdateAxe(canThrow && !_cooking);

            if (GameInput.ConsumeTactical() && canThrow && !_cooking && !_axeCharging && Tactical.Value > 0)
            {
                if (TacticalKind.Value == 2) UseTimeBomb();
                else if (TacticalKind.Value == 1) Toss(ThrowableKind.Emp, GameConfig.EmpFuse);
                else Toss(ThrowableKind.Decoy, GameConfig.DecoyLifetime);
            }
            if (GameInput.ConsumeMine() && canThrow && !_cooking && !_axeCharging && !_pend.On && Mines.Value > 0)
            {
                _reloadEnd = 0; _mo?.Begin(ViewAct.Place, HeldModel(ThrowableKind.Claymore), 0.115f);
                Schedule(ThrowableKind.Claymore, Time.time, ViewMotion.PlaceOut);
            }
        }

        /// <summary>Bişirilməyən əşya (Semtex, sirena, EMP): əl qalxır və dərhal atır.</summary>
        void Toss(ThrowableKind k, float fuse) { _reloadEnd = 0; _burstLeft = 0; _mo?.Begin(ViewAct.Toss, HeldModel(k)); Schedule(k, Time.time + ViewMotion.TossReady, ViewMotion.ThrowOut, fuse); }

        float _bombReady;
        /// <summary>Zaman Bombası: birinci basış yerə qoyur (o anın surəti), ikincisi həmin raunda qaytarır.</summary>
        void UseTimeBomb()
        {
            if (Time.time < _bombReady) return;
            _bombReady = Time.time + 1.2f;
            var gs = GameStateManager.Instance;
            if (gs != null && gs.BombPlaced) { _throwUntil = Time.time + 0.45f; TimeBombRpc(); return; }          // ikinci basış: uzaqdan
            _reloadEnd = 0; _mo?.Begin(ViewAct.Place, HeldModel(ThrowableKind.TimeBomb), 0.085f); Schedule(ThrowableKind.TimeBomb, Time.time, ViewMotion.PlaceOut);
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
            Mines.Value = Mathf.Max(0, Mines.Value - 1);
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
            _cooking = false; _throwUntil = Mathf.Max(_throwUntil, Time.time + 0.3f);
            if (kind == ThrowableKind.Frag || kind == ThrowableKind.Semtex) Lethal.Value = Mathf.Max(0, Lethal.Value - 1);
            else Tactical.Value = Mathf.Max(0, Tactical.Value - 1);
            var cam = _ctrl.Cam.transform;
            var origin = cam.position + cam.forward * 0.55f + cam.right * 0.055f + cam.up * 0.05f;      // əlin buraxdığı nöqtə (ViewMotion.ThrowR)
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
