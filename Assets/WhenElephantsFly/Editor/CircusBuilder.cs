using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DigiPhant;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using WhenElephantsFly.Flight;
using WhenElephantsFly.Game;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Builds "The Big Top": one level inside a circus tent, eight hoops on a flight line that climbs round the king
    /// pole to a high platform at the top of the tent. The scene is a copy of the built When Elephants Fly scene with the
    /// dream regions taken out, so the elephant, flight, game, Glow, HUD and camera are exactly the same.
    /// Menu: DigiPhant > When Elephants Fly > Build Circus Scene (rebuild When Elephants Fly first if it is out of date).
    /// </summary>
    public static class CircusBuilder
    {
        public const string ScenePath = DreamWorldBuilder.Root + "/Scenes/Circus.unity";
        public const string LevelsPath = DreamWorldBuilder.Root + "/Circus Level.asset";
        const string Mats = DreamWorldBuilder.Root + "/Materials/Circus";
        const string Meshes = DreamMeshes.Folder + "/Circus";

        // The tent (metres, from the elephant's start on the floor).
        const float TentRadius = 56, WallHeight = 24, PeakHeight = 100, PoleRadius = .8f;
        const float CurbRadius = 30;
        // The flight line: 1⅔ laps round the king pole, then a curve in onto the platform. Each lap is a rounded
        // triangle (radius 24–28 m: three 17 m corners joined by nearly straight runs), and the height rides up and
        // down like a roller coaster. Lap two's dips sit over lap one's low stretch, so hoops still to come stay
        // clear of the line below them (passed hoops vanish, so lap one's need no room under lap two).
        const float HelixRadius = 24, Weave = 2, HelixTurn = 10 * Mathf.PI / 3, HelixTop = 41;
        const int Corners = 3;   // HelixTurn × Corners is a whole number of turns: the climb ends at HelixRadius, square on
        /// <summary>Height above the floor over the climb (fraction of its length): crest, dip, crest, dip, top.</summary>
        static readonly Vector2[] Profile = { new(0, 9.5f), new(.15f, 18), new(.27f, 11), new(.64f, 36), new(.78f, 29), new(1, HelixTop) };
        const float ApproachRadius = 17, LastHoopAt = 92;
        const float DeckRadius = 13, DeckTop = 34;
        const float HoopHole = 6.4f;   // smaller than the dips (7 m), so each change of height has to be flown

        [MenuItem("DigiPhant/When Elephants Fly/Build Circus Scene")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        public static void BuildFromCommandLine() { Build(); }

        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Stop Play first.");
            if (!File.Exists(DreamWorldBuilder.ScenePath)) DreamWorldBuilder.Build();
            AssetDatabase.DeleteAsset(ScenePath);
            if (!AssetDatabase.CopyAsset(DreamWorldBuilder.ScenePath, ScenePath)) throw new IOException("Could not copy the When Elephants Fly scene.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var locomotion = Object.FindAnyObjectByType<DigiPhantLocomotion>();
            var flight = Object.FindAnyObjectByType<ElephantFlight>();
            var director = Object.FindAnyObjectByType<GameDirector>();
            if (!locomotion || !flight || !director) throw new System.Exception("The When Elephants Fly scene has no elephant flight or game: rebuild it first.");
            var travel = flight.travel;
            var world = scene.GetRootGameObjects().First(g => g.name == "When Elephants Fly");
            var systems = world.transform.Find("Systems").gameObject;

            // ---- out with the dream ----
            Object.DestroyImmediate(world.transform.Find("Regions").gameObject);
            foreach (var name in new[] { "Viewpoints", "Finale (end of the circuit)", "Light Current (path guide)", "Flight Birds (companions)" })
            {
                var t = systems.transform.Find(name);
                if (t) Object.DestroyImmediate(t.gameObject);
            }
            var sound = Object.FindAnyObjectByType<DreamSoundscape>();
            if (sound) sound.layers.RemoveAll(l => !l.name.StartsWith("Music Pad"));
            // The big top plays a circus march instead of the dream pad (public domain, see ThirdParty/CREDITS.md).
            var march = AssetDatabase.LoadAssetAtPath<AudioClip>(DreamWorldBuilder.Root + "/Audio/Circus March.ogg");
            if (sound && march)
                foreach (var l in sound.layers) { l.name = "Circus March (everywhere)"; l.clip = march; l.volume = .35f; }

            // ---- the tent, centred on the king pole beside the start (the climb turns left round it) ----
            var start = travel.position;
            float yaw = travel.eulerAngles.y;
            var forward = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            var right = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            var centre = start - right * HelixRadius;
            var tent = DreamWorldBuilder.Child(world, "Big Top");
            tent.transform.position = centre;
            BuildTent(tent, centre, start);

            // ---- bounds and floor: the tent walls hold the elephant in (soft bumps), the bounds only turn it back ----
            var bounds = Object.FindAnyObjectByType<DreamWorldBounds>();
            bounds.centre = centre;
            bounds.walkRadius = CurbRadius;
            bounds.flightRadius = TentRadius + 30;
            bounds.groundHeight = start.y - 1;
            bounds.flightCeiling = 61;
            flight.terrain = BakeFloor(centre, start.y);

            // ---- light: warm and hazy under the canvas ----
            var lighting = Object.FindAnyObjectByType<SpatialLighting>();
            lighting.fallback = CircusLook();
            lighting.ApplyAt(centre + Vector3.up * 20);
            BakeProbe(tent, centre + Vector3.up * 20, lighting);

            // ---- the level ----
            var set = AssetDatabase.LoadAssetAtPath<GameLevelSet>(LevelsPath);
            bool created = !set;
            if (created) set = ScriptableObject.CreateInstance<GameLevelSet>();
            var report = new StringBuilder();
            Layout(set, flight, start, yaw, centre, forward, right, report);
            if (created) AssetDatabase.CreateAsset(set, LevelsPath); else EditorUtility.SetDirty(set);

            director.levels = set;
            director.routeFinale = null;
            director.snowfall = null;
            director.saveProgress = false;          // one short level: always start on the floor
            director.resumeSavedProgress = false;
            director.finaleFraming = new Vector4(26, 9, 14, 62);   // stay inside the tent
            foreach (var m in HoopMaterials()) if (!director.gateMaterials.Contains(m)) director.gateMaterials.Add(m);
            EditorUtility.SetDirty(director);
            GameSetup.BuildPreview(director);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("CIRCUS_BUILD_OK " + ScenePath + "\n" + report);
        }

        // ---------------- the level ----------------

        static void Layout(GameLevelSet set, ElephantFlight flight, Vector3 start, float yaw, Vector3 centre, Vector3 forward, Vector3 right, StringBuilder sb)
        {
            Vector3 Around(Vector3 c, float r, float a) => c + (right * Mathf.Cos(a) + forward * Mathf.Sin(a)) * r;
            float y0 = start.y;
            centre.y = 0;
            // The climb: radius and height by angle, the height following the profile by distance flown.
            float Radius(float a) => HelixRadius + Weave - Weave * Mathf.Cos(Corners * a);
            var angles = new List<float>(); var lengths = new List<float>();
            for (int k = 0; k <= 2000; k++)
            {
                float a = HelixTurn * k / 2000;
                lengths.Add(k == 0 ? 0 : lengths[k - 1] + Vector3.Distance(Around(centre, Radius(a), a), Around(centre, Radius(angles[k - 1]), angles[k - 1])));
                angles.Add(a);
            }
            float climb = lengths[lengths.Count - 1];
            float AngleAt(float u) { int k = lengths.FindIndex(l => l >= u * climb); return k < 0 ? HelixTurn : angles[k]; }
            float Height(float u)
            {
                int k = 1; while (k < Profile.Length - 1 && u > Profile[k].x) k++;
                float f = Mathf.InverseLerp(Profile[k - 1].x, Profile[k].x, u);
                return Mathf.Lerp(Profile[k - 1].y, Profile[k].y, (1 - Mathf.Cos(Mathf.PI * f)) / 2);   // level at every crest and dip
            }
            Vector3 Climb(float u) { float a = AngleAt(u); return Around(centre, Radius(a), a) + Vector3.up * (y0 + Height(u)); }
            var anchors = new List<Vector3>();
            for (float u = 0; u < 1 - 1e-4f; u += 7 / climb) anchors.Add(Climb(u));
            anchors.Add(Climb(1));
            // In onto the platform: a curve tangent to the helix that passes 2r − R from the pole, gliding down after the last hoop.
            var inner = Around(centre, HelixRadius - ApproachRadius, HelixTurn);
            Vector3 Approach(float deg) => Around(inner, ApproachRadius, HelixTurn + deg * Mathf.Deg2Rad) + Vector3.up * (y0 + Mathf.Lerp(HelixTop, DeckTop + 5, (deg / 180) * (deg / 180)));
            for (float deg = 20; deg <= 180.1f; deg += 20) anchors.Add(Approach(deg));
            var line = GameRoute.CatmullRom(anchors, 2);
            var route = new GameRoute(line);

            var level = new GameLevel
            {
                name = "The Big Top",
                start = start, startHeading = yaw, startGrounded = true, accent = new Color(1f, .42f, .3f),
                route = line, assist = 1.2f, passForgiveness = 2.6f,
            };
            // The level ends on touchdown on the platform (the y check keeps the floor below out of it).
            var end = line[line.Count - 1];
            level.landing = new Vector3(end.x, y0 + DeckTop, end.z);
            level.landingRadius = DeckRadius + 10;
            // Hoops: one after take-off, one on every crest and dip (so each is higher or lower than the last), one
            // halfway up the long climbs, one at the top, and the golden one on the way in to the platform.
            var at = new List<float> { 18 };
            foreach (var key in Profile.Skip(1))
            {
                float s = route.Nearest(Climb(key.x), out _);
                if (s - at[at.Count - 1] > 52) at.Add((at[at.Count - 1] + s) / 2);
                at.Add(s);
            }
            at.Add(route.Nearest(Approach(LastHoopAt), out _));
            int hoops = at.Count;
            level.objective = "Hoops up and down round the tent pole, then land on the high platform";
            string[] materials = { "Circus Red", "Circus Blue", "Circus Gold" };
            bool dipped = false;
            for (int i = 0; i < hoops; i++)
            {
                float s = at[i];
                var axis = route.Tangent(s);
                var flat = new Vector3(axis.x, 0, axis.z).normalized;
                float pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(axis.y, -1, 1)), -20 * Mathf.Deg2Rad, 20 * Mathf.Deg2Rad);
                bool final = i == hoops - 1;
                var p = route.Evaluate(s);
                float rise = i > 0 ? p.y - level.required[i - 1].position.y : 0;
                bool firstDip = rise < -3 && !dipped; dipped |= rise < -3;
                string hint = i == 0 ? "Flap your arms to take off: fly through the first hoop."
                    : final ? "Through the golden hoop, then hum low to land on the platform!"
                    : i == 1 ? "Hum a higher note to climb to the next hoop."
                    : firstDip ? "Dip down: hum a lower note for the low hoop."
                    : i == 3 ? "Lean hard into the corners: they come round quickly."
                    : "";
                level.required.Add(new GameSpot
                {
                    position = p, axis = (flat * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch)).normalized,
                    passThrough = true, holeRadius = final ? 6.5f : HoopHole, frameThickness = .75f, gate = GateShape.Ring, starInGate = true,
                    material = final ? "Finish Ring Gold Glass" : materials[i % materials.Length], special = final,
                    assist = true, routeDistance = s, length = 0, hint = hint,
                });
            }
            // Two optional pearls a little above the line.
            foreach (int k in new[] { 2, 5 })
            {
                float s = (level.required[k].routeDistance + level.required[k + 1].routeDistance) / 2;
                level.bonus.Add(new GameSpot { position = route.Evaluate(s) + Vector3.up * 4.5f, routeDistance = s });
            }
            set.levels.Clear();
            set.levels.Add(level);
            set.layoutVersion = GameCourse.Version;

            var m = GameCourse.Measure(level, route, flight, 0);
            sb.AppendLine($"The Big Top: line {m.length:F0} m, {m.gates} hoops (spacing {m.minSpacing:F0}–{m.maxSpacing:F0} m), tightest turn {m.minRadius:F0} m at {m.minRadiusAt:F0} m, " +
                          $"steepest {Mathf.Atan(m.maxSlope) * Mathf.Rad2Deg:F0}°, {m.blockedSamples} blocked samples, next hoop up to {m.worstNextAngle:F0}° off, {m.hiddenNext} hidden");
            sb.AppendLine("hoop heights: " + string.Join(", ", level.required.Select(x => (x.position.y - y0).ToString("F0"))));
            foreach (var (g, i) in level.required.Select((g, i) => (g, i)))
            {
                if (!GameSetup.FrameClear(g, flight.travel, .5f)) sb.AppendLine($"hoop {i + 1}: frame touches scenery");
                if (!GameSetup.PassageClear(g, flight.travel)) sb.AppendLine($"hoop {i + 1}: way through is blocked");
            }
        }

        // ---------------- the tent ----------------

        static Material Mat(string name, Color c, float smooth = .35f, float glow = 0)
        {
            var m = DreamWorldBuilder.Material($"{Mats}/{name}.mat", Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            if (glow > 0)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * glow);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else m.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
            return m;
        }

        static readonly Color Red = new Color(.78f, .06f, .08f), Cream = new Color(.98f, .91f, .78f), Gold = new Color(1f, .72f, .2f),
                              Blue = new Color(.1f, .2f, .72f), Sawdust = new Color(.8f, .6f, .38f), Boards = new Color(.3f, .19f, .12f);

        static List<Material> HoopMaterials() => new List<Material>
        {
            Mat("Circus Red", new Color(.9f, .08f, .1f), .8f), Mat("Circus Blue", new Color(.12f, .3f, .95f), .8f), Mat("Circus Gold", Gold, .85f),
        };

        static void BuildTent(GameObject tent, Vector3 centre, Vector3 start)
        {
            float y0 = start.y;
            centre.y = 0;
            var canvasRed = Mat("Canvas Red", Red, .2f, .12f);       // a little lamplight glowing in the canvas
            var canvasCream = Mat("Canvas Cream", Cream, .2f, .1f);
            var red = Mat("Lacquer Red", Red, .7f);
            var cream = Mat("Lacquer Cream", Cream, .6f);
            var gold = Mat("Gilt", Gold, .8f);
            gold.SetFloat("_Metallic", .8f);
            var blue = Mat("Seat Blue", Blue, .3f);
            var bulb = Mat("Bulb", new Color(1f, .82f, .5f), .9f, 4);

            // Floor: boards outside the ring, sawdust inside.
            Piece(tent, "Floor", Lathe("Circus Floor", new[] { new Vector2(.01f, 0), new Vector2(TentRadius + 1, 0) }, 64, 1, 1), y0, Mat("Floor Boards", Boards, .25f), collider: true);
            Piece(tent, "Ring Sawdust", Lathe("Circus Sawdust", new[] { new Vector2(.01f, .03f), new Vector2(CurbRadius - .7f, .03f) }, 64, 1, 1), y0, Mat("Sawdust", Sawdust, .1f));
            Piece(tent, "Ring Curb", Lathe("Circus Curb", new[] { new Vector2(CurbRadius - .7f, 0), new Vector2(CurbRadius - .7f, 1.1f), new Vector2(CurbRadius + .7f, 1.1f), new Vector2(CurbRadius + .7f, 0) }, 48, 2, 2), y0, red, cream);

            // Wall and roof: red and cream panels, seen from inside.
            Piece(tent, "Tent Wall", Lathe("Circus Wall", new[] { new Vector2(TentRadius, -.2f), new Vector2(TentRadius, WallHeight) }, 32, 3, 2), y0, canvasRed, canvasCream, collider: true, shadows: false);
            var roof = new List<Vector2>();
            for (int k = 0; k <= 8; k++) roof.Add(Vector2.Lerp(new Vector2(TentRadius, WallHeight), new Vector2(PoleRadius, PeakHeight), k / 8f));
            Piece(tent, "Tent Roof", Lathe("Circus Roof", roof.ToArray(), 32, 4, 2), y0, canvasRed, canvasCream, collider: true, shadows: false);

            // Bleachers round the wall, with a gap for the entrance across the ring from the start.
            var steps = new List<Vector2>();
            for (int i = 0; i < 6; i++) { float r = 40 + i * 2.6f; steps.Add(new Vector2(r, i * .9f)); steps.Add(new Vector2(r, (i + 1) * .9f)); }
            steps.Add(new Vector2(TentRadius - .1f, 6 * .9f));
            float behind = Mathf.Atan2(Vector3.Dot(start - centre, Vector3.forward), Vector3.Dot(start - centre, Vector3.right)) * Mathf.Rad2Deg + 180;
            Piece(tent, "Bleachers", Lathe("Circus Bleachers", steps.ToArray(), 40, 2, 1, behind + 14, behind + 346), y0, blue, collider: true);
            var entrance = Box(tent, "Entrance Curtain", centre + Dir(behind) * (TentRadius - .4f) + Vector3.up * (y0 + 6), new Vector3(12, 12, .3f), Mat("Velvet", new Color(.35f, .02f, .05f), .45f));
            entrance.transform.rotation = Quaternion.LookRotation(Dir(behind), Vector3.up);
            foreach (float side in new[] { -1f, 1f })
                Box(tent, "Entrance Post", centre + Dir(behind + side * 6.5f) * (TentRadius - .6f) + Vector3.up * (y0 + 6.5f), new Vector3(.8f, 13, .8f), gold);

            // King pole: red and cream bands, a striped drum at its foot, a gilt crown at the top.
            for (float y = 0; y < PeakHeight; y += 5)
                Cylinder(tent, "Pole", centre + Vector3.up * (y0 + y + 2.5f), PoleRadius, 5, ((int)(y / 5)) % 2 == 0 ? red : cream, collider: true);
            Cylinder(tent, "Pole Drum", centre + Vector3.up * (y0 + 1.25f), 3, 2.5f, red, collider: true);
            Cylinder(tent, "Pole Drum Top", centre + Vector3.up * (y0 + 2.55f), 3.1f, .1f, gold);
            Sphere(tent, "Pole Crown", centre + Vector3.up * (y0 + PeakHeight - 1), 2.4f, gold);

            // The high platform round the pole, with gilt struts below and a ring of bulbs.
            Cylinder(tent, "Platform", centre + Vector3.up * (y0 + DeckTop - .6f), DeckRadius, 1.2f, Mat("Platform Boards", new Color(.55f, .33f, .17f), .4f), collider: true);
            Cylinder(tent, "Platform Rim", centre + Vector3.up * (y0 + DeckTop - .9f), DeckRadius + .3f, .8f, red);
            for (int i = 0; i < 6; i++)
            {
                var from = centre + Vector3.up * (y0 + DeckTop - 12);
                var to = centre + Dir(i * 60 + 30) * (DeckRadius - 2) + Vector3.up * (y0 + DeckTop - 1.2f);
                Strut(tent, "Platform Strut", from, to, .25f, gold);
            }
            for (int i = 0; i < 28; i++) Sphere(tent, "Platform Bulb", centre + Dir(i * 360f / 28) * (DeckRadius + .35f) + Vector3.up * (y0 + DeckTop - .5f), .45f, bulb);

            // Marquee bulbs on the wall top and the ring curb.
            for (int i = 0; i < 72; i++) Sphere(tent, "Wall Bulb", centre + Dir(i * 5) * (TentRadius - .5f) + Vector3.up * (y0 + WallHeight - .6f), .5f, bulb);
            for (int i = 0; i < 48; i++) Sphere(tent, "Curb Bulb", centre + Dir(i * 7.5f) * CurbRadius + Vector3.up * (y0 + 1.25f), .3f, bulb);

            // Valance (scallops round the wall top) and bunting from the pole to the wall.
            var flags = new[] { Mat("Flag Red", Red, .3f, .2f), Mat("Flag Gold", Gold, .3f, .2f), Mat("Flag Blue", Blue, .3f, .2f), Mat("Flag Cream", Cream, .3f, .2f) };
            var valance = new FlagMesh(4);
            for (int i = 0; i < 96; i++)
            {
                float a0 = i * 3.75f, a1 = a0 + 3.75f;
                valance.Add(i % 2 == 0 ? 0 : 1, Dir(a0) * (TentRadius - .3f) + Vector3.up * WallHeight, Dir(a1) * (TentRadius - .3f) + Vector3.up * WallHeight,
                            Dir((a0 + a1) / 2) * (TentRadius - .3f) + Vector3.up * (WallHeight - 2.6f));
            }
            var bunting = new FlagMesh(4);
            for (int b = 0; b < 16; b++)
            {
                var top = Dir(b * 22.5f + 11) * (PoleRadius + .2f) + Vector3.up * 85;
                var low = Dir(b * 22.5f + 11) * (TentRadius - .6f) + Vector3.up * (WallHeight - .3f);
                float len = Vector3.Distance(top, low);
                int n = Mathf.FloorToInt(len / 1.6f);
                for (int k = 2; k < n - 1; k++)
                {
                    Vector3 P(float t) => Vector3.Lerp(top, low, t) - Vector3.up * 3.2f * Mathf.Sin(Mathf.PI * t);
                    float t0 = k / (float)n, t1 = (k + .7f) / n;
                    var a = P(t0); var c = P(t1);
                    bunting.Add((k + b) % 4, a, c, (a + c) / 2 - Vector3.up * 1.2f);
                }
            }
            Piece(tent, "Valance", valance.Build("Circus Valance"), y0, flags, false, false);
            Piece(tent, "Bunting", bunting.Build("Circus Bunting"), y0, flags, false, false);

            // Trapezes hanging out of the way, near the wall.
            foreach (float deg in new[] { 60f, 200f, 310f })
            {
                var at = centre + Dir(behind + deg) * 42;
                float roofY = WallHeight + (PeakHeight - WallHeight) * (1 - 42 / TentRadius);
                var side = Vector3.Cross(Vector3.up, Dir(behind + deg));
                foreach (float s in new[] { -1.6f, 1.6f })
                    Strut(tent, "Trapeze Rope", at + side * s + Vector3.up * (y0 + roofY), at + side * s + Vector3.up * (y0 + 30), .05f, cream);
                Strut(tent, "Trapeze Bar", at - side * 1.7f + Vector3.up * (y0 + 30), at + side * 1.7f + Vector3.up * (y0 + 30), .09f, gold);
            }

            // Props on the floor: pedestals in the ring, giant balls beyond the curb.
            foreach (float deg in new[] { 30f, 120f, 210f, 300f })
            {
                var p = centre + Dir(behind + deg) * 12;
                Cylinder(tent, "Pedestal", p + Vector3.up * (y0 + 1), 1.8f, 2, deg % 60 == 0 ? blue : red, collider: true);
                Cylinder(tent, "Pedestal Top", p + Vector3.up * (y0 + 2.05f), 1.9f, .1f, gold);
            }
            var balls = new[] { red, blue, gold, cream, red };
            for (int i = 0; i < balls.Length; i++)
            {
                float r = 1.6f + (i % 3) * .5f;
                Sphere(tent, "Giant Ball", centre + Dir(behind + 40 + i * 62) * 35 + Vector3.up * (y0 + r), r, balls[i], collider: true);
            }

            // Spotlight beams from high in the roof down onto the ring.
            var beam = DreamWorldBuilder.Material($"{Mats}/Spot Beam.mat", Shader.Find("WhenElephantsFly/Beam Glow"));
            beam.SetColor("_Color", new Color(1f, .86f, .6f));
            beam.SetFloat("_Intensity", .35f);
            beam.SetFloat("_Width", .5f);
            for (int i = 0; i < 4; i++)
            {
                float deg = behind + 45 + i * 90;
                var from = centre + Dir(deg) * 30 + Vector3.up * (y0 + 56);
                var to = centre + Dir(deg + 150) * 9 + Vector3.up * y0;
                var go = DreamWorldBuilder.Child(tent, "Spot Beam");
                go.transform.position = (from + to) / 2;
                go.transform.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
                for (int q = 0; q < 3; q++)
                {
                    var quad = DreamWorldBuilder.Child(go, "Beam");
                    quad.transform.localRotation = Quaternion.Euler(0, q * 60, 0);
                    quad.transform.localScale = new Vector3(7, Vector3.Distance(from, to), 1);
                    quad.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                    var r = quad.AddComponent<MeshRenderer>();
                    r.sharedMaterial = beam; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                }
            }
        }

        static Vector3 Dir(float deg) => new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), 0, Mathf.Sin(deg * Mathf.Deg2Rad));

        static GameObject Piece(GameObject parent, string name, Mesh mesh, float y, Material a, Material b = null, bool collider = false, bool shadows = true) =>
            Piece(parent, name, mesh, y, b ? new[] { a, b } : new[] { a }, collider, shadows);

        static GameObject Piece(GameObject parent, string name, Mesh mesh, float y, Material[] mats, bool collider, bool shadows)
        {
            var go = DreamWorldBuilder.Child(parent, name);
            go.transform.localPosition = Vector3.up * (y - parent.transform.position.y);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        static GameObject Primitive(GameObject parent, PrimitiveType type, string name, Vector3 position, Vector3 scale, Material m, bool collider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.position = position;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            var c = go.GetComponent<Collider>();
            if (!collider) Object.DestroyImmediate(c);
            else if (type == PrimitiveType.Cylinder)
            {
                // The built-in capsule is wrong for flat drums and decks.
                Object.DestroyImmediate(c);
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh; mc.convex = true;
            }
            return go;
        }

        static GameObject Cylinder(GameObject p, string name, Vector3 centre, float radius, float height, Material m, bool collider = false) =>
            Primitive(p, PrimitiveType.Cylinder, name, centre, new Vector3(radius * 2, height / 2, radius * 2), m, collider);

        static GameObject Sphere(GameObject p, string name, Vector3 centre, float radius, Material m, bool collider = false)
        {
            var go = Primitive(p, PrimitiveType.Sphere, name, centre, Vector3.one * radius * 2, m, collider);
            if (radius < 1) go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        static GameObject Box(GameObject p, string name, Vector3 centre, Vector3 size, Material m) => Primitive(p, PrimitiveType.Cube, name, centre, size, m, false);

        static void Strut(GameObject p, string name, Vector3 from, Vector3 to, float radius, Material m)
        {
            var go = Cylinder(p, name, (from + to) / 2, radius, Vector3.Distance(from, to), m);
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
        }

        /// <summary>
        /// A surface of revolution round the local y axis, seen from inside (or from above for flat rings), in
        /// panels that alternate between materials. Each profile segment has its own vertices (sharp corners).
        /// </summary>
        static Mesh Lathe(string name, Vector2[] profile, int panels, int sub, int materials, float fromDeg = 0, float toDeg = 360)
        {
            var verts = new List<Vector3>();
            var tris = Enumerable.Range(0, materials).Select(_ => new List<int>()).ToArray();
            int columns = panels * sub;
            for (int j = 0; j < panels; j++)
                for (int k = 0; k + 1 < profile.Length; k++)
                {
                    int b = verts.Count;
                    for (int c = 0; c <= sub; c++)
                    {
                        float a = Mathf.Lerp(fromDeg, toDeg, (j * sub + c) / (float)columns) * Mathf.Deg2Rad;
                        var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        verts.Add(d * profile[k].x + Vector3.up * profile[k].y);
                        verts.Add(d * profile[k + 1].x + Vector3.up * profile[k + 1].y);
                    }
                    var t = tris[j % materials];
                    for (int c = 0; c < sub; c++)
                    {
                        int v00 = b + c * 2, v01 = v00 + 1, v10 = v00 + 2, v11 = v00 + 3;
                        t.AddRange(new[] { v00, v11, v01, v00, v10, v11 });
                    }
                }
            var mesh = new Mesh { name = name, indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(verts);
            mesh.subMeshCount = materials;
            for (int i = 0; i < materials; i++) mesh.SetTriangles(tris[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return DreamMeshes.StoreAsset(mesh, $"{Meshes}/{name}.asset");
        }

        /// <summary>Two-sided triangular flags, one submesh per colour.</summary>
        class FlagMesh
        {
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<int>[] tris;
            public FlagMesh(int colours) { tris = Enumerable.Range(0, colours).Select(_ => new List<int>()).ToArray(); }
            public void Add(int colour, Vector3 a, Vector3 b, Vector3 tip)
            {
                int i = verts.Count;
                verts.AddRange(new[] { a, b, tip, a, b, tip });
                tris[colour].AddRange(new[] { i, i + 1, i + 2, i + 3, i + 5, i + 4 });
            }
            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(verts);
                mesh.subMeshCount = tris.Length;
                for (int i = 0; i < tris.Length; i++) mesh.SetTriangles(tris[i], i);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return DreamMeshes.StoreAsset(mesh, $"{Meshes}/{name}.asset");
            }
        }

        // ---------------- floor, light, reflections ----------------

        /// <summary>The flight floor: flat and landable everywhere in the tent (the platform is found as a prop).</summary>
        static FlightTerrain BakeFloor(Vector3 centre, float y)
        {
            var terrain = ScriptableObject.CreateInstance<FlightTerrain>();
            terrain.Allocate(centre, TentRadius + 20, 2);
            for (int z = 0; z < terrain.size; z++)
                for (int x = 0; x < terrain.size; x++) terrain.Set(x, z, y, true);
            string path = $"{DreamWorldBuilder.Root}/Circus Flight Terrain.asset";
            var existing = AssetDatabase.LoadAssetAtPath<FlightTerrain>(path);
            if (existing) { EditorUtility.CopySerialized(terrain, existing); Object.DestroyImmediate(terrain); terrain = existing; EditorUtility.SetDirty(existing); }
            else AssetDatabase.CreateAsset(terrain, path);
            return terrain;
        }

        static DreamLook CircusLook() => new DreamLook
        {
            sunAngles = new Vector2(72, 30),
            sunColor = new Color(1f, .72f, .42f),
            sunIntensity = 1.15f,
            shadowStrength = .8f,
            ambientSky = new Color(.62f, .34f, .22f),
            ambientEquator = new Color(.52f, .28f, .17f),
            ambientGround = new Color(.28f, .15f, .09f),
            skyTop = new Color(.2f, .03f, .03f),
            skyHorizon = new Color(.38f, .14f, .07f),
            skyBottom = new Color(.14f, .05f, .03f),
            skyGlow = new Color(1f, .7f, .4f),
            skyGlowStrength = .25f,
            fogColor = new Color(.34f, .17f, .1f),
            fogDensity = .006f,
            cloudBlend = 0,
            cloudExposure = 1,
            exposure = -.45f,
            saturation = 12,
            contrast = 12,
            colorFilter = new Color(1f, .92f, .8f),
            reflectionIntensity = .5f,
        };

        static void BakeProbe(GameObject tent, Vector3 position, SpatialLighting lighting)
        {
            var go = DreamWorldBuilder.Child(tent, "Reflection Probe");
            go.transform.position = position;
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.size = new Vector3(TentRadius * 2 + 4, PeakHeight + 4, TentRadius * 2 + 4);
            probe.center = Vector3.up * (PeakHeight / 2 - 20);
            probe.resolution = 256;
            probe.hdr = true;
            probe.boxProjection = true;
            probe.importance = 2;
            string path = DreamWorldBuilder.Root + "/Textures/Reflections/Circus Probe.exr";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            bool ok = UnityEditor.Lightmapping.BakeReflectionProbe(probe, path);
            AssetDatabase.ImportAsset(path);
            probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
            Debug.Log($"CIRCUS_BUILD reflection probe baked: {ok}");
        }
    }
}
