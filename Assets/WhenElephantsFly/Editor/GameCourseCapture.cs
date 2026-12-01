using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WhenElephantsFly.Flight;
using WhenElephantsFly.Game;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Pictures of the course for review (edit mode, off-screen, SIMULATED placement): a map of all six flight lines
    /// from above, and per level the view on the approach to a circle (the current one bright and pulsing, the next
    /// softer, later ones dim, the luminous trail), plus the return loop after a miss. Output: Captures/course/.
    /// </summary>
    public static class GameCourseCapture
    {
        static string Dir()
        {
            var d = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Captures", "course");
            Directory.CreateDirectory(d);
            return d;
        }

        [MenuItem("DigiPhant/When Elephants Fly/Game/Capture Course Pictures")]
        public static void Menu() => Capture();

        public static void CaptureFromCommandLine()
        {
            EditorSceneManager.OpenScene(DreamWorldBuilder.ScenePath, OpenSceneMode.Single);
            Capture();
        }

        static void Capture()
        {
            var d = Object.FindAnyObjectByType<GameDirector>();
            var flight = Object.FindAnyObjectByType<ElephantFlight>();
            var cam = Camera.main;
            var lighting = Object.FindAnyObjectByType<SpatialLighting>();
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            string dir = Dir();
            var savedPos = flight.travel.position; var savedRot = flight.travel.rotation;
            float savedFov = cam.fieldOfView; var savedRect = cam.rect;
            void Shot(string name, int w = 1600, int h = 900)
            {
                if (rt.width != w || rt.height != h) { Object.DestroyImmediate(rt); rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; }
                cam.targetTexture = rt; cam.rect = new Rect(0, 0, 1, 1);
                for (int i = 0; i < 2; i++) cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            try
            {
                foreach (var b in Object.FindObjectsByType<DreamBalloonDrift>(FindObjectsSortMode.None)) { b.angularSpeed = 0; b.Apply(0); }
                // ---- 1. The map: all six flight lines from above (thick lines, each level in its colour). ----
                var preview = GameObject.Find(GameSetup.PreviewName);
                var lines = preview ? preview.GetComponentsInChildren<LineRenderer>(true) : new LineRenderer[0];
                foreach (var l in lines) l.widthMultiplier = 3.2f;
                var all = d.levels.levels.SelectMany(l => l.route).ToList();
                var min = all.Aggregate(Vector3.Min); var max = all.Aggregate(Vector3.Max);
                var centre = (min + max) / 2;
                bool fog = RenderSettings.fog; RenderSettings.fog = false;
                cam.orthographic = true; cam.orthographicSize = Mathf.Max(max.z - min.z, (max.x - min.x) * 900 / 1600f) / 2 + 30;
                float far = cam.farClipPlane; cam.farClipPlane = 3000;
                cam.transform.SetPositionAndRotation(new Vector3(centre.x, max.y + 400, centre.z), Quaternion.Euler(90, 0, 0));
                if (lighting) lighting.ApplyAt(new Vector3(centre.x, 0, centre.z));
                Shot("00 course map from above (each level's flight line in its colour)");
                cam.orthographic = false; cam.farClipPlane = far; RenderSettings.fog = fog;
                foreach (var l in lines) l.widthMultiplier = .5f;
                if (preview) preview.SetActive(false);

                // ---- 2. Per level: the approach to the second circle, as the player sees it. ----
                d.manualStep = true; d.saveProgress = false;
                if (flight.locomotion) flight.locomotion.ResetPosition();
                flight.travel.SetPositionAndRotation(Vector3.zero, Quaternion.identity); flight.ResetToGround();
                d.Begin(new GameProgress()); d.Progress.unlocked = d.LevelCount;
                string[] names = { "01 playground", "02 gummy slalom", "03 paris street and donut", "04 round the beignet balloon", "05 sunset wave", "06 sugar storm spiral" };
                var glide = SimulatedFlightInput.Synth(-1, 1.2f, 55, 85, true, 0, 0, false, 0);
                for (int li = 0; li < d.LevelCount; li++)
                {
                    d.ReplayLevel(li);
                    var route = d.Route;
                    int k = li == 2 ? d.Required.ToList().FindIndex(c => c.spot.special) : Mathf.Min(1, d.Required.Count - 1);
                    for (int i = 0; i < k; i++) { var c = d.Required[i]; Fly(d, flight, c.Position - c.Axis * 5); Fly(d, flight, c.Position + c.Axis * 5); }
                    float s = d.SpotDistance(d.Required[k]) - 34;
                    var p = route.Evaluate(s); var t = route.Tangent(s);
                    flight.Teleport(p - Vector3.up * flight.bodyCentre, Mathf.Atan2(t.x, t.z) * Mathf.Rad2Deg, FlightState.Gliding, 9); d.Teleported();
                    d.Step(1 / 30f); d.glow.SnapNow();
                    for (int i = 0; i < 30; i++) { flight.Step(1 / 30f, glide); flight.ears.Step(1 / 30f); d.Step(1 / 30f); d.glow.GameUpdate(1 / 30f); }
                    foreach (var c in Object.FindObjectsByType<GameCollectible>(FindObjectsSortMode.None)) c.ShowNow();
                    var e = d.ElephantCentre; var f = Quaternion.Euler(0, flight.Heading, 0) * Vector3.forward;
                    if (lighting) lighting.ApplyAt(flight.travel.position);
                    cam.fieldOfView = 55;
                    var from = e - f * 17 + Vector3.up * 6.5f + Vector3.Cross(Vector3.up, f) * 2.5f;
                    cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(e + f * 22 + Vector3.up * 1.5f - from));
                    Shot($"{names[li]} - approach (current circle bright, next softer, later dim, the trail)");
                }

                // ---- 3. A miss: the return loop Glow shows (from above and behind). ----
                d.ReplayLevel(1);
                {
                    var route = d.Route; var first = d.Required[0];
                    Fly(d, flight, first.Position - first.Axis * 5); Fly(d, flight, first.Position + first.Axis * 5);
                    var gate = d.Required[1]; float gs = d.SpotDistance(gate);
                    var t0 = route.Tangent(gs); var side = Vector3.Cross(Vector3.up, t0).normalized;
                    flight.Teleport(gate.Position - t0 * 25 + side * 21 - Vector3.up * flight.bodyCentre, Mathf.Atan2(t0.x, t0.z) * Mathf.Rad2Deg, FlightState.Gliding, 10); d.Teleported();
                    d.Step(1 / 40f); d.glow.SnapNow();
                    for (int i = 0; i < 400 && !d.Missed; i++) { flight.Step(1 / 40f, glide); flight.ears.Step(1 / 40f); d.Step(1 / 40f); d.glow.GameUpdate(1 / 40f); }
                    for (int i = 0; i < 20; i++) { flight.Step(1 / 40f, glide); flight.ears.Step(1 / 40f); d.Step(1 / 40f); d.glow.GameUpdate(1 / 40f); }
                    foreach (var c in Object.FindObjectsByType<GameCollectible>(FindObjectsSortMode.None)) c.ShowNow();
                    var e = d.ElephantCentre;
                    var mid = (e + gate.Position) / 2;
                    var from = mid + Vector3.up * 70 - t0 * 40 - side * 30;
                    cam.fieldOfView = 60;
                    cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(mid - side * 8 - from));
                    Shot("07 missed circle - Glow's return loop (a wide turn, lined up again before the circle)");
                }
            }
            finally
            {
                d.manualStep = false;
                foreach (var g in Object.FindObjectsByType<GameCollectible>(FindObjectsSortMode.None)) Object.DestroyImmediate(g.gameObject);
                foreach (var g in Object.FindObjectsByType<GameGateway>(FindObjectsSortMode.None)) Object.DestroyImmediate(g.gameObject);
                var root = GameObject.Find("Game Objects"); if (root) Object.DestroyImmediate(root);
                var preview = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => x.name == GameSetup.PreviewName);
                if (preview) preview.gameObject.SetActive(true);
                flight.travel.SetPositionAndRotation(savedPos, savedRot); flight.ResetToGround();
                cam.targetTexture = null; RenderTexture.active = null; Object.DestroyImmediate(rt);
                cam.fieldOfView = savedFov; cam.rect = savedRect; cam.orthographic = false;
                EditorSceneManager.MarkSceneDirty(flight.gameObject.scene);   // not saved: nothing here changes the scene for good
            }
            Debug.Log("GAME_COURSE_CAPTURE done " + dir);
        }

        static void Fly(GameDirector d, ElephantFlight flight, Vector3 p)
        {
            flight.Teleport(p - Vector3.up * flight.bodyCentre, flight.Heading, FlightState.Gliding, 9);
            d.Step(1 / 60f);
        }
    }
}
