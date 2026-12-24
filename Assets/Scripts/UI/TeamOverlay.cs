// Karantin Azərbaycan - birlikdə oyunda ekran üstü işarələr: yoldaşların adı (başının üstündə), yıxılan yoldaş (divar arxasından da,
// ekrandan kənarda olsa kənarda), "bura bax" işarələri və hostun cavab verməməsi xəbərdarlığı. Mətnlər yalnız dəyişəndə yazılır.
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace BakuQuarantine.UI
{
    public class TeamOverlay : MonoBehaviour
    {
        sealed class Mark
        {
            public RectTransform Rt; public CanvasGroup Cg; public Image Dot; public Text Name, Sub;
            public string LastName; public int LastM = int.MinValue; public string LastTag;
        }
        struct Ping { public PlayerStats By; public PingKind Kind; public Vector3 At; public float Until; }

        const float NameRange = 45f, PingTime = 7f;
        const int MaxPings = 4;
        Canvas _c; RectTransform _root; Text _stall;
        readonly List<Mark> _marks = new List<Mark>();
        readonly List<Ping> _pings = new List<Ping>();
        int _used;
        byte _beat; float _beatAt;

        /// <summary>Test üçün: göstərilən işarə sayı.</summary>
        public int Shown => _used;

        void Start()
        {
            _c = UiKit.Canvas("TeamOverlay", 0);
            _root = UiKit.Stretch(_c.transform, "Root");
            _stall = UiKit.Label(_c.transform, "Stall", new Vector2(0.5f, 1), new Vector2(0, -260), new Vector2(1200, 50), "", 34, UiKit.Danger, TextAnchor.MiddleCenter, true);
            PlayerStats.OnPing += AddPing;
        }

        void OnDestroy() { PlayerStats.OnPing -= AddPing; if (_c) Destroy(_c.gameObject); }

        void AddPing(PlayerStats by, PingKind kind, Vector3 at)
        {
            _pings.RemoveAll(p => p.By == by);                       // hər oyunçunun bir işarəsi
            if (_pings.Count >= MaxPings) _pings.RemoveAt(0);
            _pings.Add(new Ping { By = by, Kind = kind, At = at, Until = Time.time + PingTime });
        }

        void LateUpdate()
        {
            Stall();
            int before = _used; _used = 0;
            var me = PlayerStats.Local; var cam = Camera.main;
            if (me != null && cam != null) Pickups(cam);
            if (me != null && cam != null && PlayerStats.All.Count > 1)
            {
                var pos = cam.transform.position;
                foreach (var s in PlayerStats.All)
                {
                    if (s == null || s == me) continue;
                    var ph = PlayerHealth.ForClient(s.OwnerClientId);
                    if (ph == null || ph.IsDead) continue;
                    bool down = ph.IsDowned || ph.WhosWhoActive.Value;
                    var at = down ? (ph.WhosWhoActive.Value ? ph.BodyPos.Value : ph.transform.position) + Vector3.up * 0.9f : ph.transform.position + Vector3.up * 2.1f;
                    float d = Vector3.Distance(pos, at);
                    if (!down && d > NameRange) continue;
                    if (!Project(cam, at, down, out var lp)) continue;
                    var m = Next();
                    var col = down ? Color.Lerp(UiKit.Danger, Color.white, Mathf.PingPong(Time.time * 2f, 0.6f)) : ph.Character != null ? ph.Character.Color : UiKit.Paper;
                    Put(m, lp, s.DisplayName, down ? "+" : "", down || d > 14f ? Mathf.RoundToInt(d) : -1, col, down ? 1f : Mathf.Clamp01((NameRange - d) / 8f) * 0.85f, down ? 14f : 0f);
                }
                for (int i = _pings.Count - 1; i >= 0; i--)
                {
                    var p = _pings[i];
                    if (Time.time > p.Until || p.By == null) { _pings.RemoveAt(i); continue; }
                    if (!Project(cam, p.At, true, out var lp)) continue;
                    var ph = PlayerHealth.ForClient(p.By.OwnerClientId);
                    var col = p.Kind == PingKind.Danger ? UiKit.Danger : p.Kind == PingKind.Item ? UiKit.Brass : ph != null && ph.Character != null ? ph.Character.Color : UiKit.Paper;
                    Put(Next(), lp, p.By.DisplayName, p.Kind == PingKind.Danger ? "!" : "", Mathf.RoundToInt(Vector3.Distance(pos, p.At)), col, Mathf.Clamp01(p.Until - Time.time), 18f);
                }
            }
            for (int i = _used; i < before && i < _marks.Count; i++) _marks[i].Rt.gameObject.SetActive(false);
        }

        /// <summary>Yerdəki bonusun adı: yalnız yaxında və baxış istiqamətində, yaxınlaşdıqca aydınlaşır.</summary>
        void Pickups(Camera cam)
        {
            const float Far = 6.5f, Near = 4.5f;
            for (int i = 0; i < Pickup.All.Count; i++)
            {
                var p = Pickup.All[i]; string label = p != null ? p.Label : null;
                if (label == null) continue;
                float d = Vector3.Distance(cam.transform.position, p.transform.position);
                if (d > Far || !Project(cam, p.LabelAt, false, out var lp)) continue;
                Put(Next(), lp, label, "", -1, Color.Lerp(p.LabelColor, Color.white, 0.35f), Mathf.Clamp01((Far - d) / (Far - Near)), 0f);
            }
        }

        /// <param name="clamp">ekrandan kənardadırsa kənara sıxılır (əks halda göstərilmir)</param>
        bool Project(Camera cam, Vector3 at, bool clamp, out Vector2 lp)
        {
            lp = default;
            var v = cam.WorldToViewportPoint(at);
            bool behind = v.z < 0.3f;
            if (behind) { v.x = 1f - v.x; v.y = 0f; }
            bool inside = !behind && v.x > 0.03f && v.x < 0.97f && v.y > 0.04f && v.y < 0.94f;
            if (!inside)
            {
                if (!clamp) return false;
                v.x = Mathf.Clamp(v.x, 0.06f, 0.94f); v.y = Mathf.Clamp(v.y, 0.16f, 0.86f);
            }
            var size = _root.rect.size;
            lp = new Vector2((v.x - 0.5f) * size.x, (v.y - 0.5f) * size.y);
            return true;
        }

        Mark Next()
        {
            if (_used >= _marks.Count)
            {
                var rt = UiKit.Rect(_root, "M" + _marks.Count, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
                var n = new Mark { Rt = rt, Cg = rt.gameObject.AddComponent<CanvasGroup>() };
                n.Dot = UiKit.Image(UiKit.Rect(rt, "Dot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16, 16)), Color.white, UiKit.Circle);
                n.Name = UiKit.Label(rt, "N", new Vector2(0.5f, 0.5f), new Vector2(0, 26), new Vector2(360, 34), "", 26, Color.white, TextAnchor.MiddleCenter, true);
                n.Sub = UiKit.Label(rt, "S", new Vector2(0.5f, 0.5f), new Vector2(0, -24), new Vector2(200, 28), "", 20, UiKit.Paper, TextAnchor.MiddleCenter);
                _marks.Add(n);
            }
            var m = _marks[_used++];
            if (!m.Rt.gameObject.activeSelf) m.Rt.gameObject.SetActive(true);
            return m;
        }

        static void Put(Mark m, Vector2 lp, string name, string tag, int meters, Color c, float alpha, float dot)
        {
            m.Rt.anchoredPosition = lp;
            m.Cg.alpha = alpha;
            if (m.LastName != name) { m.LastName = name; m.Name.text = name; }
            if (m.LastM != meters || m.LastTag != tag)
            {
                m.LastM = meters; m.LastTag = tag;
                m.Sub.text = meters >= 0 ? (tag.Length > 0 ? tag + " " : "") + meters + " m" : tag;
            }
            m.Name.color = c; m.Dot.color = c;
            bool on = dot > 0f;
            if (m.Dot.enabled != on) m.Dot.enabled = on;
            if (on) m.Dot.rectTransform.sizeDelta = new Vector2(dot, dot);
        }

        /// <summary>Client: hostun nəbzi 3 saniyə gəlmirsə (telefonu başqa tətbiqdədir, Wi-Fi zəifdir) bildir.</summary>
        void Stall()
        {
            var gs = GameStateManager.Instance; var nm = NetworkManager.Singleton;
            bool client = gs != null && gs.IsSpawned && nm != null && nm.IsConnectedClient && !nm.IsServer && gs.State.Value != GameState.MatchEnded;
            if (!client || gs.Beat.Value != _beat) { _beat = client ? gs.Beat.Value : (byte)0; _beatAt = Time.unscaledTime; }
            bool stall = client && Time.unscaledTime - _beatAt > 3f;
            if (_stall.enabled != stall) { _stall.enabled = stall; if (stall) _stall.text = Loc.Get("net_stall"); }
        }
    }
}
