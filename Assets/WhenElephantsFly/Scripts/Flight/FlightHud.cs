using UnityEngine;
using UnityEngine.InputSystem;

namespace WhenElephantsFly.Flight
{
    /// <summary>
    /// Minimal flight feedback.
    /// Normal play: a small corner readout without a background (flight state, bars for flapping effort, voice pitch
    /// on the player's own scale with the neutral band, and veer, plus tracking) plus short toasts. The world gives the rest of the
    /// feedback (ears, wind trails, sparkles).
    /// Keys: F2 details for debugging · H hide the card. Tab still opens DigiPhant's panel.
    /// </summary>
    [DefaultExecutionOrder(700)]
    public class FlightHud : MonoBehaviour
    {
        public ElephantFlight flight;
        public FlightInputHub hub;
        public FlightRecorder recorder;
        public bool showCard = true;
        public bool showDetails;

        float toastUntil;
        string toast = "";
        bool subscribed;
        GUIStyle title, small, chip, cardTitle, cardSmall;
        Texture2D panel, white;

        void Start()
        {
            if (flight && !subscribed) { flight.Event += OnEvent; subscribed = true; }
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

        void Update()
        {
            var v = hub ? hub.voice : null;
            if (v && v.CalibrationPrompt != "") Toast(v.CalibrationPrompt, .25f);
            var k = Keyboard.current;
            if (k == null) return;
            if (k.f2Key.wasPressedThisFrame) showDetails = !showDetails;
            if (k.hKey.wasPressedThisFrame) showCard = !showCard;
        }

        // ---------------- drawing ----------------

        void Styles()
        {
            if (title != null) return;
            panel = Solid(new Color(1f, 1f, 1f, .82f));
            white = Solid(Color.white);
            title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = new Color(.08f, .12f, .26f) } };
            small = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, normal = { textColor = new Color(.28f, .34f, .48f) } };
            cardTitle = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            cardSmall = new GUIStyle(GUI.skin.label) { fontSize = 12, normal = { textColor = new Color(1, 1, 1, .92f) } };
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

            if (showCard) DrawCard(h);
            if (Time.unscaledTime < toastUntil)
            {
                var size = chip.CalcSize(new GUIContent(toast));
                GUI.Box(new Rect((w - size.x) / 2, Game.GameDirector.Active ? 78 : 24, size.x, size.y), toast, chip);   // below the game counter
            }
            if (showDetails) DrawDetails(w);
            GUI.matrix = m;
        }

        void DrawCard(float h)
        {
            var i = flight.LastIntent;
            var r = new Rect(22, h - 132, 230, 116);
            string state = flight.State switch
            {
                FlightState.Grounded => "",
                FlightState.Preparing => $"Getting ready… {flight.TakeoffCharge * 100:F0}%",
                FlightState.TakingOff => "Taking off!",
                FlightState.Flying => "Flying",
                FlightState.Gliding => "Gliding",
                FlightState.Hovering => "Hovering",
                FlightState.Landing => "Landing",
                _ => flight.State.ToString(),
            };
            Shadowed(new Rect(r.x, r.y, 220, 26), state, cardTitle);

            var v = hub ? hub.voice : null;
            float dz = v ? v.deadZone : .25f;
            BarRow(r.y + 34, "flap", Mathf.Clamp01(i.flap), false, new Color(1f, .55f, .15f), 0);
            BarRow(r.y + 56, "voice", i.voice ? Mathf.Clamp(i.pitch, -1.3f, 1.3f) / 1.3f : 0, true, new Color(.62f, .48f, 1f), dz / 1.3f);
            BarRow(r.y + 78, "veer", Mathf.Clamp(i.bank, -1, 1), true, new Color(.35f, .85f, .95f), 0);

            string bodySrc = hub ? hub.BodySource : "none", voiceSrc = hub ? hub.VoiceSource : "none";
            GUI.color = bodySrc != "none" ? new Color(.45f, .9f, .55f) : new Color(1f, .7f, .3f);
            GUI.DrawTexture(new Rect(r.x + 1, r.y + 106, 7, 7), white);
            GUI.color = Color.white;
            string status = $"body: {bodySrc} // voice: {voiceSrc}";
            if (recorder && recorder.Recording) status += "  // ● rec";
            Shadowed(new Rect(r.x + 14, r.y + 100, 260, 18), status, cardSmall);
        }

        void BarRow(float y, string label, float value, bool centred, Color c, float band)
        {
            const float x = 22, bx = 70, bw = 140, bh = 8;
            Shadowed(new Rect(x, y - 5, 48, 18), label, cardSmall);
            var bar = new Rect(bx, y, bw, bh);
            GUI.color = new Color(0, 0, 0, .35f); GUI.DrawTexture(new Rect(bar.x - 1, bar.y - 1, bar.width + 2, bar.height + 2), white);
            GUI.color = new Color(1, 1, 1, .22f); GUI.DrawTexture(bar, white);
            if (band > 0)
            {
                GUI.color = new Color(1, 1, 1, .3f);
                GUI.DrawTexture(new Rect(bar.center.x - bw * band / 2, bar.y, bw * band, bh), white);
            }
            GUI.color = c;
            if (centred)
            {
                float half = bw / 2 * Mathf.Abs(value);
                GUI.DrawTexture(new Rect(value < 0 ? bar.center.x - half : bar.center.x, bar.y, half, bh), white);
                GUI.color = new Color(1, 1, 1, .8f);
                GUI.DrawTexture(new Rect(bar.center.x - .5f, bar.y - 2, 1, bh + 4), white);
            }
            else GUI.DrawTexture(new Rect(bar.x, bar.y, bw * value, bh), white);
            GUI.color = Color.white;
        }

        static void Shadowed(Rect r, string text, GUIStyle style)
        {
            var c = style.normal.textColor;
            style.normal.textColor = new Color(0, 0, 0, .6f);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, style);
            style.normal.textColor = c;
            GUI.Label(r, text, style);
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
