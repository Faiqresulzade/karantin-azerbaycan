// Karantin Azərbaycan - tüstü testinin dördüncü hissəsi: bonus modelləri, sınan əşyalar, maşın siqnalı, qarğalar, raundun havası (qaranlıq / duman),
// şimşək, helikopter, radio (addım 220-dən, sonra 98). Həm də bunların Play rejimindəki kadrları (Shots/store/lf_*.jpg, mağaza üçün deyil).
using System;
using System.Collections.Generic;
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using BakuQuarantine.World;
using BakuQuarantine.Zombies;
using Unity.Netcode;
using UnityEngine;

namespace BakuQuarantine.EditorGame
{
    public static partial class SmokeTest
    {
        static int _propB; static float _fogWas, _moonWas, _moonMax; static Vector3 _heliWas;

        static void TickLife(PlayerHealth ph, PlayerStats st, WeaponSystem weap, GameStateManager gs, WorldState ws, NetworkManager nm, double dt)
        {
            var life = StreetLife.Instance; var sky = SkyFx.Instance;
            switch (_step)
            {
                case 220:
                {
                    Check(life != null && sky != null, "Küçə canlıları və göy qurulub"); if (life == null || sky == null) { Next(98); break; }
                    int models = PowerUps.Keys.Count(k => Resources.Load<GameObject>("Pickups/" + k) != null);
                    Check(models == PowerUps.Keys.Length, $"Bonusların 3D modelləri: {models}/{PowerUps.Keys.Length}");
                    Check(life.PropCount >= 20 && life.CarCount > 0 && life.CrowCount >= 10, $"Sınan əşya {life.PropCount}, maşın {life.CarCount}, qarğa {life.CrowCount}, siçovul yolu {life.RatCount}, qəzet {life.PaperCount}");
                    // əvvəlki addımların partlayışları bəzilərini sındırmış ola bilər: bütöv qalanlardan ikisi
                    ph.ServerHide(120); var whole = Enumerable.Range(0, life.PropCount).Where(i => !life.PropBroken(i)).ToArray(); if (whole.Length < 2) { Check(false, "Bütöv əşya qalmayıb"); Next(98); break; }
                    int a = whole[0]; _propB = whole[whole.Length - 1]; var p = life.PropPos(a); var from = p + new Vector3(0f, 1.2f, 0f) + Vector3.right * 1.5f;
                    StreetLife.Bullet(from, (p + Vector3.up * 0.2f - from).normalized, 0.6f); Check(!life.PropBroken(a), $"Güllə çatmırsa sınmır (əşya {a}, bütöv {whole.Length})");
                    StreetLife.Bullet(from, (p + Vector3.up * 0.2f - from).normalized, 6f); Check(life.PropBroken(a) && (ws.BrokenProps.Value & (1u << a)) != 0, $"Güllə əşyanı sındırdı, server bilir (maska {ws.BrokenProps.Value})");
                    // server sınmış sayırsa, ekranda da sınır
                    if (life.PropBroken(_propB)) _propB = Enumerable.Range(0, life.PropCount).First(i => !life.PropBroken(i)); ws.BrokenProps.Value |= 1u << _propB; Next(221); break;
                }
                case 221 when dt > 0.8:
                {
                    Check(life.PropBroken(_propB), "Yoldaşın sındırdığı burada da sındı");
                    ws.AlarmEnd.Value = 0; ws.HitCar(0, true); var c = life.CarPos(0); Check(ws.AlarmCar == 0, "Partlayış maşının siqnalını işə saldı");
                    Check(ws.AlarmLure(c + Vector3.forward * 8f, out var at) && (at - c).magnitude < 5f && !ws.AlarmLure(c + Vector3.forward * 40f, out _), $"Siqnal yaxındakı zombiləri çəkir ({(at - c).magnitude:0.0} m)");
                    ws.AlarmEnd.Value = 0; Check(ws.AlarmCar == -1, "Siqnal susdu"); ws.HitCar(0, true); Check(ws.AlarmCar == -1, "Eyni raundda ikinci dəfə çalmır");
                    int crow = life.SittingCrow; if (crow >= 0) StreetLife.Noise(life.CrowPos(crow), 12f);      // əvvəlki addımların atəşi yaxındakıları artıq uçurmuş ola bilər
                    Check(crow < 0 || life.CrowsFlying > 0, $"Atəş səsindən qarğalar qalxdı ({life.CrowsFlying}, oturan {crow})");
                    for (int i = 0; i < RadioNews.Count; i++) if (Loc.Get("radio_news" + i) == "radio_news" + i) Check(false, "Radio xəbəri yoxdur: " + i);
                    // raundun havası: 60 raundda neçə dəfə, nə vaxt
                    var pick = typeof(GameStateManager).GetMethod("PickMood", Priv); var f = typeof(GameStateManager).GetField("_moodRound", Priv); int was = (int)f.GetValue(gs); f.SetValue(gs, 0); var got = new List<(int r, int m)>(); bool boss = gs.BossActive.Value; gs.BossActive.Value = false; var bq = typeof(GameStateManager).GetField("_bossQueued", Priv); bool bqWas = (bool)bq.GetValue(gs); bq.SetValue(gs, false);
                    for (int r = 1; r <= 60; r++) { pick.Invoke(gs, new object[] { r, r % 9 == 0 }); if (gs.Mood.Value != 0) got.Add((r, gs.Mood.Value)); }
                    Check(got.Count >= 8 && got.Count <= 15 && got[0].r >= 5 && got.All(x => x.r % 9 != 0) && got.Zip(got.Skip(1), (a, b) => b.r - a.r >= 4 && a.m != b.m).All(x => x), "Xüsusi hava raundları: " + string.Join(" ", got.Take(8).Select(x => x.r + (x.m == 1 ? "q" : "d"))));
                    f.SetValue(gs, was); gs.Mood.Value = 0; gs.BossActive.Value = boss; bq.SetValue(gs, bqWas); _fogWas = RenderSettings.fogDensity; _moonWas = RenderSettings.sun != null ? RenderSettings.sun.intensity : 0f;
                    gs.Mood.Value = (byte)RoundMood.Dark; Next(222); break;
                }
                case 222 when dt > 3:
                {
                    var lamps = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.name.StartsWith("LampFlicker_") || l.name.StartsWith("LampLight_Swing")).ToArray();
                    Check(SkyFx.Power <= 0f && lamps.All(l => !l.enabled || l.intensity < 0.05f), $"Qaranlıq raund: {lamps.Length} küçə lampası söndü"); gs.Mood.Value = (byte)RoundMood.Fog; Next(223); break;
                }
                case 223 when dt > 8:
                    Check(SkyFx.Power >= 1f && RenderSettings.fogDensity > _fogWas * 2.2f, $"Dumanlı raund: sıxlıq {_fogWas:0.000} -> {RenderSettings.fogDensity:0.000}, lampalar yandı"); gs.Mood.Value = 0; sky.BoltNow(); sky.HeliNow(); _moonMax = 0f; _sub = 0; Next(224); break;
                case 224:
                {
                    if (RenderSettings.sun != null) _moonMax = Mathf.Max(_moonMax, RenderSettings.sun.intensity); var h = sky.Helicopter;
                    if (_sub == 0 && h != null && dt > 0.4) { _heliWas = h.position; _sub = 1; }
                    if (dt < 2.5) break;
                    Check(_moonMax > _moonWas * 1.4f, $"Şimşək küçəni işıqlandırdı ({_moonWas:0.00} -> {_moonMax:0.00})"); Check(h != null && _sub == 1 && (h.position - _heliWas).magnitude > 10f, $"Helikopter uçur ({(h != null ? h.position.y : 0f):0} m hündürlükdə)");
                    Next(98); break;
                }
            }
        }

