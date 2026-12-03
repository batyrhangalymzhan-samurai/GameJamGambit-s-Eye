using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Horse.Gameplay.Story.Editor
{
    public static class StoryWindowsBuild
    {
        public const string EntryScene = "Assets/_Project/Scripts/Story/Scenes/StoryCampaign.unity";

        [MenuItem("Tools/Story/Build Windows campaign")]
        public static void BuildWindows()
        {
            StoryMechanicsChecks.Run();
            StoryCutsceneChecks.Run();
            Horse.Gameplay.Enemies.Editor.PackBContractChecks.Run();
            string output = Environment.GetEnvironmentVariable("GAMBIT_BUILD_PATH");
            if (string.IsNullOrWhiteSpace(output)) output = "Builds/Windows/GambitsEye.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { EntryScene, "Assets/_Project/Scenes/Cutscene_Prologue.unity", "Assets/_Project/Scenes/Cutscene_Heart.unity" },
                target = BuildTarget.StandaloneWindows64,
                locationPathName = output,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Story campaign Windows build failed: " + report.summary.result);
            Debug.Log("Story campaign built: " + Path.GetFullPath(output));
        }
    }
}
