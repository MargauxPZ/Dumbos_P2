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
            else if (levels.layoutVersion < GameCourse.Version)
            {
                // An older layout (checkpoints, not a flight line): replace it with the current course design.
                Layout(levels, flight, out string report);
                EditorUtility.SetDirty(levels);
                AssetDatabase.SaveAssets();
                Debug.Log("DREAM_GAME layout upgraded to the flight-line course\n" + report);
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
            // The flight line of every level, as a thin glowing line (Scene view and editor captures only).
            for (int li = 0; li < d.levels.levels.Count; li++)
            {
                var lv = d.levels.levels[li];
                if (lv.route == null || lv.route.Count < 2 || !d.trailMaterial) continue;
                var go = new GameObject($"Flight line L{li + 1}") { tag = "EditorOnly" };
                go.transform.SetParent(root.transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = d.trailMaterial; lr.useWorldSpace = true;
                lr.textureMode = LineTextureMode.Tile; lr.textureScale = new Vector2(.25f, 1);
                lr.widthMultiplier = .5f; lr.numCornerVertices = 2;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.positionCount = lv.route.Count; lr.SetPositions(lv.route.ToArray());
                var block = new MaterialPropertyBlock();
                block.SetColor("_ColorA", lv.accent * 1.3f); block.SetColor("_ColorB", Color.Lerp(lv.accent, Color.white, .5f) * 1.2f);
                block.SetVector("_Fade", new Vector4(-1, 1e6f, 1, 0));
                lr.SetPropertyBlock(block);
            }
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
            // The luminous approach trail (and Glow's ribbon): soft pulses travel along it toward the circle.
            d.trailMaterial = DreamWorldBuilder.Material($"{Mats}/Game Approach Trail.mat", Shader.Find("WhenElephantsFly/Path Glow"));
            d.trailMaterial.SetColor("_ColorA", new Color(.7f, .85f, 1.3f));
            d.trailMaterial.SetColor("_ColorB", new Color(1.2f, 1f, .7f));
            d.trailMaterial.SetFloat("_Base", .32f);
            d.trailMaterial.SetFloat("_PulseStrength", .9f);
            d.trailMaterial.SetFloat("_PulseDensity", .55f);
            d.trailMaterial.SetFloat("_PulseSpeed", 1.1f);
            EditorUtility.SetDirty(d.trailMaterial);

            // Gates borrow each world's own materials, plus a lit gold for completed gates and an icy glow for level 6.
            d.gateCompletedMaterial = DreamWorldBuilder.Material($"{Mats}/Game Gate Complete.mat", unlit);
            // Done: a quiet, pale pearl (clearly "finished": no glow, no colour competing with the next circle).
            d.gateCompletedMaterial.SetColor("_BaseColor", new Color(.8f, .78f, .84f));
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
                    string why = Check(spot, flight, bounds, ClearFor(l), l < GameCourse.Levels.Length ? GameCourse.Levels[l].frameMargin : .9f);
                    if (why != null) problems.Add($"{id}: {why}");
                }
            }
            return problems;
        }

        /// <summary>Free space around a collectible: more among hopping bears, most around drifting balloons.</summary>
        public static float ClearFor(int level) => 2.6f;

        static string Check(GameSpot spot, ElephantFlight flight, DreamWorldBounds bounds, float clear, float frameMargin)
        {
            var p = spot.position;
            float floor = flight.FloorAt(p, out _);
            if (spot.IsGate)
            {
                if (!FrameClear(spot, flight.travel, frameMargin)) return "the gate's frame touches scenery";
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

        /// <summary>
        /// The six levels: names and features here, the flight line and its circles from GameCourse (one continuous,
        /// smooth trajectory through the worlds, checked against the elephant's real limits).
        /// </summary>
        public static void Layout(GameLevelSet set, ElephantFlight flight, out string report)
        {
            var sb = new StringBuilder();
            set.levels.Clear();
            set.levels.Add(new GameLevel { name = "The Impossible Playground", objective = "Learn to fly", start = Vector3.zero, startGrounded = true, accent = new Color(.45f, .55f, 1f) });
            set.levels.Add(new GameLevel { name = "The Gummy Wonderland", objective = "Steering: a gentle slalom over the gummy meadow", accent = new Color(1f, .55f, .7f), bouncingGummies = true });
            set.levels.Add(new GameLevel { name = "The Parisian Donut", objective = "Precision: down the street and through the donut", accent = new Color(1f, .62f, .78f) });
            set.levels.Add(new GameLevel { name = "The Flying Bakery", objective = "Round the drifting beignet balloon, past moving circles", accent = new Color(1f, .75f, .45f) });
            set.levels.Add(new GameLevel { name = "The Fried-Egg Sunset", objective = "Ride the wave: rise and fall with your voice", accent = new Color(1f, .7f, .35f) });
            set.levels.Add(new GameLevel { name = "The Great Sugar Storm", objective = "Everything together: spiral up through the sugar storm", accent = new Color(.85f, .88f, 1f), sugarStorm = true });
            GameCourse.Design(set, flight, sb);
            set.layoutVersion = GameCourse.Version;
            var problems = Validate(set, flight);
            sb.AppendLine(problems.Count == 0 ? "all circles and pearls valid" : "problems:\n" + string.Join("\n", problems));
            for (int li = 0; li < set.levels.Count; li++)
                sb.AppendLine($"L{li + 1} {set.levels[li].name}: {set.levels[li].required.Count} circles, {set.levels[li].bonus.Count} pearls");
            report = sb.ToString();
        }

        // ---------------- the aerial course: gates ----------------

        /// <summary>Clearance of a gate's frame: points round the frame must be free of scenery.</summary>
        public static bool FrameClear(GameSpot s, Transform ignoreAll, float margin = .9f)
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
                        if (Blocked(p, s.frameThickness + margin, ignoreAll)) return false;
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
        public static bool PassageClear(GameSpot s, Transform ignore)
        {
            var axis = s.axis.normalized;
            float half = s.gate == GateShape.Tunnel || s.gate == GateShape.Spiral ? s.length / 2 : 0;
            var from = s.position - axis * (12 + half);
            float len = 24 + 2 * half;
            foreach (var hit in Physics.SphereCastAll(from, 2f, axis, len, ~0, QueryTriggerInteraction.Ignore))
                if (!ignore || !hit.transform.IsChildOf(ignore)) return false;
            return true;
        }

    }
}
