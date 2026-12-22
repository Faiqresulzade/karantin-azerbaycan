// Karantin Azərbaycan - Kərkəs Şərbəti görməsi (BO2 Vulture Aid): yaxındakı içki maşınları, divar silahları, sandıq və
// gücləndirici divar arxasından işarə ilə görünür. İşarələr hovuzdandır, siyahı saniyədə 4 dəfə yenilənir (kadrda sətir yaratmır).
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Player;
using BakuQuarantine.World;
using UnityEngine;
using UnityEngine.UI;

namespace BakuQuarantine.UI
{
    public class VultureVision : MonoBehaviour
    {
        sealed class Mark { public RectTransform Rt; public CanvasGroup Cg; public Image Icon; public Text Letter; public Interactable Target; public int Meters = -1; public Text Dist; }

        const int Max = 10;
        RectTransform _root;
        readonly List<Mark> _marks = new List<Mark>();
        readonly List<Interactable> _near = new List<Interactable>();
        float _nextScan;
        bool _on;
        public int Shown { get; private set; }

        public void Init(RectTransform canvasRoot)
        {
            _root = UiKit.Stretch(canvasRoot, "VultureVision");
            _root.SetAsFirstSibling();
        }

        static bool Relevant(Interactable it, WorldState w)
        {
            if (it == null || !it.isActiveAndEnabled) return false;
            if (it is PerkMachine || it is WallBuy || it is PackAPunch) return true;
            if (it is FizzMachine f) return w != null && w.FizzLocation.Value == f.Location;
            return it is MysteryBoxSpot b && w != null && w.BoxAt(b.Location);
        }

        void LateUpdate()
        {
            var me = PlayerHealth.Local;
            bool on = _root != null && me != null && me.IsAlive && Perks.Has(me.PerkMask.Value, Perks.Vulture);
            if (!on)
            {
                if (_on) { foreach (var m in _marks) if (m.Rt.gameObject.activeSelf) m.Rt.gameObject.SetActive(false); Shown = 0; }
                _on = false;
                return;
            }
            _on = true;
            var pos = me.transform.position;
            if (Time.time >= _nextScan) { _nextScan = Time.time + 0.25f; Scan(pos); }
            var cam = Camera.main;
            int n = 0;
            if (cam != null)
                for (int i = 0; i < _near.Count && n < Max; i++)
                {
                    var it = _near[i];
                    if (it == null) continue;
                    var wp = it.transform.position + Vector3.up * 1.5f;
                    var sp = cam.WorldToScreenPoint(wp);
                    if (sp.z < 0.5f || sp.x < 0 || sp.y < 0 || sp.x > Screen.width || sp.y > Screen.height) continue;
                    var m = n < _marks.Count ? _marks[n] : NewMark();
                    n++;
                    if (m.Target != it) Bind(m, it);
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, new Vector2(sp.x, sp.y), null, out var lp);
                    m.Rt.anchoredPosition = lp;
                    float d = Vector3.Distance(pos, it.transform.position);
                    // yaxında obyektin özü görünür - işarə sönür
                    m.Cg.alpha = Mathf.Clamp01((d - 2.5f) / 2f) * Mathf.Clamp01((GameConfig.VultureSightRange - d) / 4f) * 0.85f;
                    m.Rt.localScale = Vector3.one * Mathf.Lerp(1.05f, 0.6f, d / GameConfig.VultureSightRange);
                    int mt = Mathf.RoundToInt(d);
                    if (mt != m.Meters) { m.Meters = mt; m.Dist.text = mt + " m"; }
                    if (!m.Rt.gameObject.activeSelf) m.Rt.gameObject.SetActive(true);
                }
            for (int i = n; i < _marks.Count; i++) if (_marks[i].Rt.gameObject.activeSelf) _marks[i].Rt.gameObject.SetActive(false);
            Shown = n;
        }

        void Scan(Vector3 pos)
        {
            _near.Clear();
            var w = WorldState.Instance;
            float r2 = GameConfig.VultureSightRange * GameConfig.VultureSightRange;
            foreach (var it in Interactable.All)
                if (Relevant(it, w) && (it.transform.position - pos).sqrMagnitude < r2) _near.Add(it);
            _near.Sort((a, b) => (a.transform.position - pos).sqrMagnitude.CompareTo((b.transform.position - pos).sqrMagnitude));
        }

        Mark NewMark()
        {
            var rt = UiKit.At(_root, "V", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64, 64));
            var m = new Mark { Rt = rt, Cg = rt.gameObject.AddComponent<CanvasGroup>() };
            UiKit.Image(UiKit.Stretch(rt, "Bg"), new Color(0.05f, 0.12f, 0.03f, 0.55f), UiKit.Circle);
            UiKit.Image(UiKit.Stretch(rt, "Ring"), new Color(0.65f, 0.95f, 0.3f, 0.95f), UiKit.RingThin);
            m.Icon = UiKit.Image(UiKit.At(rt, "Icon", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46, 46)), Color.white);
            m.Icon.preserveAspect = true;
            m.Letter = UiKit.Text(UiKit.Stretch(rt, "L"), "", 34, Color.white, TextAnchor.MiddleCenter, true);
            m.Dist = UiKit.Label(rt, "D", new Vector2(0.5f, 0f), new Vector2(0, -26), new Vector2(120, 26), "", 20, new Color(0.8f, 1f, 0.55f), TextAnchor.MiddleCenter, false, UiKit.Mono);
            _marks.Add(m);
            return m;
        }

        static void Bind(Mark m, Interactable it)
        {
            m.Target = it; m.Meters = -1;
            Sprite s = null; string letter = ""; Color c = Color.white;
            if (it is PerkMachine p)
            {
                s = ArtLibrary.PerkIcon(p.Perk);
                if (s == null) { s = UiKit.Circle; c = Perks.Colors[p.Perk]; letter = Perks.Name(p.Perk).Substring(0, 1); }
            }
            else if (it is WallBuy w)
            {
                if (w.WeaponId >= 0) s = UiKit.WeaponIcon(Weapons.Get(w.WeaponId).Class);
                else s = UiKit.Icon(w.Equip == 1 || w.Equip == 2 ? "frag" : "knife");
                if (s == null) letter = "S";
            }
            else letter = it is MysteryBoxSpot ? "?" : it is FizzMachine ? "B" : "P";
            m.Icon.sprite = s; m.Icon.color = c; m.Icon.enabled = s != null;
            m.Letter.text = letter;
        }
    }
}
