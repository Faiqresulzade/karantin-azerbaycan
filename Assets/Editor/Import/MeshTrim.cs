// Karantin Azərbaycan - personaj meshlərinin yüngülləşdirilməsi (AssetPipeline çağırır). Orijinal FBX dəyişmir, nəticə
// Assets/Generated/Meshes-ə ayrıca mesh kimi yazılır və yalnız lazım olan prefab onu işlədir.
//  - Arms: birinci şəxs əlləri bütöv bədən idi (Kamran 31 700 təpə hər kadr CPU-da hesablanırdı), görünən isə yalnız qollardır:
//    çiyin, qol, əl sümüklərinə bağlı üçbucaqlar saxlanılır.
//  - Limit: qonşularından 4-6 dəfə ağır model (Ch10: 49 600 üçbucaq, qalan zombilər 7-12 min) Unity-nin Mesh LOD generatoru ilə
//    sadələşdirilir və istifadəsiz təpələr atılır (Mesh LOD özü təpələri saxlayır, sümük hesabı azalmırdı).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace BakuQuarantine.EditorImport
{
    public static class MeshTrim
    {
        const string Dir = "Assets/Generated/Meshes";

        /// <summary>Prefabda yalnız qolları saxlayır; qola aid heç nəyi olmayan hissələr (saç, ayaqqabı) söndürülür.</summary>
        public static void Arms(Animator anim, string key)
        {
            var arm = new HashSet<Transform>();
            foreach (var b in new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm })
            {
                var t = anim.GetBoneTransform(b);
                if (t == null) { Debug.LogWarning($"[BQ-IMPORT] {key}: qol sümüyü yoxdur, əllər bütöv qaldı"); return; }
                foreach (var c in t.GetComponentsInChildren<Transform>(true)) arm.Add(c);
            }
            int v0 = 0, v1 = 0, t0 = 0, t1 = 0;
            foreach (var r in anim.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var m = r.sharedMesh; if (m == null) continue;
                var bones = r.bones; var isArm = bones.Select(b => b != null && arm.Contains(b)).ToArray();
                // təpənin qol sümüklərinə bağlılığı
                var on = new bool[m.vertexCount];
                var per = m.GetBonesPerVertex(); var w = m.GetAllBoneWeights();       // yaddaş meshindir, Dispose olunmur
                for (int i = 0, k = 0; i < per.Length; i++)
                {
                    float sum = 0f;
                    for (int j = 0; j < per[i]; j++, k++) if (w[k].boneIndex < isArm.Length && isArm[w[k].boneIndex]) sum += w[k].weight;
                    on[i] = sum > 0.05f;
                }
                var subs = new List<int[]>(); v0 += m.vertexCount;
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    var idx = m.GetIndices(s); var keep = new List<int>(); t0 += idx.Length / 3;
                    for (int i = 0; i + 2 < idx.Length; i += 3)
                        if (on[idx[i]] || on[idx[i + 1]] || on[idx[i + 2]]) { keep.Add(idx[i]); keep.Add(idx[i + 1]); keep.Add(idx[i + 2]); }
                    subs.Add(keep.ToArray()); t1 += keep.Count / 3;
                }
                if (subs.All(s => s.Length == 0)) { r.sharedMesh = null; r.sharedMaterials = new Material[0]; r.enabled = false; continue; }
                var mats = r.sharedMaterials.Where((_, i) => i < subs.Count && subs[i].Length > 0).ToArray();
                var n = Compact(m, subs.Where(s => s.Length > 0).ToList(), $"Arms_{key}_{m.name}"); v1 += n.vertexCount;
                r.sharedMesh = Save(n); r.sharedMaterials = mats;
            }
            Debug.Log($"[BQ-IMPORT] Əllər {key}: təpə {v0} -> {v1}, üçbucaq {t0} -> {t1}");
        }

        /// <summary>Üçbucaq sayı həddən çox olan skinned meshləri sadələşdirir (hədd bütün modelin cəminədir).</summary>
        public static void Limit(GameObject root, string key, int maxTris)
        {
            var rs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMesh != null).ToArray();
            int total = rs.Sum(r => Tris(r.sharedMesh)); if (total <= maxTris) return;
            foreach (var r in rs)
            {
                var src = r.sharedMesh; int goal = Mathf.Max(300, (int)((long)Tris(src) * maxTris / total));
                var tmp = UnityEngine.Object.Instantiate(src); tmp.name = src.name;
                try
                {
                    MeshLodUtility.GenerateMeshLods(tmp, 5);
                    int lod = 0; List<int[]> subs = null;
                    for (int l = 1; l < tmp.lodCount; l++)
                    {
                        subs = Enumerable.Range(0, tmp.subMeshCount).Select(s => tmp.GetIndices(s, l, true)).ToList(); lod = l;
                        if (subs.Sum(s => s.Length) / 3 <= goal * 1.15f) break;
                    }
                    if (lod == 0 || subs.Any(s => s.Length == 0)) { Debug.LogWarning($"[BQ-IMPORT] {key}/{src.name}: sadələşmədi (LOD {tmp.lodCount})"); continue; }
                    var n = Compact(src, subs, $"{key}_{src.name}");
                    Debug.Log($"[BQ-IMPORT] Sadələşdi {key}/{src.name}: üçbucaq {Tris(src)} -> {Tris(n)}, təpə {src.vertexCount} -> {n.vertexCount} (LOD{lod})");
                    r.sharedMesh = Save(n);
                }
                finally { UnityEngine.Object.DestroyImmediate(tmp); }
            }
        }

        static int Tris(Mesh m) => (int)(Enumerable.Range(0, m.subMeshCount).Sum(s => (long)m.GetIndexCount(s)) / 3);

        /// <summary>Verilən üçbucaqlardan yeni mesh: yalnız işlənən təpələr, sümük çəkiləri və bağlama pozası ilə.</summary>
        static Mesh Compact(Mesh m, List<int[]> subs, string name)
        {
            var map = new int[m.vertexCount]; for (int i = 0; i < map.Length; i++) map[i] = -1;
            var used = new List<int>();
            foreach (var s in subs) for (int i = 0; i < s.Length; i++) if (map[s[i]] < 0) { map[s[i]] = used.Count; used.Add(s[i]); }
            T[] Pick<T>(T[] a) => a != null && a.Length == m.vertexCount ? used.Select(i => a[i]).ToArray() : null;
            var n = new Mesh { name = name, indexFormat = used.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            n.vertices = Pick(m.vertices);
            var nr = Pick(m.normals); if (nr != null) n.normals = nr;
            var tg = Pick(m.tangents); if (tg != null) n.tangents = tg;
            var cl = Pick(m.colors32); if (cl != null) n.colors32 = cl;
            for (int ch = 0; ch < 2; ch++)
            {
                var uv = new List<Vector2>(); m.GetUVs(ch, uv);
                if (uv.Count == m.vertexCount) n.SetUVs(ch, used.Select(i => uv[i]).ToList());
            }
            {
                var per = m.GetBonesPerVertex(); var w = m.GetAllBoneWeights();       // yaddaş meshindir, Dispose olunmur
                var start = new int[per.Length]; for (int i = 0, k = 0; i < per.Length; i++) { start[i] = k; k += per[i]; }
                var p2 = new NativeArray<byte>(used.Select(i => per[i]).ToArray(), Allocator.Temp);
                var w2 = new NativeArray<BoneWeight1>(used.SelectMany(i => Enumerable.Range(start[i], per[i])).Select(k => w[k]).ToArray(), Allocator.Temp);
                n.SetBoneWeights(p2, w2); p2.Dispose(); w2.Dispose();
            }
            n.bindposes = m.bindposes;
            n.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) n.SetTriangles(subs[s].Select(i => map[i]).ToArray(), s, false);
            n.RecalculateBounds(); n.UploadMeshData(false);
            MeshUtility.Optimize(n);
            return n;
        }

        /// <summary>Asset kimi yazır; eyni adlı köhnə mesh varsa içi dəyişir ki, prefabdakı bağlantı qalsın. Telefonda CPU nüsxəsi saxlanmır.</summary>
        static Mesh Save(Mesh n)
        {
            Directory.CreateDirectory(Dir);
            string p = $"{Dir}/{string.Concat(n.name.Select(c => char.IsLetterOrDigit(c) ? c : '_'))}.asset";
            var so = new SerializedObject(n); var rd = so.FindProperty("m_IsReadable"); if (rd != null) { rd.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if (old == null) { AssetDatabase.CreateAsset(n, p); return n; }
            EditorUtility.CopySerialized(n, old); EditorUtility.SetDirty(old); UnityEngine.Object.DestroyImmediate(n); return old;
        }
    }
}
