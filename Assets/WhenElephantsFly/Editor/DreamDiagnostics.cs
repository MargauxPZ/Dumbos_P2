using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>Batch diagnostics for generated objects (bounds, triangle counts, materials, normals).</summary>
    public static class DreamDiagnostics
    {
        /// <summary>
        /// Close-up stills of both ends of the glass river (where it rises behind the start and where it
        /// pours into the meadow lagoon), from temporary viewpoints that are removed again afterwards.
        /// </summary>
        [MenuItem("DigiPhant/When Elephants Fly/Diagnostics/Capture River Ends")]
        public static void CaptureRiverEnds()
        {
            var river = GameObject.Find("Glass River (route guide)");
            var temp = new System.Collections.Generic.List<GameObject>();
            void View(string name, Vector3 at, Vector3 from, float fov)
            {
                var go = new GameObject("ZZ " + name);
                go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                var v = go.AddComponent<DreamViewpoint>();
                v.kind = DreamViewpoint.Kind.Cinematic;
                v.fieldOfView = fov;
                temp.Add(go);
            }
            var liquid = river.transform.Find("Liquid").GetComponent<MeshFilter>();
            var lv = liquid.sharedMesh.vertices;
            var mouth = liquid.transform.TransformPoint(lv[lv.Length - 7]);
            var spring = liquid.transform.TransformPoint(lv[6]);
            var fm = Vector3.ProjectOnPlane(mouth - liquid.transform.TransformPoint(lv[lv.Length - 7 - 13 * 30]), Vector3.up).normalized;
            var fs = Vector3.ProjectOnPlane(liquid.transform.TransformPoint(lv[6 + 13 * 30]) - spring, Vector3.up).normalized;
            View("River mouth (side)", mouth, mouth + Quaternion.Euler(0, 110, 0) * fm * 14 + Vector3.up * 4, 50);
            View("River mouth (along)", mouth, mouth - fm * 22 + Vector3.up * 3, 50);
            View("River spring (looking back)", spring, spring + fs * 14 + Vector3.up * 2.5f, 50);
            var route = Object.FindAnyObjectByType<DreamRoute>();
            var top = route.Evaluate(8, out var f8);
            View("Start from above", top, top + Vector3.up * 60 - f8 * 2, 55);
            var r19 = route.Evaluate(19, out var f19);
            View("Walk-through ring", r19 + Vector3.up * 2, r19 - f19 * 16 + Quaternion.Euler(0, 90, 0) * f19 * 5 + Vector3.up * 3, 55);
            try { DreamCapture.Capture("river-ends", 1280, 2, v => v.name.StartsWith("ZZ ")); }
            finally { foreach (var g in temp) Object.DestroyImmediate(g); }
            Debug.Log("DREAM_RIVER_CAPTURE done");
        }

        /// <summary>Lists everything the glass river banks pass through (each bank is sampled ring by ring).</summary>
        [MenuItem("DigiPhant/When Elephants Fly/Diagnostics/River Bank Overlaps")]
        public static void RiverBankOverlaps()
        {
            Physics.SyncTransforms();
            var river = GameObject.Find("Glass River (route guide)");
            int found = 0;
            foreach (var bankName in new[] { "Glass Bank Left", "Glass Bank Right" })
            {
                var mf = river.transform.Find(bankName).GetComponent<MeshFilter>();
                var v = mf.sharedMesh.vertices;
                const int ring = 29;
                var hits = new System.Collections.Generic.Dictionary<string, (int first, int last, Vector3 at)>();
                for (int r = 0; r + ring <= v.Length; r += ring)
                {
                    var c = Vector3.zero;
                    for (int j = 0; j < ring - 1; j++) c += v[r + j];
                    c = mf.transform.TransformPoint(c / (ring - 1));
                    foreach (var col in Physics.OverlapSphere(c, .42f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (col.transform.IsChildOf(river.transform) || col.name.Contains("Ground")) continue;
                        string key = col.name + " @" + col.transform.position;
                        hits[key] = hits.TryGetValue(key, out var h) ? (h.first, r / ring, h.at) : (r / ring, r / ring, c);
                    }
                }
                foreach (var kv in hits) { found++; Debug.Log($"DREAM_BANK_OVERLAP {bankName} x '{kv.Key}' rings {kv.Value.first}-{kv.Value.last} at {kv.Value.at}"); }
            }
            Debug.Log($"DREAM_BANK_OVERLAP total {found}");
        }

        public static void RiverBankOverlapsFromCommandLine()
        {
            EditorSceneManager.OpenScene(DreamWorldBuilder.ScenePath, OpenSceneMode.Single);
            RiverBankOverlaps();
        }

        public static void CaptureRiverEndsFromCommandLine()
        {
            EditorSceneManager.OpenScene(DreamWorldBuilder.ScenePath, OpenSceneMode.Single);
            CaptureRiverEnds();
        }

        /// <summary>Close-ups of the dream elephant (side, three-quarter front, behind) for checking its ears.</summary>
        [MenuItem("DigiPhant/When Elephants Fly/Diagnostics/Capture Elephant Close-ups")]
        public static void CaptureElephant()
        {
            var locomotion = Object.FindAnyObjectByType<DigiPhant.DigiPhantLocomotion>();
            var travel = locomotion.travelRoot;
            var cam = Camera.main;
            var lighting = Object.FindAnyObjectByType<SpatialLighting>();
            if (lighting) lighting.ApplyAt(travel.position);
            var savedPos = cam.transform.position; var savedRot = cam.transform.rotation; float savedFov = cam.fieldOfView;
            string dir = System.IO.Path.Combine(System.IO.Directory.GetParent(Application.dataPath).FullName, "Captures", "elephant-ears");
            System.IO.Directory.CreateDirectory(dir);
            var head = travel.position + Vector3.up * 2.6f + travel.forward * 1.2f;
            // The ears are posed procedurally (not by the animation): put them in their resting pose for every shot.
            var wings = Object.FindAnyObjectByType<WhenElephantsFly.Flight.EarWings>();
            // DREAM_EAR_TWEAK="restLength=.6;hangDroop=78" overrides EarWings fields for quick look-development.
            var tweak = System.Environment.GetEnvironmentVariable("DREAM_EAR_TWEAK");
            if (wings) wings.idleFan = 0;     // stills show the plain resting pose
            if (wings && !string.IsNullOrEmpty(tweak))
                foreach (var kv in tweak.Split(';'))
                {
                    var parts = kv.Split('='); if (parts.Length != 2) continue;
                    var field = typeof(WhenElephantsFly.Flight.EarWings).GetField(parts[0].Trim());
                    if (field != null && field.FieldType == typeof(float)) field.SetValue(wings, float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
                    else if (field != null && field.FieldType == typeof(int)) field.SetValue(wings, int.Parse(parts[1]));
                    else Debug.LogWarning("DREAM_EAR_TWEAK: unknown field " + parts[0]);
                }
            if (wings && System.Environment.GetEnvironmentVariable("DREAM_EAR_HIDE") == "1")
                foreach (var r in wings.GetComponentsInChildren<SkinnedMeshRenderer>()) if (r.name.StartsWith("Ear Wing")) r.enabled = false;
            void RestEars() { if (!wings) return; wings.deploy = 0; wings.floorHeight = travel.position.y; wings.Snap(); for (int k = 0; k < 90; k++) wings.Step(1 / 60f); }
            RestEars();
            var shots = new (string name, Vector3 from)[]
            {
                ("side", head + travel.right * 7.5f + Vector3.up * .3f),
                ("front three-quarter", head + travel.forward * 6.5f + travel.right * 3.5f + Vector3.up * .4f),
                ("behind (play view)", head - travel.forward * 8 + Vector3.up * 2.2f),
                ("front", head + travel.forward * 8 + Vector3.up * .2f),
                ("top", head + Vector3.up * 9 - travel.forward * .5f),
            };
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var savedRect = cam.rect;
            cam.rect = new Rect(0, 0, 1, 1);
            try
            {
                // The first renders after loading can bind the wrong material data (SRP batcher warm-up).
                cam.targetTexture = rt;
                for (int i = 0; i < 3; i++) cam.Render();
                void Shoot(string name, Vector3 from)
                {
                    cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(head - from));
                    cam.fieldOfView = 40;
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    var shotTex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                    shotTex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    shotTex.Apply();
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), shotTex.EncodeToPNG());
                    Object.DestroyImmediate(shotTex);
                }
                // Walking poses: legs swing past the long ears.
                var animator = travel.GetComponentInChildren<Animator>();
                var walk = animator && animator.runtimeAnimatorController ? System.Array.Find(animator.runtimeAnimatorController.animationClips, c => c.name == "walk") : null;
                if (walk)
                {
                    AnimationMode.StartAnimationMode();
                    try
                    {
                        foreach (float phase in new[] { .25f, .75f })
                        {
                            AnimationMode.BeginSampling();
                            AnimationMode.SampleAnimationClip(animator.gameObject, walk, walk.length * phase);
                            AnimationMode.EndSampling();
                            RestEars();
                            Shoot($"walking {phase:F2} side", head + travel.right * 7.5f + Vector3.up * .3f);
                            Shoot($"walking {phase:F2} front", head + travel.forward * 6.5f + travel.right * 3.5f + Vector3.up * .4f);
                        }
                    }
                    finally { AnimationMode.StopAnimationMode(); }
                    RestEars();
                }
                foreach (var shot in shots)
                {
                    cam.transform.SetPositionAndRotation(shot.from, Quaternion.LookRotation(head - shot.from, shot.name == "top" ? travel.forward : Vector3.up));
                    cam.fieldOfView = 40;
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    tex.Apply();
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, shot.name + ".png"), tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                }
            }
            finally
            {
                cam.targetTexture = null; cam.rect = savedRect; RenderTexture.active = null; Object.DestroyImmediate(rt);
                cam.transform.SetPositionAndRotation(savedPos, savedRot); cam.fieldOfView = savedFov;
            }
            Debug.Log("DREAM_EARS_CAPTURE done " + dir);
        }

        /// <summary>Stills of the wing-ears in key poses (front and rear three-quarter), driven in edit mode.</summary>
        [MenuItem("DigiPhant/When Elephants Fly/Diagnostics/Capture Ear Poses")]
        public static void CaptureEarPoses()
        {
            var travel = Object.FindAnyObjectByType<DigiPhant.DigiPhantLocomotion>().travelRoot;
            var wings = Object.FindAnyObjectByType<WhenElephantsFly.Flight.EarWings>();
            var cam = Camera.main;
            var lighting = Object.FindAnyObjectByType<SpatialLighting>();
            if (lighting) lighting.ApplyAt(travel.position);
            string dir = System.IO.Path.Combine(System.IO.Directory.GetParent(Application.dataPath).FullName, "Captures", "ear-poses");
            System.IO.Directory.CreateDirectory(dir);
            var savedPos = cam.transform.position; var savedRot = cam.transform.rotation; float savedFov = cam.fieldOfView; var savedRect = cam.rect;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.rect = new Rect(0, 0, 1, 1);
            cam.targetTexture = rt;
            for (int i = 0; i < 3; i++) cam.Render();
            var focus = travel.position + Vector3.up * 2.6f + travel.forward * .8f;
            var poses = new (string name, float deploy, float elev, float elbow, float wrist, float bank, float speed, bool settle)[]
            {
                ("1 standing, ears hang", 0, 5, 5, 0, 0, 0, true),
                ("1b standing, no floor contact", 0, 5, 5, 0, 0, 0, true),
                ("2 arms level", 1, 90, 5, 0, 0, 0, false),
                ("3 arms up (top of stroke)", 1, 150, 10, 10, 0, 0, false),
                ("4 arms down (bottom of stroke)", 1, 35, 15, -10, 0, 0, false),
                ("5 elbows bent", 1, 80, 85, 30, 0, 0, false),
                ("6 gliding, banking right", 1, 92, 4, 0, 1, 12, false),
            };
            try
            {
                foreach (var p in poses)
                {
                    wings.deploy = p.deploy; wings.bank = p.bank; wings.airspeed = p.speed;
                    wings.leftArm = wings.rightArm = new WhenElephantsFly.Flight.ArmPose { elevation = p.elev, elbow = p.elbow, wrist = p.wrist };
                    wings.floorHeight = p.name.StartsWith("1b") ? float.NegativeInfinity : travel.position.y;
                    wings.Snap();
                    if (p.settle) for (int k = 0; k < 120; k++) wings.Step(1 / 60f);
                    foreach (var (view, from, fov) in new[] {
                        ("front", focus + travel.forward * 12 + travel.right * 3.5f + Vector3.up * 4.5f, 55f),
                        ("rear", focus - travel.forward * 11 + travel.right * 5 + Vector3.up * 7f, 55f),
                        ("side", focus + travel.right * 13 + travel.forward * 1 + Vector3.up * 1.0f, 50f) })
                    {
                        cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(focus + Vector3.down * 1f - from));
                        cam.fieldOfView = fov;
                        cam.Render();
                        RenderTexture.active = rt;
                        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
                        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, $"{p.name} - {view}.png"), tex.EncodeToPNG());
                        Object.DestroyImmediate(tex);
                    }
                }
            }
            finally
            {
                wings.deploy = 0; wings.bank = 0; wings.airspeed = 0;
                wings.leftArm = wings.rightArm = WhenElephantsFly.Flight.ArmPose.Down;
                wings.Snap();
                cam.targetTexture = null; cam.rect = savedRect; RenderTexture.active = null; Object.DestroyImmediate(rt);
                cam.transform.SetPositionAndRotation(savedPos, savedRot); cam.fieldOfView = savedFov;
            }
            Debug.Log("DREAM_EARPOSES_CAPTURE done " + dir);
        }

        public static void CaptureEarPosesFromCommandLine()
        {
            EditorSceneManager.OpenScene(DreamWorldBuilder.ScenePath, OpenSceneMode.Single);
            CaptureEarPoses();
        }

        public static void CaptureElephantFromCommandLine()
        {
            EditorSceneManager.OpenScene(DreamWorldBuilder.ScenePath, OpenSceneMode.Single);
            CaptureElephant();
        }

        public static void CollidersFromCommandLine()
        {
            EditorSceneManager.OpenScene(DreamWorldBuilder.ScenePath, OpenSceneMode.Single);
            var groups = new System.Collections.Generic.Dictionary<string, (int n, int on, Bounds b)>();
            foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var t = c.transform; string region = "?";
                while (t.parent) { if (t.parent.name == "Regions") { region = t.name; break; } t = t.parent; }
                if (region == "?") region = c.transform.root.name;
                string key = region + " / " + c.GetType().Name + " / layer " + c.gameObject.layer;
                var b = c.bounds;
                if (groups.TryGetValue(key, out var g)) { g.b.Encapsulate(b); groups[key] = (g.n + 1, g.on + (c.enabled ? 1 : 0), g.b); }
                else groups[key] = (1, c.enabled ? 1 : 0, b);
            }
            foreach (var kv in groups) Debug.Log($"DREAM_COLLIDERS {kv.Key}: {kv.Value.n} ({kv.Value.on} enabled) bounds min {kv.Value.b.min.ToString("F0")} max {kv.Value.b.max.ToString("F0")}");
            foreach (var c in Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!c.enabled || c.bounds.size.magnitude > 150) Debug.Log($"DREAM_COLLIDERS big/disabled '{c.name}' enabled {c.enabled} size {c.bounds.size.ToString("F0")}");
        }

        public static void BigRenderersFromCommandLine()
        {
            EditorSceneManager.OpenScene(DreamWorldBuilder.ScenePath, OpenSceneMode.Single);
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var b = r.bounds;
                if (Mathf.Max(b.size.x, b.size.z) < 60 || b.size.y > Mathf.Max(b.size.x, b.size.z) * .8f && Mathf.Max(b.size.x, b.size.z) < 200) continue;
                Debug.Log($"DREAM_BIG '{r.transform.parent?.name}/{r.name}' mat '{r.sharedMaterial?.shader.name}' min {b.min.ToString("F0")} max {b.max.ToString("F0")} collider {(r.GetComponent<Collider>() ? "yes" : "no")}");
            }
        }

        public static void EarsFromCommandLine()
        {
            EditorSceneManager.OpenScene(DreamWorldBuilder.ScenePath, OpenSceneMode.Single);
            var smr = Object.FindAnyObjectByType<SkinnedMeshRenderer>();
            Debug.Log($"DREAM_EAR smr '{smr.name}' root '{smr.rootBone?.name}' lossy {smr.transform.lossyScale}");
            var used = new System.Collections.Generic.HashSet<Transform>(smr.bones);
            var weights = new int[smr.bones.Length];
            foreach (var bw in smr.sharedMesh.boneWeights) { if (bw.weight0 > .3f) weights[bw.boneIndex0]++; }
            for (int b = 0; b < smr.bones.Length; b++)
                if (smr.bones[b].name.Contains("Ear") || smr.bones[b].name.Contains("Head_bone"))
                    Debug.Log($"DREAM_EAR skin '{smr.bones[b].name}' verts {weights[b]}");
            foreach (var t in smr.rootBone.root.GetComponentsInChildren<Transform>())
                if (t.name.Contains("Ear"))
                    Debug.Log($"DREAM_EAR '{t.name}' parent '{t.parent.name}' localPos {t.localPosition.ToString("F3")} localRot {t.localEulerAngles.ToString("F1")} scale {t.localScale} world {t.position.ToString("F3")} skinned {used.Contains(t)}");
            var anim = smr.GetComponentInParent<Animator>();
            Debug.Log($"DREAM_EAR animator '{anim?.name}' controller '{anim?.runtimeAnimatorController?.name}'");
            if (anim && anim.runtimeAnimatorController)
                foreach (var clip in anim.runtimeAnimatorController.animationClips)
                {
                    int scaleCurves = 0, earCurves = 0;
                    foreach (var bnd in AnimationUtility.GetCurveBindings(clip))
                    {
                        if (bnd.path.Contains("Ear")) { earCurves++; if (bnd.propertyName.Contains("Scale")) scaleCurves++; }
                    }
                    Debug.Log($"DREAM_EAR clip '{clip.name}' earCurves {earCurves} earScaleCurves {scaleCurves}");
                }
        }

        [MenuItem("DigiPhant/When Elephants Fly/Diagnostics/Dump Glass River")]
        public static void DumpRiver() => Dump("Glass River (route guide)");

        public static void DumpFromCommandLine()
        {
            EditorSceneManager.OpenScene(DreamWorldBuilder.ScenePath, OpenSceneMode.Single);
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-diagObject");
            Dump(i >= 0 ? args[i + 1] : "The Impossible Donut");
        }

        static void Dump(string name)
        {
            var root = GameObject.Find(name);
            if (!root) { Debug.Log("DREAM_DIAG not found: " + name); return; }
            Debug.Log($"DREAM_DIAG root '{name}' pos {root.transform.position}");
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                var m = mf ? mf.sharedMesh : null;
                int outward = 0, inward = 0;
                if (m)
                {
                    var v = m.vertices; var n = m.normals; var c = m.bounds.center;
                    for (int k = 0; k < v.Length; k += Mathf.Max(1, v.Length / 400))
                        if (Vector3.Dot(n[k], v[k] - new Vector3(c.x, c.y, v[k].z)) > 0) outward++; else inward++;
                }
                Debug.Log($"DREAM_DIAG '{r.name}' enabled={r.enabled} active={r.gameObject.activeInHierarchy} mat='{(r.sharedMaterial ? r.sharedMaterial.name + "/" + r.sharedMaterial.shader.name : "none")}' " +
                          $"mesh='{(m ? m.name : "none")}' verts={(m ? m.vertexCount : 0)} tris={(m ? m.triangles.Length / 3 : 0)} worldBounds={r.bounds.center} size={r.bounds.size} normals out/in(sampled)={outward}/{inward} scale={r.transform.lossyScale}");
            }
        }
    }
}
