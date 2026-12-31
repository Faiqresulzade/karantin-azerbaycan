// Karantin Azərbaycan - bir kadrın qiyməti: eyni baxışlar proqram renderi ilə çəkilir, hər dəfə bir şey söndürülür. Mütləq millisaniyə telefona aid deyil,
// NİSBƏT aiddir: hansı hissə nə qədər hesab aparır (telefonu qızdıran budur). Üstəlik açıq keçidlərin hər iki tərəfdən kadrı (Shots/doors_*.jpg).
// CI: ci/unity.trigger-də town=1 cost=1   -executeMethod BakuQuarantine.EditorGame.PerfCost.RunBatch -quit (xvfb, OpenGL)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BakuQuarantine.EditorGame
{
    public static class PerfCost
    {
        const int W = 975, H = 450;                                                          // High-ın 900p kadrının dörddə biri (19.5:9)

        public static void RunBatch()
        {
            try
            {
                Directory.CreateDirectory("Shots");
                bool may = Environment.GetEnvironmentVariable("BQ_TOWNMAP") == "may28";
                string scene = may ? "Assets/Scenes/03_Map_28May.unity" : "Assets/Scenes/02_Map_Icherisheher.unity";
                PerfTools.BakeOcclusion();
                EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
                Doors(may ? "may28" : "icheri");
                Cost(may ? "may28" : "icheri");
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static Camera Cam()
        {
            var go = new GameObject("CostCam"); var cam = go.AddComponent<Camera>(); cam.fieldOfView = 62f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 300f; cam.allowHDR = true;
            var d = cam.GetUniversalAdditionalCameraData(); d.renderPostProcessing = true; d.renderShadows = true; return cam;
        }

        static void Level(Camera cam, int q)
        {
            QualitySettings.SetQualityLevel(q, true); TownSurface.Apply(); ShotCapture.TierLook(cam);
            var t = PerfTiers.Current; var c = new float[32]; c[Layers.Decor] = t.DecorCull; c[Layers.Props] = t.PropsCull; c[Layers.Foliage] = t.FoliageCull; cam.layerCullDistances = c; cam.farClipPlane = t.FarClip;
            var u = cam.GetUniversalAdditionalCameraData(); u.renderPostProcessing = true; u.antialiasing = t.Fxaa ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
        }

        // ---------------------------------------------------------------- açıq keçidlər
        static void Doors(string key)
        {
            var bars = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith("Barricade_Zone")).OrderBy(t => t.name).ToList();
            var cam = Cam(); Level(cam, 2); foreach (var b in bars) b.gameObject.SetActive(false);
            const int w = 800, h = 450; var sheet = new Texture2D(w * 4, h * bars.Count, TextureFormat.RGB24, false); var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32); cam.targetTexture = rt;
            for (int i = 0; i < bars.Count; i++)
                for (int k = 0; k < 4; k++)
                {
                    var b = bars[i]; var f = b.forward * (k % 2 == 0 ? 1f : -1f); var p = b.position + f * (k < 2 ? 5.5f : 1.6f);
                    if (Physics.Raycast(b.position + Vector3.up * 1.2f, f, out var hw, 6f, 1 << Layers.Environment, QueryTriggerInteraction.Ignore)) p = b.position + f * Mathf.Min((p - b.position).magnitude, hw.distance - 0.4f);
                    float y = Physics.Raycast(new Vector3(p.x, b.position.y + 1.4f, p.z), Vector3.down, out var hf, 4f, 1 << Layers.Environment, QueryTriggerInteraction.Ignore) ? hf.point.y : b.position.y;
                    cam.transform.SetPositionAndRotation(new Vector3(p.x, y + 1.65f, p.z), Quaternion.LookRotation(-f)); ShotCapture.NearLamps(cam); cam.Render(); cam.Render();
                    var prev = RenderTexture.active; RenderTexture.active = rt; sheet.ReadPixels(new Rect(0, 0, w, h), k * w, (bars.Count - 1 - i) * h); RenderTexture.active = prev;
                }
            sheet.Apply(); File.WriteAllBytes($"Shots/doors_{key}.jpg", sheet.EncodeToJPG(86)); cam.targetTexture = null; rt.Release();
            foreach (var b in bars) b.gameObject.SetActive(true);
            Debug.Log("[BQ-COST] keçidlər: " + string.Join(", ", bars.Select(b => b.name)));
            UnityEngine.Object.DestroyImmediate(cam.gameObject);
        }

        // ---------------------------------------------------------------- qiymət
        static UniversalRenderPipelineAsset Urp => (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        static void Set(string prop, int v) { var so = new SerializedObject(Urp); var p = so.FindProperty(prop); if (p == null) { Debug.LogWarning("[BQ-COST] yoxdur: " + prop); return; } if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = v != 0; else p.intValue = v; so.ApplyModifiedPropertiesWithoutUndo(); }
        static int Get(string prop) { var p = new SerializedObject(Urp).FindProperty(prop); return p == null ? 0 : p.propertyType == SerializedPropertyType.Boolean ? (p.boolValue ? 1 : 0) : p.intValue; }
        static UniversalRendererData Rd() { var p = new SerializedObject(Urp).FindProperty("m_RendererDataList"); return p.GetArrayElementAtIndex(0).objectReferenceValue as UniversalRendererData; }

        static void Cost(string key)
        {
            var cam = Cam(); var views = new List<(Vector3 p, Vector3 look)>();
            var route = MapMarkers.Route; var loops = MapMarkers.Find("Loop_");
            void Add(IList<Vector3> l, int n) { for (int i = 0; i < n && l.Count > 3; i++) { int a = Mathf.Clamp(Mathf.RoundToInt((i + 0.5f) / n * (l.Count - 2)), 0, l.Count - 2); views.Add((l[a] + Vector3.up * 1.6f, l[a + 1] + Vector3.up * 1.7f)); } }
            Add(route, 5); Add(loops.Select(t => t.position).ToList(), 3);
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32); cam.targetTexture = rt; var px = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var fx = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.sharedMaterial != null && r.sharedMaterial.renderQueue > 2900).ToList();
            float Measure()
            {
                double sum = 0; var sw = new System.Diagnostics.Stopwatch();
                foreach (var (p, look) in views)
                {
                    cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(look - p)); ShotCapture.NearLamps(cam); double best = 1e9;
                    for (int k = 0; k < 4; k++)
                    {
                        sw.Restart(); cam.Render(); var prev = RenderTexture.active; RenderTexture.active = rt; px.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = prev; sw.Stop();
                        if (k > 0) best = Math.Min(best, sw.Elapsed.TotalMilliseconds);
                    }
                    sum += best;
                }
                return (float)(sum / views.Count);
            }
            void Hq(bool on) { if (on) { TownSurface.Apply(); return; } Shader.DisableKeyword("_BQ_SURF_HQ"); Shader.SetGlobalVector("_BQNear", new Vector4(8f, 1f / 3.5f, 512f, 1.4f)); }
            void Feature(string n, bool on) { foreach (var f in Rd().rendererFeatures) if (f != null && f.name == n) f.SetActive(on); Rd().SetDirty(); }
            void With(string name, float full, Action on, Action off)
            {
                on(); float t = Measure(); off();
                Debug.Log($"[BQ-COST] {key} | {name}: {t:0} ms, kadrın {(full - t) / full * 100f:0}%-i qənaət");
            }
            Split(key, cam, Measure, 0); if (LightmapSettings.lightmaps.Length > 0) Split(key, cam, Measure, 2);
            if (Environment.GetEnvironmentVariable("BQ_COST") == "2") return;                 // cost=2: yalnız hissələrə bölmə
            foreach (int q in new[] { 2, 3 })
            {
                Level(cam, q); float full = Measure(), again = Measure(); full = Mathf.Min(full, again);
                Debug.Log($"[BQ-COST] {key} | ===== {QualitySettings.names[q]} bütöv: {full:0} ms ({views.Count} baxış, {W}x{H}, təkrar {again:0}), kölgə rejimi {QualitySettings.shadowmaskMode}, lightmap {LightmapSettings.lightmaps.Length}");
                With("səthin yaxın plan şeyderi Medium kimi", full, () => Hq(false), () => Hq(true));
                int al = Get("m_AdditionalLightsPerObjectLimit"); With("əlavə işıq 3", full, () => Set("m_AdditionalLightsPerObjectLimit", 3), () => Set("m_AdditionalLightsPerObjectLimit", al)); With("əlavə işıq 0", full, () => Set("m_AdditionalLightsPerObjectLimit", 0), () => Set("m_AdditionalLightsPerObjectLimit", al));
                With("yumşaq kölgə yox", full, () => Set("m_SoftShadowsSupported", 0), () => Set("m_SoftShadowsSupported", 1)); With("kölgə yox", full, () => Set("m_MainLightShadowsSupported", 0), () => Set("m_MainLightShadowsSupported", 1));
                With("kölgə xəritəsi 1024", full, () => Set("m_MainLightShadowmapResolution", 1024), () => Set("m_MainLightShadowmapResolution", 2048));
                With("post-effekt yox", full, () => cam.GetUniversalAdditionalCameraData().renderPostProcessing = false, () => cam.GetUniversalAdditionalCameraData().renderPostProcessing = true);
                With("şəffaf və hissəcik yox", full, () => { foreach (var r in fx) if (r) r.enabled = false; }, () => { foreach (var r in fx) if (r) r.enabled = true; });
                With("dekal yox", full, () => Feature("Decals", false), () => Feature("Decals", true));
                With("dərinlik əvvəl (depth priming)", full, () => Rd().depthPrimingMode = DepthPrimingMode.Forced, () => Rd().depthPrimingMode = DepthPrimingMode.Disabled);
                With("dərinlik teksturası yox", full, () => { cam.GetUniversalAdditionalCameraData().requiresDepthTexture = false; Set("m_RequireDepthTexture", 0); }, () => { cam.GetUniversalAdditionalCameraData().requiresDepthTexture = true; Set("m_RequireDepthTexture", 1); });
                if (q == 3)
                {
                    With("SSAO yox", full, () => Feature("SSAO", false), () => Feature("SSAO", true)); With("MSAA yox", full, () => Urp.msaaSampleCount = 1, () => Urp.msaaSampleCount = 2);
                    With("statik kölgə yalnız maskadan", full, () => QualitySettings.shadowmaskMode = ShadowmaskMode.Shadowmask, () => QualitySettings.shadowmaskMode = ShadowmaskMode.DistanceShadowmask);
                }
            }
            Level(cam, 1); Debug.Log($"[BQ-COST] {key} | ===== Medium bütöv: {Measure():0} ms (eyni çözünürlük)");
            Level(cam, 0); Debug.Log($"[BQ-COST] {key} | ===== Low bütöv: {Measure():0} ms (eyni çözünürlük)");
            cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(cam.gameObject);
        }

        /// <summary>Kadr hansı şeyderə, materiala və sistemə gedir: hamısı növbə ilə ən sadə materialla əvəz olunur (Low səviyyəsində, əlavə effektlər qarışmasın).</summary>
        static void Split(string key, Camera cam, Func<float> measure, int level)
        {
            void L(string x) => Debug.Log($"[BQ-COST] {key} | bölgü {QualitySettings.names[level]} | {x}");
            Level(cam, level); float full = Mathf.Min(measure(), measure()); L($"bütöv {full:0} ms, lightmap {LightmapSettings.lightmaps.Length}, zond {UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None).Length}");
            foreach (var d in LightmapSettings.lightmaps) L($"lightmap {d.lightmapColor?.width} {d.lightmapColor?.graphicsFormat}, istiqamət {d.lightmapDir?.graphicsFormat}, maska {d.shadowMask?.graphicsFormat}");
            void With(string name, Action on, Action off) { on(); float t = measure(); off(); L($"{name}: {full - t:0} ms ({(full - t) / full * 100f:0}%)"); }
            var rs = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.gameObject.activeInHierarchy).ToList();
            var plain = new Material(Shader.Find("Universal Render Pipeline/Unlit")); plain.SetColor("_BaseColor", new Color(0.1f, 0.1f, 0.1f));
            With("səma", () => cam.clearFlags = CameraClearFlags.SolidColor, () => cam.clearFlags = CameraClearFlags.Skybox);
            With("lightmap", () => { foreach (var r in rs) { _lm[r] = r.lightmapIndex; r.lightmapIndex = 65535; } }, () => { foreach (var r in rs) r.lightmapIndex = _lm[r]; });
            var lms = LightmapSettings.lightmaps;
            if (lms.Length > 0)
            {
                With("lightmap istiqaməti", () => LightmapSettings.lightmapsMode = LightmapsMode.NonDirectional, () => LightmapSettings.lightmapsMode = LightmapsMode.CombinedDirectional);
                With("kölgə maskası", () => LightmapSettings.lightmaps = lms.Select(d => new LightmapData { lightmapColor = d.lightmapColor, lightmapDir = d.lightmapDir }).ToArray(), () => LightmapSettings.lightmaps = lms);
                With("lightmap 8 bit olsa (proqram renderinin öz qiyməti)", () => LightmapSettings.lightmaps = lms.Select(d => new LightmapData { lightmapColor = Flat8(d.lightmapColor), lightmapDir = d.lightmapDir, shadowMask = d.shadowMask }).ToArray(), () => LightmapSettings.lightmaps = lms);
            }
            int bl = Get("m_ReflectionProbeBlending"), bx = Get("m_ReflectionProbeBoxProjection"); L($"zond qarışığı {bl}, qutu proyeksiyası {bx}");
            With("zond qarışığı", () => Set("m_ReflectionProbeBlending", 0), () => Set("m_ReflectionProbeBlending", bl)); With("zond qutu proyeksiyası", () => Set("m_ReflectionProbeBoxProjection", 0), () => Set("m_ReflectionProbeBoxProjection", bx));
            With("dərinlik əvvəl (artıq rəngləmə)", () => Rd().depthPrimingMode = DepthPrimingMode.Forced, () => Rd().depthPrimingMode = DepthPrimingMode.Disabled);
            With("əks olunma zondu", () => { foreach (var r in rs) { _rp[r] = r.reflectionProbeUsage; r.reflectionProbeUsage = ReflectionProbeUsage.Off; } }, () => { foreach (var r in rs) r.reflectionProbeUsage = _rp[r]; });
            With("işıq zondu", () => { foreach (var r in rs) { _lp[r] = r.lightProbeUsage; r.lightProbeUsage = LightProbeUsage.Off; } }, () => { foreach (var r in rs) r.lightProbeUsage = _lp[r]; });
            With("duman", () => RenderSettings.fog = false, () => RenderSettings.fog = true);
            With("occlusion culling (mənfi - qənaət verir)", () => cam.useOcclusionCulling = false, () => cam.useOcclusionCulling = true);
            int mask = cam.cullingMask; With("bütün obyektlər", () => cam.cullingMask = 0, () => cam.cullingMask = mask);
            var mats = rs.ToDictionary(r => r, r => r.sharedMaterials);
            void Swap(Func<Material, bool> which) { foreach (var kv in mats) if (kv.Value.Any(m => m != null && which(m))) kv.Key.sharedMaterials = kv.Value.Select(m => m != null && which(m) ? plain : m).ToArray(); }
            void Back() { foreach (var kv in mats) kv.Key.sharedMaterials = kv.Value; }
            With("bütün materiallar sadə (qalan: üçbucaq və çəkiliş)", () => Swap(m => true), Back);
            var top = new List<(float ms, string n)>();
            foreach (var sh in mats.Values.SelectMany(m => m).Where(m => m != null).Select(m => m.shader).Distinct().ToList())
            { Swap(m => m.shader == sh); float t = measure(); Back(); top.Add((full - t, sh.name)); }
            foreach (var (ms, n) in top.OrderByDescending(x => x.ms).Take(8)) L($"şeyder {n}: {ms:0} ms ({ms / full * 100f:0}%)");
            var heavy = top.OrderByDescending(x => x.ms).First().n; var all = mats.Values.SelectMany(m => m).Where(m => m != null && m.shader.name == heavy).Distinct().ToList(); top.Clear();
            foreach (var m0 in all) { Swap(m => m == m0); float t = measure(); Back(); top.Add((full - t, m0.name)); }
            foreach (var (ms, n) in top.OrderByDescending(x => x.ms).Take(12)) L($"material {n} [{heavy}]: {ms:0} ms ({ms / full * 100f:0}%)");
            foreach (var r in rs) r.sharedMaterials = mats[r];
        }
        static Texture2D Flat8(Texture2D src) { var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true, true); var c = new Color32[src.width * src.height]; for (int i = 0; i < c.Length; i++) c[i] = new Color32(60, 50, 40, 255); t.SetPixels32(c); t.Apply(true); return t; }
        static readonly Dictionary<Renderer, int> _lm = new Dictionary<Renderer, int>(); static readonly Dictionary<Renderer, ReflectionProbeUsage> _rp = new Dictionary<Renderer, ReflectionProbeUsage>(); static readonly Dictionary<Renderer, LightProbeUsage> _lp = new Dictionary<Renderer, LightProbeUsage>();
    }
}
