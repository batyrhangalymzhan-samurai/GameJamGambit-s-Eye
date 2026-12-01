using System;
using System.Collections.Generic;
using System.IO;
using Horse.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

internal static class ConfigureArtAssets
{
    const string ModelsRoot = "Assets/_Project/Art/Models";
    const string DuskPath = "Assets/_Project/Scenes/DefaultTheme/Resources/Dusk.asset";
    const string SettingsDir = "Assets/_Project/Settings";
    const string UrpAssetPath = SettingsDir + "/HorseURPAsset.asset";
    const string UrpRendererPath = SettingsDir + "/HorseURPRenderer.asset";
    const string VolumeProfilePath = SettingsDir + "/HorsePostProcessProfile.asset";
    const string LightPoolShaderPath = "Assets/_Project/Scenes/DefaultTheme/Materials/RideLightPool.shader";

    static readonly string[] StaticModels =
    {
        "SM_Tile_Floor_00.fbx",
        "SM_Tile_Floor_01.fbx",
        "SM_Tile_Floor_02.fbx",
        "SM_Tile_Floor_03.fbx",
        "SM_Tile_Rune.fbx",
        "SM_Wall.fbx",
        "SM_Torch.fbx",
        "SM_Column.fbx",
        "SM_Bridge_Edge.fbx",
        "SM_Sarcophagus.fbx"
    };

    public static void ConfigureAndWire()
    {
        VolumeProfile postProfile = EnsurePostProcessProfile();
        EnsureUrpPipeline(postProfile);

        foreach (string file in StaticModels)
        {
            string p = $"{ModelsRoot}/{file}";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(p) != null || AssetImporter.GetAtPath(p) != null)
                ConfigureImporter(p, animated: false);
        }

        string mimicPath = $"{ModelsRoot}/SM_Tile_Mimic.fbx";
        ConfigureImporter(mimicPath, animated: true);

        string knightPath = $"{ModelsRoot}/SM_Knight.fbx";
        bool hasKnight = AssetImporter.GetAtPath(knightPath) != null;
        if (hasKnight)
            ConfigureImporter(knightPath, animated: true);

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        var dusk = AssetDatabase.LoadAssetAtPath<ThemeData>(DuskPath);
        if (!dusk) throw new Exception($"Could not load ThemeData at {DuskPath}");

        string floor00Path = $"{ModelsRoot}/SM_Tile_Floor_00.fbx";
        dusk.intactFloorTileModel = AssetDatabase.LoadAssetAtPath<GameObject>(floor00Path);
        dusk.floorTileModels = new[]
        {
            RequireModel($"{ModelsRoot}/SM_Tile_Floor_01.fbx"),
            RequireModel($"{ModelsRoot}/SM_Tile_Floor_02.fbx"),
            RequireModel($"{ModelsRoot}/SM_Tile_Floor_03.fbx")
        };
        dusk.runeTileModel = RequireModel($"{ModelsRoot}/SM_Tile_Rune.fbx");
        dusk.mimicTileModel = RequireModel(mimicPath);
        dusk.wallModel = RequireModel($"{ModelsRoot}/SM_Wall.fbx");
        dusk.torchModel = RequireModel($"{ModelsRoot}/SM_Torch.fbx");
        dusk.columnModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/SM_Column.fbx");
        dusk.bridgeEdgeModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/SM_Bridge_Edge.fbx");
        dusk.sarcophagusModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/SM_Sarcophagus.fbx");
        dusk.mimicBiteClip = FindAnimationClip(mimicPath, "A_Mimic_Bite");
        dusk.postProcessProfile = postProfile;
        dusk.lightPoolShader = AssetDatabase.LoadAssetAtPath<Shader>(LightPoolShaderPath);

        if (!dusk.mimicBiteClip)
            throw new Exception($"AnimationClip 'A_Mimic_Bite' not found inside {mimicPath}");
        if (!dusk.lightPoolShader)
            throw new Exception($"Shader not found at {LightPoolShaderPath}");

        if (hasKnight)
        {
            dusk.horseModel = RequireModel(knightPath);
            dusk.knightLandClip = FindAnimationClip(knightPath, "A_Knight_Land");
            if (!dusk.knightLandClip)
                throw new Exception($"AnimationClip 'A_Knight_Land' not found inside {knightPath}");
        }

