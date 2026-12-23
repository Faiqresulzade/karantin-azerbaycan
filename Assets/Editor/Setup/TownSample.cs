// Karantin Azərbaycan - yeni şəhərin nümunə küçəsi (BO2 "Town" əhvalı): Blender-dən gələn FBX -> material, işıq, bake, kadrlar.
// CI: ci/unity.trigger town=1. Səhnə: Assets/Scenes/90_TownSample.unity (oyuna qoşulmayıb, yalnız təsdiq üçün).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BakuQuarantine.EditorTools
{
    public static class TownSample
    {
        const string Dir = "Assets/Models/Town", Art = "Assets/Art/Town", Mats = "Assets/Art/Town/Materials", Scene = "Assets/Scenes/90_TownSample.unity";

        [Serializable] class MatDef { public string name, a, b; public float sa, sb; public float[] ca, cb; }
        [Serializable] class PlainDef { public string name; public float[] c, e; public float smooth, ei; }
        [Serializable] class MatFile { public MatDef[] materials; public PlainDef[] plain; }
        [Serializable] class PropDef { public string name, a, n, m; public bool cut; }
        [Serializable] class PropFile { public PropDef[] props; }
        [Serializable] class LightDef { public string kind; public float x, y, z, e, s; }
        [Serializable] class ViewDef { public string name; public float px, py, pz, lx, ly, lz; }
        [Serializable] class LightFile { public LightDef[] lights; public ViewDef[] views; }

        public static void RunBatch()
        {
            try { Build(); Bake(); Capture(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static T Json<T>(string f) => JsonUtility.FromJson<T>(File.ReadAllText($"{Dir}/{f}.json"));
        static Color C(float[] c) => new Color(c[0], c[1], c[2], 1f);
        static Texture2D Tex(string n) => string.IsNullOrEmpty(n) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/{n}.png");

        // ================================================================ materiallar
        static Dictionary<string, Material> Materials()
        {
            foreach (var f in Directory.GetFiles(Art, "*.png"))
            {
                var ti = AssetImporter.GetAtPath(f.Replace('\\', '/')) as TextureImporter; if (ti == null) continue;
                string n = Path.GetFileNameWithoutExtension(f); bool norm = n.EndsWith("_N"), data = n.EndsWith("_M"), dirty = false;
                if (norm && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (data && ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }
                if (n.EndsWith("_AH") && ti.alphaIsTransparency) { ti.alphaIsTransparency = false; dirty = true; }
                if (ti.anisoLevel != 4) { ti.anisoLevel = 4; dirty = true; }
                var an = ti.GetPlatformTextureSettings("Android");
                if (!an.overridden) { an.overridden = true; an.maxTextureSize = 1024; an.format = n.StartsWith("TP_") ? TextureImporterFormat.ASTC_8x8 : TextureImporterFormat.ASTC_6x6; ti.SetPlatformTextureSettings(an); dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            Directory.CreateDirectory(Mats); AssetDatabase.Refresh();
            var d = new Dictionary<string, Material>(); var town = Shader.Find("BakuQuarantine/TownWall"); var lit = Shader.Find("Universal Render Pipeline/Lit");
            Material New(string n, Shader s) { string p = $"{Mats}/{n}.mat"; AssetDatabase.DeleteAsset(p); var m = new Material(s) { name = n }; AssetDatabase.CreateAsset(m, p); d[n] = m; return m; }
            var mf = Json<MatFile>("materials");
            foreach (var x in mf.materials)
            {
                var m = New(x.name, town); m.SetTexture("_BaseMap", Tex($"T_{x.a}_AH")); m.SetTexture("_BumpMap", Tex($"T_{x.a}_N")); m.SetColor("_BaseColor", C(x.ca).gamma); m.SetFloat("_ScaleA", 1f / x.sa); m.doubleSidedGI = true;
                bool two = !string.IsNullOrEmpty(x.b); m.SetFloat("_Two", two ? 1 : 0);
                if (two) { m.EnableKeyword("_TWO_LAYER"); m.SetTexture("_MapB", Tex($"T_{x.b}_AH")); m.SetTexture("_BumpB", Tex($"T_{x.b}_N")); m.SetColor("_ColorB", C(x.cb).gamma); m.SetFloat("_ScaleB", 1f / x.sb); }
                if (x.name == "M_TownIron" || x.name == "M_TownTin") m.SetFloat("_Smooth", 0.4f);
                if (x.name == "M_TownGround") m.SetFloat("_Smooth", 0.5f);                    // yağışdan sonra daş bir az parlayır
            }
            foreach (var x in mf.plain)
            {
                var m = New(x.name, lit); m.SetColor("_BaseColor", C(x.c).gamma); m.SetFloat("_Smoothness", x.smooth); m.SetFloat("_Metallic", 0);
                if (x.ei > 0) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", C(x.e) * x.ei * 1.4f); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; }
                if (x.name == "M_TownGlass")
                {   // qırıq şüşə: yarımşəffaf, yoxsa göyün əksi ağ kağız kimi görünür
                    m.SetFloat("_Cull", 0); m.SetFloat("_Surface", 1); m.SetFloat("_ZWrite", 0); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; m.SetOverrideTag("RenderType", "Transparent");
                    m.SetColor("_BaseColor", new Color(0.16f, 0.2f, 0.22f, 0.38f)); m.SetFloat("_Smoothness", 0.8f);
                }
                if (x.name == "M_TownSign") { m.SetColor("_BaseColor", new Color(0.25f, 0.05f, 0.03f)); m.SetColor("_EmissionColor", new Color(1f, 0.05f, 0.016f) * 5f); }
                if (x.name == "M_TownFire") { m.SetColor("_BaseColor", new Color(0.03f, 0.025f, 0.02f)); m.SetTexture("_EmissionMap", Tex("T_Ember")); m.SetColor("_EmissionColor", new Color(1f, 0.62f, 0.4f) * 4f); }
            }
            foreach (var x in Json<PropFile>("props").props)
            {
                var m = New(x.name, lit); m.doubleSidedGI = true; m.SetTexture("_BaseMap", Tex(x.a)); m.SetColor("_BaseColor", Color.white);
                if (x.n != "") { m.EnableKeyword("_NORMALMAP"); m.SetTexture("_BumpMap", Tex(x.n)); }
                if (x.m != "") { m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetTexture("_MetallicGlossMap", Tex(x.m)); m.SetFloat("_Smoothness", 0.9f); } else m.SetFloat("_Smoothness", 0.25f);
                if (x.cut) { m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", 0.4f); m.SetFloat("_Cull", 0); m.renderQueue = 2450; }
            }
            AssetDatabase.SaveAssets(); Debug.Log($"[BQ-TOWN] material {d.Count}"); return d;
        }

        // ================================================================ səhnə
        static void Build()
        {
            var mats = Materials(); string fbx = $"{Dir}/TownSample.fbx"; var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
            mi.importLights = mi.importCameras = mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None; mi.generateSecondaryUV = true; mi.secondaryUVPackMargin = 6; mi.secondaryUVHardAngle = 70; mi.isReadable = false;
            mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.CalculateMikk; mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; mi.SaveAndReimport();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx)); root.transform.rotation = Quaternion.Euler(0, 180, 0) * root.transform.rotation; int tris = 0; var miss = new HashSet<string>();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterials = r.sharedMaterials.Select(m => { string n = m ? m.name.Replace(" (Instance)", "") : "?"; if (mats.TryGetValue(n, out var q)) return q; miss.Add(n); return m; }).ToArray();
                var mesh = r.GetComponent<MeshFilter>().sharedMesh; tris += mesh.triangles.Length / 3; bool prop = r.name.StartsWith("Prop_");
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                prop &= r.bounds.size.magnitude < 3.6f; r.receiveGI = prop ? ReceiveGI.LightProbes : ReceiveGI.Lightmaps; r.scaleInLightmap = r.name.StartsWith("FortGate") ? 0.35f : r.name.StartsWith("Dressing") || r.name.StartsWith("Prop_") ? 0.7f : 1f;
                r.shadowCastingMode = ShadowCastingMode.On;
            }
            Debug.Log($"[BQ-TOWN] üçbucaq {tris}, tapılmayan material: {string.Join(", ", miss)}");

            var moon = new GameObject("Moon").AddComponent<Light>(); moon.type = LightType.Directional; moon.color = new Color(0.62f, 0.77f, 1f); moon.intensity = 1.25f; moon.shadows = LightShadows.Soft; moon.lightmapBakeType = LightmapBakeType.Mixed;
            moon.transform.rotation = Quaternion.LookRotation(new Vector3(0.52f, -0.67f, 0.53f)); RenderSettings.sun = moon;
            var fire = FireMat(); var smoke = SmokeMat(); var lf = Json<LightFile>("lights"); int k = 0;
            foreach (var l in lf.lights)
            {
                var p = new Vector3(l.x, l.y, l.z); var L = new GameObject((l.kind == "fire" ? "FireLight_" : "LampLight_") + k++).AddComponent<Light>(); L.transform.position = p; L.type = LightType.Point; L.lightmapBakeType = LightmapBakeType.Baked; L.shadows = LightShadows.Soft;
                if (l.kind == "fire") { L.color = new Color(1f, 0.42f, 0.13f); L.intensity = 7f * l.s * l.s; L.range = 6f + 9f * l.s; L.shadowRadius = 0.3f; Flame(p - Vector3.up * 0.7f * l.s, l.s, fire, k); Smoke(p, l.s, smoke, k); }
                else { L.color = new Color(1f, 0.68f, 0.36f); L.intensity = Mathf.Clamp(l.e / 16f, 3.5f, 11f); L.range = 12f; }
            }
            var skyMat = new Material(Shader.Find("Skybox/Procedural")); const string hdr = "Assets/Art/Sky/HDRI_icherisheher.hdr"; var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(hdr);
            if (cube) { skyMat = new Material(Shader.Find("Skybox/Cubemap")); skyMat.SetTexture("_Tex", cube); skyMat.SetColor("_Tint", new Color(0.5f, 0.5f, 0.55f)); skyMat.SetFloat("_Exposure", 0.42f); skyMat.SetFloat("_Rotation", 35f); }
            AssetDatabase.CreateAsset(skyMat, Mats + "/SKY_Town.mat"); RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = new Color(0.36f, 0.46f, 0.64f); RenderSettings.ambientEquatorColor = new Color(0.36f, 0.34f, 0.37f); RenderSettings.ambientGroundColor = new Color(0.22f, 0.175f, 0.155f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogColor = new Color(0.17f, 0.125f, 0.115f); RenderSettings.fogDensity = 0.017f;

            // zondlar: küçə boyu şəbəkə (props və zombilər alov işığını alsın)
            var solid = Solid(root); var pts = new List<Vector3>(); for (float z = -6; z < 40; z += 2f) for (float x = -8; x < 9; x += 2f) foreach (var y in new[] { 0.6f, 2.2f, 5f }) { var q = new Vector3(x + 2f * Mathf.InverseLerp(13, 25, z), y, z); if (!Inside(q)) pts.Add(q); }
            new GameObject("Probes").AddComponent<LightProbeGroup>().probePositions = pts.ToArray(); foreach (var c in solid) UnityEngine.Object.DestroyImmediate(c); Physics.queriesHitBackfaces = false; Debug.Log($"[BQ-TOWN] zond {pts.Count}");
            var rp = new GameObject("Reflection").AddComponent<ReflectionProbe>(); rp.transform.position = new Vector3(0.5f, 2.2f, 10f); rp.size = new Vector3(60, 30, 90); rp.resolution = 128; rp.mode = ReflectionProbeMode.Baked;

            var prof = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(prof, Mats + "/PP_Town.asset");
            var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES); var bl = prof.Add<Bloom>(true); bl.threshold.Override(0.95f); bl.intensity.Override(0.7f); bl.scatter.Override(0.7f);
            var ca = prof.Add<ColorAdjustments>(true); ca.postExposure.Override(1.05f); ca.contrast.Override(4f); ca.saturation.Override(-4f); var vg = prof.Add<Vignette>(true); vg.intensity.Override(0.3f);
            var sm = prof.Add<ShadowsMidtonesHighlights>(true); sm.shadows.Override(new Vector4(0.93f, 0.98f, 1.08f, 0)); sm.highlights.Override(new Vector4(1.06f, 1f, 0.92f, 0));
            foreach (var c in prof.components) AssetDatabase.AddObjectToAsset(c, prof); EditorUtility.SetDirty(prof);
            var vol = new GameObject("PostProcess").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = prof;
            Directory.CreateDirectory("Assets/Scenes"); EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), Scene); AssetDatabase.SaveAssets();
        }

        // ================================================================ alov: bir neçə lövhə, kodla çəkilmiş flipbook
        static Material FireMat()
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "M_TownFlame" }; m.SetTexture("_BaseMap", Tex("T_Flame")); m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2); m.SetFloat("_ZWrite", 0); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_FLIPBOOKBLENDING_ON"); m.SetFloat("_FlipbookBlending", 1); m.SetColor("_BaseColor", new Color(1.5f, 1.15f, 0.95f, 1)); m.renderQueue = 3000; m.SetOverrideTag("RenderType", "Transparent");
            AssetDatabase.CreateAsset(m, Mats + "/M_TownFlame.mat"); return m;
        }

        // zond divarın/maşının içinə düşməsin: içəridən çıxan şüa arxa üzə dəyir
        static List<Collider> Solid(GameObject root)
        {
            var l = new List<Collider>(); foreach (var f in root.GetComponentsInChildren<MeshFilter>()) { var c = f.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = f.sharedMesh; l.Add(c); }
            Physics.queriesHitBackfaces = true; Physics.SyncTransforms(); return l;
        }

        static bool Inside(Vector3 p)
        {
            int n = 0; foreach (var d in new[] { Vector3.up, Vector3.left, Vector3.right, Vector3.forward, Vector3.back }) if (Physics.Raycast(p, d, out var h, 40f) && Vector3.Dot(h.normal, d) > 0) n++;
            return n >= 3;
        }

        static Material SmokeMat()
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "M_TownSmoke" }; m.SetTexture("_BaseMap", Tex("T_Smoke")); m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 2990; m.SetOverrideTag("RenderType", "Transparent"); AssetDatabase.CreateAsset(m, Mats + "/M_TownSmoke.mat"); return m;
        }

        // qara tüstü: aşağısı alovdan qızarır, yuxarıda göyə qarışır; böyük alov uca sütun verir
        static void Smoke(Vector3 p, float s, Material mat, int seed)
        {
            var go = new GameObject("Smoke_" + seed); go.transform.position = p + Vector3.up * 0.9f * s; go.transform.rotation = Quaternion.Euler(-90, 0, 0); var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); ps.useAutoRandomSeed = false; ps.randomSeed = (uint)(seed * 131 + 9);
            var m = ps.main; m.duration = 8; m.loop = true; m.prewarm = true; m.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6.5f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.9f * s, 1.5f * s); m.startSize = new ParticleSystem.MinMaxCurve(0.9f * s, 1.5f * s); m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.maxParticles = 40; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission; e.rateOverTime = 6f; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 6; sh.radius = 0.3f * s; var ts = ps.textureSheetAnimation; ts.enabled = true; ts.numTilesX = ts.numTilesY = 2; ts.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f); ts.frameOverTime = 0f;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(1, 2.6f))); var ro = ps.rotationOverLifetime; ro.enabled = true; ro.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            var ve = ps.velocityOverLifetime; ve.enabled = true; ve.space = ParticleSystemSimulationSpace.World; ve.x = new ParticleSystem.MinMaxCurve(0.35f); ve.y = new ParticleSystem.MinMaxCurve(0f); ve.z = new ParticleSystem.MinMaxCurve(0.15f);
            var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(new Color(0.42f, 0.17f, 0.07f), 0), new GradientColorKey(new Color(0.09f, 0.065f, 0.06f), 0.3f), new GradientColorKey(new Color(0.07f, 0.065f, 0.075f), 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(0.6f, 0.15f), new GradientAlphaKey(0.45f, 0.55f), new GradientAlphaKey(0, 1) }); col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Billboard; r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.maxParticleSize = 3; r.sortMode = ParticleSystemSortMode.OldestInFront;
        }

        static void Flame(Vector3 p, float s, Material mat, int seed)
        {
            var go = new GameObject("Flame_" + seed); go.transform.position = p; var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); ps.useAutoRandomSeed = false; ps.randomSeed = (uint)(seed * 77 + 5);
            var m = ps.main; m.duration = 3; m.loop = true; m.prewarm = true; m.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f); m.startSpeed = 0; m.startSize = new ParticleSystem.MinMaxCurve(1.1f * s, 2.0f * s); m.maxParticles = 14; m.startColor = new ParticleSystem.MinMaxGradient(new Color(1, 1, 1, 0.75f), new Color(1, 0.85f, 0.7f, 0.45f)); m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission; e.rateOverTime = 3.2f; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.9f * s, 0.05f, 0.7f * s);
            var ts = ps.textureSheetAnimation; ts.enabled = true; ts.numTilesX = ts.numTilesY = 8; ts.cycleCount = 1; ts.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f); ts.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0, 1, 1));
            var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(1, 0.75f), new GradientAlphaKey(0, 1) }); col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.VerticalBillboard; r.pivot = new Vector3(0, 0.46f, 0); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.maxParticleSize = 3;
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend });
        }

        // ================================================================ bake
        static void Bake()
        {
            var ls = new LightingSettings { name = "LS_Town", bakedGI = true, realtimeGI = false, mixedBakeMode = MixedLightingMode.Shadowmask, lightmapper = LightingSettings.Lightmapper.ProgressiveCPU, lightmapResolution = 16, lightmapPadding = 2, lightmapMaxSize = 2048, directSampleCount = 32, indirectSampleCount = 128, environmentSampleCount = 96, maxBounces = 3,
                directionalityMode = LightmapsMode.CombinedDirectional, lightmapCompression = LightmapCompression.NormalQuality, ao = true, aoMaxDistance = 0.8f, aoExponentIndirect = 1.2f, filteringMode = LightingSettings.FilterMode.Advanced };
            ls.denoiserTypeDirect = ls.denoiserTypeIndirect = ls.denoiserTypeAO = LightingSettings.DenoiserType.None; ls.filterTypeDirect = ls.filterTypeIndirect = ls.filterTypeAO = LightingSettings.FilterType.Gaussian;
            AssetDatabase.CreateAsset(ls, Mats + "/LS_Town.lighting"); Lightmapping.lightingSettings = ls; var t0 = DateTime.Now; bool ok = Lightmapping.Bake(); EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[BQ-TOWN] bake {ok}, {(DateTime.Now - t0).TotalMinutes:0.0} dəq, lightmap {LightmapSettings.lightmaps.Length} ({string.Join(",", LightmapSettings.lightmaps.Select(x => x.lightmapColor ? x.lightmapColor.width : 0))})");
        }

        // ================================================================ kadrlar
        static void Capture()
        {
            Directory.CreateDirectory("Shots"); foreach (var f in Directory.GetFiles("Shots", "*.jpg")) File.Delete(f);
            EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) ps.Simulate(4f, true, true);
            var cam = new GameObject("Cam").AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 300; cam.allowHDR = true; var cd = cam.GetUniversalAdditionalCameraData(); cd.renderPostProcessing = true; cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; cd.requiresDepthTexture = true;
            foreach (var g in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets/Settings" })) { var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(g)); if (a.supportsHDR) a.colorGradingMode = ColorGradingMode.HighDynamicRange; }   // LDR rejimi 1-dən parlaq hər şeyi kəsirdi
            var bloom = UnityEngine.Object.FindFirstObjectByType<Volume>().sharedProfile.components.OfType<Bloom>().First();
            foreach (var (q, tag, w, h) in new[] { (2, "High", 1920, 1080), (0, "Low", 1200, 540) })
            {
                QualitySettings.SetQualityLevel(q, true); bloom.active = q > 0;
                foreach (var v in Json<LightFile>("lights").views)
                {
                    cam.fieldOfView = v.name.StartsWith("v7") ? 40 : 50f; cam.transform.position = new Vector3(v.px, v.py, v.pz); cam.transform.LookAt(new Vector3(v.lx, v.ly, v.lz));
                    var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 }; cam.targetTexture = rt; cam.Render(); cam.Render(); RenderTexture.active = rt; var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
                    File.WriteAllBytes($"Shots/town_{v.name}_{tag}.jpg", t.EncodeToJPG(90)); RenderTexture.active = null; cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(t);
                }
                var sb = VolumeManager.instance.stack.GetComponent<Bloom>(); Debug.Log($"[BQ-TOWN] {tag} kadrları hazırdır (bloom {sb.intensity.value}, hədd {sb.threshold.value}, HDR {((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline).supportsHDR})");
            }
            bloom.active = true;
        }
    }
}
