// Baku Quarantine - xəritə səhnəsindən oyun kamerası bucaqlarında ekran şəkilləri (CI-da proqram renderi ilə).
// CI: xvfb-run unity-editor -batchmode -force-glcore -executeMethod BakuQuarantine.EditorGame.ShotCapture.RunBatch -quit
// Nəticə: Shots/*.png (layihə kökündə)
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BakuQuarantine.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BakuQuarantine.EditorGame
{
    public static class ShotCapture
    {
        const int W = 1280, H = 720;

        [MenuItem("Baku Quarantine/7. Ekran şəkilləri çək (Shots/)", priority = 7)]
        public static void Run() => Capture();

        public static void RunBatch()
        {
            try { Capture(); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static void Capture()
        {
            Debug.Log($"[BQ-SHOT] GPU: {SystemInfo.graphicsDeviceName} / {SystemInfo.graphicsDeviceType} / {SystemInfo.graphicsDeviceVersion}");
            Directory.CreateDirectory("Shots");
            foreach (var f in Directory.GetFiles("Shots")) File.Delete(f);
            // hər xəritə öz prefiksi ilə (İçərişəhər köhnə adları saxlayır)
            foreach (var (scene, prefix) in new[] { ("Assets/Scenes/02_Map_Icherisheher.unity", ""), ("Assets/Scenes/03_Map_28May.unity", "m28_") })
                if (File.Exists(scene))
                {
                    CaptureScene(scene, prefix);
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);   // yaddaşı boşalt (CI-da OOM 137)
                    EditorUtility.UnloadUnusedAssetsImmediate();
                    System.GC.Collect();
                }
            try { CaptureMenus(); }
            catch (System.Exception e) { Debug.LogWarning("[BQ-SHOT] Menyu kadrları alınmadı: " + e); }
            try { CaptureViewmodels(); }
            catch (System.Exception e) { Debug.LogWarning("[BQ-SHOT] Birinci şəxs kadrları alınmadı: " + e); }
            Debug.Log($"[BQ-SHOT] {Directory.GetFiles("Shots").Length} şəkil");
        }

        // ================================================================== menyu fonu (KeyArt)
        const int KW = 2560, KH = 1280;
        const string KeyArtDir = "Assets/Resources/UI/KeyArt";

        [System.Serializable] class LampInfo { public float x, y, r, seed; }
        [System.Serializable] class ArtInfo { public LampInfo[] lamps; }

        static void CaptureKeyArt(string mapKey, Camera cam)
        {
            Directory.CreateDirectory(KeyArtDir);
            int prevQ = QualitySettings.GetQualityLevel();
            QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true); BakuQuarantine.World.TownSurface.Apply();         // Ultra
            var views = new List<(string kind, Vector3 pos, Vector3 look, float fov)>();
            // "menu": xəritənin simvolu (İçərişəhər - Qız Qalası, 28 May - tarixi vağzal), "load": başlanğıc küçə
            Vector3 target; float height;
            if (mapKey == "icherisheher") FindTallest(MapMarkers.RoutePoint(1f), 45f, out target, out height);
            else
            {
                var lm = MapMarkers.First("Landmark_HistoricStation");
                if (lm == null || !lm.name.StartsWith("Landmark_HistoricStation")) lm = MapMarkers.First("Landmark_Station");
                if (lm != null && !lm.name.StartsWith("Landmark_")) lm = null;
                FindTallest(lm != null ? lm.position : MapMarkers.RoutePoint(0.5f), 22f, out target, out height);
            }
            var v = BestView(target, height, 44f);
            views.Add(("menu", v.pos, v.look, 56f));
            var sp = MapMarkers.First("PlayerSpawn_1");
            var p0 = (sp != null ? sp.position : MapMarkers.RoutePoint(0f)) + Vector3.up * 1.45f;
            views.Add(("load", p0, MapMarkers.RoutePoint(0.1f) + Vector3.up * 2.4f, 62f));

            // yeni İçərişəhər: əl ilə seçilmiş iki kadr (Qız Qalası meydanı, çayxana küçəsi)
            bool may = mapKey == "may28", picked = File.Exists($"Assets/Models/Town/{(may ? "May28" : "Icheri")}.json");
            if (picked)
            {
                views.Clear();
                views.Add(("menu", may ? new Vector3(-3.4f, 1.9f, 19.4f) : new Vector3(9.6f, 1.9f, 46.6f), may ? new Vector3(2.4f, 6.4f, 37f) : new Vector3(1.2f, 11.5f, 74f), may ? 66f : 60f));
                views.Add(("load", may ? new Vector3(1.2f, 1.7f, -25.4f) : new Vector3(-0.7f, 1.7f, -6.4f), may ? new Vector3(-3.2f, 3.2f, -10f) : new Vector3(0.7f, 3.0f, 12f), 64f));
            }
            foreach (var vw in views)
            {
                cam.fieldOfView = vw.fov;
                cam.transform.SetPositionAndRotation(vw.pos, Quaternion.LookRotation(vw.look - vw.pos));
                cam.aspect = KW / (float)KH;
                string path = $"{KeyArtDir}/{mapKey}_{vw.kind}";
                // kameranın dibindəki xırda əşya və taxtalı pəncərə mənzərəni bağlayır: yalnız bu kadr üçün gizlədilir
                var near = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(r => !picked && r.enabled &&
                    (r.gameObject.layer == Layers.Props || r.gameObject.layer == Layers.Barricade || r.gameObject.layer == Layers.Interactable || r.gameObject.layer == Layers.Decor) &&
                    r.bounds.size.magnitude < 8f && Vector3.Distance(r.bounds.ClosestPoint(vw.pos), vw.pos) < 11f).ToList();
                foreach (var r in near) r.enabled = false;
                RenderTo(cam, KW, KH, path + ".jpg", 92);
                foreach (var r in near) if (r) r.enabled = true;
                File.WriteAllText(path + ".json", LampJson(cam));
                File.Copy(path + ".jpg", $"Shots/ka_{mapKey}_{vw.kind}.jpg", true);
                Debug.Log($"[BQ-SHOT] KeyArt {path}.jpg ({vw.pos.x:0},{vw.pos.z:0} -> {vw.look.x:0},{vw.look.y:0},{vw.look.z:0})");
            }
            cam.ResetAspect();
            cam.fieldOfView = BakuQuarantine.Core.GameConfig.VFov(65f);
            QualitySettings.SetQualityLevel(prevQ, true); BakuQuarantine.World.TownSurface.Apply();
            AssetDatabase.Refresh();
        }

        /// <summary>Nöqtə ətrafında ən hündür quruluş (yuxarıdan şüa şəbəkəsi): mərkəzi və hündürlüyü.</summary>
        static void FindTallest(Vector3 around, float radius, out Vector3 center, out float height)
        {
            float best = 0f; var hits = new List<Vector3>();
            for (float x = -radius; x <= radius; x += 2f)
                for (float z = -radius; z <= radius; z += 2f)
                {
                    var o = new Vector3(around.x + x, 120f, around.z + z);
                    if (Physics.Raycast(o, Vector3.down, out var h, 200f, Layers.EnvMask, QueryTriggerInteraction.Ignore))
                    {
                        hits.Add(h.point);
                        if (h.point.y > best) best = h.point.y;
                    }
                }
            var c = Vector3.zero; int n = 0;
            foreach (var h in hits) if (h.y > best - 2.5f) { c += h; n++; }
            center = n > 0 ? c / n : around;
            center.y = 0f;
            height = Mathf.Max(8f, best);
        }

        /// <summary>Marşrut boyu (±4 m yana) hədəfə ən yaxşı baxış: məsafə ideala yaxın, hədəf açıq görünür.</summary>
        static (Vector3 pos, Vector3 look) BestView(Vector3 target, float h, float ideal)
        {
            Vector3 bestP = MapMarkers.RoutePoint(0.9f) + Vector3.up * 1.6f; float bestS = float.MaxValue;
            var aims = new[] { target + Vector3.up * h * 0.35f, target + Vector3.up * h * 0.65f, target + Vector3.up * h * 0.92f };
            for (int i = 0; i <= 500; i++)
            {
                float f = i / 500f;
                var a = MapMarkers.RoutePoint(f); var b = MapMarkers.RoutePoint(Mathf.Min(1f, f + 0.01f));
                var dir = b - a; dir.y = 0; if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
                var side = Vector3.Cross(Vector3.up, dir.normalized);
                for (int k = -1; k <= 1; k++)
                {
                    var p = a + side * (k * 4f) + Vector3.up * 1.6f;
                    float d = Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(target.x, 0, target.z));
                    if (d < 18f || d > 95f) continue;
                    if (Physics.CheckSphere(p, 0.4f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) continue;
                    int clear = 0;
                    foreach (var t in aims)
                    {
                        var to = t - p; float L = to.magnitude;
                        if (!Physics.Raycast(p, to / L, L - 2.5f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) clear++;
                    }
                    // ön planda yaxın obyekt (dirək, lampa, sütun) kadrı kəsməsin: görüş sahəsi boyu şüalar, 7 m-dən yaxın zərbə cəzalanır
                    int near = 0;
                    var fwd = (aims[1] - p).normalized; var rgt = Vector3.Cross(Vector3.up, fwd).normalized; var upv = Vector3.Cross(fwd, rgt);
                    for (int gx = -3; gx <= 3; gx++)
                        for (int gy = -2; gy <= 1; gy++)
                        {
                            var dirv = (fwd + rgt * (gx * 0.2f) + upv * (gy * 0.14f)).normalized;
                            if (Physics.Raycast(p, dirv, 7f, ~0, QueryTriggerInteraction.Ignore)) near++;
                        }
                    float score = Mathf.Abs(d - ideal) + (3 - clear) * 60f + near * 25f;
                    if (score < bestS) { bestS = score; bestP = p; }
                }
            }
            return (bestP, target + Vector3.up * h * 0.5f);
        }

        /// <summary>Kadrda görünən lampalar (halo effekti üçün): şəkil koordinatı, ölçü, yanıb-sönmə toxumu.</summary>
        static string LampJson(Camera cam)
        {
            var list = new List<LampInfo>();
            float tanHalf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (l.type != LightType.Point || !l.enabled) continue;
                if (!l.name.StartsWith("LampLight_") && !l.name.StartsWith("LampFlicker_")) continue;
                var w = l.transform.position;
                var vp = cam.WorldToViewportPoint(w);
                if (vp.z < 1f || vp.x < -0.02f || vp.x > 1.02f || vp.y < -0.02f || vp.y > 1.02f) continue;
                var to = w - cam.transform.position; float L = to.magnitude;
                if (Physics.Raycast(cam.transform.position, to / L, L - 0.4f, Layers.EnvMask, QueryTriggerInteraction.Ignore)) continue;
                var fl = l.GetComponent<LightFlicker>();
                list.Add(new LampInfo { x = vp.x, y = vp.y, r = 0.9f / (vp.z * 2f * tanHalf), seed = fl != null ? fl.Seed : 0f });
            }
            return JsonUtility.ToJson(new ArtInfo { lamps = list.ToArray() });
        }

        static void RenderTo(Camera cam, int w, int h, string path, int quality)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            cam.targetTexture = rt;
            cam.Render(); cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            File.WriteAllBytes(path, tex.EncodeToJPG(quality));
            Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
        }

        // ================================================================== birinci şəxs: qollar + silah (FpArms ilə eyni yerləşdirmə)
        static void CaptureViewmodels()
        {
            var armsPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Characters/Arms/kamran.prefab");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.2f;
            sun.transform.rotation = Quaternion.Euler(40, -30, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.5f);
            var cam = new GameObject("FpCam").AddComponent<Camera>();
            cam.fieldOfView = 70f; cam.nearClipPlane = 0.02f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.32f, 0.34f, 0.38f);
            // hər silah: belə tutma (65-lik bucaq) + nişan; doldurma kadrları ayrıca vərəqdə
            var reloadKeys = new[] { "ko9", "xezer", "abseron12", "beshatan", "olimp", "gemiqaya", "sumqayit", "bayil" };
            var motionKeys = new[] { "ko9", "xezer" }; var motC = new List<Color32[]>();
            var tex = new Texture2D(640, 360, TextureFormat.RGB24, false); var rtS = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            Color32[] Grab(float vfov) { cam.fieldOfView = vfov; cam.targetTexture = rtS; cam.Render(); cam.Render(); RenderTexture.active = rtS; tex.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); tex.Apply(); RenderTexture.active = null; cam.targetTexture = null; return tex.GetPixels32(); }
            void Sheet(List<Color32[]> cells, int cols, string path)
            {
                int rows = (cells.Count + cols - 1) / cols; var t = new Texture2D(640 * cols, 360 * rows, TextureFormat.RGB24, false);
                for (int i = 0; i < cells.Count; i++) t.SetPixels32((i % cols) * 640, (rows - 1 - i / cols) * 360, 640, 360, cells[i]);
                File.WriteAllBytes(path, t.EncodeToJPG(86)); Object.DestroyImmediate(t); Debug.Log("[BQ-SHOT] " + path);
            }
            var hipC = new List<Color32[]>(); var adsC = new List<Color32[]>(); var relC = new List<Color32[]>();
            foreach (var d in BakuQuarantine.Core.Weapons.All)
            {
                var key = d.Key; var wpf = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/Weapons/{key}/View.prefab");
                if (wpf == null) { Debug.Log("[BQ-SHOT] FP: silah yoxdur " + key); continue; }
                var pivot = new GameObject("ViewPivot").transform; pivot.SetParent(cam.transform, false);
                var view = new GameObject("View").transform; view.SetParent(pivot, false);
                var hip = BakuQuarantine.Player.WeaponRig.Hip(d); view.localPosition = hip;
                Object.Instantiate(wpf, view, false);
                var styleL = BakuQuarantine.Player.FpArms.MakeGrips(view, d, out var gr, out var gl);
                var arms = armsPf != null ? BakuQuarantine.Player.FpArms.Rig(armsPf, pivot) : null;
                var shell = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/FX/Shell12G.FBX"); var smf = shell != null ? shell.GetComponentInChildren<MeshFilter>() : null;
                var rig = new BakuQuarantine.Player.WeaponRig(view, d, false, gl, gr, smf != null ? smf.sharedMesh : null, Resources.Load<Material>("FX/M_Base"));
                if (arms != null) { arms.GripR = gr; arms.GripL = gl; arms.StyleL = styleL; }
                void Pose() { if (arms == null) return;
                    arms.GripL = rig.HandBusy ? rig.Hand : gl; arms.StyleL = rig.HandBusy ? rig.HandStyle : styleL; arms.GripR = rig.RightBusy ? rig.HandRight : gr; arms.StyleR = rig.RightBusy ? rig.RightStyle : BakuQuarantine.Player.GripStyle.Grip; Bake(); }
                void Bake() { arms.Solve();
                    // redaktorda dəri mesh-i kadr ərzində bir dəfə hesablanır (vərəqdə qollar yerindən tərpənmirdi): hər poza ayrıca mesh-ə yazılır
                    foreach (var smr in arms.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        var bt = arms.transform.Find("Baked_" + smr.name); if (bt == null) { bt = new GameObject("Baked_" + smr.name, typeof(MeshFilter), typeof(MeshRenderer)).transform; bt.SetParent(arms.transform, false); bt.GetComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials; bt.GetComponent<MeshFilter>().sharedMesh = new Mesh(); }
                        smr.BakeMesh(bt.GetComponent<MeshFilter>().sharedMesh, true); bt.SetPositionAndRotation(smr.transform.position, smr.transform.rotation); bt.localScale = Vector3.one; var ls = bt.lossyScale; var want = smr.transform.lossyScale; bt.localScale = new Vector3(want.x / ls.x, want.y / ls.y, want.z / ls.z); smr.enabled = false;
                    }
                }
                rig.Tick(0f, -1f, 0.6f, false, 5); Pose(); Pose();                 // birinci bişirilmiş mesh kadra düşmür: iki dəfə
                hipC.Add(Grab(BakuQuarantine.Core.GameConfig.VFov(65f)));
                BakuQuarantine.Player.WeaponRig.Ads(d, out var ap, out var ar); view.localPosition = ap; view.localRotation = ar; Pose();
                adsC.Add(Grab(BakuQuarantine.Core.GameConfig.VFov(d.AdsFov)));
                if (System.Array.IndexOf(reloadKeys, key) >= 0)
                    foreach (var p in new[] { 0.10f, 0.22f, 0.40f, 0.56f, 0.72f, 0.84f })
                    {
                        bool seg = BakuQuarantine.Core.Weapons.Segmented(d, false); float add = seg ? 0.6f : BakuQuarantine.Core.Weapons.ReloadAddTime(d, false) / BakuQuarantine.Core.Weapons.ReloadTime(d, false, true);
                        rig.Tick(1f, p, add, true, p > add ? 5 : 0, seg && p > 0.15f && p < 0.8f ? Mathf.Repeat(p * 4f, 1f) : -1f);
                        view.localPosition = hip + rig.PosOffset; view.localRotation = rig.RotOffset; Pose();
                        relC.Add(Grab(BakuQuarantine.Core.GameConfig.VFov(65f)));
                    }
                if (arms != null && System.Array.IndexOf(motionKeys, key) >= 0) motC.AddRange(CaptureMotion(d, pivot, view, arms, rig, gr, gl, styleL, () => { Bake(); return Grab(BakuQuarantine.Core.GameConfig.VFov(65f)); }));
                Object.DestroyImmediate(pivot.gameObject);
            }
            if (motC.Count > 0) Sheet(motC, 8, "Shots/fp_motion.jpg");
            Sheet(hipC, 5, "Shots/fp_hip.jpg"); Sheet(adsC, 5, "Shots/fp_ads.jpg"); if (relC.Count > 0) Sheet(relC, 6, "Shots/fp_reload.jpg");
            rtS.Release();
            // qumbara + bıçaq (Resources/Weapons/Equip) - oyundakı yerləşdirmə ilə təxminən eyni
            {
                var root = new GameObject("Equip").transform; root.SetParent(cam.transform, false);
                int found = 0;
                foreach (var (k, pos, rot) in new[] { ("frag", new Vector3(-0.12f, -0.08f, 0.32f), Quaternion.Euler(0, 30, 0)), ("knife", new Vector3(0.12f, -0.1f, 0.35f), Quaternion.Euler(10f, -40f, -20f)) })
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/Weapons/Equip/{k}.prefab");
                    if (pf == null) { Debug.Log("[BQ-SHOT] Equip yoxdur: " + k); continue; }
                    var g = (GameObject)Object.Instantiate(pf, root, false); g.transform.localPosition = pos; g.transform.localRotation = rot; found++;
                }
                if (found > 0) { RenderTo(cam, 1280, 720, "Shots/fp_equip.jpg", 88); Debug.Log($"[BQ-SHOT] Shots/fp_equip.jpg ({found} model)"); }
                Object.DestroyImmediate(root.gameObject);
            }
        }

        /// <summary>Hərəkət lentləri: oyundakı ViewMotion eyni addımla işlədilir (30 kadr/san), hər sətir 8 kadr.</summary>
        static List<Color32[]> CaptureMotion(BakuQuarantine.Core.WeaponDef d, Transform pivot, Transform view, BakuQuarantine.Player.FpArms arms, BakuQuarantine.Player.WeaponRig rig, Transform gr, Transform gl, BakuQuarantine.Player.GripStyle styleL, System.Func<Color32[]> grab)
        {
            var outC = new List<Color32[]>(); var mo = new BakuQuarantine.Player.ViewMotion(pivot); mo.Bind(d, view, null, arms, rig, gr, gl, styleL);
            Transform Prop(string k, Vector3 p, Quaternion q)
            {
                var root = new GameObject("Prop_" + k).transform; root.SetParent(pivot, false); var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/Weapons/Equip/{k}.prefab");
                if (pf != null) { var g = Object.Instantiate(pf, root, false).transform; g.localPosition = p; g.localRotation = q; }
                root.gameObject.SetActive(false); return root;
            }
            var knife = Prop("knife", BakuQuarantine.Player.ViewMotion.KnifeAt, BakuQuarantine.Player.ViewMotion.KnifeRot); var frag = Prop("frag", BakuQuarantine.Player.ViewMotion.FragAt, BakuQuarantine.Player.ViewMotion.FragRot);
            void Run(BakuQuarantine.Player.ViewAct act, bool sprint, float release, float swap, params float[] at)
            {
                var i = new BakuQuarantine.Player.ViewMotion.Input { Dt = 1f / 30f, Reload = -1f, Seg = -1f, Clip = 5, Sprint = sprint, Move = sprint ? 1f : 0f, Vel = sprint ? new Vector3(0f, 0f, 7.1f) : Vector3.zero };
                if (act != BakuQuarantine.Player.ViewAct.None) mo.Begin(act, act <= BakuQuarantine.Player.ViewAct.Punch ? knife : frag);
                float t = 0f; int k = 0; bool rel = false;
                while (k < at.Length)
                {
                    t += i.Dt; if (sprint) i.Step += i.Dt * 10.5f; if (release > 0f && t >= release && !rel) { rel = true; mo.Release(); }
                    i.Stow = 0f; i.Drawing = false; if (swap > 0f && t < BakuQuarantine.Player.ViewMotion.HolsterTime + BakuQuarantine.Player.ViewMotion.DrawTime) { i.Stow = BakuQuarantine.Player.ViewMotion.StowAt(t); i.Drawing = t >= BakuQuarantine.Player.ViewMotion.HolsterTime; }
                    mo.Tick(i); arms.Solve(); if (t >= at[k]) { outC.Add(grab()); k++; }
                }
                i.Sprint = false; i.Move = 0f; i.Vel = Vector3.zero; for (int j = 0; j < 60; j++) mo.Tick(i);
            }
            Run(BakuQuarantine.Player.ViewAct.Slash, false, 0f, 0f, 0.03f, 0.06f, 0.10f, 0.13f, 0.16f, 0.20f, 0.26f, 0.42f);
            Run(BakuQuarantine.Player.ViewAct.Chop, false, 0f, 0f, 0.03f, 0.06f, 0.10f, 0.13f, 0.16f, 0.20f, 0.26f, 0.42f);
            Run(BakuQuarantine.Player.ViewAct.Stab, false, 0f, 0f, 0.03f, 0.06f, 0.10f, 0.13f, 0.16f, 0.20f, 0.26f, 0.42f);
            Run(BakuQuarantine.Player.ViewAct.Frag, false, 0.6f, 0f, 0.10f, 0.16f, 0.20f, 0.26f, 0.45f, 0.66f, 0.73f, 0.80f);
            Run(BakuQuarantine.Player.ViewAct.None, true, 0f, 0f, 0.10f, 0.20f, 0.35f, 0.50f, 0.65f, 0.80f, 0.95f, 1.10f);
            Run(BakuQuarantine.Player.ViewAct.None, false, 0f, 1f, 0.06f, 0.13f, 0.20f, 0.26f, 0.32f, 0.38f, 0.44f, 0.52f);
            Object.DestroyImmediate(knife.gameObject); Object.DestroyImmediate(frag.gameObject);
            return outC;
        }

        // ================================================================== menyu ekranlarının kadrları
        static void CaptureMenus()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // KeyArt fayllarını import gözləmədən birbaşa oxu
            BakuQuarantine.UI.MenuBackdrop.TexLoader = k =>
            {
                var f = $"{KeyArtDir}/{k}.jpg";
                if (!File.Exists(f)) return null;
                var t = new Texture2D(2, 2, TextureFormat.RGB24, false);
                t.LoadImage(File.ReadAllBytes(f));
                return t;
            };
            BakuQuarantine.UI.MenuBackdrop.JsonLoader = k => { var f = $"{KeyArtDir}/{k}.json"; return File.Exists(f) ? File.ReadAllText(f) : null; };
            BakuQuarantine.UI.UiTween.Instant = true;
            var camGo = new GameObject("MenuCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            cam.orthographic = true; cam.nearClipPlane = 0.01f; cam.farClipPlane = 10f;
            const int MW = 2400, MH = 1080;                                   // 20:9 telefon
            cam.aspect = MW / (float)MH;

            // kamera bütün müddət öz render hədəfinə çəkir: kətanın ölçüsü (20:9) ondan hesablanır
            var rt = new RenderTexture(MW, MH, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            cam.targetTexture = rt;
            void Shot(string name)
            {
                Canvas.ForceUpdateCanvases();
                foreach (var b in Object.FindObjectsByType<BakuQuarantine.UI.MenuBackdrop>(FindObjectsSortMode.None)) b.Refresh();
                Canvas.ForceUpdateCanvases();
                cam.Render(); cam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(MW, MH, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, MW, MH), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes($"Shots/{name}.jpg", tex.EncodeToJPG(90));
                Object.DestroyImmediate(tex);
                Debug.Log("[BQ-SHOT] Shots/" + name + ".jpg");
            }

            var router = BakuQuarantine.Networking.LobbyUI.BuildMenu(cam);
            Shot("m01_main");
            router.Push(BakuQuarantine.Networking.LobbyUI.Solo); Shot("m02_solo");
            router.ResetTo(BakuQuarantine.Networking.LobbyUI.Main);
            router.Push(BakuQuarantine.Networking.LobbyUI.Settings); Shot("m03_settings");
            router.ResetTo(BakuQuarantine.Networking.LobbyUI.Main);
            router.Push(BakuQuarantine.Networking.LobbyUI.Online); Shot("m04_online");
            router.ResetTo(BakuQuarantine.Networking.LobbyUI.Main);
            router.Push(BakuQuarantine.Networking.LobbyUI.Controls); Shot("m05_controls");
            router.ResetTo(BakuQuarantine.Networking.LobbyUI.Main);
            Services.Simulate(true);                            // banka video bonusu və liderlər cədvəli düymələri də görünsün
            router.Push(BakuQuarantine.Networking.LobbyUI.Record); Shot("m08_record");
            if (Profile.Matches < 1) Profile.AddProgress(true, 1, 1, 5, 1, 0, 0, Profile.Today);      // başlanğıc bonusu ilk matçdan sonra görünür
            router.ResetTo(BakuQuarantine.Networking.LobbyUI.Main);
            router.Push(BakuQuarantine.Networking.LobbyUI.Solo); Shot("m02b_solo_ad");
            router.ResetTo(BakuQuarantine.Networking.LobbyUI.Main);
            router.Push(BakuQuarantine.Networking.LobbyUI.Online); Shot("m04b_online_ad");
            Services.Simulate(false);
            Object.DestroyImmediate(router.gameObject);

            var end = BakuQuarantine.UI.EndMatchUI.BuildPreview(cam);
            Shot("m09_end");
            foreach (var g in end) Object.DestroyImmediate(g);

            var load = BakuQuarantine.UI.LoadingScreen.BuildPreview(cam, Maps.Get(0), 0.62f);
            Shot("m06_loading");
            Object.DestroyImmediate(load);
            if (Maps.All.Length > 1)
            {
                load = BakuQuarantine.UI.LoadingScreen.BuildPreview(cam, Maps.Get(1), 0.3f);
                Shot("m07_loading_may28");
                Object.DestroyImmediate(load);
            }
            BakuQuarantine.UI.UiTween.Instant = false;
            cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt);
            Object.DestroyImmediate(camGo);
        }

        [System.Serializable] class TownView { public string name; public float px, py, pz, lx, ly, lz; }
        [System.Serializable] class TownViews { public TownView[] views; }

        /// <summary>Yeni üslublu xəritənin seçilmiş baxışları (Blender: icheri.py VIEWS), High və Low.</summary>
        static void AddTownViews(List<(string name, Vector3 pos, Vector3 look)> shots, bool may28 = false)
        {
            string f = $"Assets/Models/Town/{(may28 ? "May28" : "Icheri")}.json"; if (!File.Exists(f)) return;
            foreach (var v in JsonUtility.FromJson<TownViews>(File.ReadAllText(f)).views) shots.Add((v.name, new Vector3(v.px, v.py, v.pz), new Vector3(v.lx, v.ly, v.lz)));
        }

        /// <summary>CI town=1: yalnız İçərişəhərin seçilmiş baxışları.</summary>
        public static void TownBatch()
        {
            try
            {
                Directory.CreateDirectory("Shots"); foreach (var f in Directory.GetFiles("Shots")) File.Delete(f);
                bool may = System.Environment.GetEnvironmentVariable("BQ_TOWNMAP") == "may28"; EditorSceneManager.OpenScene(may ? "Assets/Scenes/03_Map_28May.unity" : "Assets/Scenes/02_Map_Icherisheher.unity", OpenSceneMode.Single);
                foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) ps.Simulate(6f, true, true);
                var preview = GameObject.Find("PreviewCamera"); if (preview) preview.SetActive(false);
                var go = new GameObject("ShotCamera"); var cam = go.AddComponent<Camera>(); cam.fieldOfView = 68f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 300f; var acd = cam.GetUniversalAdditionalCameraData(); acd.renderPostProcessing = true; acd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; acd.requiresDepthTexture = true; Shader.SetGlobalFloat("_BQSoftParticles", 1f);
                var shots = new List<(string name, Vector3 pos, Vector3 look)>(); AddTownViews(shots, may);
                foreach (var q in new[] { "High", "Low" })
                {
                    QualitySettings.SetQualityLevel(System.Array.IndexOf(QualitySettings.names, q), true); BakuQuarantine.World.TownSurface.Apply(); TierLook(cam); int n = 0;
                    foreach (var s in shots) { if (q == "Low" && n++ % 4 != 0) continue; go.transform.position = s.pos; go.transform.rotation = Quaternion.LookRotation(s.look - s.pos); NearLamps(cam); Save(cam, $"Shots/{s.name}_{q}.jpg"); }
                }
                CaptureViewmodels();
                EditorApplication.Exit(0);
            }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static void CaptureScene(string scenePath, string prefix)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            // partikülləri (od, tüstü) bir neçə saniyəlik vəziyyətə gətir
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                ps.Simulate(6f, true, true);
            var preview = GameObject.Find("PreviewCamera");
            if (preview) preview.SetActive(false);

            var camGo = new GameObject("ShotCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = BakuQuarantine.Core.GameConfig.VFov(65f); cam.nearClipPlane = 0.05f; cam.farClipPlane = 450f;
            var acd = cam.GetUniversalAdditionalCameraData();
            acd.renderPostProcessing = true;
            acd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            acd.requiresDepthTexture = true;
            Shader.SetGlobalFloat("_BQSoftParticles", 1f);               // runtime-da QualityAutoSelector qoyur (High/Ultra)

            // menyu/yükləmə fonu üçün kino kadrları (ən yüksək keyfiyyət)
            try { CaptureKeyArt(Maps.ByScene(Path.GetFileNameWithoutExtension(scenePath)).Key, cam); }
            catch (System.Exception e) { Debug.LogWarning("[BQ-SHOT] KeyArt alınmadı: " + e); }

            var shots = new List<(string name, Vector3 pos, Vector3 look)>();
            var sp = MapMarkers.First("PlayerSpawn_1");
            Vector3 eye = Vector3.up * 1.62f;
            if (sp) shots.Add(("01_spawn", sp.position + eye, MapMarkers.RoutePoint(0.12f) + Vector3.up * 1.5f));
            foreach (var f in new[] { 0.2f, 0.35f, 0.5f, 0.65f, 0.8f, 0.9f })
                shots.Add(($"0{shots.Count + 1}_route_{(int)(f * 100)}", MapMarkers.RoutePoint(f) + eye, MapMarkers.RoutePoint(f + 0.06f) + Vector3.up * 1.5f));
            if (MapMarkers.Loops.Count > 0)                      // arxa küçə (dairəvi yol)
                foreach (var f in new[] { 10.1f, 10.4f, 10.6f, 10.8f, 20.15f })
                    shots.Add(($"loop_{(int)(f * 100)}", MapMarkers.PathPoint(f) + eye, MapMarkers.PathPoint(f + 0.08f) + Vector3.up * 1.5f));
            var tower = MapMarkers.First("ExtractionZone");
            if (tower) shots.Add(("08_square", tower.position + new Vector3(0, 1.62f, 0) - (MapMarkers.RoutePoint(1f) - tower.position).normalized * 6f, MapMarkers.RoutePoint(1f) + Vector3.up * 12f));
            // yaxın plan: perk avtomatı, sirli sandıq, Qoşa Qala, məscid
            void Near(string key, Transform tr)
            {
                if (tr == null || shots.Exists(q => q.name == key)) return;
                shots.Add((key, tr.position + tr.forward * 2.6f + tr.right * 0.6f + eye, tr.position + tr.forward * 0.5f + Vector3.up * 1.1f));
            }
            Near("10_perk", Object.FindObjectsByType<BakuQuarantine.World.PerkMachine>(FindObjectsSortMode.None).FirstOrDefault()?.transform);
            Near("11_box", Object.FindObjectsByType<BakuQuarantine.World.MysteryBoxSpot>(FindObjectsSortMode.None).FirstOrDefault()?.transform);
            Near("14_window", Object.FindObjectsByType<BakuQuarantine.World.BarricadeWindow>(FindObjectsSortMode.None).FirstOrDefault()?.transform);
            Near("15_pap", Object.FindObjectsByType<BakuQuarantine.World.UpgradeForge>(FindObjectsSortMode.None).FirstOrDefault()?.transform);
            Near("16_wallbuy", Object.FindObjectsByType<BakuQuarantine.World.WallBuy>(FindObjectsSortMode.None).FirstOrDefault()?.transform);
            // tapşırıq obyektləri işlək halda: oyanmış daş şir, yanan məşəl, ocaq, Təbərzin, yanğın tələsinin klapanı
            var lion = Object.FindObjectsByType<BakuQuarantine.World.LionHead>(FindObjectsSortMode.None).OrderBy(x => x.Index).FirstOrDefault();
            if (lion) { lion.Eyes.SetActive(true); lion.Glow.enabled = true; lion.Jaw.localRotation = Quaternion.Euler(18f, 0, 0); shots.Add(("22_lion", lion.transform.position + lion.transform.forward * 2.0f + lion.transform.right * 0.5f + eye, lion.transform.position + Vector3.up * 1.7f)); }
            var torch = Object.FindObjectsByType<BakuQuarantine.World.QuestTorch>(FindObjectsSortMode.None).OrderBy(x => x.Index).FirstOrDefault();
            if (torch) { torch.Ember.SetActive(true); torch.Glow.enabled = true; shots.Add(("23_torch", torch.transform.position + torch.transform.forward * 2.4f + torch.transform.right * 0.4f + eye, torch.transform.position + Vector3.up * 2.0f)); }
            var hearth = Object.FindObjectsByType<BakuQuarantine.World.EggRitual>(FindObjectsSortMode.None).FirstOrDefault(x => x.Path == 2);
            if (hearth) { hearth.Circle.gameObject.SetActive(true); hearth.Glow.enabled = true; hearth.Glow.intensity = 3.5f; Near("24_hearth", hearth.transform); }
            var egg = Object.FindObjectsByType<BakuQuarantine.World.EggRitual>(FindObjectsSortMode.None).FirstOrDefault(x => x.Path != 2);
            if (egg) Near("27_ritual", egg.transform);
            Near("28_seal", Object.FindObjectsByType<BakuQuarantine.World.EggSeal>(FindObjectsSortMode.None).FirstOrDefault(x => x.Index == 0)?.transform);
            var axe = Object.FindFirstObjectByType<BakuQuarantine.World.AxeStand>();
            if (axe) { Gadgets.BuildAxe(axe.Slot); axe.Glow.enabled = true; Near("25_axe", axe.transform); }
            Near("26_firetrap", Object.FindObjectsByType<BakuQuarantine.World.ElectricTrap>(FindObjectsSortMode.None).FirstOrDefault(x => x.Fire)?.transform);
            // real abidələr (Blender spec faylındakı Landmark_* markerləri): marşrutun ən yaxın nöqtəsindən baxış
            int li = 0;
            foreach (var lm in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith("Landmark_")).OrderBy(t => t.name))
            {
                if (li >= 4) break;
                Vector3 best = MapMarkers.RoutePoint(0f); float bd = float.MaxValue;
                for (int k = 0; k <= 100; k++)
                {
                    var rp = MapMarkers.RoutePoint(k / 100f); float dd = (rp - lm.position).sqrMagnitude;
                    if (dd < bd) { bd = dd; best = rp; }
                }
                if (bd < 16f) best += (best - lm.position).normalized * 6f;
                shots.Add(($"12_{lm.name.Substring(9).ToLowerInvariant()}", best + eye, lm.position + Vector3.up * 5f));
                li++;
            }
            // zombilər (səhnədə yalnız runtime-da olur; kadr üçün prefabdan 3 nüsxə qoyulur)
            var zp = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie.prefab");
            var bp = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/BossZombie.prefab");
            if (zp != null)
            {
                Vector3 a = MapMarkers.RoutePoint(0.28f), b = MapMarkers.RoutePoint(0.31f);
                var dir = (b - a); dir.y = 0; dir.Normalize();
                var side = Vector3.Cross(Vector3.up, dir);
                // oyundakı kimi: import olunmuş Mixamo zombi modeli + öz Animator-u (yeriş/qaçış pozası nümunə götürülür).
                // Model yoxdursa primitiv yer tutucu (əvvəlki kimi qolları irəli).
                var zset = ArtLibrary.ZombieModels();
                for (int k = 0; k < 3; k++)
                {
                    var pos = b + side * (k - 1) * 1.1f + dir * k * 0.8f; var rot = Quaternion.LookRotation(-dir);
                    if (zset.Length > 0)
                    {
                        var src = zset[k % zset.Length];
                        var m = (GameObject)Object.Instantiate(src, pos, rot);
                        foreach (var mb in m.GetComponentsInChildren<MonoBehaviour>()) mb.enabled = false;
                        var an = m.GetComponentInChildren<Animator>();
                        string info = "animator yox";
                        if (an != null)
                        {
                            an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                            an.Rebind();
                            if (an.runtimeAnimatorController != null) an.SetInteger("Gait", k == 2 ? 1 : 0);
                            for (int u = 0; u < 15; u++) an.Update(0.04f + k * 0.017f);
                            var st = an.GetCurrentAnimatorClipInfo(0);
                            info = $"controller={(an.runtimeAnimatorController ? an.runtimeAnimatorController.name : "yox")}, avatar={(an.avatar && an.avatar.isValid ? "OK" : "YOX")}, klip={(st.Length > 0 && st[0].clip ? st[0].clip.name : "yox")}";
                        }
                        var mats = m.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).Where(x => x != null).Distinct().ToArray();
                        string tex = string.Join(", ", mats.Take(3).Select(x => $"{x.name}:{(x.HasProperty("_BaseMap") && x.GetTexture("_BaseMap") ? "tekstura" : "TEKSTURASIZ")}"));
                        Debug.Log($"[BQ-SHOT] Zombi modeli {src.name}: {info}; materiallar: {tex}");
                        continue;
                    }
                    var pf = k == 2 && bp != null ? bp : zp;
                    var z = (GameObject)Object.Instantiate(pf, pos, rot);
                    foreach (var mb in z.GetComponentsInChildren<MonoBehaviour>()) mb.enabled = false;
                    var arms = z.GetComponentsInChildren<Transform>().Where(t => t.name == "ArmL" || t.name == "ArmR");
                    foreach (var t in arms) t.localRotation = Quaternion.Euler(-80f + k * 6f, 0, 0);
                }
                shots.Add(("13_zombies", a + Vector3.up * 1.62f, b + Vector3.up * 1.2f));
            }
            // xarici yüksək poliqonlu modellər: marşruta ən yaxın maşın və fənər (yaxın plan)
            void AssetShot(string key, string prefixName, float dist, float h)
            {
                Transform bestT = null; float bd2 = float.MaxValue;
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith(prefixName)))
                    for (int k = 0; k <= 50; k++)
                    {
                        float dd = (MapMarkers.RoutePoint(k / 50f) - t.position).sqrMagnitude;
                        if (dd < bd2) { bd2 = dd; bestT = t; }
                    }
                if (bestT == null) return;
                var b3 = bestT.GetComponentInChildren<Renderer>()?.bounds ?? new Bounds(bestT.position, Vector3.one);
                var dir2 = (bestT.right + bestT.forward * 0.6f).normalized;
                shots.Add((key, b3.center + dir2 * dist + Vector3.up * h, b3.center));
            }
            // içəri girilən otaqlar (klassik daxili zonaları): qapının çölündən içəri baxış
            for (int k = 0; k < 2; k++)
            {
                var io = GameObject.Find("Interior_" + k); var il = GameObject.Find("LampLight_int" + k);
                if (io && il) shots.Add(($"21_interior{k}", io.transform.position, new Vector3(il.transform.position.x, 1.3f, il.transform.position.z)));
            }
            AssetShot("17_car", "A_car_", 5.5f, 0.6f);
            AssetShot("18_lamp", "A_lamp_", 3.0f, -0.6f);
            AssetShot("19_military", "A_military_", 8f, 1.0f);
            AssetShot("20_tree", "A_tree_", 9f, -1.5f);
            AddTownViews(shots, prefix != "");
            var mid = MapMarkers.RoutePoint(0.5f);
            shots.Add(("09_aerial", mid + new Vector3(-90, 110, -90), mid));

            for (int q = 0; q < QualitySettings.names.Length; q++)
            {
                string qn = QualitySettings.names[q];
                if (qn != "High" && qn != "Low") continue;
                QualitySettings.SetQualityLevel(q, true); BakuQuarantine.World.TownSurface.Apply(); TierLook(cam);
                foreach (var s in shots)
                {
                    if (qn == "Low" && !s.name.StartsWith("01") && !s.name.StartsWith("05")) continue;
                    camGo.transform.position = s.pos;
                    camGo.transform.rotation = Quaternion.LookRotation(s.look - s.pos); NearLamps(cam);
                    Save(cam, $"Shots/{prefix}{s.name}_{qn}.jpg");
                }
                // toxunma UI-ı (yalnız İçərişəhər, High): 2-ci marşrut nöqtəsindən
                if (qn == "High" && prefix == "" && shots.Count > 1)
                {
                    var s2 = shots[1];
                    camGo.transform.position = s2.pos;
                    camGo.transform.rotation = Quaternion.LookRotation(s2.look - s2.pos);
                    try { SaveTouchUi(cam, "Shots/00_ui_touch.jpg"); }
                    catch (System.Exception e) { Debug.LogWarning("[BQ-SHOT] UI kadrı alınmadı: " + e.Message); }
                }
            }
            Object.DestroyImmediate(camGo);
        }

        /// <summary>Toxunma idarəetməsinin (Böyük Qayıdış düzülüşü) xəritə fonunda kadrı.</summary>
        static void SaveTouchUi(Camera cam, string path)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            cam.targetTexture = rt;
            var ui = BakuQuarantine.UI.TouchControlsUI.BuildPreview(cam);
            cam.Render(); cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            File.WriteAllBytes(path, tex.EncodeToJPG(90));
            Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
            Object.DestroyImmediate(ui);
            foreach (var g in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None)) if (g != null && (g.name == "TouchPreview" || g.name == "EventSystem")) Object.DestroyImmediate(g);
            BakuQuarantine.UI.TouchControlsUI.Preview = false;
            Debug.Log("[BQ-SHOT] " + path);
        }

        /// <summary>Kadr telefondakı səviyyəni göstərsin (oyunda bunu QualityAutoSelector və TierVisuals edir). Əvvəl Low kadrlarında lampa halosu görünmürdü:
        /// Low-da dərinlik teksturası yoxdur, şeyder isə onu oxuyub parıltını sıfıra endirirdi.</summary>
        internal static void TierLook(Camera cam)
        {
            var t = BakuQuarantine.Core.PerfTiers.Current;
            cam.GetUniversalAdditionalCameraData().requiresDepthTexture = t.SoftParticles; Shader.SetGlobalFloat("_BQSoftParticles", t.SoftParticles ? 1f : 0f);
            var at = GameObject.Find("Atmosphere");
            if (at) foreach (var (n, on) in new[] { ("LampCones", t.Cones), ("Mist", t.Mist) }) { var x = at.transform.Find(n); if (x) x.gameObject.SetActive(on); }
            foreach (var v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None))
            {
                if (!v.isGlobal || v.sharedProfile == null) continue;
                var p = v.profile;                                   // nüsxə: asset dəyişmir
                if (p.TryGet(out Bloom b)) b.active = t.Bloom;
                if (p.TryGet(out FilmGrain g)) g.active = t.FilmGrain;
            }
        }

        /// <summary>Eyni anda yanan titrək lampa sayı səviyyənin büdcəsi qədərdir (oyunda LightBudget).</summary>
        internal static void NearLamps(Camera cam)
        {
            int i = 0, max = BakuQuarantine.Core.PerfTiers.Current.Lights;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(x => x.name.StartsWith("LampFlicker_")).OrderBy(x => (x.transform.position - cam.transform.position).sqrMagnitude).ToList()) l.enabled = i++ < max;
        }

        static void Save(Camera cam, string path)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            cam.targetTexture = rt;
            BakuQuarantine.World.FaceCamera.FaceAll(cam.transform.position);   // play rejimi yoxdur - yazıları əl ilə kameraya çevir
            cam.Render();
            cam.Render();                 // ikinci kadr: temporal effektlər/şəkil sabitləşsin
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            File.WriteAllBytes(path, tex.EncodeToJPG(88));
            Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
            Debug.Log("[BQ-SHOT] " + path);
        }
    }
}
