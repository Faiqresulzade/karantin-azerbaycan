// Baku Quarantine - şeyder isinməsi: telefonda hər yeni material/effekt ilk dəfə ekrana düşəndə drayver onun şeyderini
// kompilyasiya edir (GLES: proqram link, Vulkan: pipeline yaradılması) - bu, oyun zamanı 50-300 ms ilişmələr verir
// (ilk küçəyə dönəndə, ilk atəşdə, ilk partlayışda). Oyunçu kamerası yarananda ekran qısa müddət "Yüklənir" pərdəsi
// ilə örtülür və kamera eyni render yolu ilə (eyni formatlar, işıqlar, kölgələr) bir neçə nöqtədən hər tərəfə baxır,
// atəş izləri, zərbə izləri və səslər də əvvəlcədən hazırlanır. ~1 saniyə çəkir, sonra oyun ilişmədən gedir.
using BakuQuarantine.Core;
using BakuQuarantine.Player;
using BakuQuarantine.UI;
using UnityEngine;
using UnityEngine.UI;

namespace BakuQuarantine.World
{
    [DefaultExecutionOrder(10000)]
    public class ShaderWarmup : MonoBehaviour
    {
        enum State { WaitCamera, Running, Done }
        State _state;
        Camera _cam;
        int _step;
        Vector3[] _pos; float[] _yaw;
        Canvas _cover;
        float _started;

        public static bool Busy { get; private set; }

        void LateUpdate()
        {
            switch (_state)
            {
                case State.WaitCamera:
                {
                    var c = Camera.main;
                    if (c == null || !c.name.StartsWith("PlayerCamera")) return;
                    Begin(c);
                    return;
                }
                case State.Running:
                    if (_cam == null || _step >= _pos.Length || Time.realtimeSinceStartup - _started > 6f) { Finish(); return; }
                    _cam.transform.SetPositionAndRotation(_pos[_step], Quaternion.Euler(4f, _yaw[_step], 0f));
                    _step++;
                    LoadingScreen.SetProgress(0.8f + 0.2f * _step / _pos.Length);
                    return;
            }
        }

        void Begin(Camera c)
        {
            _cam = c;
            _state = State.Running;
            Busy = true;
            float t0 = _started = Time.realtimeSinceStartup;
            // pərdə: menyudan gəlibsə yükləmə ekranı artıq açıqdır (o qalır), yoxdursa sadə qara pərdə
            if (!LoadingScreen.Visible)
            {
                _cover = UiKit.Canvas("WarmupCover", 32000);
                var bg = UiKit.Image(UiKit.Stretch(_cover.transform, "Bg"), Color.black);
                bg.raycastTarget = true;
                UiKit.Label(_cover.transform, "Text", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 120), Loc.Get("loading"), 54,
                            UiKit.Paper, TextAnchor.MiddleCenter, false, UiKit.Display);
            }

            // baxış nöqtələri: oyunçunun yeri (8 istiqamət) + marşrut boyu 5 nöqtə (irəli/geri)
            var p0 = c.transform.position;
            var pts = new System.Collections.Generic.List<Vector3>();
            var yaws = new System.Collections.Generic.List<float>();
            float cy = c.transform.eulerAngles.y;
            pts.Add(p0); yaws.Add(cy); pts.Add(p0); yaws.Add(cy);   // əvvəl effektlər görünsün (iz, güllə izi)
            for (int i = 1; i < 8; i++) { pts.Add(p0); yaws.Add(cy + i * 45f); }
            var route = MapMarkers.Route;
            if (route != null && route.Count > 1)
            {
                var fs = new System.Collections.Generic.List<float> { 0.15f, 0.35f, 0.55f, 0.75f, 0.95f };
                if (MapMarkers.Loops.Count > 0) { fs.Add(10.4f); fs.Add(10.7f); }          // arxa küçə
                foreach (float f in fs)
                {
                    var a = MapMarkers.PathPoint(f) + Vector3.up * GameConfig.EyeStand;
                    var b = MapMarkers.PathPoint(f < 1f ? Mathf.Min(1f, f + 0.03f) : f + 0.03f) + Vector3.up * GameConfig.EyeStand;
                    var d = b - a; d.y = 0f;
                    float y = d.sqrMagnitude > 0.01f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : 0f;
                    pts.Add(a); yaws.Add(y);
                    pts.Add(a); yaws.Add(y + 180f);
                }
            }
            pts.Add(p0); yaws.Add(cy);           // son kadr: oyunçunun öz yeri (LOD/işıq seçimi normal vəziyyətə qayıtsın)
            _pos = pts.ToArray(); _yaw = yaws.ToArray();

            // effektlər: atəş izi, güllə izi (hovuzlar) və sintez səslər
            var fwd = c.transform.forward;
            WeaponSystem.WarmupFx(p0 + fwd * 1.5f, p0 + fwd * 12f);
            ProcAudio.Prewarm();
            // ilk istifadədə diskdən oxunan model və səslər, bossun və evakuasiyanın markerləri (səhnənin bütün obyektlərini gəzir)
            ArtLibrary.WarmMatch(Maps.Current);
            BakuQuarantine.Zombies.ZombieVisual.WarmPieces();
            MapMarkers.Find("BossSpawn"); MapMarkers.Find("ExtractionZone");
            _started = Time.realtimeSinceStartup;        // 6 saniyəlik hədd yalnız kamera gəzişinə aiddir
            Debug.Log($"[BQ] Şeyder isinməsi: {_pos.Length} baxış nöqtəsi, model və səslər {(_started - t0) * 1000f:0} ms");
        }

        void Finish()
        {
            _state = State.Done;
            Busy = false;
            if (_cover != null) Destroy(_cover.gameObject);
            System.GC.Collect();                         // yüklənmədən qalan C# zibili pərdə altında təmizlənsin, oyun ortasında yox
            LoadingScreen.Hide();
            Debug.Log($"[BQ] Şeyder isinməsi bitdi: {(Time.realtimeSinceStartup - _started) * 1000f:0} ms; yaddaş: {PerfGovernor.MemoryReport}");
            enabled = false;
        }
    }
}
