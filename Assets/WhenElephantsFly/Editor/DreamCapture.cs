using System.IO;
using System.Linq;
using DigiPhant;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Renders every DreamViewpoint in the open dream scene to 16:9 PNGs (supersampled 2×).
    /// Gameplay shots place the elephant on the route and use the real camera rig; cinematic shots
    /// hide the elephant. Output goes to &lt;project&gt;/Captures/&lt;label&gt;/ (outside Assets).
    /// Menu: DigiPhant > When Elephants Fly > Capture Review Screenshots.
    /// Batch: -executeMethod ...DreamCapture.CaptureFromCommandLine [-captureLabel name] [-captureWidth 1920]
    /// </summary>
    public static class DreamCapture
    {
        [MenuItem("DigiPhant/When Elephants Fly/Capture Review Screenshots")]
        public static void CaptureMenu() => Capture("review", 1920, 2);

        public static void CaptureFromCommandLine()
        {
            var args = System.Environment.GetCommandLineArgs();
            string label = Arg(args, "-captureLabel") ?? "review";
            int width = int.TryParse(Arg(args, "-captureWidth"), out var w) ? w : 1920;
            if (EditorSceneManager.GetActiveScene().path != DreamWorldBuilder.ScenePath)
                EditorSceneManager.OpenScene(DreamWorldBuilder.ScenePath, OpenSceneMode.Single);
            Capture(label, width, 2);
        }

        static string Arg(string[] args, string name) { int i = System.Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }

        public static void Capture(string label, int width, int supersample) => Capture(label, width, supersample, null);

        public static void Capture(string label, int width, int supersample, System.Func<DreamViewpoint, bool> only)
        {
            int height = Mathf.RoundToInt(width * 9 / 16f);
            var locomotion = Object.FindAnyObjectByType<DigiPhantLocomotion>();
            var travel = locomotion.travelRoot;
            var cam = Camera.main;
            var rig = cam.GetComponent<DreamCameraRig>();
            var lighting = Object.FindAnyObjectByType<SpatialLighting>();
            var route = Object.FindAnyObjectByType<DreamRoute>();
            var elephantRenderers = travel.GetComponentsInChildren<Renderer>();
            var savedPos = travel.position; var savedRot = travel.rotation;
            var savedCamPos = cam.transform.position; var savedCamRot = cam.transform.rotation; float savedFov = cam.fieldOfView;
            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Captures", label);
            Directory.CreateDirectory(dir);
            cam.rect = new Rect(0, 0, 1, 1);

            var views = Object.FindObjectsByType<DreamViewpoint>(FindObjectsSortMode.None).Where(v => only == null || only(v)).OrderBy(v => v.name).ToArray();
            // The first frame after start-up can bind the wrong material data (SRP batcher warm-up);
            // render and discard a couple of frames before capturing anything.
            for (int i = 0; i < 3; i++) Render(cam, 640, 360, 1, null);
            try
            {
                foreach (var v in views)
                {
                    if (v.kind == DreamViewpoint.Kind.Gameplay)
                    {
                        var p = route.Evaluate(v.routeDistance, out var f);
                        travel.SetPositionAndRotation(new Vector3(p.x, savedPos.y, p.z), Quaternion.LookRotation(f, Vector3.up) * Quaternion.Euler(0, v.headingOffset, 0));
                        foreach (var r in elephantRenderers) r.enabled = true;
                        lighting.ApplyAt(travel.position);
                        var guide = Object.FindAnyObjectByType<DreamGuide>();
                        if (guide) guide.SnapNow();
                        rig.revealOverride = v.lookUp;
                        rig.Snap();
                        rig.revealOverride = -1;
                    }
                    else
                    {
                        foreach (var r in elephantRenderers) r.enabled = false;
                        cam.transform.SetPositionAndRotation(v.transform.position, v.transform.rotation);
                        cam.fieldOfView = v.fieldOfView;
                        lighting.ApplyAt(v.transform.position);
                    }
                    // Diagnostics: anything big right in front of the lens is usually a framing bug.
                    foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    {
                        if (!r.enabled || r.transform.IsChildOf(travel)) continue;
                        float d = Mathf.Sqrt(r.bounds.SqrDistance(cam.transform.position));
                        bool glass = r.sharedMaterial && r.sharedMaterial.shader.name.Contains("Iridescent");
                        bool inView = glass && GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(cam), r.bounds);
                        if (inView && r.bounds.size.magnitude > 8) Debug.Log($"DREAM_CAPTURE_GLASS {v.name}: '{r.name}' {d:F1} m, size {r.bounds.size.magnitude:F0}");
                        if (d < 3f) Debug.Log($"DREAM_CAPTURE_NEAR {v.name}: '{r.name}' ({r.transform.parent?.name}) {d:F1} m from camera, centre {r.bounds.center}, size {r.bounds.size}");
                    }
                    Physics.SyncTransforms();
                    foreach (var sp in new[] { new Vector2(.5f, .5f), new Vector2(.5f, .2f), new Vector2(.2f, .6f), new Vector2(.8f, .6f) })
                        if (Physics.Raycast(cam.ViewportPointToRay(sp), out var hit, 500))
                        {
                            var hr = hit.collider.GetComponent<Renderer>();
                            Debug.Log($"DREAM_CAPTURE_RAY {v.name} {sp}: '{hit.collider.name}' at {hit.distance:F1} m, material '{(hr ? hr.sharedMaterial.name : "-")}', inside={hit.collider.bounds.Contains(cam.transform.position)}");
                        }
                    var file = Path.Combine(dir, v.name + ".png");
                    Render(cam, width, height, supersample, file);
                    Debug.Log("DREAM_CAPTURE " + file);
                }
            }
            finally
            {
                foreach (var r in elephantRenderers) r.enabled = true;
                travel.SetPositionAndRotation(savedPos, savedRot);
                cam.transform.SetPositionAndRotation(savedCamPos, savedCamRot);
                cam.fieldOfView = savedFov;
                lighting.ApplyAt(savedPos);
            }
        }

        static void Render(Camera cam, int width, int height, int supersample, string file)
        {
            var desc = new RenderTextureDescriptor(width * supersample, height * supersample, RenderTextureFormat.ARGB32, 24) { sRGB = true, msaaSamples = 1 };
            var big = RenderTexture.GetTemporary(desc);
            var previous = cam.targetTexture;
            cam.targetTexture = big;
            cam.Render();
            cam.targetTexture = previous;

            // Box-filter down to the output size (this is the anti-aliasing for stills).
            var small = RenderTexture.GetTemporary(new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 0) { sRGB = true });
            var src = big;
            while (src.width / 2 >= width)
            {
                var half = RenderTexture.GetTemporary(new RenderTextureDescriptor(src.width / 2, src.height / 2, RenderTextureFormat.ARGB32, 0) { sRGB = true });
                Graphics.Blit(src, half);
                if (src != big) RenderTexture.ReleaseTemporary(src);
                src = half;
            }
            Graphics.Blit(src, small);
            if (src != big) RenderTexture.ReleaseTemporary(src);

            var active = RenderTexture.active;
            RenderTexture.active = small;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = active;
            if (file != null) File.WriteAllBytes(file, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            RenderTexture.ReleaseTemporary(big);
            RenderTexture.ReleaseTemporary(small);
        }
    }
}
