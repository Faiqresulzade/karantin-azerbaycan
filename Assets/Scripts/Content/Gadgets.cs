// Karantin Azərbaycan - quraşdırılan avadanlıq (BO2 buildables): qalxan, turbin, avtomat turel, zombi atan platforma.
// Hər biri 3 hissədən dəzgahda yığılır; hissələri kim tapsa komandanındır, yığılandan sonra dəzgahdan pulsuz götürülür.
using UnityEngine;

namespace BakuQuarantine.Core
{
    public enum Gadget : byte { None, Shield, Turbine, Turret, Launcher }

    public static class Gadgets
    {
        public const int Count = 4, PartsPer = 3;
        static readonly string[] Icons = { "", "shield", "turbine", "turret", "spring" };

        public static string Name(Gadget g) => g == Gadget.None ? "" : Loc.Get("gd" + (int)g);
        public static string PartName(Gadget g, int i) => Loc.Get("gd" + (int)g + "_p" + i);
        public static string Icon(Gadget g) => Icons[Mathf.Clamp((int)g, 0, Count)];
        public static int PartBit(Gadget g, int i) => 1 << (((int)g - 1) * PartsPer + i);
        public static int AllParts(Gadget g) => ((1 << PartsPer) - 1) << (((int)g - 1) * PartsPer);
        public static int PartsOwned(int mask, Gadget g) { int n = 0; for (int i = 0; i < PartsPer; i++) if ((mask & PartBit(g, i)) != 0) n++; return n; }

        // ================================================================ görünüş (primitivlərdən, işləmə vaxtı qurulur)
        static Material _steel, _dark, _rust, _glow, _glass;
        static Material Mat(ref Material m, string src, Color c, float smooth, float metal, Color? emis = null)
        {
            if (m != null) return m;
            var b = Resources.Load<Material>("FX/" + src);
            if (b == null) return null;
            m = new Material(b); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            if (emis.HasValue) m.SetColor("_EmissionColor", emis.Value);
            return m;
        }

        static Transform P(Transform parent, PrimitiveType t, Vector3 pos, Vector3 scale, Material m, Quaternion? rot = null, string name = "P")
        {
            var go = GameObject.CreatePrimitive(t);
            var col = go.GetComponent<Collider>();
            if (Application.isPlaying) Object.Destroy(col); else Object.DestroyImmediate(col);          // CI kadrları redaktorda çəkilir
            go.name = name; go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale; go.transform.localRotation = rot ?? Quaternion.identity;
            if (m) go.GetComponent<Renderer>().sharedMaterial = m;
            return go.transform;
        }

        static void Mats()
        {
            Mat(ref _steel, "M_Base", new Color(0.36f, 0.38f, 0.38f), 0.5f, 0.8f);
            Mat(ref _dark, "M_Base", new Color(0.12f, 0.12f, 0.13f), 0.35f, 0.4f);
            Mat(ref _rust, "M_Base", new Color(0.42f, 0.24f, 0.13f), 0.25f, 0.4f);
            Mat(ref _glow, "M_Emissive", new Color(0.5f, 1f, 0.6f), 0.5f, 0f, new Color(0.3f, 1f, 0.4f) * 2.5f);
            Mat(ref _glass, "M_Base", new Color(0.45f, 0.6f, 0.65f), 0.9f, 0.1f);
        }

