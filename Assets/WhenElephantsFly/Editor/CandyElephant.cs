using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using WhenElephantsFly.Flight;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Restyles the scene's elephant as a gummy-candy elephant on Rebuild World (Assets/Elephant is not touched):
    /// gummy character materials on the body and the long wing-ears (ears more translucent, inner side a lighter tone),
    /// glossy candy eyes on the eye bones so the face stays readable, softer ear springs, a jelly squash and the birds.
    /// </summary>
    public static class CandyElephant
    {
        const string Mats = DreamWorldBuilder.Root + "/Materials/Candy Elephant";

        /// <summary>Candidate candy colours: (edge where light passes through, deep core).</summary>
        public static readonly (string name, Color edge, Color deep)[] Colours =
        {
            ("Amber", new Color(1f, .74f, .26f), new Color(.80f, .30f, .02f)),
            ("Cherry", new Color(1f, .36f, .30f), new Color(.60f, .02f, .06f)),
            ("Emerald", new Color(.45f, 1f, .55f), new Color(.02f, .42f, .16f)),
            ("Cobalt", new Color(.38f, .62f, 1f), new Color(.03f, .12f, .62f)),
            ("Powder", new Color(.80f, .86f, .97f), new Color(.30f, .38f, .56f)),
        };
        /// <summary>The colour chosen: a soft blue-grey baby elephant with pink inner ears, for the circus costume.</summary>
        public const string Chosen = "Powder";

        /// <summary>Inner-ear colours (edge, deep): a lighter tone of the candy, or blush pink for the blue-grey baby.</summary>
        static (Color edge, Color deep) Inner((string name, Color edge, Color deep) c) => c.name == "Powder"
            ? (new Color(1f, .80f, .78f), new Color(.88f, .44f, .48f))
            : (Color.Lerp(c.edge, Color.white, .2f), Color.Lerp(c.edge, c.deep, .45f));

        public static void Apply(SkinnedMeshRenderer body, ElephantFlight flight, GameObject systems, string colour = Chosen)
        {
            if (!body) return;
            if (!AssetDatabase.IsValidFolder(Mats)) AssetDatabase.CreateFolder(DreamWorldBuilder.Root + "/Materials", "Candy Elephant");
            var shader = Shader.Find("WhenElephantsFly/Gummy Character");
            var original = body.sharedMaterial;
            var skinTex = original && original.HasProperty("_BaseMap") ? original.GetTexture("_BaseMap") : null;
            var c = Colours.First(x => x.name == colour);

            var bodyMat = DreamWorldBuilder.Material($"{Mats}/Candy Elephant Body.mat", shader);
            SetGummy(bodyMat, c.edge, c.deep, transmission: 2.2f, thickness: 1.5f, glow: .3f, wobble: .01f);
            bodyMat.SetTexture("_DetailMap", skinTex);
            bodyMat.SetFloat("_DetailStrength", .62f);

            // Ears: thinner, so more light comes through and the edges glow (beautiful against the sky).
            var earMat = DreamWorldBuilder.Material($"{Mats}/Candy Elephant Ear.mat", shader);
            SetGummy(earMat, Color.Lerp(c.edge, Color.white, .04f), Color.Lerp(c.deep, c.edge, .25f), transmission: 2.9f, thickness: 2.4f, glow: .5f, wobble: .02f);
            earMat.SetTexture("_DetailMap", skinTex);
            earMat.SetFloat("_DetailStrength", .45f);
            var earInner = DreamWorldBuilder.Material($"{Mats}/Candy Elephant Ear Inner.mat", shader);
            var inner = Inner(c);
            SetGummy(earInner, inner.edge, inner.deep, transmission: 3.2f, thickness: 2.6f, glow: .55f, wobble: .02f);
            var pink = AssetDatabase.LoadAssetAtPath<Material>(DreamWorldBuilder.Root + "/Materials/Ear Inner Pink.mat");
            if (pink && pink.HasProperty("_BaseMap")) earInner.SetTexture("_DetailMap", pink.GetTexture("_BaseMap"));   // its veins
            earInner.SetFloat("_DetailStrength", .35f);

            body.sharedMaterial = bodyMat;
            foreach (var ear in body.transform.parent.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.name.StartsWith("Ear Wing")))
                ear.sharedMaterials = new[] { earMat, earInner };

            AddEyes(body);
            AddCostume(body);

            // A softer, floppier feel (same controls): big ears that stay big at rest, lag more and flop more;
            // the trunk sways a little more.
            if (flight)
            {
                if (flight.ears)
                {
                    var ears = flight.ears;
                    ears.tipFrequency = 1.8f; ears.damping = .38f; ears.flutter = .26f;
                    ears.restLength = .64f; ears.restWidth = .98f; ears.hangDroop = 80; ears.hangCurl = 4; ears.idleFan = 16;
                    EditorUtility.SetDirty(ears);
                }
                flight.trunkSway = 12;
                var jiggle = body.transform.parent.GetComponent<CandyJiggle>() ?? body.transform.parent.gameObject.AddComponent<CandyJiggle>();
                jiggle.flight = flight;
                EditorUtility.SetDirty(flight);
            }
            // The flock that keeps the flying elephant company.
            if (flight && systems)
            {
                var root = DreamWorldBuilder.Child(systems, "Flight Birds (companions)");
                var birds = root.AddComponent<FlightBirds>();
                birds.flight = flight;
                var lit = Shader.Find("Universal Render Pipeline/Lit");
                birds.bodyMaterials = new[] { ("Lemon", new Color(1f, .86f, .1f)), ("Turquoise", new Color(.05f, .76f, .8f)), ("Cherry", new Color(.85f, .08f, .14f)),
                                              ("White", new Color(.97f, .97f, .95f)), ("Cobalt", new Color(.06f, .22f, .92f)) }
                    .Select(x => { var m = DreamWorldBuilder.Material($"{Mats}/Bird {x.Item1}.mat", lit); m.SetColor("_BaseColor", x.Item2); m.SetFloat("_Smoothness", .55f); m.SetFloat("_Cull", 0); EditorUtility.SetDirty(m); return m; })
                    .ToArray();
            }
            foreach (var m in new[] { bodyMat, earMat, earInner }) EditorUtility.SetDirty(m);
            Debug.Log($"DREAM_CANDY elephant restyled: {colour} gummy, candy eyes, softer ears");
        }

        /// <summary>Restyle the elephant in the open scene (colour, eyes, costume, ear feel) without a full rebuild.
        /// The broader ear shape itself comes from <see cref="EarWingBuilder"/>, so it needs Rebuild World.</summary>
        [MenuItem("DigiPhant/When Elephants Fly/Apply Elephant Look")]
        static void ApplyToOpenScene()
        {
            var flight = Object.FindAnyObjectByType<ElephantFlight>();
            var body = flight ? flight.travel.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "Elephant_mesh") : null;
            if (!body) { Debug.LogWarning("DREAM_CANDY no elephant in the open scene (Rebuild World first)"); return; }
            Apply(body, flight, null);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(body.gameObject.scene);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Recolour the existing candy materials (for comparing colours without a rebuild).</summary>
        public static void Recolour(string colour)
        {
            var c = Colours.First(x => x.name == colour);
            var b = AssetDatabase.LoadAssetAtPath<Material>($"{Mats}/Candy Elephant Body.mat");
            var e = AssetDatabase.LoadAssetAtPath<Material>($"{Mats}/Candy Elephant Ear.mat");
            var i = AssetDatabase.LoadAssetAtPath<Material>($"{Mats}/Candy Elephant Ear Inner.mat");
            if (b) { b.SetColor("_BaseColor", c.edge); b.SetColor("_DeepColor", c.deep); }
            if (e) { e.SetColor("_BaseColor", Color.Lerp(c.edge, Color.white, .04f)); e.SetColor("_DeepColor", Color.Lerp(c.deep, c.edge, .25f)); }
            if (i) { var inner = Inner(c); i.SetColor("_BaseColor", inner.edge); i.SetColor("_DeepColor", inner.deep); }
        }

        static void SetGummy(Material m, Color edge, Color deep, float transmission, float thickness, float glow, float wobble)
        {
            m.SetColor("_BaseColor", edge);
            m.SetColor("_DeepColor", deep);
            m.SetFloat("_Transmission", transmission);
            m.SetFloat("_TransmissionPower", 3);
            m.SetFloat("_ThicknessPower", thickness);
            m.SetFloat("_Glow", glow);
            m.SetFloat("_Wrap", .7f);
            m.SetFloat("_Smoothness", .86f);
            m.SetFloat("_Reflection", .7f);   // controlled: readable, not a mirror
            m.SetFloat("_SugarScale", 160);
            m.SetFloat("_SugarBump", .04f);   // the faintest surface imperfection
            m.SetFloat("_Sparkle", .25f);
            m.SetColor("_RimColor", new Color(1f, .96f, .88f));
            m.SetFloat("_RimStrength", .42f);
            m.SetFloat("_Wobble", wobble);
        }

        static Transform Bone(SkinnedMeshRenderer body, string name) => body.bones.FirstOrDefault(b => b && b.name == name);

        /// <summary>The way the face looks (head toward the trunk root), level.</summary>
        static Vector3 Forward(SkinnedMeshRenderer body)
        {
            var head = Bone(body, "elephant_Head_bone"); var trunk = Bone(body, "elephant_Trunk1_bone");
            var f = head && trunk ? Vector3.ProjectOnPlane(trunk.position - head.position, Vector3.up) : Vector3.zero;
            return f.sqrMagnitude > 1e-4f ? f.normalized : body.transform.parent.forward;
        }

        /// <summary>Big cartoon eyes on the eye bones (they follow the head): white, blue iris, pupil, two catch-lights.</summary>
        static void AddEyes(SkinnedMeshRenderer body)
        {
            var white = Lit("Candy Eye White", new Color(.98f, .98f, .97f), .9f);
            var iris = Lit("Candy Eye Iris", new Color(.24f, .54f, .93f), .93f);
            var pupil = Lit("Candy Eye", new Color(.03f, .02f, .05f), .96f);
            var shine = DreamWorldBuilder.Material($"{Mats}/Candy Eye Shine.mat", Shader.Find("Universal Render Pipeline/Unlit"));
            shine.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(shine);
            var sphere = SphereMesh();
            var forward = Forward(body);
            const float D = .22f;   // eye height, metres
            foreach (var side in new[] { "l", "r" })
            {
                var eye = Bone(body, $"elephant_{side}_Eye_bone");
                if (!eye) continue;
                var nub = eye.Find($"elephant_{side}_Eye-nub_bone");
                var outward = nub ? (nub.position - eye.position).normalized : (side == "l" ? Vector3.left : Vector3.right);
                var look = (outward + forward * 1.3f).normalized;   // cartoon eyes look ahead, not out to the side
                var centre = eye.position + outward * .05f;
                var rot = Quaternion.LookRotation(look, Vector3.up);
                var g = Holder("Candy Eye", eye, centre, rot);
                Piece("White", g, sphere, white, centre, rot, new Vector3(D * .86f, D, D * .7f));
                Piece("Iris", g, sphere, iris, centre + look * D * .27f, rot, new Vector3(D * .56f, D * .66f, D * .16f));
                Piece("Pupil", g, sphere, pupil, centre + look * D * .32f, rot, new Vector3(D * .3f, D * .38f, D * .08f));
                var side3 = Vector3.Cross(Vector3.up, look).normalized;
                Piece("Shine", g, sphere, shine, centre + look * D * .38f + Vector3.up * D * .14f - side3 * D * .08f, rot, Vector3.one * D * .15f, false);
                Piece("Shine Small", g, sphere, shine, centre + look * D * .37f - Vector3.up * D * .1f + side3 * D * .09f, rot, Vector3.one * D * .07f, false);
            }
        }

        /// <summary>
        /// The circus costume: a little floppy yellow felt hat with a pom-pom on the crown (between the ears) and a
        /// red-and-yellow ruffled collar round the neck. Both are fitted to the posed mesh and follow their bones;
        /// a <see cref="CostumeWobble"/> gives them cartoon follow-through.
        /// </summary>
        static void AddCostume(SkinnedMeshRenderer body)
        {
            var head = Bone(body, "elephant_Head_bone"); var neck = Bone(body, "elephant_Neck_bone");
            if (!head) return;
            var fwd = Forward(body); var right = Vector3.Cross(Vector3.up, fwd).normalized;
            var mesh = body.sharedMesh; var weights = mesh.boneWeights;
            var baked = new Mesh(); body.BakeMesh(baked, true);
            var toWorld = Matrix4x4.TRS(body.transform.position, body.transform.rotation, Vector3.one);
            var posed = baked.vertices; Object.DestroyImmediate(baked);
            var used = new HashSet<int>(mesh.triangles);   // not the cut-away ear vertices
            var world = used.Select(i => toWorld.MultiplyPoint3x4(posed[i])).ToList();
            int headIndex = System.Array.IndexOf(body.bones, head);
            var yellow = Lit("Circus Yellow", new Color(1f, .80f, .16f), .3f);
            var red = Lit("Circus Red", new Color(.86f, .10f, .14f), .38f);

            // ---- hat on the crown ----
            var headPts = used.Where(i => weights[i].boneIndex0 == headIndex && weights[i].weight0 > .6f)
                              .Select(i => toWorld.MultiplyPoint3x4(posed[i])).ToList();
            if (headPts.Count > 0)
            {
                var lateral = headPts.Select(p => Mathf.Abs(Vector3.Dot(p - head.position, right))).OrderBy(x => x).ToList();
                float headWidth = 2 * lateral[lateral.Count * 9 / 10];
                var crown = headPts.Where(p => Mathf.Abs(Vector3.Dot(p - head.position, right)) < headWidth * .12f)
                                   .DefaultIfEmpty(head.position).OrderByDescending(p => p.y).First();
                float baseR = Mathf.Clamp(headWidth * .17f, .08f, .5f);
                // Jaunty: leaning to one side and a touch forward.
                var rot = Quaternion.AngleAxis(-14, fwd) * Quaternion.AngleAxis(8, right) * Quaternion.LookRotation(fwd, Vector3.up);
                var hat = Holder("Circus Hat", head, crown - Vector3.up * baseR * .3f, rot);
                var hatMesh = HatMesh(baseR, baseR * 2.6f, out var tip);
                Piece("Felt", hat, null, yellow, hat.position, hat.rotation, Vector3.one).GetComponent<MeshFilter>().sharedMesh = hatMesh;
                Piece("Pom-pom", hat, SphereMesh(), red, hat.TransformPoint(tip), hat.rotation, Vector3.one * baseR * .55f);
                var wobble = hat.gameObject.AddComponent<CostumeWobble>();
                wobble.lean = 1.6f; wobble.idleSway = 3;
            }

            // ---- ruffled collar at the narrowest part of the neck ----
            if (neck)
            {
                var axis = head.position - neck.position;
                float len = axis.magnitude;
                axis = len > 1e-4f ? axis / len : fwd;
                float slab = Mathf.Max(.05f, len * .08f);
                List<Vector3> Slab(Vector3 c) => world.Where(p => Mathf.Abs(Vector3.Dot(p - c, axis)) < slab).ToList();
                float bestR = float.MaxValue, bestT = .5f;
                for (float t = .1f; t <= .91f; t += .1f)
                {
                    var c = Vector3.Lerp(neck.position, head.position, t);
                    var d = Slab(c).Select(p => Vector3.ProjectOnPlane(p - c, axis).magnitude).OrderBy(x => x).ToList();
                    if (d.Count < 12) continue;
                    float r = d[d.Count / 2];
                    if (r < bestR) { bestR = r; bestT = t; }
                }
                var line = Vector3.Lerp(neck.position, head.position, bestT);
                var pts = Slab(line);
                if (pts.Count >= 12)
                {
                    var centroid = pts.Aggregate(Vector3.zero, (s, p) => s + p) / pts.Count;
                    var centre = line + Vector3.ProjectOnPlane(centroid - line, axis);
                    var rot = Quaternion.LookRotation(axis, Mathf.Abs(Vector3.Dot(axis, Vector3.up)) > .95f ? fwd : Vector3.up);
                    var collar = Holder("Circus Collar", neck, centre, rot);
                    var local = pts.Select(p => collar.InverseTransformPoint(p)).Select(p => new Vector2(p.x, p.y)).ToList();
                    float Pct(IEnumerable<float> xs, float q) { var l = xs.OrderBy(x => x).ToList(); return l.Count > 0 ? l[Mathf.Min(l.Count - 1, (int)(l.Count * q))] : 0; }
                    float rx = Pct(local.Where(p => Mathf.Abs(p.y) < Mathf.Abs(p.x)).Select(p => Mathf.Abs(p.x)), .9f);
                    float ry = Pct(local.Where(p => Mathf.Abs(p.y) >= Mathf.Abs(p.x)).Select(p => Mathf.Abs(p.y)), .9f);
                    if (rx <= 0) rx = ry; if (ry <= 0) ry = rx;
                    rx *= 1.04f; ry *= 1.04f;
                    var ruff = RuffMesh(rx, ry, Mathf.Min(rx, ry) * .42f, 12);
                    var piece = Piece("Ruff", collar, null, red, collar.position, collar.rotation, Vector3.one);
                    piece.GetComponent<MeshFilter>().sharedMesh = ruff;
                    piece.GetComponent<MeshRenderer>().sharedMaterials = new[] { red, yellow };
                    var wobble = collar.gameObject.AddComponent<CostumeWobble>();
                    wobble.lean = .5f; wobble.maxAngle = 7; wobble.idleSway = 0;
                }
            }
        }

        /// <summary>Felt cone (base on y = 0, metres) with a soft rolled cuff, crumpled sides and a tip that flops over.</summary>
        static Mesh HatMesh(float baseR, float height, out Vector3 tip)
        {
            const int Rings = 36, Seg = 40;
            const float Cuff = .16f;
            Vector3 Centre(float u) => new Vector3(height * .42f * Mathf.Pow(u, 2.4f), height * (u - .35f * u * u * u), 0);
            var v = new List<Vector3>(); var tris = new List<int>();
            for (int i = 0; i <= Rings; i++)
            {
                float u = i / (float)Rings;
                var c = Centre(u);
                var tangent = (Centre(Mathf.Min(1, u + .01f)) - Centre(Mathf.Max(0, u - .01f))).normalized;
                var normal = new Vector3(tangent.y, -tangent.x, 0);
                float k = Mathf.Max(0, (u - Cuff) / (1 - Cuff));
                float r = u < Cuff ? baseR * (1.04f + .1f * Mathf.Sin(Mathf.PI * u / Cuff)) : baseR * (.98f * Mathf.Pow(1 - k, 1.15f) + .05f);
                for (int j = 0; j <= Seg; j++)
                {
                    float a = j / (float)Seg * Mathf.PI * 2;
                    float crumple = u < Cuff ? 1 : 1 + .05f * Mathf.Sin(3 * a + 7 * u) * Mathf.Sin(Mathf.PI * k);
                    v.Add(c + r * crumple * (Mathf.Cos(a) * normal + Mathf.Sin(a) * Vector3.forward));
                }
            }
            int W = Seg + 1;
            for (int i = 0; i < Rings; i++)
                for (int j = 0; j < Seg; j++)
                {
                    int a = i * W + j, b = (i + 1) * W + j, c = i * W + j + 1, d = (i + 1) * W + j + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(c); tris.Add(b); tris.Add(d);
                }
            // Base cap (hidden in the head, but never see-through).
            int capCentre = v.Count;
            v.Add(Vector3.zero);
            for (int j = 0; j <= Seg; j++) v.Add(v[j]);
            for (int j = 0; j < Seg; j++) { tris.Add(capCentre); tris.Add(capCentre + 1 + j); tris.Add(capCentre + 2 + j); }
            var mesh = new Mesh { name = "Circus Hat" };
            mesh.SetVertices(v); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            // Outward, whatever the winding came out as.
            var n = mesh.normals;
            float facing = 0;
            for (int i = W; i < capCentre; i++) facing += Vector3.Dot(n[i], v[i] - Centre(i / W / (float)Rings));
            if (facing < 0) { for (int t = 0; t < tris.Count; t += 3) (tris[t + 1], tris[t + 2]) = (tris[t + 2], tris[t + 1]); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); n = mesh.normals; }
            for (int i = 0; i <= Rings; i++) { var avg = (n[i * W] + n[i * W + Seg]).normalized; n[i * W] = n[i * W + Seg] = avg; }   // no seam
            mesh.normals = n;
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            tip = Centre(1);
            return DreamMeshes.StoreAsset(mesh, $"{DreamMeshes.Folder}/Circus Hat.asset");
        }

        /// <summary>
        /// Ruffled collar in the XY plane round an elliptical neck (radii rx, ry), flaring back (−z) over the shoulders
        /// in wavy lobes. Submesh 0 red, 1 the yellow stripe on each lobe. Two-sided with a little thickness.
        /// </summary>
        static Mesh RuffMesh(float rx, float ry, float width, int lobes)
        {
            int perLobe = 12, seg = lobes * perLobe, rings = 5;
            var v = new List<Vector3>();
            for (int j = 0; j <= seg; j++)
            {
                float a = j / (float)seg * Mathf.PI * 2;
                float wave = Mathf.Sin(a * lobes);
                for (int i = 0; i < rings; i++)
                {
                    float s = i / (float)(rings - 1);
                    float grow = width * s * (1 + .12f * wave);
                    float z = -width * .5f * s + width * .32f * s * wave;
                    v.Add(new Vector3(Mathf.Cos(a) * (rx + grow), Mathf.Sin(a) * (ry + grow), z));
                }
            }
            var subs = new[] { new List<int>(), new List<int>() };
            for (int j = 0; j < seg; j++)
            {
                var list = subs[j % perLobe < perLobe * 2 / 3 ? 0 : 1];
                for (int i = 0; i < rings - 1; i++)
                {
                    int a = j * rings + i, b = a + 1, c = a + rings, d = c + 1;
                    list.Add(a); list.Add(b); list.Add(c);
                    list.Add(c); list.Add(b); list.Add(d);
                }
            }
            var tmp = new Mesh();
            tmp.SetVertices(v); tmp.subMeshCount = 2; tmp.SetTriangles(subs[0], 0); tmp.SetTriangles(subs[1], 1);
            tmp.RecalculateNormals();
            var n = tmp.normals;
            Object.DestroyImmediate(tmp);
            // Back layer: offset behind the front, normals flipped, winding reversed.
            int count = v.Count;
            float thick = width * .04f;
            var all = new List<Vector3>(v); var normals = new List<Vector3>(n);
            for (int i = 0; i < count; i++) { all.Add(v[i] - n[i] * thick); normals.Add(-n[i]); }
            var mesh = new Mesh { name = "Circus Collar" };
            mesh.SetVertices(all); mesh.SetNormals(normals);
            mesh.subMeshCount = 2;
            for (int sm = 0; sm < 2; sm++)
            {
                var both = new List<int>(subs[sm]);
                for (int t = 0; t < subs[sm].Count; t += 3) { both.Add(subs[sm][t] + count); both.Add(subs[sm][t + 2] + count); both.Add(subs[sm][t + 1] + count); }
                mesh.SetTriangles(both, sm);
            }
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            return DreamMeshes.StoreAsset(mesh, $"{DreamMeshes.Folder}/Circus Collar.asset");
        }

        static Mesh SphereMesh()
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var sphere = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);
            return sphere;
        }

        static Material Lit(string name, Color colour, float smoothness)
        {
            var m = DreamWorldBuilder.Material($"{Mats}/{name}.mat", Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A fresh child of the bone, at world scale 1 (so its pieces are sized in metres); replaces an old one.</summary>
        static Transform Holder(string name, Transform bone, Vector3 position, Quaternion rotation)
        {
            var old = bone.Find(name); if (old) Object.DestroyImmediate(old.gameObject);
            var t = new GameObject(name).transform;
            t.SetParent(bone, false);
            t.SetPositionAndRotation(position, rotation);
            var s = bone.lossyScale;
            t.localScale = new Vector3(1 / Mathf.Max(1e-4f, s.x), 1 / Mathf.Max(1e-4f, s.y), 1 / Mathf.Max(1e-4f, s.z));
            return t;
        }

        static Transform Piece(string name, Transform holder, Mesh mesh, Material mat, Vector3 position, Quaternion rotation, Vector3 size, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(holder, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }
    }
}
