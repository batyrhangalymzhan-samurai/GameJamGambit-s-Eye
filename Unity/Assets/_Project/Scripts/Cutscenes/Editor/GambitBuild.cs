using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;

namespace Horse.Gameplay.Gambit
{
    public sealed class GambitBuild : IProcessSceneWithReport
    {
        const string Folder = "Assets/_Project/Scenes/";
        static readonly string[] Scenes =
        {
            Folder + "Cutscene_Prologue.unity",
            Folder + "GambitExpedition.unity",
            Folder + "Cutscene_Heart.unity",
            Folder + "Ride.unity"
        };

        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (scene.name != "Cutscene_Prologue") return;
            foreach (var root in scene.GetRootGameObjects())
                if (root.TryGetComponent(out GambitCutscene cutscene))
                    GambitDiceBindings.Resolve(cutscene);
        }

        [MenuItem("Tools/Gambit's Eye/Build Windows expedition")]
        public static void BuildWindows()
        {
            string output = Environment.GetEnvironmentVariable("GAMBIT_BUILD_PATH");
            if (string.IsNullOrWhiteSpace(output)) output = "Builds/Windows/GambitsEye.exe";
            Build(output, BuildTarget.StandaloneWindows64);
        }

        static void Build(string output, BuildTarget target)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                target = target,
                locationPathName = output,
                scenes = Scenes,
                options = BuildOptions.None
            });
            if (result.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Gambit's Eye build failed ({result.summary.result}).");
        }
    }
}
