using DigiPhant;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Opens the dream scene, adds a temporary autopilot/frame-time probe (not saved), and enters
    /// Play mode in the real editor window. Results: Captures/perf-&lt;label&gt;.txt.
    /// Menu: DigiPhant > When Elephants Fly > Measure Frame Rate (Play).
    /// Command line (editor window, not batchmode): -executeMethod ...DreamPerfRunner.RunFromCommandLine
    /// </summary>
    public static class DreamPerfRunner
    {
        [MenuItem("DigiPhant/When Elephants Fly/Measure Frame Rate (Play)")]
        public static void RunMenu() => Run(false);

        public static void RunFromCommandLine() => Run(true);

        static void Run(bool quit)
        {
            if (EditorApplication.isPlaying) return;
            if (EditorSceneManager.GetActiveScene().path != DreamWorldBuilder.ScenePath)
            {
                if (!quit && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(DreamWorldBuilder.ScenePath, OpenSceneMode.Single);
            }
            var probe = new GameObject("Perf Probe (temporary)").AddComponent<DreamPerfProbe>();
            probe.locomotion = Object.FindAnyObjectByType<DigiPhantLocomotion>();
            probe.route = Object.FindAnyObjectByType<DreamRoute>();
            probe.quitWhenDone = quit;
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-perfLabel");
            if (i >= 0 && i + 1 < args.Length) probe.label = args[i + 1];
            EditorApplication.EnterPlaymode();
        }
    }
}
