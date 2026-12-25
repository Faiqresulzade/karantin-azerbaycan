// Karantin Azərbaycan - iki oyunçulu avtomatik yoxlama: iki ayrı Unity prosesi (host və client) 127.0.0.1 üzərindən qoşulur.
// CI: host  -executeMethod BakuQuarantine.EditorGame.CoopTest.RunHost,  client  ...CoopTest.RunClient  (ayrı layihə qovluğundan).
// Yoxlanan: otaq, hazıram, xəritə keçidi, iki oyunçu, client-in alışı/hissəsi/bankı, zərər, yıxılma və diriltmə, client-in çıxması.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using BakuQuarantine.World;
using BakuQuarantine.Zombies;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BakuQuarantine.EditorGame
{
    public static class CoopTest
    {
        const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
        static bool _host; static int _step; static double _t0, _mark; static int _sub, _pts;
        static readonly List<string> Fails = new List<string>(), Errors = new List<string>();
        static string Tag => _host ? "[BQ-COOP] HOST  " : "[BQ-COOP] CLIENT";
        static double T => EditorApplication.timeSinceStartup - _t0;

        public static void RunHost() { _host = true; Begin(); }
        public static void RunClient() { _host = false; Begin(); }

        static void Begin()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/01_MainMenu.unity", OpenSceneMode.Single);
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            Application.runInBackground = true;
            Application.logMessageReceived += OnLog;
            // iki proses eyni PlayerPrefs-i görür: kimlik ayrılır
            PlayerIdentity.Override(_host ? "host0000000000000000000000000000" : "client00000000000000000000000000", _host ? "Faiq" : "Yoldaş");
            _heard = ""; GameEvents.OnSubtitle += Hear; PlayerStats.OnPing += SeePing; _pings = 0;
            _t0 = EditorApplication.timeSinceStartup; _step = 0;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
            Debug.Log(Tag + " başladı");
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            if (msg.Contains("[BQ-COOP]") || msg.Contains("FMOD") || msg.Contains("audio device")) return;
            if (stack != null && stack.Contains("UnityEditor.Search")) return;
            if (!_host && _step == 0) return;                    // host hələ açılmayıb: qoşulma cəhdlərinin xətaları
            Errors.Add($"[t={T:0}s, addım {_step}] {msg.Replace("\n", " ¦ ")} | {string.Join(" <- ", (stack ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Take(7))}");
        }

        static string _heard = ""; static int _pings;
        static void Hear(string who, Color c, string text) => _heard = who + ": " + text;
        static void SeePing(PlayerStats by, PingKind k, Vector3 at) => _pings++;

        /// <summary>Raundu bitir: qalan zombilər doğulmur, olanlar ölür.</summary>
        static void ClearRound()
        {
            var sp = GameStateManager.Instance.Spawner;
            foreach (var n in new[] { "ToSpawn", "<ToSpawn>k__BackingField", "_toSpawn" }) typeof(ZombieSpawner).GetField(n, Priv)?.SetValue(sp, 0);
            Combat.ServerNuke();
        }

        /// <summary>Yoldaşın əlində silah görünür: model var, əlin yanındadır, ölçüsü normaldır.</summary>
        static void HeldCheck(PlayerHealth other, string side)
        {
            if (other == null || ArtLibrary.PlayerCharacter(other.Character) == null) return;                       // personaj modeli yığımda yoxdur
            var g = other.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("Held_"));
            if (g == null) { Check(false, $"{side} yoldaşın əlində silah görür (model yoxdur)"); return; }
            var rs = g.GetComponentsInChildren<Renderer>(); var b = rs.Length > 0 ? rs[0].bounds : default; foreach (var r in rs) b.Encapsulate(r.bounds);
            float d = Vector3.Distance(b.center, other.transform.position + Vector3.up * 1.1f), size = b.size.magnitude;
            Check(rs.Length > 0 && d < 1.1f && size > 0.12f && size < 2f && rs.All(r => r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly), $"{side} yoldaşın əlində silah görür ({g.name}, bədəndən {d:0.00} m, ölçü {size:0.00} m)");
        }

        static void Check(bool ok, string what) { Debug.Log($"{Tag} {(ok ? "OK  " : "FAIL")} {what}"); if (!ok) Fails.Add(what); }
        static void Next(int s) { _step = s; _mark = T; _sub = 0; }
        static void Finish(string why)
        {
            EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog; GameEvents.OnSubtitle -= Hear; PlayerStats.OnPing -= SeePing;
            Debug.Log($"{Tag} Son: {why}. Uğursuz: {Fails.Count}, xəta/istisna: {Errors.Count}");
            foreach (var e in Errors.Distinct().Take(20)) Debug.Log($"{Tag} XƏTA {e}");
            EditorApplication.isPlaying = false;
            int code = Fails.Count == 0 && Errors.Count == 0 ? 0 : 1;
            EditorApplication.delayCall += () => EditorApplication.Exit(code);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { if (T > 60) Finish("Play rejimi dayandı"); return; }
            if (T > 900) { Check(false, $"vaxt bitdi (addım {_step})"); Finish("vaxt"); return; }
            try { if (_host) HostTick(); else ClientTick(); }
            catch (Exception e) { Check(false, $"addım {_step}: {e.Message}"); Debug.LogException(e); Finish("istisna"); }
        }

        static PlayerHealth Other => PlayerHealth.All.FirstOrDefault(p => p != PlayerHealth.Local);

        static void Put(PlayerHealth ph, Vector3 pos)
        {
            if (UnityEngine.AI.NavMesh.SamplePosition(pos, out var h, 3f, UnityEngine.AI.NavMesh.AllAreas)) pos = h.position;
            ph.GetComponent<MobileFPSController>().Teleport(pos + Vector3.up * 0.1f);
        }

        // ================================================================ host
        static void HostTick()
        {
            double dt = T - _mark; var gs = GameStateManager.Instance; var ls = LobbyState.Instance; var me = PlayerHealth.Local; var cl = Other;
            if (me != null && me.IsAlive && _step >= 4 && _step != 9) me.ServerHide(5);
            if (cl != null && cl.IsAlive && _step >= 4 && _step != 7) cl.ServerHide(5);
            switch (_step)
            {
                case 0 when T > 5 && LobbyUI.Instance != null:
                {
                    foreach (var ip in new[] { "192.168.1.42", "192.168.255.254", "10.0.0.7", "172.20.10.1" })
                    { var c = RelayManager.LanCode(ip); Check(RelayManager.LanAddress(c) == ip, $"Wi-Fi kodu {ip} -> {c}"); }
                    Check(RelayManager.LanAddress("ABC123") == null, "İnternet kodu Wi-Fi kodu sayılmır");
                    LobbyUI.Instance.CreateWifiRoom();
                    Next(1); break;
                }
                case 1 when dt > 2 && _sub == 0:
                    Check(ls != null && NetworkManager.Singleton.IsHost, $"Wi-Fi otağı yaradıldı (kod {RelayManager.Instance.JoinCode})");
                    _sub = 1; if (ls == null) Finish("otaq yoxdur");
                    break;
                case 1 when ls != null && ls.Players.Count == 2:
                    Check(true, "Client otağa qoşuldu"); LobbyUI.Instance.ToggleReady(); Next(2); break;
                case 1 when dt > 420: Check(false, "Client qoşulmadı"); Finish("client yoxdur"); break;
                // client bir dəfə "qırılıb" yenidən qoşulur (client tərəfdə 1-ci addım)
                case 2 when ls != null && ls.Players.Count == 2 && ls.AllReady(): Check(true, "Hamı hazırdır"); LobbyUI.Instance.HostStart(); Next(3); break;
                case 2 when dt > 150: Check(false, $"Client otağa ikinci dəfə qoşulmadı ({(ls != null ? ls.Players.Count : 0)})"); Finish("client yoxdur"); break;
                case 3 when gs != null && PlayerHealth.All.Count == 2 && gs.State.Value == GameState.RoundActive:
                    Check(me != null && cl != null, "İki oyunçu doğuldu");
                    Check(cl.GetComponent<PlayerStats>().DisplayName == "Yoldaş" && me.GetComponent<PlayerStats>().DisplayName == "Faiq", $"Adlar: {me.GetComponent<PlayerStats>().DisplayName}, {cl.GetComponent<PlayerStats>().DisplayName}");
                    Check(me.CharacterId.Value != cl.CharacterId.Value, $"Fərqli personajlar ({me.CharacterId.Value}, {cl.CharacterId.Value})");
                    cl.GetComponent<PlayerStats>().Points.Value = 9000;
                    Next(4); break;
                case 3 when dt > 150: Check(false, $"Matç başlamadı ({(gs != null ? gs.State.Value.ToString() : "yoxdur")}, oyunçu {PlayerHealth.All.Count})"); Finish("matç yoxdur"); break;
                // client özü alır: divar silahı, avadanlıq hissəsi, bank (client tərəfdə 4-cü addım)
                case 4 when cl != null && cl.GetComponent<WeaponSystem>().Slot1.Value == Weapons.Qala14 && WorldState.Instance.PartMask.Value != 0 && cl.GetComponent<PlayerStats>().Bank.Value > 0:
                    Check(true, $"Client divardan silah aldı, hissə tapdı, banka xal qoydu (xal {cl.GetComponent<PlayerStats>().Points.Value})"); Next(5); break;
                case 4 when dt > 60:
                    Check(false, $"Client alışları: silah {cl?.GetComponent<WeaponSystem>().Slot1.Value}, hissə {WorldState.Instance.PartMask.Value}, bank {cl?.GetComponent<PlayerStats>().Bank.Value}"); Next(5); break;
                case 5 when cl != null && cl.GetComponent<PlayerStats>().Kills.Value > 0: Check(true, "Client zombi öldürdü"); HeldCheck(cl, "Host"); Next(7); break;
                case 5 when dt > 60: Check(false, "Client zombi öldürə bilmədi"); Next(7); break;
                // client yıxılır, host dirildir
                case 7 when _sub == 0: cl.StealthUntil.Value = 0; cl.ServerDamage(9999f, false); _sub = 1; _mark = T; break;
                case 7 when _sub == 1 && dt > 1.5:
                    Check(cl.IsDowned && gs.State.Value != GameState.MatchEnded, "Client yıxıldı, oyun davam edir");
                    Put(me, cl.transform.position + Vector3.right * 1.0f); _sub = 2; _mark = T; break;
                case 7 when _sub == 2 && dt > 0.7: me.ReviveHoldRpc(cl.NetworkObject, true); _sub = 3; _mark = T; break;
                case 7 when _sub == 3 && (cl.IsAlive || dt > GameConfig.ReviveTime + 4):
                    Check(cl.IsAlive && me.GetComponent<PlayerStats>().Revives.Value == 1, "Host client-i diriltdi"); me.ReviveHoldRpc(cl.NetworkObject, false); Next(9); break;
                // host yıxılır, client dirildir
                case 9 when dt > 1 && _sub == 0: me.ServerDamage(9999f, false); _sub = 1; _mark = T; break;
                case 9 when _sub == 1 && dt > 2 && gs.State.Value == GameState.MatchEnded: Check(false, "Host yıxılanda oyun bitdi"); Finish("oyun bitdi"); break;
                case 9 when _sub == 1 && dt > 2 && (me.IsAlive || me.IsDead || dt > 50): Check(me.IsAlive, "Client host-u diriltdi"); Next(10); break;
                // client çıxır, oyun davam edir
                case 10 when PlayerHealth.All.Count == 1 && NetworkManager.Singleton.ConnectedClientsIds.Count == 1:
                    if (_sub == 0) { _sub = 1; _mark = T; break; }
                    if (dt < 4) break;
                    Check(gs != null && gs.State.Value != GameState.MatchEnded, "Client çıxdı, host oynamağa davam edir"); Next(11); break;
                case 10 when dt > 60 && _sub == 0: Check(false, $"Client çıxmadı (oyunçu {PlayerHealth.All.Count})"); Finish("client çıxmadı"); break;
                // client raundun ortasında qayıdır: növbəti raundu gözləyir, xalı və silahı yerindədir
                case 11 when cl != null && cl.IsSpawned && _sub == 0:
                    Check(cl.IsDead || gs.State.Value != GameState.RoundActive, $"Oyunun ortasında qoşulan növbəti raundu gözləyir ({cl.Life.Value}, {gs.State.Value})");
                    Check(cl.GetComponent<PlayerStats>().DisplayName == "Yoldaş", "Qayıdan oyunçunun adı tanındı");
                    _sub = 1; _mark = T; break;
                case 11 when _sub == 0 && dt > 90: Check(false, "Client qayıtmadı"); Finish("client qayıtmadı"); break;
                case 11 when _sub == 1 && dt > 5: ClearRound(); if (gs.State.Value == GameState.RoundBreak) { _sub = 2; _mark = T; } break;
                case 11 when _sub == 1 && dt > 40: Check(false, "Raund bitmədi"); _sub = 2; _mark = T; break;
                case 11 when _sub == 2 && cl != null && cl.IsAlive && gs.State.Value == GameState.RoundActive: Check(true, $"Client {gs.Round.Value}-ci raundda oyuna girdi"); Next(12); break;
                case 11 when _sub == 2 && dt > 60: Check(false, "Client oyuna girmədi"); Next(12); break;
                // client ifadə göndərir -> host çıxır, oyun client-də davam etməlidir
                case 12 when _heard.StartsWith("Yoldaş") && dt > 2 && _sub == 0:
                    Check(_pings > 0, $"Client-in işarəsi və ifadəsi gəldi ({_heard})");
                    Check(gs.LastSnapshot != null && gs.LastSnapshot.Players.Count == 2, "Matç surəti hazırdır");
                    Debug.Log($"{Tag} host çıxır: raund {gs.Round.Value}"); RelayManager.Instance.ReturnToMenu(); _sub = 1; _mark = T; break;
                case 12 when _sub == 0 && dt > 90: Check(false, $"Client-in ifadəsi gəlmədi ({_heard})"); RelayManager.Instance.ReturnToMenu(); _sub = 1; _mark = T; break;
                case 12 when _sub == 1 && dt > 5: Check(LobbyUI.Instance != null, "Host menyuya qayıtdı"); Finish("tamam"); break;
            }
        }

        // ================================================================ client
        static void Buy(Interactable it)
        {
            var me = PlayerHealth.Local;
            Put(me, it.transform.position + it.transform.forward * 1.2f);
        }
        static void Interact(Interactable it) => typeof(MobileFPSController).GetMethod("InteractRpc", Priv).Invoke(PlayerHealth.Local.GetComponent<MobileFPSController>(), new object[] { it.Id, default(RpcParams) });

        static void ClientTick()
        {
            double dt = T - _mark; var nm = NetworkManager.Singleton; var gs = GameStateManager.Instance; var ls = LobbyState.Instance; var me = PlayerHealth.Local; var ho = Other;
            switch (_step)
            {
                case 0 when T > 6 && LobbyUI.Instance != null && dt > 5:
                    if (nm != null && nm.IsConnectedClient && ls != null) { Check(true, "Host-a qoşuldu"); Next(1); break; }
                    _mark = T + 8;                                              // hər cəhd ~8 s (host hələ açılmaya bilər)
                    LobbyUI.Instance.JoinRoom(RelayManager.LanCode("127.0.0.1"));   // menyudakı yol: kodu yaz, lobbi açılsın
                    break;
                case 0 when nm != null && nm.IsConnectedClient && ls != null: Check(true, "Host-a qoşuldu"); Next(1); break;
                case 1 when _sub == 0 && dt > 2:
                    Check(LobbyUI.Lobby.Root.gameObject.activeSelf, "Lobbi ekranı açıldı");
                    nm.Shutdown(); _sub = 1; _mark = T; break;                  // əlaqə kəsildi
                case 1 when _sub == 1 && dt > 2:
                    Check(!LobbyUI.Lobby.Root.gameObject.activeSelf && !nm.IsListening, "Əlaqə kəsiləndə boş lobbidən çıxıldı");
                    _sub = 2; _mark = T; break;
                case 1 when _sub == 2 && dt > 2: LobbyUI.Instance.JoinRoom(RelayManager.LanCode("127.0.0.1")); _sub = 3; _mark = T; break;
                case 1 when _sub == 3 && nm != null && nm.IsConnectedClient && ls != null && dt > 2: LobbyUI.Instance.ToggleReady(); Next(2); break;
                case 1 when _sub == 3 && dt > 14: _sub = 2; _mark = T; break;   // alınmadısa yenidən
                case 2 when gs != null && me != null && ho != null && gs.State.Value == GameState.RoundActive && dt > 4:
                    Check(!nm.IsServer && me.IsOwner && PlayerHealth.All.Count == 2, "Xəritə açıldı, iki oyunçu görünür");
                    Check(gs.Round.Value == 1 && WorldState.Instance.Boards.Count == BarricadeWindow.All.Count, "Raund və pəncərələr sinxrondur");
                    Next(3); break;
                case 2 when dt > 200: Check(false, "Matç client-də açılmadı"); Finish("matç yoxdur"); break;
                case 3 when me.GetComponent<PlayerStats>().Points.Value > 5000 && (me.GetComponent<PlayerStats>().ProfileOn.Value || dt > 8) && ZombieAI.Active.Any(z => z != null && !z.IsDead):
                    Check(true, $"Zombilər client-də görünür ({ZombieAI.Active.Count(z => z != null && !z.IsDead)})");
                    Check(me.GetComponent<PlayerStats>().ProfileOn.Value, "Client-in daimi inkişafı işləyir");
                    HeldCheck(ho, "Client");
                    _pts = me.GetComponent<PlayerStats>().Points.Value; Next(4); break;
                case 3 when dt > 60: Check(false, "Client zombi/xal görmədi"); Finish("sinxron deyil"); break;
                case 4:
                {
                    var list = new Interactable[] { Interactable.All.OfType<WallBuy>().FirstOrDefault(w => !w.Bowie && w.Equip == 0 && w.WeaponId == Weapons.Qala14), Interactable.All.OfType<GadgetPart>().FirstOrDefault(), Interactable.All.OfType<BankTerminal>().FirstOrDefault(b => !b.Withdraw) };
                    int k = _sub / 2;
                    if (k >= list.Length)
                    {
                        if (dt < 1.5) break;
                        var ws = me.GetComponent<WeaponSystem>(); var st = me.GetComponent<PlayerStats>();
                        Check(ws.HasWeapon(Weapons.Qala14) && st.Points.Value < _pts, $"Silah client-də göründü (xal {_pts} -> {st.Points.Value})");
                        Check(Profile.Bank == st.Bank.Value && st.Bank.Value > 0, $"Bank client-in telefonunda saxlandı ({Profile.Bank})");
                        Next(5); break;
                    }
                    if (list[k] == null) { Check(false, $"obyekt {k} yoxdur"); _sub += 2; break; }
                    if (_sub % 2 == 0) { Buy(list[k]); _sub++; _mark = T; }
                    else if (dt > 0.8) { Interact(list[k]); _sub++; _mark = T; }
                    break;
                }
                case 5 when dt > 0.5:
                {
                    var ws = me.GetComponent<WeaponSystem>();
                    if (me.GetComponent<PlayerStats>().Kills.Value > 0) { Check(true, "Öldürmə client-də sayıldı"); Next(6); break; }
                    if (dt > 45) { Check(false, "Öldürmə sayılmadı"); Next(6); break; }
                    var z = ZombieAI.Active.Where(a => a != null && !a.IsDead).OrderBy(a => (a.transform.position - me.transform.position).sqrMagnitude).FirstOrDefault();
                    if (z == null || EditorApplication.timeSinceStartup < _shot) break;
                    _shot = EditorApplication.timeSinceStartup + 0.4;
                    if ((z.transform.position - me.transform.position).magnitude > 25f) Put(me, z.transform.position + z.transform.forward * 6f);
                    typeof(WeaponSystem).GetMethod("HitRpc", Priv).Invoke(ws, new object[] { new NetworkObjectReference(z.NetworkObject), Weapons.Qala14, (byte)1, (byte)0, (byte)0, (byte)0, 3f, HitZone.Head });
                    break;
                }
                // əvvəl özü yıxılır və dirilir, sonra host-u dirildir
                case 6 when me.IsDowned: Check(true, "Client yıxıldı"); Next(7); break;
                case 6 when dt > 60: Check(false, "Client yıxılmadı"); Next(8); break;
                case 7 when me.IsAlive: Check(true, "Client dirildi"); Next(8); break;
                case 7 when dt > 40: Check(false, "Client dirilmədi"); Next(8); break;
                case 8 when ho != null && ho.IsDowned && _sub == 0 && dt > 1: Put(me, ho.transform.position + Vector3.right * 1.0f); _sub = 1; _mark = T; break;
                case 8 when _sub == 1 && dt > 0.8: me.ReviveHoldRpc(ho.NetworkObject, true); _sub = 2; _mark = T; break;
                case 8 when _sub == 2 && ho != null && ho.IsAlive: Check(me.GetComponent<PlayerStats>().Revives.Value >= 0, "Host client-in ekranında dirildi"); Next(9); break;
                case 8 when dt > 60: Check(false, $"Host dirilmədi (addım {_sub})"); Next(9); break;
                case 9 when _sub == 0 && dt > 0.5: WorldState.Instance.BreakProp(3); _sub = 1; _mark = T; break;
                case 9 when _sub == 1 && dt > 1.5: Check((WorldState.Instance.BrokenProps.Value & 8u) != 0 && StreetLife.Instance != null && StreetLife.Instance.PropBroken(3), "Client-in sındırdığı əşyanı server qəbul etdi"); _sub = 2; break;
                case 9 when dt > 3: RelayManager.Instance.ReturnToMenu(); Next(10); break;
                case 10 when dt > 6:
                    Check(LobbyUI.Instance != null && !nm.IsListening, "Client menyuya qayıtdı");
                    _ = RelayManager.Ensure().JoinLan("127.0.0.1", 20f); Next(11); break;
                // raundun ortasında yenidən qoşulma
                // yeni doğulan obyektin server dəyərləri bir neçə kadr sonra gəlir; yavaş yükləmədə host artıq 2-ci raunda keçmiş ola bilər
                case 11 when _sub == 0 && gs != null && me != null && me.IsSpawned && dt > 4: _sub = 1; _mark = T; break;
                case 11 when _sub == 1 && gs != null && me != null && me.IsSpawned && dt > 1.5:
                    Check(me.IsDead || gs.State.Value != GameState.RoundActive || gs.Round.Value >= 2, $"Qayıdanda növbəti raundu gözləyir ({me.Life.Value})");
                    Check(me.GetComponent<PlayerStats>().Points.Value > GameConfig.StartPoints + 100, $"Xal bərpa olundu ({me.GetComponent<PlayerStats>().Points.Value})");
                    Next(12); break;
                case 11 when dt > 90: Check(false, "Oyunun ortasında qoşulmaq alınmadı"); Finish("qayıtmadı"); break;
                case 12 when me != null && me.IsAlive && dt > 2: Check(me.GetComponent<WeaponSystem>().HasWeapon(Weapons.Qala14), "Silahı qayıtdı"); Next(13); break;
                case 12 when dt > 120: Check(false, "Növbəti raundda dirilmədi"); Next(13); break;
                case 13 when HostMigration.Ready && dt > 5:
                    if (_sub == 0) { _sub = 1; _mark = T - 5; GameInput.PressPing(); break; }
                    if (dt < 6.5) break;
                    Check(true, "Matç surəti client-dədir");
                    _pts = me.GetComponent<PlayerStats>().Points.Value; _round = gs.Round.Value; me.GetComponent<PlayerStats>().Say(0); Next(14); break;
                case 13 when dt > 60: Check(false, "Matç surəti gəlmədi"); Finish("surət yoxdur"); break;
                // host çıxdı: bu proses yeni host olur, matç eyni raunddan davam edir
                case 14 when nm != null && nm.IsServer && gs != null && gs.IsSpawned && me != null && me.IsAlive && dt > 4:
                    Check(gs.ResumedMatch.Value && gs.Round.Value >= _round - 1, $"Host çıxdı, oyun davam edir (raund {gs.Round.Value}, əvvəl {_round})");
                    Check(Mathf.Abs(me.GetComponent<PlayerStats>().Points.Value - _pts) < 2500, $"Xal qaldı ({_pts} -> {me.GetComponent<PlayerStats>().Points.Value})");
                    Next(15); break;
                case 14 when dt > 60: Check(false, $"Host dəyişmədi (server {nm != null && nm.IsServer}, səhnə {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name})"); Finish("davam yoxdur"); break;
                case 15 when gs != null && gs.State.Value == GameState.RoundActive && ZombieAI.Active.Any(z => z != null && !z.IsDead):
                    Check(me.GetComponent<WeaponSystem>().HasWeapon(Weapons.Qala14), "Yeni hostda silah yerindədir");
                    Check(gs.Round.Value == _round, $"Raund eynidir ({gs.Round.Value})"); Finish("tamam"); break;
                case 15 when dt > 60: Check(false, "Yeni hostda raund başlamadı"); Finish("raund yoxdur"); break;
            }
        }
        static double _shot; static int _round;
    }
}
