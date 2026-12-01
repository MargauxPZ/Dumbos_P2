using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace WhenElephantsFly.Flight
{
    /// <summary>
    /// Turns P1's MediaPipe landmarks (sent by the bridge on base port + 4, see dream_gestures.flight_packet)
    /// into the body channels of a <see cref="FlightIntent"/>:
    ///   arm angles (shoulder elevation, elbow bend, forearm) → ears;
    ///   repeated synchronised strokes → flap effort, rate and cycle count;
    ///   both arms held out still → glide;
    ///   shoulder tilt (image plane) → bank;   torso lean (metric world landmarks) → speed;
    ///   open palms at shoulder height in front of the body, held → brake.
    /// Everything is normalised to the player's body (shoulder width, calibrated neutral pose), filtered
    /// (one-euro filters, hysteresis, persistence) and confidence-gated. Raw coordinates never drive the
    /// elephant directly. Landmark sides are the person's own (MediaPipe on the unmirrored camera frame),
    /// so left and right stay correct whether or not a preview is mirrored.
    /// Zones mode (packet.zones = 1, three players): the bridge splits the frame into thirds. 'p'/'w' are the
    /// flapper (centre third: arms, flap, glide, brake; they also sing). 's' is the left turner, whose lean to
    /// their left turns left, and 'r' the right turner, whose lean to their right turns right; leans the other
    /// way are ignored. Body lean does not change speed in this mode.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class BodyFlightTracker : MonoBehaviour
    {
        [Serializable]
        public class Packet { public int version; public double t; public float aspect = 1.333f; public float[] p; public float[] w; public int[] open; public float[] s; public float[] r; public int zones; }

        // Landmark slots in the packet (see FLIGHT_LANDMARKS in dream_gestures.py).
        const int Nose = 0, LShoulder = 1, RShoulder = 2, LElbow = 3, RElbow = 4, LWrist = 5, RWrist = 6, LHip = 7, RHip = 8;

        [Header("Connection")]
        [Tooltip("UDP port (bridge base port + 4).")]
        public int port = 5059;
        [Tooltip("Seconds without a usable packet before tracking counts as lost.")]
        [Min(.1f)] public float timeout = .5f;
        [Range(0, 1)] public float minVisibility = .5f;

        [Header("Filtering (one-euro)")]
        [Min(.01f)] public float minCutoff = 1.6f;
        [Min(0)] public float beta = .5f;

        [Header("Flapping")]
        [Tooltip("Minimum change of arm elevation (degrees) that counts as a stroke.")]
        [Min(5)] public float minStroke = 28;
        [Tooltip("Stroke size (degrees, top to bottom) that counts as full effort.")]
        [Min(10)] public float fullStroke = 90;
        [Tooltip("Share of recent frames in which both arms must move the same way (rejects walking-style swings).")]
        [Range(0, 1)] public float minSync = .65f;
        [Tooltip("Flapping fades out this long after the last stroke, seconds.")]
        [Min(.2f)] public float flapHold = 1.2f;

        [Header("Glide (airplane arms)")]
        public Vector2 glideElevation = new Vector2(62, 118);
        [Tooltip("Maximum elbow bend for 'arms extended', degrees.")]
        [Min(0)] public float glideMaxElbow = 40;
        [Tooltip("Maximum arm movement while gliding, degrees per second.")]
        [Min(5)] public float glideMaxSpeed = 45;
        [Min(0)] public float glideHold = .3f;

        [Header("Steering (shoulder tilt)")]
        [Tooltip("Tilt (degrees) that gives a full-strength turn.")]
        [Min(2)] public float fullTilt = 16;
        [Min(0)] public float tiltDeadZone = 3.5f;

        [Header("Steering (zones: left turner leans left, right turner leans right)")]
        [Tooltip("Sideways lean (degrees from the calibrated neutral) that gives a full-strength turn.")]
        [Min(2)] public float fullSideLean = 14;
        [Min(0)] public float sideLeanDeadZone = 3;

        [Header("Speed (torso lean)")]
        [Tooltip("Lean (degrees from the calibrated neutral) that gives full acceleration / braking.")]
        [Min(2)] public float fullLean = 14;
        [Min(0)] public float leanDeadZone = 4;
        [Tooltip("If the hips are not visible, use the apparent shoulder width instead (leaning toward the camera makes it larger).")]
        public bool shoulderScaleFallback = true;
        [Tooltip("Relative shoulder-width change that counts as a full lean (fallback).")]
        [Min(.02f)] public float fullScaleChange = .12f;

        [Header("Brake (open palms)")]
        [Tooltip("Seconds the palms must be held before braking (prevents accidental brakes while flapping).")]
        [Min(0)] public float brakeConfirm = .35f;
        [Min(0)] public float brakeRelease = .25f;
        [Tooltip("Largest distance between the hands (in shoulder widths) that still counts as 'in front of the body'.")]
        [Min(1)] public float brakeMaxSpan = 2.8f;
        [Tooltip("Minimum elbow bend for the brake (straight arms are a glide, not a stop).")]
        [Range(0, 120)] public float brakeMinElbow = 35;

        [Header("Calibration (neutral standing pose)")]
        public bool calibrated;
        public float neutralTilt, neutralLean, neutralShoulderWidth = .25f, neutralSideLean;
        [Tooltip("Zones: the right turner's neutral sideways lean and shoulder tilt (neutralSideLean / neutralTilt are the left turner's).")]
        public float neutralSideLeanRight, neutralTiltRight;
        public Vector3 torsoDown = Vector3.down;

        // ---- outputs ----
        public bool Fresh { get; private set; }
        public ArmPose Left { get; private set; } = ArmPose.Down;
        public ArmPose Right { get; private set; } = ArmPose.Down;
        public float Flap { get; private set; }
        public float FlapRate { get; private set; }
        public int FlapCycles { get; private set; }
        public int FlapBeats { get; private set; }
        public float Glide { get; private set; }
        public float BankValue { get; private set; }
        public float LeanValue { get; private set; }
        public bool Brake { get; private set; }
        public float ShoulderTiltDegrees { get; private set; }
        public float TorsoLeanDegrees { get; private set; }
        public bool HipsVisible { get; private set; }
        /// <summary>Zones mode: the last packet split players into left turner / flapper / right turner.</summary>
        public bool Zoned { get; private set; }
        public bool FlapperFresh { get; private set; }
        /// <summary>Zones mode: at least one turner is tracked.</summary>
        public bool SteererFresh => LeftTurnerFresh || RightTurnerFresh;
        public bool LeftTurnerFresh => leftTurner.fresh;
        public bool RightTurnerFresh => rightTurner.fresh;
        /// <summary>Left / right turner's sideways lean, degrees, + = toward their own left (shoulder tilt when hips are hidden).</summary>
        public float SideLeanDegrees => leftTurner.side;
        public float RightSideLeanDegrees => rightTurner.side;
        public string Gesture { get; private set; } = "none";
        public int PacketsReceived { get; private set; }
        /// <summary>Why the brake is or is not recognised (debug overlay, tests).</summary>
        public string BrakeCheck { get; private set; } = "";
        public int TrackingInterruptions { get; private set; }
        public float[] LastImageLandmarks { get; private set; }

        UdpClient socket; Thread thread; volatile bool running;
        readonly object gate = new object();
        readonly Queue<(Packet packet, double received)> inbox = new Queue<(Packet, double)>();
        double clock, lastGood = -10;
        readonly OneEuro[] filters = new OneEuro[6];

        class Turner
        {
            public double lastGood = -10;
            public OneEuro filter = new OneEuro();
            public float side, tilt, bank;
            public bool hips, fresh;
        }
        Turner leftTurner = new Turner(), rightTurner = new Turner();
        float lastElevation = float.NaN, prevL = float.NaN, prevR = float.NaN;
        int strokeDir; float extreme, lastTop = -1, lastBottom = -1, lastStrokeAt = -10, amplitude;
        readonly Queue<int> syncHistory = new Queue<int>();
        float glideTimer, brakeOn, brakeOff, now;
        double lastTick = -1, lastIngest = -1;
        bool wasFresh;

        void OnEnable()
        {
            for (int i = 0; i < filters.Length; i++) filters[i] = new OneEuro();
            leftTurner = new Turner(); rightTurner = new Turner();
            Load();
            if (!Application.isPlaying || !DigiPhant.DigiPhantController.MachineVision) return;
            try
            {
                socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
                running = true;
                thread = new Thread(Receive) { IsBackground = true, Name = "Flight landmarks" };
                thread.Start();
            }
            catch (Exception e) { Debug.LogWarning($"Flight tracking: cannot open port {port}: {e.Message}"); }
        }

        void OnDisable()
        {
            running = false;
            try { socket?.Close(); } catch { }
            socket = null;
        }

        void Receive()
        {
            var any = new IPEndPoint(IPAddress.Any, 0);
            while (running)
            {
                try
                {
                    var bytes = socket.Receive(ref any);
                    var packet = JsonUtility.FromJson<Packet>(Encoding.UTF8.GetString(bytes));
                    if (packet == null || packet.version != 1) continue;
                    lock (gate) { inbox.Enqueue((packet, clock)); while (inbox.Count > 30) inbox.Dequeue(); }
                }
                catch (SocketException) { }
                catch (ObjectDisposedException) { return; }
                catch (Exception) { }
            }
        }

        void Update()
        {
            clock = Time.realtimeSinceStartupAsDouble;
            var batch = new List<(Packet, double)>();
            lock (gate) { while (inbox.Count > 0) batch.Add(inbox.Dequeue()); }
            foreach (var (p, _) in batch) Ingest(p, clock);
            Tick(clock);
        }

        /// <summary>Re-evaluates freshness and decays signals when no packet arrives (call every frame).</summary>
        public void Tick(double time)
        {
            float dt = lastTick < 0 ? 0 : Mathf.Clamp((float)(time - lastTick), 0, .2f);
            lastTick = time;
            now = (float)time;
            FlapperFresh = time - lastGood <= timeout;
            leftTurner.fresh = Zoned && time - leftTurner.lastGood <= timeout;
            rightTurner.fresh = Zoned && time - rightTurner.lastGood <= timeout;
            bool fresh = FlapperFresh || SteererFresh;
            if (wasFresh && !fresh) TrackingInterruptions++;
            wasFresh = fresh;
            Fresh = fresh;
            if (Zoned)
            {
                if (!leftTurner.fresh) leftTurner.bank = 0;
                if (!rightTurner.fresh) rightTurner.bank = 0;
                BankValue = Mathf.Clamp(leftTurner.bank + rightTurner.bank, -1, 1);
            }
            if (!FlapperFresh)
            {
                Flap = Mathf.MoveTowards(Flap, 0, dt);
                Glide = 0; Brake = false; LeanValue = 0;
                if (!Zoned) BankValue = 0;
                Gesture = fresh ? Describe() : "no body";
            }
            else if (now - lastStrokeAt > flapHold)
            {
                Flap = Mathf.MoveTowards(Flap, 0, dt * 1.5f);
                if (Flap <= 0) { FlapCycles = 0; FlapRate = 0; }
            }
        }

        /// <summary>Processes one landmark packet received at <paramref name="time"/> seconds (public for tests).</summary>
        public void Ingest(Packet p, double time)
        {
            float dt = lastIngest < 0 ? .033f : Mathf.Clamp((float)(time - lastIngest), .001f, .2f);
            lastIngest = time;
            now = (float)time;
            if (filters[0] == null) for (int k = 0; k < filters.Length; k++) filters[k] = new OneEuro();
            lastAspect = p.aspect;
            Zoned = p.zones == 1;
            bool steered = false;
            if (Zoned)
            {
                steered |= IngestTurner(leftTurner, p.s, p.aspect, time, neutralSideLean, neutralTilt, -1);
                steered |= IngestTurner(rightTurner, p.r, p.aspect, time, neutralSideLeanRight, neutralTiltRight, 1);
                BankValue = Mathf.Clamp(leftTurner.bank + rightTurner.bank, -1, 1);
            }
            if (p.p == null || p.p.Length < 36)
            {
                if (steered) { PacketsReceived++; Gesture = Describe(); }
                return;
            }
            PacketsReceived++;
            LastImageLandmarks = p.p;
            float Vis(int i) => p.p[i * 4 + 3];
            for (int i = LShoulder; i <= RWrist; i++) if (Vis(i) < minVisibility) { if (steered) Gesture = Describe(); return; }
            lastGood = time;
            HipsVisible = Vis(LHip) >= minVisibility && Vis(RHip) >= minVisibility;
            bool world = p.w != null && p.w.Length >= 27;
            Vector3 W(int i) => world ? new Vector3(p.w[i * 3], p.w[i * 3 + 1], p.w[i * 3 + 2]) : Img(i);
            // Image coordinates scaled by the aspect ratio so x and y share units; y grows downward.
            Vector3 Img(int i) => new Vector3(p.p[i * 4] * p.aspect, p.p[i * 4 + 1], p.p[i * 4 + 2] * p.aspect);

            // Torso "down" in the landmarks' own frame: from the shoulder centre to the hip centre (calibrated).
            var shoulderMid = (W(LShoulder) + W(RShoulder)) * .5f;
            // MediaPipe's image and world frames both have y growing downward, so "down" defaults to +y.
            lastDown = HipsVisible ? ((W(LHip) + W(RHip)) * .5f - shoulderMid).normalized : Vector3.up;
            var down = calibrated ? torsoDown : lastDown;
            if (down.sqrMagnitude < .5f) down = Vector3.up;

            ArmPose Arm(int s, int e, int w, int f)
            {
                var upper = W(e) - W(s); var fore = W(w) - W(e);
                float elevation = Vector3.Angle(upper, down);                 // 0 hanging, 90 horizontal, 180 up
                float elbow = Vector3.Angle(upper, fore);                     // 0 straight
                float foreElevation = Vector3.Angle(fore, down);
                return new ArmPose
                {
                    elevation = filters[f].Filter(elevation, now, minCutoff, beta),
                    elbow = filters[f + 1].Filter(elbow, now, minCutoff, beta),
                    wrist = filters[f + 2].Filter(foreElevation - elevation, now, minCutoff, beta),
                };
            }
            Left = Arm(LShoulder, LElbow, LWrist, 0);
            Right = Arm(RShoulder, RElbow, RWrist, 3);

            DetectFlap();
            DetectGlide(dt);

            // Steering: tilt of the shoulder line in the image (the person's own left shoulder lower → turn left).
            // In zones mode the turners' leans drive the bank instead (IngestTurner).
            var ls = Img(LShoulder); var rs = Img(RShoulder);
            if (!Zoned)
            {
                float tilt = Mathf.Atan2(ls.y - rs.y, Mathf.Abs(ls.x - rs.x)) * Mathf.Rad2Deg;   // + = left shoulder lower
                ShoulderTiltDegrees = tilt;
                BankValue = -Shape(tilt - neutralTilt, tiltDeadZone, fullTilt);
            }

            // Speed: forward/backward torso lean from metric world landmarks (z smaller = closer to the camera).
            float shoulderWidth = Vector3.Distance(Img(LShoulder), Img(RShoulder));
            if (world && HipsVisible)
            {
                var hipMid = (W(LHip) + W(RHip)) * .5f;
                var torso = shoulderMid - hipMid;
                TorsoLeanDegrees = Mathf.Atan2(-torso.z, Mathf.Abs(torso.y)) * Mathf.Rad2Deg;
                LeanValue = Shape(TorsoLeanDegrees - neutralLean, leanDeadZone, fullLean);
            }
            else if (shoulderScaleFallback && neutralShoulderWidth > 1e-3f)
            {
                float change = shoulderWidth / neutralShoulderWidth - 1;
                TorsoLeanDegrees = change * 100;
                LeanValue = Shape(change, fullScaleChange * .3f, fullScaleChange);
            }
            else LeanValue = 0;
            if (Zoned) LeanValue = 0;

            // Brake: both open palms, at shoulder height, in front of the body (elbows bent, hands not spread).
            bool palms = p.open != null && p.open.Length >= 2 && p.open[0] == 1 && p.open[1] == 1;
            var lw = Img(LWrist); var rw = Img(RWrist);
            float sy = (ls.y + rs.y) * .5f;
            bool atShoulders = Mathf.Abs(lw.y - sy) < shoulderWidth * .9f && Mathf.Abs(rw.y - sy) < shoulderWidth * .9f;
            bool inFront = Mathf.Abs(lw.x - rw.x) < shoulderWidth * brakeMaxSpan && Left.elbow > brakeMinElbow && Right.elbow > brakeMinElbow;
            bool candidate = palms && atShoulders && inFront && Flap < .3f;
            BrakeCheck = $"palms {palms} shoulders {atShoulders} ({(lw.y - sy) / shoulderWidth:F2}, {(rw.y - sy) / shoulderWidth:F2}) front {inFront} (span {Mathf.Abs(lw.x - rw.x) / shoulderWidth:F2}, elbows {Left.elbow:F0}/{Right.elbow:F0}) flap {Flap:F2}";
            if (candidate) { brakeOn += dt; brakeOff = 0; } else { brakeOff += dt; brakeOn = 0; }
            if (!Brake && brakeOn >= brakeConfirm) Brake = true;
            if (Brake && brakeOff >= brakeRelease) Brake = false;

            Gesture = Describe();
        }

        string Describe()
        {
            string turn = Zoned ? (BankValue < 0 ? "lean left" : "lean right") : (BankValue < 0 ? "tilt left" : "tilt right");
            return Brake ? "palms: stop" : Flap > .3f ? "flapping" : Glide > .5f ? "gliding" :
                   Mathf.Abs(BankValue) > .3f ? turn :
                   Mathf.Abs(LeanValue) > .3f ? (LeanValue > 0 ? "lean forward" : "lean back") : "standing";
        }

        /// <summary>Zones mode: one turner's sideways lean → their share of the bank, kept only in their own
        /// direction (<paramref name="direction"/> -1 = left turner, +1 = right). Returns false when they are not usable.</summary>
        bool IngestTurner(Turner turner, float[] s, float aspect, double time, float neutralSide, float neutralTiltFallback, int direction)
        {
            if (s == null || s.Length < 36) return false;
            float Vis(int i) => s[i * 4 + 3];
            if (Vis(LShoulder) < minVisibility || Vis(RShoulder) < minVisibility) return false;
            Vector2 Img(int i) => new Vector2(s[i * 4] * aspect, s[i * 4 + 1]);
            var ls = Img(LShoulder); var rs = Img(RShoulder);
            float tilt = Mathf.Atan2(ls.y - rs.y, Mathf.Abs(ls.x - rs.x)) * Mathf.Rad2Deg;   // + = own left shoulder lower
            turner.tilt = tilt;
            turner.hips = Vis(LHip) >= minVisibility && Vis(RHip) >= minVisibility;
            float side, neutral;
            if (turner.hips)
            {
                // Unmirrored image: the person's own left is image +x, so shoulders right of the hips = leaning left.
                var shoulders = (ls + rs) * .5f; var hips = (Img(LHip) + Img(RHip)) * .5f;
                side = Mathf.Atan2(shoulders.x - hips.x, hips.y - shoulders.y) * Mathf.Rad2Deg;
                neutral = neutralSide;
            }
            else { side = tilt; neutral = neutralTiltFallback; }
            turner.side = side;
            turner.lastGood = time;
            float bank = -Shape(turner.filter.Filter(side - neutral, (float)time, minCutoff, beta), sideLeanDeadZone, fullSideLean);
            turner.bank = direction < 0 ? Mathf.Min(bank, 0) : Mathf.Max(bank, 0);
            return true;
        }

        void DetectFlap()
        {
            float e = (Left.elevation + Right.elevation) * .5f;
            // Synchronisation: both arms moving the same way (a flap), not opposite ways (a walking swing).
            if (!float.IsNaN(prevL))
            {
                float dl = Left.elevation - prevL, dr = Right.elevation - prevR;
                int same = Mathf.Abs(dl) + Mathf.Abs(dr) < .6f ? -1 : (Mathf.Sign(dl) == Mathf.Sign(dr) ? 1 : 0);
                if (same >= 0) { syncHistory.Enqueue(same); while (syncHistory.Count > 20) syncHistory.Dequeue(); }
            }
            prevL = Left.elevation; prevR = Right.elevation;
            float sync = 0; foreach (int v in syncHistory) sync += v;
            sync = syncHistory.Count > 0 ? sync / syncHistory.Count : 0;

            if (float.IsNaN(lastElevation)) { lastElevation = extreme = e; return; }
            // Turning points with hysteresis: a stroke only counts once the arms travel minStroke back.
            if (strokeDir >= 0)
            {
                if (e > extreme) extreme = e;
                else if (extreme - e >= minStroke) { Turn(extreme, true, sync); strokeDir = -1; extreme = e; }
            }
            if (strokeDir < 0)
            {
                if (e < extreme) extreme = e;
                else if (e - extreme >= minStroke) { Turn(extreme, false, sync); strokeDir = 1; extreme = e; }
            }
            lastElevation = e;
        }

        void Turn(float value, bool top, float sync)
        {
            if (sync < minSync) return;          // arms not moving together: not a flap
            if (top)
            {
                if (lastTop >= 0)
                {
                    float period = now - lastTop;
                    if (period > .2f && period < 3) FlapRate = FlapRate <= 0 ? 1 / period : Mathf.Lerp(FlapRate, 1 / period, .5f);
                }
                lastTop = now; topValue = value;
                FlapBeats++;
                if (lastBottom >= 0 && now - lastBottom < 2) FlapCycles++;   // a full down-and-up stroke
            }
            else { lastBottom = now; bottomValue = value; }
            if (lastTop >= 0 && lastBottom >= 0) amplitude = Mathf.Lerp(amplitude, Mathf.Abs(topValue - bottomValue), .6f);
            lastStrokeAt = now;
            Flap = Mathf.Clamp01(amplitude / fullStroke);
        }
        float topValue, bottomValue;

        void DetectGlide(float dt)
        {
            bool extended = InRange(Left.elevation) && InRange(Right.elevation) && Left.elbow < glideMaxElbow && Right.elbow < glideMaxElbow;
            float speed = filters[0].Speed + filters[3].Speed;
            bool still = speed * .5f < glideMaxSpeed;
            glideTimer = extended && still ? glideTimer + dt : 0;
            Glide = Mathf.MoveTowards(Glide, glideTimer >= glideHold ? 1 : 0, dt * 4);
            bool InRange(float x) => x >= glideElevation.x && x <= glideElevation.y;
        }

        static float Shape(float value, float deadZone, float full)
        {
            float a = Mathf.Abs(value);
            if (a <= deadZone) return 0;
            return Mathf.Sign(value) * Mathf.Clamp01((a - deadZone) / Mathf.Max(full - deadZone, 1e-3f));
        }

        /// <summary>Records the current pose as neutral (standing comfortably, arms down). Call while the player stands still.</summary>
        public void CalibrateNeutral(float tiltDegrees, float leanDegrees, float shoulderWidth, Vector3 down)
        {
            neutralTilt = tiltDegrees; neutralLean = leanDegrees; neutralShoulderWidth = shoulderWidth;
            if (down.sqrMagnitude > .5f) torsoDown = down.normalized;
            calibrated = true;
            Save();
        }

        /// <summary>Neutral from the latest packet (raw measurements, not the filtered outputs).</summary>
        public bool CalibrateFromCurrent()
        {
            if (!Zoned)
            {
                if (!Fresh || LastImageLandmarks == null) return false;
                CalibrateNeutral(ShoulderTiltDegrees, HipsVisible ? TorsoLeanDegrees : 0, CurrentShoulderWidth(), lastDown);
                return true;
            }
            // Zones: each player present is calibrated; whoever is missing keeps their previous neutral.
            if (!FlapperFresh && !SteererFresh) return false;
            bool flapper = FlapperFresh && LastImageLandmarks != null;
            if (leftTurner.fresh)
            {
                if (leftTurner.hips) neutralSideLean = leftTurner.side;
                else neutralTilt = leftTurner.tilt;
            }
            if (rightTurner.fresh)
            {
                if (rightTurner.hips) neutralSideLeanRight = rightTurner.side;
                else neutralTiltRight = rightTurner.tilt;
            }
            CalibrateNeutral(neutralTilt, flapper && HipsVisible ? TorsoLeanDegrees : neutralLean,
                             flapper ? CurrentShoulderWidth() : neutralShoulderWidth, flapper ? lastDown : torsoDown);
            return true;
        }

        float CurrentShoulderWidth()
        {
            var p = LastImageLandmarks;
            Vector3 I(int i) => new Vector3(p[i * 4] * lastAspect, p[i * 4 + 1], 0);
            return Vector3.Distance(I(LShoulder), I(RShoulder));
        }
        float lastAspect = 1.333f; Vector3 lastDown = Vector3.up;

        void Save()
        {
            PlayerPrefs.SetFloat("flight.body.tilt", neutralTilt);
            PlayerPrefs.SetFloat("flight.body.lean", neutralLean);
            PlayerPrefs.SetFloat("flight.body.width", neutralShoulderWidth);
            PlayerPrefs.SetFloat("flight.body.side", neutralSideLean);
            PlayerPrefs.SetFloat("flight.body.sideRight", neutralSideLeanRight);
            PlayerPrefs.SetFloat("flight.body.tiltRight", neutralTiltRight);
            PlayerPrefs.SetString("flight.body.down", JsonUtility.ToJson(torsoDown));
            PlayerPrefs.SetInt("flight.body.calibrated", 1);
            PlayerPrefs.Save();
        }

        void Load()
        {
            if (!Application.isPlaying || PlayerPrefs.GetInt("flight.body.calibrated", 0) != 1) return;
            neutralTilt = PlayerPrefs.GetFloat("flight.body.tilt", 0);
            neutralLean = PlayerPrefs.GetFloat("flight.body.lean", 0);
            neutralShoulderWidth = PlayerPrefs.GetFloat("flight.body.width", .25f);
            neutralSideLean = PlayerPrefs.GetFloat("flight.body.side", 0);
            neutralSideLeanRight = PlayerPrefs.GetFloat("flight.body.sideRight", 0);
            neutralTiltRight = PlayerPrefs.GetFloat("flight.body.tiltRight", 0);
            try { torsoDown = JsonUtility.FromJson<Vector3>(PlayerPrefs.GetString("flight.body.down", "")); } catch { torsoDown = Vector3.up; }
            calibrated = torsoDown.sqrMagnitude > .5f;
        }

        /// <summary>One-euro filter: smooth when still, responsive when moving (Casiez et al., 2012).</summary>
        class OneEuro
        {
            float x, dx; double t = -1;
            public float Speed => Mathf.Abs(dx);
            public float Filter(float value, double time, float minCutoff, float beta)
            {
                if (t < 0) { t = time; x = value; dx = 0; return value; }
                float dt = Mathf.Max(1e-3f, (float)(time - t)); t = time;
                float aD = Alpha(dt, 1);
                dx = Mathf.Lerp(dx, (value - x) / dt, aD);
                float cutoff = minCutoff + beta * Mathf.Abs(dx);
                x = Mathf.Lerp(x, value, Alpha(dt, cutoff));
                return x;
            }
            static float Alpha(float dt, float cutoff) { float tau = 1 / (2 * Mathf.PI * cutoff); return 1 / (1 + tau / dt); }
        }
    }
}