        // ================================================================ kadrlar
        sealed class LifeShot { public string Name; public Action Do; public Func<Vector3> Look; public Func<Vector3> Stand; public float Wait = 1f, Pitch; public bool Hud; public int Zombies; public float[] More = new float[0]; }
        static List<LifeShot> _ls; static int _li; static bool _lifeShots;

        static Vector3 NearNav(Vector3 p, float r = 4f) => UnityEngine.AI.NavMesh.SamplePosition(p, out var h, r, UnityEngine.AI.NavMesh.AllAreas) ? h.position : p;

        static void AimAt(PlayerHealth ph, Camera cam, Vector3 at)
        {
            var d = at - cam.transform.position; FaceDir(ph, d); d = at - cam.transform.position; float pitch = -Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg; typeof(MobileFPSController).GetField("_pitch", Priv)?.SetValue(ph.GetComponent<MobileFPSController>(), pitch);
        }

        static List<LifeShot> LifeShots(PlayerHealth ph, GameStateManager gs, WorldState ws, StreetLife life, SkyFx sky)
        {
            Vector3 Route(float f) => NearNav(MapMarkers.PathPoint(f)); Vector3 RouteDir(float f) { var d = MapMarkers.PathPoint(f + 0.03f) - MapMarkers.PathPoint(f); d.y = 0f; return d.normalized; }
            var l = new List<LifeShot>();
            // paltar ipləri: iki ip, hərəsi iki an (yellənmə görünsün)
            for (int i = 0; i < Mathf.Min(3, life.LineCount); i++)
            {
                var (a, b) = life.Line(i); var m = (a + b) * 0.5f; var n = Vector3.Cross(Vector3.up, (b - a).normalized);
                l.Add(new LifeShot { Name = "line" + i, Stand = () => NearNav(new Vector3(m.x, 0f, m.z) + n * 6.5f), Look = () => m + Vector3.down * 0.6f, More = i == 0 ? new[] { 0.5f, 1f } : new float[0] });
            }
            var prop = Enumerable.Range(0, life.PropCount).Where(i => !life.PropBroken(i)).ToArray();
            foreach (var kind in new[] { "Jar", "Crate", "Bottles", "Radio" })
            {
                int i = kind == "Radio" ? Array.FindLastIndex(prop, k => life.PropKind(k) == kind) : Array.FindIndex(prop, k => life.PropKind(k) == kind); if (i < 0) continue; i = prop[i]; var p = life.PropPos(i); bool radio = kind == "Radio";
                l.Add(new LifeShot { Name = kind.ToLower() + "_a", Stand = () => NearNav(p + life.PropFront(i) * 2.4f), Look = () => p + Vector3.up * (radio ? 0f : 0.25f), Hud = radio });
                l.Add(new LifeShot { Name = kind.ToLower() + "_b", Stand = () => NearNav(p + life.PropFront(i) * 2.4f), Look = () => p + Vector3.up * (radio ? 0f : 0.25f), Wait = 0.16f, Do = () => StreetLife.Bullet(p + life.PropFront(i) * 2f + Vector3.up * 0.3f, -life.PropFront(i), 5f), More = new[] { 0.5f, 2.2f } });
            }
            var crow = life.CrowPos(1); l.Add(new LifeShot { Name = "crow_sit", Stand = () => NearNav(crow + Vector3.forward * 7.5f), Look = () => crow + Vector3.up * 0.2f, Wait = 2f });
            l.Add(new LifeShot { Name = "crow_fly", Stand = () => NearNav(crow + Vector3.forward * 7.5f), Look = () => crow + Vector3.up * 0.9f, Wait = 0.35f, Do = () => StreetLife.Noise(crow, 14f), More = new[] { 0.3f, 0.6f } });
            // bonuslar: səkkizi yan-yana
            l.Add(new LifeShot { Name = "bonus", Stand = () => Route(0.34f), Hud = true, Wait = 2.2f, Look = () => Route(0.34f) + RouteDir(0.34f) * 5f + Vector3.up * 0.6f, Do = () => { var o = Route(0.34f); var f = RouteDir(0.34f); var s = new Vector3(f.z, 0f, -f.x); for (int i = 0; i < PowerUps.Keys.Length; i++) gs.SpawnPickup(PickupType.PowerUp, (PowerUpKind)i, NearNav(o + f * (3.4f + (i / 4) * 1.9f) + s * ((i % 4 - 1.5f) * 1.05f), 1f), ulong.MaxValue); } });
            l.Add(new LifeShot { Name = "dark", Stand = () => Route(0.21f), Look = () => Route(0.21f) + RouteDir(0.21f) * 8f + Vector3.up * 1.5f, Zombies = 7, Wait = 3f, Do = () => SkyFx.Force = RoundMood.Dark });
            l.Add(new LifeShot { Name = "fog", Stand = () => Route(0.21f), Look = () => Route(0.21f) + RouteDir(0.21f) * 8f + Vector3.up * 1.5f, Zombies = 7, Wait = 9f, Do = () => SkyFx.Force = RoundMood.Fog });
            l.Add(new LifeShot { Name = "fog_square", Stand = () => Route(0.80f), Look = () => Route(0.80f) + RouteDir(0.80f) * 12f + Vector3.up * 3f, Zombies = 6, Wait = 1f });
            l.Add(new LifeShot { Name = "bolt", Stand = () => Route(0.80f), Look = () => Route(0.80f) + RouteDir(0.80f) * 12f + Vector3.up * 5f, Wait = 9f, Do = () => { SkyFx.Force = RoundMood.None; } });
            l.Add(new LifeShot { Name = "bolt_flash", Stand = () => Route(0.80f), Look = () => Route(0.80f) + RouteDir(0.80f) * 12f + Vector3.up * 5f, Wait = 1f, Do = () => SkyFx.HoldFlash = 0.8f });
            l.Add(new LifeShot { Name = "heli", Stand = () => Route(0.80f), Look = () => sky.Helicopter != null ? sky.Helicopter.position : Route(0.80f) + Vector3.up * 40f, Wait = 4f, Do = () => { SkyFx.HoldFlash = -1f; sky.HeliNow(); }, More = new[] { 5f, 6f, 7f } });
            l.Add(new LifeShot { Name = "paper", Stand = () => Route(0.60f), Look = () => Route(0.60f) + RouteDir(0.60f) * 7f + Vector3.up * 0.5f, Wait = 3f, More = new[] { 5f, 7f } });
            return l;
        }

