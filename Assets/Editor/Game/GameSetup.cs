// Baku Quarantine - oyun obyektlərinin avtomatik qurulması (oyun mexanikaları).
// Menyu: Baku Quarantine/5. Oyun obyektlərini qur      CI: -executeMethod BakuQuarantine.EditorGame.GameSetup.RunBatch
// ProjectSetup-dan SONRA işləyir (xəritə səhnəsi və NavMesh hazır olmalıdır).
//  - Prefablar: Player, Zombie, BossZombie (zərbə zonaları ilə), Throwable, Pickup, GameState (+WorldState), LobbyState
//  - Resources/NetworkManager.prefab (NetworkManager + UnityTransport + RelayManager), NetworkPrefabsList
//  - Menyu səhnəsi: LobbyUI;  Xəritə: MapBootstrap, HUD, EndMatch, divardan silahlar (+Xəncər), 12 içki maşını,
//    sirli sandığın yerləri, silah gücləndirici, pullu keçidlər, pəncərə barrikadaları, generatorlar, güc işıqları,
//    evakuasiya effekti, helikopter, xarabalıq effektləri
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using BakuQuarantine.UI;
using BakuQuarantine.World;
using BakuQuarantine.Zombies;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BakuQuarantine.EditorGame
{
    public static partial class GameSetup
    {
        const string PrefabDir = "Assets/Prefabs";
        const string MatDir = "Assets/Art/Materials/Game";
        const string ResDir = "Assets/Resources";
        const string MenuScene = "Assets/Scenes/01_MainMenu.unity";

        /// <summary>Xəritənin klassik düzülüşü (marşrut faizləri 0..1: başlanğıc -> son). Yeni xəritə = yeni layout.</summary>
        class MapLayout
        {
            public string Key, Scene;
            public (int weapon, float f)[] WallBuys;            // weapon -1 = Xəncər (Bowie), -2 = Claymore, -3 = Semtex, -4 = elektrik kasteti
            public (int perk, float f, int gen)[] PerkPlan;      // gen: 0/1 generator, -1 gücsüz
            public (float f, bool start)[] Boxes;
            public float Pap = 0.955f;
            public float[] Windows, Seals;
            public (int door, int cost)[] DoorCosts = { (0, 1000), (1, 1500) };
            public (float f, int gen)[] Traps = { (0.38f, 0), (0.72f, 1) };   // klassik elektrik tələləri: marşrutda yer, generator
            public float[] Chests = { 0.13f, 0.36f, 0.61f, 0.84f };              // ruh sandıqları
            public (float f, int gen)[] Fizz = { (0.24f, 0), (0.55f, 0), (0.81f, 1) };   // Bəxt Maşınının yerləri
            public float Bank = 0.34f, Locker = 0.46f;                            // bankomat və silah şkafı (2-ci zona)
            // avadanlıq dəzgahları və hissələrin yerləri (hər hissənin 2 mümkün yeri): qalxan 1-ci zonadan yığılır
            public float[] Benches = { 0.105f, 0.41f, 0.57f, 0.69f };
            public float[] Parts = { 0.04f, 0.20f,  0.08f, 0.24f,  0.15f, 0.27f,      // qalxan
                                     0.34f, 0.44f,  0.37f, 0.52f,  0.40f, 0.60f,      // turbin
                                     0.46f, 0.64f,  0.50f, 0.68f,  0.55f, 0.73f,      // turel
                                     0.59f, 0.71f,  0.66f, 0.76f,  0.84f, 0.90f };    // platforma (son hissə 3-cü zonada)
            public float Reward = 0.175f;                                         // mükafat sandığı (1-ci zona)
            // tapşırıqlar: üç daş şir və Təbərzinin yeri, dörd məşəl (izolyator), ikinci yolun ocağı, yanğın tələsi, gizli narlar
            public float[] Heads = { 0.11f, 0.45f, 0.88f };
            public float AxeStand = 0.31f, Hearth = 0.60f, FireTrap = 0.19f;
            public float[] Torches = { 0.08f, 0.39f, 0.68f, 0.90f };
            public float[] Nars = { 0.16f, 0.54f, 0.83f };
            public bool TrainExtraction;
            public bool BatteryEgg;          // Easter egg obyektləri: daş möhür (false) və ya akkumulyator + dispetçer pultu (true)
        }

        static readonly MapLayout[] Layouts =
        {
            new MapLayout
            {
                Key = "icherisheher", Scene = "Assets/Scenes/02_Map_Icherisheher.unity",
                WallBuys = new[] { (Weapons.Qala14, 0.05f), (Weapons.Olimp, 0.09f), (Weapons.Simsek, 0.33f), (Weapons.Baki74, 0.42f),
                                   (Weapons.Sahdag, 0.56f), (Weapons.Abseron, 0.66f), (-1, 0.47f), (-2, 0.30f), (-3, 0.80f), (-4, 0.64f) },
                PerkPlan = new[]
                {
                    (Perks.Revive, 0.12f, -1), (Perks.Armor, 0.21f, 0), (Perks.Speed, 0.26f, 0), (Perks.DoubleTap, 0.37f, 0),
                    (Perks.Stamina, 0.40f, 0), (Perks.Deadshot, 0.50f, 0), (Perks.Mule, 0.58f, 1), (Perks.Cherry, 0.62f, 1),
                    (Perks.Kerkes, 0.70f, 1), (Perks.Tombstone, 0.74f, 1), (Perks.WhosWho, 0.85f, 1), (Perks.Flopper, 0.89f, 1),
                },
                // 10.xx və 20.xx - arxa küçə (dairəvi yol; 4-cü zona 10.30-10.87 və 20.00-20.37)
                Boxes = new[] { (0.16f, true), (0.52f, true), (0.78f, false), (10.62f, false) },
                Pap = 0.955f,
                Windows = new[] { 0.03f, 0.075f, 0.14f, 0.185f, 0.235f, 0.275f, 0.35f, 0.45f, 0.54f, 0.6f, 0.68f, 0.76f, 0.83f, 0.87f, 0.92f,
                                  10.12f, 10.36f, 10.46f, 10.58f, 10.70f, 10.80f, 20.20f },
                Fizz = new[] { (0.24f, 0), (10.43f, 0), (0.81f, 1) },
                Chests = new[] { 0.13f, 0.36f, 10.54f, 0.84f },
                Benches = new[] { 0.105f, 0.41f, 10.50f, 0.64f },
                Parts = new[] { 0.04f, 0.20f,  0.08f, 0.24f,  0.15f, 0.27f,         // qalxan (1-ci zona)
                                0.34f, 0.44f,  0.37f, 0.52f,  10.08f, 10.18f,       // turbin (2-ci zona)
                                10.34f, 10.72f, 0.50f, 0.66f, 20.12f, 20.28f,       // turel (2-ci zona + arxa küçə)
                                0.59f, 0.61f,  10.66f, 10.76f, 0.84f, 0.90f },      // platforma
                Seals = new[] { 0.22f, 0.48f, 0.86f },
                Heads = new[] { 0.11f, 0.45f, 10.68f }, Torches = new[] { 0.08f, 0.39f, 0.72f, 10.40f }, Nars = new[] { 0.28f, 0.63f, 20.16f },
            },
            new MapLayout
            {
                // 28 May: zona 1 küçə, zona 2 metro meydanı + Vağzal meydanı, zona 3 vağzal və perronlar (qatarla evakuasiya)
                Key = "may28", Scene = "Assets/Scenes/03_Map_28May.unity",
                WallBuys = new[] { (Weapons.Olimp, 0.06f), (Weapons.Qala14, 0.14f), (Weapons.Simsek, 0.36f), (Weapons.Sahdag, 0.44f),
                                   (Weapons.Baki74, 0.58f), (Weapons.Abseron, 0.74f), (-1, 0.52f), (-2, 0.20f), (-3, 0.66f), (-4, 0.60f) },
                PerkPlan = new[]
                {
                    (Perks.Revive, 0.10f, -1), (Perks.Armor, 0.33f, 0), (Perks.Speed, 0.39f, 0), (Perks.DoubleTap, 0.47f, 0),
                    (Perks.Stamina, 0.25f, -1), (Perks.Deadshot, 0.55f, 0), (Perks.Mule, 0.62f, 1), (Perks.Cherry, 0.70f, 1),
                    (Perks.Kerkes, 0.78f, 1), (Perks.Tombstone, 0.82f, 1), (Perks.WhosWho, 0.88f, 1), (Perks.Flopper, 0.92f, 1),
                },
                Boxes = new[] { (0.18f, true), (0.49f, true), (0.72f, false), (0.9f, false) },
                Pap = 0.95f,
                Windows = new[] { 0.035f, 0.08f, 0.13f, 0.17f, 0.21f, 0.27f, 0.34f, 0.41f, 0.5f, 0.57f, 0.64f, 0.71f, 0.8f, 0.86f, 0.93f },
                Seals = new[] { 0.2f, 0.5f, 0.84f },
                Heads = new[] { 0.12f, 0.46f, 0.83f }, AxeStand = 0.35f, Hearth = 0.53f, FireTrap = 0.22f, Torches = new[] { 0.09f, 0.40f, 0.61f, 0.87f },
                TrainExtraction = true, BatteryEgg = true,
            },
        };

        [MenuItem("Baku Quarantine/5. Oyun obyektlərini qur (prefab, şəbəkə, interaktivlər)", priority = 5)]
        public static void Run()
        {
            try
            {
                Directory.CreateDirectory(PrefabDir); Directory.CreateDirectory(MatDir); Directory.CreateDirectory(ResDir + "/FX");
                Log("Materiallar"); BuildMaterials();
                Log("Bonus modelləri"); BuildPickups(); BuildLife();
                Log("Prefablar"); var prefabs = BuildPrefabs();
                Log("NetworkManager"); BuildNetworkManager(prefabs);
                Log("Menyu səhnəsi"); SetupMenuScene(prefabs["LobbyState"]);
                foreach (var lay in Layouts)
                {
                    if (!File.Exists(lay.Scene)) { Log("Səhnə yoxdur (xəritə FBX-i hələ qurulmayıb): " + lay.Scene); continue; }
                    Log("Xəritə səhnəsi: " + lay.Key); SetupMapScene(prefabs["GameState"], lay);
                }
                AssetDatabase.SaveAssets();
                Log("Oyun obyektləri quruldu ✔");
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        /// <summary>CI town=1: yalnız İçərişəhər səhnəsinin oyun obyektləri (sürətli yoxlama).</summary>
        public static void TownBatch()
        {
            try
            {
                Directory.CreateDirectory(PrefabDir); Directory.CreateDirectory(MatDir); Directory.CreateDirectory(ResDir + "/FX");
                string key = Environment.GetEnvironmentVariable("BQ_TOWNMAP"); BuildMaterials(); BuildPickups(); BuildLife(); var prefabs = BuildPrefabs(); SetupMapScene(prefabs["GameState"], Layouts.FirstOrDefault(l => l.Key == key) ?? Layouts[0]); AssetDatabase.SaveAssets(); EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static void Log(string s) => Debug.Log("[BQ] GameSetup: " + s);

        // ================================================================ materiallar
        static readonly Dictionary<string, Material> M = new Dictionary<string, Material>();

        static Material Mat(string name, Color c, float smooth = 0.3f, float metal = 0f, Color? emission = null, string dir = MatDir)
        {
            string p = $"{dir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (m == null) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, p); }
            m.shader = sh;
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else m.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
            M[name] = m;
            return m;
        }

        static void BuildMaterials()
        {
            Mat("M_Base", Color.white, 0.4f, 0f, null, ResDir + "/FX");
            Mat("M_Emissive", Color.white, 0.5f, 0f, Color.white * 2f, ResDir + "/FX");
            {   // təkmilləşdirilmiş silahın kamuflyaj örtüyü (Assets/Shaders/UpgradeCamo.shader) - runtime ikinci material kimi əlavə edir
                string cp = ResDir + "/FX/M_UpgradeCamo.mat";
                var csh = Shader.Find("BakuQuarantine/UpgradeCamo");
                if (csh != null)
                {
                    var cm = AssetDatabase.LoadAssetAtPath<Material>(cp);
                    if (cm == null) { cm = new Material(csh) { name = "M_UpgradeCamo" }; AssetDatabase.CreateAsset(cm, cp); }
                    cm.shader = csh; EditorUtility.SetDirty(cm);
                }
                else Debug.LogWarning("[BQ] UpgradeCamo shader tapılmadı");
            }
            Mat("ZombieSkin", new Color(0.42f, 0.48f, 0.38f), 0.35f);
            Mat("ZombieShirt", new Color(0.28f, 0.22f, 0.18f), 0.15f);
            Mat("ZombiePants", new Color(0.16f, 0.2f, 0.28f), 0.15f);
            Mat("ZombieBlood", new Color(0.22f, 0.02f, 0.02f), 0.55f);
            Mat("ZombieHair", new Color(0.07f, 0.06f, 0.05f), 0.15f);
            Mat("ZombieEyes", new Color(1f, 0.85f, 0.3f), 0.5f, 0f, new Color(1f, 0.6f, 0.1f) * 3f);
            Mat("BossArmor", new Color(0.22f, 0.23f, 0.24f), 0.55f, 0.85f);
            Mat("PlayerSuit", new Color(0.22f, 0.26f, 0.18f), 0.2f);
            Mat("PlayerHelmet", new Color(0.15f, 0.17f, 0.12f), 0.35f, 0.2f);
            Mat("BoardDark", new Color(0.08f, 0.08f, 0.09f), 0.1f);
            Mat("Chalk", new Color(1f, 0.95f, 0.8f), 0.1f, 0f, new Color(1f, 0.9f, 0.6f) * 1.6f);
            Mat("Crate", new Color(0.35f, 0.22f, 0.12f), 0.2f);
            Mat("BoxGlow", new Color(0.08f, 0.2f, 0.4f), 0.6f, 0f, new Color(0.10f, 0.32f, 0.85f) * 1.5f);
            Mat("UpgradeBody", new Color(0.18f, 0.15f, 0.22f), 0.5f, 0.7f);
            Mat("UpgradeGlow", new Color(0.7f, 0.3f, 1f), 0.6f, 0f, new Color(0.6f, 0.2f, 1f) * 2.6f);
            Mat("FlareRed", new Color(1f, 0.2f, 0.1f), 0.5f, 0f, new Color(1f, 0.15f, 0.05f) * 8f);
            Mat("HeliBody", new Color(0.2f, 0.24f, 0.18f), 0.45f, 0.4f);
            Mat("HeliGlass", new Color(0.05f, 0.08f, 0.1f), 0.9f, 0.2f);
            Mat("WoodBoard", new Color(0.42f, 0.3f, 0.18f), 0.15f);
            Mat("WindowHole", new Color(0.01f, 0.01f, 0.012f), 0.05f);
            Mat("GenBody", new Color(0.25f, 0.28f, 0.2f), 0.35f, 0.5f);
            Mat("SealStone", new Color(0.36f, 0.33f, 0.29f), 0.25f);
            Mat("SealGlow", new Color(0.4f, 0.7f, 1f), 0.6f, 0f, new Color(0.35f, 0.65f, 1f) * 4f);
            Mat("LionStone", new Color(0.46f, 0.42f, 0.35f), 0.3f);
            Mat("Bone", new Color(0.78f, 0.74f, 0.62f), 0.4f);
            Mat("ValveRed", new Color(0.55f, 0.07f, 0.05f), 0.45f, 0.4f);
            Mat("TorchGlow", new Color(1f, 0.6f, 0.25f), 0.4f, 0f, new Color(1f, 0.42f, 0.08f) * 6f);
            Mat("NarRed", new Color(0.52f, 0.05f, 0.07f), 0.65f);
            Mat("RitualRing", new Color(0.25f, 0.45f, 0.8f), 0.4f, 0f, new Color(0.2f, 0.45f, 1f) * 2f);
            for (int i = 0; i < Perks.Count; i++)
            {
                var c = Perks.Colors[i];
                Mat("Perk" + i, c * 0.75f, 0.5f, 0.2f);
                Mat("PerkGlow" + i, c, 0.6f, 0f, Color.Lerp(c, Color.white, 0.25f) * 1.9f);
            }
            Mat("LockerPaint", new Color(0.20f, 0.29f, 0.24f), 0.45f, 0.25f); Mat("GenPaint", new Color(0.62f, 0.40f, 0.09f), 0.45f, 0.25f);
            var worn = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Town/T_PaintWorn.png"); var planks = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Town/T_weathered_planks_AH.png");
            if (worn != null) foreach (var n in new[] { "LockerPaint", "GenPaint" }.Concat(Enumerable.Range(0, Perks.Count).Select(i => "Perk" + i))) { M[n].SetTexture("_BaseMap", worn); EditorUtility.SetDirty(M[n]); }
            if (planks != null) { M["WoodBoard"].SetTexture("_BaseMap", planks); M["WoodBoard"].SetTextureScale("_BaseMap", new Vector2(0.9f, 0.11f)); M["WoodBoard"].SetColor("_BaseColor", new Color(0.72f, 0.58f, 0.45f)); EditorUtility.SetDirty(M["WoodBoard"]); }
            AssetDatabase.SaveAssets();
        }

        // ================================================================ Blender modeli (varsa primitivləri gizlədir, kolliziya primitivdə qalır)
        static bool AttachModel(Transform t, string fbx, Vector3 local, Func<string, Material> map)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Models/Props/{fbx}.fbx");
            if (src == null) return false;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = "Model"; go.transform.SetParent(t, false); go.transform.localPosition = local; go.transform.localRotation = Quaternion.identity;
            foreach (var c in go.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] != null ? mats[i].name.Replace(" (Instance)", "") : "";
                    var m = map(n) ?? AssetDatabase.LoadAssetAtPath<Material>($"Assets/Art/Materials/{n}.mat");
                    if (m != null) mats[i] = m;
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.On;
            }
            foreach (Transform c in t)
                if (c != go.transform && c.GetComponent<MeshRenderer>() != null && c.GetComponent<TextMesh>() == null)
                    c.GetComponent<MeshRenderer>().enabled = false;
            return true;
        }

        /// <summary>Yeni üslublu əşya (Assets/Models/Town/Interact.fbx, tools/blender/town/interact.py): ad üzrə götürülür, hide - gizlədilən primitivlər (kolliziya qalır).</summary>
        static bool TownModel(Transform t, string obj, Vector3 local, Func<string, Material> map = null, params string[] hide) => FbxPart("Interact", t, obj, local, map, hide);
        static bool FbxPart(string fbx, Transform t, string obj, Vector3 local, Func<string, Material> map = null, params string[] hide)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Models/Town/{fbx}.fbx"); var part = src != null ? src.transform.Find(obj) : null;
            if (part == null) { if (src != null) Log($"QEYD: {fbx}.fbx-də {obj} yoxdur"); return false; }
            var holder = new GameObject("Model").transform; holder.SetParent(t, false); holder.localPosition = local; holder.localRotation = Quaternion.Euler(0, 180, 0);
            var go = UnityEngine.Object.Instantiate(part.gameObject, holder, false); go.name = obj; go.transform.localPosition = part.localPosition; go.transform.localRotation = part.localRotation; go.transform.localScale = part.localScale;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterials = r.sharedMaterials.Select(m => { string n = m != null ? m.name.Replace(" (Instance)", "") : ""; return map?.Invoke(n) ?? (n.StartsWith("M_") && M.TryGetValue(n.Substring(2), out var g) ? g : null) ?? AssetDatabase.LoadAssetAtPath<Material>($"Assets/Art/Town/Materials/{n}.mat") ?? m; }).ToArray();
                r.shadowCastingMode = ShadowCastingMode.On;
                // avtomatlar uzaqda yüngülləşir: LOD-lu nüsxəni ProjectSetup hazırlayır (Editor/Setup/MeshLods.cs)
                if (r.TryGetComponent<MeshFilter>(out var lf) && lf.sharedMesh != null && AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/Generated/Meshes/ML_{fbx}_{string.Concat(lf.sharedMesh.name.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_'))}.asset") is Mesh lod) lf.sharedMesh = lod;
            }
            foreach (var h in hide)
                foreach (Transform c in t) if (c.name.StartsWith(h) && c.TryGetComponent<MeshRenderer>(out var mr)) mr.enabled = false;
            return true;
        }

        /// <summary>klassik təbaşir cizgisi: divarda silahın konturu (tools/blender/town/chalk.py).</summary>
        static bool ChalkDecal(Transform t, string key)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/Town/T_Chalk_{key}.png"); if (tex == null) return false;
            if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) is TextureImporter ti && (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp)) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            string p = $"{MatDir}/M_Chalk_{key}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, p); }
            m.shader = Shader.Find("Universal Render Pipeline/Unlit"); m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", new Color(1.5f, 1.42f, 1.22f, 1f)); m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; EditorUtility.SetDirty(m);
            var q = Part(t, "Chalk", PrimitiveType.Quad, new Vector3(0, 1.45f, 0.05f), new Vector3(1.5f, 0.75f, 1f), m, Quaternion.Euler(0, 180, 0)); var r = q.GetComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return true;
        }

        // ================================================================ köməkçilər
        static GameObject Part(Transform parent, string name, PrimitiveType t, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            if (!keepCollider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale; go.transform.localRotation = rot ?? Quaternion.identity;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static Transform Pivot(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false); t.localPosition = pos;
            return t;
        }

        static void SetLayer(GameObject go, int layer) { foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; }

        static Light PointLight(Transform parent, string name, Vector3 local, Color c, float range, float intensity, LightmapBakeType bake = LightmapBakeType.Realtime)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent, false); l.transform.localPosition = local;
            l.type = LightType.Point; l.range = range; l.intensity = intensity; l.color = c; l.shadows = LightShadows.None;
            l.lightmapBakeType = bake;
            return l;
        }

        // ================================================================ zombi
        static void HitPart(GameObject go, HitZone zone, ZombieAI owner)
        {
            var hb = go.AddComponent<HitBox>(); hb.Zone = zone; hb.Owner = owner;
        }

        static void BuildZombieVisual(Transform root, bool boss, ZombieAI ai)
        {
            var v = Pivot(root, "Visual", Vector3.zero);
            if (boss) v.localScale = Vector3.one * 1.45f;
            var legL = Pivot(v, "LegL", new Vector3(-0.12f, 0.9f, 0)); HitPart(Part(legL, "Mesh", PrimitiveType.Cube, new Vector3(0, -0.45f, 0), new Vector3(0.17f, 0.9f, 0.19f), M["ZombiePants"], null, true), HitZone.Leg, ai);
            var legR = Pivot(v, "LegR", new Vector3(0.12f, 0.9f, 0)); HitPart(Part(legR, "Mesh", PrimitiveType.Cube, new Vector3(0, -0.45f, 0), new Vector3(0.17f, 0.9f, 0.19f), M["ZombiePants"], null, true), HitZone.Leg, ai);
            var torso = Pivot(v, "Torso", new Vector3(0, 0.9f, 0));
            HitPart(Part(torso, "Mesh", PrimitiveType.Cube, new Vector3(0, 0.32f, 0), new Vector3(0.46f, 0.64f, 0.26f), M["ZombieShirt"], null, true), HitZone.Torso, ai);
            HitPart(Part(torso, "Neck", PrimitiveType.Cylinder, new Vector3(0, 0.67f, 0), new Vector3(0.11f, 0.06f, 0.11f), M["ZombieSkin"], null, true), HitZone.Neck, ai);
            var head = Pivot(torso, "Head", new Vector3(0, 0.7f, 0));
            var hm = Part(head, "HeadMesh", PrimitiveType.Sphere, new Vector3(0, 0.13f, 0.01f), new Vector3(0.24f, 0.28f, 0.25f), M["ZombieSkin"], null, true);
            hm.tag = "Head";
            HitPart(hm, HitZone.Head, ai);
            Part(head, "EyeL", PrimitiveType.Sphere, new Vector3(-0.05f, 0.15f, 0.115f), Vector3.one * 0.035f, M["ZombieEyes"]);
            Part(head, "EyeR", PrimitiveType.Sphere, new Vector3(0.05f, 0.15f, 0.115f), Vector3.one * 0.035f, M["ZombieEyes"]);
            var armL = Pivot(torso, "ArmL", new Vector3(-0.29f, 0.58f, 0)); HitPart(Part(armL, "Mesh", PrimitiveType.Cube, new Vector3(0, -0.3f, 0), new Vector3(0.12f, 0.62f, 0.13f), M["ZombieSkin"], null, true), HitZone.Arm, ai);
            var armR = Pivot(torso, "ArmR", new Vector3(0.29f, 0.58f, 0)); HitPart(Part(armR, "Mesh", PrimitiveType.Cube, new Vector3(0, -0.3f, 0), new Vector3(0.12f, 0.62f, 0.13f), M["ZombieSkin"], null, true), HitZone.Arm, ai);
            // Blender zombi modeli (varsa): seqmentlər pivotlara bağlanır, primitivlər gizlənir (kolliziyalar qalır)
            if (ZombiePart(torso, "Z_Torso") & ZombiePart(head, "Z_Head") & ZombiePart(armL, "Z_ArmL") & ZombiePart(armR, "Z_ArmR")
                & ZombiePart(legL, "Z_LegL") & ZombiePart(legR, "Z_LegR"))
            {
                foreach (var r in v.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.transform.name != "ZModel") r.enabled = false;
            }
            if (boss)
            {
                Part(torso, "ChestPlate", PrimitiveType.Cube, new Vector3(0, 0.36f, 0.06f), new Vector3(0.52f, 0.5f, 0.2f), M["BossArmor"]);
                Part(torso, "BackPlate", PrimitiveType.Cube, new Vector3(0, 0.36f, -0.08f), new Vector3(0.52f, 0.55f, 0.14f), M["BossArmor"]);
                Part(torso, "ShoulderL", PrimitiveType.Sphere, new Vector3(-0.3f, 0.62f, 0), new Vector3(0.24f, 0.18f, 0.24f), M["BossArmor"]);
                Part(torso, "ShoulderR", PrimitiveType.Sphere, new Vector3(0.3f, 0.62f, 0), new Vector3(0.24f, 0.18f, 0.24f), M["BossArmor"]);
                Part(head, "Helmet", PrimitiveType.Cylinder, new Vector3(0, 0.22f, 0), new Vector3(0.27f, 0.08f, 0.27f), M["BossArmor"]);
            }
        }

        static bool ZombiePart(Transform pivot, string name)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Characters/SM_Zombie.fbx");
            var t = src != null ? src.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name) : null;
            var mf = t != null ? t.GetComponent<MeshFilter>() : null;
            var mr = t != null ? t.GetComponent<MeshRenderer>() : null;
            if (mf == null || mr == null) return false;
            var go = new GameObject("ZModel");
            go.transform.SetParent(pivot, false);
            go.transform.localRotation = t.localRotation; go.transform.localScale = t.localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mr.sharedMaterials.Select(m =>
            {
                string n = m != null ? m.name : "";
                return n.Contains("ZSkin") ? M["ZombieSkin"] : n.Contains("ZShirt") ? M["ZombieShirt"] : n.Contains("ZPants") ? M["ZombiePants"]
                     : n.Contains("ZEyes") ? M["ZombieEyes"] : n.Contains("ZBlood") ? M["ZombieBlood"] : n.Contains("ZHair") ? M["ZombieHair"] : M["BoardDark"];
            }).ToArray();
            return true;
        }

        // ================================================================ prefablar
        static Dictionary<string, GameObject> BuildPrefabs()
        {
            File.WriteAllText(ResDir + "/weapon_views.txt", string.Join("\n", Weapons.All.Where(w => File.Exists($"{ResDir}/Weapons/{w.Key}/View.prefab")).Select(w => w.Key))); AssetDatabase.ImportAsset(ResDir + "/weapon_views.txt");   // ArtLibrary.HasImportedView oxuyur
            var res = new Dictionary<string, GameObject>();
            res["Zombie"] = SaveZombie(false);
            res["BossZombie"] = SaveZombie(true);
            res["Player"] = SavePlayer();
            res["Throwable"] = SaveThrowable();
            res["Pickup"] = SavePickup();
            res["Gadget"] = SaveGadget();

            var ls = new GameObject("LobbyState");
            ls.AddComponent<NetworkObject>(); ls.AddComponent<LobbyState>();
            res["LobbyState"] = Save(ls, "LobbyState");

            var gsGo = new GameObject("GameState");
            gsGo.AddComponent<NetworkObject>();
            var gsm = gsGo.AddComponent<GameStateManager>();          // RequireComponent: ZombieSpawner + ZombiePool
            gsGo.AddComponent<WorldState>();
            gsm.PlayerPrefab = res["Player"];
            gsm.ThrowablePrefab = res["Throwable"];
            gsm.PickupPrefab = res["Pickup"];
            gsm.GadgetPrefab = res["Gadget"];
            gsGo.GetComponent<ZombieSpawner>().BossPrefab = res["BossZombie"];
            gsGo.GetComponent<ZombiePool>().ZombiePrefab = res["Zombie"];
            res["GameState"] = Save(gsGo, "GameState");

            var hashes = new HashSet<uint>();
            foreach (var kv in res)
            {
                var no = kv.Value.GetComponent<NetworkObject>();
                uint h = no.PrefabIdHash;
                Debug.Log($"[BQ] Prefab {kv.Key}: hash {h}");
                if (h == 0 || !hashes.Add(h)) Debug.LogWarning($"[BQ] {kv.Key} NetworkObject hash problemi ({h})");
            }
            return res;
        }

        static GameObject Save(GameObject go, string name)
        {
            var p = $"{PrefabDir}/{name}.prefab";
            PrefabUtility.SaveAsPrefabAsset(go, p);
            UnityEngine.Object.DestroyImmediate(go);
            AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<GameObject>(p);
        }

        static GameObject SaveZombie(bool boss)
        {
            var root = new GameObject(boss ? "BossZombie" : "Zombie");
            root.AddComponent<NetworkObject>();
            var nt = root.AddComponent<NetworkTransform>();
            nt.SyncRotAngleX = false; nt.SyncRotAngleZ = false;
            nt.SyncScaleX = false; nt.SyncScaleY = false; nt.SyncScaleZ = false;
            nt.Interpolate = true;
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = boss ? 0.5f : 0.32f; agent.height = boss ? 2.6f : 1.8f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            agent.autoBraking = false;
            agent.enabled = false;
            var au = root.AddComponent<AudioSource>();
            au.spatialBlend = 1f; au.rolloffMode = AudioRolloffMode.Linear; au.maxDistance = 28f; au.playOnAwake = false;
            var ai = root.AddComponent<ZombieAI>();
            ai.IsBoss = boss;
            root.AddComponent<ZombieVisual>();
            BuildZombieVisual(root.transform, boss, ai);
            SetLayer(root, Layers.Zombie);
            return Save(root, boss ? "BossZombie" : "Zombie");
        }

        static GameObject SavePlayer()
        {
            var root = new GameObject("Player");
            root.AddComponent<NetworkObject>();
            var nt = root.AddComponent<ClientNetworkTransform>();
            nt.SyncRotAngleX = false; nt.SyncRotAngleZ = false;
            nt.SyncScaleX = false; nt.SyncScaleY = false; nt.SyncScaleZ = false;
            nt.Interpolate = true;
            var cc = root.AddComponent<CharacterController>();
            cc.height = GameConfig.StandHeight; cc.radius = 0.35f; cc.center = new Vector3(0, GameConfig.StandHeight * 0.5f, 0); cc.stepOffset = 0.45f; cc.slopeLimit = 50f; cc.skinWidth = 0.05f;
            root.AddComponent<PlayerStats>();
            root.AddComponent<PlayerHealth>();
            root.AddComponent<PlayerMotor>();
            root.AddComponent<PlayerFootsteps>();
            root.AddComponent<WeaponSystem>();
            root.AddComponent<MobileFPSController>();
            root.AddComponent<PlayerVisual>();
            root.AddComponent<PlayerGadget>();
            var body = Pivot(root.transform, "Body", Vector3.zero);
            Part(body, "Torso", PrimitiveType.Capsule, new Vector3(0, 0.9f, 0), new Vector3(0.6f, 0.82f, 0.45f), M["PlayerSuit"]);
            Part(body, "Head", PrimitiveType.Sphere, new Vector3(0, 1.62f, 0), Vector3.one * 0.26f, M["ZombieSkin"]);
            Part(body, "Helmet", PrimitiveType.Sphere, new Vector3(0, 1.7f, -0.01f), new Vector3(0.3f, 0.2f, 0.32f), M["PlayerHelmet"]);
            Part(body, "Gun", PrimitiveType.Cube, new Vector3(0.2f, 1.25f, 0.35f), new Vector3(0.07f, 0.1f, 0.55f), M["BossArmor"]);
            SetLayer(root, Layers.PlayerBody);
            return Save(root, "Player");
        }

        static GameObject SaveThrowable()
        {
            var root = new GameObject("Throwable");
            root.AddComponent<NetworkObject>();
            var nt = root.AddComponent<NetworkTransform>();
            nt.SyncScaleX = false; nt.SyncScaleY = false; nt.SyncScaleZ = false;
            nt.Interpolate = true;
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.4f; rb.linearDamping = 0.2f; rb.angularDamping = 1f; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var col = root.AddComponent<SphereCollider>(); col.radius = 0.07f;
            root.AddComponent<Throwable>();
            SetLayer(root, Layers.IgnoreRaycast);
            return Save(root, "Throwable");
        }

        static GameObject SavePickup()
        {
            var root = new GameObject("Pickup");
            root.AddComponent<NetworkObject>();
            root.AddComponent<Pickup>();
            SetLayer(root, Layers.IgnoreRaycast);
            return Save(root, "Pickup");
        }

        static GameObject SaveGadget()
        {
            var root = new GameObject("Gadget");
            root.AddComponent<NetworkObject>();
            root.AddComponent<PlacedGadget>();
            SetLayer(root, Layers.IgnoreRaycast);
            return Save(root, "Gadget");
        }

        // ================================================================ NetworkManager
        static void BuildNetworkManager(Dictionary<string, GameObject> prefabs)
        {
            string listPath = "Assets/Settings/NetworkPrefabs.asset";
            AssetDatabase.DeleteAsset(listPath);
            var list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
            AssetDatabase.CreateAsset(list, listPath);
            foreach (var k in new[] { "Player", "Zombie", "BossZombie", "GameState", "LobbyState", "Throwable", "Pickup", "Gadget" })
                list.Add(new NetworkPrefab { Prefab = prefabs[k] });
            EditorUtility.SetDirty(list);
            AssetDatabase.SaveAssets();

            var go = new GameObject("NetworkManager");
            var nm = go.AddComponent<NetworkManager>();
            var ut = go.AddComponent<UnityTransport>();
            go.AddComponent<RelayManager>();
            nm.NetworkConfig ??= new NetworkConfig();
            nm.NetworkConfig.NetworkTransport = ut;
            nm.NetworkConfig.TickRate = 30;
            nm.NetworkConfig.EnableSceneManagement = true;
            nm.NetworkConfig.ConnectionApproval = false;
            nm.NetworkConfig.PlayerPrefab = null;
            nm.NetworkConfig.Prefabs ??= new NetworkPrefabs();
            nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
            nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);
            ut.DisconnectTimeoutMS = 15000;
            ut.SetConnectionData("127.0.0.1", 7777, "127.0.0.1");
            AssetDatabase.DeleteAsset(ResDir + "/NetworkManager.prefab");
            PrefabUtility.SaveAsPrefabAsset(go, ResDir + "/NetworkManager.prefab");
            UnityEngine.Object.DestroyImmediate(go);
        }

        // ================================================================ səhnələr
        static void SetupMenuScene(GameObject lobbyStatePrefab)
        {
            var s = EditorSceneManager.OpenScene(MenuScene, OpenSceneMode.Single);
            foreach (var old in s.GetRootGameObjects().Where(g => g.name == "Menu" || g.name.StartsWith("MenuRoot"))) UnityEngine.Object.DestroyImmediate(old);
            var go = new GameObject("Menu");
            go.AddComponent<LobbyUI>().LobbyStatePrefab = lobbyStatePrefab;
            EditorSceneManager.SaveScene(s);
        }

        // ---- yerləşdirmə: marşrut boyunca divara söykənən nöqtələr (bir-birinə çox yaxın olmasın)
        static readonly List<Vector3> Placed = new List<Vector3>();
        static int _envMask;

        static bool FreeSpot(float f, float minDist, out Vector3 pos, out Quaternion rot)
        {
            // 1-ci keçid: yaxında önü boş və marşrutdan yeriməklə çatılan yer; 2-ci: eyni zonanın istənilən yerində (bir az sıx);
            // 3-cü: yalnız məsafəyə baxır
            float bas = Mathf.Floor(f / 10f) * 10f;                        // 10+: dairəvi yol (MapMarkers.PathPoint)
            int zone = MapMarkers.ZoneOf(MapMarkers.PathPoint(f));
            for (int pass = 0; pass < 3; pass++)
            for (int k = 0; k < (pass == 1 ? 200 : 24); k++)
            {
                float ff = bas + Mathf.Clamp(f - bas + (k % 2 == 0 ? 1 : -1) * (k / 2) * (pass == 1 ? 0.01f : 0.012f), 0f, 1f);
                if (pass == 1 && MapMarkers.ZoneOf(MapMarkers.PathPoint(ff)) != zone) continue;
                for (int side = 0; side < 2; side++)
                {
                    var (p, r, ok) = WallSpot(ff, _envMask, side);
                    if (!ok) continue;
                    float md = pass == 1 ? minDist * 0.75f : minDist;
                    if (Placed.Any(q => Vector3.Distance(q, p) < md)) continue;
                    if (pass < 2 && !Usable(p, r, ff)) continue;
                    if (pass == 1) Log($"marşrut {f:0.000} -> {ff:0.000}: yaxında açıq yer yox idi, zonanın boş divarına qoyuldu");
                    if (pass == 2) Log($"QEYD: marşrut {ff:0.000} - önü tam açıq yer tapılmadı");
                    pos = p; rot = r; Placed.Add(p);
                    return true;
                }
            }
            Log($"XƏBƏRDARLIQ: marşrut {f:0.000} üçün boş yer tapılmadı - üst-üstə düşə bilər");
            var (p2, r2, _) = WallSpot(f, _envMask, 0);
            pos = p2; rot = r2; Placed.Add(p2);
            return false;
        }

        /// <summary>Obyektin önündə oyunçu dura bilir (heç nə ilə toqquşmur) və oraya yoldan NavMesh ilə qısa, tam yol var.</summary>
        static bool Usable(Vector3 p, Quaternion r, float f)
        {
            var road = MapMarkers.PathPoint(f);
            if (!NavMesh.SamplePosition(road, out var from, 3f, NavMesh.AllAreas)) return true;        // NavMesh yoxdur - yoxlamaq mümkün deyil
            var front = p + r * new Vector3(0, 0, 0.95f);
            if (!NavMesh.SamplePosition(front, out var to, 0.5f, NavMesh.AllAreas)) return false;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return false;
            float len = 0f; for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            if (len > 25f) return false;
            Physics.SyncTransforms();                                                                  // əvvəl qoyulan obyektlərin kolliziyası
            return !Physics.CheckCapsule(front + Vector3.up * 0.55f, front + Vector3.up * 1.4f, 0.36f, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Blender-də əl ilə seçilmiş yer: Place_<ad> markeri (ad tam və ya "ad_" başlanğıcı). Varsa avtomatik axtarış işləmir.</summary>
        static bool Exact(string name, out Vector3 pos, out Quaternion rot)
        {
            foreach (var m in MapMarkers.Find("Place_"))
            {
                string n = m.name.Substring(6);
                if (!name.Equals(n, StringComparison.OrdinalIgnoreCase) && !name.StartsWith(n + "_", StringComparison.OrdinalIgnoreCase)) continue;
                pos = m.position; rot = m.rotation; Placed.Add(pos); return true;
            }
            pos = default; rot = Quaternion.identity;
            if (MapMarkers.Find("Place_").Count > 0) Log($"QEYD: {name} üçün Place_ markeri yoxdur - avtomatik yer axtarılır");
            return false;
        }

        static Transform Spot(Transform parent, string name, float f, float minDist = 3f)
        {
            if (!Exact(name, out var pos, out var rot)) FreeSpot(f, minDist, out pos, out rot);
            var t = new GameObject(name).transform;
            t.SetParent(parent, false); t.SetPositionAndRotation(pos, rot);
            return t;
        }
        static void SetupMapScene(GameObject gameStatePrefab, MapLayout lay)
        {
            var s = EditorSceneManager.OpenScene(lay.Scene, OpenSceneMode.Single);
            foreach (var old in s.GetRootGameObjects().Where(g => g.name == "Game" || g.name == "Interactables" || g.name == "GameFX")) UnityEngine.Object.DestroyImmediate(old);
            Physics.SyncTransforms();
            Placed.Clear();
            _envMask = Layers.EnvMask;

            var game = new GameObject("Game");
            game.AddComponent<MapBootstrap>().GameStatePrefab = gameStatePrefab;
            game.AddComponent<HUDManager>();
            game.AddComponent<EndMatchUI>();

            var inter = new GameObject("Interactables").transform;
            var fx = new GameObject("GameFX").transform;

            // ---- pullu keçidlər (Blender-dəki zona barrikadaları maneə kimi qalır)
            int doors = 0;
            foreach (var (blocker, idx, a, b, cost0) in new[] { ("Barricade_Zone1to2", 0, 1, 2, 1000), ("Barricade_Zone2to3", 1, 2, 3, 1500),
                         ("Barricade_Zone2to4A", 2, 2, 4, 1000), ("Barricade_Zone2to4B", 3, 2, 4, 1000), ("Barricade_Zone4to3", 4, 4, 3, 1250),
                         ("Barricade_Zone1to4", 2, 1, 4, 1000), ("Barricade_Zone2to4", 3, 2, 4, 1000) })
            {
                int cost = lay.DoorCosts.FirstOrDefault(dc => dc.door == idx).cost;
                if (cost <= 0) cost = cost0;
                var bt = MapMarkers.First(blocker);
                if (bt == null || bt.name != blocker) continue;
                var t = new GameObject($"I_Door_{idx}").transform; t.SetParent(inter, false);
                t.position = bt.position + Vector3.up * 0.1f;
                var d = t.gameObject.AddComponent<DoorBuy>();
                d.Index = idx; d.ZoneA = a; d.ZoneB = b; d.Cost = cost; d.BlockerName = blocker; d.Blocker = bt.gameObject;
                var vis = Pivot(t, "Visual", Vector3.zero);
                Placed.Add(t.position);
                doors++;
            }

            // ---- generatorlar (Blender markerləri)
            var gens = MapMarkers.Find("Generator_");
            for (int i = 0; i < gens.Count && i < 4; i++)
            {
                var g = new GameObject($"I_Gen_{i}").transform; g.SetParent(inter, false);
                g.position = gens[i].position + Vector3.up * 0.8f;
                var gp = g.gameObject.AddComponent<GeneratorPoint>(); gp.Index = i;
                gp.Lamp = PointLight(g, "Lamp", new Vector3(0, 1.6f, 0), new Color(1f, 0.75f, 0.35f), 14f, 4f);
                gp.Lamp.enabled = false;
                Placed.Add(g.position);
            }

            // ---- divardan silahlar və Xəncər
            foreach (var (weapon, f) in lay.WallBuys) WallBuy(inter, f, weapon);

            // ---- içki maşınları (generator gücü: 0 = birinci, 1 = ikinci, -1 = gücsüz işləyir)
            foreach (var p in lay.PerkPlan) PerkMachine(inter, p.perk, p.f, Mathf.Min(p.gen, gens.Count - 1));

            // ---- sirli sandığın yerləri və gücləndirici
            int loc = 0;
            foreach (var (f, start) in lay.Boxes) MysteryBox(inter, loc++, f, start);
            UpgradeForge(inter, lay.Pap);

            // ---- Easter egg: üç möhür (hər zonada bir) və Qız Qalasında ritual nöqtəsi
            int seal = 0;
            foreach (var f in lay.Seals) { if (lay.BatteryEgg) Battery(inter, seal++, f); else Seal(inter, seal++, f); }
            if (lay.BatteryEgg) DispatchConsole(inter); else Ritual(inter);

            // ---- tapşırıqlar: Bəxt Maşını, mükafat sandığı, ruh sandıqları
            int fz = 0;
            foreach (var (ff, fgen) in lay.Fizz) Fizz(inter, fz++, ff, Mathf.Min(fgen, gens.Count - 1));
            Reward(inter, lay.Reward);
            BankAt(inter, lay.Bank); LockerAt(inter, lay.Locker);
            AxeStandAt(inter, lay.AxeStand); HearthAt(inter, lay.Hearth, lay.BatteryEgg);
            for (int b = 0; b < lay.Benches.Length; b++) BenchAt(inter, (Gadget)(b + 1), lay.Benches[b]);
            int ch = 0;
            foreach (var cf in lay.Chests) Chest(inter, ch++, cf);

            // ---- pəncərə barrikadaları (zombilər binaların içindən gəlir)
            int win = 0;
            int exactWin = MapMarkers.Find("Place_I_Win_").Count;
            if (exactWin > 0) for (; win < exactWin; win++) Window(inter, win, 0f);
            else foreach (var f in lay.Windows)
                if (Window(inter, win, f)) win++;

            // ---- elektrik tələləri: ən sonda - zona bütün maşın/silah/pəncərə/qapılardan aralı seçilir
            int trapIdx = 0;
            foreach (var (tf, tgen) in lay.Traps) TrapAt(inter, trapIdx++, tf, Mathf.Min(tgen, gens.Count - 1), false);
            TrapAt(inter, trapIdx++, lay.FireTrap, -1, true);                    // yanğın tələsi: cərəyansız, 1-ci zonada

            // ---- avadanlıq hissələri: ən sonda, qalan boş divar diblərinə (1.6 m aralı)
            for (int k = 0; k < Gadgets.Count * Gadgets.PartsPer; k++)
                PartAt(inter, (Gadget)(k / Gadgets.PartsPer + 1), k % Gadgets.PartsPer, lay.Parts[k * 2], lay.Parts[k * 2 + 1]);

            // ---- divardan asılan tapşırıq obyektləri: yer tutmurlar, ona görə ən sonda və daha sıx
            for (int k = 0; k < lay.Heads.Length; k++) LionHeadAt(inter, k, lay.Heads[k]);
            for (int k = 0; k < lay.Torches.Length; k++) TorchAt(inter, k, lay.Torches[k], lay.BatteryEgg);
            for (int k = 0; k < lay.Nars.Length; k++) NarAt(inter, k, lay.Nars[k]);

            // ---- güc işıqları (bütün generatorlar yananda)
            var zl = new GameObject("ZoneLights").transform; zl.SetParent(fx, false);
            for (int i = 0; i < 8; i++)
                PointLight(zl, "ZoneLight_" + i, MapMarkers.RoutePoint(0.32f + i * 0.09f) + Vector3.up * 4.5f, new Color(1f, 0.82f, 0.55f), 13f, 3f);
            zl.gameObject.SetActive(false);
            var plT = new GameObject("PowerLightsToggle").AddComponent<WorldToggle>();
            plT.transform.SetParent(fx, false); plT.When = WorldToggle.Condition.PowerOn; plT.Target = zl.gameObject;

            // ---- evakuasiya effekti və helikopter (Easter egg sonu)
            var ex = MapMarkers.First("ExtractionZone");
            var exPos = ex ? ex.position : MapMarkers.RoutePoint(1f);
            var exRoot = new GameObject("ExtractionFX").transform; exRoot.SetParent(fx, false); exRoot.position = exPos;
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                Part(exRoot, "Flare" + i, PrimitiveType.Cylinder, new Vector3(Mathf.Cos(a), 0.1f, Mathf.Sin(a)) * GameConfig.ExtractionRadius, new Vector3(0.12f, 0.12f, 0.12f), M["FlareRed"]);
            }
            PointLight(exRoot, "FlareLight", Vector3.up * 3f, new Color(1f, 0.2f, 0.1f), 18f, 6f);
            exRoot.gameObject.SetActive(false);
            var exT = new GameObject("ExtractionToggle").AddComponent<WorldToggle>();
            exT.transform.SetParent(fx, false); exT.When = WorldToggle.Condition.Extraction; exT.Target = exRoot.gameObject;

            var trainStart = MapMarkers.First("ExtractionTrainStart"); var trainStop = MapMarkers.First("ExtractionTrainStop");
            if (lay.TrainExtraction && trainStart != null && trainStop != null && trainStart.name == "ExtractionTrainStart")
            {
                BuildExtractionTrain(fx, trainStart, trainStop);
                AddRuinFx(fx);
                foreach (Transform t in inter) SetLayer(t.gameObject, Layers.Interactable);
                EditorSceneManager.SaveScene(s);
                Log($"[{lay.Key}] İnteraktivlər: {inter.childCount} (qapı {doors}, pəncərə {win}, generator {Math.Min(4, gens.Count)}), evakuasiya: qatar");
                return;
            }
            var hl = MapMarkers.First("HelicopterLanding");
            var heli = new GameObject("Helicopter").transform; heli.SetParent(fx, false);
            heli.position = (hl ? hl.position : exPos) + Vector3.up * 14f;
            var bob = heli.gameObject.AddComponent<SimpleSpin>(); bob.DegreesPerSecond = new Vector3(0, 4, 0); bob.BobAmplitude = 0.6f; bob.BobSpeed = 0.8f;
            Part(heli, "Body", PrimitiveType.Capsule, Vector3.zero, new Vector3(2.2f, 1.6f, 2.2f), M["HeliBody"], Quaternion.Euler(90, 0, 0));
            Part(heli, "Glass", PrimitiveType.Sphere, new Vector3(0, 0.2f, 1.6f), new Vector3(1.8f, 1.3f, 1.4f), M["HeliGlass"]);
            Part(heli, "Tail", PrimitiveType.Cube, new Vector3(0, 0.3f, -3.8f), new Vector3(0.4f, 0.4f, 4.5f), M["HeliBody"]);
            Part(heli, "Fin", PrimitiveType.Cube, new Vector3(0, 0.9f, -5.9f), new Vector3(0.1f, 1.4f, 0.8f), M["HeliBody"]);
            var rotor = Pivot(heli, "Rotor", new Vector3(0, 1.25f, 0));
            Part(rotor, "BladeA", PrimitiveType.Cube, Vector3.zero, new Vector3(11f, 0.05f, 0.35f), M["HeliBody"]);
            Part(rotor, "BladeB", PrimitiveType.Cube, Vector3.zero, new Vector3(0.35f, 0.05f, 11f), M["HeliBody"]);
            rotor.gameObject.AddComponent<SimpleSpin>().DegreesPerSecond = new Vector3(0, 900, 0);
            var spot = new GameObject("Searchlight").AddComponent<Light>();
            spot.transform.SetParent(heli, false); spot.transform.localPosition = new Vector3(0, -1f, 1.5f); spot.transform.localRotation = Quaternion.Euler(70, 0, 0);
            spot.type = LightType.Spot; spot.range = 40f; spot.spotAngle = 35f; spot.intensity = 8f; spot.shadows = LightShadows.None;
            spot.lightmapBakeType = LightmapBakeType.Realtime;
            heli.gameObject.SetActive(false);
            var hT = new GameObject("HeliToggle").AddComponent<WorldToggle>();
            hT.transform.SetParent(fx, false); hT.When = WorldToggle.Condition.Extraction; hT.Target = heli.gameObject;

            AddRuinFx(fx);
            foreach (Transform t in inter) SetLayer(t.gameObject, Layers.Interactable);
            EditorSceneManager.SaveScene(s);
            Log($"[{lay.Key}] İnteraktivlər: {inter.childCount} (qapı {doors}, pəncərə {win}, generator {Math.Min(4, gens.Count)})");
        }

        /// <summary>"Son Qatar": evakuasiya başlayanda qatar uzaqdan gəlib perronda dayanır (ExtractionTrain).</summary>
        static void BuildExtractionTrain(Transform fx, Transform start, Transform stop)
        {
            var root = new GameObject("ExtractionTrain").transform; root.SetParent(fx, false);
            var dir = stop.position - start.position; dir.y = 0f;
            var rot = dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir.normalized) : Quaternion.identity;
            root.SetPositionAndRotation(start.position, rot);
            // lokomotiv + 2 vaqon (Blender modelləri varsa onlar, yoxdursa primitivlər); qatar +Z istiqamətində hərəkət edir
            for (int i = 0; i < 3; i++)
            {
                float z = i == 0 ? 0f : -21.25f - (i - 1) * 24.5f;          // lokomotiv 18.5 m, vaqon 23 m, ara 1 m
                var car = Pivot(root, i == 0 ? "Locomotive" : "Wagon" + i, new Vector3(0, 0.44f, z));
                if (TownModel(car, i == 0 ? "TI_Loco" : "TI_Wagon", Vector3.zero))        // yeni model: rels səviyyəsi marker nöqtəsidir, burnu +X
                {
                    car.localPosition = new Vector3(0, 0, z); car.Find("Model").localRotation = Quaternion.Euler(0, 90, 0); continue;
                }
                if (!AttachModel(car, i == 0 ? "SM_Locomotive" : "SM_Wagon", Vector3.zero, _ => null))
                {
                    Part(car, "Body", PrimitiveType.Cube, new Vector3(0, 2.7f, 0), new Vector3(3.0f, 3.2f, i == 0 ? 18f : 23f), M["HeliBody"]);
                    Part(car, "Windows", PrimitiveType.Cube, new Vector3(0, 3.1f, 0), new Vector3(3.05f, 0.9f, i == 0 ? 6f : 20f), M["HeliGlass"]);
                }
                else
                {
                    var model = car.Find("Model");
                    if (model) model.localRotation = Quaternion.Euler(0, -90, 0);     // Blender +X uzunluq -> Unity +Z
                }
            }
            var head = new GameObject("Headlight").AddComponent<Light>();
            head.transform.SetParent(root, false); head.transform.localPosition = new Vector3(0, 2.6f, 9.6f);
            head.type = LightType.Spot; head.range = 60f; head.spotAngle = 40f; head.intensity = 10f; head.shadows = LightShadows.None;
            head.lightmapBakeType = LightmapBakeType.Realtime;
            var tr = root.gameObject.AddComponent<ExtractionTrain>();
            tr.StartPoint = start; tr.StopPoint = stop;
            root.gameObject.SetActive(true);
        }

        // ================================================================ interaktivlərin qurulması
        static void WallBuy(Transform parent, float f, int weaponId)
        {
            bool bowie = weaponId == -1, claymore = weaponId == -2, semtex = weaponId == -3, galva = weaponId == -4;
            var t = Spot(parent, bowie ? "I_Wall_Bowie" : claymore ? "I_Wall_Claymore" : semtex ? "I_Wall_Semtex" : galva ? "I_Wall_Galva" : $"I_Wall_{Weapons.Get(weaponId).Key}", f);
            if (ChalkDecal(t, bowie ? "bowie" : claymore ? "claymore" : semtex ? "semtex" : galva ? "galva" : Weapons.Get(weaponId).Key))
            {
                var wb = t.gameObject.AddComponent<WallBuy>(); wb.WeaponId = weaponId >= 0 ? weaponId : -1; wb.Bowie = bowie; wb.Equip = claymore ? 1 : semtex ? 2 : galva ? 3 : 0;
                wb.Cost = bowie ? GameConfig.BowieCost : claymore ? GameConfig.ClaymoreCost : semtex ? GameConfig.SemtexCost : galva ? GameConfig.KastetCost : Weapons.Get(weaponId).WallCost;
                return;
            }
            Part(t, "Board", PrimitiveType.Cube, new Vector3(0, 1.45f, 0.02f), new Vector3(1.5f, 0.75f, 0.04f), M["BoardDark"]);
            if (galva)
            {
                // təbaşir çertyoju: kastet (dörd halqa + ovuc tutacağı) və ildırım
                for (int i = 0; i < 4; i++)
                    Part(t, "ChalkRing" + i, PrimitiveType.Cylinder, new Vector3(-0.18f + i * 0.12f, 1.56f, 0.05f), new Vector3(0.1f, 0.005f, 0.1f), M["Chalk"], Quaternion.Euler(90f, 0f, 0f));
                Part(t, "ChalkGrip", PrimitiveType.Cube, new Vector3(0f, 1.44f, 0.05f), new Vector3(0.46f, 0.07f, 0.01f), M["Chalk"]);
                Part(t, "ChalkBolt", PrimitiveType.Cube, new Vector3(0.32f, 1.62f, 0.05f), new Vector3(0.04f, 0.2f, 0.01f), M["Chalk"], Quaternion.Euler(0f, 0f, 25f));
                var gv = t.gameObject.AddComponent<WallBuy>();
                gv.WeaponId = -1; gv.Bowie = false; gv.Equip = 3; gv.Cost = GameConfig.KastetCost;
                return;
            }
            string name; int cost; float len;
            if (claymore || semtex)
            {
                // təbaşir çertyojları: mina (əyri lövhə + ayaqlar), Semtex (yumru kütlə + detonator)
                name = claymore ? Loc.Get("claymore") : Loc.Get("semtex");
                cost = claymore ? GameConfig.ClaymoreCost : GameConfig.SemtexCost;
                if (claymore)
                {
                    Part(t, "ChalkBody", PrimitiveType.Cube, new Vector3(0, 1.52f, 0.05f), new Vector3(0.5f, 0.24f, 0.01f), M["Chalk"]);
                    Part(t, "ChalkLegL", PrimitiveType.Cube, new Vector3(-0.15f, 1.33f, 0.05f), new Vector3(0.04f, 0.16f, 0.01f), M["Chalk"]);
                    Part(t, "ChalkLegR", PrimitiveType.Cube, new Vector3(0.15f, 1.33f, 0.05f), new Vector3(0.04f, 0.16f, 0.01f), M["Chalk"]);
                }
                else
                {
                    Part(t, "ChalkBody", PrimitiveType.Sphere, new Vector3(0, 1.48f, 0.05f), new Vector3(0.3f, 0.22f, 0.01f), M["Chalk"]);
                    Part(t, "ChalkDet", PrimitiveType.Cube, new Vector3(0.05f, 1.63f, 0.05f), new Vector3(0.05f, 0.1f, 0.01f), M["Chalk"]);
                }
                var eq = t.gameObject.AddComponent<WallBuy>();
                eq.WeaponId = -1; eq.Bowie = false; eq.Equip = claymore ? 1 : 2; eq.Cost = cost;
                return;
            }
            if (bowie)
            {
                name = Loc.Get("bowie"); cost = GameConfig.BowieCost; len = 0.5f;
                Part(t, "ChalkBlade", PrimitiveType.Cube, new Vector3(0.1f, 1.5f, 0.05f), new Vector3(0.45f, 0.07f, 0.01f), M["Chalk"]);
                Part(t, "ChalkGrip", PrimitiveType.Cube, new Vector3(-0.22f, 1.5f, 0.05f), new Vector3(0.18f, 0.09f, 0.01f), M["Chalk"]);
            }
            else
            {
                var w = Weapons.Get(weaponId);
                name = w.Name; cost = w.WallCost;
                len = w.Class == WeaponClass.Shotgun ? 1.1f : w.Class == WeaponClass.Smg ? 0.7f : 1.0f;
                Part(t, "ChalkBody", PrimitiveType.Cube, new Vector3(0, 1.5f, 0.05f), new Vector3(len, 0.09f, 0.01f), M["Chalk"]);
                Part(t, "ChalkGrip", PrimitiveType.Cube, new Vector3(-len * 0.15f, 1.38f, 0.05f), new Vector3(0.07f, 0.18f, 0.01f), M["Chalk"]);
                Part(t, "ChalkStock", PrimitiveType.Cube, new Vector3(-len * 0.5f, 1.45f, 0.05f), new Vector3(0.12f, 0.16f, 0.01f), M["Chalk"]);
            }
            var it = t.gameObject.AddComponent<WallBuy>();
            it.WeaponId = bowie ? -1 : weaponId; it.Bowie = bowie; it.Cost = cost;
        }

        /// <summary>klassik elektrik tələsi: küçənin eni boyu 2.2 m-lik zona, iki tərəfdə dirək, zonadan 3.4 m kənarda divarda açar.
        /// Bütün digər interaktivlərdən sonra qoyulur: marşrutda ±40 m axtarılır, zona digər əşyalardan küçə boyu ≥3.1 m aralı olur
        /// (oyunçu maşından/pəncərədən istifadə edəndə tələnin içində dayanmasın).</summary>
        static void TrapAt(Transform parent, int index, float f0, int gen, bool fire)
        {
            float len = 0f; var prev = MapMarkers.RoutePoint(0f);
            for (int i = 1; i <= 200; i++) { var q = MapMarkers.RoutePoint(i / 200f); len += Vector3.Distance(prev, q); prev = q; }
            float step = 2f / Mathf.Max(50f, len);                       // ~2 m
            float bestScore = -1f, half = 3f, bestF = f0;
            Vector3 mid = MapMarkers.RoutePoint(f0), dir = Vector3.forward, side = Vector3.right;
            for (int k = 0; k < 41; k++)
            {
                float tf = Mathf.Clamp(f0 + (k % 2 == 0 ? 1 : -1) * ((k + 1) / 2) * step, 0.02f, 0.98f);
                var rc = MapMarkers.RoutePoint(tf);
                var rd = MapMarkers.RoutePoint(Mathf.Min(1f, tf + 0.01f)) - rc; rd.y = 0;
                if (rd.sqrMagnitude < 1e-4f) continue;
                rd.Normalize();
                var rs = new Vector3(rd.z, 0, -rd.x);
                var ro = rc + Vector3.up * 1.0f;
                float wl = Physics.Raycast(ro, rs, out var hl, 10f, _envMask, QueryTriggerInteraction.Ignore) ? hl.distance : 4f;
                float wr = Physics.Raycast(ro, -rs, out var hr, 10f, _envMask, QueryTriggerInteraction.Ignore) ? hr.distance : 4f;
                var rm = rc + rs * ((wl - wr) * 0.5f);
                float score = 99f;
                foreach (var q in Placed)
                    if ((q - rm).sqrMagnitude < 15f * 15f) score = Mathf.Min(score, Mathf.Abs(Vector3.Dot(q - rm, rd)));
                if (score > bestScore)
                {
                    bestScore = score; bestF = tf; mid = rm; dir = rd; side = rs;
                    half = Mathf.Clamp((wl + wr) * 0.5f - 0.15f, 1.5f, 7f);
                }
                if (score >= 3.1f) break;
            }
            Vector3 Ground(Vector3 at0) => Physics.Raycast(at0 + Vector3.up * 1.5f, Vector3.down, out var gh, 4f, _envMask, QueryTriggerInteraction.Ignore) ? gh.point : at0;

            // açar: zonadan küçə boyu 3.4-4.6 m kənarda, divarda, digər əşyalardan 1.6 m aralı
            bool panelOk = false; Vector3 pp = Ground(mid - dir * 3.4f); var pr = Quaternion.LookRotation(dir);
            foreach (var along in new[] { -3.4f, 3.4f, -4.6f, 4.6f })
            {
                foreach (var sd in new[] { side, -side })
                {
                    if (!Physics.Raycast(mid + dir * along + Vector3.up * 1.2f, sd, out var wh, 10f, _envMask, QueryTriggerInteraction.Ignore)) continue;
                    var wn = wh.normal; wn.y = 0; if (wn.sqrMagnitude < 1e-4f) continue; wn.Normalize();
                    var cand = Ground(wh.point + wn * 0.05f);
                    if (Placed.Any(q => Vector3.Distance(q, cand) < 1.6f)) continue;
                    pp = cand; pr = Quaternion.LookRotation(wn); panelOk = true; break;
                }
                if (panelOk) break;
            }
            // əl ilə seçilmiş tələ: Place_Trap_<n> (mərkəz, istiqamət; yarımen adın sonunda dm ilə) və Place_TrapPanel_<n>
            var tm = MapMarkers.Find("Place_Trap_").FirstOrDefault(m => m.name.StartsWith($"Place_Trap_{index}_"));
            if (tm != null && Exact($"TrapPanel_{index}", out var ep, out var er))
            {
                mid = tm.position; dir = tm.forward; side = tm.right; pp = ep; pr = er; panelOk = true; bestScore = 9f;
                if (int.TryParse(tm.name.Split('_')[3], out int dm)) half = dm * 0.1f;
            }
            Placed.Add(pp); Placed.Add(mid);

            var t = new GameObject($"I_Trap_{index}").transform; t.SetParent(parent, false); t.SetPositionAndRotation(pp, pr);
            Part(t, "Panel", PrimitiveType.Cube, new Vector3(0, 1.3f, 0.04f), new Vector3(0.45f, 0.6f, 0.08f), M["BossArmor"]);
            if (fire)
            {
                // qaz klapanı: qırmızı çarx və yerə enən boru
                Part(t, "Wheel", PrimitiveType.Cylinder, new Vector3(0.05f, 1.3f, 0.13f), new Vector3(0.28f, 0.015f, 0.28f), M["ValveRed"], Quaternion.Euler(90f, 0, 0));
                Part(t, "Axle", PrimitiveType.Cylinder, new Vector3(0.05f, 1.3f, 0.1f), new Vector3(0.05f, 0.05f, 0.05f), M["BoardDark"], Quaternion.Euler(90f, 0, 0));
                Part(t, "Pipe", PrimitiveType.Cylinder, new Vector3(0.05f, 0.55f, 0.08f), new Vector3(0.06f, 0.55f, 0.06f), M["GenBody"]);
            }
            else Part(t, "Lever", PrimitiveType.Cube, new Vector3(0.1f, 1.35f, 0.1f), new Vector3(0.05f, 0.25f, 0.05f), M["BoardDark"], Quaternion.Euler(-25f, 0, 0));
            Part(t, "Warn", PrimitiveType.Cube, new Vector3(0, 1.67f, 0.045f), new Vector3(0.4f, 0.06f, 0.01f), M["Chalk"]);
            if (!fire && TownModel(t, "TI_TrapPanel", Vector3.zero, null, "Panel", "Lever", "Warn")) TownModel(t, "TI_TrapLever", new Vector3(0.1f, 1.3f, 0.13f));
            if (fire) TownModel(t, "TI_GasValve", Vector3.zero, null, "Panel", "Wheel", "Axle", "Pipe", "Warn");
            var lamp = PointLight(t, "Indicator", new Vector3(-0.12f, 1.52f, 0.25f), new Color(1f, 0.15f, 0.1f), 1.6f, 1.2f);
            var root = new GameObject($"TrapZone_{index}").transform; root.SetParent(parent, false);
            root.SetPositionAndRotation(mid, Quaternion.LookRotation(dir));
            Transform PostAt(string nm, Vector3 at)
            {
                var pt = new GameObject(nm).transform; pt.SetParent(root, true); pt.position = Ground(at);
                if (fire) { Part(pt, "Valve", PrimitiveType.Cylinder, new Vector3(0, 0.12f, 0), new Vector3(0.14f, 0.12f, 0.14f), M["ValveRed"]); return pt; }
                Part(pt, "Pole", PrimitiveType.Cylinder, new Vector3(0, 1.1f, 0), new Vector3(0.12f, 1.1f, 0.12f), M["BossArmor"]);
                Part(pt, "Coil", PrimitiveType.Cylinder, new Vector3(0, 2.25f, 0), new Vector3(0.22f, 0.06f, 0.22f), M["BoxGlow"]);
                TownModel(pt, "TI_TrapPost", Vector3.zero, null, "Pole", "Coil");
                return pt;
            }
            var postA = PostAt("PostA", mid + side * half); var postB = PostAt("PostB", mid - side * half);
            if (fire)
            {
                // küçəni kəsən qaz borusu və ucluqlar
                var a = postA.position + Vector3.up * 0.06f; var b = postB.position + Vector3.up * 0.06f;
                var pipe = Part(root, "GasPipe", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.07f, Vector3.Distance(a, b) * 0.5f, 0.07f), M["GenBody"]).transform;
                pipe.position = (a + b) * 0.5f; pipe.rotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
                int nz = Mathf.Clamp(Mathf.RoundToInt(Vector3.Distance(a, b) / 1.4f), 2, 7);
                for (int k = 0; k < nz; k++)
                    Part(root, "Nozzle" + k, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.09f, 0.05f, 0.09f), M["ValveRed"]).transform.position = Vector3.Lerp(a, b, (k + 0.5f) / nz) + Vector3.up * 0.05f;
            }
            var it = t.gameObject.AddComponent<ElectricTrap>();
            it.Index = index; it.Fire = fire; it.Cost = fire ? GameConfig.FireTrapCost : 1000; it.RequiredGenerator = gen; it.Indicator = lamp;
            it.ZoneCenter = mid + Vector3.up * 1.1f; it.ZoneHalf = new Vector3(half, 1.2f, 1.1f); it.ZoneRot = Quaternion.LookRotation(dir);
            it.PostA = postA; it.PostB = postB;
            Log($"{(fire ? "Yanğın" : "Elektrik")} tələsi {index}: marşrut {bestF:0.000}, küçə eni {2f * half:0.0} m, ən yaxın əşya {bestScore:0.0} m, açar {(panelOk ? "divarda" : "ehtiyat yerdə")}");
        }

        // ================================================================ tapşırıq obyektləri
        /// <summary>Divardakı daş şir başı (LionHead): yalı, çənəsi hərəkətlidir, gözləri oyananda yanır.</summary>
        static void LionHeadAt(Transform parent, int index, float f)
        {
            var t = Spot(parent, "LionHead_" + index, f, 1.9f);
            Part(t, "Rim", PrimitiveType.Cube, new Vector3(0, 1.75f, 0.02f), new Vector3(1.12f, 1.12f, 0.07f), M["BossArmor"]);
            Part(t, "Plate", PrimitiveType.Cube, new Vector3(0, 1.75f, 0.06f), new Vector3(0.96f, 0.96f, 0.08f), M["SealStone"]);
            var head = Pivot(t, "Head", new Vector3(0, 1.77f, 0.1f));
            for (int i = 0; i < 11; i++)
            {
                float a = (i / 11f * 360f + 90f) * Mathf.Deg2Rad;
                Part(head, "Mane" + i, PrimitiveType.Cube, new Vector3(Mathf.Cos(a) * 0.29f, Mathf.Sin(a) * 0.3f, 0.03f), new Vector3(0.15f, 0.24f, 0.14f), M["SealStone"], Quaternion.Euler(0, 0, a * Mathf.Rad2Deg - 90f + (i % 2 == 0 ? 8f : -8f)));
            }
            Part(head, "Skull", PrimitiveType.Sphere, new Vector3(0, 0.03f, 0.1f), new Vector3(0.46f, 0.48f, 0.4f), M["LionStone"]);
            Part(head, "Brow", PrimitiveType.Cube, new Vector3(0, 0.12f, 0.27f), new Vector3(0.32f, 0.07f, 0.08f), M["LionStone"], Quaternion.Euler(12f, 0, 0));
            Part(head, "Snout", PrimitiveType.Cube, new Vector3(0, -0.04f, 0.3f), new Vector3(0.21f, 0.13f, 0.2f), M["LionStone"]);
            Part(head, "Nose", PrimitiveType.Cube, new Vector3(0, 0.01f, 0.405f), new Vector3(0.1f, 0.05f, 0.03f), M["BoardDark"]);
            Part(head, "Mouth", PrimitiveType.Cube, new Vector3(0, -0.13f, 0.24f), new Vector3(0.17f, 0.08f, 0.18f), M["WindowHole"]);
            var eyes = Pivot(head, "Eyes", Vector3.zero);
            for (int s = -1; s <= 1; s += 2)
            {
                Part(head, "Ear" + s, PrimitiveType.Sphere, new Vector3(0.18f * s, 0.25f, 0.1f), new Vector3(0.13f, 0.13f, 0.08f), M["LionStone"]);
                Part(eyes, "Eye" + s, PrimitiveType.Sphere, new Vector3(0.095f * s, 0.06f, 0.285f), Vector3.one * 0.055f, M["FlareRed"]);
                Part(head, "Fang" + s, PrimitiveType.Cube, new Vector3(0.065f * s, -0.12f, 0.37f), new Vector3(0.022f, 0.06f, 0.022f), M["Bone"]);
            }
            var jaw = Pivot(head, "Jaw", new Vector3(0, -0.15f, 0.14f));
            Part(jaw, "JawMesh", PrimitiveType.Cube, new Vector3(0, -0.035f, 0.13f), new Vector3(0.18f, 0.06f, 0.2f), M["LionStone"]);
            for (int s = -1; s <= 1; s += 2) Part(jaw, "FangLow" + s, PrimitiveType.Cube, new Vector3(0.05f * s, 0.015f, 0.21f), new Vector3(0.02f, 0.045f, 0.02f), M["Bone"]);
            if (TownModel(t, "TI_LionRim", Vector3.zero, null, "Rim", "Plate") && TownModel(head, "TI_LionHead", new Vector3(0, 0, 0.12f), null, "Mane", "Skull", "Brow", "Snout", "Nose", "Mouth", "Ear", "Fang"))
            {
                head.Find("Model").localRotation = Quaternion.identity;          // modelin üzü arxaya baxırdı: şir divara, arxası isə küçəyə tərəf idi (2026-12-30)
                foreach (var mr in jaw.GetComponentsInChildren<MeshRenderer>()) mr.enabled = false;
                int ei = 0; foreach (Transform e in eyes) { e.localPosition = new Vector3(ei++ == 0 ? -0.082f : 0.082f, 0.136f, 0.235f); e.localScale = Vector3.one * 0.036f; }
            }
            eyes.gameObject.SetActive(false);
            var c = t.gameObject.AddComponent<LionHead>();
            c.Index = index; c.Head = head; c.Jaw = jaw; c.Eyes = eyes.gameObject;
            c.Glow = PointLight(t, "Glow", new Vector3(0, 1.7f, 0.75f), new Color(1f, 0.35f, 0.15f), 3.6f, 1.5f); c.Glow.enabled = false;
        }

        /// <summary>Təbərzinin asıldığı daş taxça; divarda təbaşirlə baltanın şəkli.</summary>
        static void AxeStandAt(Transform parent, float f)
        {
            var t = Spot(parent, "I_AxeStand", f, 3f);
            Part(t, "Back", PrimitiveType.Cube, new Vector3(0, 1.45f, 0.04f), new Vector3(1.2f, 1.5f, 0.08f), M["SealStone"]);
            var ledge = Part(t, "Ledge", PrimitiveType.Cube, new Vector3(0, 0.4f, 0.26f), new Vector3(1.2f, 0.8f, 0.45f), M["SealStone"], null, true);
            var ob = ledge.AddComponent<NavMeshObstacle>(); ob.carving = true;
            // təbaşir: sap və iki aypara tiyə
            Part(t, "ChalkShaft", PrimitiveType.Cube, new Vector3(0, 1.4f, 0.09f), new Vector3(0.04f, 0.8f, 0.01f), M["Chalk"]);
            for (int s = -1; s <= 1; s += 2)
                for (int k = -1; k <= 1; k++)
                    Part(t, $"ChalkBlade{s}{k}", PrimitiveType.Cube, new Vector3((0.21f - 0.03f * Mathf.Abs(k)) * s, 1.66f + 0.12f * k, 0.09f), new Vector3(0.035f, 0.14f, 0.01f), M["Chalk"], Quaternion.Euler(0, 0, -24f * k * s));
            TownModel(t, "TI_AxeStand", Vector3.zero, null, "Back", "Ledge");
            var a = t.gameObject.AddComponent<AxeStand>();
            a.Slot = Pivot(t, "Slot", new Vector3(0, 1.42f, 0.34f));
            a.Glow = PointLight(t, "Glow", new Vector3(0, 1.6f, 0.9f), new Color(0.45f, 0.7f, 1f), 4.5f, 2.4f); a.Glow.enabled = false;
        }

        /// <summary>Tapşırıq məşəli (28 May: izolyator). Altındakı lövhədə 1-4 nöqtə - yandırma sırası.</summary>
        static void TorchAt(Transform parent, int index, float f, bool electric)
        {
            var t = Spot(parent, "Torch_" + index, f, 1.5f);
            Transform flame; GameObject ember;
            if (electric)
            {
                Part(t, "Arm", PrimitiveType.Cube, new Vector3(0, 2.15f, 0.16f), new Vector3(0.08f, 0.08f, 0.34f), M["BossArmor"]);
                for (int k = 0; k < 4; k++) Part(t, "Disc" + k, PrimitiveType.Cylinder, new Vector3(0, 2.24f + k * 0.075f, 0.3f), new Vector3(0.24f - k * 0.025f, 0.022f, 0.24f - k * 0.025f), M["LionStone"]);
                ember = Part(t, "Ember", PrimitiveType.Sphere, new Vector3(0, 2.57f, 0.3f), Vector3.one * 0.13f, M["BoxGlow"]);
                flame = Pivot(t, "Flame", new Vector3(0, 2.57f, 0.3f));
            }
            else
            {
                Part(t, "Arm", PrimitiveType.Cube, new Vector3(0, 2.05f, 0.12f), new Vector3(0.06f, 0.06f, 0.26f), M["BossArmor"]);
                Part(t, "Stick", PrimitiveType.Cylinder, new Vector3(0, 2.12f, 0.26f), new Vector3(0.06f, 0.24f, 0.06f), M["Crate"], Quaternion.Euler(14f, 0, 0));
                Part(t, "Bowl", PrimitiveType.Cylinder, new Vector3(0, 2.36f, 0.31f), new Vector3(0.2f, 0.05f, 0.2f), M["BossArmor"], Quaternion.Euler(14f, 0, 0));
                ember = Part(t, "Ember", PrimitiveType.Sphere, new Vector3(0, 2.42f, 0.32f), new Vector3(0.15f, 0.08f, 0.15f), M["TorchGlow"]);
                flame = Pivot(t, "Flame", new Vector3(0, 2.46f, 0.32f));
            }
            Part(t, "Plaque", PrimitiveType.Cube, new Vector3(0, 1.62f, 0.03f), new Vector3(0.56f, 0.2f, 0.05f), M["BoardDark"]);
            var dots = new GameObject[4];
            for (int k = 0; k < 4; k++) dots[k] = Part(t, "Dot" + k, PrimitiveType.Sphere, new Vector3(-0.18f + 0.12f * k, 1.62f, 0.06f), new Vector3(0.065f, 0.065f, 0.03f), M["Chalk"]);
            if (!electric) TownModel(t, "TI_Torch", Vector3.zero, null, "Arm", "Stick", "Bowl"); else TownModel(t, "TI_Insulator", Vector3.zero, null, "Arm", "Disc");
            TownModel(t, "TI_TorchPlaque", Vector3.zero, null, "Plaque");
            ember.SetActive(false);
            var q = t.gameObject.AddComponent<QuestTorch>();
            q.Index = index; q.Electric = electric; q.Flame = flame; q.Ember = ember; q.Dots = dots;
            q.Glow = PointLight(t, "Glow", new Vector3(0, 2.6f, 0.7f), electric ? new Color(0.45f, 0.7f, 1f) : new Color(1f, 0.6f, 0.25f), 6f, 2.5f); q.Glow.enabled = false;
        }

        /// <summary>Easter egg-in ikinci yolu: şəhər ocağı (28 May: elektrik paylayıcısı). Yandırıb 75 s qorunur.</summary>
        static void HearthAt(Transform parent, float f, bool electric)
        {
            var t = Spot(parent, "I_Ritual_B", f, 3.6f);
            Transform circle;
            if (electric)
            {
                var body = Part(t, "Cabinet", PrimitiveType.Cube, new Vector3(0, 0.95f, 0.4f), new Vector3(1.7f, 1.9f, 0.6f), M["GenBody"], null, true);
                body.AddComponent<NavMeshObstacle>().carving = true;
                for (int k = 0; k < 3; k++) Part(t, "Switch" + k, PrimitiveType.Cube, new Vector3(-0.5f + k * 0.5f, 1.2f, 0.72f), new Vector3(0.1f, 0.34f, 0.08f), M["ValveRed"], Quaternion.Euler(k == 1 ? 20f : -20f, 0, 0));
                Part(t, "Warn", PrimitiveType.Cube, new Vector3(0, 1.72f, 0.71f), new Vector3(1.4f, 0.09f, 0.02f), M["Chalk"]);
                circle = Pivot(t, "Circle", new Vector3(0, 2.05f, 0.4f));
                for (int k = 0; k < 3; k++) Part(circle, "Coil" + k, PrimitiveType.Sphere, new Vector3(-0.5f + k * 0.5f, 0, 0), Vector3.one * 0.2f, M["BoxGlow"]);
                TownModel(t, "TI_Switchboard", Vector3.zero, null, "Cabinet", "Switch", "Warn");
            }
            else
            {
                var stone = Part(t, "Base", PrimitiveType.Cylinder, new Vector3(0, 0.28f, 0.75f), new Vector3(1.35f, 0.28f, 1.35f), M["SealStone"], null, true);
                stone.AddComponent<NavMeshObstacle>().carving = true;
                Part(t, "Rim", PrimitiveType.Cylinder, new Vector3(0, 0.58f, 0.75f), new Vector3(1.2f, 0.04f, 1.2f), M["LionStone"]);
                Part(t, "Coals", PrimitiveType.Cylinder, new Vector3(0, 0.62f, 0.75f), new Vector3(0.95f, 0.02f, 0.95f), M["BoardDark"]);
                circle = Pivot(t, "Circle", new Vector3(0, 0.66f, 0.75f));
                TownModel(t, "TI_Hearth", Vector3.zero, null, "Base", "Rim", "Coals");
                Part(circle, "Embers", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.9f, 0.015f, 0.9f), M["TorchGlow"]);
            }
            var r = t.gameObject.AddComponent<EggRitual>();
            r.Path = 2; r.Electric = electric; r.Circle = circle;
            r.Glow = PointLight(t, "Glow", new Vector3(0, 1.7f, 1.1f), new Color(1f, 0.6f, 0.2f), 9f, 1f); r.Glow.enabled = false;
            circle.gameObject.SetActive(false);
        }

        /// <summary>Gizli nar: divarın dibində, balaca.</summary>
        static void NarAt(Transform parent, int index, float f)
        {
            var t = Spot(parent, "I_Nar_" + index, f, 1.3f);
            var v = Pivot(t, "Visual", new Vector3(0.22f, 0.09f, 0.16f));
            Part(v, "Body", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.18f, 0.17f, 0.18f), M["NarRed"]);
            Part(v, "Crown", PrimitiveType.Cylinder, new Vector3(0, 0.09f, 0), new Vector3(0.06f, 0.02f, 0.06f), M["NarRed"]);
            var n = t.gameObject.AddComponent<HiddenNar>(); n.Index = index; n.Visual = v.gameObject;
        }

        static void PerkMachine(Transform parent, int perk, float f, int gen)
        {
            var t = Spot(parent, $"I_Perk_{perk:00}_{Perks.Keys[perk]}", f);
            var vis = Pivot(t, "Visual", Vector3.zero);
            var body = Part(vis, "Body", PrimitiveType.Cube, new Vector3(0, 1.0f, 0.45f), new Vector3(0.95f, 2.0f, 0.8f), M["Perk" + perk], null, true);
            var ob = body.AddComponent<NavMeshObstacle>(); ob.carving = true;
            Part(vis, "Panel", PrimitiveType.Cube, new Vector3(0, 1.35f, 0.86f), new Vector3(0.7f, 0.9f, 0.02f), M["PerkGlow" + perk]);
            Part(vis, "Top", PrimitiveType.Cube, new Vector3(0, 2.05f, 0.45f), new Vector3(1.0f, 0.12f, 0.85f), M["BossArmor"]);
            if (!TownModel(vis, "TI_Perk", Vector3.zero, n => n == "M_PerkBody" ? M["Perk" + perk] : n == "M_PerkGlow" ? M["PerkGlow" + perk] : null, "Body", "Panel", "Top")) AttachModel(vis, "SM_PerkMachine", new Vector3(0, 0, 0.45f), n => n == "M_PerkBody" ? M["Perk" + perk] : n == "M_PerkGlow" ? M["PerkGlow" + perk] : n == "M_Rubber" ? M["BoardDark"] : null);
            var l = PointLight(vis, "Glow", new Vector3(0, 1.4f, 1.3f), Perks.Colors[perk], 4f, 1.6f);
            var it = t.gameObject.AddComponent<PerkMachine>();
            it.Perk = perk; it.Cost = Perks.Cost[perk]; it.IndicatorLight = l; it.RequiredGenerator = gen; it.Visual = vis.gameObject;
        }

        static void MysteryBox(Transform parent, int location, float f, bool start)
        {
            var t = Spot(parent, $"I_Box_{location}", f, 4f);
            var boxRoot = Pivot(t, "BoxVisual", Vector3.zero);
            var body = Part(boxRoot, "Crate", PrimitiveType.Cube, new Vector3(0, 0.4f, 0.5f), new Vector3(1.7f, 0.8f, 0.8f), M["Crate"], null, true);
            var ob = body.AddComponent<NavMeshObstacle>(); ob.carving = true;
            var lid = Pivot(boxRoot, "Lid", new Vector3(0, 0.82f, 0.1f));
            Part(lid, "LidMesh", PrimitiveType.Cube, new Vector3(0, 0.02f, 0.4f), new Vector3(1.75f, 0.08f, 0.85f), M["Crate"]);
            Part(boxRoot, "Glow", PrimitiveType.Cube, new Vector3(0, 0.85f, 0.5f), new Vector3(1.4f, 0.04f, 0.5f), M["BoxGlow"]);
            if (TownModel(boxRoot, "TI_Box", Vector3.zero, null, "Crate", "Glow")) TownModel(lid, "TI_BoxLid", new Vector3(0, 0, 0.02f), null, "LidMesh"); else AttachModel(boxRoot, "SM_MysteryBox", new Vector3(0, 0, 0.5f), n => n == "M_BoxGlow" ? M["BoxGlow"] : n == "M_Rubber" ? M["BoardDark"] : null);
            var l = PointLight(boxRoot, "Light", new Vector3(0, 2f, 0.6f), new Color(0.4f, 0.7f, 1f), 7f, 3f);
            var empty = Pivot(t, "EmptyVisual", Vector3.zero);
            Part(empty, "Rubble", PrimitiveType.Cube, new Vector3(0, 0.08f, 0.5f), new Vector3(1.2f, 0.16f, 0.6f), M["BoardDark"]);
            var it = t.gameObject.AddComponent<MysteryBoxSpot>();
            it.Location = location; it.StartCandidate = start; it.Cost = GameConfig.BoxCost;
            it.BoxVisual = boxRoot.gameObject; it.EmptyVisual = empty.gameObject; it.Lid = lid; it.Glow = l;
        }

        static void Fizz(Transform parent, int location, float f, int gen)
        {
            var t = Spot(parent, $"I_Fizz_{location}", f);
            var body = Part(t, "Body", PrimitiveType.Cylinder, new Vector3(0, 0.75f, 0.45f), new Vector3(0.8f, 0.75f, 0.8f), M["UpgradeBody"], null, true);
            var ob = body.AddComponent<NavMeshObstacle>(); ob.carving = true;
            Part(t, "Ring", PrimitiveType.Cylinder, new Vector3(0, 1.5f, 0.45f), new Vector3(0.95f, 0.05f, 0.95f), M["BossArmor"]);
            var orb = Part(t, "Orb", PrimitiveType.Sphere, new Vector3(0, 1.95f, 0.45f), Vector3.one * 0.72f, M["BoxGlow"]);
            for (int k = 0; k < 3; k++)
            {
                var q = Quaternion.Euler(0, k * 120f, 0);
                Part(t, "Claw" + k, PrimitiveType.Cube, new Vector3(0, 1.95f, 0.45f) + q * new Vector3(0, 0, 0.42f), new Vector3(0.06f, 0.95f, 0.06f), M["BossArmor"], q);
            }
            Part(t, "Rod", PrimitiveType.Cylinder, new Vector3(0, 2.75f, 0.45f), new Vector3(0.06f, 0.4f, 0.06f), M["BossArmor"]);
            TownModel(t, "TI_Fizz", Vector3.zero, null, "Body", "Ring", "Claw", "Rod");
            var it = t.gameObject.AddComponent<FizzMachine>();
            it.Location = location; it.RequiredGenerator = gen; it.Cost = GameConfig.FizzCost; it.Orb = orb.GetComponent<Renderer>();
            it.Glow = PointLight(t, "Glow", new Vector3(0, 2.0f, 1.2f), new Color(0.45f, 0.75f, 1f), 5f, 2.4f); it.Glow.enabled = false;
        }

        static void Reward(Transform parent, float f)
        {
            var t = Spot(parent, "I_Reward", f, 3.5f);
            var body = Part(t, "Chest", PrimitiveType.Cube, new Vector3(0, 0.4f, 0.45f), new Vector3(1.3f, 0.8f, 0.75f), M["SealStone"], null, true);
            var ob = body.AddComponent<NavMeshObstacle>(); ob.carving = true;
            Part(t, "Trim", PrimitiveType.Cube, new Vector3(0, 0.62f, 0.84f), new Vector3(1.1f, 0.08f, 0.03f), M["Chalk"]);
            var lid = Pivot(t, "Lid", new Vector3(0, 0.82f, 0.1f));
            Part(lid, "LidMesh", PrimitiveType.Cube, new Vector3(0, 0.04f, 0.37f), new Vector3(1.36f, 0.1f, 0.8f), M["SealStone"]);
            // üstündə 4 nişan (hər tapşırıq üçün bir lövhə)
            for (int k = 0; k < 4; k++)
                Part(t, "Badge" + k, PrimitiveType.Cylinder, new Vector3(-0.42f + k * 0.28f, 1.55f, 0.06f), new Vector3(0.2f, 0.015f, 0.2f), M["Chalk"], Quaternion.Euler(90f, 0, 0));
            Part(t, "Board", PrimitiveType.Cube, new Vector3(0, 1.55f, 0.03f), new Vector3(1.3f, 0.4f, 0.04f), M["BoardDark"]);
            if (TownModel(t, "TI_Reward", Vector3.zero, null, "Chest", "Trim", "Board")) { TownModel(lid, "TI_RewardLid", Vector3.zero, null, "LidMesh"); TownModel(t, "TI_RewardBoard", new Vector3(0, 0, -0.015f)); }
            var it = t.gameObject.AddComponent<RewardBox>();
            it.Lid = lid; it.Glow = PointLight(t, "Glow", new Vector3(0, 1.2f, 0.9f), new Color(1f, 0.8f, 0.35f), 4.5f, 3f); it.Glow.enabled = false;
        }

        /// <summary>Bankomat: bir korpus, iki istifadə nöqtəsi (solda yatır, sağda çıxar).</summary>
        static void BankAt(Transform parent, float f)
        {
            var t = Spot(parent, "BankTerminal", f, 3.8f);
            var body = Part(t, "Body", PrimitiveType.Cube, new Vector3(0, 0.95f, 0.4f), new Vector3(1.9f, 1.9f, 0.6f), M["GenBody"], null, true);
            var ob = body.AddComponent<NavMeshObstacle>(); ob.carving = true;
            Part(t, "Top", PrimitiveType.Cube, new Vector3(0, 1.98f, 0.42f), new Vector3(2.0f, 0.16f, 0.7f), M["BossArmor"]);
            for (int k = 0; k < 2; k++)
            {
                float x = k == 0 ? -0.48f : 0.48f;
                Part(t, "Screen" + k, PrimitiveType.Cube, new Vector3(x, 1.4f, 0.71f), new Vector3(0.62f, 0.42f, 0.03f), M["BoxGlow"]);
                Part(t, "Slot" + k, PrimitiveType.Cube, new Vector3(x, 1.02f, 0.72f), new Vector3(0.5f, 0.07f, 0.05f), M["BoardDark"]);
                Part(t, "Keys" + k, PrimitiveType.Cube, new Vector3(x, 0.84f, 0.74f), new Vector3(0.34f, 0.05f, 0.16f), M["Chalk"], Quaternion.Euler(25f, 0, 0));
                var p = Pivot(t, k == 0 ? "I_Bank_0_In" : "I_Bank_1_Out", new Vector3(x * 1.25f, 0f, 0.8f));
                var it = p.gameObject.AddComponent<BankTerminal>(); it.Withdraw = k == 1;
            }
            TownModel(t, "TI_Bank", Vector3.zero, null, "Body", "Top", "Screen", "Slot", "Keys");
            PointLight(t, "Glow", new Vector3(0, 1.5f, 1.3f), new Color(0.45f, 0.7f, 1f), 3.5f, 1.4f);
        }

        static void LockerAt(Transform parent, float f)
        {
            var t = Spot(parent, "I_Locker", f, 3.5f);
            var body = Part(t, "Body", PrimitiveType.Cube, new Vector3(0, 1.05f, 0.35f), new Vector3(1.1f, 2.1f, 0.5f), M["BossArmor"], null, true);
            var ob = body.AddComponent<NavMeshObstacle>(); ob.carving = true;
            Part(t, "Inside", PrimitiveType.Cube, new Vector3(0, 1.05f, 0.605f), new Vector3(0.96f, 1.9f, 0.02f), M["BoardDark"]);
            var door = Pivot(t, "Door", new Vector3(-0.5f, 1.05f, 0.64f));
            Part(door, "DoorMesh", PrimitiveType.Cube, new Vector3(0.5f, 0, 0), new Vector3(0.98f, 1.94f, 0.04f), M["GenBody"]);
            Part(door, "Handle", PrimitiveType.Cube, new Vector3(0.86f, 0, 0.05f), new Vector3(0.05f, 0.3f, 0.05f), M["Chalk"]);
            if (TownModel(t, "TI_Locker", Vector3.zero, null, "Body", "Inside")) { door.localPosition = new Vector3(-0.5f, 1.07f, 0.56f); TownModel(door, "TI_LockerDoor", Vector3.zero, null, "DoorMesh", "Handle"); }
            var it = t.gameObject.AddComponent<WeaponLocker>();
            it.Door = door; it.Glow = PointLight(t, "Glow", new Vector3(0, 1.5f, 1.0f), new Color(1f, 0.85f, 0.5f), 3.5f, 1.8f); it.Glow.enabled = false;
        }

        static void BenchAt(Transform parent, Gadget g, float f)
        {
            var t = Spot(parent, $"I_Bench_{(int)g}", f, 3.4f);
            var top = Part(t, "Top", PrimitiveType.Cube, new Vector3(0, 0.86f, 0.42f), new Vector3(1.7f, 0.08f, 0.75f), M["Crate"]);
            var col = Part(t, "Body", PrimitiveType.Cube, new Vector3(0, 0.42f, 0.42f), new Vector3(1.6f, 0.84f, 0.65f), M["BoardDark"], null, true);
            var ob = col.AddComponent<NavMeshObstacle>(); ob.carving = true;
            Part(t, "Panel", PrimitiveType.Cube, new Vector3(0, 1.45f, 0.06f), new Vector3(1.6f, 0.9f, 0.05f), M["WoodBoard"]);
            Part(t, "Vice", PrimitiveType.Cube, new Vector3(0.68f, 0.98f, 0.66f), new Vector3(0.16f, 0.16f, 0.2f), M["BossArmor"]);
            for (int k = 0; k < 4; k++) Part(t, "Tool" + k, PrimitiveType.Cube, new Vector3(-0.55f + k * 0.34f, 1.5f, 0.1f), new Vector3(0.05f, 0.36f, 0.03f), M["BossArmor"], Quaternion.Euler(0, 0, k * 9f - 12f));
            TownModel(t, "TI_Bench", Vector3.zero, null, "Top", "Body", "Panel", "Vice", "Tool");
            var w = t.gameObject.AddComponent<Workbench>();
            w.Kind = g; w.Top = Pivot(t, "Slot", new Vector3(0, 0.9f, 0.42f));
            w.Glow = PointLight(t, "Glow", new Vector3(0, 1.9f, 0.9f), new Color(1f, 0.85f, 0.55f), 4f, 1.2f); w.Glow.enabled = false;
        }

        static void PartAt(Transform parent, Gadget g, int part, float f1, float f2)
        {
            if (!Exact($"I_Part_{(int)g}_{part}_A", out var p1, out var r1)) FreeSpot(f1, 1.6f, out p1, out r1);
            if (!Exact($"I_Part_{(int)g}_{part}_B", out var p2, out var r2)) FreeSpot(f2, 1.6f, out p2, out r2);
            var t = new GameObject($"I_Part_{(int)g}_{part}").transform;
            t.SetParent(parent, false); t.SetPositionAndRotation(p1 + r1 * new Vector3(0, 0, 0.35f), r1);
            var gp = t.gameObject.AddComponent<GadgetPart>();
            gp.Kind = g; gp.Part = part; gp.AltPos = p2 + r2 * new Vector3(0, 0, 0.35f); gp.AltRot = r2;
        }

        static void Chest(Transform parent, int index, float f)
        {
            var t = Spot(parent, $"I_Chest_{index}", f, 3.5f);
            var vis = Pivot(t, "Visual", Vector3.zero);
            var body = Part(vis, "Box", PrimitiveType.Cube, new Vector3(0, 0.3f, 0.5f), new Vector3(1.1f, 0.6f, 0.7f), M["SealStone"], null, true);
            var ob = body.AddComponent<NavMeshObstacle>(); ob.carving = true;
            for (int k = 0; k < 2; k++)
                Part(vis, "Band" + k, PrimitiveType.Cube, new Vector3(-0.35f + k * 0.7f, 0.3f, 0.5f), new Vector3(0.1f, 0.64f, 0.74f), M["BossArmor"]);
            TownModel(vis, "TI_Chest", Vector3.zero, null, "Box", "Band");
            var fill = Pivot(vis, "Fill", new Vector3(0, 0.6f, 0.5f));
            fill.localScale = new Vector3(1f, 0.02f, 1f);
            Part(fill, "Glow", PrimitiveType.Cube, new Vector3(0, 0.5f, 0), new Vector3(0.8f, 1f, 0.45f), M["SealGlow"]);
            var c = t.gameObject.AddComponent<SoulChest>();
            c.Index = index; c.Visual = vis; c.Fill = fill;
            c.Glow = PointLight(t, "Light", new Vector3(0, 1.1f, 0.8f), new Color(0.35f, 0.65f, 1f), 4f, 1f); c.Glow.enabled = false;
        }

        static void Seal(Transform parent, int index, float f)
        {
            var t = Spot(parent, $"I_Seal_{index}", f, 4f);
            var vis = Pivot(t, "Visual", Vector3.zero);
            Part(vis, "Slab", PrimitiveType.Cube, new Vector3(0, 0.55f, 0.45f), new Vector3(0.9f, 1.1f, 0.22f), M["SealStone"], null, true);
            Part(vis, "Base", PrimitiveType.Cube, new Vector3(0, 0.06f, 0.45f), new Vector3(1.1f, 0.12f, 0.45f), M["SealStone"]);
            Part(vis, "Rune", PrimitiveType.Cylinder, new Vector3(0, 0.7f, 0.33f), new Vector3(0.45f, 0.02f, 0.45f), M["SealGlow"], Quaternion.Euler(90, 0, 0));
            TownModel(vis, "TI_Seal", Vector3.zero, null, "Slab", "Base", "Rune");
            var it = t.gameObject.AddComponent<EggSeal>();
            it.Index = index; it.Visual = vis;
            it.Glow = PointLight(t, "Glow", new Vector3(0, 1.2f, 0.9f), new Color(0.35f, 0.6f, 1f), 5f, 1f);
            it.Glow.enabled = false;
        }

        /// <summary>28 May: Easter egg akkumulyatoru (EggSeal ilə eyni məntiq, fərqli görünüş).</summary>
        static void Battery(Transform parent, int index, float f)
        {
            var t = Spot(parent, $"I_Seal_{index}", f, 4f);
            var vis = Pivot(t, "Visual", Vector3.zero);
            Part(vis, "Cabinet", PrimitiveType.Cube, new Vector3(0, 0.75f, 0.45f), new Vector3(1.0f, 1.5f, 0.6f), M["GenBody"], null, true);
            Part(vis, "Gauge", PrimitiveType.Cube, new Vector3(0, 1.0f, 0.14f), new Vector3(0.55f, 0.35f, 0.03f), M["SealGlow"]);
            Part(vis, "Cap", PrimitiveType.Cube, new Vector3(0, 1.53f, 0.45f), new Vector3(1.1f, 0.06f, 0.7f), M["BoardDark"]);
            for (int k = 0; k < 2; k++)
                Part(vis, "Cable" + k, PrimitiveType.Cylinder, new Vector3(-0.3f + k * 0.6f, 0.05f, -0.2f), new Vector3(0.06f, 0.5f, 0.06f), M["BoardDark"], Quaternion.Euler(90, 0, 0));
            var it = t.gameObject.AddComponent<EggSeal>();
            TownModel(vis, "TI_Battery", Vector3.zero, null, "Cabinet", "Gauge", "Cap", "Cable");
            it.Index = index; it.Visual = vis;
            it.Glow = PointLight(t, "Glow", new Vector3(0, 1.3f, 0.9f), new Color(0.35f, 0.6f, 1f), 5f, 1f);
            it.Glow.enabled = false;
        }

        /// <summary>28 May: dispetçer pultu (ritual nöqtəsi) - perronun yanında, üstündə fırlanan mayak.</summary>
        static void DispatchConsole(Transform parent)
        {
            var ex = MapMarkers.First("ExtractionZone");
            Vector3 c = ex ? ex.position : MapMarkers.RoutePoint(0.97f);
            var pos = c + new Vector3(3f, 0f, 0f);
            if (NavMesh.SamplePosition(pos, out var hit, 4f, NavMesh.AllAreas)) pos = hit.position;
            var t = new GameObject("I_Ritual").transform; t.SetParent(parent, false); t.position = pos;
            Part(t, "Desk", PrimitiveType.Cube, new Vector3(0, 0.5f, 0), new Vector3(2.2f, 1.0f, 0.9f), M["UpgradeBody"], null, true);
            for (int k = 0; k < 3; k++)
                Part(t, "Screen" + k, PrimitiveType.Cube, new Vector3(-0.7f + k * 0.7f, 1.3f, 0.1f), new Vector3(0.6f, 0.42f, 0.05f), M["SealGlow"], Quaternion.Euler(-15, 0, 0));
            bool town = TownModel(t, "TI_Console", Vector3.zero, null, "Desk", "Screen");
            var circle = Pivot(t, "Circle", town ? new Vector3(0, 2.02f, 0.24f) : new Vector3(0, 1.85f, -0.2f));
            Part(circle, "Beacon", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.25f, 0.12f, 0.25f), M["FlareRed"]);
            var beam = new GameObject("BeaconLight").AddComponent<Light>();
            beam.transform.SetParent(circle, false); beam.transform.localRotation = Quaternion.Euler(10, 0, 0);
            beam.type = LightType.Spot; beam.range = 14f; beam.spotAngle = 50f; beam.intensity = 6f; beam.color = new Color(1f, 0.45f, 0.1f);
            beam.shadows = LightShadows.None; beam.lightmapBakeType = LightmapBakeType.Realtime;
            var it = t.gameObject.AddComponent<EggRitual>();
            it.Circle = circle;
            it.Glow = PointLight(t, "Glow", new Vector3(0, 2f, 0.4f), new Color(0.35f, 0.6f, 1f), 7f, 1f);
            it.Glow.enabled = false;
            circle.gameObject.SetActive(false);
        }

        static void Ritual(Transform parent)
        {
            var ex = MapMarkers.First("ExtractionZone");
            Vector3 c = ex ? ex.position : MapMarkers.RoutePoint(0.97f);
            var pos = c + new Vector3(2.5f, 0f, 0f);
            if (NavMesh.SamplePosition(pos, out var hit, 4f, NavMesh.AllAreas)) pos = hit.position;
            var t = new GameObject("I_Ritual").transform; t.SetParent(parent, false); t.position = pos;
            var circle = Pivot(t, "Circle", new Vector3(0, 0.03f, 0));
            Part(circle, "Ring", PrimitiveType.Cylinder, Vector3.zero, new Vector3(3.2f, 0.005f, 3.2f), M["RitualRing"]);
            for (int i = 0; i < 3; i++)
            {
                float a = i / 3f * Mathf.PI * 2f;
                Part(circle, "Rune" + i, PrimitiveType.Cylinder, new Vector3(Mathf.Cos(a), 0.01f, Mathf.Sin(a)) * 1.3f, new Vector3(0.5f, 0.01f, 0.5f), M["SealGlow"]);
            }
            Part(t, "Altar", PrimitiveType.Cube, new Vector3(0, 0.45f, 0), new Vector3(0.9f, 0.9f, 0.9f), M["SealStone"], null, true);
            TownModel(t, "TI_Altar", Vector3.zero, null, "Altar");
            var it = t.gameObject.AddComponent<EggRitual>();
            it.Circle = circle;
            it.Glow = PointLight(t, "Glow", new Vector3(0, 2f, 0), new Color(0.35f, 0.6f, 1f), 9f, 1f);
            it.Glow.enabled = false;
            circle.gameObject.SetActive(false);
        }

        static void UpgradeForge(Transform parent, float f)
        {
            var t = Spot(parent, "I_Pap", f, 4f);
            var body = Part(t, "Body", PrimitiveType.Cube, new Vector3(0, 0.7f, 0.55f), new Vector3(1.4f, 1.4f, 1.0f), M["UpgradeBody"], null, true);
            var ob = body.AddComponent<NavMeshObstacle>(); ob.carving = true;
            Part(t, "Core", PrimitiveType.Cylinder, new Vector3(0, 1.45f, 0.55f), new Vector3(0.5f, 0.1f, 0.5f), M["UpgradeGlow"]);
            bool town = TownModel(t, "TI_Pap", Vector3.zero, null, "Body", "Core"); if (!town) AttachModel(t, "SM_UpgradeStation", new Vector3(0, 0, 0.55f), n => n == "M_UpgradeBody" ? M["UpgradeBody"] : n == "M_UpgradeGlow" ? M["UpgradeGlow"] : n == "M_Rubber" ? M["BoardDark"] : null);
            var it = t.gameObject.AddComponent<UpgradeForge>();
            it.Cost = GameConfig.UpgradeCost;
            it.Glow = PointLight(t, "Glow", new Vector3(0, 2.2f, 0.8f), new Color(0.6f, 0.25f, 1f), 6f, 3f);
            it.ItemAnchor = Pivot(t, "ItemAnchor", town ? new Vector3(0, 1.2f, 0.62f) : new Vector3(0, 1.75f, 0.55f));
        }

        /// <summary>Fasad üzərində taxtalı pəncərə: Outside binanın içindədir (zombi doğulur), Inside küçədədir (NavMesh).</summary>
        static bool Window(Transform parent, int index, float f)
        {
            bool exact = Exact($"I_Win_{index:00}", out var pos, out var rot);
            if (!exact && !FreeSpot(f, 3.2f, out pos, out rot)) return false;
            var t = new GameObject($"I_Win_{index:00}").transform; t.SetParent(parent, false); t.SetPositionAndRotation(pos, rot);
            var n = rot * Vector3.forward;                     // küçəyə baxır
            if (!exact)                                        // yeni xəritədə pəncərənin öz daş haşiyəsi və arxasında otaq var
            {
                Part(t, "Hole", PrimitiveType.Cube, new Vector3(0, 1.1f, 0.01f), new Vector3(1.3f, 1.6f, 0.04f), M["WindowHole"]);
                Part(t, "FrameTop", PrimitiveType.Cube, new Vector3(0, 1.95f, 0.04f), new Vector3(1.5f, 0.12f, 0.1f), M["Crate"]);
                Part(t, "FrameBot", PrimitiveType.Cube, new Vector3(0, 0.25f, 0.04f), new Vector3(1.5f, 0.12f, 0.1f), M["Crate"]);
            }
            var boards = new List<Transform>();
            for (int i = 0; i < GameConfig.BoardsPerWindow; i++)
            {
                float y = 0.45f + i * 0.26f;
                var b = Part(t, "Board" + i, PrimitiveType.Cube, new Vector3(0, y, 0.08f), new Vector3(1.45f, 0.18f, 0.05f), M["WoodBoard"],
                             Quaternion.Euler(0, 0, (i % 2 == 0 ? 1 : -1) * (4f + i * 1.5f)));
                boards.Add(b.transform);
            }
            // otaq dayazdırsa (arxada başqa evin divarı) zombi bir az qabaqda durur - kürəyi o biri küçəyə çıxmasın
            float back = Physics.Raycast(t.TransformPoint(new Vector3(0.1f, 1.2f, -0.1f)), -n, out var bh, 2.4f, Layers.EnvMask, QueryTriggerInteraction.Ignore) ? bh.distance + 0.1f : 2.4f;
            if (exact && back < 0.7f) Debug.LogError($"[BQ] Pəncərə {index}: açıqlıq divarla bağlıdır ({back:0.00} m) - zombini vurmaq olmaz");
            var outside = Pivot(t, "Outside", new Vector3(0, 0f, exact ? -Mathf.Clamp(back - 0.32f, 0.6f, 0.9f) : -0.9f));
            var inside = Pivot(t, "Inside", new Vector3(0, 0f, 1.3f));
            var ip = inside.position;
            if (NavMesh.SamplePosition(ip, out var hit, 2.5f, NavMesh.AllAreas)) inside.position = hit.position;
            var w = t.gameObject.AddComponent<BarricadeWindow>();
            w.Index = index; w.Zone = MapMarkers.ZoneOf(pos + n * 0.9f); w.Outside = outside; w.Inside = inside; w.Boards = boards.ToArray();
            return true;
        }

        /// <summary>Marşrutun f nöqtəsində divarı tapır (side 0: yaxın tərəf, 1: o biri tərəf); obyekt divara söykənir, üzü küçəyə baxır.</summary>
        static (Vector3, Quaternion, bool) WallSpot(float f, int mask, int side)
        {
            var p = MapMarkers.PathPoint(f);
            var p2 = MapMarkers.PathPoint(f < 1f ? Mathf.Min(1f, f + 0.02f) : f + 0.02f);
            var dir = p2 - p; dir.y = 0; if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward; dir.Normalize();
            var s = new Vector3(dir.z, 0, -dir.x);
            var origin = p + Vector3.up * 1.2f;
            var hits = new List<RaycastHit>();
            foreach (var d in new[] { s, -s })
                if (Physics.Raycast(origin, d, out var h, 12f, mask, QueryTriggerInteraction.Ignore)) hits.Add(h);
            hits.Sort((a, b) => a.distance.CompareTo(b.distance));
            if (side < hits.Count)
            {
                var best = hits[side];
                var n = best.normal; n.y = 0;
                if (n.sqrMagnitude < 1e-4f) return (p + s * 2.5f, Quaternion.LookRotation(-s), false);
                n.Normalize();
                var pos = best.point + n * 0.05f; pos.y = p.y;
                return (pos, Quaternion.LookRotation(n), true);
            }
            return (p + s * 2.5f, Quaternion.LookRotation(-s), false);
        }

        // klassik kimi havada asılı qiymət yazıları yoxdur - təklif yalnız yaxınlaşanda HUD-da çıxır (helper ehtiyat üçün qalır)
        static TextMesh Label3D(Transform parent, string text, Vector3 local, float size, Color c, bool billboardBoth = false)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false); go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // TextMesh +Z tərəfdən oxunur; oyunçu qarşıdan baxır
            var tm = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font; tm.text = text; tm.characterSize = size; tm.fontSize = 64; tm.anchor = TextAnchor.MiddleCenter; tm.color = c;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            // hər tərəfdən oxunan yazı: bir nüsxə kameraya dönür (iki nüsxə arxadan güzgü kimi üst-üstə düşürdü)
            if (billboardBoth) go.AddComponent<BakuQuarantine.World.FaceCamera>();
            return tm;
        }

        // ================================================================ xarabalıq effektləri
        static Material ParticleMat(string name, Color tint, bool additive)
        {
            string p = $"{ResDir}/FX/{name}.mat";
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, p); }
            m.shader = sh;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{ResDir}/FX/T_SoftParticle.png"));
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        static ParticleSystem Particles(Transform parent, string name, Vector3 pos, Material mat, Vector2 life, Vector2 speed, Vector2 size,
                                        float rate, Gradient col, float sizeGrow, float coneAngle, float radius, int max, float gravity = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);       // konus yuxarı
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.playOnAwake = true; main.loop = true; main.prewarm = true;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = coneAngle; sh.radius = radius;
            var c = ps.colorOverLifetime; c.enabled = true; c.color = new ParticleSystem.MinMaxGradient(col);
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, sizeGrow));
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return ps;
        }

        static Gradient Grad(Color a, Color b, float aStart, float aMid, float aEnd)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                      new[] { new GradientAlphaKey(aStart, 0f), new GradientAlphaKey(aMid, 0.25f), new GradientAlphaKey(aEnd, 1f) });
            return g;
        }

        /// <summary>Çəlləkdən çıxan alov: bir neçə şaquli lövhə, 8x8 flipbook.</summary>
        static void BarrelFlame(Transform root, Vector3 pos, Material mat)
        {
            var go = new GameObject("Fire"); go.transform.SetParent(root, false); go.transform.position = pos + Vector3.down * 0.06f; var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.duration = 3f; m.loop = true; m.prewarm = true; m.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f); m.startSpeed = 0f; m.startSize = new ParticleSystem.MinMaxCurve(0.75f, 1.25f); m.maxParticles = 12;
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.8f), new Color(1f, 0.85f, 0.7f, 0.5f)); m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission; e.rateOverTime = 3.4f; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.26f, 0.03f, 0.26f);
            var ts = ps.textureSheetAnimation; ts.enabled = true; ts.numTilesX = ts.numTilesY = 8; ts.cycleCount = 1; ts.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f); ts.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) }); col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.VerticalBillboard; r.pivot = new Vector3(0f, 0.46f, 0f); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.maxParticleSize = 3f;
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend });
        }

        static void AddRuinFx(Transform fx)
        {
            var fireMat = ParticleMat("M_FireAdd", new Color(1f, 0.55f, 0.18f), true);
            var smokeMat = ParticleMat("M_Smoke", new Color(0.32f, 0.31f, 0.3f), false);
            var dustMat = ParticleMat("M_Dust", new Color(0.8f, 0.78f, 0.72f), false);

            // yanan çəlləklər: yumşaq dairələr bulanıq qırmızı ləkə kimi görünürdü, indi xəritənin öz alov flipbook-udur (TownKit.FireMat)
            var flameMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Town/Materials/M_TownFlame.mat");
            int fires = 0;
            foreach (var m in MapMarkers.Find("FireBarrel_"))
            {
                var root = new GameObject(m.name + "_FX").transform; root.SetParent(fx, false); root.position = m.position;
                if (flameMat != null) BarrelFlame(root, m.position, flameMat);
                else
                    Particles(root, "Fire", m.position, fireMat, new Vector2(0.5f, 0.9f), new Vector2(1.0f, 2.0f), new Vector2(0.35f, 0.7f),
                              28f, Grad(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.25f, 0.05f), 0f, 1f, 0f), 0.3f, 12f, 0.22f, 60);
                Particles(root, "Sparks", m.position + Vector3.up * 0.2f, fireMat, new Vector2(0.6f, 1.3f), new Vector2(1.0f, 2.2f), new Vector2(0.012f, 0.028f),
                          7f, Grad(new Color(1f, 0.8f, 0.45f), new Color(1f, 0.35f, 0.1f), 1f, 1f, 0f), 0.5f, 16f, 0.16f, 14, -0.05f);
                Particles(root, "Smoke", m.position + Vector3.up * 0.6f, smokeMat, new Vector2(3.5f, 5.5f), new Vector2(0.6f, 1.3f), new Vector2(0.5f, 0.9f),
                          5f, Grad(new Color(0.25f, 0.24f, 0.23f), new Color(0.4f, 0.4f, 0.4f), 0f, 0.55f, 0f), 4f, 8f, 0.2f, 40, -0.02f);
                var l = new GameObject("FireLight").AddComponent<Light>();
                l.transform.SetParent(root, false); l.transform.position = m.position + Vector3.up * 0.8f;
                l.type = LightType.Point; l.range = 8f; l.intensity = 4f; l.color = new Color(1f, 0.5f, 0.18f);
                l.shadows = LightShadows.None; l.lightmapBakeType = LightmapBakeType.Realtime;
                var fl = l.gameObject.AddComponent<LightFlicker>(); fl.Kind = LightFlicker.Mode.Fire; fl.BaseIntensity = 4f;
                var snd = new GameObject("FireSound").AddComponent<AmbientLoop>();          // CC0 od çatırtısı (varsa)
                snd.transform.SetParent(root, false); snd.transform.position = m.position + Vector3.up * 0.6f;
                snd.Key = "World/Fire"; snd.Volume = 0.55f; snd.MaxDistance = 14f;
                fires++;
            }

            // uçmuş binalardan qalxan tüstü sütunları
            int smokes = 0;
            foreach (var m in MapMarkers.Find("SmokeColumn_"))
            {
                Particles(fx, m.name + "_FX", m.position, smokeMat, new Vector2(10f, 15f), new Vector2(1.2f, 2.4f), new Vector2(2f, 3.5f),
                          3.5f, Grad(new Color(0.16f, 0.16f, 0.16f), new Color(0.35f, 0.35f, 0.34f), 0f, 0.5f, 0f), 3.5f, 6f, 1.5f, 70, -0.01f);
                smokes++;
            }

            // xarab, yanıb-sönən küçə lampaları (realtime)
            var lamps = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(r => r.name.Contains("StreetLamp")).ToList();
            int flick = 0;
            foreach (var m in MapMarkers.Find("LampFlicker_"))
            {
                var l = new GameObject(m.name + "_Light").AddComponent<Light>();
                l.transform.SetParent(fx, false); l.transform.position = m.position;
                l.type = LightType.Point; l.range = 11f; l.intensity = 3.5f; l.color = new Color(1f, 0.68f, 0.38f);
                l.shadows = LightShadows.None; l.lightmapBakeType = LightmapBakeType.Realtime;
                var fl = l.gameObject.AddComponent<LightFlicker>(); fl.Kind = LightFlicker.Mode.BrokenLamp; fl.BaseIntensity = 3.5f;
                fl.Seed = LightFlicker.SeedFor(m.name);           // halo (SoftFx) ilə sinxron
                fl.Emissive = lamps.OrderBy(r => (r.bounds.center - m.position).sqrMagnitude).FirstOrDefault(r => (r.bounds.center - m.position).sqrMagnitude < 9f);
                flick++;
            }

            // qan ləkələri (URP decal - Medium+ səviyyələrdə görünür)
            var decalShader = Shader.Find("Shader Graphs/Decal");
            int blood = 0;
            if (decalShader != null)
            {
                string mp = $"{MatDir}/M_BloodDecal.mat";
                var dm = AssetDatabase.LoadAssetAtPath<Material>(mp);
                if (dm == null) { dm = new Material(decalShader) { name = "M_BloodDecal" }; AssetDatabase.CreateAsset(dm, mp); }
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/T_Blood_Albedo.png");
                foreach (var prop in new[] { "Base_Map", "_BaseMap", "_Base_Map" }) if (dm.HasProperty(prop)) dm.SetTexture(prop, tex);
                EditorUtility.SetDirty(dm);
                var broot = new GameObject("BloodDecals").transform; broot.SetParent(fx, false);
                foreach (var m in MapMarkers.Find("Blood_"))
                {
                    var d = new GameObject(m.name + "_Decal").AddComponent<DecalProjector>();
                    d.transform.SetParent(broot, false);
                    d.transform.position = m.position + Vector3.up * 0.4f;
                    d.transform.rotation = Quaternion.Euler(90f, m.eulerAngles.y + UnityEngine.Random.Range(0f, 360f), 0f);
                    // tekstura 2x2 atlasdır (tools/textures/blood_decal.py): gölməçə, sıçrantı, sürütmə izi, damcılar
                    int cell = blood % 4; float sz = UnityEngine.Random.Range(1.5f, 2.6f);
                    d.size = new Vector3(sz, sz, 1f); d.uvScale = new Vector2(0.5f, 0.5f); d.uvBias = new Vector2(cell % 2 * 0.5f, cell < 2 ? 0.5f : 0f);
                    d.material = dm; d.drawDistance = 35f; d.fadeFactor = 1f;
                    blood++;
                }
            }
            else Debug.LogWarning("[BQ] Decal shader tapılmadı");

            // oyunçu kamerasında havada uçuşan toz/kül (runtime yüklənir)
            var dust = new GameObject("AmbientDust");
            var ps = Particles(dust.transform, "Dust", Vector3.zero, dustMat, new Vector2(6f, 10f), new Vector2(0.05f, 0.25f), new Vector2(0.02f, 0.06f),
                               45f, Grad(Color.white, new Color(0.8f, 0.8f, 0.75f), 0f, 0.45f, 0f), 1f, 180f, 1f, 300);
            var shp = ps.shape; shp.shapeType = ParticleSystemShapeType.Box; shp.scale = new Vector3(24f, 24f, 10f);
            ps.transform.localPosition = Vector3.zero; ps.transform.localRotation = Quaternion.identity;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.3f;
            PrefabUtility.SaveAsPrefabAsset(dust, $"{ResDir}/FX/AmbientDust.prefab");
            UnityEngine.Object.DestroyImmediate(dust);

            Log($"Xarabalıq FX: od {fires}, tüstü {smokes}, yanıb-sönən lampa {flick}, qan {blood}");
        }

    }
}
