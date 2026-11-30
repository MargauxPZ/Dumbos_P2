using UnityEngine;
using UnityEngine.InputSystem;

namespace WhenElephantsFly.Flight
{
    /// <summary>
    /// Minimal flight feedback and the "Teach your elephant to fly" tutorial.
    /// Normal play: a small corner card (flight state, flapping effort, voice pitch on the player's own scale with
    /// the neutral band, rising / holding / sinking, tracking) plus short toasts. The world gives the rest of the
    /// feedback (ears, wind trails, sparkles).
    /// Keys: F1 tutorial / recalibrate · F2 details for debugging · H hide the card. Tab still opens DigiPhant's panel.
    /// </summary>
    [DefaultExecutionOrder(700)]
    public class FlightHud : MonoBehaviour
    {
        public ElephantFlight flight;
        public FlightInputHub hub;
        public FlightRecorder recorder;
        public bool showCard = true;
        public bool showDetails;
        [Tooltip("Start the tutorial automatically when this player has not calibrated yet.")]
        public bool tutorialWhenUncalibrated = true;

        public bool TutorialActive => step >= 0;
        public int TutorialStep => step;

        int step = -1;
        float stepTime, holdTime, doneTime = -10, toastUntil;
        string toast = "";
        bool leftSeen, rightSeen, subscribed;
        int takeoffsAtStep, landingsAtStep;
        GUIStyle title, body, small, chip;
        Texture2D panel, white;

        static readonly string[] Steps =
        {
            "Stand comfortably in front of the camera, arms relaxed.",
            "Extend both arms out to the sides, like an aeroplane.",
            "Flap your arms: raise and lower them, like a bird.",
            "Tilt your shoulders to the left… then to the right.",
            "Show both open palms in front of you, at shoulder height: stop!",
            "Hum a comfortable LOW note.",
            "Hum a comfortable MIDDLE note.",
            "Hum a comfortable HIGH note.",
            "Your first take-off: keep flapping until your feet leave the ground!",
            "Land safely: glide down and hum your low note near the ground.",
        };

        void Start()
        {
            if (flight && !subscribed) { flight.Event += OnEvent; subscribed = true; }
            bool calibrated = hub && hub.body && hub.body.calibrated && hub.voice && hub.voice.calibrated;
            if (tutorialWhenUncalibrated && !calibrated && Application.isPlaying) Begin();
        }

        void OnDestroy() { if (flight && subscribed) flight.Event -= OnEvent; }

        void OnEvent(string kind, string detail)
        {
            if (kind == "takeoff") Toast("Up you go!");
            else if (kind == "landed") Toast("Soft landing.");
            else if (kind == "collision") Toast("Bump! Steering around it…");
            else if (kind == "water") Toast("Too wet to land here: fly over solid ground.");
        }

        public void Toast(string text, float seconds = 2.2f) { toast = text; toastUntil = Time.unscaledTime + seconds; }

        public void Begin()
        {
            step = 0; stepTime = 0; holdTime = 0; leftSeen = rightSeen = false;
            if (flight) flight.allowTakeoff = false;
            recorder?.Log("tutorial", "start", "");
        }

        public void End(bool completed)
        {
            if (step < 0) return;
            recorder?.Log("tutorial", completed ? "complete" : "exit", $"step {step + 1}");
            step = -1;
            if (flight) flight.allowTakeoff = true;
            if (completed) { doneTime = Time.unscaledTime; Toast("Your elephant can fly!", 3.5f); }
        }

