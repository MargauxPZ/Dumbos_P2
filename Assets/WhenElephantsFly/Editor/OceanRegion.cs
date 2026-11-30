using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static WhenElephantsFly.EditorTools.DreamWorldBuilder;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Region 04, the fried-egg sunset (reference 05). The route leaves the Paris side street onto a pale shore;
    /// ahead, an enormous sunny-side-up egg sits on the horizon like a setting sun, half hidden by a bank of
    /// sunset clouds, and its golden light runs across a calm ocean toward the shore.
    /// The scene light comes from the egg, so the water's glitter path points at it.
    /// </summary>
    public static class OceanRegion
    {
        const string Mats = Root + "/Materials/Ocean";
        public const float ShoreStart = 158, ShoreEnd = 206, SeaLevel = -.22f, ShoreOffset = -8.5f;
        const float EggDistance = 950, EggRadius = 230;

        static DreamRoute route;
        static GameObject parent;

        /// <summary>Where the egg sits: far ahead along the shore's view direction, on the horizon.</summary>
        public static Vector3 EggPosition(DreamRoute r)
        {
            var p = r.Evaluate(174, out var f);
            f.y = 0; f.Normalize();
            var right = -Vector3.Cross(f, Vector3.up).normalized;
            return p + (f * .93f + right * .37f).normalized * EggDistance + Vector3.up * EggRadius * .34f;
        }

        /// <summary>0 on land, 1 well out at sea (outward of the shore along this stretch of route).</summary>
        public static float Sea(DreamRoute r, Vector3 p)
        {
            float s = r.NearestAlong(p, 182, 34, out float dist);
            if (s < ShoreStart - 6) return 0;
            var q = r.Evaluate(s, out var f);
            var left = Vector3.Cross(f, Vector3.up).normalized;
            float lateral = Vector3.Dot(p - q, left);          // negative = outward (right of the route)
            float into = (ShoreOffset - lateral);               // metres past the shoreline
            float alongFade = Mathf.InverseLerp(ShoreStart - 6, ShoreStart + 4, s);
            return Mathf.Clamp01(into / 6f) * alongFade;
        }

        public static void Build(GameObject region, DreamRoute theRoute, Camera cam)
        {
            route = theRoute;
            parent = region;
            Directory.CreateDirectory(Mats);
            var egg = EggPosition(route);
            var shore = route.Evaluate(178, out _);
            var toShore = shore - egg; toShore.y = 0;
            float sunYaw = Mathf.Atan2(toShore.x, toShore.z) * Mathf.Rad2Deg;

            var zone = Child(region, "Lighting Zone (fried-egg sunset)").AddComponent<LightingZone>();
            zone.transform.position = route.Evaluate(184, out _);
            zone.innerRadius = 20;
            zone.outerRadius = 40;
            zone.look = SunsetLook(sunYaw);

            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 2600);
            BuildOcean(egg);
            BuildShore();
            BuildEgg(egg, toShore.normalized);
            BuildCloudBank(egg, toShore.normalized);
        }

        public static DreamLook SunsetLook(float sunYaw) => new DreamLook
        {
            sunAngles = new Vector2(7, sunYaw),        // low sun from the egg's direction
            sunColor = new Color(1f, .66f, .34f),
            sunIntensity = 1.7f,
            shadowStrength = .6f,
            ambientSky = new Color(.36f, .42f, .70f),
            ambientEquator = new Color(.90f, .58f, .42f),
            ambientGround = new Color(.26f, .22f, .28f),
            skyTop = new Color(.03f, .10f, .38f),      // deep blue overhead, warm only near the horizon
            skyHorizon = new Color(1f, .64f, .24f),   // golden, so the blend overhead stays blue rather than mauve
            skyBottom = new Color(.85f, .45f, .22f),
            skyGlow = new Color(1f, .70f, .25f),
            skyGlowStrength = .8f,
            fogColor = new Color(.95f, .62f, .40f),
            fogDensity = .00045f,   // clear evening air: the egg stays crisp at ~1 km
            exposure = 0f,
            saturation = 12,
            contrast = 12,
            colorFilter = Color.white,
            reflectionIntensity = 1.1f,
            cloudBlend = .12f,
            cloudExposure = .7f,
        };

        // ---------------- ocean and shore ----------------

        static void BuildOcean(Vector3 egg)
        {
            // A wedge of ocean on the sea side only (a full plane would show through the meadow's lagoon).
            var ocean = Child(parent, "Ocean");
            var centre = route.points[0];
            var dir = route.Evaluate(184, out _) - centre;
            float heading = Mathf.Atan2(dir.x, dir.z);
            // Widen the wedge so the sugar mountain (region 05) rises from the sea too.
            var (mc, _, _) = MountainRegion.Layout(route);
            var md = mc - centre;
            float mHeading = Mathf.Atan2(md.x, md.z);
            float delta = Mathf.DeltaAngle(heading * Mathf.Rad2Deg, mHeading * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            heading += delta * .5f;
            ocean.transform.position = new Vector3(centre.x, SeaLevel + centre.y, centre.z);
            ocean.AddComponent<MeshFilter>().sharedMesh = OceanWedge(heading, 30, 2500, 1.35f + Mathf.Abs(delta) * .5f);
            var r = ocean.AddComponent<MeshRenderer>();
            var m = Material($"{Mats}/Sunset Ocean.mat", Shader.Find("WhenElephantsFly/Dream Water"));
            m.SetColor("_ShallowColor", new Color(.16f, .26f, .46f));
            m.SetColor("_DeepColor", new Color(.05f, .10f, .24f));
            m.SetFloat("_Opacity", .97f);
            m.SetFloat("_Reflection", 1.05f);
            m.SetFloat("_FresnelPower", 5f);
            m.SetFloat("_WaveScale", .55f);     // calm sea, fine ripples
            m.SetFloat("_WaveStrength", .055f);
            m.SetFloat("_WaveSpeed", .35f);
            m.SetFloat("_Refraction", 0);
            m.SetFloat("_Glint", 7f);
            m.SetFloat("_GlintBroad", 1.4f);       // the golden path toward the sun
            m.SetFloat("_GlintBroadPower", 70f);
            m.SetFloat("_EdgeFade", .001f);
            m.SetVector("_FadeRange", new Vector4(-1, 2, .001f, 0));
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Flat annular wedge in the XZ plane around the world centre (uv 0..1 so the water's fades stay off).</summary>
        static Mesh OceanWedge(float heading, float inner, float outer, float halfAngle)
        {
            const int rings = 40, segs = 80;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int r = 0; r <= rings; r++)
            for (int s = 0; s <= segs; s++)
            {
                float rad = Mathf.Lerp(inner, outer, Mathf.Pow(r / (float)rings, 2.2f));
                float a = heading + Mathf.Lerp(-halfAngle, halfAngle, s / (float)segs);
                v.Add(new Vector3(Mathf.Sin(a) * rad, 0, Mathf.Cos(a) * rad));
                uv.Add(new Vector2(.5f, .5f));
            }
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < segs; s++)
            {
                int a = r * (segs + 1) + s, b = a + 1, c = a + segs + 1, d = c + 1;
                t.AddRange(new[] { a, c, b, b, c, d });
            }
            var m = new Mesh { name = "Ocean Wedge", indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals();
            if (m.normals[0].y < 0) { for (int i = 0; i < t.Count; i += 3) { int tmp = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = tmp; } m.SetTriangles(t, 0); m.RecalculateNormals(); }
            m.RecalculateBounds();
            return Save(m);
        }

        static void BuildShore()
        {
            // Pale sand sloping from the path down under the sea, from the Paris side street to the golden ring.
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            const int across = 12;
            int rows = 0;
            var origin = route.Evaluate(ShoreStart - 4, out _);
            for (float s = ShoreStart - 4; s <= ShoreEnd + 2; s += 2, rows++)
                for (int j = 0; j <= across; j++)
                {
                    float off = Mathf.Lerp(6, ShoreOffset - 5, j / (float)across);
                    float y = off > ShoreOffset + 1 ? -.01f : Mathf.Lerp(-.01f, SeaLevel - .8f, Mathf.InverseLerp(ShoreOffset + 1, ShoreOffset - 5, off));
                    v.Add(route.Beside(s, off, y) - origin);
                    uv.Add(new Vector2(s * .25f, off * .25f));
                }
            for (int i = 0; i < rows - 1; i++)
            for (int j = 0; j < across; j++)
            {
                int a = i * (across + 1) + j, b = a + 1, c = a + across + 1, d = c + 1;
                t.AddRange(new[] { a, b, c, b, d, c });
            }
            var mesh = new Mesh { name = "Sunset Beach", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateNormals();
            if (mesh.normals[0].y < 0) { for (int i = 0; i < t.Count; i += 3) { int tmp = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = tmp; } mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); }
            Save(mesh);
            var go = Child(parent, "Beach");
            go.transform.position = origin;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            var sand = Material($"{Mats}/Evening Sand.mat", Shader.Find("Universal Render Pipeline/Lit"));
            sand.SetColor("_BaseColor", new Color(.92f, .80f, .64f));
            sand.SetFloat("_Smoothness", .22f);
            r.sharedMaterial = sand;
        }

        // ---------------- the egg ----------------

        static void BuildEgg(Vector3 at, Vector3 facing)
        {
            var root = Child(parent, "Fried Egg Sun");
            root.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-facing, Vector3.up) * Quaternion.Euler(0, 180, 0));
            var (whiteTex, whiteNormal) = EggWhiteTextures();
            // Self-lit like a setting sun: its own shader (URP's emission keyword is stripped on batch import).
            var sun = Shader.Find("WhenElephantsFly/Sun Surface");
            var white = Material($"{Mats}/Egg White.mat", sun);
            white.SetTexture("_MainTex", whiteTex);
            white.SetTexture("_BumpMap", whiteNormal);
            white.SetColor("_Tint", new Color(1.18f, 1.13f, 1.05f));   // bright, but the bubbly white still shows up close
            white.SetFloat("_Relief", .65f);
            white.SetFloat("_Rim", .25f);
            white.SetFloat("_Gloss", .35f);
            white.SetFloat("_FogAmount", .25f);
            var yolk = Material($"{Mats}/Egg Yolk.mat", sun);
            yolk.SetTexture("_MainTex", Texture2D.whiteTexture);
            yolk.SetColor("_Tint", new Color(1.55f, .58f, .04f));      // deep golden orange, as in reference 05
            yolk.SetFloat("_Relief", .5f);
            yolk.SetFloat("_Rim", .35f);
            yolk.SetFloat("_Gloss", .9f);
            yolk.SetFloat("_FogAmount", .2f);

            var w = Child(root, "Egg White");
            w.AddComponent<MeshFilter>().sharedMesh = EggWhiteMesh();
            var wr = w.AddComponent<MeshRenderer>(); wr.sharedMaterial = white; wr.shadowCastingMode = ShadowCastingMode.Off;
            w.transform.localScale = Vector3.one * EggRadius;
            var y = Child(root, "Yolk");
            y.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{DreamMeshes.Folder}/Sphere Smooth.asset");   // no pole facing the viewer
            var yr = y.AddComponent<MeshRenderer>(); yr.sharedMaterial = yolk; yr.shadowCastingMode = ShadowCastingMode.Off;
            y.transform.localScale = new Vector3(.6f, .6f, .38f) * EggRadius;
            y.transform.localPosition = new Vector3(.06f, -.12f, .02f) * EggRadius;
        }

        /// <summary>Irregular, gently domed egg white in the XY plane facing +Z (unit radius), UV: u = angle, v = radius.</summary>
        static Mesh EggWhiteMesh()
        {
            const int rings = 46, segs = 200;
            var rng = new System.Random(5);
            var lobes = Enumerable.Range(0, 7).Select(_ => ((float)rng.NextDouble() * Mathf.PI * 2, .05f + (float)rng.NextDouble() * .12f, .2f + (float)rng.NextDouble() * .4f)).ToList();
            float Edge(float a)
            {
                float e = 1;
                foreach (var l in lobes) { float d = Mathf.DeltaAngle(a * Mathf.Rad2Deg, l.Item1 * Mathf.Rad2Deg) * Mathf.Deg2Rad; e += l.Item2 * Mathf.Exp(-d * d / (l.Item3 * l.Item3)); }
                return e * (1 + .025f * Mathf.Sin(a * 13) + .015f * Mathf.Sin(a * 29 + 1));
            }
            var v = new List<Vector3> { new Vector3(0, 0, .08f) }; var uv = new List<Vector2> { new Vector2(0, 0) }; var t = new List<int>();
            for (int r = 1; r <= rings; r++)
            for (int s = 0; s < segs; s++)
            {
                float a = s / (float)segs * Mathf.PI * 2, f = r / (float)rings;
                float rad = Edge(a) * f * 1.0f;
                float dome = .08f * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(f, 4))) + .012f * Mathf.Sin(a * 9 + f * 20) * f; // soft bubbly surface
                v.Add(new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad * .72f, dome));    // a little wider than tall, like the reference
                uv.Add(new Vector2(s / (float)segs, f));
            }
            for (int s = 0; s < segs; s++) t.AddRange(new[] { 0, 1 + s, 1 + (s + 1) % segs });
            for (int r = 1; r < rings; r++)
            for (int s = 0; s < segs; s++)
            {
                int a = 1 + (r - 1) * segs + s, b = 1 + (r - 1) * segs + (s + 1) % segs, c = 1 + r * segs + s, d = 1 + r * segs + (s + 1) % segs;
                t.AddRange(new[] { a, c, b, b, c, d });
            }
            var m = new Mesh { name = "Egg White", indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals();
            if (m.normals[0].z < 0) { for (int i = 0; i < t.Count; i += 3) { int tmp = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = tmp; } m.SetTriangles(t, 0); m.RecalculateNormals(); }
            m.RecalculateTangents();
            return Save(m);
        }

        static Mesh YolkMesh()
        {
            const int lon = 72, lat = 24;
            var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
            for (int i = 0; i <= lon; i++)
            for (int j = 0; j <= lat; j++)
            {
                float a = i / (float)lon * Mathf.PI * 2, b = j / (float)lat * Mathf.PI * .5f;
                uv.Add(new Vector2(i / (float)lon, j / (float)lat));
                float r = .3f * (1 + .02f * Mathf.Sin(a * 5));
                v.Add(new Vector3(Mathf.Cos(a) * Mathf.Cos(b) * r, Mathf.Sin(a) * Mathf.Cos(b) * r, .08f + Mathf.Sin(b) * r * .62f));
            }
            for (int i = 0; i < lon; i++)
            for (int j = 0; j < lat; j++) { int p = i * (lat + 1) + j, q = (i + 1) * (lat + 1) + j; t.AddRange(new[] { p, q, p + 1, q, q + 1, p + 1 }); }
            var m = new Mesh { name = "Egg Yolk" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals();
            // Ensure the dome faces +Z (toward the viewer).
            if (m.normals[lat].z < 0 && m.normals[(lon / 2) * (lat + 1) + lat].z < 0) { for (int i = 0; i < t.Count; i += 3) { int tmp = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = tmp; } m.SetTriangles(t, 0); m.RecalculateNormals(); }
            DreamMeshes.WeldNormals(m);
            m.RecalculateTangents();
            return Save(m);
        }

        static Mesh Save(Mesh m)
        {
            var path = $"{DreamMeshes.Folder}/Ocean/{m.name}.asset";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Egg-white colour with a lacy, crispy golden-brown frill at the edge (u = angle, v = radius).</summary>
        static (Texture2D, Texture2D) EggWhiteTextures()
        {
            const int w = 1024, h = 256;
            var rng = new System.Random(9);
            var noise = new float[w * h];
            for (int i = 0; i < noise.Length; i++) noise[i] = (float)rng.NextDouble();
            float N(int x, int y, int k)
            {
                float s = 0; int c = 0;
                for (int dy = -k; dy <= k; dy += Mathf.Max(1, k / 2)) for (int dx = -k; dx <= k; dx += Mathf.Max(1, k / 2)) { s += noise[((y + dy + h) % h) * w + (x + dx + w) % w]; c++; }
                return s / c;
            }
            var col = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            var height = new float[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float v = y / (h - 1f);
                float lace = N(x, y, 3) * .6f + N(x, y, 8) * .4f;
                float crisp = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.8f, .97f, v + (lace - .5f) * .14f));
                var white = Color.Lerp(new Color(.99f, .98f, .95f), new Color(.93f, .91f, .86f), N(x, y, 6) * .6f);
                var brown = Color.Lerp(new Color(.80f, .52f, .20f), new Color(.55f, .30f, .10f), N(x, y, 2));
                col.SetPixel(x, y, Color.Lerp(white, brown, crisp));
                height[y * w + x] = N(x, y, 4) * (1 - crisp) * .5f + crisp * N(x, y, 1);
            }
            col.Apply();
            string cp = $"{DreamTextures.Folder}/Egg White_Albedo.png", np = $"{DreamTextures.Folder}/Egg White_Normal.png";
            File.WriteAllBytes(cp, col.EncodeToPNG());
            var nt = new Texture2D(w, h, TextureFormat.RGBA32, true, true);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float l = height[y * w + (x - 1 + w) % w], r = height[y * w + (x + 1) % w];
                float d = height[Mathf.Max(0, y - 1) * w + x], u = height[Mathf.Min(h - 1, y + 1) * w + x];
                var n = new Vector3((l - r) * 3, (d - u) * 3, 1).normalized;
                nt.SetPixel(x, y, new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f));
            }
            nt.Apply();
            File.WriteAllBytes(np, nt.EncodeToPNG());
            Object.DestroyImmediate(col); Object.DestroyImmediate(nt);
            AssetDatabase.ImportAsset(cp); AssetDatabase.ImportAsset(np);
            var ni = (TextureImporter)AssetImporter.GetAtPath(np); ni.textureType = TextureImporterType.NormalMap; ni.SaveAndReimport();
            return (AssetDatabase.LoadAssetAtPath<Texture2D>(cp), AssetDatabase.LoadAssetAtPath<Texture2D>(np));
        }

        // ---------------- clouds ----------------

        static void BuildCloudBank(Vector3 egg, Vector3 facing)
        {
            var tex = CloudTexture();
            var m = Material($"{Mats}/Sunset Cloud Bank.mat", Shader.Find("WhenElephantsFly/Cloud Bank"));
            m.SetTexture("_MainTex", tex);
            m.SetColor("_Body", new Color(.20f, .27f, .45f));     // deep slate-blue bodies (ocean palette, not lilac)
            m.SetColor("_Rim", new Color(1f, .58f, .20f));        // burnt-orange lit tops
            m.SetColor("_Glow", new Color(1f, .80f, .55f));
            m.SetFloat("_RimPower", 1.2f);
            m.SetFloat("_Opacity", .92f);
            var root = Child(parent, "Sunset Cloud Bank");
            var right = Vector3.Cross(Vector3.up, facing).normalized;
            // Several overlapping layers straddling the horizon in front of the egg (closest layer lowest).
            var layers = new (float dist, float width, float height, float y, float shift, Vector2 tile)[]
            {
                (EggDistance - 60, 1500, 150, 38, 0, new Vector2(1.4f, 1)),
                (EggDistance - 140, 1300, 120, 16, -260, new Vector2(1.1f, 1)),
                (EggDistance + 40, 1800, 170, 70, 300, new Vector2(1.7f, 1)),
            };
            var shoreRef = egg + facing * EggDistance;   // roughly the shore
            int k = 0;
            foreach (var l in layers)
            {
                var go = Child(root, $"Cloud Layer {++k}");
                var centre = shoreRef - facing * l.dist + right * l.shift;
                go.transform.position = new Vector3(centre.x, l.y, centre.z);
                go.transform.rotation = Quaternion.LookRotation(-facing, Vector3.up);
                go.transform.localScale = new Vector3(l.width, l.height, 1);
                go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                var r = go.AddComponent<MeshRenderer>();
                var lm = k == 1 ? m : new Material(m) { name = $"Sunset Cloud Bank {k}" };
                if (k > 1)
                {
                    AssetDatabase.DeleteAsset($"{Mats}/Sunset Cloud Bank {k}.mat");
                    AssetDatabase.CreateAsset(lm, $"{Mats}/Sunset Cloud Bank {k}.mat");
                    lm.SetTextureOffset("_MainTex", new Vector2(.37f * k, 0));
                    lm.SetColor("_Body", new Color(.18f, .24f, .42f));
                }
                lm.SetTextureScale("_MainTex", l.tile);
                r.sharedMaterial = lm;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>Cumulus strip: billowy top edge, soft dense base. R = density, G = closeness to the lit top.</summary>
        static Texture2D CloudTexture()
        {
            const int w = 2048, h = 512;
            var rng = new System.Random(21);
            var puffs = Enumerable.Range(0, 26).Select(_ => (x: (float)rng.NextDouble(), r: .07f + (float)rng.NextDouble() * .14f, y: .30f + (float)rng.NextDouble() * .22f)).ToList();
            var coarse = new float[64 * 16];
            for (int i = 0; i < coarse.Length; i++) coarse[i] = (float)rng.NextDouble();
            float Smooth(float u, float v)
            {
                float x = u * 64, y = v * 15; int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
                float fx = Mathf.SmoothStep(0, 1, x - x0), fy = Mathf.SmoothStep(0, 1, y - y0);
                float S(int i, int j) => coarse[(Mathf.Clamp(j, 0, 15)) * 64 + ((i % 64) + 64) % 64];
                return Mathf.Lerp(Mathf.Lerp(S(x0, y0), S(x0 + 1, y0), fx), Mathf.Lerp(S(x0, y0 + 1), S(x0 + 1, y0 + 1), fx), fy);
            }
            var fine = new float[w * h];
            for (int i = 0; i < fine.Length; i++) fine[i] = (float)rng.NextDouble();
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, v = y / (h - 1f);
                // Top silhouette from overlapping round puffs (wrapping horizontally).
                float top = .3f;
                foreach (var p in puffs)
                {
                    float dx = Mathf.Abs(u - p.x); dx = Mathf.Min(dx, 1 - dx);
                    float aspect = dx * 4f;   // the strip is 4:1
                    if (aspect < p.r) top = Mathf.Max(top, p.y + Mathf.Sqrt(p.r * p.r - aspect * aspect) * 1.6f);
                }
                float n = Smooth(u, v) * .6f + Smooth(u * 3.1f % 1, v * 2.3f % 1) * .4f;
                float edge = top - v + (n - .5f) * .06f;
                float density = Mathf.SmoothStep(0, 1, edge / .18f) * Mathf.Clamp01(v / .1f + .15f) * (.85f + .15f * n);
                float lit = Mathf.Pow(Mathf.Clamp01(1 - edge / .3f), 1.5f);
                tex.SetPixel(x, y, new Color(density, lit, 0, 1));
            }
            tex.Apply();
            string path = $"{DreamTextures.Folder}/Sunset Clouds.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.sRGBTexture = false; imp.wrapModeU = TextureWrapMode.Repeat; imp.wrapModeV = TextureWrapMode.Clamp; imp.alphaSource = TextureImporterAlphaSource.None;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------- viewpoints ----------------

        public static void AddViewpoints(GameObject views, DreamRoute route)
        {
            var egg = EggPosition(route);
            void Cine(string name, Vector3 from, Vector3 to, float fov)
            {
                var v = Child(views, name).AddComponent<DreamViewpoint>();
                v.kind = DreamViewpoint.Kind.Cinematic;
                v.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
                v.fieldOfView = fov;
            }
            var shore = route.Beside(176, ShoreOffset + 1, 1.8f);
            Cine("C13 Fried-egg sunset", shore, egg + Vector3.down * 40, 42);
            Cine("C14 The closer you look", shore + Vector3.up * 2, egg, 16);
            foreach (var (name, s) in new[] { ("G14 Out of the side street, the sea", 160f), ("G15 Promenade at sunset", 176f) })
            {
                var v = Child(views, name).AddComponent<DreamViewpoint>();
                v.kind = DreamViewpoint.Kind.Gameplay; v.routeDistance = s;
            }
        }
    }
}
