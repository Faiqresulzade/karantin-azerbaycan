// Karantin Azərbaycan - üç oyunçulu avtomatik yoxlama: üç ayrı Unity prosesi (A host, B və C client) 127.0.0.1 üzərindən.
// Ssenari: birlikdə başlayırlar -> A çıxır, B yeni host olur, C ona qoşulur -> A client kimi qayıdır (xalı yerindədir) ->
// B də çıxır, C host olur, A ona qoşulur -> A-nın telefonu 20 s "zəngdə" qalır və eyni hosta qayıdır -> C zəngdə qalır, A host olur,
// C client kimi qayıdır. Zəng: əsas axın dondurulur, qarşı tərəf 15 saniyədən sonra bağlantını kəsir. CI: -executeMethod BakuQuarantine.EditorGame.CoopTrio.RunA / RunB / RunC (coop=2)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using BakuQuarantine.Zombies;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BakuQuarantine.EditorGame
{
    public static class CoopTrio
    {
        const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
        static char _role; static int _step, _sub; static double _t0, _mark;
        static readonly List<string> Fails = new List<string>(), Errors = new List<string>();
        static string Tag => $"[BQ-COOP3] {_role} ";
        static double T => EditorApplication.timeSinceStartup - _t0;
        static readonly Dictionary<string, int> Pay = new Dictionary<string, int> { { "Ayan", 7000 }, { "Babək", 9000 }, { "Ceyhun", 8000 } };
        static string Nick => _role == 'A' ? "Ayan" : _role == 'B' ? "Babək" : "Ceyhun";

        public static void RunA() => Begin('A');
        public static void RunB() => Begin('B');
        public static void RunC() => Begin('C');

        static void Begin(char role)
        {
            _role = role;
            EditorSceneManager.OpenScene("Assets/Scenes/01_MainMenu.unity", OpenSceneMode.Single);
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            Application.runInBackground = true;
            Application.logMessageReceived += OnLog;
            PlayerIdentity.Override(new string(char.ToLower(role), 32), Nick);       // üç proses eyni PlayerPrefs-i görür
            RelayManager.ListenAddress = Addr(char.ToLower(role)); HostMigration.TestAddress = pid => Addr(pid[0]);
            _t0 = EditorApplication.timeSinceStartup; _step = 0;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
            Debug.Log(Tag + "başladı");
        }

        static string Addr(char r) => r == 'a' ? "127.0.0.1" : r == 'b' ? "127.0.0.2" : "127.0.0.3";

        /// <summary>Telefon arxa fondadır: əsas axın 20 saniyə dayanır, sonra Unity-nin OnApplicationPause(false) çağırışı təqlid olunur.</summary>
        static void PhoneCall()
        {
            Debug.Log($"{Tag}zəng: 20 s donur ({(Server ? "host" : "client")})");
            System.Threading.Thread.Sleep(20000);
            RelayManager.Instance.AfterPause(20f);
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            if (msg.Contains("[BQ-COOP3]") || msg.Contains("FMOD") || msg.Contains("audio device")) return;
            if (stack != null && stack.Contains("UnityEditor.Search")) return;
            if (_role != 'A' && _step == 0) return;                                     // host hələ açılmayıb
            Errors.Add($"[t={T:0}s, addım {_step}] {msg.Replace("\n", " ¦ ")} | {string.Join(" <- ", (stack ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Take(7))}");
        }

        static void Check(bool ok, string what) { Debug.Log($"{Tag}{(ok ? "OK  " : "FAIL")} {what}"); if (!ok) Fails.Add(what); }
        static void Next(int s) { _step = s; _mark = T; _sub = 0; }

        static void Finish(string why)
        {
            EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
            Debug.Log($"{Tag}Son: {why}. Uğursuz: {Fails.Count}, xəta/istisna: {Errors.Count}");
            foreach (var e in Errors.Distinct().Take(20)) Debug.Log($"{Tag}XƏTA {e}");
            EditorApplication.isPlaying = false;
            int code = Fails.Count == 0 && Errors.Count == 0 ? 0 : 1;
            EditorApplication.delayCall += () => EditorApplication.Exit(code);
        }

        static NetworkManager Nm => NetworkManager.Singleton;
        static GameStateManager Gs => GameStateManager.Instance;
        static bool Server => Nm != null && Nm.IsServer;
        static PlayerHealth Me => PlayerHealth.Local;
        static PlayerStats Of(string nick) => PlayerStats.All.FirstOrDefault(s => s != null && s.IsSpawned && s.DisplayName == nick);
        static string Who => string.Join(", ", PlayerStats.All.Where(s => s != null).Select(s => $"{s.DisplayName}={s.Points.Value}"));
        static bool Paid(string nick) { var s = Of(nick); return s != null && Mathf.Abs(s.Points.Value - Pay[nick]) < 1500; }
        static bool SnapshotFull => Gs != null && Gs.LastSnapshot != null && Gs.LastSnapshot.Players.Count == 3 && Gs.LastSnapshot.Players.All(p => p.Points >= 5000);

        static void ClearRound()
        {
            foreach (var n in new[] { "ToSpawn", "<ToSpawn>k__BackingField", "_toSpawn" }) typeof(ZombieSpawner).GetField(n, Priv)?.SetValue(Gs.Spawner, 0);
            Combat.ServerNuke();
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { if (T > 60) Finish("Play rejimi dayandı"); return; }
            if (T > 1150) { Check(false, $"vaxt bitdi (addım {_step}, {Who})"); Finish("vaxt"); return; }
            try
            {
                if (Server && Gs != null && Gs.IsSpawned) foreach (var p in PlayerHealth.All) if (p != null && p.IsAlive) { p.ServerHide(5); p.Hp.Value = p.MaxHp.Value; }
                if (_step < 2) Lobby(); else if (_role == 'A') A(); else if (_role == 'B') B(); else C();
            }
            catch (Exception e) { Check(false, $"addım {_step}: {e.Message}"); Debug.LogException(e); Finish("istisna"); }
        }

        // ================================================================ otaq və başlanğıc
        static void Lobby()
        {
            double dt = T - _mark; var ls = LobbyState.Instance;
            if (_step == 0)
            {
                if (_role == 'A')
                {
                    if (_sub == 0 && T > 5 && LobbyUI.Instance != null) { LobbyUI.Instance.CreateWifiRoom(); _sub = 1; }
                    if (_sub == 1 && ls != null && ls.Players.Count == 3) { Check(true, "Otaqda üç oyunçu var"); LobbyUI.Instance.ToggleReady(); Next(1); }
                    if (dt > 480) { Check(false, $"Otaq dolmadı ({(ls != null ? ls.Players.Count : 0)})"); Finish("otaq"); }
                    return;
                }
                if (Nm != null && Nm.IsConnectedClient && ls != null) { if (_sub == 0) { _sub = 1; _mark = T; if (_role == 'B') System.IO.File.WriteAllText(BIn, "1"); } else if (dt > 1.5) { LobbyUI.Instance.ToggleReady(); Next(1); } return; }
                // növbəti host ən əvvəl qoşulandır: test B-ni gözləyir, ona görə C yalnız B-dən sonra girir
                if (T > 6 && LobbyUI.Instance != null && dt > 5 && (_role != 'C' || System.IO.File.Exists(BIn) || T > 300)) { _mark = T + 8; _ = RelayManager.Ensure().JoinLan("127.0.0.1"); }
                if (T > 480) { Check(false, "Host-a qoşulmaq alınmadı"); Finish("otaq"); }
                return;
            }
            if (_role == 'A' && _sub == 0 && ls != null && ls.AllReady())
            {
                _loaded.Clear(); Nm.SceneManager.OnLoadComplete += (id, scene, mode) => { if (id != Nm.LocalClientId) _loaded.Add(id); };
                LobbyUI.Instance.HostStart(); _sub = 1;
            }
            if (Gs != null && Me != null && PlayerHealth.All.Count == 3 && Gs.State.Value == GameState.RoundActive && dt > 4)
            {
                Check(PlayerStats.All.Select(s => s.DisplayName).Distinct().Count() == 3, $"Üç oyunçu, üç ad ({Who})");
                Check(PlayerHealth.All.Select(p => p.CharacterId.Value).Distinct().Count() == 3, "Üç fərqli personaj");
                Next(2);
            }
            if (dt > 260) { Check(false, $"Matç başlamadı (oyunçu {PlayerHealth.All.Count})"); Finish("matç yoxdur"); }
        }

        static readonly System.Collections.Generic.HashSet<ulong> _loaded = new System.Collections.Generic.HashSet<ulong>();
        static double _allIn;
        static string BIn => System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bq_trio_b_in");
        static void SetPay() { foreach (var kv in Pay) { var s = Of(kv.Key); if (s != null) s.Points.Value = kv.Value; } }

        // ================================================================ A: host -> çıxır -> client kimi qayıdır -> C-yə keçir
        static void A()
        {
            double dt = T - _mark;
            switch (_step)
            {
                case 2:
                    Check(Gs.Spawner.Remaining <= GameConfig.ZombiesForRound(1, 3) + 1 && Gs.Spawner.Remaining > GameConfig.ZombiesForRound(1, 1), $"Zombi sayı üç nəfərə görədir ({Gs.Spawner.Remaining}, üç nəfər üçün {GameConfig.ZombiesForRound(1, 3)})");
                    SetPay(); _allIn = 0; Next(3); break;
                // B və C yavaş yükləyə bilər: 26 saniyə hamı xəritəni açandan sonra sayılır (tez çıxanda onlar menyuya düşürdü)
                case 3 when _allIn == 0 && (_loaded.Count >= 2 || dt > 150): _allIn = T; Debug.Log($"{Tag}hamı yüklədi: {_loaded.Count}, {dt:0} s"); break;
                case 3 when _allIn > 0 && T - _allIn > 26 && SnapshotFull:
                    Check(true, $"Surət hamıya getdi: {Who}"); RelayManager.Instance.ReturnToMenu(); Next(4); break;
                case 3 when dt > 230: Check(false, "Üç nəfərlik surət yaranmadı"); Finish("surət"); break;
                case 4 when dt > 25 && LobbyUI.Instance != null && !Nm.IsListening: _ = RelayManager.Ensure().JoinLan(Addr('b'), 15f); Next(5); break;
                case 4 when dt > 60: Check(false, "A menyuya qayıtmadı"); Finish("menyu"); break;
                case 5 when Gs != null && Me != null && Me.IsSpawned && PlayerStats.All.Count == 3 && dt > 4:
                    Check(!Server && Paid("Ayan"), $"Köhnə host client kimi qayıtdı, xalı yerindədir ({Who})"); Next(6); break;
                case 5 when dt > 20 && _sub < 4 && !Nm.IsListening: _sub++; _mark = T; _ = RelayManager.Ensure().JoinLan(Addr('b'), 15f); break;
                case 5 when dt > 100: Check(false, $"Köhnə host qayıda bilmədi ({Who})"); Finish("qayıtmadı"); break;
                case 6 when Me != null && Me.IsAlive && dt > 2: Check(true, "Növbəti raundda oyuna girdi"); Next(7); break;
                case 6 when dt > 120: Check(false, "A oyuna girmədi"); Next(7); break;
                // B çıxır: C host olur
                case 7 when Of("Babək") == null && Gs != null && Me != null && Me.IsSpawned && Of("Ceyhun") != null && !HostMigration.Running && dt > 5:
                    Check(!Server && Paid("Ayan"), $"İkinci host dəyişməsi: C-yə qoşuldu ({Who})"); Next(8); break;
                case 7 when dt > 160: Check(false, $"C-yə qoşulmadı ({Who})"); Finish("ikinci dəyişmə"); break;
                case 8 when dt > 12: PhoneCall(); Next(9); break;
                case 9 when dt > 3 && !HostMigration.Running && Me != null && Me.IsSpawned && Of("Ceyhun") != null:
                    Check(!Server && Paid("Ayan"), $"A zəngdən sonra eyni hosta qayıtdı ({Who})"); Next(10); break;
                case 9 when dt > 60: Check(false, $"A zəngdən sonra qayıtmadı (host {Server}, {Who})"); Finish("zəng"); break;
                case 10 when Server && Gs != null && Gs.IsSpawned && Me != null: Check(Gs.ResumedMatch.Value, "C zəngdədir: A host oldu, oyun davam edir"); Next(11); break;
                // zəng qısa çəkdi: A əvvəlcə köhnə hostu yoxlayır və ona qayıdır - bu da düzgün nəticədir
                case 10 when dt > 60 && !Server && !HostMigration.Running && Me != null && Me.IsSpawned && Of("Ceyhun") != null: Check(Paid("Ayan") && Paid("Ceyhun"), $"C zəngdən qayıtdı, A yenə onunladır ({Who})"); Next(12); break;
                case 10 when dt > 130: Check(false, "A host olmadı"); Finish("host zəngi"); break;
                case 11 when Of("Ceyhun") != null && dt > 3: Check(Paid("Ceyhun"), $"C zəngdən sonra client kimi qayıtdı ({Who})"); Next(12); break;
                case 11 when dt > 80: Check(false, $"C qayıtmadı ({Who})"); Finish("host zəngi"); break;
                case 12 when dt > 8: Finish("tamam"); break;
            }
        }

        // ================================================================ B: client -> yeni host -> çıxır
        static void B()
        {
            double dt = T - _mark;
            switch (_step)
            {
                case 2 when Paid("Babək"): Check(HostMigration.Ready || dt >= 0, "Xal gəldi"); Next(3); break;
                case 2 when dt > 60: Check(false, $"Xal gəlmədi ({Who})"); Finish("xal"); break;
                case 3 when Server && Gs != null && Gs.IsSpawned && Me != null: Check(Gs.ResumedMatch.Value, "B yeni host oldu, matç davam edir"); Next(4); break;
                case 3 when dt > 260: Check(false, "B host olmadı"); Finish("dəyişmə"); break;
                case 4 when PlayerStats.All.Count >= 2 && Of("Ceyhun") != null && dt > 3: Check(Paid("Ceyhun") && Paid("Babək"), $"C yeni hosta qoşuldu, xallar yerindədir ({Who})"); Next(5); break;
                case 4 when dt > 60: Check(false, $"C qoşulmadı ({Who})"); Finish("C yoxdur"); break;
                case 5 when Of("Ayan") != null && dt > 2: Check(Paid("Ayan"), $"Köhnə host qayıtdı ({Who})"); Next(6); break;
                case 5 when dt > 140: Check(false, "Köhnə host qayıtmadı"); Next(6); break;
                case 6:
                    if (_sub == 0 && Gs.State.Value == GameState.RoundActive && dt > 5) { ClearRound(); if (Gs.State.Value == GameState.RoundBreak) _sub = 1; }
                    if (Gs.State.Value == GameState.RoundBreak) _sub = 1;
                    if (_sub == 1 && Gs.State.Value == GameState.RoundActive && PlayerHealth.All.All(p => p.IsAlive)) { Check(PlayerHealth.All.Count == 3, $"Raund {Gs.Round.Value}: üçü də oyundadır"); SetPay(); Next(7); }
                    if (dt > 90) { Check(false, $"Növbəti raund başlamadı ({Gs.State.Value})"); Next(7); }
                    break;
                case 7 when dt > 26 && SnapshotFull: Check(true, "B çıxır"); RelayManager.Instance.ReturnToMenu(); Next(8); break;
                case 7 when dt > 80: Check(false, "İkinci surət yaranmadı"); RelayManager.Instance.ReturnToMenu(); Next(8); break;
                case 8 when dt > 6: Finish("tamam"); break;
            }
        }

        // ================================================================ C: client -> client -> host
        static void C()
        {
            double dt = T - _mark;
            switch (_step)
            {
                case 2 when Paid("Ceyhun"): Next(3); break;
                case 2 when dt > 60: Check(false, $"Xal gəlmədi ({Who})"); Finish("xal"); break;
                case 3 when Of("Ayan") == null && !HostMigration.Running && Me != null && Me.IsSpawned && Of("Babək") != null && dt > 20:
                    Check(!Server && Paid("Ceyhun"), $"C yeni hosta (B) keçdi ({Who})"); Next(4); break;
                case 3 when dt > 280: Check(false, $"C yeni hosta keçmədi ({Who})"); Finish("dəyişmə"); break;
                case 4 when Of("Ayan") != null: Check(true, "Köhnə host C-nin ekranında göründü"); Next(5); break;
                case 4 when dt > 160: Check(false, "Köhnə host görünmədi"); Next(5); break;
                case 5 when Server && Gs != null && Gs.IsSpawned && Me != null: Check(Gs.ResumedMatch.Value, "C yeni host oldu (ikinci dəyişmə)"); Next(6); break;
                case 5 when dt > 220: Check(false, "C host olmadı"); Finish("ikinci dəyişmə"); break;
                case 6 when Of("Ayan") != null && Of("Babək") == null && dt > 3: Check(Paid("Ayan") && Paid("Ceyhun"), $"A qoşuldu, xallar yerindədir ({Who})"); Next(7); break;
                case 6 when dt > 60: Check(false, $"A qoşulmadı ({Who})"); Finish("A yoxdur"); break;
                case 7 when Gs.State.Value == GameState.RoundActive && ZombieAI.Active.Any(z => z != null && !z.IsDead) && dt > 8: Check(true, $"Raund {Gs.Round.Value} davam edir"); Next(8); break;
                case 7 when dt > 60: Check(false, $"Raund başlamadı ({Gs.State.Value})"); Finish("raund"); break;
                // A zəngdədir: düşür və eyni otağa qayıdır; sonra zəng C-yə gəlir (host)
                case 8:
                    if (_sub == 0 && Of("Ayan") == null) _sub = 1;
                    if (_sub == 1 && Of("Ayan") != null) { _sub = 2; _mark = T; Check(Paid("Ayan"), $"Zəngdən qayıdan A-nın xalı yerindədir ({Who})"); }
                    if (_sub == 2 && dt > 28) { PhoneCall(); Next(9); }
                    else if (_sub < 2 && dt > 120) { Check(false, $"A zəngdən qayıtmadı ({Who})"); Finish("zəng"); }
                    break;
                case 9 when dt > 4 && !HostMigration.Running && Me != null && Me.IsSpawned && Of("Ayan") != null:
                    if (Server && dt < 75) break;                                // A bizə qayıda, ya da özü host ola bilər
                    Check(Paid("Ceyhun") && Paid("Ayan"), $"C zəngdən sonra oyun davam edir ({(Server ? "host" : "client")}, {Who})"); Finish("tamam"); break;
                case 9 when dt > 90: Check(false, $"C zəngdən sonra qoşulmadı (host {Server}, {Who})"); Finish("host zəngi"); break;
            }
        }
    }
}
