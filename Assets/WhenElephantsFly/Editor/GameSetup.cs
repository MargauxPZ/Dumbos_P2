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
            BuildPreview(director);
            int total = levels.levels.Sum(l => l.required.Count);
            Debug.Log($"DREAM_GAME wired: {levels.levels.Count} levels, {total} required collectibles");
            return director;
        }

        public const string PreviewName = "Game Course (editor preview)";

        /// <summary>
        /// The whole course visible in the Scene view (gates, stars, gateways' places), without colliders. Editor only:
        /// tagged EditorOnly (left out of builds) and removed by GameDirector when Play starts.
        /// </summary>
        public static void BuildPreview(GameDirector d)
        {
            foreach (var old in GameObject.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == PreviewName).ToArray())
                Object.DestroyImmediate(old.gameObject);
            if (!d.levels) return;
            var root = new GameObject(PreviewName) { tag = "EditorOnly" };
            root.transform.SetParent(d.transform, false);
            GameCollectible.Look = new GameCollectible.GateLook
            {
                material = n => d.gateMaterials.FirstOrDefault(m => m && m.name == n) ?? d.starMaterial,
                completed = d.gateCompletedMaterial, veil = d.veilMaterial, glass = d.gateGlassMaterial,
            };
            for (int li = 0; li < d.levels.levels.Count; li++)
            {
                var lv = d.levels.levels[li];
                var group = new GameObject($"L{li + 1} {lv.name}").transform;
                group.SetParent(root.transform, false);
                for (int i = 0; i < lv.required.Count; i++) GameCollectible.Create(group, li, i, false, lv.required[i], d.starMaterial, d.pearlMaterial, d.haloMaterial, null).ShowNow();
                for (int i = 0; i < lv.bonus.Count; i++) GameCollectible.Create(group, li, i, true, lv.bonus[i], d.starMaterial, d.pearlMaterial, d.haloMaterial, null).ShowNow();
            }
            foreach (var c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var c in root.GetComponentsInChildren<GameCollectible>(true)) Object.DestroyImmediate(c);   // static preview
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

            // Gates borrow each world's own materials, plus a lit gold for completed gates and an icy glow for level 6.
            d.gateCompletedMaterial = DreamWorldBuilder.Material($"{Mats}/Game Gate Complete.mat", unlit);
            d.gateCompletedMaterial.SetColor("_BaseColor", new Color(2.2f, 1.65f, .6f));   // HDR: blooms like a lit filament
            var ice = DreamWorldBuilder.Material($"{Mats}/Game Gate Ice.mat", unlit);
            ice.SetColor("_BaseColor", new Color(.55f, .95f, 1.35f));
            EditorUtility.SetDirty(d.gateCompletedMaterial); EditorUtility.SetDirty(ice);
            string R = DreamWorldBuilder.Root + "/Materials/";
            d.gateMaterials = new List<Material> { ice };
            foreach (var path in new[]
            {
                "Inflatables/Vinyl Cobalt", "Inflatables/Vinyl Tangerine", "Inflatables/Vinyl Lemon", "Inflatables/Vinyl Cherry", "Inflatables/Vinyl Acid",
                "Inflatables/Gloss Chrome", "Inflatables/Cobalt Vinyl Glass", "Inflatables/Soap Bubble", "Inflatables/Glass Lemon", "Inflatables/Glass Tangerine",
                "Gummy Meadow/Gummy Cobalt", "Gummy Meadow/Gummy Cherry", "Gummy Meadow/Gummy Emerald", "Gummy Meadow/Gummy Orange",
                "Gummy Meadow/Gummy Purple", "Gummy Meadow/Gummy Amber", "Gummy Meadow/Gummy Lemon",
                "Paris/Smooth Stone Trim", "Paris/Wrought Iron", "Beignet Balloons/Beignet Dough", "Beignet Balloons/Raspberry Jam",
                "Wayfinding/Finish Ring Gold Glass", "Sugar Mountain/Sieve Steel",
            })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(R + path + ".mat");
                if (m) d.gateMaterials.Add(m); else Debug.LogWarning("DREAM_GAME gate material missing: " + path);
            }
            d.gateGlassMaterial = AssetDatabase.LoadAssetAtPath<Material>(R + "Inflatables/Soap Bubble.mat");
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
            if (d) { d.levels = levels; BuildPreview(d); EditorUtility.SetDirty(d); }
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
            if (spot.IsGate)
            {
                if (!FrameClear(spot, ignoreAll: flight.travel)) return "the gate's frame touches scenery";
                if (!PassageClear(spot, flight.travel)) return "the way through the gate is blocked";
                if (p.y - (spot.holeRadius + spot.frameThickness) < floor + 1) return "the gate's frame is in the floor";
                return null;
            }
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
            l3.required.Add(S(31.5f, 10, 17));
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
            l3.required.Add(S(40, 27, 100, "Over the rooftops!"));   // climbs out over the last façade's roof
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
            // A graceful wave over the sea toward the sun: ~26 m between stars, heights alternating within the
            // elephant's climb (≤ 1 m up per 2 m forward), so every rise and fall is a deliberate change of note.
            float[] heights = { 16, 28, 14, 30, 16, 32, 18, 30, 16, 26 };
            string[] hints = { "Hum a lower note to stay low over the water.", "Hum higher to rise through the ring.", "", "", "", "", "Stretch your arms out and glide down.", "", "", "" };
            for (int i = 0; i < 10; i++)
            {
                float r = 230 + i * 6.5f, theta = (-20 - i * 5.8f) * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Sin(theta) * r, heights[i], Mathf.Cos(theta) * r);
                l5.required.Add(S(p.x, p.y, p.z, hints[i]));
            }
            {
                var first = l5.required[0].position; var dir = (l5.required[1].position - first); dir.y = 0;
                l5.gateway = first - dir.normalized * 28 + Vector3.up * 14; l5.gatewayForward = dir.normalized;
            }
            l5.bonus.Add(Polar(250, -34, 7)); l5.bonus.Add(Polar(275, -62, 48));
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
            AddCourse(set, flight, sb);
            var problems = Validate(set, flight);
            sb.AppendLine(problems.Count == 0 ? "all collectibles valid" : "problems:\n" + string.Join("\n", problems));
            for (int li = 0; li < set.levels.Count; li++)
                sb.AppendLine($"L{li + 1} {set.levels[li].name}: {set.levels[li].required.Count} required, {set.levels[li].bonus.Count} bonus");
            report = sb.ToString();
        }

        // ---------------- the aerial course: gates ----------------

        /// <summary>Clearance of a gate's frame: points round the frame must be free of scenery.</summary>
        static bool FrameClear(GameSpot s, Transform ignoreAll)
        {
            var rot = Quaternion.LookRotation(s.axis.normalized, Vector3.up);
            float rc = s.holeRadius + s.frameThickness;
            float half = s.gate == GateShape.Tunnel || s.gate == GateShape.Spiral ? s.length / 2 : 0;
            float outer = OuterRadius(s, rc);
            foreach (float z in half > 0 ? new[] { -half, 0, half } : new[] { 0f })
                for (int i = 0; i < 20; i++)
                {
                    float a = i / 20f * Mathf.PI * 2;
                    foreach (float r in new[] { rc, outer })
                    {
                        var p = s.position + rot * new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
                        if (Blocked(p, s.frameThickness + .9f, ignoreAll)) return false;
                    }
                }
            return true;
        }

        /// <summary>How far the frame's centre line reaches from the centre (star points, polygon corners, organic bulges).</summary>
        static float OuterRadius(GameSpot s, float rc) => s.gate switch
        {
            GateShape.Star => rc * 1.9f,
            GateShape.Organic => rc * 1.32f,
            GateShape.Triangle => rc * 2.1f,
            GateShape.Hexagon => rc * 1.2f,
            _ => rc,
        };

        /// <summary>The flight line through the opening (12 m each side) is free for the elephant's body.</summary>
        static bool PassageClear(GameSpot s, Transform ignore)
        {
            var axis = s.axis.normalized;
            float half = s.gate == GateShape.Tunnel || s.gate == GateShape.Spiral ? s.length / 2 : 0;
            var from = s.position - axis * (12 + half);
            float len = 24 + 2 * half;
            foreach (var hit in Physics.SphereCastAll(from, 2f, axis, len, ~0, QueryTriggerInteraction.Ignore))
                if (!ignore || !hit.transform.IsChildOf(ignore)) return false;
            return true;
        }

        struct CourseStyle
        {
            public float radius, thickness, minSegment; public int maxPerSegment;
            public GateShape[] shapes; public string[] materials; public GateMotion motion; public float motionAmount, motionPeriod;
            public int[] framed; public GateShape[] frameShapes;
            public Extra[] extras;
        }

        /// <summary>A designed gate beat placed after a given star (-1 = before the first), searched into clear air.</summary>
        struct Extra { public int after; public Vector3 p; public GateShape shape; public string material; public float radius; public string hint; }

        static Extra X(int after, float x, float y, float z, GateShape shape, string material, float radius, string hint = "") =>
            new Extra { after = after, p = new Vector3(x, y, z), shape = shape, material = material, radius = radius, hint = hint };

        static GameSpot Gate(Vector3 p, Vector3 axis, CourseStyle st, GateShape shape, string material, float radius)
        {
            // The elephant flies forward while it climbs or descends: an opening may tilt at most 20° from upright.
            axis = axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector3.forward;
            var flat = new Vector3(axis.x, 0, axis.z);
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
            float pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(axis.y, -1, 1)), -20 * Mathf.Deg2Rad, 20 * Mathf.Deg2Rad);
            axis = flat.normalized * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch);
            return new GameSpot
            {
                position = p, axis = axis.normalized, passThrough = true, holeRadius = radius, gate = shape, material = material,
                frameThickness = st.thickness, length = shape == GateShape.Tunnel ? 14 : shape == GateShape.Spiral ? 16 : 0,
                motion = st.motion, motionAmount = st.motionAmount, motionPeriod = st.motionPeriod, assist = true,
            };
        }

        /// <summary>
        /// Turns each level into an aerial course in its own style: some stars get a sculpture round them (one pass
        /// scores both), and long stretches get gates of their own, so there is always something to fly through.
        /// Sizes and spacing follow the elephant: ~11.5 m turning radius at cruise, climb ≤ 1 m per 2 m, 1.6 m body,
        /// 10 m ear span (folded while threading an opening). Every gate is checked: frame clear of scenery, a free
        /// passage through it, above the floor. Blocked candidates are moved or dropped.
        /// </summary>
        static void AddCourse(GameLevelSet set, ElephantFlight flight, StringBuilder sb)
        {
            var styles = new[]
            {
                new CourseStyle { radius = 6.2f, thickness = .75f, minSegment = 34, maxPerSegment = 1,
                    shapes = new[] { GateShape.Tunnel, GateShape.Triangle, GateShape.Hexagon }, materials = new[] { "Vinyl Cobalt", "Vinyl Tangerine", "Vinyl Lemon" },
                    framed = new[] { 1, 4 }, frameShapes = new[] { GateShape.Star, GateShape.Organic },
                    // After the highest star: an ascending ladder in the open sky over the playground.
                    extras = new[] { X(4, 8, 30, 20, GateShape.Ring, "Vinyl Cobalt", 6, "Climb through the rings: hum higher."),
                                     X(4, 24, 35, 31, GateShape.Tunnel, "Vinyl Tangerine", 6, "Stretch your arms and glide through the tunnel."),
                                     X(4, 41, 40, 22, GateShape.Star, "Gloss Chrome", 5.5f) } },
                new CourseStyle { radius = 6f, thickness = 1f, minSegment = 26, maxPerSegment = 1, motion = GateMotion.Wobble, motionAmount = 1.2f, motionPeriod = 5,
                    shapes = new[] { GateShape.Organic, GateShape.Ring }, materials = new[] { "Gummy Emerald", "Gummy Purple", "Gummy Orange", "Gummy Cobalt", "Gummy Cherry", "Gummy Amber", "Gummy Lemon" },
                    framed = new[] { 1, 3, 5 }, frameShapes = new[] { GateShape.Organic, GateShape.Ring, GateShape.Organic },
                    // Jelly rings floating over the bear clusters, between the low slalom stars.
                    extras = new[] { X(-1, 6, 16, -20, GateShape.Organic, "Gummy Emerald", 5.5f, "Dive through the jelly ring."),
                                     X(2, 42, 15, -31, GateShape.Ring, "Gummy Purple", 5.5f),
                                     X(4, 26, 16, -10, GateShape.Organic, "Gummy Orange", 5.5f) } },
                new CourseStyle { radius = 4.2f, thickness = .45f, minSegment = 40, maxPerSegment = 1,
                    shapes = new[] { GateShape.Arch }, materials = new[] { "Smooth Stone Trim", "Wrought Iron" },
                    framed = new[] { 0, 4 }, frameShapes = new[] { GateShape.Arch, GateShape.Ring } },   // the street's entrance arch, and the ring after the donut (both with a straight run-up)
                new CourseStyle { radius = 5.6f, thickness = 1.1f, minSegment = 34, maxPerSegment = 1, motion = GateMotion.Bob, motionAmount = 1.2f, motionPeriod = 9,
                    shapes = new[] { GateShape.Ring, GateShape.Organic }, materials = new[] { "Beignet Dough", "Raspberry Jam" },
                    framed = new[] { 3, 8 }, frameShapes = new[] { GateShape.Ring, GateShape.Ring } },
                new CourseStyle { radius = 5.4f, thickness = .5f, minSegment = 28, maxPerSegment = 1,
                    shapes = new[] { GateShape.Ring, GateShape.Arch }, materials = new[] { "Soap Bubble", "Finish Ring Gold Glass", "Glass Lemon" },
                    framed = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 }, frameShapes = new[] { GateShape.Ring, GateShape.Arch } },
                new CourseStyle { radius = 4.8f, thickness = .55f, minSegment = 44, maxPerSegment = 1, motion = GateMotion.Spin, motionAmount = 1.5f,
                    shapes = new[] { GateShape.Hexagon, GateShape.Star, GateShape.Spiral }, materials = new[] { "Game Gate Ice", "Sieve Steel" },
                    framed = new[] { 3, 6, 9, 11 }, frameShapes = new[] { GateShape.Hexagon, GateShape.Star, GateShape.Hexagon, GateShape.Ring } },
            };
            for (int li = 0; li < set.levels.Count && li < styles.Length; li++)
            {
                var lv = set.levels[li]; var st = styles[li];
                int framedCount = 0, inserted = 0, dropped = 0;
                // 1. Sculptures round chosen stars, oriented along the flight through them.
                for (int k = 0; k < st.framed.Length; k++)
                {
                    int idx = st.framed[k];
                    if (idx >= lv.required.Count) continue;
                    var spot = lv.required[idx];
                    if (spot.passThrough) continue;
                    var prev = idx > 0 ? lv.required[idx - 1].position : li == 0 ? lv.start + Vector3.up * 3 : lv.gateway;
                    var next = idx + 1 < lv.required.Count ? lv.required[idx + 1].position : spot.position + (spot.position - prev);
                    var axis = ((spot.position - prev).normalized + (next - spot.position).normalized);
                    if (axis.sqrMagnitude < .01f) axis = spot.position - prev;
                    axis.y *= .5f;
                    float radius = idx == lv.required.Count - 1 && li == set.levels.Count - 1 ? st.radius + 2 : st.radius;
                    if (li == 2) spot.position = new Vector3(30.85f, spot.position.y, spot.position.z);   // the street's centre line, between the façades
                    var g = Gate(spot.position, axis, st, st.frameShapes[k % st.frameShapes.Length], st.materials[k % st.materials.Length], radius);
                    g.starInGate = true; g.hint = spot.hint; g.special = idx == lv.required.Count - 1 && li == set.levels.Count - 1;
                    if (li == 5 && k == 1) g.motion = GateMotion.Spin; else if (li == 5) g.motion = GateMotion.None;
                    bool ok = FrameClear(g, flight.travel) && PassageClear(g, flight.travel);
                    if (!ok) { g.gate = GateShape.Ring; g.holeRadius = Mathf.Max(4.2f, radius - 1.2f); g.frameThickness = Mathf.Min(g.frameThickness, .55f); ok = FrameClear(g, flight.travel) && PassageClear(g, flight.travel); }
                    if (ok) { lv.required[idx] = g; framedCount++; }
                    else dropped++;
                }
                // 2. Gates of their own on long stretches (start or gateway → first, then star to star).
                var seq = new List<GameSpot>();
                var from = li == 0 ? lv.start + Vector3.up * 4 : lv.gateway;
                int shapeIndex = 0;
                for (int i = 0; i < lv.required.Count; i++)
                {
                    var to = lv.required[i];
                    var a = from; var b = to.passThrough && to.hasVia ? to.via : to.position;
                    float len = Vector3.Distance(a, b);
                    var ab = b - a; float flatLen = new Vector2(ab.x, ab.z).magnitude;
                    bool steep = Mathf.Abs(ab.y) > flatLen * .7f;   // a near-vertical climb: no opening fits across it
                    int n = len < st.minSegment || steep ? 0 : Mathf.Min(st.maxPerSegment, Mathf.FloorToInt((len - 14) / 22));
                    bool skip = li == 0 && i == 0;   // first steps of the game: just take off
                    for (int j = 0; j < n && !skip; j++)
                    {
                        float t = (j + 1f) / (n + 1);
                        GameSpot placed = null;
                        foreach (float dt in new[] { 0f, -.12f, .12f })
                            foreach (float up in new[] { 0f, 3, 6 })
                            {
                                if (placed != null) break;
                                var p = Vector3.Lerp(a, b, Mathf.Clamp(t + dt, .3f, .7f)) + Vector3.up * up;
                                var shape = st.shapes[shapeIndex % st.shapes.Length];
                                var g = Gate(p, b - a, st, shape, st.materials[(shapeIndex + 1) % st.materials.Length], st.radius);
                                if (Vector3.Distance(p, a) < 15 || Vector3.Distance(p, b) < 15) continue;
                                if (p.y - (g.holeRadius + g.frameThickness) < flight.FloorAt(p, out _) + 1.5f) continue;
                                if (FrameClear(g, flight.travel) && PassageClear(g, flight.travel)) placed = g;
                            }
                        if (placed != null) { seq.Add(placed); inserted++; shapeIndex++; } else dropped++;
                    }
                    seq.Add(to);
                    from = to.position;
                }
                // 3. Designed set pieces, each searched into clear air near its intended spot.
                int extras = 0;
                if (st.extras != null)
                {
                    var stars = lv.required;
                    foreach (var x in st.extras.Reverse())
                    {
                        int at = x.after < 0 ? 0 : seq.IndexOf(stars[Mathf.Min(x.after, stars.Count - 1)]) + 1;
                        // Keep the designed order among extras placed after the same star.
                        while (x.after >= 0 && at < seq.Count && seq[at].IsGate && !stars.Contains(seq[at])) at++;
                        var prevP = at > 0 ? seq[at - 1].position : li == 0 ? lv.start + Vector3.up * 4 : lv.gateway;
                        GameSpot placed = null;
                        foreach (float up in new[] { 0f, 2, 4, 6, 9, 12 })
                            foreach (var side in new[] { Vector3.zero, Vector3.right * 4, Vector3.left * 4, Vector3.forward * 4, Vector3.back * 4, Vector3.right * 8, Vector3.left * 8 })
                            {
                                if (placed != null) break;
                                var p = x.p + Vector3.up * up + side;
                                var g = Gate(p, p - prevP, st, x.shape, x.material, x.radius);
                                g.hint = x.hint; g.motion = x.shape == GateShape.Tunnel ? GateMotion.None : st.motion;
                                if (p.y - (g.holeRadius + g.frameThickness) < flight.FloorAt(p, out _) + 1.5f) continue;
                                if (FrameClear(g, flight.travel) && PassageClear(g, flight.travel)) placed = g;
                            }
                        if (placed != null) { seq.Insert(at, placed); extras++; } else { dropped++; sb.AppendLine($"L{li + 1}: set piece {x.shape} near {x.p} found no clear air"); }
                    }
                    // Point each set piece along the flight through it (from the previous beat toward the next).
                    for (int i = 0; i < seq.Count; i++)
                    {
                        if (!seq[i].IsGate || seq[i].starInGate) continue;
                        var prevP = i > 0 ? seq[i - 1].position : li == 0 ? lv.start + Vector3.up * 4 : lv.gateway;
                        var nextP = i + 1 < seq.Count ? seq[i + 1].position : seq[i].position + (seq[i].position - prevP);
                        var ax = (seq[i].position - prevP).normalized + (nextP - seq[i].position).normalized;
                        if (ax.sqrMagnitude > .01f && (FrameClear(WithAxis(seq[i], ax), flight.travel) && PassageClear(WithAxis(seq[i], ax), flight.travel))) seq[i].axis = ax.normalized;
                    }
                }
                lv.required = seq;
                int conflicts = ResolveConflicts(lv, li == 0 ? lv.start + Vector3.up * 4 : lv.gateway);
                int gatesTotal = seq.Count(g => g.IsGate);
                if (conflicts > 0) sb.AppendLine($"L{li + 1}: {conflicts} gates removed or unframed (their frames crossed the flight line to another objective)");
                sb.AppendLine($"L{li + 1} course: {gatesTotal} gates ({framedCount} framing stars, {inserted} on long stretches, {extras} set pieces), {dropped} candidates dropped (blocked)");
            }
        }

        /// <summary>The flight line Glow will fly: approach, centre and exit of each opening, stars in between.</summary>
        static List<(Vector3 p, int owner)> FlightLine(GameLevel lv, Vector3 start)
        {
            var line = new List<(Vector3, int)> { (start, -1) };
            for (int i = 0; i < lv.required.Count; i++)
            {
                var s = lv.required[i];
                if (s.hasVia) line.Add((s.via, i));
                if (s.passThrough || s.IsGate)
                {
                    var axis = s.axis.normalized;
                    var from = line[line.Count - 1].Item1;
                    if (Vector3.Dot(s.position - from, axis) < 0) axis = -axis;
                    float half = s.gate == GateShape.Tunnel || s.gate == GateShape.Spiral ? s.length / 2 : 0;
                    line.Add((s.position - axis * (half + 4), i)); line.Add((s.position, i)); line.Add((s.position + axis * (half + 9), i));
                }
                else line.Add((s.position, i));
            }
            return line;
        }

        /// <summary>Distance from a point to a gate's solid frame (approximate: annulus or tunnel shell).</summary>
        static float FrameDistance(GameSpot g, Vector3 q)
        {
            var rot = Quaternion.LookRotation(g.axis.normalized, Vector3.up);
            var l = Quaternion.Inverse(rot) * (q - g.position);
            float rc = g.holeRadius + g.frameThickness;
            float outer = OuterRadius(g, rc);
            float rad = new Vector2(l.x, l.y).magnitude;
            float half = g.gate == GateShape.Tunnel || g.gate == GateShape.Spiral ? g.length / 2 : 0;
            float dz = Mathf.Max(0, Mathf.Abs(l.z) - half);
            float dr = rad < rc ? rc - rad : rad > outer ? rad - outer : 0;
            return Mathf.Sqrt(dr * dr + dz * dz) - g.frameThickness;
        }

        /// <summary>
        /// Gates still ahead must not sit across the flight line to an earlier objective (the elephant would hit
        /// them before their turn). A conflicting plain gate is removed; a framed star loses its frame.
        /// </summary>
        static int ResolveConflicts(GameLevel lv, Vector3 start)
        {
            int changes = 0;
            for (int pass = 0; pass < 6; pass++)
            {
                var line = FlightLine(lv, start);
                int bad = -1;
                for (int k = 0; k + 1 < line.Count && bad < 0; k++)
                {
                    var a = line[k]; var b = line[k + 1];
                    float len = Vector3.Distance(a.p, b.p);
                    for (int gi = 0; gi < lv.required.Count && bad < 0; gi++)
                    {
                        var g = lv.required[gi];
                        if (!g.IsGate || gi <= Mathf.Max(a.owner, b.owner) - (a.owner == b.owner ? 0 : 0)) continue;   // only gates still ahead
                        if (gi == a.owner || gi == b.owner) continue;
                        for (float d = 0; d <= len; d += 1)
                            if (FrameDistance(g, Vector3.Lerp(a.p, b.p, d / Mathf.Max(len, .01f))) < 1.6f + .6f) { bad = gi; break; }
                    }
                }
                if (bad < 0) break;
                var s = lv.required[bad];
                if (s.starInGate) { s.gate = GateShape.None; s.starInGate = false; s.passThrough = false; }
                else lv.required.RemoveAt(bad);
                changes++;
            }
            return changes;
        }

        static GameSpot WithAxis(GameSpot s, Vector3 axis)
        {
            var c = (GameSpot)s.GetType().GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(s, null);
            c.axis = axis.normalized;
            return c;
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
