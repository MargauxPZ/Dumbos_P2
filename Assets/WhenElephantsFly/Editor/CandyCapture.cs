using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WhenElephantsFly.Flight;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Evidence for the candy elephant, rendered off-screen in the editor with the real flight controller, ears,
    /// jiggle and birds stepped frame by frame (SIMULATED input): a colour comparison, a take-off → flight → landing
    /// frame sequence (encode to video), and close-ups. Output: Captures/candy/.
    /// </summary>
    public static class CandyCapture
    {
        static string Dir(string sub)
        {
            var d = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Captures", "candy", sub);
            Directory.CreateDirectory(d);
            return d;
        }

        class Rig
        {
            public ElephantFlight flight; public EarWings ears; public FlightBirds birds; public CandyJiggle jiggle;
            public Camera cam; public SpatialLighting lighting; public RenderTexture rt; public Light sun;
            public Vector3 Centre => flight.travel.position + Vector3.up * 2.4f;
            public Vector3 Forward => Quaternion.Euler(0, flight.Heading, 0) * Vector3.forward;

            public void Shot(string path, Vector3 from, Vector3 at, float fov = 50)
            {
                if (lighting) lighting.ApplyAt(flight.travel.position);
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                cam.fieldOfView = fov; cam.targetTexture = rt; cam.rect = new Rect(0, 0, 1, 1);
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }

            public void Settle(FlightIntent intent, float seconds)
            {
                for (float t = 0; t < seconds; t += 1 / 30f) { flight.Step(1 / 30f, intent); ears.Step(1 / 30f); jiggle?.Step(1 / 30f); birds?.Step(1 / 30f); }
            }
        }

        static Rig Open()
        {
            EditorSceneManager.OpenScene(DreamWorldBuilder.ScenePath, OpenSceneMode.Single);
            var r = new Rig
            {
                flight = Object.FindAnyObjectByType<ElephantFlight>(), birds = Object.FindAnyObjectByType<FlightBirds>(),
                jiggle = Object.FindAnyObjectByType<CandyJiggle>(), cam = Camera.main, lighting = Object.FindAnyObjectByType<SpatialLighting>(),
                rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 },
                sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional),
            };
            r.ears = r.flight.ears;
            foreach (var b in Object.FindObjectsByType<DreamBalloonDrift>(FindObjectsSortMode.None)) { b.angularSpeed = 0; b.Apply(0); }
            var preview = GameObject.Find(GameSetup.PreviewName); if (preview) preview.SetActive(false);
            for (int i = 0; i < 3; i++) r.cam.Render();
            return r;
        }

        static FlightIntent Glide(float pitch = 0) => SimulatedFlightInput.Synth(-1, 1.2f, 55, 85, true, 0, 0, false, pitch);

        public static void ColoursFromCommandLine()
        {
            var r = Open();
            var dir = Dir("colours");
            foreach (var c in CandyElephant.Colours)
            {
                CandyElephant.Recolour(c.name);
                r.flight.travel.SetPositionAndRotation(Vector3.zero, Quaternion.identity); r.flight.ResetToGround();
                r.Settle(FlightIntent.Idle, .5f);
                var e = r.Centre;
                r.Shot(Path.Combine(dir, $"{c.name} 1 ground.png"), e + new Vector3(6, 1.5f, 9), e + Vector3.up * .3f);
                r.flight.Teleport(new Vector3(20, 14, -25), 90, FlightState.Gliding, 9); r.Settle(Glide(), 1.2f);
                e = r.Centre;
                r.Shot(Path.Combine(dir, $"{c.name} 2 meadow flight.png"), e - r.Forward * 15 + Vector3.up * 5 + Vector3.Cross(Vector3.up, r.Forward) * 5, e);
                r.flight.Teleport(new Vector3(-150, 30, 200), -50, FlightState.Gliding, 9); r.Settle(Glide(), 1.2f);
                e = r.Centre;
                r.Shot(Path.Combine(dir, $"{c.name} 3 sunset backlit.png"), e + r.Forward * 14 - Vector3.up * 2 + Vector3.Cross(Vector3.up, r.Forward) * 4, e);
            }
            CandyElephant.Recolour(CandyElephant.Chosen);
            AssetDatabase.SaveAssets();
            Debug.Log("CANDY_CAPTURE colours " + dir);
        }

        /// <summary>Take-off → flight with birds → hover → landing, one PNG per frame at 30 fps, plus key stills.</summary>
        public static void SequenceFromCommandLine()
        {
            var r = Open();
            var frames = Dir("frames"); var stills = Dir("stills");
            foreach (var f in Directory.GetFiles(frames, "*.png")) File.Delete(f);
            r.flight.travel.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, 140, 0));   // toward the open meadow and lagoon
            r.flight.ResetToGround();
            const float dt = 1 / 30f;
            float t = 0, flapStart = -1, airborneAt = -1, landingAt = -1, groundedAgain = -1;
            var camPos = r.Centre - r.Forward * 12 + Vector3.up * 4;
            int n = 0; bool tookOffShot = false, flockShot = false, hoverShot = false, landingShot = false;
            while (t < 90)
            {
                bool airborne = r.flight.Airborne;
                if (airborne && airborneAt < 0) airborneAt = t;
                float since = airborneAt < 0 ? 0 : t - airborneAt;
                bool flap = false, glide = false, brake = false; float bank = 0; float? pitch = null;
                if (t < 1.5f) { }
                else if (airborneAt < 0 || since < 4) { flap = true; pitch = .7f; }
                else if (since < 11) { flap = true; bank = .45f; pitch = .3f; }
                else if (since < 14) { glide = true; bank = -.3f; pitch = 0; }
                else if (since < 17) { brake = true; pitch = 0; }               // hover: the flock draws in
                else
                {
                    // Low hum while heading back over the landable playground: descend and land.
                    // Flap gently homeward (speed was lost in the hover) while humming low.
                    flap = r.flight.Speed < 7; glide = !flap; pitch = -.9f;
                    var to = -r.flight.travel.position;
                    bank = Mathf.Clamp(Mathf.DeltaAngle(r.flight.Heading, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg) / 40, -1, 1);
                }
                if (groundedAgain >= 0) { flap = glide = brake = false; bank = 0; pitch = null; }   // landed: stand still
                if (flap) { if (flapStart < 0) flapStart = t; } else flapStart = -1;
                var intent = SimulatedFlightInput.Synth(flap ? t - flapStart : -1, 1.2f, 55, 85, glide, bank, 0, brake, pitch);
                r.flight.Step(dt, intent); r.ears.Step(dt); r.jiggle?.Step(dt); r.birds?.Step(dt);
                if (r.flight.State == FlightState.Landing && landingAt < 0) landingAt = t;
                if (Mathf.Repeat(t, 2) < dt) Debug.Log($"CANDY_TRACE t={t:F0} {r.flight.State} alt={r.flight.Altitude:F1} pos={r.flight.travel.position} landable={r.flight.FloorLandable} vy={r.flight.VerticalSpeed:F1}");
                if (airborneAt >= 0 && !r.flight.Airborne && groundedAgain < 0) groundedAgain = t;
                // Chase camera: behind and above, wider in the air.
                var e = r.Centre; var f = r.Forward;
                // Like the game's flying camera: higher and further back in the air, so the spread ears read.
                var want = e - f * (r.flight.Airborne ? 21 : 12) + Vector3.up * (r.flight.Airborne ? 9 : 4) + Vector3.Cross(Vector3.up, f) * 3;
                camPos = Vector3.Lerp(camPos, want, 1 - Mathf.Exp(-dt * 2.5f));
                // Never behind scenery: slide in front of anything between the elephant and the camera.
                var look = camPos - e;
                if (Physics.SphereCast(e, .6f, look.normalized, out var hit, look.magnitude, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(r.flight.travel))
                    camPos = e + look.normalized * Mathf.Max(3, hit.distance - .5f);
                var path = Path.Combine(frames, $"f{n++:00000}.png");
                r.Shot(path, camPos, e + f * 3 + Vector3.up * .5f, 55);
                if (t > 1 && t < 1 + dt) File.Copy(path, Path.Combine(stills, "1 on the ground.png"), true);
                if (!tookOffShot && airborneAt >= 0 && since > .6f) { tookOffShot = true; File.Copy(path, Path.Combine(stills, "2 taking off.png"), true); }
                if (!flockShot && since > 8 && r.birds && r.birds.Visible >= 5) { flockShot = true; File.Copy(path, Path.Combine(stills, "3 in flight with the birds.png"), true); }
                if (!hoverShot && since > 16) { hoverShot = true; File.Copy(path, Path.Combine(stills, "4 hovering, the flock draws in.png"), true); }
                if (!landingShot && landingAt >= 0 && t - landingAt > .8f) { landingShot = true; File.Copy(path, Path.Combine(stills, "5 landing, the birds peel away.png"), true); }
                t += dt;
                if (groundedAgain >= 0 && t - groundedAgain > 3) break;
            }
            Debug.Log($"CANDY_CAPTURE sequence {n} frames, airborne at {airborneAt:F1} s, landing at {landingAt:F1} s, grounded at {groundedAgain:F1} s, birds visible at end {r.birds?.Visible}");

            // Close-ups of the candy in the world's light.
            var cl = Dir("close-ups");
            r.flight.travel.SetPositionAndRotation(Vector3.zero, Quaternion.identity); r.flight.ResetToGround(); r.Settle(FlightIntent.Idle, .3f);
            var c = r.Centre;
            r.Shot(Path.Combine(cl, "1 face and eyes.png"), c + new Vector3(2.2f, .9f, 5.2f), c + new Vector3(0, .5f, 1.2f), 40);
            r.Shot(Path.Combine(cl, "2 side, candy body.png"), c + new Vector3(7.5f, .4f, 1), c, 45);
            r.flight.Teleport(new Vector3(20, 14, -25), 90, FlightState.Gliding, 9); r.Settle(Glide(), 1.2f);
            c = r.Centre;
            var sunDir = r.sun ? -r.sun.transform.forward : Vector3.up;
            r.Shot(Path.Combine(cl, "3 ears spread in the sun.png"), c + Vector3.up * 9 - r.Forward * 6 + Vector3.Cross(Vector3.up, r.Forward) * 9, c, 55);
            r.flight.Teleport(new Vector3(-150, 30, 200), -50, FlightState.Gliding, 9); r.Settle(Glide(), 1.2f);
            c = r.Centre;
            r.Shot(Path.Combine(cl, "4 sunset light through the ears.png"), c + r.Forward * 12 - Vector3.up * 1.5f + Vector3.Cross(Vector3.up, r.Forward) * 3, c, 50);
            r.cam.targetTexture = null; RenderTexture.active = null; Object.DestroyImmediate(r.rt);
            Debug.Log("CANDY_CAPTURE done");
        }
    }
}
