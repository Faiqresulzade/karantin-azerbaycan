// Karantin Azərbaycan - internet otağının avtomatik yoxlaması: iki ayrı Unity prosesi əsl Unity Relay və Lobby üzərindən qoşulur.
// Ssenari: host otaq açır, kodu fayla yazır -> client kodla qoşulur -> matç başlayır, client zombi öldürür -> host çıxır, client yeni
// host olub matçı eyni raunddan davam etdirir. CI: ci/online.id doludursa və coop=1, ...CoopOnline.RunHost / RunClient.
#if BQ_ONLINE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using BakuQuarantine.World;
using BakuQuarantine.Zombies;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BakuQuarantine.EditorGame
{
    public static class CoopOnline
    {
        const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
        static bool _host; static int _step, _sub, _pts, _round; static double _t0, _mark, _shot; static ulong _rtt;
        static readonly List<string> Fails = new List<string>(), Errors = new List<string>();
        static string Tag => _host ? "[BQ-NET] HOST  " : "[BQ-NET] CLIENT";
        static double T => EditorApplication.timeSinceStartup - _t0;
        static string CodeFile => Environment.GetEnvironmentVariable("BQ_CODE_FILE") ?? "/tmp/bq_room_code";

        public static void RunHost() { _host = true; Begin(); }
        public static void RunClient() { _host = false; Begin(); }

        static void Begin()
        {
            if (_host && File.Exists(CodeFile)) File.Delete(CodeFile);
            EditorSceneManager.OpenScene("Assets/Scenes/01_MainMenu.unity", OpenSceneMode.Single);
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            Application.runInBackground = true;
            Application.logMessageReceived += OnLog;
            // iki proses eyni PlayerPrefs-i görür: həm oyunun, həm Unity xidmətinin kimliyi ayrılır
            PlayerIdentity.Override(new string(_host ? 'a' : 'b', 32), _host ? "Faiq" : "Yoldaş");
            RelayManager.AuthProfile = _host ? "ci_host" : "ci_client";
            _t0 = EditorApplication.timeSinceStartup; _step = 0;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
            Debug.Log($"{Tag} başladı (layihə {Application.cloudProjectId})");
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            if (msg.Contains("[BQ-NET]") || msg.Contains("FMOD") || msg.Contains("audio device")) return;
            if (stack != null && stack.Contains("UnityEditor.Search")) return;
            Errors.Add($"[t={T:0}s, addım {_step}] {msg.Replace("\n", " ¦ ")} | {string.Join(" <- ", (stack ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Take(7))}");
        }

        static void Check(bool ok, string what) { Debug.Log($"{Tag} {(ok ? "OK  " : "FAIL")} t={T:0} {what}"); if (!ok) Fails.Add(what); }
        static void Next(int s) { _step = s; _mark = T; _sub = 0; }
        static void Finish(string why)
        {
            EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
            Debug.Log($"{Tag} Son: {why}. Uğursuz: {Fails.Count}, xəta/istisna: {Errors.Count}");
            foreach (var e in Errors.Distinct().Take(20)) Debug.Log($"{Tag} XƏTA {e}");
            EditorApplication.isPlaying = false;
            int code = Fails.Count == 0 && Errors.Count == 0 ? 0 : 1;
            EditorApplication.delayCall += () => EditorApplication.Exit(code);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) { if (T > 90) Finish("Play rejimi dayandı"); return; }
            if (T > 660) { Check(false, $"vaxt bitdi (addım {_step})"); Finish("vaxt"); return; }
            try { if (_host) HostTick(); else ClientTick(); }
            catch (Exception e) { Check(false, $"addım {_step}: {e.Message}"); Debug.LogException(e); Finish("istisna"); }
        }

        static PlayerHealth Other => PlayerHealth.All.FirstOrDefault(p => p != PlayerHealth.Local);
        static ulong Rtt(ulong id) { var nm = NetworkManager.Singleton; var t = nm != null ? nm.GetComponent<UnityTransport>() : null; return t != null ? t.GetCurrentRtt(id) : 0; }

        static void HostTick()
        {
            double dt = T - _mark; var gs = GameStateManager.Instance; var ls = LobbyState.Instance; var me = PlayerHealth.Local; var cl = Other;
            if (me != null && me.IsAlive) me.ServerHide(5);
            if (cl != null && cl.IsAlive) cl.ServerHide(5);
            switch (_step)
            {
                case 0 when T > 5 && LobbyUI.Instance != null:
                    Check(RelayManager.OnlineAvailable, "İnternet rejimi açıqdır"); LobbyUI.Instance.CreateRoom(); Next(1); break;
                case 1 when ls != null && !string.IsNullOrEmpty(RelayManager.Instance.JoinCode):
                    Check(RelayManager.Instance.ViaRelay && RelayManager.LanAddress(RelayManager.Instance.JoinCode) == null, $"İnternet otağı açıldı ({dt:0.0} s, kod {RelayManager.Instance.JoinCode.Length} simvol)");
                    File.WriteAllText(CodeFile + ".tmp", RelayManager.Instance.JoinCode); File.Move(CodeFile + ".tmp", CodeFile); Next(2); break;      // bütöv yazılmış fayl: client yarımçıq (boş) kodu oxumasın
                case 1 when dt > 60: Check(false, "İnternet otağı açılmadı"); Finish("otaq yoxdur"); break;
                case 2 when ls != null && ls.Players.Count == 2: Check(true, $"Client internetdən qoşuldu ({dt:0} s)"); LobbyUI.Instance.ToggleReady(); Next(3); break;
                case 2 when dt > 300: Check(false, "Client qoşulmadı"); Finish("client yoxdur"); break;
                case 3 when ls != null && ls.AllReady() && dt > 3:
                    _rtt = Rtt(NetworkManager.Singleton.ConnectedClientsIds.First(i => i != NetworkManager.ServerClientId));
                    Check(_rtt < 400, $"Gecikmə (Relay) {_rtt} ms"); LobbyUI.Instance.HostStart(); Next(4); break;
                case 3 when dt > 60: Check(false, "Hazır olmadılar"); Finish("hazır deyil"); break;
                case 4 when gs != null && PlayerHealth.All.Count == 2 && cl != null && cl.IsSpawned && gs.State.Value == GameState.RoundActive:
                    Check(cl.GetComponent<PlayerStats>().DisplayName == "Yoldaş", $"Matç başladı ({dt:0} s), ad: {cl.GetComponent<PlayerStats>().DisplayName}");
                    cl.GetComponent<PlayerStats>().Points.Value = 7000; Next(5); break;
                case 4 when dt > 180: Check(false, $"Matç başlamadı ({(gs != null ? gs.State.Value.ToString() : "yoxdur")}, oyunçu {PlayerHealth.All.Count})"); Finish("matç yoxdur"); break;
                case 5 when cl != null && cl.GetComponent<PlayerStats>().Kills.Value > 0: Check(true, "Client zombi öldürdü"); Next(6); break;
                case 5 when dt > 120: Check(false, "Client zombi öldürə bilmədi"); Next(6); break;
                // surət client-ə çatsın, sonra host otaqdan çıxır
                case 6 when gs != null && gs.LastSnapshot != null && gs.LastSnapshot.Players.Count == 2 && dt > 25:
                    Debug.Log($"{Tag} host çıxır: raund {gs.Round.Value}"); RelayManager.Instance.ReturnToMenu(); Next(7); break;
                case 6 when dt > 90: Check(false, "Matç surəti yaranmadı"); RelayManager.Instance.ReturnToMenu(); Next(7); break;
                case 7 when dt > 8: Check(LobbyUI.Instance != null && !NetworkManager.Singleton.IsListening, "Host menyuya qayıtdı"); Finish("tamam"); break;
            }
        }

        static void ClientTick()
        {
            double dt = T - _mark; var nm = NetworkManager.Singleton; var gs = GameStateManager.Instance; var ls = LobbyState.Instance; var me = PlayerHealth.Local;
            if (_step >= 5 && me != null && nm != null && nm.IsServer && me.IsAlive) me.ServerHide(5);
            switch (_step)
            {
                case 0 when T > 5 && LobbyUI.Instance != null && File.Exists(CodeFile):
                    { string code = File.ReadAllText(CodeFile).Trim(); Debug.Log($"{Tag} kod {code.Length} simvol"); if (code.Length < 6) break; RelayManager.Instance.OnStatus += m => Debug.Log($"{Tag} vəziyyət: {m}"); LobbyUI.Instance.JoinRoom(code); Next(1); break; }
                case 0 when T > 300: Check(false, "Otaq kodu gəlmədi"); Finish("kod yoxdur"); break;
                case 1 when nm != null && nm.IsConnectedClient && ls != null && ls.Players.Count == 2 && (RelayManager.Instance.ViaRelay || dt > 15):      // otaq obyekti şəbəkədən bir az gec gəlir
                    Check(RelayManager.Instance.ViaRelay, $"Kodla otağa girdi ({dt:0.0} s)"); LobbyUI.Instance.ToggleReady(); Next(2); break;
                case 1 when dt > 60: Check(false, "Otağa girmədi"); Finish("otaq yoxdur"); break;
                case 2 when gs != null && me != null && Other != null && gs.State.Value == GameState.RoundActive && dt > 4:
                    Check(!nm.IsServer && me.IsOwner, $"Xəritə açıldı, iki oyunçu görünür ({dt:0} s)");
                    Check(WorldState.Instance.Boards.Count == BarricadeWindow.All.Count, "Pəncərələr sinxrondur"); Next(3); break;
                case 2 when dt > 240: Check(false, "Matç client-də açılmadı"); Finish("matç yoxdur"); break;
                case 3 when dt > 0.5:
                {
                    var st = me.GetComponent<PlayerStats>();
                    if (st.Kills.Value > 0) { Check(true, $"Öldürmə sayıldı ({dt:0} s, gecikmə {Rtt(NetworkManager.ServerClientId)} ms)"); Next(4); break; }
                    if (dt > 100) { Check(false, "Öldürmə sayılmadı"); Next(4); break; }
                    var z = ZombieAI.Active.Where(a => a != null && !a.IsDead).OrderBy(a => (a.transform.position - me.transform.position).sqrMagnitude).FirstOrDefault();
                    if (z == null || EditorApplication.timeSinceStartup < _shot) break;
                    _shot = EditorApplication.timeSinceStartup + 0.4; var ws = me.GetComponent<WeaponSystem>();
                    if ((z.transform.position - me.transform.position).magnitude > 25f) Put(me, z.transform.position + z.transform.forward * 6f);
                    typeof(WeaponSystem).GetMethod("HitRpc", Priv).Invoke(ws, new object[] { new NetworkObjectReference(z.NetworkObject), Weapons.StartPistol, (byte)1, (byte)0, (byte)0, (byte)0, 3f, HitZone.Head });
                    break;
                }
                case 4 when HostMigration.Ready && gs != null && me != null: _pts = me.GetComponent<PlayerStats>().Points.Value; _round = gs.Round.Value; if (nm.IsConnectedClient) { if (_sub == 0) { _sub = 1; Check(true, "Matç surəti client-dədir"); } if (dt > 8) Next(5); } break;
                case 4 when dt > 90: Check(false, "Matç surəti gəlmədi"); Finish("surət yoxdur"); break;
                // host çıxdı: otaq xidməti bu prosesi yeni host edir, matç surətdən davam edir
                case 5 when nm != null && nm.IsServer && gs != null && gs.IsSpawned && me != null && me.IsAlive && _sub == 0: _sub = 1; _mark = T; break;
                case 5 when _sub == 0 && nm != null && !nm.IsServer && gs != null && me != null && gs.IsSpawned: _pts = me.GetComponent<PlayerStats>().Points.Value; _round = gs.Round.Value; if (dt > 200) { Check(false, "Host çıxmadı"); Finish("host çıxmadı"); } break;
                case 5 when _sub == 1 && dt > 4:
                    Check(gs.ResumedMatch.Value && gs.Round.Value >= _round - 1, $"Host çıxdı, matç davam edir (raund {gs.Round.Value}, əvvəl {_round})");
                    Check(Mathf.Abs(me.GetComponent<PlayerStats>().Points.Value - _pts) < 2500, $"Xal qaldı ({_pts} -> {me.GetComponent<PlayerStats>().Points.Value})"); Next(6); break;
                case 5 when _sub == 0 && dt > 200: Check(false, $"Host dəyişmədi (server {nm != null && nm.IsServer}, səhnə {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name})"); Finish("davam yoxdur"); break;
                case 6 when gs != null && gs.State.Value == GameState.RoundActive && ZombieAI.Active.Any(z => z != null && !z.IsDead): Check(true, "Yeni hostda raund gedir"); Finish("tamam"); break;
                case 6 when dt > 60: Check(false, "Yeni hostda raund başlamadı"); Finish("raund yoxdur"); break;
            }
        }

        static void Put(PlayerHealth ph, Vector3 pos)
        {
            if (UnityEngine.AI.NavMesh.SamplePosition(pos, out var h, 3f, UnityEngine.AI.NavMesh.AllAreas)) pos = h.position;
            ph.GetComponent<MobileFPSController>().Teleport(pos + Vector3.up * 0.1f);
        }
    }
}
#endif
