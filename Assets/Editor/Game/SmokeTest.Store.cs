// Karantin Azərbaycan - Google Play ekran şəkilləri: xəritə Play rejimində açılır, oyunçu seçilmiş yerlərə qoyulur, əsl zombilər
// qarşısına düzülür və oyunçunun öz kamerası böyük ölçüdə çəkilir (Shots/store/*.jpg). Yazı və çərçivə sonra tools/store/shots.py ilə.
// CI: -executeMethod BakuQuarantine.EditorGame.SmokeTest.RunStoreShots (xvfb, -force-glcore), xəritə: BQ_STORE_MAP=may28
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using BakuQuarantine.World;
using BakuQuarantine.Zombies;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace BakuQuarantine.EditorGame
{
    public static partial class SmokeTest
    {
        sealed class StoreView
        {
            public string Name, Act = "";                     // Act: fire (atəş), boss, box, hud, fx (yoxlama: qan, toz, qığılcım, partlayış)
            public float Route, Pitch, Near = 3.2f, Far = 13f;
            public int Weapon, Zombies = 8;
            public bool Upgraded, Back;
        }

        static readonly StoreView[] StoreIcheri =
        {
            new StoreView { Name = "i1_street", Route = 0.21f, Weapon = Weapons.Xezer, Zombies = 9, Act = "fire" },
            new StoreView { Name = "i2_tower", Route = 0.80f, Weapon = Weapons.Bayil, Zombies = 9, Act = "fire", Pitch = -6f },
            new StoreView { Name = "i3_wonder", Route = 0.50f, Weapon = Weapons.Atesgah, Zombies = 8, Act = "fire", Near = 5f },
            new StoreView { Name = "i4_boss", Route = 0.86f, Weapon = Weapons.Abseron, Upgraded = true, Zombies = 4, Act = "boss", Near = 6f },
            new StoreView { Name = "i5_box", Weapon = Weapons.Ko9, Upgraded = true, Zombies = 0, Act = "box" },
            new StoreView { Name = "i6_hud", Route = 0.22f, Weapon = Weapons.Simsek, Zombies = 7, Act = "hud" },
            new StoreView { Name = "i7_gate", Route = 0.10f, Weapon = Weapons.Ko9, Upgraded = true, Zombies = 8, Act = "fire", Near = 4.5f },
            new StoreView { Name = "x_fx", Route = 0.34f, Weapon = Weapons.Ko9, Zombies = 0, Act = "fx" },          // mağaza üçün deyil
            new StoreView { Name = "x_rise", Route = 0.34f, Weapon = Weapons.Ko9, Zombies = 3, Act = "rise", Near = 4f, Far = 6.5f },   // yoxlama: yerdən çıxma və yeriş ardıcıllığı
        };

        static readonly StoreView[] StoreMay28 =
        {
            new StoreView { Name = "m1_square", Route = 0.45f, Weapon = Weapons.Xezer, Zombies = 10, Act = "fire" },
            new StoreView { Name = "m2_chain", Route = 0.19f, Weapon = Weapons.Pantoqraf, Zombies = 9, Act = "fire", Near = 4.5f },
            new StoreView { Name = "m3_boss", Route = 0.53f, Weapon = Weapons.Bayil, Zombies = 4, Act = "boss", Near = 6f },
            new StoreView { Name = "m4_hud", Route = 0.12f, Weapon = Weapons.Baki74, Zombies = 7, Act = "hud" },
            new StoreView { Name = "m5_metro", Route = 10.34f, Weapon = Weapons.Xezer, Upgraded = true, Zombies = 8, Act = "fire" },
            new StoreView { Name = "m6_platform", Route = 0.83f, Weapon = Weapons.Bayil, Zombies = 8, Act = "fire" },
        };

        const int StoreW = 2880, StoreH = 1620;
        static bool _store, _scenes; static float _riseT; static StoreView[] _views; static int _vi; static Canvas[] _hud;

        public static void RunStoreShots()
        {
            _batch = true; _quick = false; _store = true; _vi = 0; _scenes = System.Environment.GetEnvironmentVariable("BQ_STORE") == "2";
            bool may = System.Environment.GetEnvironmentVariable("BQ_STORE_MAP") == "may28";
            _views = may ? StoreMay28 : StoreIcheri; if (System.Environment.GetEnvironmentVariable("BQ_TOWN") == "1") _vi = _views.Length;      // sürətli yoxlama: yalnız canlandırma kadrları (lf_*)
            Directory.CreateDirectory("Shots/store");
            ShaderUtil.allowAsyncCompilation = false;
            GameInput.ForceTouch = true;                                     // HUD telefondakı kimi qurulsun
            Begin(may ? May28Scene : IcheriScene);
        }

        static void TickStore(PlayerHealth ph, PlayerStats st, WeaponSystem weap, GameStateManager gs, WorldState ws)
        {
            if (T > (_scenes ? 2580 : 1380)) { Finish("ekran şəkilləri: vaxt bitdi"); return; }
            if (ph == null || gs == null || ws == null || weap == null) return;
            var cam = ph.GetComponent<MobileFPSController>()?.Cam;
            if (cam == null) return;
            if (ph.IsAlive) ph.Hp.Value = ph.MaxHp.Value;
            if (_step >= 40) { TickScenes(ph, st, weap, gs, ws, cam); return; }
            if (_step >= 30) { TickLifeShots(ph, gs, ws, cam); return; }
            double dt = T - _mark;
            switch (_step)
            {
                case 0 when T > 6 && gs.State.Value == GameState.RoundActive:
                    GameSettings.Hints = false;
                    QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);     // Ultra
                    ws.DoorMask.Value = ulong.MaxValue; st.Points.Value = 8650;
                    for (int i = 0; i < ws.GenState.Count; i++) ws.GenState[i] = (byte)GenPhase.On;
                    _hud = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas).ToArray();
                    Next(1);
                    break;
                case 0 when T > 90: Finish("ekran şəkilləri: oyun başlamadı"); break;

                // hazırlıq: zombilər doğulur, oyunçu yerinə qoyulur
                case 1:
                {
                    if (_scenes) { Next(40); break; }
                    if (_vi >= _views.Length) { _lifeShots = false; Next(30); break; }
                    var v = _views[_vi];
                    GameInput.TouchFire = false;
                    foreach (var z in ZombieAI.Active.ToArray()) if (z != null && !z.IsDead) Combat.DamageZombie(z, 1e8f, ulong.MaxValue, HitZone.Torso, DamageKind.Nuke);
                    gs.Round.Value = 7 + _vi * 2;
                    weap.ResetLoadoutRpc(Weapons.StartPistol, true); weap.GrantWeaponRpc(v.Weapon, v.Upgraded); weap.RefillAllRpc();
                    if (v.Act == "box")
                    {
                        var box = MysteryBoxSpot.All.FirstOrDefault(s => s.Location == ws.BoxLocation.Value) ?? MysteryBoxSpot.All[0];
                        TeleportLocal(ph, box.transform.position + box.transform.forward * 2.3f + Vector3.up * 0.1f);
                        FaceDir(ph, -box.transform.forward); st.Points.Value = 8650;
                        gs.HandleInteract(ph.OwnerClientId, box.Id);
                    }
                    else
                    {
                        StandOnRoute(ph, v.Route);
                        if (v.Zombies > 0) gs.Spawner.StartRound(24, v.Zombies + 6, false);
                        if (v.Act == "boss") gs.Spawner.SpawnBoss(9);
                    }
                    Next(2);
                    break;
                }
                case 2 when ZombieAI.Active.Count(z => z != null && !z.IsDead && !z.IsBoss) >= _views[_vi].Zombies && dt > (_views[_vi].Act == "box" ? 4.6 : 3.0) || dt > 40:
                {
                    // zombilər qarşıda pilləli düzülür: yaxında 2-3, arxada qalanı; marşrutun istiqamətinə baxırlar
                    var v = _views[_vi]; int n = 0;
                    var fwd = ph.transform.forward; fwd.y = 0; fwd.Normalize(); var side = new Vector3(fwd.z, 0, -fwd.x);
                    var live = ZombieAI.Active.Where(z => z != null && !z.IsDead && !z.IsBoss).Take(v.Zombies).ToList();
                    float[] lanes = { -0.9f, 1.3f, 0.2f, -2.2f, 2.6f, -1.2f, 1.0f, -3.0f, 3.2f, 0f };
                    bool rise = v.Act == "rise"; ZombieAI.RiseScale = rise ? 1f : 0.39f; _riseT = Time.time;
                    foreach (var z in live)
                    {
                        if (rise) z.Gait.Value = ZombieGait.Walk;
                        float k = live.Count > 1 ? n / (float)(live.Count - 1) : 0f, d = Mathf.Lerp(v.Near, v.Far, k * k * 0.5f + k * 0.5f);
                        var p = ph.transform.position + fwd * d + side * (lanes[n % lanes.Length] * (0.6f + d * 0.09f));
                        if (Stand(p, ph.transform.position, 2.5f, out var at)) { z.Special.Value = 0; z.ServerRelocate(at, null); }     // tullanan zombi kadrda havada qalırdı
                        n++;
                    }
                    var boss = ZombieAI.Active.FirstOrDefault(z => z != null && z.IsBoss && !z.IsDead);
                    if (boss != null && Stand(ph.transform.position + fwd * 6.5f, ph.transform.position, 3f, out var bossAt)) boss.ServerRelocate(bossAt, null);
                    // batchmode-da kamera yalnız bizim kadrda çəkir: Unity "görünməyən" zombinin sümüklərini yeniləmir (gözlər köhnə yerdə qalırdı)
                    foreach (var z in ZombieAI.Active) if (z != null) foreach (var an in z.GetComponentsInChildren<Animator>()) an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    Debug.Log($"[BQ-SHOT] {v.Name}: zombi {live.Count}, boss {(boss != null ? "var" : "yox")}");
                    Next(3);
                    break;
                }
                case 3:
                {
                    var v = _views[_vi];
                    var ctl = ph.GetComponent<MobileFPSController>();
                    typeof(MobileFPSController).GetField("_pitch", Priv)?.SetValue(ctl, v.Pitch);
                    if (v.Act == "fire" || v.Act == "boss") GameInput.TouchFire = dt > 0.45;
                    if (v.Act == "fx" && _sub == 0 && dt < 0.5)
                    {
                        // effektlər yan-yana: qan, divar zərbəsi, toz, torpaq, arxada partlayış (üç kadr: başlanğıc, orta, son)
                        var o = cam.transform.position; var fw = cam.transform.forward; fw.y = 0; fw.Normalize(); var sd = new Vector3(fw.z, 0, -fw.x); float gy = ph.transform.position.y;
                        HitFx.Blood(o + fw * 2.6f - sd * 1.1f, -fw, 1f); HitFx.Blood(o + fw * 2.6f - sd * 0.4f, -fw, 2f);
                        HitFx.Impact(o + fw * 2.6f + sd * 0.35f, -fw); HitFx.Dust(o + fw * 2.6f + sd * 1.1f, Vector3.up, 0.6f);
                        var g = o + fw * 5f - sd * 2f; g.y = gy; HitFx.Dirt(g);
                        g = o + fw * 9f + sd * 1f; g.y = gy; Fx.Explosion(g, 4f, DamageKind.Explosive);
                        _mark = T - 0.5; break;
                    }
                    if (v.Act == "rise")
                    {
                        float[] at = { 0.4f, 0.9f, 1.4f, 1.9f, 2.5f, 3.2f, 4.2f, 4.7f, 5.2f, 5.7f };
                        if (_sub < at.Length) { if (Time.time - _riseT >= at[_sub]) { StoreGrab(cam, $"Shots/store/x_rise_{_sub}.jpg", false); Debug.Log($"[BQ-SHOT] x_rise_{_sub} {Time.time - _riseT:0.00} s"); _sub++; } break; }
                        _vi++; Next(1); break;
                    }
                    if (dt < 0.62) break;
                    string path = $"Shots/store/{v.Name}.jpg";
                    try { StoreGrab(cam, path, v.Act == "hud"); Debug.Log("[BQ-SHOT] " + path); }
                    catch (System.Exception e) { Debug.Log("[BQ-SHOT] çəkilmədi: " + e.Message); }
                    // eyni səhnədən ikinci kadr: atəş və hərəkət başqa anda
                    if (_sub++ < 2 && v.Act != "box") { _mark = T - 0.35; File.Copy(path, $"Shots/store/{v.Name}_{_sub}.jpg", true); break; }
                    GameInput.TouchFire = false; _vi++;
                    Next(1);
                    break;
                }
            }
        }

        /// <summary>Oyunçudan gedib çatmaq mümkün olan yer: piştaxta və ya maşın üstündəki NavMesh adacığı sayılmır (zombi havada görünürdü).</summary>
        static bool Stand(Vector3 p, Vector3 from, float r, out Vector3 at)
        {
            at = p; var path = new NavMeshPath();
            for (int i = 0; i < 6; i++)
            {
                var q = i == 0 ? p : p + Quaternion.Euler(0f, i * 72f, 0f) * Vector3.forward * 1.1f;
                if (!NavMesh.SamplePosition(q, out var h, r, NavMesh.AllAreas)) continue;
                if (!NavMesh.CalculatePath(from, h.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                at = h.position; return true;
            }
            return false;
        }

        /// <summary>Kadrda ağ döşəmə ləkəsi axtarışı: oyunçunun ətrafındakı işıqlar və döşəmə parçalarının lightmap / əks zondu.</summary>
        static void FloorDiag(Camera cam)
        {
            var p = cam.transform.position; var f = cam.transform.forward; f.y = 0; f.Normalize(); var s = new Vector3(f.z, 0, -f.x);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.gameObject.activeInHierarchy && (l.type == LightType.Directional || (l.transform.position - p).magnitude < l.range + 6f)))
                Debug.Log($"[BQ-DIAG] işıq {l.name} {l.type} {l.transform.position} güc {l.intensity:0.0} məsafə {l.range:0.0} baked={l.bakingOutput.isBaked}/{l.bakingOutput.lightmapBakeType} kanal {l.bakingOutput.occlusionMaskChannel}");
            foreach (var o in new[] { f * 2f, f * 4f, f * 6f, f * 2f - s * 1.2f, f * 4f + s * 1.5f, f * 6f + s * 1.5f })
                if (Physics.Raycast(p + o, Vector3.down, out var h, 6f, Layers.EnvMask, QueryTriggerInteraction.Ignore))
                    foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.bounds.Contains(h.point + Vector3.up * 0.01f) && r.bounds.size.y < 1.5f))
                    {
                        var rp = new List<UnityEngine.Rendering.ReflectionProbeBlendInfo>(); r.GetClosestReflectionProbes(rp);
                        Debug.Log($"[BQ-DIAG] döşəmə {r.name} mat {r.sharedMaterial?.name} lm {r.lightmapIndex} {r.lightmapScaleOffset} zond {string.Join(",", rp.Select(x => x.probe.name + ":" + x.weight.ToString("0.0") + ":" + (x.probe.texture ? x.probe.texture.name : "YOX")))}");
                    }
        }

        static void StoreGrab(Camera cam, string path, bool hud)
        {
            if (path.EndsWith("x_fx.jpg") || path.EndsWith("m1_square.jpg")) FloorDiag(cam);
            var rt = new RenderTexture(StoreW, StoreH, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            var on = new List<Canvas>();
            float aspect = cam.aspect; cam.targetTexture = rt; cam.aspect = StoreW / (float)StoreH;
            if (hud)
                foreach (var c in _hud)
                    if (c && c.enabled && (c.name == "HUD" || c.name == "TouchControls" || c.name == "TeamOverlay")) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = cam.nearClipPlane + 0.01f; on.Add(c); }
            Canvas.ForceUpdateCanvases();
            cam.Render(); cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(StoreW, StoreH, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, StoreW, StoreH), 0, 0); tex.Apply();
            RenderTexture.active = prev; cam.targetTexture = null; cam.aspect = aspect;
            foreach (var c in on) c.renderMode = RenderMode.ScreenSpaceOverlay;
            File.WriteAllBytes(path, tex.EncodeToJPG(93));
            Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
        }
    }
}
