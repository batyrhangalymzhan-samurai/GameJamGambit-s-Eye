using System;
using System.Collections.Generic;
using System.IO;
using Horse.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

internal static class ConfigureArtAssets
{
    const string ModelsRoot = "Assets/_Project/Art/Models";
    const string ResourcesDir = "Assets/_Project/Scenes/DefaultTheme/Resources";
    const string BackgroundsDir = ResourcesDir + "/Backgrounds";
    const string DuskPath = ResourcesDir + "/Dusk.asset";
    const string DungeonPath = ResourcesDir + "/Dungeon.asset";
    const string DreamMimicPath = ModelsRoot + "/SM_Tile_Mimic_Dream_Eyelid.fbx";
    const string DreamPath = ResourcesDir + "/Dream.asset";
    const string ParrishBgPath = BackgroundsDir + "/Parrish.asset";
    const string RideScenePath = "Assets/_Project/Scenes/Ride.unity";
    const string SettingsDir = "Assets/_Project/Settings";
    const string UrpAssetPath = SettingsDir + "/HorseURPAsset.asset";
    const string UrpRendererPath = SettingsDir + "/HorseURPRenderer.asset";
    const string DungeonVolumeProfilePath = SettingsDir + "/HorsePostProcessProfile.asset";
    const string DreamVolumeProfilePath = SettingsDir + "/HorseDreamPostProcessProfile.asset";
    const string MaterialsDir = "Assets/_Project/Scenes/DefaultTheme/Materials";
    const string LightPoolShaderPath = MaterialsDir + "/RideLightPool.shader";
    const string BlobShadowShaderPath = MaterialsDir + "/RideBlobShadow.shader";
    const string JellyShaderPath = MaterialsDir + "/RideJelly.shader";
    const string ParrishSkyShaderPath = MaterialsDir + "/ParrishSky.shader";
    const string PainterlyCloudShaderPath = MaterialsDir + "/PainterlyCloud.shader";
    const string DreamIslandShaderPath = MaterialsDir + "/DreamIsland.shader";
    const string DreamMimicEyeShaderPath = MaterialsDir + "/DreamMimicEye.shader";
    const string SurfaceShaderPath = MaterialsDir + "/RideSurface.shader";
    const string MenuMusicPath = "Assets/_Project/Audio/MainMenuTheme.wav";

    static readonly string[] StaticModels =
    {
        "SM_Tile_Floor_00.fbx",
        "SM_Tile_Floor_01.fbx",
        "SM_Tile_Floor_02.fbx",
        "SM_Tile_Floor_03.fbx",
        "SM_Tile_Soft.fbx",
        "SM_Tile_Rune.fbx",
        "SM_Wall.fbx",
        "SM_Torch.fbx",
        "SM_Column.fbx",
        "SM_Bridge_Edge.fbx",
        "SM_Sarcophagus.fbx",
        "SM_Cloud_01.fbx",
        "SM_Cloud_02.fbx",
        "SM_Cloud_03.fbx",
        "SM_Cloud_04.fbx",
        "SM_Island_01.fbx",
        "SM_Island_02.fbx",
        "SM_Island_03.fbx",
        "SM_LevelIsland.fbx",
        "SM_LevelIsland_Boss.fbx",
        "SM_LevelPath.fbx",
        "SM_Star.fbx"
    };

    public static void ConfigureAndWire()
    {
        VolumeProfile dungeonPostProfile = EnsureDungeonPostProcessProfile();
        VolumeProfile dreamPostProfile = EnsureDreamPostProcessProfile();
        EnsureUrpPipeline(dreamPostProfile);

        foreach (string file in StaticModels)
        {
            string p = $"{ModelsRoot}/{file}";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(p) != null || AssetImporter.GetAtPath(p) != null)
                ConfigureImporter(p, animated: false);
        }

        string mimicPath = $"{ModelsRoot}/SM_Tile_Mimic.fbx";
        ConfigureImporter(mimicPath, animated: true);
        ConfigureImporter(DreamMimicPath, animated: true);

        string knightPath = $"{ModelsRoot}/SM_Knight.fbx";
        bool hasKnight = AssetImporter.GetAtPath(knightPath) != null;
        if (hasKnight)
            ConfigureImporter(knightPath, animated: true);

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        Shader lightPoolShader = RequireShader(LightPoolShaderPath);
        Shader blobShadowShader = RequireShader(BlobShadowShaderPath);
        Shader jellyShader = RequireShader(JellyShaderPath);
        Shader parrishSkyShader = RequireShader(ParrishSkyShaderPath);
        Shader cloudShader = RequireShader(PainterlyCloudShaderPath);
        Shader islandShader = RequireShader(DreamIslandShaderPath);
        Shader dreamEyeShader = RequireShader(DreamMimicEyeShaderPath);
        Shader surfaceShader = RequireShader(SurfaceShaderPath);

