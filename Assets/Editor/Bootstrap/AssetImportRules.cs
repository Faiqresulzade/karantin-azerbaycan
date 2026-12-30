// Baku Quarantine - tekstur və model import qaydaları (paketdən asılı deyil).
using UnityEditor;
using UnityEngine;

namespace BakuQuarantine.EditorTools
{
    public class AssetImportRules : AssetPostprocessor
    {
        // qaydalar dəyişəndə artır: CI-dakı Library keşində köhnə ayarlarla import olunmuş fayllar yenidən import olunur
        public override uint GetVersion() => 8;

        void OnPreprocessTexture()
        {
            if (assetPath.StartsWith("Assets/Resources/UI/KeyArt/"))
            {
                // menyu/yükləmə fonu (ShotCapture.CaptureKeyArt): tam ekran kadr - 2048, sıxılmış (ASTC), mipmapsiz
                var ka = (TextureImporter)assetImporter;
                ka.textureType = TextureImporterType.Default;
                ka.mipmapEnabled = false;
                ka.sRGBTexture = true;
                ka.alphaSource = TextureImporterAlphaSource.None;
                ka.filterMode = FilterMode.Bilinear;
                ka.wrapMode = TextureWrapMode.Clamp;
                ka.npotScale = TextureImporterNPOTScale.None;
                ka.textureCompression = TextureImporterCompression.CompressedHQ;
                ka.maxTextureSize = 2048;
                ka.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                {
                    name = "Android", overridden = true, maxTextureSize = 2048,
                    format = TextureImporterFormat.ASTC_5x5, compressionQuality = 80,
                });
                return;
            }
            if (assetPath.StartsWith("Assets/Resources/UI/"))
            {
                // UI ikonları və silah siluetləri (tools/ui/icons.py): sprite, mipmapsiz, kəskin alfa
                var ui = (TextureImporter)assetImporter;
                ui.textureType = TextureImporterType.Sprite;
                ui.spriteImportMode = SpriteImportMode.Single;
                ui.mipmapEnabled = false;
                ui.alphaIsTransparency = true;
                ui.filterMode = FilterMode.Bilinear;
                ui.wrapMode = TextureWrapMode.Clamp;
                ui.textureCompression = TextureImporterCompression.Uncompressed;
                ui.maxTextureSize = 512;
                return;
            }
            if (assetPath.StartsWith("Assets/Art/Icon/"))
            {
                // tətbiqin ikonu (tools/store/icon.py): sıxılmır, kiçildilmiş nüsxələri build vaxtı Unity özü çıxarır
                var ic = (TextureImporter)assetImporter;
                ic.mipmapEnabled = false; ic.alphaIsTransparency = true; ic.wrapMode = TextureWrapMode.Clamp; ic.npotScale = TextureImporterNPOTScale.None;
                ic.textureCompression = TextureImporterCompression.Uncompressed; ic.maxTextureSize = 1024;
                return;
            }
            if (assetPath.StartsWith("Assets/Imported/")) { ImportedTexture(); return; }
            if (assetPath.StartsWith("Assets/Resources/Town/")) { SurfaceArray(); return; }
            if (!assetPath.StartsWith("Assets/Art/Textures/"))
                return;
            var ti = (TextureImporter)assetImporter;
            var file = System.IO.Path.GetFileNameWithoutExtension(assetPath);

            ti.mipmapEnabled = true;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 4;
            ti.maxTextureSize = 2048;
            ti.wrapMode = TextureWrapMode.Repeat;
            bool weapon = assetPath.StartsWith("Assets/Art/Textures/Weapons/");  // birinci şəxs silahlar: PC 2K, Android 1K
            bool model = weapon || assetPath.StartsWith("Assets/Art/Textures/Assets/");   // xarici model teksturaları (UV atlas)
            if (model && !weapon) ti.maxTextureSize = 1024;                        // mobil: model başına 1K kifayətdir

            if (file.EndsWith("_Normal"))
            {
                ti.textureType = TextureImporterType.NormalMap;
            }
            else if (file.EndsWith("_MetallicSmoothness") || file.EndsWith("_AO") || file.EndsWith("_Height"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = false;
                ti.alphaSource = file.EndsWith("_MetallicSmoothness") ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            }
            else
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                bool alpha = file == "T_Weeds_Albedo" || file == "T_Blood_Albedo" || file.EndsWith("_AlbedoCut");   // alfa-kəsik ot, qan decal, model şüşə/yarpaq
                ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                ti.alphaIsTransparency = alpha;
                if (alpha && !model) ti.wrapMode = TextureWrapMode.Clamp;
            }

