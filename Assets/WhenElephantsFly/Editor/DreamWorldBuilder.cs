using System.Collections.Generic;
using System.IO;
using System.Linq;
using DigiPhant;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Builds the "When Elephants Fly" scene. The scene is regenerated from the untouched DigiPhant
    /// reference scene each time, so the elephant, tracking, controls and recorder always come from the
    /// original. Nothing in Assets/DigiPhant, Assets/Elephant or the course scenes is modified.
    /// Menu: DigiPhant > When Elephants Fly > Rebuild World. Batch: -executeMethod ...DreamWorldBuilder.BuildFromCommandLine
    /// </summary>
    public static class DreamWorldBuilder
    {
        public const string Root = "Assets/WhenElephantsFly";
        public const string ScenePath = Root + "/Scenes/WhenElephantsFly.unity";
        const string SourceScene = "Assets/DigiPhant/Scenes/DigiPhant.unity";

        [MenuItem("DigiPhant/When Elephants Fly/Rebuild World")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        public static void BuildFromCommandLine() { Build(); }

        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Stop Play first.");
            AssetDatabase.DeleteAsset(ScenePath);
            if (!AssetDatabase.CopyAsset(SourceScene, ScenePath)) throw new IOException("Could not copy the reference scene.");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // ---- what came from the reference scene ----
            var locomotion = Object.FindAnyObjectByType<DigiPhantLocomotion>();
            var controller = Object.FindAnyObjectByType<DigiPhantController>();
            if (!locomotion || !locomotion.travelRoot) throw new System.Exception("DigiPhant locomotion/travel root not found in copied scene.");
            var travel = locomotion.travelRoot;
            var mainCam = locomotion.followCamera ? locomotion.followCamera : Camera.main;
            foreach (var name in new[] { "Stage", "Stage distance grid (4 units)", "Key Light" })
                foreach (var go in scene.GetRootGameObjects().Where(g => g.name == name).ToArray()) Object.DestroyImmediate(go);

            // The ears become the wings (a mesh copy, new ear bones and membranes in this scene only).
            var skin = travel.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var earWings = skin ? EarWingBuilder.Build(skin, travel) : null;

            var start = travel.position;
            float startYaw = travel.eulerAngles.y;
            var elephantBounds = Bounds(travel.gameObject);
            Debug.Log($"DREAM_BUILD elephant start {start} yaw {startYaw:F1} size {elephantBounds.size}");

            // ---- world root ----
            var world = new GameObject("When Elephants Fly");
            var regions = Child(world, "Regions");
            var systems = Child(world, "Systems");

            // Bounds: the one place where walking and future flight limits live.
            var bounds = Child(systems, "World Bounds").AddComponent<DreamWorldBounds>();
            bounds.locomotion = locomotion;
            bounds.centre = start;
            bounds.walkRadius = 50;
            locomotion.stageRadius = 50; // also stored in the scene, so the panel shows the real value
            locomotion.followElephant = false;

            // Route
            var route = Child(systems, "Route").AddComponent<DreamRoute>();
            route.points = SpiralRoute(start, startYaw);
            route.Invalidate();
            route.sections = new List<DreamRoute.Section>
            {
                new DreamRoute.Section { name = "Inflatables", start = 0, end = 75 },
                new DreamRoute.Section { name = "Gummy meadow", start = 75, end = 115 },
                new DreamRoute.Section { name = "Paris street", start = 115, end = 150 },
                new DreamRoute.Section { name = "Ocean edge", start = 150, end = 180 },
                new DreamRoute.Section { name = "Sugar mountain", start = 180, end = route.Length },
            };
            Debug.Log($"DREAM_BUILD route length {route.Length:F1}");

            // Camera
            var rig = mainCam.gameObject.GetComponent<DreamCameraRig>();
            if (!rig) rig = mainCam.gameObject.AddComponent<DreamCameraRig>();
            rig.target = travel;
            mainCam.farClipPlane = 900;
            mainCam.nearClipPlane = .3f;
            mainCam.allowHDR = true;
            mainCam.clearFlags = CameraClearFlags.Skybox;
            var camData = mainCam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.High;
            camData.renderShadows = true;
            rig.Snap();

            // Panel toggle
            var toggle = Child(systems, "Control Panel Toggle (Tab)").AddComponent<ControlPanelToggle>();
            toggle.controller = controller;

            // ---- render pipeline (scene-local) ----
            var renderSettings = Child(systems, "Render Settings (F9 Demo/Portfolio)").AddComponent<DreamRenderSettings>();
            renderSettings.demo = PipelineAsset("Dream Demo RP", portfolio: false);
            renderSettings.portfolio = PipelineAsset("Dream Portfolio RP", portfolio: true);
            renderSettings.Apply();

            // ---- light, sky, post ----
            var skyMat = Material(Root + "/Materials/Dream Sky.mat", Shader.Find("WhenElephantsFly/Dream Sky"));
            RenderSettings.skybox = skyMat;
            skyMat.SetTexture("_CloudSky", CloudSky());
            skyMat.SetFloat("_CloudRotation", 140);
            skyMat.SetFloat("_HorizonSharpness", 3.5f);   // horizon colour stays low; the zenith keeps each region's top colour
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;

            var sunGo = Child(systems, "Dream Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowResolution = LightShadowResolution.High;
            sun.shadowNormalBias = .4f;
            sun.shadowBias = .05f;
            RenderSettings.sun = sun;

            var volumeGo = Child(systems, "Dream Post Processing");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            volume.sharedProfile = VolumeProfileAsset();

            var lighting = Child(systems, "Spatial Lighting").AddComponent<SpatialLighting>();
            lighting.probe = travel;
            lighting.sun = sun;
            lighting.volume = volume;
            lighting.skyMaterial = skyMat;
            lighting.fallback = InflatableLook();

            // ---- regions ----
            var inflatables = Child(regions, "01 Inflatable Landscape");
            InflatableRegion.Build(inflatables, route, start, startYaw, lighting);
            var meadow = Child(regions, "02 Gummy Meadow");
            GummyRegion.Build(meadow, route, start);
            var paris = Child(regions, "03 Paris Street");
            ParisRegion.Build(paris, route, start);
            var oceanRegion = Child(regions, "04 Fried-Egg Sunset");
            OceanRegion.Build(oceanRegion, route, mainCam);
            var mountain = Child(regions, "05 Sugar Mountain");
            MountainRegion.Build(mountain, route, travel, mainCam, rig);
            var balloons = Child(regions, "06 Beignet Balloons");
            BalloonRegion.Build(balloons, route, start, startYaw);

            // Viewpoints for review screenshots
            var views = Child(systems, "Viewpoints");
            InflatableRegion.AddViewpoints(views, route, start);
            GummyRegion.AddViewpoints(views, route);
            ParisRegion.AddViewpoints(views, route);
            OceanRegion.AddViewpoints(views, route);
            MountainRegion.AddViewpoints(views, route);
            BalloonRegion.AddViewpoints(views, route);

            BakeProbe(inflatables, "Inflatables", start + Vector3.up * 6, new Vector3(110, 50, 110), lighting);
            BakeProbe(meadow, "Gummy Meadow", route.Evaluate(98, out _) + Vector3.up * 3, new Vector3(70, 34, 70), lighting);
            var (parisOrigin, parisAlong, _) = ParisRegion.Street(route);
            BakeProbe(oceanRegion, "Sunset Ocean", route.Evaluate(184, out _) + Vector3.up * 6, new Vector3(90, 40, 90), lighting);
            BakeProbe(paris, "Paris Street", parisOrigin + parisAlong * 24 + Vector3.up * 8, new Vector3(48, 40, 48), lighting);
            lighting.ApplyAt(travel.position);

            BuildSoundscape(systems, travel, inflatables, meadow, oceanRegion);
            BuildWayfinding(systems, route, travel, mainCam);
            BuildFinale(systems, route, locomotion, views);
            if (!mainCam.GetComponent<AudioListener>() && !Object.FindAnyObjectByType<AudioListener>()) mainCam.gameObject.AddComponent<AudioListener>();
            if (earWings)
            {
                var flight = FlightSetup.Build(systems, locomotion, travel, mainCam, earWings, bounds);
                var bodySkin = travel.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "Elephant_mesh");
                CandyElephant.Apply(bodySkin, flight, systems);
                GameSetup.Build(systems, flight);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("DREAM_BUILD_OK " + ScenePath);
        }

        // ---------- route ----------

        /// <summary>Archimedean spiral from the start, rotated so it leaves straight ahead of the elephant.</summary>
        static List<Vector3> SpiralRoute(Vector3 start, float yaw)
        {
            const float a = 5.3f, thetaStart = 1.89f, thetaEnd = 8.7f;
            Vector3 Spiral(float t) => new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t)) * a * t;
            // Opening: a cubic Bezier from the start (heading straight out) to the spiral, meeting the
            // spiral's own tangent. Turning radius stays ~9 m, wider than the river's half-width,
            // so the river ribbon and its glass banks never fold.
            var p1 = Spiral(thetaStart);
            var t0 = p1.normalized;
            var t1 = (Spiral(thetaStart + .01f) - p1).normalized;
            float d = p1.magnitude;
            var local = new List<Vector3>();
            for (int i = 0; i < 24; i++)
            {
                float u = i / 24f, v = 1 - u;
                local.Add(v * v * v * Vector3.zero + 3 * v * v * u * (t0 * d * .45f) + 3 * v * u * u * (p1 - t1 * d * .45f) + u * u * u * p1);
            }
            for (float t = thetaStart; t <= thetaEnd + 1e-3f; t += .03f) local.Add(Spiral(t));
            // Resample evenly (about one point per metre).
            var even = new List<Vector3> { local[0] };
            float carry = 0;
            for (int i = 1; i < local.Count; i++)
            {
                var from = local[i - 1]; var to = local[i];
                float seg = Vector3.Distance(from, to), pos = 1 - carry;
                while (pos <= seg) { even.Add(Vector3.Lerp(from, to, pos / seg)); pos += 1; }
                carry = seg - (pos - 1);
            }
            // Rotate so the route leaves straight ahead of the elephant.
            float phi = Mathf.Atan2(t0.x, t0.z) * Mathf.Rad2Deg; // heading of t0 (0 = +z)
            var rot = Quaternion.Euler(0, yaw - phi, 0);
            return even.Select(p => start + rot * p).ToList();
        }

        // ---------- looks ----------

        public static DreamLook InflatableLook() => new DreamLook
        {
            sunAngles = new Vector2(52, 205),
            sunColor = new Color(1f, .97f, .94f),
            sunIntensity = 2.1f,
            shadowStrength = .7f,
            // Electric blue sky and clean, neutral bounce light: the saturated objects carry the colour
            // (the earlier pink-violet spill made everything read as lavender).
            ambientSky = new Color(.80f, .88f, 1.08f),
            ambientEquator = new Color(.90f, .92f, .95f),
            ambientGround = new Color(.34f, .40f, .58f),
            skyTop = new Color(.02f, .18f, .86f),
            skyHorizon = new Color(.40f, .64f, 1f),
            skyBottom = new Color(.20f, .34f, .80f),
            skyGlow = new Color(1f, .96f, .88f),
            skyGlowStrength = .45f,
            fogColor = new Color(.50f, .66f, .98f),
            fogDensity = .0022f,
            cloudBlend = .55f,      // real white clouds over the electric blue (no lavender haze)
            cloudExposure = 1f,
            exposure = .2f,
            saturation = 10,
            contrast = 14,
            colorFilter = Color.white,
            reflectionIntensity = 1.25f,
        };

        // ---------- helpers ----------

        public static GameObject Child(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        public static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        public static Material Material(string path, Shader shader)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != shader) m.shader = shader;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Copies the project's PC URP asset and tunes it, leaving the original untouched.</summary>
        static UniversalRenderPipelineAsset PipelineAsset(string name, bool portfolio)
        {
            string path = $"{Root}/Settings/{name}.asset";
            if (!AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path))
                AssetDatabase.CopyAsset("Assets/Settings/PC_RPAsset.asset", path);
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            var renderer = RendererAsset(portfolio);
            var rso = new SerializedObject(asset);
            var list = rso.FindProperty("m_RendererDataList");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            rso.FindProperty("m_DefaultRendererIndex").intValue = 0;
            rso.ApplyModifiedPropertiesWithoutUndo();
            asset.supportsCameraOpaqueTexture = true;
            asset.supportsCameraDepthTexture = false;
            asset.supportsHDR = true;
            asset.msaaSampleCount = portfolio ? 4 : 2;
            asset.renderScale = 1;
            asset.shadowDistance = portfolio ? 160 : 90;
            asset.shadowCascadeCount = portfolio ? 4 : 2;
            var so = new SerializedObject(asset);
            void Set(string prop, int v) { var p = so.FindProperty(prop); if (p != null) p.intValue = v; }
            void SetF(string prop, float v) { var p = so.FindProperty(prop); if (p != null) p.floatValue = v; }
            Set("m_OpaqueDownsampling", portfolio ? 0 : 1);                   // 0 none, 1 2x bilinear
            Set("m_MainLightShadowmapResolution", portfolio ? 4096 : 2048);
            Set("m_SoftShadowsSupported", 1);
            Set("m_AdditionalLightsRenderingMode", 0);                        // no extra pixel lights
            Set("m_ColorGradingMode", 1);                                     // HDR grading
            Set("m_ColorGradingLutSize", 32);
            SetF("m_Cascade2Split", .2f);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        /// <summary>
        /// Copy of the project's PC renderer with ambient occlusion tuned for this world's scale
        /// (objects of 1-20 m need a much wider radius than the template's 0.3).
        /// </summary>
        static ScriptableRendererData RendererAsset(bool portfolio)
        {
            string path = $"{Root}/Settings/Dream {(portfolio ? "Portfolio" : "Demo")} Renderer.asset";
            if (!AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path))
                AssetDatabase.CopyAsset("Assets/Settings/PC_Renderer.asset", path);
            var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
            foreach (var feature in data.rendererFeatures)
            {
                if (!feature || feature.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                var so = new SerializedObject(feature);
                void F(string n, float v) { var p = so.FindProperty("m_Settings." + n); if (p != null) p.floatValue = v; }
                void B(string n, bool v) { var p = so.FindProperty("m_Settings." + n); if (p != null) p.boolValue = v; }
                void I(string n, int v) { var p = so.FindProperty("m_Settings." + n); if (p != null) p.intValue = v; }
                F("Intensity", portfolio ? 1.1f : .9f);
                F("Radius", portfolio ? 1.6f : 1.2f);
                F("DirectLightingStrength", .35f);
                F("Falloff", 60);
                B("Downsample", !portfolio);
                I("Samples", portfolio ? 0 : 1);           // High / Medium
                I("BlurQuality", 0);                       // High (bilateral): no visible grain
                I("Source", portfolio ? 1 : 0);            // Normals / Depth (cheaper)
                so.ApplyModifiedPropertiesWithoutUndo();
                feature.SetActive(true);
            }
            EditorUtility.SetDirty(data);
            return data;
        }

        static VolumeProfile VolumeProfileAsset()
        {
            const string path = Root + "/Settings/Dream Volume.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(.28f);
            bloom.threshold.Override(1.05f);
            bloom.scatter.Override(.62f);
            bloom.highQualityFiltering.Override(false);
            var adjust = profile.Add<ColorAdjustments>(true);
            adjust.postExposure.Override(.15f);
            adjust.saturation.Override(14);
            adjust.contrast.Override(10);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(.2f);
            vignette.smoothness.Override(.45f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        /// <summary>
        /// The end of the circuit: golden glass ring with a light column at the route's end, a burst of light,
        /// the finale chime and the restart (DreamFinale). Later this becomes the foot of the sugar mountain.
        /// </summary>
        static void BuildFinale(GameObject systems, DreamRoute route, DigiPhantLocomotion locomotion, GameObject views)
        {
            string mats = Root + "/Materials/Wayfinding";
            var end = route.Evaluate(route.Length - 6, out var forward);
            var root = Child(systems, "Finale (end of the circuit)");
            root.transform.position = end;
            var finale = root.AddComponent<DreamFinale>();
            finale.route = route;
            finale.locomotion = locomotion;
            finale.guide = Object.FindAnyObjectByType<DreamGuide>();

            var gold = Material(mats + "/Finish Ring Gold Glass.mat", Shader.Find("WhenElephantsFly/Iridescent Glass"));
            gold.SetColor("_Tint", new Color(1f, .82f, .45f, .42f));
            gold.SetFloat("_RimOpacity", .95f);
            gold.SetFloat("_Iridescence", .55f);
            gold.SetFloat("_Reflection", 1.3f);
            gold.SetFloat("_Highlight", 5f);
            gold.SetFloat("_Refraction", .05f);
            gold.SetColor("_RefractionTint", new Color(1f, .9f, .7f));
            var ring = Child(root, "Finish Ring");
            float size = 13;
            ring.transform.SetPositionAndRotation(end + Vector3.up * (size * .5f - size * .2f * 1.25f), Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(90, 0, 0));
            ring.transform.localScale = Vector3.one * size;
            ring.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(DreamMeshes.Folder + "/Gate Ring.asset");
            var rr = ring.AddComponent<MeshRenderer>();
            rr.sharedMaterial = gold;
            rr.shadowCastingMode = ShadowCastingMode.Off;
            var ringMotion = ring.AddComponent<DreamMotion>();
            ringMotion.breathe = .006f; ringMotion.breathePeriod = 5;

            var beamMat = Material(mats + "/Light Column.mat", Shader.Find("WhenElephantsFly/Beam Glow"));
            beamMat.SetColor("_Color", new Color(1f, .84f, .55f));
            beamMat.SetFloat("_Intensity", 1.7f);
            beamMat.SetFloat("_Width", .42f);
            var beam = Child(root, "Light Column");
            beam.transform.position = end + Vector3.up * 40;
            beam.transform.localScale = new Vector3(16, 80, 1);
            beam.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var br = beam.AddComponent<MeshRenderer>();
            br.sharedMaterial = beamMat;
            br.shadowCastingMode = ShadowCastingMode.Off;
            finale.beam = beam.transform;

            var burstGo = Child(root, "Arrival Burst");
            burstGo.transform.position = end + Vector3.up * 5;
            var ps = burstGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(.25f, .6f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .85f, .5f), new Color(.6f, .9f, 1f));
            main.gravityModifier = .12f;
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0, 140), new ParticleSystem.Burst(.35f, 50) });
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 1.2f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                         new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.8f, .5f), new GradientAlphaKey(0, 1) });
            col.color = fade;
            var drag = ps.limitVelocityOverLifetime; drag.enabled = true; drag.drag = 1.2f;
            var pr = burstGo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(mats + "/Guide Trail.mat");
            pr.shadowCastingMode = ShadowCastingMode.Off;
            finale.burst = ps;

            const string chimePath = Root + "/Audio/Finale Chime.wav";
            var importer = (AudioImporter)AssetImporter.GetAtPath(chimePath);
            if (importer)
            {
                var settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.CompressedInMemory;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = .8f;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
            var voice = root.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0;
            voice.volume = .9f;
            finale.voice = voice;
            finale.chime = AssetDatabase.LoadAssetAtPath<AudioClip>(chimePath);

            // Review shots of the ending.
            var arrive = Child(views, "G10 Arriving at the end").AddComponent<DreamViewpoint>();
            arrive.kind = DreamViewpoint.Kind.Gameplay;
            arrive.routeDistance = route.Length - 24;
            var far = Child(views, "C9 The finish ring from the meadow").AddComponent<DreamViewpoint>();
            far.kind = DreamViewpoint.Kind.Cinematic;
            var from = route.Beside(route.Length - 70, 4, 5);
            far.transform.SetPositionAndRotation(from, Quaternion.LookRotation(end + Vector3.up * 10 - from, Vector3.up));
            far.fieldOfView = 55;
        }

        /// <summary>
        /// Wayfinding: a guide bubble with a trail of lights floating ahead along the route, and a light current
        /// on the water continuing the glass river's path through the lagoon and beyond.
        /// </summary>
        static void BuildWayfinding(GameObject systems, DreamRoute route, Transform travel, Camera cam)
        {
            string mats = Root + "/Materials/Wayfinding";
            Directory.CreateDirectory(mats);
            var glass = Material(mats + "/Guide Bubble.mat", Shader.Find("WhenElephantsFly/Iridescent Glass"));
            glass.SetColor("_Tint", new Color(1f, .96f, .88f, .14f));
            glass.SetFloat("_RimOpacity", .9f);
            glass.SetFloat("_Iridescence", 1.5f);
            glass.SetFloat("_Reflection", 1.4f);
            glass.SetFloat("_Highlight", 6f);
            glass.SetFloat("_Refraction", 0);
            var halo = Material(mats + "/Guide Glow.mat", Shader.Find("WhenElephantsFly/Soft Glow"));
            halo.SetColor("_Color", new Color(1f, .82f, .52f));   // warm: stands out against cobalt and pale-blue skies alike
            halo.SetFloat("_Intensity", 1.8f);
            halo.SetFloat("_ZTest", (float)CompareFunction.Always);   // a soft beacon: never lost behind a ring or a hill
            halo.SetFloat("_Falloff", 2.6f);
            var sparkle = Material(mats + "/Guide Trail.mat", Shader.Find("WhenElephantsFly/Soft Glow"));
            sparkle.SetColor("_Color", Color.white);
            sparkle.SetFloat("_Intensity", 1.6f);
            sparkle.SetFloat("_Falloff", 1.6f);

            var guideGo = Child(systems, "Guide Bubble (wayfinding)");
            var guide = guideGo.AddComponent<DreamGuide>();
            guide.route = route; guide.elephant = travel; guide.viewCamera = cam;
            guideGo.transform.position = route.Evaluate(guide.lead, out _) + Vector3.up * guide.height;
            var bubble = Child(guideGo, "Bubble");
            bubble.transform.localScale = Vector3.one * 2.6f;
            bubble.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(DreamMeshes.Folder + "/Sphere Bubble.asset");
            var br = bubble.AddComponent<MeshRenderer>();
            br.sharedMaterial = glass;
            br.shadowCastingMode = ShadowCastingMode.Off;
            var glowGo = Child(bubble, "Glow");
            glowGo.transform.localScale = Vector3.one * 3.4f;
            glowGo.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var gr = glowGo.AddComponent<MeshRenderer>();
            gr.sharedMaterial = halo;
            gr.shadowCastingMode = ShadowCastingMode.Off;

            var trailGo = Child(guideGo, "Trail");
            var ps = trailGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.05f, .3f);
            main.startSize = new ParticleSystem.MinMaxCurve(.12f, .34f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .85f, .55f), new Color(.55f, .9f, 1f));   // gold to ice blue
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -.02f;
            var emission = ps.emission; emission.rateOverTime = 12;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .55f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                         new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(0, 1) });
            col.color = fade;
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, .3f));
            var noise = ps.noise; noise.enabled = true; noise.strength = .25f; noise.frequency = .6f; noise.quality = ParticleSystemNoiseQuality.Low;
            var pr = trailGo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = sparkle;
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();

            // Light current: continues the path where the glass river ends (and through regions still to come).
            var current = Child(systems, "Light Current (path guide)");
            var pts = new List<Vector3>();
            for (float s = GummyRegion.Start - 8; s <= route.Length; s += 2) pts.Add(route.Beside(s, 0, .095f));
            current.transform.position = pts[0];
            var local = pts.Select(p => p - pts[0]).ToList();
            const float width = 3.6f;
            current.AddComponent<MeshFilter>().sharedMesh = DreamMeshes.Ribbon("Light Current", local, width, 0, 6, 6);
            var cr = current.AddComponent<MeshRenderer>();
            var glowPath = Material(mats + "/Light Current.mat", Shader.Find("WhenElephantsFly/Path Glow"));
            glowPath.SetVector("_Fade", new Vector4(0, (route.Length - GummyRegion.Start + 8) / width, 2.5f, 0));
            glowPath.SetColor("_ColorA", new Color(1f, .78f, .38f));    // warm gold against the cool water
            glowPath.SetColor("_ColorB", new Color(.25f, .88f, 1f));   // gold to turquoise (no pink wash on the path)
            glowPath.SetFloat("_Base", .38f);
            glowPath.SetFloat("_PulseStrength", 1.1f);
            cr.sharedMaterial = glowPath;
            cr.shadowCastingMode = ShadowCastingMode.Off;
            cr.receiveShadows = false;
        }

        /// <summary>Music and ambience layers tied to each region's lighting zone (see Tools/dream_audio.py).</summary>
        static void BuildSoundscape(GameObject systems, Transform travel, GameObject inflatables, GameObject meadow, GameObject ocean)
        {
            AudioClip Clip(string name, bool loop)
            {
                string path = $"{Root}/Audio/{name}.wav";
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                if (importer)
                {
                    var s = importer.defaultSampleSettings;
                    s.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                    s.compressionFormat = loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
                    s.quality = .7f;
                    importer.defaultSampleSettings = s;
                    importer.forceToMono = !loop;
                    importer.loadInBackground = false;
                    importer.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }
            var inflatableZone = inflatables.GetComponentInChildren<LightingZone>();
            var meadowZone = meadow.GetComponentInChildren<LightingZone>();
            var sound = Child(systems, "Soundscape (M mutes music)").AddComponent<DreamSoundscape>();
            sound.probe = travel;
            sound.layers = new List<DreamSoundscape.Layer>
            {
                new DreamSoundscape.Layer { name = "Music Pad (everywhere)", clip = Clip("Music Pad", true), volume = .5f },
                new DreamSoundscape.Layer { name = "Music Box (inflatables)", clip = Clip("Music Box", true), zone = inflatableZone, volume = .45f },
                new DreamSoundscape.Layer { name = "Glass Harp (meadow)", clip = Clip("Glass Harp", true), zone = meadowZone, volume = .45f },
                new DreamSoundscape.Layer { name = "Ambience Inflatables", clip = Clip("Ambience Inflatables", true), zone = inflatableZone, volume = .3f, music = false },
                new DreamSoundscape.Layer { name = "Ambience Meadow", clip = Clip("Ambience Meadow", true), zone = meadowZone, volume = .4f, music = false },
                new DreamSoundscape.Layer { name = "Ambience Ocean (surf)", clip = Clip("Ambience Ocean", true), zone = ocean.GetComponentInChildren<LightingZone>(), volume = .5f, music = false },
            };
            sound.bubblePops = new[] { Clip("Bubble Pop 1", false), Clip("Bubble Pop 2", false), Clip("Bubble Pop 3", false) };
            sound.gummyLandings = new[] { Clip("Gummy Boing 1", false), Clip("Gummy Boing 2", false) };
        }

        /// <summary>Realistic cloudy sky (CC0, Poly Haven), imported as an HDR cubemap.</summary>
        static Texture CloudSky()
        {
            const string path = Root + "/ThirdParty/PolyHaven/kloofendal_48d_partly_cloudy_puresky_2k.hdr";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer && importer.textureShape != TextureImporterShape.TextureCube)
            {
                importer.textureShape = TextureImporterShape.TextureCube;
                importer.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
                importer.mipmapEnabled = true;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture>(path);
        }

        /// <summary>Bakes one region's reflections under that region's own light.</summary>
        static void BakeProbe(GameObject region, string name, Vector3 position, Vector3 size, SpatialLighting lighting)
        {
            lighting.ApplyAt(position);
            var probeGo = Child(region, "Reflection Probe");
            probeGo.transform.position = position;
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.size = size;
            probe.blendDistance = 12;
            probe.resolution = 512;
            probe.hdr = true;
            probe.boxProjection = true;   // local, coloured reflections between neighbouring objects
            probe.importance = 1;
            var path = Root + $"/Textures/Reflections/{name} Probe.exr";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            // Bubbles and glass would reflect themselves as grey blobs; hide them during capture.
            var hidden = region.GetComponentsInChildren<Renderer>().Where(r => r.sharedMaterial && (r.sharedMaterial.shader.name.Contains("Iridescent") || r.sharedMaterial.shader.name.Contains("Dream Water"))).ToList();
            foreach (var r in hidden) r.enabled = false;
            bool ok = Lightmapping.BakeReflectionProbe(probe, path);
            foreach (var r in hidden) r.enabled = true;
            AssetDatabase.ImportAsset(path);
            probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
            Debug.Log($"DREAM_BUILD reflection probe '{name}' baked: {ok}");
        }
    }
}
