// Baku Quarantine - can, yıxılma (son müdafiə), diriltmə, ölüm, içkilər. Server avtoritetlidir.
//  - yıxılanda bütün içkilər itir, xalın 5%-i gedir; 45 san qan itirmə; diriltmə 3 san (Dirilmə İçkisi ilə 1.5)
//  - solo + Dirilmə İçkisi: 10 san sonra özünü diriltmə (maşından 3 dəfə alına bilər)
//  - Kölgə Əkizi (ikinci bədən): yıxılanda bədən yerdə qalır, oyunçu yaxınlıqda tapança ilə doğulur və öz bədənini diriltməlidir
//  - Məzar Daşı (co-op): ölüm yerində silah və içkilər qalır, növbəti raundda götürülür
//  - ölüm: xalın 10%-i gedir, növbəti raundun əvvəlində başlanğıc tapança ilə qayıdır
using System.Collections.Generic;
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace BakuQuarantine.Player
{
    public class PlayerHealth : NetworkBehaviour
    {
        public static readonly List<PlayerHealth> All = new List<PlayerHealth>();
        public static PlayerHealth Local { get; private set; }

        public readonly NetworkVariable<float> Hp = new NetworkVariable<float>(GameConfig.PlayerBaseHp);
        public readonly NetworkVariable<float> MaxHp = new NetworkVariable<float>(GameConfig.PlayerBaseHp);
        public readonly NetworkVariable<LifeState> Life = new NetworkVariable<LifeState>(LifeState.Alive);
        public readonly NetworkVariable<double> BleedEnd = new NetworkVariable<double>(0);
        public readonly NetworkVariable<float> ReviveProgress = new NetworkVariable<float>(0);
        public readonly NetworkVariable<int> PerkMask = new NetworkVariable<int>(0);
        public readonly NetworkVariable<bool> WhosWhoActive = new NetworkVariable<bool>(false);   // kölgə əkiz rejimi
        public readonly NetworkVariable<Vector3> BodyPos = new NetworkVariable<Vector3>(Vector3.zero);   // kölgə əkizin bədəni
        public readonly NetworkVariable<int> CharacterId = new NetworkVariable<int>(0);
        public readonly NetworkVariable<bool> SelfReviving = new NetworkVariable<bool>(false);
        /// <summary>EMP ilə müvəqqəti söndürülmüş içkilər (sahibdə qalır, effekti dayanır).</summary>
        public readonly NetworkVariable<int> SuspendedPerks = new NetworkVariable<int>(0);
        /// <summary>Bu vaxta qədər (server vaxtı) zombilər oyunçunu görmür: Kərkəs Şərbətinin yaşıl qazı.</summary>
        public readonly NetworkVariable<double> StealthUntil = new NetworkVariable<double>(0);
        /// <summary>Zombi Qanı bonusunun bitmə vaxtı (HUD taymeri; gizlənmənin özü StealthUntil-dədir).</summary>
        public readonly NetworkVariable<double> BloodUntil = new NetworkVariable<double>(0);
        /// <summary>Boş butulka mükafatı: əlavə içki yerləri (oyunun sonuna qədər).</summary>
        public readonly NetworkVariable<byte> ExtraPerks = new NetworkVariable<byte>(0);
        public int PerkLimit => GameConfig.MaxPerks + ExtraPerks.Value;

        public bool IsAlive => Life.Value == LifeState.Alive;
        public bool IsDowned => Life.Value == LifeState.Downed;
        public bool IsDead => Life.Value == LifeState.Dead;
        /// <summary>Zombilər bu oyunçunu hədəf ala bilər (canlıdır və gizlənməyib).</summary>
        public bool IsTargetable => IsAlive && !IsStealthed;
        public bool IsStealthed => IsSpawned && NetworkManager.ServerTime.Time < StealthUntil.Value;
        /// <summary>Oyunçunun bütün içkiləri (EMP ilə söndürülənlər daxil) - limit və "artıq var" yoxlaması üçün.</summary>
        public int OwnedPerks => PerkMask.Value | SuspendedPerks.Value;
        public float BleedLeft => Mathf.Max(0f, (float)(BleedEnd.Value - NetworkManager.ServerTime.Time));
        public CharacterDef Character => Characters.Get(CharacterId.Value);

        public event System.Action OnHurt;

        float _lastHitTime = -99f;
        PlayerHealth _reviver;
        double _selfReviveAt = -1; float _selfReviveDur = GameConfig.SoloQuickReviveTime;
        static float ReviveMul(PlayerHealth by) { var s = by.GetComponent<PlayerStats>(); return s != null && s.HasPerma(PermaPerks.Reviver) ? 0.5f : 1f; }
        // Məzar Daşı / Kölgə Əkizi üçün yıxılmadan əvvəlki vəziyyət
        int _savedPerks;
        int[] _savedSlots = { -1, -1, -1 };
        int _savedUpg, _savedAttach;

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            if (IsOwner) Local = this;
            Hp.OnValueChanged += (o, n) => { if (n < o && IsOwner) { ProcAudio.PlayUi(ProcAudio.Hurt(), 0.7f); OnHurt?.Invoke(); } };
            Life.OnValueChanged += OnLifeChanged;
            if (IsServer) GamePause.Resumed += OnPauseResumed;
            ApplyController();
        }

        void OnPauseResumed(double at, double secs)
        {
            BleedEnd.Value = GamePause.Shift(BleedEnd.Value, at, secs);
            StealthUntil.Value = GamePause.Shift(StealthUntil.Value, at, secs);
            BloodUntil.Value = GamePause.Shift(BloodUntil.Value, at, secs);
            if (_selfReviveAt > 0) _selfReviveAt = GamePause.Shift(_selfReviveAt, at, secs);
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            if (Local == this) Local = null;
            Life.OnValueChanged -= OnLifeChanged;
            GamePause.Resumed -= OnPauseResumed;
        }

        void OnLifeChanged(LifeState o, LifeState n)
        {
            ApplyController();
            if (n == LifeState.Downed) GameEvents.PlayerDowned(OwnerClientId);
            else if (n == LifeState.Alive && o == LifeState.Downed) GameEvents.PlayerRevived(OwnerClientId);
            else if (n == LifeState.Dead) GameEvents.PlayerDied(OwnerClientId);
        }

        void ApplyController()
        {
            var cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = Life.Value != LifeState.Dead;
        }

        public static PlayerHealth ForClient(ulong id)
        {
            for (int i = 0; i < All.Count; i++) if (All[i].OwnerClientId == id) return All[i];
            return null;
        }
        public static int AliveCount => All.Count(p => p.IsAlive);
        static bool Solo => All.Count == 1;

        // ================================================================ server: zərər
        /// <param name="from">zərbənin gəldiyi yer (qalxan üçün); null - qalxan qorumur</param>
        public void ServerDamage(float dmg, bool fromZombie = true, Vector3? from = null)
        {
            if (!IsServer || !IsAlive) return;
            if (from.HasValue && BakuQuarantine.World.PlacedGadget.ShieldBlocks(from.Value, transform.position, dmg)) return;
            if (from.HasValue && TryGetComponent<PlayerGadget>(out var gad) && gad.ServerAbsorb(dmg, from.Value)) return;
            _lastHitTime = Time.time;
            Hp.Value = Mathf.Max(0f, Hp.Value - dmg);
            if (Hp.Value <= 0f)
            {
                if (WhosWhoActive.Value) { WhosWhoFailed(); return; }
                GoDown();
            }
        }

        /// <summary>Maksimum can: əsas + Zireh İçkisi + "Canlı Zireh" daimi üstünlüyü.</summary>
        float MaxHpFor(int perks)
        {
            var st = GetComponent<PlayerStats>();
            return (Perks.Has(perks, Perks.Armor) ? GameConfig.PlayerArmorHp : GameConfig.PlayerBaseHp)
                 + (st != null && st.HasPerma(PermaPerks.Armor) ? GameConfig.PermaArmorHp : 0f)
                 + (GameStateManager.Instance != null && GameStateManager.Instance.Rules.Easy ? GameConfig.EasyPlayerHp : 0f);
        }

        public void ServerRefreshMaxHp(bool heal)
        {
            if (!IsServer || !IsAlive) return;
            MaxHp.Value = MaxHpFor(PerkMask.Value);
            Hp.Value = heal ? MaxHp.Value : Mathf.Min(Hp.Value, MaxHp.Value);
        }

        void GoDown()
        {
            int perks = PerkMask.Value;
            SuspendedPerks.Value = 0;
            var ws = GetComponent<WeaponSystem>();
            var st = GetComponent<PlayerStats>();
            _savedPerks = perks & ~(1 << Perks.Tombstone) & ~(1 << Perks.WhosWho);
            if (ws != null) { _savedSlots = new[] { ws.Slot0.Value, ws.Slot1.Value, ws.Slot2.Value }; _savedUpg = ws.UpgradeMask.Value; _savedAttach = ws.AttachPacked.Value; }

            Life.Value = LifeState.Downed;
            PerkMask.Value = 0;
            MaxHp.Value = MaxHpFor(0);
            Hp.Value = 0;
            BleedEnd.Value = NetworkManager.ServerTime.Time + GameConfig.BleedOutTime;
            ReviveProgress.Value = 0;
            if (st != null) { st.Downs.Value++; st.LosePoints(GameConfig.DownedPointLoss); }
            if (ws != null) ws.DownedRpc(Solo && Perks.Has(perks, Perks.Revive));
            GameStateManager.Instance?.OnPlayerDowned(this);

            // İldırım Albalısı yıxılan anda da güclü elektrik dalğası verir
            if (Perks.Has(perks, Perks.Cherry))
                Combat.ServerShock(transform.position + Vector3.up, GameConfig.CherryRadius * 1.25f, GameConfig.CherryMaxDamage, OwnerClientId);

            _tombstoneArmed = Perks.Has(perks, Perks.Tombstone);
            if (Perks.Has(perks, Perks.WhosWho))
            {
                StartWhosWho();
                return;
            }
            _selfReviveDur = GameConfig.SoloQuickReviveTime * ReviveMul(this);
            _selfReviveAt = (Solo && Perks.Has(perks, Perks.Revive)) ? NetworkManager.ServerTime.Time + _selfReviveDur : -1;
            if (st != null) { st.PermaLose(PermaPerks.HalfOff); st.PermaLose(PermaPerks.Sniper); }
            SelfReviving.Value = _selfReviveAt > 0;
            VoiceRpc("downed");
        }

        // ---- Kölgə Əkizi: bədən yerdə qalır, oyunçu yaxınlıqda yenidən doğulur
        void StartWhosWho()
        {
            BodyPos.Value = transform.position;
            WhosWhoActive.Value = true;
            Life.Value = LifeState.Alive;
            MaxHp.Value = MaxHpFor(0); Hp.Value = MaxHp.Value;
            BleedEnd.Value = NetworkManager.ServerTime.Time + GameConfig.WhosWhoTime;
            var pos = FindNearbySpawn(transform.position, 12f, 25f);
            TeleportRpc(pos);
            GetComponent<WeaponSystem>()?.ResetLoadoutRpc(Weapons.StartPistol, false);
            VoiceRpc("whoswho");
        }

        /// <summary>Kölgə əkiz öz bədənini diriltdi: içkilər (Kölgə Əkizi xaric) və silahlar qayıdır.</summary>
        public void ServerCompleteWhosWho()
        {
            if (!WhosWhoActive.Value) return;
            WhosWhoActive.Value = false;
            TeleportRpc(BodyPos.Value);
            RestoreSaved();
            BleedEnd.Value = 0;
            GameEvents.PlayerRevived(OwnerClientId);
        }

        void WhosWhoFailed()
        {
            WhosWhoActive.Value = false;
            Die();
        }

        void RestoreSaved()
        {
            PerkMask.Value = _savedPerks;
            MaxHp.Value = MaxHpFor(_savedPerks);
            Hp.Value = MaxHp.Value;
            GetComponent<WeaponSystem>()?.RestoreLoadoutRpc(_savedSlots[0], _savedSlots[1], _savedSlots[2], _savedUpg, _savedAttach);
        }

        /// <summary>Diriltmə Bıçağı (gücləndirilmiş atılan bıçaq): yıxılmış yoldaş uzaqdan dərhal dirilir.</summary>
        public void ServerReviveBy(PlayerHealth by)
        {
            if (!IsServer || !IsDowned) return;
            Revive(by);
        }

        void Revive(PlayerHealth by)
        {
            Life.Value = LifeState.Alive;
            // Toxunulmaz İçki (daimi üstünlük): yıxılandan sonra içkilər qalır (tək oyunda Dirilmə İçkisi xərclənir), bir dəfəlik
            var own = GetComponent<PlayerStats>();
            if (own != null && own.HasPerma(PermaPerks.Keeper) && Perks.CountOf(_savedPerks) > 0)
            {
                PerkMask.Value = Solo ? _savedPerks & ~(1 << Perks.Revive) : _savedPerks;
                MaxHp.Value = MaxHpFor(PerkMask.Value);
                own.PermaLose(PermaPerks.Keeper);
            }
            (by != null ? by.GetComponent<PlayerStats>() : own)?.PermaStep(PermaPerks.Reviver);
            Hp.Value = MaxHp.Value;
            ReviveProgress.Value = 0;
            _reviver = null; _selfReviveAt = -1; SelfReviving.Value = false; _tombstoneArmed = false;
            GetComponent<WeaponSystem>()?.RevivedRpc();
            if (by != null && by != this) { var st = by.GetComponent<PlayerStats>(); if (st) st.Revives.Value++; by.VoiceRpc("revived_other"); }
        }

        void Die()
        {
            Life.Value = LifeState.Dead;
            ReviveProgress.Value = 0; _reviver = null; _selfReviveAt = -1; SelfReviving.Value = false;
            var st = GetComponent<PlayerStats>(); if (st) st.LosePoints(GameConfig.BleedOutPointLoss);
            // Məzar Daşı (yalnız co-op): yıxılmadan əvvəlki silah və içkilər ölüm yerində qalır
            if (!Solo && _tombstoneArmed)
                GameStateManager.Instance?.SpawnTombstone(this, transform.position, _savedPerks, _savedSlots, _savedUpg, _savedAttach);
            _tombstoneArmed = false;
            GameStateManager.Instance?.OnPlayerDied(this);
        }

        bool _tombstoneArmed;

        public void ServerRespawn(Vector3 pos, int startWeapon)
        {
            if (!IsServer) return;
            Life.Value = LifeState.Alive;
            WhosWhoActive.Value = false;
            PerkMask.Value = 0; SuspendedPerks.Value = 0; StealthUntil.Value = 0;
            GetComponent<PlayerGadget>()?.ServerClear();
            MaxHp.Value = MaxHpFor(0);
            Hp.Value = MaxHp.Value;
            ReviveProgress.Value = 0;
            TeleportRpc(pos);
            GetComponent<WeaponSystem>()?.ResetLoadoutRpc(startWeapon, true);
        }

        /// <summary>Raund gedərkən qoşuldu: növbəti raunda qədər tamaşaçıdır (RespawnDead oyuna salır).</summary>
        public void ServerWaitForRound()
        {
            if (!IsServer) return;
            Life.Value = LifeState.Dead; Hp.Value = 0f;
        }

        /// <summary>Yaddaşdan / başqa hostdan davam: içkilər və əlavə yerlər (server).</summary>
        public void ServerRestorePerks(int perks, int extra)
        {
            if (!IsServer) return;
            if (!IsAlive) Life.Value = LifeState.Alive;
            WhosWhoActive.Value = false; SuspendedPerks.Value = 0; ReviveProgress.Value = 0; SelfReviving.Value = false; _selfReviveAt = -1; _reviver = null;
            PerkMask.Value = perks; ExtraPerks.Value = (byte)Mathf.Clamp(extra, 0, 9);
            MaxHp.Value = MaxHpFor(perks); Hp.Value = MaxHp.Value;
        }

        /// <summary>Məzar Daşından bərpa (server).</summary>
        public void ServerRestoreFromTombstone(int perks, int s0, int s1, int s2, int upg, int attach)
        {
            PerkMask.Value = perks & ~(1 << Perks.Tombstone);
            MaxHp.Value = MaxHpFor(perks);
            Hp.Value = MaxHp.Value;
            GetComponent<WeaponSystem>()?.RestoreLoadoutRpc(s0, s1, s2, upg, attach);
        }

        /// <param name="free">mükafat: içki limiti yoxlanmır</param>
        public bool ServerAddPerk(int perk, bool free = false)
        {
            if (!IsServer || Perks.Has(OwnedPerks, perk)) return false;
            if (!free && Perks.CountOf(OwnedPerks) >= PerkLimit) return false;
            PerkMask.Value |= 1 << perk;
            if (perk == Perks.Armor) { MaxHp.Value = MaxHpFor(PerkMask.Value); Hp.Value = MaxHp.Value; }
            PerkGrantedRpc(perk);
            return true;
        }

        /// <summary>Easter egg-in ikinci yolu: bütün içkilər birdən, limitə baxmadan.</summary>
        public void ServerAllPerks()
        {
            if (!IsServer || !IsAlive) return;
            int all = (1 << Perks.Count) - 1;
            if (Solo) all &= ~(1 << Perks.Tombstone);                       // tək oyunda mənasızdır
            PerkMask.Value = all & ~SuspendedPerks.Value;
            MaxHp.Value = MaxHpFor(PerkMask.Value); Hp.Value = MaxHp.Value;
            PerkGrantedRpc(Perks.Armor);
        }

        /// <summary>EMP: içkinin effekti müvəqqəti dayanır, amma oyunçuda qalır (off=false - geri qaytarır).</summary>
        public void ServerSuspendPerk(int perk, bool off)
        {
            if (!IsServer) return;
            int bit = 1 << perk;
            if (off)
            {
                if ((PerkMask.Value & bit) == 0) return;
                PerkMask.Value &= ~bit; SuspendedPerks.Value |= bit;
                if (perk == Perks.Armor) { MaxHp.Value = MaxHpFor(PerkMask.Value); Hp.Value = Mathf.Min(Hp.Value, MaxHp.Value); }
            }
            else
            {
                if ((SuspendedPerks.Value & bit) == 0) return;
                SuspendedPerks.Value &= ~bit; PerkMask.Value |= bit;
                if (perk == Perks.Armor && IsAlive) MaxHp.Value = MaxHpFor(PerkMask.Value);      // can bərpa ilə dolur
            }
        }

        /// <summary>Zombilər ən azı bu qədər saniyə oyunçunu görmür.</summary>
        public void ServerHide(double seconds)
        {
            if (!IsServer) return;
            double until = NetworkManager.ServerTime.Time + seconds;
            if (until > StealthUntil.Value) StealthUntil.Value = until;
        }

        /// <summary>Yerli oyunçunun HUD-u bu vaxta qədər (Time.time) söndürülüb (EMP).</summary>
        public static float HudOffUntil { get; private set; }
        [Rpc(SendTo.Owner)]
        public void EmpHudRpc(float secs) => HudOffUntil = Time.time + secs;

        static Vector3 FindNearbySpawn(Vector3 from, float minD, float maxD)
        {
            for (int i = 0; i < 16; i++)
            {
                var off = Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward * Random.Range(minD, maxD);
                if (NavMesh.SamplePosition(from + off, out var hit, 4f, NavMesh.AllAreas)) return hit.position;
            }
            return from;
        }

        void Update()
        {
            if (!IsSpawned || !IsServer) return;
            double now = NetworkManager.ServerTime.Time;
            switch (Life.Value)
            {
                case LifeState.Alive:
                    if (WhosWhoActive.Value && now >= BleedEnd.Value) { WhosWhoFailed(); break; }
                    float delay = Hp.Value < MaxHp.Value * GameConfig.LowHealthFrac ? GameConfig.RegenDelayLow : GameConfig.RegenDelay;
                    if (Hp.Value < MaxHp.Value && Time.time - _lastHitTime > delay)
                        Hp.Value = Mathf.Min(MaxHp.Value, Hp.Value + GameConfig.RegenPerSec * Time.deltaTime);
                    break;

                case LifeState.Downed:
                    if (_selfReviveAt > 0)
                    {
                        ReviveProgress.Value = Mathf.Clamp01(1f - (float)((_selfReviveAt - now) / _selfReviveDur));
                        if (now >= _selfReviveAt) Revive(this);
                        break;
                    }
                    bool beingRevived = _reviver != null && _reviver.IsAlive && !_reviver.WhosWhoActive.Value &&
                                        Vector3.Distance(_reviver.transform.position, transform.position) <= GameConfig.ReviveRange + 0.7f;
                    if (beingRevived)
                    {
                        float t = Perks.ReviveTime(_reviver.PerkMask.Value) * ReviveMul(_reviver);
                        ReviveProgress.Value = Mathf.Min(1f, ReviveProgress.Value + Time.deltaTime / t);
                        BleedEnd.Value += Time.deltaTime;            // diriltmə zamanı qan itirmə dayanır
                        if (ReviveProgress.Value >= 1f) { Revive(_reviver); break; }
                    }
                    else if (ReviveProgress.Value > 0f) ReviveProgress.Value = 0f;
                    if (!beingRevived && now >= BleedEnd.Value) Die();
                    break;
            }
        }

        // ================================================================ RPC
        /// <summary>Bu oyunçu (diriltən) yıxılmış yoldaşı diriltməyə başlayır/dayanır.</summary>
        [Rpc(SendTo.Server)]
        public void ReviveHoldRpc(NetworkObjectReference target, bool holding)
        {
            if (!target.TryGet(out var no)) return;
            var t = no.GetComponent<PlayerHealth>();
            if (t == null || t == this || !t.IsDowned) return;
            if (holding && IsAlive) t._reviver = this;
            else if (t._reviver == this) t._reviver = null;
        }

        /// <summary>Kölgə əkiz öz bədənini diriltməyi bitirdi (sahib saxlama vaxtını özü sayır, server məsafəni yoxlayır).</summary>
        [Rpc(SendTo.Server)]
        public void WhosWhoReviveRpc()
        {
            if (!WhosWhoActive.Value || !IsAlive) return;
            if (Vector3.Distance(transform.position, BodyPos.Value) > GameConfig.ReviveRange + 1f) return;
            ServerCompleteWhosWho();
        }

        [Rpc(SendTo.Owner)]
        public void TeleportRpc(Vector3 pos)
        {
            var m = GetComponent<PlayerMotor>();
            if (m != null) m.Teleport(pos);
            else transform.position = pos;
        }

        [Rpc(SendTo.Owner)]
        void PerkGrantedRpc(int perk) => GameEvents.LocalPerk(perk);

        [Rpc(SendTo.ClientsAndHost)]
        public void VoiceRpc(string key) => GameEvents.VoiceLine(key, OwnerClientId);
    }
}
