using System.Collections.Generic;
using System.IO;
using System.Linq;
using DigiPhant;
using UnityEngine;

namespace WhenElephantsFly
{
    /// <summary>
    /// Test-only: walks the elephant along the route through DigiPhant's test sliders (no camera
    /// needed) and records frame times. Added temporarily by DreamPerfRunner; never saved in the scene.
    /// Writes Captures/perf-&lt;label&gt;.txt and, when launched by the runner, quits the editor.
    /// </summary>
    public class DreamPerfProbe : MonoBehaviour
    {
        public DigiPhantLocomotion locomotion;
        public DreamRoute route;
        public float warmupSeconds = 6;
        public float measureSeconds = 40;
        [Range(0, 1)] public float throttle = 1;
        public string label = "demo";
        public bool quitWhenDone;

        readonly List<float> frames = new List<float>();
        float started, bestDistance;

        void Start() { started = Time.realtimeSinceStartup; }

        /// <summary>Standalone test builds: run with -dreamPerf to measure and quit automatically.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Application.isEditor || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-dreamPerf") < 0) return;
            Application.runInBackground = true; // keep measuring even if the window opens behind others
            Debug.Log("DREAM_PERF probe starting");
            var probe = new GameObject("Perf Probe").AddComponent<DreamPerfProbe>();
            probe.locomotion = FindAnyObjectByType<DigiPhantLocomotion>();
            probe.route = FindAnyObjectByType<DreamRoute>();
            probe.label = "player-demo";
            int mi = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-measure");
            if (mi >= 0 && float.TryParse(System.Environment.GetCommandLineArgs()[mi + 1], out float secs)) probe.measureSeconds = secs;
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noGuide") >= 0)
            {
                // A/B check: measure without the wayfinding.
                var guide = FindAnyObjectByType<DreamGuide>();
                if (guide) guide.gameObject.SetActive(false);
                var current = GameObject.Find("Light Current (path guide)");
                if (current) current.SetActive(false);
                probe.label = "player-demo-noguide";
            }
            probe.quitWhenDone = true;
        }

        void Update()
        {
            if (!locomotion || !route) return;
            var travel = locomotion.travelRoot;
            // Look-ahead steering toward the route a few metres past the elephant's nearest point.
            float along = NearestDistance(travel.position);
            bestDistance = Mathf.Max(bestDistance, along);
            var target = route.Evaluate(along + 7, out _);
            var to = target - travel.position; to.y = 0;
            float angle = Vector3.SignedAngle(travel.forward, to, Vector3.up);
            locomotion.testSteering = Mathf.Clamp(angle / 35f, -1, 1);
            locomotion.testForward = throttle * Mathf.Lerp(1, .55f, Mathf.Abs(locomotion.testSteering));

            float t = Time.realtimeSinceStartup - started;
            if (t > warmupSeconds) frames.Add(Time.unscaledDeltaTime);
            if (t > warmupSeconds + measureSeconds) Finish();
        }

        float NearestDistance(Vector3 p)
        {
            float best = float.MaxValue, at = 0, acc = 0;
            for (int i = 1; i < route.points.Count; i++)
            {
                var a = route.points[i - 1]; var b = route.points[i];
                var ab = b - a; ab.y = 0;
                var ap = p - a; ap.y = 0;
                float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                float d = (ap - ab * t).magnitude;
                if (d < best) { best = d; at = acc + ab.magnitude * t; }
                acc += ab.magnitude;
            }
            return at;
        }

        void Finish()
        {
            enabled = false;
            var sorted = frames.OrderBy(f => f).ToList();
            float avg = frames.Average();
            float p95 = sorted[(int)(sorted.Count * .95f)], p99 = sorted[(int)(sorted.Count * .99f)];
            int slow = frames.Count(f => f > 1f / 30);
            string report =
                $"label: {label}\nscreen: {Screen.width}x{Screen.height}\npipeline: {UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.name}\n" +
                $"frames: {frames.Count} over {measureSeconds}s\naverage fps: {1 / avg:F1}\n" +
                $"95th percentile frame: {p95 * 1000:F1} ms ({1 / p95:F0} fps)\n99th percentile frame: {p99 * 1000:F1} ms\n" +
                $"frames slower than 30 fps: {slow} ({100f * slow / frames.Count:F1}%)\nroute distance reached: {bestDistance:F1} of {route.Length:F0} m\n";
            var dir = Application.isEditor ? Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Captures")
                : System.Environment.GetEnvironmentVariable("DREAM_PERF_DIR") ?? Application.persistentDataPath;
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, $"perf-{label}.txt"), report);
            Debug.Log("DREAM_PERF\n" + report);
#if UNITY_EDITOR
            if (quitWhenDone) UnityEditor.EditorApplication.Exit(0);
#else
            if (quitWhenDone) Application.Quit();
#endif
        }
    }
}
