#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Horse.Intro
{
    // FBX assets outside Resources must be bound before a player scene is serialized.
    // The editor preview and clean builds both pick up the art delivery on its first import.
    internal sealed class IntroHeroBinding : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        internal static void Resolve(ref GameObject hero, ref AnimationClip hop)
        {
            const string folder = "Assets/_Project/Art/Models";
            if (!hero) hero = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "/SM_Knight_Hero.fbx");
            if (!hero || hop) return;
            var paths = new[] { AssetDatabase.GetAssetPath(hero), folder + "/A_Knight_Hop.fbx", folder + "/A_Knight_Hop.anim" };
            foreach (var path in paths)
            {
                if (!AssetDatabase.LoadMainAssetAtPath(path)) continue;
                hop = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                    .FirstOrDefault(clip => clip.name.EndsWith("A_Knight_Hop", System.StringComparison.Ordinal));
                if (hop) return;
            }
        }

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (scene.path != "Assets/_Project/Scenes/Intro.unity") return;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!root.TryGetComponent<IntroDirector>(out var director)) continue;
                var data = new SerializedObject(director);
                var modelProperty = data.FindProperty("heroModel");
                var clipProperty = data.FindProperty("hop");
                var hero = modelProperty.objectReferenceValue as GameObject;
                var hop = clipProperty.objectReferenceValue as AnimationClip;
                Resolve(ref hero, ref hop);
                modelProperty.objectReferenceValue = hero;
                clipProperty.objectReferenceValue = hop;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
#endif