        EnsureAlwaysIncludedShaders(surfaceShader, lightPoolShader, blobShadowShader, jellyShader, parrishSkyShader, cloudShader, islandShader, dreamEyeShader);

        // 1. Ensure Backgrounds/Parrish.asset (switchable BackgroundTheme with Blender clouds & floating islands)
        BackgroundTheme parrishBg = EnsureParrishBackground(parrishSkyShader, cloudShader, islandShader);
        AudioClip menuMusic = ConfigureMenuMusicClip();

        // 2. Preserve legacy Dungeon theme cleanly as Dungeon.asset (migrating Dusk.asset if needed)
        ThemeData dungeon = EnsureDungeonTheme(dungeonPostProfile, lightPoolShader, blobShadowShader, jellyShader, mimicPath, knightPath, hasKnight, menuMusic);

        // 3. Create & wire the new primary Dream theme ("Surreal Chess Dream")
        ThemeData dream = EnsureDreamTheme(dungeon, parrishBg, dreamPostProfile, lightPoolShader, blobShadowShader, jellyShader, dreamEyeShader, menuMusic);

        // 4. Wire Ride.unity so Dream is the active default theme and Dungeon is the second theme
        WireRideScene(dream, dungeon);

        AssetDatabase.SaveAssets();

        Debug.Log($"[ConfigureArtAssets] Wired Dream (default) + Dungeon (second) + Parrish BackgroundTheme! " +
                  $"Pipeline='{GraphicsSettings.defaultRenderPipeline?.name}', " +
                  $"DreamPresets={dream.tilePresets?.Length ?? 0}, Mimic='{dream.mimicBiteClip?.name}', Knight='{dream.knightLandClip?.name}'");
    }

    static BackgroundTheme EnsureParrishBackground(Shader skyShader, Shader cloudShader, Shader islandShader)
    {
        if (!AssetDatabase.IsValidFolder(BackgroundsDir))
        {
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "_Project", "Scenes", "DefaultTheme", "Resources", "Backgrounds"));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        var bg = AssetDatabase.LoadAssetAtPath<BackgroundTheme>(ParrishBgPath);
        if (!bg)
        {
            bg = ScriptableObject.CreateInstance<BackgroundTheme>();
            AssetDatabase.CreateAsset(bg, ParrishBgPath);
        }

        bg.id = "parrish";
        bg.displayName = "Пэрриш";
        bg.skyShader = skyShader;
        bg.cloudShader = cloudShader;
        bg.islandShader = islandShader;

        // Wire Blender SM_Cloud_01..04 and SM_Island_01..03 sky props
        bg.cloudModels = new[]
        {
            RequireModel($"{ModelsRoot}/SM_Cloud_01.fbx"),
            RequireModel($"{ModelsRoot}/SM_Cloud_02.fbx"),
            RequireModel($"{ModelsRoot}/SM_Cloud_03.fbx"),
            RequireModel($"{ModelsRoot}/SM_Cloud_04.fbx")
        };
        bg.islandModels = new[]
        {
            RequireModel($"{ModelsRoot}/SM_Island_01.fbx"),
            RequireModel($"{ModelsRoot}/SM_Island_02.fbx"),
            RequireModel($"{ModelsRoot}/SM_Island_03.fbx")
        };

        // Refined Maxfield Parrish palette (deeper surround around board so board & knight pop cleanly!)
        bg.zenithColor = new Color32(6, 14, 62, 255);
        bg.midSkyColor = new Color32(15, 42, 110, 255);
        bg.horizonGlowColor = new Color32(204, 140, 68, 255);
        bg.sunCoreColor = new Color32(236, 198, 134, 255);
        bg.abyssSkyColor = new Color32(5, 11, 38, 255);
        bg.mimicTintColor = new Color32(36, 14, 48, 255);
        bg.horizonFogColor = new Color32(178, 138, 92, 255);

        bg.horizonHeight = 0.60f;
        bg.horizonBandWidth = 0.20f;
        bg.sunPosition = new Vector2(0.56f, 0.63f);
        bg.sunRadius = 0.34f;
        bg.painterlyGrain = 0.012f;
        bg.horizonFadeStartRow = 6.4f;
        bg.horizonAlphaStartRow = 8.8f;
        bg.horizonFadeEndRow = 11.4f;

        // Deeper painterly Parrish clouds so clouds frame the board without competing for visual focus
        bg.cloudLitColor = new Color32(188, 156, 108, 255);
        bg.cloudMidColor = new Color32(82, 98, 146, 255);
        bg.cloudShadowColor = new Color32(18, 32, 78, 255);
        bg.cloudRimColor = new Color32(214, 174, 108, 255);
        bg.cloudOpacity = 1.0f;
        bg.cloudDriftSpeed = 0.28f;
        bg.cloudParallax = 0.48f;
        bg.cloudClusterCount = 7;
        bg.cloudSeed = 1922;

        // Floating garden terrace islands (SM_Island_01..03) seated deeper in atmospheric perspective
        bg.islandTopColor = new Color32(114, 110, 88, 255);
        bg.islandRockColor = new Color32(22, 36, 76, 255);
        bg.islandShadowColor = new Color32(8, 14, 40, 255);
        bg.islandRimColor = new Color32(202, 160, 96, 255);
        bg.islandParallax = 0.34f;
        bg.islandCount = 4;

        // Warm raking golden-hour directional key light (30 deg pitch, 112 deg yaw: crisp lit vs cool-shadow planes!)
        bg.keyLightColor = new Color32(255, 212, 140, 255);
        bg.keyLightIntensity = 1.54f;
        bg.keyLightAngles = new Vector3(30f, 112f, 0f);
        bg.ambientSkyColor = new Color32(34, 62, 138, 255);
        bg.ambientEquatorColor = new Color32(172, 128, 86, 255);
        bg.ambientGroundColor = new Color32(12, 20, 56, 255);
        bg.envZenithColor = new Color32(16, 48, 124, 255);
        bg.envHorizonColor = new Color32(206, 152, 82, 255);
        bg.envNadirColor = new Color32(8, 16, 48, 255);
        bg.fogStartDistance = 20.0f;
        bg.fogEndDistance = 38.0f;

        EditorUtility.SetDirty(bg);
        return bg;
    }

    static AudioClip ConfigureMenuMusicClip()
    {
        var importer = AssetImporter.GetAtPath(MenuMusicPath) as AudioImporter;
        if (importer)
        {
            var settings = importer.defaultSampleSettings;
            bool dirty = false;
            if (settings.loadType != AudioClipLoadType.CompressedInMemory)
            {
                settings.loadType = AudioClipLoadType.CompressedInMemory;
                dirty = true;
            }
            if (settings.compressionFormat != AudioCompressionFormat.Vorbis)
            {
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                dirty = true;
            }
            if (Mathf.Abs(settings.quality - 0.72f) > 0.01f)
            {
                settings.quality = 0.72f;
                dirty = true;
            }
            if (!importer.loadInBackground)
            {
                importer.loadInBackground = true;
                dirty = true;
            }
            if (dirty)
            {
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
        }
        return AssetDatabase.LoadAssetAtPath<AudioClip>(MenuMusicPath);
    }

    static ThemeData EnsureDungeonTheme(VolumeProfile postProfile, Shader lightPoolShader, Shader blobShadowShader, Shader jellyShader,
        string mimicPath, string knightPath, bool hasKnight, AudioClip menuMusic)
    {
        var dungeon = AssetDatabase.LoadAssetAtPath<ThemeData>(DungeonPath);
        if (!dungeon)
        {
            var legacyDusk = AssetDatabase.LoadAssetAtPath<ThemeData>(DuskPath);
            if (legacyDusk)
            {
                string err = AssetDatabase.RenameAsset(DuskPath, "Dungeon");
                if (!string.IsNullOrEmpty(err))
                    throw new Exception($"Could not rename Dusk.asset to Dungeon.asset: {err}");
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                dungeon = AssetDatabase.LoadAssetAtPath<ThemeData>(DungeonPath);
            }
        }
        if (!dungeon)
        {
            dungeon = ScriptableObject.CreateInstance<ThemeData>();
            AssetDatabase.CreateAsset(dungeon, DungeonPath);
        }

        dungeon.themeName = "Dungeon";
        dungeon.floatingBoard = false;
        dungeon.checkerboardTiles = false;
        dungeon.useJellyTiles = false;
        dungeon.useGoldenDiamondMarks = false;
        dungeon.cameraPitchDeg = 56f;
        dungeon.cameraSideMargin = 0.82f;
        dungeon.backgroundTheme = null;

        string floor00Path = $"{ModelsRoot}/SM_Tile_Floor_00.fbx";
        dungeon.intactFloorTileModel = AssetDatabase.LoadAssetAtPath<GameObject>(floor00Path);
        dungeon.floorTileModels = new[]
        {
            RequireModel($"{ModelsRoot}/SM_Tile_Floor_01.fbx"),
            RequireModel($"{ModelsRoot}/SM_Tile_Floor_02.fbx"),
            RequireModel($"{ModelsRoot}/SM_Tile_Floor_03.fbx")
        };
        dungeon.runeTileModel = RequireModel($"{ModelsRoot}/SM_Tile_Rune.fbx");
        dungeon.mimicTileModel = RequireModel(mimicPath);
        dungeon.wallModel = RequireModel($"{ModelsRoot}/SM_Wall.fbx");
        dungeon.torchModel = RequireModel($"{ModelsRoot}/SM_Torch.fbx");
        dungeon.columnModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/SM_Column.fbx");
        dungeon.bridgeEdgeModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/SM_Bridge_Edge.fbx");
        dungeon.sarcophagusModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/SM_Sarcophagus.fbx");
        dungeon.mimicBiteClip = FindAnimationClip(mimicPath, "A_Mimic_Bite");
        dungeon.postProcessProfile = postProfile;
        dungeon.lightPoolShader = lightPoolShader;
        dungeon.blobShadowShader = blobShadowShader;
        dungeon.jellyTileShader = jellyShader;

        if (!dungeon.mimicBiteClip)
            throw new Exception($"AnimationClip 'A_Mimic_Bite' not found inside {mimicPath}");

        if (hasKnight)
        {
            dungeon.horseModel = RequireModel(knightPath);
            dungeon.knightLandClip = FindAnimationClip(knightPath, "A_Knight_Land");
            if (!dungeon.knightLandClip)
                throw new Exception($"AnimationClip 'A_Knight_Land' not found inside {knightPath}");
        }

        // Classic Dungeon palette (preserved intact as second theme)
        dungeon.background = new Color32(10, 22, 29, 255);
        dungeon.fogColor = new Color32(11, 27, 36, 255);
        dungeon.fogMimicColor = new Color32(28, 13, 28, 255);
        dungeon.dark = new Color32(26, 44, 52, 255);
        dungeon.lightTile = new Color32(42, 65, 74, 255);
        dungeon.stoneColor = new Color32(43, 66, 75, 255);
        dungeon.stoneDarkColor = new Color32(10, 19, 24, 255);
        dungeon.ivory = new Color32(246, 232, 200, 255);
        dungeon.mint = new Color32(108, 255, 214, 255);
        dungeon.amber = new Color32(255, 177, 70, 255);
        dungeon.danger = new Color32(255, 72, 76, 255);
        dungeon.bluffGlow = new Color32(209, 164, 255, 255);
        dungeon.fleshColor = new Color32(184, 46, 59, 255);
        dungeon.throatColor = new Color32(28, 7, 14, 255);
        dungeon.eyeColor = new Color32(255, 169, 58, 255);
        dungeon.woodColor = new Color32(94, 62, 38, 255);
        dungeon.metalColor = new Color32(66, 74, 79, 255);
        dungeon.clothColor = new Color32(46, 33, 24, 255);
        dungeon.flameColor = new Color32(63, 224, 196, 255);
        dungeon.flameCoreColor = new Color32(239, 255, 252, 255);
        dungeon.glowColor = new Color32(63, 224, 196, 255);
        dungeon.trimColor = new Color32(217, 164, 65, 255);
        dungeon.waxColor = new Color32(236, 224, 200, 255);
        dungeon.candleFlameColor = new Color32(255, 177, 59, 255);
        dungeon.torchWarmGlow = new Color32(255, 168, 68, 255);
        dungeon.torchCoolGlow = new Color32(63, 224, 196, 255);
        dungeon.knightBodyColor = new Color32(243, 233, 214, 255);
        dungeon.knightAccentColor = new Color32(233, 180, 76, 255);
        dungeon.knightRimColor = new Color32(170, 255, 238, 255);

        dungeon.hudTopBackdrop = new Color(0.039f, 0.086f, 0.114f, 1.0f);
        dungeon.hudPanelColor = new Color(0.054f, 0.110f, 0.140f, 1.0f);
        dungeon.hudTrackColor = new Color(0.170f, 0.280f, 0.310f, 1.0f);
        dungeon.hudButtonBg = new Color(0.065f, 0.140f, 0.175f, 1.0f);
        dungeon.hudButtonAltBg = new Color(0.140f, 0.130f, 0.090f, 1.0f);
        dungeon.hudDividerColor = new Color(0.133f, 0.215f, 0.247f, 1.0f);
        dungeon.hudTutorialBg = new Color(0.035f, 0.090f, 0.130f, 1.0f);

        dungeon.sunlight = new Color32(212, 234, 244, 255);
        dungeon.intensity = 1.18f;
        dungeon.lightAngles = new Vector3(54, -28, 0);
        if (menuMusic) dungeon.menuMusic = menuMusic;

        if (dungeon.juice == null || dungeon.juice.jumpArcHeight <= .01f)
            dungeon.juice = JuiceSettings.CreateDefault();

        EditorUtility.SetDirty(dungeon);
        return dungeon;
    }

    static ThemeData EnsureDreamTheme(ThemeData sharedSource, BackgroundTheme parrishBg,
        VolumeProfile dreamPostProfile, Shader lightPoolShader, Shader blobShadowShader, Shader jellyShader, Shader dreamEyeShader, AudioClip menuMusic)
    {
        var dream = AssetDatabase.LoadAssetAtPath<ThemeData>(DreamPath);
        if (!dream)
        {
            dream = ScriptableObject.CreateInstance<ThemeData>();
            AssetDatabase.CreateAsset(dream, DreamPath);
        }

        dream.themeName = "Dream";
        dream.floatingBoard = true;
        dream.checkerboardTiles = true;
        dream.useJellyTiles = true;
        dream.useGoldenDiamondMarks = true;
        dream.cameraPitchDeg = 51f;
        dream.cameraSideMargin = 1.12f;
        dream.backgroundTheme = parrishBg;

        // Live-switchable tile material presets ("Желе (оба цвета)" default + "Чёрное желе + белый мёд")
        dream.tilePresets = new[]
        {
            TileMaterialPreset.CreateJellyBoth(),
            TileMaterialPreset.CreateBlackJellyWhiteHoney()
        };
        dream.defaultTilePresetIndex = 0;

        dream.softTileModel = RequireModel($"{ModelsRoot}/SM_Tile_Soft.fbx");
        dream.levelIslandModel = RequireModel($"{ModelsRoot}/SM_LevelIsland.fbx");
        dream.levelIslandBossModel = RequireModel($"{ModelsRoot}/SM_LevelIsland_Boss.fbx");
        dream.levelPathModel = RequireModel($"{ModelsRoot}/SM_LevelPath.fbx");
        dream.levelStarModel = RequireModel($"{ModelsRoot}/SM_Star.fbx");
        dream.horseModel = sharedSource.horseModel;
        dream.knightLandClip = sharedSource.knightLandClip;
        dream.mimicTileModel = RequireModel(DreamMimicPath);
        dream.mimicBiteClip = FindAnimationClip(DreamMimicPath, "A_Mimic_Bite");
        if (!dream.mimicBiteClip)
            throw new Exception($"AnimationClip 'A_Mimic_Bite' not found inside {DreamMimicPath}");

        // Clear dungeon architecture references (floating board in the sky!)
        dream.intactFloorTileModel = null;
        dream.floorTileModels = Array.Empty<GameObject>();
        dream.runeTileModel = null;
        dream.wallModel = null;
        dream.torchModel = null;
        dream.columnModel = null;
        dream.bridgeEdgeModel = null;
        dream.sarcophagusModel = null;

        // Shared base materials & audio clips
        dream.tileDark = sharedSource.tileDark;
        dream.tileLight = sharedSource.tileLight;
        dream.riderMaterial = sharedSource.riderMaterial;
        dream.highlightMaterial = sharedSource.highlightMaterial;
        dream.forkMaterial = sharedSource.forkMaterial;
        dream.inkMaterial = sharedSource.inkMaterial;
        dream.runeMaterial = sharedSource.runeMaterial;
        dream.postProcessProfile = dreamPostProfile;
        dream.lightPoolShader = lightPoolShader;
        dream.blobShadowShader = blobShadowShader;
        dream.jellyTileShader = jellyShader;
        dream.dreamMimicEyeShader = dreamEyeShader;

        dream.jump = sharedSource.jump;
        dream.land = sharedSource.land;
        dream.read = sharedSource.read;
        dream.fooledSound = sharedSource.fooledSound;
        dream.bluffSound = sharedSource.bluffSound;
        dream.end = sharedSource.end;
        dream.mimicEnter = sharedSource.mimicEnter;
        dream.menuMusic = menuMusic ? menuMusic : sharedSource.menuMusic;

        // Dream Palette (Vision v1: Maxfield Parrish cobalt + warm gold, ZERO turquoise!)
        dream.background = new Color32(12, 28, 84, 255);
        dream.fogColor = parrishBg.horizonFogColor;
        dream.fogMimicColor = new Color32(58, 28, 72, 255);
        dream.dark = new Color32(20, 26, 44, 255);
        dream.lightTile = new Color32(242, 239, 232, 255);
        dream.stoneColor = new Color32(24, 30, 48, 255);
        dream.stoneDarkColor = new Color32(12, 16, 30, 255);
        dream.ivory = new Color32(248, 238, 214, 255);
        dream.mint = new Color32(255, 228, 146, 255);          // Warm sunlit champagne-gold highlights & L-trajectory
        dream.amber = new Color32(255, 186, 62, 255);          // Radiant golden diamond marks & fooled feedback
        dream.danger = new Color32(255, 76, 86, 255);
        dream.bluffGlow = new Color32(220, 174, 255, 255);
        dream.fleshColor = new Color32(160, 68, 86, 255);      // Dream Eyelid Mimic: velvety dusty rose-mulberry eyelid lip (#A04456)
        dream.throatColor = new Color32(56, 21, 38, 255);      // Dream Eyelid Mimic: deep oxblood-plum limbal ring & inner lid (#381526)
        dream.eyeColor = new Color32(238, 146, 36, 255);       // Dream Eyelid Mimic: luminous jewel-amber iris (#EA902A)
        dream.woodColor = new Color32(94, 62, 38, 255);
        dream.metalColor = new Color32(66, 74, 79, 255);
        dream.clothColor = new Color32(46, 33, 24, 255);
        dream.flameColor = new Color32(255, 206, 112, 255);
        dream.flameCoreColor = new Color32(255, 248, 224, 255);
        dream.glowColor = new Color32(255, 210, 120, 255);
        dream.trimColor = new Color32(236, 190, 82, 255);
        dream.waxColor = new Color32(242, 232, 210, 255);
        dream.candleFlameColor = new Color32(255, 188, 74, 255);
        dream.torchWarmGlow = new Color32(255, 188, 86, 255);
        dream.torchCoolGlow = new Color32(255, 224, 142, 255);
        dream.knightBodyColor = new Color32(244, 236, 220, 255);   // Luminous carved warm ivory bone (pops against cool cobalt shadow!)
        dream.knightAccentColor = new Color32(236, 182, 74, 255);  // Rich brushed 22k gold
        dream.knightRimColor = new Color32(255, 226, 152, 255);    // Warm golden sunlit backlight rim

        // Translucent Parrish cobalt-glass + gold HUD (zero turquoise!)
        dream.hudTopBackdrop = new Color(0.045f, 0.100f, 0.285f, 0.72f);
        dream.hudPanelColor = new Color(0.055f, 0.115f, 0.315f, 0.86f);
        dream.hudTrackColor = new Color(0.165f, 0.255f, 0.505f, 0.90f);
        dream.hudButtonBg = new Color(0.085f, 0.165f, 0.400f, 0.90f);
        dream.hudButtonAltBg = new Color(0.285f, 0.185f, 0.065f, 0.92f);
        dream.hudDividerColor = new Color(0.865f, 0.700f, 0.375f, 0.65f);
        dream.hudTutorialBg = new Color(0.055f, 0.115f, 0.320f, 0.92f);

        dream.sunlight = parrishBg.keyLightColor;
        dream.intensity = parrishBg.keyLightIntensity;
        dream.lightAngles = parrishBg.keyLightAngles;

        if (dream.juice == null || dream.juice.jumpArcHeight <= .01f)
            dream.juice = JuiceSettings.CreateDefault();

        dream.energy = sharedSource.energy;
        dream.score = sharedSource.score;
        dream.summary = sharedSource.summary;
        dream.restart = sharedSource.restart;
        dream.predicted = sharedSource.predicted;
        dream.fooled = sharedSource.fooled;
        dream.bluff = sharedSource.bluff;

        EditorUtility.SetDirty(dream);
        return dream;
    }

    static void WireRideScene(ThemeData dream, ThemeData dungeon)
    {
        var scene = EditorSceneManager.OpenScene(RideScenePath, OpenSceneMode.Single);
        var game = UnityEngine.Object.FindFirstObjectByType<HorseGame>();
        if (!game)
            throw new Exception($"HorseGame component not found in {RideScenePath}");

        var so = new SerializedObject(game);
        so.FindProperty("theme").objectReferenceValue = dream;
        so.FindProperty("secondaryTheme").objectReferenceValue = dungeon;
        so.FindProperty("backgroundOverride").objectReferenceValue = null;
        so.FindProperty("tilePresetIndex").intValue = 0;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(game);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void EnsureAlwaysIncludedShaders(params Shader[] shaders)
    {
        var graphicsSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (graphicsSettings == null || graphicsSettings.Length == 0) return;
        var so = new SerializedObject(graphicsSettings[0]);
        var listProp = so.FindProperty("m_AlwaysIncludedShaders");
        if (listProp == null) return;

        foreach (var sh in shaders)
        {
            if (!sh) continue;
            bool exists = false;
            for (int i = 0; i < listProp.arraySize; i++)
            {
                if (listProp.GetArrayElementAtIndex(i).objectReferenceValue == sh)
                {
                    exists = true;
                    break;
                }
            }
            if (!exists)
            {
                int idx = listProp.arraySize;
                listProp.InsertArrayElementAtIndex(idx);
                listProp.GetArrayElementAtIndex(idx).objectReferenceValue = sh;
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void EnsureUrpPipeline(VolumeProfile postProfile)
    {
        if (!AssetDatabase.IsValidFolder(SettingsDir))
        {
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "_Project", "Settings"));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(UrpRendererPath);
        if (!rendererData)
        {
            rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData, UrpRendererPath);
        }

        var ppData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
            "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
        if (!ppData)
            throw new Exception("Could not load URP PostProcessData.asset");
        rendererData.postProcessData = ppData;
        var rendSo = new SerializedObject(rendererData);
        SetIntProp(rendSo, "m_IntermediateTextureMode", 0); // Auto: avoid forced fullscreen blit pass on mobile!
        rendSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(rendererData);

        var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
        if (!urpAsset)
        {
            urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(urpAsset, UrpAssetPath);
        }

        urpAsset.supportsHDR = true;
        urpAsset.msaaSampleCount = 1;
        urpAsset.renderScale = 1f;
        urpAsset.supportsCameraDepthTexture = false;
        urpAsset.supportsCameraOpaqueTexture = false;
        urpAsset.useSRPBatcher = true;
        urpAsset.maxAdditionalLightsCount = 0;

        var so = new SerializedObject(urpAsset);
        SetBoolProp(so, "m_MainLightShadowsSupported", false);
        SetBoolProp(so, "m_AdditionalLightShadowsSupported", false);
        SetIntProp(so, "m_MainLightRenderingMode", (int)LightRenderingMode.PerPixel);
        SetIntProp(so, "m_AdditionalLightsRenderingMode", (int)LightRenderingMode.Disabled);
        SetIntProp(so, "m_AdditionalLightsPerObjectLimit", 0);
        SetIntProp(so, "m_ColorGradingMode", (int)ColorGradingMode.HighDynamicRange);
        SetIntProp(so, "m_ColorGradingLutSize", 16);
        var volProp = so.FindProperty("m_VolumeProfile");
        if (volProp != null) volProp.objectReferenceValue = postProfile;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(urpAsset);

        GraphicsSettings.defaultRenderPipeline = urpAsset;
        int prevQuality = QualitySettings.GetQualityLevel();
        for (int q = 0; q < QualitySettings.names.Length; q++)
        {
            QualitySettings.SetQualityLevel(q, false);
            QualitySettings.renderPipeline = urpAsset;
        }
        QualitySettings.SetQualityLevel(prevQuality, false);
        AssetDatabase.SaveAssets();
    }

    static VolumeProfile EnsureDungeonPostProcessProfile()
    {
        if (!AssetDatabase.IsValidFolder(SettingsDir))
        {
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "_Project", "Settings"));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DungeonVolumeProfilePath);
        if (!profile)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, DungeonVolumeProfilePath);
        }

        profile.components.RemoveAll(c => c == null);

        var bloom = GetOrAddVolumeComponent<Bloom>(profile);
        bloom.active = true;
        bloom.threshold.overrideState = true;
        bloom.threshold.value = 0.90f;
        bloom.intensity.overrideState = true;
        bloom.intensity.value = 0.62f;
        bloom.scatter.overrideState = true;
        bloom.scatter.value = 0.66f;
        bloom.clamp.overrideState = true;
        bloom.clamp.value = 6f;
        bloom.highQualityFiltering.overrideState = true;
        bloom.highQualityFiltering.value = false;
        bloom.downscale.overrideState = true;
        bloom.downscale.value = BloomDownscaleMode.Quarter;
        bloom.maxIterations.overrideState = true;
        bloom.maxIterations.value = 1;

        var tone = GetOrAddVolumeComponent<Tonemapping>(profile);
        tone.active = true;
        tone.mode.overrideState = true;
        tone.mode.value = TonemappingMode.ACES;

        var grade = GetOrAddVolumeComponent<ColorAdjustments>(profile);
        grade.active = true;
        grade.postExposure.overrideState = true;
        grade.postExposure.value = 0.16f;
        grade.contrast.overrideState = true;
        grade.contrast.value = 14f;
        grade.colorFilter.overrideState = true;
        grade.colorFilter.value = new Color(0.93f, 0.985f, 1.03f, 1f);
        grade.saturation.overrideState = true;
        grade.saturation.value = 10f;

        var vig = GetOrAddVolumeComponent<Vignette>(profile);
        vig.active = true;
        vig.color.overrideState = true;
        vig.color.value = new Color(0.02f, 0.06f, 0.09f, 1f);
        vig.intensity.overrideState = true;
        vig.intensity.value = 0.28f;
        vig.smoothness.overrideState = true;
        vig.smoothness.value = 0.44f;

        EditorUtility.SetDirty(bloom);
        EditorUtility.SetDirty(tone);
        EditorUtility.SetDirty(grade);
        EditorUtility.SetDirty(vig);
        EditorUtility.SetDirty(profile);
        return profile;
    }

    static VolumeProfile EnsureDreamPostProcessProfile()
    {
        if (!AssetDatabase.IsValidFolder(SettingsDir))
        {
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "_Project", "Settings"));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DreamVolumeProfilePath);
        if (!profile)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, DreamVolumeProfilePath);
        }

        profile.components.RemoveAll(c => c == null);

        // Soft dreamy painterly Bloom (golden diamond marks, sunlit horizon halo, wet jelly glints)
        var bloom = GetOrAddVolumeComponent<Bloom>(profile);
        bloom.active = true;
        bloom.threshold.overrideState = true;
        bloom.threshold.value = 0.88f;
        bloom.intensity.overrideState = true;
        bloom.intensity.value = 0.48f;
        bloom.scatter.overrideState = true;
        bloom.scatter.value = 0.72f;
        bloom.clamp.overrideState = true;
        bloom.clamp.value = 5f;
        bloom.highQualityFiltering.overrideState = true;
        bloom.highQualityFiltering.value = false;
        bloom.downscale.overrideState = true;
        bloom.downscale.value = BloomDownscaleMode.Quarter;
        bloom.maxIterations.overrideState = true;
        bloom.maxIterations.value = 1;

        var tone = GetOrAddVolumeComponent<Tonemapping>(profile);
        tone.active = true;
        tone.mode.overrideState = true;
        tone.mode.value = TonemappingMode.ACES;

        // Refined painterly grading (warm key + cool cobalt shadow contrast, deep surround framing)
        var grade = GetOrAddVolumeComponent<ColorAdjustments>(profile);
        grade.active = true;
        grade.postExposure.overrideState = true;
        grade.postExposure.value = 0.05f;
        grade.contrast.overrideState = true;
        grade.contrast.value = 18f;
        grade.colorFilter.overrideState = true;
        grade.colorFilter.value = new Color(1.01f, 0.99f, 0.97f, 1f);
        grade.saturation.overrideState = true;
        grade.saturation.value = -2f;

        // Deeper Parrish twilight-cobalt vignette framing the floating board & knight
        var vig = GetOrAddVolumeComponent<Vignette>(profile);
        vig.active = true;
        vig.color.overrideState = true;
        vig.color.value = new Color(0.02f, 0.045f, 0.18f, 1f);
        vig.intensity.overrideState = true;
        vig.intensity.value = 0.26f;
        vig.smoothness.overrideState = true;
        vig.smoothness.value = 0.54f;

        EditorUtility.SetDirty(bloom);
        EditorUtility.SetDirty(tone);
        EditorUtility.SetDirty(grade);
        EditorUtility.SetDirty(vig);
        EditorUtility.SetDirty(profile);
        return profile;
    }

    static T GetOrAddVolumeComponent<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (profile.TryGet(out T existing) && existing != null)
        {
            if (!AssetDatabase.Contains(existing))
            {
                existing.hideFlags = HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(existing, profile);
            }
            return existing;
        }
        T comp = profile.Add<T>(true);
        comp.hideFlags = HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(comp, profile);
        return comp;
    }

    static void SetBoolProp(SerializedObject so, string name, bool val)
    {
        var p = so.FindProperty(name);
        if (p != null) p.boolValue = val;
    }

    static void SetIntProp(SerializedObject so, string name, int val)
    {
        var p = so.FindProperty(name);
        if (p != null) p.intValue = val;
    }

    static void ConfigureImporter(string assetPath, bool animated)
    {
        var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (!importer) throw new Exception($"ModelImporter not found for {assetPath}");

        bool dirty = false;
        if (importer.importCameras) { importer.importCameras = false; dirty = true; }
        if (importer.importLights) { importer.importLights = false; dirty = true; }
        if (importer.importBlendShapes) { importer.importBlendShapes = false; dirty = true; }
        if (importer.isReadable) { importer.isReadable = false; dirty = true; }

        ModelImporterAnimationType targetAnim = animated
            ? ModelImporterAnimationType.Generic
            : ModelImporterAnimationType.None;
        if (importer.animationType != targetAnim)
        {
            importer.animationType = targetAnim;
            dirty = true;
        }
        if (importer.importAnimation != animated)
        {
            importer.importAnimation = animated;
            dirty = true;
        }

        if (animated)
        {
            var clips = importer.defaultClipAnimations;
            if (clips != null && clips.Length > 0)
            {
                for (int i = 0; i < clips.Length; i++)
                    clips[i].loopTime = false;
                importer.clipAnimations = clips;
                dirty = true;
            }
        }

        if (dirty) importer.SaveAndReimport();
    }

    static Shader RequireShader(string path)
    {
        var sh = AssetDatabase.LoadAssetAtPath<Shader>(path);
        if (!sh) throw new Exception($"Shader not found at {path}");
        return sh;
    }

    static GameObject RequireModel(string path)
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!go) throw new Exception($"Failed to load FBX GameObject at {path}");
        return go;
    }

    static AnimationClip FindAnimationClip(string assetPath, string preferredName)
    {
        UnityEngine.Object[] subs = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        AnimationClip fallback = null;
        foreach (var obj in subs)
        {
            if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
            {
                if (clip.name.Contains(preferredName, StringComparison.OrdinalIgnoreCase))
                    return clip;
                if (!fallback) fallback = clip;
            }
        }
        return fallback;
    }
}
