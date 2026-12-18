using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ArenaDemo.Networking.Editor
{
    public static class NetworkTestBuild
    {
        [MenuItem("Tools/Networking/Build Windows Test")]
        public static void Build()
            => BuildScene("NetworkRunner", "NetworkTest");

        [MenuItem("Tools/Networking/Build Windows Movement")]
        public static void BuildMovement()
            => BuildScene("CloudeDuel", "DuelMovement");

        [MenuItem("Tools/Networking/Build Windows Combat")]
        public static void BuildCombat()
            => BuildScene("CloudeDuel", "DuelCombo2");

        static void BuildScene(string scene, string name)
        {
            // Keep this test independent of the game's normal scene list and start scene.
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { $"Assets/Scenes/{scene}.unity" },
                locationPathName = $"Builds/{name}/{name}.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Network test build: {report.summary.result}");
            Debug.Log($"Network test built: {report.summary.outputPath}");
        }
    }
}
