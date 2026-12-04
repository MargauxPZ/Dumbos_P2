using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WhenElephantsFly.Flight
{
    /// <summary>
    /// Real-time vocal pitch (fundamental frequency) for vertical flight control.
    ///  * YIN pitch detection (de Cheveigné and Kawahara, 2002) on the latest microphone window.
    ///  * Loudness never steers: the RMS level only decides whether a meaningful voice is present
    ///    (above the calibrated ambient noise × a margin), so nobody has to shout.
    ///  * Confidence filtering (YIN aperiodicity), octave-error rejection against a running median,
    ///    a limit on how fast the pitch may move (semitones per second) and exponential smoothing.
    ///  * Personal calibration: ambient noise, then the player's own comfortable low, middle and high notes.
    ///    Pitch is normalised in semitones against that range: −1 = low note, 0 = middle note, +1 = high note,
    ///    so high and low voices control the elephant equally well.
    ///  * A neutral dead zone around the middle note holds altitude; a short grace period after the voice stops
    ///    (breathing) holds altitude too, then voice control simply hands back to flapping / gliding.
    /// No audio is stored or sent anywhere: only the current analysis window lives in memory.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class VoicePitchTracker : MonoBehaviour
    {
        public enum Capture { None, Noise, Low, Middle, High }

        [Header("Microphone")]
        public bool listen = true;
        [Tooltip("Empty = the system default microphone. Otherwise the first device whose name contains this (e.g. \"Scarlett\"); falls back to the default if none does.")]
        public string device = "";
        [Tooltip("Interface input used when the device delivers several channels (0 = input 1).")]
        [Min(0)] public int inputChannel = 0;
        [Tooltip("Take the audio from Tools/mic_bridge.py over UDP instead of Unity's Microphone (works around Unity being denied the mic).")]
        public bool fromBridge = true;
        [Tooltip("UDP port mic_bridge.py sends to (bridge base port + 5).")]
        public int bridgePort = 5060;
        [Tooltip("Log the microphone level to the Console every 2 s (for checking the input).")]
        public bool logLevels = true;
        float nextLevelLog;
        [Min(8000)] public int sampleRate = 44100;
        [Tooltip("Analysis window, samples (2048 at 44.1 kHz ≈ 46 ms, enough for ~70 Hz).")]
        public int window = 2048;

        [Header("Pitch detection")]
        public float minHz = 70, maxHz = 1000;
        [Tooltip("YIN threshold (lower = stricter).")]
        [Range(.05f, .4f)] public float yinThreshold = .15f;
        [Tooltip("Minimum confidence (1 − YIN aperiodicity) for a pitch to be used.")]
        [Range(0, 1)] public float minConfidence = .8f;
        [Tooltip("Voice present when RMS > noise × this margin (and above the absolute floor).")]
        [Min(1)] public float noiseMargin = 2.5f;
        [Min(0)] public float minRms = .003f;
        [Tooltip("Largest pitch movement accepted per second, semitones (rejects glitches).")]
        [Min(1)] public float maxSemitonesPerSecond = 36;
        [Tooltip("Smoothing time of the pitch, seconds.")]
        [Min(0)] public float smoothing = .12f;

        [Header("Control")]
        [Tooltip("Neutral range around the middle note (in units of the calibrated half-range) that holds altitude.")]
        [Range(0, .6f)] public float deadZone = .25f;
        [Tooltip("Seconds the last command is held (fading to 'hold altitude') after the voice stops, e.g. to breathe.")]
        [Min(0)] public float graceSeconds = .8f;

        [Header("Calibration (per player)")]
        public bool calibrated;
        public float noiseRms = .002f;
        public float lowHz = 110, middleHz = 165, highHz = 250;

        // ---- outputs ----
        public bool Listening { get; private set; }
        public bool Present { get; private set; }          // a voice right now
        public bool Valid { get; private set; }            // usable for control (present, or within grace)
        public bool InGrace { get; private set; }
        public float Hz { get; private set; }
        public float RawHz { get; private set; }
        public float Confidence { get; private set; }
        public float Rms { get; private set; }
        public float Normalized { get; private set; }      // −1 low .. 0 middle .. +1 high
        public float Vertical { get; private set; }        // after the dead zone
        public int Rejected { get; private set; }
        public Capture Capturing { get; private set; }
        public float CaptureProgress { get; private set; }
        public string Status { get; private set; } = "off";

        public string ActiveDevice { get; private set; }

        // ---- diagnostics (MicDebugOverlay) ----
        [Tooltip("Debug: > 0 replaces the input with a sine of this frequency, to check analysis apart from capture.")]
        public float testToneHz;
        public float[] LastWindow => buffer;               // latest raw window, before analysis
        public float Peak { get; private set; }
        public AudioClip Clip => clip;
        public int MicPosition { get; private set; } = -1;
        public float[] ChannelPeaks { get; private set; } = new float[0];
        public long BridgePackets => Interlocked.Read(ref bridgePackets);
        public int BridgeRate => bridgeRate;
        public double BridgeLastPacketAge => Time.realtimeSinceStartupAsDouble - lastPacket;
        public string LastError { get; private set; } = "";
        long bridgePackets; volatile int bridgeRate;
        double tonePhase;

        public void Restart() { StopMicrophone(); listen = true; StartMicrophone(); }

        AudioClip clip;
        string activeDevice;
        float[] buffer, half, interleaved;
        float lastPresent = -10, semis = float.NaN, captureStart, captureLength;
        readonly List<float> history = new List<float>();
        int octaveRun; float octaveCandidate;
        readonly List<float> captured = new List<float>();
        double lastTime = -1;

        void OnEnable()
        {
            Load();
            if (Application.isPlaying && listen) StartMicrophone();
        }

        void OnDisable() => StopMicrophone();

        public void StartMicrophone()
        {
            LastError = "";
            if (fromBridge) { StartBridge(); return; }
            if (Microphone.devices.Length == 0) { Status = "no microphone"; LastError = "Microphone.devices is empty"; return; }
            string dev = activeDevice = FindDevice(device);
            Microphone.GetDeviceCaps(dev, out int minF, out int maxF);
            int rate = sampleRate;
            if (maxF > 0) rate = Mathf.Clamp(rate, minF, maxF);
            clip = Microphone.Start(dev, true, 1, rate);      // 1 s ring buffer, overwritten continuously
            sampleRate = rate;
            buffer = new float[window];
            Listening = clip != null;
            ActiveDevice = dev ?? "system default";
            Status = Listening ? "listening" : "microphone unavailable";
            if (!Listening) LastError = $"Microphone.Start({ActiveDevice}, {rate} Hz) returned null";
            Debug.Log($"[Voice] microphone: {ActiveDevice} ({(clip != null ? clip.channels : 0)} ch, {rate} Hz, input {inputChannel + 1})");
        }

        static string FindDevice(string wanted)
        {
            if (string.IsNullOrEmpty(wanted)) return null;
            foreach (var d in Microphone.devices) if (d == wanted) return d;
            foreach (var d in Microphone.devices) if (d.IndexOf(wanted, System.StringComparison.OrdinalIgnoreCase) >= 0) return d;
            Debug.LogWarning($"[Voice] no microphone matching \"{wanted}\"; using the system default.");
            return null;
        }

        public void StopMicrophone()
        {
            if (clip != null) Microphone.End(activeDevice);
            clip = null; Listening = false; MicPosition = -1; Status = "off";
            bridgeRunning = false;
            try { bridgeSocket?.Close(); } catch { }
            bridgeSocket = null;
        }

        // ---- mic bridge: mono float32 samples over UDP from Tools/mic_bridge.py ----
        UdpClient bridgeSocket; volatile bool bridgeRunning;
        readonly object ringGate = new object();
        float[] ring; int ringHead; long ringTotal, ringRead; double lastPacket = -10;

        void StartBridge()
        {
            buffer = new float[window];
            ring = new float[Mathf.Max(window * 4, 16384)]; ringHead = 0; ringTotal = ringRead = 0;
            try
            {
                bridgeSocket = new UdpClient(new IPEndPoint(IPAddress.Loopback, bridgePort));
                bridgeRunning = true;
                new Thread(ReceiveBridge) { IsBackground = true, Name = "Mic bridge" }.Start();
                Listening = true;
                ActiveDevice = $"mic bridge (udp {bridgePort})";
                Status = "waiting for mic bridge";
                Debug.Log($"[Voice] listening for Tools/mic_bridge.py on udp {bridgePort}");
            }
            catch (Exception e) { Status = "mic bridge port busy"; LastError = e.Message; Debug.LogWarning($"[Voice] cannot open udp {bridgePort}: {e.Message}"); }
        }

        void ReceiveBridge()
        {
            var any = new IPEndPoint(IPAddress.Any, 0);
            while (bridgeRunning)
            {
                try
                {
                    var bytes = bridgeSocket.Receive(ref any);
                    if (bytes.Length < 8) continue;
                    int rate = BitConverter.ToInt32(bytes, 0), n = (bytes.Length - 4) / 4;
                    lock (ringGate)
                    {
                        sampleRate = rate; bridgeRate = rate;
                        for (int i = 0; i < n; i++) { ring[ringHead] = BitConverter.ToSingle(bytes, 4 + 4 * i); ringHead = (ringHead + 1) % ring.Length; }
                        ringTotal += n;
                    }
                    Interlocked.Increment(ref bridgePackets);
                }
                catch (SocketException) { }
                catch (ObjectDisposedException) { return; }
                catch (Exception) { }
            }
        }

        bool ReadBridge()
        {
            lock (ringGate)
            {
                if (ringTotal > ringRead) { ringRead = ringTotal; lastPacket = Time.realtimeSinceStartupAsDouble; }
                if (ringTotal < window) return false;
                for (int i = 0; i < window; i++) buffer[i] = ring[(ringHead - window + i + ring.Length) % ring.Length];
            }
            return Time.realtimeSinceStartupAsDouble - lastPacket < .5;
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k != null && k.vKey.wasPressedThisFrame && calibrating == null && Listening) calibrating = StartCoroutine(CalibrateRoutine());
            if (testToneHz > 0)
            {
                if (buffer == null || buffer.Length != window) buffer = new float[window];
                double step = 2 * Math.PI * testToneHz / sampleRate;
                for (int i = 0; i < window; i++) { buffer[i] = .2f * (float)Math.Sin(tonePhase); tonePhase += step; }
                tonePhase %= 2 * Math.PI;
            }
            else if (fromBridge)
            {
                if (!Listening || !ReadBridge())
                {
                    if (Listening) Status = "waiting for mic bridge";
                    Present = false; Hold(Time.realtimeSinceStartupAsDouble, Time.deltaTime); return;
                }
            }
            else
            {
                if (!Listening || clip == null) { Present = false; Hold(Time.realtimeSinceStartupAsDouble, Time.deltaTime); return; }
                int pos = MicPosition = Microphone.GetPosition(activeDevice);
                if (pos < window) return;                          // ring buffer just wrapped; skip a frame
                int ch = clip.channels;
                if (ChannelPeaks.Length != ch) ChannelPeaks = new float[ch];
                if (ch <= 1) { clip.GetData(buffer, pos - window); ChannelPeaks[0] = PeakOf(buffer); }
                else
                {
                    // Multi-input interface: GetData is interleaved; keep only the chosen input.
                    if (interleaved == null || interleaved.Length != window * ch) interleaved = new float[window * ch];
                    clip.GetData(interleaved, pos - window);
                    int c = Mathf.Min(inputChannel, ch - 1);
                    for (int i = 0; i < window; i++) buffer[i] = interleaved[i * ch + c];
                    for (int cc = 0; cc < ch; cc++)
                    {
                        float p = 0;
                        for (int i = 0; i < window; i++) p = Mathf.Max(p, Mathf.Abs(interleaved[i * ch + cc]));
                        ChannelPeaks[cc] = p;
                    }
                }
            }
            Peak = PeakOf(buffer);
            // Halve the rate above 30 kHz (pairwise average): a quarter of the YIN cost, still ample for voices.
            if (sampleRate > 30000)
            {
                if (half == null || half.Length != window / 2) half = new float[window / 2];
                for (int i = 0; i < half.Length; i++) half[i] = (buffer[2 * i] + buffer[2 * i + 1]) * .5f;
                Analyse(half, sampleRate / 2, Time.realtimeSinceStartupAsDouble);
            }
            else Analyse(buffer, sampleRate, Time.realtimeSinceStartupAsDouble);
            if (logLevels && Time.unscaledTime >= nextLevelLog)
            {
                nextLevelLog = Time.unscaledTime + 2;
                Debug.Log($"[Voice] level rms {Rms:F4} peak {Peak:F4} (needs rms > {Mathf.Max(minRms, noiseRms * noiseMargin):F4})  status {Status}  pitch {RawHz:F0} Hz conf {Confidence:F2}");
            }
        }

        static float PeakOf(float[] x) { float p = 0; foreach (var v in x) p = Mathf.Max(p, Mathf.Abs(v)); return p; }

        /// <summary>Analyses one window of samples taken at <paramref name="time"/> seconds (public for tests).</summary>
        public void Analyse(float[] samples, int rate, double time)
        {
            float dt = lastTime < 0 ? .033f : Mathf.Clamp((float)(time - lastTime), .001f, .2f);
            lastTime = time;
            double sum = 0;
            for (int i = 0; i < samples.Length; i++) sum += samples[i] * samples[i];
            Rms = Mathf.Sqrt((float)(sum / samples.Length));

            if (Capturing == Capture.Noise) captured.Add(Rms);
            bool loudEnough = Rms > Mathf.Max(minRms, noiseRms * noiseMargin);
            Present = false;
            if (loudEnough)
            {
                float hz = Yin(samples, rate, minHz, maxHz, yinThreshold, out float conf);
                RawHz = hz; Confidence = conf;
                if (hz > 0 && conf >= minConfidence && Plausible(hz))
                {
                    float s = 12 * Mathf.Log(hz / 440f, 2);
                    if (float.IsNaN(semis) || time - lastPresent > graceSeconds) semis = s;
                    else
                    {
                        float step = maxSemitonesPerSecond * dt;
                        float target = Mathf.Clamp(s, semis - step, semis + step);
                        semis = Mathf.Lerp(semis, target, smoothing <= 0 ? 1 : 1 - Mathf.Exp(-dt / smoothing));
                    }
                    Hz = 440f * Mathf.Pow(2, semis / 12);
                    Present = true;
                    lastPresent = (float)time;
                    if (Capturing != Capture.None && Capturing != Capture.Noise) captured.Add(hz);
                }
                else if (hz > 0) Rejected++;
            }
            if (Capturing != Capture.None)
            {
                CaptureProgress = Mathf.Clamp01(((float)time - captureStart) / captureLength);
                if (CaptureProgress >= 1) FinishCapture();
            }
            Hold(time, dt);
        }

        void Hold(double time, float dt)
        {
            if (Present)
            {
                Normalized = Normalize(Hz);
                float a = Mathf.Abs(Normalized);
                Vertical = a <= deadZone ? 0 : Mathf.Sign(Normalized) * Mathf.Clamp01((a - deadZone) / (1 - deadZone));
                Valid = true; InGrace = false;
            }
            else if (time - lastPresent <= graceSeconds)
            {
                // Breathing: hold altitude rather than keep climbing or diving.
                Vertical = Mathf.MoveTowards(Vertical, 0, dt * 4);
                Valid = true; InGrace = true;
            }
            else { Valid = false; InGrace = false; Vertical = 0; }
            if (Listening) Status = Present ? "voice" : InGrace ? "breath" : "quiet";
        }

        /// <summary>Octave-error rejection: an estimate about an octave away from the recent median is a glitch.</summary>
        bool Plausible(float hz)
        {
            history.Add(hz);
            if (history.Count > 9) history.RemoveAt(0);
            if (history.Count < 5) return true;
            var sorted = new List<float>(history); sorted.Sort();
            float median = sorted[sorted.Count / 2];
            float ratio = hz / median;
            bool octave = Mathf.Abs(ratio - 2) < .12f || Mathf.Abs(ratio - .5f) < .06f;
            if (!octave) { octaveRun = 0; return true; }
            // An isolated octave jump is a detector error; a jump that persists is the singer really moving.
            history.RemoveAt(history.Count - 1);
            if (octaveRun > 0 && Mathf.Abs(12 * Mathf.Log(hz / octaveCandidate, 2)) < 1) octaveRun++; else { octaveRun = 1; octaveCandidate = hz; }
            if (octaveRun < 4) return false;
            history.Clear(); history.Add(hz); octaveRun = 0;
            semis = 12 * Mathf.Log(hz / 440f, 2);     // jump straight there (not a glitch)
            return true;
        }

        public float Normalize(float hz)
        {
            if (hz <= 0) return 0;
            float s = 12 * Mathf.Log(hz / middleHz, 2);
            float up = 12 * Mathf.Log(highHz / middleHz, 2), down = 12 * Mathf.Log(middleHz / lowHz, 2);
            return Mathf.Clamp(s >= 0 ? s / Mathf.Max(up, 1) : s / Mathf.Max(down, 1), -1.3f, 1.3f);
        }

        // ---------------- calibration ----------------

        public void BeginCapture(Capture what, float seconds)
        {
            Capturing = what; captured.Clear(); captureStart = (float)Time.realtimeSinceStartupAsDouble; captureLength = Mathf.Max(.5f, seconds);
            CaptureProgress = 0;
        }

        /// <summary>For tests: begin a capture at a given clock time.</summary>
        public void BeginCaptureAt(Capture what, float seconds, double time)
        {
            BeginCapture(what, seconds); captureStart = (float)time;
        }

        public string LastCaptureResult { get; private set; } = "";
        /// <summary>On-screen instruction while the guided calibration (V key) runs; empty otherwise.</summary>
        public string CalibrationPrompt { get; private set; } = "";
        Coroutine calibrating;

        IEnumerator CalibrateRoutine()
        {
            var steps = new (Capture what, string say)[]
            {
                (Capture.Noise, "stay quiet"),
                (Capture.Low, "hum your LOW comfortable note"),
                (Capture.Middle, "hum your MIDDLE note"),
                (Capture.High, "hum your HIGH comfortable note"),
            };
            for (int s = 0; s < steps.Length; s++)
            {
                var (what, say) = steps[s];
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    CalibrationPrompt = $"Voice calibration {s + 1}/4: get ready to {say}…";
                    yield return new WaitForSecondsRealtime(1.5f);
                    BeginCapture(what, 3);
                    while (Capturing != Capture.None)
                    {
                        if (!Listening) { CalibrationPrompt = ""; calibrating = null; yield break; }
                        CalibrationPrompt = $"Voice calibration {s + 1}/4: {say} now  {CaptureProgress * 100:F0}%";
                        yield return null;
                    }
                    CalibrationPrompt = LastCaptureResult;
                    yield return new WaitForSecondsRealtime(1.2f);
                    if (!LastCaptureResult.Contains("try again")) break;
                }
            }
            CalibrationPrompt = $"Voice calibrated: low {lowHz:F0} // middle {middleHz:F0} // high {highHz:F0} Hz";
            yield return new WaitForSecondsRealtime(3f);
            CalibrationPrompt = "";
            calibrating = null;
        }

        void FinishCapture()
        {
            var what = Capturing;
            Capturing = Capture.None;
            if (what == Capture.Noise)
            {
                if (captured.Count > 0) { captured.Sort(); noiseRms = Mathf.Max(.0005f, captured[captured.Count * 3 / 4]); }
                LastCaptureResult = $"noise {noiseRms:F4}";
            }
            else if (captured.Count >= 12)
            {
                captured.Sort();
                float hz = captured[captured.Count / 2];
                if (what == Capture.Low) lowHz = hz; else if (what == Capture.Middle) middleHz = hz; else highHz = hz;
                LastCaptureResult = $"{what} {hz:F0} Hz";
            }
            else { LastCaptureResult = $"{what}: not enough voice, try again"; return; }
            // A usable range needs the notes in order and a few semitones apart.
            calibrated = lowHz < middleHz && middleHz < highHz && 12 * Mathf.Log(highHz / lowHz, 2) >= 5;
            if (what == Capture.High && !calibrated) LastCaptureResult += " (notes too close: keeping defaults where needed)";
            if (what == Capture.High) Repair();
            Save();
        }

        void Repair()
        {
            if (middleHz <= lowHz * 1.12f) middleHz = lowHz * 1.26f;      // at least ~2 semitones apart
            if (highHz <= middleHz * 1.12f) highHz = middleHz * 1.33f;
            calibrated = true;
        }

        void Save()
        {
            PlayerPrefs.SetFloat("flight.voice.noise", noiseRms);
            PlayerPrefs.SetFloat("flight.voice.low", lowHz);
            PlayerPrefs.SetFloat("flight.voice.mid", middleHz);
            PlayerPrefs.SetFloat("flight.voice.high", highHz);
            PlayerPrefs.SetInt("flight.voice.calibrated", calibrated ? 1 : 0);
            PlayerPrefs.Save();
        }

        void Load()
        {
            if (!Application.isPlaying || PlayerPrefs.GetInt("flight.voice.calibrated", 0) != 1) return;
            noiseRms = PlayerPrefs.GetFloat("flight.voice.noise", noiseRms);
            lowHz = PlayerPrefs.GetFloat("flight.voice.low", lowHz);
            middleHz = PlayerPrefs.GetFloat("flight.voice.mid", middleHz);
            highHz = PlayerPrefs.GetFloat("flight.voice.high", highHz);
            calibrated = true;
        }

        // ---------------- YIN ----------------

        static float[] diff;

        /// <summary>
        /// YIN fundamental frequency estimate. Returns Hz (0 if none) and confidence = 1 − aperiodicity.
        /// Steps: difference function, cumulative mean normalised difference, absolute threshold
        /// (first dip below it, then its local minimum), parabolic interpolation.
        /// </summary>
        public static float Yin(float[] x, int rate, float minHz, float maxHz, float threshold, out float confidence)
        {
            confidence = 0;
            int maxTau = Mathf.Min(x.Length / 2, Mathf.CeilToInt(rate / minHz));
            int minTau = Mathf.Max(2, Mathf.FloorToInt(rate / maxHz));
            if (maxTau <= minTau + 2) return 0;
            if (diff == null || diff.Length < maxTau + 1) diff = new float[maxTau + 1];
            int n = x.Length - maxTau;
            for (int tau = 1; tau <= maxTau; tau++)
            {
                float s = 0;
                for (int i = 0; i < n; i++) { float d = x[i] - x[i + tau]; s += d * d; }
                diff[tau] = s;
            }
            // Cumulative mean normalised difference.
            diff[0] = 1;
            float running = 0;
            for (int tau = 1; tau <= maxTau; tau++)
            {
                running += diff[tau];
                diff[tau] = running > 0 ? diff[tau] * tau / running : 1;
            }
            int best = -1;
            for (int tau = minTau; tau <= maxTau; tau++)
            {
                if (diff[tau] < threshold)
                {
                    while (tau + 1 <= maxTau && diff[tau + 1] < diff[tau]) tau++;
                    best = tau; break;
                }
            }
            if (best < 0)
            {
                // No dip under the threshold: take the global minimum, flagged by its (low) confidence.
                float m = float.MaxValue;
                for (int tau = minTau; tau <= maxTau; tau++) if (diff[tau] < m) { m = diff[tau]; best = tau; }
            }
            if (best <= 0) return 0;
            confidence = Mathf.Clamp01(1 - diff[best]);
            float refined = best;
            if (best > 1 && best < maxTau)
            {
                float a = diff[best - 1], b = diff[best], c = diff[best + 1];
                float den = a - 2 * b + c;
                if (Mathf.Abs(den) > 1e-9f) refined = best + .5f * (a - c) / den;
            }
            return rate / refined;
        }
    }
}
