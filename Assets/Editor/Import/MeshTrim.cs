// Karantin Azərbaycan - personaj meshlərinin yüngülləşdirilməsi (AssetPipeline çağırır). Orijinal FBX dəyişmir, nəticə
// Assets/Generated/Meshes-ə ayrıca mesh kimi yazılır və yalnız lazım olan prefab onu işlədir.
//  - Arms: birinci şəxs əlləri bütöv bədən idi (Kamran 31 700 təpə hər kadr CPU-da hesablanırdı), görünən isə yalnız qollardır:
//    çiyin, qol, əl sümüklərinə bağlı üçbucaqlar saxlanılır; paltarın qolu altında qalan dəri atılır (əyiləndə parçadan çıxırdı).
//  - Limit: qonşularından 4-6 dəfə ağır model (Ch10: 49 600 üçbucaq, qalan zombilər 7-12 min) Unity-nin Mesh LOD generatoru ilə
//    sadələşdirilir və istifadəsiz təpələr atılır (Mesh LOD özü təpələri saxlayır, sümük hesabı azalmırdı).
//  - Zombie: insan modelinə ölü üz verilir (Deform), sonra Limit, sonra bütün hissələr bir SkinnedMeshRenderer-ə yığılır (Merge):
//    oyunçu modeli 7-9 hissədir, hər hissə ayrıca çəkiliş və sümük hesabı idi.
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
            int v0 = 0, v1 = 0, t0 = 0, t1 = 0, hidden = 0; float sleeve = Sleeve(anim, arm), elbow = Mathf.Abs(anim.transform.InverseTransformPoint(anim.GetBoneTransform(HumanBodyBones.LeftLowerArm).position).x) * anim.transform.lossyScale.x;
            foreach (var r in anim.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var m = r.sharedMesh; if (m == null) continue;
                bool skin = sleeve > 0f && r.name.EndsWith("_Body"); var at = Reach(r, anim); var gear = Gear(m, at, elbow);
                var bones = r.bones; var isArm = bones.Select(b => b != null && arm.Contains(b)).ToArray();
                // təpənin qol sümüklərinə bağlılığı
                var on = new bool[m.vertexCount];
                var per = m.GetBonesPerVertex(); var w = m.GetAllBoneWeights();       // yaddaş meshindir, Dispose olunmur
                for (int i = 0, k = 0; i < per.Length; i++)
                {
                    float sum = 0f;
                    for (int j = 0; j < per[i]; j++, k++) if (w[k].boneIndex < isArm.Length && isArm[w[k].boneIndex]) sum += w[k].weight;
                    on[i] = sum > 0.6f;                    // yelək qayışı, çiyin yastığı kimi yarı-yarıya gövdəyə bağlı hissələr qol tərpənəndə lentə çevrilib ekranda dartılırdı
                }
                var subs = new List<int[]>(); v0 += m.vertexCount;
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    var idx = m.GetIndices(s); var keep = new List<int>(); t0 += idx.Length / 3;
                    for (int i = 0; i + 2 < idx.Length; i += 3)
                    {
                        int a = idx[i], b = idx[i + 1], c = idx[i + 2]; if (!on[a] || !on[b] || !on[c]) continue;
                        if (gear[a] || skin && Mathf.Max(at[a], Mathf.Max(at[b], at[c])) < sleeve - 0.03f) { hidden++; continue; }
                        keep.Add(a); keep.Add(b); keep.Add(c);
                    }
                    subs.Add(keep.ToArray()); t1 += keep.Count / 3;
                }
                if (subs.All(s => s.Length == 0)) { r.sharedMesh = null; r.sharedMaterials = new Material[0]; r.enabled = false; continue; }
                var mats = r.sharedMaterials.Where((_, i) => i < subs.Count && subs[i].Length > 0).ToArray();
                var n = Compact(m, subs.Where(s => s.Length > 0).ToList(), $"Arms_{key}_{m.name}"); v1 += n.vertexCount;
                r.sharedMesh = Save(n); r.sharedMaterials = mats;
            }
            Debug.Log($"[BQ-IMPORT] Əllər {key}: təpə {v0} -> {v1}, üçbucaq {t0} -> {t1}, qol ağzı {sleeve:0.00} m, altda qalan {hidden}");
        }

        /// <summary>Yuxarı qolda ayrıca duran ləvazimat (yastıq, kisə, qayış): biləyə çatmayan adacıqlar. Kameraya yapışıq olduğu üçün ekranda
        /// qoldan qopmuş qara çubuq kimi görünürdü.</summary>
        static bool[] Gear(Mesh m, float[] at, float elbow)
        {
            var v = m.vertices; var weld = new Dictionary<Vector3Int, int>(); var par = new int[v.Length]; float unit = Mathf.Max(1e-6f, m.bounds.size.magnitude) * 4e-5f;
            int Find(int x) { while (par[x] != x) x = par[x] = par[par[x]]; return x; }
            for (int i = 0; i < v.Length; i++) { var k = Vector3Int.RoundToInt(v[i] / unit); if (!weld.TryGetValue(k, out int f)) weld[k] = f = i; par[i] = f; }
            for (int s = 0; s < m.subMeshCount; s++) { var t = m.GetIndices(s); for (int i = 0; i + 2 < t.Length; i += 3) { int a = Find(t[i]); par[Find(t[i + 1])] = a; par[Find(t[i + 2])] = a; } }
            var far = new float[v.Length]; for (int i = 0; i < v.Length; i++) { int r = Find(i); far[r] = Mathf.Max(far[r], at[i]); }
            var o = new bool[v.Length]; for (int i = 0; i < o.Length; i++) o[i] = far[Find(i)] < elbow + 0.10f; return o;
        }

        /// <summary>Hər təpənin bədənin ortasından yana məsafəsi (T-poza, metr).</summary>
        static float[] Reach(SkinnedMeshRenderer r, Animator anim)
        {
            var m = r.sharedMesh; var v = m.vertices; var bw = m.boneWeights; var bp = m.bindposes; var bones = r.bones; var inv = anim.transform.worldToLocalMatrix; float k = anim.transform.lossyScale.x;
            var to = new Matrix4x4[bones.Length]; for (int i = 0; i < to.Length; i++) to[i] = bones[i] != null ? inv * bones[i].localToWorldMatrix * bp[i] : Matrix4x4.identity;
            var o = new float[v.Length]; for (int i = 0; i < o.Length; i++) o[i] = Mathf.Abs(to[bw[i].boneIndex0].MultiplyPoint3x4(v[i]).x) * k;
            return o;
        }

        /// <summary>Paltarın qolu ortadan nə qədər uzanır (0 - ayrıca paltar hissəsi yoxdur).</summary>
        static float Sleeve(Animator anim, HashSet<Transform> arm)
        {
            float max = 0f;
            foreach (var r in anim.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.sharedMesh == null || r.name.EndsWith("_Body")) continue;
                var bw = r.sharedMesh.boneWeights; if (bw.Length == 0) continue; var bones = r.bones; var at = Reach(r, anim);
                for (int i = 0; i < at.Length; i++) if (bones[bw[i].boneIndex0] != null && arm.Contains(bones[bw[i].boneIndex0])) max = Mathf.Max(max, at[i]);
            }
            return max;
        }

        // ================================================================ zombi
        /// <summary>Zombinin son meshi: (üz) -> yüngülləşdirmə -> bir renderer. face: Z_*_Face.bytes və ya null.</summary>
        public static void Zombie(GameObject root, Transform head, string key, int maxTris, string face)
        {
            Extra mouth = null;
            if (!string.IsNullOrEmpty(face)) mouth = Deform(root, face, key);
            Limit(root, key, maxTris);
            Merge(root, key, mouth, head);
        }

        sealed class Extra { public SkinnedMeshRenderer Body; public Vector3[] V, N; public Vector2[] Uv; public int[] Tri; }

        /// <summary>make_zombies.py-nin üz faylı: Body hissəsinin təpələri UV + yerə görə tapılır, sürüşmə əlavə olunur, ağız kisəsi atılır.
        /// Blender və Unity oxlarının uyğunluğu təpələrin özündən hesablanır (hər ox üçün düz xətt), ona görə FBX importunun ölçü/ox ayarından
        /// asılı deyil. Uyğunluq pisdirsə mesh dəyişmir (ağız bağlı qalır) və xəbərdarlıq yazılır. Qaytarır: dişlər və ağız boşluğu.</summary>
        static Extra Deform(GameObject root, string path, string key)
        {
            var r = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(x => x.sharedMesh != null && x.name.EndsWith("_Body"));
            if (r == null || !File.Exists(path)) { Debug.LogError($"[BQ-IMPORT] {key}: üz faylı və ya Body hissəsi yoxdur ({path})"); return null; }
            Vector2[] ruv; Vector3[] rp, rd, ev, en; Vector2[] eu; int[] et;
            using (var br = new BinaryReader(File.OpenRead(path)))
            {
                if (new string(br.ReadChars(4)) != "BQF1") { Debug.LogError($"[BQ-IMPORT] {key}: üz faylı tanınmadı"); return null; }
                Vector2 V2() => new Vector2(br.ReadSingle(), br.ReadSingle());
                Vector3 V3() => new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                int c = br.ReadInt32(); ruv = new Vector2[c]; rp = new Vector3[c]; rd = new Vector3[c];
                for (int i = 0; i < c; i++) { ruv[i] = V2(); rp[i] = V3(); rd[i] = V3(); }
                c = br.ReadInt32(); eu = new Vector2[c]; ev = new Vector3[c]; en = new Vector3[c];
                for (int i = 0; i < c; i++) { eu[i] = V2(); ev[i] = V3(); en[i] = V3(); }
                c = br.ReadInt32(); et = new int[c * 3]; for (int i = 0; i < et.Length; i++) et[i] = br.ReadInt32();
            }
            var m = r.sharedMesh; Vector3[] v = m.vertices, nr = m.normals; var uv = m.uv;
            // UV toru: 1/2048-lik xanalar
            const float Cell = 2048f; var grid = new Dictionary<(int, int), List<int>>();
            for (int i = 0; i < ruv.Length; i++) { var k = (Mathf.FloorToInt(ruv[i].x * Cell), Mathf.FloorToInt(ruv[i].y * Cell)); if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>(); l.Add(i); }
            IEnumerable<int> Near(Vector2 q)
            {
                int x = Mathf.FloorToInt(q.x * Cell), y = Mathf.FloorToInt(q.y * Cell);
                for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
                    if (grid.TryGetValue((x + dx, y + dy), out var l)) foreach (var i in l) if ((ruv[i] - q).sqrMagnitude < 4e-8f) yield return i;       // 0.0002 UV
            }
            // 1) birmənalı cütlərdən oxlar: Unity oxu i = K[i] * Blender oxu J[i] + B[i]
            var pairs = new List<(int u, int b)>();
            for (int i = 0; i < v.Length; i++) { int f = -1, n = 0; foreach (var k in Near(uv[i])) { f = k; n++; } if (n == 1) pairs.Add((i, f)); }
            if (pairs.Count < 500) { Debug.LogError($"[BQ-IMPORT] {key}: üz tətbiq olunmadı, UV uyğunluğu {pairs.Count}/{v.Length}"); return null; }
            var J = new int[3]; var K = new double[3]; var B = new double[3]; double worst = 0;
            for (int i = 0; i < 3; i++)
            {
                double best = -1;
                for (int j = 0; j < 3; j++)
                {
                    double su = 0, sb = 0, uu = 0, bb = 0, ub = 0; int n = pairs.Count;
                    foreach (var (a, b) in pairs) { double x = v[a][i], y = rp[b][j]; su += x; sb += y; uu += x * x; bb += y * y; ub += x * y; }
                    double cov = ub - su * sb / n, vu = uu - su * su / n, vb = bb - sb * sb / n, cor = Math.Abs(cov) / Math.Sqrt(Math.Max(1e-18, vu * vb));
                    if (cor > best) { best = cor; J[i] = j; K[i] = cov / Math.Max(1e-18, vb); B[i] = (su - K[i] * sb) / n; }
                }
                worst = Math.Max(worst, 1 - best);
            }
            float scale = (float)Math.Abs(K[0]);
            Vector3 Map(Vector3 p) => new Vector3((float)(K[0] * p[J[0]] + B[0]), (float)(K[1] * p[J[1]] + B[1]), (float)(K[2] * p[J[2]] + B[2]));
            Vector3 Dir(Vector3 p) => new Vector3((float)K[0] * p[J[0]], (float)K[1] * p[J[1]], (float)K[2] * p[J[2]]);
            // 2) hər təpəyə öz cütü (dodaqlar bağlıdır: yer eyni, UV fərqlidir)
            var drop = new bool[v.Length]; var mv = new float[v.Length]; int miss = 0;
            for (int i = 0; i < v.Length; i++)
            {
                int f = -1; float bd = 0.004f;
                foreach (var k in Near(uv[i])) { float d = (Map(rp[k]) - v[i]).magnitude / scale + (ruv[k] - uv[i]).magnitude * 5f; if (d < bd) { bd = d; f = k; } }
                if (f < 0) { miss++; continue; }
                if (float.IsNaN(rd[f].x)) { drop[i] = true; continue; }
                mv[i] = rd[f].magnitude; v[i] += Dir(rd[f]);
            }
            if (worst > 0.001 || miss > v.Length / 50) { Debug.LogError($"[BQ-IMPORT] {key}: üz tətbiq olunmadı (ox xətası {worst:0.0000}, tapılmayan təpə {miss}/{v.Length})"); return null; }
            var o = UnityEngine.Object.Instantiate(m); o.name = m.name; o.vertices = v;
            var tris = new List<int[]>();
            for (int s = 0; s < m.subMeshCount; s++)
            {
                var idx = m.GetIndices(s); var keep = new List<int>(idx.Length);
                for (int i = 0; i + 2 < idx.Length; i += 3) if (!drop[idx[i]] && !drop[idx[i + 1]] && !drop[idx[i + 2]]) { keep.Add(idx[i]); keep.Add(idx[i + 1]); keep.Add(idx[i + 2]); }
                tris.Add(keep.ToArray());
            }
            for (int s = 0; s < tris.Count; s++) o.SetTriangles(tris[s], s, false);
            // 3) tərpənən yerdə normallar yenidən (UV tikişində bölünmüş təpələr birlikdə)
            (int, int, int) Key(Vector3 p) => (Mathf.RoundToInt(p.x / scale * 50000f), Mathf.RoundToInt(p.y / scale * 50000f), Mathf.RoundToInt(p.z / scale * 50000f));
            var sum = new Dictionary<(int, int, int), Vector3>();
            foreach (var t in tris) for (int i = 0; i + 2 < t.Length; i += 3)
            {
                var fn = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                for (int j = 0; j < 3; j++) { var k = Key(v[t[i + j]]); sum.TryGetValue(k, out var w); sum[k] = w + fn; }
            }
            for (int i = 0; i < v.Length; i++) if (mv[i] > 2e-5f && !drop[i] && sum.TryGetValue(Key(v[i]), out var w) && w.sqrMagnitude > 0f) nr[i] = Vector3.Slerp(nr[i], w.normalized, Mathf.Clamp01(mv[i] / 0.001f)).normalized;
            o.normals = nr; o.RecalculateBounds(); r.sharedMesh = o;
            // 4) dişlər və ağız boşluğu: sadələşmədən sonra Merge əlavə edir
            var x2 = new Extra { Body = r, V = ev.Select(Map).ToArray(), N = en.Select(q => Dir(q).normalized).ToArray(), Uv = eu, Tri = et };
            for (int i = 0; i < et.Length; i += 3)
                if (Vector3.Dot(Vector3.Cross(x2.V[et[i + 1]] - x2.V[et[i]], x2.V[et[i + 2]] - x2.V[et[i]]), x2.N[et[i]] + x2.N[et[i + 1]] + x2.N[et[i + 2]]) < 0f) (et[i + 1], et[i + 2]) = (et[i + 2], et[i + 1]);
            Debug.Log($"[BQ-IMPORT] Ölü üz {key}: {mv.Count(q => q > 2e-5f)} təpə tərpəndi (ən çox {mv.Max() * 1000f:0} mm), ağız kisəsi {drop.Count(q => q)} təpə atıldı, uyğunsuz {miss}/{v.Length}, ox xətası {worst:0.000000}");
            return x2;
        }

        /// <summary>Modelin bütün skinned hissələrini bir renderer-ə yığır (material başına bir submesh) və asset kimi yazır.</summary>
        static void Merge(GameObject root, string key, Extra mouth, Transform head)
        {
            var rs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMesh != null).OrderByDescending(r => r.sharedMesh.vertexCount).ToArray();
            if (rs.Length == 0) return;
            var main = rs[0]; var bones = new List<Transform>(); var bind = new List<Matrix4x4>(); var at = new Dictionary<Transform, int>();
            var V = new List<Vector3>(); var N = new List<Vector3>(); var T = new List<Vector4>(); var U = new List<Vector2>(); var per = new List<byte>(); var W = new List<BoneWeight1>();
            var mats = new List<Material>(); var subs = new List<List<int>>(); var box = main.localBounds;
            List<int> Sub(Material m) { int k = mats.IndexOf(m); if (k < 0) { k = mats.Count; mats.Add(m); subs.Add(new List<int>()); } return subs[k]; }
            foreach (var r in rs)
            {
                var m = r.sharedMesh; var rb = r.bones; var bp = m.bindposes;
                // bu hissənin mesh fəzası -> əsas hissənin mesh fəzası (ortaq sümüyün bağlama pozasından)
                var M = main.transform.worldToLocalMatrix * r.transform.localToWorldMatrix; bool got = r == main;
                if (got) M = Matrix4x4.identity;
                for (int i = 0; i < rb.Length && !got; i++) if (rb[i] != null && at.TryGetValue(rb[i], out var k)) { M = bind[k].inverse * bp[i]; got = true; }
                var inv = M.inverse; var map = new int[Mathf.Max(1, rb.Length)];
                for (int i = 0; i < rb.Length; i++)
                {
                    if (rb[i] == null) { map[i] = 0; continue; }
                    if (!at.TryGetValue(rb[i], out var k)) { at[rb[i]] = k = bones.Count; bones.Add(rb[i]); bind.Add(bp[i] * inv); }
                    else
                    {
                        var d = (bind[k] * M).GetColumn(3) - bp[i].GetColumn(3);
                        if (d.magnitude > 0.002f * Mathf.Max(1f, bp[i].lossyScale.x)) Debug.LogWarning($"[BQ-IMPORT] {key}/{r.name}: sümük {rb[i].name} bağlama pozası fərqlidir ({d.magnitude:0.0000})");
                    }
                    map[i] = k;
                }
                int off = V.Count; bool flip = M.determinant < 0f;
                V.AddRange(m.vertices.Select(M.MultiplyPoint3x4)); N.AddRange(m.normals.Select(q => M.MultiplyVector(q).normalized));
                var tg = m.tangents; T.AddRange(tg.Length == m.vertexCount ? tg.Select(q => { var x = M.MultiplyVector(q).normalized; return new Vector4(x.x, x.y, x.z, q.w); }) : Enumerable.Repeat(new Vector4(1f, 0f, 0f, 1f), m.vertexCount));
                var uv = m.uv; U.AddRange(uv.Length == m.vertexCount ? uv : new Vector2[m.vertexCount]);
                per.AddRange(m.GetBonesPerVertex()); foreach (var w in m.GetAllBoneWeights()) W.Add(new BoneWeight1 { boneIndex = map[w.boneIndex], weight = w.weight });
                var sm = r.sharedMaterials;
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    var idx = m.GetIndices(s); var to = Sub(sm.Length > 0 ? sm[Mathf.Min(s, sm.Length - 1)] : null);
                    for (int i = 0; i + 2 < idx.Length; i += 3) { to.Add(off + idx[i]); to.Add(off + idx[i + (flip ? 2 : 1)]); to.Add(off + idx[i + (flip ? 1 : 2)]); }
                }
                if (r != main)
                {
                    var A = (main.rootBone != null ? main.rootBone : main.transform).worldToLocalMatrix * (r.rootBone != null ? r.rootBone : r.transform).localToWorldMatrix; var lb = r.localBounds;
                    for (int i = 0; i < 8; i++) box.Encapsulate(A.MultiplyPoint3x4(lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                }
                if (mouth != null && mouth.Body == r && head != null && at.TryGetValue(head, out var hb))
                {
                    int e0 = V.Count; var tn = new Vector3[mouth.V.Length];
                    for (int i = 0; i < mouth.Tri.Length; i += 3)                                    // tangens UV-dən (diş normalları üçün)
                    {
                        int a = mouth.Tri[i], b = mouth.Tri[i + 1], c = mouth.Tri[i + 2]; Vector2 d1 = mouth.Uv[b] - mouth.Uv[a], d2 = mouth.Uv[c] - mouth.Uv[a]; float det = d1.x * d2.y - d2.x * d1.y; if (Mathf.Abs(det) < 1e-12f) continue;
                        var x = ((mouth.V[b] - mouth.V[a]) * d2.y - (mouth.V[c] - mouth.V[a]) * d1.y) / det; tn[a] += x; tn[b] += x; tn[c] += x;
                    }
                    for (int i = 0; i < mouth.V.Length; i++)
                    {
                        var n1 = M.MultiplyVector(mouth.N[i]).normalized; var t1 = M.MultiplyVector(tn[i]); t1 = (t1 - n1 * Vector3.Dot(n1, t1)).normalized;
                        V.Add(M.MultiplyPoint3x4(mouth.V[i])); N.Add(n1); T.Add(new Vector4(t1.x, t1.y, t1.z, -1f)); U.Add(mouth.Uv[i]); per.Add(1); W.Add(new BoneWeight1 { boneIndex = hb, weight = 1f });
                    }
                    var to = Sub(sm.Length > 0 ? sm[0] : null);
                    for (int i = 0; i < mouth.Tri.Length; i += 3) { to.Add(e0 + mouth.Tri[i]); to.Add(e0 + mouth.Tri[i + (flip ? 2 : 1)]); to.Add(e0 + mouth.Tri[i + (flip ? 1 : 2)]); }
                }
            }
            var o = new Mesh { name = "Zombie_" + key, indexFormat = V.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            o.SetVertices(V); o.SetNormals(N); o.SetTangents(T); o.SetUVs(0, U);
            var p2 = new NativeArray<byte>(per.ToArray(), Allocator.Temp); var w2 = new NativeArray<BoneWeight1>(W.ToArray(), Allocator.Temp); o.SetBoneWeights(p2, w2); p2.Dispose(); w2.Dispose();
            o.bindposes = bind.ToArray(); o.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) o.SetTriangles(subs[s], s, false);
            o.RecalculateBounds(); o.UploadMeshData(false); MeshUtility.Optimize(o);
            string info = $"[BQ-IMPORT] Zombi meshi {key}: {rs.Length} hissə -> 1, {subs.Count} material, {subs.Sum(s => s.Count) / 3} üçbucaq, {V.Count} təpə, {bones.Count} sümük";
            foreach (var r in rs)
            {
                var m = r.sharedMesh; bool alone = r != main && r.transform.childCount == 0 && !at.ContainsKey(r.transform);
                if (alone) UnityEngine.Object.DestroyImmediate(r.gameObject); else if (r != main) UnityEngine.Object.DestroyImmediate(r);
                if (!AssetDatabase.Contains(m)) UnityEngine.Object.DestroyImmediate(m);
            }
            main.sharedMesh = Save(o); main.bones = bones.ToArray(); main.sharedMaterials = mats.ToArray(); main.localBounds = box;
            Debug.Log(info);
        }

        /// <summary>Üçbucaq sayı həddən çox olan skinned meshləri sadələşdirir (hədd bütün modelin cəminədir). Nəticə yaddaşdadır, Merge yazır.</summary>
        static void Limit(GameObject root, string key, int maxTris)
        {
            var rs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMesh != null).ToArray();
            int total = rs.Sum(r => Tris(r.sharedMesh)); if (total <= maxTris) return;
            foreach (var r in rs)
            {
                var src = r.sharedMesh; int goal = Mathf.Max(500, (int)((long)Tris(src) * maxTris / total));
                if (Tris(src) <= goal * 1.3f) continue;                     // yaxa, qalstuk kimi kiçik hissələr: yarıya endiriləndə cırılırdı
                var tmp = UnityEngine.Object.Instantiate(src); tmp.name = src.name;
                try
                {
                    MeshLodUtility.GenerateMeshLods(tmp, 5);
                    int lod = 0, had = Tris(src); List<int[]> subs = null;
                    for (int l = 1; l < tmp.lodCount; l++)
                    {
                        var next = Enumerable.Range(0, tmp.subMeshCount).Select(s => tmp.GetIndices(s, l, true)).ToList(); int n3 = next.Sum(s => s.Length) / 3;
                        if (lod > 0 && had <= goal * 1.25f && n3 < goal * 0.65f) break;             // hədd iki səviyyənin arasındadır: yaxın olan qalır, üz yarıya enməsin
                        subs = next; lod = l; had = n3;
                        if (had <= goal * 1.15f) break;
                    }
                    if (lod == 0 || subs.Any(s => s.Length == 0)) { Debug.LogWarning($"[BQ-IMPORT] {key}/{src.name}: sadələşmədi (LOD {tmp.lodCount})"); continue; }
                    var n = Compact(src, subs, $"{key}_{src.name}");
                    Debug.Log($"[BQ-IMPORT] Sadələşdi {key}/{src.name}: üçbucaq {Tris(src)} -> {Tris(n)}, təpə {src.vertexCount} -> {n.vertexCount} (LOD{lod})");
                    r.sharedMesh = n; if (!AssetDatabase.Contains(src)) UnityEngine.Object.DestroyImmediate(src);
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
