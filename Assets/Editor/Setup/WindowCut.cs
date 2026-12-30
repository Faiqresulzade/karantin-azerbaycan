// Karantin Azərbaycan - zombi pəncərələrinin kolliziyası.
// Blender-dən gələn COL_World divarı bütöv qutudur: görünüşdə açıqlıq var idi, güllə isə görünməz divara dəyirdi və pəncərədəki zombini
// öldürmək olmurdu (Faig, 2026-12-30). Burada hər I_Win_* yerində divar kolliziyası kəsilir, arxasına qaranlıq otağın divarları qoyulur.
// Oyunçu içəri girməsin deyə açıqlıqda IgnoreRaycast qatında qutu var: güllə, nişan və partlayış yoxlamaları onu görmür.
using System.Collections.Generic;
using System.IO;
using BakuQuarantine.Core;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;

namespace BakuQuarantine.EditorTools
{
    public static class WindowCut
    {
        // açıqlığın ölçüsü tools/blender/town ilə eynidir: ITEM_W["zw"] = 1.3, facade(): v = .3, h = 1.6; divar .5, otaq 1.6 (dark_box)
        const float HalfW = 0.65f, Y0 = 0.3f, Y1 = 1.9f, Out = 0.02f, Wall = 0.5f, Room = 1.6f;
        public const string BlockName = "WinBlock";

        /// <summary>COL_World meshindən pəncərə açıqlıqlarını kəsib yeni mesh kimi saxlayır.</summary>
        public static Mesh Cut(Mesh src, Matrix4x4 toWorld, List<(Vector3 pos, Quaternion rot)> wins, string name)
        {
            var sv = src.vertices; var st = src.triangles; var tris = new List<Vector3>(st.Length);
            foreach (int i in st) tris.Add(toWorld.MultiplyPoint3x4(sv[i]));
            int cut = 0;
            foreach (var (pos, rot) in wins)
            {
                var inv = Quaternion.Inverse(rot); var next = new List<Vector3>(tris.Count + 64); bool any = false;
                float room = Mathf.Min(Room, Depth(tris, inv, pos) - 0.04f);       // arxada o biri küçənin evi varsa otaq onun divarında bitir
                var lo = new Vector3(-HalfW, Y0, -Out - Wall - Mathf.Min(0.06f, room)); var hi = new Vector3(HalfW, Y1, 0.06f);
                for (int i = 0; i < tris.Count; i += 3)
                {
                    var poly = new List<Vector3> { inv * (tris[i] - pos), inv * (tris[i + 1] - pos), inv * (tris[i + 2] - pos) };
                    if (Outside(poly, lo, hi)) { next.Add(tris[i]); next.Add(tris[i + 1]); next.Add(tris[i + 2]); continue; }
                    // qabarıq çoxbucaqlıdan qutu çıxılır: hər müstəvinin bayır tərəfi saxlanır, içəri tərəfi növbəti müstəviyə gedir
                    for (int ax = 0; ax < 3 && poly.Count > 2; ax++)
                        foreach (bool low in new[] { true, false })
                        {
                            if (poly.Count < 3) break;
                            Split(poly, ax, low ? lo[ax] : hi[ax], low, out var keep, out poly);
                            Fan(next, keep, pos, rot);
                        }
                    any = true;                                                  // qalan parça açıqlığın içindədir - atılır
                }
                tris = next; if (any) cut++;
                // açıqlığın yan və üst tərəfləri, qaranlıq otağın divarları (döşəmə yoxdur ki, orada gəzilən yer yaranmasın)
                float b = -Out - Wall, r = b - room, w = HalfW + 0.4f, y0 = Y0 - 0.6f, y1 = Y1 + 0.4f;
                Quad(tris, pos, rot, Vector3.right, new Vector3(-HalfW, Y0, -Out), new Vector3(-HalfW, Y0, b), new Vector3(-HalfW, Y1, b), new Vector3(-HalfW, Y1, -Out));
                Quad(tris, pos, rot, Vector3.left, new Vector3(HalfW, Y0, -Out), new Vector3(HalfW, Y0, b), new Vector3(HalfW, Y1, b), new Vector3(HalfW, Y1, -Out));
                Quad(tris, pos, rot, Vector3.down, new Vector3(-HalfW, Y1, -Out), new Vector3(HalfW, Y1, -Out), new Vector3(HalfW, Y1, b), new Vector3(-HalfW, Y1, b));
                Quad(tris, pos, rot, Vector3.forward, new Vector3(-w, y0, r), new Vector3(w, y0, r), new Vector3(w, y1, r), new Vector3(-w, y1, r));
                Quad(tris, pos, rot, Vector3.right, new Vector3(-w, y0, b), new Vector3(-w, y0, r), new Vector3(-w, y1, r), new Vector3(-w, y1, b));
                Quad(tris, pos, rot, Vector3.left, new Vector3(w, y0, b), new Vector3(w, y0, r), new Vector3(w, y1, r), new Vector3(w, y1, b));
            }
            var toLocal = toWorld.inverse; var v = new Vector3[tris.Count]; var t = new int[tris.Count];
            for (int i = 0; i < v.Length; i++) { v[i] = toLocal.MultiplyPoint3x4(tris[i]); t[i] = i; }
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = v, triangles = t }; m.RecalculateBounds(); MeshUtility.Optimize(m);
            Directory.CreateDirectory("Assets/Generated/Meshes"); string p = $"Assets/Generated/Meshes/{name}.asset"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(m, p);
            Debug.Log($"[BQ] Pəncərə açıqlığı: {cut}/{wins.Count} divar kəsildi, kolliziya {st.Length / 3} -> {t.Length / 3} üçbucaq");
            if (cut < wins.Count) Debug.LogError("[BQ] Bəzi pəncərələrin divarı tapılmadı - ordakı zombini öldürmək olmayacaq");
            return m;
        }

