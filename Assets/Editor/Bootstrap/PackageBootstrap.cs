// Baku Quarantine - paket quraşdırıcısı.
// Layihə ilk dəfə açılanda (və ya CI-da batchmode-da) lazımi paketləri versiya göstərmədən əlavə edir:
// Unity hər paketin bu Editor versiyası üçün tövsiyə olunan versiyasını özü seçir.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace BakuQuarantine.EditorTools
{
    [InitializeOnLoad]
    public static class PackageBootstrap
    {
        public static readonly string[] Required =
        {
            "com.unity.render-pipelines.universal",
            "com.unity.netcode.gameobjects",
            "com.unity.services.multiplayer",
            "com.unity.ai.navigation",
            "com.unity.inputsystem",
        };

        static AddAndRemoveRequest _request;

        static PackageBootstrap()
        {
            if (Application.isBatchMode)
                return;                      // CI-da CiEntry.InstallPackages çağırılır
            EditorApplication.delayCall += () => InstallMissing(false);
        }

        public static string[] Missing()
        {
            var manifest = File.ReadAllText(Path.Combine("Packages", "manifest.json"));
            return Required.Where(p => !manifest.Contains("\"" + p + "\"")).ToArray();
        }

        [MenuItem("Baku Quarantine/0. Paketləri yoxla və quraşdır")]
        static void MenuInstall() => InstallMissing(false);

        /// <summary>Çatışmayan paketləri əlavə edir. wait=true olarsa (CI) sorğu bitənə qədər gözləyir.</summary>
        public static bool InstallMissing(bool wait)
        {
            var missing = Missing();
            if (missing.Length == 0)
            {
                Debug.Log("[BQ] Bütün paketlər yerindədir.");
                return true;
            }
            Debug.Log("[BQ] Paketlər əlavə olunur: " + string.Join(", ", missing));
            _request = Client.AddAndRemove(missing, null);
            if (wait)
            {
                while (!_request.IsCompleted)
                    System.Threading.Thread.Sleep(250);
                Report();
                return _request.Status == StatusCode.Success;
            }
            EditorApplication.update += Poll;
            return true;
        }

        static void Poll()
        {
            EditorUtility.DisplayProgressBar("Baku Quarantine", "Paketlər quraşdırılır (URP, Netcode, Multiplayer, AI Navigation, Input System)...", 0.5f);
            if (!_request.IsCompleted)
                return;
            EditorApplication.update -= Poll;
            EditorUtility.ClearProgressBar();
            Report();
        }

        static void Report()
        {
            if (_request.Status == StatusCode.Success)
                Debug.Log("[BQ] Paketlər quraşdırıldı: " + string.Join(", ", _request.Result.Select(p => p.name + "@" + p.version)));
            else
                Debug.LogError("[BQ] Paket xətası: " + _request.Error?.message);
        }
    }
}
