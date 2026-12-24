// Karantin Azərbaycan - küçə əşyalarının şəbəkə vəziyyəti: sınmış küp / yeşik / şüşə / radio (StreetLife sıra nömrəsi ilə bit) və maşın siqnalı.
// Siqnal: güllə (hər ikinci-üçüncüdə) və ya partlayış işə salır, 9 saniyə çalır, 16 m-dəki zombilər maşına gedir. Hər maşın raundda bir dəfə.
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace BakuQuarantine.World
{
    public partial class WorldState
    {
        public readonly NetworkVariable<uint> BrokenProps = new NetworkVariable<uint>(0);
        public readonly NetworkVariable<double> AlarmEnd = new NetworkVariable<double>(0);
        public readonly NetworkVariable<sbyte> AlarmIndex = new NetworkVariable<sbyte>(-1);
        uint _carsDone; int _carsRound = -1; Vector3 _alarmAt;

        /// <summary>Siqnalı çalan maşın; yoxdursa -1.</summary>
        public int AlarmCar => IsSpawned && AlarmEnd.Value > Now ? AlarmIndex.Value : -1;

        public void BreakProp(int i) { if (i < 0 || i > 31 || (BrokenProps.Value & (1u << i)) != 0) return; if (IsServer) BrokenProps.Value |= 1u << i; else BreakPropRpc((byte)i); }
        public void HitCar(int i, bool blast) { if (IsServer) ServerAlarm(i, blast); else HitCarRpc((byte)i); }

        [Rpc(SendTo.Server)] void BreakPropRpc(byte i) { if (i < 32) BrokenProps.Value |= 1u << i; }
        [Rpc(SendTo.Server)] void HitCarRpc(byte i) => ServerAlarm(i, false);

        void ServerAlarm(int i, bool blast)
        {
            var life = StreetLife.Instance; var gs = GameStateManager.Instance; if (life == null || i < 0 || i >= life.CarCount || AlarmCar >= 0) return;
            int r = gs != null ? gs.Round.Value : 0; if (r != _carsRound) { _carsRound = r; _carsDone = 0; }
            if ((_carsDone & (1u << i)) != 0 || (!blast && Random.value > GameConfig.AlarmChance)) return;
            _carsDone |= 1u << i; _alarmAt = life.CarPos(i); if (NavMesh.SamplePosition(_alarmAt, out var h, 4f, NavMesh.AllAreas)) _alarmAt = h.position;
            AlarmIndex.Value = (sbyte)i; AlarmEnd.Value = Now + GameConfig.AlarmTime;
        }

        /// <summary>Server: zombi siqnala gedirmi (ZombieAI hədəf seçəndə).</summary>
        public bool AlarmLure(Vector3 from, out Vector3 at) { at = _alarmAt; return AlarmCar >= 0 && (from - at).sqrMagnitude < GameConfig.AlarmRadius * GameConfig.AlarmRadius; }
    }
}
