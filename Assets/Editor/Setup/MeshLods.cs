// Karantin Azərbaycan - küçə əşyaları və avtomatların mesh LOD-ları (Unity-nin daxili "Mesh LOD"u: eyni təpələr, uzaqda daha az üçbucaq).
// Səviyyəni Unity ekrandakı xətaya görə özü seçir; hədd keyfiyyət səviyyəsindədir (ProjectSetup.Tiers -> MeshLod, piksel).
// Yalnız UV-si kiçik olan modellərə aiddir (Prop_*, TI_*): yeni mesh sıxışdırmasız yazılır, UV 16 bitə keçir - divarlarda (UV metrlə, 100-dək) tekstura sürüşərdi.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace BakuQuarantine.EditorTools
{
    public static class MeshLods
    {
        const int MinTris = 500, MaxLevel = 4;
        static readonly Dictionary<Mesh, Mesh> Cache = new Dictionary<Mesh, Mesh>();
        static long _t0, _t1; static int _n;

        /// <summary>LOD-lu nüsxə (Assets/Generated/Meshes); kiçik və ya sadələşməyən mesh olduğu kimi qayıdır.</summary>
        public static Mesh Of(Mesh m, string set)
        {
            if (m == null) return m;
            if (Cache.TryGetValue(m, out var c) && c != null) return c;
            Cache[m] = m; long tris = Enumerable.Range(0, m.subMeshCount).Sum(s => (long)m.GetIndexCount(s)) / 3;
            if (tris < MinTris) return m;
            var n = UnityEngine.Object.Instantiate(m); n.name = m.name;
            try { MeshLodUtility.GenerateMeshLods(n, MaxLevel); }
            catch (Exception e) { Debug.LogWarning($"[BQ] Mesh LOD {m.name}: {e.Message}"); UnityEngine.Object.DestroyImmediate(n); return m; }
            if (n.lodCount < 2) { UnityEngine.Object.DestroyImmediate(n); return m; }
            int last = n.lodCount - 1; long low = Enumerable.Range(0, n.subMeshCount).Sum(s => (long)n.GetIndices(s, last, true).Length) / 3;
            Directory.CreateDirectory("Assets/Generated/Meshes");
            string p = $"Assets/Generated/Meshes/ML_{set}_{string.Concat(m.name.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_'))}.asset";      // GameSetup.FbxPart eyni adla axtarır
            AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(n, p);
            var so = new SerializedObject(n); var rd = so.FindProperty("m_IsReadable"); if (rd != null) { rd.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
            _n++; _t0 += tris; _t1 += low; Cache[m] = n; return n;
        }

        /// <summary>FBX-dəki bütün meshlər üçün nüsxələr (avtomatlar: onları səhnəyə GameSetup qoyur, bu modulu görmür - faylı adına görə tapır).</summary>
        public static void Prepare(string fbx, string set)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(fbx); if (go == null) return;
            foreach (var f in go.GetComponentsInChildren<MeshFilter>(true)) Of(f.sharedMesh, set);
            Report(set);
        }

        public static void Report(string what) { Debug.Log($"[BQ] Mesh LOD ({what}): {_n} mesh, ən uzaqda üçbucaq {_t0} -> {_t1}"); _n = 0; _t0 = _t1 = 0; }
    }
}
