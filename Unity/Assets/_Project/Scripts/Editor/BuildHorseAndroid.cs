using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

internal static class BuildHorseAndroid
{
    const string VersionName = "0.5.0";
    const int VersionCode = 10;

    public static void BuildDebugApk()
    {
        PrepareCommon();
        BuildOne("Horse-Ride-0.5.0-debug.apk", BuildOptions.Development);
    }

    public static void BuildReleaseApk()
    {
        PrepareCommon();
        BuildOne("Horse-Ride-0.5.0-release.apk", BuildOptions.None);
    }

    public static void BuildDebugAndRelease()
    {
        PrepareCommon();
        BuildOne("Horse-Ride-0.5.0-debug.apk", BuildOptions.Development);
        BuildOne("Horse-Ride-0.5.0-release.apk", BuildOptions.None);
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
            scenes = new[] { "Assets/_Project/Scenes/Ride.unity" },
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
