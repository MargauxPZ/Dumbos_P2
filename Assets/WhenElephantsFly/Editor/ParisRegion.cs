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
    /// Region 03, the impossible donut (reference 03). A straight Haussmann street leaves the route's tangent;
    /// looking down it, an enormous pink-glazed donut is wedged between the façades with the Eiffel Tower hazy
    /// in the distance. The route (and its light current) turns off into a side street around the donut.
    /// Façades, donut and tower are generated; stone and pavement use CC0 Poly Haven textures.
    /// </summary>
    public static class ParisRegion
    {
        const string Mats = Root + "/Materials/Paris";
        const string Tex = Root + "/ThirdParty/PolyHaven/Textures";
        public const float StreetStart = 128, StreetWidth = 14, DonutAt = 34, StreetLength = 120;

        static System.Random rng;
        static DreamRoute route;
        static GameObject parent;
        static Material stone, trim, glassA, glassB, frames, iron, zinc, doors, pavement, kerb, dough, icing, tower, sprinkleMat;
        static readonly List<(Vector3 c, float r)> footprints = new List<(Vector3, float)>();

        /// <summary>The street frame: origin, direction along the street, and the lateral direction (left).</summary>
        public static (Vector3 origin, Vector3 along, Vector3 left) Street(DreamRoute r)
        {
            var o = r.Evaluate(StreetStart, out var f);
            f.y = 0; f.Normalize();
            return (o, f, Vector3.Cross(f, Vector3.up).normalized);
        }

        /// <summary>True when a point lies on the street's paved footprint (used to flatten the floor there).</summary>
        public static bool OnStreet(DreamRoute r, Vector3 p, float margin)
        {
            var (o, along, left) = Street(r);
            var d = p - o;
            float u = Vector3.Dot(d, along), v = Vector3.Dot(d, left);
            return u > -margin && u < StreetLength + margin && Mathf.Abs(v) < StreetWidth * .5f + 14 + margin;
        }

        public static void Build(GameObject region, DreamRoute theRoute, Vector3 start)
        {
            rng = new System.Random(20261127);
            route = theRoute;
            parent = region;
            footprints.Clear();
            Directory.CreateDirectory(Mats);
            MakeMaterials();
            var (o, along, left) = Street(route);

            var zone = Child(region, "Lighting Zone (Parisian late afternoon)").AddComponent<LightingZone>();
            zone.transform.position = o + along * 22;
            zone.innerRadius = 20;
            zone.outerRadius = 42;
            zone.look = ParisLook(Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg);

            BuildStreetSurface(o, along, left);
            BuildStreetBuildings(o, along, left);
            BuildSideStreet(o, along, left);
            BuildDonut(o + along * DonutAt, along, left);
            BuildEiffelTower(o + along * 560 + left * 6, along);

            var reveal = Child(region, "Reveal: the donut and the tower").AddComponent<RevealZone>();
            reveal.transform.position = o + along * 14;
            reveal.innerRadius = 6; reveal.outerRadius = 13; reveal.lookUpDegrees = 10;
        }

        public static DreamLook ParisLook(float streetYaw) => new DreamLook
        {
            sunAngles = new Vector2(30, streetYaw + 28),   // low sun down the street: lights the donut and one façade
            sunColor = new Color(1f, .90f, .76f),
            sunIntensity = 2.3f,
            shadowStrength = .78f,
            ambientSky = new Color(.62f, .70f, .95f),
            ambientEquator = new Color(.78f, .74f, .74f),
            ambientGround = new Color(.44f, .41f, .38f),
            skyTop = new Color(.32f, .52f, .86f),
            skyHorizon = new Color(.84f, .88f, .94f),
            skyBottom = new Color(.70f, .74f, .80f),
            skyGlow = new Color(1f, .9f, .75f),
            skyGlowStrength = .35f,
            fogColor = new Color(.80f, .84f, .91f),
            fogDensity = .0013f,     // light haze: the distant tower stays visible but soft, as in reference 03
            exposure = .1f,
            saturation = -2,
            contrast = 10,
            colorFilter = Color.white,
            reflectionIntensity = 1f,
            cloudBlend = .35f,
            cloudExposure = .9f,
        };

        // ---------------- materials ----------------

        static Texture2D T(string name, bool normal)
        {
            string path = $"{Tex}/{name}";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer)
            {
                bool rough = name.Contains("_rough");
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !normal && !rough;
                importer.anisoLevel = 8;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material Lit(string name, Color color, float smoothness, float metallic = 0)
        {
            var m = Material($"{Mats}/{name}.mat", Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.SetTexture("_BaseMap", null);
            m.SetTexture("_BumpMap", null);
            m.DisableKeyword("_NORMALMAP");
            return m;
        }

        static Material Textured(string name, string id, Color tint, float smoothness, float normalStrength)
        {
            var m = Lit(name, tint, smoothness);
            m.SetTexture("_BaseMap", T($"{id}_diff_1k.jpg", false));
            m.SetTexture("_BumpMap", T($"{id}_nor_gl_1k.jpg", true));
            m.SetFloat("_BumpScale", normalStrength);
            m.EnableKeyword("_NORMALMAP");
            return m;
        }

        static void MakeMaterials()
        {
            stone = Textured("Haussmann Stone", "sandstone_blocks_08", new Color(1.12f, 1.08f, 1.0f), .18f, .8f);    // pale Paris limestone
            trim = Textured("Smooth Stone Trim", "beige_wall_001", new Color(1.1f, 1.07f, 1.0f), .22f, .5f);
            pavement = Textured("Paris Pavement", "concrete_pavement", new Color(.86f, .86f, .88f), .25f, .8f);
            kerb = Textured("Granite Kerb", "concrete_pavement", new Color(.66f, .66f, .70f), .3f, .6f);
            glassA = Lit("Window Glass", new Color(.07f, .09f, .12f), .94f);
            glassB = Lit("Window Glass Warm", new Color(.12f, .10f, .09f), .9f);
            frames = Lit("Window Frames", new Color(.93f, .91f, .86f), .45f);
            iron = Lit("Wrought Iron", new Color(.07f, .08f, .08f), .45f, .6f);
            doors = Lit("Carriage Doors", new Color(.10f, .20f, .18f), .6f);
            zinc = Lit("Zinc Roof", new Color(.50f, .55f, .61f), .45f, .55f);
            var seams = DreamTextures.VinylSeams("Zinc Standing Seams", 12, 512, 6f);
            zinc.SetTexture("_BumpMap", seams); zinc.SetFloat("_BumpScale", .8f); zinc.EnableKeyword("_NORMALMAP");
            tower = Lit("Eiffel Puddle Iron", new Color(.36f, .30f, .25f), .3f, .4f);
            dough = Material($"{Mats}/Donut Dough.mat", Shader.Find("Universal Render Pipeline/Lit"));
            icing = Material($"{Mats}/Donut Pink Glaze.mat", Shader.Find("Universal Render Pipeline/Complex Lit"));
            icing.SetColor("_BaseColor", new Color(.98f, .50f, .68f));
            icing.SetFloat("_Smoothness", .74f);
            icing.SetFloat("_ClearCoat", 1); icing.SetFloat("_ClearCoatMask", .85f); icing.SetFloat("_ClearCoatSmoothness", .93f);
            icing.EnableKeyword("_CLEARCOAT");
            AssetDatabase.SaveAssets();
        }

        // ---------------- mesh building ----------------

        /// <summary>Collects boxes per material in a local frame and bakes one mesh per material.</summary>
        class Kit
        {
            readonly Dictionary<Material, (List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)> parts = new Dictionary<Material, (List<Vector3>, List<Vector3>, List<Vector2>, List<int>)>();
            public float uvPerMetre = .4f;

            public void Box(Material m, Vector3 centre, Vector3 size, Quaternion? rotation = null)
            {
                if (!parts.TryGetValue(m, out var p)) parts[m] = p = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<int>());
                var rot = rotation ?? Quaternion.identity;
                var h = size * .5f;
                var faces = new (Vector3 n, Vector3 u, Vector3 v, float w, float hh)[]
                {
                    (Vector3.forward, Vector3.right, Vector3.up, size.x, size.y), (Vector3.back, Vector3.left, Vector3.up, size.x, size.y),
                    (Vector3.right, Vector3.back, Vector3.up, size.z, size.y), (Vector3.left, Vector3.forward, Vector3.up, size.z, size.y),
                    (Vector3.up, Vector3.right, Vector3.back, size.x, size.z), (Vector3.down, Vector3.right, Vector3.forward, size.x, size.z),
                };
                foreach (var f in faces)
                {
                    var c = Vector3.Scale(f.n, h);
                    var du = Vector3.Scale(f.u, h); var dv = Vector3.Scale(f.v, h);
                    int b = p.v.Count;
                    var corners = new[] { c - du - dv, c + du - dv, c + du + dv, c - du + dv };
                    // World-scaled UVs so textures keep their real size on every element.
                    var wc = centre + rot * c;
                    for (int i = 0; i < 4; i++)
                    {
                        p.v.Add(centre + rot * corners[i]);
                        p.n.Add(rot * f.n);
                        float su = (i == 1 || i == 2 ? .5f : -.5f) * f.w, sv = (i >= 2 ? .5f : -.5f) * f.hh;
                        var axisU = rot * f.u; var axisV = rot * f.v;
                        p.uv.Add(new Vector2(Vector3.Dot(wc, axisU) + su, Vector3.Dot(wc, axisV) + sv) * uvPerMetre);
                    }
                    // Winding so Cross(e1, e2) points along the face normal (outward).
                    p.t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                }
            }

            /// <summary>Sloped quad (for mansard roofs), double sided not needed: outward only.</summary>
            public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                if (!parts.TryGetValue(m, out var p)) parts[m] = p = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<int>());
                var n = Vector3.Cross(b - a, d - a).normalized;
                int i0 = p.v.Count;
                foreach (var q in new[] { a, b, c, d }) { p.v.Add(q); p.n.Add(n); }
                float w = Vector3.Distance(a, b), h = Vector3.Distance(a, d);
                p.uv.AddRange(new[] { Vector2.zero, new Vector2(w, 0), new Vector2(w, h), new Vector2(0, h) }.Select(x => x * .5f));
                p.t.AddRange(new[] { i0, i0 + 1, i0 + 3, i0 + 1, i0 + 2, i0 + 3 });
            }

            public void Bake(GameObject owner, string name, bool collider)
            {
                foreach (var kv in parts)
                {
                    var go = new GameObject(kv.Key.name);
                    go.transform.SetParent(owner.transform, false);
                    var mesh = new Mesh { indexFormat = kv.Value.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16, name = $"{name} {kv.Key.name}" };
                    mesh.SetVertices(kv.Value.v); mesh.SetNormals(kv.Value.n); mesh.SetUVs(0, kv.Value.uv); mesh.SetTriangles(kv.Value.t, 0);
                    mesh.RecalculateTangents(); mesh.RecalculateBounds();
                    var path = $"{DreamMeshes.Folder}/Paris/{mesh.name}.asset";
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    AssetDatabase.DeleteAsset(path);
                    AssetDatabase.CreateAsset(mesh, path);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = kv.Key;
                    if (kv.Key == glassA || kv.Key == glassB || kv.Key == iron || kv.Key == frames) r.shadowCastingMode = ShadowCastingMode.Off;
                    if (collider && kv.Key == stone) go.AddComponent<MeshCollider>().sharedMesh = mesh;
                }
            }
        }

        // ---------------- buildings ----------------

        /// <summary>A façade's frame: boxes are given in (along, up, out) coordinates relative to the façade plane.</summary>
        struct Frame
        {
            public Vector3 origin; public Quaternion rot;
            public Vector3 P(float a, float y, float o) => origin + rot * new Vector3(a, y, o);
        }

        /// <summary>
        /// A Haussmann immeuble with façades on the street side and on both ends (so gaps never show a blank
        /// party wall). Ground floor 4.6 m, five floors of 3.15 m, balconies on floors 2 and 5, deep cornice,
        /// and a closed zinc mansard (steep street slope, set-back roof volume, dormers, chimneys).
        /// </summary>
        static GameObject Haussmann(string name, float width, float depth, int seed, bool cornerSide)
        {
            var r = new System.Random(seed);
            var kit = new Kit();
            const float ground = 4.6f, floorH = 3.15f;
            const int floors = 5;
            float top = ground + floors * floorH;            // cornice line
            float face = depth * .5f;

            kit.Box(stone, new Vector3(0, top * .5f, 0), new Vector3(width, top, depth));
            var front = new Frame { origin = new Vector3(0, 0, face), rot = Quaternion.identity };
            var leftEnd = new Frame { origin = new Vector3(-width * .5f, 0, 0), rot = Quaternion.Euler(0, -90, 0) };
            var rightEnd = new Frame { origin = new Vector3(width * .5f, 0, 0), rot = Quaternion.Euler(0, 90, 0) };
            Facade(kit, front, width, top, r, true);
            Facade(kit, leftEnd, depth, top, r, false);
            Facade(kit, rightEnd, depth, top, r, false);

            // Closed zinc mansard: sloped street face up to a set-back roof volume, with closed ends.
            const float mh = 3.6f, inset = 1.4f, lift = .35f;
            var body = new Vector3(width, mh, depth - inset);
            kit.Box(zinc, new Vector3(0, top + lift + mh * .5f, -inset * .5f), body);
            var a = new Vector3(-width * .5f, top + lift, face); var b = new Vector3(width * .5f, top + lift, face);
            var c = new Vector3(width * .5f, top + lift + mh, face - inset); var d = new Vector3(-width * .5f, top + lift + mh, face - inset);
            kit.Quad(zinc, a, b, c, d);
            var lowL = new Vector3(-width * .5f, top + lift, face - inset);
            var lowR = new Vector3(width * .5f, top + lift, face - inset);
            kit.Quad(zinc, lowL, a, d, d);    // close the wedge at each end (faces -x)
            kit.Quad(zinc, b, lowR, c, c);    // (faces +x)
            kit.Box(zinc, new Vector3(0, top + lift + mh + .25f, -inset * .5f), new Vector3(width - 1.2f, .5f, depth - inset - 1.2f)); // roof ridge
            int bays = Mathf.Max(3, Mathf.RoundToInt(width / 2.7f));
            float bay = width / bays;
            for (int i = 0; i < bays; i++)
            {
                float x = -width * .5f + bay * (i + .5f);
                kit.Box(zinc, new Vector3(x, top + 1.9f, face - .55f), new Vector3(1.2f, 2.1f, 1.3f));
                kit.Box(glassA, new Vector3(x, top + 1.85f, face + .12f), new Vector3(.7f, 1.3f, .06f));
                kit.Box(frames, new Vector3(x, top + 1.85f, face + .14f), new Vector3(.06f, 1.3f, .04f));
                kit.Box(trim, new Vector3(x, top + 3.05f, face - .45f), new Vector3(1.4f, .25f, 1.5f));
            }
            for (int k = 0; k < 2; k++)
                kit.Box(trim, new Vector3(-width * .35f + k * width * .7f, top + mh + 1.5f, -depth * .25f), new Vector3(.9f, 2.2f, 2.2f));

            var go = new GameObject(name);
            kit.Bake(go, name, collider: true);
            return go;
        }

        /// <summary>One Haussmann façade in a frame: rustication, openings, window bays, balconies, cornice.</summary>
        static void Facade(Kit kit, Frame f, float length, float top, System.Random r, bool main)
        {
            const float ground = 4.6f, floorH = 3.15f;
            const int floors = 5;
            void B(Material m, float a, float y, float o, float sa, float sy, float so) => kit.Box(m, f.P(a, y, o), new Vector3(sa, sy, so), f.rot);
            int bays = Mathf.Max(2, Mathf.RoundToInt(length / 2.7f));
            float bay = length / bays;
            for (float y = .6f; y < ground - .3f; y += .52f) B(trim, 0, y, .02f, length, .07f, .06f);   // rustication grooves
            B(trim, 0, ground, .12f, length, .32f, .26f);
            for (int fl = 1; fl <= floors; fl++) B(trim, 0, ground + fl * floorH - .1f, .07f, length, .16f, .16f);
            B(trim, 0, top + .15f, .45f, length, .45f, .95f);       // deep cornice
            B(trim, 0, top - .25f, .2f, length, .3f, .4f);

            int door = main ? r.Next(1, bays - 1) : -1;
            for (int i = 0; i < bays; i++)
            {
                float x = -length * .5f + bay * (i + .5f);
                bool isDoor = i == door;
                float ow = Mathf.Min(bay * .72f, 2.2f), oh = 3.6f;
                if (main || i % 2 == 0)
                {
                    B(isDoor ? doors : glassB, x, oh * .5f, .02f, ow, oh, .04f);
                    if (!isDoor) B(frames, x, oh * .5f, .05f, .06f, oh, .04f);
                    B(trim, x - ow * .5f - .1f, oh * .5f, .08f, .2f, oh, .16f);
                    B(trim, x + ow * .5f + .1f, oh * .5f, .08f, .2f, oh, .16f);
                    B(trim, x, oh + .22f, .05f, ow + .4f, .44f, .14f);
                    B(trim, x, oh + .5f, .07f, .34f, .5f, .16f);
                }
                for (int fl = 1; fl <= floors; fl++)
                {
                    float y0 = ground + (fl - 1) * floorH + .45f;
                    float ww = Mathf.Min(1.28f, bay * .5f), wh = fl == floors ? 2.0f : 2.35f;
                    float cy = y0 + wh * .5f;
                    B((i + fl) % 3 == 0 ? glassB : glassA, x, cy, .015f, ww, wh, .03f);
                    B(frames, x, cy, .04f, .06f, wh, .03f);
                    B(frames, x, y0 + wh * .78f, .04f, ww, .06f, .03f);
                    B(frames, x - ww * .5f, cy, .05f, .08f, wh, .05f);
                    B(frames, x + ww * .5f, cy, .05f, .08f, wh, .05f);
                    B(trim, x - ww * .5f - .12f, cy, .12f, .22f, wh + .1f, .24f);
                    B(trim, x + ww * .5f + .12f, cy, .12f, .22f, wh + .1f, .24f);
                    B(trim, x, y0 + wh + .12f, .06f, ww + .5f, .22f, .16f);
                    B(trim, x, y0 - .06f, .1f, ww + .4f, .12f, .24f);
                    if (fl == 1)
                    {
                        B(trim, x, y0 + wh + .42f, .12f, ww + .7f, .14f, .3f);
                        B(trim, x - ww * .5f - .1f, y0 + wh + .25f, .14f, .18f, .32f, .22f);
                        B(trim, x + ww * .5f + .1f, y0 + wh + .25f, .14f, .18f, .32f, .22f);
                    }
                    if (fl != 2 && fl != floors) Railing(kit, f, x, y0, .08f, ww + .2f, .9f, .12f);
                }
            }
            foreach (int fl in new[] { 2, floors })
            {
                float y = ground + (fl - 1) * floorH + .4f;
                B(trim, 0, y - .1f, .38f, length - .2f, .16f, .76f);
                for (int i = 0; i <= bays; i++) B(trim, -length * .5f + .3f + (length - .6f) * i / bays, y - .34f, .5f, .22f, .32f, .3f);
                Railing(kit, f, 0, y, .74f, length - .3f, 1.0f, .12f);
            }
        }

        /// <summary>Wrought-iron railing in a façade frame: rails plus thin balusters with a scroll rhythm.</summary>
        static void Railing(Kit kit, Frame f, float a, float y, float o, float length, float height, float spacing)
        {
            void B(float da, float dy, float sa, float sy, float so, Quaternion? extra = null) => kit.Box(iron, f.P(a + da, y + dy, o), new Vector3(sa, sy, so), f.rot * (extra ?? Quaternion.identity));
            B(0, height, length, .05f, .05f);
            B(0, .08f, length, .04f, .04f);
            B(0, height * .82f, length, .03f, .03f);
            int n = Mathf.FloorToInt(length / spacing);
            for (int i = 0; i <= n; i++)
            {
                float x = -length * .5f + length * i / n;
                B(x, height * .5f, .018f, height, .018f);
                if (i % 4 == 2) B(x, height * .45f, .16f, .16f, .02f, Quaternion.Euler(0, 0, 45));
            }
        }

        static bool ClearOfRoute(Vector3 centre, Vector3 along, Vector3 left, float width, float depth, float margin)
        {
            for (int i = -2; i <= 2; i++)
            for (int j = -1; j <= 1; j++)
            {
                var p = centre + along * (width * .5f * i / 2f) + left * (depth * .5f * j);
                if (route.DistanceTo(p) < margin) return false;
            }
            return true;
        }

        static bool ClearOfOthers(Vector3 c, float radius)
        {
            foreach (var f in footprints) if (Vector3.Distance(new Vector3(c.x, 0, c.z), new Vector3(f.c.x, 0, f.c.z)) < (f.r + radius) * .82f) return false;
            return true;
        }

        static bool IntrudesStreet(Vector3 centre, Vector3 bAlong, Vector3 bFacing, float width, float depth)
        {
            var (o, along, left) = Street(route);
            for (int i = -2; i <= 2; i++)
            for (int j = -2; j <= 2; j++)
            {
                var p = centre + bAlong * (width * .5f * i / 2f) + bFacing * (depth * .5f * j / 2f);
                var d = p - o;
                float u = Vector3.Dot(d, along), v = Vector3.Dot(d, left);
                if (u > -2 && u < StreetLength && Mathf.Abs(v) < StreetWidth * .5f - .2f) return true;
            }
            return false;
        }

        static void PlaceBuilding(Transform under, string name, Vector3 frontCentre, Vector3 facing, float width, float depth, bool checkRoute = true, bool? checkStreet = null)
        {
            var along = Vector3.Cross(Vector3.up, facing).normalized;   // building local +x
            var centre = frontCentre - facing * depth * .5f;
            float radius = Mathf.Max(width, depth) * .5f;
            if (checkRoute && !ClearOfRoute(centre, along, facing, width, depth, 6.2f)) return;
            if (!checkStreet.HasValue || checkStreet.Value)
                if (IntrudesStreet(centre, along, facing, width, depth)) return;   // keep the main street and its vista open
            if (!ClearOfOthers(centre, radius)) return;
            var flat = new Vector2(centre.x - route.points[0].x, centre.z - route.points[0].z).magnitude;
            if (flat < 46) return;   // never visible as a wall from the start
            var go = Haussmann(name, width, depth, rng.Next(), false);
            go.transform.SetParent(under, false);
            go.transform.SetPositionAndRotation(centre + Vector3.up * route.points[0].y, Quaternion.LookRotation(facing, Vector3.up));
            footprints.Add((centre, radius));
        }

        static void BuildStreetBuildings(Vector3 o, Vector3 along, Vector3 left)
        {
            var group = Child(parent, "Street Buildings");
            for (int side = -1; side <= 1; side += 2)
            {
                float u = -4, depth = 14;
                int k = 0;
                while (u < 74)   // the canyon ends here: further buildings would rise over the start area
                {
                    float w = 12 + (float)rng.NextDouble() * 5;
                    var front = o + along * (u + w * .5f) + left * side * StreetWidth * .5f;
                    PlaceBuilding(group.transform, $"Immeuble {(side < 0 ? "R" : "L")}{++k}", front, -left * side, w, depth, checkRoute: u < 70, checkStreet: false);
                    u += w + .05f;
                }
            }
        }

        /// <summary>The side street the route takes around the donut, lined with façades facing the route.</summary>
        static void BuildSideStreet(Vector3 o, Vector3 along, Vector3 left)
        {
            var group = Child(parent, "Side Street Buildings");
            int k = 0;
            for (float s = StreetStart + 6; s < StreetStart + 30; s += 12)   // ends where the shore opens (region 04)
            for (int side = -1; side <= 1; side += 2)
            {
                var p = route.Evaluate(s, out var f);
                var l = Vector3.Cross(f, Vector3.up).normalized;
                var front = p + l * side * 7.5f;
                PlaceBuilding(group.transform, $"Side Immeuble {++k}", front, -l * side, 12.5f, 13);
            }
            // The side street's own pavement, following the route.
            var pts = new List<Vector3>();
            for (float s = StreetStart - 2; s <= StreetStart + 32; s += 2) pts.Add(route.Beside(s, 0, .03f));
            var go = Child(group, "Side Street Pavement");
            go.transform.position = pts[0];
            go.AddComponent<MeshFilter>().sharedMesh = DreamMeshes.Ribbon("Paris Side Street", pts.Select(p => p - pts[0]).ToList(), 13, 0, 4, 6);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = pavement;
            pavement.SetTextureScale("_BaseMap", new Vector2(4, 4));
        }

        static void BuildStreetSurface(Vector3 o, Vector3 along, Vector3 left)
        {
            var group = Child(parent, "Street Surface");
            var kit = new Kit { uvPerMetre = .33f };
            var rot = Quaternion.LookRotation(along, Vector3.up);
            float len = StreetLength + 8, y = route.points[0].y;
            var mid = o + along * (len * .5f - 4) + Vector3.up * (y + .01f);
            // Kit works in local space: build around the origin, then place the group.
            kit.Box(pavement, Vector3.zero + Vector3.up * -.05f, new Vector3(StreetWidth, .1f, len));
            for (int side = -1; side <= 1; side += 2)
            {
                kit.Box(pavement, new Vector3(side * (StreetWidth * .5f - 1.2f), .06f, 0), new Vector3(2.4f, .14f, len));
                kit.Box(kerb, new Vector3(side * (StreetWidth * .5f - 2.45f), .07f, 0), new Vector3(.22f, .16f, len));
            }
            kit.Bake(group, "Paris Street", collider: false);
            group.transform.SetPositionAndRotation(mid, rot);
            // A cast-iron manhole cover, like the one in reference 03.
            var cover = Child(group, "Manhole Cover");
            cover.transform.localPosition = new Vector3(-2.2f, .006f, -len * .5f + 22);
            cover.transform.localScale = new Vector3(.9f, .02f, .9f);
            cover.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            cover.AddComponent<MeshRenderer>().sharedMaterial = Lit("Manhole Iron", new Color(.16f, .16f, .17f), .35f, .5f);
        }

        // ---------------- the donut ----------------

        static void BuildDonut(Vector3 at, Vector3 along, Vector3 left)
        {
            var group = Child(parent, "The Impossible Donut");
            const float R = 4.7f, r = 2.55f;
            MakeDoughTextures();
            // Dough: a slightly irregular, plump torus (fatter outside, flattened faces), standing upright.
            var doughMesh = DonutMesh("Donut Dough", R, r, 0, 0);
            var icingMesh = DonutMesh("Donut Glaze", R, r, .16f, 1);
            var donut = Child(group, "Donut");
            // Standing in the street, wedged between façades: axis along the street, a little lean and roll.
            donut.transform.SetPositionAndRotation(at + Vector3.up * (route.points[0].y + R + r * .9f - .25f),
                Quaternion.LookRotation(-along, Vector3.up) * Quaternion.Euler(0, 6, 4));
            var dGo = Child(donut, "Dough");
            dGo.AddComponent<MeshFilter>().sharedMesh = doughMesh;
            dGo.AddComponent<MeshRenderer>().sharedMaterial = dough;
            dGo.AddComponent<MeshCollider>().sharedMesh = doughMesh;
            var iGo = Child(donut, "Pink Glaze");
            iGo.AddComponent<MeshFilter>().sharedMesh = icingMesh;
            iGo.AddComponent<MeshRenderer>().sharedMaterial = icing;
            Sprinkles(donut, R, r);
        }

        /// <summary>
        /// Torus in the XY plane, facing +Z (the glaze side). kind 0 = dough, 1 = glaze shell covering the front
        /// with a wavy, dripping edge; the shell thins to nothing at its edge so it looks poured, not cut.
        /// </summary>
        static Mesh DonutMesh(string name, float R, float r, float offset, int kind)
        {
            int segU = 180, segV = 64;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            var dripRng = new System.Random(7);
            var drips = Enumerable.Range(0, 26).Select(_ => ((float)dripRng.NextDouble() * Mathf.PI * 2, .12f + (float)dripRng.NextDouble() * .3f, .03f + (float)dripRng.NextDouble() * .05f)).ToList();
            float Coverage(float u, float side)
            {
                // Glaze reaches past the front face on both inner and outer sides, with waves and drips.
                // Glaze stays on the front face; the golden dough shows round the rim and in the hole.
                float edge = .52f + .08f * Mathf.Sin(u * 7 + 1.3f) + .05f * Mathf.Sin(u * 17);
                foreach (var dr in drips)
                {
                    float du = Mathf.DeltaAngle(u * Mathf.Rad2Deg, dr.Item1 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    edge -= dr.Item2 * Mathf.Exp(-du * du / (dr.Item3 * dr.Item3));
                }
                return side - edge;   // > 0 means glazed
            }
            for (int i = 0; i <= segU; i++)
            {
                float u = i / (float)segU * Mathf.PI * 2;
                var outward = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0);
                for (int j = 0; j <= segV; j++)
                {
                    float v = j / (float)segV * Mathf.PI * 2;
                    // Cross-section: plumper on the outside, flatter on the faces; gentle irregularity.
                    float cr = r * (1 + .08f * Mathf.Cos(v)) * (1 + .03f * Mathf.Sin(u * 3 + v * 2) + .02f * Mathf.Sin(u * 11));
                    float faceSquash = Mathf.Lerp(1, .9f, Mathf.Abs(Mathf.Sin(v)));
                    var dir = outward * Mathf.Cos(v) + Vector3.forward * Mathf.Sin(v) * faceSquash;
                    float thickness = offset;
                    if (kind == 1)
                    {
                        float cov = Coverage(u, Mathf.Sin(v));      // sin(v) = 1 on the front face
                        thickness = offset * Mathf.SmoothStep(0, 1, cov / .07f) - .03f * (1 - Mathf.SmoothStep(0, 1, cov / .07f));
                    }
                    verts.Add(outward * R + dir * (cr + thickness));
                    uvs.Add(new Vector2(u / (Mathf.PI * 2) * 6, v / (Mathf.PI * 2)));
                }
            }
            for (int i = 0; i < segU; i++)
            for (int j = 0; j < segV; j++)
            {
                int p = i * (segV + 1) + j, q = (i + 1) * (segV + 1) + j;
                if (kind == 1)
                {
                    // Only keep glaze quads that are (at least partly) covered.
                    float u = (i + .5f) / segU * Mathf.PI * 2, v = (j + .5f) / segV * Mathf.PI * 2;
                    if (Coverage(u, Mathf.Sin(v)) < -.08f) continue;
                }
                tris.AddRange(new[] { p, p + 1, q, q, p + 1, q + 1 });
            }
            var m = new Mesh { indexFormat = IndexFormat.UInt32, name = name };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            // Flip if the winding came out inward.
            var n = m.normals; var vs = m.vertices;
            int outwardCount = 0;
            for (int k = 0; k < vs.Length; k += 97)
            {
                var ring = new Vector3(vs[k].x, vs[k].y, 0).normalized * R;
                if (Vector3.Dot(n[k], vs[k] - ring) > 0) outwardCount++; else outwardCount--;
            }
            if (outwardCount < 0) { var t = m.triangles; for (int k = 0; k < t.Length; k += 3) { int tmp = t[k + 1]; t[k + 1] = t[k + 2]; t[k + 2] = tmp; } m.triangles = t; m.RecalculateNormals(); }
            DreamMeshes.WeldNormals(m);   // no seam lines in the glossy glaze
            m.RecalculateTangents(); m.RecalculateBounds();
            var path = $"{DreamMeshes.Folder}/Paris/{name}.asset";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Fried-dough look: golden-brown faces, a pale ring round the middle, fine pores.</summary>
        static void MakeDoughTextures()
        {
            const int w = 1024, h = 256;
            var col = new Texture2D(w, h, TextureFormat.RGBA32, true);
            var heights = new float[w * h];
            var nr = new System.Random(3);
            var noise = new float[w * h];
            for (int i = 0; i < noise.Length; i++) noise[i] = (float)nr.NextDouble();
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float v = y / (float)h * Mathf.PI * 2;
                float equator = Mathf.Exp(-Mathf.Pow(Mathf.Cos(v) - 1, 2) / .05f) * .5f + Mathf.Exp(-Mathf.Pow(Mathf.Cos(v) + 1, 2) / .08f) * .35f;
                float n1 = Smooth(noise, w, h, x, y, 6), n2 = Smooth(noise, w, h, x, y, 2);
                var brown = Color.Lerp(new Color(.62f, .33f, .11f), new Color(.80f, .50f, .20f), n1);
                var pale = new Color(.95f, .84f, .60f);
                var c = Color.Lerp(brown, pale, Mathf.Clamp01(equator + (n1 - .5f) * .3f));
                c *= .92f + n2 * .14f;
                col.SetPixel(x, y, c);
                heights[y * w + x] = n2 * .6f + n1 * .4f - (noise[y * w + x] > .985f ? .5f : 0); // pores
            }
            col.Apply();
            Directory.CreateDirectory(DreamTextures.Folder);
            string cp = $"{DreamTextures.Folder}/Donut Dough_Albedo.png", np = $"{DreamTextures.Folder}/Donut Dough_Normal.png";
            File.WriteAllBytes(cp, col.EncodeToPNG());
            var nt = new Texture2D(w, h, TextureFormat.RGBA32, true, true);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float l = heights[y * w + (x - 1 + w) % w], rr = heights[y * w + (x + 1) % w];
                float d = heights[((y - 1 + h) % h) * w + x], u = heights[((y + 1) % h) * w + x];
                var n = new Vector3((l - rr) * 2.2f, (d - u) * 2.2f, 1).normalized;
                nt.SetPixel(x, y, new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f));
            }
            nt.Apply();
            File.WriteAllBytes(np, nt.EncodeToPNG());
            Object.DestroyImmediate(col); Object.DestroyImmediate(nt);
            AssetDatabase.ImportAsset(cp); AssetDatabase.ImportAsset(np);
            var ni = (TextureImporter)AssetImporter.GetAtPath(np); ni.textureType = TextureImporterType.NormalMap; ni.SaveAndReimport();
            dough.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(cp));
            dough.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(np));
            dough.SetFloat("_BumpScale", .9f);
            dough.EnableKeyword("_NORMALMAP");
            dough.SetColor("_BaseColor", Color.white);
            dough.SetFloat("_Smoothness", .28f);
        }

        static float Smooth(float[] n, int w, int h, int x, int y, int k)
        {
            float s = 0; int c = 0;
            for (int dy = -k; dy <= k; dy += Mathf.Max(1, k / 2))
            for (int dx = -k; dx <= k; dx += Mathf.Max(1, k / 2)) { s += n[((y + dy + h) % h) * w + (x + dx + w) % w]; c++; }
            return s / c;
        }

        /// <summary>Individual multicoloured sprinkles scattered over the glaze (one mesh per colour).</summary>
        static void Sprinkles(GameObject donut, float R, float r)
        {
            var colours = new[] { new Color(.98f, .92f, .86f), new Color(.95f, .24f, .22f), new Color(.98f, .78f, .12f), new Color(.20f, .55f, .95f), new Color(.25f, .75f, .35f), new Color(.98f, .50f, .15f), new Color(.45f, .18f, .12f) };
            var capsule = SprinkleMesh();   // 48 triangles: identical at this size, ~99% fewer than the built-in capsule
            var sr = new System.Random(11);
            var byColour = colours.Select(_ => new List<CombineInstance>()).ToList();
            for (int i = 0; i < 900; i++)
            {
                float u = (float)sr.NextDouble() * Mathf.PI * 2;
                float v = Mathf.Lerp(.35f, Mathf.PI - .35f, (float)sr.NextDouble());   // front face only (sin v > 0)
                if (Mathf.Sin(v) < .72f) continue;   // only on the glaze
                var outward = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0);
                var dir = outward * Mathf.Cos(v) + Vector3.forward * Mathf.Sin(v) * Mathf.Lerp(1, .9f, Mathf.Abs(Mathf.Sin(v)));
                float cr = r * (1 + .08f * Mathf.Cos(v)) * (1 + .03f * Mathf.Sin(u * 3 + v * 2) + .02f * Mathf.Sin(u * 11));
                var pos = outward * R + dir * (cr + .2f);
                var tangent = Vector3.Cross(dir, Vector3.forward).normalized;
                var rot = Quaternion.LookRotation(dir, Quaternion.AngleAxis((float)sr.NextDouble() * 360, dir) * tangent) * Quaternion.Euler(90, 0, 0);
                var m = Matrix4x4.TRS(pos, rot * Quaternion.Euler(0, 0, 90), new Vector3(.09f, .17f, .09f));
                byColour[sr.Next(colours.Length)].Add(new CombineInstance { mesh = capsule, transform = m });
            }
            for (int c = 0; c < colours.Length; c++)
            {
                var mesh = new Mesh { indexFormat = IndexFormat.UInt32, name = $"Sprinkles {c}" };
                mesh.CombineMeshes(byColour[c].ToArray(), true, true);
                var path = $"{DreamMeshes.Folder}/Paris/Sprinkles {c}.asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(mesh, path);
                var go = Child(donut, $"Sprinkles {c}");
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var rr = go.AddComponent<MeshRenderer>();
                rr.sharedMaterial = Lit($"Sprinkle {c}", colours[c], .62f);
                rr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static Mesh SprinkleMesh()
        {
            const int sides = 6;
            var v = new List<Vector3>(); var t = new List<int>();
            float[] ys = { -1f, -.75f, .75f, 1f };
            float[] rs = { .25f, .5f, .5f, .25f };
            for (int k = 0; k < ys.Length; k++)
                for (int i = 0; i < sides; i++) { float a = i * Mathf.PI * 2 / sides; v.Add(new Vector3(Mathf.Cos(a) * rs[k], ys[k], Mathf.Sin(a) * rs[k])); }
            v.Add(new Vector3(0, -1, 0)); v.Add(new Vector3(0, 1, 0));
            for (int k = 0; k < ys.Length - 1; k++)
                for (int i = 0; i < sides; i++)
                {
                    int a = k * sides + i, b = k * sides + (i + 1) % sides, c = a + sides, d = b + sides;
                    t.AddRange(new[] { a, c, b, b, c, d });
                }
            int bottom = v.Count - 2, top = v.Count - 1, last = (ys.Length - 1) * sides;
            for (int i = 0; i < sides; i++) { t.AddRange(new[] { bottom, i, (i + 1) % sides }); t.AddRange(new[] { top, last + (i + 1) % sides, last + i }); }
            var m = new Mesh { name = "Sprinkle" };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals();
            // Ensure outward winding.
            var n = m.normals; int outward = 0;
            for (int i = 0; i < v.Count; i++) outward += Vector3.Dot(n[i], v[i]) > 0 ? 1 : -1;
            if (outward < 0) { for (int i = 0; i < t.Count; i += 3) { int tmp = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = tmp; } m.SetTriangles(t, 0); m.RecalculateNormals(); }
            return m;
        }

        // ---------------- the Eiffel Tower ----------------

        /// <summary>
        /// Lattice silhouette at real scale (about 300 m), far down the street axis: four curved legs joined by
        /// arches, three platforms, X-braced faces and a slender top. Seen through haze, as in reference 03.
        /// </summary>
        static void BuildEiffelTower(Vector3 at, Vector3 along)
        {
            var kit = new Kit();
            float Half(float h) => h < 57 ? Mathf.Lerp(62, 36, h / 57) : h < 115 ? Mathf.Lerp(36, 18, (h - 57) / 58) : Mathf.Lerp(18, 4.5f, Mathf.Pow((h - 115) / 161, .8f)) * (h > 276 ? Mathf.Lerp(1, .3f, (h - 276) / 24) : 1);
            float leg(float h) => h < 115 ? Mathf.Lerp(16, 6, h / 115) : 4;   // leg width shrinks with height
            var corners = new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(-1, -1), new Vector2(1, -1) };
            const float step = 9;
            for (float h = 0; h < 296; h += step)
            {
                float h2 = Mathf.Min(h + step, 300), w1 = Half(h), w2 = Half(h2);
                for (int c = 0; c < 4; c++)
                {
                    // Corner member (leg) between bands.
                    var a = new Vector3(corners[c].x * w1, h, corners[c].y * w1);
                    var b = new Vector3(corners[c].x * w2, h2, corners[c].y * w2);
                    Beam(kit, a, b, h < 115 ? leg(h) * .35f : 1.4f);
                    // Face bracing: X between this corner and the next, and a horizontal band.
                    var n1 = new Vector3(corners[(c + 1) % 4].x * w1, h, corners[(c + 1) % 4].y * w1);
                    var n2 = new Vector3(corners[(c + 1) % 4].x * w2, h2, corners[(c + 1) % 4].y * w2);
                    if (h >= 57 || h < 4)
                    {
                        Beam(kit, a, n2, .5f);
                        Beam(kit, n1, b, .5f);
                    }
                    Beam(kit, a, n1, h % 27 < step ? 1.1f : .45f);
                }
            }
            // Ground-level arches between the legs.
            for (int c = 0; c < 4; c++)
            {
                var p0 = new Vector3(corners[c].x, 0, corners[c].y); var p1 = new Vector3(corners[(c + 1) % 4].x, 0, corners[(c + 1) % 4].y);
                Vector3 prev = Vector3.zero;
                for (int i = 0; i <= 16; i++)
                {
                    float t = i / 16f;
                    var flat = Vector3.Lerp(p0, p1, t) * Half(10);
                    var pt = flat + Vector3.up * (12 + Mathf.Sin(t * Mathf.PI) * 30);
                    if (i > 0) Beam(kit, prev, pt, 1.2f);
                    prev = pt;
                }
            }
            // Platforms and the top.
            foreach (var (h, size) in new[] { (57f, 75f), (115f, 40f), (276f, 12f) })
                kit.Box(tower, new Vector3(0, h, 0), new Vector3(size, 3, size));
            kit.Box(tower, new Vector3(0, 306, 0), new Vector3(1.2f, 22, 1.2f));
            var go = Child(parent, "Eiffel Tower (distant)");
            kit.Bake(go, "Eiffel Tower", collider: false);
            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = ShadowCastingMode.Off;
            go.transform.SetPositionAndRotation(at + Vector3.down * 2, Quaternion.LookRotation(along, Vector3.up) * Quaternion.Euler(0, 45, 0));
        }

        static void Beam(Kit kit, Vector3 a, Vector3 b, float thickness)
        {
            var d = b - a;
            if (d.sqrMagnitude < 1e-4f) return;
            kit.Box(tower, (a + b) * .5f, new Vector3(thickness, thickness, d.magnitude), Quaternion.LookRotation(d.normalized, Mathf.Abs(d.normalized.y) > .95f ? Vector3.forward : Vector3.up));
        }

        // ---------------- review viewpoints ----------------

        public static void AddViewpoints(GameObject views, DreamRoute route)
        {
            var (o, along, left) = Street(route);
            var donut = o + along * DonutAt + Vector3.up * 6;
            void Cine(string name, Vector3 from, Vector3 to, float fov)
            {
                var v = Child(views, name).AddComponent<DreamViewpoint>();
                v.kind = DreamViewpoint.Kind.Cinematic;
                v.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
                v.fieldOfView = fov;
            }
            Cine("C10 The impossible donut", o + along * 3 + left * 1.2f + Vector3.up * 1.7f, donut + Vector3.up * 2.5f, 38);
            Cine("C11 Through the hole", o + along * 10 + Vector3.up * 7.4f, o + along * 300 + Vector3.up * 34, 32);
            Cine("C12 Rooftops toward the tower", o + along * -6 + left * 9 + Vector3.up * 30, o + along * 200 + Vector3.up * 40, 50);
            var g1 = Child(views, "G11 Entering Paris").AddComponent<DreamViewpoint>();
            g1.kind = DreamViewpoint.Kind.Gameplay; g1.routeDistance = StreetStart + 2;
            // Facing straight down the street at the donut, then the side street.
            route.Evaluate(StreetStart + 8, out var f8);
            var g2 = Child(views, "G12 The donut blocks the street").AddComponent<DreamViewpoint>();
            g2.kind = DreamViewpoint.Kind.Gameplay; g2.routeDistance = StreetStart + 8;
            g2.headingOffset = Vector3.SignedAngle(new Vector3(f8.x, 0, f8.z), along, Vector3.up);
            var g3 = Child(views, "G13 Around the donut").AddComponent<DreamViewpoint>();
            g3.kind = DreamViewpoint.Kind.Gameplay; g3.routeDistance = StreetStart + 26;
        }
    }
}
