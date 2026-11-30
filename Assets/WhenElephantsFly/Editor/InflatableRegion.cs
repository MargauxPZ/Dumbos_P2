using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static WhenElephantsFly.EditorTools.DreamWorldBuilder;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Region 01, the inflatable landscape (reference 01): glossy welded-vinyl rings and tubes,
    /// quilted checkerboard pillow hills, a glass-banked iridescent river (the route guide),
    /// ball-pit clusters, puffy stars and soap bubbles under a saturated cobalt sky.
    /// Composition is placed by distance along the route so it frames what players actually see.
    /// </summary>
    public static class InflatableRegion
    {
        const string Mats = Root + "/Materials/Inflatables";
        const string Prefabs = Root + "/Prefabs/Inflatables";

        static readonly Dictionary<string, Color> Palette = new Dictionary<string, Color>
        {
            // Bold, unexpected and grown-up: electric cobalt, acid green, lemon, cherry, tangerine, emerald,
            // turquoise, deep purple and chrome. Pink stays as one accent (reference 01's curl).
            ["Cherry"] = new Color(.86f, .06f, .12f),
            ["Tangerine"] = new Color(1f, .42f, .03f),
            ["Lemon"] = new Color(1f, .86f, .04f),
            ["Acid"] = new Color(.60f, .98f, .04f),
            ["Emerald"] = new Color(.02f, .58f, .30f),
            ["Turquoise"] = new Color(.02f, .74f, .78f),
            ["Cobalt"] = new Color(.04f, .16f, .94f),
            ["Deep Purple"] = new Color(.30f, .07f, .60f),
            ["Chrome"] = new Color(.82f, .84f, .88f),
            ["Pink"] = new Color(1f, .28f, .56f),
        };

        static System.Random rng;
        // Footprints of everything placed on the ground, used to find and fill empty floor.
        static readonly List<(Vector3 p, float r)> occupied = new List<(Vector3, float)>();
        static Material glassTeal, glassAcid, glassLemon, glassOrange;
        static Dictionary<string, Material> gloss, seamed;
        static Material checkerBlue, checkerGreen, glassRail, bubble, cobaltGlass, liquid, ground, speckled;
        static Mesh sphere, bubbleMesh;
        static DreamRoute route;
        static GameObject parent;
        static Vector3 worldCentre;
        static readonly List<Vector3> bankSamples = new List<Vector3>(), riverCentre = new List<Vector3>();
        const float BankRadius = .36f;
        const string WalkThroughRing = "Walk-through Ring";

        /// <summary>True if the collider touches the glass river banks (with a small air gap).</summary>
        static bool TouchesBanks(Collider c, float gap = .2f)
        {
            if (!c) return false;
            Physics.SyncTransforms();
            var b = c.bounds;
            b.Expand(2 * (BankRadius + gap));
            foreach (var p in bankSamples)
            {
                if (!b.Contains(p)) continue;
                foreach (var hit in Physics.OverlapSphere(p, BankRadius + gap, ~0, QueryTriggerInteraction.Collide))
                    if (hit == c) return true;
            }
            return false;
        }

        /// <summary>
        /// Final tidy-up: nothing may pass through the river's glass banks. Anything that does is slid
        /// sideways, away from the river, just far enough to stand clear (reads as placed, not as a clipping error).
        /// </summary>
        static void KeepBanksClear()
        {
            int moved = 0;
            foreach (var c in parent.GetComponentsInChildren<Collider>())
            {
                if (c.name.Contains("Ground") || c.transform.IsChildOf(parent.transform.Find("Glass River (route guide)"))) continue;
                if (c.name == WalkThroughRing || !TouchesBanks(c)) continue;
                var t = c.transform;
                var pos = t.position;
                Vector3 nearest = riverCentre[0];
                foreach (var q in riverCentre) if ((q - pos).sqrMagnitude < (nearest - pos).sqrMagnitude) nearest = q;
                var away = Vector3.ProjectOnPlane(pos - nearest, Vector3.up);
                away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.right;
                float step = 0;
                while (step < 16 && TouchesBanks(c)) { step += .25f; t.position = pos + away * step; }
                if (TouchesBanks(c)) { c.gameObject.SetActive(false); Debug.Log($"DREAM_BANKS hid '{c.name}' (could not clear the river)"); }
                else Debug.Log($"DREAM_BANKS moved '{c.name}' {step:F2} m clear of the river");
                moved++;
            }
            Debug.Log($"DREAM_BANKS {moved} objects kept off the glass banks");
        }
        // The spiral winds around the start, so its inside edge crowds the start point.
        // Keep this circle open for the elephant and the camera behind it.
        const float StartClearRadius = 11;

        public static void Build(GameObject region, DreamRoute theRoute, Vector3 start, float startYaw, SpatialLighting lighting)
        {
            rng = new System.Random(20261125);
            occupied.Clear();
            route = theRoute;
            parent = region;
            worldCentre = start;
            Directory.CreateDirectory(Mats);
            Directory.CreateDirectory(Prefabs);
            MakeMaterials();
            sphere = DreamMeshes.Sphere("Sphere Smooth", 72, 48);
            bubbleMesh = DreamMeshes.Sphere("Sphere Bubble", 40, 28);

            // Mood for this region
            var zone = Child(region, "Lighting Zone (bright cool midday)").AddComponent<LightingZone>();
            zone.transform.position = route.Evaluate(32, out _);
            zone.innerRadius = 30;
            zone.outerRadius = 58;
            zone.look = InflatableLook();

            BuildGround(start);
            BuildRiver();
            BuildHills();
            BuildRingsAndTubes();
            BuildBallPits();
            BuildSkyObjects();
            BuildGlassPieces();
            FillEmptyFloor();
            KeepBanksClear();
            BuildBubbles(start);
        }

        // ---------------- materials ----------------

        static void MakeMaterials()
        {
            var seams = DreamTextures.VinylSeams("Vinyl Seams", 6, 1024, 2.5f);
            gloss = new Dictionary<string, Material>();
            seamed = new Dictionary<string, Material>();
            foreach (var kv in Palette)
            {
                gloss[kv.Key] = Inflatable($"{Mats}/Gloss {kv.Key}.mat", kv.Value, null, null, Vector2.one, 0);
                seamed[kv.Key] = Inflatable($"{Mats}/Vinyl {kv.Key}.mat", kv.Value, null, seams, new Vector2(1, 1), .45f);
            }
            // Chrome: hard, mirror-like metal beside the soft vinyl (matte/glossy, metal/organic contrast).
            foreach (var m in new[] { gloss["Chrome"], seamed["Chrome"] })
            {
                m.SetFloat("_Metallic", 1);
                m.SetFloat("_Smoothness", .93f);
                m.SetFloat("_ClearCoat", 0);
                m.DisableKeyword("_CLEARCOAT");
                EditorUtility.SetDirty(m);
            }
            // Matte against glossy: the acid and emerald vinyl are soft-sheen, not lacquered.
            foreach (var key in new[] { "Acid", "Emerald" })
            {
                seamed[key].SetFloat("_Smoothness", .38f);
                seamed[key].SetFloat("_ClearCoatSmoothness", .55f);
                EditorUtility.SetDirty(seamed[key]);
            }

            var blue = DreamTextures.QuiltedChecker("Checker Cobalt White", new Color(.05f, .18f, .92f), new Color(.96f, .97f, 1f), 8, 1024, 1.1f);
            checkerBlue = Inflatable($"{Mats}/Checker Cobalt White.mat", Color.white, blue.albedo, blue.normal, Vector2.one, .9f);
            var green = DreamTextures.QuiltedChecker("Checker Emerald Lemon", new Color(.06f, .62f, .30f), new Color(1f, .86f, .06f), 8, 1024, 1.1f);
            checkerGreen = Inflatable($"{Mats}/Checker Emerald Lemon.mat", Color.white, green.albedo, green.normal, Vector2.one, .9f);
            var mattress = DreamTextures.QuiltedChecker("Mattress Cobalt", new Color(.02f, .17f, .80f), new Color(.03f, .19f, .84f), 8, 1024, 1.0f);   // electric blue, not violet
            ground = Inflatable($"{Mats}/Ground Mattress.mat", Color.white, mattress.albedo, mattress.normal, Vector2.one, 1f);
            ground.SetFloat("_Smoothness", .62f);
            ground.SetFloat("_ClearCoatSmoothness", .82f);

            var dots = DreamTextures.Dots("Speckles Turquoise", new Color(.03f, .72f, .76f), new Color(.88f, .06f, .14f), 110);
            speckled = Inflatable($"{Mats}/Speckled Turquoise.mat", Color.white, dots, seams, Vector2.one, .2f);

            var glass = Shader.Find("WhenElephantsFly/Iridescent Glass");
            glassRail = Material($"{Mats}/Glass Rail.mat", glass);
            SetGlass(glassRail, new Color(.85f, .9f, 1f, .05f), .75f, .55f, 1.1f, .035f);
            bubble = Material($"{Mats}/Soap Bubble.mat", glass);
            SetGlass(bubble, new Color(.9f, .92f, 1f, .015f), .5f, 1.35f, 1.15f, 0);
            cobaltGlass = Material($"{Mats}/Cobalt Vinyl Glass.mat", glass);
            SetGlass(cobaltGlass, new Color(.08f, .22f, 1f, .62f), .92f, .3f, .9f, .06f);
            cobaltGlass.SetColor("_RefractionTint", new Color(.35f, .5f, 1f));

            // Tinted translucent vinyl: the see-through balls and tubes of reference 01.
            glassTeal = Material($"{Mats}/Glass Teal.mat", glass);
            SetGlass(glassTeal, new Color(.25f, .95f, .75f, .32f), .85f, .45f, 1f, .05f);
            glassTeal.SetColor("_RefractionTint", new Color(.55f, 1f, .85f));
            glassAcid = Material($"{Mats}/Glass Acid.mat", glass);
            SetGlass(glassAcid, new Color(.55f, 1f, .1f, .34f), .88f, .4f, 1f, .05f);
            glassAcid.SetColor("_RefractionTint", new Color(.75f, 1f, .45f));
            glassLemon = Material($"{Mats}/Glass Lemon.mat", glass);
            SetGlass(glassLemon, new Color(1f, .85f, .2f, .3f), .85f, .35f, 1f, .05f);
            glassLemon.SetColor("_RefractionTint", new Color(1f, .92f, .55f));
            glassOrange = Material($"{Mats}/Glass Tangerine.mat", glass);
            SetGlass(glassOrange, new Color(1f, .45f, .05f, .32f), .85f, .45f, 1f, .05f);
            glassOrange.SetColor("_RefractionTint", new Color(1f, .7f, .4f));

            var gradient = DreamTextures.LiquidGradient("River Liquid");
            liquid = Inflatable($"{Mats}/River Liquid.mat", Color.white, gradient, null, new Vector2(.04f, 1), 0);
            liquid.SetFloat("_Smoothness", .97f);
            liquid.SetFloat("_ClearCoatSmoothness", .98f);
            liquid.EnableKeyword("_EMISSION");
            liquid.SetTexture("_EmissionMap", gradient);
            liquid.SetColor("_EmissionColor", new Color(.22f, .26f, .38f));
            liquid.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            AssetDatabase.SaveAssets();
        }

        /// <summary>URP Complex Lit with clear coat: a slightly soft base under a hard glossy skin.</summary>
        static Material Inflatable(string path, Color color, Texture2D albedo, Texture2D normal, Vector2 tiling, float normalStrength)
        {
            var m = Material(path, Shader.Find("Universal Render Pipeline/Complex Lit"));
            m.SetColor("_BaseColor", color);
            m.SetTexture("_BaseMap", albedo);
            m.SetTextureScale("_BaseMap", tiling);
            m.SetFloat("_Smoothness", .58f);
            m.SetFloat("_Metallic", 0);
            m.SetFloat("_ClearCoat", 1);
            m.SetFloat("_ClearCoatMask", 1);
            m.SetFloat("_ClearCoatSmoothness", .95f);
            m.EnableKeyword("_CLEARCOAT");
            if (normal)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", normalStrength);
                m.EnableKeyword("_NORMALMAP");
            }
            else { m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); }
            m.SetFloat("_EnvironmentReflections", 1);
            m.SetFloat("_SpecularHighlights", 1);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void SetGlass(Material m, Color tint, float rim, float iridescence, float reflection, float refraction)
        {
            m.SetColor("_Tint", tint);
            m.SetFloat("_RimOpacity", rim);
            m.SetFloat("_Iridescence", iridescence);
            m.SetFloat("_Reflection", reflection);
            m.SetFloat("_Refraction", refraction);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
        }

        // ---------------- prefabs ----------------

        static GameObject Prefab(string name, Mesh mesh, Material mat, bool shadows = true, bool collider = true)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
            // Colliders serve the camera (it pulls in front of scenery) and future flight.
            // DigiPhant walking moves the transform directly, so they never block the elephant.
            if (collider)
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
            }
            var path = $"{Prefabs}/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static GameObject Place(GameObject prefab, Vector3 position, Quaternion rotation, Vector3 scale, Material material = null, Transform under = null, bool allowNearStart = false)
        {
            if (!allowNearStart && position.y < 7)
            {
                var flat = new Vector2(position.x - worldCentre.x, position.z - worldCentre.z).magnitude;
                float footprint = Mathf.Max(scale.x, scale.z) * .6f;
                if (flat - footprint < StartClearRadius) return null;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, under ? under : parent.transform);
            go.transform.SetPositionAndRotation(position, rotation);
            if (position.y < 6) occupied.Add((position, Mathf.Max(scale.x, scale.z) * .5f));
            go.transform.localScale = scale;
            if (material) go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static Quaternion Yaw(float deg) => Quaternion.Euler(0, deg, 0);

        // ---------------- ground & river ----------------

        static float PoolHalf => GummyRegion.PoolWidth * .5f;

        /// <summary>Horizontal distance from the lagoon's centre line. The floor is cut away below PoolHalf - 11.</summary>
        static float PoolDistance(Vector3 w)
        {
            float best = float.MaxValue;
            Vector2 prev = default;
            for (float s = GummyRegion.Start - 8; s <= GummyRegion.End + 8; s += 2)
            {
                var p = route.Beside(s, GummyRegion.PoolOffset);
                var b = new Vector2(p.x, p.z);
                if (s > GummyRegion.Start - 8)
                {
                    var ab = b - prev; var q = new Vector2(w.x, w.z);
                    float t = Mathf.Clamp01(Vector2.Dot(q - prev, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                    best = Mathf.Min(best, Vector2.Distance(q, prev + ab * t));
                }
                prev = b;
            }
            return best;
        }

        static void BuildGround(Vector3 start)
        {
            var g = Child(parent, "Mattress Ground");
            // The gummy meadow's pool: the floor sinks below the water along that stretch of route.
            float poolHalf = PoolHalf;
            var pool = new List<Vector3>();   // cached here: the ground evaluates this for every vertex
            for (float s = GummyRegion.Start - 8; s <= GummyRegion.End + 8; s += 2) pool.Add(route.Beside(s, GummyRegion.PoolOffset));
            var meadowDir = route.Evaluate((GummyRegion.Start + GummyRegion.End) * .5f, out _) - start;
            float meadowHeading = Mathf.Atan2(meadowDir.x, meadowDir.z) * Mathf.Rad2Deg;
            var (parisO, parisAlong, _) = ParisRegion.Street(route);
            var parisDir = parisO + parisAlong * 60 - start;
            float parisHeading = Mathf.Atan2(parisDir.x, parisDir.z) * Mathf.Rad2Deg;
            float PoolDistanceCached(Vector3 w)
            {
                float best = float.MaxValue;
                for (int i = 1; i < pool.Count; i++)
                {
                    var a = new Vector2(pool[i - 1].x, pool[i - 1].z); var b = new Vector2(pool[i].x, pool[i].z);
                    var ab = b - a; var q = new Vector2(w.x, w.z);
                    float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                    best = Mathf.Min(best, Vector2.Distance(q, a + ab * t));
                }
                return best;
            }
            var mesh = DreamMeshes.Ground("Ground Inflatables", 130, 110, 200, p =>
            {
                var world = start + p;
                float d = route.DistanceTo(world);
                float underPool = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(poolHalf - 10, poolHalf - 4, PoolDistanceCached(world)));
                if (underPool > .999f) return -.45f;  // (cut away below: see the hole predicate)
                if (ParisRegion.OnStreet(route, world, 3)) return -.03f;   // flat under the Paris street and its buildings
                float flat = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(5, 16, d));
                float swell = Mathf.Sin(p.x * .07f + 1.3f) * Mathf.Cos(p.z * .06f) * 1.3f + Mathf.Sin(p.x * .023f - p.z * .031f) * 2.2f;
                // No rising rim toward the meadow: water and haze run to the horizon there.
                float pAngle = Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg;
                float towardMeadow = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(40, 75, Mathf.Min(Mathf.Abs(Mathf.DeltaAngle(pAngle, meadowHeading)), Mathf.Abs(Mathf.DeltaAngle(pAngle, parisHeading)))));
                float rim = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(70, 130, p.magnitude)) * 10 * (1 - towardMeadow);
                // Sink the floor under the river so the liquid never z-fights with it.
                float channel = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3.2f, 5f, d));
                float h = (Mathf.Max(swell, -.2f) + rim) * flat - .02f - channel * .3f;
                h = Mathf.Lerp(h, -.45f, underPool);
                float sea = OceanRegion.Sea(route, world);           // the floor sinks under the sunset ocean
                return Mathf.Lerp(h, OceanRegion.SeaLevel - 3, sea);
            }, .012f, p => PoolDistanceCached(start + p) < poolHalf - 11);   // hole under the lagoon: the sky mirror and reflections show through
            g.transform.position = start;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = ground;
            r.shadowCastingMode = ShadowCastingMode.Off;
            var c = g.AddComponent<MeshCollider>();
            c.sharedMesh = mesh;
            c.enabled = false;
        }

        /// <summary>The river's course: the route, smoothed over 12 m (ground height of the route itself).</summary>
        static Vector3 RiverCourse(float s)
        {
            var a = Vector3.zero; int n = 0;
            for (float u = -6; u <= 6; u += .5f) { a += route.Beside(s + u, 0, 0); n++; }
            var c = a / n;
            c.y = route.Beside(s, 0, 0).y;
            return c;
        }

        static void BuildRiver()
        {
            var river = Child(parent, "Glass River (route guide)");
            // The river wells up out of the mattress behind the start and slips under the meadow lagoon.
            // Its course is a smoothed copy of the route: right after the start the route turns tighter than the
            // river's half-width, and offsetting the banks from it directly folds the inner bank back on itself.
            const float Begin = -16, End = 82, Flare = 10, HalfWidth = 3.7f;
            Vector3 Course(float s) => RiverCourse(s);
            var centre = new List<Vector3>(); var left = new List<Vector3>(); var right = new List<Vector3>();
            for (float s = Begin; s <= End + .01f; s += 2.5f)
            {
                var c = Course(s);
                var t = Course(s + 1) - Course(s - 1);
                var side = Vector3.Cross(Vector3.up, t).normalized;
                // 0 → 1 over the last Flare metres: the banks part and slide under the lagoon, the liquid spreads into it.
                float mouth = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(End - Flare, End, s));
                // 1 → 0 over the first 8 m: the river rises out of the mattress (never a cut end, even looking back).
                float spring = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Begin, Begin + 8, s));
                float sink = Mathf.Max(mouth, spring);
                centre.Add(c + Vector3.up * (.1f - .7f * sink));
                float half = HalfWidth + 3.5f * mouth;
                left.Add(c + side * half + Vector3.up * (.36f - 1.5f * sink));
                right.Add(c - side * half + Vector3.up * (.36f - 1.5f * sink));
            }
            // Sanity check: the banks must always move forward along the river (no folds or kinks).
            foreach (var (pts, label) in new[] { (left, "left"), (right, "right") })
                for (int k = 2; k < pts.Count; k++)
                    if (Vector3.Dot(pts[k] - pts[k - 1], pts[k - 1] - pts[k - 2]) <= 0)
                        Debug.LogWarning($"DREAM_RIVER {label} bank folds near {Begin + 2.5f * k} m");
            var o = centre[0];
            var liquidGo = Child(river, "Liquid");
            liquidGo.transform.position = o;
            float flareFrom = 1 - Flare / (End - Begin);
            liquidGo.AddComponent<MeshFilter>().sharedMesh = DreamMeshes.Ribbon("River Liquid", Local(centre, o), 7.4f, .05f, 12, 10,
                u => 1 + 1.4f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(flareFrom, 1, u)));
            var lr = liquidGo.AddComponent<MeshRenderer>();
            lr.sharedMaterial = liquid;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            foreach (var (pts, name) in new[] { (left, "Glass Bank Left"), (right, "Glass Bank Right") })
            {
                var bank = Child(river, name);
                bank.transform.position = pts[0];
                bank.AddComponent<MeshFilter>().sharedMesh = DreamMeshes.Tube("River " + name, Local(pts, pts[0]), .36f, 10, 28);
                var br = bank.AddComponent<MeshRenderer>();
                br.sharedMaterial = glassRail;
                br.shadowCastingMode = ShadowCastingMode.Off;
            }
            // Ring centres of the visible stretch of both banks, for keeping scenery off the glass.
            bankSamples.Clear();
            riverCentre.Clear();
            riverCentre.AddRange(centre);
            foreach (Transform bank in river.transform)
            {
                if (!bank.name.StartsWith("Glass Bank")) continue;
                var v = bank.GetComponent<MeshFilter>().sharedMesh.vertices;
                const int ring = 29;   // segV + 1 vertices per ring (see the Tube call above)
                for (int k = 0; k + ring <= v.Length; k += ring)
                {
                    var c = Vector3.zero;
                    for (int j = 0; j < ring - 1; j++) c += v[k + j];
                    c = bank.TransformPoint(c / (ring - 1));
                    if (c.y - route.points[0].y > -.45f) bankSamples.Add(c);   // the buried ends are out of sight
                }
            }
        }

        static List<Vector3> Local(List<Vector3> pts, Vector3 origin) { var l = new List<Vector3>(); foreach (var p in pts) l.Add(p - origin); return l; }

        // ---------------- hills ----------------

        static void BuildHills()
        {
            var hills = Child(parent, "Checker Pillow Hills");
            var hillBlueA = Prefab("Pillow Hill Cobalt White", DreamMeshes.QuiltedPillow("Pillow Hill A", new Vector3(1, .82f, .9f), 1, .09f), checkerBlue);
            var hillGreenA = Prefab("Pillow Hill Emerald Lemon", DreamMeshes.QuiltedPillow("Pillow Hill B", new Vector3(1, .9f, 1f), 2, .07f, 40, .5f, .22f, .9f), checkerGreen);
            var hillBlueB = Prefab("Pillow Hill Cobalt White Long", DreamMeshes.QuiltedPillow("Pillow Hill C", new Vector3(1.5f, .7f, .85f), 3, .12f, 48, .75f), checkerBlue);

            // Entrance pair, the region's first frame.
            PlaceHill(hillBlueA, route.Beside(9, 13, -.4f), Yaw(R(0, 360)), new Vector3(18, 18, 18), null, hills.transform);
            PlaceHill(hillGreenA, route.Beside(13, -13.5f, -.4f), Yaw(R(0, 360)), new Vector3(15, 15, 15), null, hills.transform);
            // Mid-region, partly hiding what comes next (discovery).
            PlaceHill(hillBlueB, route.Beside(40, 13, -.5f), Yaw(R(0, 360)), new Vector3(16, 16, 16), null, hills.transform);
            PlaceHill(hillGreenA, route.Beside(57, -12, -.3f), Yaw(R(0, 360)), new Vector3(12, 12, 12), null, hills.transform);
            PlaceHill(hillBlueA, route.Beside(70, 12, -.4f), Yaw(R(0, 360)), new Vector3(14, 14, 14), null, hills.transform);
            // Behind the start, so the opening shot is surrounded.
            // Behind the start: far enough back that the gameplay camera always has room.
            PlaceHill(hillGreenA, route.Beside(-34, 17, -.4f), Yaw(R(0, 360)), new Vector3(18, 18, 18), null, hills.transform);
            PlaceHill(hillBlueB, route.Beside(-30, -19, -.4f), Yaw(R(0, 360)), new Vector3(19, 19, 19), null, hills.transform);
            PlaceHill(hillBlueA, route.Beside(-44, 0, -.4f), Yaw(R(0, 360)), new Vector3(22, 22, 22), null, hills.transform);
            // Distant ring of giants to close the horizon.
            var centre = route.points[0];
            var meadow = route.Evaluate((GummyRegion.Start + GummyRegion.End) * .5f, out _) - centre;
            float meadowAngle = Mathf.Atan2(meadow.x, meadow.z) * Mathf.Rad2Deg;
            var (po, pa, _) = ParisRegion.Street(route);
            var parisVec = po + pa * 60 - centre;
            float parisAngle = Mathf.Atan2(parisVec.x, parisVec.z) * Mathf.Rad2Deg;
            for (int i = 0; i < 15; i++)
            {
                float a = i / 15f * 360 + R(-8, 8);
                if (Mathf.Abs(Mathf.DeltaAngle(a, meadowAngle)) < 70) continue; // open sky over the meadow (reference 02)
                if (Mathf.Abs(Mathf.DeltaAngle(a, parisAngle)) < 40) continue;  // Paris street and its vista
                var seaVec = route.Evaluate(184, out _) - centre;
                if (Mathf.Abs(Mathf.DeltaAngle(a, Mathf.Atan2(seaVec.x, seaVec.z) * Mathf.Rad2Deg)) < 85) continue; // open sea and the egg sunset
                var (mountainCentre, _, _) = MountainRegion.Layout(route);
                var mVec = mountainCentre - centre;
                if (Mathf.Abs(Mathf.DeltaAngle(a, Mathf.Atan2(mVec.x, mVec.z) * Mathf.Rad2Deg)) < 40) continue; // keep the sugar mountain in view
                var p = centre + Quaternion.Euler(0, a, 0) * Vector3.forward * R(72, 92);
                PlaceHill(i % 3 == 1 ? hillGreenA : hillBlueB, p + Vector3.down * 2, Yaw(R(0, 360)), Vector3.one * R(34, 48), null, hills.transform);
            }
        }

        /// <summary>
        /// Hills keep clear of the WHOLE route (the spiral's next loop passes close to the first one):
        /// a hill that would intrude is scaled down to fit, or dropped if it would become a pebble.
        /// The long variant is 1.5 wide, hence the footprint factor.
        /// </summary>
        static GameObject PlaceHill(GameObject prefab, Vector3 position, Quaternion rotation, Vector3 scale, Material material, Transform under)
        {
            if (OceanRegion.Sea(route, position) > 0 || OceanRegion.Sea(route, position + (position - route.points[0]).normalized * scale.x * .5f) > 0) return null; // no hills in the sea
            float widthFactor = prefab.name.Contains("Long") ? .78f : .52f;
            float radius = scale.x * widthFactor;
            float room = route.DistanceTo(position) - 6.5f;
            if (room < radius)
            {
                if (room < 4) return null;
                scale *= room / radius;
            }
            return Place(prefab, position, rotation, scale, material, under);
        }

        // ---------------- rings & tubes ----------------

        static void BuildRingsAndTubes()
        {
            var group = Child(parent, "Rings and Tubes");

            // The walk-through ring: enormous, glossy, half-buried, arching over the river.
            var ringMesh = DreamMeshes.Torus("Inflatable Ring", .5f, .165f, 180, 56, 0, 0, 4);
            var ring = Prefab("Giant Inflatable Ring", ringMesh, seamed["Cherry"]);
            {
                // The river bends hard here, so the ring's feet must be placed to stand on the meadow either
                // side of the glass banks, never on them: try poses near the intended one, nearest first.
                const float size = 15.5f;
                GameObject go = null;
                var candidates = new List<(float cost, float s, float yaw, float sink)>();
                for (float ds = -6; ds <= 6; ds += 1)
                    for (float yaw = -30; yaw <= 30; yaw += 5)
                        foreach (float sink in new[] { 1.45f, 1.75f, 2.05f })
                            candidates.Add((Mathf.Abs(ds) + Mathf.Abs(yaw) / 6 + (sink - 1.45f) * 4, 19 + ds, yaw, sink));
                candidates.Sort((a, b) => a.cost.CompareTo(b.cost));
                bool clear = false;
                foreach (var cand in candidates)
                {
                    var p = RiverCourse(cand.s);    // centred on the river, which the ring spans
                    var f = Vector3.ProjectOnPlane(RiverCourse(cand.s + 1) - RiverCourse(cand.s - 1), Vector3.up).normalized;
                    var rot = Quaternion.LookRotation(f, Vector3.up) * Quaternion.Euler(0, cand.yaw, 0) * Quaternion.Euler(90, 0, 0); // ring axis along the route
                    var pos = p + Vector3.up * (size * .5f - size * .165f * cand.sink);
                    if (!go) go = Place(ring, pos, rot, Vector3.one * size, null, group.transform, allowNearStart: true);
                    else go.transform.SetPositionAndRotation(pos, rot);
                    if (!TouchesBanks(go.GetComponent<Collider>(), .35f))
                    {
                        clear = true;
                        Debug.Log($"DREAM_BANKS walk-through ring at {cand.s} m, yaw {cand.yaw}, sink {cand.sink}");
                        break;
                    }
                }
                if (!clear) Debug.LogWarning("DREAM_BANKS no clear pose for the walk-through ring");
                go.name = WalkThroughRing;
                Motion(go, breathe: .006f, breathePeriod: 6.5f);
            }
            // A second ring lying on a hill like a dropped pool float (reference foreground).
            {
                var go = Place(ring, route.Beside(30, -10, 1.6f), Quaternion.Euler(R(-14, -8), R(0, 360), R(6, 12)), Vector3.one * 10, seamed["Tangerine"], group.transform);
                Motion(go, breathe: .008f);
            }

            // Ribbed accordion tube arching over the route.
            var arch = new List<Vector3>();
            for (int i = 0; i <= 8; i++)
            {
                float t = i / 8f;
                float side = Mathf.Lerp(11, -11, t);
                float h = Mathf.Sin(t * Mathf.PI) * 10.5f - 1.6f;
                arch.Add(route.Beside(Mathf.Lerp(31, 35, t), side, h));
            }
            var archGo = Child(group, "Ribbed Arch Violet");
            archGo.transform.position = arch[0];
            archGo.AddComponent<MeshFilter>().sharedMesh = DreamMeshes.Tube("Ribbed Arch", Local(arch, arch[0]), 1.55f, 24, 44, 1.25f, .07f);
            archGo.AddComponent<MeshCollider>().sharedMesh = archGo.GetComponent<MeshFilter>().sharedMesh;
            archGo.AddComponent<MeshRenderer>().sharedMaterial = seamed["Acid"];

            // A pink ribbed tube rising out of the ground in a clean arch and diving back in (reference top-left).
            var curl = new List<Vector3>();
            {
                var basePoint = route.Beside(53, 10.5f);
                var along = (route.Beside(56, 10.5f) - basePoint).normalized;
                var acrossDir = Quaternion.Euler(0, 35, 0) * along;
                for (int i = 0; i <= 12; i++)
                {
                    float a = Mathf.Lerp(-.12f, 1.12f, i / 12f) * Mathf.PI;
                    curl.Add(basePoint + acrossDir * (-Mathf.Cos(a) * 6.5f) + Vector3.up * (Mathf.Sin(a) * 7.5f - .4f));
                }
            }
            var curlGo = Child(group, "Ribbed Curl Pink");
            curlGo.transform.position = curl[0];
            curlGo.AddComponent<MeshFilter>().sharedMesh = DreamMeshes.Tube("Ribbed Curl", Local(curl, curl[0]), 1.3f, 20, 44, 1.15f, .06f);
            curlGo.AddComponent<MeshCollider>().sharedMesh = curlGo.GetComponent<MeshFilter>().sharedMesh;
            curlGo.AddComponent<MeshRenderer>().sharedMaterial = seamed["Pink"];

            // Lime wavy tube lying across a hill (reference centre-right).
            var wave = new List<Vector3>();
            for (int i = 0; i <= 14; i++)
            {
                float t = i / 14f;
                wave.Add(route.Beside(43 + t * 13, -7.5f - t * 2, 1.1f + Mathf.Sin(t * Mathf.PI * 3) * 1.4f + t * .6f));
            }
            var waveGo = Child(group, "Wavy Tube Lime");
            waveGo.transform.position = wave[0];
            waveGo.AddComponent<MeshFilter>().sharedMesh = DreamMeshes.Tube("Wavy Tube", Local(wave, wave[0]), .95f, 14, 36);
            waveGo.AddComponent<MeshCollider>().sharedMesh = waveGo.GetComponent<MeshFilter>().sharedMesh;
            waveGo.AddComponent<MeshRenderer>().sharedMaterial = seamed["Emerald"];

            // Translucent cobalt ring hovering above the route: a future flight gate.
            var gateMesh = DreamMeshes.Torus("Gate Ring", .5f, .2f, 160, 48, 0, 0, 3);
            var gate = Prefab("Floating Cobalt Ring", gateMesh, cobaltGlass, true);
            {
                var p = route.Beside(48, 1.5f, 15);
                var go = Place(gate, p, Quaternion.Euler(70, R(0, 360), 8), Vector3.one * 13, null, group.transform);
                Motion(go, bob: .7f, bobPeriod: 9, sway: 3, swayPeriod: 12);
                var zone = Child(parent, "Reveal: floating gate and stars").AddComponent<RevealZone>();
                zone.transform.position = route.Beside(46, 0, 0);
                zone.innerRadius = 7; zone.outerRadius = 16; zone.lookUpDegrees = 16;
            }
            // A second, higher gate for later flight.
            Place(gate, route.Beside(66, -6, 27), Quaternion.Euler(62, R(0, 360), -12), Vector3.one * 16, null, group.transform);
        }

        // ---------------- ball pits ----------------

        static void BuildBallPits()
        {
            var pits = Child(parent, "Ball Pits");
            var ball = Prefab("Gloss Ball", sphere, gloss["Lemon"]);
            var speck = Prefab("Speckled Ball", sphere, speckled);
            string[] warm = { "Lemon", "Cherry", "Tangerine", "Pink" };
            string[] cool = { "Turquoise", "Cobalt", "Acid", "Deep Purple", "Emerald", "Chrome" };
            // (distance along route, side offset, spread, count, palette)
            var clusters = new (float s, float side, float spread, int count, string[] colours)[]
            {
                (4, 6.8f, 3.5f, 9, warm), (6, -6.5f, 3, 7, cool), (15, 7, 3, 8, cool), (22, -7, 3.5f, 10, warm),
                (27, 6.5f, 3, 6, warm), (37, -6.5f, 3, 8, cool), (45, 7, 3.5f, 9, warm), (52, -6.5f, 3, 7, cool),
                (60, 7, 3, 8, cool), (67, -7, 3.5f, 9, warm), (76, 6.5f, 3, 7, warm), (-22, 9, 3, 6, cool), (-20, -10, 3, 6, warm),
            };
            foreach (var c in clusters)
            {
                var placed = new List<(Vector3 p, float r)>();
                var centre = route.Beside(c.s, c.side);
                for (int n = 0, tries = 0; n < c.count && tries < 200; tries++)
                {
                    float r = Mathf.Lerp(.55f, 2.1f, Mathf.Pow((float)rng.NextDouble(), 1.6f));
                    if (n == 0) r = R(1.8f, 2.4f);
                    var p = centre + new Vector3(R(-c.spread, c.spread), 0, R(-c.spread, c.spread));
                    if (route.DistanceTo(p) < 4.2f + r * .5f) continue; // keep the river clear
                    bool overlap = false;
                    foreach (var q in placed) if (Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(q.p.x, 0, q.p.z)) < (r + q.r) * .8f) { overlap = true; break; }
                    if (overlap) continue;
                    placed.Add((p, r));
                    p.y += r * .92f; // a little squash into the mattress
                    bool speckledBall = rng.NextDouble() < .06;
                    var mat = speckledBall ? null : gloss[c.colours[rng.Next(c.colours.Length)]];
                    Place(speckledBall ? speck : ball, p, Quaternion.Euler(R(0, 360), R(0, 360), R(0, 360)), new Vector3(r * 2, r * 1.94f, r * 2), mat, pits.transform);
                    n++;
                }
            }
            // One big speckled mint ball, half-translucent feel via its dots, as a landmark.
            Place(speck, route.Beside(55, 11, 4.4f), Quaternion.Euler(10, 40, 0), Vector3.one * 9, null, pits.transform);
        }

        // ---------------- stars & sky objects ----------------

        static void BuildSkyObjects()
        {
            var sky = Child(parent, "Floating Stars and Spheres");
            var star = Prefab("Puffy Star", DreamMeshes.PuffyStar("Puffy Star", 6, .95f, 9, .6f, 5), gloss["Tangerine"]);
            var spots = new (float s, float side, float h, float size)[] { (24, 8, 13, 4.5f), (49, -6, 21, 5.5f), (60, 9, 11, 3.8f), (12, -9, 17, 4.2f), (74, -4, 24, 6.5f) };
            foreach (var p in spots)
            {
                var go = Place(star, route.Beside(p.s, p.side, p.h), Quaternion.Euler(R(-25, 25), R(0, 360), R(0, 60)), Vector3.one * p.size, null, sky.transform);
                Motion(go, bob: R(.4f, .9f), bobPeriod: R(6, 10), sway: R(4, 9), swayPeriod: R(8, 13), spin: R(-4, 4));
            }
            var ball = AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}/Gloss Ball.prefab");
            string[] colours = { "Lemon", "Turquoise", "Cherry", "Chrome", "Acid" };
            for (int i = 0; i < 9; i++)
            {
                float s = R(-5, 80), side = R(-14, 14) + (rng.NextDouble() < .5 ? -6 : 6);
                var go = Place(ball, route.Beside(s, side, R(8, 26)), Quaternion.identity, Vector3.one * R(1.2f, 3.4f), gloss[colours[i % colours.Length]], sky.transform);
                Motion(go, bob: R(.3f, .8f), bobPeriod: R(5, 9));
            }
        }

        // ---------------- polish: glass pieces & filling empty floor ----------------

        static void BuildGlassPieces()
        {
            var group = Child(parent, "Glass and Translucent Pieces");
            var glassBall = Prefab("Glass Ball", sphere, glassTeal);
            Material[] tints = { glassTeal, glassAcid, glassLemon, glassOrange, glassRail };
            // Clear glass hooks and loops rising beside the path (reference 01's glass tubes).
            var hooks = new (float s, float side, float height, float span, float turn)[]
            {
                (8, -10, 5, 4.5f, 0), (26, 10.5f, 6.5f, 5.5f, 0), (43, -10.5f, 5.5f, 5, 0), (63, 10, 7, 6, 0), (72, -10, 5, 4.5f, 0),
            };
            int k = 0;
            foreach (var h in hooks)
            {
                var basePoint = route.Beside(h.s, h.side);
                var dir = Quaternion.Euler(0, h.turn, 0) * (route.Beside(h.s + 2, h.side) - basePoint).normalized;
                var pts = new List<Vector3>();
                for (int i = 0; i <= 12; i++)
                {
                    float a = i / 12f * Mathf.PI * 1.25f;
                    pts.Add(basePoint + dir * (-Mathf.Cos(a) * h.span * .5f) + Vector3.up * (Mathf.Sin(a) * h.height - .3f));
                }
                // Keep every part of the hook well clear of the path and the camera behind the elephant.
                bool clear = true;
                foreach (var q in pts) if (route.DistanceTo(q) < 6.5f) { clear = false; break; }
                if (!clear) continue;
                var go = Child(group, $"Glass Hook {++k}");
                go.transform.position = pts[0];
                var mesh = DreamMeshes.Tube($"Glass Hook {k}", Local(pts, pts[0]), .55f, 12, 32);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = k % 2 == 0 ? glassRail : tints[k % 4];
                r.shadowCastingMode = ShadowCastingMode.Off;
                occupied.Add((basePoint, h.span * .5f));
            }
            // Translucent tinted balls tucked into the clusters and floating low.
            for (int i = 0; i < 14; i++)
            {
                float s = R(-2, 80), side = (rng.NextDouble() < .5 ? -1 : 1) * R(5, 11);
                float r = R(.9f, 2.6f);
                bool floating = rng.NextDouble() < .35;
                var p = route.Beside(s, side, floating ? R(4, 10) : r * .95f);
                if (route.DistanceTo(p) < 4.2f + r) continue;
                var go = Place(glassBall, p, Quaternion.identity, Vector3.one * r * 2, tints[i % 4], group.transform);
                if (go && floating) Motion(go, bob: R(.3f, .7f), bobPeriod: R(6, 10));
            }
        }

        /// <summary>
        /// Selective density: scan the region for large open stretches of floor and drop a small
        /// inflatable vignette (cushion + a few balls, sometimes a glass ball) into each, never on the path.
        /// </summary>
        static void FillEmptyFloor()
        {
            var group = Child(parent, "Floor Vignettes");
            var cushion = Prefab("Quilted Cushion", DreamMeshes.QuiltedPillow("Cushion", new Vector3(1, .38f, 1), 7, .05f, 28, .5f, .25f, .7f), checkerBlue);
            var ball = AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}/Gloss Ball.prefab");
            var glassBall = AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}/Glass Ball.prefab");
            string[] colours = { "Lemon", "Cherry", "Turquoise", "Tangerine", "Chrome", "Pink", "Emerald" };
            Material[] tints = { glassTeal, glassAcid, glassLemon, glassOrange };
            int filled = 0;
            for (float s = -8; s <= GummyRegion.Start - 8; s += 4)
            for (int side = -1; side <= 1; side += 2)
            for (float off = 9; off <= 30; off += 7)
            {
                var p = route.Beside(s + R(-1.5f, 1.5f), side * (off + R(-2, 2)));
                p.y = 0;
                if (route.DistanceTo(p) < 7.5f) continue;                                        // path stays readable
                if (new Vector2(p.x - worldCentre.x, p.z - worldCentre.z).magnitude < StartClearRadius + 5) continue;
                bool empty = true;
                foreach (var o in occupied) if (Vector3.Distance(new Vector3(o.p.x, 0, o.p.z), p) < o.r + 5.5f) { empty = false; break; }
                if (!empty) continue;
                var mats = rng.NextDouble() < .5 ? checkerBlue : checkerGreen;
                float cs = R(5, 8);
                Place(cushion, p + Vector3.down * .2f, Yaw(R(0, 360)), new Vector3(cs, cs, cs), mats, group.transform);
                int balls = rng.Next(2, 5);
                for (int b = 0; b < balls; b++)
                {
                    float r = R(.6f, 1.6f);
                    var q = p + Quaternion.Euler(0, R(0, 360), 0) * Vector3.forward * (cs * .5f + r * .6f);
                    if (route.DistanceTo(q) < 5f) continue;
                    bool glassy = rng.NextDouble() < .3;
                    Place(glassy ? glassBall : ball, q + Vector3.up * r * .92f, Quaternion.Euler(R(0, 360), R(0, 360), 0), Vector3.one * r * 2,
                        glassy ? tints[rng.Next(tints.Length)] : gloss[colours[rng.Next(colours.Length)]], group.transform);
                }
                filled++;
            }
            Debug.Log($"DREAM_BUILD floor vignettes added: {filled}");
        }

        static void BuildBubbles(Vector3 start)
        {
            var field = Child(parent, "Bubble Field");
            field.transform.position = route.Evaluate(36, out _) + Vector3.up * 0;
            var bf = field.AddComponent<BubbleField>();
            bf.size = new Vector3(70, 30, 70);
            bf.minHeight = 1.5f;
            var prefab = Prefab("Soap Bubble", bubbleMesh, bubble, false, false);
            for (int i = 0; i < 40; i++)
            {
                float r = Mathf.Lerp(1f, 6f, Mathf.Pow((float)rng.NextDouble(), 1.8f));
                var local = new Vector3(R(-35, 35), R(2.5f, 28), R(-35, 35));
                Place(prefab, field.transform.position + local, Quaternion.identity, Vector3.one * r, null, field.transform);
            }
            // A few big bubbles drifting right beside the path, where players see them up close.
            for (int i = 0; i < 12; i++)
            {
                var p = route.Beside(R(0, 78), (rng.NextDouble() < .5 ? -1 : 1) * R(3.5f, 8), R(2.5f, 8));
                Place(prefab, p, Quaternion.identity, Vector3.one * R(1.6f, 4.2f), null, field.transform);
            }
        }

        static void Motion(GameObject go, float bob = 0, float bobPeriod = 7, float sway = 0, float swayPeriod = 9, float breathe = 0, float breathePeriod = 5, float spin = 0)
        {
            if (!go) return;
            var m = go.AddComponent<DreamMotion>();
            m.bobAmplitude = bob; m.bobPeriod = bobPeriod;
            m.swayDegrees = sway; m.swayPeriod = swayPeriod;
            m.breathe = breathe; m.breathePeriod = breathePeriod;
            m.spinDegreesPerSecond = spin;
            m.phase = R(0, 100);
        }

        // ---------------- review viewpoints ----------------

        public static void AddViewpoints(GameObject views, DreamRoute route, Vector3 start)
        {
            void Cine(string name, Vector3 from, Vector3 to, float fov)
            {
                var v = Child(views, name).AddComponent<DreamViewpoint>();
                v.kind = DreamViewpoint.Kind.Cinematic;
                v.transform.position = from;
                v.transform.rotation = Quaternion.LookRotation(to - from, Vector3.up);
                v.fieldOfView = fov;
            }
            void Play(string name, float s, float heading = 0, float lookUp = 0)
            {
                var v = Child(views, name).AddComponent<DreamViewpoint>();
                v.kind = DreamViewpoint.Kind.Gameplay;
                v.routeDistance = s; v.headingOffset = heading; v.lookUp = lookUp;
            }
            Cine("C1 Establishing", route.Beside(12, -17, 8.5f), route.Beside(30, 5, 3), 54);
            Cine("C2 Through the ring", route.Beside(7, .8f, 2.3f), route.Beside(26, 0, 5.5f), 48);
            Cine("C3 Ball pit, low", route.Beside(41, -2.5f, 1.1f), route.Beside(49, 9, 3.5f), 46);
            Cine("C4 Looking up at the gate", route.Beside(44, 1, 1.4f), route.Beside(49, 1, 17), 62);
            Cine("C5 From above (future flight)", route.Beside(10, -30, 34), route.Beside(36, 2, 0), 55);
            Play("G1 Start", 3);
            Play("G2 Approaching the ring", 13);
            Play("G3 Under the arch", 32);
            Play("G4 Gate reveal", 46, 0, .9f);
            Play("G5 Toward the meadow", 64);
        }
    }
}
