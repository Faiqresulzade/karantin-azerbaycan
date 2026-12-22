// Karantin Azərbaycan - tapşırıqların server vəziyyəti: daş şirlər (Təbərzin), dörd məşəl (möcüzə silahın pulsuz
// gücləndirilməsi), gizli narlar (musiqi) və Easter egg-in ikinci yolu ("şəhəri qoru").
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.World
{
    public partial class WorldState
    {
        // ================================================================ daş şirlər
        public NetworkList<byte> HeadFed;
        public int HeadMealsOf(int i) => HeadFed != null && i >= 0 && i < HeadFed.Count ? HeadFed[i] : 0;
        public int HeadsFull { get { int n = 0; if (HeadFed != null) for (int i = 0; i < HeadFed.Count; i++) if (HeadFed[i] >= GameConfig.HeadMeals) n++; return n; } }
        /// <summary>Üç şir də doyub: Təbərzini götürmək olar.</summary>
        public bool AxeReady => HeadFed != null && HeadFed.Count > 0 && HeadsFull >= HeadFed.Count;

        void InitQuests()
        {
            HeadFed.Clear();
            for (int i = 0; i < LionHead.All.Count; i++) HeadFed.Add(0);
            TorchMask.Value = 0; TorchSeed.Value = (byte)Random.Range(0, 24);
            NarMask.Value = 0; RitualPath.Value = 0; DefendDone.Value = false;
        }

        /// <summary>Zombi öldü: yaxındakı ac şir onu yeyir (True - ruh başqa yerə getmir).</summary>
        bool FeedHead(Vector3 pos)
        {
            var heads = LionHead.All;
            for (int i = 0; i < HeadFed.Count && i < heads.Count; i++)
            {
                if (heads[i] == null || HeadFed[i] >= GameConfig.HeadMeals) continue;
                if ((heads[i].transform.position - pos).sqrMagnitude > GameConfig.HeadRadius * GameConfig.HeadRadius) continue;
                HeadFed[i] = (byte)(HeadFed[i] + 1);
                HeadAteRpc(pos + Vector3.up, i);
                if (HeadFed[i] >= GameConfig.HeadMeals) GameStateManager.Instance?.AnnounceAll(AxeReady ? "heads_done" : "head_full", HeadsFull);
                return true;
            }
            return false;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void HeadAteRpc(Vector3 from, int i)
        {
            var h = LionHead.All;
            if (i >= 0 && i < h.Count && h[i] != null) h[i].Eat(from);
        }

        // ================================================================ dörd məşəl
        public readonly NetworkVariable<byte> TorchMask = new NetworkVariable<byte>(0);
        public readonly NetworkVariable<byte> TorchSeed = new NetworkVariable<byte>(0);
        public bool TorchLit(int i) => (TorchMask.Value & (1 << i)) != 0;
        public bool TorchesDone => TorchMask.Value == 15;
        int TorchesLit { get { int n = 0; for (int i = 0; i < 4; i++) if (TorchLit(i)) n++; return n; } }

        /// <summary>i-ci məşəlin sırası (0..3): lövhəsindəki nöqtələrin sayı minus bir. Hər oyunda təsadüfi.</summary>
        public int TorchOrder(int i)
        {
            // 24 düzülüşün TorchSeed-ci üzvü (faktorial say sistemi)
            int s = TorchSeed.Value % 24, used = 0, f = 6;
            for (int k = 0; k < 4; k++)
            {
                int pick = s / f; s %= f; if (k < 3) f /= 3 - k;
                for (int v = 0; v < 4; v++)
                {
                    if ((used & (1 << v)) != 0) continue;
                    if (pick-- == 0) { used |= 1 << v; if (k == i) return v; break; }
                }
            }
            return i;
        }

        /// <summary>Möcüzə silahla vurulan nöqtə (server): sıradakı məşəldirsə yanır, səhv məşəldirsə hamısı sönür.</summary>
        public void ServerTorchHit(Vector3 point, int weaponId, PlayerHealth by)
        {
            if (!IsServer || TorchesDone || by == null || !Weapons.Get(weaponId).IsWonder || weaponId != Maps.Current.WonderWeapon) return;
            var all = QuestTorch.All;
            for (int i = 0; i < all.Count && i < 4; i++)
            {
                if (all[i] == null || TorchLit(i) || Vector3.Distance(all[i].FlamePoint, point) > GameConfig.TorchHitRadius) continue;
                var gs = GameStateManager.Instance;
                if (TorchOrder(i) != TorchesLit) { TorchMask.Value = 0; gs?.AnnounceAll("torch_reset", 0); return; }
                TorchMask.Value |= (byte)(1 << i);
                if (!TorchesDone) { gs?.AnnounceAll("torch_lit", TorchesLit); return; }
                gs?.AnnounceAll("torch_done", 0);
                var ws = by.GetComponent<WeaponSystem>();
                if (ws != null && ws.HasWeapon(weaponId)) ws.GrantWeaponRpc(weaponId, true);           // yandıranın silahı dərhal güclənir
                by.VoiceRpc("pap");
                return;
            }
        }

        /// <summary>Bu silahın gücləndirilməsi pulsuzdur (məşəllər yandırılıb).</summary>
        public bool FreeUpgrade(int weaponId) => TorchesDone && weaponId == Maps.Current.WonderWeapon;

        // ================================================================ gizli narlar: üçü də tapılanda musiqi
        public readonly NetworkVariable<byte> NarMask = new NetworkVariable<byte>(0);
        public bool ServerFindNar(int i)
        {
            if (!IsServer || (NarMask.Value & (1 << i)) != 0) return false;
            NarMask.Value |= (byte)(1 << i);
            if (NarMask.Value == 7) SecretMusicRpc();
            return true;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void SecretMusicRpc() => GameEvents.SecretMusic();

        // ================================================================ Easter egg: ikinci yol (şəhəri qoru)
        /// <summary>Gedən ritualın yolu: 0 - yox, 1 - evakuasiya, 2 - müdafiə.</summary>
        public readonly NetworkVariable<byte> RitualPath = new NetworkVariable<byte>(0);
        /// <summary>Müdafiə yolu tamamlanıb: hamıda bütün içkilər var, oyun davam edir, hər iki yol bağlıdır.</summary>
        public readonly NetworkVariable<bool> DefendDone = new NetworkVariable<bool>(false);

        /// <summary>Müdafiə yolunda vaxt yalnız kimsə ocağın yanında olanda gedir (server).</summary>
        void TickDefend(EggRitual r)
        {
            if (r == null || PlayersNear(r.transform.position, GameConfig.DefendRadius) > 0) return;
            RitualEnd.Value += Time.deltaTime;
        }

        void FinishDefend()
        {
            DefendDone.Value = true;
            RitualEnd.Value = 0; RitualPath.Value = 0;
            foreach (var p in PlayerHealth.All) if (p.IsAlive && !p.WhosWhoActive.Value) p.ServerAllPerks();
            GameStateManager.Instance?.AnnounceAll("defend_done", 0);
        }

        // ================================================================ matçın surəti (MatchSnapshot.Extra)
        int[] CaptureExtra()
        {
            int heads = 0;
            for (int i = 0; i < HeadFed.Count && i < 8; i++) heads |= (HeadFed[i] & 0xF) << (i * 4);
            return new[] { heads, TorchMask.Value | (TorchSeed.Value << 8) | (NarMask.Value << 16), DefendDone.Value ? 1 : 0 };
        }

        void ApplyExtra(int[] a)
        {
            if (a == null || a.Length < 3) return;
            for (int i = 0; i < HeadFed.Count && i < 8; i++) HeadFed[i] = (byte)((a[0] >> (i * 4)) & 0xF);
            TorchMask.Value = (byte)(a[1] & 0xFF); TorchSeed.Value = (byte)((a[1] >> 8) & 0xFF); NarMask.Value = (byte)((a[1] >> 16) & 0xFF);
            DefendDone.Value = (a[2] & 1) != 0; RitualPath.Value = 0;
        }
    }
}
