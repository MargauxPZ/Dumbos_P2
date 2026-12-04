using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WhenElephantsFly.Flight
{
    /// <summary>
    /// Shift+Tab: microphone debugging window for the VoicePitchTracker. Installs itself in any scene that has a tracker.
    /// Shows raw capture health (mic position advancing, digital silence, per-channel peaks, bridge packets) apart from
    /// the pitch analysis, and lets you switch source, device, sample rate, input channel and window, request permission,
    /// adjust the voice gate and inject a test tone. Visibility is remembered between sessions.
    /// </summary>
    [DefaultExecutionOrder(710)]
    public class MicDebugOverlay : MonoBehaviour
    {
        const string PrefKey = "flight.micdebug.visible";
        static readonly int[] Rates = { 8000, 16000, 22050, 24000, 44100, 48000, 96000 };
        static readonly int[] Windows = { 1024, 2048, 4096 };

        public VoicePitchTracker tracker;
        public FlightInputHub hub;
        public bool visible;

        Rect win = new Rect(16, 16, 460, 640);
        Vector2 scroll;
        string[] devices = new string[0];
        int lastPos = -1; float posChangedAt, nonZeroAt, openedAt;
        string permission = "unknown";
        Texture2D white;
        GUIStyle mono, warn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (FindAnyObjectByType<MicDebugOverlay>()) return;
            var t = FindAnyObjectByType<VoicePitchTracker>();
            if (!t) return;
            var o = t.gameObject.AddComponent<MicDebugOverlay>();
            o.tracker = t;
        }

        void Start()
        {
            visible = PlayerPrefs.GetInt(PrefKey, 1) == 1;
            if (!hub) hub = FindAnyObjectByType<FlightInputHub>();
            RefreshDevices();
            posChangedAt = nonZeroAt = openedAt = Time.unscaledTime;
            permission = Application.HasUserAuthorization(UserAuthorization.Microphone) ? "granted (Unity reports)" : "not granted";
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k != null && k.tabKey.wasPressedThisFrame && k.shiftKey.isPressed) SetVisible(!visible);
            if (!tracker) return;
            if (tracker.MicPosition != lastPos) { lastPos = tracker.MicPosition; posChangedAt = Time.unscaledTime; }
            if (tracker.Peak > 0) nonZeroAt = Time.unscaledTime;
        }

        public void SetVisible(bool on)
        {
            visible = on;
            PlayerPrefs.SetInt(PrefKey, on ? 1 : 0);
        }

        void RefreshDevices() => devices = Microphone.devices;

        void Restart()
        {
            tracker.Restart();
            lastPos = -1; posChangedAt = nonZeroAt = openedAt = Time.unscaledTime;
        }

        IEnumerator RequestPermission()
        {
            permission = "asking…";
            yield return Application.RequestUserAuthorization(UserAuthorization.Microphone);
            permission = Application.HasUserAuthorization(UserAuthorization.Microphone) ? "granted (Unity reports)" : "denied";
            RefreshDevices();
            Restart();
        }

        // ---------------- drawing ----------------

        void OnGUI()
        {
            if (!visible || !tracker) return;
            if (white == null) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); white.hideFlags = HideFlags.HideAndDontSave; }
            if (mono == null)
            {
                mono = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, richText = true };
                warn = new GUIStyle(mono) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, .78f, .3f) } };
            }
            float s = Mathf.Clamp(Screen.height / 900f, .8f, 2f);
            var m = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            win.height = Mathf.Min(win.height, Screen.height / s - 32);
            win = GUI.Window(0x4D1C, win, DrawWindow, "Mic debug (Shift+Tab)");
            GUI.matrix = m;
        }

        void DrawWindow(int id)
        {
            var t = tracker;
            if (GUI.Button(new Rect(win.width - 24, 2, 20, 16), "×")) { SetVisible(false); return; }
            scroll = GUILayout.BeginScrollView(scroll);

            GUILayout.Label(Diagnosis(), warn);
            GUILayout.Label($"status <b>{t.Status}</b> · listening {t.Listening} · {t.ActiveDevice}", mono);
            if (t.LastError != "") GUILayout.Label($"<color=#ff7070>error: {t.LastError}</color>", mono);

            if (hub)
            {
                Section("Flight");
                bool vf = GUILayout.Toggle(hub.VoiceFlap, " Voice flight: a high pitch flaps the ears (arms don't flap)");
                if (vf != hub.VoiceFlap) hub.VoiceFlap = vf;
            }

            // Levels
            Section("Level");
            float gate = Mathf.Max(t.minRms, t.noiseRms * t.noiseMargin);
            Meter("rms", t.Rms, gate);
            Meter("peak", t.Peak, -1);
            Waveform(t.LastWindow);
            GUILayout.Label($"rms {t.Rms:F5} · peak {t.Peak:F5} · gate {gate:F5} · silent for {Time.unscaledTime - nonZeroAt:F1}s", mono);
            GUILayout.Label($"pitch raw {t.RawHz:F0} Hz · smoothed {t.Hz:F0} Hz · conf {t.Confidence:F2} · present {t.Present} · rejected {t.Rejected}", mono);

            // Source
            Section("Source");
            GUILayout.BeginHorizontal();
            if (Toggle(!t.fromBridge, "Unity Microphone")) { t.fromBridge = false; Restart(); }
            if (Toggle(t.fromBridge, $"mic_bridge.py (udp {t.bridgePort})")) { t.fromBridge = true; Restart(); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Restart")) Restart();
            if (GUILayout.Button(t.Listening ? "Stop" : "Start")) { if (t.Listening) { t.StopMicrophone(); t.listen = false; } else Restart(); }
            bool tone = GUILayout.Toggle(t.testToneHz > 0, " test tone 220 Hz");
            t.testToneHz = tone ? 220 : 0;
            GUILayout.EndHorizontal();

            if (t.fromBridge) BridgeSection(t); else UnityMicSection(t);

            // Permission
            Section("Permission");
            GUILayout.Label($"Unity authorization: {permission}", mono);
            GUILayout.BeginHorizontal();
#if UNITY_EDITOR_OSX
            // Requesting from the editor aborts Unity when Hub launched it (macOS attributes the request to Hub).
            GUI.enabled = false;
            GUILayout.Button("Request mic permission (builds only)");
            GUI.enabled = true;
#else
            if (GUILayout.Button("Request mic permission")) StartCoroutine(RequestPermission());
#endif
            if (GUILayout.Button("Open macOS mic settings")) Application.OpenURL("x-apple.systempreferences:com.apple.preference.security?Privacy_Microphone");
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Copy TCC reset command (then quit Unity + Hub and relaunch)"))
                GUIUtility.systemCopyBuffer = "tccutil reset Microphone com.unity3d.UnityEditor5.x; tccutil reset Microphone com.unity3d.unityhub";

            // Gate
            Section("Voice gate");
            GUILayout.Label($"min RMS {t.minRms:F4}", mono);
            t.minRms = GUILayout.HorizontalSlider(t.minRms, 0, .02f);
            GUILayout.Label($"noise margin ×{t.noiseMargin:F1} (noise floor {t.noiseRms:F4})", mono);
            t.noiseMargin = GUILayout.HorizontalSlider(t.noiseMargin, 1, 6);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Reset noise floor")) t.noiseRms = .002f;
            if (GUILayout.Button("Gate off")) { t.minRms = 0; t.noiseRms = .0005f; t.noiseMargin = 1; }
            t.logLevels = GUILayout.Toggle(t.logLevels, " log levels");
            GUILayout.EndHorizontal();

            GUILayout.EndScrollView();
            GUI.DragWindow(new Rect(0, 0, win.width - 28, 20));
        }

        void UnityMicSection(VoicePitchTracker t)
        {
            Section("Device");
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{devices.Length} device(s)", mono);
            if (GUILayout.Button("Refresh", GUILayout.Width(80))) RefreshDevices();
            GUILayout.EndHorizontal();
            if (Toggle(string.IsNullOrEmpty(t.device), "System default")) { t.device = ""; Restart(); }
            foreach (var d in devices)
            {
                Microphone.GetDeviceCaps(d, out int lo, out int hi);
                string caps = hi > 0 ? $"{lo}–{hi} Hz" : "any rate";
                if (Toggle(t.device == d, $"{d}  ({caps})")) { t.device = d; Restart(); }
            }

            var clip = t.Clip;
            bool recording = Microphone.IsRecording(t.ActiveDevice == "system default" ? null : t.ActiveDevice);
            float stalled = Time.unscaledTime - posChangedAt;
            GUILayout.Label(clip != null
                ? $"clip {clip.frequency} Hz · {clip.channels} ch · recording {recording} · position {t.MicPosition} ({(stalled < .5f ? "moving" : $"<color=#ff7070>stalled {stalled:F1}s</color>")})"
                : "<color=#ff7070>no clip</color>", mono);

            Section("Sample rate");
            GUILayout.BeginHorizontal();
            foreach (var r in Rates)
                if (Toggle(t.sampleRate == r, (r / 1000f).ToString("0.##") + "k")) { t.sampleRate = r; Restart(); }
            GUILayout.EndHorizontal();

            Section("Input channel");
            int ch = clip ? clip.channels : 1;
            GUILayout.BeginHorizontal();
            for (int c = 0; c < Mathf.Max(ch, t.inputChannel + 1); c++)
                if (Toggle(t.inputChannel == c, $"in {c + 1}")) t.inputChannel = c;
            GUILayout.EndHorizontal();
            var peaks = t.ChannelPeaks;
            for (int c = 0; c < peaks.Length; c++) Meter($"in {c + 1}", peaks[c], -1);

            Section("Window");
            GUILayout.BeginHorizontal();
            foreach (var w in Windows)
                if (Toggle(t.window == w, w.ToString())) { t.window = w; Restart(); }
            GUILayout.EndHorizontal();
        }

        void BridgeSection(VoicePitchTracker t)
        {
            Section("Bridge");
            double age = t.BridgeLastPacketAge;
            GUILayout.Label($"packets {t.BridgePackets} · rate {t.BridgeRate} Hz · last packet {(t.BridgePackets == 0 ? "never" : $"{age:F2}s ago")}", mono);
            GUILayout.Label("Run: DigiPhantStarter/Tracking/.venv/bin/python Tools/mic_bridge.py --list", mono);
            if (GUILayout.Button("Copy bridge command"))
                GUIUtility.systemCopyBuffer = $"DigiPhantStarter/Tracking/.venv/bin/python Tools/mic_bridge.py --port {t.bridgePort} --rate {t.sampleRate}";
            Section("Window");
            GUILayout.BeginHorizontal();
            foreach (var w in Windows)
                if (Toggle(t.window == w, w.ToString())) { t.window = w; Restart(); }
            GUILayout.EndHorizontal();
        }

        string Diagnosis()
        {
            var t = tracker;
            float silent = Time.unscaledTime - nonZeroAt, since = Time.unscaledTime - openedAt;
            float gate = Mathf.Max(t.minRms, t.noiseRms * t.noiseMargin);
            if (t.testToneHz > 0) return t.Present ? "Test tone detected: analysis works, so the problem is capture." : "Test tone NOT detected: analysis/gate settings are the problem.";
            if (!t.Listening) return t.LastError != "" ? "Not listening: see error." : "Not listening: press Start.";
            if (t.fromBridge)
            {
                if (t.BridgePackets == 0) return "No UDP packets: mic_bridge.py isn't running (or on another port).";
                if (t.BridgeLastPacketAge > .5) return "Bridge stopped sending.";
                if (silent > 1) return "Bridge sends pure zeros: macOS is denying the mic to Python/Terminal.";
            }
            else
            {
                if (devices.Length == 0) return "Unity sees no microphones.";
                if (since > 1 && Time.unscaledTime - posChangedAt > 1) return "Mic position stalled: device not delivering (busy, unplugged, or blocked).";
                if (silent > 1) return "Pure digital silence: macOS is very likely denying the mic to Unity (TCC). Check Privacy ▸ Microphone, or try the bridge.";
            }
            if (t.Rms <= gate) return "Signal arrives but sits under the voice gate: hum louder, lower min RMS, or reset the noise floor.";
            return t.Present ? "OK: voice detected." : "Signal above gate, but no confident pitch (try humming a steady note).";
        }

        // ---------------- widgets ----------------

        void Section(string name) { GUILayout.Space(6); GUILayout.Label($"<b>{name}</b>", mono); }

        static bool Toggle(bool on, string label) => GUILayout.Toggle(on, label, GUI.skin.button) && !on;

        static float Db01(float x) => Mathf.InverseLerp(-80, 0, 20 * Mathf.Log10(Mathf.Max(x, 1e-5f)));

        void Meter(string label, float value, float marker)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, mono, GUILayout.Width(44));
            var r = GUILayoutUtility.GetRect(200, 12, GUILayout.ExpandWidth(true));
            GUI.color = new Color(0, 0, 0, .5f); GUI.DrawTexture(r, white);
            float f = Db01(value);
            GUI.color = f > .95f ? Color.red : value > marker && marker >= 0 ? new Color(.4f, 1, .5f) : new Color(.4f, .7f, 1);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * f, r.height), white);
            if (marker >= 0) { GUI.color = Color.yellow; GUI.DrawTexture(new Rect(r.x + r.width * Db01(marker) - 1, r.y - 2, 2, r.height + 4), white); }
            GUI.color = Color.white;
            GUILayout.Label($"{20 * Mathf.Log10(Mathf.Max(value, 1e-5f)):F0} dB", mono, GUILayout.Width(50));
            GUILayout.EndHorizontal();
        }

        void Waveform(float[] x)
        {
            var r = GUILayoutUtility.GetRect(200, 50, GUILayout.ExpandWidth(true));
            GUI.color = new Color(0, 0, 0, .5f); GUI.DrawTexture(r, white);
            GUI.color = new Color(.4f, 1, .5f);
            if (x != null && x.Length > 0)
            {
                int cols = Mathf.Max(1, (int)r.width);
                for (int c = 0; c < cols; c++)
                {
                    int a = c * x.Length / cols, b = Mathf.Max(a + 1, (c + 1) * x.Length / cols);
                    float lo = 0, hi = 0;
                    for (int i = a; i < b && i < x.Length; i++) { lo = Mathf.Min(lo, x[i]); hi = Mathf.Max(hi, x[i]); }
                    float mid = r.y + r.height / 2, half = r.height / 2;
                    float top = mid - Mathf.Clamp01(hi) * half, bottom = mid - Mathf.Clamp(lo, -1, 0) * half;
                    GUI.DrawTexture(new Rect(r.x + c, top, 1, Mathf.Max(1, bottom - top)), white);
                }
            }
            GUI.color = Color.white;
        }
    }
}
