// Baku Quarantine - Addım 2: layihənin avtomatik qurulması.
// Menyu: Baku Quarantine/1. Layihəni qur (hamısı)
// CI:    -executeMethod BakuQuarantine.EditorTools.ProjectSetup.RunAllBatch   (BQ_BAKE=1 olarsa işıq da bake olunur)
//
// Nə edir:
//  1) Android-ə keçid, layer/tag-lar, Player Settings (IL2CPP, ARM64, Vulkan+GLES3, landscape, Linear)
//  2) 4 keyfiyyət səviyyəsi (Low/Medium/High/Ultra) - hər biri ayrıca URP asset + renderer (Forward+, SSAO, Decal)
//  3) PBR materiallar (URP Lit) teksturalardan, FBX-lərin materiallarının bunlara bağlanması
//  4) 01_MainMenu və 02_Map_Icherisheher səhnələri: xəritə, collider-lər, statik bayraqlar, LOD keçidləri,
//     gecə işıqlandırması (ay + 157 küçə lampası), duman, post-processing, light/reflection probe-lar,
//     NavMesh (NavMeshSurface), occlusion culling, Build Settings
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BakuQuarantine.EditorTools
{
    [InitializeOnLoad]
    public static partial class ProjectSetup
    {
        const string DoneFlag = "Assets/Settings/BakuSetup.done";
        const string SettingsDir = "Assets/Settings";
        const string RenderingDir = "Assets/Settings/Rendering";
        const string MaterialsDir = "Assets/Art/Materials";
        const string TexturesDir = "Assets/Art/Textures";
        const string MenuScene = "Assets/Scenes/01_MainMenu.unity";
        const string MapScene = "Assets/Scenes/02_Map_Icherisheher.unity";     // əsas (menyu əmrləri üçün)

        /// <summary>Xəritələr: FBX varsa səhnəsi qurulur (Blender: tools/blender/build_*.py). Runtime-da Maps.cs ilə eyni səhnə adları.</summary>
        class MapSpec
        {
            public string Key, Fbx, Scene, Name;
            public Color Moon, Fog, AmbientSky, AmbientEq, AmbientGround, Lamp;
            public float FogDensity = 0.016f, MoonIntensity = 1.45f;
            public string Town;                 // yeni üslub (tools/blender/town): Assets/Models/Town/<Town>.fbx + .json; ProjectSetup.Town.cs qurur
        }

        static readonly MapSpec[] MapSpecs =
        {
            new MapSpec
            {
                Key = "icherisheher", Fbx = "Assets/Models/Town/Icheri.fbx", Town = "Icheri", Scene = "Assets/Scenes/02_Map_Icherisheher.unity", Name = "Map_Icherisheher",
                Moon = new Color(0.72f, 0.80f, 1.0f), Fog = new Color(0.24f, 0.27f, 0.34f), AmbientSky = new Color(0.40f, 0.46f, 0.62f),
                AmbientEq = new Color(0.33f, 0.33f, 0.37f), AmbientGround = new Color(0.22f, 0.20f, 0.18f), Lamp = new Color(1f, 0.68f, 0.38f),
            },
            new MapSpec
            {
                // 28 May: natrium küçə lampaları, daha sıx, sarımtıl-boz şəhər dumanı
                Key = "may28", Fbx = "Assets/Models/Town/May28.fbx", Town = "May28", Scene = "Assets/Scenes/03_Map_28May.unity", Name = "Map_28May",
                Moon = new Color(0.70f, 0.76f, 0.95f), Fog = new Color(0.30f, 0.28f, 0.27f), AmbientSky = new Color(0.38f, 0.42f, 0.55f),
                AmbientEq = new Color(0.36f, 0.33f, 0.30f), AmbientGround = new Color(0.22f, 0.19f, 0.16f), Lamp = new Color(1f, 0.58f, 0.25f),
                FogDensity = 0.019f, MoonIntensity = 1.3f,
            },
        };

        static IEnumerable<MapSpec> AvailableMaps => MapSpecs.Where(m => File.Exists(m.Fbx));
        const string AppId = "com.azeribaijanquarantine.game";

        // Layer-lər
        const int L_Environment = 8, L_Props = 9, L_Barricade = 10, L_Zombie = 11, L_Player = 12, L_Interactable = 13, L_Decor = 14, L_Foliage = 15;

        static readonly string[] TextureMaterials =
            { "Limestone", "Plaster", "Cobblestone", "Asphalt", "Concrete", "Sandbag", "MetalRust", "Wood", "HazardStripes", "Window", "RoofTar",
              "PlasterRuined", "LimestoneRuined", "Rubble", "Burnt", "WindowBroken", "Weeds", "Leaves", "Grass" };

        static ProjectSetup()
        {
            if (Application.isBatchMode || File.Exists(DoneFlag))
                return;
            EditorApplication.delayCall += AskFirstRun;
        }

        static void AskFirstRun()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += AskFirstRun;
                return;
            }
            if (EditorUtility.DisplayDialog("Baku Quarantine",
                    "Layihə hələ qurulmayıb. İndi avtomatik quraşdırma başlasın?\n\n" +
                    "(URP keyfiyyət səviyyələri, materiallar, səhnələr, collider-lər, NavMesh, occlusion. Bir neçə dəqiqə çəkə bilər.)",
                    "Başla", "Sonra"))
                RunAll(false);
        }

        // ================================================================== Menyu / CI
        [MenuItem("Baku Quarantine/1. Layihəni qur (hamısı)", priority = 1)]
        static void MenuRunAll() => RunAll(false);

        [MenuItem("Baku Quarantine/2. Yalnız xəritə səhnəsini yenidən qur", priority = 2)]
        static void MenuRebuildScene() { EnsureMaterials(); RemapModels(); foreach (var m in AvailableMaps) BuildMapScene(m); }

        [MenuItem("Baku Quarantine/3. İşığı bake et (lightmap)", priority = 3)]
        static void MenuBake() { OpenMap(); BakeLighting(false); }

        [MenuItem("Baku Quarantine/4. NavMesh-i yenidən bake et", priority = 4)]
        static void MenuNav() { OpenMap(); BakeNavMesh(GameObject.Find("NavMesh")?.GetComponent<NavMeshSurface>()); EditorSceneManager.SaveOpenScenes(); }

        public static void RunAllBatch()
        {
            try
            {
                RunAll(false);                    // bake ayrıca addımdır (BakeBatch, xvfb + OpenGL): -nographics-də lightmapper 0 lightmap verirdi
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        public static void RunAll(bool bake)
        {
            try
            {
                Step("Android platforması", 0.02f); SwitchToAndroid();
                Step("Layer və tag-lar", 0.05f); SetupLayersAndTags();
                Step("Player Settings", 0.08f); SetupPlayerSettings();
                Step("URP + keyfiyyət səviyyələri", 0.15f); SetupRenderPipelines();
                Step("Materiallar", 0.30f); EnsureMaterials();
                Step("FBX material bağlantıları", 0.40f); RemapModels();
                Step("Menyu səhnəsi", 0.50f); BuildMenuScene();
                var maps = AvailableMaps.ToList();
                for (int i = 0; i < maps.Count; i++) { Step("Xəritə səhnəsi: " + maps[i].Key, 0.55f + 0.35f * i / maps.Count); BuildMapScene(maps[i]); }
                Step("Build Settings", 0.95f);
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MenuScene, true) }
                    .Concat(maps.Select(m => new EditorBuildSettingsScene(m.Scene, true))).ToArray();
                Directory.CreateDirectory(SettingsDir);
                File.WriteAllText(DoneFlag, DateTime.Now.ToString("s"));
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                if (bake)
                    BakeLighting(true);
                Debug.Log("[BQ] Layihə quruldu ✔");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        static void Step(string what, float p)
        {
            Debug.Log("[BQ] " + what);
            if (!Application.isBatchMode)
                EditorUtility.DisplayProgressBar("Baku Quarantine - quraşdırma", what, p);
        }

        // ================================================================== 1) Platforma, layer, Player Settings
        static void SwitchToAndroid()
        {
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android)
                return;
            if (BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            else
                Debug.LogWarning("[BQ] Android Build Support modulu quraşdırılmayıb - Unity Hub > Installs > Add modules.");
        }

        static void SetupLayersAndTags()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tm.FindProperty("layers");
            void SetLayer(int i, string n) { layers.GetArrayElementAtIndex(i).stringValue = n; }
            SetLayer(L_Environment, "Environment"); SetLayer(L_Props, "Props"); SetLayer(L_Barricade, "Barricade");
            SetLayer(L_Zombie, "Zombie"); SetLayer(L_Player, "PlayerBody"); SetLayer(L_Interactable, "Interactable");
            SetLayer(L_Decor, "Decor"); SetLayer(L_Foliage, "Foliage");
            var tags = tm.FindProperty("tags");
            foreach (var t in new[] { "Head", "Zombie", "Interactable", "SpawnPoint" })
            {
                bool has = false;
                for (int i = 0; i < tags.arraySize; i++) has |= tags.GetArrayElementAtIndex(i).stringValue == t;
                if (has) continue;
                tags.arraySize++;
                tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = t;
            }
            tm.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetupPlayerSettings()
        {
            PlayerSettings.companyName = "Karantin Azərbaycan";
            PlayerSettings.productName = "Karantin Azərbaycan";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.SplashScreen.showUnityLogo = false;          // ekran söndürülsə də loqonun teksturası (2.8 MB) yığıma düşürdü
            PlayerSettings.SplashScreen.show = false;                   // Unity 6: Personal lisenziyada da söndürmək olur - menyu daha tez açılır
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.stripUnusedMeshComponents = true;     // istifadə olunmayan vertex kanalları (rəng, UV3...) build-dən çıxır
            // performans: GC kadrlara bölünür (bir dəfəlik 20-60 ms ilişmə əvəzinə), Android kadr ritmi (Swappy) sabit,
            // FrameTimingManager CPU/GPU vaxtını ölçür (FPS paneli və PerfGovernor üçün)
            PlayerSettings.gcIncremental = true;
            PlayerSettings.Android.forceInternetPermission = true;      // eyni Wi-Fi otağı (soket) üçün INTERNET icazəsi
            PlayerSettings.Android.optimizedFramePacing = true;
            PlayerSettings.enableFrameTimingStats = true;
            PlayerSettings.bakeCollisionMeshes = true;                   // kolliziya mesh-ləri build-də hazırlansın, telefonda xəritə açılanda yox
            PlayerSettings.SetMobileMTRendering(NamedBuildTarget.Android, true);
            PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Android, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Minimal);
            PlayerSettings.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);         // hər Debug.Log stack trace yığmasın
            PlayerSettings.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AppId);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)26;
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });   // yalnız GLES3: shader variantları 2x az (build 2 saat+ çəkirdi); Vulkan sonra ayrıca sınanacaq
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            // Input System + köhnə Input (keçid dövrü üçün "Both")
            var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var aih = ps.FindProperty("activeInputHandler");
            if (aih != null) { aih.intValue = 2; ps.ApplyModifiedPropertiesWithoutUndo(); }
            // şeyder variantları yaddaşda 4 MB-lıq hissələrlə, ən çox 32 MB saxlanır (standart: 16 MB, limitsiz)
            Set(ps, "m_DefaultShaderChunkSizeInMB", 4); Set(ps, "m_DefaultShaderChunkCount", 8);
            ps.ApplyModifiedPropertiesWithoutUndo();
        }

        // ================================================================== 2) URP və keyfiyyət səviyyələri
        // Mobil performans balansı (2026-12): hamısı Forward (cəmi bir neçə lampa yanır - LightBudget), LOD keçid animasiyası yoxdur,
        // dərinlik teksturası yalnız High/Ultra-da (yumşaq hissəciklər, decal, SSAO). Render miqyası runtime-da ekran
        // hündürlüyünə görə hesablanır (PerfTiers.TargetHeight) və PerfGovernor dinamik endirir.
        struct Tier
        {
            public string Name; public bool Shadows; public int Cascades; public float ShadowDist;
            public int ShadowRes; public bool Soft; public int SoftQ; public int Msaa; public bool Hdr; public bool Ssao; public bool Decals;
            public int AddLights; public bool AddShadows; public float LodBias, MeshLod; public int MaxLod; public int TexLimit; public bool DepthTex; public bool Fsr;
        }

        static readonly Tier[] Tiers =
        {
            new Tier { Name = "Low",    Shadows = false, Cascades = 1, ShadowDist = 20, ShadowRes = 512,  Soft = false, SoftQ = 1, Msaa = 1, Hdr = false, Ssao = false, Decals = false, AddLights = 2, AddShadows = false, LodBias = 0.5f, MeshLod = 2.5f, MaxLod = 1, TexLimit = 1, DepthTex = false, Fsr = false },
            new Tier { Name = "Medium", Shadows = true,  Cascades = 1, ShadowDist = 24, ShadowRes = 1024, Soft = false, SoftQ = 1, Msaa = 1, Hdr = true,  Ssao = false, Decals = false, AddLights = 4, AddShadows = false, LodBias = 0.75f, MeshLod = 2f, MaxLod = 0, TexLimit = 0, DepthTex = false, Fsr = false },
            new Tier { Name = "High",   Shadows = true,  Cascades = 1, ShadowDist = 32, ShadowRes = 2048, Soft = true,  SoftQ = 1, Msaa = 1, Hdr = true,  Ssao = false, Decals = true,  AddLights = 6, AddShadows = false, LodBias = 1.0f, MeshLod = 1.25f, MaxLod = 0, TexLimit = 0, DepthTex = true,  Fsr = true },
            new Tier { Name = "Ultra",  Shadows = true,  Cascades = 2, ShadowDist = 45, ShadowRes = 2048, Soft = true,  SoftQ = 2, Msaa = 2, Hdr = true,  Ssao = true,  Decals = true,  AddLights = 8, AddShadows = true,  LodBias = 1.4f, MeshLod = 1f, MaxLod = 0, TexLimit = 0, DepthTex = true,  Fsr = true },
        };

        static void SetupRenderPipelines()
        {
            Directory.CreateDirectory(RenderingDir);
            var ppData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            if (ppData == null)
            {
                var g = AssetDatabase.FindAssets("t:PostProcessData", new[] { "Packages/com.unity.render-pipelines.universal" }).FirstOrDefault();
                if (g != null) ppData = AssetDatabase.LoadAssetAtPath<PostProcessData>(AssetDatabase.GUIDToAssetPath(g));
            }
            if (ppData == null) Debug.LogWarning("[BQ] PostProcessData tapılmadı - post-processing renderer-də əl ilə seçilməlidir.");

            var assets = new UniversalRenderPipelineAsset[Tiers.Length];
            for (int i = 0; i < Tiers.Length; i++)
            {
                var t = Tiers[i];
                string rdPath = $"{RenderingDir}/URP_{t.Name}_Renderer.asset";
                string aPath = $"{RenderingDir}/URP_{t.Name}.asset";
                AssetDatabase.DeleteAsset(rdPath); AssetDatabase.DeleteAsset(aPath);

                var rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rd, rdPath);
                rd.postProcessData = ppData;
                rd.renderingMode = RenderingMode.Forward;           // Forward+ klaster quruluşu mobil GPU-da bir neçə işıq üçün baha idi
                if (t.Ssao)
                {
                    var ssao = AddRendererFeature(rd, "UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion", "SSAO");
                    if (ssao != null)
                    {
                        // yumşaq, səs-küysüz AO (blue-noise mobil GPU-larda dənəli görünürdü)
                        var aoSo = new SerializedObject(ssao);
                        Set(aoSo, "m_Settings.Intensity", 1.2f);
                        Set(aoSo, "m_Settings.Radius", 0.3f);
                        Set(aoSo, "m_Settings.AOMethod", 1);          // InterleavedGradient
                        Set(aoSo, "m_Settings.Samples", 1);           // Medium
                        Set(aoSo, "m_Settings.BlurQuality", 1);       // Medium
                        Set(aoSo, "m_Settings.Downsample", true);     // yarım çözünürlük (mobil)
                        aoSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
                if (t.Decals) AddRendererFeature(rd, "UnityEngine.Rendering.Universal.DecalRendererFeature", "Decals");
                EditorUtility.SetDirty(rd);

                var a = UniversalRenderPipelineAsset.Create(rd);
                AssetDatabase.CreateAsset(a, aPath);
                a.renderScale = 1f;                                      // runtime: QualityAutoSelector (ekran hündürlüyünə görə)
                a.msaaSampleCount = t.Msaa;
                a.shadowDistance = t.ShadowDist;
                a.shadowCascadeCount = t.Cascades;
                a.maxAdditionalLightsCount = t.AddLights;
                a.supportsCameraDepthTexture = t.DepthTex;
                a.supportsCameraOpaqueTexture = false;
                var so = new SerializedObject(a);
                Set(so, "m_SupportsHDR", t.Hdr);
                Set(so, "m_ColorGradingMode", t.Hdr ? 1 : 0);              // HDR tonlama: LDR 1-dən parlaq hər şeyi (alov, lampa) kəsirdi
                Set(so, "m_MainLightShadowsSupported", t.Shadows);
                Set(so, "m_MainLightShadowmapResolution", t.ShadowRes);
                Set(so, "m_SoftShadowsSupported", t.Soft);
                Set(so, "m_SoftShadowQuality", t.SoftQ);                 // 1 Low, 2 Medium
                Set(so, "m_AdditionalLightsRenderingMode", 1);           // Per Pixel
                Set(so, "m_AdditionalLightShadowsSupported", t.AddShadows);
                Set(so, "m_AdditionalLightsShadowmapResolution", 1024);
                Set(so, "m_EnableLODCrossFade", false);                  // keçid zamanı iki LOD birdən çəkilirdi
                Set(so, "m_UpscalingFilter", t.Fsr ? 3 : 0);             // 0 Auto (bilinear), 3 FSR 1.0
                Set(so, "m_UseSRPBatcher", true);
                Set(so, "m_SupportsLightCookies", false);                // istifadə olunmur; variantları iki dəfə artırırdı
                Set(so, "m_SupportsDynamicBatching", false);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(a);
                assets[i] = a;
            }
            AssetDatabase.SaveAssets();

            GraphicsSettings.defaultRenderPipeline = assets[2];
            AlwaysInclude("BakuQuarantine/VfxSafeFlipbook", "BakuQuarantine/VfxSafeErosion");   // Vfx.cs Shader.Find ilə yükləyir

            // QualitySettings: 4 səviyyə, hər birinə öz URP asset-i
            var qs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var arr = qs.FindProperty("m_QualitySettings");
            arr.arraySize = Tiers.Length;
            for (int i = 0; i < Tiers.Length; i++)
            {
                var t = Tiers[i]; var e = arr.GetArrayElementAtIndex(i);
                SetRel(e, "name", t.Name);
                SetRel(e, "customRenderPipeline", assets[i]);
                SetRel(e, "lodBias", t.LodBias); SetRel(e, "meshLodThreshold", t.MeshLod);        // uzaq əşyada icazə verilən xəta, piksel (MeshLods.cs)
                SetRel(e, "maximumLODLevel", t.MaxLod);
                SetRel(e, "globalTextureMipmapLimit", t.TexLimit);
                SetRel(e, "anisotropicTextures", i >= 3 ? 2 : i == 0 ? 0 : 1);   // Low: söndürülüb (4x süzgəc zəif GPU-da hər pikselə baha başa gəlir)
                SetRel(e, "antiAliasing", 0);           // MSAA URP asset-dədir
                SetRel(e, "vSyncCount", 0);
                SetRel(e, "realtimeReflectionProbes", false);
                SetRel(e, "softParticles", i >= 2);
                SetRel(e, "billboardsFaceCameraPosition", i >= 2);
                SetRel(e, "asyncUploadTimeSlice", 4);   // yükləmədə teksturalar daha tez yüklənsin (ms/kadr)
                SetRel(e, "asyncUploadBufferSize", 32); // MB
                SetRel(e, "skinWeights", i >= 3 ? 4 : 2);   // təpə başına sümük: CPU işidir (24 zombi), 4 yalnız Ultra-da
                SetRel(e, "particleRaycastBudget", i == 0 ? 16 : 64);
            }
            Set(qs, "m_CurrentQuality", 2);
            var per = qs.FindProperty("m_PerPlatformDefaultQuality");
            if (per != null)
                for (int i = 0; i < per.arraySize; i++)
                    SetRel(per.GetArrayElementAtIndex(i), "second", 2);
            qs.ApplyModifiedPropertiesWithoutUndo();
            QualitySettings.SetQualityLevel(2, true);
        }

        static ScriptableRendererFeature AddRendererFeature(ScriptableRendererData rd, string typeName, string name)
        {
            var type = typeof(UniversalRendererData).Assembly.GetType(typeName);
            if (type == null) { Debug.LogWarning("[BQ] Renderer feature tapılmadı: " + typeName); return null; }
            var f = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
            f.name = name;
            AssetDatabase.AddObjectToAsset(f, rd);
            rd.rendererFeatures.Add(f);
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out string _, out long localId))
            {
                var so = new SerializedObject(rd);
                var map = so.FindProperty("m_RendererFeatureMap");
                if (map != null)
                {
                    map.arraySize++;
                    map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            return f;
        }

        /// <summary>Yalnız koddan (Shader.Find) istifadə olunan şeyderlər build-ə düşsün.</summary>
        static void AlwaysInclude(params string[] names)
        {
            var gs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            var arr = gs.FindProperty("m_AlwaysIncludedShaders");
            foreach (var n in names)
            {
                var sh = Shader.Find(n);
                if (sh == null) { Debug.LogWarning("[BQ] şeyder tapılmadı: " + n); continue; }
                bool has = false;
                for (int i = 0; i < arr.arraySize; i++) if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) { has = true; break; }
                if (has) continue;
                arr.arraySize++;
                arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
            }
            gs.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Set(SerializedObject so, string prop, object v)
        {
            var p = so.FindProperty(prop);
            if (p == null) { Debug.LogWarning($"[BQ] '{prop}' tapılmadı ({so.targetObject.GetType().Name}) - Unity versiyasında adı fərqli ola bilər."); return; }
            Assign(p, v);
        }

        static void SetRel(SerializedProperty parent, string prop, object v)
        {
            var p = parent.FindPropertyRelative(prop);
            if (p == null) { Debug.LogWarning($"[BQ] '{prop}' tapılmadı (QualitySettings)."); return; }
            Assign(p, v);
        }

        static void Assign(SerializedProperty p, object v)
        {
            switch (v)
            {
                case bool b: p.boolValue = b; break;
                case int i: p.intValue = i; break;      // enum üçün də dəyər: enumValueIndex sıra nömrəsidir, kölgə xəritəsi (1024) və sümük sayı (4) səssizcə yazılmırdı
                case float f: p.floatValue = f; break;
                case string s: p.stringValue = s; break;
                case UnityEngine.Object o: p.objectReferenceValue = o; break;
            }
        }

        // ================================================================== 3) Materiallar
        static void EnsureMaterials()
        {
            Directory.CreateDirectory(MaterialsDir);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) throw new Exception("URP Lit shader tapılmadı - URP paketi quraşdırılıbmı?");

            // M_<Tekstura> + Blender kitinin material_map.json-dakı əlavə materialları (M_Ashlar -> Limestone və s.)
            var pairs = new List<KeyValuePair<string, string>>();
            var tints = new Dictionary<string, Color>();
            foreach (var n in TextureMaterials) pairs.Add(new KeyValuePair<string, string>("M_" + n, n));
            const string mapPath = "Assets/Art/material_map.json";
            if (File.Exists(mapPath))
            {
                var mm = JsonUtility.FromJson<MatMap>(File.ReadAllText(mapPath));
                if (mm?.items != null)
                    foreach (var it in mm.items)
                    {
                        if (it.tint != null && it.tint.Length >= 3) tints[it.material] = new Color(it.tint[0], it.tint[1], it.tint[2]);
                        if (!pairs.Exists(q => q.Key == it.material) && Tex(it.texture, "Albedo") != null)
                            pairs.Add(new KeyValuePair<string, string>(it.material, it.texture));
                    }
            }
            foreach (var pr in pairs)
            {
                var n = pr.Value;
                var m = GetOrCreateMat(pr.Key, lit);
                m.SetColor("_BaseColor", tints.TryGetValue(pr.Key, out var tint) ? tint : Color.white);
                m.SetTexture("_BaseMap", Tex(n, "Albedo"));
                var nrm = Tex(n, "Normal");
                m.SetTexture("_BumpMap", nrm); m.SetFloat("_BumpScale", 1f);
                Kw(m, "_NORMALMAP", nrm != null);
                var ms = Tex(n, "MetallicSmoothness");
                m.SetTexture("_MetallicGlossMap", ms);
                m.SetFloat("_Smoothness", 1f);
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_SmoothnessTextureChannel", 0f);
                Kw(m, "_METALLICSPECGLOSSMAP", ms != null);
                var ao = Tex(n, "AO");
                m.SetTexture("_OcclusionMap", ao); m.SetFloat("_OcclusionStrength", 1f);
                Kw(m, "_OCCLUSIONMAP", ao != null);
                EditorUtility.SetDirty(m);
            }
            // ot və ağac yarpaqları: alfa-kəsik, iki tərəfli
            foreach (var cutName in new[] { "M_Weeds", "M_Leaves" })
            {
                var weeds = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/{cutName}.mat");
                if (weeds == null) continue;
                weeds.SetFloat("_AlphaClip", 1f); weeds.SetFloat("_Cutoff", 0.45f); weeds.EnableKeyword("_ALPHATEST_ON");
                weeds.SetFloat("_Cull", 0f); weeds.SetOverrideTag("RenderType", "TransparentCutout");
                weeds.renderQueue = (int)RenderQueue.AlphaTest;
                weeds.SetFloat("_Smoothness", 0.1f);
                EditorUtility.SetDirty(weeds);
            }
            var lamp = GetOrCreateMat("M_LampEmissive", lit);
            lamp.SetColor("_BaseColor", new Color(1f, 0.85f, 0.6f));
            lamp.SetColor("_EmissionColor", new Color(1f, 0.68f, 0.35f) * 6f);
            Kw(lamp, "_EMISSION", true);
            lamp.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            var car = GetOrCreateMat("M_CarPaint", lit);
            car.SetColor("_BaseColor", new Color(0.25f, 0.27f, 0.3f)); car.SetFloat("_Smoothness", 0.55f); car.SetFloat("_Metallic", 0.4f);
            var rub = GetOrCreateMat("M_Rubber", lit);
            rub.SetColor("_BaseColor", new Color(0.03f, 0.03f, 0.03f)); rub.SetFloat("_Smoothness", 0.2f);
            foreach (var m in new[] { lamp, car, rub }) EditorUtility.SetDirty(m);
            // teksturasız materiallar (bq_lib.FLAT ilə eyni): 28 May kit-i
            void Flat(string n, Color c, float smooth, float metal, float emis)
            {
                var fm = GetOrCreateMat(n, lit);
                fm.SetColor("_BaseColor", c); fm.SetFloat("_Smoothness", smooth); fm.SetFloat("_Metallic", metal);
                Kw(fm, "_EMISSION", emis > 0f);
                if (emis > 0f) { fm.SetColor("_EmissionColor", c * emis); fm.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; }
                EditorUtility.SetDirty(fm);
            }
            Flat("M_GlassModern", new Color(0.22f, 0.29f, 0.34f), 0.92f, 0.4f, 0f);
            Flat("M_Steel", new Color(0.45f, 0.46f, 0.48f), 0.6f, 0.9f, 0f);
            Flat("M_TrainPaint", new Color(0.13f, 0.27f, 0.31f), 0.45f, 0.3f, 0f);
            Flat("M_TrainStripe", new Color(0.75f, 0.62f, 0.2f), 0.5f, 0.2f, 0f);
            Flat("M_MetroRed", new Color(0.72f, 0.04f, 0.04f), 0.6f, 0f, 1.5f);
            Flat("M_SignWhite", new Color(0.95f, 0.95f, 0.92f), 0.6f, 0f, 2.5f);
            Flat("M_RoadPaint", new Color(0.82f, 0.82f, 0.78f), 0.35f, 0f, 0f);
            EnsureAssetMaterials(lit);
            // pəncərələr: arxasında saxta otaq (interior mapping) - binalar "boş qutu" kimi görünməsin
            var iw = Shader.Find("BakuQuarantine/InteriorWindow");
            if (iw != null)
                foreach (var (n, lit01, depth) in new[] { ("M_GlassOld", 0.13f, 0.8f), ("M_Window", 0.1f, 1.0f) })
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/{n}.mat");
                    if (m == null) continue;
                    var t = m.GetTexture("_BaseMap");
                    m.shader = iw;
                    m.SetTexture("_BaseMap", t);
                    m.SetFloat("_LitChance", lit01); m.SetFloat("_RoomDepth", depth);
                    EditorUtility.SetDirty(m);
                }
            else Debug.LogWarning("[BQ] InteriorWindow şeyderi tapılmadı");
            AssetDatabase.SaveAssets();
        }

        // ---- xarici yüksək poliqonlu modellərin materialları (tools/blender/import_assets.py -> asset_materials.json)
        [Serializable] class AMat
        {
            public string name, albedo, normal, ms, ao, emission, alpha = "opaque";
            public float[] color, emissionColor;
            public float metallic, smoothness = 0.5f, cutoff = 0.5f, emissionStrength = 1f;
            public bool doubleSided;
        }
        [Serializable] class AMatList { public AMat[] materials; }

        static void EnsureAssetMaterials(Shader lit)
        {
            // xəritə obyektləri (import_assets.py) və silahlar (import_weapons.py)
            foreach (var path in new[] { "Assets/Art/asset_materials.json", "Assets/Art/weapon_materials.json" })
                EnsureAssetMaterials(lit, path);
        }

        static void EnsureAssetMaterials(Shader lit, string path)
        {
            if (!File.Exists(path)) return;
            var list = JsonUtility.FromJson<AMatList>(File.ReadAllText(path));
            if (list?.materials == null) return;
            Texture2D T(string p) => string.IsNullOrEmpty(p) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            foreach (var a in list.materials)
            {
                var m = GetOrCreateMat(a.name, lit);
                // glTF rəngi xətti fəzadadır; Material.SetColor sRGB gözləyir
                var c = a.color != null && a.color.Length >= 3 ? new Color(a.color[0], a.color[1], a.color[2]).gamma : Color.white;
                c.a = a.color != null && a.color.Length > 3 ? a.color[3] : 1f;
                m.SetColor("_BaseColor", c);
                m.SetTexture("_BaseMap", T(a.albedo));
                var nrm = T(a.normal);
                m.SetTexture("_BumpMap", nrm); m.SetFloat("_BumpScale", 1f); Kw(m, "_NORMALMAP", nrm != null);
                var ms = T(a.ms);
                m.SetTexture("_MetallicGlossMap", ms); Kw(m, "_METALLICSPECGLOSSMAP", ms != null);
                m.SetFloat("_Metallic", ms != null ? 1f : a.metallic);
                m.SetFloat("_Smoothness", ms != null ? 1f : a.smoothness);
                m.SetFloat("_SmoothnessTextureChannel", 0f);
                var ao = T(a.ao);
                m.SetTexture("_OcclusionMap", ao); m.SetFloat("_OcclusionStrength", 1f); Kw(m, "_OCCLUSIONMAP", ao != null);
                var em = T(a.emission);
                bool emis = em != null || (a.emissionColor != null && a.emissionColor.Length >= 3);
                Kw(m, "_EMISSION", emis);
                if (emis)
                {
                    var ec = em != null ? Color.white : new Color(a.emissionColor[0], a.emissionColor[1], a.emissionColor[2]).gamma;
                    m.SetTexture("_EmissionMap", em);
                    m.SetColor("_EmissionColor", ec * Mathf.Clamp(a.emissionStrength, 0.5f, 8f));
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                // şəffaflıq: şüşələr (blend) və yarpaq/tor (clip)
                m.SetFloat("_Cull", a.doubleSided || a.alpha != "opaque" ? 0f : 2f);
                if (a.alpha == "clip")
                {
                    m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", a.cutoff); m.EnableKeyword("_ALPHATEST_ON");
                    m.SetFloat("_Surface", 0f); m.SetOverrideTag("RenderType", "TransparentCutout");
                    m.renderQueue = (int)RenderQueue.AlphaTest;
                }
                else if (a.alpha == "blend")
                {
                    m.SetFloat("_AlphaClip", 0f); m.DisableKeyword("_ALPHATEST_ON");
                    m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
                    m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = (int)RenderQueue.Transparent;
                }
                else
                {
                    m.SetFloat("_AlphaClip", 0f); m.DisableKeyword("_ALPHATEST_ON"); m.SetFloat("_Surface", 0f);
                    m.SetFloat("_ZWrite", 1f); m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.SetOverrideTag("RenderType", "Opaque"); m.renderQueue = -1;
                }
                m.enableInstancing = false;                           // SRP Batcher var; instancing şeyder variantlarını iki dəfə artırırdı
                EditorUtility.SetDirty(m);
            }
            Debug.Log($"[BQ] Xarici model materialları ({System.IO.Path.GetFileName(path)}): {list.materials.Length}");
        }

        // ---- xəritədə Asset_<növ>_<n> markerlərinə yüksək poliqonlu prefabları yerləşdir (NavMesh bake-dən əvvəl)
        [Serializable] class ACatItem { public string name, kind, fbx, author, license, title; public float[] bounds; public float sink; }
        [Serializable] class ACat { public ACatItem[] assets; }

        static readonly Dictionary<Material, Material> burntCache = new Dictionary<Material, Material>();
        static readonly Dictionary<Material, Material> offCache = new Dictionary<Material, Material>();

        static Material Variant(Material src, string suffix, Dictionary<Material, Material> cache, Action<Material> edit)
        {
            if (src == null) return null;
            if (cache.TryGetValue(src, out var v) && v != null) return v;
            var p = $"{MaterialsDir}/Assets/{src.name}{suffix}.mat";
            Directory.CreateDirectory(MaterialsDir + "/Assets");
            v = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (v == null) { v = new Material(src) { name = src.name + suffix }; AssetDatabase.CreateAsset(v, p); }
            else v.CopyPropertiesFromMaterial(src);
            edit(v); EditorUtility.SetDirty(v);
            cache[src] = v;
            return v;
        }

        static int PlaceExternalAssets(List<GameObject> all, Transform root)
        {
            const string catPath = "Assets/Resources/asset_catalog.json";
            var markers = all.Where(g => g != null && g.name.StartsWith("Asset_")).ToList();
            if (markers.Count == 0 || !File.Exists(catPath)) return 0;
            var cat = JsonUtility.FromJson<ACat>(File.ReadAllText(catPath));
            var byKind = new Dictionary<string, List<GameObject>>();
            var sinkOf = new Dictionary<GameObject, float>();
            foreach (var a in cat?.assets ?? new ACatItem[0])
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(a.fbx);
                if (pf == null) { Debug.LogWarning("[BQ] Asset FBX yoxdur: " + a.fbx); continue; }
                if (!byKind.TryGetValue(a.kind, out var l)) byKind[a.kind] = l = new List<GameObject>();
                l.Add(pf);
                sinkOf[pf] = a.sink;
            }
            var group = new GameObject("ExternalAssets").transform;
            group.SetParent(root, false);
            int placed = 0;
            // LOD həddləri (ekran hündürlüyünə nisbət). Əvvəl 0.12/0.035 idi - 80-120 min üçbucaqlı LOD0 30+ m-də qalırdı.
            // 2026-12: audit - bir baxışda 93 zeytun LOD1-də (590k üçbucaq), fənərlər 30k-lıq LOD0-da uzaqda qalırdı;
            // son hədd 0.8% ekran idi (demək olar üfüqə qədər çəkilirdi). Uzaqda daha tez sadə LOD-a keçib gizlənir.
            float[] lodH = { 0.16f, 0.05f, 0.015f };
            float[] lodFoliage = { 0.30f, 0.15f, 0.02f };        // ağaclar böyükdür: LOD0 yalnız yaxında, LOD1 qısa zolaqda
            float[] lodTall = { 0.35f, 0.12f, 0.02f };           // fənər/dirək: hündür-nazik, sərhəd hündürlüyü LOD-u uzaqda saxlayırdı
            int proxies = 0;
            foreach (var mk in markers)
            {
                // ad: Asset_<növ>[_off]_<n>
                var body = mk.name.Substring(6);
                int us = body.LastIndexOf('_');
                int idx = 0;
                if (us > 0 && int.TryParse(body.Substring(us + 1), out idx)) body = body.Substring(0, us);
                bool off = body.EndsWith("_off");
                if (off) body = body.Substring(0, body.Length - 4);
                string kind = body; bool burnt = false;
                if (!byKind.ContainsKey(kind) && kind.EndsWith("_burnt")) { kind = kind.Substring(0, kind.Length - 6); burnt = true; }
                if (!byKind.TryGetValue(kind, out var variants) || variants.Count == 0) continue;
                var pf = variants[(int)(unchecked((uint)idx * 2654435761u) % (uint)variants.Count)];
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                inst.name = $"A_{kind}_{idx}";
                inst.transform.SetParent(group, true);
                inst.transform.SetPositionAndRotation(mk.transform.position + Vector3.down * (sinkOf.TryGetValue(pf, out var sk) ? sk : 0f), mk.transform.rotation);
                bool foliage = kind.StartsWith("tree") || kind == "bush";
                int layer = foliage ? L_Foliage : L_Props;
                inst.layer = layer;

                var rends = inst.GetComponentsInChildren<MeshRenderer>(true);
                if (kind == "lamp_old" && mk.transform.position.y < 1f) AddLampPost(inst, rends, layer);
                bool hasLods = rends.Any(x => x.name.EndsWith("_LOD1") || x.name.EndsWith("_LOD2"));
                foreach (var r in rends)
                {
                    r.gameObject.layer = layer;
                    r.receiveGI = ReceiveGI.LightProbes;
                    r.reflectionProbeUsage = foliage ? ReflectionProbeUsage.Off : ReflectionProbeUsage.BlendProbes;
                    // kölgəni ayrıca sadə mesh (_ShadowProxy) salır; LOD-ların özü kölgə çəkmir (kölgə keçidində üçbucaq 10x az)
                    r.shadowCastingMode = hasLods || kind == "bush" ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    // BatchingStatic YOX: statik birləşdirmə hər nüsxənin yüksək poliqonlu meshini səhnəyə köçürürdü (APK ~880 MB)
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.OccludeeStatic);
                    if (burnt || off)
                    {
                        var mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++)
                        {
                            if (burnt)
                                mats[i] = Variant(mats[i], "_Burnt", burntCache, v =>
                                {
                                    v.SetColor("_BaseColor", new Color(0.16f, 0.14f, 0.13f));
                                    v.SetFloat("_Smoothness", 0.12f); v.SetFloat("_Metallic", 0.2f);
                                    v.DisableKeyword("_EMISSION");
                                    if (v.GetFloat("_Surface") > 0.5f) v.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.05f, 0.25f));
                                });
                            else if (mats[i] != null && mats[i].IsKeywordEnabled("_EMISSION"))
                                mats[i] = Variant(mats[i], "_Off", offCache, v => { v.DisableKeyword("_EMISSION"); v.SetColor("_EmissionColor", Color.black); });
                        }
                        r.sharedMaterials = mats;
                    }
                }
                // kölgə proksisi: proplar üçün LOD2 (8%), ağaclar üçün LOD1 (alfa kəsikli yarpaqlar LOD2-də dağılır).
                // Kol kölgə salmır. Səviyyəyə görə TierVisuals söndürür (Low-da proplar, Low/Medium-da ağaclar).
                Renderer proxy = null;
                if (hasLods && kind != "bush")
                {
                    var src = rends.FirstOrDefault(x => x.name.EndsWith(foliage ? "_LOD1" : "_LOD2")) ?? rends.FirstOrDefault(x => x.name.EndsWith("_LOD1"));
                    var smf = src != null ? src.GetComponent<MeshFilter>() : null;
                    if (smf != null && smf.sharedMesh != null)
                    {
                        var pg = new GameObject(inst.name + "_ShadowProxy", typeof(MeshFilter), typeof(MeshRenderer));
                        pg.layer = layer;
                        pg.transform.SetParent(src.transform.parent, false);
                        pg.transform.SetLocalPositionAndRotation(src.transform.localPosition, src.transform.localRotation);
                        pg.transform.localScale = src.transform.localScale;
                        var pr = pg.GetComponent<MeshRenderer>();
                        // maşının kölgəsi bir çəkilişdir: VAZ-ın 31 materialı kölgə keçidində 31 çəkiliş idi. Ağacda yarpaq kəsiyi var, o olduğu kimi qalır
                        bool one = !foliage && smf.sharedMesh.subMeshCount > 1;
                        pg.GetComponent<MeshFilter>().sharedMesh = one ? OneSubMesh(smf.sharedMesh) : smf.sharedMesh;
                        pr.sharedMaterials = one ? new[] { src.sharedMaterials.FirstOrDefault(x => x && x.renderQueue < 2450) ?? src.sharedMaterials[0] } : src.sharedMaterials;
                        pr.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                        pr.receiveShadows = false; pr.lightProbeUsage = LightProbeUsage.Off; pr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                        GameObjectUtility.SetStaticEditorFlags(pg, StaticEditorFlags.OccludeeStatic);
                        proxy = pr; proxies++;
                    }
                }
                // LOD qrupu (FBX importun avtomatik LODGroup-unu yeniləyirik)
                var lods = new List<LOD>();
                var hs = foliage ? lodFoliage : kind.StartsWith("lamp") || kind == "hydrant" ? lodTall : lodH;
                // çox ağır LOD0 (BTR 90k, Volqa 70k, zeytun 67k) telefonda heç vaxt lazım deyil: yaxında da LOD1 kifayətdir
                var r0h = rends.FirstOrDefault(x => x.name.EndsWith("_LOD0")); bool skip0 = r0h != null && rends.Any(x => x.name.EndsWith("_LOD1")) && r0h.GetComponent<MeshFilter>() is MeshFilter hm && hm.sharedMesh && Enumerable.Range(0, hm.sharedMesh.subMeshCount).Sum(k => (long)hm.sharedMesh.GetIndexCount(k)) / 3 > 40000;
                if (skip0) r0h.enabled = false;
                for (int i = skip0 ? 1 : 0; i < 3; i++)
                {
                    var rr = rends.FirstOrDefault(x => x.name.EndsWith("_LOD" + i));
                    if (rr == null) continue;
                    lods.Add(new LOD(hs[i], proxy != null && i < 2 ? new Renderer[] { rr, proxy } : new Renderer[] { rr }));
                }
                if (lods.Count > 0)
                {
                    var lg = inst.GetComponent<LODGroup>();
                    if (lg == null) lg = inst.AddComponent<LODGroup>();
                    lg.SetLODs(lods.ToArray()); lg.fadeMode = LODFadeMode.None; lg.animateCrossFading = false;
                    lg.RecalculateBounds();
                }
                // kolliziya: ağaclar - yalnız gövdə (kapsul); digərləri LOD0 sərhədləri ilə qutu (dirəklər: nazik)
                var r0 = rends.FirstOrDefault(x => x.name.EndsWith("_LOD0")) ?? rends.FirstOrDefault();
                if (kind.StartsWith("tree"))
                {
                    var cc = inst.AddComponent<CapsuleCollider>();
                    cc.direction = 1; cc.radius = 0.35f; cc.height = 3.2f; cc.center = new Vector3(0, 1.6f, 0);
                }
                else if (kind == "bush") { }                     // kol: içindən keçmək olur
                else if (r0 != null)
                {
                    var mf = r0.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        var b = mf.sharedMesh.bounds;
                        var bc = r0.gameObject.AddComponent<BoxCollider>();
                        bc.center = b.center; bc.size = b.size;
                        if (kind.StartsWith("lamp"))
                        {
                            // dirək: yalnız aşağı hissə (yuxarıdakı qol/fənər üçün kolliziya lazım deyil)
                            var up = r0.transform.InverseTransformDirection(Vector3.up);
                            var s3 = new Vector3(0.35f, 0.35f, 0.35f);
                            var sz = Vector3.Scale(b.size, new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z)));
                            bc.size = s3 + sz;
                        }
                    }
                }
                placed++;
            }
            Debug.Log($"[BQ] Xarici modellər yerləşdirildi: {placed}/{markers.Count}, kölgə proksisi {proxies} ({string.Join(", ", byKind.Select(k => k.Key + ":" + k.Value.Count))})");
            return placed;
        }

        static readonly Dictionary<Mesh, Mesh> oneCache = new Dictionary<Mesh, Mesh>();
        /// <summary>Bütün hissələri bir siyahıda birləşdirir (yalnız kölgə üçün: mövqe və normal). Assets/Generated/Meshes-ə yazılır.</summary>
        static Mesh OneSubMesh(Mesh m)
        {
            if (oneCache.TryGetValue(m, out var c) && c != null) return c;
            var n = new Mesh { name = m.name + "_Shadow", indexFormat = m.indexFormat };
            n.vertices = m.vertices; n.normals = m.normals; n.SetTriangles(m.triangles, 0); n.RecalculateBounds(); MeshUtility.Optimize(n);
            Directory.CreateDirectory("Assets/Generated/Meshes"); string p = $"Assets/Generated/Meshes/{n.name}.asset";
            AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(n, p); oneCache[m] = n; return n;
        }

        /// <summary>Divar fənəri divarsız yerdədirsə (meydan, geniş küçə) dirəyə bərkidilir - əvvəl qolu yolun ortasında yerdə dururdu.</summary>
        static void AddLampPost(GameObject inst, MeshRenderer[] rends, int layer)
        {
            const float lift = 2.35f;                                      // divar fənərləri ilə eyni hündürlük (asset_place.WALL_Z)
            var r0 = rends.FirstOrDefault(x => x.name.EndsWith("_LOD0")) ?? rends.FirstOrDefault();
            var mesh = r0 != null && r0.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
            if (mesh == null) return;
            var vs = mesh.vertices.Select(v => r0.transform.TransformPoint(v)).ToArray();
            float lo = vs.Min(v => v.y), tall = vs.Max(v => v.y) - lo, y0 = inst.transform.position.y;
            var foot = vs.Where(v => v.y < lo + tall * 0.12f).ToArray();   // qolun divara bərkidilən lövhəsinin alt ucu
            var c = foot.Aggregate(Vector3.zero, (a, b) => a + b) / foot.Length;
            var mid = r0.bounds.center; var outw = new Vector3(c.x - mid.x, 0f, c.z - mid.z).normalized;
            inst.transform.position += Vector3.up * lift;
            var mat = GetOrCreateMat("M_LampPost", Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", new Color(0.045f, 0.045f, 0.05f)); mat.SetFloat("_Metallic", 0.55f); mat.SetFloat("_Smoothness", 0.35f); EditorUtility.SetDirty(mat);
            void Part(string name, float r, float from, float to, bool solid)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                g.name = inst.name + name; g.layer = layer; g.transform.SetParent(inst.transform.parent, true);
                g.transform.position = new Vector3(c.x, y0 + (from + to) * 0.5f, c.z) + outw * 0.045f;
                g.transform.localScale = new Vector3(r * 2f, (to - from) * 0.5f, r * 2f);
                var mr = g.GetComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.receiveGI = ReceiveGI.LightProbes;
                if (!solid) UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
                GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.OccludeeStatic);
            }
            Part("_Post", 0.055f, 0f, lift + tall * 0.42f, true);
            Part("_PostBase", 0.12f, 0f, 0.42f, false);
            Part("_PostCap", 0.075f, lift + tall * 0.42f, lift + tall * 0.42f + 0.06f, false);
        }

        [Serializable] class MatMapItem { public string material; public string texture; public float tileMeters; public float[] tint; }
        [Serializable] class MatMap { public MatMapItem[] items; }

        static Material GetOrCreateMat(string name, Shader sh)
        {
            string p = $"{MaterialsDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, p); }
            else m.shader = sh;
            return m;
        }

        static Texture2D Tex(string n, string kind) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesDir}/T_{n}_{kind}.png");

        static void Kw(Material m, string kw, bool on) { if (on) m.EnableKeyword(kw); else m.DisableKeyword(kw); }

        static void RemapModels()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Models" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                if (AssetImporter.GetAtPath(path) is ModelImporter mi)
                {
                    mi.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere);
                    mi.SaveAndReimport();
                }
            }
        }

        // ================================================================== 4) Səhnələr
        static void BuildMenuScene()
        {
            Directory.CreateDirectory("Assets/Scenes");
            var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.06f, 0.08f);
            new GameObject("MenuRoot (Addım 3: LobbyUI)");
            EditorSceneManager.SaveScene(s, MenuScene);
        }

        static void OpenMap()
        {
            var cur = EditorSceneManager.GetActiveScene().path;
            if (MapSpecs.Any(m => m.Scene == cur)) return;
            EditorSceneManager.OpenScene(MapScene, OpenSceneMode.Single);
        }

        static void BuildMapScene(MapSpec spec)
        {
            if (!string.IsNullOrEmpty(spec.Town)) { BuildTownScene(spec); return; }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(spec.Fbx);
            if (prefab == null) throw new Exception("Xəritə FBX tapılmadı: " + spec.Fbx);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var map = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            map.name = spec.Name;
            // FBX prefab bağlantısını açırıq: proplar qruplara köçürülür, komponentlər sərbəst əlavə olunur.
            // FBX yenilənəndə səhnəni "2. Yalnız xəritə səhnəsini yenidən qur" ilə yenidən yarat.
            PrefabUtility.UnpackPrefabInstance(map, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            var all = map.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject).ToList();
            GameObject Find(string n) => all.FirstOrDefault(g => g.name == n);
            List<GameObject> Prefix(string p) => all.Where(g => g.name.StartsWith(p)).ToList();

            const StaticEditorFlags staticFlags = StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic |
                                                  StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic |
                                                  StaticEditorFlags.ReflectionProbeStatic;

            // --- statik mühit
            var play = all.Where(g => g.name.StartsWith("Route_") || g.name.StartsWith("Loop_")).Select(g => g.transform.position).ToList();
            foreach (var go in all)
            {
                if (go.name.StartsWith("Decor_"))
                {
                    // xırda dağıntı/ot: kolliziyasız, lightmap-siz (light probe ilə işıqlanır)
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);
                    go.layer = L_Decor;                      // keyfiyyət səviyyəsinə görə yaxından kəsilir (QualityAutoSelector.ApplyCamera)
                    var dr = go.GetComponent<MeshRenderer>();
                    if (dr) { dr.receiveGI = ReceiveGI.LightProbes; dr.shadowCastingMode = ShadowCastingMode.Off; }
                    continue;
                }
                bool isStatic = go.name.StartsWith("Static_") || go.name.StartsWith("Buildings_");
                if (!isStatic) continue;
                GameObjectUtility.SetStaticEditorFlags(go, staticFlags);
                go.layer = L_Environment;
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null && go.name.StartsWith("Static_Ground")) mr.shadowCastingMode = ShadowCastingMode.Off;   // yer kölgə salmır (kölgə keçidində ən böyük mesh idi)
                if (mr != null)
                {
                    var so = new SerializedObject(mr);
                    var sc = so.FindProperty("m_ScaleInLightmap");
                    if (sc != null) { sc.floatValue = LightmapDensity(go, mr.bounds, play) / LightmapTexels; so.ApplyModifiedPropertiesWithoutUndo(); }
                }
                // Collider: yer/proplar öz meshi; binalar LOD1 meshi ilə (yüngül, forması eyni)
                if (go.name.StartsWith("Static_") && go.GetComponent<MeshFilter>() != null)
                    go.AddComponent<MeshCollider>();
                if (go.name.StartsWith("Buildings_") && go.name.EndsWith("_LOD1"))
                    go.AddComponent<MeshCollider>();
            }

            // --- LOD qrupları: Unity FBX importda bütün xəritə üçün TƏK LODGroup yaradır (kökdə) - bu işləmir.
            //     Onu silib hər Buildings_X_Y bloku üçün ayrıca LODGroup qururuq (LOD0/LOD1/LOD2 uşaqları).
            foreach (var lg in map.GetComponentsInChildren<LODGroup>(true))
                UnityEngine.Object.DestroyImmediate(lg);
            float[] lodH = { 0.30f, 0.10f, 0.012f };
            int lodGroups = 0, bProxies = 0;
            foreach (var parent in all.Where(g => g.name.StartsWith("Buildings_") && !g.name.Contains("_LOD")))
            {
                var rs = new Renderer[3];
                for (int i = 0; i < 3; i++)
                {
                    var child = parent.transform.Find(parent.name + "_LOD" + i);
                    rs[i] = child ? child.GetComponent<Renderer>() : null;
                }
                // kölgə proksisi: LOD0-ın (pəncərə detalları, karnizlər) əvəzinə LOD1 meshi kölgə xəritəsinə çəkilir.
                // LOD1 meshi onsuz da build-dədir (MeshCollider), ona görə ölçü artmır.
                Renderer proxy = null;
                var mf1 = rs[1] != null ? rs[1].GetComponent<MeshFilter>() : null;
                if (rs[0] != null && mf1 != null && mf1.sharedMesh != null)
                {
                    var pg = new GameObject(parent.name + "_ShadowProxy", typeof(MeshFilter), typeof(MeshRenderer));
                    pg.layer = L_Environment;
                    pg.transform.SetParent(rs[1].transform.parent, false);
                    pg.transform.SetLocalPositionAndRotation(rs[1].transform.localPosition, rs[1].transform.localRotation);
                    pg.transform.localScale = rs[1].transform.localScale;
                    pg.GetComponent<MeshFilter>().sharedMesh = mf1.sharedMesh;
                    var pr = pg.GetComponent<MeshRenderer>();
                    pr.sharedMaterials = rs[1].sharedMaterials;
                    pr.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    pr.receiveShadows = false; pr.lightProbeUsage = LightProbeUsage.Off; pr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    GameObjectUtility.SetStaticEditorFlags(pg, StaticEditorFlags.OccludeeStatic);
                    rs[0].shadowCastingMode = ShadowCastingMode.Off;
                    proxy = pr; bProxies++;
                }
                var lods = new List<LOD>();
                for (int i = 0; i < 3; i++)
                    if (rs[i] != null) lods.Add(new LOD(lodH[i], i == 0 && proxy != null ? new[] { rs[0], proxy } : new[] { rs[i] }));
                if (lods.Count == 0) continue;
                var lg = parent.AddComponent<LODGroup>();
                lg.SetLODs(lods.ToArray());
                lg.fadeMode = LODFadeMode.None;
                lg.animateCrossFading = false;
                lg.RecalculateBounds();
                lodGroups++;
            }
            Debug.Log($"[BQ] LODGroup: {lodGroups}, bina kölgə proksisi {bProxies}");

            // --- dinamik proplar
            var zone12 = Find("ZoneBarricade_1to2"); var zone23 = Find("ZoneBarricade_2to3");
            var bar12 = new GameObject("Barricade_Zone1to2"); var bar23 = new GameObject("Barricade_Zone2to3");
            if (zone12) bar12.transform.position = zone12.transform.position;
            if (zone23) bar23.transform.position = zone23.transform.position;
            // arxa küçənin keçidləri (İçərişəhər): Blender teqi -> qrup
            var extraBars = new Dictionary<string, GameObject>();
            foreach (var (tag, nm) in new[] { ("Z24A", "Barricade_Zone2to4A"), ("Z24B", "Barricade_Zone2to4B"), ("Z43", "Barricade_Zone4to3") })
            {
                var mk = Find("ZoneBarricade_" + tag);
                if (mk == null) continue;
                var g = new GameObject(nm); g.transform.position = mk.transform.position; extraBars["_" + tag] = g;
            }
            foreach (var go in Prefix("Dyn_"))
            {
                if (go.GetComponent<MeshFilter>() == null) continue;
                go.layer = L_Props;
                var bc = go.AddComponent<BoxCollider>();
                if (go.name.Contains("StreetLamp"))
                {
                    bc.center = new Vector3(0f, bc.center.y, 0f);
                    bc.size = new Vector3(0.3f, bc.size.y, 0.3f);
                }
                if (go.name.Contains("QuarantineBarricade"))
                {
                    go.layer = L_Barricade;
                    var ob = go.AddComponent<NavMeshObstacle>();
                    ob.shape = NavMeshObstacleShape.Box; ob.center = bc.center; ob.size = bc.size; ob.carving = true;
                    var p = go.transform.position;
                    float d12 = zone12 ? Vector3.Distance(p, zone12.transform.position) : 999f;
                    float d23 = zone23 ? Vector3.Distance(p, zone23.transform.position) : 999f;
                    // Blender zona teqi (_Z12/_Z23): əlavə kəsiklər markerdən uzaqda ola bilər - ad üstünlük təşkil edir
                    var parent = go.name.Contains("_Z12") ? bar12 : go.name.Contains("_Z23") ? bar23 : (d12 < d23 ? bar12 : bar23);
                    foreach (var kv in extraBars) if (go.name.Contains(kv.Key)) parent = kv.Value;
                    go.transform.SetParent(parent.transform, true);
                }
                if (go.name.Contains("Generator"))
                {
                    go.layer = L_Interactable;
                    go.tag = "Interactable";
                }
            }

            // --- xarici yüksək poliqonlu modellər (maşınlar, lampalar, küçə əşyaları)
            PlaceExternalAssets(all, map.transform);

            // --- görünməz sərhəd
            var boundary = Find("Boundary_COL");
            if (boundary != null)
            {
                var mf = boundary.GetComponent<MeshFilter>();
                var mc = boundary.AddComponent<MeshCollider>();
                if (mf != null) mc.sharedMesh = mf.sharedMesh;
                var r = boundary.GetComponent<MeshRenderer>();
                if (r != null) UnityEngine.Object.DestroyImmediate(r);
                boundary.layer = L_Environment;
            }

            // --- markerlər
            foreach (var go in Prefix("PlayerSpawn_").Concat(Prefix("ZombieSpawn_")).Concat(Prefix("BossSpawn")))
                go.tag = "SpawnPoint";

            SetupLighting(all, spec);
            SetupProbes(all);
            SetupAtmosphere(all, spec);

            // --- önizləmə kamerası (Addım 4-də oyunçu kamerası ilə əvəz olunacaq)
            var sp = Find("PlayerSpawn_1"); var r5 = Find("Route_005");
            var camGo = new GameObject("PreviewCamera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.farClipPlane = 450f; cam.useOcclusionCulling = true; cam.fieldOfView = 70f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            if (sp) camGo.transform.position = sp.transform.position + Vector3.up * 1.7f;
            if (sp && r5) camGo.transform.LookAt(r5.transform.position + Vector3.up * 1.5f);

            // --- NavMesh
            var navGo = new GameObject("NavMesh");
            var surf = navGo.AddComponent<NavMeshSurface>();
            surf.collectObjects = CollectObjects.All;
            surf.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surf.layerMask = ~((1 << L_Barricade) | (1 << L_Zombie) | (1 << L_Player));

            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, spec.Scene);
            BakeNavMesh(surf);

            // --- occlusion culling
            StaticOcclusionCulling.smallestOccluder = 3f;
            StaticOcclusionCulling.smallestHole = 0.25f;
            StaticOcclusionCulling.backfaceThreshold = 100f;
            StaticOcclusionCulling.Compute();
            EditorSceneManager.SaveScene(scene, spec.Scene);
            Debug.Log("[BQ] Xəritə səhnəsi quruldu: " + spec.Scene);
        }

        static void BakeNavMesh(NavMeshSurface surf)
        {
            if (surf == null) { Debug.LogWarning("[BQ] NavMeshSurface yoxdur."); return; }
            surf.BuildNavMesh();
            if (surf.navMeshData == null) { Debug.LogError("[BQ] NavMesh bake alınmadı."); return; }
            var scenePath = EditorSceneManager.GetActiveScene().path;
            string dir = string.IsNullOrEmpty(scenePath) ? "Assets/Scenes/02_Map_Icherisheher" : scenePath.Substring(0, scenePath.Length - ".unity".Length);
            Directory.CreateDirectory(dir);
            string p = dir + "/NavMesh.asset";
            AssetDatabase.DeleteAsset(p);
            AssetDatabase.CreateAsset(surf.navMeshData, p);
            EditorUtility.SetDirty(surf);
            Debug.Log("[BQ] NavMesh bake olundu: " + p);
        }

        const float LightmapTexels = 4f;         // LightingSettings.lightmapResolution (teksel/m); obyekt sıxlığı = bu * m_ScaleInLightmap

        /// <summary>Obyektin lightmap sıxlığı (teksel/m): oyunçunun yanındakı divarlar dəqiq, uzaq fon ucuz. Əvvəl hamısı 1.2 idi,
        /// xəritə tək 1024 px-ə sığırdı və bir metrdən ensiz detallar qonşu parçaların işığını götürürdü.</summary>
        static float LightmapDensity(GameObject go, Bounds b, List<Vector3> play)
        {
            if (go.name == "Static_GroundFar") return 0.05f;
            float d = float.MaxValue;
            foreach (var p in play) { var q = p; q.y = b.center.y; d = Mathf.Min(d, b.SqrDistance(q)); }
            d = Mathf.Sqrt(d);
            float t = go.name == "Static_Ground" ? 1.8f : go.name == "Static_Rails" ? 0.8f : d < 10f ? 3f : d < 30f ? 2f : d < 70f ? 0.8f : 0.3f;
            if (go.name.EndsWith("_LOD1")) t *= 0.5f; else if (go.name.EndsWith("_LOD2")) t *= 0.25f;
            var mf = go.GetComponent<MeshFilter>();
            float area = mf != null && mf.sharedMesh != null ? MeshArea(mf.sharedMesh) : 0f;
            return Mathf.Min(t, Mathf.Sqrt(200000f / Mathf.Max(1f, area)));          // bir obyekt atlası təkbaşına tutmasın
        }

        static float MeshArea(Mesh m)
        {
            float a = 0f;
            using (var arr = MeshUtility.AcquireReadOnlyMeshData(m))
            {
                var d = arr[0];
                using (var v = new Unity.Collections.NativeArray<Vector3>(d.vertexCount, Unity.Collections.Allocator.TempJob))
                {
                    d.GetVertices(v);
                    for (int k = 0; k < d.subMeshCount; k++)
                    {
                        var sm = d.GetSubMesh(k);
                        if (sm.topology != MeshTopology.Triangles || sm.indexCount == 0) continue;
                        using (var ix = new Unity.Collections.NativeArray<int>(sm.indexCount, Unity.Collections.Allocator.TempJob))
                        {
                            d.GetIndices(ix, k);
                            for (int i = 0; i + 2 < ix.Length; i += 3) a += Vector3.Cross(v[ix[i + 1]] - v[ix[i]], v[ix[i + 2]] - v[ix[i]]).magnitude;
                        }
                    }
                }
            }
            return a * 0.5f;
        }

        static void SetupLighting(List<GameObject> all, MapSpec spec)
        {
            // Ay işığı (gecə karantin atmosferi)
            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = spec.Moon;
            moon.intensity = spec.MoonIntensity;         // aylı gecə, oyunçu hər şeyi görür
            moon.shadows = LightShadows.Soft;
            moon.lightmapBakeType = LightmapBakeType.Mixed;
            moon.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            RenderSettings.sun = moon;

            // Küçə lampaları: bake edilən build-də tam baked olur (BakeBatch) - bütün lampalar pulsuz işıqlandırır, realtime büdcə
            // yanıb-sönən və hadisə işıqlarına qalır. Bake edilməyən build-də Mixed qalır ki, realtime işıq versin.
            var lampRoot = new GameObject("StreetLights");
            foreach (var m in all.Where(g => g.name.StartsWith("LampLight_")))
            {
                var l = new GameObject(m.name + "_Light").AddComponent<Light>();
                l.transform.SetParent(lampRoot.transform, false);
                l.transform.position = m.transform.position;
                l.type = LightType.Point;
                l.range = 13f;
                l.intensity = 5f;
                l.color = spec.Lamp;
                l.shadows = LightShadows.None;                 // nöqtə işığının kölgəsi 6 kub üzü deməkdir; Ultra-da LightBudget ən yaxın 1-ə verir
                l.lightmapBakeType = LightmapBakeType.Mixed;   // bake olmasa da realtime işıq verir
            }

            // Göy, ambient, duman
            var skyMat = new Material(Shader.Find("Skybox/Procedural")) { name = "SKY_" + spec.Key };
            skyMat.SetFloat("_SunSize", 0.02f);
            skyMat.SetFloat("_AtmosphereThickness", 0.45f);
            skyMat.SetColor("_SkyTint", new Color(0.25f, 0.32f, 0.5f));
            skyMat.SetColor("_GroundColor", new Color(0.05f, 0.05f, 0.06f));
            skyMat.SetFloat("_Exposure", 0.6f);
            // Poly Haven CC0 gecə HDRI-si varsa (tools/textures/polyhaven.json "_hdri"): real səma - bulud, ay, ulduz
            string hdr = $"Assets/Art/Sky/HDRI_{spec.Key}.hdr";
            if (AssetImporter.GetAtPath(hdr) is TextureImporter hi)
            {
                if (hi.textureShape != TextureImporterShape.TextureCube || hi.maxTextureSize != 1024)
                {
                    hi.textureShape = TextureImporterShape.TextureCube; hi.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
                    hi.maxTextureSize = 1024; hi.mipmapEnabled = false; hi.SaveAndReimport();
                }
                var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(hdr);
                var cs = Shader.Find("Skybox/Cubemap");
                if (cube != null && cs != null)
                {
                    skyMat = new Material(cs) { name = "SKY_" + spec.Key };
                    skyMat.SetTexture("_Tex", cube);
                    skyMat.SetColor("_Tint", new Color(0.62f, 0.66f, 0.78f));    // soyuq, bir az tutqun
                    skyMat.SetFloat("_Exposure", spec.Key == "may28" ? 0.75f : 0.6f);
                    skyMat.SetFloat("_Rotation", spec.Key == "may28" ? 140f : 35f);
                    Debug.Log($"[BQ] Səma: HDRI {hdr}");
                }
            }
            Directory.CreateDirectory(SettingsDir);
            AssetDatabase.DeleteAsset(SettingsDir + $"/SKY_{spec.Key}.mat");
            AssetDatabase.CreateAsset(skyMat, SettingsDir + $"/SKY_{spec.Key}.mat");
            RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;            // ay işığında idarə olunan ambient
            RenderSettings.ambientSkyColor = spec.AmbientSky;
            RenderSettings.ambientEquatorColor = spec.AmbientEq;
            RenderSettings.ambientGroundColor = spec.AmbientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = spec.Fog;
            RenderSettings.fogDensity = spec.FogDensity;

            // Lightmap ayarları
            var ls = new LightingSettings
            {
                name = "LS_" + spec.Key,
                bakedGI = true,
                realtimeGI = false,
                mixedBakeMode = MixedLightingMode.Shadowmask,
                lightmapper = LightingSettings.Lightmapper.ProgressiveGPU,
                lightmapResolution = LightmapTexels,
                lightmapPadding = 2,
                lightmapMaxSize = 2048,
                directSampleCount = 24,
                indirectSampleCount = 160,
                environmentSampleCount = 96,
                maxBounces = 2,
                compressLightmaps = true,
                directionalityMode = LightmapsMode.CombinedDirectional,
                ao = true,
                aoMaxDistance = 1.5f,
                filteringMode = LightingSettings.FilterMode.Auto,
            };
            AssetDatabase.DeleteAsset(SettingsDir + $"/LS_{spec.Key}.lighting");
            AssetDatabase.CreateAsset(ls, SettingsDir + $"/LS_{spec.Key}.lighting");
            Lightmapping.lightingSettings = ls;

            // Post-processing
            string profPath = SettingsDir + $"/PP_{spec.Key}.asset";
            AssetDatabase.DeleteAsset(profPath);
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(prof, profPath);
            var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
            var bl = prof.Add<Bloom>(true); bl.threshold.Override(0.95f); bl.intensity.Override(1.25f); bl.scatter.Override(0.72f);
            var ca = prof.Add<ColorAdjustments>(true);
            ca.postExposure.Override(1.0f); ca.contrast.Override(5f); ca.saturation.Override(-10f);
            ca.colorFilter.Override(new Color(0.93f, 0.97f, 1f));
            var vg = prof.Add<Vignette>(true); vg.intensity.Override(0.3f); vg.smoothness.Override(0.45f);
            var fg = prof.Add<FilmGrain>(true); fg.type.Override(FilmGrainLookup.Thin1); fg.intensity.Override(0.15f);
            // kino rəng tonlaması: soyuq (ay) kölgələr, isti (natrium lampa) parlaq yerlər
            var smh = prof.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.94f, 0.98f, 1.06f, 0f));
            smh.midtones.Override(new Vector4(1f, 0.99f, 0.97f, 0f));
            smh.highlights.Override(new Vector4(1.08f, 1.0f, 0.9f, 0.03f));
            var chr = prof.Add<ChromaticAberration>(true); chr.intensity.Override(0.06f);
            foreach (var c in prof.components) AssetDatabase.AddObjectToAsset(c, prof);
            EditorUtility.SetDirty(prof);
            AssetDatabase.SaveAssets();
            var vol = new GameObject("PostProcess").AddComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = prof;
        }

        static void SetupProbes(List<GameObject> all)
        {
            // light probe-lar: marşrut boyu dəhlizdə şəbəkə (yanlara ±5/±10 m), 1 və 3.5 m hündürlükdə; binaların içinə düşənlər atılır.
            // Xarici yüksək poliqonlu modellər (maşın, ağac) və zombilər bu probe-larla işıqlanır.
            var pts = new List<Vector3>();
            // lampanın öz başına düşən nöqtə olmasın: baked lampa 0.3 m-dən zondu partladır, yaxındakı ağac və maşın ağarırdı
            var heads = all.Where(g => g.name.StartsWith("LampLight_") || g.name.StartsWith("LampFlicker_")).Select(g => g.transform.position).ToList();
            void AddPt(Vector3 p)
            {
                if (heads.Any(h => (h - p).sqrMagnitude < 4f)) return;
                if (Physics.CheckSphere(p, 0.35f, ~0, QueryTriggerInteraction.Ignore)) return;
                if (pts.Any(q => (q - p).sqrMagnitude < 9f)) return;
                pts.Add(p);
            }
            var route = all.Where(g => g.name.StartsWith("Route_")).OrderBy(g => g.name).Select(g => g.transform.position).ToList();
            // əsas marşrut + dairəvi yollar (Loop_<i>_<nnn>_Z<z>): arxa küçədə də zombilər düzgün işıqlansın
            var lines = new List<List<Vector3>> { route };
            lines.AddRange(all.Where(g => g.name.StartsWith("Loop_")).GroupBy(g => g.name.Split('_')[1])
                .Select(gr => gr.OrderBy(g => g.name, StringComparer.Ordinal).Select(g => g.transform.position).ToList()));
            foreach (var line in lines)
            for (int i = 0; i < line.Count; i++)
            {
                var p = line[i]; p.y = 0f;
                var fwd = i + 1 < line.Count ? line[i + 1] - line[i] : i > 0 ? line[i] - line[i - 1] : Vector3.forward;
                fwd.y = 0; if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward; fwd.Normalize();
                var side = new Vector3(fwd.z, 0, -fwd.x);
                int steps = Mathf.Max(1, Mathf.CeilToInt((i + 1 < line.Count ? (line[i + 1] - line[i]).magnitude : 0f) / 5f));
                for (int k = 0; k < steps; k++)
                {
                    var c = p + fwd * (k * 5f);
                    foreach (var off in new[] { 0f, -5f, 5f, -10f, 10f })
                        foreach (var hgt in new[] { 1.0f, 3.5f })
                            AddPt(c + side * off + Vector3.up * hgt);
                }
            }
            foreach (var g in all.Where(g => g.name.StartsWith("PlayerSpawn_") || g.name.StartsWith("Generator_") || g.name.StartsWith("ExtractionZone") ||
                                             g.name.StartsWith("BossSpawn") || g.name.StartsWith("LampLight_") || g.name.StartsWith("LampFlicker_")))
            {
                var p = g.transform.position; p.y = 0f;
                AddPt(p + Vector3.up * 1.0f);
                AddPt(p + Vector3.up * 3.5f);
            }
            var lpg = new GameObject("LightProbes").AddComponent<LightProbeGroup>();
            lpg.probePositions = pts.ToArray();
            Debug.Log($"[BQ] Light probe: {pts.Count}");

            // əks probe-ları: hər ~25 m (qutu proyeksiyası - islaq daşda lampaların əksi düzgün düşsün)
            int n = 0; var placed = new List<Vector3>();
            foreach (var line in lines)
            for (int i = 0; i < line.Count; i++)
            {
                bool last = line == route && i == route.Count - 1;
                if (!last && placed.Any(q => (q - line[i]).sqrMagnitude < 25f * 25f)) continue;
                placed.Add(line[i]);
                var rp = new GameObject("ReflectionProbe_" + (n++)).AddComponent<ReflectionProbe>();
                rp.transform.position = new Vector3(line[i].x, 2.5f, line[i].z);
                rp.mode = ReflectionProbeMode.Baked;
                rp.size = new Vector3(34f, 18f, 34f);
                rp.resolution = 128;
                rp.boxProjection = true;
                rp.blendDistance = 4f;
                rp.hdr = false;
            }
            Debug.Log($"[BQ] Əks probe: {n}");
        }

        // ================================================================== atmosfer: lampa halosu/konusu, yerə yayılan duman, yağış
        static Texture2D FxTex(string name, Func<float, float, float> f, int w = 128, int h = 128)
        {
            string p = $"{SettingsDir}/FX_{name}.asset";
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (t != null) return t;
            t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "FX_" + name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                px[y * w + x] = new Color(1, 1, 1, Mathf.Clamp01(f((x + 0.5f) / w, (y + 0.5f) / h)));
            t.SetPixels(px); t.Apply(true);
            AssetDatabase.CreateAsset(t, p);
            return t;
        }

        static Material FxMat(string name, Texture2D tex, Color c, float intensity, bool additive, float soft, float vfade = 0f)
        {
            var sh = Shader.Find("BakuQuarantine/SoftFx");
            if (sh == null) { Debug.LogWarning("[BQ] SoftFx şeyderi yoxdur"); return null; }
            var m = GetOrCreateMat("FX_" + name, sh);
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", c); m.SetFloat("_Intensity", intensity);
            m.SetFloat("_SoftDist", soft); m.SetFloat("_VFade", vfade);
            m.SetFloat("_SrcBlend", additive ? (float)BlendMode.One : (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_FogToBlack", additive ? 1f : 0f);
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Mesh ConeMesh()
        {
            string p = $"{SettingsDir}/FX_LightCone.asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if (m != null) return m;
            const int seg = 20; const float r0 = 0.12f, r1 = 1.9f, h = 3.1f;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d * r0); uv.Add(new Vector2(i / (float)seg, 1f));
                v.Add(d * r1 + Vector3.down * h); uv.Add(new Vector2(i / (float)seg, 0f));
            }
            for (int i = 0; i < seg; i++) { int a = i * 2; tri.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
            m = new Mesh { name = "FX_LightCone" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        static ParticleSystem MakeFxSystem(string name, Transform parent, Vector3 pos, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.layer = L_Decor;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return ps;
        }

        /// <summary>LightFlicker.SeedFor ilə eyni (bu assembly runtime tiplərini görmür).</summary>
        static float FlickerSeed(string name)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (char c in name) { h ^= c; h *= 16777619u; }
                return (h % 997u + 1u) / 1000f;
            }
        }

        /// <summary>Lampa halosu (kameraya baxan kvadrat) və işıq konusunu 60 m-lik xanalarda birləşdirir. Xana sayını qaytarır.</summary>
        static int BuildLampFx(List<GameObject> lamps, Material glowMat, Material coneMat, Transform root, string key)
        {
            foreach (var g in AssetDatabase.FindAssets("FX_LampFx_" + key, new[] { SettingsDir }))
                AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(g));
            const float cell = 60f, R = 0.75f;
            var coneSrc = ConeMesh();
            var cv = coneSrc.vertices; var cuv = coneSrc.uv; var ct = coneSrc.triangles;
            var glowRoot = new GameObject("LampGlow").transform; glowRoot.SetParent(root, false);
            var coneRoot = new GameObject("LampCones").transform; coneRoot.SetParent(root, false);
            int n = 0;
            foreach (var grp in lamps.GroupBy(m => (Mathf.FloorToInt(m.transform.position.x / cell), Mathf.FloorToInt(m.transform.position.z / cell))))
            {
                var list = grp.OrderBy(m => m.name, StringComparer.Ordinal).ToList();
                var center = Vector3.zero;
                foreach (var m in list) center += m.transform.position;
                center /= list.Count; center.y = 0f;
                // halo
                var v = new List<Vector3>(); var uv0 = new List<Vector2>(); var uv1 = new List<Vector4>(); var col = new List<Color32>(); var tri = new List<int>();
                // konus
                var cvv = new List<Vector3>(); var cuv0 = new List<Vector2>(); var cuv1 = new List<Vector4>(); var ccol = new List<Color32>(); var ctri = new List<int>();
                foreach (var m in list)
                {
                    var p = m.transform.position - center;
                    float seed = m.name.StartsWith("LampFlicker_") ? FlickerSeed(m.name) : 0f;
                    int b = v.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        float x = k == 1 || k == 2 ? 1f : -1f, y = k >= 2 ? 1f : -1f;
                        v.Add(p); uv0.Add(new Vector2((x + 1f) * 0.5f, (y + 1f) * 0.5f));
                        uv1.Add(new Vector4(x * R, y * R, seed, 0f)); col.Add(new Color32(255, 255, 255, 255));
                    }
                    tri.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                    int cb = cvv.Count;
                    var cp = p + Vector3.down * 0.05f;
                    for (int k = 0; k < cv.Length; k++)
                    {
                        cvv.Add(cv[k] + cp); cuv0.Add(cuv[k]); cuv1.Add(new Vector4(0f, 0f, seed, 0f)); ccol.Add(new Color32(255, 255, 255, 255));
                    }
                    foreach (var t in ct) ctri.Add(cb + t);
                }
                string id = $"{grp.Key.Item1}_{grp.Key.Item2}".Replace('-', 'm');
                Mesh Make(string nm, List<Vector3> vv, List<Vector2> u0, List<Vector4> u1, List<Color32> cc, List<int> tt, float pad)
                {
                    var mesh = new Mesh { name = nm };
                    mesh.SetVertices(vv); mesh.SetUVs(0, u0); mesh.SetUVs(1, u1); mesh.SetColors(cc); mesh.SetTriangles(tt, 0);
                    mesh.RecalculateBounds();
                    var bb = mesh.bounds; bb.Expand(pad); mesh.bounds = bb;
                    mesh.UploadMeshData(false);
                    AssetDatabase.CreateAsset(mesh, $"{SettingsDir}/{nm}.asset");
                    return mesh;
                }
                void Place(Transform parent, string nm, Mesh mesh, Material mat)
                {
                    var go = new GameObject(nm, typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(parent, false); go.transform.position = center;
                    go.GetComponent<MeshFilter>().sharedMesh = mesh;
                    var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat;
                    r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                    r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    r.allowOcclusionWhenDynamic = true;
                }
                Place(glowRoot, "Glow_" + id, Make($"FX_LampFx_{key}_Glow_{id}", v, uv0, uv1, col, tri, 2.5f), glowMat);
                Place(coneRoot, "Cone_" + id, Make($"FX_LampFx_{key}_Cone_{id}", cvv, cuv0, cuv1, ccol, ctri, 0.5f), coneMat);
                n++;
            }
            return n;
        }

        static void SetupAtmosphere(List<GameObject> all, MapSpec spec)
        {
            var root = new GameObject("Atmosphere").transform;
            var soft = FxTex("Soft", (x, y) => { float d = Mathf.Sqrt((x - .5f) * (x - .5f) + (y - .5f) * (y - .5f)) * 2f; return Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f); });
            var mist = FxTex("Mist", (x, y) =>
            {
                float d = Mathf.Sqrt((x - .5f) * (x - .5f) + (y - .5f) * (y - .5f)) * 2f;
                float n = Mathf.PerlinNoise(x * 4.3f, y * 4.3f) * 0.6f + Mathf.PerlinNoise(x * 9.1f + 3f, y * 9.1f) * 0.4f;
                return Mathf.Clamp01(1f - d) * Mathf.Clamp01(n * 1.4f - 0.2f);
            });
            var cone = FxTex("Cone", (x, y) => Mathf.Pow(y, 1.6f) * (0.55f + 0.45f * Mathf.Sin(x * Mathf.PI * 2f * 3f) * 0f + 0.45f), 32, 64);
            var warm = spec.Lamp;
            var glowMat = FxMat("LampGlow", soft, new Color(warm.r, warm.g * 0.92f, warm.b * 0.8f, 1f), 1.6f, true, 0.3f);
            var coneMat = FxMat("LampCone", cone, new Color(warm.r, warm.g * 0.9f, warm.b * 0.75f, 1f), 0.09f, true, 0.8f, 0.6f);
            var mistMat = FxMat("GroundMist", mist, new Color(spec.Fog.r * 1.5f, spec.Fog.g * 1.5f, spec.Fog.b * 1.5f, 0.11f), 1f, false, 1.5f);
            foreach (var m in new[] { glowMat, coneMat })
            {
                if (m == null) continue;
                m.EnableKeyword("_BQ_COMBINED"); m.SetFloat("_Combined", 1f);
                m.SetFloat("_Pull", m == glowMat ? 0.6f : 0f);
                EditorUtility.SetDirty(m);
            }
            // Halo və konuslar: hər lampa üçün ayrıca hissəcik sistemi + mesh əvəzinə 60 m-lik xanalarda birləşdirilmiş statik
            // meshlər (yüzlərlə çəkiliş və hissəcik yeniləməsi -> bir neçə çəkiliş). Halo şeyderdə kameraya çevrilir.
            var lampMarkers = all.Where(g => g.name.StartsWith("LampLight_") || g.name.StartsWith("LampFlicker_")).ToList();
            int lamps = lampMarkers.Count;
            int cells = BuildLampFx(lampMarkers, glowMat, coneMat, root, spec.Key);
            // yerə yayılan duman: marşrut boyu hər ~22 m bir lay (Low-da TierVisuals söndürür)
            var mistRoot = new GameObject("Mist").transform; mistRoot.SetParent(root, false);
            var route = all.Where(g => g.name.StartsWith("Route_")).OrderBy(g => g.name).Select(g => g.transform.position).ToList();
            float acc = 22f; int mists = 0;
            for (int i = 0; i < route.Count; i++)
            {
                if (i > 0) acc += (route[i] - route[i - 1]).magnitude;
                if (acc < 22f) continue;
                acc = 0f;
                var ps = MakeFxSystem("Mist_" + mists++, mistRoot, new Vector3(route[i].x, 0.6f, route[i].z), mistMat);
                var main = ps.main; main.loop = true; main.playOnAwake = true; main.prewarm = true; main.duration = 30f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(22f, 30f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
                main.startSize = new ParticleSystem.MinMaxCurve(7f, 13f); main.maxParticles = 10;
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = ps.emission; em.rateOverTime = 0.38f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(24f, 0.6f, 24f);
                var col = ps.colorOverLifetime; col.enabled = true;
                var gr = new Gradient();
                gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                           new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
                col.color = gr;
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                pr.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                pr.sortingFudge = 10f;
            }
            // yağış (narın): kameranı izləyən hissəciklər, Low səviyyədə söndürülür (BakuQuarantine.World.RainFx)
            var streak = FxTex("Rain", (x, y) => Mathf.Clamp01(1f - Mathf.Abs(x - 0.5f) * 6f) * Mathf.Sin(y * Mathf.PI), 16, 64);
            var rainMat = FxMat("Rain", streak, new Color(0.75f, 0.8f, 0.9f, 0.32f), 1f, false, 0.2f);
            var rain = new GameObject("Rain");
            rain.transform.SetParent(root, false);
            var rt = Type.GetType("BakuQuarantine.World.RainFx, Assembly-CSharp");     // runtime skripti (bu assembly-dən birbaşa görünmür)
            // şəhər yanır: yağış əvəzinə qor, kül və yer dumanı (AirFx). Material verilməyəndə RainFx çəkilmir, "Dry" sahələri isə AirFx-ə lazımdır.
            bool rainOn = false;
            if (rt != null) { var rf = rain.AddComponent(rt); if (rainOn) rt.GetField("Material")?.SetValue(rf, rainMat); }
            else Debug.LogWarning("[BQ] RainFx tapılmadı");
            Debug.Log($"[BQ] Atmosfer: lampa halosu/konusu {lamps} ({cells} birləşdirilmiş xana), duman layı {mists}, yağış");
        }

        /// <summary>CI: xvfb altında (-force-glcore) hər xəritəni CPU lightmapper ilə bake edir.</summary>
        public static void BakeBatch()
        {
            try
            {
                // 2026-12-04: iki xəritə bir prosesdə, tam keyfiyyətlə - 30 dəq sonra yaddaş bitdi (Killed, kod 137).
                // İndi hər xəritə ayrıca prosesdə (BQ_BAKE_MAP), CI üçün yüngül parametrlərlə, denoiser-siz.
                string only = Environment.GetEnvironmentVariable("BQ_BAKE_MAP");
                foreach (var m in AvailableMaps.ToList())
                {
                    if (!string.IsNullOrEmpty(only) && m.Key != only) continue;
                    if (!File.Exists(m.Scene)) continue;
                    EditorSceneManager.OpenScene(m.Scene, OpenSceneMode.Single);
                    // köhnə bake silinir: səhnə hər dəfə yenidən qurulur, əvvəlki LightingData yad obyektlərə baxır ("Unknown error")
                    string dir = Path.ChangeExtension(m.Scene, null);
                    Lightmapping.ClearLightingDataAsset();
                    if (Directory.Exists(dir))
                        foreach (var f in Directory.GetFiles(dir))
                        {
                            string n = Path.GetFileName(f);
                            if (!n.EndsWith(".meta") && (n.StartsWith("Lightmap-") || n.StartsWith("ReflectionProbe-") || n.StartsWith("LightingData"))) AssetDatabase.DeleteAsset(dir + "/" + n);
                        }
                    var ls = Lightmapping.lightingSettings;
                    if (ls != null)
                    {
                        ls.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
                        ls.lightmapResolution = LightmapTexels; ls.lightmapMaxSize = 2048; ls.lightmapPadding = 2;
                        ls.directSampleCount = 32; ls.indirectSampleCount = 96; ls.environmentSampleCount = 96; ls.maxBounces = 3;
                        ls.ao = false; ls.compressLightmaps = true;
                        ls.filteringMode = LightingSettings.FilterMode.Advanced;
                        ls.denoiserTypeDirect = ls.denoiserTypeIndirect = ls.denoiserTypeAO = LightingSettings.DenoiserType.None;
                        ls.filterTypeDirect = ls.filterTypeIndirect = ls.filterTypeAO = LightingSettings.FilterType.Gaussian;
                        EditorUtility.SetDirty(ls);
                    }
                    // küçə lampaları tam baked: uzaqdakı lampaların da işığı divarda və yerdə görünür, telefona yük yoxdur
                    if (!string.IsNullOrEmpty(m.Town)) { BakeTown(m); continue; }
                    int baked = 0;
                    foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (l.name.StartsWith("LampLight_")) { l.lightmapBakeType = LightmapBakeType.Baked; EditorUtility.SetDirty(l); baked++; }
                    // dar küçədə divarlar göyün az hissəsini görür - bake vaxtı ambient artırılır ki, kölgədəki divar da oxunsun
                    Color a0 = RenderSettings.ambientSkyColor, a1 = RenderSettings.ambientEquatorColor, a2 = RenderSettings.ambientGroundColor;
                    RenderSettings.ambientSkyColor = Boost(a0); RenderSettings.ambientEquatorColor = Boost(a1); RenderSettings.ambientGroundColor = Boost(a2);
                    var fills = BakeFills();
                    var t0 = DateTime.Now;
                    bool ok = Lightmapping.Bake();
                    foreach (var f in fills) UnityEngine.Object.DestroyImmediate(f);
                    ClampProbes(); FixReflections(dir);
                    RenderSettings.ambientSkyColor = a0; RenderSettings.ambientEquatorColor = a1; RenderSettings.ambientGroundColor = a2;
                    EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                    EditorSceneManager.SaveOpenScenes();
                    var lms = LightmapSettings.lightmaps;
                    Debug.Log($"[BQ] Bake {m.Key}: ok={ok}, {(DateTime.Now - t0).TotalMinutes:0.0} dəq, lightmap {lms.Length} ({string.Join(", ", lms.Select(x => x.lightmapColor ? x.lightmapColor.width + "px" : "yox"))}), baked lampa {baked}, probe {(LightmapSettings.lightProbes ? LightmapSettings.lightProbes.count : 0)}");
                }
                AssetDatabase.SaveAssets();
                EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// <summary>Dolğu işıqları: kölgəsiz, yalnız bake vaxtı (oyunda yükü yoxdur). Ay düşməyən divar, taxtalı pəncərə və talvarın altı da
        /// telefonda oxunsun - ACES tünd hissəni sıxdığı üçün belə yerlər tam qara görünürdü. Aya əks tərəf bir az güclüdür.</summary>
        static List<GameObject> BakeFills()
        {
            var list = new List<GameObject>();
            var moon = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
            var m = moon ? moon.transform.forward : Vector3.forward; m.y = 0f; m = m.sqrMagnitude < 1e-3f ? Vector3.forward : m.normalized;
            var side = new Vector3(m.z, 0f, -m.x);
            void Fill(Vector3 dir, Color c, float k)
            {
                var l = new GameObject("BakeFill").AddComponent<Light>();
                l.type = LightType.Directional; l.transform.rotation = Quaternion.LookRotation(dir.normalized);
                l.color = c; l.intensity = k; l.bounceIntensity = 0f; l.shadows = LightShadows.None; l.lightmapBakeType = LightmapBakeType.Baked;
                list.Add(l.gameObject);
            }
            var cool = new Color(0.74f, 0.83f, 1f); var pale = new Color(0.88f, 0.9f, 1f);
            Fill(-m + Vector3.down * 0.25f, cool, 0.085f);
            Fill(side + Vector3.down * 0.25f, pale, 0.06f); Fill(-side + Vector3.down * 0.25f, pale, 0.06f);
            Fill(m + Vector3.down * 0.25f, cool, 0.03f);
            Fill(Vector3.up, pale, 0.035f);                                       // talvar və tavanın altı
            return list;
        }

        /// <summary>Lampaya çox yaxın zondların parlaqlığını kəsir (personaj və ağac ağarmasın) və paylanmanı loga yazır.</summary>
        static void ClampProbes()
        {
            var lp = LightmapSettings.lightProbes;
            if (lp == null || lp.count == 0) return;
            var sh = lp.bakedProbes;
            float Lum(int i) => sh[i][0, 0] * 0.2126f + sh[i][1, 0] * 0.7152f + sh[i][2, 0] * 0.0722f;
            var all = Enumerable.Range(0, sh.Length).Select(Lum).OrderBy(x => x).ToArray();
            float mid = all[all.Length / 2], max = Mathf.Max(0.5f, mid * 4f); int cut = 0;
            for (int i = 0; i < sh.Length; i++) { float y = Lum(i); if (y > max) { sh[i] *= max / y; cut++; } }
            if (cut > 0) { lp.bakedProbes = sh; EditorUtility.SetDirty(lp); }
            Debug.Log($"[BQ] Zond parlaqlığı: ən az {all[0]:0.000}, orta {mid:0.000}, 90% {all[all.Length * 9 / 10]:0.000}, ən çox {all[all.Length - 1]:0.000}; hədd {max:0.00}, kəsilən {cut}");
        }

        /// <summary>Əks zondlarını təmizləyir. Zond çəkiləndə ondan işıqlanan döşəmə hələ hazır olmayan (təsadüfi yaddaşlı) əksi oxuyur və
        /// kadra ~65000 parlaqlıq yazılır; sonra həmin döşəmə oyunda ağ kvadrat kimi görünürdü (2026-12-23, çayxana). Belə piksellər üzün
        /// orta rənginə çevrilir, lampa nöqtələri də məhdudlaşır. EXR 2D kimi oxunub elə həmin düzülüşlə geri yazılır.</summary>
        static void FixReflections(string dir)
        {
            const string tmp = "Assets/_probe_tmp.exr"; const float Bad = 60f, Max = 10f;
            if (!Directory.Exists(dir)) return;
            foreach (var f in Directory.GetFiles(dir, "ReflectionProbe-*.exr"))
            {
                string path = f.Replace('\\', '/');
                File.Copy(path, tmp, true); AssetDatabase.ImportAsset(tmp, ImportAssetOptions.ForceSynchronousImport);
                var ti = (TextureImporter)AssetImporter.GetAtPath(tmp);
                ti.textureType = TextureImporterType.Default; ti.textureShape = TextureImporterShape.Texture2D; ti.sRGBTexture = false; ti.isReadable = true; ti.mipmapEnabled = false; ti.npotScale = TextureImporterNPOTScale.None; ti.maxTextureSize = 8192; ti.alphaSource = TextureImporterAlphaSource.None;
                foreach (var pf in new[] { "Android", "Standalone" }) { var ps = ti.GetPlatformTextureSettings(pf); ps.overridden = true; ps.maxTextureSize = 8192; ps.format = TextureImporterFormat.RGBAFloat; ti.SetPlatformTextureSettings(ps); }
                ti.SaveAndReimport();
                var src = AssetDatabase.LoadAssetAtPath<Texture2D>(tmp); if (src == null) { Debug.LogWarning("[BQ] Əks zondu oxunmadı: " + path); continue; }
                int w = src.width, h = src.height, cell = Mathf.Min(w, h), bad = 0, cut = 0; float top = 0f; var px = src.GetPixels();
                bool Broken(Color c) => !(c.maxColorComponent <= Bad) || float.IsNaN(c.r + c.g + c.b);
                for (int fy = 0; fy < h; fy += cell) for (int fx = 0; fx < w; fx += cell)
                {
                    var sum = Color.black; int n = 0;
                    for (int y = fy; y < fy + cell; y++) for (int x = fx; x < fx + cell; x++) { var c = px[y * w + x]; if (!Broken(c)) { float m = c.maxColorComponent; sum += m > 1f ? c / m : c; n++; } }
                    var avg = n > 0 ? sum / n : new Color(0.03f, 0.03f, 0.03f);
                    for (int y = fy; y < fy + cell; y++) for (int x = fx; x < fx + cell; x++)
                    {
                        var c = px[y * w + x]; if (Broken(c)) { c = avg; bad++; } else if (c.maxColorComponent > Max) { c *= Max / c.maxColorComponent; cut++; }
                        c.a = 1f; px[y * w + x] = c; top = Mathf.Max(top, c.maxColorComponent);
                    }
                }
                if (bad + cut > 0)
                {
                    var o = new Texture2D(w, h, TextureFormat.RGBAFloat, false, true); o.SetPixels(px); o.Apply();
                    File.WriteAllBytes(path, o.EncodeToEXR(Texture2D.EXRFlags.None)); UnityEngine.Object.DestroyImmediate(o); AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                }
                Debug.Log($"[BQ] Əks zondu {Path.GetFileName(path)} {w}x{h} ({src.format}): pozuq piksel {bad}, kəsilən {cut}, ən çox {top:0.0}");
            }
            AssetDatabase.DeleteAsset(tmp);
        }

        /// <summary>Bake ambienti: xətti işıqda 1.6 dəfə (rəng gamma fəzasındadır).</summary>
        static Color Boost(Color c) { var l = c.linear * 1.6f; l.a = 1f; return l.gamma; }

        static void BakeLighting(bool blocking)
        {
            Debug.Log("[BQ] Lightmap bake başladı...");
            if (blocking)
            {
                // hər xəritə səhnəsini ayrıca bake et (əvvəl yalnız son açılan səhnə bake olunurdu)
                foreach (var m in AvailableMaps.ToList())
                {
                    if (!File.Exists(m.Scene)) continue;
                    EditorSceneManager.OpenScene(m.Scene, OpenSceneMode.Single);
                    var ls = Lightmapping.lightingSettings;
                    if (ls != null && !SystemInfo.supportsComputeShaders) ls.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
                    var t0 = DateTime.Now;
                    Lightmapping.Bake();
                    EditorSceneManager.SaveOpenScenes();
                    Debug.Log($"[BQ] Bake {m.Key}: {(DateTime.Now - t0).TotalMinutes:0.0} dəq, lightmap {LightmapSettings.lightmaps.Length}");
                }
            }
            else
            {
                Lightmapping.bakeCompleted += OnBaked;
                Lightmapping.BakeAsync();
            }
        }

        static void OnBaked()
        {
            Lightmapping.bakeCompleted -= OnBaked;
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[BQ] Lightmap bake bitdi ✔");
        }
    }
}