        /// <summary>Avadanlığın modeli. Hərəkətli hissələrin adları: "Spin" (turbin pəri), "Head" (turel başı), "Plate" (platforma).</summary>
        public static Transform Build(Gadget g, Transform parent)
        {
            Mats();
            var root = new GameObject("Gadget_" + g).transform; root.gameObject.layer = parent.gameObject.layer; root.SetParent(parent, false);
            switch (g)
            {
                case Gadget.Shield:                                          // mərkəzi (0,0,0), hündürlük ~1.1 m, üzü +Z
                    P(root, PrimitiveType.Cube, Vector3.zero, new Vector3(0.62f, 1.08f, 0.04f), _rust);
                    P(root, PrimitiveType.Cube, new Vector3(0, 0.3f, 0.012f), new Vector3(0.46f, 0.22f, 0.04f), _glass);
                    P(root, PrimitiveType.Cube, new Vector3(0, -0.12f, 0.025f), new Vector3(0.66f, 0.07f, 0.04f), _steel);
                    P(root, PrimitiveType.Cube, new Vector3(0, 0.52f, 0.02f), new Vector3(0.66f, 0.06f, 0.05f), _steel);
                    P(root, PrimitiveType.Cube, new Vector3(0, -0.52f, 0.02f), new Vector3(0.66f, 0.06f, 0.05f), _steel);
                    for (int i = -1; i <= 1; i += 2) P(root, PrimitiveType.Cube, new Vector3(0.31f * i, 0, 0.02f), new Vector3(0.05f, 1.08f, 0.05f), _steel);
                    break;
                case Gadget.Turbine:
                    P(root, PrimitiveType.Cube, new Vector3(0, 0.05f, 0), new Vector3(0.6f, 0.08f, 0.6f), _dark);
                    P(root, PrimitiveType.Cylinder, new Vector3(0, 0.5f, 0), new Vector3(0.08f, 0.45f, 0.08f), _steel);
                    P(root, PrimitiveType.Cube, new Vector3(0, 0.95f, -0.12f), new Vector3(0.22f, 0.22f, 0.36f), _rust);
                    P(root, PrimitiveType.Cube, new Vector3(0, 1.0f, -0.42f), new Vector3(0.03f, 0.3f, 0.26f), _steel);
                    P(root, PrimitiveType.Sphere, new Vector3(0.16f, 0.95f, -0.1f), Vector3.one * 0.07f, _glow, null, "Lamp");
                    var spin = new GameObject("Spin").transform; spin.gameObject.layer = root.gameObject.layer; spin.SetParent(root, false); spin.localPosition = new Vector3(0, 0.95f, 0.1f);
                    P(spin, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.12f, _dark);
                    for (int i = 0; i < 4; i++)
                    {
                        var q = Quaternion.Euler(0, 0, i * 90f);
                        P(spin, PrimitiveType.Cube, q * new Vector3(0, 0.22f, 0), new Vector3(0.11f, 0.38f, 0.015f), _steel, q * Quaternion.Euler(0, 22f, 0));
                    }
                    break;
                case Gadget.Turret:
                    for (int i = 0; i < 3; i++)
                    {
                        var q = Quaternion.Euler(0, i * 120f, 0);
                        P(root, PrimitiveType.Cylinder, q * new Vector3(0, 0.32f, 0.2f), new Vector3(0.05f, 0.36f, 0.05f), _dark, q * Quaternion.Euler(-30f, 0, 0));
                    }
                    var head = new GameObject("Head").transform; head.gameObject.layer = root.gameObject.layer; head.SetParent(root, false); head.localPosition = new Vector3(0, 0.75f, 0);
                    P(head, PrimitiveType.Cube, new Vector3(0, 0.02f, -0.02f), new Vector3(0.2f, 0.2f, 0.42f), _rust);
                    P(head, PrimitiveType.Cylinder, new Vector3(0, 0.04f, 0.42f), new Vector3(0.05f, 0.26f, 0.05f), _dark, Quaternion.Euler(90f, 0, 0));
                    P(head, PrimitiveType.Cube, new Vector3(-0.17f, -0.04f, -0.02f), new Vector3(0.14f, 0.18f, 0.2f), _steel);
                    P(head, PrimitiveType.Sphere, new Vector3(0, 0.16f, 0.05f), Vector3.one * 0.06f, _glow, null, "Lamp");
                    break;
                case Gadget.Launcher:
                    P(root, PrimitiveType.Cube, new Vector3(0, 0.04f, 0), new Vector3(1.2f, 0.07f, 1.2f), _dark);
                    var plate = new GameObject("Plate").transform; plate.gameObject.layer = root.gameObject.layer; plate.SetParent(root, false); plate.localPosition = new Vector3(0, 0.1f, 0);
                    P(plate, PrimitiveType.Cube, Vector3.zero, new Vector3(1.05f, 0.05f, 1.05f), _steel);
                    for (int i = -1; i <= 1; i++) P(plate, PrimitiveType.Cube, new Vector3(0.33f * i, 0.028f, 0), new Vector3(0.08f, 0.01f, 0.95f), _rust);
                    P(root, PrimitiveType.Cylinder, new Vector3(0.68f, 0.18f, 0.3f), new Vector3(0.18f, 0.18f, 0.18f), _rust);
                    P(root, PrimitiveType.Sphere, new Vector3(0.68f, 0.4f, 0.3f), Vector3.one * 0.08f, _glow, null, "Lamp");
                    break;
            }
            return root;
        }

