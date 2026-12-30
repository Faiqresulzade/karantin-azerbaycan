// Karantin Azərbaycan - oyunçunun daimi inkişafının matçdakı tərəfi. Telefon matçın əvvəlində qeydləri göndərir, server
// dəyişir, telefon dəyişəni saxlayır. Yalnız adi ayarlı oyunda işləyir ("Oyun ayarları" dəyişdirilibsə heç nə yazılmır).
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public partial class PlayerStats
    {
        public readonly NetworkVariable<int> Perma = new NetworkVariable<int>(0);
        public readonly NetworkVariable<int> Bank = new NetworkVariable<int>(0);
        public readonly NetworkVariable<int> Locker = new NetworkVariable<int>(0);
        /// <summary>Bu matçda bank, şkaf və daimi üstünlüklər işləyir.</summary>
        public readonly NetworkVariable<bool> ProfileOn = new NetworkVariable<bool>(false);

        readonly int[] _permaProg = new int[PermaPerks.Count];
        int _headsAtRound, _boardsAtRound, _instaKills, _doubleEarned;
        bool _instaWas, _doubleWas, _avenged, _fourPerks;
        float _permaTick;

        public bool HasPerma(int i) => PermaPerks.Has(Perma.Value, i);
        /// <summary>Qoşa Xal vaxtı yarı qiymət aktivdir.</summary>
        public bool HalfOffNow => HasPerma(PermaPerks.HalfOff) && GameStateManager.Instance != null && GameStateManager.Instance.DoublePointsActive;
        public int CostNow(int cost) => HalfOffNow ? Mathf.RoundToInt(cost * 0.5f / 10f) * 10 : cost;

        void InitProfile()
        {
            if (!IsOwner) return;
            Perma.OnValueChanged += (o, n) => { if (ProfileOn.Value) Profile.Perma = n; };
            Bank.OnValueChanged += (o, n) => { if (ProfileOn.Value) { Profile.Bank = n; Profile.Save(); } };
            Locker.OnValueChanged += (o, n) => { if (ProfileOn.Value) { Profile.Locker = n; Profile.Save(); } };
            var prog = new int[PermaPerks.Count];
            for (int i = 0; i < prog.Length; i++) prog[i] = Profile.PermaProgress(i);
            ProfileRpc(Profile.Perma, Profile.Bank, Profile.LockerValid(Profile.Locker) ? Profile.Locker : 0, prog, Services.StartBonus);
        }

        [Rpc(SendTo.Server)]
        void ProfileRpc(int perma, int bank, int locker, int[] prog, bool startBonus)
        {
            var gs = GameStateManager.Instance;
            if (ProfileOn.Value || gs == null || !gs.Rules.IsDefault) return;
            for (int i = 0; i < _permaProg.Length && prog != null && i < prog.Length; i++) _permaProg[i] = Mathf.Clamp(prog[i], 0, PermaPerks.Goal(i) - 1);
            Bank.Value = Mathf.Clamp(bank, 0, GameConfig.BankCap);
            Locker.Value = Profile.LockerValid(locker) ? locker : 0;
            Perma.Value = perma & ((1 << PermaPerks.Count) - 1);
            ProfileOn.Value = true;
            _startBonus = startBonus;
            GetComponent<PlayerHealth>()?.ServerRefreshMaxHp(true);
        }

        bool _startBonus;

        /// <summary>Server: matçdan əvvəl baxılan videonun xalı. Yalnız yeni matçın birinci raundunda; davam edən oyunda bonus növbəti matça qalır.</summary>
        void GiveStartBonus(GameStateManager gs)
        {
            _startBonus = false;
            if (gs.ResumedMatch.Value || gs.Round.Value > gs.Rules.StartRound) return;
            Points.Value += GameConfig.AdStartPoints;
            StartBonusRpc();
        }

        [Rpc(SendTo.Owner)]
        void StartBonusRpc() { Services.StartBonus = false; GameEvents.Notice(Loc.Format("ad_start_ok", GameConfig.AdStartPoints)); }

        // ================================================================ daimi üstünlüklər (server)
        /// <summary>Şərtə doğru irəliləyiş; dolanda üstünlük açılır.</summary>
        public void PermaStep(int i, int n = 1)
        {
            if (!IsServer || !ProfileOn.Value || HasPerma(i)) return;
            _permaProg[i] += n;
            if (_permaProg[i] >= PermaPerks.Goal(i))
            {
                _permaProg[i] = 0;
                Perma.Value |= 1 << i;
                PermaNoticeRpc(i, true);
                if (i == PermaPerks.Armor) GetComponent<PlayerHealth>()?.ServerRefreshMaxHp(false);
            }
            PermaProgressRpc(i, _permaProg[i]);
        }

        public void PermaLose(int i)
        {
            if (!IsServer || !HasPerma(i)) return;
            Perma.Value &= ~(1 << i);
            PermaNoticeRpc(i, false);
            if (i == PermaPerks.Armor) GetComponent<PlayerHealth>()?.ServerRefreshMaxHp(false);
        }

        [Rpc(SendTo.Owner)]
        void PermaProgressRpc(int i, int v) => Profile.SetPermaProgress(i, v);

        [Rpc(SendTo.Owner)]
        void PermaNoticeRpc(int i, bool on) => GameEvents.Announce(on ? "perma_on" : "perma_off", i);

        /// <summary>Server: bu raundda tapança ilə öldürülənlər ("Tapançaçı" sıfır olanda itir).</summary>
        public int PistolKillsThisRound { get; set; }

        /// <summary>Raund bitdi: Nişançı (bu raundda baş yoxdursa) və Dülgər (sınıq pəncərə qalıb, taxta vurulmayıbsa) itir.</summary>
        public void PermaRoundEnd(bool windowsBroken)
        {
            if (!IsServer) return;
            if (Headshots.Value == _headsAtRound) PermaLose(PermaPerks.Marksman);
            if (windowsBroken && BoardsRepaired.Value == _boardsAtRound) PermaLose(PermaPerks.Carpenter);
            if (PistolKillsThisRound == 0) PermaLose(PermaPerks.Pistolero);
            PistolKillsThisRound = 0;
            _headsAtRound = Headshots.Value; _boardsAtRound = BoardsRepaired.Value;
        }

        public void PermaRoundStart(int round) { if (round >= GameConfig.PermaArmorMaxRound) PermaLose(PermaPerks.Armor); }

        /// <summary>Ani Qisas: Ani Ölüm vaxtı bu oyunçuya toxunan zombi ölür. True - zərbə keçmir.</summary>
        public bool PermaAvenge()
        {
            var gs = GameStateManager.Instance;
            if (gs == null || !gs.InstaKillActive || !HasPerma(PermaPerks.Avenger)) return false;
            _avenged = true;
            return true;
        }

        int _journalRound = -1; float _journalAt;

        /// <summary>Yerli oyunçu: matçın indiyə qədərki nəticəsini telefona yaz (bax MatchJournal).</summary>
        void CommitJournal()
        {
            if (_journalRound < 0) return;
            var gs = GameStateManager.Instance;                          // çıxışda oyun vəziyyəti artıq silinmiş ola bilər
            MatchJournal.Commit(gs != null && gs.IsSpawned ? gs.Round.Value : _journalRound, Points.Value, Kills.Value, Headshots.Value, Downs.Value, Revives.Value);
        }

        /// <summary>Hər yeni raundda və oyun bitəndə yazır; birinci çağırışda jurnalı açır (qaydalar şəbəkədən gələndən sonra).</summary>
        void JournalTick()
        {
            var gs = GameStateManager.Instance;
            if (gs == null || !gs.IsSpawned || gs.Round.Value == _journalRound) return;
            if (_journalRound < 0)
            {
                if (_journalAt <= 0f) _journalAt = Time.time + 2f;             // şəbəkədən gələn başlanğıc dəyərlər yerinə otursun
                if (Time.time < _journalAt) return;
                bool resumed = gs.ResumedMatch.Value;
                // oyunun ortasında qoşulan: öldürmələri sayılır, amma çatılmış raund onun rekordu deyil
                MatchJournal.Begin(Maps.Current.Key, gs.Rules.IsDefault, !resumed && gs.Round.Value > gs.Rules.StartRound ? gs.Round.Value : 0, !gs.UsedSecondChance, PlayerHealth.All.Count);
                if (resumed) MatchJournal.Resume(gs.Round.Value + (gs.State.Value == GameState.RoundActive ? 0 : 1), Kills.Value, Headshots.Value, Downs.Value, Revives.Value);
            }
            _journalRound = gs.Round.Value;
            CommitJournal();
            Profile.Save();                              // raundda bir dəfə: nəticə, rekord və daimi üstünlüklər birlikdə
        }

        void Update()
        {
            if (IsSpawned && IsOwner) { JournalTick(); CommsTick(); }
            if (!IsSpawned || !IsServer || Time.time < _permaTick) return;
            _permaTick = Time.time + 0.25f;
            var gs = GameStateManager.Instance;
            if (gs == null || !ProfileOn.Value) return;
            if (_startBonus) GiveStartBonus(gs);
            // Ani Ölüm başlayıb-bitəndə: heç kimi öldürməyən yaxınlaşır, istifadə edən itirir
            bool insta = gs.InstaKillActive;
            if (insta && !_instaWas) { _instaKills = Kills.Value; _avenged = false; }
            else if (!insta && _instaWas)
            {
                if (_avenged) PermaLose(PermaPerks.Avenger);
                else if (Kills.Value == _instaKills) PermaStep(PermaPerks.Avenger);
            }
            _instaWas = insta;
            bool dbl = gs.DoublePointsActive;
            if (dbl && !_doubleWas) _doubleEarned = Earned.Value;
            else if (!dbl && _doubleWas && Earned.Value - _doubleEarned >= GameConfig.PermaDoubleEarn) PermaStep(PermaPerks.HalfOff);
            _doubleWas = dbl;
            // eyni anda 4 içki (matçda bir dəfə sayılır)
            if (!_fourPerks && TryGetComponent<PlayerHealth>(out var ph) && Perks.CountOf(ph.OwnedPerks) >= GameConfig.MaxPerks)
            { _fourPerks = true; PermaStep(PermaPerks.Keeper); }
        }

        /// <summary>Server: içki maşından alındı.</summary>
        public void PermaPerkBought(int perk, int paid)
        {
            var gs = GameStateManager.Instance;
            if (perk == Perks.Armor && gs != null && gs.Round.Value <= GameConfig.PermaArmorEarnRound) PermaStep(PermaPerks.Armor);
            if (HasPerma(PermaPerks.CashBack))
            {
                var m = GetComponent<PlayerMotor>();
                if (m != null && m.NetStance.Value != Stance.Stand) { Points.Value += Mathf.Min(GameConfig.CashBackMax, paid / 2 / 10 * 10); }
                else PermaLose(PermaPerks.CashBack);
            }
            else PermaStep(PermaPerks.CashBack);
        }

        // ================================================================ bank (server)
        public bool ServerDeposit()
        {
            if (!IsServer || !ProfileOn.Value || Points.Value < GameConfig.BankStep || Bank.Value + GameConfig.BankStep > GameConfig.BankCap) return false;
            Points.Value -= GameConfig.BankStep;            // xərc sayılmır (tapşırıqlara daxil deyil)
            Bank.Value += GameConfig.BankStep;
            return true;
        }

        public bool ServerWithdraw()
        {
            if (!IsServer || !ProfileOn.Value || Bank.Value < GameConfig.BankStep) return false;
            Bank.Value -= GameConfig.BankStep;
            Points.Value += GameConfig.BankStep - GameConfig.BankFee;
            return true;
        }
    }
}
