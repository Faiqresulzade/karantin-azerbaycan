// Karantin Azərbaycan - tüstü testinin ikinci hissəsi: oyun mexanikaları (faza-faza əlavə olunur). Addım 60-dan başlayır,
// bitəndə əsas testin 30-cu addımına (evakuasiya, yıxılma, oyun sonu) qayıdır. Oyunçu bütün bu müddətdə zombilərdən gizlədilir.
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
using UnityEngine;

namespace BakuQuarantine.EditorGame
{
    public static partial class SmokeTest
    {
        const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
        static ulong _doors;
        static bool Reach(Vector3 a, Vector3 b) => WalkLen(a, b) >= 0f;
        /// <summary>NavMesh üzrə yolun uzunluğu; tam yol yoxdursa -1.</summary>
        static float WalkLen(Vector3 a, Vector3 b)
        {
            if (!UnityEngine.AI.NavMesh.SamplePosition(a, out var ha, 3f, UnityEngine.AI.NavMesh.AllAreas) || !UnityEngine.AI.NavMesh.SamplePosition(b, out var hb, 2f, UnityEngine.AI.NavMesh.AllAreas)) return -1f;
            var path = new UnityEngine.AI.NavMeshPath();
            if (!UnityEngine.AI.NavMesh.CalculatePath(ha.position, hb.position, UnityEngine.AI.NavMesh.AllAreas, path) || path.status != UnityEngine.AI.NavMeshPathStatus.PathComplete) return -1f;
            float L = 0f; for (int i = 1; i < path.corners.Length; i++) L += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            return L;
        }
        static PlacedGadget _pad; static float _hpWas;
        static ZombieAI _guest; static bool _hooked; static Vector3 _r1From;
        /// <summary>CI testləri zombinin yerdən tam çıxmasını (3.6 s) hər dəfə gözləməsin; həqiqi müddəti addım 64 ölçür.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void QuickRise() { if (Application.isBatchMode) { ZombieAI.RiseScale = 0.39f; ZombieAI.Quirks = false; } }      // təsadüfi büdrəmə vaxt ölçən addımları pozmasın; addım 69 onları özü çağırır
        static GameObject _wall; static Vector3 _from; static int _pts; static int _sub;

        static void Next(int s) { _step = s; _mark = T; _sub = 0; }

        static void FaceDir(PlayerHealth ph, Vector3 dir)
        {
            dir.y = 0f;
            var c = ph.GetComponent<MobileFPSController>();
            typeof(MobileFPSController).GetField("_yaw", Priv)?.SetValue(c, Quaternion.LookRotation(dir).eulerAngles.y);
            ph.transform.rotation = Quaternion.LookRotation(dir);
        }

        /// <summary>Əldəki silahın patronunu qoyur (doldurma testi).</summary>
        static void SetAmmo(WeaponSystem w, int clip, int reserve)
        {
            var a = typeof(WeaponSystem).GetMethod("Ammo", Priv).Invoke(w, new object[] { w.CurrentWeaponId });
            const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            a.GetType().GetField("clip", F).SetValue(a, clip); a.GetType().GetField("reserve", F).SetValue(a, reserve);
        }

        static int _handN; static float _handMiss;
        static ZombieAI AnyZombie() => ZombieAI.Active.FirstOrDefault(z => z != null && !z.IsDead && !z.IsBoss && z.Special.Value == 0);