        static void TickLifeShots(PlayerHealth ph, GameStateManager gs, WorldState ws, Camera cam)
        {
            var life = StreetLife.Instance; var sky = SkyFx.Instance; if (life == null || sky == null) { Debug.Log("[BQ-SHOT] StreetLife yoxdur"); Finish("ekran şəkilləri hazırdır: " + _views.Length); return; }
            if (!_lifeShots) { _lifeShots = true; _li = 0; _ls = LifeShots(ph, gs, ws, life, sky); foreach (var z in ZombieAI.Active.ToArray()) if (z != null && !z.IsDead) Combat.DamageZombie(z, 1e8f, ulong.MaxValue, HitZone.Torso, DamageKind.Nuke); Next(31); return; }
            if (_li >= _ls.Count) { Finish($"ekran şəkilləri hazırdır: {_views.Length} + {_ls.Count}"); return; }
            var s = _ls[_li]; double dt = T - _mark;
            switch (_step)
            {
                case 31:
                    TeleportLocal(ph, s.Stand() + Vector3.up * 0.1f); Physics.SyncTransforms(); if (s.Zombies > 0) gs.Spawner.StartRound(24, s.Zombies + 6, false); else gs.Spawner.StopAll(true); AimAt(ph, cam, s.Look()); Next(32); break;
                case 32 when dt > 0.6 && (s.Zombies == 0 || dt > 4):
                {
                    var o = ph.transform.position; var f = s.Look() - o; f.y = 0f; f.Normalize(); var side = new Vector3(f.z, 0f, -f.x); int n = 0;
                    if (s.Zombies > 0) foreach (var z in ZombieAI.Active.Where(z => z != null && !z.IsDead && !z.IsBoss).Take(s.Zombies)) { if (Stand(o + f * (4f + 2.2f * n) + side * ((n % 3 - 1) * 1.5f), o, 2.5f, out var at)) { z.Special.Value = 0; z.ServerRelocate(at, null); } foreach (var an in z.GetComponentsInChildren<Animator>()) an.cullingMode = AnimatorCullingMode.AlwaysAnimate; n++; }
                    AimAt(ph, cam, s.Look()); s.Do?.Invoke(); _sub = 0; Next(33); break;
                }
                case 33:
                {
                    AimAt(ph, cam, s.Look()); float at = _sub == 0 ? s.Wait : s.More[_sub - 1]; if (dt < at) break; cam.transform.rotation = Quaternion.LookRotation(s.Look() - cam.transform.position);
                    string path = $"Shots/store/lf_{s.Name}{(_sub == 0 ? "" : "_" + _sub)}.jpg";
                    try { StoreGrab(cam, path, s.Hud); Debug.Log($"[BQ-SHOT] {path} {dt:0.00} s"); } catch (Exception e) { Debug.Log("[BQ-SHOT] çəkilmədi: " + e.Message); }
                    if (++_sub <= s.More.Length) break;
                    _li++; Next(31); break;
                }
            }
        }
    }
}