        static Material _wood, _edge;
        /// <summary>Təbərzin: ağac sap (+Y), iki aypara tiyə (±X), üstündə kiçik nizə. Hündürlüyü ~0.75 m, mərkəzi başlığa yaxın.</summary>
        public static Transform BuildAxe(Transform parent)
        {
            Mats();
            Mat(ref _wood, "M_Base", new Color(0.3f, 0.17f, 0.08f), 0.3f, 0f);
            Mat(ref _edge, "M_Emissive", new Color(0.7f, 0.9f, 1f), 0.7f, 0.3f, new Color(0.35f, 0.65f, 1f) * 2.2f);
            var root = new GameObject("Tabarzin").transform; root.gameObject.layer = parent.gameObject.layer; root.SetParent(parent, false);
            P(root, PrimitiveType.Cylinder, new Vector3(0, -0.2f, 0), new Vector3(0.035f, 0.36f, 0.035f), _wood);
            P(root, PrimitiveType.Cylinder, new Vector3(0, -0.5f, 0), new Vector3(0.05f, 0.03f, 0.05f), _steel);
            P(root, PrimitiveType.Cylinder, new Vector3(0, 0.14f, 0), new Vector3(0.055f, 0.07f, 0.055f), _steel);
            P(root, PrimitiveType.Cube, new Vector3(0, 0.26f, 0), new Vector3(0.022f, 0.12f, 0.022f), _steel, Quaternion.Euler(0, 45f, 0));
            for (int s = -1; s <= 1; s += 2)
            {
                P(root, PrimitiveType.Cube, new Vector3(0.09f * s, 0.14f, 0), new Vector3(0.13f, 0.08f, 0.018f), _steel);
                // aypara tiyə: üç maili lövhə, kənarında parlaq xətt
                for (int k = -1; k <= 1; k++)
                {
                    var q = Quaternion.Euler(0, 0, -24f * k * s);
                    P(root, PrimitiveType.Cube, new Vector3((0.165f - 0.02f * Mathf.Abs(k)) * s, 0.14f + 0.09f * k, 0), new Vector3(0.05f, 0.105f, 0.014f), _steel, q);
                    P(root, PrimitiveType.Cube, new Vector3((0.193f - 0.028f * Mathf.Abs(k)) * s, 0.14f + 0.095f * k, 0), new Vector3(0.012f, 0.108f, 0.01f), _edge, q);
                }
            }
            return root;
        }

        /// <summary>Zaman Bombası: ayaqlı saat - gövdə, parlaq siferblat, fırlanan əqrəb ("Hand").</summary>
        public static Transform BuildTimeBomb(Transform parent)
        {
            Mats();
            var root = new GameObject("TimeBomb").transform; root.gameObject.layer = parent.gameObject.layer; root.SetParent(parent, false);
            P(root, PrimitiveType.Cylinder, new Vector3(0, 0.05f, 0), new Vector3(0.34f, 0.05f, 0.34f), _dark);
            P(root, PrimitiveType.Cylinder, new Vector3(0, 0.3f, 0), new Vector3(0.36f, 0.06f, 0.36f), _rust, Quaternion.Euler(90f, 0, 0));
            P(root, PrimitiveType.Cylinder, new Vector3(0, 0.3f, 0.055f), new Vector3(0.3f, 0.012f, 0.3f), _glow, Quaternion.Euler(90f, 0, 0), "Lamp");
            for (int i = 0; i < 2; i++) P(root, PrimitiveType.Cylinder, new Vector3(-0.12f + 0.24f * i, 0.5f, 0), new Vector3(0.09f, 0.03f, 0.09f), _steel, Quaternion.Euler(0, 0, i == 0 ? 25f : -25f));
            var hand = new GameObject("Hand").transform; hand.gameObject.layer = root.gameObject.layer; hand.SetParent(root, false); hand.localPosition = new Vector3(0, 0.3f, 0.075f);
            P(hand, PrimitiveType.Cube, new Vector3(0, 0.055f, 0), new Vector3(0.014f, 0.12f, 0.008f), _dark);
            return root;
        }

