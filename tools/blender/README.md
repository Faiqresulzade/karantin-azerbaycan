# Blender pipeline (Addım 1)

Blender 5.3 (`pip install bpy`) ilə headless işləyir; desktop Blender-də də eyni skriptlər işləyir.

| Skript | Nə edir |
|---|---|
| `gen_textures.py` | 11 prosedural 2K PBR tekstura (Albedo, Normal, MetallicSmoothness, AO, Height) → `Assets/Art/Textures` |
| `buildings.py` | Bina generatoru: LOD0 (girintili pəncərə, daş çərçivə, karniz, eyvan, şüşəbənd), LOD1, LOD2 |
| `tex_sheet.py` | Teksturaların işıqlandırılmış önizləməsi |
| `build_props.py` | Qız Qalası + 8 prop → `Assets/Models/Props/*.fbx`, `Props_Library.blend` |
| `build_map.py data/icherisheher.osm` | OSM-dən 1:1 xəritə → `Assets/Models/Maps/Icherisheher_MVP.fbx` (+ `--no-render`) |
| `plan_view.py <blend> <png>` | Xəritənin yuxarıdan 2D planı (markerlərlə) |

```bash
python3 tools/blender/gen_textures.py Assets/Art/Textures
python3 tools/blender/build_props.py
python3 tools/blender/build_map.py data/icherisheher.osm
```

## Unity üçün adlandırma
- `Buildings_X_Y` → `_LOD0/_LOD1/_LOD2` uşaqları: Unity importda avtomatik LODGroup yaradır
- `Static_Chunk_X_Y_Props`, `Static_Ground`, `Static_CityWalls` → Static, MeshCollider, Occlusion
- `Dyn_*` → hərəkət edə bilən/aktivləşən proplar (barrikada, generator, lampa)
- `*_COL` → yalnız collider (renderer söndürülür)
- Empty-lər: `PlayerSpawn_N`, `ZombieSpawn_N`, `Generator_N`, `ZoneBarricade_*`, `BossSpawn`, `ExtractionZone`, `HelicopterLanding`, `LampLight_N`, `Cover_Room_N`

FBX: `FBX_SCALE_UNITS`, `-Z forward / Y up`, `bake_space_transform` → 1 m Blender = 1 m Unity, rotasiya 0.

## URP material xəritələri
`_Albedo` → Base Map, `_MetallicSmoothness` → Metallic Map (Source: Metallic Alpha), `_Normal` → Normal Map (Texture Type: Normal map),
`_AO` → Occlusion Map, `_Height` → Height Map (yalnız High/Ultra, parallax).

## Xəritə məntiqi (build_map.py)
- Qız Qalası və Qoşa Qala Qapısı OSM adlarından tapılır; sahə = ikisi + kənar boşluq (~190 × 350 m)
- Marşrut: küçə qrafında Dijkstra (qapı → qala, ~355 m). Zona barrikadaları 30% və 80%-də, generatorlar 45% və 65%-də
- OSM-də olmayan evlər: 0.5 m raster ilə boş sahələr 4 m hüceyrələrlə doldurulur (114 ev)
- Qonşu binaya söykənən divarlar sadə üzdür (pəncərəsiz) - görünməyən üçbucaqlara xərc yoxdur
- Proplar bina içinə düşməsin deyə hər yerləşdirmə poliqonlarla yoxlanır
