using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>Builds a macOS test player containing only the dream scene (for honest frame-rate checks).</summary>
    public static class DreamPerfBuild
    {
        public static void BuildFromCommandLine()
        {
            var options = new BuildPlayerOptions
            {
                scenes = new[] { DreamWorldBuilder.ScenePath },
                target = BuildTarget.StandaloneOSX,
                locationPathName = "Builds/DreamPerfTest/DreamPerfTest.app",
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"DREAM_PERF_BUILD {report.summary.result} {report.summary.totalTime} {report.summary.totalErrors} errors");
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
