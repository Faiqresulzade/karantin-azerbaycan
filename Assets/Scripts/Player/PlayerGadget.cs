// Karantin Azərbaycan - oyunçunun apardığı avadanlıq (bir yuva). Turbin/turel/platforma: düymə qarşına qoyur, yaxındakı öz
// avadanlığını geri götürür. Qalxan: arxada olanda arxadan, qaldırılanda öndən qoruyur; qaldırılmış halda atəş = itələmə zərbəsi;
// düyməni saxlayanda yerə sancılır və maneə olur (PlacedGadget).
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using BakuQuarantine.World;
using BakuQuarantine.Zombies;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace BakuQuarantine.Player
{
    public class PlayerGadget : NetworkBehaviour
    {
        public readonly NetworkVariable<byte> Held = new NetworkVariable<byte>(0);
        /// <summary>Qalan ömür 0..1 (qalxanın davamlılığı, turbinin yanacağı...).</summary>
        public readonly NetworkVariable<float> Charge = new NetworkVariable<float>(0f);
        public readonly NetworkVariable<bool> Raised = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public Gadget HeldKind => (Gadget)Held.Value;
        public bool ShieldUp => HeldKind == Gadget.Shield && Raised.Value;
        /// <summary>Yaxında geri götürülə bilən öz avadanlığı (sahibin ekranı üçün).</summary>
        public PlacedGadget NearOwn { get; private set; }

        PlayerHealth _health; MobileFPSController _ctrl;
        float _pressAt;
        Transform _view, _back; Gadget _backShown; float _bashReady, _bashAnim, _nearAt; bool _fireWas; double _bashServer;

        public override void OnNetworkSpawn() { _health = GetComponent<PlayerHealth>(); _ctrl = GetComponent<MobileFPSController>(); }

        // ================================================================ sahib
        void Update()
        {
            if (!IsSpawned) return;
            if (IsOwner) OwnerTick();
            UpdateVisual();
        }

        void OwnerTick()
        {
            bool press = GameInput.ConsumeGadget(), held = GameInput.GadgetHeld;
            if (Time.time >= _nearAt) { _nearAt = Time.time + 0.2f; NearOwn = PlacedGadget.NearOwn(OwnerClientId, transform.position); }
            if (!_health.IsAlive || _health.WhosWhoActive.Value) { Lower(); return; }
            if (Raised.Value && HeldKind != Gadget.Shield) Lower();
            // qalxan: qısa basış qaldırır/endirir, 0.45 s saxlamaq yerə sancır (BO2: arxanı qoruyan maneə); digərləri dərhal qoyulur
            if (HeldKind == Gadget.Shield)
            {
                if (press) _pressAt = Time.time;
                if (_pressAt > 0f && Time.time - _pressAt > 0.45f && held) { _pressAt = 0f; Lower(); PlaceRpc(); }
                else if (_pressAt > 0f && !held) { _pressAt = 0f; Raised.Value = !Raised.Value; }
            }
            else { _pressAt = 0f; if (press) Press(); }
            bool fire = GameInput.Fire;
            if (ShieldUp && fire && !_fireWas && Time.time >= _bashReady)
            {
                _bashReady = Time.time + GameConfig.ShieldBashCooldown; _bashAnim = 1f;
                ProcAudio.PlayUi(ProcAudio.Swipe(), 0.9f);
                BashRpc();
            }
            _fireWas = fire;
        }

        public void Lower() { if (IsOwner && Raised.Value) Raised.Value = false; }

        void Press()
        {
            if (HeldKind != Gadget.None) PlaceRpc();
            else if (NearOwn != null) PickupRpc(NearOwn.NetworkObject);
        }

        // ================================================================ server
        public bool ServerGive(Gadget g, float charge = 1f)
        {
            if (!IsServer || g == Gadget.None) return false;
            var old = PlacedGadget.Of(OwnerClientId, g);          // oyunçu başına hər növdən bir
            if (old != null) old.NetworkObject.Despawn(true);
            Held.Value = (byte)g; Charge.Value = charge;
            return true;
        }

        public void ServerClear() { if (IsServer) { Held.Value = 0; Charge.Value = 0f; } }

        [Rpc(SendTo.Server)]
        void PlaceRpc() => ServerPlace();

        public PlacedGadget ServerPlace()
        {
            var g = HeldKind; var gs = GameStateManager.Instance;
            if (!IsServer || g == Gadget.None || gs == null || gs.GadgetPrefab == null || !_health.IsAlive) return null;
            var want = transform.position + transform.forward * 1.3f;
            // qarşıda divar varsa ayağının altına
            if (Physics.Linecast(transform.position + Vector3.up * 0.7f, want + Vector3.up * 0.7f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) want = transform.position + transform.forward * 0.4f;
            if (!NavMesh.SamplePosition(want, out var hit, 1.5f, NavMesh.AllAreas)) return null;
            var go = Instantiate(gs.GadgetPrefab, hit.position, transform.rotation);
            var p = go.GetComponent<PlacedGadget>();
            p.ServerInit(g, OwnerClientId, Charge.Value);
            go.GetComponent<NetworkObject>().Spawn(true);
            ServerClear();
            return p;
        }

        [Rpc(SendTo.Server)]
        void PickupRpc(NetworkObjectReference r)
        {
            if (!r.TryGet(out var no) || HeldKind != Gadget.None) return;
            var p = no.GetComponent<PlacedGadget>();
            if (p == null || p.Owner.Value != OwnerClientId || Vector3.Distance(p.transform.position, transform.position) > 4f) return;
            Held.Value = (byte)p.Kind.Value; Charge.Value = p.ChargeNow;
            p.NetworkObject.Despawn(true);
        }

        /// <summary>Qalxan zərbəni udurmu: arxada - arxadan gələni, qaldırılmış - öndən gələni.</summary>
        public bool ServerAbsorb(float dmg, Vector3 from)
        {
            if (!IsServer || HeldKind != Gadget.Shield) return false;
            var d = from - transform.position; d.y = 0f;
            float ang = d.sqrMagnitude < 0.01f ? 0f : Vector3.Angle(transform.forward, d);
            if (Raised.Value ? ang > 80f : ang < 105f) return false;
            Wear(dmg / GameConfig.ShieldHp);
            ClangRpc();
            return true;
        }

        /// <summary>"Usta Dülgər" üstünlüyü: əldəki və yerə sancılmış qalxan təzələnir.</summary>
        public void ServerRepairShield()
        {
            if (!IsServer) return;
            if (HeldKind == Gadget.Shield) Charge.Value = 1f;
            PlacedGadget.Of(OwnerClientId, Gadget.Shield)?.ServerRepair();
        }

        void Wear(float k)
        {
            Charge.Value = Mathf.Max(0f, Charge.Value - k);
            if (Charge.Value > 0f) return;
            ServerClear();
            GetComponent<PlayerStats>()?.NoticeRpc("gd_broken", (int)Gadget.Shield);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void ClangRpc() => ProcAudio.PlayAt(ProcAudio.BoardSlam(), transform.position + Vector3.up, 0.7f, 18f);

        [Rpc(SendTo.Server)]
        void BashRpc() => ServerBash();

        public int ServerBash()
        {
            double now = NetworkManager.ServerTime.Time;
            if (!IsServer || HeldKind != Gadget.Shield || !_health.IsAlive || now < _bashServer) return 0;
            _bashServer = now + GameConfig.ShieldBashCooldown * 0.8f;
            int n = 0;
            foreach (var z in ZombieAI.Active.ToArray())
            {
                if (z == null || z.IsDead) continue;
                var d = z.transform.position - transform.position; d.y = 0f;
                if (d.magnitude > GameConfig.ShieldBashRange || Vector3.Angle(transform.forward, d) > 50f) continue;
                n++;
                if (!Combat.DamageZombie(z, GameConfig.ShieldBashDamage, OwnerClientId, HitZone.Torso, DamageKind.Melee)) z.ServerStun(1.2f);
            }
            if (n > 0) { ClangRpc(); Wear(n * GameConfig.ShieldBashWear); }
            return n;
        }

        // ================================================================ görünüş
        void UpdateVisual()
        {
            bool firstPerson = IsOwner && _ctrl != null && _ctrl.Cam != null;
            // öz ekranında: qaldırılmış qalxan kameranın qarşısında
            if (firstPerson)
            {
                bool up = ShieldUp && _health.IsAlive;
                if (up && _view == null) { _view = Gadgets.Build(Gadget.Shield, _ctrl.Cam.transform); _view.localScale = new Vector3(1.15f, 0.85f, 1f); }
                if (_view == null) return;
                if (_view.gameObject.activeSelf != up) _view.gameObject.SetActive(up);
                if (!up) return;
                if (_view.parent != _ctrl.Cam.transform) _view.SetParent(_ctrl.Cam.transform, false);
                _bashAnim = Mathf.MoveTowards(_bashAnim, 0f, Time.deltaTime * 3.2f);
                float k = Mathf.Sin(_bashAnim * Mathf.PI);
                _view.localPosition = new Vector3(0.02f, -0.62f, 0.62f + k * 0.35f);
                _view.localRotation = Quaternion.Euler(-4f - k * 10f, 0f, 0f);
                return;
            }
            // digər oyunçular: arxasında/əlində
            var show = _health != null && !_health.IsDead ? HeldKind : Gadget.None;
            if (show != _backShown)
            {
                _backShown = show;
                if (_back) Destroy(_back.gameObject);
                _back = show == Gadget.None ? null : Gadgets.Build(show, transform);
                if (_back && show != Gadget.Shield) _back.localScale = Vector3.one * 0.45f;
            }
            if (_back)
            {
                bool front = show == Gadget.Shield && Raised.Value;
                _back.localPosition = new Vector3(0, show == Gadget.Shield ? 1.05f : 0.95f, front ? 0.5f : -0.32f);
                _back.localRotation = Quaternion.Euler(0, front ? 0f : 180f, 0);
            }
        }

        public override void OnNetworkDespawn() { if (_view) Destroy(_view.gameObject); }
    }
}
