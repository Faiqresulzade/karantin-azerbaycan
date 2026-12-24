// Karantin Azərbaycan - oyunu canlandıran obyektlərin qurulması: zombidən düşən bonusların modelləri və küçə canlıları (StreetLife).
// Küçə: tools/blender/town/life.py -> Life.fbx, life_place.py -> Life_<xəritə>.json; oyun Resources/Life/<ad>.prefab və <xəritə>.json götürür.
// Modellər: tools/blender/town/pickups.py -> Assets/Models/Town/Pickups.fbx (private repo); oyun Resources/Pickups/<açar> prefabını götürür.
using System.IO;
using BakuQuarantine.Core;
using UnityEditor;
using UnityEngine;

namespace BakuQuarantine.EditorGame
{
    public static partial class GameSetup
    {
        static void BuildPickups()
        {
            Mat("PkOlive", new Color(0.24f, 0.29f, 0.15f), 0.42f, 0.2f); Mat("PkBrass", new Color(0.86f, 0.62f, 0.26f), 0.7f, 0.9f); Mat("PkLead", new Color(0.62f, 0.38f, 0.25f), 0.65f, 0.9f);
            Mat("PkBone", new Color(0.36f, 0.32f, 0.23f), 0.25f); Mat("PkGold", new Color(1f, 0.78f, 0.34f), 0.72f, 0.95f); Mat("PkDarkGold", new Color(0.55f, 0.34f, 0.1f), 0.6f, 0.9f); Mat("PkSteel", new Color(0.62f, 0.63f, 0.66f), 0.68f, 0.9f);
            Mat("PkRed", new Color(0.68f, 0.08f, 0.07f), 0.45f); Mat("PkCard", new Color(0.88f, 0.82f, 0.68f), 0.2f); Mat("PkRope", new Color(0.62f, 0.5f, 0.33f), 0.1f); Mat("PkSack", new Color(0.50f, 0.38f, 0.24f), 0.12f); Mat("PkCork", new Color(0.6f, 0.45f, 0.29f), 0.15f);
            Mat("PkStencil", new Color(0.88f, 0.83f, 0.66f), 0.2f); Mat("PkEye", new Color(1f, 0.3f, 0.1f), 0.5f, 0f, new Color(1f, 0.16f, 0.03f) * 4f); Mat("PkBlood", new Color(0.38f, 0.02f, 0.02f), 0.75f, 0f, new Color(0.5f, 0.01f, 0.008f) * 0.9f);
            var gl = Mat("PkGlass", new Color(0.62f, 0.78f, 0.74f, 0.24f), 0.92f); gl.SetFloat("_Surface", 1); gl.SetFloat("_Blend", 0); gl.SetFloat("_ZWrite", 0); gl.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); gl.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            gl.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); gl.SetOverrideTag("RenderType", "Transparent"); gl.renderQueue = 3000; EditorUtility.SetDirty(gl);

