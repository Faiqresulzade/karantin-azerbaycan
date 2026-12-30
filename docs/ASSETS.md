# Asset-lərin oyuna qoşulması

Məqsəd: Faig asset göndərir, Claude onu import edib oyuna bağlayır. Kod heç bir halda dəyişmir:
oyun asset-ləri **konvensiya ilə** `Resources` yollarında axtarır (`Assets/Scripts/Core/ArtLibrary.cs`).
Asset yoxdursa ehtiyat (Blender modeli və ya primitiv) işləyir.

## 1. Faylı əldə etmək

| Mənbə | Necə |
|---|---|
| Mixamo | Saytdan FBX endirilir (personaj: "With Skin", animasiya: "Without Skin" və ya "With Skin"), söhbətə yüklənir |
| Unity Asset Store | Unity Editor → Package Manager → My Assets → **Download**. Fayl: `%AppData%\Unity\Asset Store-5.x\` (Windows) və ya `~/Library/Unity/Asset Store-5.x/` (macOS). `.unitypackage` söhbətə yüklənir |
| Digər (Sketchfab, Poly Haven, Freesound...) | Lisenziya yoxlanır: kommersiya istifadəsinə icazə olmalıdır (CC0, CC-BY, Asset Store EULA, Mixamo). **NC (qeyri-kommersiya) olmaz** |

Repo private qalır (Asset Store lisenziyası paketləri açıq paylaşmağa icazə vermir).

## 2. Layihəyə qoymaq

```bash
# .unitypackage (GUID-lər saxlanılır, Assets/ kökünə yayılmır):
python3 tools/assets/unitypackage.py list paket.unitypackage
python3 tools/assets/unitypackage.py extract paket.unitypackage . --into Assets/Imported
# Mixamo FBX: Assets/Imported/Mixamo/ altına (ad: Zombie1.fbx, Zombie1@Walk.fbx ...)
```

Claude sessiyası LFS obyektlərini yükləyə bilmir; binar fayllar adi blob kimi göndərilir,
CI (`unity.yml` → "Yaradılan faylları repoya yaz") onları avtomatik LFS-ə köçürür.

## 3. Bağlamaq: `Assets/Imported/bindings.json`

```json
{
  "weapons": [
    { "key": "simsek", "view": "Assets/Imported/FPS_Pack/Prefabs/SMG_Arms.prefab",
      "world": "Assets/Imported/FPS_Pack/Prefabs/SMG.prefab",
      "viewPos": [0.0, -0.05, 0.1], "viewRot": [0, 0, 0], "viewScale": 1.0, "muzzle": "Muzzle" }
  ],
  "zombies": [
    { "model": "Assets/Imported/Mixamo/Zombie1.fbx", "scale": 1.0,
      "anims": { "walk": "Assets/Imported/Mixamo/Zombie1@Walk.fbx", "run": "...", "sprint": "...",
                 "crawl": "...", "attack": "...", "death": "...", "tear": "...", "climb": "...", "rise": "...", "idle": "..." } }
  ],
  "bosses":  [ { "key": "fortress_guard", "model": "...", "anims": { } } ],
  "players": [ { "key": "kamran", "model": "...", "anims": { "idle": "...", "walk": "...", "run": "...", "crouch": "...", "prone": "...", "downed": "..." } } ],
  "arms":    [ { "key": "default", "model": "..." } ],
  "audio":   [ { "from": "Assets/Imported/SFX/smg_shot.wav", "to": "Weapons/simsek/Fire" } ],
  "icons":   [ { "from": "Assets/Imported/UI/armor.png", "to": "Perks/armor" } ],
  "prefabs": [ { "from": "Assets/Imported/VFX/Explosion.prefab", "to": "FX/Explosion" } ]
}
```

CI hər run-da `Assets/Imported` varsa bunu avtomatik işlədir (Unity-də əl ilə: menyu **Baku Quarantine/8. Asset-ləri bağla**):
`AssetPipeline` materialları URP-yə çevirir, Mixamo-nu Humanoid edir, Animator Controller qurur,
zombi sümüklərinə zərbə zonaları (baş/boyun/gövdə/qol/ayaq) əlavə edir və prefabları aşağıdakı yollara yazır.

## 4. Konvensiya (oyunun axtardığı yollar)

| Nə | Yol (`Assets/Resources/...`) | Qeyd |
|---|---|---|
| Silah, birinci şəxs (əllər + silah) | `Weapons/<key>/View` | Animator parametrləri: Fire, Knife, Throw, Draw (trigger), Reload, Sprint (bool), ReloadSpeed, Ads, Move (float). Uşaq obyekt `Muzzle` |
| Silah, dünya modeli | `Weapons/<key>/World` | sandıq, gücləndirici, divar |
| Ehtiyat sinif modeli | `Weapons/WM_<Class>` | Blender |
| Zombi variantları | `Characters/Zombies/zombie_<n>` | Speed, Gait, Crawl, Tear, Rise, Climb, Dead, Stunned, Attack; Style (yeriş 0-2), Mirror, Act (büdrəmə, yıxılma) |
| Boss | `Characters/Bosses/<bossKey>` | İçərişəhər: `fortress_guard` |
| Oyunçu personajı | `Characters/Players/<key>` | Speed, Stance, Downed, Dead, Ads |
| Birinci şəxs qollar | `Characters/Arms/<key>` və ya `default` | |
| İkonlar | `UI/Weapons/<key>`, `UI/Perks/<perkKey>`, `UI/PowerUps/<key>` | Sprite |
| Səslər | `Audio/Weapons/<key>/Fire`, `Audio/Zombies/{Groan,Sprint,Attack}/*`, `Audio/FX/Explosion/*`, `Audio/Music/*`, `Audio/Voice/<character>/<event>` | qovluqdakı bütün variantlar təsadüfi seçilir |
| Effektlər | `FX/Explosion`, `FX/ExplosionFire`, `FX/ExplosionWonder`, `FX/Shock` | |
| Power-up modeli | `Pickups/<powerupKey>` | |

### Açarlar
- Silahlar: `ko9, qala14, olimp, simsek, baki74, abseron12, xezer, sahdag, bayil, sumqayit, neft, gemiqaya, beshatan, plazma, plazma2, atesgah`
- İçkilər: `armor, revive, speed, doubletap, stamina, mule, deadshot, tombstone, whoswho, cherry, vulture, flopper`
- Power-up-lar: `maxammo, instakill, doublepoints, nuke, carpenter, firesale`
- Personajlar: İçərişəhər `kamran, leyla, rauf, nigar`; 28 May `elchin, sevda, tural, aysel`

## 5. Sketchfab silahları (avtomatik, CI)

`tools/assets/weapons.json` - açar (`key` = `Weapons.ByKey`), Sketchfab `uid`, `len` (real uzunluq, m), `maxTris`.
`ci/blender.trigger`-də `weapons=1` (yalnız yeniləri) və ya `weapons=force` → `fetch_assets.py --catalog tools/assets/weapons.json`
→ `tools/blender/import_weapons.py`:

- lülə Unity +Z, yuxarı +Y, mərkəz = sərhəd qutusunun mərkəzi, `Muzzle` boş obyekti lülə ucunda;
- `preview/weapons/_sheet.png`: hamısı sağa baxmalıdır, nişangah yuxarıda, qırmızı nöqtə lülə ucunda.
  Səhv olsa kataloqda: `flip` (ön/arxa), `upside` (alt/üst), `rot` [x,y,z] (dərəcə), `cluster` (vitrin modelində yalnız əsas hissə), `round` (qumbara/sirena);
- `Assets/Models/Weapons/SM_W_<Name>.fbx` (LOD0 + LOD1), materiallar `Assets/Art/weapon_materials.json` (`ProjectSetup` yaradır),
  `Assets/Resources/weapon_catalog.json`, müəlliflər `credits_weapons.txt` (Kreditlər ekranı).

## 6. Zombilər: şəhər sakinləri (`tools/zombies/`)

Səkkiz növ: altısı oyunçu modellərindən düzəldilib (fəhlə, müəllimə, məmur, tibb bacısı, idmançı, satıcı), ikisi hazır zombidir (Zombiegirl, Copzombie).
Yad görünənlər (Parasite, Yaku, Romero, Prisoner) siyahıdan çıxıb. FBX dəyişmir: `bindings.json`-da zombinin `skin` qovluğu (`Mixamo/Zombies/<açar>/`),
`hair` (saçın rəng vuruğu) və `drop` (atılan hissələr) yazılır. Rənglər oyunçununkundan tam fərqlidir ki, yoldaş zombi ilə qarışmasın.

```bash
python3 tools/zombies/mesh.py <private Assets> /tmp/npz                          # həndəsə (bpy)
python3 tools/zombies/make_zombies.py <private Assets> /tmp/npz <çıxış Assets> [açar]   # teksturalar + üz, 1024
python3 tools/zombies/preview.py <private Assets> /tmp/npz <çıxış Assets> şəkil.jpg [açar] --clip Zombie@Walk   # baxış
```

- `skins.py` - növlər: dəri tonu, geyim rəngləri, dişlək, cırıq və caynaq yerləri, çənənin açılması. Yeni növ = yeni sətir + `bindings.json`-da yazı + `ZombieVisual.EyeAt`
  (gözlərin yerini `make_zombies.py` çap edir). `EyeAt` sırası `bindings.json` sırasıdır.
- `Z_<Ad>_Diffuse.png`: RGB rəng, **alfa hamarlıqdır** (qan yaş, parça quru); `_Normal.png`: orijinal relyef + yara, damar, cırıq kənarı.
- `Z_<Ad>_Face.bytes`: ölü üz (sallanan çənə, dişlər, çökmüş göz və yanaq) təpə sürüşmələri kimi. `MeshTrim.Zombie` onu import vaxtı tətbiq edir, sonra modeli
  ~13 min üçbucağa endirib bir `SkinnedMeshRenderer`-ə yığır. Uyğunluq pozulsa jurnalda `üz tətbiq olunmadı` çıxır və ağız bağlı qalır.
