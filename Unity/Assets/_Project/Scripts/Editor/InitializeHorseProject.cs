using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

// One-time project generation on the pinned Editor.
internal static class InitializeHorseProject
{
    public static void Configure()
    {
        PlayerSettings.productName = "Horse";
        PlayerSettings.companyName = "Horse";
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.allowedAutorotateToPortrait = true;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = false;
        PlayerSettings.allowedAutorotateToLandscapeRight = false;
        PlayerSettings.defaultScreenWidth = 390;
        PlayerSettings.defaultScreenHeight = 844;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"game.horse.prototype");
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS,"game.horse.prototype");
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel36;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
        settings.FindProperty("activeInputHandler").intValue = 1;
        settings.ApplyModifiedPropertiesWithoutUndo();
        QualitySettings.vSyncCount = 0;
        QualitySettings.antiAliasing = 0;
        EditorSettings.serializationMode = SerializationMode.ForceText;
        AssetDatabase.SaveAssets();
    }
}