        /// <summary>Oyunçunun pəncərədən içəri girməsinə mane olan qutu.</summary>
        public static void Block(Transform parent, Vector3 pos, Quaternion rot)
        {
            var g = new GameObject(BlockName) { layer = Layers.IgnoreRaycast }; g.transform.SetParent(parent, false); g.transform.SetPositionAndRotation(pos, rot);
            var c = g.AddComponent<BoxCollider>(); c.center = new Vector3(0f, (Y0 + Y1) * 0.5f, -Out - Wall * 0.5f); c.size = new Vector3(HalfW * 2f, Y1 - Y0, Wall);
            g.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        }

        /// <summary>Pəncərə divarının arxasındakı boşluğun dərinliyi (növbəti divarın üzünədək).</summary>
        static float Depth(List<Vector3> tris, Quaternion inv, Vector3 pos)
        {
            float best = Room + 0.04f, z0 = -Out - Wall - 0.03f; var o = new Vector2(0.11f, 1.23f);
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 a = inv * (tris[i] - pos), b = inv * (tris[i + 1] - pos), c = inv * (tris[i + 2] - pos);
                if (Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < z0 - best || Mathf.Min(a.z, Mathf.Min(b.z, c.z)) > z0) continue;
                float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y); if (Mathf.Abs(d) < 1e-6f) continue;
                float u = ((b.y - c.y) * (o.x - c.x) + (c.x - b.x) * (o.y - c.y)) / d, v = ((c.y - a.y) * (o.x - c.x) + (a.x - c.x) * (o.y - c.y)) / d;
                if (u < 0f || v < 0f || u + v > 1f) continue;
                float z = u * a.z + v * b.z + (1f - u - v) * c.z; if (z < z0 && z0 - z < best) best = z0 - z;
            }
            return best + 0.03f;
        }

        static bool Outside(List<Vector3> p, Vector3 lo, Vector3 hi)
        {
            for (int a = 0; a < 3; a++)
            {
                bool below = true, above = true;
                foreach (var q in p) { if (q[a] > lo[a] + 1e-4f) below = false; if (q[a] < hi[a] - 1e-4f) above = false; }
                if (below || above) return true;
            }
            return false;
        }

        static void Split(List<Vector3> p, int ax, float d, bool low, out List<Vector3> keep, out List<Vector3> rest)
        {
            keep = new List<Vector3>(); rest = new List<Vector3>(); float s = low ? -1f : 1f;                // f > 0: qutudan bayır
            for (int i = 0; i < p.Count; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Count]; float fa = s * (a[ax] - d), fb = s * (b[ax] - d);
                if (fa >= 0f) keep.Add(a);
                if (fa <= 0f) rest.Add(a);
                if (fa * fb < 0f) { var q = Vector3.Lerp(a, b, fa / (fa - fb)); keep.Add(q); rest.Add(q); }
            }
        }

        static void Fan(List<Vector3> dst, List<Vector3> p, Vector3 pos, Quaternion rot)
        {
            for (int i = 1; i + 1 < p.Count; i++)
            {
                if (Vector3.Cross(p[i] - p[0], p[i + 1] - p[0]).sqrMagnitude < 1e-10f) continue;
                dst.Add(pos + rot * p[0]); dst.Add(pos + rot * p[i]); dst.Add(pos + rot * p[i + 1]);
            }
        }

        static void Quad(List<Vector3> dst, Vector3 pos, Quaternion rot, Vector3 face, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), face) < 0f) { var t = b; b = d; d = t; }
            Fan(dst, new List<Vector3> { a, b, c, d }, pos, rot);
        }
    }
}
