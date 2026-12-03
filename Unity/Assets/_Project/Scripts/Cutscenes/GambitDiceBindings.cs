#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Horse.Gameplay.Gambit
{
    public static class GambitDiceBindings
    {
        const string Folder = "Assets/_Project/Art/Models/DiceHeroes/";

        // Resolve by path because the upstream dice art does not track FBX .meta files.
        // The build callback injects object references into the player copy of the scene.
        public static void Resolve(GambitCutscene scene)
        {
            int count = GambitCutscene.Classes.Length;
            scene.DiceModels = new GameObject[count];
            scene.DiceClips = new AnimationClip[count];
            for (int i = 0; i < count; ++i)
            {
                string path = Folder + $"DiceTransform_{GambitCutscene.Classes[i]}.fbx";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();
                scene.DiceModels[i] = model;
                scene.DiceClips[i] = clips.FirstOrDefault(c => c.name == "Transform") ?? clips.FirstOrDefault();
                if (!model || !scene.DiceClips[i])
                    throw new InvalidOperationException("Missing dice model or animation. Run git lfs pull and reimport: " + path);
            }
        }
    }
}
#endif
