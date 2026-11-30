using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static WhenElephantsFly.EditorTools.DreamWorldBuilder;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Region 02, the gummy meadow (reference 02): translucent sugar-coated gummy bears with minimal faces,
    /// sugar rosettes and droplets around a calm reflective pool that the glass river flows into,
    /// under a realistic cloudy sky. Lighter, quieter and more open than the inflatables.
    /// Placed by distance along the route (about 72-122 m); the first metres mix with region 01.
    /// </summary>
    public static class GummyRegion
    {
        const string Mats = Root + "/Materials/Gummy Meadow";
        const string Prefabs = Root + "/Prefabs/Gummy Meadow";
        public const float Start = 72, End = 124;
        // The lagoon is centred outward of the path so water runs to the horizon (reference 02).
        public const float PoolOffset = -40, PoolWidth = 112;  // half-width stays below the curve radius (no folding)

        static System.Random rng;
        static DreamRoute route;
        static GameObject parent;
        static Vector3 worldCentre;
        static readonly List<(Vector3 p, float r)> occupied = new List<(Vector3, float)>();
        static Dictionary<string, Material> gummy, sugar;
        static Material eyes, water, droplet;

        static readonly Dictionary<string, (Color edge, Color deep)> GummyColours = new Dictionary<string, (Color, Color)>
        {
            // Rich, translucent candy colours (edge = where light passes through, deep = the thick core).
            ["Cobalt"] = (new Color(.30f, .55f, 1f), new Color(.02f, .10f, .62f)),
            ["Cherry"] = (new Color(1f, .30f, .26f), new Color(.62f, .01f, .05f)),
            ["Emerald"] = (new Color(.35f, .95f, .45f), new Color(.01f, .40f, .14f)),
            ["Orange"] = (new Color(1f, .62f, .18f), new Color(.86f, .22f, .01f)),
            ["Amber"] = (new Color(1f, .78f, .32f), new Color(.72f, .36f, .02f)),
            ["Lemon"] = (new Color(1f, .96f, .40f), new Color(.92f, .68f, .02f)),
            ["Purple"] = (new Color(.70f, .40f, 1f), new Color(.24f, .03f, .52f)),
            ["Pink"] = (new Color(1f, .55f, .72f), new Color(.86f, .12f, .40f)),   // one accent cluster only
        };
        static readonly Dictionary<string, (Color edge, Color deep)> SugarColours = new Dictionary<string, (Color, Color)>
        {
            ["Tangerine"] = (new Color(1f, .74f, .40f), new Color(.96f, .40f, .06f)),
            ["Cherry"] = (new Color(1f, .50f, .46f), new Color(.80f, .06f, .12f)),
            ["Lemon"] = (new Color(1f, .97f, .62f), new Color(.98f, .82f, .12f)),
            ["Emerald"] = (new Color(.70f, 1f, .70f), new Color(.12f, .62f, .30f)),
            ["Turquoise"] = (new Color(.66f, 1f, .98f), new Color(.04f, .66f, .70f)),
        };

        public static void Build(GameObject region, DreamRoute theRoute, Vector3 start)
        {
            rng = new System.Random(20261126);
            route = theRoute;
            parent = region;
            worldCentre = start;
            occupied.Clear();
            Directory.CreateDirectory(Mats);
            Directory.CreateDirectory(Prefabs);
            MakeMaterials();

            var zone = Child(region, "Lighting Zone (bright midday, cloudy sky)").AddComponent<LightingZone>();
            zone.transform.position = route.Evaluate(98, out _);
            zone.innerRadius = 22;
            zone.outerRadius = 46;
            zone.look = MeadowLook();

            BuildPool();
            var bears = BearPrefabs();
            var rosettes = RosettePrefabs();
            BuildBears(bears);
            BuildRosettes(rosettes);
            BuildDroplets();
            BuildTransition(bears, rosettes);
            BuildReflections();

            var reveal = Child(region, "Reveal: clouds over the meadow").AddComponent<RevealZone>();
            reveal.transform.position = route.Beside(101, 0);
            reveal.innerRadius = 6; reveal.outerRadius = 14; reveal.lookUpDegrees = 9;
        }

        public static DreamLook MeadowLook() => new DreamLook
        {
            sunAngles = new Vector2(36, 150),
            sunColor = new Color(1f, .96f, .88f),
            sunIntensity = 2.3f,
            shadowStrength = .5f,
            ambientSky = new Color(.80f, .90f, 1.18f),
            ambientEquator = new Color(.92f, .94f, .98f),   // neutral: the candy colours, not a lilac haze
            ambientGround = new Color(.52f, .62f, .78f),
            skyTop = new Color(.10f, .38f, .90f),   // a real summer sky: deep blue overhead, white haze low
            skyHorizon = new Color(.78f, .88f, .98f),
            skyBottom = new Color(.55f, .70f, .95f),
            skyGlow = new Color(1f, .95f, .85f),
            skyGlowStrength = .4f,
            fogColor = new Color(.74f, .84f, .98f),
            fogDensity = .005f,   // bright haze over the water, like reference 02
            exposure = .2f,
            saturation = 16,
            contrast = 14,
            colorFilter = Color.white,
            reflectionIntensity = 1.1f,
            cloudBlend = 1f,
            cloudExposure = .9f,
        };

        // ---------------- materials ----------------

        static void MakeMaterials()
        {
            var shader = Shader.Find("WhenElephantsFly/Gummy");
            gummy = new Dictionary<string, Material>();
            foreach (var kv in GummyColours)
            {
                var m = Material($"{Mats}/Gummy {kv.Key}.mat", shader);
                m.SetColor("_BaseColor", kv.Value.edge);
                m.SetColor("_DeepColor", kv.Value.deep);
                // Thick, glossy, almost edible gel (not sugar-coated plastic): strong light transmission,
                // a deep core, a wet highlight, and only faint surface imperfections.
                m.SetFloat("_Transmission", 2.6f);
                m.SetFloat("_TransmissionPower", 3);
                m.SetFloat("_Glow", .38f);
                m.SetFloat("_ThicknessPower", 1.7f);
                m.SetFloat("_Wrap", .7f);
                m.SetFloat("_Smoothness", .9f);
                m.SetFloat("_Reflection", 1.1f);
                m.SetFloat("_SugarScale", 140);
                m.SetFloat("_SugarBump", .07f);
                m.SetFloat("_Sparkle", .4f);
                gummy[kv.Key] = m;
            }
            sugar = new Dictionary<string, Material>();
            foreach (var kv in SugarColours)
            {
                var m = Material($"{Mats}/Sugar Rosette {kv.Key}.mat", shader);
                m.SetColor("_BaseColor", kv.Value.edge);
                m.SetColor("_DeepColor", kv.Value.deep);
                m.SetFloat("_Transmission", .9f);
                m.SetFloat("_Glow", .12f);
                m.SetFloat("_Smoothness", .45f);
                m.SetFloat("_SugarScale", 110);
                m.SetFloat("_SugarBump", .35f);
                m.SetFloat("_Wrap", .75f);
                m.SetFloat("_Sparkle", 3.2f);
                m.SetFloat("_SparkleDensity", .94f);
                sugar[kv.Key] = m;
            }
            eyes = Material($"{Mats}/Gummy Face.mat", Shader.Find("Universal Render Pipeline/Lit"));
            eyes.SetColor("_BaseColor", new Color(.10f, .04f, .05f));
            eyes.SetFloat("_Smoothness", .85f);

            water = Material($"{Mats}/Meadow Water.mat", Shader.Find("WhenElephantsFly/Dream Water"));
            water.SetColor("_ShallowColor", new Color(.55f, .78f, .98f));
            water.SetColor("_DeepColor", new Color(.22f, .48f, .92f));
            water.SetFloat("_Opacity", .45f);       // a clear tint: the reflections live below the surface
            water.SetFloat("_Reflection", .3f);
            water.SetFloat("_FresnelPower", 4f);
            water.SetFloat("_Refraction", .035f);   // ripples wobble the reflections   // more mirror at grazing angles, like the reference's still water
            water.SetFloat("_WaveScale", .45f);
            water.SetFloat("_WaveStrength", .06f);
            water.SetFloat("_WaveSpeed", .18f);

            droplet = Material($"{Mats}/Water Droplet.mat", Shader.Find("WhenElephantsFly/Iridescent Glass"));
            droplet.SetColor("_Tint", new Color(.9f, .95f, 1f, .06f));
            droplet.SetFloat("_RimOpacity", .8f);
            droplet.SetFloat("_Iridescence", .12f);
            droplet.SetFloat("_Reflection", 1.3f);
            droplet.SetFloat("_Refraction", .06f);
            droplet.SetFloat("_Highlight", 5);
            AssetDatabase.SaveAssets();
        }

        // ---------------- prefabs ----------------

        static GameObject SavePrefab(GameObject go, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Prefabs}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        static Mesh SaveMesh(Mesh m, string name)
        {
            m.name = name;
            var path = $"{DreamMeshes.Folder}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) return DreamMeshes.StoreInPlace(m, existing);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static List<GameObject> BearPrefabs()
        {
            // Minimal face (two dot eyes and a tiny smile), built once and shared by every bear.
            var face = SaveMesh(DreamSdf.Mesh(p =>
            {
                p.z /= .72f;
                float d = DreamSdf.Sphere(p, new Vector3(-.07f, .80f, .19f), .022f);
                d = Mathf.Min(d, DreamSdf.Sphere(p, new Vector3(.07f, .80f, .19f), .022f));
                d = Mathf.Min(d, DreamSdf.Capsule(p, new Vector3(-.032f, .705f, .203f), new Vector3(0, .69f, .208f), .008f));
                d = Mathf.Min(d, DreamSdf.Capsule(p, new Vector3(0, .69f, .208f), new Vector3(.032f, .705f, .203f), .008f));
                return d * .72f;
            }, new Bounds(new Vector3(0, .75f, .15f), new Vector3(.2f, .16f, .08f)), .0035f), "Gummy Face");

            var list = new List<GameObject>();
            float[] poses = { 0, .9f, -.7f };
            for (int i = 0; i < poses.Length; i++)
            {
                float pose = poses[i];
                var mesh = SaveMesh(DreamSdf.Mesh(p => DreamSdf.GummyBear(p, pose), new Bounds(new Vector3(0, .52f, 0), new Vector3(.9f, 1.08f, .5f)), .011f), $"Gummy Bear {i + 1}");
                var go = new GameObject($"Gummy Bear {i + 1}");
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = gummy["Cherry"];
                go.AddComponent<MeshCollider>().sharedMesh = mesh; // camera avoidance and future flight
                var f = new GameObject("Face");
                f.transform.SetParent(go.transform, false);
                f.AddComponent<MeshFilter>().sharedMesh = face;
                var fr = f.AddComponent<MeshRenderer>();
                fr.sharedMaterial = eyes;
                fr.shadowCastingMode = ShadowCastingMode.Off;
                list.Add(SavePrefab(go, $"Gummy Bear {i + 1}"));
            }
            return list;
        }

        static List<GameObject> RosettePrefabs()
        {
            var list = new List<GameObject>();
            int[] petals = { 5, 6, 7 };
            for (int i = 0; i < petals.Length; i++)
            {
                int seed = 40 + i, count = petals[i];
                var mesh = SaveMesh(DreamSdf.Mesh(p => DreamSdf.Rosette(p, count, seed), new Bounds(new Vector3(0, .32f, 0), new Vector3(1.25f, .7f, 1.25f)), .014f), $"Sugar Rosette {i + 1}");
                var go = new GameObject($"Sugar Rosette {i + 1}");
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = sugar["Tangerine"];
                list.Add(SavePrefab(go, $"Sugar Rosette {i + 1}"));
            }
            return list;
        }

        // ---------------- placement ----------------

        static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        static GameObject Place(GameObject prefab, Vector3 position, Quaternion rotation, float scale, Material material, Transform under)
        {
            var flat = new Vector2(position.x - worldCentre.x, position.z - worldCentre.z).magnitude;
            if (position.y < 7 && flat - scale * .5f < 11) return null;            // keep the start area open
            if (position.y < 5 && route.DistanceTo(position) < 4.6f + scale * .25f) return null; // keep the path readable
            foreach (var o in occupied) if (Vector3.Distance(o.p, position) < (o.r + scale * .35f) * .8f) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, under);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = Vector3.one * scale;
            if (material) go.GetComponent<MeshRenderer>().sharedMaterial = material;
            occupied.Add((position, scale * .35f));
            return go;
        }

        /// <summary>Faces the route (where players and the camera are), with a natural variation.</summary>
        static Quaternion FaceRoute(Vector3 position, float s, float jitter)
        {
            var target = route.Evaluate(s - 6, out _);
            var to = target - position; to.y = 0;
            return Quaternion.LookRotation(to.sqrMagnitude > .01f ? to : Vector3.forward, Vector3.up) * Quaternion.Euler(R(-4, 4), R(-jitter, jitter), R(-6, 6));
        }

        static void BuildPool()
        {
            var pts = new List<Vector3>();
            for (float s = Start - 4; s <= End + 4; s += 2.5f) pts.Add(route.Beside(s, PoolOffset, .06f));
            var go = Child(parent, "Reflective Pool");
            go.transform.position = pts[0];
            var local = new List<Vector3>(); foreach (var p in pts) local.Add(p - pts[0]);
            float width = PoolWidth;
            go.AddComponent<MeshFilter>().sharedMesh = DreamMeshes.Ribbon("Meadow Pool", local, width, 0, 24, 8);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = water;
            r.shadowCastingMode = ShadowCastingMode.Off;
            // Sky mirror far below the water (the floor is cut away there): with the mirrored candies
            // it makes the lagoon a true mirror, wobbling through the ripples (reference 02).
            var bed = Child(parent, "Sky Mirror (under the lagoon)");
            bed.transform.position = pts[0] + Vector3.down * 24f;
            bed.AddComponent<MeshFilter>().sharedMesh = DreamMeshes.Ribbon("Meadow Sky Mirror", local, width * 1.1f, 0, 24, 8);
            var bedRenderer = bed.AddComponent<MeshRenderer>();
            var mirror = Material($"{Mats}/Lagoon Sky Mirror.mat", Shader.Find("WhenElephantsFly/Sky Mirror"));
            mirror.SetFloat("_WaterLevel", pts[0].y);
            mirror.SetColor("_Tint", new Color(.80f, .90f, 1f));
            mirror.SetFloat("_Exposure", .95f);
            bedRenderer.sharedMaterial = mirror;
            bedRenderer.shadowCastingMode = ShadowCastingMode.Off;
            bedRenderer.receiveShadows = false;
            float len = (End - Start + 8) / width;
            water.SetVector("_FadeRange", new Vector4(0, len, .22f, 0));
            water.SetFloat("_EdgeFade", .07f);
        }

        /// <summary>
        /// Colour by neighbourhood: bears form clusters of one or two related colours (a cobalt family, a cherry
        /// family…) instead of a uniform random mix; one bear in four keeps its own random colour for life.
        /// </summary>
        static string ClusterColour(Vector3 p, int pick, string[] colours)
        {
            if (pick % 4 == 0) return colours[pick];
            int cx = Mathf.FloorToInt(p.x / 14), cz = Mathf.FloorToInt(p.z / 14);
            int h = Mathf.Abs(cx * 73856093 ^ cz * 19349663);
            int family = h % colours.Length;
            return colours[(family + (pick % 3 == 0 ? 1 : 0)) % colours.Length];
        }

        static void BuildBears(List<GameObject> bears)
        {
            var group = Child(parent, "Gummy Bears");
            string[] colours = { "Cobalt", "Cherry", "Emerald", "Orange", "Amber", "Lemon", "Purple" };
            // Hero bears: large and spaced so each reads against the sky (reference 02's silhouettes).
            var heroes = new (float s, float side, float size, string colour, float lift)[]
            {
                (84, 10, 7.5f, "Orange", 0), (92, -11, 9f, "Cobalt", 0), (99, 13, 6.5f, "Lemon", 3.5f),
                (107, -9.5f, 5.5f, "Emerald", 0), (114, 11, 8f, "Purple", 0), (120, -12, 7f, "Cherry", 2.5f),
            };
            int i = 0;
            foreach (var h in heroes)
            {
                var p = route.Beside(h.s, h.side, h.lift);
                var go = Place(bears[i % bears.Count], p, FaceRoute(p, h.s, 25), h.size, gummy[h.colour], group.transform);
                if (go && h.lift > 0) Motion(go, bob: .5f, bobPeriod: R(7, 10), sway: 3, swayPeriod: R(9, 13));
                else if (go) Motion(go, bounce: .25f, bouncePeriod: R(2.6f, 3.6f));
                i++;
            }
            // Supporting cast: mid-sized and small bears in loose groups along both banks.
            for (int n = 0; n < 30; n++)
            {
                float s = R(Start + 4, End);
                float size = Mathf.Lerp(1.6f, 4.6f, Mathf.Pow((float)rng.NextDouble(), 1.4f));
                float side = (rng.NextDouble() < .5 ? -1 : 1) * R(size > 3 ? 8.5f : 6, 20);   // big bears never crowd the camera
                bool floating = rng.NextDouble() < .15;
                var p = route.Beside(s, side, floating ? R(2.5f, 7) : 0);
                // Same random draws in the same order as before (shape, facing, colour): every bear keeps its
                // shape, place, size and orientation; only the colour choice changes.
                var bear = bears[rng.Next(bears.Count)];
                var facing = FaceRoute(p, s, 40);
                int pick = rng.Next(colours.Length);
                var go = Place(bear, p, facing, size, gummy[ClusterColour(p, pick, colours)], group.transform);
                if (!go) continue;
                if (floating) Motion(go, bob: R(.3f, .6f), bobPeriod: R(6, 9), sway: 4);
                else if (rng.NextDouble() < .4) Motion(go, bounce: R(.12f, .25f) * size * .1f, bouncePeriod: R(2.2f, 3.4f));
            }
        }

        static void BuildRosettes(List<GameObject> rosettes)
        {
            var group = Child(parent, "Sugar Rosettes");
            string[] colours = { "Tangerine", "Cherry", "Lemon", "Emerald", "Turquoise" };
            // Dense clusters along the banks, like the foreground candy flowers in reference 02.
            for (float s = Start; s <= End; s += R(3, 5))
            for (int side = -1; side <= 1; side += 2)
            {
                int count = rng.Next(1, 4);
                for (int c = 0; c < count; c++)
                {
                    var p = route.Beside(s + R(-1.5f, 1.5f), side * R(5.2f, 12), -.05f);
                    float size = R(1.6f, 4.2f);
                    Place(rosettes[rng.Next(rosettes.Count)], p, Quaternion.Euler(R(-6, 6), R(0, 360), R(-6, 6)), size, sugar[colours[rng.Next(colours.Length)]], group.transform);
                }
            }
        }

        static void BuildDroplets()
        {
            var group = Child(parent, "Water Droplets");
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{DreamMeshes.Folder}/Sphere Bubble.asset");
            for (int n = 0; n < 70; n++)
            {
                float s = R(Start, End), side = (rng.NextDouble() < .5 ? -1 : 1) * R(3.2f, 10);
                float r = Mathf.Lerp(.06f, .32f, Mathf.Pow((float)rng.NextDouble(), 2));
                var p = route.Beside(s, side, .06f + r * .55f);
                var go = new GameObject("Droplet");
                go.transform.SetParent(group.transform, false);
                go.transform.SetPositionAndRotation(p, Quaternion.identity);
                go.transform.localScale = new Vector3(r * 2, r * 1.3f, r * 2); // flattened by surface tension
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = droplet;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>Organic hand-over: candy appears among the last inflatables, and inflatables stray into the meadow.</summary>
        static void BuildTransition(List<GameObject> bears, List<GameObject> rosettes)
        {
            var group = Child(parent, "Transition (inflatables to meadow)");
            string[] colours = { "Cherry", "Lemon", "Cobalt" };
            for (int n = 0; n < 6; n++)
            {
                float s = R(58, 74), side = (rng.NextDouble() < .5 ? -1 : 1) * R(8, 14);
                var p = route.Beside(s, side);
                var go = Place(bears[rng.Next(bears.Count)], p, FaceRoute(p, s, 40), R(1.4f, 2.6f), gummy[colours[n % 3]], group.transform);
                if (go) Motion(go, bounce: .05f, bouncePeriod: R(2.4f, 3.2f));
            }
            for (int n = 0; n < 8; n++)
            {
                float s = R(60, 76), side = (rng.NextDouble() < .5 ? -1 : 1) * R(6, 12);
                Place(rosettes[rng.Next(rosettes.Count)], route.Beside(s, side, -.05f), Quaternion.Euler(0, R(0, 360), 0), R(1.2f, 2.4f), sugar["Cherry"], group.transform);
            }
            var ball = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Inflatables/Gloss Ball.prefab");
            var mats = new[] { "Cherry", "Lemon", "Turquoise", "Acid" };
            for (int n = 0; n < 7; n++)
            {
                float s = R(80, 96), side = (rng.NextDouble() < .5 ? -1 : 1) * R(7, 16);
                float r = R(.6f, 1.5f);
                var go = Place(ball, route.Beside(s, side, r * .95f), Quaternion.identity, r * 2, AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/Inflatables/Gloss {mats[n % mats.Length]}.mat"), group.transform);
            }
        }

        /// <summary>Mirrored copies of the candies standing over the lagoon (seen through the water as reflections).</summary>
        static void BuildReflections()
        {
            var group = Child(parent, "Reflections (mirrored, under the water)");
            var pool = new List<Vector3>();
            for (float s = Start - 4; s <= End + 4; s += 2) pool.Add(route.Beside(s, PoolOffset));
            float half = PoolWidth * .5f - 11, level = route.Evaluate(Start, out _).y + .06f;
            bool OverLagoon(Vector3 p)
            {
                for (int i = 1; i < pool.Count; i++)
                {
                    var a = new Vector2(pool[i - 1].x, pool[i - 1].z); var b = new Vector2(pool[i].x, pool[i].z);
                    var ab = b - a; var q = new Vector2(p.x, p.z);
                    float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                    if (Vector2.Distance(q, a + ab * t) < half) return true;
                }
                return false;
            }
            var block = new MaterialPropertyBlock();
            block.SetFloat("_Mirrored", 1);
            int count = 0;
            foreach (Transform source in parent.GetComponentsInChildren<Transform>())
            {
                var src = source.gameObject;
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(src)) continue;
                var prefabAsset = PrefabUtility.GetCorrespondingObjectFromSource(src);
                if (!prefabAsset || !(prefabAsset.name.StartsWith("Gummy Bear") || prefabAsset.name.StartsWith("Sugar Rosette"))) continue;
                if (!OverLagoon(source.position)) continue;
                var copy = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset, group.transform);
                var r = source.rotation;
                copy.transform.SetPositionAndRotation(new Vector3(source.position.x, 2 * level - source.position.y, source.position.z), new Quaternion(-r.x, r.y, -r.z, r.w));
                var sc = source.lossyScale;
                copy.transform.localScale = new Vector3(sc.x, -sc.y, sc.z);
                var mainRenderer = src.GetComponent<MeshRenderer>();
                foreach (var cr in copy.GetComponentsInChildren<MeshRenderer>())
                {
                    if (cr.gameObject == copy && mainRenderer) cr.sharedMaterial = mainRenderer.sharedMaterial;
                    cr.shadowCastingMode = ShadowCastingMode.Off;
                    cr.receiveShadows = false;
                    if (cr.sharedMaterial && cr.sharedMaterial.HasProperty("_Mirrored")) cr.SetPropertyBlock(block);
                }
                foreach (var c in copy.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                var motion = src.GetComponent<DreamMotion>();
                if (motion)
                {
                    var m = copy.AddComponent<DreamMotion>();
                    EditorUtility.CopySerialized(motion, m);
                    m.mirrored = true;
                }
                count++;
            }
            Debug.Log("DREAM_BUILD lagoon reflections: " + count);
        }

        static void Motion(GameObject go, float bob = 0, float bobPeriod = 7, float sway = 0, float swayPeriod = 9, float bounce = 0, float bouncePeriod = 3)
        {
            if (!go) return;
            var m = go.AddComponent<DreamMotion>();
            m.bobAmplitude = bob; m.bobPeriod = bobPeriod;
            m.swayDegrees = sway; m.swayPeriod = swayPeriod;
            m.bounceHeight = bounce; m.bouncePeriod = bouncePeriod;
            m.phase = R(0, 100);
        }

        public static void AddViewpoints(GameObject views, DreamRoute route)
        {
            void Cine(string name, Vector3 from, Vector3 to, float fov)
            {
                var v = Child(views, name).AddComponent<DreamViewpoint>();
                v.kind = DreamViewpoint.Kind.Cinematic;
                v.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
                v.fieldOfView = fov;
            }
            void Play(string name, float s, float lookUp = 0)
            {
                var v = Child(views, name).AddComponent<DreamViewpoint>();
                v.kind = DreamViewpoint.Kind.Gameplay; v.routeDistance = s; v.lookUp = lookUp;
            }
            Play("G6 Entering the meadow", 80);
            Play("G7 Among the bears", 95);
            Play("G8 Clouds over the meadow", 101, .8f);
            Play("G9 Leaving the meadow", 114);
            Cine("C6 Water level", route.Beside(93, 2.5f, .55f), route.Beside(101, -3, 4.5f), 50);
            Cine("C7 Inflatables meet the meadow", route.Beside(62, -4, 7), route.Beside(92, 0, 2), 52);
            Cine("C8 Bear close-up", route.Beside(95, -2, 3), route.Beside(92, -11, 5), 42);
        }
    }
}
