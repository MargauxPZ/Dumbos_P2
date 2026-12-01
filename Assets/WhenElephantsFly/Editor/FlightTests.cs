using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WhenElephantsFly.Flight;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// SIMULATED-INPUT tests of the flight system (no camera, no microphone). They drive the real components:
    ///  1. YIN pitch detection on synthetic voiced signals;
    ///  2. the voice pipeline (gate, octave rejection, calibration, dead zone, breathing grace);
    ///  3. the body tracker on synthetic MediaPipe landmark streams (flap, walking swing, glide, tilt, lean, palms, loss);
    ///  4. a scripted flight in the real scene (take-off → climb → glide → turns → accelerate → brake/hover →
    ///     descend → land → take off again), with research data recorded;
    ///  5. stills of the flying elephant across the dream world.
    /// These do not prove live MediaPipe or microphone behaviour: that needs a live test with a person.
    /// Batch: -executeMethod WhenElephantsFly.EditorTools.FlightTests.RunFromCommandLine
    /// </summary>
    public static class FlightTests
    {
        static int passed, failed;
        static readonly StringBuilder report = new StringBuilder();

        [MenuItem("DigiPhant/When Elephants Fly/Diagnostics/Run Flight Tests (simulated input)")]
        public static void RunMenu() => Run(true);

        public static void RunFromCommandLine()
        {
            EditorSceneManager.OpenScene(DreamWorldBuilder.ScenePath, OpenSceneMode.Single);
            bool captures = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noCaptures") < 0;
            Run(captures);
        }

        static void Run(bool captures)
        {
            passed = failed = 0; report.Clear();
            TestYin();
            TestVoice();
            TestBody();
            TestFlight();
            if (captures) CaptureFlight();
            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Captures", "flight-tests");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "report.txt"), report.ToString());
            Debug.Log($"FLIGHT_TESTS passed {passed} failed {failed}\n{report}");
        }

        static void Check(bool ok, string what)
        {
            if (ok) passed++; else failed++;
            string line = (ok ? "PASS " : "FAIL ") + what;
            report.AppendLine(line);
            Debug.Log("FLIGHT_TEST " + line);
        }

        // ---------------- 1. YIN ----------------

        static float[] Voice(float hz, int rate, int n, float noise, int seed, float amp = .3f)
        {
            var rng = new System.Random(seed);
            var x = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float v = Mathf.Sin(2 * Mathf.PI * hz * t) + .5f * Mathf.Sin(2 * Mathf.PI * 2 * hz * t + .3f) + .25f * Mathf.Sin(2 * Mathf.PI * 3 * hz * t + 1.1f);
                x[i] = amp * v / 1.75f + noise * (float)(rng.NextDouble() * 2 - 1);
            }
            return x;
        }

        static void TestYin()
        {
            int rate = 22050;
            float worst = 0;
            foreach (float hz in new[] { 85f, 110, 147, 196, 262, 330, 440, 587 })
            {
                float est = VoicePitchTracker.Yin(Voice(hz, rate, 1024, .01f, (int)hz), rate, 70, 1000, .15f, out float conf);
                float err = Mathf.Abs(est - hz) / hz;
                worst = Mathf.Max(worst, err);
                if (conf < .8f) Check(false, $"YIN confidence {conf:F2} at {hz} Hz");
            }
            Check(worst < .01f, $"YIN within 1% from 85 to 587 Hz with harmonics and noise (worst {worst * 100:F2}%)");
            var noise = Voice(0, rate, 1024, .3f, 7, 0);
            VoicePitchTracker.Yin(noise, rate, 70, 1000, .15f, out float nc);
            Check(nc < .8f, $"YIN gives low confidence on noise ({nc:F2})");
        }

        // ---------------- 2. voice pipeline ----------------

        static void TestVoice()
        {
            var go = new GameObject("Voice Test");
            var v = go.AddComponent<VoicePitchTracker>();
            v.listen = false;
            int rate = 22050; double t = 0;
            void Feed(float hz, float seconds, float amp = .25f, float noise = .002f)
            {
                for (float s = 0; s < seconds; s += 1 / 30f, t += 1 / 30.0)
                    v.Analyse(hz > 0 ? Voice(hz, rate, 1024, noise, (int)(t * 1000), amp) : Voice(0, rate, 1024, noise, (int)(t * 1000), 0), rate, t);
            }
            // Calibration: noise, then this player's own low, middle and high notes.
            v.BeginCaptureAt(VoicePitchTracker.Capture.Noise, 1, t); Feed(0, 1.2f);
            v.BeginCaptureAt(VoicePitchTracker.Capture.Low, 2, t); Feed(120, 2.2f);
            v.BeginCaptureAt(VoicePitchTracker.Capture.Middle, 2, t); Feed(170, 2.2f);
            v.BeginCaptureAt(VoicePitchTracker.Capture.High, 2, t); Feed(250, 2.2f);
            Check(v.calibrated && Mathf.Abs(v.lowHz - 120) < 3 && Mathf.Abs(v.middleHz - 170) < 3 && Mathf.Abs(v.highHz - 250) < 4,
                $"voice calibration low/mid/high = {v.lowHz:F0}/{v.middleHz:F0}/{v.highHz:F0} Hz (sang 120/170/250)");
            Feed(170, 1); Check(v.Valid && v.Vertical == 0, $"middle note holds altitude (vertical {v.Vertical:F2})");
            Feed(195, 1); float slight = v.Vertical;
            Feed(220, 1); float higher = v.Vertical;
            Check(slight > 0 && higher > slight + .15f && higher < 1,
                $"climb grows with pitch (vertical {slight:F2} at 195 Hz, {higher:F2} at 220 Hz)");
            Feed(245, 1); Check(v.Vertical > .6f, $"high note rises (vertical {v.Vertical:F2})");
            Feed(122, 1); Check(v.Vertical < -.6f, $"low note descends (vertical {v.Vertical:F2})");
            Feed(245, 1, .03f); Check(v.Vertical > .6f, $"soft humming works as well as loud (vertical {v.Vertical:F2} at 1/8 the level)");
            // Octave glitch: one frame an octave up must not move the pitch.
            Feed(170, 1); int before = v.Rejected;
            v.Analyse(Voice(340, rate, 1024, .002f, 99), rate, t); t += 1 / 30.0;
            Feed(170, .2f);
            Check(v.Rejected > before && Mathf.Abs(v.Hz - 170) < 8, $"octave glitch rejected (pitch stays {v.Hz:F0} Hz)");
            // Breathing: a short silence holds (valid, vertical → 0), a long one hands control back.
            Feed(245, .6f); Feed(0, .4f);
            Check(v.Valid && v.InGrace, "short breath keeps voice control (grace)");
            Feed(0, 1.5f);
            Check(!v.Valid, "longer silence returns control to flapping/gliding");
            Object.DestroyImmediate(go);
            PlayerPrefs.DeleteKey("flight.voice.calibrated");
        }

        // ---------------- 3. body tracker ----------------

        class Person
        {
            public float lElev = 8, rElev = 8, lElbow = 5, rElbow = 5, tilt, lean, handsFront;
            public bool palms, hipsVisible = true, visible = true;

            public BodyFlightTracker.Packet Packet(double t)
            {
                // World frame like MediaPipe's: metres, origin between the hips, y down, z toward the camera negative.
                var w = new Vector3[9];
                float lt = Mathf.Deg2Rad * lean;
                var shoulderMid = new Vector3(0, -.45f * Mathf.Cos(lt), -.45f * Mathf.Sin(lt));
                float dy = Mathf.Tan(Mathf.Deg2Rad * tilt) * .2f;                       // + = own left shoulder lower
                w[1] = shoulderMid + new Vector3(.2f, dy, 0); w[2] = shoulderMid + new Vector3(-.2f, -dy, 0);
                w[0] = shoulderMid + new Vector3(0, -.22f, 0);
                w[7] = new Vector3(.12f, 0, 0); w[8] = new Vector3(-.12f, 0, 0);
                Vector3 Arm(float elev, float side, float front)
                {
                    float e = Mathf.Deg2Rad * elev;
                    var lateral = new Vector3(side * Mathf.Sin(e), Mathf.Cos(e), 0);
                    return Vector3.Slerp(lateral, new Vector3(0, Mathf.Cos(e), -Mathf.Sin(e)), front).normalized;
                }
                var lu = Arm(lElev, 1, handsFront); var ru = Arm(rElev, -1, handsFront);
                w[3] = w[1] + lu * .28f; w[4] = w[2] + ru * .28f;
                Vector3 Fore(Vector3 upper, float bend, float side)
                {
                    var axis = Vector3.Cross(upper, side > 0 ? Vector3.back : Vector3.forward);
                    if (handsFront > .5f) axis = Vector3.Cross(upper, Vector3.right * side);
                    return Quaternion.AngleAxis(bend, axis.sqrMagnitude > 1e-4f ? axis.normalized : Vector3.forward) * upper;
                }
                w[5] = w[3] + Fore(lu, lElbow, 1) * .26f; w[6] = w[4] + Fore(ru, rElbow, -1) * .26f;
                var p = new float[36]; var wf = new float[27];
                for (int i = 0; i < 9; i++)
                {
                    float vis = visible ? (i >= 7 && !hipsVisible ? .1f : .95f) : .1f;
                    // Image: x = image right = the person's own left, y down; a simple orthographic camera.
                    p[i * 4] = .5f + w[i].x * .8f; p[i * 4 + 1] = .55f + w[i].y * .8f; p[i * 4 + 2] = w[i].z; p[i * 4 + 3] = vis;
                    wf[i * 3] = w[i].x; wf[i * 3 + 1] = w[i].y; wf[i * 3 + 2] = w[i].z;
                }
                return new BodyFlightTracker.Packet { version = 1, t = t * 1000, aspect = 1, p = p, w = wf, open = new[] { palms ? 1 : 0, palms ? 1 : 0 } };
            }
        }

        static void TestBody()
        {
            BodyFlightTracker New() { var go = new GameObject("Body Test"); return go.AddComponent<BodyFlightTracker>(); }
            void Run(BodyFlightTracker b, Person person, ref double t, float seconds, System.Action<Person, float> animate = null)
            {
                for (float s = 0; s < seconds; s += 1 / 30f, t += 1 / 30.0)
                {
                    animate?.Invoke(person, s);
                    b.Ingest(person.Packet(t), t);
                    b.Tick(t);
                }
            }
            double time = 0;
            var body = New(); var me = new Person();
            Run(body, me, ref time, 1);
            Check(body.Fresh && body.CalibrateFromCurrent(), "neutral pose calibrates (standing, arms down)");
            Check(body.Left.elevation < 20 && body.Right.elevation < 20, $"arms down read as down ({body.Left.elevation:F0}°, {body.Right.elevation:F0}°)");

            Run(body, me, ref time, 4.2f, (p, s) => { p.lElev = p.rElev = 80 + 55 * Mathf.Cos(2 * Mathf.PI * 1f * s); p.lElbow = p.rElbow = 15; });
            Check(body.FlapCycles >= 3, $"flapping both arms at 1 Hz counts cycles ({body.FlapCycles} in 4.2 s)");
            Check(Mathf.Abs(body.FlapRate - 1) < .2f, $"flap rate ≈ 1 Hz ({body.FlapRate:F2})");
            Check(body.Flap > .6f, $"large strokes give strong flap effort ({body.Flap:F2})");
            float small = 0;
            {
                var b2 = New(); var p2 = new Person(); double t2 = 0;
                Run(b2, p2, ref t2, 4, (p, s) => { p.lElev = p.rElev = 80 + 25 * Mathf.Cos(2 * Mathf.PI * s); });
                small = b2.Flap; Object.DestroyImmediate(b2.gameObject);
            }
            Check(small < body.Flap * .75f, $"smaller strokes give less effort ({small:F2} < {body.Flap:F2})");
            {
                var b3 = New(); var p3 = new Person(); double t3 = 0;
                Run(b3, p3, ref t3, 4, (p, s) => { p.lElev = 45 + 40 * Mathf.Sin(2 * Mathf.PI * s); p.rElev = 45 - 40 * Mathf.Sin(2 * Mathf.PI * s); });
                Check(b3.FlapCycles <= 1 && b3.Flap < .3f, $"alternating arm swings are not flapping (cycles {b3.FlapCycles}, effort {b3.Flap:F2})");
                Object.DestroyImmediate(b3.gameObject);
            }
            {
                var b4 = New(); var p4 = new Person(); double t4 = 0;
                Run(b4, p4, ref t4, .5f);
                p4.lElev = p4.rElev = 150;
                Run(b4, p4, ref t4, 2);
                Check(b4.FlapCycles == 0, "one raised-arm pose is not a flap (no take-off cycles)");
                Object.DestroyImmediate(b4.gameObject);
            }

            me.lElev = me.rElev = 90; me.lElbow = me.rElbow = 4;
            Run(body, me, ref time, 2.5f);
            Check(body.Glide > .9f, $"arms held out = glide ({body.Glide:F2})");

            me.tilt = 12; Run(body, me, ref time, 1);
            Check(body.BankValue < -.4f, $"left shoulder lower = turn left ({body.BankValue:F2})");
            me.tilt = -12; Run(body, me, ref time, 1);
            Check(body.BankValue > .4f, $"right shoulder lower = turn right ({body.BankValue:F2})");
            me.tilt = 2; Run(body, me, ref time, 1);
            Check(body.BankValue == 0, "small tilts stay in the dead zone");
            me.tilt = 0;

            me.lean = 16; Run(body, me, ref time, 1);
            Check(body.LeanValue > .6f, $"lean forward = accelerate ({body.LeanValue:F2}, {body.TorsoLeanDegrees:F1}°)");
            me.lean = -16; Run(body, me, ref time, 1);
            Check(body.LeanValue < -.6f, $"lean back = slow down ({body.LeanValue:F2})");
            me.lean = 0;

            me.lElev = me.rElev = 55; me.lElbow = me.rElbow = 100; me.handsFront = 1; me.palms = true;
            Run(body, me, ref time, .2f);
            Check(!body.Brake, "palms must be held a moment before braking");
            Run(body, me, ref time, .6f);
            Check(body.Brake, "open palms in front at shoulder height = brake" + (body.Brake ? "" : $" [{body.BrakeCheck}]"));
            me.palms = false; Run(body, me, ref time, .6f);
            Check(!body.Brake, "lowering the palms releases the brake");
            me.handsFront = 0;

            me.visible = false; Run(body, me, ref time, 1);
            Check(!body.Fresh && body.TrackingInterruptions >= 1, "losing the body is detected (tracking lost)");
            Object.DestroyImmediate(body.gameObject);

            // Zones: the left-third turner leans left to turn left, the right-third turner leans right to turn right,
            // and the centre flapper's shoulders and lean are ignored.
            float[] Turner(float side, float x, bool hips = true)
            {
                var s = new float[36];
                float a = Mathf.Deg2Rad * side;                                   // + = own left = image right
                var hip = new Vector2(x, .8f); var mid = hip + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * .3f;
                void Set(int i, Vector2 v, float vis) { s[i * 4] = v.x; s[i * 4 + 1] = v.y; s[i * 4 + 3] = vis; }
                for (int i = 0; i < 9; i++) Set(i, mid, .95f);
                Set(1, mid + new Vector2(.06f, 0), .95f); Set(2, mid - new Vector2(.06f, 0), .95f);
                Set(7, hip + new Vector2(.04f, 0), hips ? .95f : .1f); Set(8, hip - new Vector2(.04f, 0), hips ? .95f : .1f);
                return s;
            }
            var zoned = New(); var flapper = new Person(); float leanL = 0, leanR = 0; bool leftThere = true, rightThere = true;
            double tz = 0;
            void RunZones(float seconds)
            {
                for (float s = 0; s < seconds; s += 1 / 30f, tz += 1 / 30.0)
                {
                    var packet = flapper.Packet(tz);
                    packet.zones = 1;
                    packet.s = leftThere ? Turner(leanL, .15f) : new float[0];
                    packet.r = rightThere ? Turner(leanR, .85f) : new float[0];
                    if (!flapper.visible) { packet.p = new float[0]; packet.w = new float[0]; }
                    zoned.Ingest(packet, tz); zoned.Tick(tz);
                }
            }
            RunZones(1);
            Check(zoned.Zoned && zoned.Fresh && zoned.LeftTurnerFresh && zoned.RightTurnerFresh && zoned.CalibrateFromCurrent(),
                  "zones: both turners and the flapper calibrate together");
            leanL = 15; RunZones(1);
            Check(zoned.BankValue < -.4f, $"zones: left turner leaning to their left = turn left ({zoned.BankValue:F2}, {zoned.SideLeanDegrees:F1}°)");
            leanL = -15; RunZones(1);
            Check(zoned.BankValue == 0, $"zones: left turner leaning right does nothing ({zoned.BankValue:F2})");
            leanL = 0; leanR = -15; RunZones(1);
            Check(zoned.BankValue > .4f, $"zones: right turner leaning to their right = turn right ({zoned.BankValue:F2}, {zoned.RightSideLeanDegrees:F1}°)");
            leanR = 15; RunZones(1);
            Check(zoned.BankValue == 0, $"zones: right turner leaning left does nothing ({zoned.BankValue:F2})");
            leanL = 15; leanR = -15; RunZones(1);
            Check(Mathf.Abs(zoned.BankValue) < .2f, $"zones: both turners leaning out cancel ({zoned.BankValue:F2})");
            leanL = 2; leanR = -2; RunZones(1);
            Check(zoned.BankValue == 0, "zones: small sideways leans stay in the dead zone");
            leanL = 0; leanR = 0; flapper.tilt = 12; flapper.lean = 16; RunZones(1);
            Check(zoned.BankValue == 0 && zoned.LeanValue == 0, "zones: the flapper's shoulder tilt and lean do not steer or change speed");
            flapper.tilt = 0; flapper.lean = 0;
            flapper.visible = false; leanL = 15; RunZones(1);
            Check(zoned.Fresh && !zoned.FlapperFresh && zoned.BankValue < -.4f, "zones: steering works while the flapper is out of frame");
            flapper.visible = true; leftThere = false; RunZones(1);
            Check(zoned.FlapperFresh && !zoned.LeftTurnerFresh && zoned.BankValue == 0, "zones: left turner gone = no left turn");
            rightThere = false; RunZones(1);
            Check(zoned.FlapperFresh && !zoned.SteererFresh && zoned.BankValue == 0, "zones: no turners = fly straight");
            Object.DestroyImmediate(zoned.gameObject);
            PlayerPrefs.DeleteKey("flight.body.calibrated");
        }

        // ---------------- 4. scripted flight ----------------

        static void TestFlight()
        {
            var flight = Object.FindAnyObjectByType<ElephantFlight>();
            if (!flight) { Check(false, "ElephantFlight in the scene"); return; }
            var ears = flight.ears;
            var hub = flight.input;
            var recorder = Object.FindAnyObjectByType<FlightRecorder>();
            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Captures", "flight-tests");
            Directory.CreateDirectory(dir);
            recorder.folder = dir;
            recorder.Begin();
            var savedPos = flight.travel.position; var savedRot = flight.travel.rotation;
            flight.ResetToGround();
            float startAlt = flight.travel.position.y;
            var trace = new StringBuilder("t,state,x,y,z,heading,altitude,speed,vy\n");
            const float dt = 1 / 60f;
            float t = 0, flapStart = -1, maxStep = 0, lastY = flight.travel.position.y;
            string lastPhase = "";
            var marks = new Dictionary<string, (float alt, float heading, float speed, float y)>();
            var home = flight.travel.position;
            void Phase(string name, float seconds, bool flap = false, bool glide = false, float bank = 0, float lean = 0, bool brake = false, float? pitch = null, bool homing = false)
            {
                marks[name] = (flight.Altitude, flight.Heading, flight.Speed, flight.travel.position.y);
                for (float s = 0; s < seconds; s += dt, t += dt)
                {
                    if (flap) { if (flapStart < 0) flapStart = t; } else flapStart = -1;
                    float steer = bank;
                    if (homing)
                    {
                        // Steer back toward the start (solid, landable ground), like a player would.
                        var to = home - flight.travel.position;
                        steer = Mathf.Clamp(Mathf.DeltaAngle(flight.Heading, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg) / 40, -1, 1);
                    }
                    var intent = SimulatedFlightInput.Synth(flap ? t - flapStart : -1, 1.2f, 55, 85, glide, steer, lean, brake, pitch);
                    flight.Step(dt, intent);
                    ears.Step(dt);
                    float y = flight.travel.position.y;
                    maxStep = Mathf.Max(maxStep, Mathf.Abs(y - lastY)); lastY = y;
                    if (Mathf.Repeat(t, .1f) < dt)
                    {
                        trace.AppendLine($"{t:F2},{flight.State},{flight.travel.position.x:F2},{y:F2},{flight.travel.position.z:F2},{flight.Heading:F1},{flight.Altitude:F2},{flight.Speed:F2},{flight.VerticalSpeed:F2}");
                        recorder.SampleNow();
                    }
                }
                lastPhase = name;
            }
            int startTakeoffs = flight.Takeoffs, startLandings = flight.Landings, startCollisions = flight.Collisions;
            Phase("stand", 1);
            Check(flight.State == FlightState.Grounded, "standing still stays grounded");
            Phase("half a stroke", .6f, flap: true);
            Check(flight.State != FlightState.TakingOff && !flight.Airborne, "half a stroke does not take off");
            Phase("rest", 1.5f);
            Phase("take-off flapping", 1, flap: true);
            Check(flight.Takeoffs == startTakeoffs + 1 && flight.Airborne, $"the first full stroke takes off ({flight.State}, altitude {flight.Altitude:F1} m)");
            Phase("climb out", 4, flap: true);
            Phase("flap and hum high", 5, flap: true, pitch: .8f);
            float climbed = flight.Altitude - marks["flap and hum high"].alt;
            Check(climbed > 12, $"flapping + high note climbs ({climbed:F1} m in 5 s)");
            Phase("glide, middle note (settle)", 2, glide: true, pitch: 0);
            Phase("glide, middle note", 4, glide: true, pitch: 0);
            float glideLoss = marks["glide, middle note"].y - flight.travel.position.y;
            float settle = flight.travel.position.y - marks["glide, middle note (settle)"].y;
            Check(flight.State == FlightState.Gliding && glideLoss > 2 && glideLoss < 12, $"gliding without flapping drifts down, even on the middle note ({glideLoss:F2} m over 4 s; {settle:F1} m of climb momentum before that)");
            Phase("glide, tilt left", 3, glide: true, bank: -.8f, pitch: 0);
            float left = Mathf.DeltaAngle(marks["glide, tilt left"].heading, flight.Heading);
            Check(left < -40, $"tilting left turns left ({left:F0}°)");
            Phase("flap, tilt right", 3, flap: true, bank: .8f, pitch: 0);
            float right = Mathf.DeltaAngle(marks["flap, tilt right"].heading, flight.Heading);
            Check(right > 40, $"tilting right while flapping turns right ({right:F0}°)");
            Phase("flap level", 2, flap: true, pitch: 0);
            float cruise = flight.Speed;
            Phase("flap, lean forward", 3, flap: true, lean: 1, pitch: 0);
            Check(flight.Speed > cruise + 2, $"leaning forward accelerates ({cruise:F1} → {flight.Speed:F1} m/s)");
            Phase("flap, lean back", 3, flap: true, lean: -1, pitch: 0);
            Check(flight.Speed < cruise, $"leaning back slows down ({flight.Speed:F1} m/s)");
            Phase("brake", 3.5f, brake: true);
            Check(flight.State == FlightState.Hovering && flight.Speed < .6f, $"open palms brake to a hover ({flight.State}, {flight.Speed:F2} m/s)");
            var hoverPos = flight.travel.position;
            Phase("hover, hum high", 3, brake: true, pitch: .8f);
            float rise = flight.travel.position.y - hoverPos.y;
            float slide = Vector3.ProjectOnPlane(flight.travel.position - hoverPos, Vector3.up).magnitude;
            Check(rise > 6 && slide < 1.5f, $"hovering + high note rises straight up (+{rise:F1} m, {slide:F2} m sideways)");
            Phase("glide, silent", 5, glide: true);
            float sink = marks["glide, silent"].y - flight.travel.position.y;
            Check(sink > 3 && sink < 30, $"gliding from a standstill falls until the ears catch air ({sink:F1} m in 5 s)");
            Check(flight.Airborne, "silence alone never lands or crashes");
            Phase("fly home", 14, flap: true, pitch: 0, homing: true);
            Phase("glide home, hum low", 30, glide: true, pitch: -.9f, homing: true);
            if (flight.Airborne) Phase("hum low (more)", 30, glide: true, pitch: -.9f, homing: true);
            Check(flight.Landings == startLandings + 1 && flight.State == FlightState.Grounded,
                  $"humming low descends and lands ({flight.State}, landings {flight.Landings - startLandings}, floor {flight.Floor:F2})");
            Check(Mathf.Abs(flight.travel.position.y - flight.Floor) < .05f, "feet on the floor after landing");
            Phase("stand again", 1);
            Phase("take off again", 6, flap: true);
            Check(flight.Takeoffs == startTakeoffs + 2, "takes off again after landing");
            Check(maxStep < .2f, $"no sudden altitude changes (largest step {maxStep * 100:F1} cm per frame)");
            Check(flight.Collisions - startCollisions < 6, $"few collisions on this route ({flight.Collisions - startCollisions})");

            File.WriteAllText(Path.Combine(dir, "flight_trace.csv"), trace.ToString());
            recorder.End();
            Check(recorder.Rows > 500 && File.Exists(recorder.CurrentFile), $"research data written ({recorder.Rows} rows, {Path.GetFileName(recorder.CurrentFile)})");
            flight.travel.SetPositionAndRotation(savedPos, savedRot);
            flight.ResetToGround();
            ears.deploy = 0; ears.leftArm = ears.rightArm = ArmPose.Down; ears.bank = 0; ears.airspeed = 0; ears.Snap();

            // Entering Play mode re-initialises the rig while the bones still hold the last pose: the hanging ears
            // must come out the same (the pose is applied on the saved rest rotations, not on top of itself).
            ears.floorHeight = flight.Floor;
            ears.Snap(); var hangL = ears.LeftTip; var hangR = ears.RightTip;
            ears.Reinitialise(); ears.Snap();
            float earDrift = Mathf.Max(Vector3.Distance(hangL, ears.LeftTip), Vector3.Distance(hangR, ears.RightTip));
            Check(earDrift < .02f, $"ears hang the same after Play starts with posed bones (tips moved {earDrift * 100:F1} cm)");
            var head = ears.head ? ears.head.position : flight.travel.position;
            Check(ears.LeftTip.y < head.y && ears.RightTip.y < head.y, "both hanging ear tips below the head");
            float sideL = Vector3.Dot(ears.LeftTip - flight.travel.position, flight.travel.right), sideR = Vector3.Dot(ears.RightTip - flight.travel.position, flight.travel.right);
            Check(sideL < -.15f && sideR > .15f, $"each ear hangs on its own side (left {sideL:F2} m, right {sideR:F2} m)");

            // Standing, the ears fan gently now and then: visible, but never flapping or crossing sides.
            float fanMax = 0; bool fanSides = true;
            var restL = ears.LeftTip;
            for (int k = 0; k < Mathf.CeilToInt(ears.idleFanPeriod * 60); k++)
            {
                ears.Step(1 / 60f);
                fanMax = Mathf.Max(fanMax, Vector3.Distance(restL, ears.LeftTip));
                if (Vector3.Dot(ears.LeftTip - flight.travel.position, flight.travel.right) > -.15f) fanSides = false;
            }
            Check(fanMax > .1f && fanMax < 1.2f && fanSides, $"resting ears fan gently (tip moves up to {fanMax * 100:F0} cm)");
            ears.Snap();
        }

        // ---------------- 5. flight stills ----------------

        static void CaptureFlight()
        {
            var flight = Object.FindAnyObjectByType<ElephantFlight>();
            var ears = flight.ears;
            var rig = flight.cameraRig;
            var cam = rig ? rig.GetComponent<Camera>() : Camera.main;
            var lighting = Object.FindAnyObjectByType<SpatialLighting>();
            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Captures", "flight-tests");
            var savedPos = flight.travel.position; var savedRot = flight.travel.rotation;
            var savedCam = (cam.transform.position, cam.transform.rotation, cam.fieldOfView, cam.rect);
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.rect = new Rect(0, 0, 1, 1);
            cam.targetTexture = rt;
            for (int i = 0; i < 3; i++) cam.Render();
            var start = savedPos; float yaw0 = savedRot.eulerAngles.y;
            var donut = GameObject.Find("The Impossible Donut");
            var balloon = Object.FindAnyObjectByType<DreamBalloonDrift>();
            var hand = GameObject.Find("Left Hand (tapping)");
            var shots = new List<(string name, Vector3 at, float heading, FlightState state, float speed, float arms, float bank)>
            {
                ("01 take-off over the inflatables", start + Quaternion.Euler(0, yaw0, 0) * new Vector3(0, 7, 6), yaw0, FlightState.Flying, 6, 140, 0),
                ("02 gliding over the checkerboard hills", start + Quaternion.Euler(0, yaw0, 0) * new Vector3(-10, 24, 30), yaw0 - 20, FlightState.Gliding, 12, 92, -.6f),
                ("03 downstroke above the ring", start + Quaternion.Euler(0, yaw0, 0) * new Vector3(-6, 18, 8), yaw0 + 40, FlightState.Flying, 9, 40, .4f),
                ("04 over the gummy meadow", start + Quaternion.Euler(0, yaw0, 0) * new Vector3(10, 14, 60), yaw0 + 60, FlightState.Gliding, 11, 95, .3f),
            };
            if (donut) shots.Add(("05 approaching the donut", donut.transform.position + new Vector3(0, 2, -45), 0, FlightState.Flying, 8, 120, 0));
            if (balloon) shots.Add(("06 between the beignet balloons", balloon.transform.position + new Vector3(30, 10, 0), -90, FlightState.Gliding, 12, 90, -.3f));
            if (hand) { var h = hand.transform.position; var from = start + (h - start).normalized * 330; from.y = 330; shots.Add(("07 high enough to see the giant hands", from, Quaternion.LookRotation(h - from).eulerAngles.y, FlightState.Gliding, 13, 92, 0)); }
            foreach (var s in shots)
            {
                flight.Teleport(s.at, s.heading, s.state, s.speed);
                ears.deploy = 1; ears.airspeed = s.speed; ears.bank = s.bank; ears.floorHeight = flight.Floor;
                ears.leftArm = ears.rightArm = new ArmPose { elevation = s.arms, elbow = 8, wrist = 0 };
                var intent = FlightIntent.Idle; intent.tracking = true; intent.left = intent.right = ears.leftArm; intent.glide = s.state == FlightState.Gliding ? 1 : 0; intent.flap = s.state == FlightState.Flying ? 1 : 0; intent.bank = s.bank;
                for (int k = 0; k < 30; k++) { flight.Step(1 / 60f, intent); }
                flight.Teleport(s.at, s.heading, s.state, s.speed);     // stills: keep the chosen spot
                ears.Snap();
                if (lighting) lighting.ApplyAt(s.at);
                if (rig) { rig.mode = DreamCameraRig.Mode.Flying; rig.Snap(); }
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(dir, s.name + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            cam.targetTexture = null; RenderTexture.active = null; Object.DestroyImmediate(rt);
            flight.travel.SetPositionAndRotation(savedPos, savedRot);
            flight.ResetToGround();
            ears.deploy = 0; ears.leftArm = ears.rightArm = ArmPose.Down; ears.bank = 0; ears.airspeed = 0; ears.Snap();
            if (rig) { rig.mode = DreamCameraRig.Mode.Walking; rig.Snap(); }
            cam.transform.SetPositionAndRotation(savedCam.Item1, savedCam.Item2); cam.fieldOfView = savedCam.Item3; cam.rect = savedCam.Item4;
            if (lighting) lighting.ApplyAt(savedPos);
            Check(true, $"flight stills written ({shots.Count})");
        }
    }
}
