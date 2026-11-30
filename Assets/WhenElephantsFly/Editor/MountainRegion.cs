using System.Collections.Generic;
using System.IO;
using System.Linq;
using DigiPhant;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static WhenElephantsFly.EditorTools.DreamWorldBuilder;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Region 05, the powdered-sugar mountain (reference 06): a volcanic peak rising from the sea beyond the
    /// golden ring, its summit white with sugar sifted by two enormous hands holding a kitchen sieve high above.
    /// On the shore the sugar falls like snow; the source is revealed by looking up (and, later, by flying).
    /// Hands are sculpted procedurally (signed distance fields) because free photoreal hand models need a login.
    /// </summary>
    public static class MountainRegion
    {
        const string Mats = Root + "/Materials/Sugar Mountain";
        const string Tex = Root + "/ThirdParty/PolyHaven/Textures";
        public const float PeakHeight = 240, BaseRadius = 330, Distance = 430, HandScale = 112, SieveLift = 125;

        static GameObject parent;

        public static (Vector3 centre, Vector3 peak, Vector3 toMountain) Layout(DreamRoute route)
        {
            var end = route.Evaluate(route.Length, out var f);
            f.y = 0; f.Normalize();
            var centre = end + f * Distance; centre.y = OceanRegion.SeaLevel - 6;
            var peak = centre + Vector3.up * (PeakHeight + 6) + f * 12;
            return (centre, peak, f);
        }

        public static void Build(GameObject region, DreamRoute route, Transform travel, Camera cam, DreamCameraRig rig)
        {
            parent = region;
            Directory.CreateDirectory(Mats);
            var (centre, peak, toMountain) = Layout(route);

            BuildMountain(centre);
            BuildClouds(centre, toMountain);
            BuildCloudSea(centre, route);
            var sieveCentre = peak + Vector3.up * SieveLift;
            BuildHandsAndSieve(sieveCentre, peak, toMountain);
            BuildSnowfall(route, travel, cam);

            // High above, the light turns crisp and clear like reference 06 (for flight and stills).
            var high = Child(region, "Lighting Zone (clear high altitude)").AddComponent<LightingZone>();
            high.transform.position = peak + Vector3.up * 90;
            high.innerRadius = 1000; high.outerRadius = 1500;   // the whole sky round the mountain, at altitude
            high.height = 130; high.heightFalloff = 70;
            high.look = HighLook(Mathf.Atan2(toMountain.x, toMountain.z) * Mathf.Rad2Deg);

            // At the end of the path the camera eases up to reveal the hands.
            var reveal = Child(region, "Reveal: the hands above the mountain").AddComponent<RevealZone>();
            reveal.transform.position = route.Evaluate(route.Length - 4, out _);
            reveal.innerRadius = 7; reveal.outerRadius = 18; reveal.lookUpDegrees = 26;
            rig.maxRevealPitch = Mathf.Max(rig.maxRevealPitch, 26);
        }

        public static DreamLook HighLook(float yaw) => new DreamLook
        {
            sunAngles = new Vector2(48, yaw + 130),
            sunColor = new Color(1f, .98f, .95f), sunIntensity = 2.6f, shadowStrength = .85f,   // crisp, hard high-altitude light
            ambientSky = new Color(.56f, .72f, 1.08f), ambientEquator = new Color(.74f, .82f, .94f), ambientGround = new Color(.42f, .44f, .50f),   // icy blue shadows, mountain grey
            skyTop = new Color(.12f, .36f, .86f), skyHorizon = new Color(.66f, .80f, .96f), skyBottom = new Color(.86f, .88f, .92f),
            skyGlow = new Color(1f, .97f, .9f), skyGlowStrength = .3f,
            fogColor = new Color(.82f, .88f, .96f), fogDensity = .0006f,
            exposure = .1f, saturation = 2, contrast = 18, colorFilter = Color.white, reflectionIntensity = 1f,
            cloudBlend = .25f, cloudExposure = .9f,
        };

        // ---------------- mountain ----------------

        static void BuildMountain(Vector3 centre)
        {
            const int rings = 120, segs = 260;
            var rng = new System.Random(31);
            var ridges = Enumerable.Range(0, 9).Select(_ => ((float)rng.NextDouble() * Mathf.PI * 2, 4 + rng.Next(6), (float)rng.NextDouble())).ToList();
            float Height(float r, float a)
            {
                float t = Mathf.Clamp01(r / BaseRadius);
                float cone = Mathf.Pow(1 - t, 1.55f) * PeakHeight;
                float crater = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.0f, .06f, t)) * .97f + .03f;   // slightly flattened, broken summit
                float ridge = 0;
                foreach (var g in ridges) ridge += Mathf.Pow(1 - Mathf.Abs(Mathf.Sin(a * g.Item2 + g.Item1 + t * 3)), 2) * (.5f + g.Item3);
                ridge = ridge / ridges.Count * 13 * Mathf.Sin(Mathf.Clamp01(t * 2.4f) * Mathf.PI);
                float gullies = Mathf.Sin(a * 37 + t * 9) * 3.5f * t * (1 - t);
                return cone * crater + ridge + gullies;
            }
            var v = new List<Vector3> { new Vector3(0, Height(0, 0), 0) };
            var t2 = new List<int>();
            for (int r = 1; r <= rings; r++)
            for (int s = 0; s < segs; s++)
            {
                float rr = BaseRadius * Mathf.Pow(r / (float)rings, 1.25f);
                float a = s / (float)segs * Mathf.PI * 2;
                v.Add(new Vector3(Mathf.Sin(a) * rr, Height(rr, a), Mathf.Cos(a) * rr));
            }
            for (int s = 0; s < segs; s++) t2.AddRange(new[] { 0, 1 + s, 1 + (s + 1) % segs });
            for (int r = 1; r < rings; r++)
            for (int s = 0; s < segs; s++)
            {
                int a = 1 + (r - 1) * segs + s, b = 1 + (r - 1) * segs + (s + 1) % segs, c = 1 + r * segs + s, d = 1 + r * segs + (s + 1) % segs;
                t2.AddRange(new[] { a, c, b, b, c, d });
            }
            var m = new Mesh { name = "Sugar Mountain", indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetTriangles(t2, 0); m.RecalculateNormals();
            if (m.normals[0].y < 0) { for (int i = 0; i < t2.Count; i += 3) { int tmp = t2[i + 1]; t2[i + 1] = t2[i + 2]; t2[i + 2] = tmp; } m.SetTriangles(t2, 0); m.RecalculateNormals(); }
            m.RecalculateBounds();
            Save(m);
            var mat = Material($"{Mats}/Sugar Mountain.mat", Shader.Find("WhenElephantsFly/Sugar Mountain"));
            mat.SetTexture("_RockMap", Tx("dark_rock_02_diff_1k.jpg", false));
            mat.SetTexture("_RockNormal", Tx("dark_rock_02_nor_gl_1k.jpg", true));
            mat.SetFloat("_SnowLine", centre.y + PeakHeight * .56f);
            var go = Child(parent, "Sugar Mountain");
            go.transform.position = centre;
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;   // far beyond the shadow distance anyway
        }

        static Texture2D Tx(string name, bool normal)
        {
            string path = $"{Tex}/{name}";
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp) { imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; imp.maxTextureSize = 1024; imp.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void BuildClouds(Vector3 centre, Vector3 toMountain)
        {
            var src = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/Ocean/Sunset Cloud Bank.mat");
            if (!src) return;
            var m = Material($"{Mats}/Mountain Cloud Collar.mat", src.shader);
            m.CopyPropertiesFromMaterial(src);
            m.SetColor("_Body", new Color(.70f, .76f, .86f));   // icy blue-grey shade (was lilac)
            m.SetColor("_Rim", new Color(1f, .98f, .94f));
            var right = Vector3.Cross(Vector3.up, toMountain).normalized;
            var root = Child(parent, "Cloud Collar");
            var layers = new (float ahead, float side, float y, float w, float h, float off)[]
            {
                (-BaseRadius * .55f, 0, 55, 700, 95, .1f), (-BaseRadius * .35f, -180, 80, 520, 80, .45f),
                (-BaseRadius * .3f, 200, 70, 560, 85, .8f), (BaseRadius * .2f, 0, 105, 900, 110, .3f),
            };
            int k = 0;
            foreach (var l in layers)
            {
                var go = Child(root, $"Cloud {++k}");
                var p = centre + toMountain * l.ahead + right * l.side; p.y = l.y;
                go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(toMountain, Vector3.up));
                go.transform.localScale = new Vector3(l.w, l.h, 1);
                go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                var r = go.AddComponent<MeshRenderer>();
                var lm = new Material(m) { name = $"Mountain Cloud {k}" };
                lm.SetTextureOffset("_MainTex", new Vector2(l.off, 0));
                string path = $"{Mats}/Mountain Cloud {k}.mat";
                AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(lm, path);
                r.sharedMaterial = lm;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>Horizontal cloud layer round the mountain, fading out near the peak and over the shore.</summary>
        static void BuildCloudSea(Vector3 centre, DreamRoute route)
        {
            const int rings = 36, segs = 120;
            float inner = BaseRadius * .32f, outer = 1600, y = 78;
            var end = route.Evaluate(route.Length, out _);
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            for (int r = 0; r <= rings; r++)
            for (int s = 0; s < segs; s++)
            {
                float rad = Mathf.Lerp(inner, outer, Mathf.Pow(r / (float)rings, 1.8f));
                float a = s / (float)segs * Mathf.PI * 2;
                var p = new Vector3(Mathf.Sin(a) * rad, 0, Mathf.Cos(a) * rad);
                var world = centre + p;
                float nearPeak = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(inner, inner + 80, rad));
                float nearShore = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(170, 300, new Vector2(world.x - end.x, world.z - end.z).magnitude));
                float far = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(outer * .7f, outer, rad));
                // Clear over the world itself, where the beignet balloons fly (region 06).
                var start = route.points[0];
                far *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(280, 380, new Vector2(world.x - start.x, world.z - start.z).magnitude));
                v.Add(new Vector3(p.x, y - centre.y, p.z));
                c.Add(new Color(1, 1, 1, nearPeak * nearShore * far));
            }
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < segs; s++)
            {
                int a = r * segs + s, b = r * segs + (s + 1) % segs, cc = (r + 1) * segs + s, d = (r + 1) * segs + (s + 1) % segs;
                t.AddRange(new[] { a, b, cc, b, d, cc });
            }
            var m = new Mesh { name = "Cloud Sea", indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            Save(m);
            var mat = Material($"{Mats}/Cloud Sea.mat", Shader.Find("WhenElephantsFly/Cloud Sea"));
            mat.SetTexture("_MainTex", CloudNoise());
            var go = Child(parent, "Cloud Sea");
            go.transform.position = centre;
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Tileable billowy noise (value noise, several octaves) for the cloud sea.</summary>
        static Texture2D CloudNoise()
        {
            const int n = 512;
            var rng = new System.Random(77);
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            var grids = new[] { 6, 12, 24, 48 }.Select(g => (g, vals: Enumerable.Range(0, g * g).Select(_ => (float)rng.NextDouble()).ToArray())).ToList();
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float sum = 0, amp = 1, norm = 0;
                foreach (var (g, vals) in grids)
                {
                    float fx = x / (float)n * g, fy = y / (float)n * g;
                    int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
                    float tx = Mathf.SmoothStep(0, 1, fx - x0), ty = Mathf.SmoothStep(0, 1, fy - y0);
                    float V(int i, int j) => vals[((j % g + g) % g) * g + (i % g + g) % g];
                    sum += amp * Mathf.Lerp(Mathf.Lerp(V(x0, y0), V(x0 + 1, y0), tx), Mathf.Lerp(V(x0, y0 + 1), V(x0 + 1, y0 + 1), tx), ty);
                    norm += amp; amp *= .5f;
                }
                float val = Mathf.Pow(sum / norm, 1.3f);
                tex.SetPixel(x, y, new Color(val, val, val, 1));
            }
            tex.Apply();
            string path = $"{DreamTextures.Folder}/Cloud Sea Noise.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path); imp.sRGBTexture = false; imp.wrapMode = TextureWrapMode.Repeat; imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------- hands and sieve ----------------

        /// <summary>
        /// A right hand, 1 unit from wrist to middle fingertip: wrist at the origin, fingers along +Z, palm facing -Y,
        /// thumb toward +X. curl = (base, middle, tip) joint angles in radians, bending toward the palm.
        /// </summary>
        static float Hand(Vector3 p, Vector3 curl, float thumbCurl, float spread)
        {
            float d = RoundBox(p - new Vector3(0, -.005f, .28f), new Vector3(.165f, .036f, .19f), .045f);          // palm
            d = DreamSdf.SmoothUnion(d, DreamSdf.Ellipsoid(p, new Vector3(.12f, -.035f, .17f), new Vector3(.07f, .045f, .1f), Quaternion.identity), .04f); // thumb pad (thenar)
            d = DreamSdf.SmoothUnion(d, DreamSdf.Capsule(p, new Vector3(0, 0, .06f), new Vector3(0, .01f, -.35f), .105f), .08f); // wrist
            var fingers = new (float x, float len, float rad, float fan)[] { (.13f, .36f, .043f, .07f), (.045f, .40f, .046f, .02f), (-.045f, .375f, .044f, -.03f), (-.13f, .30f, .038f, -.09f) };
            float[] share = { .45f, .30f, .25f };
            foreach (var f in fingers)
            {
                var pos = new Vector3(f.x * (1 + spread), .0f, .47f);
                float pitch = 0;
                var yaw = Quaternion.Euler(0, f.fan * Mathf.Rad2Deg * (1 + spread * 2), 0);
                float rad = f.rad;
                for (int j = 0; j < 3; j++)
                {
                    pitch += curl[j];
                    var dir = yaw * new Vector3(0, -Mathf.Sin(pitch), Mathf.Cos(pitch));
                    var next = pos + dir * f.len * share[j];
                    float r2 = rad * .88f;
                    d = DreamSdf.SmoothUnion(d, Taper(p, pos, next, rad, r2), j == 0 ? .032f : .01f);
                    if (j < 2) d = DreamSdf.SmoothUnion(d, DreamSdf.Sphere(p, next + Vector3.up * .006f, r2 * 1.06f), .01f);   // knuckle
                    pos = next; rad = r2;
                }
            }
            // Thumb: from the heel of the palm, out and forward, curling across.
            var tp = new Vector3(.15f, -.035f, .13f);
            var tdir = new Vector3(.62f, -.28f, .73f).normalized;
            float trad = .056f;
            for (int j = 0; j < 2; j++)
            {
                tdir = (Quaternion.Euler(thumbCurl * 30, -thumbCurl * 40, 0) * tdir).normalized;
                var next = tp + tdir * (j == 0 ? .18f : .14f);
                d = DreamSdf.SmoothUnion(d, Taper(p, tp, next, trad, trad * .88f), j == 0 ? .06f : .02f);
                tp = next; trad *= .88f;
            }
            return d;
        }

        static float Taper(Vector3 p, Vector3 a, Vector3 b, float ra, float rb)
        {
            var pa = p - a; var ba = b - a;
            float h = Mathf.Clamp01(Vector3.Dot(pa, ba) / ba.sqrMagnitude);
            return (pa - ba * h).magnitude - Mathf.Lerp(ra, rb, h);
        }

        static float RoundBox(Vector3 p, Vector3 b, float r)
        {
            var q = new Vector3(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z)) - b;
            return new Vector3(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0), Mathf.Max(q.z, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, Mathf.Max(q.y, q.z)), 0) - r;
        }

        static void BuildHandsAndSieve(Vector3 sieveCentre, Vector3 peak, Vector3 toMountain)
        {
            var skin = Material($"{Mats}/Giant Hand Skin.mat", Shader.Find("WhenElephantsFly/Gummy"));
            skin.SetColor("_BaseColor", new Color(.98f, .78f, .66f));
            skin.SetColor("_DeepColor", new Color(.86f, .58f, .46f));
            skin.SetFloat("_ThicknessPower", 1.6f);
            skin.SetFloat("_Wrap", .5f);
            skin.SetFloat("_Transmission", .7f);
            skin.SetFloat("_TransmissionPower", 3f);
            skin.SetFloat("_Glow", .03f);
            skin.SetFloat("_Smoothness", .42f);
            skin.SetFloat("_SugarScale", 160);
            skin.SetFloat("_SugarBump", .05f);
            skin.SetFloat("_Sparkle", 0);
            skin.SetFloat("_Reflection", .2f);
            var steel = Material($"{Mats}/Sieve Steel.mat", Shader.Find("Universal Render Pipeline/Lit"));
            steel.SetColor("_BaseColor", new Color(.80f, .82f, .85f)); steel.SetFloat("_Metallic", .9f); steel.SetFloat("_Smoothness", .72f);
            var mesh = Material($"{Mats}/Sieve Mesh.mat", Shader.Find("WhenElephantsFly/Wire Mesh"));
            mesh.SetVector("_Cells", new Vector4(84, 22, 0, 0));
            mesh.SetFloat("_Wire", .13f);
            mesh.SetFloat("_DistanceSolid", 3200);

            var holdMesh = SaveMesh(DreamSdf.Mesh(p => Hand(p, new Vector3(1.25f, 1.05f, .7f), .9f, .05f), new Bounds(new Vector3(.05f, -.12f, .3f), new Vector3(.74f, .64f, 1.42f)), .011f), "Giant Hand Holding");
            var tapMesh = SaveMesh(DreamSdf.Mesh(p => Hand(p, new Vector3(.28f, .22f, .12f), .25f, .12f), new Bounds(new Vector3(.05f, -.06f, .32f), new Vector3(.74f, .44f, 1.42f)), .011f), "Giant Hand Tapping");
            var forearm = DreamMeshes.Tube("Giant Forearm", new List<Vector3> { new Vector3(0, .02f, -.28f), new Vector3(0, .38f, -.58f), new Vector3(0, 1.25f, -1.0f), new Vector3(0, 2.7f, -1.45f) }, .125f, 16, 28, 0, 0, true, t => Mathf.Lerp(.95f, 1.35f, t));

            var root = Child(parent, "Giant Hands and Sieve");
            root.transform.SetPositionAndRotation(sieveCentre, Quaternion.LookRotation(-toMountain, Vector3.up));   // wrists on the far side, fingers toward the viewer
            root.transform.localScale = Vector3.one * HandScale;
            var tapper = root.AddComponent<DreamSieveTapper>();

            var sieve = Child(root, "Sieve");
            var bowl = Child(sieve, "Mesh Bowl");
            bowl.AddComponent<MeshFilter>().sharedMesh = SieveBowl();
            var br = bowl.AddComponent<MeshRenderer>(); br.sharedMaterial = mesh; br.shadowCastingMode = ShadowCastingMode.Off;
            var rim = Child(sieve, "Rim");
            rim.AddComponent<MeshFilter>().sharedMesh = DreamMeshes.Torus("Sieve Rim", .42f, .018f, 120, 16);
            rim.AddComponent<MeshRenderer>().sharedMaterial = steel;
            var handle = Child(sieve, "Handle");
            handle.transform.localPosition = new Vector3(-.42f, .01f, 0);
            handle.AddComponent<MeshFilter>().sharedMesh = DreamMeshes.Tube("Sieve Handle", new List<Vector3> { Vector3.zero, new Vector3(-.4f, .04f, 0), new Vector3(-.82f, .08f, 0) }, .022f, 10, 12);
            handle.AddComponent<MeshRenderer>().sharedMaterial = steel;
            handle.transform.localScale = new Vector3(1, .7f, 1.6f);   // flattened handle
            var hook = Child(sieve, "Hook");
            hook.transform.localPosition = new Vector3(.44f, .0f, 0);
            hook.AddComponent<MeshFilter>().sharedMesh = DreamMeshes.Tube("Sieve Hook", new List<Vector3> { Vector3.zero, new Vector3(.08f, .02f, 0), new Vector3(.12f, -.03f, 0) }, .012f, 8, 10);
            hook.AddComponent<MeshRenderer>().sharedMaterial = steel;

            GameObject HandWithArm(string name, Mesh m, Vector3 pos, Quaternion rot, bool mirror)
            {
                var h = Child(root, name);
                h.transform.SetLocalPositionAndRotation(pos, rot);
                if (mirror) h.transform.localScale = new Vector3(-1, 1, 1);
                var hand = Child(h, "Hand");
                hand.AddComponent<MeshFilter>().sharedMesh = m;
                var hr = hand.AddComponent<MeshRenderer>(); hr.sharedMaterial = skin; hr.shadowCastingMode = ShadowCastingMode.Off;
                var arm = Child(h, "Forearm");
                arm.AddComponent<MeshFilter>().sharedMesh = forearm;
                var ar = arm.AddComponent<MeshRenderer>(); ar.sharedMaterial = skin; ar.shadowCastingMode = ShadowCastingMode.Off;
                return h;
            }
            // Holding hand grips the handle end (fingers across the handle, palm down, thumb along it).
            var holding = HandWithArm("Right Hand (holding)", holdMesh, new Vector3(-1.08f, .09f, -.47f), Quaternion.identity, false);
            // Tapping hand hovers over the far rim, palm down, fingers toward the bowl.
            var tapping = HandWithArm("Left Hand (tapping)", tapMesh, new Vector3(.95f, .2f, .05f), Quaternion.Euler(8, -90, 0), true);

            // The sugar: a fine stream from the mesh to the summit, and soft puffs where it lands.
            var glowMat = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/Wayfinding/Guide Trail.mat");
            var stream = Particles(Child(parent, "Sugar Stream"), sieveCentre + Vector3.down * HandScale * .25f, glowMat,
                lifetime: new Vector2(4.2f, 5.2f), speed: new Vector2(20, 26), size: new Vector2(.5f, 1.6f), rate: 160, max: 1600, shapeRadius: HandScale * .2f, stretched: true, alpha: .55f);
            var puff = Particles(Child(parent, "Sugar Puffs on the Summit"), peak + Vector3.up * 4, glowMat,
                lifetime: new Vector2(6, 9), speed: new Vector2(.5f, 2.5f), size: new Vector2(18, 42), rate: 1.2f, max: 40, shapeRadius: 14, stretched: false, alpha: .12f);
            tapper.tappingHand = tapping.transform;
            tapper.holdingHand = holding.transform;
            tapper.sieve = sieve.transform;
            tapper.stream = stream;
            tapper.puff = puff;
        }

        static ParticleSystem Particles(GameObject go, Vector3 at, Material mat, Vector2 lifetime, Vector2 speed, Vector2 size, float rate, int max, float shapeRadius, bool stretched, float alpha)
        {
            go.transform.position = at;
            go.transform.rotation = Quaternion.LookRotation(Vector3.down);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new Color(1, .99f, .97f, alpha);
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            var e = ps.emission; e.rateOverTime = rate;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = stretched ? 2.5f : 55; shape.radius = shapeRadius;   // emits along +Z (down)
            var noise = ps.noise; noise.enabled = true; noise.strength = stretched ? 1.5f : .6f; noise.frequency = .15f; noise.quality = ParticleSystemNoiseQuality.Low;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .1f), new GradientAlphaKey(.8f, .8f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = stretched ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (stretched) { r.velocityScale = .08f; r.lengthScale = 1.5f; }
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        static Mesh SieveBowl()
        {
            const int lon = 96, lat = 28;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= lon; i++)
            for (int j = 0; j <= lat; j++)
            {
                float a = i / (float)lon * Mathf.PI * 2, b = j / (float)lat * Mathf.PI * .5f;   // from the rim down to the bottom
                float r = .42f * Mathf.Cos(b);
                v.Add(new Vector3(Mathf.Cos(a) * r, -Mathf.Sin(b) * .3f, Mathf.Sin(a) * r));
                uv.Add(new Vector2(i / (float)lon, j / (float)lat));
            }
            for (int i = 0; i < lon; i++)
            for (int j = 0; j < lat; j++) { int p = i * (lat + 1) + j, q = (i + 1) * (lat + 1) + j; t.AddRange(new[] { p, q, p + 1, q, q + 1, p + 1 }); }
            var m = new Mesh { name = "Sieve Bowl" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals();
            return Save(m);
        }

        static Mesh SaveMesh(Mesh m, string name) { m.name = name; return Save(m); }

        static Mesh Save(Mesh m)
        {
            var path = $"{DreamMeshes.Folder}/Mountain/{m.name}.asset";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ---------------- snowfall ----------------

        static void BuildSnowfall(DreamRoute route, Transform travel, Camera cam)
        {
            var go = Child(parent, "Powdered Sugar Snowfall");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = 14;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(.05f, .14f);
            main.startColor = new Color(1, 1, 1, .85f);
            main.maxParticles = 4000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission; e.rateOverTime = 0;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(70, 1, 70);
            go.transform.rotation = Quaternion.LookRotation(Vector3.down);
            var noise = ps.noise; noise.enabled = true; noise.strength = .6f; noise.frequency = .25f; noise.quality = ParticleSystemNoiseQuality.Low;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/Wayfinding/Guide Trail.mat");
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            var snow = go.AddComponent<DreamSnowfall>();
            snow.follow = cam.transform;
            snow.probe = travel;
            snow.centre = route.Evaluate(route.Length - 6, out _);
            snow.innerRadius = 16; snow.outerRadius = 40;
        }

        // ---------------- viewpoints ----------------

        public static void AddViewpoints(GameObject views, DreamRoute route)
        {
            var (centre, peak, f) = Layout(route);
            var right = Vector3.Cross(Vector3.up, f).normalized;
            var sieve = peak + Vector3.up * SieveLift;
            void Cine(string name, Vector3 from, Vector3 to, float fov)
            {
                var v = Child(views, name).AddComponent<DreamViewpoint>();
                v.kind = DreamViewpoint.Kind.Cinematic;
                v.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
                v.fieldOfView = fov;
            }
            var shore = route.Beside(route.Length - 8, 2, 2.2f);
            var side = route.Beside(route.Length + 6, -11, 2.5f);   // past the golden ring, on the seaward side
            Cine("C15 The mountain from the shore", side, peak + Vector3.up * 55, 58);
            Cine("C16 Above the clouds", centre - f * 980 + right * 260 + Vector3.up * 330, peak + Vector3.up * 70, 50);
            Cine("C17 The hands and the sieve", side + Vector3.up * 2, sieve, 20);
            foreach (var (name, s, look) in new[] { ("G16 Sugar begins to fall", route.Length - 20, 0f), ("G17 At the foot, looking up", route.Length - 3, 1f) })
            {
                var v = Child(views, name).AddComponent<DreamViewpoint>();
                v.kind = DreamViewpoint.Kind.Gameplay; v.routeDistance = s; v.lookUp = look;
            }
        }
    }
}
