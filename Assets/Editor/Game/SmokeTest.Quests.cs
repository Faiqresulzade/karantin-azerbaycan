// Karantin Azərbaycan - tüstü testinin üçüncü hissəsi: tapşırıqla açılan Təbərzin, yanğın tələsi, dörd məşəl, Zaman Bombası,
// Easter egg-in ikinci yolu, yerə sancılmış qalxan, "Asan" çətinlik və yeni daimi üstünlüklər. Addım 200-dən başlayır, 98-ə qayıdır.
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
        static ZombieAI[] _row; static ulong _doorsWas; static int _roundWas, _bonusWas, _perksWas; static Vector3 _posWas; static float _leftWas; static PlacedGadget _plant;

        /// <summary>Marşrutda düz yerə qoyur və yol boyu baxdırır; istiqaməti qaytarır.</summary>
        static Vector3 StandOnRoute(PlayerHealth ph, float f)
        {
            var p = MapMarkers.PathPoint(f); var dir = MapMarkers.PathPoint(f + 0.03f) - p; dir.y = 0f; dir.Normalize();
            if (UnityEngine.AI.NavMesh.SamplePosition(p, out var h, 4f, UnityEngine.AI.NavMesh.AllAreas)) p = h.position;
            TeleportLocal(ph, p + Vector3.up * 0.1f); FaceDir(ph, dir); Physics.SyncTransforms();
            return dir;
        }

        static void TickQuests(PlayerHealth ph, PlayerStats st, WeaponSystem weap, GameStateManager gs, WorldState ws, NetworkManager nm, double dt)
        {
            switch (_step)
            {
                // ================================================= Təbərzin
                case 200:
                {
                    ws.DoorMask.Value = ulong.MaxValue;
                    ph.ServerHide(120); st.Points.Value = 20000;
                    var stand = Object.FindFirstObjectByType<AxeStand>();
                    Check(LionHead.All.Count == 3 && ws.HeadFed.Count == 3 && stand != null, $"Daş şirlər ({LionHead.All.Count}) və Təbərzinin yeri");
                    Check(QuestTorch.All.Count == 4 && EggRitual.Of(2) != null && ElectricTrap.All.Count == 3 && ElectricTrap.All[2].Fire, $"Məşəllər ({QuestTorch.All.Count}), ikinci yol, yanğın tələsi ({ElectricTrap.All.Count})");
                    Check(Object.FindObjectsByType<HiddenNar>(FindObjectsSortMode.None).Length == 3, "Gizli narlar var");
                    if (stand == null) { Next(205); break; }
                    Debug.Log("[BQ-TEST] Təbərzin təklifi: " + stand.Prompt(InteractContext.For(ph)));
                    for (int i = 0; i < ws.HeadFed.Count; i++) ws.HeadFed[i] = 0;
                    Use(ph, stand);
                    Check(!weap.HasAxe.Value && !ws.AxeReady, "Ac şirlərlə Təbərzin verilmir");
                    foreach (var h in LionHead.All) for (int i = 0; i < GameConfig.HeadMeals; i++) ws.ServerZombieDied(h.transform.position + h.transform.forward);
                    Check(ws.AxeReady, $"Şirlər doydu ({ws.HeadsFull}/3)");
                    Use(ph, stand);
                    Next(201);
                    break;
                }
                case 201 when dt > 0.5:
                {
                    if (_sub == 0)
                    {
                        Check(weap.HasAxe.Value && weap.AxeUsable, "Təbərzin götürüldü");
                        gs.Spawner.StartRound(gs.Round.Value, 14, false);
                        _sub = 1; _mark = T; break;
                    }
                    // üç təzə zombi oyunçunun qarşısında, aralarında bonus
                    var fresh = ZombieAI.Active.Where(z => z != null && !z.IsDead && !z.IsElite && !z.IsGuest && z.Special.Value == 0).Take(3).ToArray();
                    if (fresh.Length < 3) { if (dt > 30) { Check(false, $"Təbərzin üçün zombi çatmır ({fresh.Length})"); Next(203); } break; }
                    var dir = StandOnRoute(ph, 0.12f);
                    _row = fresh;
                    for (int i = 0; i < 3; i++) _row[i].ServerRelocate(ph.transform.position + dir * (3.5f + 2.5f * i), null);
                    gs.DoublePointsUntil.Value = 0;
                    gs.SpawnPickup(PickupType.PowerUp, PowerUpKind.DoublePoints, ph.transform.position + dir * 5f, ulong.MaxValue);
                    _pts = weap.HasAxe.Value ? 1 : 0;
                    var t = weap.ServerThrowAxe(ph.transform.position + Vector3.up * 1.5f, dir, 2);
                    Check(t != null && Throwable.AxeOf(ph.OwnerClientId) == t, "Təbərzin atıldı");
                    Check(weap.ServerThrowAxe(ph.transform.position + Vector3.up * 1.5f, dir, 2) == null, "Balta havadadırsa ikincisi atılmır");
                    Next(202);
                    break;
                }
                case 202 when Throwable.AxeOf(ph.OwnerClientId) == null || dt > 12:
                    Check(Throwable.AxeOf(ph.OwnerClientId) == null, $"Təbərzin geri qayıtdı ({dt:0.0} s)");
                    Check(_row.Count(z => z == null || z.IsDead) >= 2, $"Təbərzin zombiləri kəsdi ({_row.Count(z => z == null || z.IsDead)}/3)");
                    Check(gs.DoublePointsActive, "Təbərzin yolundakı bonusu gətirdi");
                    gs.DoublePointsUntil.Value = 0;
                    Next(203);
                    break;

                // ================================================= yanğın tələsi
                case 203 when dt > 0.3:
                {
                    var trap = ElectricTrap.All[2];
                    if (_sub == 0)
                    {
                        st.Points.Value = 20000;
                        Use(ph, trap);
                        Check(ws.TrapActive(2) && 20000 - st.Points.Value == GameConfig.FireTrapCost, $"Yanğın tələsi cərəyansız işə düşdü (-{20000 - st.Points.Value})");
                        StandOnRoute(ph, 0.05f);
                        _sub = 1; _mark = T; break;
                    }
                    _guest = AnyZombie();
                    if (_guest == null) { if (dt > 25) { Check(false, "Yanğın tələsi üçün zombi yoxdur"); Next(205); } break; }
                    ws.TrapEnd[2] = nm.ServerTime.Time + 15;
                    _guest.ServerRelocate(trap.ZoneCenter - Vector3.up * 1.0f, null); _pts = st.Points.Value;
                    Next(204);
                    break;
                }
                case 204 when _guest == null || _guest.IsDead || dt > 6:
                    Check(_guest == null || _guest.IsDead, $"Zombi alışıb öldü ({dt:0.0} s)");
                    Check(dt > 0.8, "Dərhal yox, yanandan sonra öldü");
                    ws.TrapEnd[2] = 0;
                    Next(205);
                    break;

                // ================================================= dörd məşəl
                case 205 when dt > 0.3:
                {
                    int w = Maps.Current.WonderWeapon;
                    if (_sub == 0) { weap.GrantWeaponRpc(w, false); _sub = 1; _mark = T; break; }
                    var order = Enumerable.Range(0, 4).OrderBy(i => ws.TorchOrder(i)).ToArray();
                    Check(order.Select(i => ws.TorchOrder(i)).SequenceEqual(new[] { 0, 1, 2, 3 }), "Məşəllərin sırası düzgündür: " + string.Join("", Enumerable.Range(0, 4).Select(i => ws.TorchOrder(i) + 1)));
                    if (QuestTorch.All.Count == 4)
                    {
                        ws.ServerTorchHit(QuestTorch.All[order[0]].FlamePoint, w, ph);
                        Check(ws.TorchLit(order[0]), "Birinci məşəl yandı");
                        ws.ServerTorchHit(QuestTorch.All[order[2]].FlamePoint, w, ph);
                        Check(ws.TorchMask.Value == 0, "Səhv ardıcıllıq məşəlləri söndürdü");
                        ws.ServerTorchHit(QuestTorch.All[order[0]].FlamePoint, Weapons.Ko9, ph);
                        Check(ws.TorchMask.Value == 0, "Adi silah məşəli yandırmır");
                        foreach (int i in order) ws.ServerTorchHit(QuestTorch.All[i].FlamePoint, w, ph);
                        Check(ws.TorchesDone, "Dörd məşəl yandı");
                    }
                    Next(206);
                    break;
                }
                case 206 when dt > 0.6:
                    Check(weap.IsUpgraded(Maps.Current.WonderWeapon), "Möcüzə silah pulsuz gücləndi");
                    // gizli narlar
                    for (int i = 0; i < 3; i++) Use(ph, Interactable.All.OfType<HiddenNar>().FirstOrDefault(n => n.Index == i));
                    Check(ws.NarMask.Value == 7, $"Üç nar tapıldı ({ws.NarMask.Value})");
                    Next(207);
                    break;

                // ================================================= Zaman Bombası
                case 207 when dt > 0.4:
                {
                    if (_sub == 0)
                    {
                        ws.RitualEnd.Value = 0; ws.RitualPath.Value = 0;              // sınaqda ritual gedirdi: surət yalnız ritualsız çıxır
                        weap.ResetLoadoutRpc(Weapons.StartPistol, true);
                        weap.GrantWeaponRpc(Weapons.Simsek, true);
                        weap.GrantTacticalKindRpc(1, 2);
                        ph.PerkMask.Value = (1 << Perks.Armor) | (1 << Perks.Speed);
                        st.Points.Value = 7770;
                        ws.DoorMask.Value = 1; StandOnRoute(ph, 0.14f);
                        _sub = 1; _mark = T; break;
                    }
                    if (gs.State.Value == GameState.WaitingForPlayers || gs.State.Value == GameState.MatchEnded) { Check(false, "Bomba üçün oyun vəziyyəti: " + gs.State.Value); Next(212); break; }
                    _posWas = ph.transform.position; _doorsWas = ws.DoorMask.Value; _perksWas = ph.PerkMask.Value;
                    Check(!gs.BombFree, "Bomba oyunçudadırsa sandıqdan çıxmır");
                    Check(weap.ServerUseTimeBomb() && gs.BombPlaced, $"Zaman Bombası qoyuldu (raund {gs.BombRound.Value})");
                    _roundWas = gs.BombRound.Value;
                    // sonrakı dəyişikliklər geri qayıtmalıdır
                    st.Points.Value = 30; ph.PerkMask.Value = 0; ws.DoorMask.Value = ulong.MaxValue; st.Kills.Value += 5; _pts = st.Kills.Value;
                    weap.GrantWeaponRpc(Weapons.Olimp, false);
                    StandOnRoute(ph, 0.30f);
                    Next(208);
                    break;
                }
                case 208 when dt > 1.0:
                    Check(weap.HasWeapon(Weapons.Olimp) && weap.Tactical.Value == 1, "Bombadan sonra yeni silah alındı");
                    Check(weap.ServerUseTimeBomb(), "Zaman Bombası işə düşdü");
                    Check(!gs.BombPlaced && gs.State.Value == GameState.RoundBreak, $"Raund arası başladı ({gs.State.Value})");
                    Check(st.Points.Value == 7770 && ph.PerkMask.Value == _perksWas && ws.DoorMask.Value == _doorsWas, $"Xal, içkilər və qapılar qayıtdı ({st.Points.Value}, {ph.PerkMask.Value:X}, {ws.DoorMask.Value:X})");
                    Check(st.Kills.Value == _pts, "Öldürmə sayı geri qayıtmır");
                    Check(ZombieAI.Active.Count(z => z != null && z.IsSpawned) == 0 && Throwable.All.Count == 0, "Zombilər və atılan əşyalar silindi");
                    Next(209);
                    break;
                case 209 when dt > 0.8:
                    if (_sub == 0)
                    {
                        Check(!weap.HasWeapon(Weapons.Olimp) && weap.IsUpgraded(Weapons.Simsek) && weap.Tactical.Value == 0, $"Silahlar qayıtdı, bomba xərcləndi (taktiki {weap.Tactical.Value})");
                        Check(Vector3.Distance(ph.transform.position, _posWas) < 3f, $"Mövqe qayıtdı ({Vector3.Distance(ph.transform.position, _posWas):0.0} m)");
                        gs.ApplyPowerUp(PowerUpKind.MaxAmmo, ph.OwnerClientId, ph.transform.position);
                        _sub = 1; break;
                    }
                    if (gs.State.Value != GameState.RoundActive && dt < 12) break;
                    Check(gs.State.Value == GameState.RoundActive && gs.Round.Value == _roundWas, $"Raund yenidən başladı ({gs.Round.Value}, gözlənən {_roundWas})");
                    Check(weap.Tactical.Value == 1 && weap.TacticalKind.Value == 2, $"Tam Patron yeni bomba verdi ({weap.Tactical.Value})");
                    weap.Tactical.Value = 0;
                    Next(212);
                    break;

                // ================================================= ikinci yol: şəhəri qoru
                case 212 when dt > 0.3:
                {
                    ws.DoorMask.Value = ulong.MaxValue;
                    for (int i = 0; i < ws.SealState.Count; i++) ws.SealState[i] = (byte)SealPhase.Taken;
                    var h = EggRitual.Of(2);
                    if (h == null) { Next(214); break; }
                    Debug.Log("[BQ-TEST] İkinci yol: " + h.Prompt(InteractContext.For(ph)));
                    Use(ph, h);
                    Check(ws.RitualStarted && ws.RitualPath.Value == 2 && gs.EggStage.Value == 3, $"Müdafiə başladı (yol {ws.RitualPath.Value}, {ws.RitualLeft:0} s)");
                    Check(EggRitual.Of(1).Prompt(InteractContext.For(ph)) == "", "Bir yol seçiləndə o biri bağlanır");
                    TeleportLocal(ph, MapMarkers.RoutePoint(0.02f) + Vector3.up * 0.2f); _leftWas = ws.RitualLeft;
                    Next(213);
                    break;
                }
                case 213 when dt > 1.5:
                    if (_sub == 0)
                    {
                        Check(ws.RitualLeft > _leftWas - 0.6f, $"Uzaqda olanda vaxt getmir ({_leftWas:0.0} -> {ws.RitualLeft:0.0})");
                        var e = EggRitual.Of(2); TeleportLocal(ph, e.transform.position + e.transform.forward * 2f);
                        ws.ServerSetRitualEnd(nm.ServerTime.Time + 0.5);
                        _sub = 1; _mark = T; break;
                    }
                    Check(ws.DefendDone.Value && !ws.RitualStarted && gs.EggStage.Value == 5, $"Şəhər qorundu (mərhələ {gs.EggStage.Value})");
                    Check(Perks.CountOf(ph.PerkMask.Value) >= Perks.Count - 1, $"Bütün içkilər verildi ({Perks.CountOf(ph.PerkMask.Value)})");
                    Check(gs.State.Value == GameState.RoundActive || gs.State.Value == GameState.RoundBreak, $"Oyun davam edir ({gs.State.Value})");
                    Next(214);
                    break;

                // ================================================= sancılmış qalxan, çətinlik, üstünlüklər
                case 214 when dt > 0.3:
                {
                    if (_sub == 0)
                    {
                        ph.PerkMask.Value = 0; ph.ServerRefreshMaxHp(true); ph.StealthUntil.Value = 0;
                        StandOnRoute(ph, 0.12f);
                        var gad = ph.GetComponent<PlayerGadget>(); gad.ServerGive(Gadget.Shield);
                        _plant = gad.ServerPlace();
                        Check(_plant != null && gad.HeldKind == Gadget.None, "Qalxan yerə sancıldı");
                        if (_plant != null)
                        {
                            float hp = ph.Hp.Value, ch = _plant.ChargeNow;
                            ph.ServerDamage(20f, true, _plant.transform.position + _plant.transform.forward * 1.2f);
                            Check(Mathf.Approximately(ph.Hp.Value, hp) && _plant.ChargeNow < ch, $"Sancılmış qalxan zərbəni udur (ömür {_plant.ChargeNow:0.000})");
                            ph.ServerDamage(20f, true, ph.transform.position - ph.transform.forward * 1.2f);
                            Check(ph.Hp.Value < hp, "Arxadan gələn zərbə keçir");
                            _plant.NetworkObject.Despawn(true);
                        }
                        ph.ServerHide(60);
                        // Asan çətinlik
                        int rules0 = gs.RulesPacked.Value;
                        gs.RulesPacked.Value = new MatchRules { StartRound = 1, Magic = true, Easy = true }.Pack();
                        ph.ServerRefreshMaxHp(true);
                        Check(gs.Rules.Easy && !gs.Rules.IsDefault && Mathf.Approximately(ph.MaxHp.Value, GameConfig.PlayerBaseHp + GameConfig.EasyPlayerHp), $"Asan çətinlik: can {ph.MaxHp.Value}");
                        gs.RulesPacked.Value = rules0; ph.ServerRefreshMaxHp(true);
                        // daimi üstünlüklər
                        st.Perma.Value = 0;
                        st.PermaStep(PermaPerks.Sniper, PermaPerks.Goal(PermaPerks.Sniper)); st.PermaStep(PermaPerks.Pistolero, PermaPerks.Goal(PermaPerks.Pistolero));
                        Check(st.HasPerma(PermaPerks.Sniper) && st.HasPerma(PermaPerks.Pistolero), "Snayper və tapança üstünlükləri açılır");
                        st.PistolKillsThisRound = 0; st.PermaRoundEnd(false);
                        Check(!st.HasPerma(PermaPerks.Pistolero) && st.HasPerma(PermaPerks.Sniper), "Tapançasız raunddan sonra Tapançaçı itdi");
                        st.Perma.Value = 1 << PermaPerks.Builder; gs.DoublePointsUntil.Value = 0;
                        int p0 = st.Points.Value; gs.ApplyPowerUp(PowerUpKind.Carpenter, ph.OwnerClientId, ph.transform.position);
                        Check(st.Points.Value - p0 == GameConfig.CarpenterPoints * 2, $"Usta Dülgər: bonus 2 qat (+{st.Points.Value - p0})");
                        st.Perma.Value = 0;
                        for (int i = 0; i < PermaPerks.Count; i++) if (PermaPerks.Name(i).StartsWith("pp") || PermaPerks.How(i).Contains("{")) Check(false, "Mətn yoxdur: pp" + i);
                        _sub = 1; _mark = T; break;
                    }
                    // əsas testin sonu evakuasiyadır: birinci yol yenidən gedir
                    ws.DefendDone.Value = false; ws.RitualPath.Value = 1;
                    typeof(WorldState).GetField("_ritualFinished", Priv)?.SetValue(ws, false);
                    ws.RitualEnd.Value = nm.ServerTime.Time + 600;
                    Next(220);
                    break;
                }
            }
        }
    }
}
