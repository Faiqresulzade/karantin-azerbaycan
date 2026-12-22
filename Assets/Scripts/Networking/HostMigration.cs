// Karantin Azərbaycan - host çıxanda (və ya telefonu sönəndə) oyunun davamı (BO2 "host migration"). Hər oyunçuda matçın son surəti
// və qalanların siyahısı var (GameStateManager.SnapshotRpc). Host itəndə hamı eyni sıra ilə baxır: ən əvvəl qoşulan yeni host olur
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
            _seats.Clear();
            foreach (var row in (peers ?? "").Split(';'))
            {
                var c = row.Split('|');
                if (c.Length == 3 && ulong.TryParse(c[0], out var id)) _seats.Add(new Seat { Client = id, Id = c[1], Address = c[2] });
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
            if (Running || !Ready) return false;
            var snap = MatchSnapshot.From(_data);
            var rm = RelayManager.Instance;
            if (snap == null || rm == null || _seats.FindIndex(s => s.Id == PlayerIdentity.Id) < 0) return false;
            if (rm.ViaRelay) { WaitForRoom(rm, snap); return true; }
            Run(rm, snap, new List<Seat>(_seats));
            return true;
        }

        static async void Run(RelayManager rm, MatchSnapshot snap, List<Seat> seats)
        {
            Running = true;
            Forget();
            try
            {
                Debug.Log($"[BQ-Net] Host itdi: raund {snap.Round}, qalan {seats.Count} oyunçu, davam edilir");
                var map = Maps.ByKey(snap.Map);
                RelayManager.SelectedMap = map.Id;
                LoadingScreen.Show(map, Loc.Get("net_migrating"));
                if (!await rm.StopNet()) { rm.GiveUp(); return; }
                for (int i = 0; i < seats.Count; i++)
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
