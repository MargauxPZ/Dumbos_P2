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
                // One view per world through its first sculptural gate, from the approach (what the player sees).
                string[] names = { "01 playground", "02 gummy", "03 paris", "04 bakery", "05 sunset", "06 sugar storm" };
                for (int li = 0; li < d.LevelCount; li++)
                {
                    d.ReplayLevel(li); Glow(60);
                    var gates = d.Required.Where(c => c.IsGate).ToList();
                    if (gates.Count == 0) continue;
                    var g = gates[Mathf.Min(gates.Count - 1, li == 0 ? 1 : 0)];
                    var ax = g.Axis; float back = g.spot.holeRadius * 3 + 14 + (g.spot.gate == GateShape.Tunnel ? g.spot.length / 2 : 0);
                    Shot($"{names[li]} - gate {g.spot.gate}", g.Position - ax * back + Vector3.up * 4 + Vector3.Cross(Vector3.up, ax).normalized * 5, g.Position + ax * 10);
                    if (gates.Count > 2) { var g2 = gates[2]; Shot($"{names[li]} - course", g2.Position - g2.Axis * 40 + Vector3.up * 14, g2.Position); }
                }
                // A completed gate next to one still to do.
                d.ReplayLevel(4); Glow(30);
                var first = d.Required[0];
                Visit(d, flight, first.Position - first.Axis * 6, true); Visit(d, flight, first.Position + first.Axis * 6);
                Shot("07 completed gate (gold) and next", first.Position - first.Axis * 30 + Vector3.up * 8 + Vector3.Cross(Vector3.up, first.Axis).normalized * 12, first.Position + first.Axis * 15);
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
            director.flightAssist = true;   // the play-through checks measure the game with its assistance available
            var problems = GameSetup.Validate(director.levels, flight);
            Check(problems.Count == 0, "every collectible clear of scenery, above the floor and inside the flight area" + (problems.Count > 0 ? ":\n  " + string.Join("\n  ", problems) : ""));
            var counts = director.levels.levels.Select(l => l.required.Count).ToArray();
            Check(counts.All(n => n >= 4), $"every level has at least 4 circles ({string.Join("/", counts)}, {counts.Sum()} in all)");
            Check(director.levels.levels.All(l => l.route != null && l.route.Count > 20), "every level has a flight line");
            Check(director.levels.levels.SelectMany(l => l.required).Where(s => s.IsGate).All(s => Mathf.Abs(s.axis.normalized.y) <= Mathf.Sin(20.5f * Mathf.Deg2Rad)),
                  "every circle is within 20° of upright (the elephant can't fly straight up through it)");
            TestCourse(director, flight);
            var savedPos = flight.travel.position; var savedRot = flight.travel.rotation;
            try
            {
                TestRules(director, flight);
                TestMissAndReturn(director, flight);
                TestLost(director, flight);
                TestHumanPilot(director, flight);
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
            Check(d.LevelIndex == 0 && d.Mode == GameMode.Playing && d.StarsTotal == d.levels.levels[0].required.Count, $"a new game starts at level 1 with its {d.StarsTotal} circles");
            Check(d.glow && d.glow.game == d && d.GlowTarget.HasValue, "Glow is the game's guide and has an objective");
            // Skipping ahead: flying through a level-3 circle does nothing while level 1 is on.
            var donut = d.levels.levels[2].required.First(x => x.special).position;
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
            var route = d.Route; float s0 = d.SpotDistance(d.Required[0]) + 12;
            var safe = route.Evaluate(s0) - Vector3.up * flight.bodyCentre; var along = route.Tangent(s0);
            float headingErr = Mathf.Abs(Mathf.DeltaAngle(flight.Heading, Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg));
            Check(d.Score == score && Vector3.Distance(flight.travel.position, safe) < 3 && headingErr < 5,
                  $"recovery returns to the flight line just past the last circle, facing along it, keeping the points ({Vector3.Distance(flight.travel.position, safe):F1} m, {headingErr:F0}°)");
            Check(d.NextRequired == d.Required[1], "after recovery Glow's objective is still the next circle");
            TestGates(d, flight);
        }

        static void TestGates(GameDirector d, ElephantFlight flight)
        {
            d.Progress.unlocked = d.LevelCount;
            d.ReplayLevel(1);
            var gate = d.Required[0];
            var axis = gate.Axis; var c = gate.Position; float r = gate.spot.holeRadius, give = d.Forgiveness(gate);
            var side = Vector3.Cross(axis, Vector3.up).normalized;
            if (side.sqrMagnitude < .1f) side = Vector3.right;
            // Past the outside of the frame: no.
            Visit(d, flight, c - axis * 6 + side * (r + give + 2.5f), true); Visit(d, flight, c + axis * 6 + side * (r + give + 2.5f));
            Check(!gate.Collected, $"flying past the outside of a circle doesn't count (level 2, circle 1, opening {r:F1} m)");
            // A miss leaves it the objective, and Glow's way still goes through its centre.
            var path = new System.Collections.Generic.List<Vector3>();
            bool led = d.NextRequired == gate && d.GlowPath(path) && PolylineDistance(path, c) < 1.2f;
            Check(led, "after a miss, Glow's way still goes through the circle's centre");
            // Slightly off-centre (over the frame's edge, within the forgiving margin): yes.
            Visit(d, flight, c - axis * 6 + side * (r + give * .5f), true); Visit(d, flight, c + axis * 6 + side * (r + give * .5f));
            Check(gate.Collected, $"a slightly off-centre pass counts ({r + give * .5f:F1} m from the centre, opening {r:F1} m + {give:F1} m forgiveness)");
            int score = d.Score;
            Visit(d, flight, c - axis * 6, true); Visit(d, flight, c + axis * 6);
            Check(d.Score == score, "a completed circle doesn't score again");
            Check(gate.CurrentRole == GameCollectible.Role.Done && d.Required[1].CurrentRole == GameCollectible.Role.Current
                  && (d.Required.Count < 3 || d.Required[2].CurrentRole == GameCollectible.Role.Next) && (d.Required.Count < 4 || d.Required[3].CurrentRole == GameCollectible.Role.Later),
                  "circle hierarchy: done, current (bright, pulsing), next (softer), later ones (dim)");
            d.ReplayLevel(0);
        }

        static float PolylineDistance(System.Collections.Generic.List<Vector3> pts, Vector3 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                var ab = pts[i + 1] - pts[i];
                float t = ab.sqrMagnitude < 1e-6f ? 0 : Mathf.Clamp01(Vector3.Dot(p - pts[i], ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector3.Distance(p, pts[i] + ab * t));
            }
            return best;
        }

        // ---------------- the course itself (geometry against the elephant's limits) ----------------

        static void TestCourse(GameDirector d, ElephantFlight flight)
        {
            var sb = new StringBuilder();
            for (int li = 0; li < d.LevelCount; li++)
            {
                var lv = d.levels.levels[li]; var route = lv.Route; var c = GameCourse.Levels[li];
                var m = GameCourse.Measure(lv, route, flight, li);
                sb.AppendLine($"  L{li + 1}: {m.length:F0} m, {m.gates} circles, spacing {m.minSpacing:F0}–{m.maxSpacing:F0} m, openings ≥ {m.minHole:F1} m, turn radius ≥ {m.minRadius:F0} m, " +
                              $"slope ≤ {Mathf.Atan(m.maxSlope) * Mathf.Rad2Deg:F0}°, curve into circles ≥ {m.tightestApproach:F0} m, next circle ≤ {m.worstNextAngle:F0}° off, {m.blockedSamples} blocked");
                Check(m.blockedSamples == 0, $"L{li + 1}: the flight line is clear of scenery for the elephant's body all the way");
                Check(m.minRadius >= c.minTurnRadius - 1.5f, $"L{li + 1}: no turn tighter than {c.minTurnRadius} m ({m.minRadius:F0} m; the elephant manages ~11.5 m)");
                Check(m.maxSlope <= c.maxSlope + .02f, $"L{li + 1}: climbs and descents within {Mathf.Atan(c.maxSlope) * Mathf.Rad2Deg:F0}° ({Mathf.Atan(m.maxSlope) * Mathf.Rad2Deg:F0}°; the elephant manages ~27°)");
                Check(m.tightestApproach >= c.approachRadius * .78f - 1, $"L{li + 1}: no sharp turn just before a circle (curve into circles ≥ {m.tightestApproach:F0} m)");
                Check(m.maxSpacing <= c.maxSpacing + 6 && m.minSpacing >= c.minSpacing - 12, $"L{li + 1}: circles neither crowded nor far apart ({m.minSpacing:F0}–{m.maxSpacing:F0} m)");
                Check(m.hiddenNext == 0, $"L{li + 1}: each circle can be seen from the one before (nothing in between)");
                bool special = li == 2;
                Check(lv.required.Where(x => x.IsGate).All(x => x.holeRadius >= c.hole - 1.01f), $"L{li + 1}: openings at least {c.hole - 1:F1} m in radius{(special ? " (the donut is the level's one precision opening)" : "")}");
            }
            var l1 = d.levels.levels[0];
            Check(l1.required[0].routeDistance < 26 && l1.required.Take(3).All(x => x.holeRadius >= 6.5f), $"the first circle comes right after take-off ({l1.required[0].routeDistance:F0} m along) and the first ones are big");
            report.AppendLine("course:\n" + sb);
        }

        // ---------------- missing a circle, getting lost ----------------

        static void Fly(GameDirector d, ElephantFlight flight, FlightIntent intent, float seconds)
        {
            for (float t = 0; t < seconds; t += 1 / 40f) { flight.Step(1 / 40f, intent); d.glow.GameUpdate(1 / 40f); d.Step(1 / 40f); }
        }

        static void TestMissAndReturn(GameDirector d, ElephantFlight flight)
        {
            Fresh(d, flight);
            d.Progress.unlocked = d.LevelCount;
            d.ReplayLevel(1);
            var first = d.Required[0];
            Visit(d, flight, first.Position - first.Axis * 6, true); Visit(d, flight, first.Position + first.Axis * 6);
            var gate = d.Required[1]; var after = d.Required.Count > 2 ? d.Required[2] : null;
            var route = d.Route; float gs = d.SpotDistance(gate);
            int score = d.Score, misses = d.MissCount;
            // Fly past it well outside the opening (22 m to the side, straight, no steering).
            var t0 = route.Tangent(gs - 30); var side = Vector3.Cross(Vector3.up, t0).normalized;
            var start = route.Evaluate(gs - 30) + side * 22;
            flight.Teleport(start - Vector3.up * flight.bodyCentre, Mathf.Atan2(t0.x, t0.z) * Mathf.Rad2Deg, FlightState.Gliding, 10); d.Teleported(); d.glow.SnapNow();
            var straight = SimulatedFlightInput.Synth(-1, 1.2f, 55, 85, true, 0, 0, false, 0);
            for (float t = 0; t < 7 && !d.Missed; t += 1 / 40f) Fly(d, flight, straight, 1 / 40f);
            Check(d.Missed && !gate.Collected && d.NextRequired == gate && d.Score == score && d.MissCount == misses + 1,
                  "flying past a circle: it stays the objective, nothing is lost, the miss is noticed");
            Check(after == null || after.CurrentRole != GameCollectible.Role.Current, "after a miss the next circle is not activated");
            var path = new System.Collections.Generic.List<Vector3>();
            d.GlowPath(path);
            var loop = new GameRoute(GameRoute.Resample(path, 2));
            float minR = 9999, minAt = 0; for (float x = 6; x < loop.Length - 6; x += 2) { float rr = loop.TurnRadius(x, 6); if (rr < minR) { minR = rr; minAt = x; } }
            float firstTurn = loop.HeadingChange(0, 12);
            if (minR < 13) Debug.Log("GAME_LOOP " + string.Join(" ", path.Select(q => $"({q.x:F0},{q.z:F0})")));
            Check(PolylineDistance(path, gate.Position) < 1.2f && minR >= 13 && firstTurn < 35,
                  $"Glow shows a flyable return loop back through the missed circle (tightest {minR:F0} m at {minAt:F0}/{loop.Length:F0} m, first 12 m turn {firstTurn:F0}°: no about-turn on the spot)" + (minR < 13 ? $" around {loop.Evaluate(minAt - 6)} {loop.Evaluate(minAt)} {loop.Evaluate(minAt + 6)}, circle {gate.Position}" : ""));
            // Follow Glow round (the simulated player only sees Glow).
            var pilot = new GameAutopilot(d, flight);
            float time = 0;
            while (!gate.Collected && time < 90) { var i = pilot.Intent(time); flight.Step(1 / 40f, i); d.glow.GameUpdate(1 / 40f); d.Step(1 / 40f); time += 1 / 40f; }
            Check(gate.Collected && d.Score == score + d.levels.requiredPoints, $"following Glow round the loop, the missed circle is completed ({time:F0} s)");
            // Optional return: miss again, then hover (palms up) to go back to the last circle.
            var g2 = d.NextRequired;
            if (g2)
            {
                float s2 = d.SpotDistance(g2); var t2 = route.Tangent(s2); var side2 = Vector3.Cross(Vector3.up, t2).normalized;
                flight.Teleport(g2.Position - t2 * 25 + side2 * 21 - Vector3.up * flight.bodyCentre, Mathf.Atan2(t2.x, t2.z) * Mathf.Rad2Deg, FlightState.Gliding, 10); d.Teleported();
                for (float t = 0; t < 7 && !d.Missed; t += 1 / 40f) Fly(d, flight, straight, 1 / 40f);
                bool wasMissed = d.Missed || d.Lost; int recov = d.Progress.Level(d.LevelIndex).recoveries;
                int before = d.Score;
                var hover = SimulatedFlightInput.Synth(-1, 1.2f, 55, 85, false, 0, 0, true, 0);
                Fly(d, flight, hover, d.returnHoldSeconds + 4);
                float s1 = d.SpotDistance(gate) + 12;
                Check(!d.Missed && d.Score == before && Vector3.Distance(flight.travel.position + Vector3.up * flight.bodyCentre, route.Evaluate(s1)) < 4,
                      $"when missed, hovering with both palms up returns to the last circle (points kept; missed {wasMissed}, recovered {d.Progress.Level(d.LevelIndex).recoveries > recov}, {flight.State}, {Vector3.Distance(flight.travel.position + Vector3.up * flight.bodyCentre, route.Evaluate(s1)):F1} m)");
            }
        }

        static void TestLost(GameDirector d, ElephantFlight flight)
        {
            Fresh(d, flight);
            d.Progress.unlocked = d.LevelCount;
            d.ReplayLevel(4);
            var route = d.Route;
            var p = route.Evaluate(60); var t = route.Tangent(60); var side = Vector3.Cross(Vector3.up, t).normalized;
            var far = p + side * 45 + Vector3.up * 4;
            flight.Teleport(far - Vector3.up * flight.bodyCentre, Mathf.Atan2(-side.x, -side.z) * Mathf.Rad2Deg + 90, FlightState.Hovering, 0); d.Teleported(); d.glow.SnapNow();
            var hover = SimulatedFlightInput.Synth(-1, 1.2f, 55, 85, false, 0, 0, true, 0);
            Fly(d, flight, hover, 3);
            float glowDist = Vector3.Distance(d.glow.transform.position, d.ElephantCentre);
            Check(d.Lost && glowDist < 22, $"far from the line, it's noticed and Glow comes back to the elephant ({glowDist:F0} m away)");
            var path = new System.Collections.Generic.List<Vector3>(); d.GlowPath(path);
            Check(path.Count > 2 && Vector3.Distance(path[0], d.ElephantCentre) < 8 && Vector3.Distance(path[path.Count - 1], d.NextRequired.Position) < 16,
                  "when lost, Glow's way starts at the elephant and leads back to the next circle");
            var pilot = new GameAutopilot(d, flight); float time = 0; var target = d.NextRequired;
            while (!target.Collected && time < 90) { var i = pilot.Intent(time); flight.Step(1 / 40f, i); d.glow.GameUpdate(1 / 40f); d.Step(1 / 40f); time += 1 / 40f; }
            Check(target.Collected, $"following Glow from there reaches the next circle ({time:F0} s)");
        }

        // ---------------- an imperfect, human-like player: with and without assistance ----------------

        struct LevelRun { public int circles, firstTry, misses, bumps, recoveries; public float seconds; public bool complete; }

        static LevelRun PlayLevel(GameDirector d, ElephantFlight flight, int li, float assist, int seed)
        {
            Fresh(d, flight);
            d.Progress.unlocked = d.LevelCount;
            d.assistStrength = assist; d.smoothSmallErrors = assist > 0;
            d.ReplayLevel(li); d.glow.SnapNow();
            var pilot = new GameAutopilot(d, flight, imperfect: true, seed: seed);
            var run = new LevelRun(); var missed = new System.Collections.Generic.HashSet<GameCollectible>();
            void Count(string kind, string detail)
            {
                if (kind == "missed") { run.misses++; if (d.NextRequired) missed.Add(d.NextRequired); }
                if (kind == "recover") run.recoveries++;
            }
            d.Event += Count;
            int c0 = flight.Collisions; float t = 0;
            var drifts = Object.FindObjectsByType<DreamBalloonDrift>(FindObjectsSortMode.None);
            var trace = new StringBuilder();
            void Log(string kind, string detail) { if (kind == "collision" || kind == "missed" || kind == "lost" || kind == "recover" || kind == "gate") trace.AppendLine($"    {t:F1}s {kind} {detail} at {d.ElephantCentre} s={d.RouteS:F0} off={d.RouteOffset:F1} next={(d.NextRequired ? d.NextRequired.index + 1 : 0)}"); }
            d.Event += Log;
            while (d.Mode == GameMode.Playing && t < 300)
            {
                var i = pilot.Intent(t);
                flight.Step(1 / 40f, i); d.glow.GameUpdate(1 / 40f); d.Step(1 / 40f);
                if (Mathf.Repeat(t, 3) < 1 / 40f) trace.AppendLine($"    {t:F0}s {d.ElephantCentre} {flight.State} v={flight.Speed:F1} vy={flight.VerticalSpeed:F1} s={d.RouteS:F0} off={d.RouteOffset:F1} glow={d.glow.transform.position} missed={d.Missed} lost={d.Lost} intent bank={i.bank:F2} pitch={i.pitch:F2}");
                if (Mathf.Repeat(t, .5f) < 1 / 40f) { foreach (var b in drifts) b.Apply(t); Physics.SyncTransforms(); }
                t += 1 / 40f;
            }
            d.Event -= Count; d.Event -= Log;
            if (d.Mode == GameMode.Playing) report.AppendLine($"  trace L{li + 1} assist {assist}:\n{trace}");
            run.circles = d.Required.Count; run.complete = d.Mode != GameMode.Playing; run.seconds = t;
            run.firstTry = d.Required.Count(c => c.Collected && !missed.Contains(c));
            run.bumps = flight.Collisions - c0;
            d.assistStrength = 1; d.smoothSmallErrors = true;
            return run;
        }

        static void TestHumanPilot(GameDirector d, ElephantFlight flight)
        {
            var sb = new StringBuilder("imperfect player (simulated: late, coarse, wandering input):\n");
            int on = 0, off = 0, total = 0, completeOn = 0;
            for (int li = 0; li < d.LevelCount; li++)
            {
                var a = PlayLevel(d, flight, li, 1, 11 + li);
                var b = PlayLevel(d, flight, li, 0, 11 + li);
                on += a.firstTry; off += b.firstTry; total += a.circles; if (a.complete) completeOn++;
                sb.AppendLine($"  L{li + 1}: with assist {a.firstTry}/{a.circles} first try, {a.misses} misses, {a.bumps} bumps, {a.recoveries} recoveries, {a.seconds:F0} s{(a.complete ? "" : " NOT COMPLETE")}" +
                              $"   //   without {b.firstTry}/{b.circles} first try, {b.misses} misses, {b.bumps} bumps, {b.seconds:F0} s{(b.complete ? "" : " NOT COMPLETE")}");
            }
            report.AppendLine(sb.ToString());
            Debug.Log("GAME_TEST " + sb);
            Check(completeOn == d.LevelCount, $"the imperfect player completes every level with assistance ({completeOn}/{d.LevelCount})");
            Check(on >= total * .85f, $"with assistance, most circles are passed on the first try ({on}/{total})");
            Check(on >= off, $"assistance helps (first-try circles {on} with, {off} without)");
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
            int recoveries = 0, missesTotal = 0;
            var bumpLog = new StringBuilder();
            void Count(string kind, string detail)
            {
                if (kind == "recover") { recoveries++; bumpLog.AppendLine($"  L{d.LevelIndex + 1} recover ({detail}) at {d.ElephantCentre} t={t:F1}"); }
                if (kind == "missed") { missesTotal++; bumpLog.AppendLine($"  L{d.LevelIndex + 1} missed circle {detail} t={t:F1}"); }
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
            Check(missesTotal == 0, $"following Glow, no circle is missed ({missesTotal} misses)");
        }
    }
}
