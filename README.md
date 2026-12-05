# Karantin Azərbaycan

3D mobil co-op zombi FPS: Bakı, İçərişəhər və 28 May (Unity 6 URP + Netcode for GameObjects + UGS Relay/Lobby).

## Repo quruluşu
- **Bu repo (public):** kod və alətlər: `Assets/{Scripts,Editor,Shaders,Settings,Prefabs}`, `ProjectSettings`, `Packages`,
  `tools/` (Blender/OSM/asset pipeline), `ci/`, `docs/`, `data/` (OSM, ODbL).
- **Assetlər (private):** Asset Store, Mixamo, səslər, effektlər, teksturalar, modellər, səhnələr ayrıca private repodadır
  (lisenziyaları yenidən paylaşmağa icazə vermir). CI onları `ASSETS_TOKEN` secret-i ilə çəkir və `ci/private.sh` ilə
  layihəyə yerləşdirir; CI-ın yaratdığı asset-lər, kadrlar (`shots`), APK/AAB və loglar private repoya yazılır.
  `.gitignore` bu repoya yalnız kod qovluqlarının düşməsinə icazə verir.
- Layihəni lokal açmaq üçün hər iki repo lazımdır: private repo-nun `Assets/` altındakı qovluqları bu repo-nun `Assets/`-inə kopyalanır.

- `tools/blender/` — Blender (bpy) xəritə/prop/tekstura pipeline-ı (bax `tools/blender/README.md`)
- `tools/osm/` + `.github/workflows/fetch-osm.yml` — OSM datasını avtomatik `data/`-ya çəkir
- `Assets/` — Unity layihəsinin asset-ləri

## Unity CI (GitHub Actions)
Unity serverdə (`unityci/editor` docker) işləyir. İşə salmaq üçün `ci/unity.trigger` faylını dəyiş və push et:
```
build=1          # 1 = APK yığ, 0 = yalnız quraşdırma (~15-20 dəq)
backend=mono     # mono = sürətli test APK (ARMv7), il2cpp = Play Market (ARM64, ~30 dəq əlavə)
bake=0           # 1 = lightmap bake (uzun)
```
Və ya GitHub → Actions → "Unity (setup + Android build)" → Run workflow. APK: private repo-nun `apk` budağında.
Secret-lər: `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD`, `ASSETS_TOKEN` (private asset repo-ya Contents oxu/yazı), `SKETCHFAB_TOKEN` (Blender).
