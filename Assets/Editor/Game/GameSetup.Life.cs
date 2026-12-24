// Karantin Azərbaycan - oyunu canlandıran obyektlərin qurulması: zombidən düşən bonusların modelləri.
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
            Mat("PkBone", new Color(0.82f, 0.76f, 0.62f), 0.35f); Mat("PkGold", new Color(1f, 0.78f, 0.34f), 0.72f, 0.95f); Mat("PkDarkGold", new Color(0.55f, 0.34f, 0.1f), 0.6f, 0.9f); Mat("PkSteel", new Color(0.62f, 0.63f, 0.66f), 0.68f, 0.9f);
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
            { var c = M[m].GetColor("_BaseColor"); M[m].EnableKeyword("_EMISSION"); M[m].SetColor("_EmissionColor", c * 0.16f); M[m].globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; EditorUtility.SetDirty(M[m]); }
            AssetDatabase.SaveAssets();
            Log($"bonus modelləri: {n}/{keys.Count}");
        }
    }
}
