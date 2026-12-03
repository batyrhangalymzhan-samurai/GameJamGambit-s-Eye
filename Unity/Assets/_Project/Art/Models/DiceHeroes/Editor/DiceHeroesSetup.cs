using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Menu: Tools > Dice Heroes > Set up FBX files
// Creates the living materials, puts it on the FBX files and cuts the clips. Safe to run again.
public static class DiceHeroesSetup
{
    class Look
    {
        public readonly string Name;
        public readonly string[] Colors;
        public readonly float Kind, Size, Width, Currents, Stars, Speed, Seed, Spec;

        public Look(string name, int kind, string[] colors, float size, float width, float currents, float stars, float speed, float seed, float spec)
        {
            Name = name; Kind = kind; Colors = colors; Size = size; Width = width;
            Currents = currents; Stars = stars; Speed = speed; Seed = seed; Spec = spec;
        }
    }

    static readonly string[] ColorNames = { "_C0", "_C1", "_M0", "_M1", "_M2", "_M3" };

    static readonly Look[] Looks =
    {
        new Look("D4Skin", 0, new[] { "#5f0c0f", "#a31a1a", "#b5140a", "#ee4410", "#ff8a1c", "#ffc95a" }, 0.9f, 1f, 0f, 0f, 0.075f, 3.5f, 0f),
        new Look("D4Arm", 2, new[] { "#a81c14", "#d63322", "#b5140a", "#ee4410", "#ff8a1c", "#ffc95a" }, 1.6f, 0f, 0f, 0f, 0.075f, 3.5f, 0f),
        new Look("D6Skin", 0, new[] { "#5f0c0f", "#a31a1a", "#b5140a", "#ee4410", "#ff8a1c", "#ffc95a" }, 0.9f, 1f, 0f, 0f, 0.075f, 14.5f, 0f),
        new Look("D6Arm", 2, new[] { "#a81c14", "#d63322", "#b5140a", "#ee4410", "#ff8a1c", "#ffc95a" }, 1.6f, 0f, 0f, 0f, 0.075f, 14.5f, 0f),
        new Look("D8Skin", 0, new[] { "#5f0c0f", "#a31a1a", "#b5140a", "#ee4410", "#ff8a1c", "#ffc95a" }, 0.9f, 1f, 0f, 0f, 0.075f, 8.5f, 0f),
        new Look("D8Arm", 2, new[] { "#a81c14", "#d63322", "#b5140a", "#ee4410", "#ff8a1c", "#ffc95a" }, 1.6f, 0f, 0f, 0f, 0.075f, 8.5f, 0f),
        new Look("D10Skin", 0, new[] { "#5f0c0f", "#a31a1a", "#b5140a", "#ee4410", "#ff8a1c", "#ffc95a" }, 0.9f, 1f, 0f, 0f, 0.075f, 2.5f, 0f),
        new Look("D10Arm", 2, new[] { "#a81c14", "#d63322", "#b5140a", "#ee4410", "#ff8a1c", "#ffc95a" }, 1.6f, 0f, 0f, 0f, 0.075f, 2.5f, 0f),
        new Look("D100Skin", 0, new[] { "#5f0c0f", "#a31a1a", "#b5140a", "#ee4410", "#ff8a1c", "#ffc95a" }, 0.9f, 1f, 0f, 0f, 0.075f, 13.5f, 0f),
        new Look("D100Arm", 2, new[] { "#a81c14", "#d63322", "#b5140a", "#ee4410", "#ff8a1c", "#ffc95a" }, 1.6f, 0f, 0f, 0f, 0.075f, 13.5f, 0f),
        new Look("D12Skin", 0, new[] { "#5f0c0f", "#a31a1a", "#b5140a", "#ee4410", "#ff8a1c", "#ffc95a" }, 0.9f, 1f, 0f, 0f, 0.075f, 7.5f, 0f),
        new Look("D12Arm", 2, new[] { "#a81c14", "#d63322", "#b5140a", "#ee4410", "#ff8a1c", "#ffc95a" }, 1.6f, 0f, 0f, 0f, 0.075f, 7.5f, 0f),
        new Look("D20Skin", 0, new[] { "#5f0c0f", "#a31a1a", "#b5140a", "#ee4410", "#ff8a1c", "#ffc95a" }, 0.9f, 1f, 0f, 0f, 0.075f, 1.5f, 0f),
        new Look("D20Arm", 2, new[] { "#a81c14", "#d63322", "#b5140a", "#ee4410", "#ff8a1c", "#ffc95a" }, 1.6f, 0f, 0f, 0f, 0.075f, 1.5f, 0f),
        new Look("FighterSkin", 0, new[] { "#4a2320", "#80402f", "#9c2a10", "#dc5c20", "#f59a44", "#ffcf8c" }, 0.95f, 0.55f, 0f, 0f, 0.075f, 4.5f, 0f),
        new Look("FighterArm", 2, new[] { "#8e4a38", "#b9654a", "#9c2a10", "#dc5c20", "#f59a44", "#ffcf8c" }, 1.6f, 0f, 0f, 0f, 0.075f, 4.5f, 0f),
        new Look("BardSkin", 1, new[] { "#b86204", "#f0a010", "#ffcf2e", "#fff0a0", "#ffffff", "#ffffff" }, 1.45f, 0f, 0.6f, 0f, 0.075f, 5.5f, 0.1f),
        new Look("WizardSkin", 1, new[] { "#6e1c40", "#c8413e", "#f4805e", "#ffcfa8", "#fff2c8", "#ffffff" }, 1.4f, 0f, 0.4f, 1.0f, 0.075f, 6.5f, 0.1f),
        new Look("DruidSkin", 1, new[] { "#5f9a52", "#a9cf94", "#e6efdc", "#ffffff", "#ffffff", "#ffffff" }, 1.45f, 0f, 0.35f, 0f, 0.0675f, 7.5f, 0.1f),
        new Look("WarlockSkin", 0, new[] { "#9a2a08", "#de5410", "#dc3e06", "#fa740e", "#ffac22", "#ffdc70" }, 0.92f, 1.1f, 0f, 0f, 0.09f, 8.5f, 0f),
        new Look("WarlockArm", 2, new[] { "#c4420c", "#ee6a18", "#dc3e06", "#fa740e", "#ffac22", "#ffdc70" }, 1.6f, 0f, 0f, 0f, 0.09f, 8.5f, 0f),
        new Look("RangerSkin", 1, new[] { "#26391a", "#50702c", "#8fae4c", "#dbe48e", "#ffffff", "#ffffff" }, 1.6f, 0f, 0.4f, 0f, 0.0675f, 9.5f, 0.1f),
        new Look("SorcererSkin", 1, new[] { "#053f7a", "#0a7cc0", "#14c0e8", "#9af6ff", "#ffffff", "#ffffff" }, 1.15f, 0f, 0.7f, 0.9f, 0.09f, 10.5f, 0.1f),
    };