            string dir = ResDir + "/Pickups"; Directory.CreateDirectory(dir); int n = 0;
            var keys = new System.Collections.Generic.List<string>(PowerUps.Keys) { "KerkesAmmo", "KerkesPoints", "Tombstone" };
            foreach (var k in keys)
            {
                var root = new GameObject(k);
                if (FbxPart("Pickups", root.transform, "TK_" + k, Vector3.zero))
                {
                    // gecə küçədə də seçilsin: kölgə salmır, hər materialın öz rəngində zəif işığı var
                    foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = k == "Tombstone" ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                    PrefabUtility.SaveAsPrefabAsset(root, $"{dir}/{k}.prefab"); n++;
                }
                Object.DestroyImmediate(root);
            }
            foreach (var m in new[] { "PkOlive", "PkBone", "PkRed", "PkCard", "PkSack", "PkSteel", "PkGold", "PkBrass" })
            { var c = M[m].GetColor("_BaseColor"); M[m].EnableKeyword("_EMISSION"); M[m].SetColor("_EmissionColor", c * 0.07f); M[m].globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; EditorUtility.SetDirty(M[m]); }
            AssetDatabase.SaveAssets();
            Log($"bonus modelləri: {n}/{keys.Count}");
        }

        static void BuildLife()
        {
            foreach (var (n, c, sm, me) in new[] { ("LfCrow", new Color(0.02f, 0.02f, 0.026f), 0.55f, 0f), ("LfBeak", new Color(0.07f, 0.065f, 0.06f), 0.5f, 0f), ("LfEye", new Color(0.02f, 0.015f, 0.01f), 0.9f, 0f), ("LfRat", new Color(0.2f, 0.16f, 0.125f), 0.12f, 0f), ("LfSkin", new Color(0.62f, 0.4f, 0.34f), 0.35f, 0f),
                ("LfClay", new Color(0.62f, 0.36f, 0.24f), 0.22f, 0f), ("LfClayD", new Color(0.42f, 0.23f, 0.15f), 0.18f, 0f), ("LfBottle", new Color(0.14f, 0.34f, 0.2f), 0.92f, 0f), ("LfLabel", new Color(0.84f, 0.79f, 0.66f), 0.25f, 0f), ("LfCratePl", new Color(0.6f, 0.16f, 0.12f), 0.45f, 0f),
                ("LfRadio", new Color(0.37f, 0.2f, 0.12f), 0.7f, 0f), ("LfCloth", new Color(0.6f, 0.52f, 0.4f), 0.05f, 0f), ("LfEnamel", new Color(0.16f, 0.36f, 0.32f), 0.68f, 0.1f), ("LfEnamelIn", new Color(0.88f, 0.85f, 0.78f), 0.55f, 0f), ("LfHeli", new Color(0.13f, 0.15f, 0.12f), 0.5f, 0.2f), ("LfHeliGlass", new Color(0.05f, 0.07f, 0.09f), 0.92f, 0f) })
                Mat(n, c, sm, me);
            Mat("LfDial", new Color(0.95f, 0.72f, 0.42f), 0.5f, 0f, new Color(1f, 0.5f, 0.14f) * 1.8f);
            var paper = Mat("LfPaper", new Color(0.78f, 0.75f, 0.66f), 0.08f); paper.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Town/T_Newspaper.png")); EditorUtility.SetDirty(paper);
            // paltar: öz şeyderi (küləkdə yellənir)
            var sh = Shader.Find("BakuQuarantine/Cloth"); if (sh == null) Log("QEYD: Cloth şeyderi tapılmadı"); var rug = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Town/T_carpet_AH.png");
            foreach (var (n, c, sway) in new[] { ("LfSheet", new Color(0.50f, 0.48f, 0.43f), 0.6f), ("LfShirt", new Color(0.46f, 0.44f, 0.40f), 0.5f), ("LfDenim", new Color(0.17f, 0.21f, 0.29f), 0.4f), ("LfRug", new Color(0.80f, 0.76f, 0.72f), 0.14f) })
            {
                string p = $"{MatDir}/{n}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(sh) { name = n }; AssetDatabase.CreateAsset(m, p); }
                m.shader = sh; m.SetColor("_BaseColor", c); m.SetFloat("_Sway", sway); if (n == "LfRug") { m.SetTexture("_BaseMap", rug); m.SetTextureScale("_BaseMap", Vector2.one * 0.488f); m.SetTextureOffset("_BaseMap", new Vector2(0.506f, 0.006f)); m.SetFloat("_Through", 0.08f); m.SetFloat("_Wrinkle", 0.15f); } else m.SetFloat("_Wrinkle", n == "LfSheet" ? 0.4f : 0.7f); EditorUtility.SetDirty(m); M[n] = m;
            }

            string dir = ResDir + "/Life"; Directory.CreateDirectory(dir); int k = 0;
            var parts = new[] { "CrowSit", "CrowFly", "CrowWing", "Rat", "Jar", "JarStub", "Shard", "Glass", "Crate", "Plank", "Bottles", "Radio", "Stool", "Lamp", "ClothSheet", "ClothShirt", "ClothTrousers", "ClothCarpet", "Heli", "HeliRotor", "HeliTail", "Paper" };
            foreach (var n in parts)
            {
                var root = new GameObject(n);
                if (FbxPart("Life", root.transform, "TL_" + (n == "Glass" ? "Shard" : n), Vector3.zero, x => n == "Glass" ? M["LfBottle"] : n == "ClothCarpet" && x == "M_TownCarpet" ? M["LfRug"] : null))
                {
                    bool cast = n == "Jar" || n == "Crate" || n == "Radio" || n == "Stool" || n == "Bottles" || n == "JarStub";
                    foreach (var r in root.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = cast ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes; }
                    PrefabUtility.SaveAsPrefabAsset(root, $"{dir}/{n}.prefab"); k++;
                }
                Object.DestroyImmediate(root);
            }
            foreach (var key in new[] { "icherisheher", "may28" })
            {
                string f = $"Assets/Models/Town/Life_{key}.json"; if (!File.Exists(f)) { Log("QEYD: yoxdur: " + f); continue; }
                File.Copy(f, $"{dir}/{key}.json", true); AssetDatabase.ImportAsset($"{dir}/{key}.json");
            }
            AssetDatabase.SaveAssets();
            Log($"küçə modelləri: {k}/{parts.Length}");
        }
    }
}
