using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

internal static class BuildHorseAndroid
{
    const string VersionName = "0.7.2";
    const int VersionCode = 19;
    static readonly string[] BuildScenes =
    {
        "Assets/_Project/Scenes/Intro.unity",
        "Assets/_Project/Scenes/Ride.unity"
    };

    public static void BuildDebugApk()
    {
        PrepareCommon();
        BuildOne("Horse-Ride-0.7.2-debug.apk", BuildOptions.Development);
    }

    public static void BuildReleaseApk()
    {
        PrepareCommon();
        BuildOne("Horse-Ride-0.7.2-release.apk", BuildOptions.None);
    }

    public static void BuildDebugAndRelease()
    {
        PrepareCommon();
        BuildOne("Horse-Ride-0.7.2-debug.apk", BuildOptions.Development);
        BuildOne("Horse-Ride-0.7.2-release.apk", BuildOptions.None);
    }

    public static void BuildMacPreview()
    {
        PrepareCommon();
        string outputPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Builds", "Horse-Dream-Preview.app"));
        string dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 720;
        PlayerSettings.defaultScreenHeight = 1600;
        PlayerSettings.macRetinaSupport = true;
        PlayerSettings.resizableWindow = false;
        PlayerSettings.runInBackground = true;

        var options = new BuildPlayerOptions
        {
            scenes = BuildScenes,
            locationPathName = outputPath,
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.Development
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
            throw new Exception($"macOS preview build failed: {report.summary.result} ({report.summary.totalErrors} errors)");

        Debug.Log($"[BuildHorseAndroid] Built macOS preview {outputPath}");
    }

    static void PrepareCommon()
    {
        ConfigureArtAssets.ConfigureAndWire();

        PlayerSettings.bundleVersion = VersionName;
        PlayerSettings.Android.bundleVersionCode = VersionCode;
        PlayerSettings.SplashScreen.show = false;
        PlayerSettings.SplashScreen.showUnityLogo = false;
        AssetDatabase.SaveAssets();
    }

    static void BuildOne(string fileName, BuildOptions buildOptions)
    {
        string outputPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Builds", fileName));
        string dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var options = new BuildPlayerOptions
        {
            scenes = BuildScenes,
            locationPathName = outputPath,
            target = BuildTarget.Android,
            options = buildOptions
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new Exception($"Android build ({fileName}) failed: {report.summary.result} ({report.summary.totalErrors} errors)");
        }

        Debug.Log($"[BuildHorseAndroid] Built {outputPath} ({report.summary.totalSize / (1024f * 1024f):F1} MB, options={buildOptions})");
    }
}
