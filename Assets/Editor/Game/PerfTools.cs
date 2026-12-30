// Baku Quarantine - performans alətləri (CI):
//  BakeOcclusionBatch - hər xəritə üçün statik occlusion culling (binaların arxasında qalan hər şey çəkilmir)
//  AuditBatch         - hər xəritə və keyfiyyət səviyyəsi üçün marşrut boyu baxış nöqtələrindən: görünən üçbucaq,
//                       çəkiliş (draw call), kölgə keçidi üçbucaqları, görünən işıqlar, hissəcik sistemləri; ən ağır
//                       obyektlərin siyahısı. Telefonda ölçmədən əvvəl hansı hissənin ağır olduğunu rəqəmlə göstərir.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BakuQuarantine.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BakuQuarantine.EditorGame
{
    public static class PerfTools
    {
        static string[] MapScenes() => Directory.Exists("Assets/Scenes")
            ? Directory.GetFiles("Assets/Scenes", "0*_Map_*.unity").Select(p => p.Replace('\\', '/')).OrderBy(p => p, StringComparer.Ordinal).ToArray()
            : new string[0];

        // ================================================================== occlusion culling
        [MenuItem("Baku Quarantine/Performans/Occlusion culling bake")]
        public static void BakeOcclusion()
        {
            foreach (var path in MapScenes())
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                StaticOcclusionCulling.smallestOccluder = 4f;     // m: küçə binaları üçün kifayətdir, data kiçik qalır
                StaticOcclusionCulling.smallestHole = 0.3f;       // qapı/pəncərə boşluqlarından görünmə saxlanır
                StaticOcclusionCulling.backfaceThreshold = 100f;
                int occluders = 0;
                foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    if (GameObjectUtility.AreStaticEditorFlagsSet(r.gameObject, StaticEditorFlags.OccluderStatic)) occluders++;
                var t0 = DateTime.Now;
                bool ok = StaticOcclusionCulling.Compute();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[BQ-PERF] Occlusion {Path.GetFileNameWithoutExtension(path)}: {(ok ? "OK" : "XƏTA")}, {(DateTime.Now - t0).TotalSeconds:0} s, " +
                          $"örtən obyekt {occluders}, data {StaticOcclusionCulling.umbraDataSize / 1024} KB");
            }
        }

        public static void BakeOcclusionBatch()
        {
            try { BakeOcclusion(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        // ================================================================== audit
        struct RInfo
        {
            public Renderer R; public int Tris; public int Subs; public LODGroup G; public int Lod; public bool ShadowOnly; public bool Casts;
            public int Layer; public Bounds B; public string Name;
        }

        struct View { public Vector3 P; public float Yaw; }

        [MenuItem("Baku Quarantine/Performans/Audit (konsola)")]
        public static void Audit()
        {
            int saved = QualitySettings.GetQualityLevel();
            foreach (var path in MapScenes()) AuditScene(path);
            QualitySettings.SetQualityLevel(saved, false);
        }

        public static void AuditBatch()
        {
            try { Audit(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// <summary>StaticOcclusionCulling.umbraDataSize batchmode-da həmişə 0 qaytarırdı - faylın öz ölçüsü yazılır.</summary>
        static long OcclusionKb(string scene) { var f = new FileInfo(Path.ChangeExtension(scene, null) + "/OcclusionCullingData.asset"); return f.Exists ? f.Length / 1024 : 0; }

        static readonly Dictionary<Mesh, int> _triCache = new Dictionary<Mesh, int>();
        static int Tris(Mesh m)
        {
            if (m == null) return 0;
            if (_triCache.TryGetValue(m, out var t)) return t;
            long n = 0;
            for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3;
            _triCache[m] = (int)n;
            return (int)n;
        }

        static void AuditScene(string path)
        {
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            string map = Path.GetFileNameWithoutExtension(path);
            void L(string s) { Debug.Log("[BQ-PERF] " + map + " | " + s); }

            // ---- obyektlər
            var infos = new List<RInfo>();
            var lodOf = new Dictionary<Renderer, (LODGroup, int)>();
            var groups = UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var g in groups)
            {
                var lods = g.GetLODs();
                for (int i = 0; i < lods.Length; i++)
                    foreach (var r in lods[i].renderers) if (r != null && !lodOf.ContainsKey(r)) lodOf[r] = (g, i);
            }
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!r.enabled) continue;
                Mesh mesh = null;
                if (r is MeshRenderer) { if (r.TryGetComponent<MeshFilter>(out var mf)) mesh = mf.sharedMesh; }      // TextMesh-də MeshFilter yoxdur
                else if (r is SkinnedMeshRenderer sk) mesh = sk.sharedMesh;
                int tris = Tris(mesh);
                var e = new RInfo
                {
                    R = r, Tris = tris, Subs = Mathf.Max(1, r.sharedMaterials.Length), Layer = r.gameObject.layer, B = r.bounds, Name = r.name,
                    ShadowOnly = r.shadowCastingMode == ShadowCastingMode.ShadowsOnly, Casts = r.shadowCastingMode != ShadowCastingMode.Off,
                    Lod = -1,
                };
                if (lodOf.TryGetValue(r, out var gl)) { e.G = gl.Item1; e.Lod = gl.Item2; }
                infos.Add(e);
            }
            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(l => l.enabled && !(l.bakingOutput.isBaked && l.bakingOutput.lightmapBakeType == LightmapBakeType.Baked)).ToArray();
            L($"  bişirilmiş işıq: lightmap {LightmapSettings.lightmaps.Length}, zond {(LightmapSettings.lightProbes ? LightmapSettings.lightProbes.count : 0)}");
            var psys = UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var mats = new HashSet<Material>();
            foreach (var e in infos) foreach (var m in e.R.sharedMaterials) if (m) mats.Add(m);
            long lod0 = infos.Where(e => e.Lod <= 0 && !e.ShadowOnly).Sum(e => (long)e.Tris);
            L($"cəmi: renderer {infos.Count}, LODGroup {groups.Length}, LOD0/LOD-suz üçbucaq {lod0 / 1000}k, material {mats.Count}, " +
              $"işıq {lights.Count(l => l.type != LightType.Directional)} (kölgəli {lights.Count(l => l.type != LightType.Directional && l.shadows != LightShadows.None)}), " +
              $"hissəcik sistemi {psys.Length}, kölgə proksisi {infos.Count(e => e.ShadowOnly)}, occlusion data {OcclusionKb(path)} KB");
            foreach (var big in infos.Where(e => e.G == null && !e.ShadowOnly).OrderByDescending(e => e.Tris).Take(6))
                L($"  LOD-suz ağır: {big.Name} {big.Tris / 1000}k üçbucaq, {big.Subs} material, ölçü {big.B.size.x:0}x{big.B.size.z:0} m, kölgə {(big.Casts ? "bəli" : "yox")}");
            var mcs = UnityEngine.Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            L($"  MeshCollider {mcs.Length}, üçbucaq {mcs.Sum(c => (long)Tris(c.sharedMesh)) / 1000}k");

            // ---- baxış nöqtələri: marşrut boyu ~25 m-dən bir, 4 istiqamət
            var route = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name.StartsWith("Route_")).OrderBy(t => t.name, StringComparer.Ordinal).Select(t => t.position).ToList();
            var views = new List<View>();
            float acc = 25f;
            for (int i = 0; i < route.Count; i++)
            {
                if (i > 0) acc += Vector3.Distance(route[i], route[i - 1]);
                if (acc < 25f) continue;
                acc = 0f;
                var d = (i + 1 < route.Count ? route[i + 1] : route[i]) - (i > 0 ? route[i - 1] : route[i]); d.y = 0;
                float yaw = d.sqrMagnitude > 0.01f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : 0f;
                var p = route[i] + Vector3.up * 1.65f;
                for (int k = 0; k < 4; k++) views.Add(new View { P = p, Yaw = yaw + k * 90f });
            }
            if (views.Count == 0) { L("marşrut tapılmadı"); return; }

            var camGo = new GameObject("AuditCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = BakuQuarantine.Core.GameConfig.VFov(65f); cam.aspect = 20f / 9f; cam.nearClipPlane = 0.03f;
            float half = Mathf.Tan(Mathf.Deg2Rad * cam.fieldOfView * 0.5f);
            var planes = new Plane[6];

            for (int lv = 0; lv < QualitySettings.names.Length; lv++)
            {
                QualitySettings.SetQualityLevel(lv, false);
                var tier = PerfTiers.All[Mathf.Min(lv, PerfTiers.All.Length - 1)];
                float bias = QualitySettings.lodBias; int maxLod = QualitySettings.maximumLODLevel;
                var urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
                if (urp == null) urp = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
                bool shadows = urp != null && urp.supportsMainLightShadows;
                float shDist = urp != null ? urp.shadowDistance : 0f;
                int cascades = urp != null ? urp.shadowCascadeCount : 1;
                var cull = new float[32];
                cull[Layers.Decor] = tier.DecorCull; cull[Layers.Props] = tier.PropsCull; cull[Layers.Foliage] = tier.FoliageCull;
                cam.farClipPlane = tier.FarClip;

                long sumT = 0, sumD = 0, sumS = 0, sumSD = 0, maxT = 0, maxS = 0; int maxD = 0, sumL = 0, maxL = 0, sumP = 0;
                int worst = 0; var lodChoice = new Dictionary<LODGroup, int>();
                for (int vi = 0; vi < views.Count; vi++)
                {
                    var v = views[vi];
                    camGo.transform.SetPositionAndRotation(v.P, Quaternion.Euler(0f, v.Yaw, 0f));
                    GeometryUtility.CalculateFrustumPlanes(cam, planes);
                    lodChoice.Clear();
                    long t = 0, s = 0; int d = 0, sd = 0;
                    foreach (var e in infos)
                    {
                        if (e.R is ParticleSystemRenderer) continue;
                        int chosen = -1;
                        if (e.G != null)
                        {
                            if (!lodChoice.TryGetValue(e.G, out chosen))
                            {
                                chosen = PickLod(e.G, v.P, half, bias, maxLod);
                                lodChoice[e.G] = chosen;
                            }
                            if (chosen != e.Lod) continue;
                        }
                        float dist = Vector3.Distance(v.P, e.B.ClosestPoint(v.P));
                        if (dist > tier.FarClip) continue;
                        float lc = cull[e.Layer];
                        if (lc > 0f && Vector3.Distance(v.P, e.B.center) > lc) continue;
                        bool inFrustum = GeometryUtility.TestPlanesAABB(planes, e.B);
                        if (!e.ShadowOnly && inFrustum) { t += e.Tris; d += e.Subs; }
                        // Shadowmask rejimində lightmap-dəki obyektin kölgəsi bişirilib, kölgə xəritəsinə çəkilmir (Ultra: Distance - hamısı çəkilir)
                        bool baked = QualitySettings.shadowmaskMode == ShadowmaskMode.Shadowmask && e.R.lightmapIndex >= 0 && e.R.lightmapIndex < 65534;
                        if (shadows && e.Casts && !baked && dist < shDist) { s += e.Tris; sd += e.Subs; }
                    }
                    int lit = 0;
                    foreach (var l in lights)
                    {
                        if (l.type == LightType.Directional) continue;
                        if (GeometryUtility.TestPlanesAABB(planes, new Bounds(l.transform.position, Vector3.one * l.range * 2f))) lit++;
                    }
                    int pv = 0;
                    foreach (var ps in psys) { var pr = ps.GetComponent<ParticleSystemRenderer>(); if (pr && GeometryUtility.TestPlanesAABB(planes, pr.bounds)) pv++; }
                    sumT += t; sumD += d; sumS += s; sumSD += sd; sumL += lit; sumP += pv;
                    if (t > maxT) { maxT = t; worst = vi; }
                    maxD = Mathf.Max(maxD, d); maxS = Math.Max(maxS, s); maxL = Mathf.Max(maxL, lit);
                }
                int n = views.Count;
                L($"{QualitySettings.names[lv],-6} görünən üçbucaq orta {sumT / n / 1000}k maks {maxT / 1000}k | çəkiliş orta {sumD / n} maks {maxD} | " +
                  $"kölgə ({(shadows ? $"{shDist:0} m, {cascades} kaskad" : "yox")}) orta {sumS / n / 1000}k maks {maxS / 1000}k, çəkiliş {sumSD / n} | " +
                  $"görünən işıq orta {sumL / n} maks {maxL} (büdcə {tier.Lights}) | hissəcik {sumP / n} | lodBias {bias} maxLOD {maxLod} ({n} baxış)");

                // ən ağır baxışda ən ağır obyektlər (yalnız High)
                if (lv == 2)
                {
                    var v = views[worst];
                    camGo.transform.SetPositionAndRotation(v.P, Quaternion.Euler(0f, v.Yaw, 0f));
                    GeometryUtility.CalculateFrustumPlanes(cam, planes);
                    var top = new List<(string, int, int)>();
                    foreach (var e in infos)
                    {
                        if (e.ShadowOnly || e.R is ParticleSystemRenderer) continue;
                        if (e.G != null && PickLod(e.G, v.P, half, bias, maxLod) != e.Lod) continue;
                        float lc = cull[e.Layer];
                        if (lc > 0f && Vector3.Distance(v.P, e.B.center) > lc) continue;
                        if (!GeometryUtility.TestPlanesAABB(planes, e.B)) continue;
                        top.Add((e.Name, e.Tris, e.Lod));
                    }
                    L($"  ən ağır baxış: {v.P.x:0},{v.P.z:0} yön {v.Yaw:0}° - {maxT / 1000}k üçbucaq; ən ağır obyektlər:");
                    foreach (var x in top.OrderByDescending(x => x.Item2).Take(12)) L($"    {x.Item1} {x.Item2 / 1000.0:0.0}k (LOD{x.Item3})");
                    // növə görə cəm (ad prefiksi)
                    foreach (var grp in top.GroupBy(x => Prefix(x.Item1)).OrderByDescending(g => g.Sum(x => (long)x.Item2)).Take(8))
                        L($"    qrup {grp.Key}: {grp.Count()} obyekt, {grp.Sum(x => (long)x.Item2) / 1000}k");
                }
            }
            UnityEngine.Object.DestroyImmediate(camGo);
        }

        static string Prefix(string n)
        {
            if (n.StartsWith("Buildings_")) return "Buildings";
            if (n.StartsWith("Static_Chunk")) return "Static_Chunk";
            if (n.StartsWith("Decor_")) return "Decor";
            if (n.StartsWith("SM_A_")) { int i = n.IndexOf("_LOD", StringComparison.Ordinal); return i > 0 ? n.Substring(0, i) : n; }
            int us = n.IndexOf('_');
            return us > 0 ? n.Substring(0, us) : n;
        }

        /// <summary>Unity-nin LOD seçimi: nisbi hündürlük = (ölçü/2) / (məsafə · tan(fov/2)) · lodBias.</summary>
        static int PickLod(LODGroup g, Vector3 camPos, float halfTan, float bias, int maxLod)
        {
            var lods = g.GetLODs();
            var tr = g.transform;
            var s = tr.lossyScale;
            float size = g.size * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            float dist = Vector3.Distance(camPos, tr.TransformPoint(g.localReferencePoint));
            float rel = dist < 0.01f ? 1f : size * 0.5f / (dist * halfTan) * bias;
            for (int i = 0; i < lods.Length; i++)
                if (rel >= lods[i].screenRelativeTransitionHeight) return Mathf.Max(i, Mathf.Min(maxLod, lods.Length - 1));
            return -1;                                       // kəsilir
        }
    }
}
