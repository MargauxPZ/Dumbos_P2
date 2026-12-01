using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace WhenElephantsFly.Flight
{
    /// <summary>
    /// SIMULATED-INPUT autopilot for checking flight in a real Play loop (DigiPhant locomotion, animation,
    /// execution order, camera, effects, recorder) and measuring frame rate while flying.
    /// Standalone test builds: run with -dreamFlightDemo (optionally -measure seconds); it logs DREAM_FLIGHT_DEMO
    /// lines, writes Captures/flight-demo.txt next to the build (or the data folder) and quits.
    /// In the editor, enable "Run Demo" on this component before pressing Play.
    /// </summary>
    [DefaultExecutionOrder(10000)]   // after the camera rig: frames are captured with the camera in place
    public class FlightDemo : MonoBehaviour
    {
        public bool runDemo;
        public ElephantFlight flight;
        public FlightInputHub hub;
        public bool quitWhenDone;
        [Tooltip("Play the game instead of the flight script: an autopilot follows Glow through all six levels (-dreamGameDemo).")]
        public bool gameDemo;
        Game.GameDirector game;
        Game.GameAutopilot pilot;

        readonly List<float> frames = new List<float>();
        readonly List<string> log = new List<string>();
        float started, nextStatus, flapStart = -1, finishedAt = -1;
        Vector3 home;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            var args = System.Environment.GetCommandLineArgs();
            bool gameRun = System.Array.IndexOf(args, "-dreamGameDemo") >= 0;
            if (Application.isEditor || (System.Array.IndexOf(args, "-dreamFlightDemo") < 0 && !gameRun)) return;
            Application.runInBackground = true;
            var demo = FindAnyObjectByType<FlightDemo>();
            if (!demo) demo = new GameObject("Flight Demo").AddComponent<FlightDemo>();
            demo.runDemo = true; demo.quitWhenDone = true; demo.gameDemo = gameRun;
            demo.imperfectPilot = System.Array.IndexOf(args, "-humanPilot") >= 0;
            int speedArg = System.Array.IndexOf(args, "-gameSpeed");
            if (speedArg >= 0 && speedArg + 1 < args.Length && float.TryParse(args[speedArg + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float speed))
                Time.timeScale = Mathf.Clamp(speed, .25f, 4);
            var director = FindAnyObjectByType<Game.GameDirector>();
            if (director) { director.resumeSavedProgress = false; director.saveProgress = false; }
            var hud = FindAnyObjectByType<FlightHud>();
            if (hud) hud.tutorialWhenUncalibrated = false;   // before its Start: no tutorial in the scripted demo
        }

        public const string EditorAutopilotFlag = "WEF_GameAutopilot";
        [Tooltip("The demo's simulated player is deliberately imperfect (late, coarse, wandering input), like a person (-humanPilot).")]
        public bool imperfectPilot;

        void Start()
        {
#if UNITY_EDITOR
            // Diagnostics › Play with Autopilot: a simulated game session (nothing is saved, nothing persists).
            if (UnityEditor.SessionState.GetBool(EditorAutopilotFlag, false)) { runDemo = true; gameDemo = true; }
#endif
            if (!runDemo) { enabled = false; return; }
            if (!flight) flight = FindAnyObjectByType<ElephantFlight>();
            if (!hub) hub = FindAnyObjectByType<FlightInputHub>();
            var hud = FindAnyObjectByType<FlightHud>();
            if (hud) hud.End(false);                 // no tutorial during the scripted demo
            if (flight) flight.allowTakeoff = true;
            started = Time.time;
            home = flight.transform.position;
            // DREAM_VIDEO_DIR: save every frame (fixed 30 fps game time) for a video of the demo flight.
            videoDir = System.Environment.GetEnvironmentVariable("DREAM_VIDEO_DIR");
            if (!string.IsNullOrEmpty(videoDir)) { Directory.CreateDirectory(videoDir); Time.captureFramerate = 30; }
            if (gameDemo && (game = FindAnyObjectByType<Game.GameDirector>()))
            {
                pilot = new Game.GameAutopilot(game, flight, imperfectPilot);
                hub.scripted = () => pilot.Intent(Time.time - started);
                game.Event += (k, d) => { if (k != "collision") Write($"game {k} {d} (level {game.LevelIndex + 1}, {game.RequiredCollected}/{game.RequiredTotal}, score {game.Score})"); };
            }
            else hub.scripted = Script;
            flight.Event += (k, d) => { if (!gameDemo || k == "collision") Write($"event {k} {d}"); };
            Write("start (simulated input)");
        }

        RenderTexture videoTarget; Texture2D videoFrameTex;

        /// <summary>Off-screen runs (-batchmode) have no screen to capture: render the game camera itself (no on-screen interface).</summary>
        void LateUpdate()
        {
            if (string.IsNullOrEmpty(videoDir) || !Application.isBatchMode) return;
            var cam = Camera.main;
            if (!cam) return;
            if (!videoTarget) { videoTarget = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; videoFrameTex = new Texture2D(1280, 720, TextureFormat.RGB24, false); }
            var oldTarget = cam.targetTexture; var oldRect = cam.rect;
            cam.targetTexture = videoTarget; cam.rect = new Rect(0, 0, 1, 1);
            cam.Render();
            cam.targetTexture = oldTarget; cam.rect = oldRect;
            var prev = RenderTexture.active; RenderTexture.active = videoTarget;
            videoFrameTex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); videoFrameTex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(videoDir, $"frame{videoFrame++:00000}.jpg"), videoFrameTex.EncodeToJPG(90));
        }

        void Write(string s)
        {
            string line = $"[{Time.time - started:F1}s] {s}";
            log.Add(line);
            Debug.Log("DREAM_FLIGHT_DEMO " + line);
        }

        /// <summary>The script: take-off, climb, glide, turns, speed, brake and hover, descend and land, take off again.</summary>
        FlightIntent Script()
        {
            float t = Time.time - started;
            bool flap = false, glide = false, brake = false, homing = false; float bank = 0, lean = 0; float? pitch = null;
            if (t < 2) { }
            else if (t < 8) flap = true;
            else if (t < 14) { flap = true; pitch = .8f; }
            else if (t < 18) { glide = true; pitch = 0; }
            else if (t < 22) { glide = true; bank = -.8f; pitch = 0; }
            else if (t < 26) { flap = true; bank = .8f; pitch = .3f; }
            else if (t < 29) { flap = true; lean = 1; pitch = 0; }
            else if (t < 33) { brake = true; pitch = 0; }
            else if (t < 36) { brake = true; pitch = .8f; }
            else if (t < 40) { glide = true; }
            else if (t < 54) { flap = true; pitch = 0; homing = true; }
            else if (t < 90 && flight.Airborne) { glide = true; pitch = -.9f; homing = true; }
            else if (t < 90) { }
            if (flap) { if (flapStart < 0) flapStart = t; } else flapStart = -1;
            if (homing)
            {
                var to = home - flight.transform.position;
                bank = Mathf.Clamp(Mathf.DeltaAngle(flight.Heading, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg) / 40, -1, 1);
            }
            return SimulatedFlightInput.Synth(flap ? t - flapStart : -1, 1.2f, 55, 85, glide, bank, lean, brake, pitch);
        }

        readonly float[] shotTimes = { 1.2f, 3.5f, 7f, 15f, 21f, 34f, 65.5f };
        int nextShot;
        FlightHud hud;

        string videoDir;
        int videoFrame;

        void Update()
        {
            float t = Time.time - started;
            if (!string.IsNullOrEmpty(videoDir) && !Application.isBatchMode) ScreenCapture.CaptureScreenshot(Path.Combine(videoDir, $"frame{videoFrame++:00000}.png"));
            // Screenshots (they include the HUD), and a glimpse of the tutorial card at the start.
            if (!hud) hud = FindAnyObjectByType<FlightHud>();
            if (hud && !gameDemo && t > .3f && t < .5f && !hud.TutorialActive) hud.Begin();
            if (hud && t > 1.6f && t < 2 && hud.TutorialActive) { hud.End(false); flight.allowTakeoff = true; }
            if (nextShot < shotTimes.Length && t >= shotTimes[nextShot])
            {
                string dir = System.Environment.GetEnvironmentVariable("DREAM_PERF_DIR");
                if (!string.IsNullOrEmpty(dir)) ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"flight-demo-{nextShot + 1:00}-{t:F0}s.png"));
                nextShot++;
            }
            if (t > 2) frames.Add(Time.unscaledDeltaTime);
            if (t >= nextStatus)
            {
                nextStatus = t + 2;
                var p = flight.transform.position;
                Write($"{flight.State} alt {flight.Altitude:F1} m speed {flight.Speed:F1} heading {flight.Heading:F0} pos ({p.x:F0},{p.y:F0},{p.z:F0})");
            }
            if (gameDemo)
            {
                if ((game && game.Mode == Game.GameMode.Finished && t - finishedAt > 8) || t > 1500) Finish();
                if (game && game.Mode == Game.GameMode.Finished && finishedAt < 0) finishedAt = t;
                return;
            }
            bool landedAfterFlight = flight.Landings > 0 && !flight.Airborne;
            if (t > 92 || (landedAfterFlight && t > 46 && flight.StateTime > 2)) Finish();
        }

        void Finish()
        {
            enabled = false;
            hub.scripted = null;
            frames.Sort();
            float avg = 0; foreach (var f in frames) avg += f; avg /= Mathf.Max(1, frames.Count);
            float p95 = frames.Count > 0 ? frames[(int)(frames.Count * .95f)] : 0;
            int slow = 0; foreach (var f in frames) if (f > 1 / 30f) slow++;
            Write($"done: takeoffs {flight.Takeoffs} landings {flight.Landings} collisions {flight.Collisions} final {flight.State}");
            if (gameDemo && game)
            {
                var p = game.Progress;
                Write($"game: mode {game.Mode}, level {game.LevelIndex + 1}, score {game.Score}, unlocked {p.unlocked}");
                for (int i = 0; i < game.LevelCount; i++)
                    Write($"  level {i + 1} {game.levels.levels[i].name}: complete {p.Level(i).complete}, {p.Level(i).required.Count}/{game.levels.levels[i].required.Count}, {p.Level(i).seconds:F0} s, {p.Level(i).collisions} bumps, {p.Level(i).recoveries} recoveries");
            }
            Write($"frames {frames.Count}: average {1 / Mathf.Max(avg, 1e-4f):F1} fps, 95th percentile {p95 * 1000:F1} ms, {slow} frames under 30 fps, {Screen.width}x{Screen.height}");
            string dir = Application.isEditor ? Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Captures") : Application.persistentDataPath;
            if (System.Environment.GetEnvironmentVariable("DREAM_PERF_DIR") is string env && env.Length > 0) dir = env;
            Directory.CreateDirectory(dir);
            File.WriteAllLines(Path.Combine(dir, "flight-demo.txt"), log);
            if (quitWhenDone) Application.Quit();
        }
    }
}
