using System;
using Horse.Gameplay.Gambit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Horse.Gameplay.Story.Editor
{
    public static class StoryCutsceneChecks
    {
        [MenuItem("Tools/Story/Check cutscene assets and skip")]
        public static void Run()
        {
            Check("Cutscene_Prologue", GambitCutscene.Chapter.Prologue, 36);
            Check("Cutscene_Heart", GambitCutscene.Chapter.Heart, 30);
            foreach (string model in new[] { "GambitEye", "GambitHeart" })
                if (!AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/GambitCutscenes/" + model + ".fbx"))
                    throw new InvalidOperationException("Missing LFS model: " + model);
            Debug.Log("Cutscene durations, dice bindings, Eye/Heart assets and idempotent skip passed.");
        }

        static void Check(string name, GambitCutscene.Chapter chapter, float duration)
        {
            var preview = EditorSceneManager.OpenPreviewScene("Assets/_Project/Scenes/" + name + ".unity");
            int finished = 0;
            Action<GambitCutscene.Chapter> listener = got => { if (got == chapter) finished++; };
            GambitCutscene.CutsceneFinished += listener;
            try
            {
                GambitCutscene cutscene = null;
                foreach (var root in preview.GetRootGameObjects())
                    if (root.TryGetComponent(out GambitCutscene found)) cutscene = found;
                if (!cutscene || cutscene.Duration != duration) throw new InvalidOperationException("Invalid cutscene duration: " + name);
                if (chapter == GambitCutscene.Chapter.Prologue) GambitDiceBindings.Resolve(cutscene);
                cutscene.Skip(); cutscene.Skip();
                if (finished != 1) throw new InvalidOperationException("CutsceneFinished must fire once: " + name);
            }
            finally
            {
                GambitCutscene.CutsceneFinished -= listener;
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }
    }
}