            // Android: ASTC 6x6 (keyfiyyət/ölçü balansı). Aşağı səviyyələr QualitySettings-də mipmap limiti ilə kiçilir.
            // Ölçü TextureBudget-dəndir: modelin üstündə ekranın göstərə biləcəyindən sıx olan teksturalar kiçildilir.
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = TextureBudget.SizeOf(file, model ? 1024 : 2048),
                format = TextureImporterFormat.ASTC_6x6,
                compressionQuality = 50,
            });
        }

        /// <summary>Şəhər səthinin yaxın planı (tools/textures/town_surface.py): yan-yana 8 kvadrat -> 512 px-lik Texture2DArray, xətti rəng.
        /// Dənəni bütün səviyyələr yükləyir (Low-da mip həddinə görə 256 px, 0.45 MB), hörgü xəritəsini yalnız High/Ultra (World/TownSurface.cs). ASTC 5x5: hərəsi 1.8 MB.</summary>
        void SurfaceArray()
        {
            var ti = (TextureImporter)assetImporter; var s = new TextureImporterSettings(); ti.ReadTextureSettings(s);
            s.textureType = TextureImporterType.Default; s.textureShape = TextureImporterShape.Texture2DArray; s.flipbookColumns = 8; s.flipbookRows = 1;
            s.sRGBTexture = false; s.alphaSource = TextureImporterAlphaSource.FromInput; s.alphaIsTransparency = false; s.npotScale = TextureImporterNPOTScale.None;
            s.readable = false; s.mipmapEnabled = true; s.filterMode = FilterMode.Bilinear; s.aniso = 4; s.wrapMode = TextureWrapMode.Repeat;
            ti.SetTextureSettings(s); ti.maxTextureSize = 4096;                       // 4096 = 8 x 512: mənbənin eni, hər kvadrat 512 qalır
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 4096, format = TextureImporterFormat.ASTC_5x5, compressionQuality = 80 });
        }

        /// <summary>Hazır paketlər (Mixamo, Asset Store): Unity-nin standart ayarı Android-də ETC2 idi - şəffaflığı olan tekstura piksel
        /// başına 8 bit, olmayan 4 bit tuturdu (1.0.64-də 130 MB). ASTC 6x6 hər ikisində 3.6 bitdir və keyfiyyəti yaxşıdır.
        /// Növ (normal, sRGB) paketin öz .meta faylında və AssetPipeline-da qalır, burada yalnız format və ölçü verilir.</summary>
        void ImportedTexture()
        {
            var ti = (TextureImporter)assetImporter;
            var p = ti.GetPlatformTextureSettings("Android");
            p.overridden = true; p.format = TextureImporterFormat.ASTC_6x6; p.compressionQuality = 50;
            p.maxTextureSize = TextureBudget.SizeOf(System.IO.Path.GetFileNameWithoutExtension(assetPath), ti.maxTextureSize);
            ti.SetPlatformTextureSettings(p);
        }

        // Resources/Audio: SFX yaddaşda açılır (gecikməsiz), musiqi/atmosfer axınla (yaddaş), hamısı Vorbis
        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Audio/")) return;
            var ai = (AudioImporter)assetImporter;
            bool music = assetPath.StartsWith("Assets/Resources/Audio/Music/");
            ai.forceToMono = !music;
            ai.loadInBackground = music;
            var s = ai.defaultSampleSettings;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = music ? 0.45f : 0.6f;
            s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            s.preloadAudioData = !music;
            ai.defaultSampleSettings = s;
        }

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Models/"))
                return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;
            mi.useFileScale = true;           // Blender FBX_SCALE_UNITS: 1 m = 1 vahid
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.isReadable = false;
            // APK ölçüsü: xarici modellər (kiçik obyektlər) - orta sıxılma; xəritələr (böyük koordinatlar) - aşağı
            bool weapon = assetPath.StartsWith("Assets/Models/Weapons/");     // birinci şəxs: kameraya çox yaxın, sıxılma artefaktı olmasın
            mi.meshCompression = weapon ? ModelImporterMeshCompression.Off
                : assetPath.StartsWith("Assets/Models/Assets/") ? ModelImporterMeshCompression.Medium : ModelImporterMeshCompression.Low;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            bool ext = assetPath.StartsWith("Assets/Models/Assets/");          // yüksək poliqonlu xarici modellər: light probe ilə
            mi.generateSecondaryUV = !ext && !weapon;    // baked GI (lightmap) üçün UV2 (silahlar dinamikdir)
            mi.secondaryUVHardAngle = 88f;
            mi.secondaryUVPackMargin = 4f;
            if (assetPath.StartsWith("Assets/Models/Maps/"))      // böyük birləşdirilmiş meshlər: parçalar arasında 2 teksel boşluq (qonşu parçanın işığı keçməsin)
            {
                mi.secondaryUVMarginMethod = ModelImporterSecondaryUVMarginMethod.Calculate;
                mi.secondaryUVMinLightmapResolution = 2f; mi.secondaryUVMinObjectScale = 1f;
            }
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        }
    }
}