        static void TickRules(PlayerHealth ph, PlayerStats st, WeaponSystem weap, GameStateManager gs, WorldState ws, NetworkManager nm)
        {
            if (ph == null || gs == null || ws == null) { Finish("Qayda testi: obyektlər yoxdur"); return; }
            if (T > 880) { Finish("Qayda testi: vaxt bitdi, addım " + _step); return; }
            if (ph.IsAlive) { ph.Hp.Value = ph.MaxHp.Value; if (_step != 61 && _step != 80 && _step != 81 && _step != 83 && _step != 90) ph.ServerHide(3.0); }
            else if (_step < 200) { ph.ServerRespawn(ph.transform.position, Weapons.Ko9); _mark = T - 0.2; Debug.Log("[BQ-TEST] Oyunçu yıxılmışdı - ayağa qaldırıldı, addım " + _step); return; }     // əvvəlki mərhələdə zombi yıxa bilər
            double dt = T - _mark;
            if (_step >= 220) { TickLife(ph, st, weap, gs, ws, nm, dt); return; }
            if (_step >= 200) { TickQuests(ph, st, weap, gs, ws, nm, dt); return; }

            switch (_step)
            {
                // ================================================= faza 1: yarımçıq mexanikalar
                case 60:
                {
                    st.Points.Value = 90000;
                    ph.StealthUntil.Value = 0;
                    ph.PerkMask.Value = (1 << Perks.Kerkes) | (1 << Perks.Deadshot);
                    ph.ServerAddPerk(Perks.Armor);
                    ph.ServerAddPerk(Perks.Cherry);
                    Check(!ph.IsStealthed, "Gizlənmə sönülüdür");
                    gs.SpawnPickup(PickupType.KerkesGas, PowerUpKind.MaxAmmo, ph.transform.position, ulong.MaxValue);
                    weap.GrantTacticalKindRpc(3, 0);
                    Next(61);
                    break;
                }
                case 61 when dt > 1.0:
                {
                    Check(ph.IsStealthed, "Kərkəs qazı oyunçunu zombilərdən gizlədir");
                    var z = AnyZombie();
                    if (z != null)
                    {
                        var m = typeof(ZombieAI).GetMethod("NearestPlayer", Priv);
                        Check(m != null && m.Invoke(z, null) == null, "Gizlənmiş oyunçu hədəf seçilmir");
                        Check(z.HeadPoint.y > z.AimPoint.y, $"Baş nöqtəsi gövdədən yuxarıdır ({z.HeadPoint.y - z.AimPoint.y:0.00} m)");
                    }
                    var vv = Object.FindFirstObjectByType<BakuQuarantine.UI.KerkesVision>();
                    Check(vv != null, "Kərkəs görməsi qurulub");
                    Debug.Log($"[BQ-TEST] Kərkəs görməsi: ekranda {(vv != null ? vv.Shown : 0)} işarə");
                    Check(weap.Tactical.Value > 0, "Sirena verildi");
                    weap.Tactical.Value = 0;
                    gs.ApplyPowerUp(PowerUpKind.MaxAmmo, ph.OwnerClientId, ph.transform.position);
                    Next(62);
                    break;
                }
                case 62 when dt > 0.6:
                {
                    Check(weap.Tactical.Value == GameConfig.MaxTactical, $"Tam Patron taktiki qumbaraları doldurdu ({weap.Tactical.Value})");
                    var pm = Interactable.All.OfType<PerkMachine>().FirstOrDefault(p => p.Perk == Perks.Armor);
                    if (pm != null)
                    {
                        if (ws.PerkEmped(Perks.Armor)) { Debug.Log("[BQ-TEST] Zireh avtomatı əvvəlki EMP-dən hələ sönülüdür (yığcam xəritə) - yandırılır"); ws.EmpPerks.Value = 0; foreach (var q in PlayerHealth.All) q.ServerSuspendPerk(Perks.Armor, false); }
                        Check(ph.MaxHp.Value > 200f, "Zireh İçkisi aktivdir");
                        ws.ServerEmp(pm.transform.position);
                        Check(ws.PerkEmped(Perks.Armor), "EMP içki maşınını söndürdü");
                        Check(!Perks.Has(ph.PerkMask.Value, Perks.Armor) && Perks.Has(ph.OwnedPerks, Perks.Armor) && ph.MaxHp.Value < 101f, $"EMP: Zireh effekti dayandı, içki qaldı (can {ph.MaxHp.Value})");
                        ws.ServerEndEmp();
                        Check(Perks.Has(ph.PerkMask.Value, Perks.Armor) && ph.MaxHp.Value > 200f, "EMP bitdi: Zireh qayıtdı");
                    }
                    Next(63);
                    break;
                }

                // ================================================= balans rəqəmləri və doldurma
                case 63:
                {
                    if (_sub == 0)
                    {
                        int[] rounds = { 1, 5, 10, 11, 20, 24, 30 }; float[] hp = { 100f, 280f, 505f, 581f, 2043f, 3570f, 5987f };
                        for (int i = 0; i < rounds.Length; i++) Check(Mathf.Abs(GameConfig.ZombieHealth(rounds[i]) - hp[i]) < hp[i] * 0.003f, $"Zombi canı raund {rounds[i]}: {GameConfig.ZombieHealth(rounds[i]):0} (cədvəl {hp[i]:0})");
                        foreach (var (id, up, zone, want) in new[] { (Weapons.Ko9, false, HitZone.Head, 70.4f), (Weapons.Ko9, false, HitZone.Torso, 25.3f), (Weapons.Qala14, false, HitZone.Head, 300f), (Weapons.Simsek, false, HitZone.Head, 380f),
                            (Weapons.Simsek, true, HitZone.Head, 650f), (Weapons.Baki74, false, HitZone.Torso, 130f), (Weapons.Xezer, false, HitZone.Head, 560f), (Weapons.Bayil, true, HitZone.Head, 680f), (Weapons.Susa, false, HitZone.Head, 6350f), (Weapons.Neft, true, HitZone.Head, 8685f) })
                        {
                            var wd = Weapons.Get(id); float got = Weapons.DamageFor(wd, up) * Weapons.ZoneMult(wd, zone, up);
                            Check(Mathf.Abs(got - want) < 0.6f, $"{wd.Key}{(up ? "+" : "")} {zone}: {got:0} (cədvəl {want:0})");
                        }
                        weap.GrantWeaponRpc(Weapons.Xezer, false); _sub = 1; _mark = T; break;
                    }
                    if (_sub == 1 && weap.IsDrinking) { _mark = T; break; }                 // əvvəlki addımın içkisi içilir
                    if (_sub == 1 && dt > 0.8) { SetAmmo(weap, 0, 100); _sub = 2; _mark = T; break; }
                    var d = weap.CurrentDef; int mag = Weapons.MagFor(d, false);
                    if (_sub == 2 && dt > 0.3 && dt < 1.0) { Check(weap.IsReloading, "Boş daraq özü dolmağa başlayır"); _sub = 3; break; }
                    if (_sub == 3 && dt > d.ReloadEmpty + 0.9)
                    {
                        Check(d.Id == Weapons.Xezer && weap.Clip == mag && (weap.Reserve == 100 - mag || Perks.Has(ph.PerkMask.Value, Perks.Kerkes) && weap.Reserve > 100 - mag && weap.Reserve < 160) && !weap.IsReloading, $"Boş daraq doldu və doldurma bitdi ({d.Key}: {weap.Clip}/{weap.Reserve}, doldurur={weap.IsReloading})");
                        weap.GrantWeaponRpc(Weapons.Abseron, false); _sub = 4; _mark = T; break;
                    }
                    if (_sub == 4 && dt > 0.8) { SetAmmo(weap, 0, 20); _sub = 5; _mark = T; break; }
                    if (_sub == 5 && dt > 2.6 && dt < 3.4) { Check(weap.Clip > 0 && weap.Clip < mag && weap.IsReloading, $"Qırma patron-patron dolur ({weap.Clip}/{mag})"); _sub = 6; break; }
                    if (_sub == 6 && dt > d.SegStart + d.SegStep * mag + d.SegEnd + 0.9)
                    {
                        Check(d.Id == Weapons.Abseron && weap.Clip == mag && (weap.Reserve == 20 - mag || weap.Reserve >= 40 /* Tam Patron düşüb götürülüb */) && !weap.IsReloading, $"Qırma tam doldu ({d.Key}: {weap.Clip}/{weap.Reserve})");
                        int eyes = 0, all = 0; foreach (var q in ZombieAI.Active) if (q != null && !q.IsDead && !q.IsBoss) { all++; if (q.Visual != null && q.Visual.TryEyes(out var l, out var r, out _) && (l - r).magnitude > 0.03f && (l - r).magnitude < 0.12f && Mathf.Abs(l.y - q.HeadPoint.y) < 0.4f) eyes++; }
                        Check(all == 0 || eyes == all, $"Yanan gözlər: {eyes}/{all} zombi");
                        var fa = ph.GetComponentInChildren<FpArms>(); Check(fa != null && fa.Ready && fa.Miss < 0.02f, $"Əllər silahın tutacağındadır ({(fa != null ? fa.Miss * 100f : -1f):0.0} sm)");
                        Check(Object.FindFirstObjectByType<ZombieEyes>() != null && Object.FindFirstObjectByType<AirFx>() != null, "Göz və hava effektləri qurulub");
                        Next(64);
                    }
                    if (dt > 20) { Check(false, "Doldurma testi ilişdi, alt addım " + _sub); Next(65); }
                    break;
                }

                // ================================================= 1-ci raund: hamı yeriyir, yerdən ağır çıxır, tapança 4 güllə
                case 64:
                {
                    if (_sub == 0)
                    {
                        // yüngül raundlar: 1-5 hamı yeriyir, 6-10 hər 5-10 zombidən biri qaçır və heç kim sprint etmir; "Asan" heç vaxt sprint etmir
                        int run5 = 0, spr10 = 0, run8 = 0, spr22 = 0, easy = 0;
                        for (int i = 0; i < 600; i++)
                        {
                            if (GameConfig.RollGait(1 + i % 5) != ZombieGait.Walk) run5++;
                            var g = GameConfig.RollGait(6 + i % 5); if (g == ZombieGait.Sprint) spr10++; if (g == ZombieGait.Run) run8++;
                            if (GameConfig.RollGait(22) == ZombieGait.Sprint) spr22++;
                            if (GameConfig.RollGait(1 + i % 10, true) != ZombieGait.Walk || GameConfig.RollGait(25, true) == ZombieGait.Sprint) easy++;
                        }
                        Check(run5 == 0 && spr10 == 0 && run8 > 40 && run8 < 150 && spr22 > 520 && easy == 0, $"Sürət seçimi: 1-5 qaçan {run5}/600, 6-10 qaçan {run8}/600 və sprint {spr10}, 22-də sprint {spr22}/600, asan {easy}");
                        int Hits(int rd) => Mathf.CeilToInt(GameConfig.PlayerBaseHp / GameConfig.ZombieHit(rd) - 0.001f);
                        Check(Hits(1) == 5 && Hits(5) == 5 && Hits(10) == 4 && Hits(12) == 3 && Hits(17) == 2, $"Oyunçu neçə zərbəyə yıxılır: raund 1 - {Hits(1)}, 5 - {Hits(5)}, 10 - {Hits(10)}, 12 - {Hits(12)}, 17 - {Hits(17)}");
                        bool up = true; string line = "";
                        for (int i = 1; i <= 30; i++)
                        {
                            up &= GameConfig.ZombiesForRound(i + 1, 1) >= GameConfig.ZombiesForRound(i, 1) && GameConfig.ZombiesForRound(i, 2) >= GameConfig.ZombiesForRound(i, 1) && GameConfig.ZombieHealth(i + 1) > GameConfig.ZombieHealth(i)
                                && GameConfig.ZombieHit(i + 1) >= GameConfig.ZombieHit(i) && GameConfig.SpawnDelay(i + 1) <= GameConfig.SpawnDelay(i) + 1e-4f && GameConfig.AliveCap(i + 1, 1) > GameConfig.AliveCap(i, 1);
                            if (i <= 6 || i % 2 == 0 && i <= 20) line += $" {i}:{GameConfig.ZombiesForRound(i, 1)}/{GameConfig.AliveCap(i, 1)}/{GameConfig.ZombieHealth(i):0}/{GameConfig.ZombieHit(i):0}/{GameConfig.SpawnDelay(i):0.0}";
                        }
                        Check(up && GameConfig.ZombiesForRound(1, 1) == 6 && GameConfig.ZombiesForRound(10, 1) == 25, "Raundlar pillə-pillə çətinləşir (sayı/eyni anda/can/zərbə/ara):" + line);
                        var br = typeof(GameStateManager).GetField("_bossRound", Priv); var sr = typeof(GameStateManager).GetField("_specialRound", Priv);
                        Check((int)br.GetValue(gs) > GameConfig.EasyRounds && (int)sr.GetValue(gs) > GameConfig.EasyRounds, $"Boss {br.GetValue(gs)}, sürü {sr.GetValue(gs)}-ci raundda (ilk {GameConfig.EasyRounds} raundda yox)");
                        gs.Spawner.StopAll(true); _sub = 1; _mark = T; break;
                    }
                    if (_sub == 1 && dt > 3.0) { gs.Spawner.StartRound(1, 6, false); _sub = 2; _mark = T; break; }
                    if (_sub == 2)
                    {
                        var z = AnyZombie(); if (z == null) { if (dt > 20) { Check(false, "Raund 1 zombisi gəlmədi"); Next(65); } break; }
                        var dir = StandOnRoute(ph, 0.12f); ZombieAI.RiseScale = 1f;
                        z.ServerRelocate(ph.transform.position + dir * 9f, null); _guest = z; _hp0 = z.Health; _sub = 3; _mark = T; break;
                    }
                    if (_sub < 3) break;
                    if (_guest == null || !_guest.IsSpawned) { Check(false, "Raund 1 zombisi itdi, alt addım " + _sub); ZombieAI.RiseScale = 0.39f; Next(65); break; }
                    if (_sub == 3 && _guest.Phase.Value != ZombiePhase.Rising)
                    {
                        Check(dt > 3.0 && dt < 5.0, $"Yerdən çıxma {dt:0.0} s (hədəf {GameConfig.RiseTime(ZombieGait.Walk):0.0})"); Check(_guest.Gait.Value == ZombieGait.Walk && Mathf.Abs(_hp0 - GameConfig.ZombieHealth(1)) < 1f, $"Raund 1: {_guest.Gait.Value}, can {_hp0:0}");
                        var zm = ArtLibrary.ZombieModels().Select(m => (m.name, h: m.GetComponentsInChildren<Transform>(true).Where(t => t.name.EndsWith("Head")).Select(t => t.position.y - m.transform.position.y).DefaultIfEmpty(0f).Max())).ToArray();
                        Check(zm.All(x => x.h > 1.2f && x.h < 1.68f), "Zombinin baş sümüyü: " + string.Join(", ", zm.Select(x => $"{x.name} {x.h:0.00}")) + " m (oyunçunun kamerası 1.62)");
                        ZombieAI.RiseScale = 0.39f; _r1From = _guest.transform.position; _sub = 4; _mark = T; break;
                    }
                    if (_sub == 3 && dt > 8) { Check(false, "Zombi yerdən çıxmadı"); ZombieAI.RiseScale = 0.39f; Next(65); break; }
                    if (_sub == 4 && dt > 2.5)
                    {
                        float v = Vector3.Distance(_guest.transform.position, _r1From) / (float)dt; var an = _guest.GetComponentInChildren<Animator>();
                        float asp = an != null ? an.GetFloat("AnimSpeed") : 0f;
                        Check(v > 0.4f && v < 1.05f && asp < 3.05f, $"Raund 1 zombisi yeriyir: {v:0.00} m/s, animasiya x{asp:0.00}, yeriş {(an != null ? an.GetFloat("Style") : -1f):0}");      // ləng klip (ayağını çəkən) x2.6-dır
                        var shoot = typeof(WeaponSystem).GetMethod("Shoot", Priv); var ko = Weapons.Get(Weapons.Ko9); var cam = ph.GetComponent<MobileFPSController>()?.Cam;
                        weap.GrantWeaponRpc(Weapons.Ko9, false); weap.UpgradeMask.Value &= ~(1 << Weapons.Ko9);      // əvvəlki addım gücləndirmişdi: bir güllə öldürürdü
                        gs.InstaKillUntil.Value = 0; _guest.ServerScaleHealth(1f); int n = 0; float mul = Perks.DamageMul(ph.PerkMask.Value);
                        var blend = typeof(WeaponSystem).GetField("_adsBlend", Priv);      // nişanla: yayılma təsadüfən yan aparırdı (6 əvəzinə 10 güllə)
                        while (n < 20 && !_guest.IsDead) { blend?.SetValue(weap, 1f); cam.transform.rotation = Quaternion.LookRotation(_guest.AimPoint - cam.transform.position); shoot.Invoke(weap, new object[] { ko, false, 0 }); n++; }
                        int want = Mathf.CeilToInt(GameConfig.ZombieHealth(1) / (25.3f * mul));
                        Check(_guest.IsDead && n <= want + 1 && n >= want - 2, $"Ko-9 ilə gövdəyə {n} güllə (cədvəl {want}, zərər çarpanı {mul:0.0})");
                        Next(69);
                    }
                    break;
                }

                // ================================================= insan kimi səhvlər: büdrəyib davam edir, yıxılır, yerdə vurulur, qalxır, yerdə ölür
                case 69:
                {
                    if (_sub == 0)
                    {
                        var z = AnyZombie(); if (z == null) { if (dt > 20) { Check(false, "Büdrəmə testi: zombi gəlmədi"); Next(65); } break; }
                        var dir = StandOnRoute(ph, 0.12f); z.ServerRelocate(ph.transform.position + dir * 7f, null); z.ServerScaleHealth(40f); _guest = z;
                        foreach (var a in z.GetComponentsInChildren<Animator>()) a.cullingMode = AnimatorCullingMode.AlwaysAnimate;       // CI-da ekran yoxdur: sümüklər yenə yazılsın
                        _sub = 1; _mark = T; break;
                    }
                    if (_guest == null || !_guest.IsSpawned || (_guest.IsDead && _sub < 6)) { Check(false, "Büdrəmə testi: zombi itdi, alt addım " + _sub); Next(65); break; }
                    var act = _guest.Act.Value; var gan = _guest.GetComponentInChildren<Animator>(); float headY = _guest.HeadPoint.y - _guest.transform.position.y;
                    bool In(string s) => gan != null && (gan.GetCurrentAnimatorStateInfo(0).IsName(s) || gan.GetNextAnimatorStateInfo(0).IsName(s));
                    if (dt > 12) { Check(false, $"Büdrəmə testi ilişdi: alt addım {_sub}, {act}"); Next(65); break; }
                    if (_sub == 1 && _guest.Phase.Value == ZombiePhase.Chasing && dt > 1.5)
                    { bool ok = _guest.ServerStumble(); Check(ok && _guest.Act.Value == GuestAct.Stumble, $"Zombi büdrədi ({_guest.Gait.Value})"); _r1From = _guest.transform.position; _sub = 2; _mark = T; break; }
                    if (_sub == 2 && dt > 0.5 && _hp0 != -1f) { Check(act == GuestAct.Stumble && In("Stumble"), $"Büdrəmə animasiyası ({act})"); _hp0 = -1f; break; }
                    if (_sub == 2 && dt > ZombieAI.StumbleTime + 0.5f)
                    {
                        Check(act == GuestAct.None, $"Büdrəyən zombi özünə gəldi ({Vector3.Distance(_guest.transform.position, _r1From):0.0} m getdi)");
                        Check(_guest.ServerKnockDown(true) && _guest.IsDown, "Zombi yıxıldı (üzüüstə)"); _sub = 3; _mark = T; break;
                    }
                    if (_sub == 3 && dt > ZombieAI.FallTime + 0.1f)
                    {
                        Check(_guest.IsDown && headY < 0.95f && (In("FallFront") || In("UpFront")), $"Zombi yerdədir: baş {headY:0.00} m, {act}");
                        var shoot = typeof(WeaponSystem).GetMethod("Shoot", Priv); var ko = Weapons.Get(Weapons.Ko9); var cam = ph.GetComponent<MobileFPSController>()?.Cam; var blend = typeof(WeaponSystem).GetField("_adsBlend", Priv);
                        Physics.SyncTransforms(); float hp = _guest.Health;
                        for (int i = 0; i < 6; i++) { blend?.SetValue(weap, 1f); cam.transform.rotation = Quaternion.LookRotation(_guest.AimPoint - cam.transform.position); shoot.Invoke(weap, new object[] { ko, false, 0 }); }
                        Check(_guest.Health < hp, $"Yıxılan zombi vurulur ({hp:0} -> {_guest.Health:0})"); _sub = 4; _mark = T; break;
                    }
                    if (_sub == 4 && act == GuestAct.None && dt > 0.6)
                    {
                        if (_hp0 != -2f) { _hp0 = -2f; _r1From = _guest.transform.position; _mark = T; break; }
                        if (dt < 1.6) break;
                        Check(headY > 1.0f && !_guest.IsDown, $"Yıxılan zombi qalxdı: baş {headY:0.00} m, {Vector3.Distance(_guest.transform.position, _r1From):0.0} m yeridi");
                        Check(_guest.ServerKnockDown(false), "Zombi arxası üstə yıxıldı"); _sub = 5; _mark = T; break;
                    }
                    if (_sub == 5 && dt > ZombieAI.FallTime + 0.1f) { Combat.DamageZombie(_guest, 1e8f, ph.OwnerClientId, HitZone.Torso, DamageKind.Bullet); _sub = 6; _mark = T; break; }
                    if (_sub == 6 && dt > 0.7) { Check(_guest.IsDead && act == GuestAct.LieBack && headY < 0.6f && !In("Death"), $"Yerdə ölən zombi yerdə qalır: {act}, baş {headY:0.00} m"); Next(73); }
                    break;
                }

                // ================================================= faza 2: maneədən aşmaq, oyun ayarları
                // ================================================= əl işləri: bıçaq və qumbara həqiqətən əldədir, zərbə və atış vaxtında
                case 73:
                {
                    var mo = typeof(WeaponSystem).GetField("_mo", Priv)?.GetValue(weap) as ViewMotion; var fa = ph.GetComponentInChildren<FpArms>();
                    if (_sub == 0)
                    {
                        var z = AnyZombie(); if (z == null) { gs.Spawner.StartRound(1, 4, false); _sub = 9; _mark = T; break; }
                        var dir = StandOnRoute(ph, 0.12f); FaceDir(ph, dir); z.ServerRelocate(ph.transform.position + dir * 1.3f, null); z.ServerScaleHealth(50f); _guest = z; _sub = 1; _mark = T; _handN = 0; _handMiss = 0f; break;
                    }
                    if (_sub == 9) { if (AnyZombie() != null) { _sub = 0; _mark = T; } else if (dt > 20) { Check(false, "Bıçaq testi: zombi gəlmədi"); Next(65); } break; }
                    if (mo == null || fa == null) { Check(false, "Əl hərəkətləri qurulmayıb (ViewMotion)"); Next(65); break; }
                    if (mo.Act != ViewAct.None && mo.PropShown) { _handN++; _handMiss = Mathf.Max(_handMiss, fa.Miss); }
                    if (_sub == 1 && dt > 0.6)
                    {
                        if (_guest == null || !_guest.IsSpawned) { Check(false, "Bıçaq testi: zombi itdi"); Next(65); break; }
                        var to = _guest.transform.position - ph.transform.position; to.y = 0f; FaceDir(ph, to.normalized); _hp0 = _guest.Health;
                        typeof(WeaponSystem).GetMethod("TryKnife", Priv).Invoke(weap, null); Check(mo.Act != ViewAct.None && Mathf.Approximately(_guest.Health, _hp0), $"Bıçaq başladı ({mo.Act}), zərbə tiyə çatanda sayılacaq"); _handN = 0; _handMiss = 0f; _sub = 2; _mark = T; break;
                    }
                    if (_sub == 2 && dt > 0.9)
                    {
                        Check(_handN > 0 && _handMiss < 0.03f && mo.Act == ViewAct.None, $"Bıçaq əldə göründü ({_handN} kadr, əl {_handMiss * 100f:0.0} sm yayınır), hərəkət bitdi ({mo.Act})");
                        Check(_guest == null || _guest.IsDead || _guest.Health < _hp0, $"Bıçaq vurdu (can {_hp0:0} -> {(_guest != null ? _guest.Health : 0f):0})");
                        weap.LethalKind.Value = 0; weap.Lethal.Value = 2; GameInput.TouchGrenade = true; _handN = 0; _handMiss = 0f; _sub = 3; _mark = T; break;
                    }
                    if (_sub == 3 && dt > 0.8)
                    {
                        Check(mo.Act == ViewAct.Frag && mo.PropShown && _handN > 0 && _handMiss < 0.03f && weap.CookProgress > 0.1f && weap.Lethal.Value == 2, $"Qumbara əldədir, halqa çəkilib, fitil yanır ({mo.Act}, {_handN} kadr, əl {_handMiss * 100f:0.0} sm yayınır, fitil {weap.CookProgress:0.00})");
                        GameInput.TouchGrenade = false; _sub = 4; _mark = T; break;
                    }
                    if (_sub == 4 && dt > 0.45)
                    {
                        Check(weap.Lethal.Value == 1 && !mo.PropShown && Throwable.All.Any(t => t != null && t.Kind.Value == ThrowableKind.Frag), $"Qumbara əldən çıxdı (qalan {weap.Lethal.Value}, havada {Throwable.All.Count})"); _sub = 5; _mark = T; break;
                    }
                    if (_sub == 5 && dt > 1.0) { if (_guest != null && _guest.IsSpawned && !_guest.IsDead) _guest.ServerScaleHealth(1f / 50f); Check(mo.Act == ViewAct.None && !weap.IsThrowing && fa.Miss < 0.03f, $"Əllər silaha qayıtdı ({mo.Act}, {fa.Miss * 100f:0.0} sm)"); Next(65); }
                    break;
                }

                case 65:
                {
                    var p = MapMarkers.RoutePoint(0.10f); var dir = MapMarkers.RoutePoint(0.13f) - p; dir.y = 0f; dir.Normalize();
                    if (UnityEngine.AI.NavMesh.SamplePosition(p, out var h, 4f, UnityEngine.AI.NavMesh.AllAreas)) p = h.position;
                    TeleportLocal(ph, p + Vector3.up * 0.1f);
                    FaceDir(ph, dir);
                    _wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    _wall.name = "TestWall"; _wall.layer = Layers.Barricade;
                    _wall.transform.SetPositionAndRotation(p + dir * 0.95f + Vector3.up * 0.45f, Quaternion.LookRotation(dir));
                    _wall.transform.localScale = new Vector3(2f, 0.9f, 0.35f);
                    Next(66);
                    break;
                }
                case 66 when dt > 0.7:
                {
                    var motor = ph.GetComponent<PlayerMotor>();
                    var mantle = typeof(PlayerMotor).GetMethod("TryMantle", Priv);
                    if (_sub == 0)
                    {
                        Check(mantle != null && !(bool)mantle.Invoke(motor, null), "Pullu keçidin üstündən aşmaq olmur");
                        _wall.layer = Layers.Environment; Physics.SyncTransforms();
                        _from = ph.transform.position; _sub = 1; _mark = T - 0.4;
                        break;
                    }
                    if (_sub == 1) { Check(mantle != null && (bool)mantle.Invoke(motor, null) && motor.IsMantling, "Alçaq maneədən aşmağa başladı"); _sub = 2; _mark = T; break; }
                    if (dt < 1.0) break;
                    var d = ph.transform.position - _from; d.y = 0f;
                    Check(!motor.IsMantling && d.magnitude > 0.9f, $"Maneədən aşdı ({d.magnitude:0.0} m)");
                    Object.Destroy(_wall);
                    Next(67);
                    break;
                }
                case 67:
                {
                    int rules0 = gs.RulesPacked.Value;
                    var z = AnyZombie();
                    gs.RulesPacked.Value = new MatchRules { StartRound = 1, HeadshotsOnly = true, Magic = true }.Pack();
                    if (z != null)
                    {
                        float h0 = z.Health;
                        Combat.DamageZombie(z, 5f, ph.OwnerClientId, HitZone.Torso, DamageKind.Bullet);
                        Check(Mathf.Approximately(z.Health, h0), "Yalnız başa atəş: gövdəyə zərər yoxdur");
                        Combat.DamageZombie(z, 5f, ph.OwnerClientId, HitZone.Head, DamageKind.Bullet);
                        Check(z.Health < h0, "Yalnız başa atəş: başa zərər var");
                    }
                    gs.RulesPacked.Value = new MatchRules { StartRound = 1, HeadshotsOnly = false, Magic = false }.Pack();
                    var ctx = InteractContext.For(ph);
                    Check(!ws.BoxAt(ws.BoxLocation.Value) && Interactable.All.OfType<PerkMachine>().All(m => m.Prompt(ctx) == ""), "Sandıqsız/içkisiz ayar işləyir");
                    Check(gs.SpawnPickup(PickupType.PowerUp, PowerUpKind.Nuke, ph.transform.position, ulong.MaxValue) == null, "Bu ayarda bonus düşmür");
                    gs.RulesPacked.Value = rules0;
                    var r = MatchRules.Unpack(new MatchRules { StartRound = 15, HeadshotsOnly = true, Magic = false }.Pack());
                    Check(r.StartRound == 15 && r.HeadshotsOnly && !r.Magic && MatchRules.Default.IsDefault, "Oyun ayarları düzgün ötürülür");
                    Next(68);
                    break;
                }

                // ================================================= pəncərədən gələn zombi: güllə açıqlıqdan keçir, oyunçu içəri girə bilmir
                case 68:
                {
                    if (_sub == 0)
                    {
                        Physics.SyncTransforms(); var shut = new List<string>(); var open = new List<string>();
                        foreach (var bw in BarricadeWindow.All)
                        {
                            var n = bw.transform.forward; var a = bw.transform.position + n * 0.35f + Vector3.up * 1.5f; var b = bw.Outside.position + n * 0.05f + Vector3.up * 1.2f;
                            if (Physics.Linecast(a, b, out var bh, Layers.EnvMask, QueryTriggerInteraction.Ignore)) shut.Add($"{bw.Index} ({bh.collider.name})");
                            var m = bw.transform.position - n * 0.27f; if (!Physics.CheckCapsule(m + Vector3.up * 0.7f, m + Vector3.up * 1.4f, 0.2f, 1 << Layers.IgnoreRaycast)) open.Add(bw.Index.ToString());
                        }
                        Check(shut.Count == 0, $"Güllə pəncərələrdən keçir ({BarricadeWindow.All.Count - shut.Count}/{BarricadeWindow.All.Count}{(shut.Count > 0 ? ", bağlı: " + string.Join(", ", shut) : "")})");
                        Check(open.Count == 0, $"Oyunçu pəncərədən içəri girə bilmir{(open.Count > 0 ? ", açıq: " + string.Join(", ", open) : "")}");
                        if (AnyZombie() == null) gs.Spawner.StartRound(1, 4, false);
                        _sub = 1; _mark = T; break;
                    }
                    if (_sub == 1)
                    {
                        var z = AnyZombie(); if (z == null) { if (dt > 20) { Check(false, "Pəncərə testi: zombi gəlmədi"); Next(70); } break; }
                        // qarşısı boş olan pəncərə: oyunçu 2 m qabaqda, üzü pəncərəyə
                        var bw = BarricadeWindow.All.FirstOrDefault(w => w.Zone == 1 && !Physics.Linecast(w.transform.position + w.transform.forward * 2f + Vector3.up * 1.6f, w.transform.position + w.transform.forward * 0.1f + Vector3.up * 1.2f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) ?? BarricadeWindow.All[0];
                        TeleportLocal(ph, bw.Inside.position + bw.transform.forward * 0.9f + Vector3.up * 0.1f); FaceDir(ph, -bw.transform.forward);
                        z.ServerRelocate(bw.Outside.position, bw); z.ServerScaleHealth(1f); _guest = z; _sub = 2; _mark = T; break;
                    }
                    if (dt < 0.6) break;
                    {
                        var ph0 = _guest != null && _guest.IsSpawned ? _guest.Phase.Value : ZombiePhase.Dead; var cam = ph.GetComponent<MobileFPSController>()?.Cam;
                        bool inWin = ph0 == ZombiePhase.ToWindow || ph0 == ZombiePhase.Tearing || ph0 == ZombiePhase.Climbing; int n = 0;
                        if (inWin && cam != null)
                        {
                            var shoot = typeof(WeaponSystem).GetMethod("Shoot", Priv); var blend = typeof(WeaponSystem).GetField("_adsBlend", Priv); weap.GrantWeaponRpc(Weapons.Ko9, false);
                            while (n < 40 && !_guest.IsDead) { blend?.SetValue(weap, 1f); cam.transform.rotation = Quaternion.LookRotation(_guest.AimPoint - cam.transform.position); shoot.Invoke(weap, new object[] { Weapons.Get(Weapons.Ko9), false, 0 }); n++; }
                        }
                        Check(inWin && _guest.IsDead, $"Pəncərədəki zombi ({ph0}) {n} güllə ilə öldü");
                        Next(70);
                    }
                    break;
                }

                // ================================================= faza 3: təkrar gücləndirmə və əlavələr
                case 70:
                    weap.GrantWeaponRpc(Weapons.Xezer, true);
                    Next(71);
                    break;
                case 71 when dt > 1.0:
                    Check(weap.CurrentWeaponId == Weapons.Xezer && weap.CurrentUpgraded && weap.CurrentAttach == Attachment.None, "Gücləndirilmiş Xəzər AR, əlavəsiz");
                    _pts = st.Points.Value;
                    Use(ph, Object.FindFirstObjectByType<UpgradeForge>());
                    Check(ws.Pap.Value == PapPhase.Working && ws.PapAttach.Value != 0, $"Təkrar gücləndirmə başladı ({(Attachment)ws.PapAttach.Value})");
                    Check(_pts - st.Points.Value == GameConfig.RepackCost, $"Təkrar gücləndirmə qiyməti ({_pts - st.Points.Value})");
                    Next(72);
                    break;
                case 72 when dt > GameConfig.UpgradeTime + 0.8:
                    if (_sub == 0) { Use(ph, Object.FindFirstObjectByType<UpgradeForge>()); _sub = 1; break; }
                    if (dt < GameConfig.UpgradeTime + 1.6) break;
                    Check(weap.IsUpgraded(Weapons.Xezer) && weap.AttachOf(Weapons.Xezer) != Attachment.None, $"Silaha əlavə taxıldı ({weap.AttachOf(Weapons.Xezer)})");
                    foreach (var d in Weapons.All) for (int i = 0; i < 4; i++) if (Attachments.Any(d) && Attachments.Pick(d, Attachments.For(d)[0]) == Attachments.For(d)[0]) Check(false, "Əlavə təkrarlandı: " + d.Key);
                    Next(75);
                    break;

                // ================================================= faza 4: tapşırıqlar, ruh sandıqları, Bəxt Maşını, bonuslar
                case 75:
                {
                    Check(SoulChest.All.Count == 4 && ws.ChestFill.Count == 4, $"Ruh sandıqları ({SoulChest.All.Count})");
                    Check(FizzMachine.All.Count >= 2 && ws.FizzLocation.Value >= 0, $"Bəxt Maşınının yerləri ({FizzMachine.All.Count})");
                    var box = Object.FindFirstObjectByType<RewardBox>();
                    Check(box != null, "Mükafat sandığı var");
                    var ctx = InteractContext.For(ph);
                    if (box != null) Debug.Log("[BQ-TEST] Tapşırıqlar: " + box.Prompt(ctx));
                    foreach (var c in SoulChest.All) for (int i = 0; i < GameConfig.ChestSouls + GameConfig.HeadMeals * 2; i++) ws.ServerZombieDied(c.transform.position + Vector3.right);   // yaxındakı ac şir də pay ala bilər
                    Check(ws.ChestsFull == 4, $"Ruh sandıqları doldu ({ws.ChestsFull}/4)");
                    st.Headshots.Value = GameConfig.ChallengeHeadshots; st.Spent.Value = GameConfig.ChallengeSpend; st.GenMask.Value = (1 << ws.GenState.Count) - 1;
                    // əlavə taxılmış Xəzər AR əldədir: 1-ci mükafat yeni əlavə, 2 içki, 3 bonuslar, 4 içki yeri
                    int perks0 = Perks.CountOf(ph.OwnedPerks);
                    for (int i = 0; i < Challenges.Count; i++) Use(ph, box);
                    Check(st.Claimed.Value == 15, $"4 mükafat götürüldü ({st.Claimed.Value})");
                    Check(Perks.CountOf(ph.OwnedPerks) == perks0 + 1, "Mükafat: limitdən artıq içki");
                    Check(ph.PerkLimit == GameConfig.MaxPerks + 1, $"Mükafat: əlavə içki yeri ({ph.PerkLimit})");
                    Check(gs.PowerUpLeft(PowerUpKind.ZombieBlood) > 20f && ph.IsStealthed, "Zombi Qanı işləyir");
                    int pts = st.Points.Value;
                    gs.ApplyPowerUp(PowerUpKind.BonusPoints, ph.OwnerClientId, ph.transform.position);
                    Check(st.Points.Value - pts >= GameConfig.StashMin, $"Xal Kisəsi (+{st.Points.Value - pts})");
                    ph.PerkMask.Value = 1 << Perks.Armor;
                    Use(ph, FizzMachine.All.FirstOrDefault(f => f.Location == ws.FizzLocation.Value));
                    Check(ws.Fizz.Value == FizzPhase.Spinning && ws.FizzPerk.Value >= 0, $"Bəxt Maşını fırlanır ({ws.Fizz.Value})");
                    Next(76);
                    break;
                }
                case 76 when dt > GameConfig.FizzSpinTime + 0.7:
                {
                    int perk = ws.FizzPerk.Value;
                    Check(ws.Fizz.Value == FizzPhase.Result, "Bəxt Maşını içki verdi");
                    Use(ph, FizzMachine.All.FirstOrDefault(f => f.Location == ws.FizzLocation.Value));
                    Check(perk >= 0 && Perks.Has(ph.PerkMask.Value, perk), $"Təsadüfi içki götürüldü ({Perks.Name(perk)})");
                    Next(80);
                    break;
                }

                // ================================================= faza 5: qonaq düşmənlər
                case 80:
                {
                    var p = MapMarkers.RoutePoint(0.12f);
                    if (UnityEngine.AI.NavMesh.SamplePosition(p, out var h, 4f, UnityEngine.AI.NavMesh.AllAreas)) p = h.position;
                    TeleportLocal(ph, p + Vector3.up * 0.1f);
                    KillAll(ph.OwnerClientId, HitZone.Torso);
                    ph.StealthUntil.Value = 0; ph.BloodUntil.Value = 0;
                    _guest = gs.Spawner.SpawnGuest(ZombieAI.SpecialHooker);
                    Check(_guest != null && _guest.IsElite && _guest.OutsideRound && _guest.Helmet.Value, "Dəmir Dalğıc doğuldu");
                    Next(81);
                    break;
                }
                case 81 when dt > 2.0:
                {
                    // açıq xətt üçün: Dalğıc marşrut boyu oyunçudan 7-9 m aralı qoyulur, hücum dərhal hazırdır
                    if (_guest == null || _guest.IsDead) { Check(false, "Dalğıc itdi"); Next(84); break; }
                    if (_sub == 0)
                    {
                        var a = MapMarkers.RoutePoint(0.12f); var dir = MapMarkers.RoutePoint(0.14f) - a; dir.y = 0; dir.Normalize();
                        _guest.ServerRelocate(ph.transform.position + dir * 7f, null);
                        _guest.ServerMakeSpecial(ZombieAI.SpecialHooker);
                        typeof(ZombieAI).GetField("_hookReady", Priv)?.SetValue(_guest, 0f);
                        typeof(ZombieAI).GetField("_flameReady", Priv)?.SetValue(_guest, Time.time + 60f);
                        _hooked = false; _sub = 1; _mark = T; break;
                    }
                    if (ZombieAI.HookerOf(ph.OwnerClientId) != null)
                    {
                        _hooked = true;
                        if (_sub == 1) { _from = _guest.transform.position - ph.transform.position; _sub = 2; _mark = T; break; }
                    }
                    if (_sub == 2 && dt > 0.35 || dt > 9)
                    {
                        Check(_hooked, "Qarmaq oyunçunu tutdu");
                        if (_hooked)
                        {
                            Combat.DamageZombie(_guest, 50f, ph.OwnerClientId, HitZone.Head, DamageKind.Bullet);
                            Check(ZombieAI.HookerOf(ph.OwnerClientId) == null, "Başa atəş qarmağı buraxdırdı");
                            var now = _guest.transform.position - ph.transform.position;
                            Debug.Log($"[BQ-TEST] Qarmaq: məsafə {_from.magnitude:0.0} -> {now.magnitude:0.0} m");
                        }
                        int hp = Mathf.RoundToInt(_guest.Health);
                        Combat.ServerNuke();
                        Check(!_guest.IsDead, $"Bomba Dalğıcı öldürmür (can {hp})");
                        Combat.DamageZombie(_guest, 1e9f, ph.OwnerClientId, HitZone.Torso, DamageKind.Explosive);
                        Check(_guest.IsDead, "Dalğıc öldürüldü");
                        Next(82);
                    }
                    break;
                }
                case 82 when dt > 0.5:
                {
                    if (_sub == 0)
                    {
                        _guest = gs.Spawner.SpawnGuest(ZombieAI.SpecialGhost);
                        _pts = st.Points.Value; _sub = 1; _mark = T - 0.4;
                        if (_guest == null) { Check(false, "Kabus doğulmadı"); Next(84); }
                        break;
                    }
                    var steal = typeof(ZombieAI).GetMethod("GhostTick", Priv);
                    typeof(ZombieAI).GetField("_target", Priv)?.SetValue(_guest, ph);
                    typeof(ZombieAI).GetField("_attackAt", Priv)?.SetValue(_guest, 0f);
                    steal?.Invoke(_guest, new object[] { 0.5f, 0f });
                    int lost = _pts - st.Points.Value;
                    Check(lost >= GameConfig.GhostStealMin, $"Kabus xal oğurladı ({lost})");
                    Combat.DamageZombie(_guest, 1e8f, ph.OwnerClientId, HitZone.Torso, DamageKind.Bullet, false);
                    Check(_guest.IsDead && st.Points.Value == _pts, $"Kabus öldü, xal qayıtdı ({st.Points.Value - _pts:+0;-0;0})");
                    Next(83);
                    break;
                }
                case 83 when dt > 0.5:
                {
                    gs.InstaKillUntil.Value = 0;                       // Dalğıcdan düşən təsadüfi Ani Ölüm nəticəni dəyişməsin
                    _guest = gs.Spawner.SpawnGuest(ZombieAI.SpecialVolt);
                    Check(_guest != null, "Cərəyan Adam doğuldu");
                    if (_guest != null)
                    {
                        float h0 = _guest.Health;
                        Combat.DamageZombie(_guest, 100f, ph.OwnerClientId, HitZone.Torso, DamageKind.Bullet);
                        Check(h0 - _guest.Health < 20f, $"Cərəyan Adam gülləyə davamlıdır (-{h0 - _guest.Health:0})");
                        _guest.ServerEmpHit(ph.OwnerClientId);
                        Check(_guest.IsDead, "EMP Cərəyan Adamı öldürdü");
                    }
                    Next(84);
                    break;
                }
                case 84 when dt > 0.3:
                    Check(gs.State.Value != GameState.MatchEnded, "Oyun davam edir");
                    Next(85);
                    break;

                // ================================================= faza 6: bank, silah şkafı, daimi üstünlüklər
                case 85:
                {
                    Check(st.ProfileOn.Value, "Daimi inkişaf adi oyunda işləyir");
                    st.Perma.Value = 0; st.Bank.Value = 3000; st.Points.Value = 5000;
                    var bank = Object.FindObjectsByType<BankTerminal>(FindObjectsSortMode.None);
                    var dep = bank.FirstOrDefault(b => !b.Withdraw); var wd = bank.FirstOrDefault(b => b.Withdraw);
                    Check(dep != null && wd != null, $"Bankomat var ({bank.Length})");
                    if (dep != null && wd != null)
                    {
                        Debug.Log("[BQ-TEST] Bank: " + dep.Prompt(InteractContext.For(ph)) + " | " + wd.Prompt(InteractContext.For(ph)));
                        Use(ph, dep); Use(ph, dep);
                        Check(st.Bank.Value == 5000 && st.Points.Value == 3000 && Profile.Bank == 5000, $"Banka yatırıldı ({st.Bank.Value}, xal {st.Points.Value}, telefonda {Profile.Bank})");
                        Use(ph, wd);
                        Check(st.Bank.Value == 4000 && st.Points.Value == 3900, $"Bankdan çıxarıldı ({st.Bank.Value}, xal {st.Points.Value})");
                    }
                    var lock1 = Object.FindFirstObjectByType<WeaponLocker>();
                    Check(lock1 != null, "Silah şkafı var");
                    st.Locker.Value = 0;
                    weap.ResetLoadoutRpc(Weapons.StartPistol, false);
                    weap.GrantWeaponRpc(Weapons.Simsek, true);
                    if (lock1 != null)
                    {
                        Use(ph, lock1);
                        Check(!weap.HasWeapon(Weapons.Simsek) && Profile.LockerId(st.Locker.Value) == Weapons.Simsek && Profile.Locker == st.Locker.Value, $"Silah şkafa qoyuldu ({st.Locker.Value})");
                        Use(ph, lock1);
                        Check(weap.HasWeapon(Weapons.Simsek) && weap.IsUpgraded(Weapons.Simsek) && st.Locker.Value == 0, "Silah şkafdan gücləndirilmiş qayıtdı");
                    }
                    ph.PerkMask.Value = 0; ph.ServerRefreshMaxHp(true);
                    st.PermaStep(PermaPerks.Armor, PermaPerks.Goal(PermaPerks.Armor));
                    Check(st.HasPerma(PermaPerks.Armor) && Mathf.Approximately(ph.MaxHp.Value, GameConfig.PlayerBaseHp + GameConfig.PermaArmorHp) && PermaPerks.Has(Profile.Perma, PermaPerks.Armor), $"Canlı Zireh açıldı (can {ph.MaxHp.Value})");
                    st.PermaRoundStart(GameConfig.PermaArmorMaxRound);
                    Check(!st.HasPerma(PermaPerks.Armor) && Mathf.Approximately(ph.MaxHp.Value, GameConfig.PlayerBaseHp), "Canlı Zireh 15-ci raundda itdi");
                    st.Perma.Value |= 1 << PermaPerks.HalfOff;
                    gs.ApplyPowerUp(PowerUpKind.DoublePoints, ph.OwnerClientId, ph.transform.position);
                    int p0 = st.Points.Value; st.TrySpend(1000);
                    Check(p0 - st.Points.Value == 500, $"Yarı Qiymət işləyir (-{p0 - st.Points.Value})");
                    st.Perma.Value = 1 << PermaPerks.Marksman; st.PermaRoundEnd(false); st.PermaRoundEnd(false);
                    Check(!st.HasPerma(PermaPerks.Marksman), "Nişançı başsız raunddan sonra itdi");
                    Check(Profile.RankOf(0, 0) == 0 && Profile.RankOf(2600, 16) == 2 && Profile.RankOf(99999, 9) == 0, "Rütbə hesablanır");
                    st.Perma.Value = 0; st.Bank.Value = 0;
                    Next(90);
                    break;
                }

                // ================================================= faza 7: avadanlıq
                case 90:
                {
                    var parts = Object.FindObjectsByType<GadgetPart>(FindObjectsSortMode.None);
                    var benches = Object.FindObjectsByType<Workbench>(FindObjectsSortMode.None);
                    Check(parts.Length == 12 && benches.Length == 4, $"Avadanlıq hissələri və dəzgahlar ({parts.Length}, {benches.Length})");
                    int far = 0;
                    foreach (var p in parts) if (!UnityEngine.AI.NavMesh.SamplePosition(p.transform.position, out _, 1.6f, UnityEngine.AI.NavMesh.AllAreas)) { far++; Debug.Log($"[BQ-TEST] çatılmaz hissə: {p.name} {p.transform.position}"); }
                    Check(far == 0, $"Hissələrin hamısına çatmaq olur (çatılmaz: {far})");
                    foreach (var p in parts) Use(ph, p);
                    Check(ws.PartMask.Value == (1 << 12) - 1, $"12 hissə toplandı ({ws.PartMask.Value:X})");
                    foreach (var b in benches) Use(ph, b);
                    for (int i = 1; i <= Gadgets.Count; i++) Check(ws.GadgetBuilt((Gadget)i), $"{Gadgets.Name((Gadget)i)} yığıldı");
                    var gad = ph.GetComponent<PlayerGadget>();
                    Check(gad != null, "Oyunçuda avadanlıq yuvası var");
                    if (gad == null) { Next(98); break; }
                    // qalxan: arxadan gələn zərbə udulur, öndən gələn yox; qaldırılanda əksinə
                    Use(ph, benches.FirstOrDefault(b => b.Kind == Gadget.Shield));
                    Check(gad.HeldKind == Gadget.Shield, "Qalxan götürüldü");
                    ph.StealthUntil.Value = 0; ph.ServerRefreshMaxHp(true);
                    var tr = ph.transform; float hp = ph.Hp.Value;
                    ph.ServerDamage(20f, true, tr.position - tr.forward * 1.2f);
                    Check(Mathf.Approximately(ph.Hp.Value, hp) && gad.Charge.Value < 1f, $"Qalxan arxanı qoruyur (ömür {gad.Charge.Value:0.000})");
                    ph.ServerDamage(20f, true, tr.position + tr.forward * 1.2f);
                    Check(ph.Hp.Value < hp, "Qalxan arxada olanda ön açıqdır");
                    ph.ServerRefreshMaxHp(true); gad.Raised.Value = true;
                    ph.ServerDamage(20f, true, tr.position + tr.forward * 1.2f);
                    Check(Mathf.Approximately(ph.Hp.Value, ph.MaxHp.Value), "Qaldırılmış qalxan önü qoruyur");
                    gad.Raised.Value = false;
                    // platforma: qoy, geri götür, yenə qoy
                    Use(ph, benches.FirstOrDefault(b => b.Kind == Gadget.Launcher));
                    var a = MapMarkers.RoutePoint(0.12f);
                    if (UnityEngine.AI.NavMesh.SamplePosition(a, out var h, 4f, UnityEngine.AI.NavMesh.AllAreas)) a = h.position;
                    TeleportLocal(ph, a + Vector3.up * 0.1f);
                    _pad = gad.ServerPlace();
                    Check(_pad != null && gad.HeldKind == Gadget.None, "Platforma qoyuldu");
                    ph.ServerHide(30);
                    Next(91);
                    break;
                }
                case 91 when dt > 0.4:
                {
                    var gad = ph.GetComponent<PlayerGadget>();
                    if (_sub == 0)
                    {
                        Check(PlacedGadget.NearOwn(ph.OwnerClientId, ph.transform.position) == _pad, "Öz avadanlığı yaxında tanınır");
                        gs.Spawner.StartRound(gs.Round.Value, 12, false);              // platforma və turel üçün təzə zombilər (bir dəfə)
                        _sub = 2; _mark = T; break;
                    }
                    if (_sub == 2)
                    {
                        _guest = AnyZombie();
                        if (_guest == null) { if (dt > 25) { Check(false, "Platforma üçün zombi doğulmadı"); Next(92); } break; }
                        _guest.ServerRelocate(_pad.transform.position, null);
                        _sub = 1; _mark = T; break;
                    }
                    if (!_guest.IsDead && dt < 5) { if (Vector3.Distance(_guest.transform.position, _pad.transform.position) > 1.5f) _guest.ServerRelocate(_pad.transform.position, null); break; }
                    Check(_guest.IsDead, "Platforma zombini atdı");
                    if (_pad != null) { Check(_pad.ChargeNow < 1f, $"Platformanın ömrü azaldı ({_pad.ChargeNow:0.00})"); _pad.NetworkObject.Despawn(true); }
                    Next(92);
                    break;
                }
                case 92 when dt > 0.4:
                {
                    var gad = ph.GetComponent<PlayerGadget>();
                    if (_sub == 0)
                    {
                        // turbin: cərəyansız yerdə turel işləyir
                        gad.ServerGive(Gadget.Turbine); var tb = gad.ServerPlace();
                        Check(tb != null && WorldState.TurbineNear(ph.transform.position), "Turbin cərəyan verir");
                        gad.ServerGive(Gadget.Turret); _pad = gad.ServerPlace();
                        Check(_pad != null && ws.PowerAt(_pad.transform.position), "Turel qoyuldu və cərəyanı var");
                        _sub = 2; _mark = T; break;
                    }
                    if (_sub == 2)
                    {
                        _guest = AnyZombie(); _hpWas = _guest != null ? _guest.Health : 0f;
                        if (_pad == null) { Next(93); break; }
                        if (_guest == null) { if (dt > 25) { Check(false, "Turel üçün zombi doğulmadı"); Next(93); } break; }
                        _guest.ServerRelocate(_pad.transform.position + _pad.transform.forward * 4f, null);
                        _sub = 1; _mark = T; break;
                    }
                    if (dt < 3 && !_guest.IsDead && _guest.Health >= _hpWas) break;
                    Check(_guest.IsDead || _guest.Health < _hpWas || _pad.ChargeNow < 1f, $"Turel atəş açdı (ömür {_pad.ChargeNow:0.000})");
                    ws.ServerEmp(ph.transform.position);
                    Check(PlacedGadget.Active.Count(g => g != null && g.IsSpawned) == 0, "EMP avadanlığı dağıtdı");
                    ws.ServerEndEmp();
                    Next(93);
                    break;
                }
                case 93 when dt > 0.3:
                    Check(gs.State.Value != GameState.MatchEnded, "Avadanlıqdan sonra oyun davam edir");
                    _doors = ws.DoorMask.Value; ws.DoorMask.Value = 0;            // qapılar bağlı: NavMesh kəsikləri qayıdır
                    ph.ServerHide(60);
                    Next(94);
                    break;

                // ================================================= xəritə: əlçatanlıq (qapılar bağlı / açıq), dairəvi yollar
                case 94 when dt > 2.0:
                {
                    var sp = MapMarkers.First("PlayerSpawn_1").position;
                    var bad = Interactable.All.Where(i => !(i is BarricadeWindow) && !(i is DoorBuy) && i.isActiveAndEnabled && MapMarkers.ZoneOf(i.transform.position) == 1 && !Reach(sp, i.transform.position + i.transform.forward * 0.9f)).Select(i => i.name).ToArray();
                    int all = Interactable.All.Count(i => !(i is BarricadeWindow) && !(i is DoorBuy) && i.isActiveAndEnabled && MapMarkers.ZoneOf(i.transform.position) == 1);
                    Check(bad.Length == 0, $"1-ci zonada {all} obyektin hamısına qapısız çatmaq olur" + (bad.Length > 0 ? " - çatılmır: " + string.Join(", ", bad) : ""));
                    var d0 = DoorBuy.All.FirstOrDefault(d => d.Index == 0);
                    bool canBuy = false; Vector3 at = Vector3.zero;
                    if (d0 != null && d0.Blocker != null)
                        foreach (Transform piece in d0.Blocker.transform)
                            for (int a = 0; a < 8 && !canBuy; a++)
                            {
                                var q = piece.position + Quaternion.Euler(0, a * 45f, 0) * Vector3.forward * 1.6f;
                                if (UnityEngine.AI.NavMesh.SamplePosition(q, out var h, 0.6f, UnityEngine.AI.NavMesh.AllAreas) && Reach(sp, h.position)) { canBuy = true; at = h.position; }
                            }
                    Check(canBuy, "Birinci pullu keçidə başlanğıcdan çatmaq olur");
                    if (canBuy)
                    {
                        TeleportLocal(ph, at + Vector3.up * 0.1f); Physics.SyncTransforms();
                        st.Points.Value = 20000; gs.HandleInteract(ph.OwnerClientId, d0.Id);
                        Check(ws.DoorOpen(0), $"Birinci keçid yanında durub açılır (mərkəzdən {Vector3.Distance(at, d0.transform.position):0} m)");
                    }
                    ws.DoorMask.Value = ulong.MaxValue;
                    Next(95);
                    break;
                }
                case 95 when dt > 2.0:
                {
                    var sp = MapMarkers.First("PlayerSpawn_1").position;
                    var bad = Interactable.All.Where(i => !(i is DoorBuy) && !(i is BarricadeWindow) && i.isActiveAndEnabled && !Reach(sp, i.transform.position + i.transform.forward * 0.9f)).Select(i => i.name).ToArray();
                    foreach (var i in Interactable.All.Where(i => bad.Contains(i.name))) Debug.Log($"[BQ-TEST] {i.name}: {i.transform.position}, ön {i.transform.forward}, yaxın: " + string.Join(", ", Interactable.All.Where(o => o != i).OrderBy(o => (o.transform.position - i.transform.position).sqrMagnitude).Take(3).Select(o => $"{o.name} {Vector3.Distance(o.transform.position, i.transform.position):0.0} m")));
                    Check(bad.Length == 0, "Qapılar açıq: bütün obyektlərə çatmaq olur" + (bad.Length > 0 ? " - çatılmır: " + string.Join(", ", bad) : ""));
                    OpenPassages(); HeatRules();
                    for (int k = 0; k < MapMarkers.Loops.Count; k++)
                    {
                        var pts = MapMarkers.Loops[k].pts; float straight = 0f, walk = 0f; int broken = 0;
                        for (int i = 1; i < pts.Count; i++)
                        {
                            straight += Vector3.Distance(pts[i - 1], pts[i]);
                            float w = WalkLen(pts[i - 1], pts[i]); if (w < 0f) broken++; else walk += w;
                        }
                        Check(broken == 0 && walk < straight * 1.7f, $"Dairəvi yol {k}: {straight:0} m, yeriməklə {walk:0} m, qırıq parça {broken}");
                    }
                    Debug.Log($"[BQ-TEST] Zonalar: qapı {DoorBuy.All.Count}, dairəvi yol {MapMarkers.Loops.Count}, pəncərə zonaları {string.Join(",", BarricadeWindow.All.Select(w => w.Zone))}");
                    ws.DoorMask.Value = _doors | 1UL;
                    Next(200);
                    break;
                }

                case 98:
                    ph.StealthUntil.Value = 0; ph.BloodUntil.Value = 0;
                    ph.PerkMask.Value = 1 << Perks.Revive; ph.MaxHp.Value = GameConfig.PlayerBaseHp;
                    ws.ServerSetRitualEnd(nm.ServerTime.Time + 0.5);
                    _step = 30; _mark = T;
                    break;
            }
        }
    }
}
