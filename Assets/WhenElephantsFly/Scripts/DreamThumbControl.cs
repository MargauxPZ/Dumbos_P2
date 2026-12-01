using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using DigiPhant;
using UnityEngine;

namespace WhenElephantsFly
{
    /// <summary>
    /// Thumb steering for the dream world. Receives the bridge's thumb commands (MediaPipe Gesture
    /// Recognizer, base port + 3 = 5058) and feeds them to DigiPhant locomotion in Camera mode,
    /// replacing raised-hand travel and shoulder-tilt steering:
    ///   thumb up: forward (hold to run), thumb down: back, thumb to your left/right: turn, open hand / fist / no hand: stop.
    /// If no thumb data arrives (bridge without the gesture model), the normal pose controls stay in charge.
    /// Attaches itself automatically in scenes that contain DreamWorldBounds.
    /// </summary>
    public class DreamThumbControl : MonoBehaviour
    {
        [Serializable] class ThumbPacket { public int version; public float travel; public float turn; public string gesture; public int hands; }

        public DigiPhantLocomotion locomotion;
        public DigiPhantController controller;
        public bool useThumbs = true;
        [Tooltip("Seconds without a packet before thumbs count as 'no data' and pose controls take over.")]
        public float timeout = .6f;
        public bool showHint = true;

        UdpClient socket;
        Thread thread;
        volatile bool running;
        readonly object gate = new object();
        ThumbPacket latest;
        double latestTime = -1;
        double clock;
        GUIStyle hintStyle;
        readonly GUIContent hintContent = new GUIContent();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoAttach()
        {
            if (!DigiPhant.DigiPhantController.MachineVision) return;
            if (!FindAnyObjectByType<DreamWorldBounds>() || FindAnyObjectByType<DreamThumbControl>()) return;
            var loco = FindAnyObjectByType<DigiPhantLocomotion>();
            if (!loco) return;
            var c = loco.gameObject.AddComponent<DreamThumbControl>();
            c.locomotion = loco;
            c.controller = loco.GetComponent<DigiPhantController>();
        }

        void OnEnable()
        {
            if (!locomotion) locomotion = GetComponent<DigiPhantLocomotion>();
            if (!controller) controller = GetComponent<DigiPhantController>();
            if (locomotion) locomotion.externalMovement = Provide;
            int port = (controller ? controller.port : 5055) + 3;
            try
            {
                socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
                running = true;
                thread = new Thread(Receive) { IsBackground = true, Name = "Thumb gestures" };
                thread.Start();
            }
            catch (Exception e) { Debug.LogWarning("Thumb gestures: cannot open port " + port + ": " + e.Message); }
        }

        void OnDisable()
        {
            if (locomotion && locomotion.externalMovement == Provide) locomotion.externalMovement = null;
            running = false;
            socket?.Close();
            socket = null;
        }

        void Update() { Interlocked.Exchange(ref clock, Time.realtimeSinceStartupAsDouble); }

        void Receive()
        {
            var any = new IPEndPoint(IPAddress.Any, 0);
            while (running)
            {
                try
                {
                    var data = socket.Receive(ref any);
                    var packet = JsonUtility.FromJson<ThumbPacket>(Encoding.UTF8.GetString(data));
                    if (packet == null || packet.version != 1) continue;
                    lock (gate) { latest = packet; latestTime = Interlocked.CompareExchange(ref clock, 0, 0); }
                }
                catch (SocketException) { }
                catch (ObjectDisposedException) { return; }
                catch (ArgumentException) { }
            }
        }

        Vector2? Provide()
        {
            if (!useThumbs) return null;
            lock (gate)
            {
                if (latest == null || Time.realtimeSinceStartupAsDouble - latestTime > timeout) return null;
                return new Vector2(Mathf.Clamp(latest.travel, -1, 1), Mathf.Clamp(latest.turn, -1, 1));
            }
        }

        public string Describe()
        {
            lock (gate)
            {
                if (latest == null || Time.realtimeSinceStartupAsDouble - latestTime > timeout) return "Thumbs: no gesture data (using body controls)";
                if (latest.travel >= .95f) return "Thumb up (held): run";
                switch (latest.gesture)
                {
                    case "up": return "Thumb up: forward";
                    case "down": return "Thumb down: back";
                    case "left": return "Thumb left: turn left";
                    case "right": return "Thumb right: turn right";
                    case "none": return latest.hands > 0 ? "Stop" : "Show a thumb to move";
                    default: return "Thumbs: " + latest.gesture.Replace("+", " + ");
                }
            }
        }

        void OnGUI()
        {
            if (!showHint || !controller || controller.inputMode != InputMode.Camera) return;
            if (hintStyle == null) hintStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            hintStyle.fontSize = Mathf.Max(14, Screen.height / 45);
            var style = hintStyle;
            var text = Describe();
            hintContent.text = text;
            var size = style.CalcSize(hintContent);
            var rect = new Rect(Screen.width - size.x - 24, Screen.height - size.y - 20, size.x + 12, size.y + 6);
            GUI.color = new Color(0, 0, 0, .35f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 6, rect.y + 3, size.x, size.y), text, style);
        }
    }
}
