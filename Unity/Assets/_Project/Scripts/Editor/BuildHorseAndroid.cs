using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

internal static class BuildHorseAndroid
{
    public static void BuildDebugApk()
    {
        ConfigureArtAssets.ConfigureAndWire();

        string outputPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Builds", "Horse-Ride-0.4.3-debug.apk"));
        string dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        PlayerSettings.bundleVersion = "0.4.3";
        PlayerSettings.Android.bundleVersionCode = 8;
        AssetDatabase.SaveAssets();

        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/_Project/Scenes/Ride.unity" },
            locationPathName = outputPath,
            target = BuildTarget.Android,
            options = BuildOptions.Development
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new Exception($"Android debug build failed: {report.summary.result} ({report.summary.totalErrors} errors)");
        }

        Debug.Log($"BuildHorseAndroid succeeded: {outputPath} ({report.summary.totalSize} bytes)");
    }
}
