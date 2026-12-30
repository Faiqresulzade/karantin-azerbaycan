// Baku Quarantine - pullu qapı / dağıntı: xalla açılır, iki zonanı birləşdirir. Açılanda maneə yox olur.
using System.Collections.Generic;
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class DoorBuy : Interactable
    {
        public int Index;
        public int ZoneA = 1, ZoneB = 2;
        public GameObject Blocker;          // xəritədəki maneə (açılanda gizlənir)
        public string BlockerName;          // səhnədə adla tapılır (Blender markeri)

        public static List<DoorBuy> All => SceneRegistry.Get<DoorBuy>(d => d.Index);

        // klassik kimi: yazı dağıntının hansı hissəsinə yaxınlaşsan çıxır - məsafə maneənin ən yaxın kənarından ölçülür
        public override float Range => _hasBounds ? 2.2f : 3.4f;   // maneənin vizualı tapılmasa köhnə mərkəz məsafəsi
        // keçid bir neçə ayrı parçadan ibarət ola bilər - hər parça ayrıca ölçülür
        readonly List<Bounds> _parts = new List<Bounds>(); bool _hasBounds;

        public override float DistSq(Vector3 pos)
        {
            if (!_hasBounds) return base.DistSq(pos);
            float best = float.MaxValue; pos.y = 0f;
            for (int i = 0; i < _parts.Count; i++)
            {
                var q = _parts[i].ClosestPoint(new Vector3(pos.x, _parts[i].center.y, pos.z)); q.y = 0f;
                best = Mathf.Min(best, (q - pos).sqrMagnitude);
            }
            return best;
        }

        void Start()
        {
            foreach (Transform ch in transform) if (ch.name == "Visual") _visuals.Add(ch.gameObject);      // ad hər kadr oxunmasın (sətir yaradır)
            if (Blocker == null && !string.IsNullOrEmpty(BlockerName))
            {
                var t = MapMarkers.First(BlockerName);
                if (t != null && t.name == BlockerName) Blocker = t.gameObject;
            }
            if (Blocker != null)
                foreach (var r in Blocker.GetComponentsInChildren<Renderer>(true)) { _parts.Add(r.bounds); _hasBounds = true; }
        }

        public override string Prompt(InteractContext c)
        {
            var w = c.World;
            if (w == null || w.DoorOpen(Index)) return "";
            return Price(Loc.Get("open_door"), Cost);
        }

        public override bool ServerUse(InteractContext c)
        {
            var w = c.World;
            if (w == null || c.Stats == null || w.DoorOpen(Index)) return false;
            if (!c.Stats.TrySpend(Cost)) return false;
            if (!w.ServerOpenDoor(this)) { c.Stats.Refund(Cost); return false; }
            c.Stats.DoorsBought.Value++;
            c.Health.VoiceRpc("door");
            return true;
        }

        void Update()
        {
            var w = WorldState.Instance;
            bool open = w != null && w.DoorOpen(Index); if (w != null && _since == 0f) _since = Time.time;
            if (Blocker && Blocker.activeSelf == open)
            {
                Blocker.SetActive(!open);
                if (open && _since > 0f && Time.time - _since > 2f) for (int i = 0; i < _parts.Count && i < 3; i++) BakuQuarantine.Gameplay.HitFx.Collapse(_parts[i]);      // matça sonradan qoşulanda köhnə qapılar tozlanmasın
            }
            for (int i = 0; i < _visuals.Count; i++)
                if (_visuals[i] && _visuals[i].activeSelf == open) _visuals[i].SetActive(!open);
        }
        readonly List<GameObject> _visuals = new List<GameObject>(); float _since;
    }
}
