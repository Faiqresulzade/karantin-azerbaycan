// Karantin Azərbaycan - reklam, liderlər cədvəli və statistika kitabxanalarını yalnız Android build-i vaxtı Gradle layihəsinə qatır
// (böyük Unity plugin-ləri əvəzinə: öz kiçik Java körpülərimiz, tools/android/*.java). Açarlar:
//   ci/services.id            - admob_app, admob_rewarded, games_app_id, board_icherisheher, board_may28 (gizli deyil)
//   ci/google-services.json   - Firebase (private repodan, CI köçürür)
// Açarı olmayan xidmətin nə kodu, nə kitabxanası, nə icazəsi APK-ya düşür. BQ_SERVICES_TEST=1: Google-un açıq sınaq ID-ləri ilə yığım
// yoxlaması (belə APK heç kimə verilmir).
#if UNITY_ANDROID
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace BakuQuarantine.EditorTools
{
    public sealed class AndroidServices : IPostGenerateGradleAndroidProject
    {
        // sınanmış versiyalar (compileSdk 36, AGP 9.1, Gradle 9.3.1); yeniləyəndə bir dəfə services_test=1 ilə yoxla
        const string AdsLib = "com.google.android.gms:play-services-ads:25.6.0", UmpLib = "com.google.android.ump:user-messaging-platform:4.0.0",
            GamesLib = "com.google.android.gms:play-services-games-v2:22.1.0", FirebaseBom = "com.google.firebase:firebase-bom:35.3.0";
        const string Begin = "// BQ-SERVICES >>>", End = "// <<< BQ-SERVICES";
        const string Droid = "http://schemas.android.com/apk/res/android", Tools = "http://schemas.android.com/tools";

        public int callbackOrder => 60;

        /// <param name="path">unityLibrary modulunun qovluğu</param>
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            bool test = Environment.GetEnvironmentVariable("BQ_SERVICES_TEST") == "1";
            var id = test ? TestIds() : ReadIds(Path.Combine(root, "ci/services.id"));
            var fb = test ? new Firebase { AppId = "1:123456789012:android:0123456789abcdef", Sender = "123456789012", Project = "bq-test", Key = "AIzaSyTest", Bucket = "" }
                          : Firebase.Read(Path.Combine(root, "ci/google-services.json"), PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android));
            bool ads = Has(id, "admob_app") && Has(id, "admob_rewarded"), games = Has(id, "games_app_id");

            // əvvəlki yığımdan qalan (Library keşi) fayllar qarışmasın
            string java = Path.Combine(path, "src/main/java/com/bakuquarantine/services"), res = Path.Combine(path, "src/main/res/values/bq_services.xml");
            if (Directory.Exists(java)) Directory.Delete(java, true);
            if (File.Exists(res)) File.Delete(res);

            var libs = new List<string>(); var strings = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var metas = new Dictionary<string, string>();
            if (ads)
            {
                Copy(root, java, "BqAds"); libs.Add($"'{AdsLib}'"); libs.Add($"'{UmpLib}'");
                metas["com.google.android.gms.ads.APPLICATION_ID"] = id["admob_app"];
                strings["bq_admob_rewarded"] = id["admob_rewarded"];
            }
            if (games)
            {
                Copy(root, java, "BqGames"); libs.Add($"'{GamesLib}'");
                metas["com.google.android.gms.games.APP_ID"] = "@string/game_services_project_id";      // rəqəm kimi oxunmasın deyə resursdan
                strings["game_services_project_id"] = id["games_app_id"];
                foreach (var kv in id) if (kv.Key.StartsWith("board_") && kv.Value.Length > 0) strings["bq_" + kv.Key] = kv.Value;
            }
            if (fb != null)
            {
                Copy(root, java, "BqFirebase");
                libs.Add($"platform('{FirebaseBom}')"); libs.Add("'com.google.firebase:firebase-analytics'"); libs.Add("'com.google.firebase:firebase-crashlytics-ndk'");
                // google-services və crashlytics Gradle plugin-lərinin yaratdığı resurslar
                strings["google_app_id"] = fb.AppId; strings["gcm_defaultSenderId"] = fb.Sender; strings["project_id"] = fb.Project;
                strings["google_api_key"] = fb.Key; strings["google_crash_reporting_api_key"] = fb.Key;
                if (!string.IsNullOrEmpty(fb.Bucket)) strings["google_storage_bucket"] = fb.Bucket;
                strings["com.google.firebase.crashlytics.mapping_file_id"] = new string('0', 32);
                // razılıq bilinənə qədər heç nə toplanmasın: C# Services.ApplyStats açır
                metas["firebase_analytics_collection_enabled"] = "false"; metas["firebase_crashlytics_collection_enabled"] = "false";
            }

            Gradle(Path.Combine(path, "build.gradle"), libs);
            Manifest(Path.Combine(path, "src/main/AndroidManifest.xml"), metas, noAdId: fb != null && !ads);
            if (libs.Count == 0) { Debug.Log("[BQ-CI] Xidmətlər: açar yoxdur - reklam, cədvəl və statistika bağlıdır"); return; }

            var x = new StringBuilder("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<resources>\n");
            foreach (var kv in strings) x.Append($"  <string name=\"{kv.Key}\" translatable=\"false\">{System.Security.SecurityElement.Escape(kv.Value)}</string>\n");
            Directory.CreateDirectory(Path.GetDirectoryName(res)); File.WriteAllText(res, x.Append("</resources>\n").ToString());
            string rules = Path.Combine(path, "proguard-unity.txt");
            if (File.Exists(rules) && !File.ReadAllText(rules).Contains("com.bakuquarantine.services")) File.AppendAllText(rules, "\n-keep class com.bakuquarantine.services.** { *; }\n");
            string props = Path.Combine(Directory.GetParent(path).FullName, "gradle.properties");
            string p = File.Exists(props) ? File.ReadAllText(props) : "";
            if (!Regex.IsMatch(p, @"android\.useAndroidX\s*=\s*true")) File.WriteAllText(props, Regex.Replace(p, @"(?m)^android\.useAndroidX.*$", "").TrimEnd() + "\nandroid.useAndroidX=true\n");
            Debug.Log($"[BQ-CI] Xidmətlər APK-ya qatıldı: reklam {ads}, cədvəl {games}, Firebase {fb != null}{(test ? " (SINAQ ID-ləri - yayılmır)" : "")}");
        }

        static bool Has(Dictionary<string, string> d, string k) => d.TryGetValue(k, out var v) && v.Length > 0;

        static void Copy(string root, string dir, string cls)
        {
            Directory.CreateDirectory(dir);
            File.Copy(Path.Combine(root, "tools/android", cls + ".java"), Path.Combine(dir, cls + ".java"), true);
        }

        static void Gradle(string file, List<string> libs)
        {
            string s = File.ReadAllText(file);
            s = Regex.Replace(s, @"\n?" + Regex.Escape(Begin) + @"[\s\S]*?" + Regex.Escape(End) + @"\n?", "\n").TrimEnd() + "\n";
            if (libs.Count > 0) s += $"\n{Begin}\ndependencies {{\n{string.Concat(libs.Select(l => $"    implementation {l}\n"))}}}\n{End}\n";
            File.WriteAllText(file, s);
        }

        static void Manifest(string file, Dictionary<string, string> metas, bool noAdId)
        {
            var d = new XmlDocument(); d.Load(file);
            var man = d.DocumentElement; var app = man["application"];
            if (app == null) { app = d.CreateElement("application"); man.AppendChild(app); }
            foreach (var kv in metas)
            {
                XmlElement e = null;
                foreach (XmlNode n in app.ChildNodes) if (n is XmlElement m && m.Name == "meta-data" && m.GetAttribute("name", Droid) == kv.Key) e = m;
                if (e == null) { e = d.CreateElement("meta-data"); e.SetAttribute("name", Droid, kv.Key); app.AppendChild(e); }
                e.SetAttribute("value", Droid, kv.Value);
            }
            if (noAdId) Drop(d, "com.google.android.gms.permission.AD_ID");          // reklamsız Firebase reklam identifikatoru istəməsin
            // Play Asset Delivery kitabxanası gətirir, amma yalnız sonradan endirilən paketlərə lazımdır (bizdə hamısı quraşdırma ilə gəlir);
            // qalsa, Play Console "ön plan xidməti" üçün izahat və video tələb edir
            Drop(d, "android.permission.FOREGROUND_SERVICE_DATA_SYNC");
            d.Save(file);
        }

        /// <summary>Kitabxanadan gələn icazəni son manifestdən çıxarır.</summary>
        static void Drop(XmlDocument d, string permission)
        {
            var man = d.DocumentElement; XmlElement e = null;
            foreach (XmlNode n in man.ChildNodes) if (n is XmlElement m && m.Name == "uses-permission" && m.GetAttribute("name", Droid) == permission) e = m;
            if (e == null) { e = d.CreateElement("uses-permission"); e.SetAttribute("name", Droid, permission); man.AppendChild(e); }
            man.SetAttribute("xmlns:tools", Tools);
            e.SetAttribute("node", Tools, "remove");
        }

        static Dictionary<string, string> ReadIds(string file)
        {
            var d = new Dictionary<string, string>();
            if (!File.Exists(file)) return d;
            foreach (var line in File.ReadAllLines(file))
            {
                var m = Regex.Match(line, @"^\s*([a-z0-9_]+)\s*=\s*(\S*)\s*$");
                if (m.Success) d[m.Groups[1].Value] = m.Groups[2].Value;
            }
            return d;
        }

        // Google-un hamıya açıq sınaq ID-ləri
        static Dictionary<string, string> TestIds() => new Dictionary<string, string>
        {
            { "admob_app", "ca-app-pub-3940256099942544~3347511713" }, { "admob_rewarded", "ca-app-pub-3940256099942544/5224354917" },
            { "games_app_id", "123456789012" }, { "board_icherisheher", "CgkITest1" }, { "board_may28", "CgkITest2" },
        };

        sealed class Firebase
        {
            public string AppId, Sender, Project, Key, Bucket;

            [Serializable] sealed class Root { public Info project_info; public Client[] client; }
            [Serializable] sealed class Info { public string project_number, project_id, storage_bucket; }
            [Serializable] sealed class Client { public ClientInfo client_info; public ApiKey[] api_key; }
            [Serializable] sealed class ClientInfo { public string mobilesdk_app_id; public Pack android_client_info; }
            [Serializable] sealed class Pack { public string package_name; }
            [Serializable] sealed class ApiKey { public string current_key; }

            public static Firebase Read(string file, string package)
            {
                if (!File.Exists(file)) return null;
                var r = JsonUtility.FromJson<Root>(File.ReadAllText(file));
                var c = r?.client?.FirstOrDefault(k => k.client_info?.android_client_info?.package_name == package);
                if (c == null || c.api_key == null || c.api_key.Length == 0)
                {
                    Debug.LogError($"[BQ-CI] google-services.json içində {package} tapılmadı - Firebase qoşulmur");
                    return null;
                }
                return new Firebase { AppId = c.client_info.mobilesdk_app_id, Sender = r.project_info.project_number, Project = r.project_info.project_id, Key = c.api_key[0].current_key, Bucket = r.project_info.storage_bucket };
            }
        }
    }
}
#endif