        void Next()
        {
            recorder?.Log("tutorial", "step done", $"{step + 1}: {Steps[step]}");
            step++; stepTime = 0; holdTime = 0;
            if (step >= Steps.Length) { End(true); return; }
            if (step == 8 && flight) { flight.allowTakeoff = true; takeoffsAtStep = flight.Takeoffs; }
            if (step == 9 && flight) landingsAtStep = flight.Landings;
            var voice = hub ? hub.voice : null;
            if (voice && voice.Listening)
            {
                if (step == 5) voice.BeginCapture(VoicePitchTracker.Capture.Noise, 1.5f);   // a quiet moment first
            }
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.f1Key.wasPressedThisFrame) { if (TutorialActive) End(false); else Begin(); }
                if (k.f2Key.wasPressedThisFrame) showDetails = !showDetails;
                if (k.hKey.wasPressedThisFrame) showCard = !showCard;
                if (TutorialActive && k.enterKey.wasPressedThisFrame) Next();
                if (TutorialActive && k.escapeKey.wasPressedThisFrame) End(false);
            }
            if (TutorialActive) Tutorial(Time.unscaledDeltaTime);
        }

        void Tutorial(float dt)
        {
            stepTime += dt;
            var i = hub ? hub.Current : FlightIntent.Idle;
            var b = hub ? hub.body : null;
            var v = hub ? hub.voice : null;
            switch (step)
            {
                case 0:
                    if (b && b.Fresh) holdTime += dt; else holdTime = 0;
                    if (holdTime > 1.5f && b.CalibrateFromCurrent()) { Toast("Got you!"); Next(); }
                    else if (hub && hub.BodySource == "keyboard") Next();     // keyboard play: nothing to calibrate
                    break;
                case 1: Hold(i.glide > .7f, 1); break;
                case 2: if (i.flapCycles >= 3) Next(); break;
                case 3:
                    if (i.bank < -.45f) leftSeen = true;
                    if (leftSeen && i.bank > .45f) rightSeen = true;
                    if (leftSeen && rightSeen) Next();
                    break;
                case 4: Hold(i.brake, .5f); break;
                case 5: case 6: case 7:
                    if (v && v.Listening)
                    {
                        var want = step == 5 ? VoicePitchTracker.Capture.Low : step == 6 ? VoicePitchTracker.Capture.Middle : VoicePitchTracker.Capture.High;
                        if (v.Capturing == VoicePitchTracker.Capture.None)
                        {
                            if (stepTime > .2f && v.LastCaptureResult.StartsWith(want.ToString()) && !v.LastCaptureResult.Contains("not enough")) { Toast(v.LastCaptureResult); Next(); }
                            else if (v.Present) v.BeginCapture(want, 2.5f);        // starts when the hum starts
                        }
                    }
                    else if (i.voice) Hold(step == 5 ? i.pitch < -.4f : step == 6 ? Mathf.Abs(i.pitch) < .2f : i.pitch > .4f, .6f);
                    break;
                case 8: if (flight && flight.Takeoffs > takeoffsAtStep) Next(); break;
                case 9: if (flight && flight.Landings > landingsAtStep) Next(); break;
            }
        }

        void Hold(bool condition, float seconds)
        {
            holdTime = condition ? holdTime + Time.unscaledDeltaTime : 0;
            if (holdTime >= seconds) Next();
        }

        // ---------------- drawing ----------------

        void Styles()
        {
            if (title != null) return;
            panel = Solid(new Color(1f, 1f, 1f, .82f));
            white = Solid(Color.white);
            title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = new Color(.08f, .12f, .26f) } };
            body = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true, normal = { textColor = new Color(.10f, .14f, .26f) } };
            small = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, normal = { textColor = new Color(.28f, .34f, .48f) } };
            chip = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter, normal = { background = panel, textColor = new Color(.08f, .12f, .26f) }, padding = new RectOffset(14, 14, 8, 8) };
        }

        static Texture2D Solid(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); t.hideFlags = HideFlags.HideAndDontSave; return t; }

        void OnGUI()
        {
            if (!flight) return;
            Styles();
            float s = Mathf.Clamp(Screen.height / 900f, .8f, 2f);
            var m = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            float w = Screen.width / s, h = Screen.height / s;

            if (TutorialActive) DrawTutorial(w, h);
            if (showCard) DrawCard(h);
            if (Time.unscaledTime < toastUntil)
            {
                var size = chip.CalcSize(new GUIContent(toast));
                GUI.Box(new Rect((w - size.x) / 2, Game.GameDirector.Active ? 78 : 24, size.x, size.y), toast, chip);   // below the game counter
            }
            if (showDetails) DrawDetails(w);
            GUI.matrix = m;
        }

        void DrawTutorial(float w, float h)
        {
            var r = new Rect(w / 2 - 280, h - 210, 560, 150);
            GUI.DrawTexture(r, panel);
            GUI.Label(new Rect(r.x + 20, r.y + 12, r.width - 40, 30), $"Teach your elephant to fly  //  {step + 1} / {Steps.Length}", title);
            GUI.Label(new Rect(r.x + 20, r.y + 48, r.width - 40, 52), Steps[step], body);
            string hint = "Enter: skip step   //   Esc: leave tutorial";
            var v = hub ? hub.voice : null;
            if (step >= 5 && step <= 7)
            {
                if (v && v.Listening)
                    hint = v.Capturing != VoicePitchTracker.Capture.None
                        ? (v.Capturing == VoicePitchTracker.Capture.Noise ? "Stay quiet for a moment…" : $"Listening… {v.CaptureProgress * 100:F0}%   ({(v.Present ? v.Hz.ToString("F0") + " Hz" : "keep humming")})")
                        : (step == 5 && v.LastCaptureResult.StartsWith("noise") ? "Thanks. Now hum, no need to be loud." : "Start humming when you are ready.");
                else hint = "No microphone: hold ↓ (low), N (middle) or ↑ (high).   " + hint;
            }
            if (step == 0 && !(hub && hub.body && hub.body.Fresh)) hint = "Waiting for the camera…  (keyboard: press Space to continue)   //   " + hint;
            if (step == 0 && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) Next();
            GUI.Label(new Rect(r.x + 20, r.y + 108, r.width - 40, 30), hint, small);
        }

        void DrawCard(float h)
        {
            var i = flight.LastIntent;
            var r = new Rect(18, h - 150, 230, 132);
            GUI.DrawTexture(r, panel);
            string state = flight.State switch
            {
                FlightState.Grounded => "On the ground",
                FlightState.Preparing => $"Getting ready… {flight.TakeoffCharge * 100:F0}%",
                FlightState.TakingOff => "Taking off!",
                FlightState.Flying => "Flying",
                FlightState.Gliding => "Gliding",
                FlightState.Hovering => "Hovering",
                FlightState.Landing => "Landing",
                _ => flight.State.ToString(),
            };
            GUI.Label(new Rect(r.x + 12, r.y + 8, 210, 24), state, title.fontSize == 22 ? new GUIStyle(title) { fontSize = 17 } : title);
            // Flap effort.
            GUI.Label(new Rect(r.x + 12, r.y + 36, 60, 18), "flap", small);
            Bar(new Rect(r.x + 52, r.y + 41, 120, 8), i.flap, new Color(1f, .45f, .05f));
            // Voice pitch on the player's own scale: low | neutral band | high.
            GUI.Label(new Rect(r.x + 12, r.y + 56, 60, 18), "voice", small);
            var strip = new Rect(r.x + 52, r.y + 61, 120, 8);
            Bar(strip, 0, Color.clear);
            var v = hub ? hub.voice : null;
            float dz = v ? v.deadZone : .25f;
            GUI.color = new Color(.75f, .9f, 1f, .9f);
            GUI.DrawTexture(new Rect(strip.center.x - strip.width * dz / 2.6f, strip.y, strip.width * dz / 1.3f, strip.height), white);
            if (i.voice)
            {
                float x = strip.center.x + Mathf.Clamp(i.pitch, -1.3f, 1.3f) / 1.3f * strip.width / 2;
                GUI.color = new Color(.45f, .3f, .85f);
                GUI.DrawTexture(new Rect(x - 4, strip.y - 3, 8, 14), white);
            }
            GUI.color = Color.white;
            string vertical = !i.voice ? "–" : i.vertical > .05f ? "▲ rising" : i.vertical < -.05f ? "▼ sinking" : "● holding";
            GUI.Label(new Rect(r.x + 178, r.y + 54, 60, 18), vertical, small);
            // Tracking.
            string bodySrc = hub ? hub.BodySource : "none", voiceSrc = hub ? hub.VoiceSource : "none";
            bool ok = bodySrc != "none";
            GUI.color = ok ? new Color(.4f, .8f, .5f) : new Color(.95f, .65f, .3f);
            GUI.DrawTexture(new Rect(r.x + 14, r.y + 83, 9, 9), white);
            GUI.color = Color.white;
            GUI.Label(new Rect(r.x + 28, r.y + 76, 200, 18), $"body: {bodySrc} // voice: {voiceSrc}", small);
            if (!string.IsNullOrEmpty(i.gesture) && i.gesture != "none" && i.gesture != "standing")
                GUI.Label(new Rect(r.x + 12, r.y + 98, 210, 18), i.gesture, small);
            GUI.Label(new Rect(r.x + 12, r.y + 112, 210, 18), recorder && recorder.Recording ? "● recording (F5)" : "F1 tutorial // H hide", small);
        }

        void Bar(Rect r, float value, Color c)
        {
            GUI.color = new Color(.85f, .82f, .9f, .9f); GUI.DrawTexture(r, white);
            GUI.color = c; GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(value), r.height), white);
            GUI.color = Color.white;
        }

        void DrawDetails(float w)
        {
            var i = flight.LastIntent;
            var b = hub ? hub.body : null; var v = hub ? hub.voice : null;
            string text =
                $"state {flight.State}  alt {flight.Altitude:F1} m  floor {flight.Floor:F1} ({(flight.FloorLandable ? "landable" : "not landable")})\n" +
                $"speed {flight.Speed:F1} m/s  vy {flight.VerticalSpeed:F2}  heading {flight.Heading:F0}°  bank {flight.Bank:F2}  charge {flight.TakeoffCharge:F2}\n" +
                $"flap {i.flap:F2} @ {i.flapRate:F2} Hz  cycles {i.flapCycles}  glide {i.glide:F2}  bank in {i.bank:F2}  lean in {i.lean:F2}  brake {i.brake}\n" +
                $"L arm {i.left.elevation:F0}/{i.left.elbow:F0}/{i.left.wrist:F0}  R arm {i.right.elevation:F0}/{i.right.elbow:F0}/{i.right.wrist:F0}  gesture {i.gesture}\n" +
                (b ? $"body fresh {b.Fresh}  packets {b.PacketsReceived}  tilt {b.ShoulderTiltDegrees:F1}°  lean {b.TorsoLeanDegrees:F1}°  hips {b.HipsVisible}  calibrated {b.calibrated}\n" : "") +
                (v ? $"voice {v.Status}  {v.Hz:F0} Hz (raw {v.RawHz:F0}, conf {v.Confidence:F2}, rms {v.Rms:F4})  norm {v.Normalized:F2}  vert {v.Vertical:F2}  range {v.lowHz:F0}/{v.middleHz:F0}/{v.highHz:F0} Hz\n" : "") +
                $"takeoffs {flight.Takeoffs}  landings {flight.Landings}  collisions {flight.Collisions}  recording {(recorder && recorder.Recording ? System.IO.Path.GetFileName(recorder.CurrentFile) : "off")}";
            var r = new Rect(w - 620, 16, 600, 150);
            GUI.DrawTexture(r, panel);
            GUI.Label(new Rect(r.x + 10, r.y + 8, r.width - 20, r.height - 16), text, small);
        }
    }
}