        /// <summary>Yerdəki hissə (kiçik, tanınan formalar).</summary>
        public static Transform BuildPart(Gadget g, int i, Transform parent)
        {
            Mats();
            var root = new GameObject("Part").transform; root.gameObject.layer = parent.gameObject.layer; root.SetParent(parent, false);
            switch (((int)g - 1) * PartsPer + i)
            {
                case 0: P(root, PrimitiveType.Cube, new Vector3(0, 0.5f, 0), new Vector3(0.6f, 0.95f, 0.05f), _rust, Quaternion.Euler(-14f, 0, 0)); break;
                case 1: P(root, PrimitiveType.Cube, new Vector3(0, 0.35f, 0), new Vector3(0.5f, 0.06f, 0.06f), _steel); P(root, PrimitiveType.Cube, new Vector3(0, 0.62f, 0), new Vector3(0.5f, 0.06f, 0.06f), _steel);
                        P(root, PrimitiveType.Cube, new Vector3(-0.22f, 0.48f, 0), new Vector3(0.06f, 0.85f, 0.06f), _steel); P(root, PrimitiveType.Cube, new Vector3(0.22f, 0.48f, 0), new Vector3(0.06f, 0.85f, 0.06f), _steel); break;
                case 2: P(root, PrimitiveType.Cube, new Vector3(0, 0.25f, 0), new Vector3(0.5f, 0.4f, 0.03f), _glass, Quaternion.Euler(-18f, 0, 0)); break;
                case 3: for (int k = 0; k < 4; k++) { var q = Quaternion.Euler(0, 0, k * 90f + 20f); P(root, PrimitiveType.Cube, new Vector3(0, 0.36f, 0) + q * new Vector3(0, 0.18f, 0), new Vector3(0.1f, 0.34f, 0.02f), _steel, q); } break;
                case 4: P(root, PrimitiveType.Cylinder, new Vector3(0, 0.2f, 0), new Vector3(0.34f, 0.2f, 0.34f), _rust, Quaternion.Euler(90f, 0, 0)); P(root, PrimitiveType.Cube, new Vector3(0, 0.42f, 0), new Vector3(0.16f, 0.1f, 0.2f), _dark); break;
                case 5: P(root, PrimitiveType.Cylinder, new Vector3(0, 0.55f, 0), new Vector3(0.09f, 0.55f, 0.09f), _steel, Quaternion.Euler(-12f, 0, 0)); P(root, PrimitiveType.Cube, new Vector3(0, 0.04f, 0), new Vector3(0.4f, 0.07f, 0.4f), _dark); break;
                case 6: P(root, PrimitiveType.Cube, new Vector3(0, 0.18f, 0), new Vector3(0.12f, 0.16f, 0.5f), _dark, Quaternion.Euler(0, 40f, 0)); P(root, PrimitiveType.Cylinder, new Vector3(0.26f, 0.2f, 0.3f), new Vector3(0.05f, 0.2f, 0.05f), _dark, Quaternion.Euler(90f, 40f, 0)); break;
                case 7: P(root, PrimitiveType.Cube, new Vector3(0, 0.16f, 0), new Vector3(0.42f, 0.3f, 0.24f), _steel); P(root, PrimitiveType.Cube, new Vector3(0, 0.33f, 0), new Vector3(0.3f, 0.05f, 0.14f), _rust); break;
                case 8: P(root, PrimitiveType.Cube, new Vector3(0, 0.2f, 0), new Vector3(0.5f, 0.24f, 0.4f), _rust); P(root, PrimitiveType.Cylinder, new Vector3(0, 0.38f, 0), new Vector3(0.24f, 0.07f, 0.24f), _dark); break;
                case 9: for (int k = 0; k < 6; k++) P(root, PrimitiveType.Cylinder, new Vector3(0, 0.06f + k * 0.08f, 0), new Vector3(0.3f, 0.02f, 0.3f), _steel, Quaternion.Euler(k % 2 == 0 ? 8f : -8f, 0, 0)); break;
                case 10: P(root, PrimitiveType.Capsule, new Vector3(0, 0.4f, 0), new Vector3(0.24f, 0.38f, 0.24f), _rust); P(root, PrimitiveType.Cylinder, new Vector3(0, 0.82f, 0), new Vector3(0.08f, 0.05f, 0.08f), _steel); break;
                default: P(root, PrimitiveType.Cube, new Vector3(0, 0.42f, 0), new Vector3(0.85f, 0.8f, 0.05f), _steel, Quaternion.Euler(-14f, 0, 0)); break;
            }
            P(root, PrimitiveType.Sphere, new Vector3(0, 1.15f, 0), Vector3.one * 0.07f, _glow, null, "Mark");
            return root;
        }
    }
}
