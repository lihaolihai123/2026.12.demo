using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Cd.Duel.Editor
{
    /// <summary>Creates and builds an isolated Plan V1 scene using the existing presentation assets.</summary>
    public static class PlanV1DemoBuild
    {
        const string OldScene = "Assets/Scenes/CloudeDuel.unity";
        const string NewScene = "Assets/Scenes/PlanV1Duel.unity";
        const string DefaultRivalPrefab = "Assets/Prefabs/Characters/BigFish.prefab";
        const string Output = "Builds/AI娘的奇妙冒险/PlanV1Demo.exe";

        [MenuItem("Tools/AI娘计划案/Create Plan V1 Scene")]
        public static void CreatePlanV1Scene()
        {
            var scene = EditorSceneManager.OpenScene(OldScene, OpenSceneMode.Single);
            var cameraObject = GameObject.Find("Main Camera");
            if (!cameraObject) throw new BuildFailedException("Main Camera not found in " + OldScene);
            var old = cameraObject.GetComponent<CloudeDuel>();
            if (!old) throw new BuildFailedException("CloudeDuel component not found in " + OldScene);
            var serialized = new SerializedObject(old);
            var fighter = serialized.FindProperty("fighter").objectReferenceValue as GameObject;
            var rival = serialized.FindProperty("rivalFighter").objectReferenceValue as GameObject;
            if (!rival) rival = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultRivalPrefab);
            if (!rival) rival = fighter;
            var backdrop = serialized.FindProperty("backdrop").objectReferenceValue as MeshRenderer;
            var hud = serialized.FindProperty("hud").objectReferenceValue as DuelHud;
            if (!fighter || !backdrop || !hud)
                throw new BuildFailedException("Old scene is missing its fighter, backdrop, or HUD reference.");

            serialized.FindProperty("rivalFighter").objectReferenceValue = rival;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            // Keep the old driver in this scene, disabled for normal Plan V1 play.
            // -duelOnline re-enables it to reuse the proven Fusion session and prefab.
            old.enabled = false;
            var controller = cameraObject.AddComponent<PlanV1DuelController>();
            var controllerData = new SerializedObject(controller);
            controllerData.FindProperty("fighterPrefab").objectReferenceValue = fighter;
            controllerData.FindProperty("rivalPrefab").objectReferenceValue = rival;
            controllerData.FindProperty("backdrop").objectReferenceValue = backdrop;
            controllerData.FindProperty("hud").objectReferenceValue = hud;
            controllerData.FindProperty("legacyNetworkDriver").objectReferenceValue = old;
            controllerData.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, NewScene))
                throw new BuildFailedException("Could not save " + NewScene);

            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == NewScene);
            scenes.Insert(0, new EditorBuildSettingsScene(NewScene, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("Created " + NewScene + " with the legacy fighter, stage and HUD resources; old scene remains intact.");
        }

        [MenuItem("Tools/AI娘计划案/Build Windows Combat Preview")]
        public static void BuildWindows()
        {
            if (!System.IO.File.Exists(NewScene)) CreatePlanV1Scene();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { NewScene },
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Plan V1 combat preview build failed: " + report.summary.result);
            Debug.Log("Plan V1 combat preview built: " + report.summary.outputPath);
        }
    }
}
