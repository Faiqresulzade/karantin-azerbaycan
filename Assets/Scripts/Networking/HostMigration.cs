// Karantin Azərbaycan - host çıxanda (və ya telefonu sönəndə) oyunun davamı (klassik "host migration"). Hər oyunçuda matçın son surəti
// və qalanların siyahısı var (GameStateManager.SnapshotRpc). Əlaqə kəsiləndə əvvəlcə köhnə host yoxlanır (bəlkə bizim telefon arxa
// fonda qalmışdı), cavab vermirsə hamı eyni sıra ilə baxır: ən əvvəl qoşulan yeni host olur
// və matçı surətdən açır, qalanlar onun ünvanına qoşulur; o da cavab verməsə, növbəti. Raund əvvəldən başlayır.
using System.Collections.Generic;
using System.Threading.Tasks;
using BakuQuarantine.Core;
using BakuQuarantine.UI;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.Networking
{
    public static class HostMigration
    {
        public struct Seat { public ulong Client; public string Id, Address; }

        static byte[] _data; static readonly List<Seat> _seats = new List<Seat>();
        static float _at;
        public static bool Running { get; private set; }
        /// <summary>Yarımçıq matç var və surəti təzədir - host itsə davam etmək olar.</summary>
        public static bool Ready => _data != null && _seats.Count > 0 && Time.realtimeSinceStartup - _at < 120f;

        public static void Remember(byte[] data, string peers)
        {
            _data = data; _at = Time.realtimeSinceStartup;
            _seats.Clear(); _seats.AddRange(Parse(peers));
        }

        /// <summary>Test üçün: oyunçu kodu -> ünvan (bir kompüterdə hamının ünvanı eyni görünür).</summary>
        public static System.Func<string, string> TestAddress;

        static IEnumerable<Seat> Parse(string peers)
        {
            foreach (var row in (peers ?? "").Split(';'))
            {
                var c = row.Split('|');
                if (c.Length == 3 && ulong.TryParse(c[0], out var id)) yield return new Seat { Client = id, Id = c[1], Address = TestAddress != null ? TestAddress(c[1]) : c[2] };
            }
        }

        public static void Forget() { _data = null; _seats.Clear(); }

        /// <summary>Menyuya qayıdılır: gözləmə də dayansın.</summary>
        public static void Abort() { Running = false; Forget(); }

        /// <summary>İnternet otağı: davam etdiriləcək surət (telefondakı, yoxdursa otaqda saxlanan).</summary>
        public static MatchSnapshot Taken { get; private set; }
        public static void Offer(byte[] data) { if (Taken == null) Taken = MatchSnapshot.From(data); }

        /// <summary>Host itdi: matçı davam etdir. True - öhdəsinə götürdü (menyuya qayıtmaq lazım deyil).</summary>
        public static bool TryStart()
        {
            var rm = RelayManager.Instance;
            if (Running || rm == null) return false;
            var snap = Ready ? MatchSnapshot.From(_data) : null;
            bool seated = snap != null && _seats.FindIndex(s => s.Id == PlayerIdentity.Id) >= 0;
            if (rm.ViaRelay) { if (seated) WaitForRoom(rm, snap); return seated; }
            if (!seated && string.IsNullOrEmpty(rm.HostAddress)) return false;
            if (!seated) snap = null;
            Run(rm, snap, new List<Seat>(_seats));
            return true;
        }

        static async void Run(RelayManager rm, MatchSnapshot snap, List<Seat> seats)
        {
            Running = true;
            Forget();
            try
            {
                Debug.Log($"[BQ-Net] Hostla əlaqə kəsildi: raund {(snap != null ? snap.Round : 0)}, qalan {seats.Count} oyunçu");
                var map = snap != null ? Maps.ByKey(snap.Map) : Maps.Current;
                RelayManager.SelectedMap = map.Id;
                LoadingScreen.Show(map, Loc.Get("net_migrating"));
                if (!await rm.StopNet()) { rm.GiveUp(); return; }
                // bəlkə host oynayır, sadəcə bu telefon arxa fonda qalıb (zəng): əvvəlcə ona qayıtmağa çalış
                if (await rm.JoinSeat(rm.HostAddress, 3.5f)) { Debug.Log("[BQ-Net] Eyni hosta qayıdıldı"); await Reveal(); return; }
                for (int i = 0; snap != null && i < seats.Count; i++)
                {
                    if (seats[i].Id == PlayerIdentity.Id)
                    {
                        if (!rm.HostResumed(snap, seats.Count - i)) break;
                        await Reveal(); return;
                    }
                    // sıradakı oyunçu host olur: ona vaxt ver, sonra bir neçə dəfə yoxla
                    float until = Time.realtimeSinceStartup + 16f;
                    await Wait(2f);
                    while (Time.realtimeSinceStartup < until)
                    {
                        if (await rm.JoinSeat(seats[i].Address)) { await Reveal(); return; }
                        await Wait(1.5f);
                    }
                }
                rm.GiveUp();
            }
            catch (System.Exception e) { Debug.LogException(e); rm.GiveUp(); }
            finally { Running = false; }
        }

        /// <summary>Host arxa fondan qayıtdı, dostları isə başqa telefonda davam edir: onlara qoşul, alınmasa matçı öz telefonunda davam etdir.</summary>
        public static async void HostBack(RelayManager rm, MatchSnapshot snap, string peers)
        {
            Running = true;
            Forget();
            try
            {
                var seats = new List<Seat>(Parse(peers));
                Debug.Log($"[BQ-Net] Host qayıtdı: {seats.Count} oyunçu başqa telefonda axtarılır");
                var map = Maps.ByKey(snap.Map);
                RelayManager.SelectedMap = map.Id;
                LoadingScreen.Show(map, Loc.Get("net_migrating"));
                if (!await rm.StopNet()) { rm.GiveUp(); return; }
                for (int k = 0; k < 2; k++)
                    foreach (var s in seats)
                        if (await rm.JoinSeat(s.Address, 4f)) { await Reveal(); return; }
                if (rm.HostResumed(snap, 1)) await Reveal(); else rm.GiveUp();
            }
            catch (System.Exception e) { Debug.LogException(e); rm.GiveUp(); }
            finally { Running = false; }
        }

        /// <summary>İnternet otağı: yeni hostu və bağlantını otaq xidməti qurur (RelayManager.Watch), burada yalnız gözlənilir.</summary>
        static async void WaitForRoom(RelayManager rm, MatchSnapshot snap)
        {
            Running = true; Taken = snap;
            Forget();
            try
            {
                Debug.Log($"[BQ-Net] Host itdi (internet otağı): raund {snap.Round}, yeni host gözlənilir");
                var map = Maps.ByKey(snap.Map);
                RelayManager.SelectedMap = map.Id;
                LoadingScreen.Show(map, Loc.Get("net_migrating"));
                float gone = Time.realtimeSinceStartup + 8f, until = Time.realtimeSinceStartup + 100f;
                while (Running && Player.PlayerHealth.Local != null && Time.realtimeSinceStartup < gone) await Task.Yield();     // köhnə bağlantının obyektləri silinsin
                while (Running && Player.PlayerHealth.Local == null && Time.realtimeSinceStartup < until) await Task.Yield();
                if (!Running) return;                                   // bu arada menyuya qayıdılıb
                if (Player.PlayerHealth.Local != null) await Reveal(); else rm.GiveUp();
            }
            catch (System.Exception e) { Debug.LogException(e); rm.GiveUp(); }
            finally { Running = false; Taken = null; }
        }

        /// <summary>Oyunçu yenidən yarananda örtük açılır.</summary>
        static async Task Reveal()
        {
            float until = Time.realtimeSinceStartup + 15f;
            while (Player.PlayerHealth.Local == null && Time.realtimeSinceStartup < until) await Task.Yield();
            await Wait(0.4f);
            LoadingScreen.Hide();
        }

        static async Task Wait(float sec) { float t = Time.realtimeSinceStartup + sec; while (Time.realtimeSinceStartup < t) await Task.Yield(); }
    }
}
