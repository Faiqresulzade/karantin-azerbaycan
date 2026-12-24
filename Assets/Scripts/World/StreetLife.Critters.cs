// Karantin Azərbaycan - küçə canlıları: damda və yerdə oturan qarğalar (yaxınlaşanda və atəşdə qalxır, sonra qayıdır), divar dibi ilə
// qaçan siçovullar, küləyin qovduğu qəzetlər. Oyuna təsiri yoxdur, şəbəkəyə getmir. Zəif telefonda say azalır (səviyyəyə görə).
using System.Collections.Generic;
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public partial class StreetLife
    {
        static readonly int[] CrowMax = { 6, 12, 18, 22 }, RatMax = { 1, 2, 2, 3 }, PaperMax = { 4, 7, 10, 14 };

        class Crow
        {
            public Transform Root, Sit, Fly, WL, WR; public Vector3 Home, Vel; public float Yaw, At, Peck, Look, Flap; public bool Ground; public int State;      // 0 oturur, 1 uçub gedir, 2 yoxdur, 3 qayıdır
        }
        class Rat { public Transform T; public Vector3[] Pts; public float Len, S, Speed, At, Stop, Wait; public bool Run, Back; }
        class Paper { public Transform T; public Vector3 V, Spin; public float Until, Check; public bool Fly; }

        readonly List<Crow> _crows = new List<Crow>(); readonly List<Rat> _rats = new List<Rat>(); readonly List<Paper> _papers = new List<Paper>();
        float _cawAt, _thinkAt, _ratAt; RainFx _dry; int _critterTier = -1;

        public int CrowCount => _crows.Count;
        public int RatCount => _rats.Count;
        public int PaperCount => _papers.Count;
        public int CrowsFlying { get { int n = 0; foreach (var c in _crows) if (c.State == 1 || c.State == 3) n++; return n; } }
        /// <summary>Oturan ilk qarğa (test üçün); hamısı uçubsa -1.</summary>
        public int SittingCrow => _crows.FindIndex(c => c.State == 0 && c.Root.gameObject.activeSelf);
        public Vector3 CrowPos(int i) => _crows[Mathf.Clamp(i, 0, _crows.Count - 1)].Home;

        void BuildCritters()
        {
            _dry = FindFirstObjectByType<RainFx>(); _cawAt = Time.time + 6f; _ratAt = Time.time + 8f;
            // yer və dam qarğaları növbə ilə: az say götürüləndə də hər ikisi olsun
            for (int i = 0; i < Mathf.Max(_data.perch.Length, _data.peck.Length); i++) { if (i < _data.perch.Length) AddCrow(_data.perch[i], false); if (i < _data.peck.Length) AddCrow(_data.peck[i], true); }
            foreach (var p in _data.rats)
            {
                if (p.pts == null || p.pts.Length < 2) continue; var go = Spawn("Rat", p.pts[0], Quaternion.identity, 1.1f); if (go == null) break;
                float len = 0f; for (int i = 1; i < p.pts.Length; i++) len += (p.pts[i] - p.pts[i - 1]).magnitude; go.SetActive(false); _rats.Add(new Rat { T = go.transform, Pts = p.pts, Len = len, At = Time.time + Random.Range(5f, 25f) });
            }
            for (int i = 0; i < PaperMax[PaperMax.Length - 1]; i++) { var go = Spawn("Paper", Vector3.down * 500f, Quaternion.Euler(0f, Random.value * 360f, 0f), Random.Range(0.85f, 1.15f)); if (go == null) break; _papers.Add(new Paper { T = go.transform, Check = Time.time + i * 0.07f }); }
        }

        void AddCrow(LifeData.Spot at, bool ground)
        {
            var sit = Spawn("CrowSit", at.P, Quaternion.identity); var fly = Spawn("CrowFly", at.P, Quaternion.identity); var wr = Spawn("CrowWing", at.P, Quaternion.identity); var wl = Spawn("CrowWing", at.P, Quaternion.identity); if (sit == null || fly == null || wr == null || wl == null) return;
            var root = new GameObject("Crow").transform; root.SetParent(transform, false); root.position = at.P; float yaw = ground ? Random.value * 360f : at.yaw; root.rotation = Quaternion.Euler(0f, yaw, 0f); root.localScale = Vector3.one * 1.25f;
            void Put(GameObject g, Transform to, Vector3 p, Vector3 s) { g.transform.SetParent(to, false); g.transform.localPosition = p; g.transform.localRotation = Quaternion.identity; g.transform.localScale = s; }
            Put(sit, root, Vector3.zero, Vector3.one); Put(fly, root, Vector3.zero, Vector3.one); Put(wr, fly.transform, new Vector3(0.035f, 0.022f, 0.02f), Vector3.one); Put(wl, fly.transform, new Vector3(-0.035f, 0.022f, 0.02f), new Vector3(-1f, 1f, 1f)); fly.SetActive(false);
            _crows.Add(new Crow { Root = root, Sit = sit.transform, Fly = fly.transform, WR = wr.transform, WL = wl.transform, Home = at.P, Yaw = yaw, Ground = ground, Peck = Random.value * 5f });
        }

        void Scare(Vector3 p, float r) { foreach (var c in _crows) if (c.State == 0 && c.Root.gameObject.activeSelf && (c.Home - p).sqrMagnitude < r * r) Lift(c, p); }

        void Lift(Crow c, Vector3 from)
        {
            var away = c.Home - from; away.y = 0f; away = (away.sqrMagnitude < 0.1f ? Random.onUnitSphere : away.normalized) + Random.insideUnitSphere * 0.6f; away.y = 0f;
            c.State = 1; c.Vel = away.normalized * Random.Range(5.5f, 7.5f) + Vector3.up * Random.Range(3.2f, 4.6f); c.At = Time.time + 7f; c.Flap = Random.value * 6f; c.Sit.gameObject.SetActive(false); c.Fly.gameObject.SetActive(true);
            var clip = ArtLibrary.RandomSound("World/Flap"); ProcAudio.PlayAt(clip != null ? clip : ProcAudio.Flap(), c.Home, 0.5f, 18f); if (Random.value < 0.5f) Caw(c, 0.7f);
        }

        static void Caw(Crow c, float vol) { var clip = ArtLibrary.RandomSound("World/Crow"); ProcAudio.PlayAt(clip != null ? clip : ProcAudio.Caw(Random.Range(0, 3)), c.Root.position, vol, 42f); }

        void Critters(float t, float dt, Vector3 cam)
        {
            int tier = PerfTiers.Level;
            if (tier != _critterTier)
            {
                _critterTier = tier; for (int i = 0; i < _crows.Count; i++) _crows[i].Root.gameObject.SetActive(i < CrowMax[tier] && _crows[i].State != 2);
                for (int i = 0; i < _papers.Count; i++) _papers[i].T.gameObject.SetActive(i < PaperMax[tier]);
            }
            bool think = t >= _thinkAt; if (think) _thinkAt = t + 0.15f;
            for (int i = 0; i < Mathf.Min(_crows.Count, CrowMax[tier]); i++) CrowTick(_crows[i], t, dt, cam, think);
            if (t >= _cawAt)
            {
                _cawAt = t + Random.Range(7f, 19f); int k = Random.Range(0, Mathf.Max(1, Mathf.Min(_crows.Count, CrowMax[tier])));
                if (k < _crows.Count && _crows[k].State != 2 && (_crows[k].Root.position - cam).sqrMagnitude < 45f * 45f) Caw(_crows[k], 0.45f);
            }
            RatTick(t, dt, cam, tier); for (int i = 0; i < Mathf.Min(_papers.Count, PaperMax[tier]); i++) PaperTick(_papers[i], t, dt, cam);
        }

        void CrowTick(Crow c, float t, float dt, Vector3 cam, bool think)
        {
            if (c.State == 0)
            {
                if (think) { float r = c.Ground ? 6.5f : 4f; if ((c.Home - cam).sqrMagnitude < r * r) { Lift(c, cam); return; } }
                if ((c.Home - cam).sqrMagnitude > 40f * 40f) return;
                // başını bura-ora çevirir, yerdəkilər dimdikləyir
                c.Peck += dt; float p = Mathf.Repeat(c.Peck, c.Ground ? 3.4f : 7f), dip = c.Ground && p < 0.9f ? Mathf.Abs(Mathf.Sin(p * Mathf.PI / 0.3f)) : 0f;
                if (t > c.At) { c.At = t + Random.Range(0.8f, 3.5f); c.Look = Random.Range(-38f, 38f); }
                c.Root.rotation = Quaternion.Slerp(c.Root.rotation, Quaternion.Euler(dip * 48f, c.Yaw + c.Look, 0f), 1f - Mathf.Exp(-dt * (dip > 0f ? 24f : 9f)));
                return;
            }
            if (c.State == 2)
            {
                if (!think || t < c.At || (c.Home - cam).sqrMagnitude < 13f * 13f) return;
                var off = Random.insideUnitSphere; off.y = 0f; c.Root.position = c.Home + off.normalized * 30f + Vector3.up * 17f; c.State = 3; c.Root.gameObject.SetActive(true); c.Sit.gameObject.SetActive(false); c.Fly.gameObject.SetActive(true); return;
            }
            var pos = c.Root.position; float amp = 1f;
            if (c.State == 1)
            {
                c.Vel.y = Mathf.MoveTowards(c.Vel.y, 1.6f, dt * 0.7f); c.Vel += WindDir * (Gust * dt); pos += c.Vel * dt;
                if (t > c.At) { c.State = 2; c.At = t + Random.Range(28f, 65f); c.Root.gameObject.SetActive(false); return; }
            }
            else
            {
                var to = c.Home - pos; float d = to.magnitude; c.Vel = Vector3.Lerp(c.Vel, to / Mathf.Max(0.01f, d) * Mathf.Clamp(d * 0.9f, 1.4f, 7.5f), 1f - Mathf.Exp(-dt * 2.5f)); pos += c.Vel * dt; amp = d > 6f ? 0.35f : 1.1f;
                if (think && (c.Home - cam).sqrMagnitude < 36f) { Lift(c, cam); return; }
                if (d < 0.22f) { c.State = 0; c.At = 0f; c.Root.position = c.Home; c.Root.rotation = Quaternion.Euler(0f, c.Yaw = c.Root.eulerAngles.y, 0f); c.Sit.gameObject.SetActive(true); c.Fly.gameObject.SetActive(false); return; }
            }
            c.Flap += dt * (c.State == 1 ? 26f : 15f) * (0.6f + 0.4f * amp); float a = Mathf.Sin(c.Flap) * 46f * amp + 9f;
            c.WR.localRotation = Quaternion.Euler(0f, 0f, a); c.WL.localRotation = Quaternion.Euler(0f, 0f, -a);
            var h = c.Vel; h.y *= 0.5f; c.Root.SetPositionAndRotation(pos, Quaternion.Slerp(c.Root.rotation, Quaternion.LookRotation(h.sqrMagnitude > 0.01f ? h : Vector3.forward), 1f - Mathf.Exp(-dt * 7f)));
        }

        // ---------------------------------------------------------------- siçovul
        void RatTick(float t, float dt, Vector3 cam, int tier)
        {
            int run = 0; foreach (var r in _rats) if (r.Run) run++;
            if (t >= _ratAt && run < RatMax[tier] && _rats.Count > 0)
            {
                _ratAt = t + Random.Range(4f, 9f); var r = _rats[Random.Range(0, _rats.Count)];
                if (!r.Run && t > r.At)
                {
                    float near = float.MaxValue; foreach (var p in r.Pts) near = Mathf.Min(near, (p - cam).sqrMagnitude);
                    bool back = (r.Pts[0] - cam).sqrMagnitude < (r.Pts[r.Pts.Length - 1] - cam).sqrMagnitude;       // oyunçudan uzaq ucdan çıxır
                    if (near < 20f * 20f && ((back ? r.Pts[r.Pts.Length - 1] : r.Pts[0]) - cam).sqrMagnitude > 16f)
                    {
                        r.Run = true; r.Back = back; r.S = 0f; r.Speed = Random.Range(2.2f, 3.4f); r.Stop = Random.Range(0.25f, 0.7f) * r.Len; r.T.gameObject.SetActive(true); r.T.position = At(r, 0f);
                        var clip = ArtLibrary.RandomSound("World/Rat"); ProcAudio.PlayAt(clip != null ? clip : ProcAudio.Squeak(Random.Range(0, 3)), r.T.position, 0.5f, 14f);
                    }
                }
            }
            foreach (var r in _rats)
            {
                if (!r.Run) continue;
                bool scared = (r.T.position - cam).sqrMagnitude < 9f;
                if (r.Stop > 0f && r.S >= r.Stop) { r.Stop = 0f; r.Wait = t + Random.Range(0.6f, 1.7f); }        // yarı yolda dayanıb qoxulayır
                float v = t < r.Wait && !scared ? 0f : r.Speed * (scared ? 1.5f : 1f); r.S += v * dt;
                if (r.S >= r.Len) { r.Run = false; r.At = t + Random.Range(18f, 45f); r.T.gameObject.SetActive(false); continue; }
                var p = At(r, r.S); var f = At(r, Mathf.Min(r.Len, r.S + 0.25f)) - p; float edge = Mathf.Clamp01(Mathf.Min(r.S, r.Len - r.S) / 0.35f);
                p.y += Mathf.Abs(Mathf.Sin(r.S * 11f)) * 0.012f; r.T.position = p; r.T.localScale = Vector3.one * (1.1f * Mathf.Max(0.05f, edge));
                if (f.sqrMagnitude > 0.0004f) r.T.rotation = Quaternion.Slerp(r.T.rotation, Quaternion.LookRotation(f) * Quaternion.Euler(0f, Mathf.Sin(r.S * 9f) * 7f, 0f), 1f - Mathf.Exp(-dt * 14f));
            }
        }

        static Vector3 At(Rat r, float s)
        {
            if (r.Back) s = r.Len - s;
            for (int i = 1; i < r.Pts.Length; i++) { float d = (r.Pts[i] - r.Pts[i - 1]).magnitude; if (s <= d || i == r.Pts.Length - 1) return Vector3.Lerp(r.Pts[i - 1], r.Pts[i], d > 0f ? s / d : 1f); s -= d; }
            return r.Pts[0];
        }

        // ---------------------------------------------------------------- qəzet
        void PaperTick(Paper p, float t, float dt, Vector3 cam)
        {
            var pos = p.T.position;
            if (!p.Fly)
            {
                if (t < p.Check) return; p.Check = t + Random.Range(0.8f, 1.4f);
                if ((pos - cam).sqrMagnitude > 26f * 26f)
                {   // oyunçudan uzaqda qaldı: yaxınlıqda (amma gözünün qabağında yox) başqa yerə
                    float a = Random.value * Mathf.PI * 2f, d = Random.Range(11f, 22f); var q = cam + new Vector3(Mathf.Cos(a) * d, 0.6f, Mathf.Sin(a) * d);
                    if (Physics.Raycast(q, Vector3.down, out var h, 5f, Layers.EnvMask, QueryTriggerInteraction.Ignore) && h.normal.y > 0.8f && !Indoor(h.point)) { p.T.position = h.point + Vector3.up * 0.012f; p.T.rotation = Quaternion.Euler(0f, Random.value * 360f, 0f); }
                    return;
                }
                if (Gust > 0.42f && Random.value < Gust * 0.8f) { p.Fly = true; p.Until = t + Random.Range(1.6f, 4.8f); p.V = Vector3.up * Random.Range(0.8f, 1.7f); p.Spin = Random.insideUnitSphere * 260f; }
                return;
            }
            var want = WindDir * (1.2f + 4.2f * Gust) + new Vector3(Mathf.Sin(t * 2.7f + p.Spin.x) * 0.9f, 0f, Mathf.Cos(t * 2.1f + p.Spin.y) * 0.9f); p.V.x = Mathf.Lerp(p.V.x, want.x, dt * 1.8f); p.V.z = Mathf.Lerp(p.V.z, want.z, dt * 1.8f); p.V.y += (Mathf.Sin(t * 5f + p.Spin.z) * 2.2f - (t > p.Until ? 2.4f : 0.5f)) * dt; p.V.y = Mathf.Clamp(p.V.y, -1.3f, 1.8f);
            if (t >= p.Check)
            {
                p.Check = t + 0.1f; var f = p.V; f.y = 0f;
                if (Physics.Raycast(pos + Vector3.up * 0.1f, f, out var w, 0.55f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) { p.V = Vector3.ProjectOnPlane(p.V, w.normal) * 0.5f + w.normal * 0.4f; p.V.y = -0.4f; p.Until = Mathf.Min(p.Until, t + 0.6f); }
                if (p.V.y < 0f && Physics.Raycast(pos + Vector3.up * 0.25f, Vector3.down, out var g, 0.42f, Layers.EnvMask, QueryTriggerInteraction.Ignore))
                {
                    if (t > p.Until) { p.Fly = false; p.Check = t + Random.Range(1f, 3f); p.T.SetPositionAndRotation(g.point + g.normal * 0.012f, Quaternion.FromToRotation(Vector3.up, g.normal) * Quaternion.Euler(0f, p.T.eulerAngles.y, 0f)); return; }
                    p.V.y = Random.Range(0.4f, 1.1f);
                }
                if (pos.y < cam.y - 14f || t > p.Until + 8f) { p.Fly = false; p.T.position = Vector3.down * 500f; return; }
            }
            p.T.position = pos + p.V * dt; p.T.Rotate(p.Spin * dt, Space.World);
        }

        bool Indoor(Vector3 p)
        {
            if (p.y < -0.8f) return true; if (_dry == null) return false; var q = new Vector2(p.x, p.z); foreach (var r in _dry.Dry) if (r.Contains(q)) return true; return false;
        }
    }
}
