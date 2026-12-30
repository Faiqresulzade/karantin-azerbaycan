// Baku Quarantine - döyüş: 2 silah yuvası (Dəvə Yükü ilə 3), atəş rejimləri (tək/avtomat/növbə),
// nişan (ADS), doldurma (Sürət İçkisi 2×, İldırım Albalısı dalğası), güllə keçməsi və zona zərəri,
// bıçaq (lunge), qumbara/sirena, son müdafiə (yıxılanda tapança), gücləndirilmiş silah effektləri.
// Hitscan sahibdə hesablanır (dərhal effekt), zərər server-də Combat vasitəsilə tətbiq olunur.
// Hissələr: WeaponSystem.cs (əsas), WeaponSystem.Melee.cs, WeaponSystem.Throw.cs, WeaponSystem.View.cs
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using BakuQuarantine.Zombies;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public partial class WeaponSystem : NetworkBehaviour
    {
        const NetworkVariableWritePermission OwnerW = NetworkVariableWritePermission.Owner;
        const NetworkVariableReadPermission AllR = NetworkVariableReadPermission.Everyone;

        public readonly NetworkVariable<int> Slot0 = new NetworkVariable<int>(Weapons.StartPistol, AllR, OwnerW);
        public readonly NetworkVariable<int> Slot1 = new NetworkVariable<int>(-1, AllR, OwnerW);
        public readonly NetworkVariable<int> Slot2 = new NetworkVariable<int>(-1, AllR, OwnerW);
        public readonly NetworkVariable<int> Active = new NetworkVariable<int>(0, AllR, OwnerW);
        public readonly NetworkVariable<int> UpgradeMask = new NetworkVariable<int>(0, AllR, OwnerW);
        public readonly NetworkVariable<bool> HasBowie = new NetworkVariable<bool>(false, AllR, OwnerW);
        /// <summary>Elektrik kasteti (divardan 6000): bıçaq zərbəsi 3000 + elektrik, yaxındakıları sərsəmlədir.</summary>
        public readonly NetworkVariable<bool> HasKastet = new NetworkVariable<bool>(false, AllR, OwnerW);
        public readonly NetworkVariable<int> Lethal = new NetworkVariable<int>(GameConfig.StartGrenades, AllR, OwnerW);
        public readonly NetworkVariable<int> Tactical = new NetworkVariable<int>(0, AllR, OwnerW);
        // klassik avadanlığı: öldürücü növü (0 qumbara, 1 Semtex), taktiki növü (0 sirena, 1 EMP, 2 Zaman Bombası), Claymore minaları
        public readonly NetworkVariable<byte> LethalKind = new NetworkVariable<byte>(0, AllR, OwnerW);
        public readonly NetworkVariable<byte> TacticalKind = new NetworkVariable<byte>(0, AllR, OwnerW);
        public readonly NetworkVariable<bool> HasClaymore = new NetworkVariable<bool>(false, AllR, OwnerW);
        public readonly NetworkVariable<int> Mines = new NetworkVariable<int>(0, AllR, OwnerW);

        // ---- vəziyyət (HUD və hərəkət üçün)
        public bool IsAds { get; private set; }
        public bool IsFiring { get; private set; }
        public bool IsReloading => _reloadEnd > 0f && _reloadEnd > Time.time;
        /// <summary>Snayper dürbünlə baxır: silah gizlənir, HUD dürbün dairəsini göstərir.</summary>
        public bool ScopeView => _adsBlend > 0.92f && !IsReloading && WeaponRig.SightOf(CurrentDef).Scope;
        /// <summary>Nişangahı olmayan (kollimatorlu) silah: nişanda mərkəzdə nöqtə.</summary>
        public bool SightDot => WeaponRig.SightOf(CurrentDef).Dot;
        public float ReloadProgress => IsReloading ? 1f - (_reloadEnd - Time.time) / Mathf.Max(0.01f, _reloadDur) : 1f;
        public bool IsSwitching => Time.time < _switchUntil;
        public bool IsKnifing => Time.time < _knifeUntil;
        public bool IsThrowing => _cooking || _axeCharging || Time.time < _throwUntil;
        public bool BlocksSprint => IsFiring || _cooking;
        public bool LastStand => _health != null && _health.IsDowned;
        public bool AimOnTarget { get; private set; }
        public float AdsBlend => _adsBlend;

        public int CurrentWeaponId => LastStand ? LastStandWeapon() : SlotWeapon(Active.Value) >= 0 ? SlotWeapon(Active.Value) : Slot0.Value >= 0 ? Slot0.Value : Weapons.StartPistol;
        public WeaponDef CurrentDef => Weapons.Get(CurrentWeaponId);
        public bool CurrentUpgraded => LastStand && _lastStandUpgraded ? true : IsUpgraded(CurrentWeaponId);
        public int Clip => Ammo(CurrentWeaponId).clip;
        public int Reserve => Ammo(CurrentWeaponId).reserve;
        public int SlotCount => Perks.WeaponSlots(_health != null ? _health.PerkMask.Value : 0);

        public int SlotWeapon(int i) => i == 0 ? Slot0.Value : i == 1 ? Slot1.Value : i == 2 ? Slot2.Value : -1;
        public bool HasWeapon(int id) => id >= 0 && (Slot0.Value == id || Slot1.Value == id || Slot2.Value == id);
        public bool IsUpgraded(int id) => id >= 0 && id < 32 && (UpgradeMask.Value & (1 << id)) != 0;

        public int ClipOf(int id) => id >= 0 ? Ammo(id).clip : 0;
        public int ReserveOf(int id) => id >= 0 ? Ammo(id).reserve : 0;

        /// <summary>Toxunma: silah yuvasına toxunuş. Aktiv yuvadırsa - doldur, deyilsə həmin silaha keç (Böyük Qayıdış kimi).</summary>
        public void TouchSlot(int i)
        {
            if (!IsOwner || LastStand) return;
            if (_gadget != null && _gadget.ShieldUp) _gadget.Lower();          // qalxan qaldırılıbsa: silaha qayıt
            else if (i == Active.Value) { GameInput.PressReload(); return; }
            if (i < SlotCount && SlotWeapon(i) >= 0)
            { Active.Value = i; _reloadEnd = 0; _switchUntil = Time.time + 0.45f; _burstLeft = 0; }
        }

        class AmmoState { public int clip, reserve; }
        readonly Dictionary<int, AmmoState> _ammo = new Dictionary<int, AmmoState>();

        MobileFPSController _ctrl;
        PlayerMotor _motor;
        PlayerHealth _health;
        PlayerStats _stats;
        PlayerGadget _gadget;
        /// <summary>Əllər məşğuldur (bərpa, diriltmə, qaldırılmış qalxan): silah aşağıdadır.</summary>
        bool HandsBusy => _ctrl.IsInteractBusy || (_gadget != null && _gadget.ShieldUp);
        float _nextFire, _reloadEnd, _reloadDur, _adsBlend, _kick, _switchUntil, _cherryReady;
        int _burstLeft;
        bool _fireWasHeld, _lastStandUpgraded, _adsToggleState;
        int _shotMask;

        public override void OnNetworkSpawn()
        {
            _ctrl = GetComponent<MobileFPSController>();
            _motor = GetComponent<PlayerMotor>();
            _health = GetComponent<PlayerHealth>();
            _stats = GetComponent<PlayerStats>();
            _gadget = GetComponent<PlayerGadget>();
            _shotMask = Layers.ShotMask;
            if (IsOwner) { Refill(Weapons.StartPistol, false); Ammo(Weapons.StartPistol).reserve = StartReserve; }
        }

        const int StartReserve = 32;              // oyun 8/32 ilə başlayır

        // ================================================================ sursat
        AmmoState Ammo(int id)
        {
            if (!_ammo.TryGetValue(id, out var a))
            {
                var d = Weapons.Get(id);
                bool upg = IsUpgraded(id) || (_lastStandUpgraded && id == Weapons.StartPistol);
                a = new AmmoState { clip = Weapons.MagFor(d, upg), reserve = Weapons.ReserveFor(d, upg) };
                _ammo[id] = a;
            }
            return a;
        }

        void Refill(int id, bool keepClip)
        {
            if (id < 0) return;
            var d = Weapons.Get(id); var a = Ammo(id);
            bool upg = IsUpgraded(id);
            if (!keepClip) a.clip = Weapons.MagFor(d, upg);
            a.reserve = Weapons.ReserveFor(d, upg);
        }

        int LastStandWeapon()
        {
            if (_lastStandUpgraded) return Weapons.StartPistol;
            int best = -1; float bestDmg = -1f;
            for (int i = 0; i < 3; i++)
            {
                int w = SlotWeapon(i);
                if (w < 0) continue;
                var d = Weapons.Get(w);
                if (d.Class != WeaponClass.Pistol && !(d.Class == WeaponClass.Wonder && d.Id == Weapons.Plazma)) continue;
                float score = Weapons.DamageFor(d, IsUpgraded(w)) * Weapons.PelletsFor(d, IsUpgraded(w));
                if (score > bestDmg) { bestDmg = score; best = w; }
            }
            return best >= 0 ? best : Weapons.StartPistol;
        }

        // ================================================================ server -> sahib
        [Rpc(SendTo.Owner)]
        public void GrantWeaponRpc(int id, bool upgraded)
        {
            if (HasWeapon(id))
            {
                if (upgraded) UpgradeMask.Value |= 1 << id;
                _ammo.Remove(id); Refill(id, false);
                SelectWeapon(id);
                GameEvents.LocalWeapon(id, upgraded);
                return;
            }
            PlaceWeapon(id, upgraded);
            GameEvents.LocalWeapon(id, upgraded);
        }

        /// <summary>Silahı boş yuvaya, yer yoxdursa əldəkinin yerinə qoyur (əlavəsiz, tam patronla). Yuvanı qaytarır.</summary>
        int PlaceWeapon(int id, bool upgraded)
        {
            int slots = SlotCount;
            int target = -1;
            for (int i = 0; i < slots; i++) if (SlotWeapon(i) == id) { target = i; break; }
            for (int i = 0; i < slots && target < 0; i++) if (SlotWeapon(i) < 0) target = i;
            if (target < 0) target = Mathf.Clamp(Active.Value, 0, slots - 1);     // dolu: əldəkini dəyiş
            int old = SlotWeapon(target);
            if (old >= 0) { UpgradeMask.Value &= ~(1 << old); _ammo.Remove(old); }
            SetSlot(target, id);
            SetSlotAttach(target, Attachment.None);
            if (upgraded) UpgradeMask.Value |= 1 << id; else UpgradeMask.Value &= ~(1 << id);
            _ammo.Remove(id);
            Refill(id, false);
            Active.Value = target;
            _reloadEnd = 0; _switchUntil = Time.time + 0.45f;
            return target;
        }

        /// <summary>Gücləndiriciyə verilən silah inventardan çıxır.</summary>
        [Rpc(SendTo.Owner)]
        public void RemoveWeaponRpc(int id)
        {
            StashAmmo(id);
            for (int i = 0; i < 3; i++)
                if (SlotWeapon(i) == id) { SetSlot(i, -1); SetSlotAttach(i, Attachment.None); UpgradeMask.Value &= ~(1 << id); _ammo.Remove(id); }
            CompactSlots();
        }

        [Rpc(SendTo.Owner)]
        public void RefillRpc(int id) => Refill(id, false);

        /// <summary>Tam Patron: bütün silahlar + qumbaralar.</summary>
        [Rpc(SendTo.Owner)]
        public void RefillAllRpc()
        {
            for (int i = 0; i < 3; i++) Refill(SlotWeapon(i), true);
            Lethal.Value = GameConfig.MaxGrenades;
            if (_ownsTactical) Tactical.Value = TacticalKind.Value == 2 ? 1 : GameConfig.MaxTactical;      // taktiki qumbaralar da dolur (sıfırlansa belə); Zaman Bombası - bir dənə
            if (HasClaymore.Value) Mines.Value = GameConfig.MaxMines;
        }
        bool _ownsTactical;

        /// <summary>Kərkəs Şərbəti düşməsi: əldəki silaha bir az ehtiyat patron.</summary>
        [Rpc(SendTo.Owner)]
        public void KerkesAmmoRpc()
        {
            int id = CurrentWeaponId; var d = Weapons.Get(id); var a = Ammo(id); bool upg = IsUpgraded(id);
            a.reserve = Mathf.Min(Weapons.ReserveFor(d, upg), a.reserve + Mathf.Max(1, Weapons.MagFor(d, upg) / 3));
        }

        [Rpc(SendTo.Owner)]
        public void GrantGrenadesRpc(int n)
        {
            Lethal.Value = Mathf.Min(GameConfig.MaxGrenades, Lethal.Value + n);
            if (HasClaymore.Value) Mines.Value = GameConfig.MaxMines;          // hər raund minalar tamamlanır
        }

        [Rpc(SendTo.Owner)]
        public void GrantSemtexRpc() { LethalKind.Value = 1; Lethal.Value = GameConfig.MaxGrenades; }

        [Rpc(SendTo.Owner)]
        public void GrantClaymoreRpc() { HasClaymore.Value = true; Mines.Value = GameConfig.MaxMines; }

        [Rpc(SendTo.Owner)]
        public void GrantTacticalKindRpc(int n, byte kind)
        {
            if (TacticalKind.Value != kind) { TacticalKind.Value = kind; Tactical.Value = 0; }
            _ownsTactical = true;
            Tactical.Value = Mathf.Min(kind == 2 ? 1 : GameConfig.MaxTactical, Tactical.Value + n);
        }

        [Rpc(SendTo.Owner)]
        public void GrantTacticalRpc(int n) { _ownsTactical = true; Tactical.Value = Mathf.Min(GameConfig.MaxTactical, Tactical.Value + n); }

        [Rpc(SendTo.Owner)]
        public void GrantBowieRpc() => HasBowie.Value = true;

        [Rpc(SendTo.Owner)]
        public void GrantKastetRpc() => HasKastet.Value = true;

        /// <summary>Yıxıldı: Dəvə Yükünün 3-cü silahı itir; solo + Dirilmə İçkisi -> gücləndirilmiş tapança.</summary>
        [Rpc(SendTo.Owner)]
        public void DownedRpc(bool soloQuickRevive)
        {
            if (Slot2.Value >= 0) { UpgradeMask.Value &= ~(1 << Slot2.Value); _ammo.Remove(Slot2.Value); Slot2.Value = -1; SetSlotAttach(2, Attachment.None); }
            if (Active.Value > 1) Active.Value = 0;
            _lastStandUpgraded = soloQuickRevive;
            if (soloQuickRevive) _ammo.Remove(Weapons.StartPistol);
            var ls = Ammo(LastStandWeapon());
            if (ls.clip + ls.reserve == 0) Refill(LastStandWeapon(), false);
            _reloadEnd = 0; _cooking = false; _axeCharging = false;
        }

        [Rpc(SendTo.Owner)]
        public void RevivedRpc()
        {
            if (_lastStandUpgraded) { _lastStandUpgraded = false; _ammo.Remove(Weapons.StartPistol); }
            _reloadEnd = 0;
        }

        /// <summary>Ölüb qayıtdı və ya Kölgə Əkizi: başlanğıc silah.</summary>
        [Rpc(SendTo.Owner)]
        public void ResetLoadoutRpc(int startWeapon, bool resetEquipment)
        {
            Slot0.Value = startWeapon; Slot1.Value = -1; Slot2.Value = -1; Active.Value = 0;
            UpgradeMask.Value = 0; AttachPacked.Value = 0; _ammo.Clear(); _lastStandUpgraded = false;
            Refill(startWeapon, false);
            if (resetEquipment)
            {
                Lethal.Value = GameConfig.StartGrenades; Tactical.Value = 0; _ownsTactical = false; HasBowie.Value = false; HasKastet.Value = false; HasAxe.Value = false; _axeOut = false;
                LethalKind.Value = 0; TacticalKind.Value = 0; HasClaymore.Value = false; Mines.Value = 0;
            }
            _reloadEnd = 0; _cooking = false;
        }

        [Rpc(SendTo.Owner)]
        public void RestoreLoadoutRpc(int s0, int s1, int s2, int upg, int attach)
        {
            Slot0.Value = s0 >= 0 ? s0 : Weapons.StartPistol; Slot1.Value = s1; Slot2.Value = s2;
            UpgradeMask.Value = upg; AttachPacked.Value = attach; Active.Value = 0; _ammo.Clear(); _lastStandUpgraded = false;
            for (int i = 0; i < 3; i++) Refill(SlotWeapon(i), false);
        }

        void SetSlot(int i, int id)
        {
            if (i == 0) Slot0.Value = id; else if (i == 1) Slot1.Value = id; else if (i == 2) Slot2.Value = id;
        }

        void CompactSlots()
        {
            var list = new List<int>(); int att = 0;
            for (int i = 0; i < 3; i++) if (SlotWeapon(i) >= 0) { att = WithAttach(att, list.Count, SlotAttach(i)); list.Add(SlotWeapon(i)); }
            if (list.Count == 0) list.Add(Weapons.StartPistol);
            for (int i = 0; i < 3; i++) SetSlot(i, i < list.Count ? list[i] : -1);
            if (AttachPacked.Value != att) AttachPacked.Value = att;
            if (SlotWeapon(Active.Value) < 0) Active.Value = 0;
        }

        void SelectWeapon(int id)
        {
            for (int i = 0; i < 3; i++) if (SlotWeapon(i) == id) { Active.Value = i; break; }
            _reloadEnd = 0; _switchUntil = Time.time + 0.45f;
        }

        void CycleWeapon()
        {
            int slots = SlotCount;
            for (int k = 1; k <= slots; k++)
            {
                int i = (Active.Value + k) % slots;
                if (SlotWeapon(i) >= 0 && i != Active.Value)
                {
                    Active.Value = i; _reloadEnd = 0; _switchUntil = Time.time + 0.45f; _burstLeft = 0;
                    return;
                }
            }
        }

        // ================================================================ sahib: döyüş döngüsü
        void Update()
        {
            if (!IsSpawned || !IsOwner || _ctrl == null || _ctrl.Cam == null) return;
            TickAmmoReport();
            var gs = GameStateManager.Instance;
            bool blocked = _health.Life.Value == LifeState.Dead || (gs != null && gs.State.Value == GameState.MatchEnded) || HandsBusy;
            EnsureViewmodel();
            if (_view) _view.gameObject.SetActive(_health.Life.Value != LifeState.Dead);
            if (_health.Life.Value == LifeState.Dead || (gs != null && gs.State.Value == GameState.MatchEnded))
            { IsFiring = false; IsAds = false; _cooking = false; _axeCharging = false; UpdateViewmodel(); return; }

            // Dəvə Yükü söndürülübsə (EMP) 3-cü yuva müvəqqəti əlçatmazdır
            if (Active.Value >= SlotCount) Active.Value = 0;
            int id = CurrentWeaponId;
            var d = Weapons.Get(id);
            bool upg = CurrentUpgraded;
            var a = Ammo(id);
            int perks = _health.PerkMask.Value;

            DetectPerkDrink();
            if (!blocked && !IsDrinking)
            {
                if (!LastStand && GameInput.ConsumeSwap()) CycleWeapon();
                if (GameInput.ConsumeKnife()) TryKnife();
                UpdateThrowables(perks);
            }
            else { if (GameInput.ConsumeSwap() && _gadget != null) _gadget.Lower(); GameInput.ConsumeKnife(); GameInput.ConsumeTactical(); _axeCharging = false; }

            bool busy = IsSwitching || IsKnifing || IsThrowing || IsDrinking || blocked || _motor.IsMantling;

            // ---- nişan (ADS)
            IsAds = GameInput.Ads && !_motor.IsSprinting && !busy && !_motor.IsDiving && !IsReloading;      // doldurarkən nişan açılır
            var att = CurrentAttach;
            _adsBlend = Mathf.MoveTowards(_adsBlend, IsAds ? 1f : 0f, Time.deltaTime / Mathf.Max(0.05f, d.AdsTime) * Attachments.AdsRate(att));
            float hipFov = GameConfig.VFov(GameSettings.FieldOfView);
            // nişan bucağı 65-lik baxışa görədir; oyunçu geniş bucaq seçibsə, eyni nisbətdə genişlənir
            float adsFov = Mathf.Min(hipFov, GameConfig.VFov(d.AdsFov) * Attachments.AdsFov(att) * hipFov / GameConfig.VFov(65f));
            _ctrl.SetFov(Mathf.Lerp(hipFov, adsFov, _adsBlend));
            UpdateBreath(d);

            // ---- doldurma (WeaponSystem.Reload.cs)
            int mag = Weapons.MagFor(d, upg);
            UpdateReload(d, a, mag, upg, perks, busy);

            // ---- avtomatik atəş / nişan köməyi: nişangah zombinin üzərindədirsə
            var cam = _ctrl.Cam.transform;
            // iki kadrdan bir yoxlanır; avtomatik atəşdən düz əvvəl isə həmişə təzədən (ölmüş hədəfə atmasın)
            if ((Time.frameCount & 1) == 0 || AimOnTarget && Time.time >= _nextFire)
                AimOnTarget = Physics.SphereCast(cam.position, 0.18f, cam.forward, out var aimHit, d.Range, _shotMask, QueryTriggerInteraction.Ignore)
                              && aimHit.collider.GetComponentInParent<ZombieAI>() is ZombieAI zt && !zt.IsDead;
            bool held = GameInput.Fire;
            bool auto = GameInput.AutoFire && GameInput.UsingTouch && AimOnTarget;
            bool want = (held || auto) && !busy && !IsReloading && a.clip > 0 && !_motor.IsSprinting;
            float rate = d.FireRate * Perks.FireRateMul(perks) * (_viewL != null ? 1.6f : 1f);     // qoşa tapança: iki lülə növbə ilə
            var mode = Weapons.ModeFor(d, upg);
            if (auto && !held && mode == FireMode.Semi) rate = Mathf.Min(rate, 6f);                // avtomatik atəş insan barmağından sürətli olmasın
            switch (mode)
            {
                case FireMode.Auto:
                    IsFiring = want;
                    if (want && Time.time >= _nextFire) { _nextFire = Time.time + 1f / rate; a.clip--; Shoot(d, upg, perks); }
                    break;
                case FireMode.Semi:
                    IsFiring = want && (!_fireWasHeld || auto);
                    if (IsFiring && Time.time >= _nextFire) { _nextFire = Time.time + 1f / rate; a.clip--; Shoot(d, upg, perks); }
                    break;
                case FireMode.Burst:
                    if (want && _burstLeft == 0 && (!_fireWasHeld || auto) && Time.time >= _nextFire) _burstLeft = d.Burst;
                    IsFiring = _burstLeft > 0;
                    if (_burstLeft > 0 && Time.time >= _nextFire && a.clip > 0 && !busy)
                    {
                        a.clip--; _burstLeft--; Shoot(d, upg, perks);
                        _nextFire = Time.time + (_burstLeft > 0 ? 1f / rate : d.BurstGap / Perks.FireRateMul(perks));
                    }
                    if (a.clip == 0 || busy) _burstLeft = 0;
                    break;
            }
            _fireWasHeld = held;

            UpdateViewmodel();
        }

        // ================================================================ atış (sahib)
        struct HitAcc { public int head, neck, torso, limb; public float factor; public HitZone best; public float dist; public int pel; }      // pel: son vuran saçma (1-dən)

        // atəşin müvəqqəti yaddaşı: hər atəşdə massiv/lüğət yaranmır (avtomatda GC ilişməsi)
        static RaycastHit[] _ray = new RaycastHit[64];
        static readonly Vector3[] _ends = new Vector3[16]; static int _endN;       // saçmaların çatdığı yerlər (izlər üçün)
        static ZombieAI[] _hz = new ZombieAI[32]; static HitAcc[] _ha = new HitAcc[32]; static int _hn;

        /// <summary>Şüanın bütün zərbələri məsafəyə görə düzülmüş (_ray); sayını qaytarır.</summary>
        static int RayAll(Vector3 from, Vector3 dir, float range, int mask)
        {
            int n;
            while ((n = Physics.RaycastNonAlloc(from, dir, _ray, range, mask, QueryTriggerInteraction.Ignore)) == _ray.Length) _ray = new RaycastHit[n * 2];
            for (int i = 1; i < n; i++)
            {
                var h = _ray[i]; int k = i - 1;
                while (k >= 0 && _ray[k].distance > h.distance) { _ray[k + 1] = _ray[k]; k--; }
                _ray[k + 1] = h;
            }
            return n;
        }

        /// <summary>Zombinin bu atəşdəki yeri (_hz/_ha); yoxdursa əlavə edir.</summary>
        static int HitSlot(ZombieAI z)
        {
            for (int i = 0; i < _hn; i++) if (ReferenceEquals(_hz[i], z)) return i;
            if (_hn == _hz.Length) { System.Array.Resize(ref _hz, _hn * 2); System.Array.Resize(ref _ha, _hn * 2); }
            _hz[_hn] = z; _ha[_hn] = default;
            return _hn++;
        }

        static int ZoneRank(HitZone z) => z == HitZone.Head ? 4 : z == HitZone.Neck ? 3 : z == HitZone.Torso ? 2 : 1;

        void Shoot(WeaponDef d, bool upg, int perks)
        {
            var cam = _ctrl.Cam.transform;
            var att = CurrentAttach;
            float spread = Mathf.Lerp(d.SpreadHip * Attachments.HipSpread(att), d.SpreadAds * Attachments.AdsSpread(att), _adsBlend) * Perks.SpreadMul(perks);
            int maxPierce = d.Penetration + Attachments.Pierce(att);
            if (_motor.Stance == Stance.Crouch) spread *= 0.8f; else if (_motor.Stance == Stance.Prone) spread *= 0.6f;
            spread *= 1f + _motor.MoveAmount * (1f - _adsBlend) * 0.6f;
            _hn = 0;
            Vector3 lastEnd = cam.position + cam.forward * d.Range;
            Vector3 impact = lastEnd; bool hadImpact = false, planks = false; _endN = 0;
            for (int p = 0, pellets = Weapons.PelletsFor(d, upg); p < pellets; p++)
            {
                var dir = Quaternion.Euler(Random.Range(-spread, spread) * 0.5f, Random.Range(-spread, spread) * 0.5f, 0) * Vector3.forward;
                dir = cam.TransformDirection(dir);
                int count = RayAll(cam.position, dir, d.Range, _shotMask); var all = _ray;
                int pierced = 0; float pen = 1f;
                Vector3 end = cam.position + dir * d.Range;
                for (int hi = 0; hi < count; hi++)
                {
                    var h = all[hi];
                    if (h.collider.gameObject.layer == Layers.Barricade)              // güllə taxtalardan keçir, qıymıq qopur
                    {
                        if (!planks) { planks = true; HitFx.Planks(h.point, h.normal); }
                        continue;
                    }
                    var hb = h.collider.GetComponent<HitBox>();
                    var z = hb != null ? hb.Owner : h.collider.GetComponentInParent<ZombieAI>();
                    if (z != null)
                    {
                        if (z.IsDead) continue;
                        int slot = HitSlot(z);
                        if (_ha[slot].pel == p + 1) continue;                     // bu saçma ona artıq dəyib
                        var zone = hb != null ? hb.Zone : (h.collider.CompareTag("Head") ? HitZone.Head : HitZone.Torso);
                        // zombilər qollarını irəli uzadır: güllə qoldan keçib arxadakı gövdəyə / başa dəyirsə, zərər ora sayılır
                        // (yoxsa 1-ci raundda sinəyə atılan güllələrin yarısı 25 yox, 17 vururdu)
                        if (zone == HitZone.Arm)
                            for (int k = hi + 1; k < count && all[k].distance < h.distance + 1f; k++)
                            {
                                var hb2 = all[k].collider.GetComponent<HitBox>();
                                if (hb2 != null && hb2.Owner == z && ZoneRank(hb2.Zone) > ZoneRank(zone)) zone = hb2.Zone;
                            }
                        var acc = _ha[slot]; acc.pel = p + 1;
                        bool first = acc.head + acc.neck + acc.torso + acc.limb == 0;
                        if (first || ZoneRank(zone) > ZoneRank(acc.best)) acc.best = zone;
                        if (zone == HitZone.Head) acc.head++; else if (zone == HitZone.Neck) acc.neck++; else if (zone == HitZone.Torso) acc.torso++; else acc.limb++;
                        acc.factor += Weapons.ZoneMult(d, zone, upg) * Weapons.Falloff(d, h.distance, upg) * pen;
                        acc.dist = h.distance;
                        _ha[slot] = acc;
                        pierced++; pen *= GameConfig.PenetrationFalloff;
                        if (!hadImpact) { impact = h.point; hadImpact = true; }
                        if (pierced == 1)
                        {
                            HitFx.BulletFlesh(h.point, -dir, zone == HitZone.Head);
                            if (p == 0 && (upg || d.IsWonder) && !d.Ballistic) HitFx.Charge(h.point, -dir, d.IsWonder ? d.Tint : (Color?)null);
                            if (z.Visual != null) z.Visual.OnLocalHit(zone == HitZone.Head, h.point, dir);   // ət/qan səsi, ağrı, səndələmə
                        }
                        if (pierced >= maxPierce) { end = h.point; break; }
                        continue;
                    }
                    end = h.point;
                    if (!hadImpact) { impact = h.point; hadImpact = true; }
                    BakuQuarantine.World.StreetLife.Impact(h.point);
                    var surf = BakuQuarantine.World.SurfaceMap.Of(h.collider, h.point, h.normal);
                    ImpactFx(h.point, h.normal, HoleSize(surf));
                    WorldImpactSound(h.point);
                    HitFx.BulletWorld(h.point + h.normal * 0.02f, h.normal, surf, dir);
                    if (p == 0 && (upg || d.IsWonder) && !d.Ballistic) HitFx.Charge(h.point + h.normal * 0.02f, h.normal, d.IsWonder ? d.Tint : (Color?)null);
                    break;
                }
                lastEnd = end; if (_endN < _ends.Length) _ends[_endN++] = end;
                BakuQuarantine.World.StreetLife.Bullet(cam.position, dir, Vector3.Distance(cam.position, end) + 0.15f);      // küp, yeşik, şüşə: güllə sındırıb keçir
            }
            BakuQuarantine.World.StreetLife.Noise(cam.position, 16f);
            for (int i = 0; i < _hn; i++)
            {
                var acc = _ha[i];
                HitRpc(_hz[i].NetworkObject, d.Id, (byte)Mathf.Min(255, acc.head), (byte)Mathf.Min(255, acc.neck), (byte)Mathf.Min(255, acc.torso),
                       (byte)Mathf.Min(255, acc.limb), acc.factor, acc.best);
            }
            System.Array.Clear(_hz, 0, _hn);
            float splashR = Weapons.SplashRadius(d, upg);
            if ((splashR > 0f || Weapons.HasExplosiveRounds(d, upg)) && hadImpact) SplashRpc(impact, d.Id);
            else if (d.IsWonder && d.Id == Maps.Current.WonderWeapon && hadImpact) TorchRpc(lastEnd, d.Id);

            // yerli effektlər
            if (d.Mode == FireMode.Semi && (d.Class == WeaponClass.Sniper || d.Class == WeaponClass.Shotgun || d.Class == WeaponClass.Launcher || d.IsWonder)) Haptics.Shot();
            OnFiredAnim();
            if (d.Ballistic) ProcAudio.PlayGun(ProcAudio.BladeLaunch(), 0.85f);
            else { var fc = ArtLibrary.WeaponSound(d, "Fire"); ProcAudio.PlayGun(fc != null ? fc : ProcAudio.Gunshot(d.SoundAs), fc != null ? 0.85f : d.SoundAs == WeaponClass.Shotgun ? 0.9f : 0.7f); }
            FireTailAndShell(d);
            if (upg && !d.IsWonder) ProcAudio.PlayUi(ProcAudio.UpgradeShot(), 0.26f);
            // qoşa tapança: növbə ilə sol/sağ - alov, geri təpmə və iz həmin lülədən
            bool leftShot = false;
            if (_viewL != null) { _fireLeft = !_fireLeft; leftShot = _fireLeft; }
            _flashUntil = Time.time + 0.05f; if (leftShot) _kickL = Mathf.Min(1f, _kickL + 0.5f); else _kick = Mathf.Min(1f, _kick + 0.5f);
            float rec = d.Recoil * Attachments.Recoil(att) * (IsAds ? 0.6f : 1f) * (_motor.Stance == Stance.Prone ? 0.5f : 1f);
            _ctrl.AddRecoil(rec * 0.6f, Random.Range(-rec, rec) * 0.15f);
            var mzl = leftShot && _muzzleL != null ? _muzzleL : _muzzle;
            var src = mzl ? mzl.position : cam.position;
            HitFx.Fire(mzl, src, cam.forward, d, upg, _adsBlend, true);
            _heat = Mathf.Min(1.4f, _heat + (d.IsWonder || d.Ballistic ? 0f : d.Class == WeaponClass.Shotgun ? 0.35f : 0.09f));
            if (d.Ballistic) BladeFx(src, lastEnd);
            else if (d.IsWonder) Tracer(src, lastEnd, true, d.Tint);
            else for (int i = Mathf.Min(_endN, PerfTiers.Current.FxTracers) - 1; i >= 0; i--) Tracer(src, _ends[_endN - 1 - i], false, d.Tint, upg, Mathf.Lerp(1f, 0.55f, _adsBlend));      // nişanda iz mərkəzi örtməsin
            if (d.Ballistic && upg) TryReviveShot(cam);
            FireFxRpc(cam.position, lastEnd, d.Id);
        }

        /// <summary>Diriltmə Bıçağı: nişan xəttində (6°, 35 m, görünən) yıxılmış yoldaş varsa server onu dərhal diriltir.</summary>
        void TryReviveShot(Transform cam)
        {
            foreach (var p in PlayerHealth.All)
            {
                if (p == null || p == _health || !p.IsDowned) continue;
                var at = p.transform.position + Vector3.up * 0.4f;
                var to = at - cam.position;
                if (to.magnitude > 35f || Vector3.Angle(cam.forward, to) > 6f) continue;
                if (Physics.Linecast(cam.position, at, Layers.EnvMask, QueryTriggerInteraction.Ignore)) continue;
                ReviveShotRpc(p.NetworkObject);
                return;
            }
        }

        [Rpc(SendTo.Server)]
        void ReviveShotRpc(NetworkObjectReference target)
        {
            if (!target.TryGet(out var no) || _health == null || !_health.IsAlive) return;
            var p = no.GetComponent<PlayerHealth>();
            if (p == null || p == _health || !p.IsDowned || !IsUpgraded(Weapons.UcanBicaq)) return;
            if (Vector3.Distance(p.transform.position, transform.position) > 40f) return;
            p.ServerReviveBy(_health);
        }

        // ---- atəşin "çəkisi": dar küçədə əks-səda (uzaq 3p səsi gecikmə ilə), gilizin daşa düşməsi, divara dəyən güllə
        AudioClip _tailClip; float _shellSoundNext, _impactSoundNext;
        void FireTailAndShell(WeaponDef d)
        {
            if (d.IsWonder || d.Ballistic) return;
            _tailClip = ArtLibrary.WeaponSound(d, "Fire3p");
            if (_tailClip != null) Invoke(nameof(PlayTail), 0.07f + Random.Range(0f, 0.04f));
            if (d.Class != WeaponClass.Shotgun && d.Class != WeaponClass.Launcher && Time.time >= _shellSoundNext)
            {
                _shellSoundNext = Time.time + 0.16f;                       // avtomatda hər güllə üçün yox - qulaq yorulmasın
                Invoke(nameof(PlayShell), 0.32f + Random.Range(0f, 0.15f));
            }
        }
        void PlayTail()
        {
            if (_tailClip == null || _ctrl == null || _ctrl.Cam == null) return;
            var c = _ctrl.Cam.transform;
            ProcAudio.PlayAt(_tailClip, c.position + c.forward * 9f + Vector3.up * 3f, 0.32f, 60f);
        }
        void PlayShell()
        {
            var s = ArtLibrary.RandomSound("FX/Shell");
            if (s != null && _ctrl != null) ProcAudio.PlayAt(s, transform.position + transform.right * 0.4f, 0.45f, 12f);
        }
        void WorldImpactSound(Vector3 p)
        {
            if (Time.time < _impactSoundNext) return;
            _impactSoundNext = Time.time + 0.07f;
            var s = Random.value < 0.18f ? ArtLibrary.RandomSound("FX/Ricochet") : ArtLibrary.RandomSound("FX/Impact");
            if (s != null) ProcAudio.PlayAt(s, p, 0.5f, 24f);
        }

        // ================================================================ server: zərər
        bool ServerOwns(int weaponId) => HasWeapon(weaponId) || (_health.IsDowned && (weaponId == LastStandWeapon() || weaponId == Weapons.StartPistol));
        bool ServerUpgraded(int weaponId) => IsUpgraded(weaponId) || (_health.IsDowned && weaponId == Weapons.StartPistol && _health.SelfReviving.Value);

        [Rpc(SendTo.Server)]
        void HitRpc(NetworkObjectReference zombieRef, int weaponId, byte head, byte neck, byte torso, byte limb, float factor, HitZone best)
        {
            if (!ServerOwns(weaponId) || !zombieRef.TryGet(out var no)) return;
            var z = no.GetComponent<ZombieAI>();
            if (z == null || z.IsDead) return;
            var d = Weapons.Get(weaponId);
            if (Vector3.Distance(z.transform.position, transform.position) > d.Range + 6f) return;
            bool up = ServerUpgraded(weaponId);
            factor = Mathf.Clamp(factor, 0f, Weapons.PelletsFor(d, up) * Weapons.MaxZoneMult(d, up) + 0.01f);
            float dmg = Weapons.DamageFor(d, up) * factor * Perks.DamageMul(_health.PerkMask.Value);
            var kind = d.Kind == DamageKind.Bullet ? DamageKind.Bullet : d.Kind;
            if (d.Splash > 0f) kind = DamageKind.Bullet;     // birbaşa zərbə güllə sayılır; partlayış ayrıca
            if (Combat.DamageZombie(z, dmg, OwnerClientId, best, kind)) PermaWeaponKill(d, best, kind);
            if (d.Chain > 0)                                  // Pantoqraf: ildırım növbəti zombilərə keçir
                Combat.ServerChain(z, ServerUpgraded(weaponId) ? d.UpgChain : d.Chain, d.ChainRange, dmg, OwnerClientId);
        }

        /// <summary>Silah növünə bağlı daimi üstünlüklər: snayper və tapança öldürmələri.</summary>
        void PermaWeaponKill(WeaponDef d, HitZone zone, DamageKind kind)
        {
            if (_stats == null) return;
            if (d.Class == WeaponClass.Sniper)
            {
                if (_stats.HasPerma(PermaPerks.Sniper)) _stats.AddPoints(GameConfig.PermaSniperPoints); else _stats.PermaStep(PermaPerks.Sniper);
            }
            else if (d.Class == WeaponClass.Pistol && !d.Ballistic)
            {
                _stats.PistolKillsThisRound++;
                if (_stats.HasPerma(PermaPerks.Pistolero)) _stats.AddPoints(GameConfig.KillPoints(zone, kind)); else _stats.PermaStep(PermaPerks.Pistolero);
            }
        }

        /// <summary>Partlayışsız möcüzə silahın dəydiyi nöqtə: tapşırıq məşəli (izolyator) ola bilər.</summary>
        [Rpc(SendTo.Server)]
        void TorchRpc(Vector3 point, int weaponId)
        {
            if (ServerOwns(weaponId) && Vector3.Distance(point, transform.position) <= Weapons.Get(weaponId).Range + 6f)
                BakuQuarantine.World.WorldState.Instance?.ServerTorchHit(point, weaponId, _health);
        }

        [Rpc(SendTo.Server)]
        void SplashRpc(Vector3 point, int weaponId)
        {
            if (!ServerOwns(weaponId)) return;
            var d = Weapons.Get(weaponId);
            bool upg = ServerUpgraded(weaponId);
            float r = Weapons.SplashRadius(d, upg);
            float dmg = Weapons.SplashDamage(d, upg);
            if (Weapons.HasExplosiveRounds(d, upg)) { r = d.UpgSplash; dmg = d.UpgSplashDamage; }
            if (r <= 0f || dmg <= 0f) return;
            if (Vector3.Distance(point, transform.position) > d.Range + 6f) return;
            BakuQuarantine.World.WorldState.Instance?.ServerTorchHit(point, weaponId, _health);
            var kind = d.IsWonder ? (d.Kind == DamageKind.Fire ? DamageKind.Fire : DamageKind.Wonder) : DamageKind.Explosive;
            Combat.ServerExplosion(point, r, dmg, OwnerClientId, kind, true, Weapons.SplashMin(d, upg), d.RoundBonus ? GameConfig.RocketBonus : (System.Func<int, float>)null);
        }

        /// <summary>İldırım Albalısı: doldurma anında ətrafdakı zombilərə elektrik (daraq nə qədər boşdursa, o qədər güclü).</summary>
        [Rpc(SendTo.Server)]
        void CherryRpc(float emptyFrac)
        {
            if (!Perks.Has(_health.PerkMask.Value, Perks.Cherry)) return;
            emptyFrac = Mathf.Clamp01(emptyFrac);
            float r = Mathf.Lerp(1.5f, GameConfig.CherryRadius, emptyFrac);
            float dmg = Mathf.Lerp(100f, GameConfig.CherryMaxDamage, emptyFrac);
            Combat.ServerShock(transform.position + Vector3.up, r, dmg, OwnerClientId);
        }

        /// <summary>Yoldaşın gülləsi nəyə dəydi: bir qısa şüa, yalnız kameraya 35 m-dən yaxında.</summary>
        static void RemoteImpact(Vector3 to, Vector3 dir)
        {
            var cam = HitFx.Cam; if (cam == null || (cam.position - to).sqrMagnitude > 35f * 35f) return;
            if (!Physics.Raycast(to - dir * 0.7f, dir, out var h, 1.1f, Layers.EnvMask | (1 << Layers.Zombie), QueryTriggerInteraction.Ignore)) return;
            if (h.collider.gameObject.layer == Layers.Zombie) { HitFx.BulletFlesh(h.point, -dir, h.collider.CompareTag("Head"), false); return; }
            var s = BakuQuarantine.World.SurfaceMap.Of(h.collider, h.point, h.normal); ImpactFx(h.point, h.normal, HoleSize(s)); HitFx.BulletWorld(h.point + h.normal * 0.02f, h.normal, s, dir);
        }

        [Rpc(SendTo.NotOwner)]
        void FireFxRpc(Vector3 from, Vector3 to, int weaponId)
        {
            var d = Weapons.Get(weaponId);
            if (d.Ballistic) { ProcAudio.PlayAt(ProcAudio.BladeLaunch(), from, 0.8f, 30f); BladeFx(from + (to - from).normalized * 0.8f, to); return; }
            { var fc = ArtLibrary.WeaponSound(d, "Fire3p"); ProcAudio.PlayAt(fc != null ? fc : ProcAudio.Gunshot(d.SoundAs), from, 0.8f, 70f); }
            // yoldaşın atəşi: eyni alov, iz və zərbə, məsafəyə görə ucuz (HitFx özü azaldır)
            var dir = (to - from).normalized; var mz = from + dir * 0.8f + Vector3.Cross(Vector3.up, dir).normalized * 0.1f + Vector3.down * 0.12f; bool upg = IsUpgraded(weaponId);
            HitFx.Fire(null, mz, dir, d, upg, 0f, false); Tracer(mz, to, d.IsWonder, d.Tint, upg);
            RemoteImpact(to, dir);
            BakuQuarantine.World.StreetLife.Noise(from, 16f);
        }
    }
}
