using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ArenaDemo.Networking.Editor
{
    public static class NetworkTestBuild
    {
        [MenuItem("Tools/Networking/生成更新补丁")]
        public static void BuildAdventurePatch()
        {
            string project = System.IO.Directory.GetParent(Application.dataPath).FullName;
            string script = System.IO.Path.Combine(project, "scripts", "Package-Adventure.ps1");
            string launcher = System.IO.Path.Combine(project, "Builds", "AI娘的奇妙冒险.exe");
            string patch = System.IO.Path.ChangeExtension(launcher, ".aipatch");
            if (!System.IO.File.Exists(script) || !System.IO.File.Exists(launcher) ||
                !System.IO.File.Exists(System.IO.Path.Combine(project, "Builds", "SingleFile", "Files.txt")))
                throw new BuildFailedException("缺少启动器或基础版清单。请先恢复原文件，首次发布请参照 Docs/Adventure.md。");

            BuildAdventure();
            string encoder = System.IO.Path.Combine(EditorApplication.applicationContentsPath, "Tools", "7z.exe");
            var start = new System.Diagnostics.ProcessStartInfo
            {
                FileName = System.IO.Path.Combine(System.Environment.SystemDirectory,
                    "WindowsPowerShell", "v1.0", "powershell.exe"),
                Arguments = "-NoProfile -NonInteractive -File \"" + script + "\" -SevenZipPath \"" + encoder + "\"",
                WorkingDirectory = project,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            // Unity can inherit a different PowerShell host's module search path.
            start.EnvironmentVariables["PSModulePath"] = System.IO.Path.Combine(
                System.IO.Path.GetDirectoryName(start.FileName), "Modules");
            using (var process = System.Diagnostics.Process.Start(start))
            {
                var output = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEndAsync();
                process.WaitForExit();
                if (process.ExitCode != 0)
                    throw new BuildFailedException("生成补丁失败。\n" + error.Result + output.Result);
                Debug.Log(output.Result);
            }
            if (System.IO.File.Exists(patch))
            {
                Debug.Log("可分发的累计补丁 " + patch);
                if (!Application.isBatchMode) EditorUtility.RevealInFinder(patch);
            }
            else Debug.Log("游戏内容与基础版一致，无需发布补丁。");
        }

        [MenuItem("Tools/Networking/Build Adventure Windows")]
        public static void BuildAdventure()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                // S1 uses scene indices in sharedassets file names. Keep the retired
                // street's index empty so unchanged arena streams still match the base.
                scenes = new[] { "Assets/Scenes/MainMenu.unity", "Assets/Scenes/S1Reserved.unity",
                    "Assets/Scenes/SunsetShrine.unity", "Assets/Scenes/CyberSakura.unity",
                    "Assets/Scenes/RomanColosseum.unity", "Assets/Scenes/AutumnGorge.unity",
                    "Assets/Scenes/PeachWeir.unity", "Assets/Scenes/GlacierWatch.unity" },
                locationPathName = "Builds/Adventure/Adventure.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Adventure build: " + report.summary.result);
        }

        [MenuItem("Tools/Networking/Build Windows Test")]
        public static void Build()
            => BuildScene("NetworkRunner", "NetworkTest");

        [MenuItem("Tools/Networking/Build Windows Movement")]
        public static void BuildMovement()
            => BuildScene("SunsetShrine", "DuelMovement");

        [MenuItem("Tools/Networking/Build Windows Combat")]
        public static void BuildCombat()
            => BuildScene("SunsetShrine", "DuelCombo2");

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
