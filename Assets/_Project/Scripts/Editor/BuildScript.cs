using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MonsterKitchen.EditorTools
{
    /// <summary>
    /// Windows 빌드. 메뉴: Tools > Monster Kitchen > Build Windows
    /// 배치 모드: -executeMethod MonsterKitchen.EditorTools.BuildScript.BuildWindowsFromCommandLine
    /// </summary>
    public static class BuildScript
    {
        public const string OutputPath = "Builds/Windows/MonsterKitchenDefense.exe";

        [MenuItem("Tools/Monster Kitchen/Build Windows")]
        public static void BuildWindows()
        {
            Build(false);
        }

        public static void BuildWindowsFromCommandLine()
        {
            bool ok = Build(System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-mkd-dev") >= 0);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool Build(bool development)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath)!);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { BuilderUtil.GameScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.StandaloneWindows64,
                options = development ? BuildOptions.Development : BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"[Builder] Build {summary.result}: {summary.totalSize / (1024 * 1024)} MB, {summary.totalErrors} errors, {summary.totalTime.TotalSeconds:F0}s");
            return summary.result == BuildResult.Succeeded;
        }
    }
}
