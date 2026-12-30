// Baku Quarantine - import olunan asset-lərin oyuna bağlanması (Asset Store, Mixamo və s.).
// Axın: faylları Assets/Imported/ altına qoy (unitypackage üçün tools/assets/unitypackage.py), Assets/Imported/bindings.json-a
// nə harada işlənəcəyini yaz, sonra: Menyu "Baku Quarantine/8. Asset-ləri bağla" və ya CI: -executeMethod BakuQuarantine.EditorImport.AssetPipeline.RunBatch
//  1) Built-in (Standard) materiallar URP/Lit-ə çevrilir
//  2) Mixamo FBX-ləri Humanoid kimi qurulur, hərəkət kliplərində loop yandırılır
//  3) bindings.json-a görə ArtLibrary konvensiyası ilə prefablar yaradılır:
//     Resources/Weapons/<key>/View|World, Resources/Characters/Zombies/zombie_N, Bosses/<key>, Players/<key>, Arms/<key>,
//     Resources/Audio/<yol>, Resources/UI/<yol> (Sprite). Zombi/oyunçu üçün Animator Controller kodla qurulur,
//     zombi sümüklərinə zərbə zonaları (HitBox) əlavə olunur.
// Bax docs/ASSETS.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BakuQuarantine.Core;
using BakuQuarantine.Zombies;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace BakuQuarantine.EditorImport
{
    public static class AssetPipeline
    {
        const string ImportRoot = "Assets/Imported";
        const string BindingsPath = "Assets/Imported/bindings.json";
        const string GenDir = "Assets/Generated";

        [Serializable] public class Vec { public float x, y, z; public Vector3 V => new Vector3(x, y, z); }
        [Serializable] public class WeaponBinding { public string key, view, world, muzzle; public float[] viewPos, viewRot, worldPos, worldRot; public float viewScale = 1f, worldScale = 1f; public float autoLen; }
        // walk2/walk3/run2: zombinin başqa yerişləri (hər bədən birini seçir, bax ZombieVisual.Body.cs); stumble, fall*, up*: büdrəmə, yıxılma, ayağa qalxma
        [Serializable] public class AnimSet { public string idle, walk, run, sprint, crawl, attack, death, tear, climb, rise, crouch, prone, downed, pistol, walk2, walk3, run2, stumble, fallFront, fallBack, upFront, upBack; }
        // skin: insan modelindən düzəldilmiş zombinin teksturaları və üzü (tools/zombies/make_zombies.py); hair: saçın rəng vuruğu; drop: atılan hissələr
        [Serializable] public class CharBinding { public string key, model, skin; public float scale = 1f; public float[] hair; public string[] drop; public AnimSet anims = new AnimSet(); }
        [Serializable] public class CopyBinding { public string from, to; }
        [Serializable]
        public class Bindings
        {
            public List<WeaponBinding> weapons = new List<WeaponBinding>();
            public List<CharBinding> zombies = new List<CharBinding>();
            public List<CharBinding> bosses = new List<CharBinding>();
            public List<CharBinding> players = new List<CharBinding>();
            public List<CharBinding> arms = new List<CharBinding>();
            public List<CopyBinding> audio = new List<CopyBinding>();
            public List<CopyBinding> icons = new List<CopyBinding>();
            public List<CopyBinding> prefabs = new List<CopyBinding>();
        }

        [MenuItem("Baku Quarantine/8. Asset-ləri bağla (Imported/bindings.json)", priority = 8)]
        public static void Run()
        {
            if (!AssetDatabase.IsValidFolder(ImportRoot)) { Debug.Log("[BQ-IMPORT] Assets/Imported yoxdur - heç nə edilmədi"); return; }
            int mats = ConvertMaterials();
            int mix = ConfigureHumanoids();
            RepairAvatars();
            FixCharacterTextures();
            ShareBodyTextures();
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            var b = LoadBindings();
            int made = 0;
            if (b != null)
            {
                FixChamferZoneMaterials();
                foreach (var w in b.weapons) made += BuildWeapon(w);
                made += BuildEquipment();
                ZombieTextures();
                for (int i = 0; i < b.zombies.Count; i++) made += BuildCharacter(b.zombies[i], $"Characters/Zombies/zombie_{i}", CharKind.Zombie);
                for (int i = b.zombies.Count; AssetDatabase.DeleteAsset($"Assets/Resources/Characters/Zombies/zombie_{i}.prefab"); i++) { }      // siyahı qısalıbsa köhnəsi yığıma düşməsin
                foreach (var c in b.bosses) made += BuildCharacter(c, $"Characters/Bosses/{c.key}", CharKind.Zombie);
                foreach (var c in b.players) made += BuildCharacter(c, $"Characters/Players/{c.key}", CharKind.Player);
                foreach (var c in b.arms) made += BuildCharacter(c, $"Characters/Arms/{c.key}", CharKind.Arms);
                foreach (var a in b.audio) made += CopyInto(a, "Audio");
                foreach (var i in b.icons) made += CopyIcon(i);
                foreach (var p in b.prefabs) made += CopyInto(p, "");
            }
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log($"[BQ-IMPORT] Material URP: {mats}, Humanoid: {mix}, yaradılan/bağlanan: {made}");
        }

        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static Bindings LoadBindings()
        {
            if (!File.Exists(BindingsPath)) { Debug.Log("[BQ-IMPORT] bindings.json yoxdur"); return null; }
            try { return JsonUtility.FromJson<Bindings>(File.ReadAllText(BindingsPath)); }
            catch (Exception e) { Debug.LogError("[BQ-IMPORT] bindings.json oxunmadı: " + e.Message); return null; }
        }

        // ================================================================ 1) materiallar -> URP/Lit
        static int ConvertMaterials()
        {
            var urp = Shader.Find("Universal Render Pipeline/Lit");
            if (urp == null) return 0;
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { ImportRoot }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || m.shader == null) continue;
                string sn = m.shader.name;
                bool builtin = sn == "Standard" || sn == "Standard (Specular setup)" || sn.StartsWith("Legacy Shaders/") || sn.StartsWith("Mobile/") || sn == "Hidden/InternalErrorShader";
                if (!builtin) continue;
                var main = Tex(m, "_MainTex"); var col = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                var bump = Tex(m, "_BumpMap"); var metal = Tex(m, "_MetallicGlossMap"); var occ = Tex(m, "_OcclusionMap");
                var emis = Tex(m, "_EmissionMap"); var emisCol = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
                float gloss = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.4f;
                float metallic = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
                float cutoff = m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff") : 0.5f;
                bool cut = m.IsKeywordEnabled("_ALPHATEST_ON") || sn.Contains("Cutout");
                bool transparent = m.IsKeywordEnabled("_ALPHABLEND_ON") || sn.Contains("Transparent");
                m.shader = urp;
                if (main) m.SetTexture("_BaseMap", main);
                m.SetColor("_BaseColor", col);
                if (bump) { m.SetTexture("_BumpMap", bump); m.EnableKeyword("_NORMALMAP"); }
                if (metal) { m.SetTexture("_MetallicGlossMap", metal); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
                if (occ) m.SetTexture("_OcclusionMap", occ);
                if (emis || emisCol.maxColorComponent > 0.01f)
                {
                    if (emis) m.SetTexture("_EmissionMap", emis);
                    m.SetColor("_EmissionColor", emisCol); m.EnableKeyword("_EMISSION");
                }
                m.SetFloat("_Smoothness", gloss); m.SetFloat("_Metallic", metallic);
                if (cut) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", cutoff); m.EnableKeyword("_ALPHATEST_ON"); }
                if (transparent) { m.SetFloat("_Surface", 1f); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); }
                EditorUtility.SetDirty(m);
                n++;
            }
            return n;
        }

        static Texture Tex(Material m, string prop) => m.HasProperty(prop) ? m.GetTexture(prop) : null;

        // ================================================================ 2) Humanoid (Mixamo)
        static int ConfigureHumanoids()
        {
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ImportRoot }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                bool mixamo = path.Contains("/Mixamo/") || path.Contains("@");
                if (!mixamo) continue;
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (mi == null) continue;
                bool changed = false;
                if (mi.animationType != ModelImporterAnimationType.Human) { mi.animationType = ModelImporterAnimationType.Human; mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; changed = true; }
                var clips = mi.defaultClipAnimations;
                if (clips != null && clips.Length > 0)
                {
                    string lower = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                    bool loop = new[] { "walk", "run", "sprint", "crawl", "idle", "tear", "jog", "laying", "prone", "moaning" }.Any(lower.Contains);
                    foreach (var c in clips) { c.loopTime = loop; c.lockRootRotation = true; c.lockRootHeightY = true; c.lockRootPositionXZ = false; /* Mixamo paketləri In Place deyil: XZ pozaya bişirilsə model dövr ərzində sürüşüb geri sıçrayır; applyRootMotion=false ilə yerində qalır */ c.keepOriginalOrientation = true; c.keepOriginalPositionY = true; }
                    mi.clipAnimations = clips; changed = true;
                }
                if (changed) { mi.SaveAndReimport(); n++; }
            }
            return n;
        }

        // Unity-nin avtomatik xəritələməsi bəzi Mixamo personajlarında alınmır (2026-12-04: Prisoner; onun sağ əlində barmaq
        // sümükləri yoxdur) - Avatar etibarsız qalır, model T-pozada donur. Belə modellərə Mixamo adları ilə açıq xəritə
        // (HumanDescription) verilir; nəticə və Unity-nin xəbərdarlıqları [BQ-IMPORT] sətrində çıxır.
        static bool AvatarOk(string path)
        {
            var av = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            return av != null && av.isValid && av.isHuman;
        }

        static void RepairAvatars()
        {
            const string chars = ImportRoot + "/Mixamo/Characters";
            if (!AssetDatabase.IsValidFolder(chars)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { chars }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AvatarOk(path)) continue;
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (mi == null || model == null) continue;
                var hd = MixamoHuman(model);
                if (hd.human.Length < 15) { Debug.LogWarning($"[BQ-IMPORT] Avatar: {Path.GetFileName(path)} - Mixamo sümükləri tapılmadı ({hd.human.Length})"); continue; }
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.humanDescription = hd;
                var msgs = new List<string>();
                Application.LogCallback cb = (m, st, t) => { if (t != LogType.Log && msgs.Count < 6) msgs.Add(m.Split('\n')[0]); };
                Application.logMessageReceived += cb;
                try { mi.SaveAndReimport(); }
                finally { Application.logMessageReceived -= cb; }
                Debug.Log($"[BQ-IMPORT] Avatar açıq xəritə ilə: {Path.GetFileName(path)} -> {(AvatarOk(path) ? "OK" : "YENƏ ETİBARSIZ")} ({hd.human.Length} sümük) {string.Join(" | ", msgs)}");
            }
        }

        static HumanDescription MixamoHuman(GameObject model)
        {
            var map = new Dictionary<string, string>
            {
                { "Hips", "Hips" }, { "Spine", "Spine" }, { "Spine1", "Chest" }, { "Spine2", "UpperChest" }, { "Neck", "Neck" }, { "Head", "Head" },
                { "LeftShoulder", "LeftShoulder" }, { "LeftArm", "LeftUpperArm" }, { "LeftForeArm", "LeftLowerArm" }, { "LeftHand", "LeftHand" },
                { "RightShoulder", "RightShoulder" }, { "RightArm", "RightUpperArm" }, { "RightForeArm", "RightLowerArm" }, { "RightHand", "RightHand" },
                { "LeftUpLeg", "LeftUpperLeg" }, { "LeftLeg", "LeftLowerLeg" }, { "LeftFoot", "LeftFoot" }, { "LeftToeBase", "LeftToes" },
                { "RightUpLeg", "RightUpperLeg" }, { "RightLeg", "RightLowerLeg" }, { "RightFoot", "RightFoot" }, { "RightToeBase", "RightToes" },
                { "LeftEye", "LeftEye" }, { "RightEye", "RightEye" },
            };
            string[] mf = { "Thumb", "Index", "Middle", "Ring", "Pinky" }, uf = { "Thumb", "Index", "Middle", "Ring", "Little" }, seg = { "Proximal", "Intermediate", "Distal" };
            foreach (var side in new[] { "Left", "Right" })
                for (int f = 0; f < 5; f++)
                    for (int s = 0; s < 3; s++) map[$"{side}Hand{mf[f]}{s + 1}"] = $"{side} {uf[f]} {seg[s]}";
            var human = new List<HumanBone>();
            var skel = new List<SkeletonBone>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                skel.Add(new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale });
                string shortName = t.name.Substring(t.name.LastIndexOf(':') + 1);
                if (t != model.transform && map.TryGetValue(shortName, out var hn))
                {
                    human.Add(new HumanBone { boneName = t.name, humanName = hn, limit = new HumanLimit { useDefaultValues = true } });
                }
            }
            return new HumanDescription
            {
                human = human.ToArray(), skeleton = skel.ToArray(),
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false,
            };
        }

        // ================================================================ 3) silahlar
        static Vector3 V3(float[] a, Vector3 def) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : def;

        static int BuildWeapon(WeaponBinding w)
        {
            if (Weapons.ByKey(w.key) == null) { Debug.LogWarning("[BQ-IMPORT] naməlum silah açarı: " + w.key); return 0; }
            int n = 0;
            if (!string.IsNullOrEmpty(w.view)) n += WrapPrefab(w.view, $"Weapons/{w.key}/View", V3(w.viewPos, Vector3.zero), V3(w.viewRot, Vector3.zero), w.viewScale, w.muzzle, true, w.autoLen);
            if (!string.IsNullOrEmpty(w.world)) n += WrapPrefab(w.world, $"Weapons/{w.key}/World", V3(w.worldPos, Vector3.zero), V3(w.worldRot, Vector3.zero), w.worldScale, w.muzzle, false, w.autoLen);
            return n;
        }

        // qumbara/bıçaq/aldadıcı silah deyil (WeaponDef yoxdur) - modelləri weapon_catalog.json-dan Resources/Weapons/Equip/<açar> prefabına
        [Serializable] public class CatItem { public string key, fbx; }
        [Serializable] public class CatRoot { public CatItem[] weapons; }

        /// <summary>ChamferZone paketinin materialları binar formatdadır; oxunmasa və ya teksturasız qalsa, teksturalar adla bağlanır
        /// (WPNM_X -> WPNT_X_AlbedoTransparency / _Normal / _MetallicSmoothness).</summary>
        static void FixChamferZoneMaterials()
        {
            const string dir = "Assets/Imported/Weapons/ChamferZone";
            if (!AssetDatabase.IsValidFolder(dir)) return;
            var urp = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { dir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) continue;
                string baseName = Path.GetFileNameWithoutExtension(path).Replace("WPNM_", "");
                if (baseName == "calibers") baseName = "AKM";
                Texture2D T(string suf) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/WPNT_{baseName}_{suf}.png");
                if (urp != null && m.shader != urp) m.shader = urp;
                if (m.GetTexture("_BaseMap") == null && T("AlbedoTransparency") != null) { m.SetTexture("_BaseMap", T("AlbedoTransparency")); m.SetColor("_BaseColor", Color.white); }
                if (m.GetTexture("_BumpMap") == null && T("Normal") != null) { m.SetTexture("_BumpMap", T("Normal")); m.EnableKeyword("_NORMALMAP"); }
                if (m.GetTexture("_MetallicGlossMap") == null && T("MetallicSmoothness") != null)
                { m.SetTexture("_MetallicGlossMap", T("MetallicSmoothness")); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1f); }
                EditorUtility.SetDirty(m);
                Debug.Log($"[BQ-IMPORT] ChamferZone material {m.name}: baza={(m.GetTexture("_BaseMap") ? m.GetTexture("_BaseMap").name : "YOX")}, normal={(m.GetTexture("_BumpMap") ? "var" : "yox")}");
            }
            // normal xəritə kimi import
            foreach (var n in new[] { "AKM", "MK2Grenade" })
                if (AssetImporter.GetAtPath($"{dir}/WPNT_{n}_Normal.png") is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
                { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
        }

        static int BuildEquipment()
        {
            var ta = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Resources/weapon_catalog.json");
            if (ta == null) return 0;
            var cat = JsonUtility.FromJson<CatRoot>(ta.text);
            int n = 0;
            // Asset Store FPS qumbarası (ChamferZone MK2, teksturalı) varsa o üstündür
            const string mk2 = "Assets/Imported/Weapons/ChamferZone/WPN_MK2Grenade.FBX";
            bool hasMk2 = AssetDatabase.LoadAssetAtPath<GameObject>(mk2) != null;
            if (hasMk2) n += WrapPrefab(mk2, "Weapons/Equip/frag", Vector3.zero, Vector3.zero, 1f, null, true, 0.115f, true);
            foreach (var key in new[] { "frag", "knife", "decoy", "knuckles" })
            {
                if (key == "frag" && hasMk2) continue;
                var it = cat?.weapons?.FirstOrDefault(x => x.key == key);
                if (it == null || string.IsNullOrEmpty(it.fbx)) { Debug.LogWarning("[BQ-IMPORT] Equip: kataloqda yoxdur " + key); continue; }
                n += WrapPrefab(it.fbx, $"Weapons/Equip/{key}", Vector3.zero, Vector3.zero, 1f, null, true);
            }
            return n;
        }

        static int WrapPrefab(string src, string resPath, Vector3 pos, Vector3 rot, float scale, string muzzle, bool firstPerson, float autoLen = 0f, bool round = false)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(src);
            if (asset == null) { Debug.LogWarning("[BQ-IMPORT] tapılmadı: " + src); return 0; }
            var root = new GameObject(Path.GetFileName(resPath));
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            inst.transform.SetParent(root.transform, false);
            inst.transform.localPosition = pos; inst.transform.localEulerAngles = rot; inst.transform.localScale = Vector3.one * Mathf.Max(0.0001f, scale);
            if (autoLen > 0f)
            {
                // Asset Store FPS modelləri (ChamferZone): nümayiş gülləsi (cal_*) və Animator lazım deyil; istiqamət/miqyas avtomatik
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                foreach (var t in inst.GetComponentsInChildren<Transform>(true).Where(t => t != inst.transform && t.name.StartsWith("cal_")).ToArray())
                    UnityEngine.Object.DestroyImmediate(t.gameObject);
                foreach (var an in inst.GetComponentsInChildren<Animator>(true)) UnityEngine.Object.DestroyImmediate(an);
                AutoOrient(inst, pos, autoLen, round, resPath);
            }
            foreach (var c in inst.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = firstPerson ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            Transform mz = null;
            if (!string.IsNullOrEmpty(muzzle)) mz = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == muzzle);
            if (mz == null)
            {
                var b = new Bounds(inst.transform.position, Vector3.zero);
                foreach (var r in inst.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                mz = new GameObject("Muzzle").transform; mz.SetParent(root.transform, false);
                mz.position = new Vector3(b.center.x, b.center.y + b.extents.y * 0.3f, b.max.z);
            }
            else if (mz.name != "Muzzle")
            {
                var m2 = new GameObject("Muzzle").transform; m2.SetParent(mz, false);
            }
            return SavePrefab(root, resPath);
        }

        /// <summary>Silah modelini oyun oxlarına çevirir: lülə +Z, yuxarı +Y, uzunluq = len (m), mərkəz = pos.
        /// Ən uzun ox lülədir; iki ucdan kəsiyi kiçik olan lülə ucudur; "magazine" adlı hissə aşağıdadır (yoxdursa lülə ucu yuxarı yarıda).
        /// round: qumbara - ən uzun ox yuxarı, ensiz uc (fitil) yuxarıda, ən böyük ölçü = len.</summary>
        static void AutoOrient(GameObject inst, Vector3 pos, float len, bool round, string tag)
        {
            var pts = new List<Vector3>();
            bool hasMag = false; Vector3 magC = Vector3.zero;
            var w2l = inst.transform.worldToLocalMatrix;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var m = w2l * mf.transform.localToWorldMatrix;
                Vector3[] v = null;
                try { v = mf.sharedMesh.vertices; } catch { }
                if (v == null || v.Length == 0)
                {
                    var mb = mf.sharedMesh.bounds; v = new Vector3[8];
                    for (int i = 0; i < 8; i++) v[i] = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                }
                int step = Mathf.Max(1, v.Length / 20000); Vector3 sum = Vector3.zero; int cnt = 0;
                for (int i = 0; i < v.Length; i += step) { var p = m.MultiplyPoint3x4(v[i]); pts.Add(p); sum += p; cnt++; }
                if (mf.name.ToLowerInvariant().Contains("magazine") && cnt > 0) { hasMag = true; magC = sum / cnt; }
            }
            if (pts.Count == 0) { Debug.LogWarning("[BQ-IMPORT] AutoOrient: mesh yoxdur " + tag); return; }
            var b = new Bounds(pts[0], Vector3.zero); foreach (var p in pts) b.Encapsulate(p);
            var e = b.size;
            int L = e.x >= e.y && e.x >= e.z ? 0 : e.y >= e.z ? 1 : 2;
            Vector3 Ax(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;
            // ucdakı kəsik: uzunluğun 12%-i
            float Slice(bool atMax, out Vector3 c)
            {
                float lo = atMax ? b.max[L] - e[L] * 0.12f : b.min[L], hi = atMax ? b.max[L] : b.min[L] + e[L] * 0.12f;
                var sb = new Bounds(); bool any = false; Vector3 s = Vector3.zero; int n = 0;
                foreach (var p in pts) if (p[L] >= lo && p[L] <= hi) { if (!any) { sb = new Bounds(p, Vector3.zero); any = true; } else sb.Encapsulate(p); s += p; n++; }
                c = n > 0 ? s / n : b.center;
                int o1 = (L + 1) % 3, o2 = (L + 2) % 3;
                return any ? Mathf.Max(1e-6f, sb.size[o1]) * Mathf.Max(1e-6f, sb.size[o2]) : float.MaxValue;
            }
            float aMax = Slice(true, out var cMax), aMin = Slice(false, out var cMin);
            Quaternion R; float size;
            if (round)
            {
                var upDir = aMax < aMin ? Ax(L) : -Ax(L);           // fitil (ensiz uc) yuxarı
                R = Quaternion.FromToRotation(upDir, Vector3.up);
                size = e[L];
            }
            else
            {
                int o1 = (L + 1) % 3, o2 = (L + 2) % 3;
                int H = e[o1] >= e[o2] ? o1 : o2;
                bool muzzleAtMax = aMax < aMin;
                var fwd = muzzleAtMax ? Ax(L) : -Ax(L);
                Vector3 up;
                if (hasMag) up = magC[H] < b.center[H] ? Ax(H) : -Ax(H);
                else { var tip = muzzleAtMax ? cMax : cMin; up = tip[H] >= b.center[H] ? Ax(H) : -Ax(H); }
                R = Quaternion.Inverse(Quaternion.LookRotation(fwd, up));
                size = e[L];
            }
            float k = len / Mathf.Max(1e-5f, size);
            inst.transform.localRotation = R;
            inst.transform.localScale = Vector3.one * k;
            inst.transform.localPosition = pos - R * (b.center * k);
            Debug.Log($"[BQ-IMPORT] AutoOrient {tag}: ölçü {e.x:0.###}x{e.y:0.###}x{e.z:0.###}, uzun ox {"XYZ"[L]}, uc kəsikləri {aMin:0.#####}/{aMax:0.#####}, daraq {(hasMag ? "var" : "yox")}, miqyas {k:0.####}, fırlanma {R.eulerAngles}");
        }

        static int SavePrefab(GameObject root, string resPath)
        {
            string full = $"Assets/Resources/{resPath}.prefab";
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            PrefabUtility.SaveAsPrefabAsset(root, full);
            UnityEngine.Object.DestroyImmediate(root);
            Debug.Log("[BQ-IMPORT] " + full);
            return 1;
        }

        // ================================================================ 4) personajlar (zombi, boss, oyunçu, qollar)
        enum CharKind { Zombie, Player, Arms }
        const int ZombieMaxTris = 13000;      // ekranda 24 zombi ola bilər; qalan modellər 7-12 min üçbucaqdır

        static int BuildCharacter(CharBinding c, string resPath, CharKind kind)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(c.model);
            if (asset == null) { Debug.LogWarning("[BQ-IMPORT] model tapılmadı: " + c.model); return 0; }
            var root = new GameObject(Path.GetFileName(resPath));
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            inst.transform.SetParent(root.transform, false);
            inst.transform.localScale = Vector3.one * Mathf.Max(0.0001f, c.scale);
            foreach (var col in inst.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(col);
            var anim = inst.GetComponentInChildren<Animator>();
            if (anim == null || anim.avatar == null || !anim.avatar.isValid || !anim.avatar.isHuman)
            {
                // etibarsız Avatar-la Humanoid kliplər oynamır - oyunda T-pozada donmuş personaj görünməsin, prefab yaradılmır
                Debug.LogWarning($"[BQ-IMPORT] {Path.GetFileName(c.model)}: Humanoid Avatar etibarsızdır - {resPath} buraxıldı");
                UnityEngine.Object.DestroyImmediate(root);
                AssetDatabase.DeleteAsset($"Assets/Resources/{resPath}.prefab");
                return 0;
            }
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            var ctrl = kind == CharKind.Zombie ? ZombieController(c) : kind == CharKind.Player ? PlayerController(c) : ArmsController(c);
            if (ctrl != null) anim.runtimeAnimatorController = ctrl;
            if (kind == CharKind.Zombie) AddHitBoxes(anim);
            bool horde = resPath.StartsWith("Characters/Zombies/");
            if (horde) DressZombie(inst, c);
            // qollar: oyunçunun öz əli, əlcəyi və qolu (tekstura bədən modeli ilə ortaqdır - əlavə yer tutmur). Teksturası bağlanmayan modeldə
            // qollara qara əlcək, bədənə xaki forma rəngi
            bool NoTex(Material m) => m != null && (!m.HasProperty("_BaseMap") || m.GetTexture("_BaseMap") == null);
            if (kind == CharKind.Arms)
                foreach (var r in inst.GetComponentsInChildren<Renderer>())
                    r.sharedMaterials = r.sharedMaterials.Select(m => m == null || NoTex(m) ? TintMaterial("FP_Gloves", new Color(0.13f, 0.14f, 0.12f), 0.3f) : ArmsMaterial(m, c.key)).ToArray();
            else if (kind == CharKind.Player && inst.GetComponentsInChildren<Renderer>().Any(r => r.sharedMaterials.Any(NoTex)))
            {
                var tint = TintMaterial("Player_Uniform", new Color(0.30f, 0.32f, 0.24f), 0.2f);
                foreach (var r in inst.GetComponentsInChildren<Renderer>())
                {
                    var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int i = 0; i < arr.Length; i++) arr[i] = tint;
                    r.sharedMaterials = arr;
                }
            }
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = kind == CharKind.Arms ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            if (kind == CharKind.Zombie) foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layers.Zombie;
            if (kind == CharKind.Arms) MeshTrim.Arms(anim, c.key);
            else if (horde) MeshTrim.Zombie(inst, anim.GetBoneTransform(HumanBodyBones.Head), c.key, ZombieMaxTris, SkinFile(c, "Face.bytes"));
            return SavePrefab(root, resPath);
        }

        // ================================================================ şəhər sakinlərindən zombilər (tools/zombies)
        const string ZombieSkins = ImportRoot + "/Mixamo/Zombies";
        static string SkinFile(CharBinding c, string what) => string.IsNullOrEmpty(c.skin) ? null : $"{ZombieSkins}/{c.skin}/Z_{char.ToUpperInvariant(c.skin[0])}{c.skin.Substring(1)}_{what}";

        /// <summary>Normal xəritələrin növü (.meta olmasa da düzgün import olunsun).</summary>
        static void ZombieTextures()
        {
            if (!AssetDatabase.IsValidFolder(ZombieSkins)) return;
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { ZombieSkins }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith("_Normal.png") && AssetImporter.GetAtPath(p) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
            }
        }

        /// <summary>Oyunçu modelindən zombi: kirpiklər və artıq hissələr atılır, dəri-geyim və saç öz materialını alır. FBX ortaqdır - yığıma
        /// yalnız iki tekstura (rəng + hamarlıq alfada, normal) və yüngül mesh əlavə olunur.</summary>
        static void DressZombie(GameObject inst, CharBinding c)
        {
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var r in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToArray())
            {
                string n = r.name.ToLowerInvariant();
                if (n.Contains("eyelash") || n.Contains("eyeleash") || (c.drop != null && c.drop.Any(d => n.EndsWith("_" + d.ToLowerInvariant())))) UnityEngine.Object.DestroyImmediate(r.gameObject);
            }
            if (string.IsNullOrEmpty(c.skin)) return;
            var baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(SkinFile(c, "Diffuse.png")); var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(SkinFile(c, "Normal.png"));
            if (baseMap == null || normal == null) { Debug.LogError($"[BQ-IMPORT] zombi {c.key}: tekstura yoxdur ({SkinFile(c, "Diffuse.png")}) - oyunçu kimi görünəcək"); return; }
            var skin = TintMaterial("Z_" + c.key, Color.white, 1f);
            skin.SetTexture("_BaseMap", baseMap); skin.SetTexture("_BumpMap", normal); skin.EnableKeyword("_NORMALMAP");
            skin.SetFloat("_SmoothnessTextureChannel", 1f); skin.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");      // hamarlıq rəngin alfasındadır: üçüncü tekstura yoxdur
            EditorUtility.SetDirty(skin);
            foreach (var r in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                r.sharedMaterials = r.sharedMaterials.Select(m => m != null && m.name.ToLowerInvariant().Contains("hair") ? HairMaterial(m, c) : skin).ToArray();
        }

        /// <summary>Birinci şəxs qolunun materialı: personajın öz rəngi və normalı, dəri və parça üçün aşağı parıltı (FBX-in standart 0.5-i plastik kimi görünür).</summary>
        static Material ArmsMaterial(Material src, string key)
        {
            Directory.CreateDirectory(GenDir + "/Materials");
            string p = $"{GenDir}/Materials/FP_{key}_{src.name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, p); } else m.CopyPropertiesFromMaterial(src);
            m.SetFloat("_Smoothness", 0.24f); m.SetFloat("_Metallic", 0f); if (m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null) m.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m); return m;
        }

        static Material HairMaterial(Material src, CharBinding c)
        {
            Directory.CreateDirectory(GenDir + "/Materials");
            string p = $"{GenDir}/Materials/Z_{c.key}_Hair.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, p); } else m.CopyPropertiesFromMaterial(src);
            var h = V3(c.hair, Vector3.one); m.SetColor("_BaseColor", new Color(h.x, h.y, h.z, 1f)); m.SetFloat("_Smoothness", 0.45f);      // yağlı saç
            m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP");                       // uzaqdan görünmür, yaddaşda 0.6 MB qalmasın
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================================================================ Mixamo teksturaları
        /// <summary>Mixamo FBX-lərinin teksturaları FBX-in içindədir, amma URP materiallarına bağlanmırdı (zombilər ağ görünürdü):
        /// 1) teksturaları Textures/&lt;model&gt;-ə çıxar və yenidən import et (material təsviri onları tapır);
        /// 2) yenə də teksturasız qalan materialları Materials/&lt;model&gt;-ə çıxarıb diffuse/normal-ı adla bağla.</summary>
        static void FixCharacterTextures()
        {
            const string chars = ImportRoot + "/Mixamo/Characters";
            if (!AssetDatabase.IsValidFolder(chars)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { chars }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                string texDir = $"{chars}/Textures/{name}";
                bool hadTex = AssetDatabase.IsValidFolder(texDir) && AssetDatabase.FindAssets("t:Texture2D", new[] { texDir }).Length > 0;
                if (!hadTex)
                {
                    Directory.CreateDirectory(texDir); AssetDatabase.Refresh();
                    bool ok = mi.ExtractTextures(texDir);
                    AssetDatabase.Refresh();
                    // normal xəritələr NormalMap kimi
                    foreach (var tg in AssetDatabase.FindAssets("t:Texture2D", new[] { texDir }))
                    {
                        var tp = AssetDatabase.GUIDToAssetPath(tg);
                        if (tp.ToLowerInvariant().Contains("normal") && AssetImporter.GetAtPath(tp) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
                        { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
                    }
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    Debug.Log($"[BQ-IMPORT] {name}: teksturalar çıxarıldı ({(ok ? "ok" : "alınmadı")}, {AssetDatabase.FindAssets("t:Texture2D", new[] { texDir }).Length} fayl)");
                }
                var texs = AssetDatabase.FindAssets("t:Texture2D", new[] { texDir }).Select(AssetDatabase.GUIDToAssetPath).ToList();
                if (texs.Count == 0) continue;
                var embedded = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().ToArray();
                bool missing = embedded.Any(m => !m.HasProperty("_BaseMap") || m.GetTexture("_BaseMap") == null);
                if (!missing && embedded.Length > 0) { Debug.Log($"[BQ-IMPORT] {name}: materiallar teksturalıdır ({embedded.Length})"); continue; }
                // ehtiyat: materialları çıxar və adla bağla
                string matDir = $"{chars}/Materials/{name}";
                Directory.CreateDirectory(matDir); AssetDatabase.Refresh();
                foreach (var m in embedded)
                {
                    string mp = $"{matDir}/{m.name}.mat";
                    if (AssetDatabase.LoadAssetAtPath<Material>(mp) != null) continue;
                    var err = AssetDatabase.ExtractAsset(m, mp);
                    if (!string.IsNullOrEmpty(err)) Debug.LogWarning($"[BQ-IMPORT] {name}/{m.name}: material çıxarılmadı - {err}");
                }
                AssetDatabase.WriteImportSettingsIfDirty(path);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var urp = Shader.Find("Universal Render Pipeline/Lit");
                string Pick(string matName, string kind)
                {
                    var cands = texs.Where(t => Path.GetFileNameWithoutExtension(t).ToLowerInvariant().Contains(kind)).ToList();
                    if (cands.Count == 0) return null;
                    // Mixamo-nun iki teksturalı modelləri: Ch##_1001 - gövdə, Ch##_1002 - ikinci material (saç, "body1"). Əvvəl hamısı 1001-i alırdı: Kamranın geyimi ağ, saçlar ləkəli idi
                    var low = matName.ToLowerInvariant(); bool second = low.Contains("hair") || low.EndsWith("body1");
                    var udim = cands.Where(t => Path.GetFileName(t).Contains(second ? "_1002_" : "_1001_")).ToList(); if (udim.Count > 0) return udim[0];
                    bool body = matName.ToLowerInvariant().Contains("body");
                    var pref = cands.Where(t => Path.GetFileName(t).ToLowerInvariant().Contains("body") == body).ToList();
                    return (pref.Count > 0 ? pref : cands)[0];
                }
                foreach (var mg in AssetDatabase.FindAssets("t:Material", new[] { matDir }))
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(mg));
                    if (m == null) continue;
                    if (urp != null && m.shader != urp) m.shader = urp;
                    if (m.GetTexture("_BaseMap") == null)
                    {
                        var d = Pick(m.name, "diffuse") ?? Pick(m.name, "albedo") ?? Pick(m.name, "basecolor");
                        if (d != null) { m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(d)); m.SetColor("_BaseColor", Color.white); }
                    }
                    if (m.GetTexture("_BumpMap") == null)
                    {
                        var n = Pick(m.name, "normal");
                        if (n != null) { m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(n)); m.EnableKeyword("_NORMALMAP"); }
                    }
                    m.SetFloat("_Smoothness", 0.25f); m.SetFloat("_Metallic", 0f);
                    EditorUtility.SetDirty(m);
                    Debug.Log($"[BQ-IMPORT] {name}/{m.name}: baza={(m.GetTexture("_BaseMap") ? m.GetTexture("_BaseMap").name : "YOX")}, normal={(m.GetTexture("_BumpMap") ? "var" : "yox")}");
                }
                AssetDatabase.SaveAssets();
            }
        }

        /// <summary>İki hazır zombinin gövdə və saç teksturası eyni şəkildir, fərq yalnız saçın şəffaflığındadır (1.0.64-də ölçülüb: gövdənin
        /// üstündə fərq yoxdur). Gövdə də şəffaflığı olanı işlədir, ikinci nüsxə yığıma düşmür.</summary>
        static void ShareBodyTextures()
        {
            const string chars = ImportRoot + "/Mixamo/Characters";
            foreach (var (model, mat, tex) in new[] { ("Zombie_Copzombie", "body_M", "FuzZombie_diffuse"), ("Zombie_Zombiegirl", "ZombieGirl_body_Material", "zombie_diffuse") })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{chars}/Materials/{model}/{mat}.mat");
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{chars}/Textures/{model}/{tex}.png");
                if (m == null || t == null) { Debug.LogWarning($"[BQ-IMPORT] ortaq tekstura tapılmadı: {model}/{mat} -> {tex}"); continue; }
                foreach (var slot in new[] { "_BaseMap", "_MainTex" }) if (m.HasProperty(slot)) m.SetTexture(slot, t);
                EditorUtility.SetDirty(m);
            }
        }

        static Material TintMaterial(string name, Color col, float smooth)
        {
            Directory.CreateDirectory(GenDir + "/Materials");
            string mp = $"{GenDir}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, mp);
            }
            m.SetColor("_BaseColor", col); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static AnimationClip Clip(string fbx)
        {
            if (string.IsNullOrEmpty(fbx)) return null;
            return AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().FirstOrDefault(a => !a.name.StartsWith("__preview__"));
        }

        static AnimatorController NewController(string name)
        {
            Directory.CreateDirectory(GenDir + "/Animators");
            string p = $"{GenDir}/Animators/{name}.controller";
            AssetDatabase.DeleteAsset(p);
            return AnimatorController.CreateAnimatorControllerAtPath(p);
        }

        /// <summary>ZombieVisual parametrləri: Speed, Gait (0 yeriş, 1 qaçış, 2 sprint, 3 sürünmə), Crawl, Tear, Rise, Climb, Dead, Stunned, Attack;
        /// Style (yeriş növü 0..2), Mirror (sağ-sol çevrilmiş), Act (GuestAct: büdrəmə, yıxılma, qalxma). Ayrıca qat yoxdur - hər qat 26 zombidə CPU-dur.</summary>
        static AnimatorController ZombieController(CharBinding c)
        {
            var ctl = NewController("Zombie_" + c.key);          // açarla: eyni model həm zombi, həm boss ola bilər
            AssetDatabase.DeleteAsset($"{GenDir}/Animators/Zombie_{Path.GetFileNameWithoutExtension(c.model)}.controller");      // köhnə ad
            foreach (var (n, t) in new[] { ("Speed", AnimatorControllerParameterType.Float), ("Gait", AnimatorControllerParameterType.Int), ("Crawl", AnimatorControllerParameterType.Bool),
                     ("Tear", AnimatorControllerParameterType.Bool), ("Rise", AnimatorControllerParameterType.Bool), ("Climb", AnimatorControllerParameterType.Bool),
                     ("Dead", AnimatorControllerParameterType.Bool), ("Stunned", AnimatorControllerParameterType.Bool), ("Attack", AnimatorControllerParameterType.Trigger),
                     ("Style", AnimatorControllerParameterType.Float), ("Mirror", AnimatorControllerParameterType.Bool), ("Act", AnimatorControllerParameterType.Int) })
                ctl.AddParameter(n, t);
            var sm = ctl.layers[0].stateMachine;
            var a = c.anims;
            AnimationClip cWalk = Clip(a.walk) ?? Clip(a.idle), cRun = Clip(a.run) ?? Clip(a.walk), cSprint = Clip(a.sprint) ?? Clip(a.run) ?? Clip(a.walk), cCrawl = Clip(a.crawl) ?? Clip(a.walk);
            float Spd(AnimationClip cl) => cl != null ? new Vector2(cl.averageSpeed.x, cl.averageSpeed.z).magnitude : 0f;
            // sprint klipi qaçışdan yavaşdırsa (Mutant@Run 2.0 < Run 2.65) sprint üçün qaçış klipi (sürətləndirilmiş) daha düz görünür
            if (cRun != null && Spd(cSprint) < Spd(cRun)) cSprint = cRun;
            var cIdle = Clip(a.idle);
            // yerişin növləri bir vəziyyətdədir (blend tree, Style tam ədəddir): keçidlər çoxalmır, eyni anda yalnız bir klip hesablanır
            Motion Styles(string name, params AnimationClip[] cs)
            {
                var on = cs.Where(x => x != null).ToArray(); if (on.Length < 2) return on.FirstOrDefault();
                var bt = new BlendTree { name = name, blendType = BlendTreeType.Simple1D, blendParameter = "Style", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(bt, ctl);
                for (int i = 0; i < on.Length; i++) bt.AddChild(on[i], i);
                return bt;
            }
            AnimationClip cWalk2 = Clip(a.walk2), cWalk3 = Clip(a.walk3), cRun2 = Clip(a.run2);
            var walk = State(sm, "Walk", Styles("WalkStyles", cWalk, cWalk2, cWalk3));
            var idle = State(sm, "Idle", cIdle ?? cWalk);
            var run = State(sm, "Run", Styles("RunStyles", cRun, cRun2));
            var sprint = State(sm, "Sprint", cSprint);
            var crawl = State(sm, "Crawl", cCrawl);
            var tear = State(sm, "Tear", Clip(a.tear) ?? Clip(a.attack));
            var cClimb = Clip(a.climb);
            var climb = State(sm, "Climb", cClimb ?? Clip(a.walk));
            var cRise = Clip(a.rise);
            var rise = State(sm, "Rise", cRise ?? Clip(a.idle));
            // yerdən çıxma və dırmaşma zombinin sürətindən asılı müddətdə bitir (GameConfig.RiseTime / ClimbTime): ActSpeed = klip / müddət.
            // Qalxma klipinin yalnız RiseFrom..RiseTo hissəsi işləyir (sonu yerində durmaqdır)
            const float RiseFrom = 0.3f, RiseTo = 3.9f;
            foreach (var (n, v) in new[] { ("ActSpeed", 1f), ("LenRise", cRise != null ? Mathf.Min(cRise.length, RiseTo) - RiseFrom : 0f), ("LenClimb", cClimb != null ? cClimb.length : 0f) })
                ctl.AddParameter(new AnimatorControllerParameter { name = n, type = AnimatorControllerParameterType.Float, defaultFloat = v });
            rise.speedParameterActive = true; rise.speedParameter = "ActSpeed"; climb.speedParameterActive = true; climb.speedParameter = "ActSpeed";
            Debug.Log($"[BQ-IMPORT] Zombi {c.key}: qalxma {(cRise ? cRise.name : "-")} {(cRise ? cRise.length : 0f):0.0} s, dırmaşma {(cClimb ? cClimb.length : 0f):0.0} s");
            var attack = State(sm, "Attack", Clip(a.attack));
            var death = State(sm, "Death", Clip(a.death));
            sm.defaultState = walk;

            // ayaq sürüşməsin: hərəkət kliplərinin sürəti zombinin həqiqi sürətinə uyğunlaşdırılır (AnimSpeed = həqiqi / klipin öz sürəti).
            // Klipin öz sürəti (normallaşdırılmış humanoid m/s) parametrin defolt dəyərində saxlanılır, ZombieVisual oxuyur.
            ctl.AddParameter(new AnimatorControllerParameter { name = "AnimSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            foreach (var (st, clip, pname, fallback) in new[] { (walk, cWalk, "NomWalk", 0.9f), (run, cRun, "NomRun", 3.0f), (sprint, cSprint, "NomSprint", 4.5f), (crawl, cCrawl, "NomCrawl", 0.45f) })
            {
                float nom = clip != null ? new Vector2(clip.averageSpeed.x, clip.averageSpeed.z).magnitude : 0f;
                if (nom < 0.1f || nom > 12f) nom = fallback;
                ctl.AddParameter(new AnimatorControllerParameter { name = pname, type = AnimatorControllerParameterType.Float, defaultFloat = nom });
                st.speedParameterActive = true; st.speedParameter = "AnimSpeed";
                Debug.Log($"[BQ-IMPORT] Zombi klip {pname}: {(clip ? clip.name : "-")} {nom:0.00} m/s");
            }
            // hər yerişin öz sürəti (Nom*) və bir dövrdə getdiyi yol (Cyc*, axsama üçün) - normallaşdırılmış metr
            foreach (var (clip, suf, fallback) in new[] { (cWalk, "Walk0", 0.9f), (cWalk2, "Walk1", 0.9f), (cWalk3, "Walk2", 0.9f), (cRun, "Run0", 3.0f), (cRun2, "Run1", 3.0f) })
            {
                if (clip == null) continue;
                float nom = Spd(clip); if (nom < 0.1f || nom > 12f) nom = fallback;
                ctl.AddParameter(new AnimatorControllerParameter { name = "Nom" + suf, type = AnimatorControllerParameterType.Float, defaultFloat = nom });
                ctl.AddParameter(new AnimatorControllerParameter { name = "Cyc" + suf, type = AnimatorControllerParameterType.Float, defaultFloat = nom * clip.length });
                Debug.Log($"[BQ-IMPORT] Zombi {c.key} yerişi {suf}: {clip.name} {nom:0.00} m/s, dövr {clip.length:0.0} s");
            }
            foreach (var st in new[] { walk, idle, run, sprint }) { st.mirrorParameterActive = true; st.mirrorParameter = "Mirror"; }

            // büdrəmə, yıxılma, ayağa qalxma: klipin lazım olan hissəsi (t0..t1, saniyə) serverin müddətinə sığır (ZombieAI.Moves.cs)
            foreach (var (n, path, act, t0, t1, time, blend) in new[]
            {
                ("Stumble", a.stumble, GuestAct.Stumble, 0.45f, 1.90f, ZombieAI.StumbleTime, 0.15f),
                ("FallFront", a.fallFront, GuestAct.FallFront, 0.85f, 2.45f, ZombieAI.FallTime, 0.15f), ("FallBack", a.fallBack, GuestAct.FallBack, 1.00f, 2.05f, ZombieAI.FallTime, 0.12f),
                ("UpFront", a.upFront, GuestAct.UpFront, 0.90f, 3.30f, ZombieAI.GetUpTime, 0.20f), ("UpBack", a.upBack, GuestAct.UpBack, 0.40f, 2.50f, ZombieAI.GetUpTime, 0.20f),
                ("LieFront", a.fallFront, GuestAct.LieFront, 2.70f, 3.20f, 1f, 0.25f), ("LieBack", a.fallBack, GuestAct.LieBack, 2.30f, 2.75f, 1f, 0.25f),
            })
            {
                var cl = Clip(path); if (cl == null) continue;
                var st = State(sm, n, cl); st.speed = (t1 - t0) / time;
                if (act == GuestAct.Stumble) { st.mirrorParameterActive = true; st.mirrorParameter = "Mirror"; }
                var tr = sm.AddAnyStateTransition(st); tr.AddCondition(AnimatorConditionMode.Equals, (int)act, "Act"); tr.canTransitionToSelf = false; tr.hasFixedDuration = true; tr.duration = blend; tr.offset = t0 / Mathf.Max(0.5f, cl.length);
                if (act == GuestAct.LieFront || act == GuestAct.LieBack) continue;                 // yerdə ölən ayağa qalxmır
                var bk = st.AddTransition(walk); bk.AddCondition(AnimatorConditionMode.Equals, 0, "Act"); bk.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead"); bk.hasExitTime = false; bk.duration = 0.25f;
            }

            Any(sm, death, "Dead", true, 0.1f); sm.anyStateTransitions.Last().AddCondition(AnimatorConditionMode.Less, (int)GuestAct.LieFront, "Act");
            Any(sm, rise, "Rise", true, 0f); if (cRise != null) sm.anyStateTransitions.Last().offset = RiseFrom / Mathf.Max(0.5f, cRise.length);
            Any(sm, climb, "Climb", true, 0.1f);
            Any(sm, tear, "Tear", true, 0.15f);
            var toCrawl = sm.AddAnyStateTransition(crawl); toCrawl.AddCondition(AnimatorConditionMode.If, 0, "Crawl"); toCrawl.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead"); toCrawl.canTransitionToSelf = false; toCrawl.duration = 0.2f;
            var toAtk = sm.AddAnyStateTransition(attack); toAtk.AddCondition(AnimatorConditionMode.If, 0, "Attack"); toAtk.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead"); toAtk.AddCondition(AnimatorConditionMode.IfNot, 0, "Crawl"); toAtk.canTransitionToSelf = false; toAtk.duration = 0.1f;

            // yeriş/qaçış/sprint arasında keçidlər YALNIZ bu vəziyyətlərin özündən (əvvəl "istənilən vəziyyət"dən idi -
            // şərt zərbə zamanı da doğru qalırdı, zərbə 0.1 s-də kəsilirdi)
            var loco = new[] { (walk, 0), (run, 1), (sprint, 2) };
            foreach (var (srcSt, _) in loco)
                foreach (var (dstSt, g) in loco)
                {
                    if (srcSt == dstSt) continue;
                    var tr = srcSt.AddTransition(dstSt);
                    tr.AddCondition(AnimatorConditionMode.Equals, g, "Gait");
                    tr.hasExitTime = false; tr.duration = 0.25f;
                }
            // xüsusi hərəkətlərdən hərəkətə qayıdış (bool sönəndə); Gait keçidləri sonra uyğun yerişə aparır
            foreach (var (st, p) in new[] { (tear, "Tear"), (climb, "Climb"), (rise, "Rise") })
            {
                var back = st.AddTransition(walk);
                back.AddCondition(AnimatorConditionMode.IfNot, 0, p); back.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                back.hasExitTime = false; back.duration = 0.2f;
            }
            var atkBack = attack.AddTransition(walk); atkBack.hasExitTime = true; atkBack.exitTime = 0.85f; atkBack.duration = 0.15f;
            // dayanan zombi yerində "yerimir": Speed < 0.2 -> Idle, > 0.35 -> yerişə (Gait keçidləri uyğun yerişə aparır)
            foreach (var (st, _) in loco)
            {
                var toIdle = st.AddTransition(idle); toIdle.AddCondition(AnimatorConditionMode.Less, 0.2f, "Speed");
                toIdle.hasExitTime = false; toIdle.duration = 0.3f;
            }
            var fromIdle = idle.AddTransition(walk); fromIdle.AddCondition(AnimatorConditionMode.Greater, 0.35f, "Speed");
            fromIdle.hasExitTime = false; fromIdle.duration = 0.25f;
            EditorUtility.SetDirty(ctl);
            return ctl;
        }

        /// <summary>Birinci şəxs qollar (FpArms): Pistol, Sprint; IK keçidi açıq (əllər silahın tutacaqlarına).</summary>
        static AnimatorController ArmsController(CharBinding c)
        {
            var ctl = NewController("Arms_" + c.key);
            ctl.AddParameter("Pistol", AnimatorControllerParameterType.Bool);
            ctl.AddParameter("Sprint", AnimatorControllerParameterType.Bool);
            
            var sm = ctl.layers[0].stateMachine;
            var a = c.anims;
            var rifle = State(sm, "Rifle", Clip(a.idle));
            var pistol = State(sm, "Pistol", Clip(a.pistol) ?? Clip(a.idle));
            var sprint = State(sm, "Sprint", Clip(a.sprint) ?? Clip(a.idle));
            sm.defaultState = rifle;
            var toP = sm.AddAnyStateTransition(pistol); toP.AddCondition(AnimatorConditionMode.If, 0, "Pistol"); toP.AddCondition(AnimatorConditionMode.IfNot, 0, "Sprint"); toP.canTransitionToSelf = false; toP.duration = 0.15f;
            var toR = sm.AddAnyStateTransition(rifle); toR.AddCondition(AnimatorConditionMode.IfNot, 0, "Pistol"); toR.AddCondition(AnimatorConditionMode.IfNot, 0, "Sprint"); toR.canTransitionToSelf = false; toR.duration = 0.15f;
            var toS = sm.AddAnyStateTransition(sprint); toS.AddCondition(AnimatorConditionMode.If, 0, "Sprint"); toS.canTransitionToSelf = false; toS.duration = 0.2f;
            EditorUtility.SetDirty(ctl);
            return ctl;
        }

        /// <summary>PlayerVisual parametrləri: Speed, Stance (0/1/2), Downed, Dead, Ads.</summary>
        static AnimatorController PlayerController(CharBinding c)
        {
            var ctl = NewController("Player_" + c.key);
            ctl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctl.AddParameter("Stance", AnimatorControllerParameterType.Int);
            ctl.AddParameter("Downed", AnimatorControllerParameterType.Bool);
            ctl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            ctl.AddParameter("Ads", AnimatorControllerParameterType.Bool);
            var sm = ctl.layers[0].stateMachine;
            var a = c.anims;
            var idle = State(sm, "Idle", Clip(a.idle));
            var walk = State(sm, "Walk", Clip(a.walk) ?? Clip(a.idle));
            var run = State(sm, "Run", Clip(a.run) ?? Clip(a.walk));
            var crouch = State(sm, "Crouch", Clip(a.crouch) ?? Clip(a.idle));
            var prone = State(sm, "Prone", Clip(a.prone) ?? Clip(a.crawl) ?? Clip(a.idle));
            var downed = State(sm, "Downed", Clip(a.downed) ?? Clip(a.prone));
            sm.defaultState = idle;
            Any(sm, downed, "Downed", true, 0.2f);
            var tc = sm.AddAnyStateTransition(crouch); tc.AddCondition(AnimatorConditionMode.Equals, 1, "Stance"); tc.AddCondition(AnimatorConditionMode.IfNot, 0, "Downed"); tc.canTransitionToSelf = false; tc.duration = 0.2f;
            var tp = sm.AddAnyStateTransition(prone); tp.AddCondition(AnimatorConditionMode.Equals, 2, "Stance"); tp.AddCondition(AnimatorConditionMode.IfNot, 0, "Downed"); tp.canTransitionToSelf = false; tp.duration = 0.3f;
            foreach (var (st, lo, hi) in new[] { (idle, -1f, 0.3f), (walk, 0.3f, 4.8f), (run, 4.8f, 99f) })
            {
                var tr = sm.AddAnyStateTransition(st);
                tr.AddCondition(AnimatorConditionMode.Equals, 0, "Stance"); tr.AddCondition(AnimatorConditionMode.IfNot, 0, "Downed");
                tr.AddCondition(AnimatorConditionMode.Greater, lo, "Speed"); tr.AddCondition(AnimatorConditionMode.Less, hi, "Speed");
                tr.canTransitionToSelf = false; tr.duration = 0.2f;
            }
            EditorUtility.SetDirty(ctl);
            return ctl;
        }

        static AnimatorState State(AnimatorStateMachine sm, string name, Motion clip)
        {
            var s = sm.AddState(name);
            s.motion = clip;
            return s;
        }

        static void Any(AnimatorStateMachine sm, AnimatorState to, string boolParam, bool value, float duration)
        {
            var t = sm.AddAnyStateTransition(to);
            t.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, boolParam);
            t.canTransitionToSelf = false; t.duration = duration;
        }

        /// <summary>Humanoid sümüklərinə zərbə zonaları: baş, boyun, gövdə, qollar, ayaqlar.</summary>
        static void AddHitBoxes(Animator anim)
        {
            if (anim == null || !anim.isHuman) { Debug.LogWarning("[BQ-IMPORT] zombi modeli Humanoid deyil - zərbə zonaları əlavə olunmadı"); return; }
            void Box(HumanBodyBones bone, HumanBodyBones child, HitZone zone, float radius)
            {
                var t = anim.GetBoneTransform(bone); if (t == null) return;
                var c = anim.GetBoneTransform(child);
                var cap = t.gameObject.AddComponent<CapsuleCollider>();
                float len = c != null ? Vector3.Distance(t.position, c.position) / Mathf.Max(0.0001f, t.lossyScale.x) : radius * 4f;
                cap.radius = radius / Mathf.Max(0.0001f, t.lossyScale.x); cap.height = len + cap.radius;
                cap.direction = 1; cap.center = new Vector3(0, len * 0.5f, 0);
                var hb = t.gameObject.AddComponent<HitBox>(); hb.Zone = zone;
            }
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
            {
                var s = head.gameObject.AddComponent<SphereCollider>(); s.radius = 0.12f / Mathf.Max(0.0001f, head.lossyScale.x); s.center = new Vector3(0, 0.08f / Mathf.Max(0.0001f, head.lossyScale.x), 0);
                head.gameObject.AddComponent<HitBox>().Zone = HitZone.Head;
            }
            Box(HumanBodyBones.Neck, HumanBodyBones.Head, HitZone.Neck, 0.06f);
            Box(HumanBodyBones.Hips, HumanBodyBones.Chest, HitZone.Torso, 0.16f);
            Box(HumanBodyBones.Chest, HumanBodyBones.Neck, HitZone.Torso, 0.17f);
            Box(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HitZone.Arm, 0.06f);
            Box(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HitZone.Arm, 0.05f);
            Box(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HitZone.Arm, 0.06f);
            Box(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HitZone.Arm, 0.05f);
            Box(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HitZone.Leg, 0.08f);
            Box(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HitZone.Leg, 0.06f);
            Box(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HitZone.Leg, 0.08f);
            Box(HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HitZone.Leg, 0.06f);
        }

        // ================================================================ 5) səs, ikon, hazır prefablar
        static int CopyInto(CopyBinding c, string group)
        {
            if (string.IsNullOrEmpty(c.from) || string.IsNullOrEmpty(c.to)) return 0;
            if (AssetDatabase.LoadMainAssetAtPath(c.from) == null) { Debug.LogWarning("[BQ-IMPORT] tapılmadı: " + c.from); return 0; }
            string ext = Path.GetExtension(c.from);
            string dst = $"Assets/Resources/{(string.IsNullOrEmpty(group) ? "" : group + "/")}{c.to}{ext}";
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            AssetDatabase.DeleteAsset(dst);
            bool ok = AssetDatabase.CopyAsset(c.from, dst);
            if (ok) Debug.Log("[BQ-IMPORT] " + dst);
            return ok ? 1 : 0;
        }

        static int CopyIcon(CopyBinding c)
        {
            if (CopyInto(c, "UI") == 0) return 0;
            string dst = $"Assets/Resources/UI/{c.to}{Path.GetExtension(c.from)}";
            if (AssetImporter.GetAtPath(dst) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Sprite; ti.alphaIsTransparency = true; ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
            return 1;
        }
    }
}
