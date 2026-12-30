// Baku Quarantine - xəritə səhnəsi açılanda performans komponentlərini əlavə edir: işıq büdcəsi (LightBudget),
// səviyyəyə görə vizual ağırlıqlar (TierVisuals), küçə canlıları (StreetLife), göy və raund havası (SkyFx), əks-səda (EchoZone) və şeyder isinməsi (ShaderWarmup). Səhnə faylına yazılmır ki,
// ProjectSetup/GameSetup səhnəni yenidən quranda itməsin.
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BakuQuarantine.World
{
    public static class MapRuntime
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            for (int i = 0; i < SceneManager.sceneCount; i++) OnLoaded(SceneManager.GetSceneAt(i), LoadSceneMode.Additive);
        }

        static void OnLoaded(Scene s, LoadSceneMode mode)
        {
            if (!s.isLoaded) return;
            // başqa xəritəyə / menyuya keçid: əvvəlki matçın silah, personaj və səsləri statik siyahıda qalıb yaddaşı tuturdu (270 MB-a qədər)
            if (mode == LoadSceneMode.Single) { BakuQuarantine.Core.ArtLibrary.ClearCache(); Resources.UnloadUnusedAssets(); }
            bool map = false;
            foreach (var r in s.GetRootGameObjects())
            {
                if (r.name == "MapRuntime") return;                         // artıq var
                if (r.name == "Atmosphere" || r.name == "StreetLights") map = true;
            }
            if (!map) return;
            var go = new GameObject("MapRuntime");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<StreetLife>();                                  // LightBudget-dən əvvəl: asma lampaları o sayır
            go.AddComponent<LightBudget>();
            go.AddComponent<TierVisuals>();
            go.AddComponent<AirFx>();
            go.AddComponent<SkyFx>();
            go.AddComponent<EchoZone>();
            go.AddComponent<BakuQuarantine.Zombies.ZombieEyes>();
            go.AddComponent<ShaderWarmup>();
            Debug.Log("[BQ] MapRuntime: " + s.name);
        }
    }
}
