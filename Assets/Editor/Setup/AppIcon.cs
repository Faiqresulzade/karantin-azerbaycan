// Karantin Azərbaycan - tətbiqin ikonu Gradle layihəsinə birbaşa yazılır. ProjectSettings-dəki adaptiv ikon Unity 6000.3-də yığıma
// düşmürdü (telefonda Unity-nin standart ikonu görünürdü). Hazır ölçülər: private Assets/Art/Icon/res (tools/store/icon.py nəticəsindən).
using System.IO;
using UnityEditor.Android;
using UnityEngine;

namespace BakuQuarantine.EditorTools
{
    public class AppIcon : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 70;

        /// <param name="path">unityLibrary modulunun qovluğu; ikonlar yanındakı launcher modulundadır</param>
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string src = Path.Combine(Application.dataPath, "Art/Icon/res"), dst = Path.Combine(Directory.GetParent(path).FullName, "launcher/src/main/res/mipmap-mdpi"); int n = 0;
            foreach (var f in new[] { "ic_launcher_background.png", "ic_launcher_foreground.png", "app_icon.png" })
            {
                string a = Path.Combine(src, f); if (!File.Exists(a)) { Debug.LogError("[BQ-CI] İkon faylı yoxdur: " + a); continue; }
                Directory.CreateDirectory(dst); File.Copy(a, Path.Combine(dst, f), true); n++;
            }
            Debug.Log($"[BQ-CI] İkon: {n}/3 fayl launcher moduluna yazıldı");
        }
    }
}
