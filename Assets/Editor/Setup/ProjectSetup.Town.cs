// Karantin Azərbaycan - yeni üslublu xəritə: Blender FBX + JSON -> səhnə.
// Mənbə: tools/blender/town/icheri.py -> export.py -> Assets/Models/Town/<ad>.fbx, <ad>.json (işıqlar, markerlər, avtomat yerləri, zonalar).
// Obyekt adları: COL_World (yalnız kolliziya), Ground_*, Det_* (xırda detal, uzaqda kəsilir), Prop_*, Bg_* (arxa fon), Bar_<teq> (pullu keçid), qalanı bina.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BakuQuarantine.EditorTools
{
    public static partial class ProjectSetup
    {
        [Serializable] class TLight { public string kind; public float x, y, z, e, s, h; }      // h: halo işığın nöqtəsindən neçə metr yuxarıdadır (0 = 0.18)
        [Serializable] class TMark { public string name; public float x, y, z, fx, fz, ext; }
        [Serializable] class TZone { public int zone; public float x0, z0, x1, z1; }
        [Serializable] class TBar { public string tag; public float x, z, w, h, fx, fz; }
        [Serializable] class TProbe { public float x, y, z, sx, sy, sz; }
        [Serializable] class TFile { public TProbe[] probes; public TZone[] dry; public TLight[] lights; public TMark[] marks, places; public TZone[] zones; public TBar[] bars; }

        const float TownTexels = 14f;
        const StaticEditorFlags TownStatic = StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;

        /// <summary>CI town=1: yalnız yeni xəritə (quruluş + bake), oyun yığılmır.</summary>
        public static void TownBatch()
        {
            try
            {
                SetupLayersAndTags(); SetupRenderPipelines(); string key = Environment.GetEnvironmentVariable("BQ_TOWNMAP"); var m = MapSpecs.First(x => !string.IsNullOrEmpty(x.Town) && (string.IsNullOrEmpty(key) || x.Key == key));
                BuildTownScene(m); EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static Quaternion Face(float x, float z) => Quaternion.LookRotation(new Vector3(x, 0, z).sqrMagnitude > 1e-4f ? new Vector3(x, 0, z) : Vector3.forward);

        static void BuildTownScene(MapSpec spec)
        {
            var mats = TownKit.Materials(); string fbx = spec.Fbx; var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
            mi.importLights = mi.importCameras = mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None; mi.generateSecondaryUV = true; mi.secondaryUVPackMargin = 6; mi.secondaryUVHardAngle = 70; mi.isReadable = false;
            mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.CalculateMikk; mi.meshCompression = ModelImporterMeshCompression.Off; mi.SaveAndReimport();
            var data = JsonUtility.FromJson<TFile>(File.ReadAllText($"{TownKit.Dir}/{spec.Town}.json"));

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var map = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx), scene); map.name = spec.Name;
            PrefabUtility.UnpackPrefabInstance(map, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            map.transform.rotation = Quaternion.Euler(0, 180, 0) * map.transform.rotation;                    // Blender +Y = Unity +Z

            // ---- markerlər
            var marks = new GameObject("Markers").transform; var all = new List<GameObject>();
            GameObject Mark(string n, Vector3 p, Quaternion r) { var g = new GameObject(n); g.transform.SetParent(marks, false); g.transform.SetPositionAndRotation(p, r); all.Add(g); return g; }
            int barrels = 0;
            foreach (var m in data.marks)
            {
                string n = m.name == "FireBarrel" ? "FireBarrel_" + barrels++ : m.name;
                var g = Mark(n, new Vector3(m.x, m.y, m.z), Face(m.fx, m.fz)); if (n.StartsWith("PlayerSpawn_") || n.StartsWith("ZombieSpawn_") || n.StartsWith("BossSpawn")) g.tag = "SpawnPoint";
            }
            foreach (var p in data.places) Mark("Place_" + p.name + (p.name.StartsWith("Trap_") ? "_" + Mathf.RoundToInt(p.ext * 10f) : ""), new Vector3(p.x, p.y, p.z), Face(p.fx, p.fz));
            for (int i = 0; i < data.zones.Length; i++)
            {
                var z = data.zones[i]; Mark($"ZoneBox_{i:00}_{z.zone}_A", new Vector3(z.x0, 0, z.z0), Quaternion.identity); Mark($"ZoneBox_{i:00}_{z.zone}_B", new Vector3(z.x1, 0, z.z1), Quaternion.identity);
            }

            // ---- meshlər
            int tris = 0, props = 0; var miss = new HashSet<string>(); var bars = new Dictionary<string, Transform>(); var propList = new List<MeshRenderer>();
            foreach (var b in data.bars)
            {
                string nm = b.tag switch { "1to2" => "Barricade_Zone1to2", "2to3" => "Barricade_Zone2to3", "Z24A" => "Barricade_Zone2to4A", "Z24B" => "Barricade_Zone2to4B", "Z14" => "Barricade_Zone1to4", "Z24" => "Barricade_Zone2to4", _ => "Barricade_Zone4to3" };
                var g = new GameObject(nm) { layer = L_Barricade }; g.transform.SetPositionAndRotation(new Vector3(b.x, 0, b.z), Face(b.fx, b.fz));
                var bc = g.AddComponent<BoxCollider>(); bc.center = new Vector3(0, b.h * 0.5f, 0); bc.size = new Vector3(b.w, b.h + 0.6f, 0.6f);
                var ob = g.AddComponent<NavMeshObstacle>(); ob.shape = NavMeshObstacleShape.Box; ob.center = bc.center; ob.size = bc.size; ob.carving = true; bars[b.tag] = g.transform;
            }
            var wins = data.places.Where(p => p.name.StartsWith("I_Win_")).Select(p => (new Vector3(p.x, p.y, p.z), Face(p.fx, p.fz))).ToList();
            var blocks = new GameObject("WindowBlocks").transform; foreach (var (wp, wr) in wins) WindowCut.Block(blocks, wp, wr);
            foreach (var mf in map.GetComponentsInChildren<MeshFilter>(true))
            {
                var go = mf.gameObject; string n = go.name; var r = go.GetComponent<MeshRenderer>(); go.layer = L_Environment;
                if (n.StartsWith("COL_")) { go.AddComponent<MeshCollider>().sharedMesh = n.StartsWith("COL_World") && wins.Count > 0 ? WindowCut.Cut(mf.sharedMesh, go.transform.localToWorldMatrix, wins, $"{n}_{spec.Key}") : mf.sharedMesh; if (n.StartsWith("COL_Props")) { go.layer = L_Props; var nm = go.AddComponent<NavMeshModifier>(); nm.overrideArea = true; nm.area = 1; } UnityEngine.Object.DestroyImmediate(r); UnityEngine.Object.DestroyImmediate(mf); continue; }
                r.sharedMaterials = r.sharedMaterials.Select(m => { string k = m ? m.name.Replace(" (Instance)", "") : "?"; if (mats.TryGetValue(k, out var q)) return q; miss.Add(k); return m; }).ToArray();
                tris += (int)Enumerable.Range(0, mf.sharedMesh.subMeshCount).Sum(k => (long)mf.sharedMesh.GetIndexCount(k)) / 3; float scale = 1f; bool probe = false; r.shadowCastingMode = ShadowCastingMode.On;
                if (n.StartsWith("Bar_"))
                {
                    go.transform.SetParent(bars[n.Substring(4).Split('.')[0]], true); go.layer = L_Barricade; r.receiveGI = ReceiveGI.LightProbes; continue;     // alınanda yox olur - statik deyil
                }
                if (n.StartsWith("Bg_Far"))                                                    // üfüqdəki qüllələr: statik olsa occlusion sahəsi 3-4 dəfə böyüyərdi, lightmap-də də yer tutardı
                {
                    r.receiveGI = ReceiveGI.LightProbes; r.lightProbeUsage = LightProbeUsage.Off; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; continue;
                }
                if (n.StartsWith("Ground_")) { go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; r.shadowCastingMode = ShadowCastingMode.Off; scale = 0.8f; }
                else if (n.StartsWith("Bg_") || n.StartsWith("Catenary") || n.StartsWith("Lid")) scale = 0.12f;
                else if (n.StartsWith("Tracks") || n.StartsWith("Wagon_") || n.StartsWith("Metro_Train") || n.StartsWith("Metro_Track")) scale = 0.35f;
                else if (n.StartsWith("Up_")) scale = 0.5f;
                else if (n.StartsWith("Det_")) { scale = 0.4f; go.layer = L_Decor; }
                else if (n.StartsWith("MaidenTower") || n.StartsWith("FortGate") || n.StartsWith("QoshaQala") || n.StartsWith("Station")) scale = 0.5f;
                else if (n.StartsWith("Dress2_")) { scale = 0.6f; go.layer = L_Props; }                 // ikinci qat küçə əşyaları: səviyyəyə görə uzaqdan kəsilir
                else if (n.StartsWith("Dress") || n.StartsWith("Sush_") || n.StartsWith("Balc_")) scale = 0.6f;
                else if (n.StartsWith("SignText")) { scale = 0.3f; r.shadowCastingMode = ShadowCastingMode.Off; }
                else if (n.StartsWith("Prop_"))
                {
                    mf.sharedMesh = MeshLods.Of(mf.sharedMesh, spec.Key); probe = r.bounds.size.magnitude < 3.6f; scale = 0.6f; go.layer = L_Props; props++; propList.Add(r); if (r.bounds.size.magnitude < 0.8f) { go.layer = L_Decor; r.shadowCastingMode = ShadowCastingMode.Off; }
                }
                // xırda obyekt kölgə bake-ində iştirak edir, amma başqasını gizlətmir
                GameObjectUtility.SetStaticEditorFlags(go, probe || n.StartsWith("Det_") || n.StartsWith("Dress2_") ? TownStatic & ~StaticEditorFlags.OccluderStatic : TownStatic);
                r.receiveGI = probe ? ReceiveGI.LightProbes : ReceiveGI.Lightmaps; r.scaleInLightmap = scale;
            }

            MeshLods.Report("küçə əşyaları"); MeshLods.Prepare("Assets/Models/Town/Interact.fbx", "Interact");

            // ---- generatorlar
            var genPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Town/Interact.fbx")?.transform.Find("TI_Generator")?.gameObject;
            Material Paint(string n, Color c)
            {
                string p = $"{TownKit.Mats}/{n}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
                m.SetTexture("_BaseMap", TownKit.Tex("T_PaintWorn")); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.45f); m.SetFloat("_Metallic", 0.25f); EditorUtility.SetDirty(m); return m;
            }
            mats["M_GenPaint"] = Paint("M_GenPaint", new Color(0.62f, 0.40f, 0.09f)); mats["M_LockerPaint"] = Paint("M_LockerPaint", new Color(0.20f, 0.29f, 0.24f));
            foreach (var g in all.Where(g => g.name.StartsWith("Generator_")).ToList())
            {
                if (genPrefab == null) break;
                var inst = new GameObject("Dyn_" + g.name) { tag = "Interactable" }; var mdl = UnityEngine.Object.Instantiate(genPrefab, inst.transform, false); mdl.transform.localRotation = Quaternion.Euler(0, 180, 0) * genPrefab.transform.localRotation; inst.transform.SetPositionAndRotation(g.transform.position, g.transform.rotation);
                var rs = inst.GetComponentsInChildren<Renderer>(); foreach (MeshRenderer gr in rs) { gr.sharedMaterials = gr.sharedMaterials.Select(m => m && mats.TryGetValue(m.name, out var q) ? q : m).ToArray(); gr.receiveGI = ReceiveGI.LightProbes; } var bb = rs[0].bounds; foreach (var r in rs) { bb.Encapsulate(r.bounds); r.gameObject.layer = L_Interactable; }
                var c = new GameObject("Collider") { layer = L_Props }; c.transform.position = bb.center; c.transform.SetParent(inst.transform, true); var bc = c.AddComponent<BoxCollider>(); c.transform.rotation = Quaternion.identity; bc.size = bb.size; inst.layer = L_Interactable;
                c.transform.localScale = new Vector3(1f / Mathf.Max(1e-3f, inst.transform.lossyScale.x), 1f / Mathf.Max(1e-3f, inst.transform.lossyScale.y), 1f / Mathf.Max(1e-3f, inst.transform.lossyScale.z));
            }

            // ---- hazır modellər (avtomobil, BTR, avtobus): Asset_<növ>_<n> markeri, LOD və kolliziya ilə
            var cars = all.Where(g => g.name.StartsWith("Asset_")).ToList(); foreach (var c in cars) c.transform.rotation *= Quaternion.Euler(0, 90, 0);
            if (cars.Count > 0) { int n = PlaceExternalAssets(cars, map.transform); var eg = map.transform.Find("ExternalAssets"); if (eg) { var nm = eg.gameObject.AddComponent<NavMeshModifier>(); nm.overrideArea = true; nm.area = 1;
                    // zond avtomobilin içində qaranlıqdır: işıq damın bir az üstündən götürülür
                    foreach (Transform t in eg) { var rr = t.GetComponentsInChildren<MeshRenderer>(true); if (rr.Length == 0 || rr.Any(x => x.name.Contains("OliveOld"))) continue; var pa = new GameObject("PA").transform; pa.SetParent(t, true); pa.position = new Vector3(rr[0].bounds.center.x, rr[0].bounds.max.y + 0.5f, rr[0].bounds.center.z); foreach (var x in rr) x.probeAnchor = pa; }
                } Debug.Log($"[BQ] Hazır model: {n}/{cars.Count}"); }

            // ---- işıqlar: ay (mixed + shadowmask), alov və lampalar tam baked; yanıb-sönən fənəri GameSetup realtime qurur
            var moon = new GameObject("Moon").AddComponent<Light>(); moon.type = LightType.Directional; moon.color = new Color(0.62f, 0.77f, 1f); moon.intensity = 1.25f; moon.shadows = LightShadows.Soft; moon.lightmapBakeType = LightmapBakeType.Mixed;
            moon.transform.rotation = Quaternion.LookRotation(new Vector3(0.52f, -0.67f, 0.53f)); RenderSettings.sun = moon;
            var fire = TownKit.FireMat(); var smoke = TownKit.SmokeMat(); var lights = new GameObject("StreetLights").transform; var fx = new GameObject("TownFire").transform; int k0 = 0, lamps = 0, flick = 0;
            foreach (var l in data.lights)
            {
                var p = new Vector3(l.x, l.y, l.z);
                if (l.kind == "flick") { Mark("LampFlicker_" + flick++, p, Quaternion.identity); continue; }
                var L = new GameObject((l.kind == "fire" ? "FireBake_" : l.e >= 95f ? "LampLight_B" : "LampBake_") + k0++).AddComponent<Light>(); L.transform.SetParent(lights, false); L.transform.position = p; L.type = LightType.Point; L.lightmapBakeType = LightmapBakeType.Baked; L.shadows = LightShadows.Soft;
                if (l.kind == "fire")
                {
                    L.color = new Color(1f, 0.42f, 0.13f); L.intensity = 7f * l.s * l.s; L.range = 6f + 9f * l.s; L.shadowRadius = 0.3f;
                    TownKit.Flame(p - Vector3.up * 0.7f * l.s, l.s, fire, k0); if (l.s > 0.5f) TownKit.Smoke(p, l.s, smoke, k0);
                }
                else { L.color = l.kind == "cool" ? new Color(0.72f, 0.95f, 0.88f) : new Color(1f, 0.68f, 0.36f); L.intensity = Mathf.Clamp(l.e / 16f, 2.5f, 11f); L.range = 12f; if (l.e >= 95f) Mark((l.kind == "cool" ? CoolLamp : "LampLight_") + lamps++, p + Vector3.up * (l.h != 0f ? l.h : 0.18f), Quaternion.identity); }
            }
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) ps.transform.SetParent(fx, true);

            TownEnv(spec); SetupAtmosphere(all, spec);
            // damaltı yerlərdə (metro, zal, perron, çayxana) yağış görünməsin
            foreach (var mb in GameObject.Find("Atmosphere").GetComponentsInChildren<MonoBehaviour>(true))
                if (mb && mb.GetType().Name == "RainFx") { mb.GetType().GetField("Dry")?.SetValue(mb, (data.dry ?? new TZone[0]).Select(z => Rect.MinMaxRect(z.x0, z.z0, z.x1, z.z1)).ToArray()); EditorUtility.SetDirty(mb); }
            foreach (var ps in GameObject.Find("Atmosphere").transform.Find("Mist").GetComponentsInChildren<ParticleSystem>()) { var mn = ps.main; mn.maxParticles = 6; mn.startSize = new ParticleSystem.MinMaxCurve(5f, 9f); var sh = ps.shape; sh.scale = new Vector3(10f, 0.5f, 14f); }

            // ---- önizləmə kamerası
            var sp = all.First(g => g.name == "PlayerSpawn_1"); var camGo = new GameObject("PreviewCamera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }; var cam = camGo.GetComponent<Camera>();
            cam.farClipPlane = 300f; cam.useOcclusionCulling = true; cam.fieldOfView = 70f; cam.GetUniversalAdditionalCameraData().renderPostProcessing = true; camGo.transform.position = sp.transform.position + Vector3.up * 1.7f; camGo.transform.LookAt(new Vector3(0, 2.4f, -6));

            // ---- NavMesh, sonra zondlar yalnız gəzilən yerdə
            var surf = new GameObject("NavMesh").AddComponent<NavMeshSurface>(); surf.collectObjects = CollectObjects.All; surf.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surf.layerMask = ~((1 << L_Barricade) | (1 << L_Zombie) | (1 << L_Player) | (1 << L_Decor));
            Directory.CreateDirectory("Assets/Scenes"); EditorSceneManager.SaveScene(scene, spec.Scene); Physics.SyncTransforms(); BakeNavMesh(surf); int probes = TownProbes(map, propList, data);

            StaticOcclusionCulling.smallestOccluder = 2f; StaticOcclusionCulling.smallestHole = 0.25f; StaticOcclusionCulling.backfaceThreshold = 100f; StaticOcclusionCulling.Compute();
            EditorSceneManager.SaveScene(scene, spec.Scene); AssetDatabase.SaveAssets();
            Debug.Log($"[BQ] Xəritə səhnəsi quruldu: {spec.Scene} | üçbucaq {tris}, props {props}, zond {probes}, lampa {lamps}, yer {data.places.Length}, tapılmayan material: {string.Join(", ", miss)}");
        }

        static int TownProbes(GameObject map, List<MeshRenderer> props, TFile data)
        {
            var solid = TownKit.Solid(map); var pts = new List<Vector3>(); var free = new List<Vector3>();
            for (float x = -38; x < 25; x += 2.5f) for (float z = -28; z < 72; z += 2.5f) for (float y0 = 0.1f; y0 > -6f; y0 -= 0.9f)
            {
                // yeraltı hissə də var (28 May metrosu): hər hündürlükdə ayrıca axtarılır, bir sütunda bir nöqtə
                if (!NavMesh.SamplePosition(new Vector3(x, y0, z), out var h, 0.9f, NavMesh.AllAreas) || h.position.y > 1.2f) continue;
                y0 = -9f; var p = h.position; free.Add(p + Vector3.up * 1.1f);
                foreach (var y in p.y < -0.6f ? new[] { 0.8f, 2.4f } : new[] { 0.8f, 2.4f, 5.2f }) { var q = p + Vector3.up * y; if (!TownKit.Inside(q) && !Physics.CheckSphere(q, 0.2f)) pts.Add(q); }
            }
            // damaltı yerlər: 1.25 m-lik sıx şəbəkə - seyrək olanda otaqdakı stul çöldəki ay işığı ilə qarışıb mavi görünürdü
            int street = pts.Count;
            foreach (var d in data.dry ?? new TZone[0])
                for (float x = d.x0 + 0.5f; x < d.x1; x += 1.25f) for (float z = d.z0 + 0.5f; z < d.z1; z += 1.25f) for (float y0 = 0.1f; y0 > -6f; y0 -= 0.9f)
                {
                    if (!NavMesh.SamplePosition(new Vector3(x, y0, z), out var h, 0.6f, NavMesh.AllAreas) || h.position.y > 1.2f) continue;
                    y0 = -9f;
                    foreach (var y in new[] { 0.45f, 1.3f, 2.2f })
                    {
                        var q = h.position + Vector3.up * y;
                        if (!pts.Any(p => (p - q).sqrMagnitude < 0.3f) && Physics.Raycast(q, Vector3.up, 9f) && !TownKit.Inside(q) && !Physics.CheckSphere(q, 0.15f)) pts.Add(q);
                    }
                }
            Debug.Log($"[BQ] İşıq zondu: küçə {street}, damaltı +{pts.Count - street}");
            new GameObject("LightProbes").AddComponent<LightProbeGroup>().probePositions = pts.ToArray();
            foreach (var c in solid) UnityEngine.Object.DestroyImmediate(c); Physics.queriesHitBackfaces = false;
            // divara söykənən əşyanın mərkəzi divarın içində qala bilər: işığı ən yaxın boş nöqtədən götürsün
            var anchors = new GameObject("ProbeAnchors").transform;
            foreach (var r in props)
            {
                if (r.receiveGI != ReceiveGI.LightProbes || free.Count == 0) continue;
                var c = r.bounds.center; var n = free.OrderBy(f => (f - c).sqrMagnitude).First(); var a = new GameObject("PA").transform; a.SetParent(anchors, false);
                var d = new Vector2(n.x - c.x, n.z - c.z); var q = Vector3.MoveTowards(new Vector3(c.x, 0, c.z), new Vector3(n.x, 0, n.z), Mathf.Min(1.1f, d.magnitude)); q.y = n.y < -0.3f ? Mathf.Clamp(c.y, n.y - 0.3f, n.y + 2f) : Mathf.Clamp(c.y, 0.8f, 5f); a.position = q; r.probeAnchor = a;
            }
            int k = 0;
            var boxes = data.probes != null && data.probes.Length > 0 ? data.probes.Select(b => (new Vector3(b.x, b.y, b.z), new Vector3(b.sx, b.sy, b.sz))).ToArray() : new[] { (new Vector3(-3, 2.4f, -16), new Vector3(28, 14, 19)), (new Vector3(0, 2.2f, 1), new Vector3(9, 12, 18)), (new Vector3(5.8f, 1.9f, 3.4f), new Vector3(5.6f, 4, 10)), (new Vector3(-6.4f, 2.2f, 14.6f), new Vector3(8, 9, 11)),
                     (new Vector3(3.6f, 2.2f, 27), new Vector3(9, 12, 27)), (new Vector3(-17, 2.4f, 12), new Vector3(17, 12, 23)), (new Vector3(-30, 2.2f, 11.2f), new Vector3(9, 6, 10)), (new Vector3(-11.5f, 2.2f, 33), new Vector3(8, 12, 18)), (new Vector3(0, 3f, 55), new Vector3(33, 24, 30)) };
            foreach (var (p, s) in boxes)
            {
                var rp = new GameObject("ReflectionProbe_" + k++).AddComponent<ReflectionProbe>(); rp.transform.position = p; rp.size = s; rp.resolution = 128; rp.mode = ReflectionProbeMode.Baked; rp.boxProjection = true; rp.blendDistance = 2f; rp.hdr = true;
            }
            return pts.Count;
        }

        /// <summary>Gecə səması, ətraf işığı, duman və rəng tonlaması (nümunə küçədə təsdiqlənmiş dəyərlər).</summary>
        static void TownEnv(MapSpec spec)
        {
            Directory.CreateDirectory(SettingsDir); Material sky = null; string hdr = $"Assets/Art/Sky/HDRI_{spec.Key}.hdr";
            if (AssetImporter.GetAtPath(hdr) is TextureImporter hi)
            {
                if (hi.textureShape != TextureImporterShape.TextureCube || hi.maxTextureSize != 1024) { hi.textureShape = TextureImporterShape.TextureCube; hi.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap; hi.maxTextureSize = 1024; hi.mipmapEnabled = false; hi.SaveAndReimport(); }
                var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(hdr); var cs = Shader.Find("Skybox/Cubemap");
                if (cube && cs) { sky = new Material(cs); sky.SetTexture("_Tex", cube); sky.SetColor("_Tint", new Color(0.5f, 0.5f, 0.55f)); sky.SetFloat("_Exposure", 0.42f); sky.SetFloat("_Rotation", 35f); }
            }
            sky ??= new Material(Shader.Find("Skybox/Procedural")); sky.name = "SKY_" + spec.Key; AssetDatabase.DeleteAsset(SettingsDir + $"/SKY_{spec.Key}.mat"); AssetDatabase.CreateAsset(sky, SettingsDir + $"/SKY_{spec.Key}.mat"); RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = new Color(0.40f, 0.51f, 0.70f); RenderSettings.ambientEquatorColor = new Color(0.41f, 0.39f, 0.42f); RenderSettings.ambientGroundColor = new Color(0.26f, 0.21f, 0.185f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogColor = new Color(0.205f, 0.155f, 0.125f); RenderSettings.fogDensity = 0.024f;      // klassik "Town": hava dumanlı və narıncı-boz

            var ls = new LightingSettings { name = "LS_" + spec.Key, bakedGI = true, realtimeGI = false, mixedBakeMode = MixedLightingMode.Shadowmask, lightmapper = LightingSettings.Lightmapper.ProgressiveCPU, lightmapResolution = TownTexels, lightmapPadding = 2, lightmapMaxSize = 2048,
                directSampleCount = 32, indirectSampleCount = 112, environmentSampleCount = 80, maxBounces = 3, directionalityMode = LightmapsMode.CombinedDirectional, lightmapCompression = LightmapCompression.NormalQuality, ao = true, aoMaxDistance = 0.8f, aoExponentIndirect = 1.2f, filteringMode = LightingSettings.FilterMode.Advanced };
            ls.denoiserTypeDirect = ls.denoiserTypeIndirect = ls.denoiserTypeAO = LightingSettings.DenoiserType.None; ls.filterTypeDirect = ls.filterTypeIndirect = ls.filterTypeAO = LightingSettings.FilterType.Gaussian;
            AssetDatabase.DeleteAsset(SettingsDir + $"/LS_{spec.Key}.lighting"); AssetDatabase.CreateAsset(ls, SettingsDir + $"/LS_{spec.Key}.lighting"); Lightmapping.lightingSettings = ls;

            string pp = SettingsDir + $"/PP_{spec.Key}.asset"; AssetDatabase.DeleteAsset(pp); var prof = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(prof, pp);
            var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES); var bl = prof.Add<Bloom>(true); bl.threshold.Override(0.95f); bl.intensity.Override(0.85f); bl.scatter.Override(0.72f);
            var ca = prof.Add<ColorAdjustments>(true); ca.postExposure.Override(1.3f); ca.contrast.Override(10f); ca.saturation.Override(-9f); var vg = prof.Add<Vignette>(true); vg.intensity.Override(0.34f); vg.smoothness.Override(0.45f);
            var fg = prof.Add<FilmGrain>(true); fg.type.Override(FilmGrainLookup.Thin1); fg.intensity.Override(0.12f);
            var sm = prof.Add<ShadowsMidtonesHighlights>(true); sm.shadows.Override(new Vector4(0.93f, 0.98f, 1.08f, 0)); sm.highlights.Override(new Vector4(1.06f, 1f, 0.92f, 0));
            foreach (var c in prof.components) AssetDatabase.AddObjectToAsset(c, prof);
            EditorUtility.SetDirty(prof); AssetDatabase.SaveAssets(); var vol = new GameObject("PostProcess").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = prof;
        }

        /// <summary>Unity kölgə maskasını Android-də RGBA4444 (2048² = 11 MB, 16 pillə) saxlayırdı, istiqamət xəritəsini 8 bit/piksel. Maskanın bir kanalı
        /// işlənir (ay): ASTC-də həm 4 dəfə yüngül, həm də daha hamardır.</summary>
        static void PackLightmaps()
        {
            foreach (var lm in LightmapSettings.lightmaps)
                foreach (var (t, f) in new[] { (lm.shadowMask, TextureImporterFormat.ASTC_6x6), (lm.lightmapDir, TextureImporterFormat.ASTC_5x5) })
                {
                    if (t == null || !(AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t)) is TextureImporter ti)) continue;
                    var ps = ti.GetPlatformTextureSettings("Android"); ps.overridden = true; ps.maxTextureSize = 2048; ps.format = f; ti.SetPlatformTextureSettings(ps); ti.SaveAndReimport();
                }
        }

        /// <summary>BakeBatch-dən: səhnə açıqdır, köhnə bake silinib.</summary>
        static void BakeTown(MapSpec m)
        {
            // realtime oyun işıqları (avtomat, sandıq) lightmap-ə düşməsin - onlar onsuz da Realtime-dır; avtomatların özü zondla işıqlanır
            var ls = Lightmapping.lightingSettings;
            if (ls != null) { ls.lightmapResolution = TownTexels; ls.indirectSampleCount = 112; ls.environmentSampleCount = 80; ls.ao = true; ls.aoMaxDistance = 0.8f; EditorUtility.SetDirty(ls); }     // BakeBatch 28 May üçün kobud ölçü qoyur
            var t0 = DateTime.Now; bool ok = Lightmapping.Bake(); ClampProbes(); FixReflections(Path.ChangeExtension(m.Scene, null)); PackLightmaps(); EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene()); EditorSceneManager.SaveOpenScenes(); var lms = LightmapSettings.lightmaps;
            Debug.Log($"[BQ] Bake {m.Key}: ok={ok}, {(DateTime.Now - t0).TotalMinutes:0.0} dəq, lightmap {lms.Length} ({string.Join(", ", lms.Select(x => x.lightmapColor ? x.lightmapColor.width + "px" : "yox"))})");
        }
    }
}
