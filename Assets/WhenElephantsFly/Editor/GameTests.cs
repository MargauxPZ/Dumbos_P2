using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WhenElephantsFly.Flight;
using WhenElephantsFly.Game;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Game checks with SIMULATED input (no camera, no microphone):
    ///  - progression rules: no duplicate points, no skipping levels, locked replays, recovery keeps points, saving;
    ///  - the layout: every collectible clear of scenery, above the floor, inside the flight area;
    ///  - a full playthrough: an autopilot that only follows Glow (never the hidden targets) flies all six levels
    ///    with synthetic body and voice input through the real flight controller.
    /// Batch: -executeMethod WhenElephantsFly.EditorTools.GameTests.RunFromCommandLine
    /// </summary>
    public static class GameTests
    {
        static int passed, failed;
        static readonly StringBuilder report = new StringBuilder();

        [MenuItem("DigiPhant/When Elephants Fly/Game/Run Game Tests (simulated input)")]
        public static void RunMenu() => Run();

        public static void RunFromCommandLine()
        {
            EditorSceneManager.OpenScene(DreamWorldBuilder.ScenePath, OpenSceneMode.Single);
            Run();
        }

        /// <summary>Plays the game in the editor with the Glow-following autopilot (simulated input, nothing saved).</summary>
        [MenuItem("DigiPhant/When Elephants Fly/Game/Play with Autopilot (simulated input)")]
        public static void PlayWithAutopilot()
        {
            SessionState.SetBool(WhenElephantsFly.Flight.FlightDemo.EditorAutopilotFlag, true);
            EditorApplication.playModeStateChanged -= ClearAutopilot;
            EditorApplication.playModeStateChanged += ClearAutopilot;
            EditorApplication.isPlaying = true;
        }

        static void ClearAutopilot(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode) return;
            SessionState.SetBool(WhenElephantsFly.Flight.FlightDemo.EditorAutopilotFlag, false);
            EditorApplication.playModeStateChanged -= ClearAutopilot;
        }

        /// <summary>Stills of the game objects in the world (edit mode, off-screen): Captures/game-stills.</summary>
        public static void CaptureFromCommandLine()
        {
            EditorSceneManager.OpenScene(DreamWorldBuilder.ScenePath, OpenSceneMode.Single);
            var d = Object.FindAnyObjectByType<GameDirector>();
            var flight = Object.FindAnyObjectByType<ElephantFlight>();
            var cam = Camera.main;
            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Captures", "game-stills");
            Directory.CreateDirectory(dir);
            var lighting = Object.FindAnyObjectByType<SpatialLighting>();
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            Fresh(d, flight);
            d.Progress.unlocked = 6;
            void Shot(string name, Vector3 from, Vector3 at)
            {
                foreach (var c in Object.FindObjectsByType<GameCollectible>(FindObjectsSortMode.None)) c.ShowNow();
                foreach (var g in Object.FindObjectsByType<GameGateway>(FindObjectsSortMode.None)) g.ShowNow();
                if (lighting) lighting.ApplyAt(flight.travel.position);
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                foreach (var c in Object.FindObjectsByType<GameCollectible>(FindObjectsSortMode.None)) c.ShowNow();   // halos face the camera
                cam.rect = new Rect(0, 0, 1, 1);   // full frame (the DigiPhant panel narrows it in the scene)
                cam.fieldOfView = 55; cam.targetTexture = rt;
                for (int i = 0; i < 3; i++) cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            void Glow(int steps) { for (int i = 0; i < steps; i++) d.glow.GameUpdate(1 / 30f); }
            try
            {
                // Level 1 from behind the elephant at the start: first stars and Glow.
                Glow(60);
                var e = flight.travel.position;
                Shot("01 level 1 start", e + new Vector3(0, 6, -13), d.Required[1].Position);
                // Level 3: the star in the donut, from the street.
                d.ReplayLevel(2); Glow(60);
                var donut = d.Required[3].Position;
                Shot("02 donut star", donut + new Vector3(-2, 3, -22), donut);
                // Level 4: stars around the beignet balloons.
                d.ReplayLevel(3); Glow(60);
                Shot("03 balloon stars", d.Required[2].Position + new Vector3(-30, 8, -35), d.Required[3].Position);
                // Level 5: the undulating line over the sea toward the sunset.
                d.ReplayLevel(4); Glow(60);
                Shot("04 sunset stars", d.Required[0].Position + new Vector3(25, 12, -30), d.Required[3].Position);
                // A gateway: finish level 1 by visiting its stars, then look at level 2's entrance.
                d.ReplayLevel(0);
                foreach (var c in d.Required.ToArray()) { Visit(d, flight, c.Position + Vector3.right * 6, true); Visit(d, flight, c.Position); }
                if (d.Gateway) { Glow(60); var g = d.Gateway.transform; Shot("05 gateway", g.position - g.forward * 28 + Vector3.up * 6, g.position); }
                // Close-up of a star and Glow.
                d.ReplayLevel(0); Glow(90);
                var s0 = d.Required[0].Position;
                Shot("06 star close-up", s0 + new Vector3(4, 1.5f, -7), s0);
            }
            finally
            {
                cam.targetTexture = null; RenderTexture.active = null; Object.DestroyImmediate(rt);
            }
            Debug.Log("GAME_STILLS done " + dir);
        }

        static void Check(bool ok, string what)
        {
            if (ok) passed++; else failed++;
            string line = (ok ? "PASS " : "FAIL ") + what;
            report.AppendLine(line);
            Debug.Log("GAME_TEST " + line);
        }

        static void Run()
        {
            passed = failed = 0; report.Clear();
            TestProgress();
            var director = Object.FindAnyObjectByType<GameDirector>();
            var flight = Object.FindAnyObjectByType<ElephantFlight>();
            if (!director || !flight || !director.levels) { Check(false, "game set up in the scene (Rebuild World)"); Finish(); return; }
            var problems = GameSetup.Validate(director.levels, flight);
            Check(problems.Count == 0, "every collectible clear of scenery, above the floor and inside the flight area" + (problems.Count > 0 ? ":\n  " + string.Join("\n  ", problems) : ""));
            var counts = director.levels.levels.Select(l => l.required.Count).ToArray();
            Check(counts.SequenceEqual(new[] { 5, 7, 8, 10, 10, 12 }), $"required collectibles per level 5/7/8/10/10/12 ({string.Join("/", counts)})");
            var savedPos = flight.travel.position; var savedRot = flight.travel.rotation;
            try
            {
                TestRules(director, flight);
                TestPlaythrough(director, flight);
            }
            finally
            {
                director.manualStep = false;
                foreach (var g in GameObject.FindObjectsByType<GameCollectible>(FindObjectsSortMode.None)) Object.DestroyImmediate(g.gameObject);
                foreach (var g in GameObject.FindObjectsByType<GameGateway>(FindObjectsSortMode.None)) Object.DestroyImmediate(g.gameObject);
                var root = GameObject.Find("Game Objects"); if (root) Object.DestroyImmediate(root);
                flight.travel.SetPositionAndRotation(savedPos, savedRot);
                flight.ResetToGround();
                EditorSceneManager.MarkSceneDirty(flight.gameObject.scene);   // not saved: the batch run quits without saving
            }
            Finish();
        }

        static void Finish()
        {
            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Captures", "game-tests");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "report.txt"), report.ToString());
            Debug.Log($"GAME_TESTS passed {passed} failed {failed}\n{report}");
        }

        // ---------------- progress rules (no scene) ----------------

        static void TestProgress()
        {
            var set = ScriptableObject.CreateInstance<GameLevelSet>();
            var p = new GameProgress();
            p.BeginRun(0);
            Check(p.Collect(0, 0, false) && !p.Collect(0, 0, false), "a collectible counts once (no duplicates)");
            p.Collect(0, 1, false); p.Collect(0, 0, true);
            Check(p.Score(set) == 250, $"score: 2 required × 100 + 1 bonus × 50 = 250 ({p.Score(set)})");
            p.Level(0).best = 500; p.BeginRun(0);
            Check(p.Score(set) == 500 && p.Level(0).required.Count == 0, "replaying a level keeps its best score");
            string path = Path.Combine(Path.GetTempPath(), "wef-progress-test.json");
            p.unlocked = 3; p.currentLevel = 2; p.Save(path);
            var q = GameProgress.Load(path);
            Check(q.unlocked == 3 && q.currentLevel == 2 && q.Level(0).best == 500, "progress saves and loads (unlocked levels, current level, best scores)");
            File.Delete(path);
            Object.DestroyImmediate(set);
        }

        // ---------------- rules in the scene ----------------

        static void Fresh(GameDirector d, ElephantFlight flight)
        {
            d.manualStep = true; d.saveProgress = false;
            foreach (var b in Object.FindObjectsByType<DreamBalloonDrift>(FindObjectsSortMode.None)) { b.angularSpeed = 0; b.Apply(0); }
            if (flight.locomotion) flight.locomotion.ResetPosition();
            flight.travel.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            flight.ResetToGround();
            Physics.SyncTransforms();
            d.Begin(new GameProgress());
        }

        /// <summary>Moves the elephant's body centre to p: flying there (the path counts) or jumping (it doesn't).</summary>
        static void Visit(GameDirector d, ElephantFlight flight, Vector3 p, bool jump = false)
        {
            flight.Teleport(p - Vector3.up * flight.bodyCentre, flight.Heading, FlightState.Hovering, 0);
            if (jump) d.Teleported();
            d.Step(1 / 60f);
        }

        static void TestRules(GameDirector d, ElephantFlight flight)
        {
            Fresh(d, flight);
            Check(d.LevelIndex == 0 && d.Mode == GameMode.Playing && d.RequiredTotal == 5, "a new game starts at level 1 with 5 required collectibles");
            Check(d.glow && d.glow.game == d && d.GlowTarget.HasValue, "Glow is the game's guide and has an objective");
            // Skipping ahead: flying to a level-3 collectible does nothing while level 1 is on.
            var donut = d.levels.levels[2].required[3].position;
            Visit(d, flight, donut + Vector3.forward * 20, true); Visit(d, flight, donut);
            Check(d.RequiredCollected == 0 && d.Progress.Level(2).required.Count == 0 && d.LevelIndex == 0, "later levels can't be collected early (no skipping)");
            d.ReplayLevel(3);
            Check(d.LevelIndex == 0, "a locked level can't be started");
            // Duplicates.
            var first = d.Required[0].Position;
            Visit(d, flight, first + Vector3.right * 15, true); Visit(d, flight, first);
            Visit(d, flight, first + Vector3.right * 15, true); Visit(d, flight, first);
            Check(d.RequiredCollected == 1 && d.Score == 100, $"flying through a star twice counts once ({d.RequiredCollected}, score {d.Score})");
            // Recovery keeps points.
            int score = d.Score;
            Visit(d, flight, first + new Vector3(60, 30, 60), true);
            d.Recover("test");
            Check(d.Score == score && Vector3.Distance(flight.travel.position, first) < 3, $"recovery returns to the last star and keeps the points ({Vector3.Distance(flight.travel.position, first):F1} m)");
            Check(d.NextRequired == d.Required[1], "after recovery Glow's objective is still the next star");
        }

        // ---------------- full playthrough ----------------

        static void TestPlaythrough(GameDirector d, ElephantFlight flight)
        {
            Fresh(d, flight);
            var glow = d.glow;
            var drifts = Object.FindObjectsByType<DreamBalloonDrift>(FindObjectsSortMode.None);
            const float dt = 1 / 40f;
            float t = 0, levelStart = 0;
            var pilot = new GameAutopilot(d, flight);
            int lastLevel = 0, guidedSteps = 0, guideSamples = 0;
            var times = new float[d.LevelCount]; var collisions = new int[d.LevelCount]; var recov = new int[d.LevelCount];
            int c0 = flight.Collisions; int failedLevel = -1;
            var trace = new StringBuilder("t,level,mode,collected,x,y,z,state,speed,glow_x,glow_y,glow_z\n");
            int recoveries = 0;
            var bumpLog = new StringBuilder();
            void Count(string kind, string detail)
            {
                if (kind == "recover") { recoveries++; bumpLog.AppendLine($"  L{d.LevelIndex + 1} recover ({detail}) at {d.ElephantCentre} t={t:F1}"); }
                if (kind == "collision") bumpLog.AppendLine($"  L{d.LevelIndex + 1} bump {detail} at {d.ElephantCentre} star {(d.NextRequired ? d.NextRequired.index + 1 : 0)} t={t:F1}");
            }
            d.Event += Count;
            glow.SnapNow();
            while (d.Mode != GameMode.Finished && t < 2400)
            {
                var e = d.ElephantCentre;
                glow.GameUpdate(dt);
                var target = glow.transform.position;   // the autopilot sees only Glow
                var intent = pilot.Intent(t);
                flight.Step(dt, intent);
                d.Step(dt);
                if (Mathf.Repeat(t, .5f) < dt) { foreach (var b in drifts) b.Apply(t); Physics.SyncTransforms(); }
                // Is Glow pointing the right way? Compare with the true objective, when it is more than a lead away.
                var obj = d.GlowTarget;
                if (obj.HasValue && Vector3.Distance(e, obj.Value) > 25 && Mathf.Repeat(t, 1) < dt)
                {
                    guideSamples++;
                    var a = obj.Value - e; var g = glow.transform.position - e; a.y = 0; g.y = 0;
                    if (Vector3.Angle(a, g) < 60) guidedSteps++;
                }
                if (d.LevelIndex != lastLevel)
                {
                    times[lastLevel] = t - levelStart; collisions[lastLevel] = flight.Collisions - c0; recov[lastLevel] = recoveries;
                    levelStart = t; lastLevel = d.LevelIndex; c0 = flight.Collisions; recoveries = 0;
                }
                if (Mathf.Repeat(t, .5f) < dt)
                    trace.AppendLine($"{t:F1},{d.LevelIndex + 1},{d.Mode},{d.RequiredCollected},{e.x:F1},{e.y:F1},{e.z:F1},{flight.State},{flight.Speed:F1},{target.x:F1},{target.y:F1},{target.z:F1}");
                if (t - levelStart > 420) { failedLevel = d.LevelIndex; break; }
                t += dt;
            }
            d.Event -= Count;
            report.AppendLine("bumps and recoveries:\n" + bumpLog);
            times[lastLevel] = t - levelStart; collisions[lastLevel] = flight.Collisions - c0; recov[lastLevel] = recoveries;
            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Captures", "game-tests");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "playthrough.csv"), trace.ToString());
            for (int i = 0; i < d.LevelCount; i++)
            {
                var rec = d.Progress.Level(i);
                Check(rec.complete, $"level {i + 1} {d.levels.levels[i].name}: completed by following Glow ({rec.required.Count}/{d.levels.levels[i].required.Count} stars, {times[i]:F0} s, {collisions[i]} bumps, {recov[i]} recoveries)");
            }
            if (failedLevel >= 0)
            {
                var next = d.Objective;
                Check(false, $"stalled in level {failedLevel + 1} on {(d.Mode == GameMode.ToGateway ? "the gateway" : "star " + (d.NextRequired ? d.NextRequired.index + 1 : -1))} at {next} (elephant {d.ElephantCentre})");
            }
            Check(d.Mode == GameMode.Finished, $"the game reaches its finale ({t / 60:F1} min of flight)");
            int expected = d.levels.levels.Sum(l => l.required.Count) * d.levels.requiredPoints + Enumerable.Range(0, d.LevelCount).Sum(i => d.Progress.Level(i).bonus.Count) * d.levels.bonusPoints;
            Check(d.Score == expected, $"score matches the collectibles exactly ({d.Score} = {expected})");
            float guided = guideSamples > 0 ? guidedSteps / (float)guideSamples : 0;
            Check(guided > .85f, $"Glow points toward the objective {guided * 100:F0}% of the time when it is far (detours around scenery excepted)");
        }
    }
}
