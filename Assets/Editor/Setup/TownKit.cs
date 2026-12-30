// Karantin Azərbaycan - yeni şəhər üslubunun ortaq hissələri: tekstura/material (materials.json, props.json), alov və tüstü.
// Səhnəni ProjectSetup.Town.cs qurur; modellər: tools/blender/town (icheri.py -> export.py).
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
    internal static class TownKit
    {
        internal const string Dir = "Assets/Models/Town", Art = "Assets/Art/Town", Mats = "Assets/Art/Town/Materials";

        [Serializable] class MatDef { public string name, a, b; public float sa, sb; public float[] ca, cb; }
        [Serializable] class PlainDef { public string name; public float[] c, e; public float smooth, ei; }
        [Serializable] class MatFile { public MatDef[] materials; public PlainDef[] plain; }
        [Serializable] class PropDef { public string name, a, n, m; public bool cut; }
        [Serializable] class PropFile { public PropDef[] props; }

        internal static T Json<T>(string f) => JsonUtility.FromJson<T>(File.ReadAllText($"{Dir}/{f}.json"));
        static Color C(float[] c) => new Color(c[0], c[1], c[2], 1f);
        internal static Texture2D Tex(string n) => string.IsNullOrEmpty(n) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/{n}.png");

        // ================================================================ yaxın plan (TownWall.shader, High/Ultra)
        // Sıralar tools/textures/town_surface.py-dəki DETAIL və STONE siyahıları ilə eynidir (Resources/Town/T_TownDetail, T_TownStone kvadratları)
        static readonly string[] Grain = { "stone", "plaster", "grit", "concrete", "metal", "wood", "weave", "glaze" };
        static readonly string[] Masonry = { "white_sandstone_blocks_02", "medieval_blocks_05", "rock_tile_floor", "pavement_03", "stone_tile_wall", "ablaq", "marble_01", "granite_tile_03" };

        /// <summary>Teksturanın yaxın planı: grain - dənə növü, k - gücü; vary - daşların bir-birindən fərqi; rows - təkrardakı hörgü sırası (say, ilk dərzin yeri, sürüşmə addımı:
        /// 5 = 1/5 təkrar, kərpic bağlaması pozulmasın); split - hörgüsü yoxdur, sahələrə bölünür.</summary>
        class Fine { public string grain; public float k = 1, vary; public Vector4 rows; public bool split; }
        static readonly Dictionary<string, Fine> Fines = new Dictionary<string, Fine>
        {
            ["white_sandstone_blocks_02"] = new Fine { grain = "stone", vary = 1f, rows = new Vector4(1, 0.926f, 0) },
            ["medieval_blocks_05"] = new Fine { grain = "stone", vary = 0.8f, rows = new Vector4(1, 0.662f, 0) },
            ["rock_tile_floor"] = new Fine { grain = "grit", k = 0.6f, vary = 1f, rows = new Vector4(5, 0.03f, 0) },
            ["pavement_03"] = new Fine { grain = "concrete", vary = 0.8f, rows = new Vector4(20, 0.684f, 10) },
            ["stone_tile_wall"] = new Fine { grain = "stone", k = 0.7f, vary = 0.8f, rows = new Vector4(10, 0.01f, 5) },
            ["ablaq"] = new Fine { grain = "stone", k = 0.7f, vary = 0.5f, rows = new Vector4(4, 0, 0) },
            ["marble_01"] = new Fine { grain = "glaze", vary = 0.5f, rows = new Vector4(1, 0.682f, 0) },
            ["granite_tile_03"] = new Fine { grain = "glaze", vary = 0.5f },
            ["rough_plaster_broken"] = new Fine { grain = "plaster", split = true }, ["white_rough_plaster"] = new Fine { grain = "plaster", split = true }, ["worn_mossy_plasterwall"] = new Fine { grain = "plaster", split = true },
            ["rocky_trail"] = new Fine { grain = "concrete", split = true }, ["gravel_stones"] = new Fine { grain = "grit", k = 0.8f, split = true }, ["asphalt_02"] = new Fine { grain = "grit", k = 1.3f, split = true }, ["bitumen"] = new Fine { grain = "grit", k = 0.6f },
            ["concrete_wall_006"] = new Fine { grain = "concrete", split = true }, ["concrete_floor_worn_001"] = new Fine { grain = "concrete", split = true }, ["damaged_concrete_floor"] = new Fine { grain = "concrete", split = true },
            ["grey_plaster_02"] = new Fine { grain = "stone" }, ["roof_09"] = new Fine { grain = "concrete" }, ["weathered_planks"] = new Fine { grain = "wood", k = 0.8f }, ["carpet"] = new Fine { grain = "weave", k = 0.5f },
            ["hamam_tile"] = new Fine { grain = "glaze" }, ["long_white_tiles"] = new Fine { grain = "glaze" }, ["floor_tiles_06"] = new Fine { grain = "glaze" },
            ["worn_corrugated_iron"] = new Fine { grain = "metal" }, ["rusty_metal_04"] = new Fine { grain = "metal" }, ["painted_metal_shutter"] = new Fine { grain = "metal" }, ["green_metal_rust"] = new Fine { grain = "metal" },
        };
        static readonly Fine Plain = new Fine { grain = "concrete" };                       // cədvəldə olmayan yeni tekstura: yalnız dənə
        static Fine FineOf(string tex) => !string.IsNullOrEmpty(tex) && Fines.TryGetValue(tex, out var f) ? f : Plain;

        static void SetFine(Material m, string a, string b)
        {
            var f = FineOf(a); m.SetFloat("_ScaleD", 2f); m.SetFloat("_DetA", Array.IndexOf(Grain, f.grain)); m.SetFloat("_DetB", Array.IndexOf(Grain, FineOf(b).grain)); m.SetFloat("_DetK", f.k);
            m.SetFloat("_Stone", Array.IndexOf(Masonry, a)); m.SetFloat("_StoneK", f.vary); m.SetVector("_Rows", f.rows); m.SetFloat("_Patch", f.split ? 1f : 0f);
            // eyni şəkil başqa şey üçün işlənib: kisə və parça toxunmadır, vaqon boyalı dəmirdir
            string own = m.name == "M_TownSack" || m.name == "M_TownCloth" ? "weave" : m.name == "M_TownTrainC" || m.name == "M_TownTrainV" ? "metal" : null;
            if (own != null) { m.SetFloat("_DetA", Array.IndexOf(Grain, own)); m.SetFloat("_DetK", 1f); m.SetFloat("_Patch", 0f); }
            // köhnə yağışın gölməçəsi: yalnız açıq havadakı yer (damaltıda nöqtə rənginin B kanalı onu söndürür)
            m.SetFloat("_Wet", m.name == "M_TownGround" || m.name == "M_TownAsphalt" ? 1f : m.name == "M_TownPave" ? 0.8f : 0f);
        }

        // ================================================================ materiallar
        internal static Dictionary<string, Material> Materials()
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
            Material New(string n, Shader s) { string p = $"{Mats}/{n}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(s) { name = n }; AssetDatabase.CreateAsset(m, p); } else { m.shader = s; m.shaderKeywords = null; EditorUtility.SetDirty(m); } d[n] = m; return m; }
            var mf = Json<MatFile>("materials");
            foreach (var x in mf.materials)
            {
                var m = New(x.name, town); m.SetTexture("_BaseMap", Tex($"T_{x.a}_AH")); m.SetTexture("_BumpMap", Tex($"T_{x.a}_N")); m.SetColor("_BaseColor", C(x.ca).gamma); m.SetFloat("_ScaleA", 1f / x.sa); m.doubleSidedGI = true;
                bool two = !string.IsNullOrEmpty(x.b); m.SetFloat("_Two", two ? 1 : 0);
                if (two) { m.EnableKeyword("_TWO_LAYER"); m.SetTexture("_MapB", Tex($"T_{x.b}_AH")); m.SetTexture("_BumpB", Tex($"T_{x.b}_N")); m.SetColor("_ColorB", C(x.cb).gamma); m.SetFloat("_ScaleB", 1f / x.sb); }
                SetFine(m, x.a, two ? x.b : null);
                if (x.name == "M_TownIron" || x.name == "M_TownTin") m.SetFloat("_Smooth", 0.4f);
                if (x.name == "M_TownTile") m.SetFloat("_Smooth", 0.75f);
                if (x.name == "M_TownGround") m.SetFloat("_Smooth", 0.5f);                    // yağışdan sonra daş bir az parlayır
            }
            foreach (var x in mf.plain)
            {
                var m = New(x.name, lit); m.doubleSidedGI = true; m.SetFloat("_Cull", 0); m.SetColor("_BaseColor", C(x.c).gamma); m.SetFloat("_Smoothness", x.smooth); m.SetFloat("_Metallic", x.name == "M_TownCopper" ? 0.85f : 0f);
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
                var m = New(x.name, lit); m.doubleSidedGI = true; m.SetTexture("_BaseMap", Tex(x.a)); float lum = x.name.StartsWith("TP_covered_car") ? 2.1f : x.name.StartsWith("TP_lion_head") ? 0.62f : 1f; m.SetColor("_BaseColor", new Color(lum, lum * 0.97f, lum * 0.9f, 1f));
                if (x.n != "") { m.EnableKeyword("_NORMALMAP"); m.SetTexture("_BumpMap", Tex(x.n)); }
                if (x.m != "" && !x.name.StartsWith("TP_lion_head")) { m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetTexture("_MetallicGlossMap", Tex(x.m)); m.SetFloat("_Smoothness", 0.9f); } else m.SetFloat("_Smoothness", 0.25f);
                if (x.cut) { m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", 0.4f); m.SetFloat("_Cull", 0); m.renderQueue = 2450; }
            }
            AssetDatabase.SaveAssets(); Debug.Log($"[BQ-TOWN] material {d.Count}"); return d;
        }

        // ================================================================ alov: bir neçə lövhə, kodla çəkilmiş flipbook
        internal static Material FireMat()
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "M_TownFlame" }; m.SetTexture("_BaseMap", Tex("T_Flame")); m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2); m.SetFloat("_ZWrite", 0); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_FLIPBOOKBLENDING_ON"); m.SetFloat("_FlipbookBlending", 1); m.SetColor("_BaseColor", new Color(1.5f, 1.15f, 0.95f, 1)); m.renderQueue = 3000; m.SetOverrideTag("RenderType", "Transparent");
            AssetDatabase.DeleteAsset(Mats + "/M_TownFlame.mat"); AssetDatabase.CreateAsset(m, Mats + "/M_TownFlame.mat"); return m;
        }

        // zond divarın/maşının içinə düşməsin: içəridən çıxan şüa arxa üzə dəyir
        internal static List<Collider> Solid(GameObject root)
        {
            var l = new List<Collider>(); foreach (var f in root.GetComponentsInChildren<MeshFilter>()) { var c = f.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = f.sharedMesh; l.Add(c); }
            Physics.queriesHitBackfaces = true; Physics.SyncTransforms(); return l;
        }

        internal static bool Inside(Vector3 p)
        {
            int n = 0; foreach (var d in new[] { Vector3.up, Vector3.left, Vector3.right, Vector3.forward, Vector3.back }) if (Physics.Raycast(p, d, out var h, 40f) && Vector3.Dot(h.normal, d) > 0) n++;
            return n >= 3;
        }

        internal static Material SmokeMat()
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "M_TownSmoke" }; m.SetTexture("_BaseMap", Tex("T_Smoke")); m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 2990; m.SetOverrideTag("RenderType", "Transparent"); AssetDatabase.DeleteAsset(Mats + "/M_TownSmoke.mat"); AssetDatabase.CreateAsset(m, Mats + "/M_TownSmoke.mat"); return m;
        }

        // qara tüstü: aşağısı alovdan qızarır, yuxarıda göyə qarışır; böyük alov uca sütun verir
        internal static void Smoke(Vector3 p, float s, Material mat, int seed)
        {
            var go = new GameObject("Smoke_" + seed); go.transform.position = p + Vector3.up * 0.9f * s; go.transform.rotation = Quaternion.Euler(-90, 0, 0); var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); ps.useAutoRandomSeed = false; ps.randomSeed = (uint)(seed * 131 + 9);
            var m = ps.main; m.duration = 8; m.loop = true; m.prewarm = true; m.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6.5f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.9f * s, 1.5f * s); m.startSize = new ParticleSystem.MinMaxCurve(0.9f * s, 1.5f * s); m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.maxParticles = 40; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission; e.rateOverTime = 6f; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 6; sh.radius = 0.3f * s; var ts = ps.textureSheetAnimation; ts.enabled = true; ts.numTilesX = ts.numTilesY = 2; ts.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f); ts.frameOverTime = 0f;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(1, 2.6f))); var ro = ps.rotationOverLifetime; ro.enabled = true; ro.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            var ve = ps.velocityOverLifetime; ve.enabled = true; ve.space = ParticleSystemSimulationSpace.World; ve.x = new ParticleSystem.MinMaxCurve(0.35f); ve.y = new ParticleSystem.MinMaxCurve(0f); ve.z = new ParticleSystem.MinMaxCurve(0.15f);
            var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(new Color(0.42f, 0.17f, 0.07f), 0), new GradientColorKey(new Color(0.09f, 0.065f, 0.06f), 0.3f), new GradientColorKey(new Color(0.07f, 0.065f, 0.075f), 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(0.6f, 0.15f), new GradientAlphaKey(0.45f, 0.55f), new GradientAlphaKey(0, 1) }); col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Billboard; r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.maxParticleSize = 3; r.sortMode = ParticleSystemSortMode.OldestInFront;
        }

        internal static void Flame(Vector3 p, float s, Material mat, int seed)
        {
            var go = new GameObject("Flame_" + seed); go.transform.position = p; var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); ps.useAutoRandomSeed = false; ps.randomSeed = (uint)(seed * 77 + 5);
            var m = ps.main; m.duration = 3; m.loop = true; m.prewarm = true; m.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f); m.startSpeed = 0; m.startSize = new ParticleSystem.MinMaxCurve(1.1f * s, 2.0f * s); m.maxParticles = 14; m.startColor = new ParticleSystem.MinMaxGradient(new Color(1, 1, 1, 0.75f), new Color(1, 0.85f, 0.7f, 0.45f)); m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission; e.rateOverTime = 3.2f; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.9f * s, 0.05f, 0.7f * s);
            var ts = ps.textureSheetAnimation; ts.enabled = true; ts.numTilesX = ts.numTilesY = 8; ts.cycleCount = 1; ts.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f); ts.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0, 1, 1));
            var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(1, 0.75f), new GradientAlphaKey(0, 1) }); col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.VerticalBillboard; r.pivot = new Vector3(0, 0.46f, 0); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.maxParticleSize = 3;
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend });
        }
    }
}
