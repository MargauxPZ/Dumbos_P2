using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using WhenElephantsFly.Flight;
using WhenElephantsFly.Game;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Adds the game layer to the built dream world (after FlightSetup): GameDirector, GameHud, Glow's game mode,
    /// materials, and the six level layouts. The layout lives in Game Levels.asset and is only generated when that
    /// asset is missing, so Inspector edits survive Rebuild World. Regenerate it on purpose from the menu.
    /// </summary>
    public static class GameSetup
    {
        public const string LevelsPath = DreamWorldBuilder.Root + "/Game Levels.asset";
        const string Mats = DreamWorldBuilder.Root + "/Materials/Game";

        public static GameDirector Build(GameObject systems, ElephantFlight flight)
        {
            var root = DreamWorldBuilder.Child(systems, "Game (levels, score, Glow)");
            var director = root.AddComponent<GameDirector>();
            var hud = root.AddComponent<GameHud>();
            var glow = Object.FindAnyObjectByType<DreamGuide>();
            director.flight = flight;
            director.glow = glow;
            director.hud = hud;
            director.hub = flight.input;
            director.routeFinale = Object.FindAnyObjectByType<DreamFinale>();
            director.snowfall = Object.FindAnyObjectByType<DreamSnowfall>();
            director.cameraRig = flight.cameraRig;
            director.bounds = Object.FindAnyObjectByType<DreamWorldBounds>();
            hud.game = director; hud.flight = flight; hud.hub = flight.input; hud.flightHud = Object.FindAnyObjectByType<FlightHud>();
            if (glow) { glow.game = director; glow.showStartHint = false; }
            Materials(director);

            var levels = AssetDatabase.LoadAssetAtPath<GameLevelSet>(LevelsPath);
            if (!levels)
            {
                levels = ScriptableObject.CreateInstance<GameLevelSet>();
                Layout(levels, flight, out string report);
                AssetDatabase.CreateAsset(levels, LevelsPath);
                Debug.Log("DREAM_GAME layout generated\n" + report);
            }
            else Debug.Log($"DREAM_GAME layout kept ({levels.levels.Count} levels, edits preserved)");
            director.levels = levels;
            int total = levels.levels.Sum(l => l.required.Count);
            Debug.Log($"DREAM_GAME wired: {levels.levels.Count} levels, {total} required collectibles");
            return director;
        }

        static void Materials(GameDirector d)
        {
            if (!AssetDatabase.IsValidFolder(Mats)) AssetDatabase.CreateFolder(DreamWorldBuilder.Root + "/Materials", "Game");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var glow = Shader.Find("WhenElephantsFly/Soft Glow");
            d.starMaterial = DreamWorldBuilder.Material($"{Mats}/Game Star.mat", unlit);
            d.starMaterial.SetColor("_BaseColor", new Color(1f, .84f, .42f));   // gold: reads apart from white bubbles and clouds
            d.pearlMaterial = DreamWorldBuilder.Material($"{Mats}/Game Pearl.mat", unlit);
            d.pearlMaterial.SetColor("_BaseColor", new Color(.82f, .95f, 1f));
            d.haloMaterial = DreamWorldBuilder.Material($"{Mats}/Game Halo.mat", glow);
            d.haloMaterial.SetColor("_Color", new Color(1f, .86f, .55f, 1));
            d.haloMaterial.SetFloat("_Intensity", .8f);
            d.haloMaterial.SetFloat("_ZTest", 4);
            d.veilMaterial = DreamWorldBuilder.Material($"{Mats}/Game Gateway Veil.mat", glow);
            d.veilMaterial.SetColor("_Color", new Color(.86f, .8f, 1f, 1));
            d.veilMaterial.SetFloat("_Intensity", .9f);
            d.veilMaterial.SetFloat("_ZTest", 4);
            d.sparkleMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{DreamWorldBuilder.Root}/Materials/Flight Sparkle.mat");
            d.gatewayMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{DreamWorldBuilder.Root}/Materials/Wayfinding/Finish Ring Gold Glass.mat");
            d.columnMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{DreamWorldBuilder.Root}/Materials/Wayfinding/Light Column.mat");
            foreach (var m in new[] { d.starMaterial, d.pearlMaterial, d.haloMaterial, d.veilMaterial }) EditorUtility.SetDirty(m);
        }

        // ---------------- menu ----------------

        [MenuItem("DigiPhant/When Elephants Fly/Game/Regenerate Level Layout")]
        public static void RegenerateMenu()
        {
            var flight = Object.FindAnyObjectByType<ElephantFlight>();
            if (!flight) { Debug.LogError("Open the When Elephants Fly scene first."); return; }
            var levels = AssetDatabase.LoadAssetAtPath<GameLevelSet>(LevelsPath);
            bool created = !levels;
            if (created) levels = ScriptableObject.CreateInstance<GameLevelSet>();
            Layout(levels, flight, out string report);
            if (created) AssetDatabase.CreateAsset(levels, LevelsPath); else EditorUtility.SetDirty(levels);
            AssetDatabase.SaveAssets();
            var d = Object.FindAnyObjectByType<GameDirector>();
            if (d) { d.levels = levels; EditorUtility.SetDirty(d); }
            Debug.Log("DREAM_GAME layout regenerated\n" + report);
        }

        public static void RegenerateFromCommandLine()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(DreamWorldBuilder.ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
            RegenerateMenu();
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
        }

        [MenuItem("DigiPhant/When Elephants Fly/Game/Validate Level Layout")]
        public static void ValidateMenu()
        {
            var flight = Object.FindAnyObjectByType<ElephantFlight>();
            var levels = AssetDatabase.LoadAssetAtPath<GameLevelSet>(LevelsPath);
            if (!flight || !levels) { Debug.LogError("Open the When Elephants Fly scene (with a Game Levels asset) first."); return; }
            var problems = Validate(levels, flight);
            Debug.Log(problems.Count == 0 ? "DREAM_GAME layout valid: every collectible clear of scenery, above the floor and inside the flight area"
                                          : "DREAM_GAME layout problems:\n" + string.Join("\n", problems));
        }

        // ---------------- validation ----------------

        /// <summary>Problems with the layout: collectibles in geometry, under the floor, outside the flight area.</summary>
        public static List<string> Validate(GameLevelSet set, ElephantFlight flight)
        {
            Physics.SyncTransforms();
            var problems = new List<string>();
            var bounds = Object.FindAnyObjectByType<DreamWorldBounds>();
            for (int l = 0; l < set.levels.Count; l++)
            {
                var level = set.levels[l];
                foreach (var (spot, i, bonus) in level.required.Select((s, i) => (s, i, false)).Concat(level.bonus.Select((s, i) => (s, i, true))))
                {
                    string id = $"L{l + 1} {(bonus ? "bonus" : "star")} {i + 1} at {spot.position}";
                    string why = Check(spot, flight, bounds, ClearFor(l));
                    if (why != null) problems.Add($"{id}: {why}");
                }
            }
            return problems;
        }

        /// <summary>Free space around a collectible: more among hopping bears, most around drifting balloons.</summary>
        public static float ClearFor(int level) => level switch { 1 => 4.5f, 3 => 8, 5 => 4, _ => 2.6f };

        static string Check(GameSpot spot, ElephantFlight flight, DreamWorldBounds bounds, float clear)
        {
            var p = spot.position;
            float floor = flight.FloorAt(p, out _);
            if (!spot.passThrough && p.y < floor + 3.2f) return $"only {p.y - floor:F1} m above the floor";
            if (!spot.passThrough && Blocked(p, clear, flight.travel)) return "inside or touching scenery";
            if (bounds)
            {
                float r = new Vector2(p.x - bounds.centre.x, p.z - bounds.centre.z).magnitude;
                if (r > bounds.flightRadius - 45) return $"too close to the edge of the flight area ({r:F0} m)";
                if (p.y > bounds.groundHeight + bounds.flightCeiling - 12) return "too close to the ceiling";
            }
            return null;
        }

        static bool Blocked(Vector3 p, float radius, Transform ignore)
        {
            foreach (var c in Physics.OverlapSphere(p, radius, ~0, QueryTriggerInteraction.Ignore))
                if (!ignore || !c.transform.IsChildOf(ignore)) return true;
            return false;
        }

        // ---------------- layout ----------------

        static GameSpot S(float x, float y, float z, string hint = "") => new GameSpot { position = new Vector3(x, y, z), hint = hint };

        /// <summary>
        /// The six levels, placed on the world's landmarks (rings, donut, balloons, the mountain) and checked:
        /// heights are taken relative to the floor where it matters, and any collectible touching scenery is lifted.
        /// </summary>
        public static void Layout(GameLevelSet set, ElephantFlight flight, out string report)
        {
            Physics.SyncTransforms();
            var sb = new StringBuilder();
            set.levels.Clear();
            var rings = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith("Floating Cobalt Ring")).OrderBy(t => t.lossyScale.x).ToList();
            var donut = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Donut" && t.parent && t.parent.name == "The Impossible Donut");

            // ---- 01 The Impossible Playground: learn to fly ----
            var l1 = new GameLevel { name = "The Impossible Playground", objective = "Learn to fly", start = Vector3.zero, startHeading = 0, startGrounded = true, accent = new Color(.45f, .55f, 1f) };
            l1.required.Add(Floor(flight, 1, 9.5f, 4.2f, "Follow the light."));
            l1.required.Add(Floor(flight, -12, 9, 8.5f, "Flap your arms to take off."));
            // A long glide south, so the first ring is threaded northward, away from the big ring behind it.
            l1.required.Add(S(-36, 11, -24, "Stretch your arms out to glide."));   // west of the ring, clear of its rim
            if (rings.Count >= 2)
            {
                l1.required.Add(Through(rings[0], .3f, "Hum a higher note and fly through the ring."));
                // The finale of the first flight: the highest star, in open sky over the start (the big ring's rim and
                // the puffy stars around it are too crowded for a first level).
                l1.required.Add(S(-2, 24, 2, "Higher still: hum a higher note!"));
            }
            else { l1.required.Add(S(-17, 15, -13)); l1.required.Add(S(-8, 27, -24)); }
            l1.bonus.Add(S(-28, 20, 4)); l1.bonus.Add(S(8, 16, -10));
            set.levels.Add(l1);

            // ---- 02 The Gummy Wonderland: steering ----
            // A slalom round the bears (measured collider boxes): clear of the tall ones sideways, over the small ones.
            var l2 = new GameLevel { name = "The Gummy Wonderland", objective = "Master steering: weave between the gummy bears", accent = new Color(1f, .55f, .7f),
                                     bouncingGummies = true };
            l2.required.Add(S(11, 6, -32, "Lower your left shoulder to turn left."));
            l2.required.Add(S(21, 6.5f, -40));
            l2.required.Add(S(34, 7, -40, "Lower your right shoulder to turn right."));
            l2.required.Add(S(41, 8, -21));
            l2.required.Add(S(33, 10, -15));
            l2.required.Add(S(24, 7, -22));
            l2.required.Add(S(31, 12, -24));   // lined up with the Paris street for the way out
            l2.bonus.Add(S(46, 14, -40)); l2.bonus.Add(S(3, 11, -20));
            set.levels.Add(l2);

            // ---- 03 The Parisian Donut: precision ----
            var l3 = new GameLevel { name = "The Parisian Donut", objective = "Precision flying between the façades", accent = new Color(1f, .62f, .78f),
                                     gateway = new Vector3(31, 10, -8), gatewayForward = Vector3.forward };
            // Precision from height changes and the donut (the street is only ~13 m wide: no sideways jogs).
            l3.required.Add(S(31.5f, 8, 8));
            l3.required.Add(S(31.5f, 12, 17));
            l3.required.Add(S(32.3f, 7, 27, "Hum lower: stay low between the buildings."));
            if (donut)
            {
                var hole = donut.position;
                var axis = donut.forward; axis.y = 0;
                var spot = new GameSpot { position = hole, passThrough = true, axis = axis.normalized, holeRadius = 2.15f, special = true,
                                          hasVia = true, via = hole - axis.normalized * 13, hint = "Line up with the hole and fly straight through the donut!" };
                l3.required.Add(spot);
            }
            else l3.required.Add(S(32.5f, 6.6f, 41.6f));
            l3.required.Add(S(31, 12, 55));
            l3.required.Add(S(31.5f, 7, 66));
            l3.required.Add(S(30.5f, 14, 78));
            l3.required.Add(S(31, 11, 104));
            l3.bonus.Add(S(31, 23.5f, 47)); l3.bonus.Add(S(30, 4.5f, 70));
            set.levels.Add(l3);

            // ---- 04 The Flying Bakery: around the beignet balloons ----
            var l4 = new GameLevel { name = "The Flying Bakery", objective = "Fly around the drifting beignet balloons", accent = new Color(1f, .75f, .45f),
                                     gateway = new Vector3(36, 22, 124), gatewayForward = new Vector3(.8f, 0, -.2f) };
            l4.required.Add(S(57, 32, 118, "Hum a higher note to climb toward the balloons."));
            l4.required.Add(S(78, 55, 108));
            l4.required.Add(S(95, 80, 95));
            l4.required.Add(S(95, 121, 125, "Over the top of the balloon: hum higher."));
            l4.required.Add(S(62, 100, 172, "Hum a lower note to descend."));
            l4.required.Add(S(20, 72, 212));
            l4.required.Add(S(-12, 64, 267, "Show both palms in front of you to slow down for the turn."));
            l4.required.Add(S(-62, 80, 205, "Stretch your arms out to glide."));
            l4.required.Add(S(-102, 105, 160));
            l4.required.Add(S(-131, 62, 102));
            l4.bonus.Add(S(140, 95, 62)); l4.bonus.Add(S(42, 128, 160));
            set.levels.Add(l4);

            // ---- 05 The Fried-Egg Sunset: vertical flight with the voice ----
            var l5 = new GameLevel { name = "The Fried-Egg Sunset", objective = "Master your altitude with your voice", accent = new Color(1f, .7f, .35f) };
            float[] heights = { 18, 46, 16, 62, 24, 78, 30, 56, 14, 44 };
            string[] hints = { "Hum a lower note to descend.", "Hum a higher note to climb.", "", "", "", "", "Stretch your arms out and glide down.", "", "", "" };
            for (int i = 0; i < 10; i++)
            {
                float r = 185 + i * 14.5f, theta = (-44 - i * 1.8f + Mathf.Sin(i * 1.3f) * 4) * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Sin(theta) * r, heights[i], Mathf.Cos(theta) * r);
                l5.required.Add(S(p.x, p.y, p.z, hints[i]));
            }
            {
                var first = l5.required[0].position; var dir = (l5.required[1].position - first); dir.y = 0;
                l5.gateway = first - dir.normalized * 28 + Vector3.up * 14; l5.gatewayForward = dir.normalized;
            }
            l5.bonus.Add(Polar(240, -38, 7)); l5.bonus.Add(Polar(285, -58, 92));
            set.levels.Add(l5);

            // ---- 06 The Great Sugar Storm: everything together ----
            var l6 = new GameLevel { name = "The Great Sugar Storm", objective = "Everything together: climb through the sugar storm", accent = new Color(.85f, .88f, 1f), sugarStorm = true };
            var l6pts = new[] { new Vector3(-235, 60, 20), new Vector3(-270, 85, -5), new Vector3(-240, 115, -40), new Vector3(-215, 95, -85),
                                new Vector3(-172, 110, -128), new Vector3(-205, 142, -168), new Vector3(-250, 168, -150), new Vector3(-282, 205, -110),
                                new Vector3(-298, 245, -150), new Vector3(-272, 292, -172), new Vector3(-300, 338, -135), new Vector3(-307, 386, -121) };
            string[] l6hints = { "", "", "Hum higher: the storm is thicker up there.", "", "Show your palms to slow down around the balloon.", "", "", "Climb the mountain: hum higher.", "", "", "", "The last star, above the sugar clouds!" };
            for (int i = 0; i < l6pts.Length; i++) l6.required.Add(S(l6pts[i].x, l6pts[i].y, l6pts[i].z, l6hints[i]));
            l6.gateway = new Vector3(-205, 52, 48); l6.gatewayForward = (l6pts[0] - l6.gateway).normalized;
            l6.bonus.Add(S(-190, 172, -60)); l6.bonus.Add(S(-318, 300, -70));
            set.levels.Add(l6);

            foreach (var lv in set.levels.Skip(1)) lv.start = lv.gateway;

            // Openings: the approach point goes on the side the elephant arrives from (the previous star).
            foreach (var lv in set.levels)
                for (int i = 0; i < lv.required.Count; i++)
                {
                    var spot = lv.required[i];
                    if (!spot.passThrough || !spot.hasVia) continue;
                    var prev = i > 0 ? lv.required[i - 1].position : lv == l1 ? lv.start : lv.gateway;
                    var flat = new Vector3(spot.axis.x, 0, spot.axis.z).normalized;
                    float side = Mathf.Sign(Vector3.Dot(prev - spot.position, flat));
                    spot.via = spot.position + flat * side * 14;
                    spot.axis = (-side * spot.axis).normalized;   // points the way the elephant flies through
                }

            // ---- make every collectible safe: above the floor and clear of scenery ----
            var bounds = Object.FindAnyObjectByType<DreamWorldBounds>();
            for (int li = 0; li < set.levels.Count; li++)
            {
                var lv = set.levels[li];
                float clear = ClearFor(li);
                foreach (var spot in lv.required.Concat(lv.bonus))
                {
                    if (spot.passThrough) continue;
                    var p = spot.position;
                    float floor = flight.FloorAt(p, out _);
                    float min = floor + (li == 4 ? 6 : li == 5 ? 9 : 3.6f);
                    if (p.y < min) { sb.AppendLine($"L{li + 1}: lifted {p} to {min - floor:F1} m above the floor"); p.y = min; }
                    int guard = 0;
                    while (Blocked(p, clear, flight.travel) && guard++ < 40) p.y += 1;
                    if (guard > 0) sb.AppendLine($"L{li + 1}: lifted {spot.position} by {guard} m to clear scenery");
                    spot.position = p;
                }
                if (li > 0 && lv.gateway == Vector3.zero)
                {
                    // Gateway on the way: 40 % from the last star of the previous level to the first of this one.
                    var a = set.levels[li - 1].required.Last().position; var b = lv.required[0].position;
                    lv.gateway = Vector3.Lerp(a, b, .4f);
                    var f = b - a; f.y = 0; lv.gatewayForward = f.normalized;
                }
                if (li > 0)
                {
                    float gfloor = flight.FloorAt(lv.gateway, out _);
                    if (lv.gateway.y < gfloor + 8) lv.gateway.y = gfloor + 8;
                    if (Blocked(lv.gateway, lv.gatewayRadius * .7f, flight.travel))
                    {
                        // Look for clear air along the flight from the previous level, a little higher if needed.
                        var a = set.levels[li - 1].required.Last().position; var b = lv.required[0].position;
                        bool found = false;
                        foreach (float k in new[] { .4f, .5f, .3f, .6f, .2f, .7f })
                        {
                            for (float up = 0; up <= 12 && !found; up += 3)
                            {
                                var c = Vector3.Lerp(a, b, k) + Vector3.up * up;
                                if (!Blocked(c, lv.gatewayRadius * .7f, flight.travel)) { lv.gateway = c; found = true; }
                            }
                            if (found) break;
                        }
                        sb.AppendLine(found ? $"L{li + 1}: gateway moved to clear air at {lv.gateway}" : $"L{li + 1}: no clear air found for the gateway");
                    }
                    lv.start = lv.gateway;
                }
            }
            var problems = Validate(set, flight);
            sb.AppendLine(problems.Count == 0 ? "all collectibles valid" : "problems:\n" + string.Join("\n", problems));
            for (int li = 0; li < set.levels.Count; li++)
                sb.AppendLine($"L{li + 1} {set.levels[li].name}: {set.levels[li].required.Count} required, {set.levels[li].bonus.Count} bonus");
            report = sb.ToString();
        }

        static GameSpot Polar(float r, float deg, float y) => S(Mathf.Sin(deg * Mathf.Deg2Rad) * r, y, Mathf.Cos(deg * Mathf.Deg2Rad) * r);

        static GameSpot Floor(ElephantFlight flight, float x, float z, float above, string hint)
        {
            float floor = flight.FloorAt(new Vector3(x, 50, z), out _);
            return S(x, floor + above, z, hint);
        }

        /// <summary>A collectible in the middle of a floating ring, flown through along the ring's axis.</summary>
        static GameSpot Through(Transform ring, float holeShare, string hint)
        {
            var axis = ring.up;   // the gate torus lies in its local XZ plane
            float hole = holeShare * ring.lossyScale.x;
            var centre = ring.position;
            var flat = new Vector3(axis.x, 0, axis.z);
            return new GameSpot { position = centre, passThrough = true, axis = axis.normalized, holeRadius = hole, hint = hint,
                                  hasVia = true, via = centre - (flat.sqrMagnitude > .01f ? flat.normalized : Vector3.forward) * 14 };
        }
    }
}
