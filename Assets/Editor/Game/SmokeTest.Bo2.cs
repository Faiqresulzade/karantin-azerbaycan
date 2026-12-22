// Karantin Azərbaycan - tüstü testinin ikinci hissəsi: BO2 mexanikaları (faza-faza əlavə olunur). Addım 60-dan başlayır,
// bitəndə əsas testin 30-cu addımına (evakuasiya, yıxılma, oyun sonu) qayıdır. Oyunçu bütün bu müddətdə zombilərdən gizlədilir.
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
        static GameObject _wall; static Vector3 _from; static int _pts; static int _sub;

        static void Next(int s) { _step = s; _mark = T; _sub = 0; }

        static void FaceDir(PlayerHealth ph, Vector3 dir)
        {
            dir.y = 0f;
            var c = ph.GetComponent<MobileFPSController>();
            typeof(MobileFPSController).GetField("_yaw", Priv)?.SetValue(c, Quaternion.LookRotation(dir).eulerAngles.y);
            ph.transform.rotation = Quaternion.LookRotation(dir);
        }

        static ZombieAI AnyZombie() => ZombieAI.Active.FirstOrDefault(z => z != null && !z.IsDead && !z.IsBoss && z.Special.Value == 0);

        static void TickBo2(PlayerHealth ph, PlayerStats st, WeaponSystem weap, GameStateManager gs, WorldState ws, NetworkManager nm)
        {
            if (ph == null || gs == null || ws == null) { Finish("BO2 testi: obyektlər yoxdur"); return; }
            if (T > 560) { Finish("BO2 testi: vaxt bitdi, addım " + _step); return; }
            if (ph.IsAlive) { ph.Hp.Value = ph.MaxHp.Value; if (_step != 61) ph.ServerHide(3.0); }
            double dt = T - _mark;

            switch (_step)
            {
                // ================================================= faza 1: yarımçıq mexanikalar
                case 60:
                {
                    st.Points.Value = 90000;
                    ph.StealthUntil.Value = 0;
                    ph.PerkMask.Value = (1 << Perks.Vulture) | (1 << Perks.Deadshot);
                    ph.ServerAddPerk(Perks.Armor);
                    ph.ServerAddPerk(Perks.Cherry);
                    Check(!ph.IsStealthed, "Gizlənmə sönülüdür");
                    gs.SpawnPickup(PickupType.VultureGas, PowerUpKind.MaxAmmo, ph.transform.position, ulong.MaxValue);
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
                    var vv = Object.FindFirstObjectByType<BakuQuarantine.UI.VultureVision>();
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
                        Check(ph.MaxHp.Value > 200f, "Zireh İçkisi aktivdir");
                        ws.ServerEmp(pm.transform.position);
                        Check(ws.PerkEmped(Perks.Armor), "EMP içki maşınını söndürdü");
                        Check(!Perks.Has(ph.PerkMask.Value, Perks.Armor) && Perks.Has(ph.OwnedPerks, Perks.Armor) && ph.MaxHp.Value < 101f, $"EMP: Zireh effekti dayandı, içki qaldı (can {ph.MaxHp.Value})");
                        ws.ServerEndEmp();
                        Check(Perks.Has(ph.PerkMask.Value, Perks.Armor) && ph.MaxHp.Value > 200f, "EMP bitdi: Zireh qayıtdı");
                    }
                    Next(65);
                    break;
                }

                // ================================================= faza 2: maneədən aşmaq, oyun ayarları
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
                    Next(70);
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
                    Use(ph, Object.FindFirstObjectByType<PackAPunch>());
                    Check(ws.Pap.Value == PapPhase.Working && ws.PapAttach.Value != 0, $"Təkrar gücləndirmə başladı ({(Attachment)ws.PapAttach.Value})");
                    Check(_pts - st.Points.Value == GameConfig.RepackCost, $"Təkrar gücləndirmə qiyməti ({_pts - st.Points.Value})");
                    Next(72);
                    break;
                case 72 when dt > GameConfig.UpgradeTime + 0.8:
                    if (_sub == 0) { Use(ph, Object.FindFirstObjectByType<PackAPunch>()); _sub = 1; break; }
                    if (dt < GameConfig.UpgradeTime + 1.6) break;
                    Check(weap.IsUpgraded(Weapons.Xezer) && weap.AttachOf(Weapons.Xezer) != Attachment.None, $"Silaha əlavə taxıldı ({weap.AttachOf(Weapons.Xezer)})");
                    foreach (var d in Weapons.All) for (int i = 0; i < 4; i++) if (Attachments.Any(d) && Attachments.Pick(d, Attachments.For(d)[0]) == Attachments.For(d)[0]) Check(false, "Əlavə təkrarlandı: " + d.Key);
                    Next(98);
                    break;

                case 98:
                    ph.StealthUntil.Value = 0;
                    ph.PerkMask.Value = 1 << Perks.Revive; ph.MaxHp.Value = GameConfig.PlayerBaseHp;
                    ws.ServerSetRitualEnd(nm.ServerTime.Time + 0.5);
                    _step = 30; _mark = T;
                    break;
            }
        }
    }
}