        // Concept-faithful dark teal dungeon palette + exact PBR targets from Art/Scripts/README.md
        dusk.background = new Color32(10, 22, 29, 255);
        dusk.fogColor = new Color32(11, 27, 36, 255);
        dusk.fogMimicColor = new Color32(28, 13, 28, 255);
        dusk.dark = new Color32(26, 44, 52, 255);
        dusk.lightTile = new Color32(42, 65, 74, 255);
        dusk.stoneColor = new Color32(43, 66, 75, 255);
        dusk.stoneDarkColor = new Color32(10, 19, 24, 255);
        dusk.ivory = new Color32(246, 232, 200, 255);
        dusk.mint = new Color32(108, 255, 214, 255);
        dusk.amber = new Color32(255, 177, 70, 255);          // M_Rune #FFB146
        dusk.danger = new Color32(255, 72, 76, 255);
        dusk.bluffGlow = new Color32(209, 164, 255, 255);
        dusk.fleshColor = new Color32(184, 46, 59, 255);
        dusk.throatColor = new Color32(28, 7, 14, 255);
        dusk.eyeColor = new Color32(255, 169, 58, 255);       // M_Eye #FFA93A
        dusk.woodColor = new Color32(94, 62, 38, 255);
        dusk.metalColor = new Color32(66, 74, 79, 255);
        dusk.clothColor = new Color32(46, 33, 24, 255);
        dusk.flameColor = new Color32(63, 224, 196, 255);     // M_Flame #3FE0C4
        dusk.flameCoreColor = new Color32(239, 255, 252, 255);// M_FlameCore #EFFFFC
        dusk.glowColor = new Color32(63, 224, 196, 255);      // M_Glow #3FE0C4
        dusk.trimColor = new Color32(217, 164, 65, 255);      // M_Trim #D9A441
        dusk.waxColor = new Color32(236, 224, 200, 255);      // M_Wax
        dusk.candleFlameColor = new Color32(255, 177, 59, 255);// M_CandleFlame #FFB13B
        dusk.torchWarmGlow = new Color32(255, 168, 68, 255);
        dusk.torchCoolGlow = new Color32(63, 224, 196, 255);
        dusk.knightBodyColor = new Color32(243, 233, 214, 255);// M_Knight_Body #F3E9D6
        dusk.knightAccentColor = new Color32(233, 180, 76, 255);// M_Knight_Accent #E9B44C
        dusk.knightRimColor = new Color32(170, 255, 238, 255);
        dusk.sunlight = new Color32(212, 234, 244, 255);
        dusk.intensity = 1.18f;
        dusk.lightAngles = new Vector3(54, -28, 0);

        if (dusk.juice == null || dusk.juice.jumpArcHeight <= .01f)
            dusk.juice = JuiceSettings.CreateDefault();

        EditorUtility.SetDirty(dusk);
        AssetDatabase.SaveAssets();

        Debug.Log($"[ConfigureArtAssets] URP + PostProcess + Dusk.asset wired! Pipeline='{GraphicsSettings.defaultRenderPipeline?.name}', " +
                  $"Mimic='{dusk.mimicBiteClip.name}', Knight='{(dusk.knightLandClip ? dusk.knightLandClip.name : "none")}', " +
                  $"Floor00={(dusk.intactFloorTileModel != null)}, Column={(dusk.columnModel != null)}, Bridge={(dusk.bridgeEdgeModel != null)}, Sarcophagus={(dusk.sarcophagusModel != null)}");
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
        EditorUtility.SetDirty(rendererData);

        var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
        if (!urpAsset)
        {
            urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(urpAsset, UrpAssetPath);
        }

        // Configure URP for crisp HDR Bloom + ACES + up to 4 realtime additional lights + locked 60 FPS on mobile
        urpAsset.supportsHDR = true;
        urpAsset.msaaSampleCount = 1;
        urpAsset.renderScale = 1f;
        urpAsset.supportsCameraDepthTexture = false;
        urpAsset.supportsCameraOpaqueTexture = false;
        urpAsset.useSRPBatcher = true;
        urpAsset.maxAdditionalLightsCount = 4;

        var so = new SerializedObject(urpAsset);
        SetBoolProp(so, "m_MainLightShadowsSupported", false);
        SetBoolProp(so, "m_AdditionalLightShadowsSupported", false);
        SetIntProp(so, "m_MainLightRenderingMode", (int)LightRenderingMode.PerPixel);
        SetIntProp(so, "m_AdditionalLightsRenderingMode", (int)LightRenderingMode.PerPixel);
        SetIntProp(so, "m_AdditionalLightsPerObjectLimit", 4);
        SetIntProp(so, "m_ColorGradingMode", (int)ColorGradingMode.HighDynamicRange);
        SetIntProp(so, "m_ColorGradingLutSize", 32);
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

    static VolumeProfile EnsurePostProcessProfile()
    {
        if (!AssetDatabase.IsValidFolder(SettingsDir))
        {
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "_Project", "Settings"));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (!profile)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);
        }

        // Purge any broken/null component slots left over from previous non-subasset saves
        profile.components.RemoveAll(c => c == null);

        // Bloom (selective HDR glow on runes, torch flames, mint L-trail, mimic eyes & mouth)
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
        bloom.highQualityFiltering.value = false; // Mobile-friendly 60 FPS bloom
        bloom.maxIterations.overrideState = true;
        bloom.maxIterations.value = 4;

        // ACES Tonemapping
        var tone = GetOrAddVolumeComponent<Tonemapping>(profile);
        tone.active = true;
        tone.mode.overrideState = true;
        tone.mode.value = TonemappingMode.ACES;

        // Cold turquoise dungeon color grading with rich contrast & warm accents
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

        // Subtle dark teal Vignette framing the corridor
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
        AssetDatabase.SaveAssets();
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
