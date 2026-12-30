// Baku Quarantine - CI (GitHub Actions, Unity batchmode) giriş nöqtələri.
// unity-editor -batchmode -nographics -projectPath . -executeMethod BakuQuarantine.EditorTools.CiEntry.<Metod>
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace BakuQuarantine.EditorTools
{
    public static class CiEntry
    {
        static AddAndRemoveRequest _req;

        /// <summary>Çatışmayan paketləri əlavə edir və Unity-dən çıxır (-quit OLMADAN çağır).</summary>
        public static void InstallPackages()
        {
            var missing = PackageBootstrap.Missing();
            if (missing.Length == 0)
            {
                Debug.Log("[BQ-CI] Paketlər artıq var.");
                EditorApplication.Exit(0);
                return;
            }
            Debug.Log("[BQ-CI] Əlavə olunur: " + string.Join(", ", missing));
            _req = Client.AddAndRemove(missing, null);
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            if (!_req.IsCompleted)
                return;
            EditorApplication.update -= Poll;
            if (_req.Status == StatusCode.Success)
            {
                Debug.Log("[BQ-CI] OK: " + string.Join(", ", _req.Result.Select(p => p.name + "@" + p.version)));
                EditorApplication.Exit(0);
            }
            else
            {
                Debug.LogError("[BQ-CI] Paket xətası: " + _req.Error?.message);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Android APK (development build olmadan). Səhnələr EditorBuildSettings-dən götürülür.</summary>
        public static void BuildAndroid()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("[BQ-CI] Build Settings-də səhnə yoxdur - əvvəlcə ProjectSetup.RunAllBatch işlət.");
                EditorApplication.Exit(1);
                return;
            }
            // bişirilmiş işıq yoxdursa yığma: lampalar telefonda canlı hesablanır, ShaderStripper də o variantları atıb (1.0.64 belə çıxmışdı)
            foreach (var p in scenes.Where(x => x.Contains("_Map_")))
            {
                if (Regex.IsMatch(File.ReadAllText(p), @"m_LightingDataAsset: \{fileID: 112000000, guid: (?!0000)[0-9a-f]{32}")) continue;   // 0 və ya Unity-nin daxili standart faylı = bişirilməyib
                Debug.LogError("[BQ-CI] Səhnədə bişirilmiş işıq yoxdur: " + p + " - ci/unity.trigger-də bake=1 olmalıdır");
                EditorApplication.Exit(1);
                return;
            }
            Directory.CreateDirectory("Build/Android");
            // aab=1: Play Store üçün App Bundle; 150 MB-dan böyük olduğu üçün data install-time asset pack-a ayrılır (Play Asset Delivery)
            bool aab = Environment.GetEnvironmentVariable("BQ_AAB") == "1";
            EditorUserBuildSettings.buildAppBundle = aab;
            PlayerSettings.Android.splitApplicationBinary = aab;
            // hər yığımın öz nömrəsi: Play Console eyni versionCode-u ikinci dəfə qəbul etmir, telefonda isə yeni APK köhnənin üstünə qurulur
            int.TryParse(Environment.GetEnvironmentVariable("BQ_RUN"), out int run);
            int code0 = PlayerSettings.Android.bundleVersionCode; string ver0 = PlayerSettings.bundleVersion;
            PlayerSettings.Android.bundleVersionCode = Mathf.Max(1, run); PlayerSettings.bundleVersion = "1.0." + Mathf.Max(1, run);
            Debug.Log($"[BQ-CI] Versiya {PlayerSettings.bundleVersion} ({PlayerSettings.Android.bundleVersionCode})");
            string ks = Environment.GetEnvironmentVariable("BQ_KEYSTORE");
            if (aab && !string.IsNullOrEmpty(ks) && File.Exists(ks))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = ks;
                PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("BQ_KEYSTORE_PASS");
                PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("BQ_KEY_ALIAS");
                PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("BQ_KEY_PASS");
                Debug.Log("[BQ-CI] Play Store açarı ilə imzalanır");
            }
            else if (aab) Debug.LogWarning("[BQ-CI] AAB imzasız (debug açarı) - Play Store qəbul etməz: ANDROID_KEYSTORE_* secret-lərini əlavə et");

            // BQ_BACKEND=mono: sürətli test build (Mono, ARMv7 32-bit). il2cpp: Play Market üçün (ARM64).
            // Layihə ayarları build-dən sonra yenidən IL2CPP/ARM64-ə qaytarılır ki, repoya yazılan konfiqurasiya release qalsın.
            bool mono = (Environment.GetEnvironmentVariable("BQ_BACKEND") ?? "mono") != "il2cpp";
            var nbt = UnityEditor.Build.NamedBuildTarget.Android;
            PlayerSettings.SetScriptingBackend(nbt, mono ? ScriptingImplementation.Mono2x : ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = mono ? AndroidArchitecture.ARMv7 : AndroidArchitecture.ARM64;
            string apk = $"Build/Android/BakuQuarantine-{(mono ? "mono-armv7" : "il2cpp-arm64")}.{(aab ? "aab" : "apk")}";
            Debug.Log("[BQ-CI] Backend: " + (mono ? "Mono / ARMv7" : "IL2CPP / ARM64"));

            var opts = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = apk,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                // LZ4: Android-də teksturalar və mesh-lər yalnız belə hissə-hissə (async upload) yüklənir. Standart ZIP-də hamısı əvvəl yaddaşa
                // açılırdı: xəritə yüklənəndə ~200 MB artıq yer tuturdu və geri qaytarılmırdı (emulator ölçüsü, 2026-12-22)
                options = BuildOptions.CompressWithLz4HC,
            };
            ShaderStripper.NoInstancing();
            var report = BuildPipeline.BuildPlayer(opts);
            var s = report.summary;
            ShaderStripper.Report();
            if (ShaderStripper.LitLost) Debug.LogError("[BQ-CI] Lit şeyderinin bütün işıqlandırma variantları atılıb - silah və zombilər görünməyəcək, fayl yararsızdır");
            Debug.Log($"[BQ-CI] Build: {s.result}, {s.totalSize / (1024 * 1024)} MB, {s.totalTime}, xəta: {s.totalErrors}");
            // "Succeeded" olsa da xətalı asset fayla boş düşür (11 səs belə itmişdi): yığım uğursuz sayılır və səbəb jurnala yazılır
            foreach (var m in report.steps.SelectMany(x => x.messages).Where(x => x.type == LogType.Error || x.type == LogType.Exception).Select(x => x.content.Split('\n')[0]).Distinct().Take(25)) Debug.LogError("[BQ-CI] Yığım xətası: " + m);
            PlayerSettings.SetScriptingBackend(nbt, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.bundleVersionCode = code0; PlayerSettings.bundleVersion = ver0;
            PlayerSettings.Android.useCustomKeystore = false;           // açar yolu/parol layihə faylına yazılmasın
            PlayerSettings.Android.keystoreName = ""; PlayerSettings.Android.keystorePass = ""; PlayerSettings.Android.keyaliasPass = "";
            AssetDatabase.SaveAssets();
            EditorApplication.Exit(s.result == BuildResult.Succeeded && s.totalErrors == 0 && !ShaderStripper.LitLost ? 0 : 1);
        }
    }
}