    // which die turns into which class
    static readonly Dictionary<string, string> DieOf = new Dictionary<string, string>
    {
        { "Fighter", "D10" }, { "Bard", "D8" }, { "Wizard", "D6" }, { "Druid", "D8" }, { "Warlock", "D8" }, { "Ranger", "D100" }, { "Sorcerer", "D6" },
    };

    [MenuItem("Tools/Dice Heroes/Set up FBX files")]
    static void Run()
    {
        Shader shader = Shader.Find("DiceHeroes/LivingDice");
        if (shader == null)
        {
            Debug.LogError("Dice Heroes: shader DiceHeroes/LivingDice not found, copy the whole Unity_Shader folder into Assets.");
            return;
        }
        int done = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Model Dice"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string[] parts = Path.GetFileNameWithoutExtension(path).Split('_');
            if (parts.Length != 2 || (parts[0] != "DiceHero" && parts[0] != "DiceWalk" && parts[0] != "DiceTransform"))
                continue;
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
                continue;
            string folder = Path.GetDirectoryName(path).Replace('\\', '/');
            Remap(importer, shader, folder, parts[1]);
            if (parts[0] == "DiceTransform" && DieOf.ContainsKey(parts[1]))
                Remap(importer, shader, folder, DieOf[parts[1]]);
            if (parts[0] != "DiceHero")
                Clips(importer, parts[0] == "DiceWalk");
            importer.SaveAndReimport();
            done++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Dice Heroes: " + done + " FBX files are ready.");
    }

    static void Remap(ModelImporter importer, Shader shader, string folder, string hero)
    {
        foreach (Look look in Looks)
        {
            if (look.Name != hero + "Skin" && look.Name != hero + "Arm")
                continue;
            string file = folder + "/Living_" + look.Name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(file);
            if (m == null)
            {
                m = new Material(shader);
                for (int i = 0; i < ColorNames.Length; i++)
                    m.SetColor(ColorNames[i], Hex(look.Colors[i]));
                m.SetFloat("_Kind", look.Kind);
                m.SetFloat("_Size", look.Size);
                m.SetFloat("_Width", look.Width);
                m.SetFloat("_Currents", look.Currents);
                m.SetFloat("_Stars", look.Stars);
                m.SetFloat("_Speed", look.Speed);
                m.SetFloat("_Seed", look.Seed);
                m.SetFloat("_Spec", look.Spec);
                AssetDatabase.CreateAsset(m, file);
            }
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "M_" + look.Name), m);
        }
    }

    static void Clips(ModelImporter importer, bool walk)
    {
        importer.animationType = ModelImporterAnimationType.Generic;
        ModelImporterClipAnimation[] takes = importer.defaultClipAnimations;
        if (takes.Length == 0)
            return;
        string take = takes[0].takeName;
        importer.clipAnimations = walk
            ? new[]
            {
                Clip(take, "Idle", 1, 96, true), Clip(take, "RollStart", 97, 112, false), Clip(take, "RollA", 112, 136, false),
                Clip(take, "RollB", 136, 160, false), Clip(take, "StopB", 160, 188, false), Clip(take, "StopA", 189, 217, false),
            }
            : new[] { Clip(take, "Transform", 1, 96, false), Clip(take, "Idle", 97, 192, true) };
    }

    static ModelImporterClipAnimation Clip(string take, string name, int first, int last, bool loop)
    {
        return new ModelImporterClipAnimation { takeName = take, name = name, firstFrame = first, lastFrame = last, loopTime = loop };
    }

    static Color Hex(string s)
    {
        Color c;
        ColorUtility.TryParseHtmlString(s, out c);
        return c;
    }
}
