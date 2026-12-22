// Karantin Azərbaycan - xəritə içi tapşırıqların server vəziyyəti: ruh sandıqları, mükafatlar, Bəxt Maşını (Origins).
using System.Collections.Generic;
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.World
{
    public enum FizzPhase : byte { Idle, Spinning, Result, Moving }

    public partial class WorldState
    {
        // ================================================================ ruh sandıqları
        public NetworkList<byte> ChestFill;
        public int ChestSoulsOf(int i) => ChestFill != null && i >= 0 && i < ChestFill.Count ? ChestFill[i] : 0;
        public int ChestsFull { get { int n = 0; if (ChestFill != null) for (int i = 0; i < ChestFill.Count; i++) if (ChestFill[i] >= GameConfig.ChestSouls) n++; return n; } }

        void InitObjectives()
        {
            ChestFill.Clear();
            for (int i = 0; i < SoulChest.All.Count; i++) ChestFill.Add(0);
            var f = FizzMachine.All;
            FizzLocation.Value = f.Count > 0 ? f[Random.Range(0, f.Count)].Location : -1;
        }

        /// <summary>Zombi öldü və ruhu möhürə getmədi: yaxındakı dolmamış sandığa axır.</summary>
        void FillChest(Vector3 pos)
        {
            var chests = SoulChest.All;
            for (int i = 0; i < ChestFill.Count && i < chests.Count; i++)
            {
                if (chests[i] == null || ChestFill[i] >= GameConfig.ChestSouls) continue;
                if ((chests[i].transform.position - pos).sqrMagnitude > GameConfig.ChestRadius * GameConfig.ChestRadius) continue;
                ChestFill[i] = (byte)(ChestFill[i] + 1);
                ChestSoulRpc(pos + Vector3.up, i);
                if (ChestFill[i] >= GameConfig.ChestSouls)
                {
                    bool all = ChestsFull >= ChestFill.Count;
                    GameStateManager.Instance?.AnnounceAll(all ? "chests_done" : "chest_full", i + 1);
                }
                return;
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        void ChestSoulRpc(Vector3 from, int i)
        {
            var c = SoulChest.All;
            if (i >= 0 && i < c.Count && c[i] != null) SoulWisp.Spawn(from, c[i].transform.position + Vector3.up * 0.6f);
        }

        // ================================================================ tapşırıqlar və mükafatlar
        float _challengeAt;
        void TickChallenges()
        {
            if (Time.time < _challengeAt) return;
            _challengeAt = Time.time + 0.5f;
            foreach (var s in PlayerStats.All)
                for (int i = 0; i < Challenges.Count; i++)
                {
                    int bit = 1 << i;
                    if ((s.NotifiedChallenges & bit) != 0 || !Challenges.Done(i, s, this)) continue;
                    s.NotifiedChallenges |= bit;
                    s.NoticeRpc("ch_done", i);
                }
        }

        public bool ServerClaimReward(PlayerHealth ph, PlayerStats st, WeaponSystem ws)
        {
            if (!IsServer || ph == null || st == null || ws == null || !ph.IsAlive || ph.WhosWhoActive.Value) return false;
            int r = Challenges.NextReward(st, this);
            if (r < 0) return false;
            var gs = GameStateManager.Instance;
            switch (r)
            {
                case Challenges.Headshots:                     // əldəki silah pulsuz güclənir; artıq güclüdürsə əlavə taxılır
                {
                    int id = ws.CurrentWeaponId;
                    if (!ws.HasWeapon(id)) return false;
                    if (!ws.IsUpgraded(id)) ws.GrantWeaponRpc(id, true);
                    else
                    {
                        var att = Attachments.Pick(Weapons.Get(id), ws.AttachOf(id));
                        if (att != Attachment.None) ws.FitAttachRpc(id, (byte)att);
                        else { ws.GrantWeaponRpc(id, true); st.AddPoints(1000, false); }     // güclü möcüzə silaha əlavə taxılmır: tam patron + 1000 xal
                    }
                    ph.VoiceRpc("pap");
                    break;
                }
                case Challenges.Spend:
                {
                    int p = RandomPerkFor(ph);
                    if (p < 0) st.AddPoints(2500, false); else ph.ServerAddPerk(p, true);
                    break;
                }
                case Challenges.Generators:
                    gs?.ApplyPowerUp(PowerUpKind.MaxAmmo, ph.OwnerClientId, ph.transform.position);
                    gs?.ApplyPowerUp(PowerUpKind.ZombieBlood, ph.OwnerClientId, ph.transform.position);
                    break;
                default:
                    ph.ExtraPerks.Value = (byte)(ph.ExtraPerks.Value + 1);
                    break;
            }
            st.Claimed.Value = (byte)(st.Claimed.Value | (1 << r));
            return true;
        }

        /// <summary>Oyunçuda olmayan təsadüfi içki (tək oyunda mənasız/bitmiş olanlar xaric). Yoxdursa -1.</summary>
        int RandomPerkFor(PlayerHealth ph)
        {
            bool solo = PlayerHealth.All.Count <= 1;
            var pool = new List<int>();
            for (int p = 0; p < Perks.Count; p++)
            {
                if (Perks.Has(ph.OwnedPerks, p) || PerkEmped(p)) continue;
                if (solo && (p == Perks.Tombstone || (p == Perks.Revive && SoloQrBought.Value >= GameConfig.SoloQuickReviveUses))) continue;
                pool.Add(p);
            }
            return pool.Count == 0 ? -1 : pool[Random.Range(0, pool.Count)];
        }

        // ================================================================ Bəxt Maşını
        public readonly NetworkVariable<int> FizzLocation = new NetworkVariable<int>(-1);
        public readonly NetworkVariable<FizzPhase> Fizz = new NetworkVariable<FizzPhase>(FizzPhase.Idle);
        public readonly NetworkVariable<int> FizzPerk = new NetworkVariable<int>(-1);
        public readonly NetworkVariable<ulong> FizzUser = new NetworkVariable<ulong>(ulong.MaxValue);
        public readonly NetworkVariable<double> FizzEnd = new NetworkVariable<double>(0);
        int _fizzUses;

        public bool ServerUseFizz(PlayerHealth ph, PlayerStats st)
        {
            if (!IsServer || Fizz.Value != FizzPhase.Idle || Perks.CountOf(ph.OwnedPerks) >= ph.PerkLimit) return false;
            int p = RandomPerkFor(ph);
            if (p < 0 || !st.TrySpend(GameConfig.FizzCost)) return false;
            _fizzUses++;
            FizzPerk.Value = p; FizzUser.Value = ph.OwnerClientId;
            Fizz.Value = FizzPhase.Spinning; FizzEnd.Value = Now + GameConfig.FizzSpinTime;
            return true;
        }

        public bool ServerTakeFizz(PlayerHealth ph)
        {
            if (!IsServer || Fizz.Value != FizzPhase.Result || FizzUser.Value != ph.OwnerClientId) return false;
            int p = FizzPerk.Value;
            if (!ph.ServerAddPerk(p)) return false;
            if (p == Perks.Revive && PlayerHealth.All.Count <= 1) SoloQrBought.Value++;
            ph.VoiceRpc("perk_" + Perks.Keys[p]);
            EndFizz();
            return true;
        }

        void EndFizz()
        {
            FizzPerk.Value = -1; FizzUser.Value = ulong.MaxValue;
            bool move = FizzMachine.All.Count > 1 && _fizzUses >= GameConfig.FizzMinUses && Random.value < GameConfig.FizzMoveChance;
            Fizz.Value = move ? FizzPhase.Moving : FizzPhase.Idle;
            FizzEnd.Value = Now + GameConfig.FizzMoveTime;
        }

        void TickFizz()
        {
            if (Fizz.Value == FizzPhase.Idle || Now < FizzEnd.Value) return;
            switch (Fizz.Value)
            {
                case FizzPhase.Spinning: Fizz.Value = FizzPhase.Result; FizzEnd.Value = Now + GameConfig.FizzPickTime; break;
                case FizzPhase.Result: EndFizz(); break;                       // götürülmədi - itdi (BO2)
                case FizzPhase.Moving:
                {
                    var o = FizzMachine.All.Where(f => f.Location != FizzLocation.Value).ToList();
                    if (o.Count > 0) FizzLocation.Value = o[Random.Range(0, o.Count)].Location;
                    _fizzUses = 0; Fizz.Value = FizzPhase.Idle;
                    GameStateManager.Instance?.AnnounceAll("fizz_moved", 0);
                    break;
                }
            }
        }
    }
}
