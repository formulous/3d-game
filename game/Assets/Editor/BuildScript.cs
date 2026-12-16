using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.EditorTools
{
    public static class BuildScript
    {
        public const string DefaultMacOutput = "build/mac";

        [MenuItem("Game/Build/Mac")]
        public static void BuildMac()
        {
            var outputDir = GetArg("-buildPath") ?? Path.Combine(RepoRoot(), DefaultMacOutput);
            var appPath = Path.Combine(Path.GetFullPath(outputDir), PlayerSettings.productName + ".app");
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = appPath,
                target = BuildTarget.StandaloneOSX,
                targetGroup = BuildTargetGroup.Standalone,
                options = HasArg("-development") ? BuildOptions.Development : BuildOptions.None
            };
            if (options.scenes.Length == 0)
            {
                Fail("no scenes in build settings");
                return;
            }
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                Fail($"result={summary.result} errors={summary.totalErrors}");
                return;
            }
            Debug.Log($"[BuildScript] succeeded {appPath} size={summary.totalSize} time={summary.totalTime}");
        }

        static string RepoRoot()
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        }

        static void Fail(string message)
        {
            Debug.LogError($"[BuildScript] failed: {message}");
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
        }

        static bool HasArg(string name)
        {
            return Environment.GetCommandLineArgs().Contains(name);
        }

        static string GetArg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }
    }
}
