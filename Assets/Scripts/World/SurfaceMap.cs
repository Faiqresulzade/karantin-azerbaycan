// Karantin Azərbaycan - güllə nəyə dəydi: daş, yer, metal, taxta, şüşə, qum, yumşaq (parça, təkər, bitki). Fizika materialı yoxdur və əşyaların
// kolliziyası bir meshdə birləşib (COL_Props), ona görə xəritə açılanda əşyaların qutuları adlarına görə siyahıya alınır və zərbə nöqtəsi
// onların içində axtarılır; ayrıca kollayderi olan obyektin (avtomobil, generator, maşın) cavabı kollayderə görə yadda qalır. Atəşdə ayrılma yoxdur.
using System;
using System.Collections.Generic;
using BakuQuarantine.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BakuQuarantine.World
{
    public enum Surface : byte { Stone, Ground, Metal, Wood, Glass, Sand, Soft }

    public static class SurfaceMap
    {
        struct Box { public Bounds B; public Surface S; public float Vol; }
        static Box[] _box = new Box[0]; static int _scene = int.MinValue;
        static readonly Dictionary<Collider, int> _byCol = new Dictionary<Collider, int>();       // -1: birləşmiş kolliziya, yerinə görə
        public static int Count => _box.Length;

        // sıra vacibdir: birinci uyğun gələn söz qazanır ("wooden_barrel" metal çəllək deyil, "cardboard_box" taxta deyil)
        static readonly (string word, Surface s)[] Words =
        {
            ("wood", Surface.Wood), ("shutter", Surface.Metal), ("powerbox", Surface.Metal), ("bush", Surface.Soft), ("cardboard", Surface.Soft), ("trashbag", Surface.Soft), ("tyre", Surface.Soft), ("tire", Surface.Soft), ("suitcase", Surface.Soft), ("plant_", Surface.Soft), ("plastic", Surface.Soft),
            ("carpet", Surface.Soft), ("mattress", Surface.Soft), ("cloth", Surface.Soft), ("covered_car", Surface.Metal), ("sack", Surface.Sand), ("sandbag", Surface.Sand), ("cement_bag", Surface.Sand),
            ("barrier", Surface.Stone), ("_pot", Surface.Stone), ("rock", Surface.Stone), ("lion", Surface.Stone), ("television", Surface.Glass), ("glass", Surface.Glass),
            ("bench", Surface.Wood), ("door", Surface.Wood), ("crate", Surface.Wood), ("shelf", Surface.Wood), ("trunk", Surface.Wood), ("_table", Surface.Wood), ("pallet", Surface.Wood), ("sush_", Surface.Wood), ("box", Surface.Wood), ("pine", Surface.Wood), ("olive", Surface.Wood), ("cypress", Surface.Wood),
            ("barrel", Surface.Metal), ("car", Surface.Metal), ("btr", Surface.Metal), ("bus", Surface.Metal), ("truck", Surface.Metal), ("vehicle", Surface.Metal), ("aircon", Surface.Metal), ("gate", Surface.Metal), ("jerrycan", Surface.Metal), ("_can", Surface.Metal),
            ("bed_frame", Surface.Metal), ("gaz24", Surface.Metal), ("sedan", Surface.Metal), ("ambulance", Surface.Metal), ("sprinter", Surface.Metal), ("rim", Surface.Metal), ("lpg", Surface.Metal), ("tank", Surface.Metal), ("lamp", Surface.Metal), ("light", Surface.Metal), ("sconce", Surface.Metal), ("manhole", Surface.Metal), ("hydrant", Surface.Metal),
            ("wheelchair", Surface.Metal), ("camera", Surface.Metal), ("_fan", Surface.Metal), ("generator", Surface.Metal), ("metal", Surface.Metal), ("wagon", Surface.Metal), ("train", Surface.Metal), ("turnstile", Surface.Metal), ("balc_", Surface.Metal),
            ("perk", Surface.Metal), ("machine", Surface.Metal), ("forge", Surface.Metal), ("locker", Surface.Metal), ("trap", Surface.Metal), ("board", Surface.Wood), ("barricade", Surface.Wood),
        };

        static bool ByName(string n, out Surface s)
        {
            for (int i = 0; i < Words.Length; i++) if (n.IndexOf(Words[i].word, StringComparison.OrdinalIgnoreCase) >= 0) { s = Words[i].s; return true; }
            s = Surface.Stone; return false;
        }

        /// <summary>Xəritənin əşyaları (yükləmə pərdəsi altında çağırılır). Qutusu böyük olan birləşmiş meshlər (evlər, bəzək qrupları) siyahıya düşmür.</summary>
        public static void Build()
        {
            _scene = SceneManager.GetActiveScene().handle; _byCol.Clear(); var l = new List<Box>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                string n = r.name; bool prop = n.StartsWith("Prop_", StringComparison.Ordinal);
                if (!prop && !n.StartsWith("Sush_", StringComparison.Ordinal) && !n.StartsWith("Balc_", StringComparison.Ordinal) && !n.StartsWith("Wagon_", StringComparison.Ordinal) && !n.StartsWith("Metro_Train", StringComparison.Ordinal) && !n.StartsWith("Turnstiles", StringComparison.Ordinal)) continue;
                if (!ByName(n, out var s)) continue;                                       // qalanı daşdır
                var b = r.bounds; if (prop && b.size.magnitude > 9f) continue;
                b.Expand(0.08f); l.Add(new Box { B = b, S = s, Vol = b.size.x * b.size.y * b.size.z });
            }
            _box = l.ToArray(); Debug.Log($"[BQ] Səth xəritəsi: {_box.Length} əşya");
        }

        public static Surface Of(Collider c, Vector3 p, Vector3 n)
        {
            if (_scene != SceneManager.GetActiveScene().handle) Build();
            var s = Surface.Stone;
            if (c != null)
            {
                if (!_byCol.TryGetValue(c, out int v)) _byCol[c] = v = Classify(c);
                s = v >= 0 ? (Surface)v : ByPlace(p);
            }
            return s == Surface.Stone && n.y > 0.7f ? Surface.Ground : s;
        }

        static int Classify(Collider c)
        {
            string n = c.name;
            if (n.StartsWith("COL_", StringComparison.Ordinal)) return -1;
            if (n.StartsWith("Ground_", StringComparison.Ordinal)) return (int)Surface.Stone;
            if (c.gameObject.layer == Layers.Barricade) return (int)Surface.Wood;
            var t = c.transform; for (int i = 0; i < 4 && t != null; i++, t = t.parent) if (ByName(t.name, out var s)) return (int)s;
            var r = c.GetComponentInChildren<Renderer>(); if (r != null && r.sharedMaterial != null && ByName(r.sharedMaterial.name, out var m)) return (int)m;
            return (int)Surface.Stone;
        }

        /// <summary>Nöqtəni əhatə edən ən kiçik əşya.</summary>
        static Surface ByPlace(Vector3 p)
        {
            var s = Surface.Stone; float best = float.MaxValue;
            for (int i = 0; i < _box.Length; i++) if (_box[i].Vol < best && _box[i].B.Contains(p)) { best = _box[i].Vol; s = _box[i].S; }
            return s;
        }
    }
}
