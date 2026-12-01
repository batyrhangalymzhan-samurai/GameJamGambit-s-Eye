using System;
using System.Collections.Generic;
using Horse.Gameplay;
using UnityEditor;
using UnityEngine;

internal static class ConfigureArtAssets
{
    const string ModelsRoot = "Assets/_Project/Art/Models";
    const string DuskPath = "Assets/_Project/Scenes/DefaultTheme/Resources/Dusk.asset";

    static readonly string[] StaticModels =
    {
        "SM_Tile_Floor_00.fbx",
        "SM_Tile_Floor_01.fbx",
        "SM_Tile_Floor_02.fbx",
        "SM_Tile_Floor_03.fbx",
        "SM_Tile_Rune.fbx",
        "SM_Wall.fbx",
        "SM_Torch.fbx"
    };

    public static void ConfigureAndWire()
    {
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
        dusk.mimicBiteClip = FindAnimationClip(mimicPath, "A_Mimic_Bite");

        if (!dusk.mimicBiteClip)
            throw new Exception($"AnimationClip 'A_Mimic_Bite' not found inside {mimicPath}");

        if (hasKnight)
        {
            dusk.horseModel = RequireModel(knightPath);
            dusk.knightLandClip = FindAnimationClip(knightPath, "A_Knight_Land");
            if (!dusk.knightLandClip)
                throw new Exception($"AnimationClip 'A_Knight_Land' not found inside {knightPath}");
        }

        // Ensure role colors match dungeon / Dusk palette
        dusk.stoneColor = new Color32(87, 116, 121, 255);
        dusk.stoneDarkColor = new Color32(19, 33, 42, 255);
        dusk.fleshColor = new Color32(181, 51, 63, 255);
        dusk.throatColor = new Color32(46, 10, 20, 255);
        dusk.eyeColor = new Color32(255, 217, 102, 255);
        dusk.woodColor = new Color32(108, 74, 46, 255);
        dusk.metalColor = new Color32(76, 84, 89, 255);
        dusk.clothColor = new Color32(58, 42, 32, 255);
        dusk.flameColor = new Color32(255, 138, 42, 255);
        dusk.knightBodyColor = new Color32(238, 223, 192, 255);
        dusk.knightAccentColor = new Color32(227, 166, 64, 255);

        EditorUtility.SetDirty(dusk);
        AssetDatabase.SaveAssets();

        if (dusk.intactFloorTileModel) LogModelInfo(dusk.intactFloorTileModel);
        LogModelInfo(dusk.floorTileModels[0]);
        LogModelInfo(dusk.floorTileModels[1]);
        LogModelInfo(dusk.floorTileModels[2]);
        LogModelInfo(dusk.runeTileModel);
        LogModelInfo(dusk.mimicTileModel);
        LogModelInfo(dusk.wallModel);
        LogModelInfo(dusk.torchModel);
        if (dusk.horseModel) LogModelInfo(dusk.horseModel);

        Debug.Log($"[ConfigureArtAssets] Wired Dusk.asset! Mimic='{dusk.mimicBiteClip.name}' ({dusk.mimicBiteClip.length:F3}s), " +
                  $"Knight='{(dusk.knightLandClip ? dusk.knightLandClip.name : "none")}' ({(dusk.knightLandClip ? dusk.knightLandClip.length : 0f):F3}s), " +
                  $"Floor00={(dusk.intactFloorTileModel != null)}");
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

    static void LogModelInfo(GameObject go)
    {
        var parts = new List<string>();
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mats = new List<string>();
            foreach (var m in r.sharedMaterials)
                mats.Add(m ? m.name : "null");
            var mf = r.GetComponent<MeshFilter>();
            int tris = mf && mf.sharedMesh ? mf.sharedMesh.triangles.Length / 3 : 0;
            parts.Add($"{r.name}(tris={tris}, mats=[{string.Join(",", mats)}])");
        }
        Debug.Log($"[ConfigureArtAssets] {go.name}: {string.Join(" | ", parts)}");
    }
}
